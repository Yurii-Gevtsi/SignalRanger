using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode.Gameplay
{
    public sealed partial class BattleSimulationTests
    {
        private static Harness RainBattle()
        {
            var h = CreateHarness(CreateWeapon("weapon.test.arc"));
            SettleUnits(h);
            h.Simulation.EnableFireRain();
            return h;
        }

        [Test]
        public void FireRain_EachReturnInOneTurnAndEndingInFire()
        {
            var h = RainBattle();
            var sim = h.Simulation;
            var player = h.State.GetUnit("player.test.01");
            void Walk(int direction)
            {
                sim.Walk(direction, 0);
                for (int i = 0; i < 54; i++) sim.Tick(1f / 60);
                sim.Walk(0, 0);
            }
            Walk(-1);
            sim.EndActiveTurn();
            sim.EndActiveTurn();
            Assert.AreEqual(100, player.Health);
            Walk(1);
            Assert.AreEqual(94, player.Health);
            Walk(-1);
            Assert.AreEqual(94, player.Health);
            Walk(1);
            Assert.AreEqual(88, player.Health);
            sim.EndActiveTurn();
            Assert.AreEqual(82, player.Health);
        }

        [Test]
        public void FireRain_SlowErosionDoesNotRetriggerOrPersist()
        {
            var h = RainBattle();
            var sim = h.Simulation;
            var player = h.State.GetUnit("player.test.01");
            float Ground()
            {
                Assert.True(h.Terrain.Grid.TryFindSurfaceBelow(-3, 0, 3, out var y));
                return y;
            }
            void Round()
            {
                for (int i = 0; i < 2; i++)
                {
                    sim.EndActiveTurn();
                    for (int k = 0; k < 30; k++) sim.Tick(1f / 60);
                }
            }
            var original = Ground();
            Round();
            Assert.AreEqual(original, Ground());
            Round();
            var first = Ground();
            Assert.Less(first, original);
            Assert.AreEqual(88, player.Health);
            Round();
            Assert.Less(Ground(), first);
            Assert.Less(original - Ground(), .23f);
            Assert.AreEqual(82, player.Health);
            Assert.True(sim.Rain.Warning);
            Assert.False(sim.OnRain(player.UnitId));
        }

        [Test]
        public void FireRain_OverheadCoverAndLostFloorProtectTheFighter()
        {
            var h = RainBattle();
            h.Terrain.StampSolidRect(new Vector2(-3, 2), new Vector2(3, .3f));
            h.Simulation.EndActiveTurn();
            h.Simulation.EndActiveTurn();
            Assert.AreEqual(100, h.State.GetUnit("player.test.01").Health);
            Assert.False(h.Simulation.OnRain("player.test.01"));
            Assert.True(h.Simulation.Rain.Contains(new Vector2(-3,2.15f)));
            h.Terrain.ApplyCrater(new Vector2(-3,2),1);
            h.Simulation.Tick(.05f);
            Assert.False(h.Simulation.Rain.Contains(new Vector2(-3,2.15f)));
            Assert.False(h.Simulation.OnRain("player.test.01"));
        }

        [Test]
        public void FireRain_CryoImpactBreaksContact()
        {
            var h = CreateHarness(CreateWeapon("weapon.freeze"), playerMaxHealth: 1000);
            SettleUnits(h);
            var sim = h.Simulation;
            var player = h.State.GetUnit("player.test.01");
            sim.EnableFireRain();
            sim.EndActiveTurn();
            sim.EndActiveTurn();
            Assert.True(sim.OnRain(player.UnitId));
            Assert.AreEqual(BattleFireOutcome.Fired, sim.TryFire(new AimState(player.Position, Vector2.down, 10, true)).Outcome);
            for (int i = 0; i < 60; i++) sim.Tick(1f / 60);
            Assert.False(sim.Rain.Contains(new Vector2(-3,-1)));
        }

        [Test]
        public void FireRain_ExclusiveAndLethalAtIgnition()
        {
            var h = RainBattle();
            h.Simulation.EnableFrostFront();
            Assert.Null(h.Simulation.Front);
            h.State.GetUnit("player.test.01").ApplyDamage(94, "test");
            h.Simulation.EndActiveTurn();
            h.Simulation.EndActiveTurn();
            Assert.AreEqual(BattleTeamId.Opponent, h.Simulation.Result.WinningTeam);
            var calm = CreateHarness(CreateWeapon("weapon.test.arc"));
            Assert.Null(calm.Simulation.Rain);
            calm.State.ConfigureWind(123, 1);
            calm.Simulation.EnableFireRain();
            Assert.Null(calm.Simulation.Rain);
        }

        [Test]
        public void FireRain_WarnsThenBurnsOnlyOnceOnIgnition()
        {
            var h = RainBattle();
            var player = h.State.GetUnit("player.test.01");
            h.Simulation.EndActiveTurn();
            Assert.AreEqual(100, player.Health);
            h.Simulation.EndActiveTurn();
            Assert.AreEqual(94, player.Health);
            for (int i = 0; i < 120; i++) h.Simulation.Tick(1f / 60);
            Assert.AreEqual(94, player.Health);
        }
    }
}
