using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.UI;

namespace LethalCurse.Effects;

/// <summary>
/// Spam de pubs : des fausses pubs (images du dossier Pubs) envahissent l'écran du joueur maudit,
/// plusieurs à la fois, avec le jingle de pub du jeu. Elles disparaissent toutes seules.
/// </summary>
public class AdSpam : CurseEffect
{
    private sealed class Ad
    {
        public RectTransform Rect = null!;
        public float Age;
        public float Lifetime;
    }

    private ConfigEntry<float> _burstMin = null!;
    private ConfigEntry<float> _burstMax = null!;
    private ConfigEntry<int> _perBurstMin = null!;
    private ConfigEntry<int> _perBurstMax = null!;
    private ConfigEntry<float> _lifetimeMin = null!;
    private ConfigEntry<float> _lifetimeMax = null!;
    private ConfigEntry<int> _maxOnScreen = null!;
    private ConfigEntry<float> _sizeMin = null!;
    private ConfigEntry<float> _sizeMax = null!;
    private ConfigEntry<float> _jingleVolume = null!;
    private ConfigEntry<int> _jingle = null!;

    private static List<Texture2D>? _textures;

    private GameObject? _canvasObject;
    private AudioSource? _audio;
    private readonly List<Ad> _ads = new();
    private float _burstTimer;

    public override string Id => "SpamPubs";
    public override string Name => "Spam de pubs";
    public override string Description => "Des pubs envahissent ton écran.";
    public override bool IsBlessing => false;

    protected override void BindExtraConfig(ConfigFile cfg)
    {
        _burstMin = cfg.Bind(Section, "VagueIntervalleMin", 2f,
            new ConfigDescription("Délai minimum entre deux vagues de pubs (s).", new AcceptableValueRange<float>(0.3f, 120f)));
        _burstMax = cfg.Bind(Section, "VagueIntervalleMax", 5f,
            new ConfigDescription("Délai maximum entre deux vagues de pubs (s).", new AcceptableValueRange<float>(0.3f, 120f)));
        _perBurstMin = cfg.Bind(Section, "PubsParVagueMin", 1,
            new ConfigDescription("Nombre minimum de pubs par vague.", new AcceptableValueRange<int>(1, 20)));
        _perBurstMax = cfg.Bind(Section, "PubsParVagueMax", 3,
            new ConfigDescription("Nombre maximum de pubs par vague.", new AcceptableValueRange<int>(1, 20)));
        _lifetimeMin = cfg.Bind(Section, "DureePubMin", 3f,
            new ConfigDescription("Durée minimum d'affichage d'une pub (s).", new AcceptableValueRange<float>(0.5f, 60f)));
        _lifetimeMax = cfg.Bind(Section, "DureePubMax", 6f,
            new ConfigDescription("Durée maximum d'affichage d'une pub (s).", new AcceptableValueRange<float>(0.5f, 60f)));
        _maxOnScreen = cfg.Bind(Section, "MaxALecran", 8,
            new ConfigDescription("Nombre maximum de pubs affichées en même temps.", new AcceptableValueRange<int>(1, 50)));
        _sizeMin = cfg.Bind(Section, "TailleMin", 0.25f,
            new ConfigDescription("Hauteur minimum d'une pub, en fraction de la hauteur de l'écran.", new AcceptableValueRange<float>(0.05f, 1f)));
        _sizeMax = cfg.Bind(Section, "TailleMax", 0.5f,
            new ConfigDescription("Hauteur maximum d'une pub, en fraction de la hauteur de l'écran.", new AcceptableValueRange<float>(0.05f, 1f)));
        _jingleVolume = cfg.Bind(Section, "VolumeJingle", 0.7f,
            new ConfigDescription("Volume du jingle de pub du jeu. 0 = silencieux.", new AcceptableValueRange<float>(0f, 1f)));
        _jingle = cfg.Bind(Section, "Jingle", 1,
            new ConfigDescription("Quel jingle de pub du jeu utiliser (1 ou 2).", new AcceptableValueRange<int>(1, 2)));
    }

    // ----- Cycle de vie -----

    public override void Apply(PlayerControllerB player)
    {
        LoadTextures();

        _canvasObject = new GameObject("LethalCurse_AdSpam");
        Object.DontDestroyOnLoad(_canvasObject);
        var canvas = _canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;

        _audio = _canvasObject.AddComponent<AudioSource>();
        _audio.spatialBlend = 0f;
        if (player.movementAudio != null)
            _audio.outputAudioMixerGroup = player.movementAudio.outputAudioMixerGroup;

        _burstTimer = 0.5f;
    }

