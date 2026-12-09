using System;
using System.Collections.Generic;
using System.Linq;
using GameNetcodeStuff;
using LethalCurse.Config;
using LethalCurse.Effects;
using LethalCurse.Network;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LethalCurse;

/// <summary>
/// Cerveau du mod. Sur l'hôte : décide quand et qui maudire. Sur chaque client :
/// applique l'effet reçu si c'est son joueur, et affiche une notification à tout le monde.
/// </summary>
public class CurseManager : MonoBehaviour
{
    public static CurseManager? Instance { get; private set; }

    private float _randomTimer;

    private static CurseConfig Cfg => Plugin.Cfg;

    private void Awake()
    {
        Instance = this;
        ResetRandomTimer();
    }

    private void Update()
    {
        TickEffects();

        var round = StartOfRound.Instance;
        if (round == null)
            return;

        HandleDebugKey();

        if (CurseNetwork.IsHost
            && Cfg.Mode.Value == TriggerMode.RandomDuringRound
            && round.shipHasLanded && !round.inShipPhase)
        {
            _randomTimer -= Time.deltaTime;
            if (_randomTimer <= 0f)
            {
                ResetRandomTimer();
                CurseRandomPlayer();
            }
        }
    }

    // ---------- Côté hôte ----------

    internal void OnShipLanded()
    {
        if (!CurseNetwork.IsHost)
            return;

        switch (Cfg.Mode.Value)
        {
            case TriggerMode.OnePlayerPerDay:
                CurseRandomPlayer();
                break;
            case TriggerMode.AllPlayersOnLanding:
                foreach (var player in AlivePlayers())
                    CursePlayer(player);
                break;
            case TriggerMode.RandomDuringRound:
                ResetRandomTimer();
                break;
        }
    }

    private void CurseRandomPlayer()
    {
        var players = AlivePlayers();
        if (players.Length == 0)
            return;
        CursePlayer(players[UnityEngine.Random.Range(0, players.Length)]);
    }

    private void CursePlayer(PlayerControllerB player, CurseEffect? forced = null)
    {
        var effect = forced ?? EffectRegistry.Roll(Cfg.BlessingChance.Value);
        if (effect == null)
        {
            Plugin.Log.LogWarning("Aucun effet activé dans la config.");
            return;
        }

        var playerIndex = Array.IndexOf(StartOfRound.Instance.allPlayerScripts, player);
        var duration = effect.Duration.Value >= 0f ? effect.Duration.Value : Cfg.EffectDuration.Value;
        CurseNetwork.BroadcastApply(playerIndex, EffectRegistry.IndexOf(effect), duration);
    }

    private static PlayerControllerB[] AlivePlayers() =>
        StartOfRound.Instance.allPlayerScripts
            .Where(p => p != null && p.isPlayerControlled && !p.isPlayerDead)
            .ToArray();

    private void ResetRandomTimer()
    {
        var min = Cfg.RandomIntervalMin.Value;
        var max = Mathf.Max(min, Cfg.RandomIntervalMax.Value);
        _randomTimer = UnityEngine.Random.Range(min, max);
    }

    private void HandleDebugKey()
    {
        if (!Cfg.DebugMode.Value || Keyboard.current == null)
            return;
        if (!Keyboard.current[Cfg.DebugKey.Value].wasPressedThisFrame)
            return;

        var local = LocalPlayer();
        if (local == null)
            return;

        if (!CurseNetwork.IsHost)
        {
            ShowTip("LethalCurse", "Seul l'hôte peut utiliser la touche de test.", true);
            return;
        }

        var forcedId = Cfg.DebugForcedEffect.Value.Trim();
        var forced = forcedId.Length == 0 ? null : EffectRegistry.All.FirstOrDefault(e => string.Equals(e.Id, forcedId, StringComparison.OrdinalIgnoreCase));
        if (forcedId.Length > 0 && forced == null)
            Plugin.Log.LogWarning($"EffetForce inconnu : {forcedId}");
        CursePlayer(local, forced);
    }

    // ---------- Sur chaque client ----------

