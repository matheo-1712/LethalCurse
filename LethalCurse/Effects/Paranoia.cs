using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using GameNetcodeStuff;
using UnityEngine;
using LethalCurse.Visuals;

namespace LethalCurse.Effects;

/// <summary>
/// Paranoïa : faux bruits (pas, monstres, portes) et faux monstres qui apparaissent une seconde.
/// Tout est local : seul le joueur maudit entend et voit ces illusions.
/// </summary>
public class Paranoia : CurseEffect
{
    private ConfigEntry<float> _soundIntervalMin = null!;
    private ConfigEntry<float> _soundIntervalMax = null!;
    private ConfigEntry<float> _volume = null!;
    private ConfigEntry<int> _weightSteps = null!;
    private ConfigEntry<int> _weightMonsters = null!;
    private ConfigEntry<int> _weightDoors = null!;
    private ConfigEntry<bool> _phantomsEnabled = null!;
    private ConfigEntry<float> _phantomIntervalMin = null!;
    private ConfigEntry<float> _phantomIntervalMax = null!;
    private ConfigEntry<float> _phantomDuration = null!;
    private ConfigEntry<float> _phantomDistanceMin = null!;
    private ConfigEntry<float> _phantomDistanceMax = null!;
    private ConfigEntry<float> _fearOnPhantom = null!;
    private ConfigEntry<float> _phantomSpeed = null!;
    private ConfigEntry<float> _phantomScreamVolume = null!;
    private ConfigEntry<string> _phantomList = null!;

    private readonly List<AudioClip> _monsterClips = new();
    private readonly List<AudioClip> _doorClips = new();
    private readonly List<GameObject> _monsterPrefabs = new();
    private readonly List<GameObject> _chargePrefabs = new();
    private readonly Dictionary<GameObject, List<AudioClip>> _clipsByPrefab = new();
    private readonly List<GameObject> _spawned = new();
    private Coroutine? _routine;
    private float _soundTimer;
    private float _phantomTimer;

    public override string Id => "Paranoia";
    public override string Name => "Paranoïa";
    public override string Description => "Tu entends et vois des choses qui n'existent pas.";
    public override bool IsBlessing => false;

    protected override void BindExtraConfig(ConfigFile cfg)
    {
        _soundIntervalMin = cfg.Bind(Section, "SonsIntervalleMin", 8f,
            new ConfigDescription("Délai minimum entre deux faux sons (s).", new AcceptableValueRange<float>(1f, 600f)));
        _soundIntervalMax = cfg.Bind(Section, "SonsIntervalleMax", 20f,
            new ConfigDescription("Délai maximum entre deux faux sons (s).", new AcceptableValueRange<float>(1f, 600f)));
        _volume = cfg.Bind(Section, "Volume", 0.9f,
            new ConfigDescription("Volume des faux sons.", new AcceptableValueRange<float>(0f, 1f)));
        _weightSteps = cfg.Bind(Section, "PoidsPas", 4,
            new ConfigDescription("Fréquence relative des faux bruits de pas. 0 = jamais.", new AcceptableValueRange<int>(0, 100)));
        _weightMonsters = cfg.Bind(Section, "PoidsMonstres", 3,
            new ConfigDescription("Fréquence relative des faux bruits de monstres. 0 = jamais.", new AcceptableValueRange<int>(0, 100)));
        _weightDoors = cfg.Bind(Section, "PoidsPortes", 2,
            new ConfigDescription("Fréquence relative des faux bruits de portes. 0 = jamais.", new AcceptableValueRange<int>(0, 100)));
        _phantomsEnabled = cfg.Bind(Section, "FauxMonstres", true,
            "Fait apparaître des faux monstres qui foncent sur toi en criant puis disparaissent.");
        _phantomIntervalMin = cfg.Bind(Section, "FauxMonstresIntervalleMin", 12f,
            new ConfigDescription("Délai minimum entre deux faux monstres (s).", new AcceptableValueRange<float>(3f, 600f)));
        _phantomIntervalMax = cfg.Bind(Section, "FauxMonstresIntervalleMax", 30f,
            new ConfigDescription("Délai maximum entre deux faux monstres (s).", new AcceptableValueRange<float>(3f, 600f)));
        _phantomDuration = cfg.Bind(Section, "FauxMonstresDureeMax", 3f,
            new ConfigDescription("Durée maximum d'une charge (s). Le monstre disparaît plus tôt s'il te touche.", new AcceptableValueRange<float>(0.5f, 10f)));
        _phantomDistanceMin = cfg.Bind(Section, "FauxMonstresDistanceMin", 4f,
            new ConfigDescription("Distance minimum d'apparition (m).", new AcceptableValueRange<float>(1.5f, 50f)));
        _phantomDistanceMax = cfg.Bind(Section, "FauxMonstresDistanceMax", 9f,
            new ConfigDescription("Distance maximum d'apparition (m).", new AcceptableValueRange<float>(1.5f, 50f)));
        _phantomSpeed = cfg.Bind(Section, "FauxMonstresVitesse", 9f,
            new ConfigDescription("Vitesse de la charge (m/s).", new AcceptableValueRange<float>(1f, 40f)));
        _phantomScreamVolume = cfg.Bind(Section, "FauxMonstresVolumeCri", 1f,
            new ConfigDescription("Volume du cri à l'apparition. 0 = silencieux.", new AcceptableValueRange<float>(0f, 1f)));
        _phantomList = cfg.Bind(Section, "FauxMonstresListe",
            "Flowerman, Nutcracker, Spring, Jester, Crawler, Butler, Masked, MouthDog, Bunker Spider, Clay Surgeon, Maneater, Bush Wolf",
            "Monstres qui peuvent foncer sur toi, séparés par des virgules (nom interne du jeu, ex. Flowerman = Bracken, Spring = Coilhead, Crawler = Thumper). " +
            "Les noms disponibles sont écrits dans le log au début de l'effet. Vide = tous les monstres d'au moins 1,5 m.");
        _fearOnPhantom = cfg.Bind(Section, "PeurApparition", 0.8f,
            new ConfigDescription("Effet de peur à l'écran quand un faux monstre apparaît. 0 = aucun, 1 = maximum.", new AcceptableValueRange<float>(0f, 1f)));
    }

