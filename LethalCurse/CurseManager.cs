using System;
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

    private CurseEffect? _activeEffect;
    private PlayerControllerB? _affectedPlayer;
    private float _remaining;
    private float _randomTimer;

    private static CurseConfig Cfg => Plugin.Cfg;

    private void Awake()
    {
        Instance = this;
        ResetRandomTimer();
    }

    private void Update()
    {
        TickLocalEffect();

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

    private void CursePlayer(PlayerControllerB player)
    {
        var effect = EffectRegistry.Roll(Cfg.BlessingChance.Value);
        if (effect == null)
        {
            Plugin.Log.LogWarning("Aucun effet activé dans la config.");
            return;
        }

        var playerIndex = Array.IndexOf(StartOfRound.Instance.allPlayerScripts, player);
        CurseNetwork.BroadcastApply(playerIndex, EffectRegistry.IndexOf(effect), Cfg.EffectDuration.Value);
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

        CursePlayer(local);
    }

    // ---------- Sur chaque client ----------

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

        if (isLocal)
        {
            ShowTip($"Tu es {kind} !", $"{effect.Name} : {effect.Description}{durationText}", !effect.IsBlessing);
            ClearLocalEffect(silent: true);
            _activeEffect = effect;
            _affectedPlayer = target;
            _remaining = duration;
            effect.Apply(target);
        }
        else
        {
            ShowTip($"{target.playerUsername} est {kind}", effect.Name, false);
        }
    }

    private void TickLocalEffect()
    {
        if (_activeEffect == null || _affectedPlayer == null)
            return;

        if (_affectedPlayer.isPlayerDead)
        {
            ClearLocalEffect(silent: true);
            return;
        }

        _activeEffect.Tick(_affectedPlayer, Time.deltaTime);

        if (_remaining > 0f)
        {
            _remaining -= Time.deltaTime;
            if (_remaining <= 0f)
                ClearLocalEffect(silent: false);
        }
    }

    internal void ClearLocalEffect(bool silent)
    {
        if (_activeEffect == null)
            return;

        if (_affectedPlayer != null)
            _activeEffect.Remove(_affectedPlayer);

        if (!silent)
            ShowTip("Effet terminé", _activeEffect.Name, false);

        _activeEffect = null;
        _affectedPlayer = null;
    }

    private static PlayerControllerB? LocalPlayer() =>
        GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;

    private static void ShowTip(string header, string body, bool warning)
    {
        if (HUDManager.Instance != null)
            HUDManager.Instance.DisplayTip(HudText.Sanitize(header), HudText.Sanitize(body), warning);
    }
}
