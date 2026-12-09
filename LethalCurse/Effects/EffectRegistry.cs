using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;

namespace LethalCurse.Effects;

/// <summary>
/// Liste de tous les effets. L'ordre sert d'identifiant réseau :
/// ajoute les nouveaux effets à la fin pour rester compatible entre versions proches.
/// </summary>
public static class EffectRegistry
{
    public static readonly IReadOnlyList<CurseEffect> All = new List<CurseEffect>
    {
        new HeavyLegs(),
        new CrushingGravity(),
        new InfiniteStamina(),
        new Drunkenness(),
        new Paranoia(),
        new MonsterPsychosis(),
        new HeadLamp(),
        new AdSpam(),
    };

    internal static void BindConfig(ConfigFile cfg)
    {
        foreach (var effect in All)
            effect.BindConfig(cfg);
    }

    public static int IndexOf(CurseEffect effect) => All.ToList().IndexOf(effect);

    public static CurseEffect? Get(int index) =>
        index >= 0 && index < All.Count ? All[index] : null;

    /// <summary>Tire un effet activé au hasard. Si aucun effet du type voulu n'est activé, prend l'autre type.</summary>
    public static CurseEffect? Roll(float blessingChance)
    {
        var wantBlessing = UnityEngine.Random.value < blessingChance;
        var pool = All.Where(e => e.Enabled.Value && e.IsBlessing == wantBlessing).ToList();
        if (pool.Count == 0)
            pool = All.Where(e => e.Enabled.Value).ToList();
        return pool.Count == 0 ? null : pool[UnityEngine.Random.Range(0, pool.Count)];
    }
}