    // ----- Cycle de vie -----

    public override void Apply(PlayerControllerB player)
    {
        LoadAssets();
        _soundTimer = Random.Range(2f, 5f);
        _phantomTimer = NextPhantomDelay();
    }

    public override void Tick(PlayerControllerB player, float deltaTime)
    {
        _soundTimer -= deltaTime;
        if (_soundTimer <= 0f)
        {
            _soundTimer = Random.Range(_soundIntervalMin.Value, Mathf.Max(_soundIntervalMin.Value, _soundIntervalMax.Value));
            PlayFakeSound(player);
        }

        if (!_phantomsEnabled.Value || _chargePrefabs.Count == 0)
            return;
        _phantomTimer -= deltaTime;
        if (_phantomTimer <= 0f)
        {
            _phantomTimer = NextPhantomDelay();
            if (CurseManager.Instance != null)
                CurseManager.Instance.StartCoroutine(ShowPhantom(player));
        }
    }

    public override void Remove(PlayerControllerB player)
    {
        if (_routine != null && CurseManager.Instance != null)
            CurseManager.Instance.StopCoroutine(_routine);
        _routine = null;
        foreach (var go in _spawned.Where(go => go != null))
            Object.Destroy(go);
        _spawned.Clear();
    }

    private float NextPhantomDelay() =>
        Random.Range(_phantomIntervalMin.Value, Mathf.Max(_phantomIntervalMin.Value, _phantomIntervalMax.Value));

    // ----- Chargement des sons et des monstres du jeu -----

    private void LoadAssets()
    {
        _monsterClips.Clear();
        _doorClips.Clear();
        _monsterPrefabs.Clear();
        _chargePrefabs.Clear();
        _clipsByPrefab.Clear();
        var wanted = _phantomList.Value.Split(',').Select(n => n.Trim().ToLowerInvariant()).Where(n => n.Length > 0).ToList();
        var allNames = new List<string>();

        foreach (var type in MonsterCatalog.GetEnemyTypes())
        {
            CollectClips(type, _monsterClips);
            if (type.enemyPrefab == null)
                continue;
            _monsterPrefabs.Add(type.enemyPrefab);
            allNames.Add(type.enemyName);
            var typeName = type.enemyName.ToLowerInvariant();
            var prefabName = type.enemyPrefab.name.ToLowerInvariant();
            if (wanted.Count == 0 || wanted.Any(w => typeName.Contains(w) || prefabName.Contains(w)))
                _chargePrefabs.Add(type.enemyPrefab);
            var own = new List<AudioClip>();
            CollectClips(type, own);
            foreach (var ai in type.enemyPrefab.GetComponentsInChildren<EnemyAI>(true))
                CollectClips(ai, own);
            foreach (var src in type.enemyPrefab.GetComponentsInChildren<AudioSource>(true))
                AddClip(src.clip, own);
            _clipsByPrefab[type.enemyPrefab] = own;
            foreach (var clip in own)
                AddClip(clip, _monsterClips);
        }

        foreach (var door in Object.FindObjectsOfType<DoorLock>())
        {
            CollectClips(door, _doorClips);
            foreach (var trigger in door.GetComponentsInChildren<AnimatedObjectTrigger>(true))
                CollectClips(trigger, _doorClips);
        }

        Plugin.Log.LogInfo($"Paranoïa : monstres disponibles : {string.Join(", ", allNames.Distinct())}");
        Plugin.Log.LogInfo($"Paranoïa : {_chargePrefabs.Count} monstres retenus pour les charges.");
        Plugin.Log.LogDebug($"Paranoïa : {_monsterClips.Count} sons de monstres, {_doorClips.Count} sons de portes, {_monsterPrefabs.Count} monstres.");
    }

