using GameNetcodeStuff;

namespace LethalCurse.Effects;

public class HeavyLegs : CurseEffect
{
    private const float Multiplier = 0.6f;
    private float _original;

    public override string Id => "JambesDePlomb";
    public override string Name => "Jambes de plomb";
    public override string Description => "Tu te déplaces 40 % moins vite.";
    public override bool IsBlessing => false;

    public override void Apply(PlayerControllerB player)
    {
        _original = player.movementSpeed;
        player.movementSpeed = _original * Multiplier;
    }

    public override void Remove(PlayerControllerB player) => player.movementSpeed = _original;
}
