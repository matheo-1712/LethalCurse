using BepInEx.Configuration;
using GameNetcodeStuff;
using UnityEngine;

namespace LethalCurse.Effects;

/// <summary>
/// Ivresse : effet visuel du TZP, voix qui ondule pour les autres joueurs, et déplacements qui dérivent.
/// </summary>
public class Drunkenness : CurseEffect
{
    private ConfigEntry<float> _visualIntensity = null!;
    private ConfigEntry<float> _voicePitch = null!;
    private ConfigEntry<float> _voiceWobble = null!;
    private ConfigEntry<float> _driftStrength = null!;
    private ConfigEntry<float> _driftChangeSpeed = null!;

    private float _seed;

    public override string Id => "Ivresse";
    public override string Name => "Ivresse";
    public override string Description => "Tu vois flou, ta voix déraille et tes pas partent de travers.";
    public override bool IsBlessing => false;

    protected override void BindExtraConfig(ConfigFile cfg)
    {
        _visualIntensity = cfg.Bind(Section, "IntensiteVisuelle", 0.5f,
            new ConfigDescription("Force de l'effet visuel du TZP. 0 = aucun, 1 = maximum.", new AcceptableValueRange<float>(0f, 1f)));
        _voicePitch = cfg.Bind(Section, "HauteurVoix", 0.85f,
            new ConfigDescription("Hauteur moyenne de la voix entendue par les autres. 1 = normale, plus bas = plus grave.", new AcceptableValueRange<float>(0.3f, 2f)));
        _voiceWobble = cfg.Bind(Section, "OndulationVoix", 0.15f,
            new ConfigDescription("Amplitude de l'ondulation de la voix. 0 = voix stable.", new AcceptableValueRange<float>(0f, 0.8f)));
        _driftStrength = cfg.Bind(Section, "ForceDerive", 1.2f,
            new ConfigDescription("Vitesse de dérive quand tu marches, en m/s. 0 = pas de dérive.", new AcceptableValueRange<float>(0f, 5f)));
        _driftChangeSpeed = cfg.Bind(Section, "VitesseChangementDerive", 0.4f,
            new ConfigDescription("À quelle vitesse la direction de la dérive change.", new AcceptableValueRange<float>(0.05f, 3f)));
    }

    // ----- Joueur ciblé -----

    public override void Apply(PlayerControllerB player) => _seed = Random.Range(0f, 1000f);

    public override void Tick(PlayerControllerB player, float deltaTime)
    {
        player.drunkness = Mathf.Max(player.drunkness, _visualIntensity.Value);
        player.drunknessInertia = Mathf.Max(player.drunknessInertia, 0f);

        if (_driftStrength.Value <= 0f || !CanDrift(player))
            return;

        // Direction qui varie doucement (bruit de Perlin), relative à l'orientation du joueur.
        var t = Time.time * _driftChangeSpeed.Value;
        var side = Mathf.PerlinNoise(_seed, t) * 2f - 1f;
        var forward = (Mathf.PerlinNoise(_seed + 50f, t) * 2f - 1f) * 0.4f;
        var drift = player.transform.right * side + player.transform.forward * forward;
        player.thisController.Move(drift * (_driftStrength.Value * deltaTime));
    }

    public override void Remove(PlayerControllerB player)
    {
        player.drunkness = 0f;
        player.drunknessInertia = 0f;
    }

    private static bool CanDrift(PlayerControllerB p) =>
        p.thisController != null && p.thisController.isGrounded
        && p.moveInputVector.sqrMagnitude > 0.01f
        && !p.isClimbingLadder && !p.inSpecialInteractAnimation && !p.inTerminalMenu
        && !p.isTypingChat && !p.quickMenuManager.isMenuOpen;

    // ----- Tous les clients : la voix -----

    public override void OnAnyClientTick(PlayerControllerB target, int playerIndex, float deltaTime)
    {
        if (SoundManager.Instance == null)
            return;
        var wobble = Mathf.Sin(Time.time * 1.7f + playerIndex) * _voiceWobble.Value;
        SoundManager.Instance.SetPlayerPitch(_voicePitch.Value + wobble, playerIndex);
    }

    public override void OnAnyClientRemove(PlayerControllerB target, int playerIndex)
    {
        if (SoundManager.Instance != null)
            SoundManager.Instance.SetPlayerPitch(1f, playerIndex);
    }
}