    private static void CollectClips(object source, List<AudioClip> into)
    {
        foreach (var field in source.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (field.FieldType == typeof(AudioClip))
                AddClip(field.GetValue(source) as AudioClip, into);
            else if (field.FieldType == typeof(AudioClip[]) && field.GetValue(source) is AudioClip[] clips)
                foreach (var clip in clips) AddClip(clip, into);
        }
    }

    private static void AddClip(AudioClip? clip, List<AudioClip> into)
    {
        if (clip != null && clip.length > 0.2f && !into.Contains(clip))
            into.Add(clip);
    }

    // ----- Faux sons -----

    private void PlayFakeSound(PlayerControllerB player)
    {
        var steps = StartOfRound.Instance.footstepSurfaces;
        var options = new List<(int weight, System.Action play)>();
        if (steps != null && steps.Length > 0)
            options.Add((_weightSteps.Value, () => _routine = CurseManager.Instance!.StartCoroutine(FakeFootsteps(player))));
        if (_monsterClips.Count > 0)
            options.Add((_weightMonsters.Value, () => PlayAt(player, Pick(_monsterClips), Random.Range(4f, 12f), 6f)));
        if (_doorClips.Count > 0)
            options.Add((_weightDoors.Value, () => PlayAt(player, Pick(_doorClips), Random.Range(5f, 12f), 4f)));

        var total = options.Sum(o => o.weight);
        if (total <= 0 || CurseManager.Instance == null)
            return;
        var roll = Random.Range(0, total);
        foreach (var (weight, play) in options)
        {
            if (roll < weight) { play(); return; }
            roll -= weight;
        }
    }

    /// <summary>Des pas qui se rapprochent dans le dos du joueur.</summary>
    private IEnumerator FakeFootsteps(PlayerControllerB player)
    {
        var surface = StartOfRound.Instance.footstepSurfaces[Mathf.Clamp(player.currentFootstepSurfaceIndex, 0, StartOfRound.Instance.footstepSurfaces.Length - 1)];
        if (surface.clips == null || surface.clips.Length == 0)
            yield break;

        var count = Random.Range(3, 7);
        var distance = Random.Range(6f, 10f);
        for (var i = 0; i < count && player != null; i++)
        {
            var behind = -player.transform.forward * distance + player.transform.right * Random.Range(-1f, 1f);
            PlayClip(player.transform.position + behind, surface.clips[Random.Range(0, surface.clips.Length)], 2f);
            distance = Mathf.Max(1.5f, distance - Random.Range(0.8f, 1.5f));
            yield return new WaitForSeconds(Random.Range(0.4f, 0.55f));
        }
    }

    private void PlayAt(PlayerControllerB player, AudioClip clip, float distance, float maxLength)
    {
        var dir = Quaternion.Euler(0f, Random.Range(90f, 270f), 0f) * player.transform.forward; // plutôt derrière ou sur le côté
        PlayClip(player.transform.position + dir * distance, clip, maxLength);
    }

    private void PlayClip(Vector3 position, AudioClip clip, float maxLength, float? volume = null)
    {
        var go = new GameObject("LethalCurse_FakeSound");
        go.transform.position = position;
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = 1f;
        src.maxDistance = 35f;
        src.volume = volume ?? _volume.Value;
        var local = GameNetworkManager.Instance.localPlayerController;
        if (local != null && local.movementAudio != null)
            src.outputAudioMixerGroup = local.movementAudio.outputAudioMixerGroup;
        src.Play();
        _spawned.Add(go);
        Object.Destroy(go, Mathf.Min(clip.length, maxLength) + 0.1f);
    }

