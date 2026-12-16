using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.Core;
using Game.Gameplay.Battle.AI.Movement;
using Game.Gameplay.Battle.Arenas;
using Game.Gameplay.Battle.Assembly;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Motion;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Terrain;
using Game.Gameplay.Battle.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class HunterArenaTests
    {
        private readonly string[] _route = { "scanner", "core_basin", "relay_lower", "relay_upper", "satellite" };
        private readonly Dictionary<string, (Bounds bounds, Texture2D mask)> _parts = new();
        private readonly List<Vector2> _landings = new();
        private readonly List<(int walk, int steps, int jump, int facing, int stage)> _moves = new();
        private readonly HashSet<(int stage, int x, int y)> _visited = new();
        private static readonly int[] Directions = { -1, 1 };
        private const float WalkStep = 1f / 24f;
        private const float FlightStep = 1f / 120f;
        private UnitMotionProfile _profile;
        private JumpCandidateGenerator _jumps;
        private TerrainGrid _grid;
        private int _furthest;
        private int _previousIndex;
        private string _previousId;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _previousIndex = GameSessionContext.SelectedArenaIndex;
            _previousId = GameSessionContext.SelectedArenaId;
            GameSessionContext.SelectArena(0, "arena.hunter");
            yield return SceneManager.LoadSceneAsync(GameSceneNames.Battle);
            BattleSceneBootstrap.EnsureCreated();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GameSessionContext.SelectArena(_previousIndex, _previousId);
            var battle = SceneManager.GetSceneByName(GameSceneNames.Battle);
            var cleanup = SceneManager.CreateScene("HunterArenaTestCleanup");
            SceneManager.SetActiveScene(cleanup);
            yield return SceneManager.UnloadSceneAsync(battle);
        }

        [UnityTest]
        public IEnumerator HunterLoadsSevenSurfacesAndTheDroidCanClimbToTheSatellite()
        {
            var controller = Object.FindAnyObjectByType<BattleSceneController>();
            Assert.That(controller, Is.Not.Null);
            controller.enabled = false;
            const BindingFlags fields = BindingFlags.NonPublic | BindingFlags.Instance;
            var arena = (ArenaDefinition)typeof(BattleSceneController).GetField("_currentArena", fields).GetValue(controller);
            var terrain = (BattleTerrain)typeof(BattleSceneController).GetField("_battleTerrain", fields).GetValue(controller);
            Assert.That(arena.ArenaId, Is.EqualTo("arena.hunter"));
            Assert.That(arena.SpriteSurfaces.Count, Is.EqualTo(7));
            Assert.That(arena.CameraSize, Is.EqualTo(10f));
            Assert.That(arena.SpriteSurfaces.Select(s => s.VisualResourcePath).Distinct().Count(), Is.EqualTo(6));
            Assert.That(arena.SpriteSurfaces.Select(s => s.MaskResourcePath).Distinct().Count(), Is.EqualTo(6));
            foreach (var surface in arena.SpriteSurfaces)
            {
                var renderer = GameObject.Find(surface.InstanceId).GetComponent<SpriteRenderer>();
                var mask = Resources.Load<Texture2D>(surface.MaskResourcePath);
                Assert.That(mask.width, Is.EqualTo(renderer.sprite.texture.width));
                Assert.That(mask.height, Is.EqualTo(renderer.sprite.texture.height));
                _parts.Add(surface.InstanceId, (renderer.bounds, mask));
            }
            var hideout = GameObject.Find("hideout").GetComponent<SpriteRenderer>();
            Assert.That(hideout.bounds.size.x / hideout.sprite.bounds.size.x, Is.EqualTo(2f).Within(0.01f));
            Assert.That(_parts["relay_lower"].mask, Is.SameAs(_parts["relay_upper"].mask));
            Assert.That(_parts["relay_lower"].bounds.size.x, Is.GreaterThan(_parts["relay_upper"].bounds.size.x));

            var archetype = PrototypeArchetypeLibrary.PlayerArchetype;
            _profile = (UnitMotionProfile)typeof(BattleSceneController).GetMethod("CreateMotionProfile",
                BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { archetype });
            _grid = terrain.Grid;
            _jumps = new JumpCandidateGenerator(_grid, _profile, archetype, _grid.WorldMinY);
            var scanner = _parts["scanner"].bounds;
            Assert.That(_grid.TryFindSurfaceBelow(scanner.center.x, scanner.max.y, scanner.size.y, out var floor), Is.True);
            var start = new Vector2(scanner.center.x, floor + _profile.HalfHeight);
            Assert.That(Climb(start, 0), Is.True, $"Stopped on {_route[_furthest]} at stage {_furthest}");
            Debug.Log("Hunter ordinary jump landings (world units): " + string.Join(" -> ", _landings));
            ReplayInBattle(controller, start);

            // Damage a shared-art instance and check the other instance in the live collision grid.
            Vector2 lower = _parts["relay_lower"].bounds.center;
            Vector2 upper = _parts["relay_upper"].bounds.center;
            Assert.That(_grid.IsSolidWorld(lower) && _grid.IsSolidWorld(upper), Is.True);
            Assert.That(terrain.ApplyCrater(lower, 0.3f), Is.True);
            terrain.FlushTextureUploads();
            Assert.That(_grid.IsSolidWorld(lower), Is.False);
            Assert.That(_grid.IsSolidWorld(upper), Is.True);
            yield return null;
        }

        private bool Climb(Vector2 position, int stage)
        {
            _furthest = Mathf.Max(stage, _furthest);
            if (stage == _route.Length - 1) return true;
            var cell = (stage, Mathf.RoundToInt(position.x * 8f), Mathf.RoundToInt(position.y * 8f));
            if (!_visited.Add(cell)) return false;
            foreach (int walkDirection in Directions)
            {
                var motor = new UnitMotor(_grid, _profile, position, _grid.WorldMinY);
                for (int i = 0; i < 110 && SupportedBy(motor.Position, _route[stage]); i++)
                {
                    foreach (int jumpDirection in Directions)
                    foreach (int facing in Directions)
                    {
                        if (!_jumps.TryJumpLanding(motor.Position, jumpDirection, out var landing, facing)) continue;
                        int nextStage = stage + 1;
                        if (!SupportedBy(landing, _route[nextStage]))
                        {
                            // A jump can clear a ledge on the current platform before crossing the gap.
                            if (landing.y <= motor.Position.y + _grid.CellSize.y || !SupportedBy(landing, _route[stage])) continue;
                            nextStage = stage;
                        }
                        _moves.Add((walkDirection, i, jumpDirection, facing, nextStage));
                        _landings.Add(landing);
                        if (Climb(landing, nextStage)) return true;
                        _landings.RemoveAt(_landings.Count - 1);
                        _moves.RemoveAt(_moves.Count - 1);
                    }
                    if (motor.Walk(walkDirection, WalkStep) != WalkOutcome.Moved) break;
                }
            }
            return false;
        }

        private void ReplayInBattle(BattleSceneController controller, Vector2 start)
        {
            const BindingFlags privateInstance = BindingFlags.NonPublic | BindingFlags.Instance;
            var simulation = (BattleSimulation)typeof(BattleSceneController).GetField("_simulation", privateInstance).GetValue(controller);
            var player = simulation.State.GetTeam(BattleTeamId.Player).Units[0];
            var motor = (UnitMotor)typeof(BattleSimulation).GetMethod("GetMotor", privateInstance).Invoke(simulation, new object[] { player.UnitId });
            var refreshViews = typeof(BattleSceneController).GetMethod("RefreshUnitViews", privateInstance);
            var camera = (Camera)typeof(BattleSceneController).GetField("_camera", privateInstance).GetValue(controller);
            bool capture = System.Environment.GetEnvironmentVariable("GAME_UI_QA_OUTPUT") != null;
            int frame = 0;
            // Place the droid at the route entrance. All subsequent movement goes through the battle simulation.
            player.MoveTo(start);
            motor.Teleport(start);
            foreach (var move in _moves)
            {
                if (move.steps > 0)
                {
                    Assert.That(simulation.Walk(move.walk, WalkStep), Is.EqualTo(BattleWalkOutcome.Moved));
                    for (int i = 0; i < move.steps; i++)
                    {
                        simulation.Tick(WalkStep);
                        Capture();
                    }
                    simulation.Walk(0, WalkStep);
                }
                simulation.TurnTo(move.facing);
                Assert.That(simulation.TryStartJump(move.jump), Is.EqualTo(BattleJumpOutcome.Jumped));
                for (int tick = 0; tick < 480 && !motor.IsStable; tick++)
                {
                    simulation.Tick(FlightStep);
                    if (tick % 4 == 0) Capture();
                }
                Assert.That(motor.IsStable && !player.IsDefeated && SupportedBy(player.Position, _route[move.stage]),
                    Is.True, $"Live jump missed {_route[move.stage]} from {player.Position}");
            }

            void Capture()
            {
                if (!capture) return;
                refreshViews.Invoke(controller, null);
                DungeonCombatPreviewTests.Capture(camera, $"hunter-route/{frame++:D4}", 768, 432);
            }
        }

        private bool SupportedBy(Vector2 centre, string instance)
        {
            var (bounds, mask) = _parts[instance];
            // Runtime footing takes the highest occupied grid cell across five sole
            // columns. Probe inside the corresponding mask, allowing for rasterization.
            float y = centre.y - _profile.HalfHeight - 3 * _grid.CellSize.y;
            if (y < bounds.min.y || y >= bounds.max.y) return false;
            foreach (float dx in new[] { 0f, -1f, 1f, -0.7f, 0.7f })
            {
                float x = centre.x + dx * _profile.HalfWidth;
                if (x < bounds.min.x || x >= bounds.max.x) continue;
                int px = (int)((x - bounds.min.x) * mask.width / bounds.size.x);
                int py = (int)((y - bounds.min.y) * mask.height / bounds.size.y);
                if (mask.GetPixel(px, py).r > 0.5f) return true;
            }
            return false;
        }
    }
}
