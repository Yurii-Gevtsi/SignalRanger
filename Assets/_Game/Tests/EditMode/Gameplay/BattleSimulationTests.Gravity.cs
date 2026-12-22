using Game.Gameplay.Battle.AI.Ballistics;
using Game.Gameplay.Battle.AI.Movement;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode.Gameplay
{
    public sealed partial class BattleSimulationTests
    {
        [Test]
        public void Gravity_RoundCycleAndTeamTransfer()
        {
            var h = CreateHarness(CreateWeapon("weapon.test.arc"), secondPlayerPosition: new Vector2(-6,0));
            SettleUnits(h);
            h.Simulation.EnableGravity(0);
            Assert.True(new TurnService().TransferTurn(h.State, "player.test.02"));
            foreach (var scale in new[] { .65f, .65f, 1f, 1f, 1.4f, 1.4f, 1f, 1f, .65f })
            {
                Assert.AreEqual(scale, h.State.Gravity.Scale);
                h.Simulation.EndActiveTurn();
            }
        }

        [Test]
        public void Gravity_WaitsForLandingAndKeepsOldImpulse()
        {
            var h = CreateHarness(CreateWeapon("weapon.test.arc"));
            SettleUnits(h);
            h.Simulation.EnableGravity(2);
            h.Simulation.EndActiveTurn();
            var motor = h.Motors[h.State.Turn.ActiveUnitId];
            motor.AddImpulse(new Vector2(-2,4));
            h.Simulation.EndActiveTurn();
            h.Simulation.Tick(1f/120);
            Assert.AreEqual(2,h.State.Turn.TurnNumber);
            Assert.AreEqual(4-8.6f*1.4f/120,motor.Velocity.y,.001f);
            Assert.False(h.Simulation.CanUseMovement());
            SettleUnits(h);
            Assert.AreEqual(3,h.State.Turn.TurnNumber);
            Assert.AreEqual(1f,h.State.Gravity.Scale);
            Assert.True(h.Simulation.CanUseMovement());
        }

        [TestCase(0,.65f)]
        [TestCase(1,1f)]
        [TestCase(2,1.4f)]
        public void Gravity_RealFlightMatchesPreviewAndBot(int phase, float scale)
        {
            const float dt = 1f / 120f;
            foreach (var weight in new[] { 1.1f, 0f })
            {
                var weapon = CreateWeapon("weapon.test.arc",gravityScale: weight);
                var h = CreateHarness(weapon);
                SettleUnits(h);
                var g = Physics2D.gravity;
                var probe = new TrajectoryProbe(h.Terrain.Grid,g,dt,BattleSimulation.ProjectileSubStepLength,-6f,
                    gravity: h.State.Gravity);
                h.Simulation.EnableGravity((uint)phase);
                var aim = new AimState(new Vector2(-3,0),new Vector2(1,1).normalized,10,true);
                Assert.AreEqual(BattleFireOutcome.Fired,h.Simulation.TryFire(aim).Outcome);
                var projectile = h.Simulation.Projectiles[0];
                var start = projectile.Position;
                var launch = projectile.Velocity;
                for (int i = 0; i < 48; i++) h.Simulation.Tick(dt);
                var expected = start + launch * (48*dt) + g * (scale*weight*dt*dt*48*49*.5f);
                var preview = BattleWind.PreviewPoint(start,launch,h.Simulation.ProjectileGravity*weight,48*dt,dt);
                var report = probe.Simulate(start,launch,weight,weapon.ProjectileRadius,48.5f*dt,
                    TrajectoryObstacles.TerrainOnly(Vector2.zero),weapon);
                Assert.Less(Vector2.Distance(expected,projectile.Position),.001f);
                Assert.Less(Vector2.Distance(preview,projectile.Position),.001f);
                Assert.Less(Vector2.Distance(report.EndPoint,projectile.Position),.001f);
                Assert.AreEqual(g,Physics2D.gravity);
            }
        }

        [Test]
        public void Gravity_JumpsAndKnockbackUseSameLaunchAndBotLanding()
        {
            float previousHeight = float.MaxValue, previousRange = float.MaxValue, previousTime = float.MaxValue;
            float previousThrow = float.MaxValue;
            Vector2? launch = null;
            float? walk = null;
            foreach (uint phase in new uint[] {0,1,2})
            {
                var actor = CreateArchetype("player");
                var h = CreateHarness(CreateWeapon("weapon.test.arc"),jumpTestArchetype: actor);
                SettleUnits(h);
                var sim = h.Simulation;
                var motor = h.Motors[h.State.Turn.ActiveUnitId];
                var probe = new JumpCandidateGenerator(h.Terrain.Grid,motor.Profile,actor,-6,h.State.Gravity);
                sim.EnableGravity(phase,true);
                var start = motor.Position;
                Assert.True(probe.TryJumpLanding(start,1,out var predicted));
                Assert.AreEqual(BattleJumpOutcome.Jumped,sim.TryStartJump(1));
                launch ??= motor.Velocity;
                Assert.AreEqual(launch.Value,motor.Velocity);
                float height = 0;
                int ticks = 0;
                while (!motor.IsStable && ticks++ < 400)
                {
                    sim.Tick(1f/120);
                    height = Mathf.Max(height,motor.Position.y-start.y);
                }
                Assert.True(motor.IsStable);
                Assert.Less(Vector2.Distance(predicted,motor.Position),.01f);
                Assert.Less(height,previousHeight);
                Assert.Less(motor.Position.x-start.x,previousRange);
                Assert.Less(ticks,previousTime);
                previousHeight = height;
                previousRange = motor.Position.x-start.x;
                previousTime = ticks;
                float x = motor.Position.x;
                sim.Walk(1,0);
                sim.Tick(.08f);
                sim.Walk(0,0);
                walk ??= motor.Position.x-x;
                Assert.Greater(walk.Value,0);
                Assert.AreEqual(walk.Value,motor.Position.x-x,.005f);
                x = motor.Position.x;
                motor.AddImpulse(new Vector2(-2,4));
                SettleUnits(h);
                Assert.Less(x-motor.Position.x,previousThrow);
                previousThrow = x-motor.Position.x;
                sim.EndActiveTurn();
                sim.EndActiveTurn();
                Assert.AreEqual(phase == 0 ? .65f : phase == 1 ? 1 : 1.4f,h.State.Gravity.Scale);
            }
        }

        [Test]
        public void Gravity_ExclusiveWeather()
        {
            var h = CreateHarness(CreateWeapon("weapon.test.arc"));
            h.Simulation.EnableGravity(0);
            h.Simulation.EnableFrostFront();
            h.Simulation.EnableFireRain();
            h.Simulation.EnableMeteorShower(1);
            h.State.ConfigureWind(5,1);
            Assert.Null(h.Simulation.Front);
            Assert.Null(h.Simulation.Rain);
            Assert.Null(h.Simulation.Meteors);
            Assert.Null(h.State.Wind);
            var clear = CreateHarness(CreateWeapon("weapon.test.arc"));
            clear.State.ConfigureWind(7,1);
            clear.Simulation.EnableGravity(2);
            Assert.False(clear.State.Gravity.Active);
            Assert.AreEqual(1f,clear.State.Gravity.Scale);
        }
    }
}
