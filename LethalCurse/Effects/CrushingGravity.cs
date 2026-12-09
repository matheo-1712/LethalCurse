using GameNetcodeStuff;

namespace LethalCurse.Effects;

public class CrushingGravity : CurseEffect
{
    private const float Multiplier = 0.5f;
    private float _original;

    public override string Id => "GraviteEcrasante";
    public override string Name => "Gravité écrasante";
    public override string Description => "Tes sauts sont deux fois moins hauts.";
    public override bool IsBlessing => false;

    public override void Apply(PlayerControllerB player)
    {
        _original = player.jumpForce;
        player.jumpForce = _original * Multiplier;
    }

    public override void Remove(PlayerControllerB player) => player.jumpForce = _original;
}
