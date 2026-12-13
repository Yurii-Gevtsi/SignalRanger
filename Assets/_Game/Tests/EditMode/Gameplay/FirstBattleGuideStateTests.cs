using Game.Gameplay.Battle.Assembly;
using Game.Gameplay.Battle.Domain;
using NUnit.Framework;

namespace Game.Tests.EditMode.Gameplay
{
    public sealed class FirstBattleGuideStateTests
    {
        [Test]
        public void OpeningShot_EndsTheLessonImmediately()
        {
            var guide = new FirstBattleGuideState("mission.training.01");
            guide.ObserveWalk(-1);
            guide.ObserveWalk(1);
            guide.ObserveJump(-1);
            guide.ObserveJump(1);
            guide.ObserveWeaponSelected();
            guide.ObserveAimState(true);
            Assert.That(guide.AllowsFire, Is.True);

            guide.ObservePlayerShotFired();

            Assert.That(guide.IsActive, Is.False, "The lesson should close immediately after the opening shot.");
            Assert.That(guide.SuspendsTurnClock(new TurnState(BattleTeamId.Player, "player", 1, true)), Is.False);
            Assert.That(guide.AllowsWalkDirection(-1), Is.True);
            Assert.That(guide.AllowsArsenal, Is.True);
        }

        [Test]
        public void FirstMission_StartsWithLeftNavigationAndCanRetryAfterTimerExpires()
        {
            var guide = new FirstBattleGuideState("mission.training.01");

            Assert.That(guide.CurrentPhase, Is.EqualTo(FirstBattleGuideState.GuidePhase.MoveLeft));
            Assert.That(guide.TargetId, Is.EqualTo("battle.move-left"));
            guide.ObserveWalk(-1);
            guide.ObserveTurnAdvanced(BattleTeamId.Opponent);
            Assert.That(guide.CurrentPhase, Is.EqualTo(FirstBattleGuideState.GuidePhase.WaitingForRetry));
            guide.ObserveTurnAdvanced(BattleTeamId.Player);
            Assert.That(guide.CurrentPhase, Is.EqualTo(FirstBattleGuideState.GuidePhase.MoveLeft));
        }

        [Test]
        public void FirstMission_TeachesNavigationJumpsWeaponAndFirstShot()
        {
            var guide = new FirstBattleGuideState("mission.training.01");

            guide.ObserveWalk(-1);
            guide.ObserveWalk(1);
            guide.ObserveJump(-1);
            Assert.That(guide.CurrentPhase, Is.EqualTo(FirstBattleGuideState.GuidePhase.JumpRight));

            guide.ObserveJump(1);
            Assert.That(guide.CurrentPhase, Is.EqualTo(FirstBattleGuideState.GuidePhase.ChooseFirstWeapon));
            Assert.That(guide.TargetId, Is.EqualTo("battle.arsenal"));
            Assert.That(guide.AllowsArsenal, Is.True);
            Assert.That(guide.AllowsFire, Is.False);

            guide.ObserveWeaponSelected();
            guide.ObserveAimState(false);
            Assert.That(guide.AllowsFire, Is.False);
            guide.ObserveAimState(true);
            Assert.That(guide.CurrentPhase, Is.EqualTo(FirstBattleGuideState.GuidePhase.FirstFire));
        }

        [Test]
        public void OpeningPlayerTurn_IsTheOnlyTurnWithASuspendedClock()
        {
            var guide = new FirstBattleGuideState("mission.training.01");
            Assert.That(guide.SuspendsTurnClock(new TurnState(BattleTeamId.Player, "player", 1, false)), Is.True);
            Assert.That(guide.SuspendsTurnClock(new TurnState(BattleTeamId.Opponent, "opponent", 2, false)), Is.False);
            Assert.That(guide.SuspendsTurnClock(new TurnState(BattleTeamId.Player, "player", 3, false)), Is.False);
        }

        [Test]
        public void NonTutorialMission_DoesNotActivateGuide()
        {
            var guide = new FirstBattleGuideState("mission.training.03");

            Assert.That(guide.IsActive, Is.False);
            Assert.That(guide.CurrentPhase, Is.EqualTo(FirstBattleGuideState.GuidePhase.None));
            Assert.That(guide.SuspendsTurnClock(new TurnState(BattleTeamId.Player, "player", 1, false)), Is.False);
        }

        [Test]
        public void Skip_DeactivatesTheGuideImmediately()
        {
            var guide = new FirstBattleGuideState("mission.training.01");

            guide.Skip();

            Assert.That(guide.IsActive, Is.False);
            Assert.That(guide.CurrentPhase, Is.EqualTo(FirstBattleGuideState.GuidePhase.Done));
            Assert.That(guide.AllowsWalkDirection(-1), Is.True);
        }
    }
}
