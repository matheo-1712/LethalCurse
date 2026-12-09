using GameNetcodeStuff;

namespace LethalCurse.Effects;

public class InfiniteStamina : CurseEffect
{
    public override string Id => "EnduranceInfinie";
    public override string Name => "Endurance infinie";
    public override string Description => "Tu peux sprinter sans jamais t'essouffler.";
    public override bool IsBlessing => true;

    public override void Tick(PlayerControllerB player, float deltaTime)
    {
        player.sprintMeter = 1f;
        player.isExhausted = false;
    }
}
