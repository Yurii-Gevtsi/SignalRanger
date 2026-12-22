using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Domain;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode.Gameplay
{
    public sealed partial class BattleSimulationTests
    {
        [TestCase(-1, 1, -1)]
        [TestCase(1, -1, 1)]
        [TestCase(1, 1, 0)]
        [TestCase(-1, -1, 0)]
        public void Species_JumpUsesTakeoffFacingForSomersault(int facing, int direction, int expected)
        {
            var battle = CreateHarness(CreateWeapon("weapon.test"));
            var unit = battle.State.GetUnit("player.test.01");
            var motor = battle.Motors[unit.UnitId];
            unit.SetFacing(facing);
            Assert.AreEqual(BattleJumpOutcome.Jumped, battle.Simulation.TryStartJump(direction));
            Assert.AreEqual(expected, motor.BackflipStartFacing);
            TickMany(battle.Simulation, 12, 1f / 120f);
            Assert.That(motor.JumpProgress, Is.InRange(.001f, .99f));
            TickMany(battle.Simulation, 240, 1f / 120f);
            Assert.That(motor.IsJumping, Is.False);
            Assert.AreEqual(0, motor.BackflipStartFacing);
            Assert.AreEqual(direction, unit.FacingDirectionX);
        }

        [Test]
        public void DungeonEnemy_SwordSweepsHalfCircleFromAboveAndBehindToBelowAndAhead()
        {
            var lifted = Game.Core.RoundFighterRig.SwordPose.Sample(.275f, .5f,
                windupPose: Game.Core.RoundFighterRig.SwordPose.EnemyOverhead);
            var finish = Game.Core.RoundFighterRig.SwordPose.Sample(.74f, .5f,
                windupPose: Game.Core.RoundFighterRig.SwordPose.EnemyOverhead);
            Assert.That(lifted.Heading - finish.Heading, Is.EqualTo(180f).Within(.01f));
            Assert.Less(lifted.Hand.x, 0);
            Assert.Greater(finish.Hand.x, 0);
            Assert.Greater(lifted.Hand.y, finish.Hand.y);
        }

        [TestCase(.48f, -.177f)]
        [TestCase(.395f, -.177f)]
        [TestCase(.51f, .19f)]
        public void FighterSword_WindsUpAtTheCenterBeforeReachingForward(float contact, float readyX)
        {
            var lifted = Game.Core.RoundFighterRig.SwordPose.Sample(contact * .55f, contact, readyX);
            Assert.That(lifted.Hand.x, Is.EqualTo(0f).Within(.01f));
            Assert.That(lifted.Hand.y, Is.EqualTo(.31f).Within(.001f));
            Assert.That(lifted.Heading, Is.EqualTo(120f).Within(.01f));
            var hit = Game.Core.RoundFighterRig.SwordPose.Sample(contact, contact, readyX);
            Assert.That(hit.Hand.x, Is.InRange(.08f, .17f));
            var end = contact + (1f - contact) * .48f;
            for (int frame = 0; frame <= 100; frame++)
            {
                float progress = Mathf.Lerp(contact * .55f, end, frame / 100f);
                var pose = Game.Core.RoundFighterRig.SwordPose.Sample(progress, contact, readyX);
                Assert.That(pose.Hand.x, Is.InRange(0f, .17f), "Forward reach during the cut");
            }
            var finish = Game.Core.RoundFighterRig.SwordPose.Sample(end, contact, readyX);
            Assert.That(finish.Heading, Is.EqualTo(-70f).Within(.01f));
            Assert.That(finish.Hand.x, Is.InRange(0f, hit.Hand.x));
            Assert.That(finish.Hand.y, Is.EqualTo(.49f).Within(.001f));
            var middle = Game.Core.RoundFighterRig.SwordPose.Sample((contact * .55f + end) * .5f, contact, readyX);
            Assert.That(middle.Heading, Is.EqualTo(25f).Within(.01f));
            var restored = Game.Core.RoundFighterRig.SwordPose.Sample(1f, contact, readyX);
            Assert.That(restored.Hand.x, Is.EqualTo(readyX).Within(.001f));
        }

        [TestCase("golem", 0f, 115, 23)]
        [TestCase("raccoon", 0f, 100, 25)]
        [TestCase("raccoon", 3f, 100, 4)]
        [TestCase("alien", 3f, 100, 7)]
        public void Species_RadialDamageAndBaseHealth(string race, float x, int health, int damage)
        {
            var target = new BattleUnitState("target", BattleTeamId.Player, new Vector2(x,0), 100, 1, race);
            Assert.AreEqual(health, target.Health);
            DamageResolver.ResolveRadialDamage(new[]{target}, Vector2.zero, "other", "blast", new RadialDamageSettings(25,4,1));
            Assert.AreEqual(health-damage, target.Health);
        }

        [Test]
        public void Species_RobotHasOneExtraJumpPerTurn()
        {
            var battle = CreateHarness(CreateWeapon("weapon.impulse"), playerSpecies:"robot");
            Assert.AreEqual(BattleJumpOutcome.Jumped, battle.Simulation.TryStartJump(1));
            Assert.AreEqual(BattleJumpOutcome.Jumped, battle.Simulation.TryStartJump(-1));
            Assert.AreNotEqual(BattleJumpOutcome.Jumped, battle.Simulation.TryStartJump(1));
        }

        [TestCase(32,37)]
        [TestCase(48,50)]
        [TestCase(60,60)]
        public void Species_AlienRegeneratesOnOwnTurn(int before, int after)
        {
            var battle = CreateHarness(CreateWeapon("weapon.impulse"),playerSpecies:"alien");
            var unit = battle.State.GetTeam(BattleTeamId.Player).Units[0];
            unit.ApplyDamage(unit.MaxHealth-before,"test");
            battle.Simulation.EndActiveTurn();
            Assert.AreEqual(before,unit.Health);
            battle.Simulation.EndActiveTurn();
            Assert.AreEqual(after,unit.Health);
        }

        [Test]
        public void Species_AlienCannotRegenerateThroughPoison()
        {
            var h = CreateHarness(CreateWeapon("weapon.test"), playerSpecies: "alien");
            SettleUnits(h);
            var player = h.State.GetUnit(ToxicPlayer);
            player.ApplyDamage(70,"test");
            h.Simulation.EnableToxicRain();
            RainRound(h.Simulation);
            Assert.IsTrue(h.Simulation.IsUnitPoisoned(ToxicPlayer));
            Assert.AreEqual(27, player.Health);
        }

        [Test]
        public void Species_DragonDoubleJumpGlidesUprightAndCanLiftAgain()
        {
            var battle = CreateHarness(CreateWeapon("weapon.test"), playerSpecies: "dragon");
            var motor = battle.Motors["player.test.01"];
            battle.State.GetUnit("player.test.01").SetFacing(-1);
            Assert.AreEqual(BattleJumpOutcome.Jumped, battle.Simulation.TryStartJump(1));
            Assert.AreEqual(0, motor.BackflipStartFacing);
            TickMany(battle.Simulation, 20, 1f / 120f);
            Assert.IsFalse(battle.Simulation.DragonGliding);
            Assert.AreEqual(BattleJumpOutcome.Jumped, battle.Simulation.TryStartJump(1));
            Assert.IsTrue(battle.Simulation.DragonGliding);
            for (int tick = 0; tick < 240 && motor.Velocity.y >= 0f; tick++)
                battle.Simulation.Tick(1f / 120f);
            Assert.IsTrue(battle.Simulation.DragonGliding);
            Assert.That(motor.Velocity.y, Is.Negative);
            var height = motor.Position.y;
            Assert.IsTrue(battle.Simulation.ControlDragonFlight(1));
            TickMany(battle.Simulation, 15, 1f / 120f);
            Assert.That(motor.Position.y, Is.GreaterThan(height + .08f));
            Assert.IsFalse(battle.Simulation.ControlDragonFlight(1));
            battle.Simulation.ControlDragonFlight(-1);
            for (int tick = 0; tick < 960 && !motor.IsStable; tick++)
                battle.Simulation.Tick(1f / 120f);
            Assert.IsTrue(motor.IsStable, $"Expected landing at {motor.Position} with velocity {motor.Velocity}");
            Assert.IsFalse(battle.Simulation.DragonGliding);
        }

        [Test]
        public void Species_ClimbGainsHeightAtSolidWallAndReleases()
        {
            var battle = CreateHarness(CreateWeapon("weapon.test"), playerSpecies: "alien");
            battle.Terrain.StampSolidRect(new Vector2(-2.30f, 1.4f), new Vector2(.38f, 4.8f));
            var unit = battle.State.GetUnit("player.test.01");
            battle.Simulation.TryStartJump(1);
            TickMany(battle.Simulation, 65, 1f / 120f);
            var aboveFloor = unit.Position.y;
            Assert.That(aboveFloor, Is.GreaterThan(.35f));
            battle.Simulation.ReleaseSpeciesJump();
            battle.Simulation.Walk(0, 0);
            TickMany(battle.Simulation, 140, 1f / 120f);
            Assert.That(unit.Position.y, Is.LessThan(aboveFloor - .3f));
        }

        [Test]
        public void Species_GroundedDragonLeavesLimitedTrailThatBurnsAnOpponent()
        {
            var battle = CreateHarness(CreateWeapon("weapon.test"), playerSpecies: "dragon");
            for (int i = 0; i < 160; i++)
            {
                battle.Simulation.Walk(1, 1f / 120f);
                battle.Simulation.Tick(1f / 120f);
            }
            Assert.That(battle.Simulation.Embers.Count, Is.InRange(4,12));
            var oldest = battle.Simulation.Embers[0].Id;
            for (int leg = 0; leg < 4; leg++)
            {
                battle.Simulation.Walk(leg % 2 == 0 ? -1 : 1, 0f);
                TickMany(battle.Simulation, 160, 1f / 120f);
            }
            Assert.AreEqual(12, battle.Simulation.Embers.Count);
            var ember = battle.Simulation.Embers[0];
            Assert.That(ember.Id, Is.GreaterThan(oldest));
            var opponent = battle.State.GetUnit("opponent.test.01");
            var footHeight = battle.Motors[opponent.UnitId].Profile.HalfHeight + battle.Terrain.Grid.CellSize.y;
            PlaceDroidAt(battle, opponent.UnitId, ember.Position + Vector2.up * footHeight);
            battle.Simulation.EndActiveTurn();
            TickMany(battle.Simulation, 15, 1f / 120f);
            Assert.That(opponent.Health, Is.EqualTo(95));
        }

        [Test]
        public void Species_RobotEntryCostsTurnAndReentryWorksAfterStartingInside()
        {
            var battle = CreateHarness(CreateWeapon("weapon.impulse"), opponentSpecies:"robot");
            var player = battle.State.GetTeam(BattleTeamId.Player).Units[0];
            var robot = battle.State.GetTeam(BattleTeamId.Opponent).Units[0];
            PlaceDroidAt(battle,robot.UnitId,player.Position+Vector2.right);
            battle.Simulation.Tick(.02f);
            Assert.AreEqual(92,player.Health);
            Assert.AreEqual(robot.UnitId, battle.State.Turn.ActiveUnitId);
            battle.Simulation.EndActiveTurn();
            Assert.AreEqual(84,player.Health, "Robot ended its own turn nearby");
            battle.Simulation.Tick(.02f);
            Assert.AreEqual(player.UnitId, battle.State.Turn.ActiveUnitId);
            Assert.AreEqual(84,player.Health);
            PlaceDroidAt(battle, player.UnitId, robot.Position - Vector2.right * 2.6f);
            battle.Simulation.Tick(.02f);
            PlaceDroidAt(battle, player.UnitId, robot.Position - Vector2.right * 2.4f);
            battle.Simulation.Tick(.02f);
            Assert.AreEqual(76,player.Health);
            Assert.AreEqual(robot.UnitId, battle.State.Turn.ActiveUnitId);
        }

        [Test]
        public void Species_EndInsideFieldAndBlockedSight()
        {
            var battle = CreateHarness(CreateWeapon("weapon.test"), playerMaxHealth: 150, opponentSpecies:"robot");
            var player = battle.State.GetUnit("player.test.01");
            var robot = battle.State.GetUnit("opponent.test.01");
            battle.Simulation.EndActiveTurn();
            PlaceDroidAt(battle,robot.UnitId,player.Position+Vector2.right*2);
            battle.Simulation.Tick(.02f);
            Assert.AreEqual(150,player.Health, "Approaching does not steal the enemy turn");
            battle.Simulation.EndActiveTurn();
            Assert.AreEqual(138,player.Health);
            battle.Simulation.AdvancePlayerTurnClock(35);
            Assert.AreEqual(126,player.Health);
            battle.Terrain.StampSolidRect(player.Position + Vector2.right, new Vector2(.35f,3));
            battle.Simulation.EndActiveTurn();
            battle.Simulation.Tick(.02f);
            battle.Simulation.EndActiveTurn();
            Assert.AreEqual(126,player.Health);
        }

        [Test]
        public void Species_ClimbBudgetRenewsAfterReleaseAndDropsOnTurnEnd()
        {
            var battle = CreateHarness(CreateWeapon("weapon.test"), playerSpecies:"alien");
            var sim = battle.Simulation;
            battle.Terrain.StampSolidRect(new Vector2(-2.30f, 2.9f), new Vector2(.38f, 7.8f));
            for (int attempt = 0; attempt < 2; attempt++)
            {
                Assert.AreEqual(BattleJumpOutcome.Jumped, sim.TryStartJump(1));
                for (int i = 0; i < 100 && !sim.IsClimbing; i++) sim.Tick(1f/120);
                Assert.That(sim.ClimbRemaining, Is.InRange(4.98f,5f));
                TickMany(sim, 120, 1f/120);
                Assert.That(sim.ClimbRemaining, Is.InRange(3.97f,4.01f));
                if (attempt == 0) sim.ReleaseSpeciesJump();
                else sim.EndActiveTurn();
                Assert.IsFalse(sim.IsClimbing);
                Assert.IsTrue(battle.State.GetUnit("player.test.01").FallingFromWall);
                TickMany(sim, 160, 1f/120);
                Assert.IsFalse(sim.HasActiveMotion);
            }
        }

        [Test]
        public void Species_ClimbExpiresAfterFiveContinuousSeconds()
        {
            var slow = new Game.Gameplay.Battle.Units.CharacterArchetype("slow","slow",100,1,3,1,.4f,1.6f,.9f,1.1f,.7f);
            var battle = CreateHarness(CreateWeapon("weapon.test"), playerSpecies:"alien",jumpTestArchetype:slow);
            battle.Terrain.StampSolidRect(new Vector2(-2.30f, 3.4f), new Vector2(.38f, 8.8f));
            var sim = battle.Simulation;
            sim.TryStartJump(1);
            for (int i = 0; i < 100 && !sim.IsClimbing; i++) sim.Tick(1f/120);
            TickMany(sim, 590, 1f/120);
            Assert.IsTrue(sim.IsClimbing);
            TickMany(sim, 15, 1f/120);
            Assert.IsTrue(sim.IsDropping);
            TickMany(sim, 50, 1f/120);
            Assert.IsFalse(sim.IsClimbing, "Holding cannot auto-grip after expiry");
        }

        [Test]
        public void Species_AlienMantlesAnIntactLedge()
        {
            var battle = CreateHarness(CreateWeapon("weapon.test"), playerSpecies:"alien");
            battle.Terrain.StampSolidRect(new Vector2(-1.49f, .5f), new Vector2(2,3));
            battle.Simulation.TryStartJump(1);
            TickMany(battle.Simulation, 350, 1f/120);
            Assert.IsFalse(battle.Simulation.HasActiveMotion);
            Assert.Greater(battle.State.GetUnit("player.test.01").Position.y, 2f);
        }
    }
}