    private static AudioClip Pick(List<AudioClip> clips) => clips[Random.Range(0, clips.Count)];

    // ----- Faux monstres -----

    /// <summary>Un faux monstre apparaît devant le joueur, fonce sur lui en criant, puis disparaît au contact.</summary>
    private IEnumerator ShowPhantom(PlayerControllerB player)
    {
        var cam = player.gameplayCamera;
        if (cam == null)
            yield break;
        if (!TryFindSpot(cam, out var position))
        {
            Plugin.Log.LogDebug("Paranoïa : pas de place pour un faux monstre, nouvel essai bientôt.");
            _phantomTimer = Mathf.Min(_phantomTimer, 3f);
            yield break;
        }

        var phantom = PhantomFactory.CreateRandom(_chargePrefabs, position, FacePlayer(position, player), out var prefab,
            minHeight: _phantomList.Value.Trim().Length == 0 ? 1.5f : 0f);
        if (phantom == null)
            yield break;
        _spawned.Add(phantom);
        PhantomFactory.TryAnimateRun(phantom);

        var scream = PickScream(prefab);
        if (scream != null && _phantomScreamVolume.Value > 0f)
            PlayClip(position + Vector3.up, scream, 3f, _phantomScreamVolume.Value);

        if (_fearOnPhantom.Value > 0f)
            player.JumpToFearLevel(_fearOnPhantom.Value);

        var time = 0f;
        while (time < _phantomDuration.Value && phantom != null && player != null && !player.isPlayerDead)
        {
            var target = player.transform.position;
            var current = phantom.transform.position;
            var flat = new Vector3(target.x - current.x, 0f, target.z - current.z);
            if (flat.magnitude < 1.2f)
                break; // contact : il disparaît en te touchant

            var step = Mathf.Min(flat.magnitude, _phantomSpeed.Value * Time.deltaTime);
            var next = current + flat.normalized * step;
            next.y = Mathf.Lerp(current.y, target.y, 10f * Time.deltaTime); // suit escaliers et pentes
            phantom.transform.SetPositionAndRotation(next, Quaternion.LookRotation(flat));

            time += Time.deltaTime;
            yield return null;
        }

        if (phantom != null)
            Object.Destroy(phantom);
    }

    /// <summary>Un cri du monstre choisi : on préfère les sons dont le nom évoque un cri.</summary>
    private AudioClip? PickScream(GameObject? prefab)
    {
        var clips = prefab != null && _clipsByPrefab.TryGetValue(prefab, out var own) && own.Count > 0 ? own : _monsterClips;
        if (clips.Count == 0)
            return null;
        string[] keywords = { "scream", "roar", "shriek", "cry", "growl", "yell", "angry", "chase", "kill", "attack", "stun", "hiss", "laugh" };
        var screams = clips.Where(c => keywords.Any(k => c.name.ToLowerInvariant().Contains(k))).ToList();
        var pool = screams.Count > 0 ? screams : clips;
        return pool[Random.Range(0, pool.Count)];
    }

    private static Quaternion FacePlayer(Vector3 from, PlayerControllerB player)
    {
        var flat = player.transform.position - from;
        flat.y = 0f;
        return flat.sqrMagnitude > 0.01f ? Quaternion.LookRotation(flat) : Quaternion.identity;
    }

    /// <summary>Un point au sol devant le joueur, proche, sans mur entre lui et le monstre.</summary>
    private bool TryFindSpot(Camera cam, out Vector3 position)
    {
        var mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
        var eye = cam.transform.position;
        var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
        var min = _phantomDistanceMin.Value;
        var max = Mathf.Max(min, _phantomDistanceMax.Value);

        for (var attempt = 0; attempt < 24; attempt++)
        {
            var dir = Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * forward;
            var dist = Random.Range(min, max);

            // Si un mur coupe la ligne, on rapproche le monstre juste devant le mur.
            if (Physics.Raycast(eye, dir, out var wall, dist, mask, QueryTriggerInteraction.Ignore))
            {
                dist = wall.distance - 0.7f;
                if (dist < 1.5f)
                    continue;
            }

            if (!Physics.Raycast(eye + dir * dist, Vector3.down, out var ground, 6f, mask, QueryTriggerInteraction.Ignore))
                continue; // pas de sol

            position = ground.point;
            return true;
        }

        position = default;
        return false;
    }
}
