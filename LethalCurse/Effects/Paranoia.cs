using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using GameNetcodeStuff;
using UnityEngine;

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

    private readonly List<AudioClip> _monsterClips = new();
    private readonly List<AudioClip> _doorClips = new();
    private readonly List<GameObject> _monsterPrefabs = new();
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
            "Fait apparaître des faux monstres furtifs.");
        _phantomIntervalMin = cfg.Bind(Section, "FauxMonstresIntervalleMin", 25f,
            new ConfigDescription("Délai minimum entre deux faux monstres (s).", new AcceptableValueRange<float>(3f, 600f)));
        _phantomIntervalMax = cfg.Bind(Section, "FauxMonstresIntervalleMax", 60f,
            new ConfigDescription("Délai maximum entre deux faux monstres (s).", new AcceptableValueRange<float>(3f, 600f)));
        _phantomDuration = cfg.Bind(Section, "FauxMonstresDuree", 1.2f,
            new ConfigDescription("Combien de temps un faux monstre reste visible (s). Il disparaît aussi si tu le regardes en face.", new AcceptableValueRange<float>(0.2f, 10f)));
        _phantomDistanceMin = cfg.Bind(Section, "FauxMonstresDistanceMin", 6f,
            new ConfigDescription("Distance minimum d'apparition (m).", new AcceptableValueRange<float>(2f, 50f)));
        _phantomDistanceMax = cfg.Bind(Section, "FauxMonstresDistanceMax", 14f,
            new ConfigDescription("Distance maximum d'apparition (m).", new AcceptableValueRange<float>(2f, 50f)));
        _fearOnPhantom = cfg.Bind(Section, "PeurApparition", 0.6f,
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

        if (!_phantomsEnabled.Value || _monsterPrefabs.Count == 0)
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

        var round = StartOfRound.Instance;
        var enemyTypes = new HashSet<EnemyType>();
        if (round.currentLevel != null)
            foreach (var e in round.currentLevel.Enemies)
                if (e?.enemyType != null) enemyTypes.Add(e.enemyType);
        // Pour avoir de la variété, on prend aussi les monstres des autres lunes.
        foreach (var level in round.levels)
            foreach (var e in level.Enemies)
                if (e?.enemyType != null) enemyTypes.Add(e.enemyType);

        foreach (var type in enemyTypes)
        {
            CollectClips(type, _monsterClips);
            if (type.enemyPrefab == null)
                continue;
            _monsterPrefabs.Add(type.enemyPrefab);
            foreach (var ai in type.enemyPrefab.GetComponentsInChildren<EnemyAI>(true))
                CollectClips(ai, _monsterClips);
            foreach (var src in type.enemyPrefab.GetComponentsInChildren<AudioSource>(true))
                AddClip(src.clip, _monsterClips);
        }

        foreach (var door in Object.FindObjectsOfType<DoorLock>())
        {
            CollectClips(door, _doorClips);
            foreach (var trigger in door.GetComponentsInChildren<AnimatedObjectTrigger>(true))
                CollectClips(trigger, _doorClips);
        }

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

    private void PlayClip(Vector3 position, AudioClip clip, float maxLength)
    {
        var go = new GameObject("LethalCurse_FakeSound");
        go.transform.position = position;
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = 1f;
        src.maxDistance = 35f;
        src.volume = _volume.Value;
        var local = GameNetworkManager.Instance.localPlayerController;
        if (local != null && local.movementAudio != null)
            src.outputAudioMixerGroup = local.movementAudio.outputAudioMixerGroup;
        src.Play();
        _spawned.Add(go);
        Object.Destroy(go, Mathf.Min(clip.length, maxLength) + 0.1f);
    }

    private static AudioClip Pick(List<AudioClip> clips) => clips[Random.Range(0, clips.Count)];

    // ----- Faux monstres -----

    private IEnumerator ShowPhantom(PlayerControllerB player)
    {
        var cam = player.gameplayCamera;
        if (cam == null || !TryFindSpot(player, cam, out var position))
            yield break;

        var phantom = CreatePhantom(_monsterPrefabs[Random.Range(0, _monsterPrefabs.Count)], position, player.transform.position);
        if (phantom == null)
            yield break;
        _spawned.Add(phantom);

        if (_fearOnPhantom.Value > 0f)
            player.JumpToFearLevel(_fearOnPhantom.Value);

        var time = 0f;
        while (time < _phantomDuration.Value && phantom != null && player != null)
        {
            // Disparaît dès qu'on le regarde en face.
            var toPhantom = (phantom.transform.position - cam.transform.position).normalized;
            if (time > 0.25f && Vector3.Angle(cam.transform.forward, toPhantom) < 12f)
                break;
            time += Time.deltaTime;
            yield return null;
        }

        if (phantom != null)
            Object.Destroy(phantom);
    }

    /// <summary>Un point au sol, dans le champ de vision périphérique, sans mur entre le joueur et lui.</summary>
    private bool TryFindSpot(PlayerControllerB player, Camera cam, out Vector3 position)
    {
        var mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
        for (var attempt = 0; attempt < 12; attempt++)
        {
            var angle = Random.Range(25f, 60f) * (Random.value < 0.5f ? -1f : 1f);
            var dir = Quaternion.Euler(0f, angle, 0f) * Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            var dist = Random.Range(_phantomDistanceMin.Value, Mathf.Max(_phantomDistanceMin.Value, _phantomDistanceMax.Value));
            var eye = cam.transform.position;

            if (Physics.Raycast(eye, dir, dist, mask, QueryTriggerInteraction.Ignore))
                continue; // mur sur le chemin
            if (!Physics.Raycast(eye + dir * dist, Vector3.down, out var ground, 6f, mask, QueryTriggerInteraction.Ignore))
                continue; // pas de sol

            position = ground.point;
            return true;
        }

        position = default;
        return false;
    }

    /// <summary>Copie purement visuelle d'un monstre : on retire tout ce qui est logique, réseau, physique ou son.</summary>
    private static GameObject? CreatePhantom(GameObject prefab, Vector3 position, Vector3 lookAt)
    {
        var wasActive = prefab.activeSelf;
        prefab.SetActive(false);
        GameObject clone;
        try
        {
            clone = Object.Instantiate(prefab, position, Quaternion.identity);
        }
        finally
        {
            prefab.SetActive(wasActive);
        }

        clone.name = "LethalCurse_Phantom";
        foreach (var mb in clone.GetComponentsInChildren<MonoBehaviour>(true))
            Object.DestroyImmediate(mb);
        foreach (var agent in clone.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true))
            Object.DestroyImmediate(agent);
        foreach (var col in clone.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(col);
        foreach (var rb in clone.GetComponentsInChildren<Rigidbody>(true))
            Object.DestroyImmediate(rb);
        foreach (var src in clone.GetComponentsInChildren<AudioSource>(true))
            Object.DestroyImmediate(src);
        foreach (var light in clone.GetComponentsInChildren<Light>(true))
            Object.DestroyImmediate(light);

        var flat = lookAt - position;
        flat.y = 0f;
        if (flat.sqrMagnitude > 0.01f)
            clone.transform.rotation = Quaternion.LookRotation(flat);

        clone.SetActive(true);
        return clone;
    }
}
