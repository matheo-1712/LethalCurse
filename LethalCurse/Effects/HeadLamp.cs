using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace LethalCurse.Effects;

/// <summary>
/// Lampe frontale : un faisceau de lampe torche plus puissant, fixé à la tête du joueur béni.
/// La lumière est copiée depuis la lampe torche du jeu pour garder le bon rendu (HDRP).
/// </summary>
public class HeadLamp : CurseEffect
{
    private ConfigEntry<float> _intensity = null!;
    private ConfigEntry<float> _range = null!;
    private ConfigEntry<float> _angle = null!;
    private ConfigEntry<bool> _visibleToOthers = null!;

    private readonly Dictionary<int, GameObject> _lamps = new();
    private static Light? _template;

    public override string Id => "LampeFrontale";
    public override string Name => "Lampe frontale";
    public override string Description => "Une lampe puissante éclaire tout ce que tu regardes.";
    public override bool IsBlessing => true;

    protected override void BindExtraConfig(ConfigFile cfg)
    {
        _intensity = cfg.Bind(Section, "Puissance", 3f,
            new ConfigDescription("Puissance par rapport à la meilleure lampe torche du jeu (1 = identique).", new AcceptableValueRange<float>(0.5f, 20f)));
        _range = cfg.Bind(Section, "Portee", 60f,
            new ConfigDescription("Portée du faisceau (m).", new AcceptableValueRange<float>(5f, 300f)));
        _angle = cfg.Bind(Section, "Angle", 80f,
            new ConfigDescription("Largeur du faisceau (degrés).", new AcceptableValueRange<float>(10f, 170f)));
        _visibleToOthers = cfg.Bind(Section, "VisibleParLesAutres", true,
            "Les autres joueurs voient aussi le faisceau.");
    }

    public override void OnAnyClientApply(PlayerControllerB target, int playerIndex)
    {
        var isLocal = GameNetworkManager.Instance != null && target == GameNetworkManager.Instance.localPlayerController;
        if (!isLocal && !_visibleToOthers.Value)
            return;

        var template = FindTemplate();
        if (template == null)
        {
            Plugin.Log.LogWarning("Lampe frontale : aucune lampe torche trouvée dans le jeu.");
            return;
        }

        var head = target.gameplayCamera != null ? target.gameplayCamera.transform : target.transform;
        var lamp = Object.Instantiate(template.gameObject, head, false);
        lamp.name = "LethalCurse_HeadLamp";
        foreach (Transform child in lamp.transform)
            Object.Destroy(child.gameObject);
        lamp.transform.localPosition = new Vector3(0f, 0.15f, 0.1f);
        lamp.transform.localRotation = Quaternion.identity;
        lamp.SetActive(true);

        var light = lamp.GetComponent<Light>();
        light.enabled = true;
        var hd = lamp.GetComponent<HDAdditionalLightData>();
        if (hd != null)
        {
            hd.SetIntensity(hd.intensity * _intensity.Value);
            hd.SetRange(_range.Value);
            hd.SetSpotAngle(_angle.Value);
        }
        else
        {
            light.intensity *= _intensity.Value;
            light.range = _range.Value;
            light.spotAngle = _angle.Value;
        }

        if (_lamps.TryGetValue(playerIndex, out var old) && old != null)
            Object.Destroy(old);
        _lamps[playerIndex] = lamp;
    }

    public override void OnAnyClientRemove(PlayerControllerB target, int playerIndex)
    {
        if (_lamps.TryGetValue(playerIndex, out var lamp) && lamp != null)
            Object.Destroy(lamp);
        _lamps.Remove(playerIndex);
    }

    /// <summary>L'ampoule la plus puissante parmi les lampes torches du jeu.</summary>
    private static Light? FindTemplate()
    {
        if (_template != null)
            return _template;

        var items = StartOfRound.Instance != null ? StartOfRound.Instance.allItemsList?.itemsList : null;
        if (items == null)
            return null;

        _template = items
            .Where(i => i != null && i.spawnPrefab != null)
            .Select(i => i.spawnPrefab.GetComponent<FlashlightItem>())
            .Where(f => f != null && f.flashlightBulb != null)
            .Select(f => f.flashlightBulb)
            .OrderByDescending(l =>
            {
                var hd = l.GetComponent<HDAdditionalLightData>();
                return hd != null ? hd.intensity : l.intensity;
            })
            .FirstOrDefault();
        return _template;
    }
}