    public override void Tick(PlayerControllerB player, float deltaTime)
    {
        if (_canvasObject == null)
            return;

        _burstTimer -= deltaTime;
        if (_burstTimer <= 0f)
        {
            _burstTimer = Random.Range(_burstMin.Value, Mathf.Max(_burstMin.Value, _burstMax.Value));
            SpawnBurst();
        }

        foreach (var ad in _ads.ToList())
        {
            ad.Age += deltaTime;
            if (ad.Rect == null || ad.Age >= ad.Lifetime)
            {
                if (ad.Rect != null)
                    Object.Destroy(ad.Rect.gameObject);
                _ads.Remove(ad);
                continue;
            }

            // Petit effet "pop" à l'apparition.
            var pop = Mathf.Clamp01(ad.Age / 0.15f);
            ad.Rect.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, pop);
        }
    }

    public override void Remove(PlayerControllerB player)
    {
        _ads.Clear();
        if (_canvasObject != null)
            Object.Destroy(_canvasObject);
        _canvasObject = null;
        _audio = null;
    }

    // ----- Pubs -----

    private void SpawnBurst()
    {
        var count = Random.Range(_perBurstMin.Value, Mathf.Max(_perBurstMin.Value, _perBurstMax.Value) + 1);
        var spawned = 0;
        for (var i = 0; i < count && _ads.Count < _maxOnScreen.Value; i++)
        {
            SpawnAd();
            spawned++;
        }

        if (spawned > 0)
            PlayJingle();
    }

    private void SpawnAd()
    {
        var textures = _textures!;
        var tex = textures.Count > 0 ? textures[Random.Range(0, textures.Count)] : null;

        var go = new GameObject("Pub", typeof(RectTransform));
        go.transform.SetParent(_canvasObject!.transform, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);

        // Taille : la hauteur est tirée au hasard, la largeur suit la forme de l'image.
        var height = Screen.height * Random.Range(_sizeMin.Value, Mathf.Max(_sizeMin.Value, _sizeMax.Value));
        var aspect = tex != null ? (float)tex.width / tex.height : 16f / 9f;
        var width = height * aspect;
        if (width > Screen.width * 0.9f)
        {
            width = Screen.width * 0.9f;
            height = width / aspect;
        }
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(
            Random.Range(width / 2f, Screen.width - width / 2f),
            Random.Range(height / 2f, Screen.height - height / 2f));
        rect.localEulerAngles = new Vector3(0f, 0f, Random.Range(-4f, 4f));

        var image = go.AddComponent<RawImage>();
        if (tex != null)
            image.texture = tex;
        else
            image.color = Color.HSVToRGB(Random.value, 0.8f, 1f); // pas d'image : simple pavé coloré

        _ads.Add(new Ad
        {
            Rect = rect,
            Lifetime = Random.Range(_lifetimeMin.Value, Mathf.Max(_lifetimeMin.Value, _lifetimeMax.Value)),
        });
    }

    private void PlayJingle()
    {
        if (_audio == null || _jingleVolume.Value <= 0f || HUDManager.Instance == null)
            return;
        var clip = _jingle.Value == 2 ? HUDManager.Instance.advertMusic2 : HUDManager.Instance.advertMusic;
        if (clip == null)
            return;
        _audio.Stop();
        _audio.clip = clip;
        _audio.volume = _jingleVolume.Value;
        _audio.Play();
    }

    /// <summary>Charge une fois les images PNG/JPG du dossier Pubs, à côté de la DLL du mod.</summary>
    private static void LoadTextures()
    {
        if (_textures != null)
            return;
        _textures = new List<Texture2D>();

        var folder = Path.Combine(Path.GetDirectoryName(Plugin.Instance.Info.Location) ?? "", "Pubs");
        if (!Directory.Exists(folder))
        {
            Plugin.Log.LogWarning($"Spam de pubs : dossier introuvable ({folder}). Des pavés colorés seront affichés à la place.");
            return;
        }

        foreach (var file in Directory.GetFiles(folder))
        {
            var ext = Path.GetExtension(file).ToLowerInvariant();
            if (ext != ".png" && ext != ".jpg" && ext != ".jpeg")
                continue;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (ImageConversion.LoadImage(tex, File.ReadAllBytes(file)))
            {
                tex.name = Path.GetFileName(file);
                _textures.Add(tex);
            }
            else
            {
                Plugin.Log.LogWarning($"Spam de pubs : image illisible {file}");
            }
        }

        Plugin.Log.LogInfo($"Spam de pubs : {_textures.Count} pubs chargées depuis {folder}");
    }
}