    private sealed class ActiveEffect
    {
        public CurseEffect Effect = null!;
        public PlayerControllerB Player = null!;
        public int PlayerIndex;
        public bool IsLocal;
        public float Remaining;
    }

    /// <summary>Effets actifs, un par joueur (clé = index du joueur). Tenu à jour sur tous les clients.</summary>
    private readonly Dictionary<int, ActiveEffect> _active = new();

    internal void ReceiveApply(int playerIndex, int effectIndex, float duration)
    {
        var round = StartOfRound.Instance;
        var effect = EffectRegistry.Get(effectIndex);
        if (round == null || effect == null || playerIndex < 0 || playerIndex >= round.allPlayerScripts.Length)
        {
            Plugin.Log.LogWarning($"Message invalide reçu (joueur {playerIndex}, effet {effectIndex}). Versions du mod différentes ?");
            return;
        }

        var target = round.allPlayerScripts[playerIndex];
        var isLocal = target == LocalPlayer();
        var kind = effect.IsBlessing ? "béni" : "maudit";
        var durationText = duration > 0f ? $" ({duration:0} s)" : " (jusqu'au départ)";

        Plugin.Log.LogInfo($"{target.playerUsername} reçoit {effect.Name}{durationText}");

        if (_active.TryGetValue(playerIndex, out var previous))
            End(previous, silent: true);

        var active = new ActiveEffect
        {
            Effect = effect, Player = target, PlayerIndex = playerIndex, IsLocal = isLocal, Remaining = duration,
        };
        _active[playerIndex] = active;

        if (isLocal)
        {
            ShowTip($"Tu es {kind} !", $"{effect.Name} : {effect.Description}{durationText}", !effect.IsBlessing);
            SafeCall(() => effect.Apply(target), effect, "Apply");
        }
        else
        {
            ShowTip($"{target.playerUsername} est {kind}", effect.Name, false);
        }

        SafeCall(() => effect.OnAnyClientApply(target, playerIndex), effect, "OnAnyClientApply");
    }

    private void TickEffects()
    {
        if (_active.Count == 0)
            return;

        var dt = Time.deltaTime;
        foreach (var active in _active.Values.ToList())
        {
            if (active.Player == null || active.Player.isPlayerDead)
            {
                End(active, silent: true);
                continue;
            }

            if (active.IsLocal)
                SafeCall(() => active.Effect.Tick(active.Player, dt), active.Effect, "Tick");
            SafeCall(() => active.Effect.OnAnyClientTick(active.Player, active.PlayerIndex, dt), active.Effect, "OnAnyClientTick");

            if (active.Remaining > 0f)
            {
                active.Remaining -= dt;
                if (active.Remaining <= 0f)
                    End(active, silent: false);
            }
        }
    }

    private void End(ActiveEffect active, bool silent)
    {
        _active.Remove(active.PlayerIndex);

        if (active.Player != null)
        {
            if (active.IsLocal)
                SafeCall(() => active.Effect.Remove(active.Player), active.Effect, "Remove");
            SafeCall(() => active.Effect.OnAnyClientRemove(active.Player, active.PlayerIndex), active.Effect, "OnAnyClientRemove");
        }

        if (active.IsLocal && !silent)
            ShowTip("Effet terminé", active.Effect.Name, false);
    }

    /// <summary>Retire tous les effets (départ du vaisseau, nouvelle partie).</summary>
    internal void ClearAll(bool silent)
    {
        foreach (var active in _active.Values.ToList())
            End(active, silent);
    }

    /// <summary>Un effet qui plante ne doit pas casser tout le mod.</summary>
    private static void SafeCall(Action action, CurseEffect effect, string step)
    {
        try { action(); }
        catch (Exception e) { Plugin.Log.LogError($"Erreur dans {effect.Id}.{step} : {e}"); }
    }

    private static PlayerControllerB? LocalPlayer() =>
        GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;

    private static void ShowTip(string header, string body, bool warning)
    {
        if (HUDManager.Instance != null)
            HUDManager.Instance.DisplayTip(HudText.Sanitize(header), HudText.Sanitize(body), warning);
    }
}
