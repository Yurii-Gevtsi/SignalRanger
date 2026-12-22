using System;
using Game.Gameplay.Battle.Assembly;

internal static class OpeningGuideProbe
{
    public static int Main()
    {
        var guide = new FirstBattleGuideState("mission.training.01");
        guide.ObserveWalk(-1);
        guide.ObserveWalk(1);
        guide.ObserveJump(-1);
        guide.ObserveJump(1);
        guide.ObserveWeaponSelected();
        guide.ObserveAimState(true);
        if (!guide.AllowsFire)
        {
            Console.Error.WriteLine("The scenario did not reach its fire step.");
            return 2;
        }

        guide.ObservePlayerShotFired();
        Console.WriteLine($"After the opening shot: phase={guide.CurrentPhase}, active={guide.IsActive}");
        return guide.IsActive ? 1 : 0;
    }
}
