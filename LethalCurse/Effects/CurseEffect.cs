using BepInEx.Configuration;
using GameNetcodeStuff;

namespace LethalCurse.Effects;

/// <summary>
/// Un effet (malédiction ou bénédiction). Il est appliqué par le client du joueur ciblé,
/// sur son propre personnage, car le mouvement est géré côté client dans Lethal Company.
/// </summary>
public abstract class CurseEffect
{
    /// <summary>Identifiant stable, utilisé dans la config.</summary>
    public abstract string Id { get; }
    public abstract string Name { get; }
    public abstract string Description { get; }
    public abstract bool IsBlessing { get; }

    public ConfigEntry<bool> Enabled { get; private set; } = null!;

    internal void BindConfig(ConfigFile cfg)
    {
        var section = IsBlessing ? "Bénédictions" : "Malédictions";
        Enabled = cfg.Bind(section, Id, true, $"{Name} : {Description}");
    }

    public virtual void Apply(PlayerControllerB player) { }
    public virtual void Tick(PlayerControllerB player, float deltaTime) { }
    public virtual void Remove(PlayerControllerB player) { }
}
