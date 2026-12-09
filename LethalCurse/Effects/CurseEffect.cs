using BepInEx.Configuration;
using GameNetcodeStuff;

namespace LethalCurse.Effects;

/// <summary>
/// Un effet (malédiction ou bénédiction).
/// Apply/Tick/Remove : appelés seulement sur le client du joueur ciblé, pour son propre personnage
/// (le mouvement est géré côté client dans Lethal Company).
/// OnAnyClient* : appelés sur tous les clients, pour ce qui doit être vu ou entendu par les autres (voix…).
/// </summary>
public abstract class CurseEffect
{
    /// <summary>Identifiant stable, utilisé dans la config.</summary>
    public abstract string Id { get; }
    public abstract string Name { get; }
    public abstract string Description { get; }
    public abstract bool IsBlessing { get; }

    public ConfigEntry<bool> Enabled { get; private set; } = null!;
    public ConfigEntry<float> Duration { get; private set; } = null!;

    protected string Section => (IsBlessing ? "Benediction - " : "Malediction - ") + Id;

    internal void BindConfig(ConfigFile cfg)
    {
        Enabled = cfg.Bind(Section, "Active", true, $"{Name} : {Description}");
        Duration = cfg.Bind(Section, "Duree", -1f,
            new ConfigDescription("Durée en secondes. -1 = durée globale (section Effets), 0 = jusqu'au départ du vaisseau.",
                new AcceptableValueRange<float>(-1f, 3600f)));
        BindExtraConfig(cfg);
    }

    /// <summary>Réglages propres à l'effet, dans sa section.</summary>
    protected virtual void BindExtraConfig(ConfigFile cfg) { }

    public virtual void Apply(PlayerControllerB player) { }
    public virtual void Tick(PlayerControllerB player, float deltaTime) { }
    public virtual void Remove(PlayerControllerB player) { }

    public virtual void OnAnyClientApply(PlayerControllerB target, int playerIndex) { }
    public virtual void OnAnyClientTick(PlayerControllerB target, int playerIndex, float deltaTime) { }
    public virtual void OnAnyClientRemove(PlayerControllerB target, int playerIndex) { }
}
