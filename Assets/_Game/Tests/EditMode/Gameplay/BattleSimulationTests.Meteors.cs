using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Terrain;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode.Gameplay
{
    public sealed partial class BattleSimulationTests
    {
        private static Harness MeteorBattle(int seed = 0)
        {
            var h = CreateHarness(CreateWeapon("weapon.test.arc"));
            SettleUnits(h);
            h.Simulation.EnableMeteorShower(seed);
            return h;
        }

        private static void FinishShower(BattleSimulation sim)
        {
            for (int i = 0; i < 360 && sim.Meteors.Resolving; i++) sim.Tick(1f/60);
            Assert.False(sim.Meteors.Resolving, "All falls should settle");
        }

        [Test]
        public void Meteors_PreviewMatchesWideCraterAndCooldown()
        {
            var h = MeteorBattle();
            var sim = h.Simulation;
            var sky = sim.Meteors;
            Assert.That(sky.Paths.Count, Is.InRange(2,4));
            Assert.AreEqual(2, sky.Remaining);
            var path = sky.Paths[0];
            var point = path.Point;
            float r = path.Radius;
            Assert.AreEqual((1 + 2 * path.Size)*.34f, r, .001f);
            var inner = point + Vector2.down * (r - .1f);
            var outer = point + Vector2.down * (r + .1f);
            sim.EndActiveTurn();
            Assert.AreEqual(1, sky.Remaining);
            Assert.True(h.Terrain.Grid.IsSolidWorld(inner));
            sim.EndActiveTurn();
            Assert.True(sky.Resolving);
            Assert.False(sim.CanUseMovement());
            sim.Tick(.08f);
            Assert.AreEqual(2, h.State.Turn.TurnNumber);
            Assert.True(h.Terrain.Grid.IsSolidWorld(inner));
            FinishShower(sim);
            Assert.False(h.Terrain.Grid.IsSolidWorld(inner));
            Assert.True(h.Terrain.Grid.IsSolidWorld(outer));
            Assert.AreEqual(3,h.State.Turn.TurnNumber);
            Assert.AreEqual(4,sky.Remaining);
            for (int i = 0; i < 4; i++) { Assert.False(sky.Warning); sim.EndActiveTurn(); }
            Assert.True(sky.Warning);
            Assert.AreEqual(2,sky.Remaining);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Meteors_RoofInterceptsUnlessDestroyedOnLastAction(bool breach)
        {
            var h = MeteorBattle();
            var sim = h.Simulation;
            var sky = sim.Meteors;
            var path = sky.Paths[0];
            var floor = path.Point;
            var roof = floor - sky.Direction * (4 / -sky.Direction.y);
            h.Terrain.StampSolidRect(roof,new Vector2(2.2f,.25f),TerrainMaterial.Titanium);
            sim.Tick(.08f);
            Assert.Greater(path.Point.y, floor.y+3.8f);
            sim.EndActiveTurn();
            if (breach) h.Terrain.ApplyCrater(roof, .65f);
            // No intervening display update before the second turn ends.
            sim.EndActiveTurn();
            Assert.True(sky.Resolving);
            FinishShower(sim);
            Assert.True(path.Landed);
            Assert.AreEqual(breach, !h.Terrain.Grid.IsSolidWorld(floor - Vector2.up*.35f));
            Assert.AreEqual(3,h.State.Turn.TurnNumber);
            Assert.AreEqual(breach, Vector2.Distance(path.Point,floor)<.1f);
        }

        [Test]
        public void Meteors_RepeatedForecastHasParallelSeparatedPathsAndBoundedDamage()
        {
            bool hit = false, vertical = false, left = false, right = false;
            for (int seed=0;seed<12;seed++)
            {
                var h = MeteorBattle(seed);
                var sky = h.Simulation.Meteors;
                vertical |= sky.Direction.x == 0;
                left |= sky.Direction.x < 0;
                right |= sky.Direction.x > 0;
                int large = 0;
                for (int i=0;i<sky.Paths.Count;i++)
                {
                    var p = sky.Paths[i];
                    if (p.Size == 3) large++;
                    for (int j=0; j<i; j++)
                        Assert.Greater(Vector2.Distance(p.Point,sky.Paths[j].Point),p.Radius + sky.Paths[j].Radius);
                }
                Assert.LessOrEqual(large,1);
                h.Simulation.EndActiveTurn();
                h.Simulation.EndActiveTurn();
                FinishShower(h.Simulation);
                foreach (var team in h.State.Teams)
                foreach (var unit in team.Units)
                {
                    Assert.GreaterOrEqual(unit.Health,85);
                    hit |= unit.Health < 100;
                }
            }
            Assert.True(hit && vertical && left && right);
        }

        [Test]
        public void Meteors_ExclusiveWithRainFrostAndWind()
        {
            var h = MeteorBattle();
            h.Simulation.EnableFrostFront();
            h.Simulation.EnableFireRain();
            Assert.Null(h.Simulation.Front);
            Assert.Null(h.Simulation.Rain);
            var other = CreateHarness(CreateWeapon("weapon.test.arc"));
            Assert.Null(other.Simulation.Meteors);
            other.State.ConfigureWind(3,1);
            other.Simulation.EnableMeteorShower(0);
            Assert.Null(other.Simulation.Meteors);
        }
    }
}
