using System.Collections.Generic;
using System.Linq;
using Game.Data.Progression;
using Game.Data.Save;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Motion;
using Game.Gameplay.Battle.Projectiles;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Terrain;
using Game.Gameplay.Battle.Units;
using Game.Gameplay.Battle.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode.Gameplay
{
    public sealed partial class BattleSimulationTests
    {
        private sealed class Harness
        {
            public BattleState State;
            public BattleSimulation Simulation;
            public BattleTerrain Terrain;
            public Dictionary<string, UnitMotor> Motors;
        }

        private static CharacterArchetype CreateArchetype(string id, int maxHealth = 100)
        {
            return new CharacterArchetype(id, id, maxHealth, 1f, 3f, 3f, 0.4f, 1.6f, 0.9f, 1.1f, 0.7f);
        }

        private static WeaponDefinition CreateWeapon(
            string id,
            WeaponRole role = WeaponRole.ArcingExplosive,
            int damage = 60,
            float impactRadius = 2.5f,
            int ammo = -1,
            float gravityScale = 1f,
            float timeoutSeconds = 8f)
        {
            return WeaponDefinition.CreateRuntime(
                id, id + ".name", role,
                damage, impactRadius, 0.14f, gravityScale, timeoutSeconds, 6f, 20f, ammo, null, null);
        }

        private static Harness CreateHarness(
            WeaponDefinition playerWeapon,
            WeaponDefinition opponentWeapon = null,
            IReadOnlyDictionary<string, WeaponEvolutionProfile> playerWeaponEvolutions = null,
            Vector2? secondOpponentPosition = null,
            SaveWeaponProgressData playerWeaponProgress = null,
            Vector2? secondPlayerPosition = null, int playerMaxHealth = 100, float terrainDepth = 4f,
            SaveWeaponProgressData opponentWeaponProgress = null, string playerSpecies = null, string opponentSpecies = null,
            CharacterArchetype jumpTestArchetype = null)
        {
            var bounds = new Rect(-10f, -terrainDepth - 4f, 20f, terrainDepth + 12f);
            var terrain = BattleTerrain.CreateProcedural(bounds);
            terrain.StampSolidRect(new Vector2(0f, -1f - terrainDepth * 0.5f), new Vector2(20f, terrainDepth));

            var playerArchetype = jumpTestArchetype ?? CreateArchetype("archetype.player", playerMaxHealth);
            var opponentArchetype = CreateArchetype("archetype.opponent");

            var playerUnit = new BattleUnitState("player.test.01", BattleTeamId.Player, new Vector2(-3f, 0f), playerArchetype.MaxHealth, 1, playerSpecies);
            var opponentUnit = new BattleUnitState("opponent.test.01", BattleTeamId.Opponent, new Vector2(3f, 0f), opponentArchetype.MaxHealth, -1, opponentSpecies);
            var secondPlayer = secondPlayerPosition.HasValue
                ? new BattleUnitState("player.test.02", BattleTeamId.Player,
                    secondPlayerPosition.Value, playerArchetype.MaxHealth, 1)
                : null;
            var playerUnits = new List<BattleUnitState> { playerUnit };
            if (secondPlayer != null)
            {
                playerUnits.Add(secondPlayer);
            }
            var playerTeam = new BattleTeamState(BattleTeamId.Player, playerUnits);
            var secondOpponent = secondOpponentPosition.HasValue
                ? new BattleUnitState("opponent.test.02", BattleTeamId.Opponent,
                    secondOpponentPosition.Value, opponentArchetype.MaxHealth, -1)
                : null;
            var opponentUnits = new List<BattleUnitState> { opponentUnit };
            if (secondOpponent != null)
            {
                opponentUnits.Add(secondOpponent);
            }
            var opponentTeam = new BattleTeamState(BattleTeamId.Opponent, opponentUnits);
            var state = new BattleState(new[] { playerTeam, opponentTeam }, new TurnState(BattleTeamId.None, string.Empty, 0, false));

            var profile = new UnitMotionProfile(0.34f, 0.5f, 0.3f, 0.42f, jumpTestArchetype?.WalkSpeed ?? 1.6f);
            var motors = new Dictionary<string, UnitMotor>(System.StringComparer.Ordinal)
            {
                [playerUnit.UnitId] = new UnitMotor(terrain.Grid, profile, playerUnit.Position, -6f),
                [opponentUnit.UnitId] = new UnitMotor(terrain.Grid, profile, opponentUnit.Position, -6f)
            };
            if (secondPlayer != null)
            {
                motors[secondPlayer.UnitId] = new UnitMotor(
                    terrain.Grid, profile, secondPlayer.Position, -6f);
            }
            if (secondOpponent != null)
            {
                motors[secondOpponent.UnitId] = new UnitMotor(
                    terrain.Grid, profile, secondOpponent.Position, -6f);
            }

            var resolvedOpponentWeapon = opponentWeapon ?? playerWeapon;
            var playerInventory = new WeaponInventoryRuntime(new[] { playerWeapon });
            var opponentInventory = new WeaponInventoryRuntime(new[] { resolvedOpponentWeapon });
            var executor = new WeaponExecutor();
            var weaponsById = new Dictionary<string, WeaponDefinition>(System.StringComparer.Ordinal)
            {
                [playerWeapon.WeaponId] = playerWeapon,
                [resolvedOpponentWeapon.WeaponId] = resolvedOpponentWeapon
            };

            var turnService = new TurnService();
            turnService.StartFirstTurn(state, BattleTeamId.Player);

            var settings = new BattleSimulationSettings(
                fallDeathY: -terrainDepth - 2f,
                simulationTickSeconds: 1f / 120f,
                playerTurnDurationSeconds: 30f,
                occupiedRadius: 0.72f,
                unitCollisionHalfWidth: 0.34f,
                knockbackLandingSearchPadding: 0.46f,
                groundRayStartHeight: 3.5f,
                groundRayDistance: 8f);

            var simulation = new BattleSimulation(
                state,
                turnService,
                terrain,
                motors,
                playerInventory,
                opponentInventory,
                executor,
                Physics2D.gravity,
                settings,
                weaponsById,
                playerArchetype,
                opponentArchetype,
                playerWeaponProgress != null
                    ? BattleWeaponProgression.FromResolver(new[] { playerWeapon },
                        weaponId => weaponId == playerWeapon.WeaponId ? playerWeaponProgress : null)
                    : BattleWeaponProgression.FromEvolutions(playerWeaponEvolutions),
                opponentWeaponProgress != null
                    ? BattleWeaponProgression.FromResolver(new[] { resolvedOpponentWeapon },
                        weaponId => weaponId == resolvedOpponentWeapon.WeaponId ? opponentWeaponProgress : null)
                    : null);

            return new Harness
            {
                State = state,
                Simulation = simulation,
                Terrain = terrain,
                Motors = motors
            };
        }

        [Test]
        public void Fire_TicksProjectile_DamagesAndKnocksBackTarget_AndAdvancesTurn()
        {
            var weapon = CreateWeapon("weapon.test.arc", gravityScale: 0f);
            var harness = CreateHarness(weapon);
            var opponent = harness.State.GetUnit("opponent.test.01");
            var opponentMotor = harness.Motors["opponent.test.01"];
            var startHealth = opponent.Health;

            var spawned = false;
            var exploded = false;
            var turnAdvanced = false;
            var turnAdvanceReason = TurnAdvanceReason.PlayerTimerExpired;
            harness.Simulation.ProjectileSpawned += projectile => spawned = true;
            harness.Simulation.ProjectileExploded += (projectileId, impact) => exploded = true;
            harness.Simulation.TurnAdvanced += (team, reason) =>
            {
                turnAdvanced = true;
                turnAdvanceReason = reason;
            };

            var aim = new AimState(new Vector2(-3f, 0f), Vector2.right, 20f, true);
            var fireResult = harness.Simulation.TryFire(aim);

            Assert.AreEqual(BattleFireOutcome.Fired, fireResult.Outcome);
            Assert.IsTrue(spawned, "default weapon fire spawns a simulation projectile");
            Assert.AreEqual(1, harness.Simulation.ProjectilesInFlight);

            for (var i = 0; i < 240 && !exploded; i++)
            {
                harness.Simulation.Tick(1f / 60f);
            }

            Assert.IsTrue(exploded, "projectile resolves inside the simulation");
            Assert.AreEqual(0, harness.Simulation.ProjectilesInFlight);
            Assert.Less(opponent.Health, startHealth, "radial damage reduced the target's health");
            Assert.IsFalse(opponentMotor.IsStable, "explosion knockback pushed the target off its feet");
            Assert.IsFalse(turnAdvanced, "the player keeps a movement-only retreat window before the turn hands over");
            Assert.IsTrue(harness.Simulation.IsPlayerRetreatActive);
            Assert.IsTrue(harness.Simulation.IsAttackCommitted, "weapon switching is blocked during the retreat window");

            for (var i = 0; i < 420 && !turnAdvanced; i++)
            {
                harness.Simulation.Tick(1f / 60f);
            }

            Assert.IsTrue(turnAdvanced, "turn advances once the retreat window runs out");
            Assert.AreEqual(TurnAdvanceReason.ProjectileImpactResolved, turnAdvanceReason);
            Assert.AreEqual(BattleTeamId.Opponent, harness.State.Turn.ActiveTeam);
        }

        [Test]
        public void PlasmaSword_HitsOneNearbyEnemyForConfiguredFixedDamage()
        {
            var sword = CreateWeapon("weapon.plasma-sword", WeaponRole.ShortRangeBurst, 45, 0.55f);
            var harness = CreateHarness(sword);
            var opponent = harness.State.GetUnit("opponent.test.01");
            var opponentPosition = new Vector2(-1.5f, 0f);
            opponent.MoveTo(opponentPosition);
            harness.Motors[opponent.UnitId].Teleport(opponentPosition);
            SettleUnits(harness);

            var result = harness.Simulation.TryFire(new AimState(
                new Vector2(-3f, 0f), Vector2.right, 2f, false));

            Assert.That(result.Outcome, Is.EqualTo(BattleFireOutcome.BurstFired));
            Assert.That(result.HitCount, Is.EqualTo(1));
            Assert.That(opponent.Health, Is.EqualTo(55),
                "plasma sword damage is the fixed configured value, not a percentage of target health");
            Assert.That(harness.State.GetUnit("player.test.01").Health, Is.EqualTo(100));
            Assert.That(harness.Motors[opponent.UnitId].Velocity.x, Is.GreaterThan(0f),
                "the sword uses the standard blast knockback on its one target");
        }

        [Test]
        public void PlasmaSword_PurchasedCoreChangesTheActualMeleeDamage()
        {
            var sword = CreateWeapon("weapon.plasma-sword", WeaponRole.ShortRangeBurst, 45, 0.55f);
            var progress = new SaveWeaponProgressData
            {
                weaponId = sword.WeaponId,
                rank = 2,
                upgradeChoices = new List<SaveWeaponUpgradeChoiceData>
                {
                    new SaveWeaponUpgradeChoiceData { rank = 2, path = (int)WeaponUpgradePath.Core }
                }
            };
            var harness = CreateHarness(sword, playerWeaponProgress: progress);
            var opponent = harness.State.GetUnit("opponent.test.01");
            var position = new Vector2(-1.5f, 0f);
            opponent.MoveTo(position);
            harness.Motors[opponent.UnitId].Teleport(position);
            SettleUnits(harness);

            Assert.That(harness.Simulation.TryFire(new AimState(
                new Vector2(-3f, 0f), Vector2.right, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.BurstFired));
            Assert.That(opponent.Health, Is.EqualTo(32));
            Assert.That(harness.Motors[opponent.UnitId].Velocity.x, Is.GreaterThan(0f));
        }

        [TestCase("weapon.ion-shotgun", 1f)]
        [TestCase("weapon.ion-shotgun", 30f)]
        public void StraightStarterProjectiles_IgnoreInputPowerAndUseSharedLaunchSpeed(
            string weaponId, float inputPower)
        {
            var weapon = System.Array.Find(PrototypeWeaponLibrary.CreateAll(),
                candidate => candidate.WeaponId == weaponId);
            var harness = CreateHarness(weapon);

            Assert.That(harness.Simulation.TryFire(new AimState(
                new Vector2(-3f, 0f), Vector2.right, inputPower, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            Assert.That(harness.Simulation.Projectiles, Is.Not.Empty);
            foreach (var projectile in harness.Simulation.Projectiles)
            {
                Assert.That(projectile.Velocity.magnitude, Is.EqualTo(12f).Within(0.0001f));
            }
        }

        [TestCase("weapon.impulse", 1f, 1.6f)]
        [TestCase("weapon.impulse", 12f, 12f)]
        [TestCase("weapon.impulse", 30f, 18f)]
        [TestCase("weapon.granata", 1f, 1.6f)]
        [TestCase("weapon.granata", 15f, 15f)]
        [TestCase("weapon.granata", 30f, 18f)]
        [TestCase("weapon.bur-rocket", 10f, 10f)]
        [TestCase("weapon.mortira", 17f, 17f)]
        public void ArcingProjectiles_LaunchWithThePulledPowerInsideTheirRange(
            string weaponId, float inputPower, float expectedSpeed)
        {
            // The simulation applies the configured range even to out-of-range commands.
            var weapon = System.Array.Find(PrototypeWeaponLibrary.CreateAll(),
                candidate => candidate.WeaponId == weaponId);
            Assert.That(weapon.MinPower, Is.EqualTo(PrototypeWeaponLibrary.ArcMinPower));
            Assert.That(weapon.MaxPower, Is.EqualTo(PrototypeWeaponLibrary.ArcMaxPower));
            var harness = CreateHarness(weapon);

            Assert.That(harness.Simulation.TryFire(new AimState(
                new Vector2(-3f, 0f), new Vector2(1f, 1f).normalized, inputPower, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            Assert.That(harness.Simulation.Projectiles[0].Velocity.magnitude, Is.EqualTo(expectedSpeed).Within(0.0001f));
        }

        [TestCase(0, 8f)]
        [TestCase(1, 8.8f)]
        [TestCase(4, 11.2f)]
        public void Rope_LengthFollowsPurchasedRadiusNotRank(int purchases, float expectedLength)
        {
            var rope = System.Array.Find(PrototypeWeaponLibrary.CreateAll(),
                candidate => candidate.WeaponId == "weapon.rope");
            var progress = new SaveWeaponProgressData
            {
                weaponId = rope.WeaponId,
                rank = 10,
                upgradeChoices = new List<SaveWeaponUpgradeChoiceData>()
            };
            for (var rank = 2; rank <= 10; rank++)
            {
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData
                {
                    rank = rank,
                    path = (int)(rank <= purchases + 1
                        ? WeaponUpgradePath.Radius : WeaponUpgradePath.Aim)
                });
            }

            var harness = CreateHarness(rope, playerWeaponProgress: progress);
            Assert.That(harness.Simulation.TryFire(new AimState(
                new Vector2(-3f, 0f), Vector2.up, 0f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            var field = typeof(BattleSimulation).GetField("_ropeTraversal",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            var traversal = field.GetValue(harness.Simulation) as RopeTraversal;
            Assert.That(traversal, Is.Not.Null);
            Assert.That(traversal.MaximumLength, Is.EqualTo(expectedLength).Within(0.0001f));
            Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(rope, null, progress,
                WeaponUpgradePath.Radius), Is.EqualTo(expectedLength).Within(0.0001f));
        }

        [Test]
        public void TurnTransfer_WithoutALivingAllyIsUnavailableAndSpendsNothing()
        {
            foreach (var (id, role) in new[]
            {
                ("weapon.turn-transfer", WeaponRole.DefensiveTool)
            })
            {
                var weapon = CreateWeapon(id, role, ammo: 1);
                var harness = CreateHarness(weapon);
                var player = harness.State.GetUnit("player.test.01");
                player.ApplyDamage(20, "test");
                var beforePosition = player.Position;

                Assert.That(harness.Simulation.CanUsePlayerWeapon(weapon), Is.False, id);
                Assert.That(harness.Simulation.TryFire(new AimState(
                    player.Position, Vector2.right, 10f, true)).Outcome,
                    Is.EqualTo(BattleFireOutcome.Blocked), id);
                Assert.That(player.Health, Is.EqualTo(80), id);
                Assert.That(player.Position, Is.EqualTo(beforePosition), id);
            }
        }

        [Test]
        public void TeamTurns_DroidsOfATeamTakeTurnsInRotation()
        {
            var harness = CreateHarness(CreateWeapon("weapon.impulse"), secondPlayerPosition: new Vector2(-6f, 0f),
                secondOpponentPosition: new Vector2(6f, 0f));
            var order = new List<string> { harness.State.Turn.ActiveUnitId };
            for (var i = 0; i < 5; i++)
            {
                harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
                order.Add(harness.State.Turn.ActiveUnitId);
            }

            Assert.That(order, Is.EqualTo(new[] { "player.test.01", "opponent.test.01", "player.test.02",
                "opponent.test.02", "player.test.01", "opponent.test.01" }), "A1, B1, A2, B2, A1");
        }

        [Test]
        public void TeamTurns_AStatusCountsTheTurnsOfTheDroidThatCarriesIt()
        {
            var cannon = CreateWeapon("weapon.freeze", WeaponRole.DirectProjectile, damage: 20, impactRadius: 2.5f,
                gravityScale: 0f);
            var team = CreateHarness(cannon, secondPlayerPosition: new Vector2(-7f, 0f));
            var shooter = team.State.GetUnit("player.test.01");
            var mate = team.State.GetUnit("player.test.02");
            // The shooter chills itself with a blast at its own feet.
            Assert.That(team.Simulation.TryFire(new AimState(shooter.Position + Vector2.up * 0.3f, Vector2.down, 12f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(team.Simulation, 1200, 1f / 120f);
            Assert.That(team.Simulation.IsUnitChilled(shooter.UnitId), Is.True);
            Assert.That(team.Simulation.IsUnitChilled(mate.UnitId), Is.False);
            var afterHit = shooter.Health;
            for (var i = 0; i < 4 && team.State.Turn.ActiveUnitId != mate.UnitId; i++)
                team.Simulation.AdvanceTurnDueToNoUsableWeapon();
            Assert.That(team.State.Turn.ActiveUnitId, Is.EqualTo(mate.UnitId));
            team.Simulation.AdvanceTurnDueToNoUsableWeapon();                                // the mate's turn ends
            Assert.That(shooter.Health, Is.EqualTo(afterHit), "no tick at the end of a teammate's turn");
            for (var i = 0; i < 4 && team.State.Turn.ActiveUnitId != shooter.UnitId; i++)
                team.Simulation.AdvanceTurnDueToNoUsableWeapon();
            team.Simulation.AdvanceTurnDueToNoUsableWeapon();                                // the shooter's own turn ends
            Assert.That(shooter.Health, Is.LessThan(afterHit), "the tick comes at the end of its own turn");
        }

        [Test]
        public void TurnTransfer_TheFirstPressChoosesAnAllyTheSecondHandsOverTheRestOfTheTurn()
        {
            var transfer = CreateWeapon("weapon.turn-transfer", WeaponRole.DefensiveTool, damage: 0, ammo: 1);
            var harness = CreateHarness(transfer, secondPlayerPosition: new Vector2(-6f, 0f));
            var owner = harness.State.GetUnit("player.test.01");
            var ally = harness.State.GetUnit("player.test.02");
            owner.SetFacing(-1);
            var inventory = harness.Simulation.ActiveInventory;
            var transferred = new List<(string, string)>();
            harness.Simulation.TurnTransferred += (from, to) => transferred.Add((from, to));
            var turnNumber = harness.State.Turn.TurnNumber;
            var secondsBefore = harness.Simulation.MovementTimeRemaining;

            Assert.That(harness.Simulation.CanUsePlayerWeapon(transfer), Is.True);
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.UtilityUsed), "the choice opens");
            Assert.That(harness.Simulation.HasTurnTransferSelection, Is.True);
            Assert.That(harness.Simulation.TurnTransferTargetUnitId, Is.EqualTo(ally.UnitId));
            Assert.That(inventory.GetRemainingAmmo(transfer), Is.EqualTo(1), "nothing is spent until the confirmation");
            Assert.That(harness.Simulation.SelectTurnTransferTarget(1), Is.False, "no other ally to the right");

            TickMany(harness.Simulation, 120, 1f / 120f);
            Assert.That(harness.Simulation.MovementTimeRemaining, Is.LessThan(secondsBefore), "the countdown keeps running");
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.UtilityUsed), "confirmed");
            Assert.That(transferred, Is.EqualTo(new[] { (owner.UnitId, ally.UnitId) }));
            Assert.That(harness.State.Turn.ActiveUnitId, Is.EqualTo(ally.UnitId), "the ally now acts");
            Assert.That(harness.State.Turn.TurnNumber, Is.EqualTo(turnNumber), "the same turn, no artificial turn end");
            Assert.That(harness.State.Turn.ActionSpent, Is.False, "the ally may still attack");
            Assert.That(harness.Simulation.MovementTimeRemaining, Is.LessThan(secondsBefore).And.GreaterThan(0f),
                "only the remaining time, not a new timer");
            Assert.That(inventory.GetRemainingAmmo(transfer), Is.Zero, "the charge is spent at the confirmation");
            Assert.That(harness.Simulation.HasTurnTransferSelection, Is.False);
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            Assert.That(harness.State.Turn.ActiveUnitId, Is.EqualTo(owner.UnitId), "the rotation continues after the ally");
        }

        [Test]
        public void TurnTransfer_BrowsingAndCancellingSpendNothing()
        {
            var transfer = CreateWeapon("weapon.turn-transfer", WeaponRole.DefensiveTool, damage: 0, ammo: 2);
            var harness = CreateHarness(transfer, secondPlayerPosition: new Vector2(-6f, 0f));
            var owner = harness.State.GetUnit("player.test.01");
            var ally = harness.State.GetUnit("player.test.02");
            owner.SetFacing(1);                                                             // nobody on the right side
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(harness.Simulation.TurnTransferTargetUnitId, Is.EqualTo(ally.UnitId), "the nearest one otherwise");
            Assert.That(harness.Simulation.SelectTurnTransferTarget(-1), Is.False, "no further ally to the left");
            harness.Simulation.CancelTurnTransfer();
            Assert.That(harness.Simulation.HasTurnTransferSelection, Is.False);
            Assert.That(harness.Simulation.ActiveInventory.GetRemainingAmmo(transfer), Is.EqualTo(2));
            Assert.That(harness.State.Turn.ActiveUnitId, Is.EqualTo(owner.UnitId));
        }

        [Test]
        public void Grounder_PlacesWithoutAimAndDoesNotHealOwner()
        {
            var grounder = CreateWeapon("weapon.grounder", WeaponRole.DefensiveTool,
                damage: 0, ammo: 1);
            var harness = CreateHarness(grounder);
            var player = harness.State.GetUnit("player.test.01");
            player.ApplyDamage(20, "test");
            var deployed = false;
            harness.Simulation.GrounderDeployed += evt => deployed = true;

            var result = harness.Simulation.TryFire(
                new AimState(Vector2.zero, Vector2.zero, 0f, false));

            Assert.That(result.Outcome, Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(deployed, Is.True);
            Assert.That(player.Health, Is.EqualTo(80));
            Assert.That(harness.Simulation.CanUsePlayerWeapon(grounder), Is.False);
        }

        [Test]
        public void Grounder_PullsHostilePhysicalShotIntoDevice()
        {
            var grounder = CreateWeapon("weapon.grounder", WeaponRole.DefensiveTool,
                damage: 0, impactRadius: 1.4f, ammo: 1);
            var physicalShot = CreateWeapon("weapon.blaster-caset", WeaponRole.DirectProjectile,
                damage: 24, impactRadius: 0.45f, gravityScale: 0f);
            var harness = CreateHarness(grounder, opponentWeapon: physicalShot);
            var devicePosition = default(Vector2?);
            harness.Simulation.GrounderDeployed += evt => devicePosition = evt.Point;
            Assert.That(harness.Simulation.TryFire(
                new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(devicePosition.HasValue, Is.True);

            var player = harness.State.GetUnit("player.test.01");
            player.MoveTo(new Vector2(-8f, 0f));
            harness.Motors[player.UnitId].Teleport(player.Position);
            var shot = ProjectileDefinition.CreateRuntime(
                "projectile.weapon.blaster-caset", 0.1f, 0f, 0.8f, 24, 0.45f);
            var shotOrigin = devicePosition.Value + new Vector2(1.4f, 1f);
            var impactPoint = default(Vector2?);
            harness.Simulation.ProjectileExploded += (id, impact) =>
            {
                if (impact.ProjectileId == shot.ProjectileId)
                {
                    impactPoint = impact.Point;
                }
            };
            harness.Simulation.Spawn(new ProjectileSpawnRequest(
                shot, "opponent.test.01", shotOrigin, Vector2.left * 5f,
                0.2f, Color.white));
            TickMany(harness.Simulation, 120, 1f / 120f);

            Assert.That(impactPoint.HasValue, Is.True);
            Assert.That(Vector2.Distance(impactPoint.Value, devicePosition.Value),
                Is.LessThan(0.55f), "a hostile physical shot must detonate at the magnet");
        }

        [Test]
        public void Grounder_ExpiresAfterTwoOpposingTurns()
        {
            var grounder = CreateWeapon("weapon.grounder", WeaponRole.DefensiveTool,
                damage: 0, ammo: 1);
            var harness = CreateHarness(grounder);
            var removed = 0;
            harness.Simulation.GrounderRemoved += _ => removed++;

            Assert.That(harness.Simulation.TryFire(
                new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(removed, Is.Zero);
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon(); // the owner ends the turn the magnet kept open

            harness.Simulation.AdvanceTurnDueToNoUsableWeapon(); // opponent's first turn ends
            Assert.That(removed, Is.Zero);
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon(); // player's turn ends
            Assert.That(removed, Is.Zero);
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon(); // opponent's second turn ends
            Assert.That(removed, Is.EqualTo(1));
        }

        [Test]
        public void Grounder_FourCorePurchasesExtendLifetimeToSixOpposingTurns()
        {
            var grounder = CreateWeapon("weapon.grounder", WeaponRole.DefensiveTool,
                damage: 0, impactRadius: 1.4f, ammo: 1);
            var progress = new SaveWeaponProgressData
            {
                weaponId = grounder.WeaponId,
                rank = 5,
                upgradeChoices = new List<SaveWeaponUpgradeChoiceData>
                {
                    new() { rank = 2, path = (int)WeaponUpgradePath.Core },
                    new() { rank = 3, path = (int)WeaponUpgradePath.Core },
                    new() { rank = 4, path = (int)WeaponUpgradePath.Core },
                    new() { rank = 5, path = (int)WeaponUpgradePath.Core }
                }
            };
            var harness = CreateHarness(grounder, playerWeaponProgress: progress);
            var removed = 0;
            harness.Simulation.GrounderRemoved += _ => removed++;
            Assert.That(harness.Simulation.TryFire(
                new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon(); // the owner ends the turn the magnet kept open

            for (var opponentTurn = 1; opponentTurn <= 6; opponentTurn++)
            {
                harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
                Assert.That(removed, Is.EqualTo(opponentTurn == 6 ? 1 : 0));
                if (opponentTurn < 6)
                {
                    harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
                    Assert.That(removed, Is.Zero);
                }
            }
        }

        [Test]
        public void Grounder_RadiusPurchasesCapturePhysicalShotOutsideBaseRange()
        {
            var grounder = CreateWeapon("weapon.grounder", WeaponRole.DefensiveTool,
                damage: 0, impactRadius: 1.4f, ammo: 1);
            var physicalShot = CreateWeapon("weapon.blaster-caset", WeaponRole.DirectProjectile,
                damage: 24, impactRadius: 0.45f, gravityScale: 0f);
            var progress = new SaveWeaponProgressData
            {
                weaponId = grounder.WeaponId,
                rank = 5,
                upgradeChoices = new List<SaveWeaponUpgradeChoiceData>
                {
                    new() { rank = 2, path = (int)WeaponUpgradePath.Radius },
                    new() { rank = 3, path = (int)WeaponUpgradePath.Radius },
                    new() { rank = 4, path = (int)WeaponUpgradePath.Radius },
                    new() { rank = 5, path = (int)WeaponUpgradePath.Radius }
                }
            };
            var harness = CreateHarness(grounder, opponentWeapon: physicalShot,
                playerWeaponProgress: progress);
            var devicePosition = default(Vector2?);
            harness.Simulation.GrounderDeployed += evt => devicePosition = evt.Point;
            Assert.That(harness.Simulation.TryFire(
                new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(devicePosition.HasValue, Is.True);
            var player = harness.State.GetUnit("player.test.01");
            player.MoveTo(new Vector2(-8f, 0f));
            harness.Motors[player.UnitId].Teleport(player.Position);

            var impactPoint = default(Vector2?);
            var shot = ProjectileDefinition.CreateRuntime(
                "projectile.weapon.blaster-caset", 0.1f, 0f, 3f, 24, 0.45f);
            harness.Simulation.ProjectileExploded += (_, impact) =>
            {
                if (impact.ProjectileId == shot.ProjectileId)
                {
                    impactPoint = impact.Point;
                }
            };
            harness.Simulation.Spawn(new ProjectileSpawnRequest(
                shot, "opponent.test.01", devicePosition.Value + Vector2.up * 1.7f,
                Vector2.zero, 0.2f, Color.white));
            TickMany(harness.Simulation, 120, 1f / 120f);

            Assert.That(impactPoint.HasValue, Is.True,
                "the upgraded magnet must pull a stationary physical shot from beyond base N0");
            Assert.That(Vector2.Distance(impactPoint.Value, devicePosition.Value),
                Is.LessThan(0.55f));
        }

        [Test]
        public void Grounder_InterceptsARealShotgunVolleyAndTakesEachPelletsDirectDamage()
        {
            var arsenal = PrototypeWeaponLibrary.CreateAll();
            var magnet = arsenal.Single(weapon => weapon.WeaponId == "weapon.grounder");
            var shotgun = arsenal.Single(weapon => weapon.WeaponId == "weapon.ion-shotgun");
            var harness = CreateHarness(magnet, opponentWeapon: shotgun);
            var sim = harness.Simulation;
            var device = Vector2.zero;
            var deviceHealth = new List<int>();
            sim.GrounderDeployed += evt => device = evt.Point;
            sim.PlacedDeviceHealthChanged += (_, health, _) => deviceHealth.Add(health);
            Assert.That(sim.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.UtilityUsed));
            sim.EndActiveTurn();

            var shooter = harness.State.GetUnit(harness.State.Turn.ActiveUnitId);
            var origin = device + new Vector2(1.4f, 0.7f);
            shooter.MoveTo(origin);
            harness.Motors[shooter.UnitId].Teleport(origin);
            var terrainHits = 0;
            var droidHits = 0;
            sim.TerrainCraterApplied += (_, _, _) => terrainHits++;
            sim.DamageApplied += (_, _) => droidHits++;
            var shot = sim.TryFire(new AimState(origin, (device - origin).normalized, shotgun.MaxPower, true));
            Assert.That(shot.Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            Assert.That(sim.ProjectilesInFlight, Is.EqualTo(5));
            TickMany(sim, 120, 1f / 120f);

            Assert.That(deviceHealth.Count, Is.EqualTo(6), "starting HP and five separate projectile hits");
            Assert.That(deviceHealth.Last(), Is.EqualTo(deviceHealth.First() - shotgun.Damage));
            Assert.That(sim.ProjectilesInFlight, Is.Zero);
            Assert.That(terrainHits, Is.Zero);
            Assert.That(droidHits, Is.Zero);
        }

        [Test]
        public void Grounder_HasItsOwnersHealthAndCapturedBlastsWearItDown()
        {
            // Owner decision 2026-10-09: the magnet has real health (for now the owner's full health) shown above it.
            var grounder = CreateWeapon("weapon.grounder", WeaponRole.DefensiveTool,
                damage: 0, impactRadius: 1.4f, ammo: 1);
            var physicalShot = CreateWeapon("weapon.blaster-caset", WeaponRole.DirectProjectile,
                damage: 24, impactRadius: 0.45f, gravityScale: 0f);
            var harness = CreateHarness(grounder, opponentWeapon: physicalShot);
            var devicePosition = default(Vector2?);
            var removed = 0;
            var impacts = 0;
            var health = new List<int>();
            var fullHealth = 0;
            harness.Simulation.GrounderDeployed += evt => devicePosition = evt.Point;
            harness.Simulation.GrounderRemoved += _ => removed++;
            harness.Simulation.PlacedDeviceHealthChanged += (_, left, full) => { health.Add(left); fullHealth = full; };
            harness.Simulation.ProjectileExploded += (_, impact) =>
            {
                if (impact.ProjectileId == "projectile.weapon.blaster-caset")
                {
                    impacts++;
                }
            };
            Assert.That(harness.Simulation.TryFire(
                new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(devicePosition.HasValue, Is.True);
            var player = harness.State.GetUnit("player.test.01");
            Assert.That(fullHealth, Is.EqualTo(player.MaxHealth), "as much health as its owner's full health");
            Assert.That(health, Is.EqualTo(new[] { player.MaxHealth }), "shown from the start");

            player.MoveTo(new Vector2(-8f, 0f));
            harness.Motors[player.UnitId].Teleport(player.Position);
            var shot = ProjectileDefinition.CreateRuntime(
                "projectile.weapon.blaster-caset", 0.1f, 0f, 0.8f, 24, 0.45f);
            var hits = 0;
            while (removed == 0 && hits < 10)
            {
                harness.Simulation.Spawn(new ProjectileSpawnRequest(
                    shot, "opponent.test.01", devicePosition.Value + new Vector2(1.4f, 1f),
                    Vector2.left * 5f, 0.2f, Color.white));
                TickMany(harness.Simulation, 120, 1f / 120f);
                hits++;
                Assert.That(impacts, Is.EqualTo(hits), "each captured shot blasts at the magnet");
            }

            Assert.That(removed, Is.EqualTo(1));
            Assert.That(hits, Is.EqualTo(Mathf.CeilToInt(player.MaxHealth / 24f)), "worn down 24 at a time");
            Assert.That(health[health.Count - 1], Is.Zero);
        }

        [TestCase("weapon.blaster-caset", true)]
        [TestCase("weapon.impulse", false)]
        public void Grounder_IgnoresFriendlyPhysicalAndHostileEnergyShots(
            string shotWeaponId, bool friendly)
        {
            var grounder = CreateWeapon("weapon.grounder", WeaponRole.DefensiveTool,
                damage: 0, impactRadius: 1.4f, ammo: 1);
            var shotWeapon = CreateWeapon(shotWeaponId, WeaponRole.DirectProjectile,
                damage: 24, impactRadius: 0.45f, gravityScale: 0f);
            var harness = CreateHarness(grounder, opponentWeapon: shotWeapon);
            var devicePosition = default(Vector2?);
            var impacts = 0;
            var removed = 0;
            harness.Simulation.GrounderDeployed += evt => devicePosition = evt.Point;
            harness.Simulation.GrounderRemoved += _ => removed++;
            harness.Simulation.ProjectileExploded += (_, impact) =>
            {
                if (impact.ProjectileId == "projectile." + shotWeaponId)
                {
                    impacts++;
                }
            };
            Assert.That(harness.Simulation.TryFire(
                new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(devicePosition.HasValue, Is.True);

            var player = harness.State.GetUnit("player.test.01");
            player.MoveTo(new Vector2(-8f, 0f));
            harness.Motors[player.UnitId].Teleport(player.Position);
            var shot = ProjectileDefinition.CreateRuntime(
                "projectile." + shotWeaponId, 0.1f, 0f, 3f, 24, 0.45f);
            harness.Simulation.Spawn(new ProjectileSpawnRequest(
                shot, friendly ? player.UnitId : "opponent.test.01",
                devicePosition.Value + Vector2.up, Vector2.zero, 0.2f, Color.white));
            TickMany(harness.Simulation, 120, 1f / 120f);

            Assert.That(impacts, Is.Zero, "this projectile must not be attracted or detonated by the magnet");
            Assert.That(removed, Is.Zero);
        }

        [TestCase("weapon.rope")]
        [TestCase("weapon.electric-harpoon")]
        public void Grounder_InterceptsHostilePhysicalHookBeforeItAttaches(string hookWeaponId)
        {
            var grounder = CreateWeapon("weapon.grounder", WeaponRole.DefensiveTool,
                damage: 0, impactRadius: 1.4f, ammo: 1);
            var hookWeapon = CreateWeapon(hookWeaponId, WeaponRole.DirectProjectile,
                damage: 20, impactRadius: 0.2f);
            var harness = CreateHarness(grounder, opponentWeapon: hookWeapon);
            var devicePosition = default(Vector2?);
            harness.Simulation.GrounderDeployed += evt => devicePosition = evt.Point;
            Assert.That(harness.Simulation.TryFire(
                new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(devicePosition.HasValue, Is.True);
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon(); // the owner ends the turn the magnet kept open

            var origin = devicePosition.Value + Vector2.up * 0.5f;
            Assert.That(harness.Simulation.TryFire(new AimState(
                origin, Vector2.up, 10f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 20, 1f / 120f);

            var hookPosition = hookWeaponId == "weapon.rope"
                ? harness.Simulation.RopeHookPosition
                : harness.Simulation.ElectricHarpoonHookPosition;
            Assert.That(hookPosition, Is.EqualTo(Vector2.zero),
                "a hostile material hook must be intercepted before attaching");
            Assert.That(harness.State.GetUnit("player.test.01").Health, Is.EqualTo(100));
        }

        [Test]
        public void Grounder_DetonatesInterceptedMineInsteadOfDeployingIt()
        {
            var grounder = CreateWeapon("weapon.grounder", WeaponRole.DefensiveTool,
                damage: 0, impactRadius: 1.4f, ammo: 1);
            var mine = CreateWeapon("weapon.mine", WeaponRole.ArcingExplosive,
                damage: 24, impactRadius: 1.1f);
            var harness = CreateHarness(grounder, opponentWeapon: mine);
            var devicePosition = default(Vector2?);
            var deployedMines = 0;
            var impactDamage = -1;
            harness.Simulation.GrounderDeployed += evt => devicePosition = evt.Point;
            harness.Simulation.MineDeployed += _ => deployedMines++;
            harness.Simulation.ProjectileExploded += (_, impact) =>
            {
                if (impact.ProjectileId == "projectile.weapon.mine.deploy")
                {
                    impactDamage = impact.Damage;
                }
            };
            Assert.That(harness.Simulation.TryFire(
                new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(devicePosition.HasValue, Is.True);

            var player = harness.State.GetUnit("player.test.01");
            player.MoveTo(new Vector2(-8f, 0f));
            harness.Motors[player.UnitId].Teleport(player.Position);
            var deployShot = ProjectileDefinition.CreateRuntime(
                "projectile.weapon.mine.deploy", 0.1f, 0f, 3f, 0, mine.ImpactRadius);
            harness.Simulation.Spawn(new ProjectileSpawnRequest(
                deployShot, "opponent.test.01", devicePosition.Value + Vector2.up,
                Vector2.zero, 0.2f, Color.white));
            TickMany(harness.Simulation, 120, 1f / 120f);

            Assert.That(impactDamage, Is.EqualTo(mine.Damage));
            Assert.That(deployedMines, Is.Zero);
        }

        [TestCase("weapon.teleport")]
        [TestCase("weapon.swap-jump")]
        public void Grounder_NeutralizesInterceptedTeleportSphere(string sphereWeaponId)
        {
            var grounder = CreateWeapon("weapon.grounder", WeaponRole.DefensiveTool,
                damage: 0, impactRadius: 1.4f, ammo: 1);
            var sphere = CreateWeapon(sphereWeaponId, WeaponRole.MovementTool,
                damage: 0, impactRadius: 1.4f);
            var harness = CreateHarness(grounder, opponentWeapon: sphere);
            var devicePosition = default(Vector2?);
            harness.Simulation.GrounderDeployed += evt => devicePosition = evt.Point;
            Assert.That(harness.Simulation.TryFire(
                new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(devicePosition.HasValue, Is.True);

            var opponent = harness.State.GetUnit("opponent.test.01");
            var origin = opponent.Position;
            var deployShot = ProjectileDefinition.CreateRuntime(
                "projectile." + sphereWeaponId, 0.1f, 0f, 3f, 0, sphere.ImpactRadius);
            harness.Simulation.Spawn(new ProjectileSpawnRequest(
                deployShot, opponent.UnitId, devicePosition.Value + Vector2.up,
                Vector2.zero, 0.2f, Color.white));
            TickMany(harness.Simulation, 120, 1f / 120f);

            Assert.That(opponent.Position, Is.EqualTo(origin),
                "an intercepted sphere must not teleport its owner");
        }

        [TestCase("weapon.guardian-drone", "projectile.weapon.guardian-drone.deploy")]
        [TestCase("weapon.laser-fence", "projectile.weapon.laser-fence.deploy")]
        public void Grounder_DestroysInterceptedNonExplosiveDeployable(
            string weaponId, string projectileId)
        {
            var grounder = CreateWeapon("weapon.grounder", WeaponRole.DefensiveTool,
                damage: 0, impactRadius: 1.4f, ammo: 1);
            var deployable = CreateWeapon(weaponId, WeaponRole.DefensiveTool,
                damage: 24, impactRadius: 1.1f);
            var harness = CreateHarness(grounder, opponentWeapon: deployable);
            var devicePosition = default(Vector2?);
            var deployed = 0;
            harness.Simulation.GrounderDeployed += evt => devicePosition = evt.Point;
            harness.Simulation.MineDeployed += _ => deployed++;
            harness.Simulation.LaserFenceNodeDeployed += _ => deployed++;
            Assert.That(harness.Simulation.TryFire(
                new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(devicePosition.HasValue, Is.True);

            var deployShot = ProjectileDefinition.CreateRuntime(
                projectileId, 0.1f, 0f, 3f, 0, deployable.ImpactRadius);
            harness.Simulation.Spawn(new ProjectileSpawnRequest(
                deployShot, "opponent.test.01", devicePosition.Value + Vector2.up,
                Vector2.zero, 0.2f, Color.white));
            TickMany(harness.Simulation, 120, 1f / 120f);

            Assert.That(deployed, Is.Zero, "the intercepted carrier must not deploy a trap");
        }

        [Test]
        public void CryoGrenade_ChillsUnitsInsideItsBlast()
        {
            var harness = CreateCryoHarness(damage: 20, radius: 1.35f);
            var opponent = harness.State.GetUnit("opponent.test.01");
            var removed = 0;
            harness.Simulation.TerrainCellsDestroyed += (_, count) => removed += count;
            DropCryoGrenadeAtOpponent(harness);

            Assert.That(removed, Is.Zero);
            Assert.That(harness.Simulation.IsUnitChilled(opponent.UnitId), Is.True);
            Assert.That(opponent.Health, Is.LessThan(opponent.MaxHealth));
        }

        [Test]
        public void Projectile_GrazingDroidUpperBody_DetonatesBeforePassingThrough()
        {
            var weapon = CreateWeapon("weapon.test.upper-body", gravityScale: 0f);
            var harness = CreateHarness(weapon);
            var exploded = false;
            harness.Simulation.ProjectileExploded += (projectileId, impact) => exploded = true;

            Assert.AreEqual(
                BattleFireOutcome.Fired,
                harness.Simulation.TryFire(new AimState(new Vector2(-3f, 0.7f), Vector2.right, 20f, true)).Outcome);

            for (var i = 0; i < 240 && !exploded; i++)
            {
                harness.Simulation.Tick(1f / 60f);
            }

            Assert.IsTrue(exploded,
                "a projectile touching the droid's upper body must detonate instead of passing through it");
        }

        [Test]
        public void FallOutOfBounds_DefeatsUnit_AndFinishesBattle()
        {
            var weapon = CreateWeapon("weapon.test.arc2");
            var harness = CreateHarness(weapon);
            var opponent = harness.State.GetUnit("opponent.test.01");
            var opponentMotor = harness.Motors["opponent.test.01"];

            var finished = false;
            var finishedResult = default(BattleResult);
            harness.Simulation.BattleFinished += (result, reason) =>
            {
                finished = true;
                finishedResult = result;
            };

            var outOfBoundsPosition = new Vector2(opponent.Position.x, -7f);
            opponent.MoveTo(outOfBoundsPosition);
            opponentMotor.Teleport(outOfBoundsPosition);
            opponentMotor.AddImpulse(Vector2.down);
            for (var i = 0; i < 240 && !finished; i++)
            {
                harness.Simulation.Tick(1f / 60f);
            }

            Assert.IsTrue(finished, "opponent falling out of bounds ends the battle");
            Assert.AreEqual(BattleOutcome.PlayerWon, finishedResult.Outcome);
            Assert.IsTrue(harness.State.GetUnit("opponent.test.01").IsDefeated);
        }

        [Test]
        public void PlayerTurnTimer_Expiring_AdvancesTurnToOpponent()
        {
            var weapon = CreateWeapon("weapon.test.arc3");
            var harness = CreateHarness(weapon);

            var advanced = false;
            harness.Simulation.TurnAdvanced += (team, reason) =>
            {
                advanced = true;
                Assert.AreEqual(TurnAdvanceReason.PlayerTimerExpired, reason);
                Assert.AreEqual(BattleTeamId.Opponent, team);
            };

            for (var i = 0; i < 30 * 120 + 4 && !advanced; i++)
            {
                harness.Simulation.Tick(1f / 120f);
            }

            Assert.IsTrue(advanced);
            Assert.AreEqual(BattleTeamId.Opponent, harness.State.Turn.ActiveTeam);
        }

        [Test]
        public void PlayerDeadline_AdvancesEvenWhenWorldIsNotTicking()
        {
            var harness = CreateHarness(CreateWeapon("weapon.test.deadline"));

            harness.Simulation.AdvancePlayerTurnClock(29f);
            Assert.That(harness.Simulation.MovementTimeRemaining, Is.EqualTo(1f));
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));
            harness.Simulation.AdvancePlayerTurnClock(1f);

            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));
            Assert.That(harness.State.Turn.TurnNumber, Is.EqualTo(2));
        }

        [TestCase(BattleTeamId.Player, BattleTeamId.Opponent)]
        [TestCase(BattleTeamId.Opponent, BattleTeamId.Player)]
        public void Forfeit_ReportsVictoryForRemainingTeamOnlyOnce(BattleTeamId leaving, BattleTeamId winner)
        {
            var harness = CreateHarness(CreateWeapon("weapon.test.forfeit"));
            var results = new List<BattleResult>();
            harness.Simulation.BattleFinished += (result, reason) =>
            {
                Assert.That(reason, Is.EqualTo(BattleFinishReason.Forfeit));
                results.Add(result);
            };

            Assert.That(harness.Simulation.Forfeit(BattleTeamId.None), Is.False);
            Assert.That(harness.Simulation.Forfeit(leaving), Is.True);
            Assert.That(harness.Simulation.Forfeit(winner), Is.False);
            Assert.That(harness.Simulation.Result.WinningTeam, Is.EqualTo(winner));
            Assert.That(results.Count, Is.EqualTo(1));
            Assert.That(results[0].WinningTeam, Is.EqualTo(winner));
        }

        [Test]
        public void WalkIntent_MovesPlayerUnit_AndUpdatesFacing()
        {
            var harness = CreateHarness(CreateWeapon("weapon.test.walk"));
            var player = harness.State.GetUnit("player.test.01");
            SettleUnits(harness);
            var startX = player.Position.x;

            Assert.AreEqual(BattleWalkOutcome.Moved, harness.Simulation.Walk(1, 0f));
            for (var i = 0; i < 60; i++)
            {
                harness.Simulation.Walk(1, 0f);
                harness.Simulation.Tick(1f / 60f);
            }

            Assert.Greater(player.Position.x, startX, "walk intent consumed by fixed ticks moves the unit");
            Assert.AreEqual(1, player.FacingDirectionX);
        }

        [Test]
        public void WalkIntent_AccumulatesAcrossFramesShorterThanOneTick()
        {
            // At high framerates a frame delivers less than one fixed tick of
            // time; the accumulator must carry the remainder across frames.
            var harness = CreateHarness(CreateWeapon("weapon.test.walk2"));
            var player = harness.State.GetUnit("player.test.01");
            SettleUnits(harness);
            var startX = player.Position.x;

            for (var i = 0; i < 480; i++)
            {
                harness.Simulation.Walk(-1, 0f);
                harness.Simulation.Tick(1f / 240f);
            }

            Assert.Less(player.Position.x, startX, "sub-tick frames still add up to movement");
            Assert.AreEqual(-1, player.FacingDirectionX);
        }

        [Test]
        public void WalkIntent_MovesOpponentUnit_DuringOpponentTurn()
        {
            var harness = CreateHarness(CreateWeapon("weapon.test.opp-walk", gravityScale: 0f, timeoutSeconds: 0.5f));
            AdvanceToOpponentTurn(harness);
            var opponent = harness.State.GetUnit("opponent.test.01");
            var startX = opponent.Position.x;

            Assert.IsTrue(harness.Simulation.CanUseMovement(),
                "the opponent can move on its own turn through the same API as the player");
            Assert.AreEqual(BattleWalkOutcome.Moved, harness.Simulation.Walk(-1, 0f));
            for (var i = 0; i < 120; i++)
            {
                harness.Simulation.Walk(-1, 0f);
                harness.Simulation.Tick(1f / 120f);
            }

            Assert.Less(opponent.Position.x, startX, "opponent walk intent moves the opponent unit");
            Assert.AreEqual(-1, opponent.FacingDirectionX);
        }

        [Test]
        public void StandardJump_OpponentJumps_DuringOpponentTurn()
        {
            var harness = CreateHarness(CreateWeapon("weapon.test.opp-jump", gravityScale: 0f, timeoutSeconds: 0.5f));
            AdvanceToOpponentTurn(harness);
            var opponent = harness.State.GetUnit("opponent.test.01");
            var startX = opponent.Position.x;

            Assert.AreEqual(BattleJumpOutcome.Jumped, harness.Simulation.TryStartJump(-1));
            for (var i = 0; i < 2400 && harness.Simulation.HasActiveMotion; i++)
            {
                harness.Simulation.Tick(1f / 120f);
            }

            Assert.IsFalse(harness.Simulation.HasActiveMotion, "the opponent jump settles back on the ground");
            Assert.Less(opponent.Position.x, startX, "the opponent jumped to the left");
            Assert.AreEqual(-1, opponent.FacingDirectionX);
        }

        [Test]
        public void JumpAgainstWall_SettlesAndUnblocksInput(
            [Values(0f, 0.04f, 0.08f, 0.12f)] float wallOffset,
            [Values(-1, 1)] int direction)
        {
            var harness = CreateHarness(CreateWeapon("weapon.test.jumpwall"));
            harness.Terrain.StampSolidRect(new Vector2(-2f - wallOffset, 1f), new Vector2(1f, 4f));
            SettleUnits(harness);

            for (var i = 0; i < 600; i++)
            {
                harness.Simulation.Walk(1, 0f);
                harness.Simulation.Tick(1f / 120f);
            }

            Assert.AreEqual(BattleJumpOutcome.Jumped, harness.Simulation.TryStartJump(direction));
            for (var i = 0; i < 2400 && harness.Simulation.HasActiveMotion; i++)
            {
                harness.Simulation.Tick(1f / 120f);
            }

            Assert.IsFalse(harness.Simulation.HasActiveMotion,
                "a jump into an obstacle must always come to rest instead of hanging mid-motion");
            Assert.IsTrue(harness.Simulation.CanUseMovement(),
                "movement input unblocks once the jump resolves");
        }

        [Test]
        public void JumpUnderOverhang_SettlesAndUnblocksInput()
        {
            var harness = CreateHarness(CreateWeapon("weapon.test.jumplip"));
            // Wall ahead with a thin lip sticking out over the player's head.
            harness.Terrain.StampSolidRect(new Vector2(-2f, 1f), new Vector2(1f, 4f));
            harness.Terrain.StampSolidRect(new Vector2(-2.8f, 0.3f), new Vector2(0.8f, 0.12f));
            SettleUnits(harness);

            for (var i = 0; i < 600; i++)
            {
                harness.Simulation.Walk(1, 0f);
                harness.Simulation.Tick(1f / 120f);
            }

            Assert.AreEqual(BattleJumpOutcome.Jumped, harness.Simulation.TryStartJump(1));
            for (var i = 0; i < 2400 && harness.Simulation.HasActiveMotion; i++)
            {
                harness.Simulation.Tick(1f / 120f);
            }

            Assert.IsFalse(harness.Simulation.HasActiveMotion,
                "snagging an overhang corner must not leave the unit unstable forever");
            Assert.IsTrue(harness.Simulation.CanUseMovement());
        }

        [Test]
        public void StandardJump_LeftMirrorsRight()
        {
            var (rightDisplacement, rightHeight) = RunStandardJump(1, 1);
            var (leftDisplacement, leftHeight) = RunStandardJump(-1, -1);

            Assert.Greater(rightDisplacement, 0.2f);
            Assert.AreEqual(rightDisplacement, -leftDisplacement, 0.05f);
            Assert.AreEqual(rightHeight, leftHeight, 0.05f);
        }

        [Test]
        public void Backflip_IsHigherAndShorterThanTheForwardJump()
        {
            var (forward, forwardHeight) = RunStandardJump(1, 1);
            var (reverse, reverseHeight) = RunStandardJump(1, -1);
            Assert.That(forward - reverse, Is.GreaterThan(.35f));
            Assert.That(reverseHeight - forwardHeight, Is.GreaterThan(.15f));
        }

        [TestCase(1, false)]
        [TestCase(-1, true)]
        public void OnlyTheHighBackflip_ReachesTheLedgeFromBesideIt(int facing, bool landsOnLedge)
        {
            var harness = CreateHarness(CreateWeapon("weapon.test.high-ledge"), jumpTestArchetype: PrototypeArchetypeLibrary.Striker);
            // The test floor is y=-1 and the ledge is 1.24 world units above it.
            harness.Terrain.StampSolidRect(new Vector2(1.36f, -.38f), new Vector2(2f, 1.24f));
            var unit = harness.State.GetUnit("player.test.01");
            var motor = harness.Motors[unit.UnitId];
            unit.MoveTo(new Vector2(0f, -.5f));
            motor.Teleport(unit.Position);
            unit.SetFacing(facing);

            Assert.That(harness.Simulation.TryStartJump(1), Is.EqualTo(BattleJumpOutcome.Jumped));
            TickMany(harness.Simulation, 300, 1f / 120f);
            Assert.That(motor.IsStable, Is.True);
            Assert.That(unit.Position.y > .60f, Is.EqualTo(landsOnLedge), unit.Position.ToString());
        }

        [Test]
        public void TurnTo_ChangesFacingWithoutTranslatingTheUnit()
        {
            var harness = CreateHarness(CreateWeapon("weapon.test.turn"));
            SettleUnits(harness);
            var unit = harness.State.GetUnit("player.test.01");
            var start = unit.Position;
            Assert.That(harness.Simulation.TurnTo(-unit.FacingDirectionX), Is.True);
            TickMany(harness.Simulation, 60, 1f / 120f);
            Assert.That(unit.FacingDirectionX, Is.EqualTo(-1));
            Assert.That(unit.Position, Is.EqualTo(start));
        }

        [Test]
        public void StandardJump_TurnsUnitTowardsJumpDirection()
        {
            var harness = CreateHarness(CreateWeapon("weapon.test.jumpface"));
            SettleUnits(harness);
            var unit = harness.State.GetUnit("player.test.01");
            Assert.AreEqual(1, unit.FacingDirectionX);

            Assert.AreEqual(BattleJumpOutcome.Jumped, harness.Simulation.TryStartJump(-1));

            Assert.AreEqual(-1, unit.FacingDirectionX);
        }

        [Test]
        public void StandardJump_WhileAirborne_IsRejected()
        {
            var harness = CreateHarness(CreateWeapon("weapon.test.jumpair"));
            SettleUnits(harness);

            Assert.AreEqual(BattleJumpOutcome.Jumped, harness.Simulation.TryStartJump(1));
            Assert.IsTrue(harness.Simulation.CanAcceptMovementInput(),
                "held movement input remains accepted while the motor is airborne");
            Assert.IsFalse(harness.Simulation.CanUseMovement(),
                "the airborne motor cannot execute another jump until it lands");
            Assert.AreEqual(BattleJumpOutcome.NotAllowed, harness.Simulation.TryStartJump(1));
        }

        [Test]
        public void StandardJump_HorizontalLaunchSpeedStaysBelowRunningSpeed()
        {
            var harness = CreateHarness(CreateWeapon("weapon.test.jumpspeed"));
            SettleUnits(harness);
            var motor = harness.Motors["player.test.01"];

            Assert.AreEqual(BattleJumpOutcome.Jumped, harness.Simulation.TryStartJump(1));

            Assert.LessOrEqual(Mathf.Abs(motor.Velocity.x), motor.Profile.WalkSpeed * 0.9f + 0.001f,
                "the standard jump must remain slower than normal walking");
        }

        [Test]
        public void Backflip_HorizontalSpeedRemainsCappedThroughTheWholeArc()
        {
            var archetype = new CharacterArchetype("archetype.long-backflip", string.Empty,
                100, 1f, 3f, 2f, .4f, 1.6f, .9f, 8f, 1.4f);
            var harness = CreateHarness(CreateWeapon("weapon.test.backflip-speed"), jumpTestArchetype: archetype);
            SettleUnits(harness);
            var motor = harness.Motors["player.test.01"];
            float startX = motor.Position.x;
            float peakSpeed = 0f;

            Assert.That(harness.Simulation.TryStartJump(-1), Is.EqualTo(BattleJumpOutcome.Jumped));
            for (int i = 0; i < 240 && motor.IsJumping; ++i)
            {
                harness.Simulation.Tick(1f / 120f);
                peakSpeed = Mathf.Max(peakSpeed, Mathf.Abs(motor.Velocity.x));
            }

            float speedLimit = motor.Profile.WalkSpeed * BattleSimulation.StandardJumpHorizontalSpeedRatio;
            Assert.That(peakSpeed, Is.InRange(speedLimit * .9f, speedLimit + .001f));
            Assert.That(motor.IsStable, Is.True);
            Assert.That(startX - motor.Position.x, Is.GreaterThan(.5f));
        }

        [Test]
        public void PlayerTurnTimer_ContinuesWhileJumping()
        {
            var harness = CreateHarness(CreateWeapon("weapon.test.jumptimer"));
            SettleUnits(harness);
            var before = harness.Simulation.MovementTimeRemaining;

            Assert.AreEqual(BattleJumpOutcome.Jumped, harness.Simulation.TryStartJump(1));
            harness.Simulation.Tick(0.1f);
            harness.Simulation.Tick(0.1f);
            harness.Simulation.Tick(0.1f);

            Assert.Less(harness.Simulation.MovementTimeRemaining, before - 0.25f,
                "jump time is part of the real player turn timer");
        }

        private static (float Displacement, float Height) RunStandardJump(int direction, int facing)
        {
            var harness = CreateHarness(CreateWeapon("weapon.test.angledjump"), jumpTestArchetype: PrototypeArchetypeLibrary.Striker);
            SettleUnits(harness);
            var unit = harness.State.GetUnit("player.test.01");
            var start = unit.Position;
            unit.SetFacing(facing);
            float highest = start.y;

            Assert.AreEqual(BattleJumpOutcome.Jumped, harness.Simulation.TryStartJump(direction));
            harness.Simulation.Tick(1f / 120f);
            for (var i = 0; i < 2400 && harness.Simulation.HasActiveMotion; i++)
            {
                harness.Simulation.Tick(1f / 120f);
                highest = Mathf.Max(highest, unit.Position.y);
            }

            Assert.IsFalse(harness.Simulation.HasActiveMotion, "the jump settles back on the ground");
            return (unit.Position.x - start.x, highest - start.y);
        }

        /// <summary>
        /// Spends the player's action with a harmless flat shot and ticks until
        /// the turn hands over, so movement can be exercised on the opponent's turn.
        /// </summary>
        private static void AdvanceToOpponentTurn(Harness harness)
        {
            SettleUnits(harness);

            // Fire away from the opponent so the shot resolves by timeout without
            // touching it; the resolved shot advances the turn to the opponent.
            var fired = harness.Simulation.TryFire(new AimState(new Vector2(-3f, 0f), Vector2.left, 6f, true));
            Assert.AreEqual(BattleFireOutcome.Fired, fired.Outcome);
            for (var i = 0; i < 600 && harness.State.Turn.ActiveTeam != BattleTeamId.Opponent; i++)
            {
                harness.Simulation.Tick(1f / 120f);
            }

            Assert.AreEqual(BattleTeamId.Opponent, harness.State.Turn.ActiveTeam,
                "the player's shot resolves and hands the turn to the opponent");
            SettleUnits(harness);
        }

        private static void SettleUnits(Harness harness)
        {
            foreach (var motor in harness.Motors.Values)
            {
                motor.WakeIfUnsupported();
            }

            for (var i = 0; i < 1200 && harness.Simulation.HasActiveMotion; i++)
            {
                harness.Simulation.Tick(1f / 120f);
            }

            Assert.IsFalse(harness.Simulation.HasActiveMotion, "units settle on the ground before the scenario starts");
        }

        [Test]
        public void CoverWeapon_Fired_StampsTerrainMask()
        {
            var coverWeapon = CreateWeapon("weapon.test.cover", WeaponRole.CoverTool, damage: 0, impactRadius: 1.5f);
            var harness = CreateHarness(coverWeapon);

            var coverDeployed = false;
            var coverPosition = Vector2.zero;
            harness.Simulation.CoverDeployed += e =>
            {
                coverDeployed = true;
                coverPosition = e.Position;
            };

            var aim = new AimState(new Vector2(-3f, 1f), Vector2.right, 14f, true);
            var result = harness.Simulation.TryFire(aim);

            Assert.AreEqual(BattleFireOutcome.UtilityUsed, result.Outcome);
            Assert.IsTrue(coverDeployed);
            Assert.IsTrue(harness.Terrain.Grid.IsSolidWorld(coverPosition), "cover placement stamped solid into the terrain mask");
            Assert.IsTrue(harness.Simulation.IsAttackCommitted);
            Assert.IsTrue(harness.Simulation.IsPlayerRetreatActive, "cover uses the shared movement-only retreat window");
            Assert.IsTrue(harness.Simulation.CanAcceptMovementInput());
            Assert.AreEqual(BattleFireOutcome.Blocked, harness.Simulation.TryFire(aim).Outcome);
            TickMany(harness.Simulation, 600, 1f / 120f);
            Assert.AreEqual(BattleTeamId.Opponent, harness.State.Turn.ActiveTeam);
        }

        [TestCase(0f)]
        [TestCase(90f)]
        public void CanonicalBarrier_FireUsesThePreviewCenter(float angle)
        {
            var weapon = System.Array.Find(PrototypeWeaponLibrary.CreateAll(),
                item => item.WeaponId == "weapon.titanium-barrier");
            var harness = CreateHarness(weapon);
            harness.Simulation.ConfigureTitaniumBarrier(Resources.Load<Texture2D>("UI/Weapons/titanium_barrier"));
            var requestedCenter = new Vector2(0f, 3f);
            var direction = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            CoverDeployedEvent deployed = default;
            harness.Simulation.CoverDeployed += value => deployed = value;

            Assert.That(harness.Simulation.TryFire(new AimState(requestedCenter, direction, 0.5f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(Vector2.Distance(deployed.Position, requestedCenter), Is.LessThan(0.001f),
                "the confirmed beam must be placed exactly where its preview was");
            Assert.That(harness.Simulation.ProjectilesInFlight, Is.Zero);
            Assert.That(harness.Simulation.IsAttackCommitted, Is.False, "placing the beam does not end the turn");
            Assert.That(harness.State.Turn.ActionSpent, Is.False);
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));
            Assert.That(deployed.Size, Is.EqualTo(TitaniumBarrierRules.Size(0.5f)));
            Assert.That(harness.Simulation.TitaniumBarrierBaseSize.x, Is.EqualTo(1.10f).Within(0.001f),
                "the base size is twice the button icon");
            Assert.That(harness.Simulation.ActiveInventory.GetSelectedRemainingAmmo(), Is.EqualTo(1));
            harness.Terrain.Dispose();
        }

        [Test]
        public void CanonicalBarrier_HasOnePurchasedSizeFeatureAtRankFive()
        {
            Assert.That(WeaponProgressionCatalog.TryGet("weapon.titanium-barrier", out var definition), Is.True);
            Assert.That(definition.TryGetEvolutionOption(5, "size-unlock", out _), Is.True);
            Assert.That(definition.Special5PurchaseCount, Is.EqualTo(1));
            Assert.That(definition.Special10PurchaseCount, Is.Zero);
        }

        [TestCase(false, 0, 1f)]
        [TestCase(false, 4, 1f)]
        [TestCase(true, 0, 1.1f)]
        [TestCase(true, 1, 1.2f)]
        [TestCase(true, 2, 1.3f)]
        [TestCase(true, 3, 1.4f)]
        [TestCase(true, 4, 1.5f)]
        public void CanonicalBarrier_SizeLimitRequiresPurchaseAndEachRadiusStep(bool unlocked, int radius, float expected)
        {
            var weapon = System.Array.Find(PrototypeWeaponLibrary.CreateAll(), item => item.WeaponId == TitaniumBarrierRules.WeaponId);
            var progress = new SaveWeaponProgressData { weaponId = weapon.WeaponId, rank = 6 + radius };
            progress.EnsureDefaults();
            for (var i = 0; i < 4; i++) progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData
                { rank = i + 2, path = (int)WeaponUpgradePath.Loadout });
            for (var i = 0; i < radius; i++) progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData
                { rank = i + 7, path = (int)WeaponUpgradePath.Radius });
            if (unlocked) progress.evolutionChoices.Add(new SaveWeaponEvolutionChoiceData
                { rank = 5, optionId = TitaniumBarrierRules.SizeFeatureId });
            var harness = CreateHarness(weapon, playerWeaponProgress: progress);
            harness.Simulation.ConfigureTitaniumBarrier(Resources.Load<Texture2D>("UI/Weapons/titanium_barrier"));
            CoverDeployedEvent deployed = default;
            harness.Simulation.CoverDeployed += value => deployed = value;
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(0f, 3f), Vector2.right, 9f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(deployed.Size.x / harness.Simulation.TitaniumBarrierBaseSize.x, Is.EqualTo(expected).Within(0.001f));
            Assert.That(WeaponProgressionCatalog.TryGet(weapon.WeaponId, out var definition), Is.True);
            Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(weapon, definition, progress, WeaponUpgradePath.Radius),
                Is.EqualTo(weapon.ImpactRadius * expected).Within(0.001f));
            harness.Terrain.Dispose();
        }

        [TestCase(0f)]
        [TestCase(45f)]
        [TestCase(90f)]
        [TestCase(180f)]
        public void CanonicalBarrier_CollisionFollowsSpriteAndCarvingSurvivesRefresh(float angle)
        {
            var weapon = System.Array.Find(PrototypeWeaponLibrary.CreateAll(), item => item.WeaponId == TitaniumBarrierRules.WeaponId);
            var harness = CreateHarness(weapon);
            harness.Simulation.ConfigureTitaniumBarrier(Resources.Load<Texture2D>("UI/Weapons/titanium_barrier"));
            var center = new Vector2(0f, 3f);
            var axis = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            CoverDeployedEvent deployed = default;
            harness.Simulation.CoverDeployed += value => deployed = value;
            Assert.That(harness.Simulation.TryFire(new AimState(center, axis, 1f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            var surface = deployed.Surface;
            Assert.That(harness.Terrain.Grid.IsSolidWorld(center), Is.True);
            var emptyCorner = center + axis * (-surface.Size.x * 0.4f)
                + new Vector2(-axis.y, axis.x) * (surface.Size.y * 0.4f);
            Assert.That(harness.Terrain.Grid.IsSolidWorld(emptyCorner), Is.False, "transparent art must not be an invisible box");
            Assert.That(harness.Terrain.Grid.Raycast(center - axis * 2f, center + axis * 2f, out _), Is.True,
                "shots collide with the placed beam");
            harness.Terrain.RefreshMovingSpriteSurfaces();
            Assert.That(harness.Terrain.Grid.IsSolidWorld(center), Is.True);
            Assert.That(harness.Terrain.ApplyCrater(center, 0.13f), Is.True);
            Assert.That(surface.Sprite.texture.GetPixel(surface.Sprite.texture.width / 2,
                surface.Sprite.texture.height / 2).a, Is.Zero);
            Assert.That(harness.Terrain.Grid.IsSolidWorld(center), Is.False);
            harness.Terrain.RefreshMovingSpriteSurfaces();
            Assert.That(harness.Terrain.Grid.IsSolidWorld(center), Is.False, "refresh must not resurrect a carved beam");
            Assert.That(surface.Center, Is.EqualTo(center), "beam remains stationary");
            harness.Terrain.Dispose();
        }

        [Test]
        public void CanonicalBarrier_InvalidPlacementDoesNotConsumeAmmoOrAction()
        {
            var weapon = System.Array.Find(PrototypeWeaponLibrary.CreateAll(), item => item.WeaponId == TitaniumBarrierRules.WeaponId);
            var harness = CreateHarness(weapon);
            harness.Simulation.ConfigureTitaniumBarrier(Resources.Load<Texture2D>("UI/Weapons/titanium_barrier"));
            foreach (var center in new[] { new Vector2(0f, -3f), new Vector2(30f, 3f), new Vector2(-3f, 0f) })
                Assert.That(harness.Simulation.TryFire(new AimState(center, Vector2.right, 1f, true)).Outcome,
                    Is.EqualTo(BattleFireOutcome.Blocked));
            Assert.That(harness.Simulation.ActiveInventory.GetSelectedRemainingAmmo(), Is.EqualTo(2));
            Assert.That(harness.Simulation.IsAttackCommitted, Is.False);
            harness.Terrain.Dispose();
        }

        [Test]
        public void RepairKit_UsesWithoutAimAndKeepsPlayerTurn()
        {
            var repair = CreateWeapon("weapon.heal", WeaponRole.DefensiveTool, damage: 34, ammo: 1);
            var harness = CreateHarness(repair);
            var player = harness.State.GetUnit("player.test.01");
            player.ApplyDamage(50, "test.damage");

            var result = harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false));

            Assert.AreEqual(BattleFireOutcome.UtilityUsed, result.Outcome);
            Assert.AreEqual(75, player.Health);
            Assert.AreEqual(BattleTeamId.Player, harness.State.Turn.ActiveTeam);
            Assert.IsTrue(harness.Simulation.CanAcceptMovementInput());
            Assert.IsFalse(harness.Simulation.ActiveInventory.CanFireSelected);
        }

        [Test]
        public void CanonicalMine_HasFourChargesAndNoLoadoutPurchases()
        {
            var mine = System.Array.Find(PrototypeWeaponLibrary.CreateAll(), w => w.WeaponId == "weapon.mine");
            Assert.That(mine.AmmoCount, Is.EqualTo(4));
            Assert.That(WeaponProgressionCatalog.TryGet(mine.WeaponId, out var definition), Is.True);
            Assert.That(definition.LoadoutUpgradeLimit, Is.Zero);
            Assert.That(mine.ImpactRadius, Is.EqualTo(PrototypeWeaponLibrary.SharedExplosionRadius));
        }

        [Test]
        public void CanonicalRepair_HealsOnlyOwnerFromMaxHealth()
        {
            var repair = System.Array.Find(PrototypeWeaponLibrary.CreateAll(), w => w.WeaponId == "weapon.heal");
            var harness = CreateHarness(repair, secondPlayerPosition: new Vector2(-3.4f, 0f));
            var owner = harness.State.GetUnit("player.test.01");
            var ally = harness.State.GetUnit("player.test.02");
            owner.ApplyDamage(80, "test");
            ally.ApplyDamage(80, "test");
            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.right, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(owner.Health, Is.EqualTo(45));
            Assert.That(ally.Health, Is.EqualTo(20));
        }

        [Test]
        public void CanonicalDisc_HasSharedExplosionRadius()
        {
            var disc = System.Array.Find(PrototypeWeaponLibrary.CreateAll(), w => w.WeaponId == "weapon.titanium-disc");
            Assert.That(disc.ImpactRadius, Is.EqualTo(PrototypeWeaponLibrary.SharedExplosionRadius));
        }

        [TestCase(100, 0, 25)]
        [TestCase(1000, 0, 250)]
        [TestCase(1000, 1, 275)]
        [TestCase(1000, 4, 350)]
        public void CanonicalRepair_CoreScalesHealingFromOwnerMaxHp(int maxHp, int core, int expected)
        {
            var repair = System.Array.Find(PrototypeWeaponLibrary.CreateAll(), w => w.WeaponId == "weapon.heal");
            var harness = CreateHarness(repair, playerWeaponProgress: PurchasedBaseStats(repair.WeaponId, core, 0),
                playerMaxHealth: maxHp);
            var owner = harness.State.GetUnit("player.test.01");
            owner.ApplyDamage(maxHp - 1, "test");
            harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.right, 0f, false));
            Assert.That(owner.Health, Is.EqualTo(1 + expected));
            Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(repair, null,
                PurchasedBaseStats(repair.WeaponId, core, 0), WeaponUpgradePath.Core),
                Is.EqualTo(25f + core * 2.5f));
        }

        [Test]
        public void CanonicalRepair_CapsHealingAndStillGrantsProtectionAtFullHp()
        {
            var repair = System.Array.Find(PrototypeWeaponLibrary.CreateAll(), w => w.WeaponId == "weapon.heal");
            var evolutions = new Dictionary<string, WeaponEvolutionProfile>
            {
                [repair.WeaponId] = new WeaponEvolutionProfile(1, 0f, 1f, repairProtectionTurns: 1)
            };
            var shot = CreateWeapon("weapon.test.protection", damage: 40, impactRadius: 2f, gravityScale: 0f);
            var harness = CreateHarness(repair, shot, playerWeaponEvolutions: evolutions);
            var owner = harness.State.GetUnit("player.test.01");
            harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.right, 0f, false));
            Assert.That(owner.Health, Is.EqualTo(owner.MaxHealth));
            harness.Simulation.Spawn(new ProjectileSpawnRequest(shot.CreateProjectileDefinition(),
                "opponent.test.01", owner.Position, Vector2.zero, 0.2f, Color.white));
            TickMany(harness.Simulation, 1, 1f / 120f);
            Assert.That(owner.Health, Is.EqualTo(80), "The protective upgrade works even when the initial repair restored zero HP.");
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void CanonicalMine_ActualDamageInterruptsEitherSideAndEscapeAvoidsIt(bool hitOwner, bool escape)
        {
            var mine = System.Array.Find(PrototypeWeaponLibrary.CreateAll(), w => w.WeaponId == "weapon.mine");
            var harness = CreateHarness(mine);
            SettleUnits(harness);
            harness.State.SetTurn(new TurnState(BattleTeamId.Player, "player.test.01", 2, false));
            Vector2? landed = null;
            var triggered = false;
            var exploded = false;
            harness.Simulation.MineDeployed += value => landed = value.Point;
            harness.Simulation.MineTriggered += _ => triggered = true;
            harness.Simulation.ProjectileExploded += (_, value) => { if (value.Damage > 0) exploded = true; };
            harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.right, 0f, false));
            for (var i = 0; i < 240 && !landed.HasValue; i++) harness.Simulation.Tick(1f / 120f);
            Assert.That(landed.HasValue, Is.True);
            MoveTestUnit(harness, "player.test.01", new Vector2(-8f, -0.49f));
            var victimId = hitOwner ? "player.test.01" : "opponent.test.01";
            var victimTeam = hitOwner ? BattleTeamId.Player : BattleTeamId.Opponent;
            MoveTestUnit(harness, victimId, landed.Value +
                (escape ? new Vector2(1.15f, 0.35f) : Vector2.up * 0.5f));
            harness.State.SetTurn(new TurnState(victimTeam, victimId, 2, false));
            for (var i = 0; i < 300 && !triggered; i++) harness.Simulation.Tick(1f / 120f);
            Assert.That(triggered, Is.True);
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(victimTeam), "Arming alone must not end the turn.");
            if (escape)
            {
                harness.Simulation.Walk(1, 0f);
                TickMany(harness.Simulation, 105, 1f / 120f);
                harness.Simulation.Walk(0, 0f);
                TickMany(harness.Simulation, 30, 1f / 120f);
            }
            else TickMany(harness.Simulation, 135, 1f / 120f);
            var victim = harness.State.GetUnit(victimId);
            Assert.That(exploded, Is.True);
            if (escape)
            {
                Assert.That(victim.Health, Is.EqualTo(victim.MaxHealth));
                Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(victimTeam));
            }
            else
            {
                Assert.That(victim.Health, Is.LessThan(victim.MaxHealth));
                Assert.That(harness.State.Turn.ActiveTeam, Is.Not.EqualTo(victimTeam));
            }
        }

        [Test]
        public void CanonicalMine_AllFourPlacementsLeaveARegularAttackAvailable()
        {
            var mine = System.Array.Find(PrototypeWeaponLibrary.CreateAll(), w => w.WeaponId == "weapon.mine");
            var shot = System.Array.Find(PrototypeWeaponLibrary.CreateAll(), w => w.WeaponId == "weapon.impulse");
            var harness = CreateHarness(mine, shot);
            SettleUnits(harness);
            harness.State.SetTurn(new TurnState(BattleTeamId.Player, "player.test.01", 2, false));
            var inventory = harness.Simulation.ActiveInventory;
            Assert.That(inventory.TryAddTemporaryWeapon(shot, -1), Is.True);
            var deployed = 0;
            harness.Simulation.MineDeployed += _ => deployed++;
            for (var i = 0; i < 4; i++) Assert.That(harness.Simulation.TryFire(
                new AimState(Vector2.zero, Vector2.right, 0f, false)).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            MoveTestUnit(harness, "player.test.01", new Vector2(-8f, -0.49f));
            for (var i = 0; i < 240 && deployed < 4; i++) harness.Simulation.Tick(1f / 120f);
            Assert.That(deployed, Is.EqualTo(4));
            Assert.That(inventory.GetRemainingAmmo(mine), Is.Zero);
            Assert.That(harness.State.Turn.ActionSpent, Is.False);
            inventory.Select(1);
            Assert.That(harness.Simulation.TryFire(new AimState(
                new Vector2(-8f, 2f), Vector2.up, 1f, true)).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            harness.Simulation.EndActiveTurn();
            Assert.That(inventory.GetRemainingAmmo(mine), Is.Zero, "The stock is per battle, not per turn.");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CanonicalMine_PurchasedAlliedSafetyKeepsAlliesSafe(bool explosionImmunity)
        {
            var mine = System.Array.Find(PrototypeWeaponLibrary.CreateAll(), w => w.WeaponId == "weapon.mine");
            var evolution = new WeaponEvolutionProfile(1, 0f, 1f,
                mineTriggersEnemiesOnly: true, mineAlliesImmuneToExplosion: explosionImmunity);
            var harness = CreateHarness(mine, playerWeaponEvolutions:
                new Dictionary<string, WeaponEvolutionProfile> { [mine.WeaponId] = evolution });
            SettleUnits(harness);
            harness.State.SetTurn(new TurnState(BattleTeamId.Player, "player.test.01", 2, false));
            Vector2? landed = null;
            var triggered = false;
            harness.Simulation.MineDeployed += value => landed = value.Point;
            harness.Simulation.MineTriggered += _ => triggered = true;
            harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.right, 0f, false));
            for (var i = 0; i < 240 && !landed.HasValue; i++) harness.Simulation.Tick(1f / 120f);
            Assert.That(landed.HasValue, Is.True);
            MoveTestUnit(harness, "player.test.01", landed.Value + new Vector2(-0.35f, 0.5f));
            TickMany(harness.Simulation, 120, 1f / 120f);
            Assert.That(triggered, Is.False, "ally_safe prevents an allied proximity trigger.");
            if (!explosionImmunity) return;
            MoveTestUnit(harness, "opponent.test.01", landed.Value + new Vector2(0.35f, 0.5f));
            TickMany(harness.Simulation, 375, 1f / 120f);
            Assert.That(triggered, Is.True);
            Assert.That(harness.State.GetUnit("player.test.01").Health, Is.EqualTo(100));
            Assert.That(harness.Motors["player.test.01"].Velocity.x, Is.EqualTo(0f).Within(0.001f));
            Assert.That(harness.State.GetUnit("opponent.test.01").Health, Is.LessThan(100));
        }

        [TestCase(0, 54, 1.55f)]
        [TestCase(1, 81, 1.705f)]
        [TestCase(4, 540, 2.17f)]
        public void CanonicalMine_PurchasedCoreAndRadiusAffectItsActualExplosion(int purchases, int damage, float radius)
        {
            var mine = System.Array.Find(PrototypeWeaponLibrary.CreateAll(), w => w.WeaponId == "weapon.mine");
            var harness = CreateHarness(mine, playerWeaponProgress: PurchasedBaseStats(mine.WeaponId, purchases, purchases));
            SettleUnits(harness);
            harness.State.SetTurn(new TurnState(BattleTeamId.Player, "player.test.01", 2, false));
            Vector2? landed = null;
            ProjectileImpact? impact = null;
            var crater = 0f;
            harness.Simulation.MineDeployed += value => landed = value.Point;
            harness.Simulation.ProjectileExploded += (_, value) => { if (value.Damage > 0) impact = value; };
            harness.Simulation.TerrainCraterApplied += (_, _, value) => crater = value;
            harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.right, 0f, false));
            for (var i = 0; i < 240 && !landed.HasValue; i++) harness.Simulation.Tick(1f / 120f);
            Assert.That(landed.HasValue, Is.True);
            MoveTestUnit(harness, "player.test.01", new Vector2(-8f, -0.49f));
            MoveTestUnit(harness, "opponent.test.01", landed.Value + Vector2.up * 0.5f);
            for (var i = 0; i < 480 && !impact.HasValue; i++) harness.Simulation.Tick(1f / 120f);
            Assert.That(impact.HasValue, Is.True);
            Assert.That(impact.Value.Damage, Is.EqualTo(damage));
            Assert.That(impact.Value.ImpactRadius, Is.EqualTo(radius).Within(0.001f));
            Assert.That(crater, Is.EqualTo(radius * 0.62f).Within(0.001f));
        }

        [TestCase(0)]
        [TestCase(2)]
        public void Shuriken_ThreeIndependentThrowsEndAtFirstContact(int radiusPurchases)
        {
            var weapon = System.Array.Find(PrototypeWeaponLibrary.CreateAll(), value => value.WeaponId == "weapon.titanium-disc");
            var progress = PurchasedBaseStats(weapon.WeaponId, 0, radiusPurchases);
            var harness = CreateHarness(weapon, playerWeaponProgress: progress);
            harness.Terrain.StampSolidRect(new Vector2(-.5f, 2f), new Vector2(.3f, 3f));
            var impacts = 0;
            harness.Simulation.ProjectileExploded += (_, impact) =>
            {
                if (impact.ProjectileId == "projectile.weapon.titanium-disc") impacts++;
            };
            var aim = new AimState(new Vector2(-3f, 2f), Vector2.right, 99f, true);
            for (var shot = 1; shot <= 3; shot++)
            {
                Assert.That(harness.Simulation.TryFire(aim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
                var projectile = harness.Simulation.Projectiles.Single();
                Assert.That(projectile.Definition.Radius,
                    Is.EqualTo(weapon.ProjectileRadius * (1f + radiusPurchases * .10f)).Within(.001f));
                for (var i = 0; i < 100 && harness.Simulation.HasProjectilesInFlight; i++)
                    harness.Simulation.Tick(1f / 120f);
                Assert.That(projectile.BounceCount, Is.Zero);
                Assert.That(impacts, Is.EqualTo(shot));
                Assert.That(harness.Simulation.CanContinueRepeatedShot, Is.EqualTo(shot < 3));
                Assert.That(harness.Terrain.Grid.IsSolidWorld(new Vector2(-.5f, 2f)), Is.True);
            }
            Assert.That(harness.Simulation.TryFire(aim).Outcome, Is.EqualTo(BattleFireOutcome.Blocked));
        }

        private static SaveWeaponProgressData PurchasedBaseStats(string id, int core, int radius)
        {
            var progress = new SaveWeaponProgressData { weaponId = id, rank = 1 + core + radius,
                upgradeChoices = new List<SaveWeaponUpgradeChoiceData>() };
            for (var i = 0; i < core + radius; i++) progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData
            { rank = i + 2, path = (int)(i < core ? WeaponUpgradePath.Core : WeaponUpgradePath.Radius) });
            return progress;
        }

        private static void MoveTestUnit(Harness harness, string id, Vector2 position)
        {
            harness.State.GetUnit(id).MoveTo(position);
            harness.Motors[id].Teleport(position);
        }

        [Test]
        public void C4_DropsWithoutAim_AllowsEscape_ThenExplodesAndEndsTurn()
        {
            var c4 = CreateWeapon("weapon.c4", WeaponRole.ShortRangeBurst, damage: 74, ammo: 1);
            var harness = CreateHarness(c4);
            var player = harness.State.GetUnit("player.test.01");
            SettleUnits(harness);
            var startX = player.Position.x;
            var exploded = false;
            harness.Simulation.ProjectileExploded += (id, impact) => exploded = true;

            var result = harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false));

            Assert.AreEqual(BattleFireOutcome.UtilityUsed, result.Outcome);
            Assert.IsTrue(harness.Simulation.HasPendingGroundAction);
            Assert.AreEqual(BattleTeamId.Player, harness.State.Turn.ActiveTeam);
            Assert.AreEqual(BattleWalkOutcome.Moved, harness.Simulation.Walk(-1, 0f));
            TickMany(harness.Simulation, 30, 1f / 120f);
            harness.Simulation.Walk(0, 0f);
            Assert.Less(player.Position.x, startX, "the player can move away while the fuse is burning");
            Assert.IsFalse(exploded);

            TickMany(harness.Simulation, 340, 1f / 120f);
            Assert.IsTrue(exploded);
            Assert.IsFalse(harness.Simulation.HasPendingGroundAction);
            TickMany(harness.Simulation, 380, 1f / 120f);
            Assert.AreEqual(BattleTeamId.Opponent, harness.State.Turn.ActiveTeam);
        }

        [Test]
        public void C4Evolutions_ApplyConfiguredDamageRadiusAndKnockback()
        {
            var weapon = CreateWeapon("weapon.c4", WeaponRole.ShortRangeBurst, damage: 74, impactRadius: 1.85f, ammo: 1);
            var enhanced = DetonateC4(weapon, new WeaponEvolutionProfile(
                1,
                0f,
                1f,
                c4DamageMultiplier: 1.15f,
                c4ImpactRadiusMultiplier: 1.3f));
            var shockwave = DetonateC4(weapon, new WeaponEvolutionProfile(
                1,
                0f,
                3f,
                c4ImpactRadiusMultiplier: 0.85f));

            Assert.That(enhanced.Damage, Is.EqualTo(86));
            Assert.That(enhanced.ImpactRadius, Is.EqualTo(2.405f).Within(0.0001f));
            Assert.That(enhanced.KnockbackMultiplier, Is.EqualTo(1.5f).Within(0.0001f));
            Assert.That(shockwave.Damage, Is.EqualTo(74));
            Assert.That(shockwave.ImpactRadius, Is.EqualTo(1.5725f).Within(0.0001f));
            Assert.That(shockwave.KnockbackMultiplier, Is.EqualTo(4.5f).Within(0.0001f));
        }

        [TestCase(0, 65, 1.9375f)]
        [TestCase(1, 98, 2.13125f)]
        [TestCase(4, 650, 2.7125f)]
        public void C4_PurchasedCoreAndRadiusAffectRealExplosionWithoutAim(
            int purchases, int expectedDamage, float expectedRadius)
        {
            var c4 = System.Array.Find(PrototypeWeaponLibrary.CreateAll(),
                weapon => weapon.WeaponId == "weapon.c4");
            var progress = new SaveWeaponProgressData
            {
                weaponId = c4.WeaponId,
                rank = 1 + purchases * 2,
                upgradeChoices = new List<SaveWeaponUpgradeChoiceData>()
            };
            for (var rank = 2; rank <= progress.rank; rank++)
            {
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData
                {
                    rank = rank,
                    path = (int)(rank % 2 == 0 ? WeaponUpgradePath.Core : WeaponUpgradePath.Radius)
                });
            }

            var harness = CreateHarness(c4, playerWeaponProgress: progress);
            var craterRadius = 0f;
            var explosion = default(ProjectileImpact);
            harness.Simulation.TerrainCraterApplied += (_, _, radius) => craterRadius = radius;
            harness.Simulation.ProjectileExploded += (_, impact) => explosion = impact;
            Assert.That(harness.Simulation.TryFire(new AimState(
                Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            TickMany(harness.Simulation, 365, 1f / 120f);

            Assert.That(explosion.Damage, Is.EqualTo(expectedDamage));
            Assert.That(explosion.ImpactRadius, Is.EqualTo(expectedRadius).Within(0.0001f));
            Assert.That(explosion.KnockbackMultiplier, Is.EqualTo(1.5f));
            Assert.That(craterRadius, Is.EqualTo(expectedRadius * 0.62f).Within(0.0001f));
            Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(c4, null, progress,
                WeaponUpgradePath.Radius), Is.EqualTo(expectedRadius).Within(0.0001f));
        }

        private static ProjectileImpact DetonateC4(WeaponDefinition weapon, WeaponEvolutionProfile evolution)
        {
            var harness = CreateHarness(weapon, playerWeaponEvolutions: new Dictionary<string, WeaponEvolutionProfile>
            {
                [weapon.WeaponId] = evolution
            });
            var hasImpact = false;
            var impact = default(ProjectileImpact);
            harness.Simulation.ProjectileExploded += (id, resolvedImpact) =>
            {
                hasImpact = true;
                impact = resolvedImpact;
            };

            Assert.That(
                harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            TickMany(harness.Simulation, 365, 1f / 120f);

            Assert.That(hasImpact, Is.True);
            return impact;
        }

        [Test]
        public void Blaster_KeepsBurstAvailableUntilThirdResolvedShot()
        {
            var blaster = CreateWeapon(
                "weapon.blaster-caset",
                WeaponRole.DirectProjectile,
                ammo: 3,
                gravityScale: 0f,
                timeoutSeconds: 0.12f);
            var harness = CreateHarness(blaster);
            var aim = new AimState(new Vector2(-3f, 4f), Vector2.up, 14f, true);

            Assert.That(harness.Simulation.GetVisibleBlasterCharges(blaster, BattleTeamId.Player), Is.EqualTo(3));
            for (var shot = 1; shot <= 3; shot++)
            {
                Assert.AreEqual(BattleFireOutcome.Fired, harness.Simulation.TryFire(aim).Outcome);
                Assert.That(harness.Simulation.GetVisibleBlasterCharges(blaster, BattleTeamId.Player), Is.EqualTo(3 - shot));
                Assert.AreEqual(shot < 3, harness.Simulation.CanContinueBlasterBurst);
                // The third shot ends the burst: its impact starts the retreat
                // window, so give it three extra seconds to hand the turn over.
                TickMany(harness.Simulation, shot < 3 ? 20 : 400, 1f / 120f);
                Assert.AreEqual(shot < 3 ? BattleTeamId.Player : BattleTeamId.Opponent, harness.State.Turn.ActiveTeam);
            }
        }

        [Test]
        public void Blaster_OutOfAmmoMidBurst_EndsTurnAfterImpact()
        {
            var blaster = CreateWeapon(
                "weapon.blaster-caset",
                WeaponRole.DirectProjectile,
                ammo: 1,
                gravityScale: 0f,
                timeoutSeconds: 0.12f);
            var harness = CreateHarness(blaster);

            Assert.AreEqual(
                BattleFireOutcome.Fired,
                harness.Simulation.TryFire(new AimState(new Vector2(-3f, 4f), Vector2.up, 14f, true)).Outcome);
            Assert.IsFalse(harness.Simulation.CanContinueBlasterBurst);
            TickMany(harness.Simulation, 400, 1f / 120f);
            Assert.AreEqual(
                BattleTeamId.Opponent,
                harness.State.Turn.ActiveTeam,
                "the turn does not hang when the magazine empties mid-burst");
        }

        [TestCase(6)]
        [TestCase(9)]
        public void Blaster_EvolvedQuantityBranchExtendsBurstToConfiguredShotCount(int shotCount)
        {
            var blaster = CreateWeapon(
                "weapon.blaster-caset",
                WeaponRole.DirectProjectile,
                ammo: shotCount,
                gravityScale: 0f,
                timeoutSeconds: 0.12f);
            var evolutions = new Dictionary<string, WeaponEvolutionProfile>
            {
                [blaster.WeaponId] = new WeaponEvolutionProfile(1, 0f, 1f, shotCount)
            };
            var harness = CreateHarness(blaster, playerWeaponEvolutions: evolutions);
            var aim = new AimState(new Vector2(-3f, 4f), Vector2.up, 14f, true);

            for (var shot = 1; shot <= shotCount; shot++)
            {
                Assert.AreEqual(BattleFireOutcome.Fired, harness.Simulation.TryFire(aim).Outcome);
                Assert.AreEqual(shot < shotCount, harness.Simulation.CanContinueBlasterBurst);
                TickMany(harness.Simulation, shot < shotCount ? 20 : 400, 1f / 120f);
            }

            Assert.AreEqual(BattleTeamId.Opponent, harness.State.Turn.ActiveTeam);
        }

        [Test]
        public void Blaster_RicochetEvolutionSetsProjectileBounceLimit()
        {
            var blaster = CreateWeapon("weapon.blaster-caset", WeaponRole.DirectProjectile, ammo: 3);
            var evolutions = new Dictionary<string, WeaponEvolutionProfile>
            {
                [blaster.WeaponId] = new WeaponEvolutionProfile(1, 0f, 1f, 3, 2)
            };
            var harness = CreateHarness(blaster, playerWeaponEvolutions: evolutions);

            Assert.AreEqual(
                BattleFireOutcome.Fired,
                harness.Simulation.TryFire(new AimState(new Vector2(-3f, 2f), Vector2.right, 8f, true)).Outcome);
            Assert.That(harness.Simulation.Projectiles[0].Definition.TerrainBounceLimit, Is.EqualTo(2));
        }

        [Test]
        public void Mine_IsAvailableOnFirstTurn_AndKeepsTurnOpenAfterPlacement()
        {
            var mine = CreateWeapon(
                "weapon.mine",
                damage: 54,
                ammo: 2,
                gravityScale: 1.05f,
                timeoutSeconds: 8f);
            var harness = CreateHarness(mine);
            SettleUnits(harness);
            var deployed = false;
            harness.Simulation.MineDeployed += value => deployed = true;

            Assert.IsTrue(harness.Simulation.CanUsePlayerWeapon(mine),
                "the mine is selectable on the first turn");

            Assert.AreEqual(
                BattleFireOutcome.Fired,
                harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome);
            for (var i = 0; i < 600 && !deployed; i++)
            {
                harness.Simulation.Tick(1f / 120f);
            }

            Assert.IsTrue(deployed);
            Assert.AreEqual(
                BattleFireOutcome.Fired,
                harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                "the second available mine can be placed during the same turn");
            for (var i = 0; i < 600 && harness.Simulation.HasProjectilesInFlight; i++)
            {
                harness.Simulation.Tick(1f / 120f);
            }

            Assert.AreEqual(
                BattleFireOutcome.OutOfAmmo,
                harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                "mine placement stops only when the inventory is empty");
            Assert.IsFalse(harness.Simulation.IsAttackCommitted);
        }

        [Test]
        public void MineEvolution_AllowsFourSequentialPlacementsInOneTurn()
        {
            var mine = CreateWeapon(
                "weapon.mine",
                damage: 54,
                ammo: 4,
                gravityScale: 1.05f,
                timeoutSeconds: 8f);
            var harness = CreateHarness(mine, playerWeaponEvolutions: new Dictionary<string, WeaponEvolutionProfile>
            {
                [mine.WeaponId] = new WeaponEvolutionProfile(1, 0f, 1f, mineDeployLimitPerTurn: 4)
            });
            SettleUnits(harness);
            harness.State.SetTurn(new TurnState(
                BattleTeamId.Player,
                "player.test.01",
                2,
                false));
            var deployedCount = 0;
            harness.Simulation.MineDeployed += value => deployedCount++;

            for (var expectedCount = 1; expectedCount <= 4; expectedCount++)
            {
                Assert.That(
                    harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                    Is.EqualTo(BattleFireOutcome.Fired));
                for (var tick = 0; tick < 600 && deployedCount < expectedCount; tick++)
                {
                    harness.Simulation.Tick(1f / 120f);
                }

                Assert.That(deployedCount, Is.EqualTo(expectedCount));
            }

            Assert.That(harness.Simulation.IsAttackCommitted, Is.False);
            Assert.That(
                harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.OutOfAmmo));
        }

        [Test]
        public void CanonicalMortar_BaseWeapon_SpawnsTwoFragmentsWithoutCascade()
        {
            var mortar = CreateWeapon("weapon.mortira", damage: 48, impactRadius: 1.8f,
                gravityScale: 0f, timeoutSeconds: 0.2f);
            var harness = CreateHarness(mortar);
            var fragments = new List<SimProjectile>();
            harness.Simulation.ProjectileSpawned += p =>
            {
                if (p.Definition.ProjectileId != "projectile.weapon.mortira") fragments.Add(p);
            };
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(0f, 4f), Vector2.up, 6f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 30, 1f / 120f);
            Assert.That(fragments.Count, Is.EqualTo(2));
            Assert.That(fragments[0].Velocity.x, Is.LessThan(0f));
            Assert.That(fragments[1].Velocity.x, Is.GreaterThan(0f));
            foreach (var fragment in fragments)
            {
                Assert.That(fragment.Definition.ProjectileId, Is.EqualTo("projectile.weapon.mortira.fragment"));
                Assert.That(fragment.Definition.Damage, Is.EqualTo(24));
                Assert.That(fragment.Definition.ImpactRadius, Is.EqualTo(1.8f));
                Assert.That(fragment.Definition.Radius, Is.EqualTo(mortar.ProjectileRadius * 0.5f));
            }
        }

        [TestCase(1, 2)]
        [TestCase(2, 3)]
        [TestCase(3, 4)]
        [TestCase(4, 5)]
        [TestCase(5, 6)]
        public void CanonicalMortar_PaidChargesRemainPhysicalAndDigSequentially(int purchases, int expected)
        {
            var mortar = CreateWeapon("weapon.mortira", damage:48, impactRadius:1.55f);
            var progress = new SaveWeaponProgressData { weaponId=mortar.WeaponId, rank=5+purchases };
            progress.EnsureDefaults();
            for (var i=2;i<=5;i++) progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData
                { rank=i, path=(int)(i<=3 ? WeaponUpgradePath.Loadout : WeaponUpgradePath.Aim) });
            progress.evolutionChoices.Add(new SaveWeaponEvolutionChoiceData { rank=5, optionId="cascade-mortar" });
            progress.specialUpgrades.Add(new SaveWeaponSpecialUpgradeData { rank=5, purchaseCount=purchases });
            var harness = CreateHarness(mortar, playerWeaponProgress:progress, terrainDepth:24f);
            var fragments = new List<SimProjectile>();
            var impactPoints = new List<Vector2>();
            var impactTimes = new List<float>();
            var time=0f;
            harness.Simulation.ProjectileSpawned += p =>
            {
                if (p.Definition.ProjectileId.StartsWith("projectile.weapon.mortira.cascade.")) fragments.Add(p);
            };
            harness.Simulation.ImpactResolved += impact =>
            {
                if (impact.Weapon.WeaponId == "weapon.mortira.fragment")
                { impactPoints.Add(impact.Point); impactTimes.Add(time); }
            };
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(0f, 0.5f), Vector2.down, 6f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            for(var i=0;i<3600;i++) { time+=1f/120f; harness.Simulation.Tick(1f/120f); }
            Assert.That(fragments.Count, Is.EqualTo(expected));
            Assert.That(impactPoints.Count, Is.EqualTo(expected));
            for(var i=0;i<expected;i++)
            {
                Assert.That(fragments[i].Definition.Damage, Is.EqualTo(24));
                Assert.That(fragments[i].Definition.ImpactRadius, Is.EqualTo(1.55f));
                Assert.That(harness.Terrain.Grid.IsSolidWorld(impactPoints[i]), Is.False);
                if(i>0)
                {
                    Assert.That(impactTimes[i]-impactTimes[i-1], Is.GreaterThan(0.7f));
                    Assert.That(impactPoints[i].y, Is.LessThan(impactPoints[i-1].y-0.3f),
                        "next physical fragment must descend into newly destroyed support");
                }
            }
            Assert.That(harness.Simulation.ProjectilesInFlight, Is.Zero);
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));
        }

        private static SaveWeaponProgressData CreateStickyToxicProgress(int steps)
        {
            var progress = new SaveWeaponProgressData { weaponId = "weapon.sticky-grenade", rank = 5 + steps };
            progress.EnsureDefaults();
            for (var i = 2; i <= 5; i++) progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData
                { rank = i, path = (int)(i <= 3 ? WeaponUpgradePath.Loadout : WeaponUpgradePath.Aim) });
            if (steps > 0)
            {
                progress.evolutionChoices.Add(new SaveWeaponEvolutionChoiceData { rank = 5, optionId = "toxic-release" });
                progress.specialUpgrades.Add(new SaveWeaponSpecialUpgradeData { rank = 5, purchaseCount = steps });
            }
            return progress;
        }

        private static Harness FireStickyAtOpponent(SaveWeaponProgressData progress, out int startHealth,
            Vector2? allyPosition = null)
        {
            var sticky = CreateWeapon("weapon.sticky-grenade", damage: 40, impactRadius: 2.5f, gravityScale: 0f,
                timeoutSeconds: 8f);
            var harness = CreateHarness(sticky, playerWeaponProgress: progress, secondPlayerPosition: allyPosition);
            startHealth = harness.State.GetUnit("opponent.test.01").Health;
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-3f, 0.4f), Vector2.right, 6f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            return harness;
        }

        [Test]
        public void StickyGrenade_BaseSticksToTheTargetAndExplodesAfterTheFuseWithoutPoison()
        {
            var harness = FireStickyAtOpponent(null, out var startHealth);
            var opponent = harness.State.GetUnit("opponent.test.01");
            TickMany(harness.Simulation, 60, 1f / 120f);
            Assert.That(opponent.Health, Is.EqualTo(startHealth), "the fuse is still running");
            Assert.That(harness.Simulation.ProjectilesInFlight, Is.EqualTo(1));
            TickMany(harness.Simulation, 600, 1f / 120f);
            Assert.That(opponent.Health, Is.LessThan(startHealth));
            Assert.That(harness.Simulation.IsUnitPoisoned(opponent.UnitId), Is.False);
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));
        }

        [Test]
        public void StickyGrenade_ToxicReleaseAppliesTheSharedTwoTurnPoisonCycleToEveryDroidInTheBlast()
        {
            var ally = new Vector2(4f, 0f);
            var harness = FireStickyAtOpponent(CreateStickyToxicProgress(1), out var startHealth, ally);
            var opponent = harness.State.GetUnit("opponent.test.01");
            var friend = harness.State.GetUnit("player.test.02");
            var friendStart = friend.Health;
            TickMany(harness.Simulation, 720, 1f / 120f);

            var direct = startHealth - opponent.Health;
            Assert.That(direct, Is.GreaterThan(0));
            Assert.That(harness.Simulation.IsUnitPoisoned(opponent.UnitId), Is.True);
            Assert.That(harness.Simulation.IsUnitPoisoned(friend.UnitId), Is.True,
                "an ally inside the primary radius is poisoned too");
            Assert.That(friend.Health, Is.LessThan(friendStart));

            var tick = Mathf.Max(1, Mathf.RoundToInt((startHealth - opponent.Health) * 0.2f));
            var afterBlast = opponent.Health;
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();   // opponent turn ends: first tick
            Assert.That(opponent.Health, Is.EqualTo(afterBlast - tick));
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();   // player turn ends: no opponent tick
            Assert.That(opponent.Health, Is.EqualTo(afterBlast - tick));
            Assert.That(harness.Simulation.IsUnitPoisoned(opponent.UnitId), Is.True);
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();   // opponent turn ends: second tick, status removed
            Assert.That(opponent.Health, Is.EqualTo(afterBlast - tick * 2));
            Assert.That(harness.Simulation.IsUnitPoisoned(opponent.UnitId), Is.False);
        }

        [Test]
        public void StickyGrenade_ToxicReleaseIsOneFeatureStoredThroughThePaidServiceAndSurvivesJson()
        {
            const string id = "weapon.sticky-grenade";
            var save = SaveData.CreateNew();
            save.inventory.unlockedWeaponIds.Add(id);
            var economy = new Game.Economy.EconomyService(save);
            economy.Grant(new Game.Data.Progression.ProgressionReward(300000, 100000, 10000, "test"), "test", string.Empty,
                System.Guid.NewGuid().ToString());
            var progress = save.inventory.GetOrCreateWeaponProgress(id);
            progress.blueprints = 10000;
            var service = new Game.Progression.WeaponUpgradeService(save, economy);
            Assert.That(service.TryPurchaseEvolution(id, 5, "toxic-release").Applied, Is.False, "needs rank five");
            for (var i = 0; i < 2; i++) Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Loadout).Applied, Is.True);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Loadout).Applied, Is.False);
            for (var i = 0; i < 2; i++) Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Aim).Applied, Is.True);
            Assert.That(service.TryPurchaseEvolution(id, 5, "toxic-release").Applied, Is.True);
            Assert.That(service.TryPurchaseEvolution(id, 5, "invented-second-option").Applied, Is.False);

            var restored = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save));
            restored.EnsureDefaults();
            var restoredProgress = restored.inventory.GetOrCreateWeaponProgress(id);
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id);
            Assert.That(WeaponEvolutionRuntimeResolver.Resolve(weapon, restoredProgress).StickyToxicRelease, Is.True);
            Assert.That(WeaponEvolutionRuntimeResolver.Resolve(weapon, new SaveWeaponProgressData
                { weaponId = id, rank = 5 }).StickyToxicRelease, Is.False);

            WeaponProgressionCatalog.TryGet(id, out var definition);
            Assert.That(definition.GetEvolutionOptions(5).Select(o => o.Id), Is.EquivalentTo(new[] { "toxic-release" }));
            Assert.That(definition.Special5PurchaseCount, Is.EqualTo(1), "the toxin is a single purchase");
            Assert.That(WeaponEvolutionIconResolver.ResolveCurrentIconResource(weapon.IconId, definition, restoredProgress),
                Is.EqualTo("UI/Weapons/sticky_grenade_5A"));
            Assert.That(WeaponEvolutionIconResolver.ResolveCurrentIconResource(weapon.IconId, definition, new SaveWeaponProgressData
                { weaponId = id, rank = 1 }), Is.EqualTo("UI/Weapons/sticky_grenade"));
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/sticky_grenade"), Is.Not.Null);
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/sticky_grenade_5A"), Is.Not.Null);
        }

        [Test]
        public void CanonicalMortar_HostileSequentialShardsAreInterceptedByTheMagnetAndTheQueueClears()
        {
            var grounder = CreateWeapon("weapon.grounder", WeaponRole.DefensiveTool,
                damage: 0, impactRadius: 4f, ammo: 1);
            var mortar = CreateWeapon("weapon.mortira", damage: 48, impactRadius: 1.2f, timeoutSeconds: 3f);
            var progress = new SaveWeaponProgressData { weaponId = mortar.WeaponId, rank = 8 };
            progress.EnsureDefaults();
            progress.evolutionChoices.Add(new SaveWeaponEvolutionChoiceData { rank = 5, optionId = "cascade-mortar" });
            progress.specialUpgrades.Add(new SaveWeaponSpecialUpgradeData { rank = 5, purchaseCount = 3 });
            var harness = CreateHarness(grounder, opponentWeapon: mortar, opponentWeaponProgress: progress);
            var devicePosition = default(Vector2?);
            harness.Simulation.GrounderDeployed += evt => devicePosition = evt.Point;
            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player), "placing the magnet keeps the turn");
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();

            var shardImpacts = new List<Vector2>();
            var trace = new List<string>();
            harness.Simulation.ProjectileSpawned += p => trace.Add("spawn:" + p.Definition.ProjectileId);
            harness.Simulation.ImpactResolved += impact =>
            {
                trace.Add("impact:" + impact.Weapon?.WeaponId + "@" + impact.Point);
                if (impact.Weapon.WeaponId == "weapon.mortira.fragment") shardImpacts.Add(impact.Point);
            };
            var origin = devicePosition.Value + new Vector2(2.5f, 1f);
            Assert.That(harness.Simulation.TryFire(new AimState(origin, Vector2.left, 6f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 1200, 1f / 120f);

            Assert.That(shardImpacts, Is.Not.Empty,
                "paid shards must still resolve near the magnet; trace=" + string.Join(" | ", trace)
                + " grounder=" + devicePosition + " inFlight=" + harness.Simulation.ProjectilesInFlight
                + " shards=" + string.Join(";", harness.Simulation.Projectiles.Select(p =>
                    p.Definition.ProjectileId + "@" + p.Position + " v=" + p.Velocity + " life=" + p.RemainingLifetime)));
            Assert.That(harness.Simulation.ProjectilesInFlight, Is.Zero, "no orphaned shard may remain queued");
        }

        [Test]
        public void CanonicalMortar_RadiusPurchasesUseTheSharedTenPercentStep()
        {
            var mortar = CreateWeapon("weapon.mortira", impactRadius: 1.8f);
            var progress = new SaveWeaponProgressData { weaponId = mortar.WeaponId, rank = 3 };
            progress.EnsureDefaults();
            for (var i = 2; i <= 3; i++) progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData
                { rank = i, path = (int)WeaponUpgradePath.Radius });
            Assert.That(WeaponUpgradeChoiceResolver.ResolveImpactRadiusPercent(mortar, progress), Is.EqualTo(20));
            WeaponProgressionCatalog.TryGet(mortar.WeaponId, out var definition);
            Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(mortar, definition, progress, WeaponUpgradePath.Radius),
                Is.EqualTo(2.16f).Within(0.001f));
        }

        [Test]
        public void CanonicalMortar_HasOnlyOneFivePurchaseFeatureAndTheExistingSkin()
        {
            Assert.That(WeaponProgressionCatalog.TryGet("weapon.mortira", out var definition), Is.True);
            Assert.That(definition.GetEvolutionOptions(5).Count, Is.EqualTo(1));
            Assert.That(definition.GetEvolutionOptions(5)[0].Id, Is.EqualTo("cascade-mortar"));
            Assert.That(definition.GetSpecialPurchaseLimit(5), Is.EqualTo(5));
            Assert.That(definition.GetEvolutionOptions(10), Is.Empty);
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/mortira_shot"), Is.Not.Null);
            Assert.That(WeaponEvolutionIconResolver.ResolveEvolutionIconResource("mortira",5,WeaponUpgradeBranch.A),
                Is.EqualTo("UI/Weapons/mortira_5_10_B"));
        }

        [Test]
        public void Teleport_RepositionsWhenProjectileStopsWithoutExtraDelay()
        {
            var teleport = CreateWeapon(
                "weapon.teleport",
                WeaponRole.MovementTool,
                damage: 0,
                gravityScale: 0f,
                timeoutSeconds: 0.15f);
            var attack = CreateWeapon("weapon.test.arc", gravityScale: 0);
            var harness = CreateHarness(teleport, attack);
            Assert.True(harness.Simulation.ActiveInventory.TryAddTemporaryWeapon(attack, 1));
            var player = harness.State.GetUnit("player.test.01");
            var startX = player.Position.x;

            Assert.AreEqual(
                BattleFireOutcome.Fired,
                harness.Simulation.TryFire(new AimState(new Vector2(-3f, 1f), Vector2.right, 8f, true)).Outcome);
            TickMany(harness.Simulation, 25, 1f / 120f);

            Assert.Greater(player.Position.x, startX + 0.5f);
            TickMany(harness.Simulation, 400, 1f / 120f);
            Assert.AreEqual(BattleTeamId.Player, harness.State.Turn.ActiveTeam);
            Assert.False(harness.State.Turn.ActionSpent);
            Assert.False(harness.Simulation.IsPlayerRetreatActive);
            harness.Simulation.ActiveInventory.Select(1);
            Assert.AreEqual(BattleFireOutcome.Fired,
                harness.Simulation.TryFire(new AimState(player.Position, Vector2.right, 9f, true)).Outcome);
            Assert.True(harness.State.Turn.ActionSpent);
        }

        [Test]
        public void Teleport_IntoTightSpot_CarvesArrivalPocketInsteadOfClimbingOnTop()
        {
            var teleport = CreateWeapon(
                "weapon.teleport",
                WeaponRole.MovementTool,
                damage: 0,
                gravityScale: 0f,
                timeoutSeconds: 0.55f);
            var harness = CreateHarness(teleport);
            // Roof over the floor: the 1 m gap underneath is too low for the
            // 1.1 m body, so the old surface snap would climb onto the roof.
            harness.Terrain.StampSolidRect(new Vector2(2.5f, 0.5f), new Vector2(3f, 1f));
            var player = harness.State.GetUnit("player.test.01");

            Assert.AreEqual(
                BattleFireOutcome.Fired,
                harness.Simulation.TryFire(new AimState(new Vector2(-3f, -0.2f), Vector2.right, 8f, true)).Outcome);
            TickMany(harness.Simulation, 90, 1f / 120f);

            Assert.Less(player.Position.y, 0.5f, "the unit materialises inside the gap, not on top of the roof");
            Assert.Greater(player.Position.x, 0.5f, "the unit arrived at the teleport landing spot");
            Assert.IsFalse(
                harness.Terrain.Grid.IsSolidWorld(player.Position + Vector2.up * 0.6f),
                "arrival blasts a pocket so the body fits");
        }

        private static Harness CreateCryoHarness(Vector2? ally = null, int damage = 40, float radius = 2.5f)
        {
            var cryo = CreateWeapon("weapon.cryo-grenade", damage: damage, impactRadius: radius);
            return CreateHarness(cryo, secondPlayerPosition: ally);
        }

        private static void DropCryoGrenadeAtOpponent(Harness harness)
        {
            // A vertical drop keeps both hits at the same distance, including the three-second ground fuse.
            var aim = new AimState(new Vector2(3f, 1.2f), Vector2.down, 6f, true);
            Assert.That(harness.Simulation.TryFire(aim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 1200, 1f / 120f);
        }

        private static void ThrowAtOpponent(Harness harness)
        {
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-2.4f, 0.1f), Vector2.right, 12f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 1200, 1f / 120f);
        }

        [Test]
        public void CryoGrenade_AppliesTheSharedTwoTurnColdCycleToEveryDroidInTheBlast()
        {
            var harness = CreateCryoHarness(ally: new Vector2(4f, 0f));
            var enemy = harness.State.GetUnit("opponent.test.01");
            var friend = harness.State.GetUnit("player.test.02");
            var enemyStart = enemy.Health;
            DropCryoGrenadeAtOpponent(harness);
            var direct = enemyStart - enemy.Health;
            Assert.That(direct, Is.GreaterThan(0));
            Assert.That(harness.Simulation.IsUnitChilled(enemy.UnitId), Is.True);
            Assert.That(harness.Simulation.IsUnitChilled(friend.UnitId), Is.True, "allies in the primary radius are chilled");
            Assert.That(harness.Simulation.IsUnitFrozen(enemy.UnitId), Is.False, "the base cold cycle adds no movement ban");

            var tick = Mathf.Max(1, Mathf.RoundToInt(direct * 0.2f));
            var afterBlast = enemy.Health;
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();   // victim's first turn ends: tick
            Assert.That(enemy.Health, Is.EqualTo(afterBlast - tick));
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();   // other side
            Assert.That(enemy.Health, Is.EqualTo(afterBlast - tick));
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();   // victim's second turn ends: tick and removal
            Assert.That(enemy.Health, Is.EqualTo(afterBlast - tick * 2));
            Assert.That(harness.Simulation.IsUnitChilled(enemy.UnitId), Is.False);
        }

        [Test]
        public void CryoGrenade_RepeatHitRefreshesToTwoTurnsAndOnlyBoostsItsOwnDirectDamage()
        {
            var harness = CreateCryoHarness(damage: 20);
            var enemy = harness.State.GetUnit("opponent.test.01");
            var start = enemy.Health;
            DropCryoGrenadeAtOpponent(harness);
            var first = start - enemy.Health;
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();   // victim turn ends: tick one, one turn of cold left
            var beforeSecond = enemy.Health;
            // The first blast knocked the droid back; restore its spot so both hits have equal falloff.
            enemy.MoveTo(new Vector2(3f, 0f));
            harness.Motors[enemy.UnitId].Teleport(enemy.Position);
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));
            DropCryoGrenadeAtOpponent(harness);
            var second = beforeSecond - enemy.Health;
            Assert.That(second, Is.EqualTo(Mathf.CeilToInt(first * 1.25f)).Within(1), "+25% to the direct damage only");

            var tick = Mathf.Max(1, Mathf.RoundToInt(second * 0.2f));
            var afterSecond = enemy.Health;
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            Assert.That(enemy.Health, Is.EqualTo(afterSecond - tick), "one tick of the new hit");
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            Assert.That(enemy.Health, Is.EqualTo(afterSecond - tick * 2), "two ticks in total, not three");
            Assert.That(harness.Simulation.IsUnitChilled(enemy.UnitId), Is.False);
        }

        [Test]
        public void CryoGrenade_BouncesRollsAndRestsOnItsFuseLikeTheGrenade()
        {
            // Owner decision 2026-10-09: no blast on contact; it bounces, rolls and goes off when its fuse runs out.
            var cryo = CreateWeapon("weapon.cryo-grenade", WeaponRole.ArcingExplosive, damage: 30, impactRadius: 1.35f,
                gravityScale: 1f, timeoutSeconds: 3f);
            var harness = CreateHarness(cryo);
            var blasts = 0;
            harness.Simulation.ImpactResolved += _ => blasts++;
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-3f, 0.3f), new Vector2(0.5f, 0.5f).normalized, 6f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 240, 1f / 120f);
            Assert.That(blasts, Is.Zero, "touching the ground does not set it off");
            Assert.That(harness.Simulation.ProjectilesInFlight, Is.EqualTo(1), "it is still there, rolling or resting");
            var round = harness.Simulation.Projectiles.Single();
            Assert.That(round.BounceCount, Is.GreaterThan(0), "the grenade reached terrain during the first two seconds");
            var timeLeft = round.IsRestingFuse ? round.RestingFuseRemaining : round.RemainingLifetime;
            TickMany(harness.Simulation, Mathf.CeilToInt(timeLeft * 120f) + 2, 1f / 120f);
            Assert.That(blasts, Is.EqualTo(1), "the running ground fuse sets it off");
        }

        [Test]
        public void CryoGrenade_UsesFourTthPathsHasNoFeatureAndKeepsItsOwnBody()
        {
            Assert.That(WeaponProgressionCatalog.TryGet("weapon.cryo-grenade", out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 4, 4, 2, 4 }));
            Assert.That(definition.HasEvolutionOptions, Is.False);
            Assert.That(WeaponEvolutionIconResolver.ResolveCurrentIconResource("cryo_grenade", definition,
                new SaveWeaponProgressData { weaponId = "weapon.cryo-grenade", rank = 15 }),
                Is.EqualTo("UI/Weapons/cryo_grenade"));
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/cryo_grenade"), Is.Not.Null);
        }

        private static Harness CreateHopHarness(int radiusPurchases = 0)
        {
            var hop = CreateWeapon("weapon.hopping-grenade", WeaponRole.ArcingExplosive, damage: 37, impactRadius: 1.25f,
                gravityScale: 1.05f, timeoutSeconds: 7f);
            SaveWeaponProgressData progress = null;
            if (radiusPurchases > 0)
            {
                progress = new SaveWeaponProgressData { weaponId = hop.WeaponId, rank = 1 + radiusPurchases };
                progress.EnsureDefaults();
                for (var i = 0; i < radiusPurchases; i++)
                    progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData
                        { rank = i + 2, path = (int)WeaponUpgradePath.Radius });
            }
            return CreateHarness(hop, playerWeaponProgress: progress);
        }

        private static AimState HopAim => new AimState(new Vector2(-4f, 1.2f), Vector2.right, 5f, true);

        [Test]
        public void HoppingGrenade_BaseHasOneExtraJumpPressedInFlight()
        {
            var harness = CreateHopHarness();
            Assert.That(harness.Simulation.TryFire(HopAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            var grenade = harness.Simulation.Projectiles[0];
            Assert.That(grenade.HopsRemaining, Is.EqualTo(1));
            TickMany(harness.Simulation, 10, 1f / 120f);
            Assert.That(harness.Simulation.CanContinueHoppingGrenade(), Is.True, "a jump is allowed in flight");
            Assert.That(harness.Simulation.TryFire(HopAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            Assert.That(grenade.HopsRemaining, Is.Zero);
            Assert.That(grenade.Velocity.y, Is.GreaterThan(3f), "launched upward in the air");
            Assert.That(harness.Simulation.CanContinueHoppingGrenade(), Is.False);
            Assert.That(harness.Simulation.TryFire(HopAim).Outcome, Is.EqualTo(BattleFireOutcome.Blocked),
                "no jump left");
        }

        [Test]
        public void HoppingGrenade_TheFirstContactWithGroundBlastsItAndEndsTheTurn()
        {
            var harness = CreateHopHarness(radiusPurchases: 4);
            var blasts = 0;
            harness.Simulation.ImpactResolved += _ => blasts++;
            Assert.That(harness.Simulation.TryFire(HopAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            Assert.That(harness.Simulation.Projectiles[0].HopsRemaining, Is.EqualTo(5), "one jump plus four Radius purchases");
            for (var i = 0; i < 1200 && blasts == 0; i++)
            {
                harness.Simulation.Tick(1f / 120f);
            }

            Assert.That(blasts, Is.EqualTo(1), "it blasted on landing instead of resting on a fuse");
            Assert.That(harness.Simulation.ProjectilesInFlight, Is.Zero);
            Assert.That(harness.State.Turn.ActionSpent || harness.State.Turn.ActiveTeam == BattleTeamId.Opponent, Is.True);
            TickMany(harness.Simulation, 3600, 1f / 120f);
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent), "the turn passes");
        }

        [Test]
        public void HoppingGrenade_AHostileDroidInTheWayBlastsItOnContact()
        {
            var harness = CreateHopHarness();
            var enemy = harness.State.GetUnit("opponent.test.01");
            var start = enemy.Health;
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-2.4f, 0.1f), Vector2.right, 12f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 240, 1f / 120f);
            Assert.That(enemy.Health, Is.LessThan(start), "the droid it touched took the blast");
        }

        [Test]
        public void HoppingGrenade_RadiusPurchasesBuyJumpsNotBlastRadiusAndFeatureIsAbsent()
        {
            var hop = CreateWeapon("weapon.hopping-grenade", WeaponRole.ArcingExplosive, impactRadius: 1.25f);
            var progress = new SaveWeaponProgressData { weaponId = hop.WeaponId, rank = 5 };
            progress.EnsureDefaults();
            for (var i = 2; i <= 5; i++) progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData
                { rank = i, path = (int)WeaponUpgradePath.Radius });
            Assert.That(WeaponUpgradeChoiceResolver.ResolveImpactRadiusPercent(hop, progress), Is.Zero);
            Assert.That(WeaponProgressionCatalog.TryGet(hop.WeaponId, out var definition), Is.True);
            Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(hop, definition, progress, WeaponUpgradePath.Radius),
                Is.EqualTo(5f), "five jumps in total");
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 4, 4, 4, 4 }));
            Assert.That(definition.HasEvolutionOptions, Is.False);
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/hopping_grenade"), Is.Not.Null);
        }

        private static Harness CreateFireHarness(Vector2? ally = null, int damage = 40, Vector2? secondOpponent = null)
        {
            var fire = CreateWeapon("weapon.incendiary-grenade", WeaponRole.ArcingExplosive, damage: damage,
                impactRadius: 2.5f, gravityScale: 0f, timeoutSeconds: 8f);
            var harness = CreateHarness(fire, secondPlayerPosition: ally, secondOpponentPosition: secondOpponent);
            return harness;
        }

        [Test]
        public void IncendiaryGrenade_AppliesTheSharedTwoTurnFireCycleToEveryDroidInTheBlast()
        {
            var harness = CreateFireHarness(ally: new Vector2(4f, 0f));
            var enemy = harness.State.GetUnit("opponent.test.01");
            var friend = harness.State.GetUnit("player.test.02");
            var start = enemy.Health;
            ThrowAtOpponent(harness);
            var direct = start - enemy.Health;
            Assert.That(direct, Is.GreaterThan(0));
            Assert.That(harness.Simulation.IsUnitLavaBurning(enemy.UnitId), Is.True);
            Assert.That(harness.Simulation.IsUnitLavaBurning(friend.UnitId), Is.True, "allies in the primary radius burn too");

            var tick = Mathf.Max(1, Mathf.RoundToInt(direct * 0.2f));
            var afterBlast = enemy.Health;
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();   // victim turn ends: tick
            Assert.That(enemy.Health, Is.EqualTo(afterBlast - tick));
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();   // second tick and removal
            Assert.That(enemy.Health, Is.EqualTo(afterBlast - tick * 2));
            Assert.That(harness.Simulation.IsUnitLavaBurning(enemy.UnitId), Is.False);
        }

        [Test]
        public void IncendiaryGrenade_GroundFlamesNeverDamageOrIgniteLateComers()
        {
            var harness = CreateFireHarness(secondOpponent: new Vector2(9f, 0f));
            var puddles = 0;
            harness.Simulation.FireBlobSpawned += _ => puddles++;
            var lateComer = harness.State.GetUnit("opponent.test.02");
            var start = lateComer.Health;
            ThrowAtOpponent(harness);
            Assert.That(puddles, Is.GreaterThan(0), "the late arrival is tested while flames exist");
            // Walk a droid into the burning ground after the blast.
            var enemy = harness.State.GetUnit("opponent.test.01");
            lateComer.MoveTo(enemy.Position);
            harness.Motors[lateComer.UnitId].Teleport(lateComer.Position);
            TickMany(harness.Simulation, 360, 1f / 120f);
            Assert.That(lateComer.Health, Is.EqualTo(start), "ground fire deals no damage");
            Assert.That(harness.Simulation.IsUnitLavaBurning(lateComer.UnitId), Is.False);
        }

        [Test]
        public void IncendiaryGrenade_RepeatHitRefreshesWithoutStackingAndBoostsOnlyTheDirectDamage()
        {
            var harness = CreateFireHarness(damage: 20);
            var enemy = harness.State.GetUnit("opponent.test.01");
            var start = enemy.Health;
            ThrowAtOpponent(harness);
            var first = start - enemy.Health;
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();   // tick one
            enemy.MoveTo(new Vector2(3f, 0f));
            harness.Motors[enemy.UnitId].Teleport(enemy.Position);
            var beforeSecond = enemy.Health;
            ThrowAtOpponent(harness);
            var second = beforeSecond - enemy.Health;
            Assert.That(second, Is.EqualTo(Mathf.CeilToInt(first * 1.25f)).Within(1));
            var tick = Mathf.Max(1, Mathf.RoundToInt(second * 0.2f));
            var afterSecond = enemy.Health;
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            Assert.That(enemy.Health, Is.EqualTo(afterSecond - tick * 2), "two ticks in total after the refresh");
            Assert.That(harness.Simulation.IsUnitLavaBurning(enemy.UnitId), Is.False);
        }

        [Test]
        public void IncendiaryGrenade_UsesFourTthPathsHasNoFeatureAndKeepsItsOwnBody()
        {
            Assert.That(WeaponProgressionCatalog.TryGet("weapon.incendiary-grenade", out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 4, 4, 2, 4 }));
            Assert.That(definition.HasEvolutionOptions, Is.False);
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/incendiary_grenade"), Is.Not.Null);
            for (var frame = 1; frame <= 4; frame++)
                Assert.That(Resources.Load<Texture2D>("UI/Weapons/fire_shot_" + frame), Is.Not.Null, $"fire_shot_{frame}");
        }

        private static Harness CreateEmpHarness(Vector2? ally = null, int damage = 40)
        {
            var emp = CreateWeapon("weapon.emp", WeaponRole.DirectProjectile, damage: damage, impactRadius: 2.5f,
                gravityScale: 0f, timeoutSeconds: 8f);
            return CreateHarness(emp, secondPlayerPosition: ally);
        }

        [Test]
        public void EmpCannon_AppliesTheSharedTwoTurnElectricCycleWithoutAnyBanInItsBase()
        {
            var harness = CreateEmpHarness(ally: new Vector2(4f, 0f));
            var enemy = harness.State.GetUnit("opponent.test.01");
            var friend = harness.State.GetUnit("player.test.02");
            var start = enemy.Health;
            ThrowAtOpponent(harness);
            var direct = start - enemy.Health;
            Assert.That(direct, Is.GreaterThan(0));
            Assert.That(harness.Simulation.IsUnitElectrified(enemy.UnitId), Is.True);
            Assert.That(harness.Simulation.IsUnitElectrified(friend.UnitId), Is.True, "allies in the primary radius too");
            Assert.That(harness.Simulation.CanActiveUnitFire(), Is.True, "no shot ban in the base");

            var tick = Mathf.Max(1, Mathf.RoundToInt(direct * 0.2f));
            var afterBlast = enemy.Health;
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();   // victim turn ends: tick
            Assert.That(enemy.Health, Is.EqualTo(afterBlast - tick));
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();   // second tick and removal
            Assert.That(enemy.Health, Is.EqualTo(afterBlast - tick * 2));
            Assert.That(harness.Simulation.IsUnitElectrified(enemy.UnitId), Is.False);
        }

        [Test]
        public void EmpCannon_RepeatHitRefreshesWithoutStackingAndBoostsOnlyTheDirectDamage()
        {
            var harness = CreateEmpHarness(damage: 20);
            var enemy = harness.State.GetUnit("opponent.test.01");
            var start = enemy.Health;
            ThrowAtOpponent(harness);
            var first = start - enemy.Health;
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            enemy.MoveTo(new Vector2(3f, 0f));
            harness.Motors[enemy.UnitId].Teleport(enemy.Position);
            var beforeSecond = enemy.Health;
            ThrowAtOpponent(harness);
            var second = beforeSecond - enemy.Health;
            Assert.That(second, Is.EqualTo(Mathf.CeilToInt(first * 1.25f)).Within(1));
            var tick = Mathf.Max(1, Mathf.RoundToInt(second * 0.2f));
            var afterSecond = enemy.Health;
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            Assert.That(enemy.Health, Is.EqualTo(afterSecond - tick * 2));
            Assert.That(harness.Simulation.IsUnitElectrified(enemy.UnitId), Is.False);
        }

        [Test]
        public void EmpCannon_RegistryAndSkinsMatchTheCatalog()
        {
            Assert.That(WeaponProgressionCatalog.TryGet("weapon.emp", out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 4, 4, 2, 2 }));
            Assert.That(definition.GetEvolutionOptions(5).Select(o => o.Id), Is.EquivalentTo(new[] { "aim-jam" }));
            Assert.That(definition.GetEvolutionOptions(10).Select(o => o.Id), Is.EquivalentTo(new[] { "movement-lock" }));
            var progress = new SaveWeaponProgressData { weaponId = "weapon.emp", rank = 6 };
            progress.EnsureDefaults();
            progress.evolutionChoices.Add(new SaveWeaponEvolutionChoiceData { rank = 5, optionId = "aim-jam" });
            progress.specialUpgrades.Add(new SaveWeaponSpecialUpgradeData { rank = 5, purchaseCount = 1 });
            Assert.That(WeaponEvolutionIconResolver.ResolveCurrentIconResource("emp", definition, progress),
                Is.EqualTo("UI/Weapons/emp_5_10_B"));
            Assert.That(WeaponEvolutionIconResolver.ResolveCurrentIconResource("emp", definition,
                new SaveWeaponProgressData { weaponId = "weapon.emp", rank = 1 }), Is.EqualTo("UI/Weapons/emp"));
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/emp_shot"), Is.Not.Null);
        }

        private static SaveWeaponProgressData CreateHarpoonProgress(bool doubleGrab)
        {
            var progress = new SaveWeaponProgressData { weaponId = "weapon.electric-harpoon", rank = doubleGrab ? 11 : 6 };
            progress.EnsureDefaults();
            var paths = new[] { WeaponUpgradePath.Core, WeaponUpgradePath.Core, WeaponUpgradePath.Loadout, WeaponUpgradePath.Loadout };
            for (var rank = 2; rank <= 5; rank++)
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = rank, path = (int)paths[rank - 2] });
            progress.evolutionChoices.Add(new SaveWeaponEvolutionChoiceData { rank = 5, optionId = "impact-pull" });
            progress.specialUpgrades.Add(new SaveWeaponSpecialUpgradeData { rank = 5, purchaseCount = 1 });
            if (doubleGrab)
            {
                var later = new[] { WeaponUpgradePath.Core, WeaponUpgradePath.Core, WeaponUpgradePath.Radius, WeaponUpgradePath.Radius };
                for (var rank = 7; rank <= 10; rank++)
                    progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = rank, path = (int)later[rank - 7] });
                progress.evolutionChoices.Add(new SaveWeaponEvolutionChoiceData { rank = 10, optionId = "double-grab" });
                progress.specialUpgrades.Add(new SaveWeaponSpecialUpgradeData { rank = 10, purchaseCount = 1 });
            }
            return progress;
        }

        private static Harness CreateHarpoonHarness(SaveWeaponProgressData progress = null, Vector2? secondOpponent = null)
        {
            var harpoon = CreateWeapon("weapon.electric-harpoon", WeaponRole.DirectProjectile, damage: 40, impactRadius: 1.1f,
                gravityScale: 0f, timeoutSeconds: 8f);
            return CreateHarness(harpoon, playerWeaponProgress: progress, secondOpponentPosition: secondOpponent);
        }

        private static void FireHarpoon(Harness harness)
        {
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-2.4f, 0.1f), Vector2.right, 12f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
        }

        [Test]
        public void ElectricHarpoon_HitDealsXAtOnceThenPullsAlongTheGroundAtDoubleSpeed()
        {
            var harness = CreateHarpoonHarness();
            var target = harness.State.GetUnit("opponent.test.01");
            var start = target.Health;
            FireHarpoon(harness);
            TickMany(harness.Simulation, 60, 1f / 120f);                 // hook reaches the droid
            Assert.That(harness.Simulation.IsPlayerElectricHarpoonAttached, Is.True);
            Assert.That(start - target.Health, Is.EqualTo(14), "X is dealt on the hit");
            Assert.That(harness.Simulation.IsUnitElectrified(target.UnitId), Is.True, "electric overlay while pulled");
            var x0 = target.Position.x;
            TickMany(harness.Simulation, 60, 1f / 120f);                 // half a second of pulling
            Assert.That(x0 - target.Position.x, Is.EqualTo(2.4f).Within(0.7f), "twice the old 2.4 u/s, along the ground");
            Assert.That(target.Position.y, Is.LessThan(1f), "dragged over the ground, not flying to the shooter");
        }

        [Test]
        public void ElectricHarpoon_WithoutImpactPullTheContactEndsTheCycleWithNoFinalBlowOrThrow()
        {
            var harness = CreateHarpoonHarness();
            var target = harness.State.GetUnit("opponent.test.01");
            var start = target.Health;
            FireHarpoon(harness);
            TickMany(harness.Simulation, 600, 1f / 120f);
            Assert.That(harness.Simulation.HasPlayerElectricHarpoon, Is.False);
            Assert.That(start - target.Health, Is.LessThanOrEqualTo(14 + 6 * 2), "X and at most the second ticks, no Z");
            Assert.That(harness.Motors[target.UnitId].Velocity.magnitude, Is.LessThan(2.6f), "no strong throw");
        }

        [Test]
        public void ElectricHarpoon_ImpactPullAddsTheFinalBlowAndAThrowAtSixtyDegrees()
        {
            var harness = CreateHarpoonHarness(CreateHarpoonProgress(false));
            var target = harness.State.GetUnit("opponent.test.01");
            var owner = harness.State.GetUnit("player.test.01");
            var start = target.Health;
            FireHarpoon(harness);
            Vector2 launch = default;
            for (var i = 0; i < 1200 && !harness.Simulation.HasProjectilesInFlight && launch == default; i++)
            {
                harness.Simulation.Tick(1f / 120f);
                if (!harness.Simulation.HasPlayerElectricHarpoon && harness.Simulation.ElectricHarpoonActiveCaptures == 0)
                {
                    launch = harness.Motors[target.UnitId].Velocity;
                    break;
                }
            }
            Assert.That(launch, Is.Not.EqualTo(default(Vector2)), "the droid was pulled in and thrown");
            var angle = Mathf.Atan2(launch.y, Mathf.Abs(launch.x)) * Mathf.Rad2Deg;
            Assert.That(angle, Is.EqualTo(60f).Within(6f));
            Assert.That(launch.x, Is.GreaterThan(0f), "thrown away from the shooter");
            Assert.That(launch.magnitude, Is.GreaterThan(9f), "range of about two rope lengths");
            Assert.That(start - target.Health, Is.GreaterThanOrEqualTo(14 + 14), "X and Z");
        }

        [Test]
        public void ElectricHarpoon_BlockedTargetKeepsTheRopeForFiveSecondsThenLetsGoWithoutAFinalAction()
        {
            var harness = CreateHarpoonHarness(CreateHarpoonProgress(false));
            harness.Terrain.StampSolidRect(new Vector2(0.5f, 2f), new Vector2(1f, 6f)); // a tall wall at x 0..1
            var target = harness.State.GetUnit("opponent.test.01");
            var start = target.Health;
            FireHarpoon(harness);
            TickMany(harness.Simulation, 60, 1f / 120f);
            Assert.That(harness.Simulation.IsPlayerElectricHarpoonAttached, Is.True);
            TickMany(harness.Simulation, 240, 1f / 120f);                // two seconds in
            Assert.That(harness.Simulation.HasPlayerElectricHarpoon, Is.True, "the rope stays while the target is stuck");
            TickMany(harness.Simulation, 480, 1f / 120f);                // past the window
            Assert.That(harness.Simulation.HasPlayerElectricHarpoon, Is.False, "the rope lets go after five seconds");
            var lost = start - target.Health;
            Assert.That(lost, Is.InRange(14 + 6 * 4, 14 + 6 * 5), "X plus one Y per second, no Z");
            Assert.That(target.Position.x, Is.GreaterThan(1f), "never reached the shooter");
        }

        [Test]
        public void ElectricHarpoon_DoubleGrabHoldsTwoDroidsEachWithItsOwnCycle()
        {
            var harness = CreateHarpoonHarness(CreateHarpoonProgress(true), secondOpponent: new Vector2(5f, 0f));
            var first = harness.State.GetUnit("opponent.test.01");
            var second = harness.State.GetUnit("opponent.test.02");
            var firstStart = first.Health;
            var secondStart = second.Health;
            FireHarpoon(harness);
            TickMany(harness.Simulation, 120, 1f / 120f);
            Assert.That(harness.Simulation.ElectricHarpoonActiveCaptures, Is.EqualTo(2));
            Assert.That(firstStart - first.Health, Is.GreaterThanOrEqualTo(14));
            Assert.That(secondStart - second.Health, Is.GreaterThanOrEqualTo(14), "the second droid has its own X");
            Assert.That(harness.Simulation.ElectricHarpoonExtraTargets.Count, Is.EqualTo(1), "a second rope is drawn");

            // Without the purchase only one droid is caught.
            var single = CreateHarpoonHarness(CreateHarpoonProgress(false), secondOpponent: new Vector2(5f, 0f));
            var other = single.State.GetUnit("opponent.test.02");
            FireHarpoon(single);
            TickMany(single.Simulation, 120, 1f / 120f);
            Assert.That(single.Simulation.ElectricHarpoonActiveCaptures, Is.LessThanOrEqualTo(1));
            Assert.That(other.Health, Is.EqualTo(other.MaxHealth), "the second droid is untouched");
        }

        [Test]
        public void ElectricHarpoon_RegistryRopeLengthAndSkinsMatchTheCard()
        {
            Assert.That(WeaponProgressionCatalog.TryGet("weapon.electric-harpoon", out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 4, 0, 2, 4 }));
            Assert.That(definition.GetEvolutionOptions(5).Select(o => o.Id), Is.EquivalentTo(new[] { "impact-pull" }));
            Assert.That(definition.GetEvolutionOptions(10).Select(o => o.Id), Is.EquivalentTo(new[] { "double-grab" }));
            Assert.That(WeaponUpgradeChoiceResolver.ResolveRopeLength(4), Is.EqualTo(WeaponUpgradeChoiceResolver.RopeBaseLength * 1.4f).Within(0.01f));
            foreach (var art in new[] { "electric_harpoon", "electric_harpoon_shot", "electric_harpoon_5A", "electric_harpoon_5A_shot" })
                Assert.That(Resources.Load<Texture2D>("UI/Weapons/" + art), Is.Not.Null, art);
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.electric-harpoon");
            var profile = WeaponEvolutionRuntimeResolver.Resolve(weapon, CreateHarpoonProgress(true));
            Assert.That(profile.HarpoonImpactPull, Is.True);
            Assert.That(profile.HarpoonDoubleGrab, Is.True);
            Assert.That(WeaponEvolutionRuntimeResolver.Resolve(weapon, CreateHarpoonProgress(false)).HarpoonDoubleGrab, Is.False);
        }

        private static SaveWeaponProgressData CreateSwapJumpProgress(int aimPurchases, int radiusPurchases)
        {
            var progress = new SaveWeaponProgressData
            {
                weaponId = "weapon.swap-jump",
                rank = 1 + aimPurchases + radiusPurchases
            };
            progress.EnsureDefaults();
            var rank = 2;
            for (var i = 0; i < aimPurchases; i++)
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = rank++, path = (int)WeaponUpgradePath.Aim });
            for (var i = 0; i < radiusPurchases; i++)
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = rank++, path = (int)WeaponUpgradePath.Radius });
            return progress;
        }

        private static Harness CreateSwapJumpHarness(SaveWeaponProgressData progress = null, float gravity = 0f,
            float timeout = 0.15f, Vector2? enemy = null)
        {
            var sphere = CreateWeapon("weapon.swap-jump", WeaponRole.MovementTool, damage: 0, impactRadius: 1.4f,
                ammo: 1, gravityScale: gravity, timeoutSeconds: timeout);
            var harness = CreateHarness(sphere, playerWeaponProgress: progress);
            if (enemy.HasValue)
            {
                var opponent = harness.State.GetUnit("opponent.test.01");
                opponent.MoveTo(enemy.Value);
                harness.Motors[opponent.UnitId].Teleport(enemy.Value);
            }

            return harness;
        }

        private static Vector2 MeasureSwapJumpLanding()
        {
            var probe = CreateSwapJumpHarness();
            var landing = Vector2.zero;
            probe.Simulation.ProjectileExploded += (id, impact) => landing = impact.Point;
            Assert.That(probe.Simulation.TryFire(new AimState(new Vector2(-3f, 0f), Vector2.right, 8f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(probe.Simulation, 120, 1f / 120f);
            Assert.That(landing, Is.Not.EqualTo(Vector2.zero));
            return landing;
        }

        [Test]
        public void SwapJump_SphereBouncesOffTheGroundLikeTheTeleportSphereBeforeItLands()
        {
            var harness = CreateSwapJumpHarness(gravity: 1f, timeout: 8f);
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-3f, 1.5f), Vector2.down, 12f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 30, 1f / 120f);
            Assert.That(harness.Simulation.ProjectilesInFlight, Is.EqualTo(1), "the base physics bounces on first contact");
            TickMany(harness.Simulation, 1200, 1f / 120f);
            Assert.That(harness.Simulation.ProjectilesInFlight, Is.Zero);
            Assert.That(harness.Terrain.Grid.IsSolidWorld(harness.State.GetUnit("player.test.01").Position), Is.False);
        }

        [Test]
        public void SwapJump_NearbyDistanceIsTheSharedN0AndEveryRadiusPurchaseAddsTenPercentOfIt()
        {
            var landing = MeasureSwapJumpLanding();
            var enemyAt = new Vector2(landing.x + 1.8f, 0f);

            var baseHarness = CreateSwapJumpHarness(enemy: enemyAt);
            var baseEnemy = baseHarness.State.GetUnit("opponent.test.01");
            Assert.That(baseHarness.Simulation.TryFire(new AimState(new Vector2(-3f, 0f), Vector2.right, 8f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(baseHarness.Simulation, 120, 1f / 120f);
            Assert.That(baseEnemy.Position.x, Is.EqualTo(enemyAt.x).Within(0.01f), "1.8 is outside the base N0 of 1.4");

            var paid = CreateSwapJumpHarness(CreateSwapJumpProgress(0, 4), enemy: enemyAt);
            var paidEnemy = paid.State.GetUnit("opponent.test.01");
            Assert.That(paid.Simulation.TryFire(new AimState(new Vector2(-3f, 0f), Vector2.right, 8f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(paid.Simulation, 120, 1f / 120f);
            Assert.That(paidEnemy.Position.x, Is.EqualTo(-3f).Within(0.05f), "four purchases give N0 x 1.4 = 1.96");

            var close = CreateSwapJumpHarness(enemy: new Vector2(landing.x + 1.2f, 0f));
            var closeEnemy = close.State.GetUnit("opponent.test.01");
            Assert.That(close.Simulation.TryFire(new AimState(new Vector2(-3f, 0f), Vector2.right, 8f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(close.Simulation, 120, 1f / 120f);
            Assert.That(closeEnemy.Position.x, Is.EqualTo(-3f).Within(0.05f), "1.2 is inside the base N0");
        }

        [Test]
        public void SwapJump_PlainTransferEndsTheTurnAndTheChargeIsGone()
        {
            var harness = CreateSwapJumpHarness();
            Assert.That(harness.Simulation.ActiveInventory.GetSelectedRemainingAmmo(), Is.EqualTo(1));
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-3f, 0f), Vector2.right, 8f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 3600, 1f / 120f);
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent), "the transfer ends the turn");
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-3f, 0f), Vector2.right, 8f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.OutOfAmmo), "one per battle");
        }

        [Test]
        public void SwapJump_ExchangePutsTheEnemyAtTheThrowOriginAndEndsTheTurn()
        {
            var landing = MeasureSwapJumpLanding();
            var harness = CreateSwapJumpHarness(enemy: new Vector2(landing.x + 0.6f, 0f));
            var enemy = harness.State.GetUnit("opponent.test.01");
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-3f, 0f), Vector2.right, 8f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 3600, 1f / 120f);
            Assert.That(enemy.Position.x, Is.EqualTo(-3f).Within(0.05f), "the enemy stands at the throw origin");
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));
        }

        [Test]
        public void SwapJump_RegistryPaidAimAndRadiusStepsLimitsAndArtMatchTheCard()
        {
            const string id = "weapon.swap-jump";
            Assert.That(WeaponProgressionCatalog.TryGet(id, out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 0, 4, 0, 4 }));
            Assert.That(definition.GetEvolutionOptions(5), Is.Empty);
            Assert.That(definition.GetEvolutionOptions(10), Is.Empty);
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id);
            Assert.That(weapon.IconId, Is.EqualTo("teleport_5_10_A"));
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/teleport_5_10_A"), Is.Not.Null);

            var save = SaveData.CreateNew();
            save.inventory.unlockedWeaponIds.Add(id);
            var economy = new Game.Economy.EconomyService(save);
            economy.Grant(new Game.Data.Progression.ProgressionReward(300000, 100000, 10000, "test"), "test",
                string.Empty, System.Guid.NewGuid().ToString());
            save.inventory.GetOrCreateWeaponProgress(id).blueprints = 10000;
            var service = new Game.Progression.WeaponUpgradeService(save, economy);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.False, "no Core steps");
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Loadout).Applied, Is.False, "one per battle: no Loadout steps");
            for (var i = 0; i < 4; i++)
            {
                Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Aim).Applied, Is.True);
                Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Radius).Applied, Is.True);
            }
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Aim).Applied, Is.False);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Radius).Applied, Is.False);
            var restored = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save));
            restored.EnsureDefaults();
            var progress = restored.inventory.GetOrCreateWeaponProgress(id);
            Assert.That(WeaponEvolutionRuntimeResolver.Resolve(weapon, progress).TeleportExchangesEnemy, Is.False);
        }

        private static Harness CreatePlacedGrounderHarness(string carrierWeaponId, out Vector2 devicePosition,
            float damage = 24f, float impactRadius = 0.45f, bool moveOwnerAway = true)
        {
            var grounder = CreateWeapon("weapon.grounder", WeaponRole.DefensiveTool,
                damage: 0, impactRadius: 1.4f, ammo: 1);
            var carrier = CreateWeapon(carrierWeaponId, WeaponRole.DirectProjectile,
                damage: (int)damage, impactRadius: impactRadius, gravityScale: 0f);
            var harness = CreateHarness(grounder, opponentWeapon: carrier);
            var placed = default(Vector2?);
            harness.Simulation.GrounderDeployed += evt => placed = evt.Point;
            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(placed.HasValue, Is.True);
            devicePosition = placed.Value;
            // Setting the magnet down keeps the turn (owner decision 2026-10-09); the owner then ends it.
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            if (moveOwnerAway)
            {
                var player = harness.State.GetUnit("player.test.01");
                player.MoveTo(new Vector2(-8f, 0f));
                harness.Motors[player.UnitId].Teleport(player.Position);
            }

            return harness;
        }

        [TestCase("weapon.granata", "projectile.weapon.granata", true)]
        [TestCase("weapon.ion-shotgun", "projectile.weapon.ion-shotgun", true)]
        [TestCase("weapon.c4", "projectile.weapon.c4", true)]
        [TestCase("weapon.titanium-disc", "projectile.weapon.titanium-disc", true)]
        [TestCase("weapon.bur-rocket", "projectile.weapon.bur-rocket", true)]
        [TestCase("weapon.mortira", "projectile.weapon.mortira", true)]
        [TestCase("weapon.mortira", "projectile.weapon.mortira.fragment.1", true)]
        [TestCase("weapon.sticky-grenade", "projectile.weapon.sticky-grenade", true)]
        [TestCase("weapon.teleport", "projectile.weapon.teleport", true)]
        [TestCase("weapon.swap-jump", "projectile.weapon.swap-jump", true)]
        [TestCase("weapon.cryo-grenade", "projectile.weapon.cryo-grenade", true)]
        [TestCase("weapon.hopping-grenade", "projectile.weapon.hopping-grenade", true)]
        [TestCase("weapon.incendiary-grenade", "projectile.weapon.incendiary-grenade", true)]
        [TestCase("weapon.repair-jammer", "projectile.weapon.repair-jammer", true)]
        [TestCase("weapon.missle", "projectile.weapon.missle", true)]
        [TestCase("weapon.orbital-rocket", "projectile.weapon.orbital-rocket", true)]
        [TestCase("weapon.nuclear-charge", "projectile.weapon.nuclear-charge", true)]
        [TestCase("weapon.impulse", "projectile.weapon.impulse", false)]
        [TestCase("weapon.emp", "projectile.weapon.emp", false)]
        public void Grounder_CatchesEveryHostilePhysicalCarrierAndNeverTheEnergyOnes(
            string weaponId, string projectileId, bool caught)
        {
            var harness = CreatePlacedGrounderHarness(weaponId, out var device);
            var shot = ProjectileDefinition.CreateRuntime(projectileId, 0.1f, 0f, 3f, 24, 0.45f);
            harness.Simulation.Spawn(new ProjectileSpawnRequest(
                shot, "opponent.test.01", device + new Vector2(0.8f, 0.8f), Vector2.zero, 0.2f, Color.white));
            TickMany(harness.Simulation, 150, 1f / 120f);
            Assert.That(harness.Simulation.ProjectilesInFlight, caught ? Is.Zero : Is.EqualTo(1),
                caught ? "the magnet pulled the carrier in and ended it" : "an energy carrier flies on");
        }

        [Test]
        public void Grounder_InterceptedBlastHurtsTheOwnerOnlyIfTheOwnerStandsInsideThePhysicalRadius()
        {
            var far = CreatePlacedGrounderHarness("weapon.granata", out var farDevice, damage: 24, impactRadius: 1.1f);
            far.Simulation.Spawn(new ProjectileSpawnRequest(
                ProjectileDefinition.CreateRuntime("projectile.weapon.granata", 0.1f, 0f, 3f, 24, 1.1f),
                "opponent.test.01", farDevice + new Vector2(0.8f, 0.8f), Vector2.zero, 0.2f, Color.white));
            TickMany(far.Simulation, 150, 1f / 120f);
            Assert.That(far.State.GetUnit("player.test.01").Health, Is.EqualTo(100), "the owner is out of reach");

            var near = CreatePlacedGrounderHarness("weapon.granata", out var nearDevice, damage: 24, impactRadius: 1.1f,
                moveOwnerAway: false);
            near.Simulation.Spawn(new ProjectileSpawnRequest(
                ProjectileDefinition.CreateRuntime("projectile.weapon.granata", 0.1f, 0f, 3f, 24, 1.1f),
                "opponent.test.01", nearDevice + new Vector2(0.8f, 0.8f), Vector2.zero, 0.2f, Color.white));
            TickMany(near.Simulation, 150, 1f / 120f);
            Assert.That(near.State.GetUnit("player.test.01").Health, Is.LessThan(100), "an adjacent owner takes the blast");
        }

        [Test]
        public void Grounder_RegistryLimitsPaidCoreAndRadiusStepsAndAHealthPointBudgetOfFortyFive()
        {
            const string id = "weapon.grounder";
            Assert.That(WeaponProgressionCatalog.TryGet(id, out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 4, 0, 0, 4 }));
            Assert.That(PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id).AmmoCount, Is.EqualTo(1));
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/grounder"), Is.Not.Null);

            var save = SaveData.CreateNew();
            save.inventory.unlockedWeaponIds.Add(id);
            var economy = new Game.Economy.EconomyService(save);
            economy.Grant(new Game.Data.Progression.ProgressionReward(300000, 100000, 10000, "test"), "test",
                string.Empty, System.Guid.NewGuid().ToString());
            save.inventory.GetOrCreateWeaponProgress(id).blueprints = 10000;
            var service = new Game.Progression.WeaponUpgradeService(save, economy);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Aim).Applied, Is.False, "no Aim steps");
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Loadout).Applied, Is.False, "one per battle: no Loadout steps");
            for (var i = 0; i < 4; i++)
            {
                Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.True);
                Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Radius).Applied, Is.True);
            }
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.False);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Radius).Applied, Is.False);
            var restored = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save));
            restored.EnsureDefaults();
            var progress = restored.inventory.GetOrCreateWeaponProgress(id);
            Assert.That(WeaponUpgradeChoiceResolver.Count(progress, WeaponUpgradePath.Core), Is.EqualTo(4));
            Assert.That(WeaponUpgradeChoiceResolver.Count(progress, WeaponUpgradePath.Radius), Is.EqualTo(4));
        }

        private static SaveWeaponProgressData CreateForceFieldProgress(int coreSteps, int radiusSteps)
        {
            var progress = new SaveWeaponProgressData
            {
                weaponId = "weapon.force-field",
                rank = 1 + coreSteps + radiusSteps
            };
            progress.EnsureDefaults();
            var rank = 2;
            for (var i = 0; i < coreSteps; i++)
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = rank++, path = (int)WeaponUpgradePath.Core });
            for (var i = 0; i < radiusSteps; i++)
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = rank++, path = (int)WeaponUpgradePath.Radius });
            return progress;
        }

        private static Harness CreateForceFieldHarness(string carrierWeaponId, SaveWeaponProgressData progress = null,
            WeaponDefinition opponentOverride = null)
        {
            var field = CreateWeapon("weapon.force-field", WeaponRole.DefensiveTool, damage: 0, impactRadius: 1.4f, ammo: 1);
            var carrier = opponentOverride ?? CreateWeapon(carrierWeaponId, WeaponRole.DirectProjectile,
                damage: 24, impactRadius: 0.45f, gravityScale: 0f);
            return CreateHarness(field, opponentWeapon: carrier, playerWeaponProgress: progress);
        }

        /// <summary>Where a shot flying right along the given height enters a sphere of this centre and radius.</summary>
        private static float FieldEntryX(Vector2 center, float radius, float height)
        {
            var dy = height - center.y;
            return center.x - Mathf.Sqrt(Mathf.Max(0f, radius * radius - dy * dy));
        }

        /// <summary>Sets the field down (which keeps the turn, owner decision 2026-10-09) and then ends the turn.</summary>
        private static void PlaceForceField(Harness harness)
        {
            var team = harness.State.Turn.ActiveTeam;
            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(team), "setting the field down keeps the turn");
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
        }

        [TestCase("weapon.impulse", true)]
        [TestCase("weapon.emp", true)]
        [TestCase("weapon.granata", false)]
        [TestCase("weapon.missle", false)]
        [TestCase("weapon.mortira", false)]
        public void ForceField_AbsorbsHostileEnergyCarriersAtTheBoundaryAndLetsPhysicalOnesThrough(
            string carrierId, bool absorbed)
        {
            var harness = CreateForceFieldHarness(carrierId);
            var absorbedAt = default(Vector2?);
            var impacts = 0;
            harness.Simulation.ForceFieldAbsorbed += (id, point) => absorbedAt = point;
            harness.Simulation.ProjectileExploded += (id, impact) =>
            {
                if (impact.Damage > 0) impacts++;
            };
            var fieldCenter = Vector2.zero;
            harness.Simulation.ForceFieldDeployed += evt => fieldCenter = evt.Point;
            PlaceForceField(harness);
            var player = harness.State.GetUnit("player.test.01");
            var shot = ProjectileDefinition.CreateRuntime("projectile." + carrierId, 0.1f, 0f, 3f, 24, 0.45f);
            harness.Simulation.Spawn(new ProjectileSpawnRequest(
                shot, "opponent.test.01", new Vector2(-8f, 0f), Vector2.right * 8f, 0.2f, Color.white));
            TickMany(harness.Simulation, 240, 1f / 120f);

            if (absorbed)
            {
                Assert.That(absorbedAt.HasValue, Is.True);
                Assert.That(absorbedAt.Value.x, Is.EqualTo(FieldEntryX(fieldCenter, 2.1f, 0f)).Within(0.25f), "stopped on the boundary (1.5 x N0)");
                Assert.That(Vector2.Distance(fieldCenter, player.Position), Is.LessThan(1.2f), "the device stands beside its owner");
                Assert.That(harness.Simulation.ProjectilesInFlight, Is.Zero);
                Assert.That(impacts, Is.Zero, "no blast at all");
                Assert.That(player.Health, Is.EqualTo(player.MaxHealth));
            }
            else
            {
                Assert.That(absorbedAt.HasValue, Is.False, "physical carriers are the magnet's business");
                Assert.That(harness.Simulation.ProjectilesInFlight > 0 || impacts > 0 || player.Health < player.MaxHealth,
                    Is.True, "the physical shot keeps flying or lands; the field never removes it");
            }
        }

        [Test]
        public void ForceField_IgnoresFriendlyEnergyAndKeepsAlreadyAppliedStatuses()
        {
            var harness = CreateForceFieldHarness("weapon.emp");
            var enemy = harness.State.GetUnit("opponent.test.01");
            var owner = harness.State.GetUnit("player.test.01");
            var absorbedCount = 0;
            harness.Simulation.ForceFieldAbsorbed += (_, _) => absorbedCount++;
            PlaceForceField(harness);
            var shot = ProjectileDefinition.CreateRuntime("projectile.weapon.emp", 0.1f, 0f, 3f, 24, 0.45f);
            // The owner's own energy charge passes through its own field.
            harness.Simulation.Spawn(new ProjectileSpawnRequest(
                shot, owner.UnitId, owner.Position + new Vector2(0.4f, 0f), Vector2.right * 4f, 0.2f, Color.white));
            TickMany(harness.Simulation, 60, 1f / 120f);
            Assert.That(absorbedCount, Is.Zero);
            Assert.That(harness.Simulation.ActiveForceFieldCount, Is.EqualTo(1));
        }

        [Test]
        public void ForceField_RadiusIsOneAndAHalfN0AndEveryRadiusPurchaseAddsTenPercentOfIt()
        {
            foreach (var (steps, expected) in new[] { (0, 2.1f), (4, 2.94f) })
            {
                var harness = CreateForceFieldHarness("weapon.impulse", CreateForceFieldProgress(0, steps));
                var seen = 0f;
                var center = Vector2.zero;
                harness.Simulation.ForceFieldDeployed += evt => { seen = evt.Radius; center = evt.Point; };
                var absorbedAt = default(Vector2?);
                harness.Simulation.ForceFieldAbsorbed += (_, point) => absorbedAt = point;
                PlaceForceField(harness);
                Assert.That(seen, Is.EqualTo(expected).Within(0.001f));
                var player = harness.State.GetUnit("player.test.01");
                harness.Simulation.Spawn(new ProjectileSpawnRequest(
                    ProjectileDefinition.CreateRuntime("projectile.weapon.impulse", 0.1f, 0f, 3f, 24, 0.45f),
                    "opponent.test.01", new Vector2(-9f, 0f), Vector2.right * 8f, 0.2f, Color.white));
                TickMany(harness.Simulation, 300, 1f / 120f);
                Assert.That(absorbedAt.Value.x, Is.EqualTo(FieldEntryX(center, expected, 0f)).Within(0.25f));
            }
        }

        [Test]
        public void ForceField_LastsTwoEnemyTurnsAndEachCorePurchaseAddsOneUpToSix()
        {
            foreach (var (core, enemyTurns) in new[] { (0, 2), (4, 6) })
            {
                var harness = CreateForceFieldHarness("weapon.impulse", CreateForceFieldProgress(core, 0));
                var removed = 0;
                harness.Simulation.ForceFieldRemoved += _ => removed++;
                PlaceForceField(harness);
                Assert.That(harness.Simulation.ActiveForceFieldCount, Is.EqualTo(1));
                for (var turn = 1; turn <= enemyTurns; turn++)
                {
                    harness.Simulation.AdvanceTurnDueToNoUsableWeapon();   // enemy turn ends
                    Assert.That(removed, Is.EqualTo(turn == enemyTurns ? 1 : 0), $"core {core}, enemy turn {turn}");
                    if (turn < enemyTurns) harness.Simulation.AdvanceTurnDueToNoUsableWeapon(); // our turn ends
                }
                Assert.That(harness.Simulation.ActiveForceFieldCount, Is.Zero);
            }
        }

        [Test]
        public void ForceField_IsOnePerBattleAndPlacingItKeepsTheTurn()
        {
            var harness = CreateForceFieldHarness("weapon.impulse");
            Assert.That(harness.Simulation.CanUsePlayerWeapon(harness.Simulation.ActiveInventory.Selected), Is.True);
            PlaceForceField(harness);
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));
            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.OutOfAmmo));
        }

        [Test]
        public void ForceField_CutsAnEnergyBeamWhereItEntersAndNotABeamThatStartsInside()
        {
            var laser = CreateWeapon("weapon.bur", WeaponRole.ShortRangeBurst, damage: 18, impactRadius: 0.7f, ammo: -1);
            var field = CreateWeapon("weapon.force-field", WeaponRole.DefensiveTool, damage: 0, impactRadius: 1.4f, ammo: 1);
            var harness = CreateHarness(laser, opponentWeapon: field);
            var opponent = harness.State.GetUnit("opponent.test.01");
            opponent.MoveTo(new Vector2(0f, 0f));
            harness.Motors[opponent.UnitId].Teleport(opponent.Position);
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();            // the opponent acts first
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));
            var fieldCenter = Vector2.zero;
            harness.Simulation.ForceFieldDeployed += evt => fieldCenter = evt.Point;
            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent), "setting it down keeps the turn");
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));

            var range = -1f;
            var cutAt = default(Vector2?);
            harness.Simulation.LinearWeaponEffectStarted += evt => range = evt.Range;
            harness.Simulation.ForceFieldAbsorbed += (_, point) => cutAt = point;
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-3f, 0f), Vector2.right, 0f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            var entry = FieldEntryX(fieldCenter, 2.1f, 0f);
            Assert.That(range, Is.EqualTo(entry + 3f).Within(0.05f), "from x -3 to where the beam enters the sphere");
            Assert.That(cutAt.Value.x, Is.EqualTo(entry).Within(0.05f));
        }

        [Test]
        public void ForceField_RegistryPaidCoreAndRadiusStepsLimitsDescriptionAndArtMatchTheCard()
        {
            const string id = "weapon.force-field";
            Assert.That(WeaponProgressionCatalog.TryGet(id, out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 4, 0, 0, 4 }));
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id);
            Assert.That(weapon.AmmoCount, Is.EqualTo(1));
            Assert.That(weapon.ImpactRadius, Is.EqualTo(PrototypeWeaponLibrary.SharedNearbyRadius), "the shared N0");
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/force_field"), Is.Not.Null);
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/force_field_sphere"), Is.Not.Null);
            Assert.That(Game.App.WorkshopBaseStatDescriptionKeyResolver.Resolve(WeaponUpgradePath.Core, id),
                Is.EqualTo("architect.detail.core.grounder"));

            var save = SaveData.CreateNew();
            save.inventory.unlockedWeaponIds.Add(id);
            var economy = new Game.Economy.EconomyService(save);
            economy.Grant(new Game.Data.Progression.ProgressionReward(300000, 100000, 10000, "test"), "test",
                string.Empty, System.Guid.NewGuid().ToString());
            save.inventory.GetOrCreateWeaponProgress(id).blueprints = 10000;
            var service = new Game.Progression.WeaponUpgradeService(save, economy);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Aim).Applied, Is.False);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Loadout).Applied, Is.False);
            for (var i = 0; i < 4; i++)
            {
                Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.True);
                Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Radius).Applied, Is.True);
            }
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.False);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Radius).Applied, Is.False);
            var restored = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save));
            restored.EnsureDefaults();
            var progress = restored.inventory.GetOrCreateWeaponProgress(id);
            Assert.That(WeaponUpgradeChoiceResolver.Count(progress, WeaponUpgradePath.Core), Is.EqualTo(4));
            Assert.That(WeaponUpgradeChoiceResolver.Count(progress, WeaponUpgradePath.Radius), Is.EqualTo(4));
        }

        private static SaveWeaponProgressData CreateBoostProgress(int loadoutSteps, int radiusSteps)
        {
            var progress = new SaveWeaponProgressData
            {
                weaponId = "weapon.boost",
                rank = 1 + loadoutSteps + radiusSteps
            };
            progress.EnsureDefaults();
            var rank = 2;
            for (var i = 0; i < loadoutSteps; i++)
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = rank++, path = (int)WeaponUpgradePath.Loadout });
            for (var i = 0; i < radiusSteps; i++)
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = rank++, path = (int)WeaponUpgradePath.Radius });
            return progress;
        }

        private static Harness CreateBoostHarness(SaveWeaponProgressData progress = null, int ammo = 2)
        {
            var boost = CreateWeapon("weapon.boost", WeaponRole.MovementTool, damage: 0, impactRadius: 0.1f, ammo: ammo,
                gravityScale: 0f);
            return CreateHarness(boost, playerWeaponProgress: progress);
        }

        private static readonly AimState NoAim = new AimState(Vector2.zero, Vector2.zero, 0f, false);

        [Test]
        public void Boost_RisesStraightUpToTheTopOfAJumpAndHangsWithoutGravity()
        {
            var jumpHarness = CreateBoostHarness();
            var jumper = jumpHarness.State.GetUnit("player.test.01");
            var floorY = jumper.Position.y;
            Assert.That(jumpHarness.Simulation.TryStartJump(1), Is.EqualTo(BattleJumpOutcome.Jumped));
            var jumpApex = floorY;
            for (var i = 0; i < 400; i++)
            {
                jumpHarness.Simulation.Tick(1f / 120f);
                jumpApex = Mathf.Max(jumpApex, jumper.Position.y);
            }

            var harness = CreateBoostHarness();
            var unit = harness.State.GetUnit("player.test.01");
            var startX = unit.Position.x;
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            Assert.That(harness.Simulation.HasPlayerBoost, Is.True);
            TickMany(harness.Simulation, 360, 1f / 120f);                    // 3 s
            var hoverY = unit.Position.y;
            Assert.That(hoverY, Is.EqualTo(jumpApex).Within(0.2f), "up to roughly the apex of an ordinary jump");
            Assert.That(unit.Position.x, Is.EqualTo(startX).Within(0.001f), "vertical, no arc");
            TickMany(harness.Simulation, 120, 1f / 120f);
            Assert.That(unit.Position.y, Is.EqualTo(hoverY).Within(0.001f), "it hangs there, gravity does not act");
            Assert.That(harness.State.Turn.ActionSpent, Is.False, "the fuel does not spend the action");
        }

        [Test]
        public void Boost_ABlastKnocksTheHoveringDroidAwayAndCutsTheFuel()
        {
            var boost = CreateWeapon("weapon.boost", WeaponRole.MovementTool, damage: 0, impactRadius: 0.1f, ammo: 2,
                gravityScale: 0f);
            var harness = CreateHarness(boost, CreateWeapon("weapon.impulse", damage: 10, impactRadius: 1.5f));
            var unit = harness.State.GetUnit("player.test.01");
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 240, 1f / 120f);
            Assert.That(harness.Simulation.HasPlayerBoost, Is.True);
            var hoverPosition = unit.Position;
            var blast = ProjectileDefinition.CreateRuntime("projectile.weapon.impulse", 0.1f, 0f, 2f, 10, 1.5f);
            harness.Simulation.Spawn(new ProjectileSpawnRequest(
                blast, "opponent.test.01", hoverPosition + new Vector2(-1.2f, 0f), Vector2.right * 8f, 0.2f, Color.white));
            TickMany(harness.Simulation, 30, 1f / 120f);
            Assert.That(harness.Simulation.HasPlayerBoost, Is.False, "the knock cuts the fuel");
            TickMany(harness.Simulation, 30, 1f / 120f);
            Assert.That(unit.Position.x, Is.GreaterThan(hoverPosition.x + 0.05f), "the blast pushed it away");
        }

        [Test]
        public void Boost_SteersInFourDirectionsAndOtherDroidsBlockTheBody()
        {
            var harness = CreateBoostHarness(CreateBoostProgress(0, 4));     // nine seconds of fuel
            var unit = harness.State.GetUnit("player.test.01");
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 60, 1f / 120f);
            var hoverY = unit.Position.y;
            var half = MotorHoverSpeed * 0.5f;                                // half a second of steering

            harness.Simulation.SetBoostInput(0, 1);
            TickMany(harness.Simulation, 60, 1f / 120f);
            Assert.That(unit.Position.y - hoverY, Is.EqualTo(half).Within(0.1f), "up");
            harness.Simulation.SetBoostInput(0, -1);
            TickMany(harness.Simulation, 60, 1f / 120f);
            Assert.That(unit.Position.y, Is.EqualTo(hoverY).Within(0.1f), "down");

            var x0 = unit.Position.x;
            harness.Simulation.SetBoostInput(1, 0);
            TickMany(harness.Simulation, 60, 1f / 120f);
            Assert.That(unit.Position.x - x0, Is.EqualTo(half).Within(0.1f), "right");
            harness.Simulation.SetBoostInput(-1, 0);
            TickMany(harness.Simulation, 60, 1f / 120f);
            Assert.That(unit.Position.x, Is.EqualTo(x0).Within(0.1f), "left");

            // The opposing droid stands at x = 3: pushing right never goes through it.
            harness.Simulation.SetBoostInput(1, 0);
            TickMany(harness.Simulation, 480, 1f / 120f);
            Assert.That(unit.Position.x, Is.LessThan(3f), "other droids block the body");
            Assert.That(harness.Simulation.HasPlayerBoost, Is.True, "the timer keeps running while blocked");
        }

        [Test]
        public void Boost_CeilingStopsTheRiseAndTheTimerKeepsGoing()
        {
            var harness = CreateBoostHarness();
            harness.Terrain.StampSolidRect(new Vector2(-3f, 2.2f), new Vector2(4f, 1f)); // underside at y = 1.7
            var unit = harness.State.GetUnit("player.test.01");
            const float halfHeight = 0.5f;                                     // the test motor profile
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 60, 1f / 120f);
            var apexY = unit.Position.y;
            Assert.That(apexY + halfHeight, Is.LessThan(1.7f), "the ordinary apex is below this ceiling");
            harness.Simulation.SetBoostInput(0, 1);
            TickMany(harness.Simulation, 180, 1f / 120f);
            Assert.That(unit.Position.y + halfHeight, Is.LessThanOrEqualTo(1.72f), "stopped under the ceiling");
            Assert.That(unit.Position.y, Is.GreaterThan(apexY + 0.2f), "it did climb up to it");
            Assert.That(harness.Simulation.HasPlayerBoost, Is.True, "the timer keeps running");
        }

        [Test]
        public void Boost_LastsFiveSecondsAndEveryRadiusPurchaseAddsOne()
        {
            foreach (var (radius, seconds) in new[] { (0, 5f), (4, 9f) })
            {
                var harness = CreateBoostHarness(CreateBoostProgress(0, radius));
                Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
                TickMany(harness.Simulation, Mathf.RoundToInt((seconds - 0.2f) * 120f), 1f / 120f);
                Assert.That(harness.Simulation.HasPlayerBoost, Is.True, $"still burning before {seconds}");
                TickMany(harness.Simulation, 48, 1f / 120f);
                Assert.That(harness.Simulation.HasPlayerBoost, Is.False, $"burned out after {seconds}");
            }
        }

        [Test]
        public void Boost_SecondPressOrTheEndOfTimeLetsTheDroidFallAndLandWithoutSpendingTheAction()
        {
            var harness = CreateBoostHarness();
            var unit = harness.State.GetUnit("player.test.01");
            var floorY = unit.Position.y;
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 360, 1f / 120f);
            Assert.That(unit.Position.y, Is.GreaterThan(floorY + 0.3f));
            Assert.That(harness.Simulation.ActiveInventory.GetSelectedRemainingAmmo(), Is.EqualTo(1));

            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired), "second press");
            Assert.That(harness.Simulation.HasPlayerBoost, Is.False);
            Assert.That(harness.Simulation.ActiveInventory.GetSelectedRemainingAmmo(), Is.EqualTo(1), "no second charge spent");
            TickMany(harness.Simulation, 480, 1f / 120f);
            Assert.That(unit.Position.y, Is.LessThan(floorY + 0.1f), "fell back down to the surface");
            Assert.That(harness.Motors[unit.UnitId].IsStable, Is.True);
            Assert.That(harness.State.Turn.ActionSpent, Is.False);
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));
        }

        [Test]
        public void Boost_ChargesRunOutAndTheTurnEndingCutsTheFuel()
        {
            var harness = CreateBoostHarness();
            Assert.That(harness.Simulation.ActiveInventory.GetSelectedRemainingAmmo(), Is.EqualTo(2));
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 240, 1f / 120f);
            var unit = harness.State.GetUnit("player.test.01");
            var airborneY = unit.Position.y;
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();     // the turn ends while hovering
            Assert.That(harness.Simulation.HasPlayerBoost, Is.False);
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));
            TickMany(harness.Simulation, 480, 1f / 120f);
            Assert.That(unit.Position.y, Is.LessThan(airborneY - 0.3f), "the droid fell once the fuel was cut");

            var spent = CreateBoostHarness(null, ammo: 1);
            Assert.That(spent.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            Assert.That(spent.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));  // cut the fuel
            TickMany(spent.Simulation, 480, 1f / 120f);
            Assert.That(spent.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.OutOfAmmo));
        }

        [Test]
        public void Boost_RegistryLimitsRadiusSecondsLoadoutChargesAndArtMatchTheCard()
        {
            const string id = "weapon.boost";
            Assert.That(WeaponProgressionCatalog.TryGet(id, out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 0, 0, 4, 4 }));
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id);
            Assert.That(weapon.AmmoCount, Is.EqualTo(2));
            Assert.That(WeaponUpgradeChoiceResolver.ResolveBoostSeconds(0), Is.EqualTo(5f));
            Assert.That(WeaponUpgradeChoiceResolver.ResolveBoostSeconds(4), Is.EqualTo(9f));
            Assert.That(BattleSimulation.RequiresAim(weapon), Is.False, "no aiming, the fuel is lit in place");
            Assert.That(BattleSimulation.IsBattleMechanicAvailable(weapon), Is.True);
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/boost"), Is.Not.Null);

            var save = SaveData.CreateNew();
            save.inventory.unlockedWeaponIds.Add(id);
            var economy = new Game.Economy.EconomyService(save);
            economy.Grant(new Game.Data.Progression.ProgressionReward(300000, 100000, 10000, "test"), "test",
                string.Empty, System.Guid.NewGuid().ToString());
            save.inventory.GetOrCreateWeaponProgress(id).blueprints = 10000;
            var service = new Game.Progression.WeaponUpgradeService(save, economy);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.False);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Aim).Applied, Is.False);
            for (var i = 0; i < 4; i++)
            {
                Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Loadout).Applied, Is.True);
                Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Radius).Applied, Is.True);
            }
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Loadout).Applied, Is.False);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Radius).Applied, Is.False);
            var restored = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save));
            restored.EnsureDefaults();
            var progress = restored.inventory.GetOrCreateWeaponProgress(id);
            Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(weapon, definition, progress, WeaponUpgradePath.Radius),
                Is.EqualTo(9f));
            Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(weapon, definition, progress, WeaponUpgradePath.Loadout),
                Is.EqualTo(6f));
        }

        private const float MotorHoverSpeed = Game.Gameplay.Battle.Motion.UnitMotor.HoverMoveSpeed;

        private static Harness CreateSkyHookHarness(Vector2? enemy = null, Vector2? ally = null, WeaponDefinition opponentWeapon = null)
        {
            var rocket = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.sky-hook");
            var harness = CreateHarness(rocket, opponentWeapon: opponentWeapon, secondPlayerPosition: ally);
            if (enemy.HasValue)
            {
                var opponent = harness.State.GetUnit("opponent.test.01");
                opponent.MoveTo(enemy.Value);
                harness.Motors[opponent.UnitId].Teleport(enemy.Value);
            }

            return harness;
        }

        private const float SkyHookRocketX = -3f;           // set up at the droid's feet (owner decision 2026-10-09)
        private const float SkyHookTouchX = -3f + 0.45f;    // a droid this close touches the rocket's body
        private const int SkyHookArmingTicks = 361;         // three seconds at 120 Hz before lift-off
        private const float SkyHookApexY = 8f - 0.75f;      // the top of the test arena minus the margin

        [Test]
        public void SkyHook_StandsAtTheFeetForThreeSecondsThenFliesUpAtTheSharedSpeedAndBlastsBelowTheArenaTop()
        {
            var harness = CreateSkyHookHarness();
            var blast = default(Vector2?);
            harness.Simulation.ProjectileExploded += (id, impact) => blast = impact.Point;
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired), "no aim needed");
            var rocket = harness.Simulation.Projectiles[0];
            Assert.That(rocket.Velocity.x, Is.EqualTo(0f).Within(0.001f));
            Assert.That(rocket.Velocity.y, Is.EqualTo(PrototypeWeaponLibrary.SharedProjectileSpeed).Within(0.001f));
            Assert.That(rocket.Position.x, Is.EqualTo(SkyHookRocketX).Within(0.1f), "at the droid's feet");
            var standing = rocket.Position;
            TickMany(harness.Simulation, 350, 1f / 120f);
            Assert.That(rocket.Position, Is.EqualTo(standing), "it stands for three seconds");
            Assert.That(harness.Simulation.CanAcceptMovementInput(), Is.True, "the owner may step away meanwhile");
            TickMany(harness.Simulation, 600, 1f / 120f);
            Assert.That(blast.HasValue, Is.True);
            Assert.That(blast.Value.y, Is.EqualTo(SkyHookApexY).Within(0.1f), "slightly below the top of the arena");
            Assert.That(blast.Value.x, Is.EqualTo(SkyHookRocketX).Within(0.1f), "no drift");
            TickMany(harness.Simulation, 3600, 1f / 120f);
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent), "the shot ends the turn");
        }

        [Test]
        public void SkyHook_ErasesGroundWithoutALimitOnTheWayUp()
        {
            var harness = CreateSkyHookHarness();
            harness.Terrain.StampSolidRect(new Vector2(SkyHookRocketX, 4f), new Vector2(3f, 5f));   // a thick slab, y 1.5..6.5
            Assert.That(harness.Terrain.Grid.IsSolidWorld(new Vector2(SkyHookRocketX, 4f)), Is.True);
            var blast = default(Vector2?);
            harness.Simulation.ProjectileExploded += (id, impact) => blast = impact.Point;
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, SkyHookArmingTicks + 600, 1f / 120f);
            Assert.That(blast.HasValue, Is.True);
            Assert.That(blast.Value.y, Is.EqualTo(SkyHookApexY).Within(0.1f), "five units of ground did not stop it");
            Assert.That(harness.Terrain.Grid.IsSolidWorld(new Vector2(SkyHookRocketX, 4f)), Is.False, "the channel is open");
        }

        [Test]
        public void SkyHook_CarriesTheFirstTouchedEnemyUpAndThrowsItSidewaysAtTheEnd()
        {
            var harness = CreateSkyHookHarness(enemy: new Vector2(SkyHookTouchX, 0f));        // touching the rocket's body
            var enemy = harness.State.GetUnit("opponent.test.01");
            var health = enemy.Health;
            var thrown = Vector2.zero;
            harness.Simulation.ProjectileExploded += (id, impact) => thrown = harness.Motors[enemy.UnitId].Velocity;
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, SkyHookArmingTicks + 24, 1f / 120f);
            Assert.That(enemy.Position.y, Is.GreaterThan(1f), "lifted along with the rocket");
            Assert.That(enemy.Position.x, Is.EqualTo(SkyHookTouchX).Within(0.05f));
            var speedSeen = enemy.Position.y;
            TickMany(harness.Simulation, 12, 1f / 120f);
            Assert.That((enemy.Position.y - speedSeen) / 0.1f, Is.EqualTo(PrototypeWeaponLibrary.SharedProjectileSpeed).Within(1.5f),
                "carried at the rocket's own speed");
            TickMany(harness.Simulation, 600, 1f / 120f);
            Assert.That(enemy.Health, Is.LessThan(health), "the final blast hurts it");
            // The harpoon's final throw: 60 degrees up, about two rope lengths of range in free space.
            var expected = Mathf.Sqrt(2f * WeaponUpgradeChoiceResolver.RopeBaseLength * 8.6f / Mathf.Sin(120f * Mathf.Deg2Rad));
            Assert.That(thrown.magnitude, Is.EqualTo(expected).Within(0.3f));
            Assert.That(Mathf.Atan2(thrown.y, thrown.x) * Mathf.Rad2Deg, Is.EqualTo(60f).Within(2f), "sideways towards the owner's facing");
            TickMany(harness.Simulation, 1200, 1f / 120f);
            Assert.That(enemy.Position.x, Is.GreaterThan(SkyHookTouchX + 4f), "it flew away and landed");
            Assert.That(enemy.Position.y, Is.LessThan(2f), "and fell back down");
        }

        [Test]
        public void SkyHook_PicksUpOnlyTheFirstEnemyOnThePathAndNeverAnAlly()
        {
            var harness = CreateSkyHookHarness(enemy: new Vector2(SkyHookTouchX, 3f), ally: new Vector2(SkyHookTouchX, 0.3f));
            var enemy = harness.State.GetUnit("opponent.test.01");
            var ally = harness.State.GetUnit("player.test.02");
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, SkyHookArmingTicks + 60, 1f / 120f);
            Assert.That(ally.Position.y, Is.EqualTo(0.3f).Within(0.5f), "an ally on the way is not carried (it may be pushed by gravity only)");
            Assert.That(enemy.Position.y, Is.GreaterThan(3.5f), "the enemy further up was picked up on the vertical path");
        }

        [Test]
        public void SkyHook_CarriedDroidWhoMeetsAGroundOrCeilingLetsGoAndFallsWhileTheRocketGoesOn()
        {
            var harness = CreateSkyHookHarness(enemy: new Vector2(SkyHookTouchX, 0.3f));
            harness.Terrain.StampSolidRect(new Vector2(SkyHookRocketX, 3.5f), new Vector2(4f, 1.5f));   // a ceiling, y 2.75..4.25
            var enemy = harness.State.GetUnit("opponent.test.01");
            var blast = default(Vector2?);
            harness.Simulation.ProjectileExploded += (id, impact) => blast = impact.Point;
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            var highest = enemy.Position.y;
            for (var i = 0; i < SkyHookArmingTicks + 480; i++)
            {
                harness.Simulation.Tick(1f / 120f);
                highest = Mathf.Max(highest, enemy.Position.y);
            }

            Assert.That(highest, Is.LessThan(2.75f), "the droid never went through the ceiling");
            Assert.That(blast.HasValue && blast.Value.y > SkyHookApexY - 0.2f, Is.True, "the rocket went on through it");
            Assert.That(harness.Motors[enemy.UnitId].Velocity.x, Is.LessThan(1f), "not thrown: it was let go earlier");
        }

        [Test]
        public void SkyHook_AHostileMagnetStopsTheRocketAndTheCarriedDroidJustFalls()
        {
            var grounder = CreateWeapon("weapon.grounder", WeaponRole.DefensiveTool, damage: 0, impactRadius: 1.4f, ammo: 1);
            var harness = CreateSkyHookHarness(enemy: new Vector2(-1.2f, 0f), opponentWeapon: grounder);
            var blast = default(Vector2?);
            harness.Simulation.ProjectileExploded += (id, impact) => blast = impact.Point;
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();                       // the opponent acts
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.UtilityUsed));   // magnet at x = -1.66
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();                       // which ends its turn
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, SkyHookArmingTicks + 240, 1f / 120f);
            Assert.That(blast.HasValue, Is.True);
            Assert.That(blast.Value.y, Is.LessThan(3f), "it blasted at the magnet, not at the top");
        }

        [Test]
        public void SkyHook_RegistryOnePerBattleCorePurchasesAndArtMatchTheCard()
        {
            const string id = "weapon.sky-hook";
            Assert.That(WeaponProgressionCatalog.TryGet(id, out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 4, 0, 0, 0 }));
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id);
            Assert.That(weapon.AmmoCount, Is.EqualTo(1), "one per battle");
            Assert.That(weapon.MinPower, Is.EqualTo(PrototypeWeaponLibrary.SharedProjectileSpeed), "lifts off at V0");
            Assert.That(weapon.ImpactRadius, Is.EqualTo(PrototypeWeaponLibrary.SharedExplosionRadius), "the shared R0");
            Assert.That(BattleSimulation.RequiresAim(weapon), Is.False);
            Assert.That(BattleSimulation.IsBattleMechanicAvailable(weapon), Is.True);
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/sky_hook"), Is.Not.Null);
            Assert.That(Resources.Load<Texture2D>("UI/Generated/missle_tail_clean"), Is.Not.Null);

            var save = SaveData.CreateNew();
            save.inventory.unlockedWeaponIds.Add(id);
            var economy = new Game.Economy.EconomyService(save);
            economy.Grant(new Game.Data.Progression.ProgressionReward(300000, 100000, 10000, "test"), "test",
                string.Empty, System.Guid.NewGuid().ToString());
            save.inventory.GetOrCreateWeaponProgress(id).blueprints = 10000;
            var service = new Game.Progression.WeaponUpgradeService(save, economy);
            foreach (var path in new[] { WeaponUpgradePath.Aim, WeaponUpgradePath.Loadout, WeaponUpgradePath.Radius })
                Assert.That(service.TryUpgrade(id, path).Applied, Is.False, path.ToString());
            for (var i = 0; i < 4; i++) Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.True);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.False);
            var restored = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save));
            restored.EnsureDefaults();
            Assert.That(WeaponUpgradeChoiceResolver.Count(restored.inventory.GetOrCreateWeaponProgress(id), WeaponUpgradePath.Core),
                Is.EqualTo(4));
        }

        private static SaveWeaponProgressData CreateSpiderProgress(string optionId, int steps = 1)
        {
            var progress = new SaveWeaponProgressData { weaponId = "weapon.spider-mine", rank = 5 + steps };
            progress.EnsureDefaults();
            for (var rank = 2; rank <= 5; rank++)
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = rank, path = (int)WeaponUpgradePath.Core });
            progress.evolutionChoices.Add(new SaveWeaponEvolutionChoiceData { rank = 5, optionId = optionId });
            progress.specialUpgrades.Add(new SaveWeaponSpecialUpgradeData { rank = 5, purchaseCount = steps });
            return progress;
        }

        private static Harness CreateSpiderHarness(Vector2 enemy, SaveWeaponProgressData progress = null, Vector2? ally = null)
        {
            var spider = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.spider-mine");
            var harness = CreateHarness(spider, playerWeaponProgress: progress, secondPlayerPosition: ally);
            var opponent = harness.State.GetUnit("opponent.test.01");
            // A droid standing on the ground of the test arena (surface at y = -1, half body height 0.5).
            var standing = new Vector2(enemy.x, -0.46f);
            opponent.MoveTo(standing);
            harness.Motors[opponent.UnitId].Teleport(standing);
            return harness;
        }

        [Test]
        public void SpiderMine_CrawlsAheadAttachesToTheEnemyAndBlastsAfterTheShortFuseWithoutHurtingAllies()
        {
            var harness = CreateSpiderHarness(new Vector2(-1.2f, 0f), ally: new Vector2(-2.3f, 0f));
            var enemy = harness.State.GetUnit("opponent.test.01");
            var ally = harness.State.GetUnit("player.test.02");
            var triggeredAt = -1f;
            var blastAt = -1f;
            var elapsed = 0f;
            harness.Simulation.MineTriggered += _ => triggeredAt = elapsed;
            harness.Simulation.ProjectileExploded += (_, _) => blastAt = elapsed;
            var deployed = 0;
            harness.Simulation.MineDeployed += _ => deployed++;
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired), "no aim needed");
            Assert.That(deployed, Is.EqualTo(1));
            Assert.That(harness.State.Turn.ActionSpent, Is.True, "releasing the spider is the attack of the turn");
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player), "the turn waits for the blast");
            for (var i = 0; i < 480; i++)
            {
                harness.Simulation.Tick(1f / 120f);
                elapsed += 1f / 120f;
            }

            Assert.That(triggeredAt, Is.EqualTo(0.35f).Within(0.15f), "it crawls at twice the old speed and reaches the enemy");
            Assert.That(blastAt - triggeredAt, Is.EqualTo(0f).Within(0.05f), "it blasts at once on contact");
            Assert.That(enemy.Health, Is.EqualTo(enemy.MaxHealth - 45), "the blast hurts the attached enemy");
            Assert.That(ally.Health, Is.EqualTo(ally.MaxHealth), "allies are immune to the blast");
            Assert.That(harness.Simulation.IsUnitChilled(enemy.UnitId), Is.False, "no element before the feature");
            Assert.That(harness.Simulation.IsUnitLavaBurning(enemy.UnitId), Is.False);
            Assert.That(harness.Simulation.IsUnitPoisoned(enemy.UnitId), Is.False);
        }

        [Test]
        public void SpiderMine_WithNoOneAheadCrawlsForFiveSecondsAndBlastsAnyway()
        {
            var harness = CreateSpiderHarness(new Vector2(-9.5f, 0f));                      // nobody ahead
            var enemy = harness.State.GetUnit("opponent.test.01");
            var blastAt = -1f;
            var blastX = 0f;
            var elapsed = 0f;
            var hops = new List<float>();
            float? floor = null;
            bool airborne = false;
            harness.Simulation.GroundObjectRepositioned += e =>
            {
                floor ??= e.Point.y;
                var raised = e.Point.y - floor.Value > .2f;
                if (raised && !airborne) hops.Add(elapsed);
                airborne = raised;
            };
            harness.Simulation.ProjectileExploded += (_, impact) => { blastAt = elapsed; blastX = impact.Point.x; };
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            for (var i = 0; i < 840; i++)
            {
                harness.Simulation.Tick(1f / 120f);
                elapsed += 1f / 120f;
            }

            Assert.That(blastAt, Is.GreaterThan(0f).And.LessThanOrEqualTo(5.3f),
                "it blasts at the end of the search or where it can go no further");
            Assert.That(hops.Count, Is.EqualTo(2), "two distinct airborne arcs on a flat route");
            Assert.That(hops[0], Is.InRange(1.5f, 2f));
            Assert.That(hops[1] - hops[0], Is.InRange(1.5f, 2f));
            Assert.That((blastX - (-3f + 0.46f)) / blastAt, Is.EqualTo(2.8f).Within(0.35f), "crawls at about 2.8 u/s");
            Assert.That(enemy.Health, Is.EqualTo(enemy.MaxHealth));
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player), "the retreat window follows the blast");
            TickMany(harness.Simulation, 480, 1f / 120f);
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent), "the blast concluded the turn");
        }

        [TestCase("spider-freeze", 1)]
        [TestCase("spider-burn", 2)]
        [TestCase("spider-poison", 3)]
        public void SpiderMine_TheChosenElementRunsTheSharedTwoTurnCycleOfTheMatchingGrenade(string optionId, int element)
        {
            var harness = CreateSpiderHarness(new Vector2(-1.2f, 0f), CreateSpiderProgress(optionId));
            var enemy = harness.State.GetUnit("opponent.test.01");
            var start = enemy.Health;
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 480, 1f / 120f);
            var direct = start - enemy.Health;
            Assert.That(direct, Is.InRange(45, 55), "only the direct blast so far (base 45 plus the Core steps), no instant tick");
            Assert.That(harness.Simulation.IsUnitChilled(enemy.UnitId), Is.EqualTo(element == 1));
            Assert.That(harness.Simulation.IsUnitLavaBurning(enemy.UnitId), Is.EqualTo(element == 2));
            Assert.That(harness.Simulation.IsUnitPoisoned(enemy.UnitId), Is.EqualTo(element == 3));

            var afterBlast = enemy.Health;
            var victimTurnEnds = 0;
            for (var i = 0; i < 8 && victimTurnEnds < 3; i++)
            {
                var victimTurn = harness.State.Turn.ActiveTeam == BattleTeamId.Opponent;
                harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
                if (victimTurn) victimTurnEnds++;
            }

            Assert.That(afterBlast - enemy.Health, Is.GreaterThan(0), "the status ticked");
            Assert.That(afterBlast - enemy.Health, Is.LessThanOrEqualTo(direct), "never more than the direct blast");
            if (element != 3)
                Assert.That(afterBlast - enemy.Health, Is.EqualTo(2 * Mathf.Max(1, Mathf.RoundToInt(direct * 0.2f))),
                    "two ticks of 20% of the direct blast");
            Assert.That(harness.Simulation.IsUnitChilled(enemy.UnitId), Is.False, "the status is gone after two victim turns");
            Assert.That(harness.Simulation.IsUnitLavaBurning(enemy.UnitId), Is.False);
            Assert.That(harness.Simulation.IsUnitPoisoned(enemy.UnitId), Is.False);
        }

        [Test]
        public void SpiderMine_RegistryOffersThreeElementsAtRankFiveAndPaysThemThroughTheService()
        {
            const string id = "weapon.spider-mine";
            Assert.That(WeaponProgressionCatalog.TryGet(id, out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 4, 0, 2, 4 }));
            Assert.That(definition.GetEvolutionOptions(5).Select(o => o.Id),
                Is.EquivalentTo(new[] { "spider-freeze", "spider-burn", "spider-poison" }));
            Assert.That(definition.Special5PurchaseCount, Is.EqualTo(1), "the element is a single purchase");
            Assert.That(definition.GetEvolutionOptions(10), Is.Empty);
            foreach (var art in new[] { "spider_mine", "spider_mine_5A", "spider_mine_frame_00", "spider_mine_frame_03",
                "spider_mine_5A_frame_00", "spider_mine_5A_frame_03" })
                Assert.That(Resources.Load<Texture2D>("UI/Weapons/" + art), Is.Not.Null, art);

            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id);
            foreach (var (option, element) in new[] { ("spider-freeze", SpiderElement.Cold),
                ("spider-burn", SpiderElement.Fire), ("spider-poison", SpiderElement.Poison) })
            {
                var save = SaveData.CreateNew();
                save.inventory.unlockedWeaponIds.Add(id);
                var economy = new Game.Economy.EconomyService(save);
                economy.Grant(new Game.Data.Progression.ProgressionReward(300000, 100000, 10000, "test"), "test",
                    string.Empty, System.Guid.NewGuid().ToString());
                save.inventory.GetOrCreateWeaponProgress(id).blueprints = 10000;
                var service = new Game.Progression.WeaponUpgradeService(save, economy);
                Assert.That(service.TryPurchaseEvolution(id, 5, option).Applied, Is.False, "needs rank five");
                for (var i = 0; i < 4; i++) Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.True);
                Assert.That(service.TryPurchaseEvolution(id, 5, option).Applied, Is.True);
                var restored = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save));
                restored.EnsureDefaults();
                var profile = WeaponEvolutionRuntimeResolver.Resolve(weapon, restored.inventory.GetOrCreateWeaponProgress(id));
                Assert.That(profile.SpiderElement, Is.EqualTo(element), option);
                Assert.That(WeaponEvolutionIconResolver.ResolveCurrentIconResource(weapon.IconId, definition,
                    restored.inventory.GetOrCreateWeaponProgress(id)), Is.EqualTo("UI/Weapons/spider_mine_5A"), option);
            }
            Assert.That(WeaponEvolutionRuntimeResolver.Resolve(weapon, CreateSpiderProgress("spider-freeze", 4)).SpiderElement,
                Is.EqualTo(SpiderElement.Cold), "the old extra steps keep the element");
        }

        private static Harness CreateVirusHarness(int carrierDamage = 0, int ownerDamage = 0)
        {
            var virus = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.virus");
            var harness = CreateHarness(virus);
            var opponent = harness.State.GetUnit("opponent.test.01");
            var nearby = new Vector2(-1.4f, 0f);
            opponent.MoveTo(nearby);
            harness.Motors[opponent.UnitId].Teleport(nearby);
            if (carrierDamage > 0) opponent.ApplyDamage(carrierDamage, "test");
            if (ownerDamage > 0) harness.State.GetUnit("player.test.01").ApplyDamage(ownerDamage, "test");
            SettleUnits(harness);
            return harness;
        }

        private static void InfectWithVirus(Harness harness)
        {
            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 360, 1f / 120f);        // 3 s: attached, 1.5 s later the status is on
        }

        /// <summary>Ends turns until the carrier's team has finished the given number of turns.</summary>
        private static void EndCarrierTurns(Harness harness, int carrierTurns)
        {
            var done = 0;
            for (var i = 0; i < 20 && done < carrierTurns; i++)
            {
                var carrierTurn = harness.State.Turn.ActiveTeam == BattleTeamId.Opponent;
                harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
                if (carrierTurn) done++;
            }
        }

        [Test]
        public void Virus_AttachesLikeTheJammerAndTheStatusAppearsAfterOnePointFiveSecondsWithoutDamage()
        {
            var harness = CreateVirusHarness();
            var carrier = harness.State.GetUnit("opponent.test.01");
            var craters = 0;
            harness.Simulation.TerrainCraterApplied += (_, _, _) => craters++;
            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 90, 1f / 120f);
            Assert.That(harness.Simulation.IsUnitInfected(carrier.UnitId), Is.False, "the body is still attached");
            TickMany(harness.Simulation, 150, 1f / 120f);
            Assert.That(harness.Simulation.IsUnitInfected(carrier.UnitId), Is.True);
            Assert.That(harness.Simulation.ProjectilesInFlight, Is.Zero, "the body vanishes");
            Assert.That(carrier.Health, Is.EqualTo(carrier.MaxHealth), "no damage on attaching");
            Assert.That(craters, Is.Zero, "no blast and no crater");

            var far = CreateHarness(PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.virus"));
            Assert.That(far.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.Blocked), "without an enemy nearby nothing is spent");
        }

        [Test]
        public void Virus_AnInfectedTargetRefusesASecondVirusWithoutSpendingIt()
        {
            var harness = CreateVirusHarness();
            var carrier = harness.State.GetUnit("opponent.test.01");
            InfectWithVirus(harness);
            Assert.That(harness.Simulation.IsUnitInfected(carrier.UnitId), Is.True);
            harness.State.SetTurn(new TurnState(BattleTeamId.Player, "player.test.01", 3, false));
            var inventory = harness.Simulation.ActiveInventory;
            var virus = inventory.Selected;
            inventory.SetRemainingAmmo(virus, 1);

            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.Blocked), "one virus per carrier");
            Assert.That(inventory.GetRemainingAmmo(virus), Is.EqualTo(1), "the device is not spent");
            Assert.That(harness.State.Turn.ActionSpent, Is.False);
        }

        [Test]
        public void Virus_AddsNoTicksInTheFirstTwoCarrierTurnsAndHurtsAtTheEndOfTheThird()
        {
            var harness = CreateVirusHarness();
            var carrier = harness.State.GetUnit("opponent.test.01");
            InfectWithVirus(harness);
            var start = carrier.Health;
            EndCarrierTurns(harness, 1);
            Assert.That(carrier.Health, Is.EqualTo(start), "no periodic tick");
            Assert.That(harness.Simulation.IsUnitInfected(carrier.UnitId), Is.True);
            EndCarrierTurns(harness, 1);
            Assert.That(carrier.Health, Is.EqualTo(start), "still no tick after the second turn");
            Assert.That(harness.Simulation.IsUnitInfected(carrier.UnitId), Is.True);
            EndCarrierTurns(harness, 1);
            Assert.That(start - carrier.Health, Is.EqualTo(42), "the base grenade damage at the end of the third turn");
            Assert.That(harness.Simulation.IsUnitInfected(carrier.UnitId), Is.False, "the status ends");
        }

        [Test]
        public void Virus_ACarrierWhoDiesEarlyPaysTheDeficitSavedWhenItWasInfectedNotTheLaterDamage()
        {
            var harness = CreateVirusHarness(carrierDamage: 40, ownerDamage: 70);       // carrier 60/100, owner 30/100
            var carrier = harness.State.GetUnit("opponent.test.01");
            var owner = harness.State.GetUnit("player.test.01");
            InfectWithVirus(harness);
            carrier.ApplyDamage(30, "later");                                            // later damage is not part of the reserve
            EndCarrierTurns(harness, 1);
            carrier.ApplyDamage(carrier.Health, "kill");
            TickMany(harness.Simulation, 4, 1f / 120f);
            Assert.That(carrier.IsDefeated, Is.True);
            Assert.That(owner.Health, Is.EqualTo(30 + 40), "exactly the 40 missing at the time of infection");
            Assert.That(harness.Simulation.IsUnitInfected(carrier.UnitId), Is.False);
        }

        [Test]
        public void Virus_TheHealingIsCappedByTheOwnersMaximumAndAFullyHealthyCarrierGivesNothing()
        {
            var capped = CreateVirusHarness(carrierDamage: 60, ownerDamage: 20);        // reserve 60, owner misses 20
            var cappedOwner = capped.State.GetUnit("player.test.01");
            InfectWithVirus(capped);
            capped.State.GetUnit("opponent.test.01").ApplyDamage(100, "kill");
            TickMany(capped.Simulation, 4, 1f / 120f);
            Assert.That(cappedOwner.Health, Is.EqualTo(cappedOwner.MaxHealth));

            var healthy = CreateVirusHarness(ownerDamage: 50);
            var healthyOwner = healthy.State.GetUnit("player.test.01");
            InfectWithVirus(healthy);
            healthy.State.GetUnit("opponent.test.01").ApplyDamage(100, "kill");
            TickMany(healthy.Simulation, 4, 1f / 120f);
            Assert.That(healthyOwner.Health, Is.EqualTo(50), "a carrier at full health gives a reserve of zero");
        }

        [Test]
        public void Virus_DeathFromTheFinalDamageAlsoPaysAndADeadOwnerOrAJammedOwnerReceivesNothing()
        {
            var fatal = CreateVirusHarness(carrierDamage: 70, ownerDamage: 60);         // carrier 30/100, reserve 70
            var carrier = fatal.State.GetUnit("opponent.test.01");
            var owner = fatal.State.GetUnit("player.test.01");
            InfectWithVirus(fatal);
            EndCarrierTurns(fatal, 3);                                                   // the final 42 kills the 30 HP carrier
            TickMany(fatal.Simulation, 4, 1f / 120f);
            Assert.That(carrier.IsDefeated, Is.True);
            Assert.That(owner.Health, Is.EqualTo(40 + 60), "the saved 70 is capped by the owner's 60 missing");

            var deadOwner = CreateVirusHarness(carrierDamage: 50);
            InfectWithVirus(deadOwner);
            var dead = deadOwner.State.GetUnit("player.test.01");
            dead.ApplyDamage(dead.Health, "kill");
            deadOwner.State.GetUnit("opponent.test.01").ApplyDamage(100, "kill");
            TickMany(deadOwner.Simulation, 4, 1f / 120f);
            Assert.That(dead.IsDefeated, Is.True, "the dead owner is not revived");

            var jammed = CreateVirusHarness(carrierDamage: 50, ownerDamage: 50);
            var jammedOwner = jammed.State.GetUnit("player.test.01");
            InfectWithVirus(jammed);
            var turns = (System.Collections.Generic.Dictionary<string, int>)typeof(BattleSimulation)
                .GetField("_repairJammerTurns", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(jammed.Simulation);
            turns[jammedOwner.UnitId] = 2;
            jammed.State.GetUnit("opponent.test.01").ApplyDamage(100, "kill");
            TickMany(jammed.Simulation, 4, 1f / 120f);
            Assert.That(jammedOwner.Health, Is.EqualTo(50), "a repair jammer blocks the virus healing too");
        }

        [Test]
        public void Virus_RegistryOnePerBattleGrenadeDamageCoreStepsAndArtMatchTheCard()
        {
            const string id = "weapon.virus";
            Assert.That(WeaponProgressionCatalog.TryGet(id, out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 4, 0, 0, 0 }));
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id);
            var grenade = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.granata");
            Assert.That(weapon.AmmoCount, Is.EqualTo(1));
            Assert.That(weapon.Damage, Is.EqualTo(grenade.Damage), "the final damage is that of the base grenade");
            Assert.That(BattleSimulation.RequiresAim(weapon), Is.False);
            Assert.That(BattleSimulation.IsBattleMechanicAvailable(weapon), Is.True);
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/virus"), Is.Not.Null);

            var save = SaveData.CreateNew();
            save.inventory.unlockedWeaponIds.Add(id);
            var economy = new Game.Economy.EconomyService(save);
            economy.Grant(new Game.Data.Progression.ProgressionReward(300000, 100000, 10000, "test"), "test",
                string.Empty, System.Guid.NewGuid().ToString());
            save.inventory.GetOrCreateWeaponProgress(id).blueprints = 10000;
            var service = new Game.Progression.WeaponUpgradeService(save, economy);
            foreach (var path in new[] { WeaponUpgradePath.Aim, WeaponUpgradePath.Loadout, WeaponUpgradePath.Radius })
                Assert.That(service.TryUpgrade(id, path).Applied, Is.False, path.ToString());
            for (var i = 0; i < 4; i++) Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.True);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.False);
            var restored = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save));
            restored.EnsureDefaults();
            Assert.That(WeaponUpgradeChoiceResolver.Count(restored.inventory.GetOrCreateWeaponProgress(id), WeaponUpgradePath.Core),
                Is.EqualTo(4));
        }

        private static SaveWeaponProgressData CreateBomberProgress(int radiusSteps)
        {
            var progress = new SaveWeaponProgressData { weaponId = "weapon.bomber", rank = 1 + radiusSteps };
            progress.EnsureDefaults();
            for (var i = 0; i < radiusSteps; i++)
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = 2 + i, path = (int)WeaponUpgradePath.Radius });
            return progress;
        }

        private static Harness CreateBomberHarness(SaveWeaponProgressData progress = null, Vector2? enemy = null,
            Vector2? ally = null, WeaponDefinition opponentWeapon = null)
        {
            var bomber = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.bomber");
            var harness = CreateHarness(bomber, opponentWeapon: opponentWeapon, playerWeaponProgress: progress,
                secondPlayerPosition: ally);
            if (enemy.HasValue)
            {
                var opponent = harness.State.GetUnit("opponent.test.01");
                opponent.MoveTo(enemy.Value);
                harness.Motors[opponent.UnitId].Teleport(enemy.Value);
            }

            return harness;
        }

        [Test]
        public void Bomber_LaunchesTheCopterWithoutAimSpendsTheChargeAndTheActionAndSteersInFourDirections()
        {
            var harness = CreateBomberHarness();
            var owner = harness.State.GetUnit("player.test.01");
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            Assert.That(harness.Simulation.HasPlayerCopter, Is.True);
            Assert.That(harness.State.Turn.ActionSpent, Is.True, "the flight is the attack");
            Assert.That(harness.Simulation.BomberBombsRemaining, Is.EqualTo(4));
            var copter = harness.Simulation.Projectiles[0];
            Assert.That(copter.Position.y, Is.GreaterThan(owner.Position.y + 0.8f), "it lifts off above the droid");
            Assert.That(harness.Simulation.HasActiveControlledProjectile, Is.True);

            var start = copter.Position;
            foreach (var (input, axis, sign) in new[] { (new Vector2(1, 0), 'x', 1f), (new Vector2(-1, 0), 'x', -1f),
                (new Vector2(0, 1), 'y', 1f), (new Vector2(0, -1), 'y', -1f) })
            {
                var before = copter.Position;
                harness.Simulation.SetControlledProjectileInput(input);
                TickMany(harness.Simulation, 60, 1f / 120f);                  // half a second
                var moved = copter.Position - before;
                Assert.That((axis == 'x' ? moved.x : moved.y) * sign, Is.EqualTo(3f).Within(0.15f), $"{input} at 6 u/s");
            }
            Assert.That(Vector2.Distance(copter.Position, start), Is.LessThan(0.2f));
        }

        [Test]
        public void Bomber_GroundCeilingWallsAndTheMapBorderStopTheCopterWithoutExploding()
        {
            var harness = CreateBomberHarness(CreateBomberProgress(4));                      // 14 s of fuel for this long scenario
            harness.Terrain.StampSolidRect(new Vector2(-3f, 3.3f), new Vector2(6f, 1f));   // a ceiling, underside at 2.8
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            var copter = harness.Simulation.Projectiles[0];
            harness.Simulation.SetControlledProjectileInput(Vector2.up);
            TickMany(harness.Simulation, 360, 1f / 120f);
            Assert.That(copter.Position.y, Is.LessThan(2.8f), "stopped under the ceiling");
            harness.Simulation.SetControlledProjectileInput(Vector2.down);
            TickMany(harness.Simulation, 480, 1f / 120f);
            Assert.That(copter.Position.y, Is.GreaterThan(-1f), "stopped by the ground");
            harness.Simulation.SetControlledProjectileInput(Vector2.left);
            TickMany(harness.Simulation, 480, 1f / 120f);
            Assert.That(copter.Position.x, Is.GreaterThan(-10f), "stopped by the map border");
            Assert.That(harness.Simulation.HasPlayerCopter, Is.True, "it never explodes by itself");
        }

        [Test]
        public void Bomber_TheFlightWindowIsTenSecondsPlusOnePerRadiusPurchaseAndTheTurnPassesAfterIt()
        {
            foreach (var (radius, seconds) in new[] { (0, 10f), (4, 14f) })
            {
                var harness = CreateBomberHarness(CreateBomberProgress(radius));
                Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
                TickMany(harness.Simulation, Mathf.RoundToInt((seconds - 0.3f) * 120f), 1f / 120f);
                Assert.That(harness.Simulation.HasPlayerCopter, Is.True, $"still flying before {seconds}");
                TickMany(harness.Simulation, 60, 1f / 120f);
                Assert.That(harness.Simulation.HasPlayerCopter, Is.False, $"landed after {seconds}");
                Assert.That(harness.Simulation.ProjectilesInFlight, Is.Zero);
                TickMany(harness.Simulation, 3600, 1f / 120f);
                Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent), "the turn passes");
            }
        }

        [Test]
        public void Bomber_EachPressDropsOneBombStraightDownFourInARowAndTheFifthIsRefused()
        {
            var harness = CreateBomberHarness();
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            var copterPosition = harness.Simulation.Projectiles[0].Position;
            for (var i = 0; i < 4; i++)
                Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired), $"bomb {i + 1}");
            Assert.That(harness.Simulation.ProjectilesInFlight, Is.EqualTo(5), "the copter and four bombs, with no delay between presses");
            Assert.That(harness.Simulation.BomberBombsRemaining, Is.Zero);
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Blocked), "no attack after the fourth");
            Assert.That(harness.Simulation.HasPlayerCopter, Is.True, "the copter stays in the air");
            TickMany(harness.Simulation, 30, 1f / 120f);
            foreach (var bomb in harness.Simulation.Projectiles.Where(p => p.Definition.ProjectileId.EndsWith(".bomb")))
            {
                Assert.That(bomb.Position.x, Is.EqualTo(copterPosition.x).Within(0.01f), "straight down");
                Assert.That(bomb.Velocity.y, Is.LessThan(0f));
            }
        }

        [Test]
        public void Bomber_ABombBlastsOnTheGroundWithMineDamageAndOnAHostileDroidButFallsPastAnAlly()
        {
            // Ground: the opponent is right under the copter's start point.
            var harness = CreateBomberHarness(enemy: new Vector2(-3f, -0.46f));
            var enemy = harness.State.GetUnit("opponent.test.01");
            var mine = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.mine");
            var craters = 0;
            harness.Simulation.TerrainCraterApplied += (_, _, _) => craters++;
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 240, 1f / 120f);
            Assert.That(enemy.MaxHealth - enemy.Health, Is.InRange(35, mine.Damage), "an ordinary mine blast: its damage with the usual falloff");
            Assert.That(craters, Is.GreaterThan(0), "it digs like a mine");

            // An ally under the copter: the bomb falls on past it and blasts on the ground (the ally is inside the radius).
            var allyHarness = CreateBomberHarness(ally: new Vector2(-3f, -0.46f));
            var ally = allyHarness.State.GetUnit("player.test.02");
            var impactY = float.NaN;
            allyHarness.Simulation.ProjectileExploded += (_, impact) => { if (impact.Damage > 0) impactY = impact.Point.y; };
            Assert.That(allyHarness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            Assert.That(allyHarness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(allyHarness.Simulation, 240, 1f / 120f);
            Assert.That(impactY, Is.LessThan(-0.9f), "the bomb passed the ally and blasted on the ground");
        }

        [Test]
        public void Bomber_AHostileMagnetDestroysTheCopterAndCatchesABombThatBlastsAtTheMagnet()
        {
            var grounder = CreateWeapon("weapon.grounder", WeaponRole.DefensiveTool, damage: 0, impactRadius: 1.4f, ammo: 1);
            var harness = CreateBomberHarness(enemy: new Vector2(-1.2f, -0.46f), opponentWeapon: grounder);
            var magnetHealth = new List<int>();
            harness.Simulation.PlacedDeviceHealthChanged += (_, left, _) => magnetHealth.Add(left);
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();                                // the opponent acts
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.UtilityUsed));  // magnet near x = -1.66
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();                                // and ends its turn
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            var copter = harness.Simulation.Projectiles[0];
            harness.Simulation.SetControlledProjectileInput(Vector2.right);
            TickMany(harness.Simulation, 40, 1f / 120f);                                        // above the magnet
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired), "a bomb");
            TickMany(harness.Simulation, 120, 1f / 120f);
            Assert.That(magnetHealth.Count, Is.GreaterThan(1), "the bomb was caught and blasted at the magnet");
            Assert.That(magnetHealth[magnetHealth.Count - 1], Is.LessThan(magnetHealth[0]), "which wears the magnet down");

            var second = CreateBomberHarness(enemy: new Vector2(-1.2f, -0.46f), opponentWeapon: grounder);
            second.Simulation.AdvanceTurnDueToNoUsableWeapon();
            second.Simulation.TryFire(NoAim);
            second.Simulation.AdvanceTurnDueToNoUsableWeapon();
            Assert.That(second.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            second.Simulation.SetControlledProjectileInput(Vector2.right);
            TickMany(second.Simulation, 40, 1f / 120f);
            second.Simulation.SetControlledProjectileInput(Vector2.down);
            TickMany(second.Simulation, 240, 1f / 120f);
            Assert.That(second.Simulation.HasPlayerCopter, Is.False, "the copter was destroyed at the magnet");
        }

        [Test]
        public void Bomber_RegistryOnePerFlightMineBlastRadiusSecondsAndArtMatchTheCard()
        {
            const string id = "weapon.bomber";
            Assert.That(WeaponProgressionCatalog.TryGet(id, out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 4, 0, 0, 4 }));
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id);
            var mine = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.mine");
            Assert.That(weapon.AmmoCount, Is.EqualTo(1));
            Assert.That(weapon.Damage, Is.EqualTo(mine.Damage));
            Assert.That(weapon.ImpactRadius, Is.EqualTo(mine.ImpactRadius));
            Assert.That(BattleSimulation.RequiresAim(weapon), Is.False);
            Assert.That(BattleSimulation.IsBattleMechanicAvailable(weapon), Is.True);
            Assert.That(WeaponUpgradeChoiceResolver.ResolveBomberSeconds(0), Is.EqualTo(10f));
            Assert.That(WeaponUpgradeChoiceResolver.ResolveBomberSeconds(4), Is.EqualTo(14f));
            var progress = CreateBomberProgress(4);
            Assert.That(WeaponUpgradeChoiceResolver.ResolveImpactRadiusPercent(weapon, progress), Is.Zero, "Radius is flight time, not blast size");
            Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(weapon, definition, progress, WeaponUpgradePath.Radius), Is.EqualTo(14f));
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/bomber"), Is.Not.Null);
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/blaster_shot"), Is.Not.Null);

            var save = SaveData.CreateNew();
            save.inventory.unlockedWeaponIds.Add(id);
            var economy = new Game.Economy.EconomyService(save);
            economy.Grant(new Game.Data.Progression.ProgressionReward(300000, 100000, 10000, "test"), "test",
                string.Empty, System.Guid.NewGuid().ToString());
            save.inventory.GetOrCreateWeaponProgress(id).blueprints = 10000;
            var service = new Game.Progression.WeaponUpgradeService(save, economy);
            foreach (var path in new[] { WeaponUpgradePath.Aim, WeaponUpgradePath.Loadout })
                Assert.That(service.TryUpgrade(id, path).Applied, Is.False, path.ToString());
            for (var i = 0; i < 4; i++)
            {
                Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.True);
                Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Radius).Applied, Is.True);
            }
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.False);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Radius).Applied, Is.False);
        }

        /// <summary>The player flies the carrier; the opponent has already put a mine down beside itself.</summary>
        private static Harness CreateCarrierHarness(out int mineId, out Vector2 minePoint, SaveWeaponProgressData progress = null,
            string cargoWeaponId = "weapon.mine")
        {
            var carrier = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.ufo-carrier");
            var cargo = cargoWeaponId == "weapon.mine"
                ? PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.mine")
                : CreateWeapon(cargoWeaponId, WeaponRole.ArcingExplosive, damage: 42, impactRadius: 1.2f, ammo: 4, gravityScale: 0f);
            var harness = CreateHarness(carrier, opponentWeapon: cargo, playerWeaponProgress: progress);
            var id = -1;
            var point = Vector2.zero;
            harness.Simulation.MineDeployed += evt => { id = evt.MineId; point = evt.Point; };
            harness.Simulation.LaserFenceNodeDeployed += evt => { id = evt.NodeId; point = evt.Point; };
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();                       // the opponent acts
            if (cargoWeaponId == "weapon.mine")
            {
                Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
                // The mine would go off on any droid near it, its owner included: walk the owner away.
                var owner = harness.State.GetUnit("opponent.test.01");
                var away = new Vector2(9.2f, owner.Position.y);
                owner.MoveTo(away);
                harness.Motors[owner.UnitId].Teleport(away);
            }
            else
            {
                Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(3f, 0f), Vector2.down, 4f, true)).Outcome,
                    Is.EqualTo(BattleFireOutcome.Fired));
                TickMany(harness.Simulation, 240, 1f / 60f);
            }
            if (harness.State.Turn.ActiveTeam == BattleTeamId.Opponent)
                harness.Simulation.AdvanceTurnDueToNoUsableWeapon();                   // back to the player
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));
            TickMany(harness.Simulation, 360, 1f / 120f);                              // the mine is armed
            mineId = id;
            minePoint = point;
            Assert.That(mineId, Is.GreaterThanOrEqualTo(0));
            return harness;
        }

        /// <summary>Steers the copter towards a point, one axis at a time, until it is within the distance.</summary>
        private static void FlyCopterTo(Harness harness, Vector2 target, float within)
        {
            for (var i = 0; i < 2400 && harness.Simulation.HasPlayerCopter; i++)
            {
                var copter = harness.Simulation.Projectiles.First(p => p.Definition.ProjectileId == "projectile.weapon.ufo-carrier"
                    || p.Definition.ProjectileId == "projectile.weapon.bomber");
                var delta = target - copter.Position;
                if (delta.magnitude <= within) break;
                harness.Simulation.SetControlledProjectileInput(Mathf.Abs(delta.x) > 0.15f
                    ? new Vector2(Mathf.Sign(delta.x), 0f) : new Vector2(0f, Mathf.Sign(delta.y)));
                harness.Simulation.Tick(1f / 120f);
            }

            harness.Simulation.SetControlledProjectileInput(Vector2.zero);
        }

        [Test]
        public void Carrier_GrabsAnEnemyMineWithThePressKeepsItArmedWhileItIsHeldAndLetsItFallOnTheSecondPress()
        {
            var harness = CreateCarrierHarness(out var mineId, out var minePoint);
            var player = harness.State.GetUnit("player.test.01");
            var triggered = 0;
            var exploded = false;
            var moved = default(Vector2?);
            harness.Simulation.MineTriggered += _ => triggered++;
            harness.Simulation.GroundObjectRepositioned += evt => { if (evt.ObjectId == mineId) moved = evt.Point; };
            harness.Simulation.ProjectileExploded += (_, impact) => { if (impact.Damage > 0) exploded = true; };
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            Assert.That(harness.Simulation.HasPlayerCopter, Is.True);

            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Blocked), "nothing in reach yet");
            FlyCopterTo(harness, minePoint + Vector2.up * 0.3f, 0.15f);
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired), "grabbed on contact");
            Assert.That(harness.Simulation.CopterHasCargo, Is.True);

            // It follows the copter; flying right past the player's droid does not trigger it while it is held.
            FlyCopterTo(harness, new Vector2(player.Position.x, player.Position.y + 1.2f), 0.2f);
            Assert.That(moved.HasValue && Vector2.Distance(moved.Value, new Vector2(player.Position.x, player.Position.y + 1.4f)) < 0.5f,
                Is.True, "the mine hangs just above the copter");
            TickMany(harness.Simulation, 150, 1f / 120f);
            Assert.That(triggered, Is.Zero, "held: it cannot go off");

            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired), "second press lets go");
            Assert.That(harness.Simulation.CopterHasCargo, Is.False);
            TickMany(harness.Simulation, 360, 1f / 120f);
            Assert.That(moved.Value.y, Is.LessThan(player.Position.y), "it fell to the surface");
            Assert.That(triggered, Is.GreaterThan(0), "its armed state and owner were kept: it goes off on our droid");
            Assert.That(exploded, Is.True);
        }

        [Test]
        public void Carrier_NeverGrabsADroidAndNeedsPhysicalContact()
        {
            var harness = CreateCarrierHarness(out _, out var minePoint);
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            var enemy = harness.State.GetUnit("opponent.test.01");
            FlyCopterTo(harness, enemy.Position + Vector2.up * 0.4f, 0.3f);
            // The enemy droid is right at the copter, but the mine is more than the contact distance away.
            Assert.That(Vector2.Distance(minePoint, harness.Simulation.Projectiles[0].Position), Is.GreaterThan(0.62f));
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Blocked), "a droid is not cargo");
            Assert.That(harness.Simulation.CopterHasCargo, Is.False);
        }

        [Test]
        public void Carrier_TheWindowEndsTheItemIsLeftAndTheCopterFallsAndBlastsLikeAMine()
        {
            var harness = CreateCarrierHarness(out var mineId, out var minePoint);
            var impacts = new List<ProjectileImpact>();
            harness.Simulation.ProjectileExploded += (_, impact) => { if (impact.Damage > 0) impacts.Add(impact); };
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            FlyCopterTo(harness, minePoint + Vector2.up * 0.3f, 0.15f);
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            FlyCopterTo(harness, new Vector2(0f, 1.5f), 0.3f);                       // a neutral spot between the droids
            harness.Simulation.SetControlledProjectileInput(Vector2.zero);
            var owner = harness.State.GetUnit("player.test.01");
            var ownerBefore = owner.Position;
            TickMany(harness.Simulation, 1500, 1f / 120f);                          // past the ten-second window
            Assert.That(harness.Simulation.HasPlayerCopter, Is.False);
            Assert.That(Vector2.Distance(owner.Position, ownerBefore), Is.LessThan(0.5f),
                "the copter's blast is an ordinary blast: its owner is never moved to it");
            Assert.That(harness.Simulation.CopterHasCargo, Is.False, "the item was let go");
            Assert.That(impacts.Any(i => i.ProjectileId.EndsWith(".fall")), Is.True, "the copter fell and blasted");
            Assert.That(impacts.First(i => i.ProjectileId.EndsWith(".fall")).Damage,
                Is.EqualTo(PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.mine").Damage));
            TickMany(harness.Simulation, 3600, 1f / 120f);
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent), "the turn passes");
        }

        [Test]
        public void Carrier_ALaserFenceNodeCanBeCarriedAndDroppedTooButASpiderOrDroidCannot()
        {
            var harness = CreateCarrierHarness(out var nodeId, out var nodePoint, cargoWeaponId: "weapon.laser-fence");
            var moved = new List<Vector2>();
            harness.Simulation.GroundObjectRepositioned += evt => { if (evt.ObjectId == nodeId) moved.Add(evt.Point); };
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            FlyCopterTo(harness, nodePoint + Vector2.up * 0.3f, 0.15f);
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired), "the beam body is cargo");
            FlyCopterTo(harness, new Vector2(0f, 1.8f), 0.3f);
            Assert.That(moved, Is.Not.Empty);
            Assert.That(Vector2.Distance(moved[moved.Count - 1], new Vector2(0f, 2.0f)), Is.LessThan(0.6f), "the node went with the copter");
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            moved.Clear();
            TickMany(harness.Simulation, 120, 1f / 120f);
            Assert.That(moved, Is.Not.Empty, "it fell to the surface after the release");
            Assert.That(moved[moved.Count - 1].y, Is.LessThan(0f));
        }

        [Test]
        public void Carrier_LiftsABattleMedkitOrSupplyBoxAndDropsItToTheSurface()
        {
            var carrier = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.ufo-carrier");
            var harness = CreateHarness(carrier);
            var pickupId = harness.Simulation.RegisterCarryablePickup(new Vector2(0f, -1f));
            var moved = new List<Vector2>();
            harness.Simulation.GroundObjectRepositioned += evt => { if (evt.ObjectId == pickupId) moved.Add(evt.Point); };
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            FlyCopterTo(harness, new Vector2(0f, -0.7f), 0.15f);
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired), "the pickup is cargo");
            Assert.That(harness.Simulation.IsCarryablePickupCarried(pickupId), Is.True);
            FlyCopterTo(harness, new Vector2(2f, 1.5f), 0.3f);
            Assert.That(Vector2.Distance(moved[moved.Count - 1], new Vector2(2f, 1.7f)), Is.LessThan(0.6f), "it travels with the copter");
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired), "let go");
            moved.Clear();
            TickMany(harness.Simulation, 60, 1f / 120f);
            Assert.That(moved, Is.Not.Empty);
            Assert.That(moved[moved.Count - 1].y, Is.LessThan(-0.5f), "it fell straight to the surface");
            Assert.That(moved[moved.Count - 1].x, Is.EqualTo(2f).Within(0.4f));

            // Collected by a droid while it is held: the copter simply has no cargo any more.
            FlyCopterTo(harness, moved[moved.Count - 1] + Vector2.up * 0.3f, 0.15f);
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            harness.Simulation.RemoveCarryablePickup(pickupId);
            Assert.That(harness.Simulation.CopterHasCargo, Is.False);
        }

        [Test]
        public void Copter_AHostileGuardianDroneShootsTheCopterDown()
        {
            var guardian = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.guardian-drone");
            var harness = CreateBomberHarness(opponentWeapon: guardian);
            var guardianPoint = Vector2.zero;
            harness.Simulation.MineDeployed += evt => guardianPoint = evt.Point;
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();                       // the opponent places its drone
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 240, 1f / 120f);
            if (harness.State.Turn.ActiveTeam == BattleTeamId.Opponent)
                harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            Assert.That(harness.Simulation.HasPlayerCopter, Is.True);
            FlyCopterTo(harness, guardianPoint + new Vector2(-0.6f, 0.9f), 0.2f);
            TickMany(harness.Simulation, 240, 1f / 120f);
            Assert.That(harness.Simulation.HasPlayerCopter, Is.False, "the drone rose, fired and brought the copter down");
        }

        [Test]
        public void Copter_AHostileLaserBeamIsSpentOnItAndBringsItDown()
        {
            var fence = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.laser-fence");
            var harness = CreateBomberHarness(opponentWeapon: fence);
            var nodes = new List<LaserFenceNodeDeployedEvent>();
            harness.Simulation.LaserFenceNodeDeployed += nodes.Add;
            var spent = 0;
            harness.Simulation.LaserFenceLinkSpent += (_, _) => spent++;
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            foreach (var direction in new[] { Vector2.down, new Vector2(1f, -0.2f) })
            {
                if (harness.State.Turn.ActiveTeam != BattleTeamId.Opponent)
                    harness.Simulation.AdvanceTurnDueToNoUsableWeapon();               // an opponent hull per turn
                Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(3f, 0f), direction, 4f, true)).Outcome,
                    Is.EqualTo(BattleFireOutcome.Fired));
                TickMany(harness.Simulation, 480, 1f / 60f);
            }

            Assert.That(nodes, Has.Count.EqualTo(2));
            if (harness.State.Turn.ActiveTeam == BattleTeamId.Opponent)
                harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            var midpoint = (nodes[0].Point + nodes[1].Point) * 0.5f;
            FlyCopterTo(harness, midpoint + Vector2.up * 0.25f, 0.1f);
            TickMany(harness.Simulation, 10, 1f / 120f);
            Assert.That(spent, Is.EqualTo(1), "the beam is spent on the copter");
            Assert.That(harness.Simulation.HasPlayerCopter, Is.False);
        }

        [Test]
        public void Copter_FlightSecondsCountDownForTheHud()
        {
            var harness = CreateBomberHarness();
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            Assert.That(harness.Simulation.HasPlayerBomberCopter, Is.True);
            Assert.That(harness.Simulation.CopterSecondsRemaining, Is.EqualTo(10f).Within(0.1f));
            TickMany(harness.Simulation, 360, 1f / 120f);
            Assert.That(harness.Simulation.CopterSecondsRemaining, Is.EqualTo(7f).Within(0.1f));
        }

        [Test]
        public void Carrier_RegistryOnePerBattleMineBlastRadiusSecondsAndArtMatchTheCard()
        {
            const string id = "weapon.ufo-carrier";
            Assert.That(WeaponProgressionCatalog.TryGet(id, out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 0, 0, 0, 4 }));
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id);
            var mine = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.mine");
            Assert.That(weapon.AmmoCount, Is.EqualTo(1));
            Assert.That(weapon.Damage, Is.EqualTo(mine.Damage));
            Assert.That(weapon.ImpactRadius, Is.EqualTo(mine.ImpactRadius));
            Assert.That(BattleSimulation.RequiresAim(weapon), Is.False);
            Assert.That(BattleSimulation.IsBattleMechanicAvailable(weapon), Is.True);
            var progress = new SaveWeaponProgressData { weaponId = id, rank = 5 };
            progress.EnsureDefaults();
            for (var rank = 2; rank <= 5; rank++)
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = rank, path = (int)WeaponUpgradePath.Radius });
            Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(weapon, definition, progress, WeaponUpgradePath.Radius), Is.EqualTo(14f));
            Assert.That(WeaponUpgradeChoiceResolver.ResolveImpactRadiusPercent(weapon, progress), Is.Zero);
            foreach (var art in new[] { "ufo_carrier", "fpv_0", "fpv_1", "fpv_2", "fpv_3", "fpv_4" })
                Assert.That(Resources.Load<Texture2D>("UI/Weapons/" + art), Is.Not.Null, art);

            var save = SaveData.CreateNew();
            save.inventory.unlockedWeaponIds.Add(id);
            var economy = new Game.Economy.EconomyService(save);
            economy.Grant(new Game.Data.Progression.ProgressionReward(300000, 100000, 10000, "test"), "test",
                string.Empty, System.Guid.NewGuid().ToString());
            save.inventory.GetOrCreateWeaponProgress(id).blueprints = 10000;
            var service = new Game.Progression.WeaponUpgradeService(save, economy);
            foreach (var path in new[] { WeaponUpgradePath.Core, WeaponUpgradePath.Aim, WeaponUpgradePath.Loadout })
                Assert.That(service.TryUpgrade(id, path).Applied, Is.False, path.ToString());
            for (var i = 0; i < 4; i++) Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Radius).Applied, Is.True);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Radius).Applied, Is.False);
        }

        private static Harness CreateSelfDestructHarness(Vector2? enemy = null, Vector2? ally = null, int ownerHealth = 500)
        {
            var protocol = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.self-destruct");
            var harness = CreateHarness(protocol, secondOpponentPosition: null, secondPlayerPosition: ally, playerMaxHealth: ownerHealth);
            if (enemy.HasValue)
            {
                var opponent = harness.State.GetUnit("opponent.test.01");
                opponent.MoveTo(enemy.Value);
                harness.Motors[opponent.UnitId].Teleport(enemy.Value);
            }

            return harness;
        }

        [Test]
        public void SelfDestruct_MarksTheDroidWithoutSpendingTheActionOrEndingTheTurn()
        {
            var harness = CreateSelfDestructHarness();
            var owner = harness.State.GetUnit("player.test.01");
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.UtilityUsed), "no aim, no projectile");
            Assert.That(harness.Simulation.IsUnitSelfDestructing(owner.UnitId), Is.True);
            Assert.That(harness.State.Turn.ActionSpent, Is.False, "the right to another weapon is kept");
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player), "the turn goes on");
            Assert.That(harness.Simulation.ProjectilesInFlight, Is.Zero);
            Assert.That(harness.Simulation.CanAcceptMovementInput(), Is.True, "it can still move");
            Assert.That(owner.IsDefeated, Is.False, "nothing happens before the turn ends");
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.OutOfAmmo).Or.EqualTo(BattleFireOutcome.Blocked));
        }

        [Test]
        public void SelfDestruct_WhenTheTurnEndsTheOwnerDiesAndTheBlastHurtsEveryoneInOneAndAHalfBlastRadii()
        {
            var harness = CreateSelfDestructHarness(enemy: new Vector2(-2f, -0.46f), ally: new Vector2(-4.2f, -0.46f));
            var owner = harness.State.GetUnit("player.test.01");
            var near = harness.State.GetUnit("opponent.test.01");
            var ally = harness.State.GetUnit("player.test.02");
            var craters = 0;
            harness.Simulation.TerrainCraterApplied += (_, _, _) => craters++;
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.UtilityUsed));
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();               // the turn ends
            Assert.That(owner.IsDefeated, Is.True, "the owner is sacrificed even with plenty of health");
            Assert.That(near.Health, Is.LessThan(near.MaxHealth), "an enemy inside the radius is hurt");
            Assert.That(ally.Health, Is.LessThan(ally.MaxHealth), "so is an ally inside the radius");
            Assert.That(craters, Is.GreaterThan(0));
            Assert.That(harness.Simulation.IsUnitSelfDestructing(owner.UnitId), Is.False);
            Assert.That(harness.Simulation.Result.IsFinished, Is.False, "two droids are still alive");
        }

        [Test]
        public void SelfDestruct_TheBlastRadiusIsOneAndAHalfSharedRadiiAndAFarEnemyIsSafe()
        {
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.self-destruct");
            Assert.That(weapon.ImpactRadius, Is.EqualTo(1.5f * PrototypeWeaponLibrary.SharedExplosionRadius).Within(0.001f));
            var harness = CreateSelfDestructHarness(enemy: new Vector2(-0.5f, -0.46f));      // 2.5 away: outside 2.3
            var far = harness.State.GetUnit("opponent.test.01");
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.UtilityUsed));
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            Assert.That(far.Health, Is.EqualTo(far.MaxHealth));
            Assert.That(harness.Simulation.Result.IsFinished, Is.True, "the last droid of the player's side is gone");
            Assert.That(harness.Simulation.Result.WinningTeam, Is.EqualTo(BattleTeamId.Opponent));
        }

        [Test]
        public void SelfDestruct_TheLastTwoDroidsDyingTogetherIsADrawDecidedAfterBothDeaths()
        {
            var harness = CreateSelfDestructHarness(enemy: new Vector2(-2f, -0.46f));
            var enemy = harness.State.GetUnit("opponent.test.01");
            enemy.ApplyDamage(enemy.Health - 5, "test");
            var finished = new List<BattleResult>();
            harness.Simulation.BattleFinished += (result, _) => finished.Add(result);
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.UtilityUsed));
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            Assert.That(harness.State.GetUnit("player.test.01").IsDefeated, Is.True);
            Assert.That(enemy.IsDefeated, Is.True);
            Assert.That(finished, Has.Count.EqualTo(1));
            Assert.That(finished[0].Outcome, Is.EqualTo(BattleOutcome.Draw), "a draw, not a win for either side");
        }

        [Test]
        public void SelfDestruct_AnOwnerWhoDiesBeforeTheTurnEndsLeavesNoBlast()
        {
            var harness = CreateSelfDestructHarness(enemy: new Vector2(-2f, -0.46f));
            var owner = harness.State.GetUnit("player.test.01");
            var enemy = harness.State.GetUnit("opponent.test.01");
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.UtilityUsed));
            owner.ApplyDamage(owner.Health, "test");
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            Assert.That(enemy.Health, Is.EqualTo(enemy.MaxHealth), "a dead owner explodes nothing");
        }

        [Test]
        public void SelfDestruct_RegistryOnePerBattleCoreAndRadiusStepsAndArtMatchTheCard()
        {
            const string id = "weapon.self-destruct";
            Assert.That(WeaponProgressionCatalog.TryGet(id, out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 4, 0, 0, 4 }));
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id);
            Assert.That(weapon.AmmoCount, Is.EqualTo(1));
            Assert.That(BattleSimulation.RequiresAim(weapon), Is.False);
            Assert.That(BattleSimulation.IsBattleMechanicAvailable(weapon), Is.True);
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/self_destruct"), Is.Not.Null);
            var progress = new SaveWeaponProgressData { weaponId = id, rank = 5 };
            progress.EnsureDefaults();
            for (var rank = 2; rank <= 5; rank++)
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = rank, path = (int)WeaponUpgradePath.Radius });
            Assert.That(WeaponUpgradeChoiceResolver.ResolveImpactRadiusPercent(weapon, progress), Is.EqualTo(40), "+10% of the base per Radius purchase");

            var save = SaveData.CreateNew();
            save.inventory.unlockedWeaponIds.Add(id);
            var economy = new Game.Economy.EconomyService(save);
            economy.Grant(new Game.Data.Progression.ProgressionReward(300000, 100000, 10000, "test"), "test",
                string.Empty, System.Guid.NewGuid().ToString());
            save.inventory.GetOrCreateWeaponProgress(id).blueprints = 10000;
            var service = new Game.Progression.WeaponUpgradeService(save, economy);
            foreach (var path in new[] { WeaponUpgradePath.Aim, WeaponUpgradePath.Loadout })
                Assert.That(service.TryUpgrade(id, path).Applied, Is.False, path.ToString());
            for (var i = 0; i < 4; i++)
            {
                Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.True);
                Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Radius).Applied, Is.True);
            }
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.False);
        }

        private static Harness CreateStrikeHarness(string weaponId, Vector2? secondEnemy = null)
        {
            var strike = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == weaponId);
            return CreateHarness(strike, secondOpponentPosition: secondEnemy);
        }

        /// <summary>Marks the enemy, confirms, and lets the opponent's turn end so that the strike falls and resolves.</summary>
        private static List<ProjectileImpact> RunMarkedStrike(Harness harness, Vector2 target)
        {
            var impacts = new List<ProjectileImpact>();
            harness.Simulation.ProjectileExploded += (_, impact) => { if (impact.Damage > 0) impacts.Add(impact); };
            Assert.That(harness.Simulation.TrySetOrbitalTarget(target), Is.True);
            Assert.That(harness.Simulation.TryFire(new AimState(target, Vector2.up, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));
            Assert.That(impacts, Is.Empty, "nothing falls during the player's turn");
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            Assert.That(harness.Simulation.HasProjectilesInFlight, Is.True, "the strike visibly falls after the enemy turn");
            TickMany(harness.Simulation, 600, 1f / 60f);
            return impacts;
        }

        [Test]
        public void Nuclear_FollowsTheOrbitalScenarioButHitsHarderAndWiderWithoutKillingAHealthyDroidOutright()
        {
            var nuclear = CreateStrikeHarness("weapon.nuclear-charge", secondEnemy: new Vector2(5.8f, 0f));
            var orbital = CreateStrikeHarness("weapon.orbital-rocket", secondEnemy: new Vector2(5.8f, 0f));
            var nuclearTarget = nuclear.State.GetUnit("opponent.test.01");
            var orbitalTarget = orbital.State.GetUnit("opponent.test.01");
            var nuclearOuter = nuclear.State.GetUnit("opponent.test.02");
            var orbitalOuter = orbital.State.GetUnit("opponent.test.02");
            var nuclearImpacts = RunMarkedStrike(nuclear, nuclearTarget.Position);
            var orbitalImpacts = RunMarkedStrike(orbital, orbitalTarget.Position);

            var nuclearLoss = nuclearTarget.MaxHealth - nuclearTarget.Health;
            var orbitalLoss = orbitalTarget.MaxHealth - orbitalTarget.Health;
            Assert.That(nuclearLoss, Is.GreaterThan(orbitalLoss), "more damage than the orbital rocket");
            Assert.That(nuclearTarget.IsDefeated, Is.False, "not a one-hit kill of a healthy droid");
            Assert.That(nuclearOuter.Health, Is.LessThan(nuclearOuter.MaxHealth), "the wider blast reaches a droid 2.8 away");
            Assert.That(orbitalOuter.Health, Is.EqualTo(orbitalOuter.MaxHealth), "the orbital rocket does not");
            Assert.That(nuclearImpacts, Has.Count.EqualTo(1), "one blast only: no side blasts and no radiation zone");
            TickMany(nuclear.Simulation, 1200, 1f / 60f);
            Assert.That(nuclearTarget.MaxHealth - nuclearTarget.Health, Is.EqualTo(nuclearLoss), "nothing lingers after the blast");
            Assert.That(nuclear.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player), "the player's turn reopens");
        }

        [Test]
        public void Nuclear_IsOneUsePerBattleAndTheMarkerIsADraftThatCanBeCancelled()
        {
            var harness = CreateStrikeHarness("weapon.nuclear-charge");
            var enemy = harness.State.GetUnit("opponent.test.01");
            var playerInventory = harness.Simulation.ActiveInventory;
            var before = playerInventory.GetSelectedRemainingAmmo();
            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.AimRequired), "no marker, no strike");
            Assert.That(harness.Simulation.TrySetOrbitalTarget(enemy.Position), Is.True);
            Assert.That(harness.Simulation.HasOrbitalTargetMarker, Is.True);
            harness.Simulation.ClearOrbitalTarget();
            Assert.That(harness.Simulation.HasOrbitalTargetMarker, Is.False, "the draft was cancelled");
            Assert.That(playerInventory.GetSelectedRemainingAmmo(), Is.EqualTo(before), "nothing was spent");

            Assert.That(harness.Simulation.TrySetOrbitalTarget(enemy.Position), Is.True);
            Assert.That(harness.Simulation.TryFire(new AimState(enemy.Position, Vector2.up, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(playerInventory.GetSelectedRemainingAmmo(), Is.Zero, "the single charge is gone");
        }

        [Test]
        public void Nuclear_RegistryProportionRadiusCoreRadiusStepsAndArtMatchTheCard()
        {
            const string id = "weapon.nuclear-charge";
            Assert.That(WeaponProgressionCatalog.TryGet(id, out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 4, 0, 0, 4 }));
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id);
            var orbital = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.orbital-rocket");
            Assert.That(weapon.AmmoCount, Is.EqualTo(1));
            Assert.That(weapon.ImpactRadius, Is.EqualTo(2f * PrototypeWeaponLibrary.SharedExplosionRadius).Within(0.001f), "2 x R0");
            Assert.That(weapon.Damage, Is.EqualTo(Mathf.RoundToInt(orbital.Damage * 55f / 48f)), "55% against the orbital's 48%");
            Assert.That(weapon.Damage, Is.LessThan(100), "not a one-hit kill of a 100 HP droid");
            Assert.That(BattleSimulation.IsMarkedStrikeWeapon(weapon), Is.True);
            Assert.That(BattleSimulation.RequiresAim(weapon), Is.False);
            Assert.That(BattleSimulation.IsBattleMechanicAvailable(weapon), Is.True);
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/nuclear_charge"), Is.Not.Null);

            var save = SaveData.CreateNew();
            save.inventory.unlockedWeaponIds.Add(id);
            var economy = new Game.Economy.EconomyService(save);
            economy.Grant(new Game.Data.Progression.ProgressionReward(300000, 100000, 10000, "test"), "test",
                string.Empty, System.Guid.NewGuid().ToString());
            save.inventory.GetOrCreateWeaponProgress(id).blueprints = 10000;
            var service = new Game.Progression.WeaponUpgradeService(save, economy);
            foreach (var path in new[] { WeaponUpgradePath.Aim, WeaponUpgradePath.Loadout })
                Assert.That(service.TryUpgrade(id, path).Applied, Is.False, path.ToString());
            for (var i = 0; i < 4; i++)
            {
                Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.True);
                Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Radius).Applied, Is.True);
            }
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.False);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Radius).Applied, Is.False);
        }

        private static Harness CreateLaserFencePair(out List<LaserFenceNodeDeployedEvent> nodes, Vector2? ally = null)
        {
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.laser-fence");
            var harness = CreateHarness(weapon, secondPlayerPosition: ally);
            var placed = new List<LaserFenceNodeDeployedEvent>();
            harness.Simulation.LaserFenceNodeDeployed += placed.Add;
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-3f, 0f), Vector2.down, 4f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 180, 1f / 60f);
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-3f, 0f), new Vector2(1f, -0.2f), 4f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 240, 1f / 60f);
            Assert.That(placed, Has.Count.EqualTo(2));
            nodes = placed;
            return harness;
        }

        private static void PlaceDroidAt(Harness harness, string unitId, Vector2 point)
        {
            var unit = harness.State.GetUnit(unitId);
            unit.MoveTo(point);
            harness.Motors[unitId].Teleport(point);
        }


        [Test]
        public void HunterCage_RetainsAllFourGeneratorsWhileDroidRemainsInside()
        {
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.laser-fence");
            var harness = CreateHarness(weapon);
            var sim = harness.Simulation;
            var deployed = new List<LaserFenceNodeDeployedEvent>();
            var removed = new List<int>();
            sim.LaserFenceNodeDeployed += deployed.Add;
            sim.LaserFenceNodeRemoved += removed.Add;
            sim.EnableHunterCage("opponent.test.01");
            Assert.That(deployed, Has.Count.EqualTo(4));

            var player = harness.State.GetUnit("player.test.01");
            PlaceDroidAt(harness, player.UnitId, player.Position + Vector2.right * 0.25f);
            sim.EndActiveTurn();
            sim.EndActiveTurn();
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));
            Assert.That(deployed, Has.Count.EqualTo(4), "An intact cage keeps its original four generators.");
            Assert.That(removed, Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HunterCage_ContactDetonatesOneTimeAndRebuildsOnNextPlayerTurn(bool contactGenerator)
        {
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.laser-fence");
            var harness = CreateHarness(weapon);
            var sim = harness.Simulation;
            var deployed = new List<LaserFenceNodeDeployedEvent>();
            var removed = new List<int>();
            var blasts = new List<ProjectileImpact>();
            var reasons = new List<TurnAdvanceReason>();
            sim.LaserFenceNodeDeployed += deployed.Add;
            sim.LaserFenceNodeRemoved += removed.Add;
            sim.ProjectileExploded += (_, impact) => blasts.Add(impact);
            sim.TurnAdvanced += (_, reason) => reasons.Add(reason);
            var player = harness.State.GetUnit("player.test.01");
            PlaceDroidAt(harness, player.UnitId, new Vector2(-3f, -0.5f));
            sim.EnableHunterCage("opponent.test.01");
            Assert.That(deployed, Has.Count.EqualTo(4));
            var originalIds = deployed.Select(node => node.NodeId).ToArray();
            var lowerRight = deployed.Single(node => node.CageCorner == 1);
            if (contactGenerator)
            {
                PlaceDroidAt(harness, player.UnitId, lowerRight.Point);
            }
            else
            {
                Assert.That(sim.Walk(1, 0f), Is.EqualTo(BattleWalkOutcome.Moved));
            }

            for (var tick = 0; tick < 240 && blasts.Count == 0; tick++)
                sim.Tick(1f / 120f);
            Assert.That(blasts, Has.Count.EqualTo(1), "Contact detonates the cage.");
            Assert.That(player.MaxHealth - player.Health, Is.EqualTo(weapon.Damage));
            Assert.That(removed, Is.EquivalentTo(originalIds));
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));
            Assert.That(reasons, Is.EqualTo(new[] { TurnAdvanceReason.LaserFenceTriggered }));
            Assert.That(deployed, Has.Count.EqualTo(4), "No replacement during the Hunter turn.");

            PlaceDroidAt(harness, player.UnitId, new Vector2(-4.25f, -0.5f));
            sim.EndActiveTurn();
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));
            var replacement = deployed.Skip(4).ToArray();
            Assert.That(replacement, Has.Length.EqualTo(4));
            Assert.That(replacement.Select(node => node.NodeId).Intersect(originalIds), Is.Empty);
            Assert.That(replacement.Average(node => node.Point.x), Is.EqualTo(player.Position.x).Within(0.001f));
            Assert.That(replacement.Average(node => node.Point.y), Is.EqualTo(player.Position.y).Within(0.001f));
        }

        [Test]
        public void HunterCage_ReplacesEveryRemainingCornerAfterProjectileBreach()
        {
            var fence = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.laser-fence");
            var harness = CreateHarness(PrototypeWeaponLibrary.CreateHunterEncounterBlaster(), fence);
            var sim = harness.Simulation;
            var deployed = new List<LaserFenceNodeDeployedEvent>();
            var removed = new List<int>();
            sim.LaserFenceNodeDeployed += deployed.Add;
            sim.LaserFenceNodeRemoved += removed.Add;
            sim.EnableHunterCage("opponent.test.01");
            Assert.That(deployed, Has.Count.EqualTo(4));

            var player = harness.State.GetUnit("player.test.01");
            var corner = deployed.Single(node => node.CageCorner == 3);
            var aim = new AimState(player.Position, corner.Point - player.Position, 14f, true);
            Assert.That(sim.TryFire(aim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(sim, 36, 1f / 120f);
            Assert.That(removed, Is.EqualTo(new[] { corner.NodeId }));
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));

            sim.EndActiveTurn();
            sim.EndActiveTurn();
            var originalIds = deployed.Take(4).Select(node => node.NodeId).ToArray();
            Assert.That(removed, Is.EquivalentTo(originalIds));
            Assert.That(deployed.Skip(4).ToArray(), Has.Length.EqualTo(4));
            Assert.That(deployed.Skip(4).Select(node => node.NodeId).Intersect(originalIds), Is.Empty);
        }

        [Test]
        public void LaserFence_LinkRangeIsThreeTimesTheOldOneAndTheResolverCutsAtIt()
        {
            Assert.That(BattleSimulation.LaserFenceLinkRange, Is.EqualTo(5.4f), "3 x the old 1.8");
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.laser-fence");
            LaserFenceNodeDeployedEvent Node(int id, float x) =>
                new LaserFenceNodeDeployedEvent(id, "player.test.01", new Vector2(x, 0f), weapon, BattleTeamId.Player);
            Assert.That(LaserFenceLinkResolver.Resolve(new[] { Node(1, 0f), Node(2, 5.3f) }, BattleSimulation.LaserFenceLinkRange),
                Has.Count.EqualTo(1), "5.3 apart are linked");
            Assert.That(LaserFenceLinkResolver.Resolve(new[] { Node(1, 0f), Node(2, 5.5f) }, BattleSimulation.LaserFenceLinkRange),
                Is.Empty, "5.5 apart are not (a broken link)");
        }

        [Test]
        public void LaserFence_AnEnemyCrossingTheBeamTakesTheBaseDamageOnceTheBeamIsGoneAndOwnSideIsSafe()
        {
            var harness = CreateLaserFencePair(out var nodes, ally: new Vector2(-8f, 0f));
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.laser-fence");
            var midpoint = (nodes[0].Point + nodes[1].Point) * 0.5f;
            var spent = 0;
            var flashes = 0;
            harness.Simulation.ProjectileExploded += (_, _) => flashes++;
            harness.Simulation.LaserFenceLinkSpent += (_, _) => spent++;

            // The owner's own droid in the beam is not hurt (also not an ally).
            PlaceDroidAt(harness, "player.test.02", midpoint);
            var ally = harness.State.GetUnit("player.test.02");
            var owner = harness.State.GetUnit("player.test.01");
            PlaceDroidAt(harness, "player.test.01", midpoint);
            TickMany(harness.Simulation, 10, 1f / 120f);
            Assert.That(ally.Health, Is.EqualTo(ally.MaxHealth));
            Assert.That(owner.Health, Is.EqualTo(owner.MaxHealth), "never hurts its owner");
            Assert.That(spent, Is.Zero);

            var enemy = harness.State.GetUnit("opponent.test.01");
            Assert.That(harness.Terrain.Grid.TryFindSurfaceBelow(midpoint.x, midpoint.y + 1f, 2f, out var floor), Is.True);
            PlaceDroidAt(harness, enemy.UnitId, new Vector2(midpoint.x, floor + harness.Motors[enemy.UnitId].Profile.HalfHeight));
            harness.Simulation.EndActiveTurn();                                      // the enemy's turn: it is the active one
            TickMany(harness.Simulation, 4, 1f / 120f);
            Assert.That(enemy.MaxHealth - enemy.Health, Is.EqualTo(weapon.Damage), "the base damage");
            Assert.That(spent, Is.EqualTo(1), "the beam is spent by one crossing");
            Assert.That(flashes, Is.EqualTo(1));
            var recoil = harness.Motors[enemy.UnitId].Velocity;
            Assert.That(recoil.y, Is.InRange(0.1f, 2.1f));
            Assert.That(Mathf.Abs(recoil.x), Is.InRange(0.01f, 1.16f));
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player), "the struck active droid loses its turn");
        }


        [Test]
        public void LaserFence_ABeamThroughTheFeetOfADroidStandingOverItHurtsIt()
        {
            // The beam runs near the ground; a droid's position is the centre of its body, half a body above it.
            var harness = CreateLaserFencePair(out var nodes);
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.laser-fence");
            var midpoint = (nodes[0].Point + nodes[1].Point) * 0.5f;
            var enemy = harness.State.GetUnit("opponent.test.01");
            PlaceDroidAt(harness, enemy.UnitId, midpoint + Vector2.up * 0.5f);
            TickMany(harness.Simulation, 4, 1f / 120f);
            Assert.That(enemy.MaxHealth - enemy.Health, Is.EqualTo(weapon.Damage), "the beam crosses its body");
        }

        [Test]
        public void PlacedDevice_UnderABranchStandsOnTheGroundAtTheFeetNotOnTheBranch()
        {
            var grounder = CreateWeapon("weapon.grounder", WeaponRole.DefensiveTool, damage: 0, impactRadius: 1.4f, ammo: 1);
            var harness = CreateHarness(grounder);
            var owner = harness.State.GetUnit("player.test.01");
            Assert.That(harness.Terrain.Grid.TryFindSurfaceBelow(owner.Position.x + 0.46f, owner.Position.y, 5f, out var groundY), Is.True);
            // A branch over the droid's head.
            harness.Terrain.StampSolidRect(new Vector2(owner.Position.x, owner.Position.y + 1.4f), new Vector2(3f, 0.3f));
            var placed = Vector2.zero;
            harness.Simulation.GrounderDeployed += evt => placed = evt.Point;
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(placed.y, Is.EqualTo(groundY + 0.06f).Within(0.08f), "on the ground at the droid's feet");
        }

        [Test]
        public void PlacedDevices_DropWhenTheGroundUnderThemIsBlownAway()
        {
            var grounder = CreateWeapon("weapon.grounder", WeaponRole.DefensiveTool, damage: 0, impactRadius: 1.4f, ammo: 1);
            var harness = CreateHarness(grounder);
            var placed = Vector2.zero;
            var moved = default(Vector2?);
            harness.Simulation.GrounderDeployed += evt => placed = evt.Point;
            Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.UtilityUsed));
            harness.Simulation.GroundObjectRepositioned += evt => moved = evt.Point;
            harness.Terrain.ApplyCraterAndGetDestroyedCellCount(placed + Vector2.down * 0.3f, 0.45f);
            TickMany(harness.Simulation, 2, 1f / 120f);
            Assert.That(moved.HasValue, Is.True, "the magnet dropped");
            Assert.That(moved.Value.y, Is.LessThan(placed.y - 0.2f));
            Assert.That(moved.Value.x, Is.EqualTo(placed.x).Within(0.001f), "straight down");
        }

        [Test]
        public void Bounce_MirrorsTheShotOffTheSurfaceAngleInEqualsAngleOut()
        {
            var grid = new TerrainGrid(new Vector2(-5f, -5f), new Vector2(0.05f, 0.05f), 200, 200);
            for (var y = 0; y < 100; y++)
                for (var x = 0; x < 200; x++)
                    grid.SetSolidCell(x, y, true);                                   // flat ground with its top at y = 0
            var floor = ProjectileBounceRules.ReflectOffTerrain(grid, new Vector2(0f, -0.02f), new Vector2(3f, -4f), 0.1f, 0.05f);
            Assert.That(floor.x, Is.EqualTo(3f).Within(0.3f), "keeps going the same way along the ground");
            Assert.That(floor.y, Is.EqualTo(4f).Within(0.3f), "and leaves at the angle it came in");

            var wall = new TerrainGrid(new Vector2(-5f, -5f), new Vector2(0.05f, 0.05f), 200, 200);
            for (var y = 0; y < 200; y++)
                for (var x = 100; x < 200; x++)
                    wall.SetSolidCell(x, y, true);                                   // a wall from x = 0 rightwards
            var off = ProjectileBounceRules.ReflectOffTerrain(wall, new Vector2(0.02f, 0f), new Vector2(4f, -3f), 0.1f, 0.05f);
            Assert.That(off.x, Is.EqualTo(-4f).Within(0.3f), "a \\ shot into a wall comes back as /");
            Assert.That(off.y, Is.EqualTo(-3f).Within(0.3f), "still going down, not back along its own path");
        }

        [Test]
        public void LaserFence_ABlastOnAHullDestroysItAndItsBeamAndTheBrokenPairNoLongerHurts()
        {
            var harness = CreateLaserFencePair(out var nodes);
            var midpoint = (nodes[0].Point + nodes[1].Point) * 0.5f;
            var removed = new List<int>();
            harness.Simulation.LaserFenceNodeRemoved += removed.Add;
            // An enemy grenade goes off right at the first hull.
            var blast = ProjectileDefinition.CreateRuntime("projectile.weapon.granata", 0.1f, 0f, 0.05f, 60, 1.5f);
            harness.Simulation.Spawn(new ProjectileSpawnRequest(
                blast, "opponent.test.01", nodes[0].Point + Vector2.up * 0.3f, Vector2.zero, 0.2f, Color.white));
            TickMany(harness.Simulation, 30, 1f / 120f);
            Assert.That(removed, Is.EqualTo(new[] { nodes[0].NodeId }), "the hull was wrecked");

            var enemy = harness.State.GetUnit("opponent.test.01");
            PlaceDroidAt(harness, enemy.UnitId, midpoint);
            harness.Simulation.EndActiveTurn();
            var health = enemy.Health;
            TickMany(harness.Simulation, 6, 1f / 120f);
            Assert.That(enemy.Health, Is.EqualTo(health), "no hull, no beam, no damage");
        }

        [Test]
        public void LaserFence_ASinglePelletTouchingAHullWrecksItAndItsBeam()
        {
            var harness = CreateLaserFencePair(out var nodes);
            var removed = new List<int>();
            harness.Simulation.LaserFenceNodeRemoved += removed.Add;
            var pellet = ProjectileDefinition.CreateRuntime("projectile.weapon.ion-shotgun", 0.04f, 0f, 1f, 5, 0.08f);
            var target = nodes[1].Point + Vector2.up * 0.06f;    // the owner stands on the first hull
            harness.Simulation.Spawn(new ProjectileSpawnRequest(
                pellet, "opponent.test.01", target + Vector2.up * 1.5f, Vector2.down * 12f, 0.08f, Color.white));
            TickMany(harness.Simulation, 30, 1f / 120f);
            Assert.That(removed, Does.Contain(nodes[1].NodeId), "one pellet is enough");
        }

        [Test]
        public void LaserFence_EachRadiusPurchaseLengthensTheLinkByTenPercent()
        {
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.laser-fence");
            var progress = new SaveWeaponProgressData { weaponId = "weapon.laser-fence", rank = 5 };
            progress.EnsureDefaults();
            for (var rank = 2; rank <= 5; rank++)
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = rank, path = (int)WeaponUpgradePath.Radius });
            var upgraded = CreateHarness(weapon, playerWeaponProgress: progress);
            var plain = CreateHarness(weapon);
            Assert.That(plain.Simulation.GetLaserFenceLinkRange("player.test.01"), Is.EqualTo(5.4f).Within(0.001f));
            Assert.That(upgraded.Simulation.GetLaserFenceLinkRange("player.test.01"), Is.EqualTo(7.56f).Within(0.001f));
            Assert.That(upgraded.Simulation.GetLaserFenceLinkRange("opponent.test.01"), Is.EqualTo(5.4f).Within(0.001f),
                "the other side's range is its own");
        }

        [Test]
        public void EveryLimitedWeapon_GainsOneBattleChargePerPaidLoadoutPurchaseWithinItsCatalogLimit()
        {
            var checkedWeapons = 0;
            foreach (var weapon in PrototypeWeaponLibrary.CreateAll())
            {
                if (!weapon.HasLimitedAmmo || weapon.WeaponId == "weapon.mine"
                    || !WeaponProgressionCatalog.TryGet(weapon.WeaponId, out var definition)
                    || definition.LoadoutUpgradeLimit <= 0)
                {
                    continue;
                }

                var limit = definition.LoadoutUpgradeLimit;
                var progress = new SaveWeaponProgressData { weaponId = weapon.WeaponId, rank = 1 + limit };
                progress.EnsureDefaults();
                for (var rank = 2; rank <= 1 + limit; rank++)
                    progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = rank, path = (int)WeaponUpgradePath.Loadout });
                var progression = BattleWeaponProgression.FromResolver(new[] { weapon },
                    id => id == weapon.WeaponId ? progress : null);
                Assert.That(Game.Gameplay.Battle.Assembly.BattleSceneController.ResolveLoadoutBattleAmmo(weapon, progression),
                    Is.EqualTo(weapon.AmmoCount + limit), weapon.WeaponId);
                checkedWeapons++;
            }

            Assert.That(checkedWeapons, Is.GreaterThanOrEqualTo(20), "every limited weapon with Loadout purchases");
        }

        [Test]
        public void LaserFence_RegistryStockAndArtMatchTheCard()
        {
            const string id = "weapon.laser-fence";
            Assert.That(WeaponProgressionCatalog.TryGet(id, out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 4, 4, 4, 4 }));
            Assert.That(PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id).AmmoCount, Is.EqualTo(4));
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/laser_fence"), Is.Not.Null);
        }

        private static Harness CreateCryoCannonHarness(Vector2? ally = null, int damage = 40, WeaponDefinition opponentWeapon = null)
        {
            var cannon = CreateWeapon("weapon.freeze", WeaponRole.ArcingExplosive, damage: damage, impactRadius: 2.5f,
                gravityScale: 0f, timeoutSeconds: 8f);
            return CreateHarness(cannon, opponentWeapon: opponentWeapon, secondPlayerPosition: ally);
        }

        [Test]
        public void CryoCannon_AppliesTheSharedTwoTurnColdCycleWithoutTheOldMovementBlockInItsBase()
        {
            var harness = CreateCryoCannonHarness(ally: new Vector2(4f, 0f));
            var enemy = harness.State.GetUnit("opponent.test.01");
            var friend = harness.State.GetUnit("player.test.02");
            var start = enemy.Health;
            ThrowAtOpponent(harness);
            var direct = start - enemy.Health;
            Assert.That(direct, Is.GreaterThan(0));
            Assert.That(harness.Simulation.IsUnitChilled(enemy.UnitId), Is.True);
            Assert.That(harness.Simulation.IsUnitChilled(friend.UnitId), Is.True, "allies in the primary radius are chilled too");
            Assert.That(harness.Simulation.IsUnitFrozen(enemy.UnitId), Is.False, "no movement block in the base");
            Assert.That(harness.Simulation.CanAcceptMovementInput() || harness.State.Turn.ActiveTeam == BattleTeamId.Opponent, Is.True);

            var tick = Mathf.Max(1, Mathf.RoundToInt(direct * 0.2f));
            var afterBlast = enemy.Health;
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();   // victim turn ends: tick
            Assert.That(enemy.Health, Is.EqualTo(afterBlast - tick));
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();   // second tick and removal
            Assert.That(enemy.Health, Is.EqualTo(afterBlast - tick * 2));
            Assert.That(harness.Simulation.IsUnitChilled(enemy.UnitId), Is.False);
        }

        [Test]
        public void CryoCannon_RepeatHitRefreshesWithoutStackingAndBoostsOnlyTheDirectDamage()
        {
            var harness = CreateCryoCannonHarness(damage: 20);
            var enemy = harness.State.GetUnit("opponent.test.01");
            var start = enemy.Health;
            ThrowAtOpponent(harness);
            var first = start - enemy.Health;
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            enemy.MoveTo(new Vector2(3f, 0f));
            harness.Motors[enemy.UnitId].Teleport(enemy.Position);
            var beforeSecond = enemy.Health;
            ThrowAtOpponent(harness);
            var second = beforeSecond - enemy.Health;
            Assert.That(second, Is.EqualTo(Mathf.CeilToInt(first * 1.25f)).Within(1));
            var tick = Mathf.Max(1, Mathf.RoundToInt(second * 0.2f));
            var afterSecond = enemy.Health;
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            Assert.That(enemy.Health, Is.EqualTo(afterSecond - tick * 2), "two ticks in total, not three");
            Assert.That(harness.Simulation.IsUnitChilled(enemy.UnitId), Is.False);
        }

        [Test]
        public void CryoCannon_TheColdIsSharedWithTheCryoGrenadeSoEachBoostsTheOthersNextDirectHit()
        {
            int GrenadeDamage(Harness harness)
            {
                var enemy = harness.State.GetUnit("opponent.test.01");
                var before = enemy.Health;
                harness.Simulation.Spawn(new ProjectileSpawnRequest(
                    ProjectileDefinition.CreateRuntime("projectile.weapon.cryo-grenade", 0.1f, 0f, 0.05f, 30, 2.5f),
                    "player.test.01", enemy.Position + Vector2.up * 0.4f, Vector2.zero, 0.2f, Color.white));
                TickMany(harness.Simulation, 30, 1f / 120f);
                return before - enemy.Health;
            }

            var grenade = CreateWeapon("weapon.cryo-grenade", WeaponRole.ArcingExplosive, damage: 30, impactRadius: 2.5f, gravityScale: 0f);
            var plain = CreateCryoCannonHarness(opponentWeapon: grenade);
            var unboosted = GrenadeDamage(plain);

            var chilled = CreateCryoCannonHarness(opponentWeapon: grenade);
            ThrowAtOpponent(chilled);                                                          // the cannon chills the target
            Assert.That(chilled.Simulation.IsUnitChilled("opponent.test.01"), Is.True);
            chilled.Simulation.AdvanceTurnDueToNoUsableWeapon();                                // back to the player
            var boosted = GrenadeDamage(chilled);
            Assert.That(boosted, Is.EqualTo(Mathf.CeilToInt(unboosted * 1.25f)).Within(1), "+25% across the two cold weapons");
        }

        [Test]
        public void CryoCannon_RegistryArtAndFeaturesMatchTheCatalogWithoutLegacyEffects()
        {
            const string id = "weapon.freeze";
            Assert.That(WeaponProgressionCatalog.TryGet(id, out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 4, 4, 2, 2 }));
            Assert.That(definition.GetEvolutionOptions(5).Select(o => o.Id), Is.EquivalentTo(new[] { "full-freeze" }));
            Assert.That(definition.GetEvolutionOptions(10).Select(o => o.Id), Is.EquivalentTo(new[] { "cold-bonus" }));
            foreach (var art in new[] { "freeze", "freeze_5_10_B", "ice_shot" })
                Assert.That(Resources.Load<Texture2D>("UI/Weapons/" + art), Is.Not.Null, art);
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id);
            var progress = new SaveWeaponProgressData { weaponId = id, rank = 6 };
            progress.EnsureDefaults();
            for (var rank = 2; rank <= 5; rank++)
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = rank, path = (int)WeaponUpgradePath.Core });
            progress.evolutionChoices.Add(new SaveWeaponEvolutionChoiceData { rank = 5, optionId = "full-freeze" });
            progress.specialUpgrades.Add(new SaveWeaponSpecialUpgradeData { rank = 5, purchaseCount = 1 });
            var profile = WeaponEvolutionRuntimeResolver.Resolve(weapon, progress);
            Assert.That(profile.CryoFreezeTurns, Is.Zero, "the full freeze uses the shared movement lock, not the legacy freeze turns");
            Assert.That(profile.CryoChainDamagePercent, Is.Zero);

            // Same for the EMP cannon's two purchases: no leftover legacy stun, weaken or movement lock.
            var emp = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.emp");
            var empProgress = new SaveWeaponProgressData { weaponId = emp.WeaponId, rank = 6 };
            empProgress.EnsureDefaults();
            for (var rank = 2; rank <= 5; rank++)
                empProgress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = rank, path = (int)WeaponUpgradePath.Core });
            empProgress.evolutionChoices.Add(new SaveWeaponEvolutionChoiceData { rank = 5, optionId = "aim-jam" });
            empProgress.specialUpgrades.Add(new SaveWeaponSpecialUpgradeData { rank = 5, purchaseCount = 1 });
            var empProfile = WeaponEvolutionRuntimeResolver.Resolve(emp, empProgress);
            Assert.That(empProfile.EmpStunTurns, Is.Zero);
            Assert.That(empProfile.EmpStunBlocksMovement, Is.False);
            Assert.That(empProfile.EmpWeakenDamagePercent, Is.Zero);
        }

        private static readonly AimState LavaAim = new AimState(new Vector2(-2.6f, 0.2f), new Vector2(1f, 0.35f).normalized, 6.4f, true);

        /// <summary>Fires one stream in a throw-away harness and returns the landing points of its drops.</summary>
        private static List<Vector2> ProbeLavaDrops()
        {
            var probe = CreateHarness(PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.fire-gun"));
            var points = new List<Vector2>();
            probe.Simulation.FireBlobSpawned += evt => points.Add(evt.ImpactPoint);
            Assert.That(probe.Simulation.TryFire(LavaAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(probe.Simulation, 240, 1f / 120f);
            Assert.That(points.Count, Is.GreaterThan(10));
            return points;
        }

        private static Harness CreateLavaHarness(Vector2 enemyAt, Vector2? allyAt = null)
        {
            var harness = CreateHarness(PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.fire-gun"),
                secondPlayerPosition: allyAt);
            var enemy = harness.State.GetUnit("opponent.test.01");
            enemy.MoveTo(enemyAt);
            harness.Motors[enemy.UnitId].Teleport(enemyAt);
            return harness;
        }

        [Test]
        public void LavaGun_TheWholeStreamIsOneAttackWhoseDamageIsSpreadOverTheDropsAndNeverExceedsTheWeaponDamage()
        {
            var drops = ProbeLavaDrops();
            var spot = drops[drops.Count / 2];
            var harness = CreateLavaHarness(spot, allyAt: spot + new Vector2(0.05f, 0f));
            var enemy = harness.State.GetUnit("opponent.test.01");
            var ally = harness.State.GetUnit("player.test.02");
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.fire-gun");
            Assert.That(harness.Simulation.TryFire(LavaAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 960, 1f / 120f);                      // the stream and every drop have burned out
            var dealt = enemy.MaxHealth - enemy.Health;
            Assert.That(dealt, Is.GreaterThan(0), "the stream reached the droid");
            Assert.That(dealt, Is.LessThanOrEqualTo(weapon.Damage), "one attack, one damage budget: not the full damage per drop");
            Assert.That(ally.MaxHealth - ally.Health, Is.GreaterThan(0), "an ally in the same fire is hurt too");
            Assert.That(harness.Simulation.IsUnitLavaBurning(enemy.UnitId), Is.True, "the shared fire status is on");
            Assert.That(harness.Simulation.IsUnitLavaBurning(ally.UnitId), Is.True, "also on the ally");
        }

        [Test]
        public void LavaGun_TheFireStatusTicksTwentyPercentOfTheAttackForTwoVictimTurnsAndDoesNotStack()
        {
            var drops = ProbeLavaDrops();
            var harness = CreateLavaHarness(drops[drops.Count / 2]);
            var enemy = harness.State.GetUnit("opponent.test.01");
            Assert.That(harness.Simulation.TryFire(LavaAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 960, 1f / 120f);
            var direct = enemy.MaxHealth - enemy.Health;
            Assert.That(direct, Is.GreaterThan(0));
            var tick = Mathf.Max(1, Mathf.RoundToInt(direct * 0.2f));
            var afterAttack = enemy.Health;
            var victimTurnEnds = 0;
            for (var i = 0; i < 8 && victimTurnEnds < 3; i++)
            {
                var victimTurn = harness.State.Turn.ActiveTeam == BattleTeamId.Opponent;
                harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
                if (victimTurn) victimTurnEnds++;
            }

            Assert.That(afterAttack - enemy.Health, Is.EqualTo(tick * 2), "two ticks of 20% of the attack, not more");
            Assert.That(harness.Simulation.IsUnitLavaBurning(enemy.UnitId), Is.False, "the status ends after the second victim turn");
        }

        [Test]
        public void LavaGun_ARepeatAttackWhileTheFireLastsBoostsOnlyItsOwnDirectDamageByAQuarter()
        {
            var drops = ProbeLavaDrops();
            var spot = drops[drops.Count / 2];
            var harness = CreateLavaHarness(spot);
            var enemy = harness.State.GetUnit("opponent.test.01");
            Assert.That(harness.Simulation.TryFire(LavaAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 960, 1f / 120f);
            var first = enemy.MaxHealth - enemy.Health;
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();               // the enemy's turn ends: one tick, one turn of fire left
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));
            Assert.That(harness.Simulation.IsUnitLavaBurning(enemy.UnitId), Is.True);
            // Compare the same exposure twice, on identical ground. This test isolates the bonus.
            harness.Terrain.StampSolidRect(new Vector2(0f, -3f), new Vector2(20f, 4f));
            enemy.MoveTo(spot);
            harness.Motors[enemy.UnitId].Teleport(spot);
            var beforeSecond = enemy.Health;
            Assert.That(harness.Simulation.TryFire(LavaAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 960, 1f / 120f);
            var second = beforeSecond - enemy.Health;
            Assert.That(second, Is.GreaterThan(first), "the second attack is stronger");
            Assert.That(second, Is.EqualTo(Mathf.CeilToInt(first * 1.25f)).Within(Mathf.Max(3, first / 6)), "about +25% to the direct damage");
        }

        [Test]
        public void LavaGun_RegistryFeaturesLeaveNoLegacyEffectAndTheArtExists()
        {
            const string id = "weapon.fire-gun";
            Assert.That(WeaponProgressionCatalog.TryGet(id, out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 4, 4, 2, 2 }));
            Assert.That(definition.GetEvolutionOptions(5).Count, Is.EqualTo(1));
            Assert.That(definition.GetEvolutionOptions(10).Count, Is.EqualTo(1));
            foreach (var art in new[] { "fire_gun", "fire_gun_5_10_A", "fire_shot_1", "fire_shot_2", "fire_shot_3", "fire_shot_4" })
                Assert.That(Resources.Load<Texture2D>("UI/Weapons/" + art), Is.Not.Null, art);
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id);
            var progress = new SaveWeaponProgressData { weaponId = id, rank = 6 };
            progress.EnsureDefaults();
            for (var rank = 2; rank <= 5; rank++)
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = rank, path = (int)WeaponUpgradePath.Core });
            progress.evolutionChoices.Add(new SaveWeaponEvolutionChoiceData
                { rank = 5, optionId = definition.GetEvolutionOptions(5)[0].Id });
            progress.specialUpgrades.Add(new SaveWeaponSpecialUpgradeData { rank = 5, purchaseCount = 1 });
            var profile = WeaponEvolutionRuntimeResolver.Resolve(weapon, progress);
            Assert.That(profile.FireGunIgniteTurns, Is.Zero, "no leftover legacy ignite before the owner defines the feature");
            Assert.That(profile.FireGunChainDamagePercent, Is.Zero);
            Assert.That(profile.FireGunStreamDurationMultiplier, Is.EqualTo(1f));
        }

        private static Harness CreateNanotoxicHarness(Vector2? ally = null, int damage = 40)
        {
            var toxic = CreateWeapon("weapon.toxic", WeaponRole.DirectProjectile, damage: damage, impactRadius: 2.5f,
                gravityScale: 0f, timeoutSeconds: 8f);
            return CreateHarness(toxic, secondPlayerPosition: ally);
        }

        [Test]
        public void NanotoxicCharge_PoisonsEveryDroidInTheBlastWithTheSharedTwoTurnCycleAndNoMovementDamageInTheBase()
        {
            var harness = CreateNanotoxicHarness(ally: new Vector2(4f, 0f));
            var enemy = harness.State.GetUnit("opponent.test.01");
            var friend = harness.State.GetUnit("player.test.02");
            var start = enemy.Health;
            ThrowAtOpponent(harness);
            var direct = start - enemy.Health;
            Assert.That(direct, Is.GreaterThan(0));
            Assert.That(harness.Simulation.IsUnitPoisoned(enemy.UnitId), Is.True);
            Assert.That(harness.Simulation.IsUnitPoisoned(friend.UnitId), Is.True, "allies in the primary radius too");
            var afterBlast = enemy.Health;
            var tick = Mathf.Max(1, Mathf.RoundToInt(direct * 0.2f));

            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();   // victim turn ends: tick
            Assert.That(enemy.Health, Is.EqualTo(afterBlast - tick));
            // Walking while poisoned costs nothing extra in the base (the movement poison is an unbought feature).
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            harness.Simulation.Walk(1, 0f);
            TickMany(harness.Simulation, 120, 1f / 120f);
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();   // victim's second turn ends
            Assert.That(enemy.Health, Is.EqualTo(afterBlast - tick * 2));
            Assert.That(harness.Simulation.IsUnitPoisoned(enemy.UnitId), Is.False);
        }

        [Test]
        public void NanotoxicCharge_RepeatHitRefreshesWithoutStackingAndBoostsOnlyTheDirectDamage()
        {
            var harness = CreateNanotoxicHarness(damage: 20);
            var enemy = harness.State.GetUnit("opponent.test.01");
            var start = enemy.Health;
            ThrowAtOpponent(harness);
            var first = start - enemy.Health;
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            enemy.MoveTo(new Vector2(3f, 0f));
            harness.Motors[enemy.UnitId].Teleport(enemy.Position);
            var beforeSecond = enemy.Health;
            ThrowAtOpponent(harness);
            var second = beforeSecond - enemy.Health;
            Assert.That(second, Is.EqualTo(Mathf.CeilToInt(first * 1.25f)).Within(1), "+25% shared with the other poison weapons");
            var tick = Mathf.Max(1, Mathf.RoundToInt(second * 0.2f));
            var afterSecond = enemy.Health;
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            Assert.That(enemy.Health, Is.EqualTo(afterSecond - tick * 2), "two ticks in total, not three");
            Assert.That(harness.Simulation.IsUnitPoisoned(enemy.UnitId), Is.False);
        }

        [Test]
        public void NanotoxicCharge_RegistryArtAndFeaturesLeaveNoLegacyEffect()
        {
            const string id = "weapon.toxic";
            Assert.That(WeaponProgressionCatalog.TryGet(id, out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 4, 4, 2, 2 }));
            Assert.That(definition.GetEvolutionOptions(5).Select(o => o.Id), Is.EquivalentTo(new[] { "movement-poison" }));
            Assert.That(definition.GetEvolutionOptions(10).Select(o => o.Id), Is.EquivalentTo(new[] { "poison-bonus" }));
            foreach (var art in new[] { "toxic", "toxic_5_10_A", "toxic_shot" })
                Assert.That(Resources.Load<Texture2D>("UI/Weapons/" + art), Is.Not.Null, art);
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id);
            var progress = new SaveWeaponProgressData { weaponId = id, rank = 6 };
            progress.EnsureDefaults();
            for (var rank = 2; rank <= 5; rank++)
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = rank, path = (int)WeaponUpgradePath.Core });
            progress.evolutionChoices.Add(new SaveWeaponEvolutionChoiceData { rank = 5, optionId = "movement-poison" });
            progress.specialUpgrades.Add(new SaveWeaponSpecialUpgradeData { rank = 5, purchaseCount = 1 });
            var profile = WeaponEvolutionRuntimeResolver.Resolve(weapon, progress);
            Assert.That(profile.ToxicMovementDamagePerSecond, Is.Zero, "no leftover legacy movement damage before the owner defines it");
            Assert.That(profile.ToxicArmorWeakenPercent, Is.Zero);
        }

        private static Harness CreateRailHarness(SaveWeaponProgressData progress = null,
            Vector2? secondOpponent = null)
        {
            var rail = CreateWeapon("weapon.rail-rifle", WeaponRole.DirectProjectile, damage: 52, impactRadius: 0.35f,
                ammo: 2, gravityScale: 0f, timeoutSeconds: 5f);
            return CreateHarness(rail, playerWeaponProgress: progress, secondOpponentPosition: secondOpponent);
        }

        private static SaveWeaponProgressData CreateRailProgress(int pierceSteps)
        {
            var progress = new SaveWeaponProgressData { weaponId = "weapon.rail-rifle", rank = 5 + pierceSteps };
            progress.EnsureDefaults();
            for (var rank = 2; rank <= 5; rank++)
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData
                    { rank = rank, path = (int)(rank % 2 == 0 ? WeaponUpgradePath.Core : WeaponUpgradePath.Loadout) });
            progress.evolutionChoices.Add(new SaveWeaponEvolutionChoiceData { rank = 5, optionId = "terrain-pierce" });
            progress.specialUpgrades.Add(new SaveWeaponSpecialUpgradeData { rank = 5, purchaseCount = pierceSteps });
            return progress;
        }

        [Test]
        public void RailRifle_PassesThroughEveryDroidOnTheLineAndHurtsEachOnce()
        {
            var harness = CreateRailHarness(secondOpponent: new Vector2(5f, 0f));
            var first = harness.State.GetUnit("opponent.test.01");
            var second = harness.State.GetUnit("opponent.test.02");
            var firstStart = first.Health;
            var secondStart = second.Health;
            var hits = new Dictionary<string, int>();
            harness.Simulation.DamageApplied += (_, evt) =>
                hits[evt.TargetUnitId] = hits.TryGetValue(evt.TargetUnitId, out var n) ? n + 1 : 1;
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-2.4f, 0.1f), Vector2.right, 12f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 360, 1f / 120f);
            Assert.That(firstStart - first.Health, Is.EqualTo(52));
            Assert.That(secondStart - second.Health, Is.EqualTo(39), "the bullet kept flying; the next droid takes 75%");
            Assert.That(hits["opponent.test.01"], Is.EqualTo(1));
            Assert.That(hits["opponent.test.02"], Is.EqualTo(1));
            Assert.That(harness.State.GetUnit("player.test.01").Health, Is.EqualTo(100), "the shooter is untouched");
            Assert.That(harness.Simulation.ProjectilesInFlight, Is.Zero);
            TickMany(harness.Simulation, 3600, 1f / 120f); // the retreat window ends
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));
        }

        [Test]
        public void RailRifle_EachFollowingDroidTakesAQuarterOfTheBaseLessDownToAQuarter()
        {
            Assert.That(new[] { 1, 2, 3, 4, 5, 9 }.Select(BattleSimulation.ResolveRailPierceDamageFactor),
                Is.EqualTo(new[] { 1f, 0.75f, 0.5f, 0.25f, 0.25f, 0.25f }));
        }

        [Test]
        public void RailRifle_TunnelsANarrowChannelThroughGroundAndHitsTheDroidBehind()
        {
            var harness = CreateRailHarness();
            harness.Terrain.StampSolidRect(new Vector2(1f, 1f), new Vector2(1f, 4f)); // x 0.5..1.5, y -1..3
            var opponent = harness.State.GetUnit("opponent.test.01");
            var start = opponent.Health;
            Assert.That(harness.Terrain.Grid.IsSolidWorld(new Vector2(1f, 0.1f)), Is.True);
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-2.4f, 0.1f), Vector2.right, 12f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 360, 1f / 120f);
            Assert.That(harness.Terrain.Grid.IsSolidWorld(new Vector2(1f, 0.1f)), Is.False, "channel carved");
            Assert.That(harness.Terrain.Grid.IsSolidWorld(new Vector2(1f, 1.6f)), Is.True, "the channel is narrow");
            Assert.That(start - opponent.Health, Is.EqualTo(52), "reached the droid behind the wall");
        }

        [Test]
        public void RailRifle_StopsWhenThePenetrationBudgetIsSpentAndEachPierceStepAddsTenPercent()
        {
            float TunnelEnd(SaveWeaponProgressData progress)
            {
                var harness = CreateRailHarness(progress);
                // A long slab above the droids so only the ground budget matters (speed 6 u/s, budget 1 s).
                harness.Terrain.StampSolidRect(new Vector2(4.5f, 2f), new Vector2(11f, 1f)); // x -1..10, y 1.5..2.5
                Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-1.4f, 2f), Vector2.right, 6f, true)).Outcome,
                    Is.EqualTo(BattleFireOutcome.Fired));
                TickMany(harness.Simulation, 600, 1f / 120f);
                Assert.That(harness.Simulation.ProjectilesInFlight, Is.Zero);
                var x = -1f;
                while (x < 10f && !harness.Terrain.Grid.IsSolidWorld(new Vector2(x, 2f))) x += 0.05f;
                return x;
            }

            var baseEnd = TunnelEnd(null);
            var steppedEnd = TunnelEnd(CreateRailProgress(4));
            // Owner decision 2026-10-09: the budget is the drill rocket's ground distance at 2 x V0, i.e. 0.25 s.
            Assert.That(baseEnd, Is.EqualTo(0.5f).Within(0.3f), "1.5 units of ground at 6 u/s for a quarter second");
            Assert.That(steppedEnd - baseEnd, Is.EqualTo(0.6f).Within(0.3f), "four steps add 40% of the budget");
        }

        [Test]
        public void RailRifle_FeatureIsFourPaidStepsAndSurvivesJson()
        {
            const string id = "weapon.rail-rifle";
            var save = SaveData.CreateNew();
            save.inventory.unlockedWeaponIds.Add(id);
            var economy = new Game.Economy.EconomyService(save);
            economy.Grant(new Game.Data.Progression.ProgressionReward(900000, 900000, 10000, "test"), "test",
                string.Empty, System.Guid.NewGuid().ToString());
            var progress = save.inventory.GetOrCreateWeaponProgress(id);
            progress.blueprints = 10000;
            var service = new Game.Progression.WeaponUpgradeService(save, economy);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Aim).Applied, Is.False, "no Aim steps");
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Radius).Applied, Is.False, "no Radius steps");
            for (var i = 0; i < 2; i++) Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.True);
            for (var i = 0; i < 2; i++) Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Loadout).Applied, Is.True);
            for (var i = 0; i < 4; i++)
                Assert.That(service.TryPurchaseEvolution(id, 5, "terrain-pierce").Applied, Is.True, $"step {i + 1}");
            Assert.That(service.TryPurchaseEvolution(id, 5, "terrain-pierce").Applied, Is.False, "only four steps");
            for (var i = 0; i < 2; i++) Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.True);
            for (var i = 0; i < 2; i++) Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Loadout).Applied, Is.True);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.False, "core limit is four");

            var restored = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save));
            restored.EnsureDefaults();
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id);
            Assert.That(WeaponEvolutionRuntimeResolver.Resolve(weapon, restored.inventory.GetOrCreateWeaponProgress(id))
                .RailPierceSteps, Is.EqualTo(4));
            Assert.That(weapon.MinPower, Is.EqualTo(2f * PrototypeWeaponLibrary.SharedProjectileSpeed), "twice the shared speed");
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/blaster_shot"), Is.Not.Null);
        }

        private static SaveWeaponProgressData CreateTeleportProgress(bool earlyTrigger)
        {
            var progress = new SaveWeaponProgressData { weaponId = "weapon.teleport", rank = earlyTrigger ? 11 : 6 };
            progress.EnsureDefaults();
            var last = earlyTrigger ? 10 : 5;
            for (var rank = 2; rank <= last; rank++)
            {
                if (rank == 6) continue; // rank six is the paid instant_touch step
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData
                    { rank = rank, path = (int)(rank % 2 == 0 ? WeaponUpgradePath.Aim : WeaponUpgradePath.Loadout) });
            }
            progress.evolutionChoices.Add(new SaveWeaponEvolutionChoiceData { rank = 5, optionId = "instant-touch" });
            progress.specialUpgrades.Add(new SaveWeaponSpecialUpgradeData { rank = 5, purchaseCount = 1 });
            if (earlyTrigger)
            {
                progress.evolutionChoices.Add(new SaveWeaponEvolutionChoiceData { rank = 10, optionId = "early-trigger" });
                progress.specialUpgrades.Add(new SaveWeaponSpecialUpgradeData { rank = 10, purchaseCount = 1 });
            }
            return progress;
        }

        private static Harness CreateTeleportHarness(SaveWeaponProgressData progress, float gravity = 1f)
        {
            var sphere = CreateWeapon("weapon.teleport", WeaponRole.MovementTool, damage: 0, impactRadius: 2.5f,
                ammo: 2, gravityScale: gravity, timeoutSeconds: 8f);
            return CreateHarness(sphere, playerWeaponProgress: progress);
        }

        [Test]
        public void TeleportSphere_BaseBouncesOnFirstContactWhileInstantTouchTeleportsAtOnce()
        {
            var baseHarness = CreateTeleportHarness(null);
            Assert.That(baseHarness.Simulation.TryFire(new AimState(new Vector2(-3f, 1.5f), Vector2.down, 12f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(baseHarness.Simulation, 30, 1f / 120f);
            Assert.That(baseHarness.Simulation.ProjectilesInFlight, Is.EqualTo(1), "base sphere bounces on");

            var harness = CreateTeleportHarness(CreateTeleportProgress(false));
            var owner = harness.State.GetUnit("player.test.01");
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(1.5f, 1.5f), Vector2.down, 12f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 30, 1f / 120f);
            Assert.That(harness.Simulation.ProjectilesInFlight, Is.Zero, "first contact consumed the sphere");
            Assert.That(owner.Position.x, Is.EqualTo(1.5f).Within(0.4f));
            Assert.That(harness.Terrain.Grid.IsSolidWorld(owner.Position), Is.False);
        }

        [Test]
        public void TeleportSphere_InstantTouchOnACeilingLeavesTheDroidOnTheFreeSideAndItFalls()
        {
            var harness = CreateTeleportHarness(CreateTeleportProgress(false));
            harness.Terrain.StampSolidRect(new Vector2(-3f, 3f), new Vector2(6f, 1f)); // underside at y = 2.5
            var owner = harness.State.GetUnit("player.test.01");
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-3f, 1.4f), Vector2.up, 12f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 30, 1f / 120f);
            Assert.That(harness.Simulation.ProjectilesInFlight, Is.Zero);
            Assert.That(owner.Position.y, Is.GreaterThan(1.2f), "arrived at the ceiling contact");
            Assert.That(owner.Position.y, Is.LessThan(2.5f), "free side below the ceiling, not on top");
            Assert.That(harness.Terrain.Grid.IsSolidWorld(owner.Position + Vector2.up * 0.5f), Is.False);
            var startY = owner.Position.y;
            TickMany(harness.Simulation, 360, 1f / 120f);
            Assert.That(owner.Position.y, Is.LessThan(startY - 0.5f), "unsupported droid falls");
        }

        [Test]
        public void TeleportSphere_InstantTouchOnAWallDoesNotJumpOntoTheObstacle()
        {
            var harness = CreateTeleportHarness(CreateTeleportProgress(false));
            harness.Terrain.StampSolidRect(new Vector2(0.5f, 1f), new Vector2(1f, 4f)); // x 0..1, y -1..3
            var owner = harness.State.GetUnit("player.test.01");
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-3f, 0.5f), Vector2.right, 12f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 60, 1f / 120f);
            Assert.That(owner.Position.x, Is.LessThan(0.1f), "free side of the wall");
            Assert.That(owner.Position.x, Is.GreaterThan(-1.2f));
            Assert.That(owner.Position.y, Is.LessThan(2f), "not carried to the top of the obstacle");
            Assert.That(harness.Terrain.Grid.IsSolidWorld(owner.Position), Is.False);
        }

        [Test]
        public void TeleportSphere_EarlyTriggerSecondPressTeleportsToTheCurrentSpherePointWithoutASecondCharge()
        {
            var harness = CreateTeleportHarness(CreateTeleportProgress(true), gravity: 0f);
            var owner = harness.State.GetUnit("player.test.01");
            var aim = new AimState(new Vector2(-3f, 2.5f), Vector2.right, 12f, true);
            Assert.That(harness.Simulation.CanTriggerTeleportEarly(), Is.False);
            Assert.That(harness.Simulation.TryFire(aim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 30, 1f / 120f);
            Assert.That(harness.Simulation.CanTriggerTeleportEarly(), Is.True);
            var spherePoint = harness.Simulation.Projectiles[0].Position;
            var ammoBefore = harness.Simulation.ActiveInventory.GetSelectedRemainingAmmo();

            Assert.That(harness.Simulation.TryFire(aim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            Assert.That(Vector2.Distance(owner.Position, spherePoint), Is.LessThan(0.05f));
            Assert.That(harness.Simulation.ProjectilesInFlight, Is.Zero);
            Assert.That(harness.Simulation.CanTriggerTeleportEarly(), Is.False);
            Assert.That(harness.Simulation.ActiveInventory.GetSelectedRemainingAmmo(), Is.EqualTo(ammoBefore));
            TickMany(harness.Simulation, 600, 1f / 120f);
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));
            Assert.That(harness.State.Turn.ActionSpent, Is.False);
            Assert.That(harness.Simulation.IsPlayerRetreatActive, Is.False);
        }

        [Test]
        public void TeleportSphere_WithoutTheEarlyTriggerSecondPressIsBlockedAndContactStillWorks()
        {
            var harness = CreateTeleportHarness(CreateTeleportProgress(false), gravity: 0f);
            var aim = new AimState(new Vector2(-3f, 2.5f), Vector2.right, 12f, true);
            Assert.That(harness.Simulation.TryFire(aim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 30, 1f / 120f);
            Assert.That(harness.Simulation.CanTriggerTeleportEarly(), Is.False);
            Assert.That(harness.Simulation.TryFire(aim).Outcome, Is.EqualTo(BattleFireOutcome.Blocked));
            Assert.That(harness.Simulation.ProjectilesInFlight, Is.EqualTo(1));
        }

        [Test]
        public void TeleportSphere_FeaturesAreBoughtThroughThePaidServiceKeepTheSphereBodyAndSurviveJson()
        {
            const string id = "weapon.teleport";
            var save = SaveData.CreateNew();
            save.inventory.unlockedWeaponIds.Add(id);
            var economy = new Game.Economy.EconomyService(save);
            economy.Grant(new Game.Data.Progression.ProgressionReward(300000, 100000, 10000, "test"), "test",
                string.Empty, System.Guid.NewGuid().ToString());
            var progress = save.inventory.GetOrCreateWeaponProgress(id);
            progress.blueprints = 10000;
            var service = new Game.Progression.WeaponUpgradeService(save, economy);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.False, "no Core steps");
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Radius).Applied, Is.False, "no Radius steps");
            Assert.That(service.TryPurchaseEvolution(id, 5, "instant-touch").Applied, Is.False, "needs rank five");
            for (var i = 0; i < 2; i++) Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Aim).Applied, Is.True);
            for (var i = 0; i < 2; i++) Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Loadout).Applied, Is.True);
            Assert.That(service.TryPurchaseEvolution(id, 10, "early-trigger").Applied, Is.False, "needs rank ten");
            Assert.That(service.TryPurchaseEvolution(id, 5, "instant-touch").Applied, Is.True);
            Assert.That(service.TryPurchaseEvolution(id, 5, "instant-touch").Applied, Is.False, "one step only");
            for (var i = 0; i < 2; i++) Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Aim).Applied, Is.True);
            for (var i = 0; i < 2; i++) Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Loadout).Applied, Is.True);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Aim).Applied, Is.False, "aim limit is four");
            var early = service.TryPurchaseEvolution(id, 10, "early-trigger");
            Assert.That(early.Applied, Is.True, $"rank={progress.rank} result={early.Rank} level={early.RequiredCommanderLevel} credits={early.Cost.Credits} bp={early.Cost.Blueprints} have={save.economy.softCurrency}/{progress.blueprints}");

            var restored = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save));
            restored.EnsureDefaults();
            var restoredProgress = restored.inventory.GetOrCreateWeaponProgress(id);
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id);
            var profile = WeaponEvolutionRuntimeResolver.Resolve(weapon, restoredProgress);
            Assert.That(profile.TeleportInstantTouch, Is.True);
            Assert.That(profile.TeleportEarlyTrigger, Is.True);
            Assert.That(profile.TeleportExchangesEnemy, Is.False, "no legacy exchange behaviour");

            WeaponProgressionCatalog.TryGet(id, out var definition);
            Assert.That(WeaponEvolutionIconResolver.ResolveCurrentIconResource(weapon.IconId, definition, restoredProgress),
                Is.EqualTo("UI/Weapons/teleport"));
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/teleport"), Is.Not.Null);
        }

        [Test]
        public void SwapJump_WithoutNearbyEnemy_RepositionsOwnerOnly()
        {
            var swapJump = CreateWeapon(
                "weapon.swap-jump",
                WeaponRole.MovementTool,
                damage: 0,
                gravityScale: 0f,
                timeoutSeconds: 0.15f);
            var harness = CreateHarness(swapJump);
            var player = harness.State.GetUnit("player.test.01");
            var opponent = harness.State.GetUnit("opponent.test.01");
            var origin = player.Position;
            var opponentOrigin = opponent.Position;

            Assert.That(harness.Simulation.TryFire(new AimState(
                origin, Vector2.right, 8f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 120, 1f / 120f);

            Assert.That(player.Position.x, Is.GreaterThan(origin.x + 0.4f));
            Assert.That(opponent.Position, Is.EqualTo(opponentOrigin));
        }

        [Test]
        public void SwapJump_ExchangesClosestEnemyUsingThrowOrigin()
        {
            var swapJump = CreateWeapon(
                "weapon.swap-jump",
                WeaponRole.MovementTool,
                damage: 0,
                gravityScale: 0f,
                timeoutSeconds: 0.15f);
            var harness = CreateHarness(swapJump, secondOpponentPosition: new Vector2(-0.8f, 0f));
            var player = harness.State.GetUnit("player.test.01");
            var opponent = harness.State.GetUnit("opponent.test.01");
            var fartherOpponent = harness.State.GetUnit("opponent.test.02");
            var fartherOrigin = fartherOpponent.Position;
            var origin = player.Position;
            var opponentNearLanding = new Vector2(-1.5f, 0f);
            opponent.MoveTo(opponentNearLanding);
            harness.Motors[opponent.UnitId].Teleport(opponentNearLanding);
            var sphereLanding = default(Vector2?);
            harness.Simulation.ProjectileExploded += (id, impact) =>
            {
                if (impact.OwnerUnitId == player.UnitId)
                {
                    sphereLanding = impact.Point;
                }
            };

            Assert.That(harness.Simulation.TryFire(new AimState(
                origin, Vector2.right, 8f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            var ownerPositionAfterThrow = new Vector2(-4f, 0f);
            player.MoveTo(ownerPositionAfterThrow);
            harness.Motors[player.UnitId].Teleport(ownerPositionAfterThrow);
            TickMany(harness.Simulation, 120, 1f / 120f);

            Assert.That(sphereLanding.HasValue, Is.True);
            Assert.That(player.Position.x, Is.EqualTo(sphereLanding.Value.x).Within(0.05f),
                "the owner must arrive at the sphere, not at the enemy's old position");
            Assert.That(player.Position.x, Is.GreaterThan(origin.x + 0.4f));
            Assert.That(opponent.Position.x, Is.EqualTo(origin.x).Within(0.05f));
            Assert.That(opponent.Position.y, Is.EqualTo(origin.y).Within(0.05f));
            Assert.That(fartherOpponent.Position, Is.EqualTo(fartherOrigin),
                "the farther enemy inside the exchange radius must stay in place");
        }

        [TestCase(-1.2f)]
        [TestCase(1.5f)]
        public void IonShotgun_EachContactDealsFullPelletDamageWithoutExplosion(float targetX)
        {
            var shotgun = System.Array.Find(PrototypeWeaponLibrary.CreateAll(),
                weapon => weapon.WeaponId == "weapon.ion-shotgun");
            var harness = CreateHarness(shotgun);
            var target = harness.State.GetUnit("opponent.test.01");
            target.MoveTo(new Vector2(targetX, 0f));
            harness.Motors[target.UnitId].Teleport(target.Position);
            var pelletHits = 0;
            var craterCount = 0;
            harness.Simulation.DamageApplied += (_, damage) =>
            {
                if (damage.TargetUnitId == target.UnitId)
                {
                    pelletHits++;
                }
            };
            harness.Simulation.TerrainCraterApplied += (_, _, _) => craterCount++;

            Assert.That(harness.Simulation.TryFire(new AimState(
                new Vector2(-3f, 0f), Vector2.right, 8f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.AimRequired));
            Assert.That(harness.Simulation.TryFire(new AimState(
                new Vector2(-3f, 0f), Vector2.right, 8f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            Assert.That(harness.Simulation.Projectiles, Has.Count.EqualTo(5));
            var spawnedDamage = 0;
            foreach (var pellet in harness.Simulation.Projectiles)
            {
                spawnedDamage += pellet.Definition.Damage;
            }
            Assert.That(spawnedDamage, Is.EqualTo(shotgun.Damage));

            TickMany(harness.Simulation, 240, 1f / 120f);

            Assert.That(target.Health, Is.EqualTo(target.MaxHealth - shotgun.Damage));
            Assert.That(pelletHits, Is.EqualTo(5));
            Assert.That(craterCount, Is.Zero);
        }

        [TestCase(0, 0.1f)]
        [TestCase(4, 0.132f)]
        public void IonShotgun_RadiusPurchasesExpandPelletContactWithoutChangingPelletCount(
            int purchases, float expectedRadius)
        {
            var shotgun = System.Array.Find(PrototypeWeaponLibrary.CreateAll(),
                weapon => weapon.WeaponId == "weapon.ion-shotgun");
            var progress = new SaveWeaponProgressData
            {
                weaponId = shotgun.WeaponId,
                rank = 1 + purchases,
                upgradeChoices = new List<SaveWeaponUpgradeChoiceData>()
            };
            for (var rank = 2; rank <= progress.rank; rank++)
            {
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData
                {
                    rank = rank,
                    path = (int)WeaponUpgradePath.Radius
                });
            }

            var harness = CreateHarness(shotgun, playerWeaponProgress: progress);
            Assert.That(harness.Simulation.TryFire(new AimState(
                new Vector2(-3f, 0f), Vector2.right, 8f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            Assert.That(harness.Simulation.Projectiles, Has.Count.EqualTo(5));
            foreach (var pellet in harness.Simulation.Projectiles)
            {
                Assert.That(pellet.Definition.Radius, Is.EqualTo(expectedRadius).Within(0.0001f));
            }
            Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(shotgun, null,
                progress, WeaponUpgradePath.Radius), Is.EqualTo(expectedRadius).Within(0.0001f));
        }

        [TestCase(0, 38)]
        [TestCase(4, 380)]
        public void IonShotgun_CorePurchasesIncreaseTheFivePelletsTotalDamage(
            int purchases, int expectedDamage)
        {
            var shotgun = System.Array.Find(PrototypeWeaponLibrary.CreateAll(),
                weapon => weapon.WeaponId == "weapon.ion-shotgun");
            var progress = new SaveWeaponProgressData
            {
                weaponId = shotgun.WeaponId,
                rank = 1 + purchases,
                upgradeChoices = new List<SaveWeaponUpgradeChoiceData>()
            };
            for (var rank = 2; rank <= progress.rank; rank++)
            {
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData
                {
                    rank = rank,
                    path = (int)WeaponUpgradePath.Core
                });
            }

            var harness = CreateHarness(shotgun, playerWeaponProgress: progress);
            Assert.That(harness.Simulation.TryFire(new AimState(
                new Vector2(-3f, 0f), Vector2.right, 8f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            Assert.That(harness.Simulation.Projectiles, Has.Count.EqualTo(5));
            var totalDamage = 0;
            foreach (var pellet in harness.Simulation.Projectiles)
            {
                totalDamage += pellet.Definition.Damage;
            }

            Assert.That(totalDamage, Is.EqualTo(expectedDamage));
            Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(shotgun, null,
                progress, WeaponUpgradePath.Core), Is.EqualTo(expectedDamage).Within(0.5f));
        }

        [TestCase(0, 0.2f)]
        [TestCase(4, 0.264f)]
        public void IonShotgun_TerrainContactCarvesCraterTwicePelletRadius(
            int purchases, float expectedCraterRadius)
        {
            var shotgun = System.Array.Find(PrototypeWeaponLibrary.CreateAll(),
                weapon => weapon.WeaponId == "weapon.ion-shotgun");
            var progress = new SaveWeaponProgressData
            {
                weaponId = shotgun.WeaponId,
                rank = 1 + purchases,
                upgradeChoices = new List<SaveWeaponUpgradeChoiceData>()
            };
            for (var rank = 2; rank <= progress.rank; rank++)
            {
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData
                {
                    rank = rank,
                    path = (int)WeaponUpgradePath.Radius
                });
            }

            var harness = CreateHarness(shotgun, playerWeaponProgress: progress);
            var target = harness.State.GetUnit("opponent.test.01");
            var targetHealth = target.Health;
            var craterRadii = new List<float>();
            harness.Simulation.TerrainCraterApplied += (_, _, radius) => craterRadii.Add(radius);

            Assert.That(harness.Simulation.TryFire(new AimState(
                new Vector2(-3f, 0f), Vector2.down, 8f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 240, 1f / 120f);

            Assert.That(craterRadii, Is.Not.Empty);
            foreach (var radius in craterRadii)
            {
                Assert.That(radius, Is.EqualTo(expectedCraterRadius).Within(0.0001f));
            }
            Assert.That(target.Health, Is.EqualTo(targetHealth));
        }

        [TestCase("weapon.granata")]
        [TestCase("weapon.cryo-grenade")]
        public void RollingGrenade_WaitsThreeSecondsFromFirstTerrainContact(string weaponId)
        {
            const float step = 1f / 120f;
            var grenade = CreateWeapon(weaponId, gravityScale: 1.1f, timeoutSeconds: .25f);
            var harness = CreateHarness(grenade);
            float contact = -1f, blast = -1f, elapsed = 0f;
            harness.Simulation.ProjectileExploded += (_, _) => blast = elapsed;
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-3f, 2f), Vector2.up, 4f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            var round = harness.Simulation.Projectiles.Single();
            for (var tick = 1; tick < 1000 && blast < 0f; tick++)
            {
                elapsed = tick * step;
                harness.Simulation.Tick(step);
                if (contact < 0f && (round.BounceCount > 0 || round.IsRestingFuse)) contact = elapsed;
            }
            Assert.That(contact, Is.GreaterThan(.25f), "survives its initial flight");
            Assert.That(blast - contact, Is.EqualTo(3f).Within(2 * step));
            Assert.That(round.IsRestingFuse, Is.True);
            TickMany(harness.Simulation, 400, step);
            Assert.AreEqual(BattleTeamId.Opponent, harness.State.Turn.ActiveTeam);
        }

        [TestCase(0, 1.55f)]
        [TestCase(1, 1.705f)]
        [TestCase(4, 2.17f)]
        public void Grenade_RadiusPurchasesAffectTheActualBlast(int purchases, float expectedRadius)
        {
            var grenade = System.Array.Find(PrototypeWeaponLibrary.CreateAll(),
                weapon => weapon.WeaponId == "weapon.granata");
            var progress = new SaveWeaponProgressData
            {
                weaponId = grenade.WeaponId,
                rank = 1 + purchases,
                upgradeChoices = new List<SaveWeaponUpgradeChoiceData>()
            };
            for (var rank = 2; rank <= progress.rank; rank++)
            {
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData
                {
                    rank = rank,
                    path = (int)WeaponUpgradePath.Radius
                });
            }

            var harness = CreateHarness(grenade, playerWeaponProgress: progress);
            Assert.That(harness.Simulation.TryFire(new AimState(
                new Vector2(-3f, 0f), Vector2.right, 8f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.AimRequired));
            Assert.That(harness.Simulation.TryFire(new AimState(
                new Vector2(-3f, 0f), Vector2.right, 8f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            Assert.That(harness.Simulation.Projectiles, Has.Count.EqualTo(1));
            Assert.That(harness.Simulation.Projectiles[0].Definition.ImpactRadius,
                Is.EqualTo(expectedRadius).Within(0.0001f));
            Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(grenade,
                null, progress, WeaponUpgradePath.Radius),
                Is.EqualTo(expectedRadius).Within(0.0001f));
        }

        [Test]
        public void Grenade_TargetPullSteersTowardEnemyWithoutSelectingACloserAlly()
        {
            var grenade = CreateWeapon("weapon.granata", gravityScale: 1.1f);
            var progress = new SaveWeaponProgressData
            {
                weaponId = grenade.WeaponId,
                rank = 5,
                evolutionChoices = new List<SaveWeaponEvolutionChoiceData>
                {
                    new() { rank = 5, optionId = "target-pull" }
                }
            };
            var harness = CreateHarness(grenade, playerWeaponProgress: progress,
                secondPlayerPosition: new Vector2(-1.9f, 0.55f));
            var opponent = harness.State.GetUnit("opponent.test.01");
            opponent.MoveTo(new Vector2(-1.35f, 0.55f));
            harness.Motors[opponent.UnitId].Teleport(opponent.Position);

            Assert.That(harness.Simulation.TryFire(new AimState(
                new Vector2(-3f, 0f), Vector2.right, 8f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            var projectile = harness.Simulation.Projectiles[0];
            TickMany(harness.Simulation, 1, 1f / 120f);

            Assert.That(projectile.Velocity.x, Is.GreaterThan(0f),
                "seeking must keep the grenade heading toward the enemy, not the nearby ally");
            Assert.That(projectile.Velocity.y, Is.GreaterThan(-0.01f),
                "the purchased target pull should bend the throw toward the raised enemy");
        }

        [Test]
        public void Grenade_GravityPullAtRestAttractsAFreeProjectileBeforeDetonation()
        {
            var grenade = CreateWeapon("weapon.granata", gravityScale: 1.1f, timeoutSeconds: 3f);
            var progress = new SaveWeaponProgressData
            {
                weaponId = grenade.WeaponId,
                rank = 10,
                evolutionChoices = new List<SaveWeaponEvolutionChoiceData>
                {
                    new() { rank = 5, optionId = "target-pull" },
                    new() { rank = 10, optionId = "gravity-pull" }
                }
            };
            var harness = CreateHarness(grenade, playerWeaponProgress: progress);
            Assert.That(harness.Simulation.TryFire(new AimState(
                new Vector2(-3f, 0f), Vector2.down, 6f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            for (var i = 0; i < 600 && !harness.Simulation.Projectiles[0].IsRestingFuse; i++)
            {
                harness.Simulation.Tick(1f / 120f);
            }

            var restingGrenade = harness.Simulation.Projectiles[0];
            Assert.That(restingGrenade.IsRestingFuse, Is.True);
            var freeShot = ProjectileDefinition.CreateRuntime(
                "projectile.test.gravity-grenade-target", 0.1f, 0f, 3f, 0, 0.1f);
            harness.Simulation.Spawn(new ProjectileSpawnRequest(
                freeShot, "opponent.test.01", restingGrenade.Position + new Vector2(1f, 0.4f),
                Vector2.zero, 0.2f, Color.white));
            var target = harness.Simulation.Projectiles[1];
            TickMany(harness.Simulation, 2, 1f / 120f);

            Assert.That(target.Velocity.x, Is.LessThan(0f),
                "gravity pull should attract an unanchored physical shot while the fuse counts down");
            Assert.That(restingGrenade.IsRestingFuse, Is.True);
        }

        [Test]
        public void IncendiaryGrenade_ScattersDropsToBothSidesInShortArcs()
        {
            var grenade = CreateWeapon(
                "weapon.incendiary-grenade",
                impactRadius: 1.4f,
                gravityScale: 1.1f,
                timeoutSeconds: 3f);
            var harness = CreateHarness(grenade);
            var blobs = new List<FireBlobEvent>();
            harness.Simulation.FireBlobSpawned += blobs.Add;

            Assert.AreEqual(
                BattleFireOutcome.Fired,
                harness.Simulation.TryFire(new AimState(new Vector2(-3f, 0f), Vector2.down, 6f, true)).Outcome);
            TickMany(harness.Simulation, 600, 1f / 120f);

            Assert.AreEqual(18, blobs.Count);
            var offsets = blobs.Select(blob => blob.ImpactPoint.x - blob.Origin.x).OrderBy(x => x).ToArray();
            Assert.That(offsets.First(), Is.LessThan(-0.9f));
            Assert.That(offsets.Last(), Is.GreaterThan(0.9f));
            // Radial scattering leaves a central cluster and separate outer fires on both sides.
            Assert.That(offsets.Count(x => Mathf.Abs(x) < 0.50f), Is.GreaterThanOrEqualTo(4));
            Assert.That(offsets.Count(x => x > 0.90f), Is.GreaterThanOrEqualTo(2));
            Assert.That(offsets.Count(x => x < -0.90f), Is.GreaterThanOrEqualTo(2));
            for (var i = 0; i < offsets.Length / 2; i++)
                Assert.That(offsets[i] + offsets[offsets.Length - 1 - i], Is.EqualTo(0f).Within(0.08f));
            Assert.That(blobs.Any(blob => blob.InitialVelocity.y > 0f), Is.True);
            Assert.That(blobs.Any(blob => blob.InitialVelocity.y < 0f), Is.True);
            Assert.That(blobs.Max(blob => blob.TravelSeconds), Is.LessThan(1.2f));
        }

        [Test]
        public void Mine_IsThrownBeforeItBecomesDeployed()
        {
            var mine = CreateWeapon(
                "weapon.mine",
                damage: 54,
                ammo: 1,
                gravityScale: 1.05f,
                timeoutSeconds: 8f);
            var harness = CreateHarness(mine);
            SettleUnits(harness);
            var deployed = false;
            harness.Simulation.MineDeployed += value => deployed = true;

            Assert.AreEqual(
                BattleFireOutcome.Fired,
                harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome);
            Assert.AreEqual(1, harness.Simulation.ProjectilesInFlight);
            Assert.IsFalse(deployed);

            for (var i = 0; i < 360 && !deployed; i++)
            {
                harness.Simulation.Tick(1f / 120f);
            }

            Assert.IsTrue(deployed);
            Assert.AreEqual(0, harness.Simulation.ProjectilesInFlight);
            Assert.AreEqual(BattleTeamId.Player, harness.State.Turn.ActiveTeam);
        }

        [Test]
        public void Fpv_HoversWithoutInput_AndMovesOnlyWhileDirected()
        {
            var fpv = CreateWeapon(
                "weapon.fpv-drone",
                WeaponRole.DirectProjectile,
                damage: 58,
                ammo: 1,
                gravityScale: 0f,
                timeoutSeconds: 8f);
            var harness = CreateHarness(fpv);

            Assert.IsFalse(BattleSimulation.RequiresAim(fpv));
            Assert.AreEqual(
                BattleFireOutcome.Fired,
                harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome);
            Assert.IsTrue(harness.Simulation.HasActiveControlledProjectile);
            var spawnPoint = harness.Simulation.Projectiles[0].Position;

            TickMany(harness.Simulation, 30, 1f / 120f);
            Assert.That(harness.Simulation.Projectiles[0].Position, Is.EqualTo(spawnPoint));

            harness.Simulation.SetControlledProjectileInput(Vector2.up);
            TickMany(harness.Simulation, 10, 1f / 120f);
            var movedPoint = harness.Simulation.Projectiles[0].Position;
            Assert.Greater(movedPoint.y, spawnPoint.y + 1f);

            harness.Simulation.SetControlledProjectileInput(Vector2.zero);
            TickMany(harness.Simulation, 10, 1f / 120f);
            Assert.That(harness.Simulation.Projectiles[0].Position, Is.EqualTo(movedPoint));
        }

        [Test]
        public void DrillRocket_CarriesRemainingDrillTimeBetweenTerrainSections()
        {
            var drillRocket = CreateWeapon(
                "weapon.bur-rocket",
                gravityScale: 0f,
                timeoutSeconds: 8f);
            var harness = CreateHarness(drillRocket);
            harness.Terrain.StampSolidRect(new Vector2(-0.75f, 4f), new Vector2(0.5f, 1.5f));
            harness.Terrain.StampSolidRect(new Vector2(5.25f, 4f), new Vector2(9.5f, 1.5f));

            // A 6 m/s shot: the half-second drill budget survives the thin first section and genuinely runs out
            // inside the long second one instead of the rocket tunnelling through.
            var result = harness.Simulation.TryFire(new AimState(new Vector2(-3f, 4f), Vector2.right, 6f, true));
            Assert.AreEqual(BattleFireOutcome.Fired, result.Outcome);
            Assert.That(
                harness.Simulation.Projectiles[0].TerrainDrillTimeRemaining,
                Is.EqualTo(0.5f).Within(0.0001f));

            TickMany(harness.Simulation, 60, 1f / 120f);
            Assert.AreEqual(1, harness.Simulation.ProjectilesInFlight, "the rocket exits the first terrain section without exploding");
            Assert.That(harness.Simulation.Projectiles[0].Velocity.magnitude, Is.EqualTo(6f).Within(0.01f));
            Assert.Less(harness.Simulation.Projectiles[0].TerrainDrillTimeRemaining, 0.5f);
            Assert.Greater(harness.Simulation.Projectiles[0].TerrainDrillTimeRemaining, 0f);

            TickMany(harness.Simulation, 600, 1f / 120f);
            Assert.AreEqual(0, harness.Simulation.ProjectilesInFlight, "the rocket explodes after consuming half a cumulative second inside terrain");
        }

        [TestCase(TerrainMaterial.Soil)]
        [TestCase(TerrainMaterial.LightMetal)]
        [TestCase(TerrainMaterial.Titanium)]
        public void CanonicalDrillRocket_UsesSharedShotAndDrillsEveryTerrain(TerrainMaterial material)
        {
            var rocket = System.Array.Find(PrototypeWeaponLibrary.CreateAll(),
                weapon => weapon.WeaponId == "weapon.bur-rocket");
            var harness = CreateHarness(rocket);
            harness.Terrain.StampSolidRect(new Vector2(-0.75f, 4f),
                new Vector2(0.5f, 1.5f), material);

            Assert.That(harness.Simulation.TryFire(new AimState(
                new Vector2(-3f, 4f), Vector2.right, PrototypeWeaponLibrary.SharedProjectileSpeed, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            var projectile = harness.Simulation.Projectiles[0];
            Assert.That(projectile.Velocity.magnitude,
                Is.EqualTo(PrototypeWeaponLibrary.SharedProjectileSpeed).Within(0.001f));
            Assert.That(projectile.Definition.ImpactRadius,
                Is.EqualTo(PrototypeWeaponLibrary.SharedExplosionRadius).Within(0.001f));
            Assert.That(projectile.TerrainDrillPenetration, Is.EqualTo(TerrainMaterial.Titanium));
            TickMany(harness.Simulation, 50, 1f / 120f);
            Assert.That(projectile.Position.x, Is.GreaterThan(-0.4f));
            Assert.That(harness.Terrain.Grid.IsSolidWorld(new Vector2(-0.75f, 4f)), Is.False);
        }

        [TestCase(0, 0.5f)]
        [TestCase(1, 0.55f)]
        [TestCase(4, 0.7f)]
        public void CanonicalDrillRocket_RadiusPurchasesExtendGroundTimeOnly(int purchases, float expectedSeconds)
        {
            var rocket = System.Array.Find(PrototypeWeaponLibrary.CreateAll(),
                weapon => weapon.WeaponId == "weapon.bur-rocket");
            var progress = PurchasedBaseStats(rocket.WeaponId, 0, purchases);
            var harness = CreateHarness(rocket, playerWeaponProgress: progress);

            Assert.That(harness.Simulation.TryFire(new AimState(
                new Vector2(-3f, 4f), Vector2.right, 99f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            var projectile = harness.Simulation.Projectiles[0];
            Assert.That(projectile.TerrainDrillTimeRemaining,
                Is.EqualTo(expectedSeconds).Within(0.001f));
            Assert.That(projectile.Definition.ImpactRadius,
                Is.EqualTo(PrototypeWeaponLibrary.SharedExplosionRadius).Within(0.001f));
            Assert.That(WeaponProgressionCatalog.TryGet(rocket.WeaponId, out var progression), Is.True);
            Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(rocket,
                progression, progress, WeaponUpgradePath.Radius),
                Is.EqualTo(expectedSeconds).Within(0.001f));
            TickMany(harness.Simulation, 30, 1f / 120f);
            Assert.That(projectile.TerrainDrillTimeRemaining,
                Is.EqualTo(expectedSeconds).Within(0.001f), "flight in air must not consume drilling range");
        }

        [Test]
        public void DrillRocket_PassesThroughLightMetalWithoutEvolution()
        {
            var drillRocket = CreateWeapon(
                "weapon.bur-rocket",
                gravityScale: 0f,
                timeoutSeconds: 8f);
            var harness = CreateHarness(drillRocket);
            harness.Terrain.StampSolidRect(
                new Vector2(-0.75f, 4f),
                new Vector2(0.5f, 1.5f),
                TerrainMaterial.LightMetal);

            Assert.AreEqual(
                BattleFireOutcome.Fired,
                harness.Simulation.TryFire(new AimState(new Vector2(-3f, 4f), Vector2.right, 3f, true)).Outcome);
            TickMany(harness.Simulation, 100, 1f / 120f);

            Assert.AreEqual(1, harness.Simulation.ProjectilesInFlight);
            Assert.Greater(harness.Simulation.Projectiles[0].Position.x, -0.5f);
            Assert.That(
                harness.Simulation.Projectiles[0].TerrainDrillPenetration,
                Is.EqualTo(TerrainMaterial.Titanium));
        }

        [TestCase(2)]
        [TestCase(3)]
        public void HomingMissile_BallisticEvolution_SplitsIntoConfiguredCharges(int chargeCount)
        {
            var missile = CreateWeapon(
                "weapon.missle",
                damage: 52,
                impactRadius: 1.4f,
                gravityScale: 1f,
                timeoutSeconds: 8f);
            var evolutions = new Dictionary<string, WeaponEvolutionProfile>
            {
                [missile.WeaponId] = new WeaponEvolutionProfile(
                    1,
                    0f,
                    1f,
                    missileSplitChargeCount: chargeCount)
            };
            var harness = CreateHarness(missile, playerWeaponEvolutions: evolutions);
            var clusterCharges = new List<SimProjectile>();
            harness.Simulation.ProjectileSpawned += projectile =>
            {
                if (projectile.Definition.ProjectileId.StartsWith(
                        "projectile.weapon.missle.cluster.",
                        System.StringComparison.Ordinal))
                {
                    clusterCharges.Add(projectile);
                }
            };

            Assert.AreEqual(
                BattleFireOutcome.Fired,
                harness.Simulation.TryFire(new AimState(new Vector2(-3f, 1f), Vector2.up, 10f, true)).Outcome);
            TickMany(harness.Simulation, 720, 1f / 120f);

            Assert.AreEqual(chargeCount, clusterCharges.Count);
            Assert.AreEqual(Mathf.CeilToInt(missile.Damage / (float)chargeCount), clusterCharges[0].Definition.Damage);
            Assert.That(
                clusterCharges[0].Definition.ImpactRadius,
                Is.EqualTo(missile.ImpactRadius * 0.58f).Within(0.001f));
        }

        private static Harness CreateHomingHarness(float gravity = 0.8f)
        {
            var missile = CreateWeapon("weapon.missle", WeaponRole.ArcingExplosive, damage: 52, impactRadius: 1.4f,
                ammo: 1, gravityScale: gravity, timeoutSeconds: 8f);
            return CreateHarness(missile);
        }

        [Test]
        public void HomingMissile_IsASingleUseRocketWithoutKitPurchases()
        {
            var harness = CreateHomingHarness();
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-3f, 0.5f), new Vector2(1f, 1f).normalized, 8f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            Assert.That(harness.Simulation.ActiveInventory.GetSelectedRemainingAmmo(), Is.Zero, "one use per battle");
            Assert.That(WeaponProgressionCatalog.TryGet("weapon.missle", out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 4, 4, 0, 4 }));
            Assert.That(definition.HasEvolutionOptions, Is.False);
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/missle_fly"), Is.Not.Null);
            Assert.That(Resources.Load<Texture2D>("UI/Generated/missle_tail_clean"), Is.Not.Null);
        }

        [Test]
        public void HomingMissile_KeepsSteeringToTheTargetWithBoundedTurnRateAndHurtsButDoesNotKillAHealthyDroid()
        {
            var harness = CreateHomingHarness();
            var opponent = harness.State.GetUnit("opponent.test.01");
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-3f, 0.5f), new Vector2(0.3f, 1f).normalized, 8f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            var projectile = harness.Simulation.Projectiles[0];
            var maxTurn = 0f;
            var time = 0f;
            var lastAngle = Mathf.Atan2(projectile.Velocity.y, projectile.Velocity.x) * Mathf.Rad2Deg;
            for (var i = 0; i < 900 && harness.Simulation.ProjectilesInFlight > 0; i++)
            {
                harness.Simulation.Tick(1f / 120f);
                time += 1f / 120f;
                if (harness.Simulation.ProjectilesInFlight == 0) break;
                var angle = Mathf.Atan2(projectile.Velocity.y, projectile.Velocity.x) * Mathf.Rad2Deg;
                if (time > 0.6f) maxTurn = Mathf.Max(maxTurn, Mathf.Abs(Mathf.DeltaAngle(lastAngle, angle)) * 120f);
                lastAngle = angle;
            }
            Assert.That(opponent.Health, Is.LessThan(opponent.MaxHealth), "it homed in on the target");
            Assert.That(opponent.IsDefeated, Is.False, "one direct blast does not kill a healthy equal droid");
            Assert.That(maxTurn, Is.LessThanOrEqualTo(160f), "no sharp turns");
        }

        [Test]
        public void HomingMissile_ClimbsSmoothlyOverAnObstacleOnItsWayToTheTarget()
        {
            var harness = CreateHomingHarness(gravity: 0f);
            harness.Terrain.StampSolidRect(new Vector2(0.5f, 0.5f), new Vector2(1f, 3f)); // x 0..1, y -1..2
            var opponent = harness.State.GetUnit("opponent.test.01");
            Assert.That(harness.Simulation.TryFire(new AimState(new Vector2(-7f, 0.4f), Vector2.right, 8f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 1500, 1f / 120f);
            Assert.That(harness.Terrain.Grid.IsSolidWorld(new Vector2(0.5f, 0.5f)), Is.True, "the wall was not blown away");
            Assert.That(opponent.Health, Is.LessThan(opponent.MaxHealth), "it flew over the wall and hit the droid");
        }

        [Test]
        public void HomingMissile_ManeuverEvolution_CreatesDetourAroundTerrainObstacle()
        {
            var missile = CreateWeapon(
                "weapon.missle",
                gravityScale: 0f,
                timeoutSeconds: 8f);
            var evolutions = new Dictionary<string, WeaponEvolutionProfile>
            {
                [missile.WeaponId] = new WeaponEvolutionProfile(
                    1,
                    0f,
                    1f,
                    missileObstacleBypassCount: 1)
            };
            var harness = CreateHarness(missile, playerWeaponEvolutions: evolutions);
            harness.Terrain.StampSolidRect(new Vector2(0f, 1f), new Vector2(1f, 4f));

            Assert.AreEqual(
                BattleFireOutcome.Fired,
                harness.Simulation.TryFire(new AimState(new Vector2(-3f, 0f), Vector2.up, 6f, true)).Outcome);
            TickMany(harness.Simulation, 70, 1f / 120f);

            Assert.AreEqual(1, harness.Simulation.ProjectilesInFlight);
            Assert.AreEqual(1, harness.Simulation.Projectiles[0].MissileObstacleBypassesRemaining,
                "the base rocket already has two bypasses; one has just been used");
            Assert.That(harness.Simulation.Projectiles[0].HasMissileWaypoint, Is.True);
        }

        [Test]
        public void ProjectileTimeout_ExplodesAndAdvancesTurn()
        {
            var weapon = CreateWeapon("weapon.test.timeout", gravityScale: 0f, timeoutSeconds: 0.12f);
            var harness = CreateHarness(weapon);

            var exploded = false;
            var advanced = false;
            harness.Simulation.ProjectileExploded += (projectileId, impact) => exploded = true;
            harness.Simulation.TurnAdvanced += (team, reason) => advanced = true;

            var result = harness.Simulation.TryFire(new AimState(new Vector2(-3f, 4f), Vector2.up, 6f, true));
            Assert.AreEqual(BattleFireOutcome.Fired, result.Outcome);

            for (var i = 0; i < 300 && !advanced; i++)
            {
                harness.Simulation.Tick(1f / 60f);
            }

            Assert.IsTrue(exploded, "projectile timeout resolves without a scene object");
            Assert.IsTrue(advanced, "timeout of the last projectile advances the turn (after the retreat window)");
            Assert.AreEqual(0, harness.Simulation.ProjectilesInFlight);
        }

        [Test]
        public void ProjectileIgnoresOwnerDuringLaunch()
        {
            var weapon = CreateWeapon("weapon.test.owner-skip", gravityScale: 0f);
            var harness = CreateHarness(weapon);

            var exploded = false;
            harness.Simulation.ProjectileExploded += (projectileId, impact) => exploded = true;

            var result = harness.Simulation.TryFire(new AimState(new Vector2(-3f, 0f), Vector2.right, 1f, true));
            Assert.AreEqual(BattleFireOutcome.Fired, result.Outcome);

            harness.Simulation.Tick(1f / 120f);

            Assert.IsFalse(exploded, "projectile does not collide with its owner at launch");
            Assert.AreEqual(1, harness.Simulation.ProjectilesInFlight);
        }

        [Test]
        public void ExplosionNearOwner_DamagesOwnerAtNormalStrength()
        {
            var weapon = CreateWeapon("weapon.test.self-damage", damage: 60, impactRadius: 2.5f, gravityScale: 0f);
            var harness = CreateHarness(weapon);
            var player = harness.State.GetUnit("player.test.01");

            var result = harness.Simulation.TryFire(new AimState(new Vector2(-3f, -0.85f), Vector2.down, 6f, true));
            Assert.AreEqual(BattleFireOutcome.Fired, result.Outcome);

            // Replay the same blast with another owner: radial falloff must be
            // identical, without an additional self-damage discount.
            var hostileHarness = CreateHarness(weapon);
            var projectile = harness.Simulation.Projectiles[0];
            hostileHarness.Simulation.Spawn(new ProjectileSpawnRequest(
                projectile.Definition, "opponent.test.01", projectile.Position,
                projectile.Velocity, 0.2f, Color.white));

            for (var i = 0; i < 120 && harness.Simulation.ProjectilesInFlight > 0; i++)
            {
                harness.Simulation.Tick(1f / 120f);
                hostileHarness.Simulation.Tick(1f / 120f);
            }

            Assert.Less(player.Health, player.MaxHealth);
            Assert.AreEqual(hostileHarness.State.GetUnit("player.test.01").Health, player.Health,
                "The same blast must deal equal damage whether the victim owns it or not.");
        }

        [Test]
        public void DrillLaser_DoesNotDamageOwner()
        {
            var drill = CreateWeapon("weapon.bur", WeaponRole.ShortRangeBurst, damage: 18, impactRadius: 0.7f, ammo: 1, gravityScale: 0f);
            var harness = CreateHarness(drill);
            var player = harness.State.GetUnit("player.test.01");
            var startHealth = player.Health;

            var result = harness.Simulation.TryFire(new AimState(player.Position, Vector2.right, 3f, true));
            Assert.AreEqual(BattleFireOutcome.Fired, result.Outcome);

            for (var i = 0; i < 420; i++)
            {
                harness.Simulation.Tick(1f / 120f);
            }

            Assert.AreEqual(startHealth, player.Health);
        }

        [TestCase(0, 4.875f)]
        [TestCase(1, 5.3625f)]
        [TestCase(4, 6.825f)]
        public void DrillLaser_RadiusPurchasesIncreaseBattleAndWorkshopRange(int purchases, float expectedRange)
        {
            var drill = CreateWeapon("weapon.bur", WeaponRole.ShortRangeBurst, ammo: -1, gravityScale: 0f);
            var progress = new SaveWeaponProgressData
            {
                weaponId = drill.WeaponId,
                rank = 1 + purchases,
                upgradeChoices = new List<SaveWeaponUpgradeChoiceData>()
            };
            for (var rank = 2; rank <= progress.rank; rank++)
            {
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData
                {
                    rank = rank,
                    path = (int)WeaponUpgradePath.Radius
                });
            }

            var harness = CreateHarness(drill, playerWeaponProgress: progress);
            var reportedRange = 0f;
            harness.Simulation.LinearWeaponEffectStarted += effect => reportedRange = effect.Range;

            Assert.That(harness.Simulation.TryFire(new AimState(
                new Vector2(-3f, 0f), Vector2.right, 3f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.AimRequired));

            Assert.That(
                harness.Simulation.TryFire(new AimState(new Vector2(-3f, 0f), Vector2.right, 3f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));

            Assert.That(reportedRange, Is.EqualTo(expectedRange).Within(0.0001f));
            Assert.That(harness.Simulation.ProjectilesInFlight, Is.Zero,
                "the drill laser is a beam and does not spawn a flying shell");
            Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(drill,
                null, progress, WeaponUpgradePath.Radius),
                Is.EqualTo(expectedRange).Within(0.0001f));
        }

        [TestCase(TerrainMaterial.Soil)]
        [TestCase(TerrainMaterial.LightMetal)]
        [TestCase(TerrainMaterial.Titanium)]
        public void DrillLaser_CarvesEveryDestructibleMaterial(TerrainMaterial material)
        {
            var drill = CreateWeapon("weapon.bur", WeaponRole.ShortRangeBurst, ammo: -1, gravityScale: 0f);
            var harness = CreateHarness(drill);
            var sample = new Vector2(-1.5f, 0f);
            harness.Terrain.StampSolidRect(sample, new Vector2(0.5f, 0.5f), material);
            Assert.That(harness.Terrain.Grid.IsSolidWorld(sample), Is.True);

            Assert.That(harness.Simulation.TryFire(new AimState(
                new Vector2(-3f, 0f), Vector2.right, 3f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 180, 1f / 120f);

            Assert.That(harness.Terrain.Grid.IsSolidWorld(sample), Is.False,
                $"the beam should carve {material} inside its range");
        }

        [Test]
        public void DrillLaser_StarterDefinitionHasUnlimitedAmmo()
        {
            var drill = System.Array.Find(PrototypeWeaponLibrary.CreateAll(),
                weapon => weapon.WeaponId == "weapon.bur");
            Assert.That(drill, Is.Not.Null);
            Assert.That(drill.HasLimitedAmmo, Is.False);
        }

        [Test]
        public void CommandScript_ReplaysWithMatchingHashes()
        {
            var first = RunDeterministicScript();
            var second = RunDeterministicScript();

            Assert.AreEqual(first.Count, second.Count);
            for (var i = 0; i < first.Count; i++)
            {
                Assert.AreEqual(first[i], second[i], $"hash mismatch after fixed tick {i}");
            }
        }

        [Test]
        public void SameTotalTickTime_WithDifferentChunks_ProducesSameFinalState()
        {
            var weapon = CreateWeapon("weapon.test.chunked", gravityScale: 0f);
            var fixedHarness = CreateHarness(weapon);
            var chunkedHarness = CreateHarness(weapon);

            fixedHarness.Simulation.Walk(1, 0f);
            TickMany(fixedHarness.Simulation, 60, 1f / 120f);
            fixedHarness.Simulation.Walk(0, 0f);
            fixedHarness.Simulation.TryStartJump(1);
            TickMany(fixedHarness.Simulation, 180, 1f / 120f);
            fixedHarness.Simulation.TryFire(new AimState(new Vector2(-3f, 0f), Vector2.right, 20f, true));
            TickMany(fixedHarness.Simulation, 120, 1f / 120f);

            chunkedHarness.Simulation.Walk(1, 0f);
            TickMany(chunkedHarness.Simulation, 30, 1f / 60f);
            chunkedHarness.Simulation.Walk(0, 0f);
            chunkedHarness.Simulation.TryStartJump(1);
            TickMany(chunkedHarness.Simulation, 90, 1f / 60f);
            chunkedHarness.Simulation.TryFire(new AimState(new Vector2(-3f, 0f), Vector2.right, 20f, true));
            TickMany(chunkedHarness.Simulation, 60, 1f / 60f);

            Assert.AreEqual(HashSimulation(fixedHarness.Simulation), HashSimulation(chunkedHarness.Simulation));
        }

        [Test]
        public void ToxicEvolutionResolver_ReturnsConfiguredArmorWeakenAndMovementDamageValues()
        {
            var weapon = CreateWeapon("weapon.toxic", WeaponRole.DirectProjectile, 30, 1.2f, gravityScale: 0f);

            var branchA5 = WeaponEvolutionRuntimeResolver.Resolve(weapon,
                new SaveWeaponProgressData { weaponId = weapon.WeaponId, rank = 5, branch = (int)WeaponUpgradeBranch.A });
            var branchA10 = WeaponEvolutionRuntimeResolver.Resolve(weapon,
                new SaveWeaponProgressData { weaponId = weapon.WeaponId, rank = 10, branch = (int)WeaponUpgradeBranch.A });
            var branchB5 = WeaponEvolutionRuntimeResolver.Resolve(weapon,
                new SaveWeaponProgressData { weaponId = weapon.WeaponId, rank = 5, branch = (int)WeaponUpgradeBranch.B });
            var branchB10 = WeaponEvolutionRuntimeResolver.Resolve(weapon,
                new SaveWeaponProgressData { weaponId = weapon.WeaponId, rank = 10, branch = (int)WeaponUpgradeBranch.B });

            Assert.Greater(branchA10.ToxicArmorWeakenPercent, branchA5.ToxicArmorWeakenPercent,
                "10A weakens armor more than 5A");
            Assert.GreaterOrEqual(branchA10.ToxicArmorWeakenTurns, branchA5.ToxicArmorWeakenTurns,
                "10A holds the armor weaken at least as long as 5A");
            Assert.Greater(branchB10.ToxicMovementDamagePerSecond, branchB5.ToxicMovementDamagePerSecond,
                "10B hits harder per second of movement than 5B");
            Assert.Greater(branchB10.ToxicDurationBonusTurns, branchB5.ToxicDurationBonusTurns,
                "10B keeps the poison active a turn longer than 5B");
            Assert.AreEqual(0, branchA5.ToxicMovementDamagePerSecond, "branch A does not add movement damage");
            Assert.AreEqual(0, branchB5.ToxicArmorWeakenPercent, "branch B does not weaken armor");
        }

        [Test]
        public void ToxicWeapon_AppliesTwoEndOfVictimTurnTicksEqualToTwentyPercentOfImpactDamage()
        {
            var weapon = CreateWeapon("weapon.toxic", WeaponRole.DirectProjectile, 30, 1.2f, gravityScale: 0f);
            var harness = CreateHarness(weapon);
            var opponent = harness.State.GetUnit("opponent.test.01");

            var exploded = false;
            var turnAdvanced = false;
            harness.Simulation.ProjectileExploded += (id, impact) => exploded = true;
            harness.Simulation.TurnAdvanced += (team, reason) => turnAdvanced = true;

            harness.Simulation.TryFire(new AimState(new Vector2(-3f, 0f), Vector2.right, 20f, true));
            for (var i = 0; i < 240 && !exploded; i++)
            {
                harness.Simulation.Tick(1f / 60f);
            }
            Assert.IsTrue(exploded, "the toxic projectile resolves inside the simulation");

            var healthAfterImpact = opponent.Health;
            var directDamage = opponent.MaxHealth - healthAfterImpact;
            var expectedTickDamage = Mathf.RoundToInt(directDamage * 0.2f);
            Assert.IsTrue(harness.Simulation.IsUnitPoisoned(opponent.UnitId));

            for (var i = 0; i < 420 && !turnAdvanced; i++)
            {
                harness.Simulation.Tick(1f / 60f);
            }

            Assert.IsTrue(turnAdvanced);
            Assert.AreEqual(BattleTeamId.Opponent, harness.State.Turn.ActiveTeam);
            Assert.AreEqual(healthAfterImpact, opponent.Health,
                "a toxic tick waits until the poisoned unit finishes its turn");

            harness.Simulation.EndActiveTurn();
            Assert.AreEqual(healthAfterImpact - expectedTickDamage, opponent.Health,
                "the first toxic tick is 20% of the direct impact damage");
            Assert.IsTrue(harness.Simulation.IsUnitPoisoned(opponent.UnitId));

            harness.Simulation.EndActiveTurn();
            harness.Simulation.EndActiveTurn();
            Assert.AreEqual(healthAfterImpact - expectedTickDamage * 2, opponent.Health,
                "the second and final toxic tick occurs at the end of the victim's following turn");
            Assert.IsFalse(harness.Simulation.IsUnitPoisoned(opponent.UnitId));
        }

        [Test]
        public void ToxicWeapon_StatusDurationStaysAtTwoVictimTurnsDespiteLegacyDurationEvolution()
        {
            var weapon = CreateWeapon("weapon.toxic", WeaponRole.DirectProjectile, 30, 1.2f, gravityScale: 0f);
            var evolutions = new Dictionary<string, WeaponEvolutionProfile>
            {
                [weapon.WeaponId] = new WeaponEvolutionProfile(1, 0f, 1f, toxicDurationBonusTurns: 3)
            };
            var harness = CreateHarness(weapon, playerWeaponEvolutions: evolutions);
            var opponent = harness.State.GetUnit("opponent.test.01");
            var exploded = false;
            harness.Simulation.ProjectileExploded += (id, impact) => exploded = true;

            harness.Simulation.TryFire(new AimState(new Vector2(-3f, 0f), Vector2.right, 20f, true));
            for (var i = 0; i < 240 && !exploded; i++)
            {
                harness.Simulation.Tick(1f / 60f);
            }

            Assert.IsTrue(exploded);
            for (var victimTurn = 0; victimTurn < 2; victimTurn++)
            {
                harness.Simulation.EndActiveTurn();
                harness.Simulation.EndActiveTurn();
            }

            Assert.IsFalse(harness.Simulation.IsUnitPoisoned(opponent.UnitId),
                "the elemental poison always expires after two completed turns of its victim");
        }

        /// <summary>
        /// A cannon developed with Aim purchases (they do not change the damage), the first feature, optional Loadout
        /// and Radius purchases and, when asked, the second feature.
        /// </summary>
        private static SaveWeaponProgressData CreateCannonProgress(string weaponId, string firstOption, int firstSteps,
            int radius = 0, string secondOption = null, int secondSteps = 0)
        {
            var progress = new SaveWeaponProgressData { weaponId = weaponId };
            progress.EnsureDefaults();
            var rank = 1;
            for (var i = 0; i < 4; i++)
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = ++rank, path = (int)WeaponUpgradePath.Aim });
            progress.evolutionChoices.Add(new SaveWeaponEvolutionChoiceData { rank = 5, optionId = firstOption });
            progress.specialUpgrades.Add(new SaveWeaponSpecialUpgradeData { rank = 5, purchaseCount = firstSteps });
            rank += firstSteps;
            var loadout = secondOption != null ? 2 : 0;
            for (var i = 0; i < loadout; i++)
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = ++rank, path = (int)WeaponUpgradePath.Loadout });
            for (var i = 0; i < radius; i++)
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = ++rank, path = (int)WeaponUpgradePath.Radius });
            if (secondOption != null)
            {
                Assert.That(rank, Is.GreaterThanOrEqualTo(10), "the second feature needs weapon rank 10");
                progress.evolutionChoices.Add(new SaveWeaponEvolutionChoiceData { rank = 10, optionId = secondOption });
                progress.specialUpgrades.Add(new SaveWeaponSpecialUpgradeData { rank = 10, purchaseCount = secondSteps });
                rank += secondSteps;
            }

            progress.rank = rank;
            return progress;
        }

        private static Harness CreateCannonHarness(string weaponId, SaveWeaponProgressData progress, int damage = 20,
            WeaponDefinition opponentWeapon = null, Vector2? ally = null)
        {
            var cannon = CreateWeapon(weaponId, WeaponRole.DirectProjectile, damage: damage, impactRadius: 2.5f,
                gravityScale: 0f, timeoutSeconds: 8f);
            return CreateHarness(cannon, opponentWeapon ?? CreateWeapon("weapon.impulse", damage: 10),
                playerWeaponProgress: progress, secondPlayerPosition: ally);
        }

        /// <summary>Ends turns until the opponent has finished the given number of its own turns.</summary>
        private static void EndOpponentTurns(Harness harness, int turns)
        {
            var done = 0;
            for (var i = 0; i < 20 && done < turns; i++)
            {
                var opponentTurn = harness.State.Turn.ActiveTeam == BattleTeamId.Opponent;
                harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
                if (opponentTurn) done++;
            }
        }

        private static void ToOpponentTurn(Harness harness)
        {
            for (var i = 0; i < 3 && harness.State.Turn.ActiveTeam != BattleTeamId.Opponent; i++)
                harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));
        }

        [Test]
        public void EmpCannon_TheAimJamLeavesTheVictimOnlyWeaponsWithoutAimingForItsOwnTurns()
        {
            var mine = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.mine");
            var harness = CreateCannonHarness("weapon.emp", CreateCannonProgress("weapon.emp", "aim-jam", 1));
            var enemy = harness.State.GetUnit("opponent.test.01");
            ThrowAtOpponent(harness);
            ToOpponentTurn(harness);
            Assert.That(harness.Simulation.IsUnitAimJammed(enemy.UnitId), Is.True);
            Assert.That(harness.Simulation.CanActiveUnitUseWeapon(harness.Simulation.ActiveInventory.Selected), Is.False,
                "an aimed weapon cannot be used");
            Assert.That(harness.Simulation.CanActiveUnitUseWeapon(mine), Is.True, "a weapon without aiming still can");
            Assert.That(harness.Simulation.TryFire(new AimState(enemy.Position, Vector2.left, 12f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Blocked));
            Assert.That(harness.Simulation.CanAcceptMovementInput(), Is.True, "the aim jam alone does not stop movement");
            EndOpponentTurns(harness, 1);
            ToOpponentTurn(harness);
            Assert.That(harness.Simulation.IsUnitAimJammed(enemy.UnitId), Is.False, "one own turn with the first step");
        }

        [Test]
        public void EmpCannon_TheMovementLockIsItsOwnCounterAndRadiusPurchasesLengthenStatusAndControls()
        {
            // Aim jam 2 steps (2 turns), one Radius purchase (+1 everywhere), movement lock 1 step (2 + 1 turns).
            var progress = CreateCannonProgress("weapon.emp", "aim-jam", 2, radius: 1,
                secondOption: "movement-lock", secondSteps: 1);
            var harness = CreateCannonHarness("weapon.emp", progress);
            var enemy = harness.State.GetUnit("opponent.test.01");
            var start = enemy.Health;
            ThrowAtOpponent(harness);
            var direct = start - enemy.Health;
            ToOpponentTurn(harness);
            Assert.That(harness.Simulation.IsUnitMovementLocked(enemy.UnitId), Is.True);
            Assert.That(harness.Simulation.CanAcceptMovementInput(), Is.False, "no walking, jumping or steering");
            var afterHit = enemy.Health;
            EndOpponentTurns(harness, 2);
            ToOpponentTurn(harness);
            Assert.That(harness.Simulation.IsUnitMovementLocked(enemy.UnitId), Is.True, "2 + 1 turns of movement lock");
            Assert.That(harness.Simulation.IsUnitAimJammed(enemy.UnitId), Is.True, "2 + 1 turns of aim jam");
            Assert.That(harness.Simulation.IsUnitElectrified(enemy.UnitId), Is.True, "the status lasts 2 + 1 turns");
            EndOpponentTurns(harness, 1);
            Assert.That(harness.Simulation.IsUnitElectrified(enemy.UnitId), Is.False);
            Assert.That(harness.Simulation.IsUnitMovementLocked(enemy.UnitId), Is.False);
            var tick = Mathf.Max(1, Mathf.RoundToInt(direct * 0.2f));
            Assert.That(afterHit - enemy.Health, Is.EqualTo(tick * 3), "three ticks for three turns");
        }

        [Test]
        public void ElementCannons_RadiusPurchasesAreStatusTurnsNotABiggerBlast()
        {
            foreach (var id in new[] { "weapon.emp", "weapon.freeze", "weapon.fire-gun", "weapon.toxic" })
            {
                var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id);
                WeaponProgressionCatalog.TryGet(id, out var definition);
                var progress = new SaveWeaponProgressData { weaponId = id, rank = 3 };
                progress.EnsureDefaults();
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = 2, path = (int)WeaponUpgradePath.Radius });
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = 3, path = (int)WeaponUpgradePath.Radius });
                Assert.That(WeaponUpgradeChoiceResolver.ResolveImpactRadiusPercent(weapon, progress, definition), Is.Zero, id);
                Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(weapon, definition, progress, WeaponUpgradePath.Radius),
                    Is.EqualTo(4f), id + ": 2 + 2 turns");
            }

            var grenade = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.cryo-grenade");
            var grenadeProgress = new SaveWeaponProgressData { weaponId = grenade.WeaponId, rank = 2 };
            grenadeProgress.EnsureDefaults();
            grenadeProgress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = 2, path = (int)WeaponUpgradePath.Radius });
            WeaponProgressionCatalog.TryGet(grenade.WeaponId, out var grenadeDefinition);
            Assert.That(WeaponUpgradeChoiceResolver.ResolveImpactRadiusPercent(grenade, grenadeProgress, grenadeDefinition),
                Is.EqualTo(10), "the standard Radius step is 10% of the base");
        }

        [Test]
        public void SharedColdAndFire_HalveTheVictimsOwnWalking()
        {
            float WalkedDistance(string weaponId)
            {
                var harness = CreateCannonHarness(weaponId, null);
                ThrowAtOpponent(harness);
                ToOpponentTurn(harness);
                var enemy = harness.State.GetUnit("opponent.test.01");
                var startX = enemy.Position.x;
                for (var i = 0; i < 60; i++)
                {
                    harness.Simulation.Walk(1, 0f);
                    harness.Simulation.Tick(1f / 120f);
                }

                harness.Simulation.Walk(0, 0f);
                return Mathf.Abs(enemy.Position.x - startX);
            }

            var normal = WalkedDistance("weapon.impulse");
            var chilled = WalkedDistance("weapon.freeze");
            var burning = WalkedDistance("weapon.incendiary-grenade");
            Assert.That(normal, Is.GreaterThan(0.2f));
            Assert.That(chilled / normal, Is.EqualTo(0.5f).Within(0.12f), "cold halves walking");
            Assert.That(burning / normal, Is.EqualTo(0.5f).Within(0.12f), "fire halves walking");
        }

        [Test]
        public void CryoCannon_TheFullFreezeBlocksMovementForOneTurnAndTwoWithTheSecondStep()
        {
            foreach (var steps in new[] { 1, 2 })
            {
                var harness = CreateCannonHarness("weapon.freeze", CreateCannonProgress("weapon.freeze", "full-freeze", steps));
                var enemy = harness.State.GetUnit("opponent.test.01");
                ThrowAtOpponent(harness);
                ToOpponentTurn(harness);
                Assert.That(harness.Simulation.IsUnitFrozen(enemy.UnitId), Is.True, $"{steps} step(s)");
                Assert.That(harness.Simulation.CanAcceptMovementInput(), Is.False);
                EndOpponentTurns(harness, steps);
                ToOpponentTurn(harness);
                Assert.That(harness.Simulation.IsUnitFrozen(enemy.UnitId), Is.False, $"free after {steps} own turn(s)");
            }

            var plain = CreateCannonHarness("weapon.freeze", null);
            ThrowAtOpponent(plain);
            ToOpponentTurn(plain);
            Assert.That(plain.Simulation.IsUnitFrozen("opponent.test.01"), Is.False, "the base cold does not freeze");
            Assert.That(plain.Simulation.CanAcceptMovementInput(), Is.True);
        }

        [Test]
        public void ElementBonusScale_RaisesTheRepeatBonusOfEveryWeaponOfThatElement()
        {
            Assert.That(new[] { 0, 1, 2, 3 }.Select(BattleSimulation.ResolveRepeatBonusPercentForSteps),
                Is.EqualTo(new[] { 25f, 25f + 25f / 3f, 25f + 50f / 3f, 50f }).Within(0.001f));

            var progress = CreateCannonProgress("weapon.freeze", "full-freeze", 1, radius: 2,
                secondOption: "cold-bonus", secondSteps: 3);
            var harness = CreateCannonHarness("weapon.freeze", progress, damage: 16);
            var enemy = harness.State.GetUnit("opponent.test.01");
            var start = enemy.Health;
            ThrowAtOpponent(harness);
            var first = start - enemy.Health;
            for (var i = 0; i < 4 && harness.State.Turn.ActiveTeam != BattleTeamId.Player; i++)
                harness.Simulation.AdvanceTurnDueToNoUsableWeapon();
            enemy.MoveTo(new Vector2(3f, 0f));
            harness.Motors[enemy.UnitId].Teleport(enemy.Position);
            var beforeSecond = enemy.Health;
            ThrowAtOpponent(harness);
            Assert.That(beforeSecond - enemy.Health, Is.EqualTo(Mathf.CeilToInt(first * 1.5f)).Within(1),
                "the full scale gives +50% instead of +25%");
        }

        [Test]
        public void LavaGun_TheBurningMovementLockStopsTheVictimForItsNextTurn()
        {
            var drops = ProbeLavaDrops();
            var fire = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.fire-gun");
            var harness = CreateHarness(fire, CreateWeapon("weapon.impulse", damage: 10),
                playerWeaponProgress: CreateCannonProgress("weapon.fire-gun", "movement-lock-burn", 1));
            var enemy = harness.State.GetUnit("opponent.test.01");
            var spot = drops[drops.Count / 2];
            enemy.MoveTo(spot);
            harness.Motors[enemy.UnitId].Teleport(spot);
            Assert.That(harness.Simulation.TryFire(LavaAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 1200, 1f / 120f);
            Assert.That(enemy.Health, Is.LessThan(enemy.MaxHealth));
            ToOpponentTurn(harness);
            Assert.That(harness.Simulation.IsUnitMovementLocked(enemy.UnitId), Is.True);
            Assert.That(harness.Simulation.CanAcceptMovementInput(), Is.False);
            EndOpponentTurns(harness, 1);
            ToOpponentTurn(harness);
            Assert.That(harness.Simulation.IsUnitMovementLocked(enemy.UnitId), Is.False);
        }

        [Test]
        public void NanotoxicCharge_ThePoisonForMovementCountsEveryChangeOfPositionAndATeleportIsOneSecond()
        {
            // Two steps: N = 2 x 30 x 0.5 / 16 = 1.875 HP per second of movement; fractions accumulate.
            var harness = CreateCannonHarness("weapon.toxic", CreateCannonProgress("weapon.toxic", "movement-poison", 2),
                damage: 30);
            var enemy = harness.State.GetUnit("opponent.test.01");
            ThrowAtOpponent(harness);
            ToOpponentTurn(harness);
            Assert.That(harness.Simulation.IsUnitPoisoned(enemy.UnitId), Is.True);
            var standing = enemy.Health;
            TickMany(harness.Simulation, 240, 1f / 120f);
            Assert.That(enemy.Health, Is.EqualTo(standing), "standing still costs nothing");

            var before = enemy.Health;
            for (var i = 0; i < 3; i++)
            {
                var point = enemy.Position + new Vector2(1.5f, 0f);
                enemy.MoveTo(point);
                harness.Motors[enemy.UnitId].Teleport(point);
                TickMany(harness.Simulation, 2, 1f / 120f);
            }

            Assert.That(before - enemy.Health, Is.InRange(5, 6), "three teleports = 3 s x 1.875 = 5.6 plus any kept fraction");

            var plain = CreateCannonHarness("weapon.toxic", null, damage: 30);
            ThrowAtOpponent(plain);
            ToOpponentTurn(plain);
            var plainEnemy = plain.State.GetUnit("opponent.test.01");
            var plainBefore = plainEnemy.Health;
            var far = plainEnemy.Position + new Vector2(1.5f, 0f);
            plainEnemy.MoveTo(far);
            plain.Motors[plainEnemy.UnitId].Teleport(far);
            TickMany(plain.Simulation, 4, 1f / 120f);
            Assert.That(plainEnemy.Health, Is.EqualTo(plainBefore), "no movement poison without the feature");
        }

        [Test]
        public void LaserFence_DeploysTwoGroundNodesFromRealCombatShots()
        {
            var weapon = CreateWeapon("weapon.laser-fence", WeaponRole.ArcingExplosive,
                damage: 42, impactRadius: 1.2f, ammo: 4, gravityScale: 0f);
            var harness = CreateHarness(weapon);
            var nodes = new List<LaserFenceNodeDeployedEvent>();
            harness.Simulation.LaserFenceNodeDeployed += nodes.Add;

            Assert.That(harness.Simulation.TryFire(
                new AimState(new Vector2(-3f, 0f), Vector2.down, 4f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 180, 1f / 60f);

            Assert.That(harness.Simulation.TryFire(
                new AimState(new Vector2(-3f, 0f), new Vector2(1f, -0.2f), 4f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 240, 1f / 60f);

            Assert.That(nodes, Has.Count.EqualTo(2));
            Assert.That(Vector2.Distance(nodes[0].Point, nodes[1].Point), Is.LessThanOrEqualTo(5.4f));
        }

        [Test]
        public void OrbitalRocket_DefersImpactUntilOpponentTurnEnds()
        {
            var rocket = CreateWeapon("weapon.orbital-rocket", WeaponRole.ArcingExplosive,
                damage: 65, impactRadius: 2.1f, gravityScale: 1.1f);
            var harness = CreateHarness(rocket);
            var targetUnit = harness.State.GetUnit("opponent.test.01");
            var target = targetUnit.Position;
            var armTarget = typeof(BattleSimulation).GetMethod(
                "TrySetOrbitalTarget",
                new[] { typeof(Vector2) });

            Assert.IsNotNull(armTarget,
                "Orbital rocket requires a public target-marking action before its fire confirmation.");
            Assert.IsTrue((bool)armTarget.Invoke(harness.Simulation, new object[] { target }));
            Assert.That(harness.Simulation.TryFire(new AimState(target, Vector2.up, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(targetUnit.Health, Is.EqualTo(targetUnit.MaxHealth),
                "confirming the strike must not hit during the player turn");
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));

            var advanceTurn = typeof(BattleSimulation).GetMethod(
                "AdvanceTurnNow",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(advanceTurn, "test fixture must be able to complete the otherwise AI-owned opponent turn");
            advanceTurn.Invoke(harness.Simulation, new object[] { TurnAdvanceReason.InstantActionCompleted });

            Assert.That(harness.Simulation.HasProjectilesInFlight, Is.True,
                "the delayed strike must visibly fall after the opponent turn instead of resolving instantly");
            Assert.That(targetUnit.Health, Is.EqualTo(targetUnit.MaxHealth));
            TickMany(harness.Simulation, 360, 1f / 60f);

            Assert.That(targetUnit.Health, Is.LessThan(targetUnit.MaxHealth),
                "the falling rocket must resolve damage only after the opponent turn");
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player),
                "the deferred impact must leave the newly opened player turn available");
        }

        [Test]
        public void OrbitalRocket_WithoutAMarkerNeedsATargetAndSpendsNothing()
        {
            var rocket = CreateWeapon("weapon.orbital-rocket", WeaponRole.ArcingExplosive, damage: 65, impactRadius: 2.1f,
                ammo: 2);
            var harness = CreateHarness(rocket);
            var before = harness.Simulation.ActiveInventory.GetSelectedRemainingAmmo();
            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.AimRequired));
            Assert.That(harness.Simulation.ActiveInventory.GetSelectedRemainingAmmo(), Is.EqualTo(before));
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));
            Assert.That(harness.Simulation.HasOrbitalTargetMarker, Is.False);
        }

        [Test]
        public void OrbitalRocket_DoesNotFallOnceTheBattleHasAlreadyEnded()
        {
            var rocket = CreateWeapon("weapon.orbital-rocket", WeaponRole.ArcingExplosive, damage: 65, impactRadius: 2.1f);
            var harness = CreateHarness(rocket);
            var opponent = harness.State.GetUnit("opponent.test.01");
            Assert.That(harness.Simulation.TrySetOrbitalTarget(opponent.Position), Is.True);
            Assert.That(harness.Simulation.TryFire(new AimState(opponent.Position, Vector2.up, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            opponent.ApplyDamage(opponent.MaxHealth, "test"); // the last enemy dies during its own turn
            harness.Simulation.Tick(1f / 120f);
            Assert.That(harness.Simulation.Result.IsFinished, Is.True);
            var advance = typeof(BattleSimulation).GetMethod("AdvanceTurnNow",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            advance.Invoke(harness.Simulation, new object[] { TurnAdvanceReason.InstantActionCompleted });
            Assert.That(harness.Simulation.HasProjectilesInFlight, Is.False, "nothing falls on the result screen");
        }

        [Test]
        public void OrbitalRocket_IsStrongerThanTheHomingRocketAndUsesTheMissileBody()
        {
            var weapons = PrototypeWeaponLibrary.CreateAll();
            var homing = weapons.Single(w => w.WeaponId == "weapon.missle");
            var orbital = weapons.Single(w => w.WeaponId == "weapon.orbital-rocket");
            Assert.That(orbital.Damage, Is.GreaterThan(homing.Damage));
            Assert.That(orbital.ImpactRadius, Is.GreaterThan(homing.ImpactRadius));
            Assert.That(WeaponProgressionCatalog.TryGet(orbital.WeaponId, out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 4, 0, 2, 4 }));
            Assert.That(definition.HasEvolutionOptions, Is.False);
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/missle_fly"), Is.Not.Null);
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/missle_5_10_A"), Is.Not.Null);
        }

        [Test]
        public void GuardianDrone_DeploysAndGuaranteedShotEndsTriggeredTurn()
        {
            var guardian = CreateWeapon("weapon.guardian-drone", WeaponRole.DefensiveTool,
                damage: 42, impactRadius: 1.6f, gravityScale: 0f);
            var harness = CreateHarness(guardian);
            var opponent = harness.State.GetUnit("opponent.test.01");
            var spawnedShot = false;
            harness.Simulation.ProjectileSpawned += projectile =>
                spawnedShot |= projectile.Definition.ProjectileId == "projectile.weapon.guardian-drone.shot";

            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            harness.Simulation.EndActiveTurn();
            var triggerPosition = new Vector2(-1.8f, 0f);
            opponent.MoveTo(triggerPosition);
            harness.Motors[opponent.UnitId].Teleport(triggerPosition);
            var healthBefore = opponent.Health;
            TickMany(harness.Simulation, 240, 1f / 60f);

            Assert.That(spawnedShot, Is.True, "guardian must rise and fire its own fast shot");
            Assert.That(opponent.Health, Is.LessThan(healthBefore), "the triggered target cannot evade the guardian shot");
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player),
                "guardian fire ends the triggered enemy turn");
        }

        private static Harness CreateGuardianHarness(bool stealth, WeaponDefinition opponentWeapon = null,
            Vector2? secondOpponent = null)
        {
            var guardian = CreateWeapon("weapon.guardian-drone", WeaponRole.DefensiveTool,
                damage: 42, impactRadius: 1.6f, gravityScale: 0f);
            SaveWeaponProgressData progress = null;
            if (stealth)
            {
                progress = new SaveWeaponProgressData { weaponId = guardian.WeaponId, rank = 5 };
                progress.EnsureDefaults();
                for (var rank = 2; rank <= 5; rank++) progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData
                    { rank = rank, path = (int)(rank <= 3 ? WeaponUpgradePath.Core : WeaponUpgradePath.Loadout) });
                progress.evolutionChoices.Add(new SaveWeaponEvolutionChoiceData { rank = 5, optionId = "stealth" });
                progress.specialUpgrades.Add(new SaveWeaponSpecialUpgradeData { rank = 5, purchaseCount = 1 });
                progress.rank = 6;
            }
            return CreateHarness(guardian, opponentWeapon, playerWeaponProgress: progress,
                secondOpponentPosition: secondOpponent);
        }

        [Test]
        public void GuardianDrone_TargetCannotEscapeAfterActivationAndADeadTargetShiftsTheShotToNobody()
        {
            var harness = CreateGuardianHarness(false, secondOpponent: new Vector2(3.5f, 0f));
            var first = harness.State.GetUnit("opponent.test.01");
            var other = harness.State.GetUnit("opponent.test.02");
            var triggered = false;
            harness.Simulation.MineTriggered += _ => triggered = true;
            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired), "placed without aiming");
            harness.Simulation.EndActiveTurn();
            var near = new Vector2(-1.8f, 0f);
            first.MoveTo(near);
            harness.Motors[first.UnitId].Teleport(near);
            var otherBefore = other.Health;
            for (var i = 0; i < 240 && !triggered; i++) harness.Simulation.Tick(1f / 120f);
            Assert.That(triggered, Is.True);
            // The triggered droid runs away; the guaranteed shot still finds it.
            var escape = new Vector2(-8f, 0f);
            first.MoveTo(escape);
            harness.Motors[first.UnitId].Teleport(escape);
            var firstBefore = first.Health;
            TickMany(harness.Simulation, 600, 1f / 120f);
            Assert.That(first.Health, Is.LessThan(firstBefore), "the guaranteed shot still found its target");
            Assert.That(other.Health, Is.EqualTo(otherBefore), "no transfer to another droid");
        }

        [Test]
        public void GuardianDrone_DeadTargetBeforeTheShotLandsHurtsNobodyElse()
        {
            var harness = CreateGuardianHarness(false, secondOpponent: new Vector2(3.5f, 0f));
            var first = harness.State.GetUnit("opponent.test.01");
            var other = harness.State.GetUnit("opponent.test.02");
            var triggered = false;
            harness.Simulation.MineTriggered += _ => triggered = true;
            harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false));
            harness.Simulation.EndActiveTurn();
            var near = new Vector2(-1.8f, 0f);
            first.MoveTo(near);
            harness.Motors[first.UnitId].Teleport(near);
            var otherBefore = other.Health;
            for (var i = 0; i < 240 && !triggered; i++) harness.Simulation.Tick(1f / 120f);
            Assert.That(triggered, Is.True);
            first.ApplyDamage(first.MaxHealth, "test");
            TickMany(harness.Simulation, 600, 1f / 120f);
            Assert.That(other.Health, Is.EqualTo(otherBefore), "the guaranteed hit is not moved to a random droid");
        }

        [Test]
        public void GuardianDrone_StealthIsAnObserverPropertyAndTheDeviceStillWorks()
        {
            foreach (var stealth in new[] { false, true })
            {
                var harness = CreateGuardianHarness(stealth);
                var deployed = default(MineDeployedEvent);
                harness.Simulation.MineDeployed += evt => deployed = evt;
                Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                    Is.EqualTo(BattleFireOutcome.Fired));
                TickMany(harness.Simulation, 240, 1f / 120f);
                Assert.That(deployed.Weapon, Is.Not.Null);
                Assert.That(deployed.ConcealedFromEnemy, Is.EqualTo(stealth));
                Assert.That(harness.Simulation.IsGuardianConcealedFrom(deployed.MineId, BattleTeamId.Opponent), Is.EqualTo(stealth));
                Assert.That(harness.Simulation.IsGuardianConcealedFrom(deployed.MineId, BattleTeamId.Player), Is.False,
                    "the owner always sees it");
                harness.Simulation.EndActiveTurn();
                var opponent = harness.State.GetUnit("opponent.test.01");
                var near = new Vector2(-1.8f, 0f);
                opponent.MoveTo(near);
                harness.Motors[opponent.UnitId].Teleport(near);
                var before = opponent.Health;
                TickMany(harness.Simulation, 360, 1f / 120f);
                Assert.That(opponent.Health, Is.LessThan(before), "a hidden drone still fires");
            }
        }

        [Test]
        public void GuardianDrone_AHostileMagnetInterceptsItsBulletInsteadOfTheGuaranteedHit()
        {
            var magnet = CreateWeapon("weapon.grounder", WeaponRole.DefensiveTool, damage: 0, impactRadius: 4f, ammo: 1);
            var harness = CreateGuardianHarness(false, opponentWeapon: magnet);
            var opponent = harness.State.GetUnit("opponent.test.01");
            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 240, 1f / 120f);
            harness.Simulation.EndActiveTurn();
            var near = new Vector2(-1.2f, 0f);
            opponent.MoveTo(near);
            harness.Motors[opponent.UnitId].Teleport(near);
            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed), "the opponent sets its magnet first");
            var before = opponent.Health;
            harness.Simulation.EndActiveTurn();
            TickMany(harness.Simulation, 600, 1f / 120f);
            Assert.That(opponent.Health, Is.EqualTo(before), "the magnet took the bullet");
        }

        [Test]
        public void GuardianDrone_NoticesWithinTwiceN0AndEachRadiusPurchaseAddsTenPercent()
        {
            bool Triggers(float distance, int radiusPurchases)
            {
                var guardian = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.guardian-drone");
                SaveWeaponProgressData progress = null;
                if (radiusPurchases > 0)
                {
                    progress = new SaveWeaponProgressData { weaponId = guardian.WeaponId, rank = 1 + radiusPurchases };
                    progress.EnsureDefaults();
                    for (var rank = 2; rank <= 1 + radiusPurchases; rank++)
                        progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = rank, path = (int)WeaponUpgradePath.Radius });
                }

                var harness = CreateHarness(guardian, playerWeaponProgress: progress);
                var point = Vector2.zero;
                harness.Simulation.MineDeployed += evt => point = evt.Point;
                var triggered = false;
                harness.Simulation.MineTriggered += _ => triggered = true;
                Assert.That(harness.Simulation.TryFire(NoAim).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
                TickMany(harness.Simulation, 360, 1f / 120f);
                var enemy = harness.State.GetUnit("opponent.test.01");
                var spot = new Vector2(point.x + distance, -0.46f);                     // standing on the ground
                enemy.MoveTo(spot);
                harness.Motors[enemy.UnitId].Teleport(spot);
                TickMany(harness.Simulation, 30, 1f / 120f);
                return triggered;
            }

            // Owner decision 2026-10-09: 2 x N0 = 2.8 (the drone's own art is about N0 wide).
            Assert.That(Triggers(2.6f, 0), Is.True, "inside 2 x N0 = 2.8");
            Assert.That(Triggers(3.1f, 0), Is.False, "outside 2 x N0");
            Assert.That(Triggers(3.6f, 4), Is.True, "four Radius purchases: 3.92");
            var library = PrototypeWeaponLibrary.CreateAll();
            Assert.That(library.Single(w => w.WeaponId == "weapon.guardian-drone").Damage,
                Is.EqualTo(library.Single(w => w.WeaponId == "weapon.mine").Damage), "the bullet hits like a mine");
            Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(library.Single(w => w.WeaponId == "weapon.repair-jammer"),
                null, null, WeaponUpgradePath.Radius), Is.EqualTo(2f), "the jammer's Radius shows its turns");
        }

        [Test]
        public void GuardianDrone_HasOneStealthStepFourTwoFourPurchasesAndItsArt()
        {
            Assert.That(WeaponProgressionCatalog.TryGet("weapon.guardian-drone", out var definition), Is.True);
            Assert.That(new[] { definition.CoreUpgradeLimit, definition.AimUpgradeLimit,
                definition.LoadoutUpgradeLimit, definition.RadiusUpgradeLimit }, Is.EqualTo(new[] { 4, 0, 2, 4 }));
            Assert.That(definition.GetEvolutionOptions(5).Select(o => o.Id), Is.EquivalentTo(new[] { "stealth" }));
            Assert.That(definition.GetSpecialPurchaseLimit(5), Is.EqualTo(1));
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/guardian_drone"), Is.Not.Null);
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/guardian_drone_5A"), Is.Not.Null);
            Assert.That(Resources.Load<Texture2D>("UI/Weapons/mortira_shot"), Is.Not.Null);
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.guardian-drone");
            var progress = new SaveWeaponProgressData { weaponId = weapon.WeaponId, rank = 6 };
            progress.EnsureDefaults();
            progress.evolutionChoices.Add(new SaveWeaponEvolutionChoiceData { rank = 5, optionId = "stealth" });
            progress.specialUpgrades.Add(new SaveWeaponSpecialUpgradeData { rank = 5, purchaseCount = 1 });
            Assert.That(WeaponEvolutionRuntimeResolver.Resolve(weapon, progress).GuardianStealth, Is.True);
            Assert.That(WeaponEvolutionRuntimeResolver.Resolve(weapon, new SaveWeaponProgressData
                { weaponId = weapon.WeaponId, rank = 5 }).GuardianStealth, Is.False);
        }

        [Test]
        public void LaserFence_EnemyCrossingLinkTakesBaseDamageOnceAndLosesTheActiveTurn()
        {
            var weapon = CreateWeapon("weapon.laser-fence", WeaponRole.ArcingExplosive,
                damage: 42, impactRadius: 1.2f, ammo: 4, gravityScale: 0f);
            var harness = CreateHarness(weapon);
            var nodes = new List<LaserFenceNodeDeployedEvent>();
            harness.Simulation.LaserFenceNodeDeployed += nodes.Add;

            Assert.That(harness.Simulation.TryFire(
                new AimState(new Vector2(-3f, 0f), Vector2.down, 4f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 180, 1f / 60f);
            Assert.That(harness.Simulation.TryFire(
                new AimState(new Vector2(-3f, 0f), new Vector2(1f, -0.2f), 4f, true)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 240, 1f / 60f);
            Assert.That(nodes, Has.Count.EqualTo(2));

            var midpoint = (nodes[0].Point + nodes[1].Point) * 0.5f;
            var opponent = harness.State.GetUnit("opponent.test.01");
            opponent.MoveTo(midpoint);
            harness.Motors[opponent.UnitId].Teleport(midpoint);
            harness.Simulation.EndActiveTurn();

            var healthBefore = opponent.Health;
            var turnAdvanced = false;
            harness.Simulation.TurnAdvanced += (team, reason) => turnAdvanced = team == BattleTeamId.Player;
            TickMany(harness.Simulation, 2, 1f / 120f);

            Assert.That(opponent.Health, Is.EqualTo(healthBefore - weapon.Damage));
            Assert.That(turnAdvanced, Is.True);
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));

            TickMany(harness.Simulation, 2, 1f / 120f);
            Assert.That(opponent.Health, Is.EqualTo(healthBefore - weapon.Damage),
                "a triggered laser-fence link cannot deal damage a second time");
        }

        [Test]
        public void RepairJammer_NearbyEnemyIsAttachedWithoutDirectDamage()
        {
            var jammer = CreateWeapon("weapon.repair-jammer", WeaponRole.DirectProjectile,
                damage: 42, impactRadius: 1.2f, ammo: 1, gravityScale: 0f);
            var harness = CreateHarness(jammer);
            var opponent = harness.State.GetUnit("opponent.test.01");
            var nearbyPosition = new Vector2(-1.4f, 0f);
            opponent.MoveTo(nearbyPosition);
            harness.Motors[opponent.UnitId].Teleport(nearbyPosition);
            SettleUnits(harness);

            var healthBefore = opponent.Health;
            Assert.That(harness.Simulation.TryFire(new AimState(
                new Vector2(-3f, 0f), Vector2.right, 1f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));

            TickMany(harness.Simulation, 120, 1f / 60f);
            Assert.That(opponent.Health, Is.EqualTo(healthBefore),
                "repair jammer only applies its repair block; it does not explode for direct damage");
        }

        [Test]
        public void RepairJammer_WithoutAnEnemyNearbyIsUnavailableAndSpendsNothing()
        {
            var jammer = CreateWeapon("weapon.repair-jammer", WeaponRole.DirectProjectile,
                damage: 0, impactRadius: 1.2f, ammo: 2, gravityScale: 0f);
            var harness = CreateHarness(jammer); // the opponent stands six units away
            var before = harness.Simulation.ActiveInventory.GetSelectedRemainingAmmo();
            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.Blocked));
            Assert.That(harness.Simulation.ProjectilesInFlight, Is.Zero);
            Assert.That(harness.Simulation.ActiveInventory.GetSelectedRemainingAmmo(), Is.EqualTo(before));
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));
            Assert.That(harness.Simulation.IsAttackCommitted, Is.False, "the attack right is kept");
        }

        [Test]
        public void RepairJammer_StatusAppearsAfterOnePointFiveSecondsAndTheDeviceLeavesNoBlastOrCrater()
        {
            var jammer = CreateWeapon("weapon.repair-jammer", WeaponRole.DirectProjectile,
                damage: 42, impactRadius: 1.2f, ammo: 1, gravityScale: 0f);
            var harness = CreateHarness(jammer);
            var opponent = harness.State.GetUnit("opponent.test.01");
            var nearbyPosition = new Vector2(-1.4f, 0f);
            opponent.MoveTo(nearbyPosition);
            harness.Motors[opponent.UnitId].Teleport(nearbyPosition);
            SettleUnits(harness);
            var craters = 0;
            harness.Simulation.TerrainCraterApplied += (_, _, _) => craters++;
            var healthBefore = opponent.Health;

            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 90, 1f / 120f);   // 0.75 s: the body is still attached
            Assert.That(harness.Simulation.IsUnitRepairJammed(opponent.UnitId), Is.False);
            Assert.That(harness.Simulation.ProjectilesInFlight, Is.EqualTo(1));
            TickMany(harness.Simulation, 150, 1f / 120f);  // 2.0 s in total
            Assert.That(harness.Simulation.IsUnitRepairJammed(opponent.UnitId), Is.True);
            Assert.That(harness.Simulation.ProjectilesInFlight, Is.Zero, "the body vanishes");
            Assert.That(opponent.Health, Is.EqualTo(healthBefore), "no damage");
            Assert.That(craters, Is.Zero, "no crater and no blast");
        }

        [Test]
        public void RepairJammer_HasTwoLoadoutAndTwoDurationPurchasesAndNothingElse()
        {
            const string id = "weapon.repair-jammer";
            var save = SaveData.CreateNew();
            save.inventory.unlockedWeaponIds.Add(id);
            var economy = new Game.Economy.EconomyService(save);
            economy.Grant(new Game.Data.Progression.ProgressionReward(900000, 900000, 10000, "test"), "test",
                string.Empty, System.Guid.NewGuid().ToString());
            var progress = save.inventory.GetOrCreateWeaponProgress(id);
            progress.blueprints = 10000;
            var service = new Game.Progression.WeaponUpgradeService(save, economy);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Core).Applied, Is.False);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Aim).Applied, Is.False);
            for (var i = 0; i < 2; i++) Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Loadout).Applied, Is.True);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Loadout).Applied, Is.False);
            for (var i = 0; i < 2; i++) Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Radius).Applied, Is.True);
            Assert.That(service.TryUpgrade(id, WeaponUpgradePath.Radius).Applied, Is.False, "two duration steps only");
            Assert.That(WeaponProgressionCatalog.TryGet(id, out var definition), Is.True);
            Assert.That(definition.HasEvolutionOptions, Is.False);

            var restored = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save));
            restored.EnsureDefaults();
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id);
            Assert.That(WeaponEvolutionRuntimeResolver.Resolve(weapon, restored.inventory.GetOrCreateWeaponProgress(id))
                .RepairJammerDurationBonusTurns, Is.EqualTo(2), "2 -> 3 -> 4 turns");
        }

        [Test]
        public void RepairJammer_BlocksTheAffectedEnemyHealingForTwoOwnTurns()
        {
            var jammer = CreateWeapon("weapon.repair-jammer", WeaponRole.DirectProjectile,
                damage: 42, impactRadius: 1.2f, ammo: 1, gravityScale: 0f);
            var heal = CreateWeapon("weapon.test.heal", WeaponRole.DefensiveTool,
                damage: 30, impactRadius: 2f, ammo: 2, gravityScale: 0f);
            var harness = CreateHarness(jammer, heal);
            var opponent = harness.State.GetUnit("opponent.test.01");
            var nearbyPosition = new Vector2(-1.4f, 0f);
            opponent.MoveTo(nearbyPosition);
            harness.Motors[opponent.UnitId].Teleport(nearbyPosition);
            opponent.ApplyDamage(40, "test");
            SettleUnits(harness);

            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 600, 1f / 60f);
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));

            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            Assert.That(opponent.Health, Is.EqualTo(60));
        }

        [Test]
        public void RepairJammer_BlocksTimedRegenerationUntilItsBaseDurationExpires()
        {
            var repairKit = CreateWeapon("weapon.repair-kit", WeaponRole.DefensiveTool,
                damage: 20, impactRadius: 2f, ammo: 1, gravityScale: 0f);
            var jammer = CreateWeapon("weapon.repair-jammer", WeaponRole.DirectProjectile,
                damage: 42, impactRadius: 1.2f, ammo: 1, gravityScale: 0f);
            var playerEvolutions = new Dictionary<string, WeaponEvolutionProfile>
            {
                [repairKit.WeaponId] = new WeaponEvolutionProfile(1, 0f, 1f,
                    repairRegenerationTurns: 3)
            };
            var harness = CreateHarness(repairKit, jammer, playerEvolutions);
            var player = harness.State.GetUnit("player.test.01");
            var opponent = harness.State.GetUnit("opponent.test.01");
            var nearbyPosition = new Vector2(-1.4f, 0f);
            opponent.MoveTo(nearbyPosition);
            harness.Motors[opponent.UnitId].Teleport(nearbyPosition);
            player.ApplyDamage(40, "test");
            SettleUnits(harness);

            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.UtilityUsed));
            player.ApplyDamage(20, "test");
            harness.Simulation.EndActiveTurn();
            Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));

            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 600, 1f / 60f);

            Assert.That(player.Health, Is.EqualTo(60),
                "the first regeneration check must be blocked when the jammer attaches");
            harness.Simulation.EndActiveTurn();
            harness.Simulation.EndActiveTurn();
            Assert.That(player.Health, Is.EqualTo(60),
                "the second completed target turn must still block regeneration");

            harness.Simulation.EndActiveTurn();
            harness.Simulation.EndActiveTurn();
            Assert.That(player.Health, Is.EqualTo(80),
                "regeneration resumes after the two target-turn jammer duration expires");
        }

        [Test]
        public void RepairJammer_TwoDurationUpgradesKeepTheTargetJammedForFourOwnTurns()
        {
            var jammer = CreateWeapon("weapon.repair-jammer", WeaponRole.DirectProjectile,
                damage: 42, impactRadius: 1.2f, ammo: 1, gravityScale: 0f);
            var evolutions = new Dictionary<string, WeaponEvolutionProfile>
            {
                [jammer.WeaponId] = new WeaponEvolutionProfile(1, 0f, 1f,
                    repairJammerDurationBonusTurns: 2)
            };
            var harness = CreateHarness(jammer, playerWeaponEvolutions: evolutions);
            var opponent = harness.State.GetUnit("opponent.test.01");
            var nearbyPosition = new Vector2(-1.4f, 0f);
            opponent.MoveTo(nearbyPosition);
            harness.Motors[opponent.UnitId].Teleport(nearbyPosition);
            SettleUnits(harness);

            Assert.That(harness.Simulation.TryFire(new AimState(Vector2.zero, Vector2.zero, 0f, false)).Outcome,
                Is.EqualTo(BattleFireOutcome.Fired));
            TickMany(harness.Simulation, 600, 1f / 60f);

            for (var targetTurn = 0; targetTurn < 4; targetTurn++)
            {
                Assert.That(harness.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));
                Assert.That(harness.Simulation.IsUnitRepairJammed(opponent.UnitId), Is.True);
                harness.Simulation.EndActiveTurn();
                if (targetTurn < 3)
                {
                    harness.Simulation.EndActiveTurn();
                }
            }

            Assert.That(harness.Simulation.IsUnitRepairJammed(opponent.UnitId), Is.False);
        }

        private static List<int> RunDeterministicScript()
        {
            var weapon = CreateWeapon("weapon.test.determinism", gravityScale: 0f);
            var harness = CreateHarness(weapon);
            var hashes = new List<int>();

            for (var tick = 0; tick < 420; tick++)
            {
                if (tick == 0)
                {
                    harness.Simulation.Walk(1, 0f);
                }
                else if (tick == 48)
                {
                    harness.Simulation.Walk(0, 0f);
                }
                else if (tick == 72)
                {
                    harness.Simulation.TryStartJump(1);
                }
                else if (tick == 260)
                {
                    harness.Simulation.TryFire(new AimState(new Vector2(-3f, 0f), Vector2.right, 20f, true));
                }

                harness.Simulation.Tick(1f / 120f);
                hashes.Add(HashSimulation(harness.Simulation));
            }

            return hashes;
        }

        private static void TickMany(BattleSimulation simulation, int count, float deltaTime)
        {
            for (var i = 0; i < count; i++)
            {
                simulation.Tick(deltaTime);
            }
        }

        private static int HashSimulation(BattleSimulation simulation)
        {
            unchecked
            {
                var hash = 17;
                hash = hash * 31 + simulation.Result.Outcome.GetHashCode();
                hash = hash * 31 + simulation.State.Turn.ActiveTeam.GetHashCode();
                hash = hash * 31 + simulation.State.Turn.TurnNumber.GetHashCode();
                hash = hash * 31 + simulation.State.Turn.ActionSpent.GetHashCode();
                hash = hash * 31 + simulation.MovementTimeRemaining.GetHashCode();

                foreach (var team in simulation.State.Teams)
                {
                    hash = hash * 31 + team.TeamId.GetHashCode();
                    foreach (var unit in team.Units)
                    {
                        hash = hash * 31 + unit.UnitId.GetHashCode();
                        hash = hash * 31 + unit.Health.GetHashCode();
                        hash = hash * 31 + unit.Position.x.GetHashCode();
                        hash = hash * 31 + unit.Position.y.GetHashCode();
                        hash = hash * 31 + unit.FacingDirectionX.GetHashCode();
                    }
                }

                foreach (var projectile in simulation.Projectiles)
                {
                    hash = hash * 31 + projectile.Id.GetHashCode();
                    hash = hash * 31 + projectile.Definition.ProjectileId.GetHashCode();
                    hash = hash * 31 + projectile.Position.x.GetHashCode();
                    hash = hash * 31 + projectile.Position.y.GetHashCode();
                    hash = hash * 31 + projectile.Velocity.x.GetHashCode();
                    hash = hash * 31 + projectile.Velocity.y.GetHashCode();
                    hash = hash * 31 + projectile.RemainingLifetime.GetHashCode();
                    hash = hash * 31 + projectile.TerrainDrillTimeRemaining.GetHashCode();
                    hash = hash * 31 + projectile.IsTraversingTerrain.GetHashCode();
                }

                return hash;
            }
        }
    }
}
