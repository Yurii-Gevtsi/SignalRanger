using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.App;
using Game.Core;
using Game.Core.Modes;
using Game.Gameplay.Battle.AI;
using Game.Gameplay.Battle.Arenas;
using Game.Gameplay.Battle.Assembly;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Motion;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Terrain;
using Game.Gameplay.Battle.Units;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed partial class BossesLobbyTests
    {
        private bool _startedHunterBattle;

        [UnityTearDown]
        public IEnumerator UnloadHunterFight()
        {
            if (!_startedHunterBattle)
                yield break;

            _startedHunterBattle = false;
            var scene = SceneManager.GetSceneByName(GameSceneNames.Battle);
            if (scene.IsValid() && scene.isLoaded)
            {
                var cleanup = SceneManager.CreateScene("Hunter Lobby Test Cleanup");
                SceneManager.SetActiveScene(cleanup);
                yield return SceneManager.UnloadSceneAsync(scene);
            }
            AppServices.Session.SelectNextMission();
        }

        [UnityTest]
        public IEnumerator MinerSlotStartsMalachiteMineWithPlayerBelowBoss()
        {
            MenuSceneController.EnsureCreated();
            Click("Play Button");
            Click("Campaign Mode Tab Bosses");
            Click("Boss Slot 3");
            yield return null;

            Assert.That(GameObject.Find("Boss Slot 3").GetComponent<Image>().sprite.texture.name, Is.EqualTo("quarry_miner"));
            CaptureCanvas("quarry-miner-lobby.png");
            var launch = GameObject.Find("Start Miner Battle");
            Assert.That(launch, Is.Not.Null);
            _startedHunterBattle = true;
            launch.GetComponent<Button>().onClick.Invoke();

            var deadline = Time.realtimeSinceStartup + 50f;
            while (SceneManager.GetActiveScene().name != GameSceneNames.Battle && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(GameSceneNames.Battle));
            yield return null;

            var battle = Object.FindAnyObjectByType<BattleSceneController>();
            Assert.That(battle, Is.Not.Null);
            Assert.That(ReadBattleField<ArenaDefinition>(battle, "_currentArena").ArenaId, Is.EqualTo("arena.quarry-miner"));
            var simulation = ReadBattleField<BattleSimulation>(battle, "_simulation");
            var player = simulation.State.GetTeam(BattleTeamId.Player).Units[0];
            var miner = simulation.State.GetTeam(BattleTeamId.Opponent).Units[0];
            Assert.That(miner.Position.y - player.Position.y, Is.GreaterThan(6f));
            Assert.That(GameObject.Find(miner.UnitId).GetComponentInChildren<RoundFighterRig>().Body.sprite.name,
                Is.EqualTo("quarry_miner_body"));
            CaptureQuarryFrame(battle, "quarry-miner-battle.png");
            VerifyQuarryWideFrame(battle);
        }

        [UnityTest]
        public IEnumerator HunterSlotOffersAPlayableFight()
        {
            MenuSceneController.EnsureCreated();
            var menu = Object.FindAnyObjectByType<MenuSceneController>();
            var language = AppServices.Localization.LanguageCode;
            try
            {
                Click("Play Button");
                Click("Campaign Mode Tab Bosses");
                Click("Boss Slot 1");
                yield return null;
                var launch = GameObject.Find("Start Hunter Battle");
                Assert.That(launch, Is.Not.Null, "The selected Hunter needs a start battle button.");
                Assert.That(launch.GetComponent<Button>().interactable, Is.True);
                Assert.That(GameObject.Find("Boss Preview"), Is.Null);
                Assert.That(GameObject.Find("Boss Description").GetComponent<TMP_Text>().text, Is.Not.Empty);
                _startedHunterBattle = true;
                launch.GetComponent<Button>().onClick.Invoke();

                var deadline = Time.realtimeSinceStartup + 50f;
                while (SceneManager.GetActiveScene().name != GameSceneNames.Battle && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(GameSceneNames.Battle));
                yield return null;

                var battle = Object.FindAnyObjectByType<BattleSceneController>();
                Assert.That(battle, Is.Not.Null);
                Assert.That(GameSessionContext.SelectedBattleMode, Is.EqualTo(BattleMode.Bosses));
                Assert.That(GameSessionContext.SelectedArenaId, Is.EqualTo(GameSessionContext.HunterArenaId));
                Assert.That(GameSessionContext.SelectedAiDifficulty, Is.EqualTo(2));
                Assert.That(GameObject.Find("hideout"), Is.Not.Null);
                var sky = GameObject.Find("Arena Background").GetComponent<SpriteRenderer>();
                Assert.That(sky.sprite.texture, Is.SameAs(Resources.Load<Texture2D>("Visuals/Arenas/Backgrounds/Hunter/cloud_fleet")));
                var simulation = ReadBattleField<BattleSimulation>(battle, "_simulation");
                var captureDir = System.Environment.GetEnvironmentVariable("GAME_UI_QA_OUTPUT");
                if (string.IsNullOrEmpty(captureDir) && System.IO.File.Exists("Logs/BossesQa/capture.enabled"))
                    captureDir = "Logs/BossesQa";
                if (!string.IsNullOrEmpty(captureDir)) CaptureBattle(battle, System.IO.Path.Combine(captureDir, "hunter-battle.png"));
                var bot = ReadBattleField<BotTurnController>(battle, "_botTurnController");
                var nodes = ReadBattleField<Dictionary<int, LaserFenceNodeDeployedEvent>>(battle, "_laserFenceNodes");
                var beams = ReadBattleField<List<LineRenderer>>(battle, "_laserFenceLinks");
                var hunter = simulation.State.GetTeam(BattleTeamId.Opponent).Units[0];
                var player = simulation.State.GetTeam(BattleTeamId.Player).Units[0];
                var terrain = ReadBattleField<BattleTerrain>(battle, "_battleTerrain");
                var motors = ReadBattleField<Dictionary<string, UnitMotor>>(battle, "_unitMotors");
                var hunterMotor = motors[hunter.UnitId];
                Assert.That(new[] { -4.6f, -1.15f }.Any(x => Mathf.Abs(x - hunter.Position.x) < 0.1f), Is.True);
                Assert.That(hunterMotor.Profile.HalfHeight * 2f,
                    Is.EqualTo(PrototypeArchetypeLibrary.Bulwark.BodyHeight * 1.5f).Within(0.001f));
                var feet = hunter.Position.y - hunterMotor.Profile.HalfHeight;
                Assert.That(hunterMotor.IsSafeSpawn(), Is.True);
                Assert.That(hunterMotor.IsGrounded(hunter.Position), Is.True);
                Assert.That(terrain.Grid.IsSolidWorld(new Vector2(hunter.Position.x, feet - 0.15f)), Is.True);
                Assert.That(terrain.Grid.IsSolidWorld(hunter.Position), Is.False);
                Assert.That(new[] { 11.31f, -11.6f, -3.3f, 10.75f }.Any(x => Mathf.Abs(x - player.Position.x) < 0.1f), Is.True);
                Assert.That(motors[player.UnitId].IsSafeSpawn(), Is.True);
                Assert.That(GameObject.Find("Opponent Bar"), Is.Null);
                var hunterRig = GameObject.Find(hunter.UnitId).GetComponentInChildren<RoundFighterRig>();
                Assert.That(hunterRig, Is.Not.Null, "The Hunter must use the approved round fighter with feet and hands.");
                var hunterBody = hunterRig.Body.sprite;
                Assert.That(hunterBody.name, Is.EqualTo("hunter_crimson"));
                var nearFoot = hunterRig.transform.Find("foot_near");
                var farFoot = hunterRig.transform.Find("foot_far");
                Assert.That(nearFoot, Is.Not.Null);
                Assert.That(farFoot, Is.Not.Null);
                Assert.That(hunterRig.transform.Find("idle_near").GetComponent<SpriteRenderer>().enabled, Is.True);
                Assert.That(hunterRig.transform.Find("idle_far").GetComponent<SpriteRenderer>().enabled, Is.True);
                var nearRest = nearFoot.localPosition;
                var farRest = farFoot.localPosition;
                Assert.That(simulation.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));
                Assert.That(player.Health, Is.EqualTo(player.MaxHealth));
                AssertCage(nodes, player.Position);
                Assert.That(beams.Count, Is.EqualTo(4));

                // The following burst needs a clear shot from the satellite to the roof.
                void PlaceOnSurface(BattleUnitState unit, float x, float scanY)
                {
                    Assert.That(terrain.Grid.TryFindSurfaceBelow(x, scanY, 2f, out var surface), Is.True);
                    var position = new Vector2(x, surface + motors[unit.UnitId].Profile.HalfHeight);
                    motors[unit.UnitId].Teleport(position);
                    unit.MoveTo(position);
                }
                PlaceOnSurface(player, 11.31f, 2.79f);
                PlaceOnSurface(hunter, -4.6f, 8.2f);
                simulation.EnableHunterCage(hunter.UnitId);
                var upperLeft = nodes.Values.Single(node => node.CageCorner == 3);
                var inventory = simulation.ActiveInventory;
                var blasterIndex = inventory.Weapons.ToList().FindIndex(weapon => weapon.WeaponId == "weapon.blaster-caset");
                Assert.That(blasterIndex, Is.GreaterThanOrEqualTo(0));
                inventory.Select(blasterIndex);
                var standingPosition = player.Position;
                var shot = simulation.TryFire(new AimState(standingPosition, hunter.Position - standingPosition, 14f, true));
                Assert.That(shot.Outcome, Is.EqualTo(BattleFireOutcome.Fired));
                deadline = Time.realtimeSinceStartup + 5f;
                while ((simulation.HasProjectilesInFlight || simulation.HasActiveMotion) && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(hunter.Health, Is.LessThan(hunter.MaxHealth), "The player can hit the Hunter from inside an intact cage.");
                Assert.That(player.Position, Is.EqualTo(standingPosition));
                AssertCage(nodes, player.Position);

                var direction = upperLeft.Point - player.Position;
                shot = simulation.TryFire(new AimState(player.Position, direction, 14f, true));
                Assert.That(shot.Outcome, Is.EqualTo(BattleFireOutcome.Fired));
                deadline = Time.realtimeSinceStartup + 5f;
                while (nodes.ContainsKey(upperLeft.NodeId) && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(nodes.ContainsKey(upperLeft.NodeId), Is.False, "A normal blaster shot destroys the generator.");
                Assert.That(LaserFenceLinkResolver.Resolve(nodes.Values.ToArray(), 5.4f).Count, Is.EqualTo(2));
                Assert.That(simulation.CanContinueBlasterBurst, Is.True);
                while (simulation.HasProjectilesInFlight && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(simulation.HasProjectilesInFlight, Is.False);

                var beforeWalk = player.Position.x;
                Assert.That(simulation.Walk(-1, 0f), Is.EqualTo(BattleWalkOutcome.Moved));
                for (var i = 0; i < 12 && player.Position.x > beforeWalk - 0.7f; i++)
                    simulation.Tick(1f / 30f);
                simulation.Walk(0, 0f);
                Assert.That(player.Position.x, Is.LessThan(beforeWalk - 0.6f));
                Assert.That(simulation.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));

                var hunterHealthAfterFirstShot = hunter.Health;
                shot = simulation.TryFire(new AimState(player.Position, hunter.Position - player.Position, 14f, true));
                Assert.That(shot.Outcome, Is.EqualTo(BattleFireOutcome.Fired), "A second shot remains available after moving.");
                deadline = Time.realtimeSinceStartup + 5f;
                while (simulation.HasProjectilesInFlight && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(hunter.Health, Is.LessThan(hunterHealthAfterFirstShot), "The follow-up shot can hit the Hunter.");

                var bossTurn = simulation.State.Turn.TurnNumber;
                string fired = null;
                simulation.ShotFired += (team, weapon, _) =>
                {
                    if (team == BattleTeamId.Opponent)
                        fired = weapon.WeaponId;
                };
                simulation.EndActiveTurn();
                deadline = Time.realtimeSinceStartup + 24f;
                var sawAim = false;
                while ((simulation.State.Turn.TurnNumber < bossTurn + 2 || nodes.Count != 4 || simulation.HasActiveMotion)
                    && !simulation.Result.IsFinished && Time.realtimeSinceStartup < deadline)
                {
                    if (bot.Activity == BotActivity.Aiming && bot.PlannedAim.HasValue)
                    {
                        var hull = GameObject.Find(hunter.UnitId).transform;
                        var weapon = hull.Find("Weapon Mount").GetComponent<SpriteRenderer>();
                        if (weapon.enabled && weapon.sprite != null)
                        {
                            var length = weapon.sprite.bounds.size.x * Mathf.Abs(weapon.transform.lossyScale.x);
                            Assert.That(length, Is.LessThan(hunterRig.Body.bounds.size.y));
                            var near = weapon.transform.Find("fire_near")?.GetComponent<SpriteRenderer>();
                            var far = weapon.transform.Find("fire_far_tips")?.GetComponent<SpriteRenderer>();
                            if (near && near.enabled && far && far.enabled)
                            {
                                Assert.That(near.sortingOrder, Is.GreaterThan(weapon.sortingOrder));
                                Assert.That(far.sortingOrder, Is.LessThan(weapon.sortingOrder));
                                Assert.That(near.transform.localPosition.x, Is.LessThan(far.transform.localPosition.x));
                                sawAim = true;
                            }
                        }
                    }
                    yield return null;
                }
                Assert.That(bot.LastPositionsConsidered, Is.GreaterThan(1));
                Assert.That(sawAim, Is.True);
                Assert.That(new[] { "weapon.impulse", "weapon.rail-rifle", "weapon.mortira" }, Does.Contain(fired));
                Assert.That(simulation.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));
                AssertCage(nodes, player.Position);
                Debug.Log($"Hunter AI chose {fired}, movement {bot.LastMoveKind}, score {bot.LastPlanScore:F3}.");

                // Place the droids on authored floors to exercise the same turn
                // handover while the player is under a solid cave ceiling.
                const float caveX = -10.7f;
                Assert.That(terrain.Grid.IsSolidWorld(new Vector2(caveX, -2.5f)), Is.True);
                Assert.That(terrain.Grid.TryFindSurfaceBelow(caveX, -4.3f, 2f, out var floor), Is.True);
                var cavePosition = new Vector2(caveX, floor + PrototypeArchetypeLibrary.PlayerArchetype.BodyHeight * 0.5f);
                player.MoveTo(cavePosition);
                motors[player.UnitId].Teleport(cavePosition);
                const float walkX = -4.6f;
                Assert.That(terrain.Grid.TryFindSurfaceBelow(walkX, 9f, 3f, out var hideoutFloor), Is.True);
                var walkStart = new Vector2(walkX, hideoutFloor + hunterMotor.Profile.HalfHeight);
                hunter.MoveTo(walkStart);
                motors[hunter.UnitId].Teleport(walkStart);
                simulation.EndActiveTurn();
                Assert.That(simulation.Walk(-1, 0f), Is.EqualTo(BattleWalkOutcome.Moved));
                var feetMoved = false;
                for (var i = 0; i < 8; i++)
                {
                    simulation.Tick(1f / 30f);
                    yield return null;
                    feetMoved |= (nearFoot.localPosition - nearRest).sqrMagnitude > 1f
                        && (farFoot.localPosition - farRest).sqrMagnitude > 1f;
                }
                simulation.Walk(0, 0f);
                Assert.That(hunter.Position.x, Is.LessThan(walkStart.x - 0.2f));
                Assert.That(feetMoved, Is.True, "Both feet must animate during a real walk.");
                simulation.AdvanceTurnDueToNoUsableWeapon();
                AssertCage(nodes, player.Position);
                var health = player.Health;
                simulation.Tick(0.1f);
                Assert.That(player.Health, Is.EqualTo(health));
                var settleBy = Time.realtimeSinceStartup + 1f;
                while (Time.realtimeSinceStartup < settleBy && (hunterRig.Moving || !hunterMotor.IsStable))
                    yield return null;
                Assert.That(hunterRig.Moving, Is.False);
                Assert.That(hunterMotor.IsStable && hunterMotor.IsGrounded(hunter.Position), Is.True);
                yield return null;

                // The grounded stance keeps its horizontal span and plants a sole on the current slope.
                // The height at the old spawn is not an idle pose constraint after walking.
                Assert.That(nearFoot.localPosition.x, Is.EqualTo(nearRest.x).Within(.001f));
                Assert.That(farFoot.localPosition.x, Is.EqualTo(farRest.x).Within(.001f));
                var nearSettled = nearFoot.localPosition;
                var farSettled = farFoot.localPosition;
                var closestSole = float.PositiveInfinity;
                var floorY = hunter.Position.y - hunterMotor.Profile.HalfHeight;
                foreach (var foot in new[] { nearFoot, farFoot })
                {
                    var bounds = foot.GetComponent<SpriteRenderer>().sprite.bounds;
                    for (int sample = -8; sample <= 8; ++sample)
                    {
                        var sole = foot.TransformPoint(new Vector2(bounds.center.x + bounds.extents.x * .105f * sample,
                            bounds.min.y + bounds.size.y * .06f));
                        if (terrain.TryFindVisibleSoleSurface(sole.x, floorY + hunterRig.Height * .24f,
                            hunterRig.Height * .48f, out float surface))
                            closestSole = Mathf.Min(closestSole, Mathf.Abs(sole.y - surface));
                    }
                }
                Assert.That(closestSole, Is.LessThan(.012f * hunterRig.Height), "A resting foot should contact the current surface.");
                for (int frame = 0; frame < 4; ++frame)
                {
                    yield return null;
                    Assert.That(nearFoot.localPosition, Is.EqualTo(nearSettled));
                    Assert.That(farFoot.localPosition, Is.EqualTo(farSettled));
                }
                Assert.That(hunterRig.Body.sprite, Is.SameAs(hunterBody));
            }
            finally
            {
                if (menu != null) Cleanup(menu, language);
            }

        }

        [UnityTest]
        public IEnumerator SalvagerSlotLaunchesDockWithAnimatedBossAndLarva()
        {
            MenuSceneController.EnsureCreated();
            var menu = Object.FindAnyObjectByType<MenuSceneController>();
            try
            {
                Click("Play Button");
                Click("Campaign Mode Tab Bosses");
                Assert.That(FindButton("Boss Slot 2").interactable, Is.True);
                Click("Boss Slot 2");
                yield return null;
                Assert.That(GameObject.Find("Boss Preview"), Is.Null);
                Assert.That(GameObject.Find("Boss Description").GetComponent<TMP_Text>().text, Is.Not.Empty);
                CaptureCanvas("salvage-map.png");
                _startedHunterBattle = true;
                Click("Start Salvager Battle");
                var deadline = Time.realtimeSinceStartup + 60f;
                while (SceneManager.GetActiveScene().name != GameSceneNames.Battle && Time.realtimeSinceStartup < deadline)
                    yield return null;
                yield return null;
                var battle = Object.FindAnyObjectByType<BattleSceneController>();
                Assert.That(battle, Is.Not.Null);
                Assert.That(GameSessionContext.SelectedArenaId, Is.EqualTo("arena.salvage"));
                var simulation = ReadBattleField<BattleSimulation>(battle, "_simulation");
                var boss = simulation.State.GetTeam(BattleTeamId.Opponent).Units[0];
                var body = GameObject.Find(boss.UnitId).transform.Find("Body Visual").GetComponent<SpriteRenderer>();
                Assert.That(body.sprite.name, Does.StartWith("salvage_walk_"));
                Assert.That(GameObject.Find("upper_deck"), Is.Not.Null);
                var background = GameObject.Find("Arena Background").GetComponent<SpriteRenderer>().sprite;
                Assert.That(background.texture.name, Is.EqualTo("ship_graveyard"));
                var camera = ReadBattleField<Camera>(battle, "_camera");
                var bottom = camera.ViewportToWorldPoint(new Vector3(0.5f, 0f, -camera.transform.position.z));
                var dockGrid = ReadBattleField<BattleTerrain>(battle, "_battleTerrain").Grid;
                Assert.That(dockGrid.IsSolidWorld(bottom), Is.True, "The screen starts inside the lower deck.");
                Assert.That(ReadBattleField<Rect>(battle, "_cameraPanBounds").yMin, Is.EqualTo(bottom.y).Within(0.01f),
                    "Dragging downward must stop at the same deck edge.");
                Assert.That(ReadBattleField<Dictionary<int, LaserFenceNodeDeployedEvent>>(battle, "_laserFenceNodes"), Is.Empty);
                var output = System.Environment.GetEnvironmentVariable("GAME_UI_QA_OUTPUT");
                var leftEdge = GameObject.Find("hinge").GetComponent<SpriteRenderer>().bounds.min.x;
                var rightEdge = GameObject.Find("reclaimer").GetComponent<SpriteRenderer>().bounds.max.x;
                try
                {
                    foreach (var width in new[] { 1280, 1560 })
                    {
                        camera.aspect = width / 720f;
                        yield return null;
                        var leftMargin = camera.WorldToViewportPoint(new Vector3(leftEdge, 0f)).x;
                        var rightMargin = 1f - camera.WorldToViewportPoint(new Vector3(rightEdge, 0f)).x;
                        Assert.That(leftMargin, Is.InRange(0.028f, 0.039f));
                        Assert.That(rightMargin, Is.InRange(0.028f, 0.039f));
                        Assert.That(camera.transform.position.y - camera.orthographicSize, Is.EqualTo(bottom.y).Within(0.01f));
                        if (!string.IsNullOrEmpty(output))
                            CaptureBattle(battle, System.IO.Path.Combine(output,
                                width == 1280 ? "salvage-battle.png" : "salvage-battle-wide.png"), width);
                    }
                }
                finally
                {
                    camera.ResetAspect();
                }
                Assert.That(simulation.SalvageLarva.HasValue, Is.False);
                var shot = false;
                simulation.ShotFired += (team, _, _) => shot |= team == BattleTeamId.Opponent;
                simulation.EndActiveTurn();
                deadline = Time.realtimeSinceStartup + 40f;
                var sample = 0;
                var nextSample = Time.realtimeSinceStartup;
                while (simulation.State.Turn.ActiveTeam == BattleTeamId.Opponent && Time.realtimeSinceStartup < deadline)
                {
                    if (!string.IsNullOrEmpty(output) && Time.realtimeSinceStartup >= nextSample && sample < 30)
                    {
                        CaptureBattle(battle, System.IO.Path.Combine(output, $"turn-{sample++:D3}.png"));
                        nextSample = Time.realtimeSinceStartup + 0.15f;
                    }
                    yield return null;
                }
                yield return null;
                Assert.That(shot, Is.True, "The boss uses the normal arsenal on its first turn.");
                Assert.That(simulation.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));
                Assert.That(simulation.SalvageLarva.HasValue, Is.True);
                var item = GameObject.Find("Salvage Larva").GetComponent<SpriteRenderer>();
                Assert.That(item.enabled, Is.True);
                Assert.That(item.sprite.name, Is.EqualTo("tangerine"));
                if (!string.IsNullOrEmpty(output))
                    CaptureBattle(battle, System.IO.Path.Combine(output, "salvage-larva.png"));
                yield return null;

                var motors = ReadBattleField<Dictionary<string, UnitMotor>>(battle, "_unitMotors");
                var terrain = ReadBattleField<BattleTerrain>(battle, "_battleTerrain");
                var player = simulation.State.GetTeam(BattleTeamId.Player).Units[0];
                var upper = simulation.SalvageLarva.Value;
                var originalPosition = player.Position;
                motors[player.UnitId].Teleport(upper + Vector2.up * 0.22f);
                player.MoveTo(motors[player.UnitId].Position);
                simulation.Tick(1f / 30f);
                Assert.That(simulation.SalvageLarva.HasValue, Is.False, "The player can deny a larva by contact.");
                Assert.That(simulation.IsAttackCommitted, Is.False);
                motors[player.UnitId].Teleport(originalPosition);
                player.MoveTo(originalPosition);

                for (var round = 3; round <= 4; round++)
                {
                    simulation.EndActiveTurn();
                    simulation.AdvanceTurnDueToNoUsableWeapon();
                    Assert.That(simulation.SalvageLarva.HasValue, Is.EqualTo(round == 4));
                }
                var lower = simulation.SalvageLarva.Value;
                Assert.That(lower.y, Is.LessThan(upper.y - 3f));
                var startX = lower.x - 2.2f;
                Assert.That(terrain.Grid.TryFindSurfaceBelow(startX, lower.y + 0.5f, 1.5f, out var floor), Is.True);
                var motor = motors[boss.UnitId];
                var start = new Vector2(startX, floor + motor.Profile.HalfHeight + 0.002f);
                motor.Teleport(start);
                boss.MoveTo(start);
                boss.ApplyDamage(40, player.UnitId);
                var damaged = boss.Health;
                simulation.EndActiveTurn();
                deadline = Time.realtimeSinceStartup + 20f;
                while (simulation.State.Turn.ActiveTeam == BattleTeamId.Opponent && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(boss.Health, Is.EqualTo(damaged + Mathf.CeilToInt(boss.MaxHealth * 0.15f)));
                Assert.That(boss.Position.x, Is.GreaterThan(startX + 0.15f));
                Assert.That(simulation.SalvageLarva.HasValue, Is.False);
            }
            finally
            {
                if (menu != null) Cleanup(menu, AppServices.Localization.LanguageCode);
            }
        }

        private static T ReadBattleField<T>(BattleSceneController battle, string field) =>
            (T)typeof(BattleSceneController).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(battle);

        private static void AssertCage(Dictionary<int, LaserFenceNodeDeployedEvent> nodes, Vector2 player)
        {
            Assert.That(nodes.Count, Is.EqualTo(4));
            var links = LaserFenceLinkResolver.Resolve(nodes.Values.ToArray(), 5.4f);
            Assert.That(links.Count, Is.EqualTo(4));
            foreach (var link in links)
            {
                var delta = nodes[link.FirstNodeId].Point - nodes[link.SecondNodeId].Point;
                Assert.That(Mathf.Min(Mathf.Abs(delta.x), Mathf.Abs(delta.y)), Is.LessThan(0.001f));
                Assert.That(delta.magnitude, Is.EqualTo(3f).Within(0.001f));
            }
            Assert.That(nodes.Values.Min(node => node.Point.x), Is.LessThan(player.x));
            Assert.That(nodes.Values.Max(node => node.Point.x), Is.GreaterThan(player.x));
            Assert.That(nodes.Values.Min(node => node.Point.y), Is.LessThan(player.y));
            Assert.That(nodes.Values.Max(node => node.Point.y), Is.GreaterThan(player.y));
        }

        [UnityTest]
        public IEnumerator BossesTabShowsApprovedRouteAndLocalizedHunter()
        {
            MenuSceneController.EnsureCreated();
            var menu = Object.FindAnyObjectByType<MenuSceneController>();
            var localization = AppServices.Localization;
            var language = localization.LanguageCode;
            try
            {
                localization.SetLanguage("en");
                Click("Play Button");
                Click("Campaign Mode Tab Bosses");
                yield return null;

                var map = GameObject.Find("Bosses Map");
                Assert.That(map.GetComponent<Image>().sprite.texture.name, Is.EqualTo("hunter"));
                Assert.That(map.transform.parent.name, Is.EqualTo("Campaign Card Overlay"));
                Assert.That(map.GetComponent<AspectRatioFitter>().aspectMode, Is.EqualTo(AspectRatioFitter.AspectMode.EnvelopeParent));
                var slots = map.transform.parent.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Boss Slot ")).ToArray();
                Assert.That(slots.Select(b => b.image.sprite.texture.name),
                    Is.EqualTo(new[] { "hunter", "salvager", "quarry_miner", "echo", "relay" }));
                for (var i = 1; i < slots.Length; i++)
                {
                    var from = slots[i - 1].GetComponent<RectTransform>().anchoredPosition;
                    var to = slots[i].GetComponent<RectTransform>().anchoredPosition;
                    Assert.That(to.x, Is.GreaterThan(from.x));
                    Assert.That(to.y, Is.EqualTo(from.y));
                }
                Assert.That(GameObject.Find("Boss Planet"), Is.Null);
                var glass = GameObject.Find("Boss Details Panel").GetComponent<Image>();
                Assert.That(glass.material.shader.name, Is.EqualTo("Game/UI/Boss Map Glass"));
                var frost = (RenderTexture)glass.material.GetTexture("_BackdropTex");
                Assert.That(frost.useMipMap, Is.True);
                var territoryTextures = new[] { "hunter", "salvager", "miner" };
                for (var i = 0; i < territoryTextures.Length; i++)
                {
                    Click($"Boss Slot {i + 1}");
                    Canvas.ForceUpdateCanvases();
                    var territory = map.GetComponent<Image>().sprite.texture;
                    Assert.That(territory.name, Is.EqualTo(territoryTextures[i]));
                    Assert.That(glass.material.GetTexture("_BackdropTex"), Is.SameAs(frost));
                    Assert.That(GameObject.Find("Boss Fighter"), Is.Not.Null);
                }
                Assert.That(GameObject.Find("Boss Characteristics"), Is.Null);
                Click("Boss Slot 1");
                var title = GameObject.Find("Boss Name").GetComponent<TMP_Text>();
                Assert.That(title.text, Is.EqualTo("Hunter"));
                Assert.That(title.transform.position.y, Is.GreaterThan(GameObject.Find("Boss Description").transform.position.y));
                AssertHunterBriefing();
                localization.SetLanguage("uk");
                yield return null;
                Assert.That(GameObject.Find("Boss Name").GetComponent<TMP_Text>().text, Is.EqualTo("Мисливець"));
                AssertHunterBriefing();
                CaptureCanvas("bosses-lobby-unity.png");
            }
            finally
            {
                Cleanup(menu, language);
            }
        }

        [UnityTest]
        public IEnumerator BossPagesShowTenPreviewsAndOnlyReadyBattlesCanLaunch()
        {
            MenuSceneController.EnsureCreated();
            var menu = Object.FindAnyObjectByType<MenuSceneController>();
            var language = AppServices.Localization.LanguageCode;
            using var profile = new BossProfile(42);
            profile.Save.Current.campaign.defeatedBossIds.AddRange(new[] { "hunter","salvager","miner","echo","relay","guard","barrage" });
            try
            {
                AppServices.Localization.SetLanguage("uk");
                Click("Play Button");
                CrewLoungeTests.Capture("00-mode", System.Environment.GetEnvironmentVariable("GAME_UI_QA_OUTPUT"));
                Click("Campaign Mode Tab Bosses");
                if (GameObject.Find("Boss Pagination").GetComponent<TMP_Text>().text == "2/2")
                    Click("Boss Page Left");
                yield return null;
                CaptureCanvas("01-hunter.png");
                var names = new HashSet<string>();
                for (var page = 0; page < 2; page++)
                {
                    Assert.That(GameObject.Find("Boss Pagination").GetComponent<TMP_Text>().text, Is.EqualTo($"{page + 1}/2"));
                    for (var slot = 0; slot < 5; slot++)
                    {
                        Click($"Boss Slot {slot + 1}");
                        yield return null;
                        var selected = GameObject.Find("Boss Name").GetComponent<TMP_Text>().text;
                        Assert.That(selected, Is.Not.Empty);
                        Assert.That(names.Add(selected), Is.True);
                        bool playable = page == 0 || slot == 2 || slot == 3;
                        var launch = GameObject.Find("Boss Launch Label")?.GetComponentInParent<Button>();
                        Assert.That(launch != null, Is.EqualTo(playable));
                        Assert.That(GameObject.Find("Boss Development") != null, Is.EqualTo(!playable));
                        Assert.That(GameObject.Find("Boss Details Panel").GetComponent<Image>().sprite.texture.name, Is.EqualTo("panel-base"));
                        if (playable)
                        {
                            Assert.That(launch.IsInteractable(), Is.True);
                            Assert.That(launch.transform.parent.name, Is.EqualTo("Boss Details Panel"));
                            Assert.That(launch.image.sprite.texture.name, Is.EqualTo("primary"));
                        }
                        Assert.That(GameObject.Find("Boss Description").GetComponent<TMP_Text>().text, Is.Not.Empty);
                        Assert.That(GameObject.Find("Boss Tip").GetComponent<TMP_Text>().text, Is.Not.Empty);
                        Assert.That(GameObject.Find("Boss Planet Name"), Is.Null);
                        Assert.That(GameObject.Find("Boss Preview"), Is.Null);
                        Assert.That(FindButton($"Boss Slot {slot + 1}").image.sprite, Is.Not.Null);
                        CaptureCanvas($"selection-{page + 1}-{slot + 1}.png");
                        Assert.That(SceneManager.GetActiveScene().name, Is.Not.EqualTo(GameSceneNames.Battle));
                    }
                    if (page == 0) Click("Boss Page Right");
                    yield return null;
                }
                Click("Boss Page Left");
                yield return null;
                Assert.That(FindButton("Start Hunter Battle").interactable, Is.True);
                Click("Boss Slot 2");
                Assert.That(FindButton("Start Salvager Battle").interactable, Is.True);
                Click("Close Campaign Card");
                Click("Campaign Mode Tab Arena");
                Click("Close Campaign Card");
                Click("Campaign Mode Tab Bosses");
                yield return null;
                Assert.That(GameObject.Find("Boss Name").GetComponent<TMP_Text>().text, Is.Not.Empty);
                Assert.That(Object.FindObjectsByType<RectTransform>().Count(t => t.name == "Bosses Map"), Is.EqualTo(1));
            }
            finally
            {
                Cleanup(menu, language);
            }
        }

        private static Button FindButton(string name)
        {
            var target = GameObject.Find(name);
            Assert.That(target, Is.Not.Null, name);
            return target.GetComponent<Button>();
        }

        private static void Click(string name)
        {
            var button = FindButton(name);
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        private static void Cleanup(MenuSceneController menu, string language)
        {
            Object.DestroyImmediate(menu.gameObject);
            foreach (var name in new[] { "Menu Canvas", "Menu Camera", "Menu EventSystem" })
            {
                var target = GameObject.Find(name);
                if (target != null) Object.DestroyImmediate(target);
            }
            AppServices.Localization.SetLanguage(language);
        }

        private static void CaptureBattle(BattleSceneController battle, string path, int width = 1280)
        {
            var camera = ReadBattleField<Camera>(battle, "_camera");
            var previous = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            var target = RenderTexture.GetTemporary(width, 720, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            var overlays = Object.FindObjectsByType<Canvas>().Where(c => c.isRootCanvas &&
                c.renderMode == RenderMode.ScreenSpaceOverlay).Select(c => (canvas: c, camera: c.worldCamera, distance: c.planeDistance)).ToArray();
            try
            {
                camera.targetTexture = target;
                foreach (var entry in overlays)
                {
                    entry.canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    entry.canvas.worldCamera = camera;
                    entry.canvas.planeDistance = camera.nearClipPlane + 0.1f;
                }
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                pixels.Apply();
                System.IO.File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
            finally
            {
                foreach (var entry in overlays)
                {
                    entry.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    entry.canvas.worldCamera = entry.camera;
                    entry.canvas.planeDistance = entry.distance;
                }
                camera.targetTexture = previousTarget;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(pixels);
            }
        }

        private static void CaptureCanvas(string fileName)
        {
            var output = System.Environment.GetEnvironmentVariable("GAME_UI_QA_OUTPUT");
            if (string.IsNullOrEmpty(output)) return;
            var canvas = GameObject.Find("Campaign Card Overlay").GetComponentInParent<Canvas>();
            var mode = canvas.renderMode;
            var camera = canvas.worldCamera;
            var distance = canvas.planeDistance;
            var temporary = new GameObject("Bosses QA Camera");
            var renderer = temporary.AddComponent<Camera>();
            var target = new RenderTexture(2340, 1080, 24, RenderTextureFormat.ARGB32);
            var texture = new Texture2D(2340, 1080, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                renderer.enabled = false;
                renderer.clearFlags = CameraClearFlags.SolidColor;
                renderer.orthographic = true;
                renderer.allowHDR = false;
                renderer.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = renderer;
                canvas.planeDistance = 1f;
                Canvas.ForceUpdateCanvases();
                foreach (var text in canvas.GetComponentsInChildren<TMP_Text>()) text.ForceMeshUpdate();
                renderer.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0f, 0f, 2340f, 1080f), 0, 0);
                texture.Apply();
                System.IO.Directory.CreateDirectory(output);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(output, fileName), ImageConversion.EncodeToPNG(texture));
            }
            finally
            {
                canvas.renderMode = mode;
                canvas.worldCamera = camera;
                canvas.planeDistance = distance;
                RenderTexture.active = previous;
                renderer.targetTexture = null;
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(temporary);
            }
        }
    }
}
