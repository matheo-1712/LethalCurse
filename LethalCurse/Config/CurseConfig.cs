using BepInEx.Configuration;
using UnityEngine.InputSystem;

namespace LethalCurse.Config;

public enum TriggerMode
{
    /// <summary>Un joueur au hasard est touché à intervalle aléatoire pendant la mission.</summary>
    RandomDuringRound,
    /// <summary>Un seul joueur est touché au début de chaque journée (à l'atterrissage).</summary>
    OnePlayerPerDay,
    /// <summary>Tous les joueurs vivants sont touchés à l'atterrissage.</summary>
    AllPlayersOnLanding,
}

/// <summary>
/// Réglages du mod. Seuls ceux de l'hôte comptent pour le tirage : les clients reçoivent le résultat.
/// </summary>
public class CurseConfig
{
    public ConfigEntry<TriggerMode> Mode { get; }
    public ConfigEntry<float> BlessingChance { get; }
    public ConfigEntry<float> RandomIntervalMin { get; }
    public ConfigEntry<float> RandomIntervalMax { get; }
    public ConfigEntry<float> EffectDuration { get; }
    public ConfigEntry<bool> DebugMode { get; }
    public ConfigEntry<Key> DebugKey { get; }
    public ConfigEntry<string> DebugForcedEffect { get; }

    public CurseConfig(ConfigFile cfg)
    {
        Mode = cfg.Bind("Déclenchement", "Mode", TriggerMode.OnePlayerPerDay,
            "Quand les malédictions tombent.\n" +
            "RandomDuringRound : un joueur au hasard, à intervalle aléatoire pendant la mission.\n" +
            "OnePlayerPerDay : un seul joueur au hasard au début de chaque journée.\n" +
            "AllPlayersOnLanding : tous les joueurs à l'atterrissage.");

        BlessingChance = cfg.Bind("Déclenchement", "ChanceBenediction", 0.25f,
            new ConfigDescription("Probabilité qu'un tirage donne une bénédiction au lieu d'une malédiction.",
                new AcceptableValueRange<float>(0f, 1f)));

        RandomIntervalMin = cfg.Bind("Déclenchement", "IntervalleMin", 60f,
            new ConfigDescription("Mode RandomDuringRound : délai minimum entre deux tirages, en secondes.",
                new AcceptableValueRange<float>(5f, 3600f)));

        RandomIntervalMax = cfg.Bind("Déclenchement", "IntervalleMax", 180f,
            new ConfigDescription("Mode RandomDuringRound : délai maximum entre deux tirages, en secondes.",
                new AcceptableValueRange<float>(5f, 3600f)));

        EffectDuration = cfg.Bind("Effets", "Duree", 120f,
            new ConfigDescription("Durée d'un effet en secondes. 0 = jusqu'au départ du vaisseau.",
                new AcceptableValueRange<float>(0f, 3600f)));

        DebugMode = cfg.Bind("Debug", "Active", true,
            "Active la touche de test : l'hôte s'applique un effet au hasard à lui-même.");

        DebugKey = cfg.Bind("Debug", "Touche", Key.F8,
            "Touche de test (noms du Input System de Unity, par ex. F8, F9, Numpad0).");

        DebugForcedEffect = cfg.Bind("Debug", "EffetForce", "",
            "Identifiant d'un effet à toujours appliquer avec la touche de test (ex. Ivresse, Paranoia). Vide = au hasard.");
    }
}
