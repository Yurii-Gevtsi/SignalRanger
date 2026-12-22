using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode.Gameplay
{
    public sealed partial class BattleSimulationTests
    {
        private const string ToxicPlayer = "player.test.01";

        private static Harness ToxicBattle()
        {
            var h = CreateHarness(CreateWeapon("weapon.heal", WeaponRole.DefensiveTool, damage: 34, ammo: 1));
            SettleUnits(h);
            h.Simulation.EnableToxicRain();
            return h;
        }

        private static void RainRound(BattleSimulation sim)
        {
            sim.EndActiveTurn();
            sim.EndActiveTurn();
        }

        private static void CrossPool(BattleSimulation sim, int dir)
        {
            sim.Walk(dir,0);
            for (int i=0;i<54;i++) sim.Tick(1f/60);
            sim.Walk(0,0);
        }

        [Test]
        public void ToxicRain_ForecastDirectHitThreePersonalTicksAndQuietRounds()
        {
            var h = ToxicBattle();
            var sim = h.Simulation;
            var player = h.State.GetUnit(ToxicPlayer);
            sim.EnableFireRain();
            sim.EnableFrostFront();
            Assert.Null(sim.Front);
            Assert.True(sim.Rain.Toxic && sim.Rain.Warning && sim.OnRain(ToxicPlayer));
            Assert.True(h.Terrain.Grid.TryFindSurfaceBelow(-3,0,3,out var before));
            sim.EndActiveTurn();
            Assert.AreEqual(100,player.Health);
            sim.EndActiveTurn();
            Assert.AreEqual(97,player.Health);
            CrossPool(sim,-1);
            Assert.False(sim.OnRain(ToxicPlayer));
            Assert.AreEqual(97,player.Health);
            for (int i=1;i<=3;i++)
            {
                sim.EndActiveTurn();
                Assert.AreEqual(97-3*i,player.Health);
                Assert.AreEqual(i<3,sim.IsUnitPoisoned(ToxicPlayer));
                sim.EndActiveTurn();
                Assert.AreEqual(97-3*i,player.Health);
                Assert.AreEqual(i>=2,sim.Rain.Quiet);
            }
            RainRound(sim);
            Assert.True(sim.Rain.Warning);
            Assert.True(h.Terrain.Grid.TryFindSurfaceBelow(-3,0,3,out var after));
            Assert.AreEqual(before,after);
        }

        [Test]
        public void ToxicRain_ReturnRefreshesWithoutDamageAndStandingKeepsThreeTicks()
        {
            var h = ToxicBattle();
            var sim = h.Simulation;
            var player = h.State.GetUnit(ToxicPlayer);
            CrossPool(sim,-1);
            RainRound(sim);
            Assert.False(sim.IsUnitPoisoned(ToxicPlayer));
            CrossPool(sim,1);
            Assert.True(sim.IsUnitPoisoned(ToxicPlayer));
            CrossPool(sim,-1);
            CrossPool(sim,1);
            Assert.AreEqual(100,player.Health);
            RainRound(sim);
            RainRound(sim);
            Assert.True(sim.Rain.Quiet);
            Assert.AreEqual(94,player.Health);
            RainRound(sim);
            RainRound(sim);
            Assert.True(sim.IsUnitPoisoned(ToxicPlayer));
            sim.EndActiveTurn();
            Assert.AreEqual(85,player.Health);
            Assert.False(sim.IsUnitPoisoned(ToxicPlayer));
        }

        [Test]
        public void ToxicRain_RoofAndDestroyedSupport()
        {
            var h = ToxicBattle();
            h.Terrain.StampSolidRect(new Vector2(-3,2),new Vector2(3,.3f));
            RainRound(h.Simulation);
            Assert.AreEqual(100,h.State.GetUnit(ToxicPlayer).Health);
            Assert.False(h.Simulation.IsUnitPoisoned(ToxicPlayer));
            Assert.True(h.Simulation.Rain.Contains(new Vector2(-3,2.15f)));
            h.Terrain.ApplyCrater(new Vector2(-3,2),1);
            h.Simulation.Tick(.05f);
            Assert.False(h.Simulation.Rain.Contains(new Vector2(-3,2.15f)));
            Assert.False(h.Simulation.OnRain(ToxicPlayer));
        }

        [Test]
        public void ToxicRain_RepairOnCleanGroundClearsPoison()
        {
            var h = ToxicBattle();
            RainRound(h.Simulation);
            CrossPool(h.Simulation,-1);
            Assert.True(h.Simulation.IsUnitPoisoned(ToxicPlayer));
            Assert.AreEqual(BattleFireOutcome.UtilityUsed,h.Simulation.TryFire(new AimState(Vector2.zero,Vector2.zero,0,false)).Outcome);
            Assert.False(h.Simulation.IsUnitPoisoned(ToxicPlayer));
            RainRound(h.Simulation);
            Assert.AreEqual(100,h.State.GetUnit(ToxicPlayer).Health);
        }

        [Test]
        public void ToxicRain_BotCannotWalkThroughActivePoolToDryGround()
        {
            var h = ToxicBattle();
            var player = h.State.GetUnit(ToxicPlayer);
            CrossPool(h.Simulation,-1);
            RainRound(h.Simulation);
            var scanner = new Game.Gameplay.Battle.AI.Movement.WalkReachabilityScanner(
                h.Terrain.Grid,h.Motors[ToxicPlayer].Profile,-6);
            var choices = new System.Collections.Generic.List<Vector2>();
            scanner.ScanReachable(player.Position,4,.25f,choices);
            Assert.True(choices.Exists(p => p.x > -2));
            scanner.ScanReachable(player.Position,4,.25f,choices,h.Simulation.Rain);
            Assert.False(choices.Exists(p => p.x > -4));
            Assert.True(choices.Exists(p => p.x < player.Position.x-.4f));
        }

        [Test]
        public void ToxicRain_WeaponAndWeatherTakeOneStrongerDoseWithIndependentExpiry()
        {
            var h = CreateHarness(CreateWeapon("weapon.toxic",WeaponRole.DirectProjectile,48,2.5f,gravityScale:0));
            SettleUnits(h);
            var sim = h.Simulation;
            var unit = h.State.GetUnit(ToxicPlayer);
            sim.EnableToxicRain();
            RainRound(sim);
            Assert.AreEqual(97,unit.Health);
            CrossPool(sim,-1);
            Assert.False(sim.OnRain(ToxicPlayer));
            Assert.AreEqual(BattleFireOutcome.Fired,sim.TryFire(new AimState(unit.Position,Vector2.down,10,true)).Outcome);
            for (int i=0;i<120 && unit.Health==97;i++) sim.Tick(1f/120);
            int afterHit = unit.Health;
            int tick = Mathf.RoundToInt((97-afterHit)*.2f);
            Assert.Greater(tick,3);
            RainRound(sim);
            Assert.AreEqual(afterHit-tick,unit.Health);
            RainRound(sim);
            Assert.AreEqual(afterHit-tick*2,unit.Health);
            sim.EndActiveTurn();
            Assert.AreEqual(afterHit-tick*2-3,unit.Health);
            Assert.False(sim.IsUnitPoisoned(ToxicPlayer));
        }

        [Test]
        public void ToxicRain_IncendiaryHitRemovesThePoolWithoutCuringTheFighter()
        {
            var h = CreateFireHarness(damage: 5);
            SettleUnits(h);
            var sim = h.Simulation;
            sim.EnableToxicRain();
            RainRound(sim);
            var unit = h.State.GetUnit(ToxicPlayer);
            var ground = new Vector2(-3,-1);
            Assert.True(sim.Rain.Contains(ground));
            Assert.AreEqual(BattleFireOutcome.Fired,sim.TryFire(new AimState(unit.Position,Vector2.down,10,true)).Outcome);
            for (int i=0;i<120 && sim.Rain.Contains(ground);i++) sim.Tick(1f/60);
            Assert.False(sim.Rain.Contains(ground));
            Assert.True(sim.IsUnitPoisoned(ToxicPlayer));
        }

        [Test]
        public void ToxicRain_FatalStatusAndExclusiveWind()
        {
            var h = ToxicBattle();
            h.State.GetUnit(ToxicPlayer).ApplyDamage(94,"test");
            RainRound(h.Simulation);
            Assert.False(h.Simulation.Result.IsFinished);
            h.Simulation.EndActiveTurn();
            Assert.AreEqual(BattleTeamId.Opponent,h.Simulation.Result.WinningTeam);
            var windy = CreateHarness(CreateWeapon("weapon.test.arc"));
            windy.State.ConfigureWind(123,1);
            windy.Simulation.EnableToxicRain();
            Assert.Null(windy.Simulation.Rain);
        }
    }
}
