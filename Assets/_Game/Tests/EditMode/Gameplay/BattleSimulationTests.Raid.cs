using Game.Core.Modes;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode.Gameplay
{
    public sealed partial class BattleSimulationTests
    {
        private static Harness RaidHarness(RaidMission type,int tier=0)
        {
            var h=CreateHarness(CreateWeapon("weapon.test.arc",gravityScale:0,impactRadius:.25f));
            Assert.NotNull(RaidObjective.Create(h.State,h.Terrain.Grid,new RaidPlan(type,tier)));
            return h;
        }

        [Test]
        public void RaidReactorNeedsGroundAcrossItsBase()
        {
            var h = CreateHarness(CreateWeapon("weapon.test.arc"));
            // The tactical midpoint is on top of a narrow mast, with broad ground below.
            h.State.GetTeam(BattleTeamId.Player).Units[0].MoveTo(new Vector2(-3, 3.04f));
            h.State.GetTeam(BattleTeamId.Opponent).Units[0].MoveTo(new Vector2(3, 3.04f));
            h.Terrain.StampSolidRect(new Vector2(1.32f, .5f), new Vector2(.42f, 3));
            var goal = RaidObjective.Create(h.State, h.Terrain.Grid, new RaidPlan(RaidMission.Sabotage));
            Assert.NotNull(goal);
            for (int i = -4; i <= 4; i++)
            {
                var foot = goal.Target + new Vector2(i * .2f, -1.12f);
                Assert.IsTrue(h.Terrain.Grid.IsSolidWorld(foot), $"Unstable footing at {foot} for {goal.Target}");
            }
        }

        [Test]
        public void RaidCoreIsOnlyExposedThroughTheTunnel()
        {
            var h=RaidHarness(RaidMission.Sabotage);
            var goal=h.State.Raid;
            var player=h.State.GetTeam(BattleTeamId.Player).Units[0];
            Assert.False(h.Simulation.TryDisableRelay());
            goal.Impact(goal.Core,1,999,BattleTeamId.Player);
            Assert.False(goal.Destroyed);
            player.MoveTo(goal.Point(0));
            h.Motors[player.UnitId].Teleport(player.Position);
            Assert.True(h.Simulation.TryDisableRelay());
            Assert.False(h.Simulation.TryDisableRelay());
            Assert.True(h.Simulation.IsPlayerRetreatActive);
            h.Simulation.EndActiveTurn();
            if (h.State.Turn.ActiveTeam==BattleTeamId.Opponent) h.Simulation.EndActiveTurn();
            Assert.True(goal.CoreOpen);
            goal.Impact(goal.Target+Vector2.right*.95f,5,999,BattleTeamId.Player);
            Assert.False(goal.Destroyed);
            Assert.True(h.Terrain.Grid.Raycast(goal.Core+Vector2.up*2+Vector2.right*.55f,goal.Core+Vector2.right*.55f,out var wall));
            Assert.Greater(Vector2.Distance(wall,goal.Core),.6f);
            Assert.True(h.Terrain.Grid.Raycast(goal.Core+Vector2.up*2,goal.Core-Vector2.up*.1f,out var impact));
            Assert.Less(Vector2.Distance(impact,goal.Core),.14f);
            var shot=h.Simulation.TryFire(new AimState(goal.Core+Vector2.up*2,Vector2.down,18,true));
            Assert.AreEqual(BattleFireOutcome.Fired,shot.Outcome);
            for(int i=0;i<200&&!h.Simulation.Result.IsFinished;i++) h.Simulation.Tick(1f/60);
            Assert.AreEqual(BattleTeamId.Player,h.Simulation.Result.WinningTeam);
        }

        [Test]
        public void RaidLandingWaitsForAPlayerTurnAndOnlySurvivorsSpawn()
        {
            var h=RaidHarness(RaidMission.Intercept);
            var goal=h.State.Raid;
            Assert.AreEqual(0,goal.TurnToLanding(0));
            goal.Commander.ApplyDamage(999,"test");
            goal.Impact(goal.Point(0),.1f,2,BattleTeamId.Player);
            h.Simulation.EndActiveTurn();
            Assert.AreEqual(BattleTeamId.Player,h.State.Turn.ActiveTeam);
            Assert.AreEqual(1,goal.TurnToLanding(1));
            Assert.AreEqual(1,goal.WaveProgress);
            Assert.False(h.Simulation.Result.IsFinished);
            h.Simulation.EndActiveTurn();
            Assert.AreEqual(0,goal.TurnToLanding(1));
            h.Simulation.EndActiveTurn();
            Assert.AreEqual(2,goal.WaveProgress);
            var enemies=h.State.GetLivingUnits(BattleTeamId.Opponent);
            Assert.AreEqual(1,enemies.Count);
            Assert.False(goal.Evaluate().IsFinished);
            enemies[0].ApplyDamage(999,"test");
            Assert.AreEqual(BattleTeamId.Player,goal.Evaluate().WinningTeam);
        }

        [Test]
        public void RaidMarkedGroundCanDisappear()
        {
            var h = RaidHarness(RaidMission.Intercept);
            var goal = h.State.Raid;
            goal.Commander.ApplyDamage(999, "test");
            goal.Impact(goal.Point(0), 0, 1, BattleTeamId.Player);
            h.Simulation.EndActiveTurn();
            var marker = goal.Point(1);
            Assert.IsTrue(h.Terrain.Grid.CarveCircle(new Vector2(marker.x, -3), 3, out _));
            h.Simulation.EndActiveTurn();
            Assert.AreEqual(marker.x, goal.Point(1).x);
            Assert.AreEqual(100, goal.Progress(1));
            Assert.AreEqual(BattleTeamId.Player, goal.Evaluate().WinningTeam);
        }

        [Test]
        public void RaidDoubleDropCountsOnce()
        {
            var r=RaidHarness(RaidMission.Intercept,2).State.Raid;
            r.Commander.ApplyDamage(999,"test");
            for(int i=0;i<2;i++)
            {
                r.Impact(r.Point(i),.1f,1,BattleTeamId.Player);
                r.EndTeamTurn();
            }
            Assert.AreEqual(1,r.TurnToLanding(2));
            Assert.AreEqual(1,r.TurnToLanding(3));
            r.EndTeamTurn();
            r.Impact(r.Point(2),.05f,1,BattleTeamId.Player);
            if (r.Progress(3)==0) Assert.AreEqual(2,r.WaveProgress);
            r.Impact(r.Point(3),.05f,1,BattleTeamId.Player);
            Assert.AreEqual(3,r.WaveProgress);
            Assert.AreEqual(BattleTeamId.Player,r.Evaluate().WinningTeam);
        }

        [Test]
        public void RaidCargoNeedsDifferentCratesAndALivingFighterAtRest()
        {
            var h=RaidHarness(RaidMission.Cargo);
            var r=h.State.Raid;
            var unit=h.State.GetTeam(BattleTeamId.Player).Units[0];
            unit.MoveTo(r.Point(0));
            r.Observe(true);
            Assert.AreEqual(0,r.Progress(0));
            h.Simulation.EndActiveTurn();
            Assert.AreEqual(50,r.Progress(0));
            unit.MoveTo(r.Point(1));
            h.Simulation.EndActiveTurn();
            Assert.AreEqual(50,r.Progress(0));
            h.Simulation.EndActiveTurn();
            Assert.AreEqual(0,r.Completed);
            unit.ApplyDamage(1,"test");
            h.Simulation.EndActiveTurn();
            Assert.AreEqual(1,r.Completed);
            unit.MoveTo(r.Point(0));
            h.Simulation.EndActiveTurn();
            Assert.AreEqual(2,r.Completed);
            unit.MoveTo(r.Target);
            r.Observe(false);
            Assert.False(r.Evaluate().IsFinished);
            r.Observe(true);
            Assert.AreEqual(BattleTeamId.Player,r.Evaluate().WinningTeam);
        }

        [Test]
        public void RaidHuntMovesAfterResponseAndChainsOnce()
        {
            var h=RaidHarness(RaidMission.Hunt,1);
            var r=h.State.Raid;
            var start=r.Point(0);
            h.Simulation.EndActiveTurn();
            Assert.AreEqual(start,r.Point(0));
            h.Simulation.EndActiveTurn();
            Assert.AreNotEqual(start,r.Point(0));
            int bursts=0;
            r.Detonated+=(_,__)=>bursts++;
            r.Impact(r.Point(0),0,1,BattleTeamId.Player);
            Assert.AreEqual(2,bursts);
            r.Impact(r.Point(0),0,1,BattleTeamId.Player);
            Assert.AreEqual(2,bursts);
            for(int i=2;i<r.Count;i++) r.Impact(r.Point(i),0,1,BattleTeamId.Player);
            Assert.AreEqual(BattleTeamId.Player,r.Evaluate().WinningTeam);
        }

        [TestCase(RaidMission.Cargo)]
        [TestCase(RaidMission.Hunt)]
        [TestCase(RaidMission.Sabotage)]
        public void RaidClearingGuardsDoesNotStopDeadline(RaidMission kind)
        {
            var h=RaidHarness(kind);
            var r=h.State.Raid;
            r.Commander.ApplyDamage(999,"test");
            for(int i=0;i<r.Plan.TurnLimit;i++) h.Simulation.EndActiveTurn();
            Assert.AreEqual(BattleTeamId.Opponent,h.Simulation.Result.WinningTeam);
        }

        [TestCase(RaidMission.Sabotage)]
        [TestCase(RaidMission.Intercept)]
        [TestCase(RaidMission.Cargo)]
        [TestCase(RaidMission.Hunt)]
        public void RaidLosingTheTeamEndsTheObjective(RaidMission kind)
        {
            var h=RaidHarness(kind);
            h.State.GetTeam(BattleTeamId.Player).Units[0].ApplyDamage(999,"test");
            Assert.AreEqual(BattleTeamId.Opponent,BattleResultEvaluator.Evaluate(h.State).WinningTeam);
        }

        [Test]
        public void RaidClearOnlyEndsWithTheLastSurvivor()
        {
            var h = CreateHarness(CreateWeapon("weapon.test.arc"), secondOpponentPosition: new Vector2(6, 0));
            var squad = h.State.GetTeam(BattleTeamId.Opponent).Units;
            Assert.IsNull(RaidObjective.Create(h.State, h.Terrain.Grid, new RaidPlan(RaidMission.Clear, 2)));
            squad[0].ApplyDamage(999, "test");
            Assert.IsFalse(BattleResultEvaluator.Evaluate(h.State).IsFinished);
            squad[1].ApplyDamage(999, "test");
            Assert.AreEqual(BattleTeamId.Player, BattleResultEvaluator.Evaluate(h.State).WinningTeam);
        }

        [Test]
        public void RaidLastShotCanBeatScanWithoutGroundEnemies()
        {
            var h = RaidHarness(RaidMission.Hunt);
            var r = h.State.Raid;
            r.Commander.ApplyDamage(999, "test");
            for (int i = 1; i < r.Plan.TurnLimit; i++) h.Simulation.EndActiveTurn();
            Assert.AreEqual(1, r.TurnsLeft);
            for (int i = 0; i < r.Count - 1; i++) r.Impact(r.Point(i), 0, 1, BattleTeamId.Player);
            var final = r.Point(r.Count - 1);
            var shot = h.Simulation.TryFire(new AimState(final + Vector2.down * 2, Vector2.up, 18, true));
            Assert.AreEqual(BattleFireOutcome.Fired, shot.Outcome);
            for (int i = 0; i < 200 && !h.Simulation.Result.IsFinished; i++) h.Simulation.Tick(1f / 60);
            Assert.AreEqual(BattleTeamId.Player, h.Simulation.Result.WinningTeam);
        }

        [Test]
        public void RaidTransferDoesNotSpendAResponse()
        {
            var transfer=CreateWeapon("weapon.turn-transfer",WeaponRole.DefensiveTool,damage:0,ammo:1);
            var h=CreateHarness(transfer,secondPlayerPosition:new Vector2(-5,0));
            var r=RaidObjective.Create(h.State,h.Terrain.Grid,new RaidPlan(RaidMission.Hunt));
            var before=h.State.Turn;
            Assert.AreEqual(BattleFireOutcome.UtilityUsed,h.Simulation.TryFire(NoAim).Outcome);
            Assert.AreEqual(BattleFireOutcome.UtilityUsed,h.Simulation.TryFire(NoAim).Outcome);
            Assert.AreNotEqual(before.ActiveUnitId,h.State.Turn.ActiveUnitId);
            Assert.AreEqual(before.TurnNumber,h.State.Turn.TurnNumber);
            Assert.AreEqual(r.Plan.TurnLimit,r.TurnsLeft);
        }
    }
}
