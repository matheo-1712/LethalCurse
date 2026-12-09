using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using GameNetcodeStuff;
using LethalCurse.Visuals;
using UnityEngine;

namespace LethalCurse.Effects;

/// <summary>
/// Monster Psychose : le joueur maudit voit chacun de ses alliés sous la forme d'un monstre,
/// tiré au hasard au moment de la malédiction. Les voix restent les vraies. Tout est local.
/// </summary>
public class MonsterPsychosis : CurseEffect
{
    private sealed class Disguise
    {
        public PlayerControllerB Player = null!;
        public GameObject? Phantom;
        public readonly List<Renderer> HiddenRenderers = new();
        public readonly List<Collider> HiddenScanColliders = new();
        public bool CanvasWasEnabled;
        public GrabbableObject? HeldItem;
        public readonly List<Renderer> HeldItemRenderers = new();
    }

    private ConfigEntry<bool> _hideNames = null!;
    private ConfigEntry<bool> _hideScan = null!;
    private ConfigEntry<bool> _hideHeldItems = null!;

    private readonly List<Disguise> _disguises = new();

    public override string Id => "MonsterPsychose";
    public override string Name => "Monster Psychose";
    public override string Description => "Tes coéquipiers ressemblent tous à des monstres.";
    public override bool IsBlessing => false;

    protected override void BindExtraConfig(ConfigFile cfg)
    {
        _hideNames = cfg.Bind(Section, "CacherNoms", true, "Cache le pseudo au-dessus de la tête des alliés déguisés.");
        _hideScan = cfg.Bind(Section, "CacherScan", true, "Empêche de scanner les alliés déguisés.");
        _hideHeldItems = cfg.Bind(Section, "CacherObjets", true, "Cache aussi les objets que tiennent les alliés déguisés.");
    }

    public override void Apply(PlayerControllerB player)
    {
        var prefabs = MonsterCatalog.GetPrefabs();
        if (prefabs.Count == 0)
        {
            Plugin.Log.LogWarning("Monster Psychose : aucun monstre trouvé.");
            return;
        }

        foreach (var ally in StartOfRound.Instance.allPlayerScripts)
        {
            if (ally == null || ally == player || !ally.isPlayerControlled || ally.isPlayerDead)
                continue;

            var phantom = PhantomFactory.CreateRandom(prefabs, ally.transform.position, YawOf(ally));
            if (phantom == null)
                continue;

            var disguise = new Disguise { Player = ally, Phantom = phantom };
            HideAlly(disguise);
            _disguises.Add(disguise);
        }
    }

    public override void Tick(PlayerControllerB player, float deltaTime)
    {
        foreach (var d in _disguises.ToList())
        {
            if (d.Player == null || d.Player.isPlayerDead || !d.Player.isPlayerControlled || d.Phantom == null)
            {
                Reveal(d);
                _disguises.Remove(d);
                continue;
            }

            // Le monstre glisse avec l'allié.
            d.Phantom.transform.SetPositionAndRotation(d.Player.transform.position, YawOf(d.Player));

            // Le jeu peut réactiver des éléments : on les recache à chaque image.
            foreach (var r in d.HiddenRenderers.Where(r => r != null))
                r.enabled = false;
            if (_hideHeldItems.Value)
                HideHeldItem(d);
            if (_hideNames.Value && d.Player.usernameCanvas != null)
                d.Player.usernameCanvas.enabled = false;
        }
    }

    public override void Remove(PlayerControllerB player)
    {
        foreach (var d in _disguises)
            Reveal(d);
        _disguises.Clear();
    }

    private void HideAlly(Disguise d)
    {
        foreach (var r in d.Player.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled)
                continue;
            r.enabled = false;
            d.HiddenRenderers.Add(r);
        }

        if (_hideScan.Value)
        {
            foreach (var node in d.Player.GetComponentsInChildren<ScanNodeProperties>(true))
            foreach (var col in node.GetComponents<Collider>())
            {
                if (!col.enabled)
                    continue;
                col.enabled = false;
                d.HiddenScanColliders.Add(col);
            }
        }

        if (d.Player.usernameCanvas != null)
        {
            d.CanvasWasEnabled = d.Player.usernameCanvas.enabled;
            if (_hideNames.Value)
                d.Player.usernameCanvas.enabled = false;
        }
    }

    /// <summary>Cache l'objet tenu ; s'il change (lâché, rangé), on réaffiche l'ancien.</summary>
    private static void HideHeldItem(Disguise d)
    {
        var item = d.Player.currentlyHeldObjectServer;
        if (item != d.HeldItem)
        {
            RestoreHeldItem(d);
            d.HeldItem = item;
            if (item != null)
                foreach (var r in item.GetComponentsInChildren<Renderer>())
                    if (r.enabled)
                        d.HeldItemRenderers.Add(r);
        }
        foreach (var r in d.HeldItemRenderers.Where(r => r != null))
            r.enabled = false;
    }

    private static void RestoreHeldItem(Disguise d)
    {
        foreach (var r in d.HeldItemRenderers.Where(r => r != null))
            r.enabled = true;
        d.HeldItemRenderers.Clear();
        d.HeldItem = null;
    }

    private static void Reveal(Disguise d)
    {
        foreach (var r in d.HiddenRenderers.Where(r => r != null))
            r.enabled = true;
        RestoreHeldItem(d);
        foreach (var c in d.HiddenScanColliders.Where(c => c != null))
            c.enabled = true;
        if (d.Player != null && d.Player.usernameCanvas != null)
            d.Player.usernameCanvas.enabled = d.CanvasWasEnabled;
        if (d.Phantom != null)
            Object.Destroy(d.Phantom);
    }

    private static Quaternion YawOf(PlayerControllerB p) => Quaternion.Euler(0f, p.transform.eulerAngles.y, 0f);
}
