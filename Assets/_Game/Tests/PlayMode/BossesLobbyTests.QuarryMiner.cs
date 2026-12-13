using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.App;
using Game.Core;
using Game.Gameplay.Battle.AI.Ballistics;
using Game.Gameplay.Battle.AI.Movement;
using Game.Gameplay.Battle.Assembly;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Motion;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Terrain;
using Game.Gameplay.Battle.Units;
using Game.Gameplay.Battle.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    public sealed partial class BossesLobbyTests
    {
        private const float QuarryTick = 1f / 120f;

        private static Vector2 QuarryPoint(float x, float y) =>
            new((x - 836f) * (4.5f / 256f), (470.5f - y) * (4.5f / 256f));

        [UnityTest]
        public IEnumerator MinerSlot_CentralRopeReachesCrown() =>
            VerifyQuarrySwing("central", 628, 555, 1, 674, 826, 445);

        [UnityTest]
        public IEnumerator MinerSlot_EasternRopeReachesIsland() =>
            VerifyQuarrySwing("island", 1546, 523, -1, 1370, 1505, 399);

        [UnityTest]
        public IEnumerator MinerSlot_FreightShaftReachesCrown() =>
            VerifyQuarrySwing("shaft", 1828, 492, -1, 1660, 1807, 368);

        private IEnumerator VerifyQuarrySwing(string name, int launchX, int floorY, int heading,
            int landingLeft, int landingRight, int lowestFloor)
        {
            yield return EnterQuarry();
            var battle = Object.FindAnyObjectByType<BattleSceneController>();
            var sim = ReadBattleField<BattleSimulation>(battle, "_simulation");
            var terrain = ReadBattleField<BattleTerrain>(battle, "_battleTerrain");
            var player = sim.State.GetTeam(BattleTeamId.Player).Units[0];
            var motor = ReadBattleField<Dictionary<string, UnitMotor>>(battle, "_unitMotors")[player.UnitId];
            var mines = ReadBattleField<Dictionary<int, GameObject>>(battle, "_mineVisuals")
                .Values.Select(m => (Vector2)m.transform.position).ToArray();
            bool AtCrown(Vector2 p) => Mathf.Abs(p.x - QuarryPoint(1190,0).x) < .7f && p.y > 4f;
            bool AtLaunch(Vector2 p) => Mathf.Abs(p.x - QuarryPoint(launchX,0).x) < .19f &&
                Mathf.Abs(p.y - motor.Profile.HalfHeight - QuarryPoint(0,floorY).y) < .14f;
            bool Landed(Vector2 p) => p.x >= QuarryPoint(landingLeft,0).x && p.x <= QuarryPoint(landingRight,0).x &&
                p.y - motor.Profile.HalfHeight > QuarryPoint(0,lowestFloor).y;

            if (heading > 0)
                Assert.That(PlanQuarryRoute(terrain.Grid, motor, Array.Empty<Vector2>(), 0, AtCrown, true),
                    Is.Null, "Baseline walking and jumping reached the boss without a tool.");

            ReplayQuarryRoute(battle, sim, motor, terrain.Grid,
                PlanQuarryRoute(terrain.Grid, motor, mines, 0, AtLaunch), name+"-approach");
            Assert.That(AtLaunch(player.Position), Is.True);
            SelectQuarryWeapon(battle, "weapon.rope");
            const System.Reflection.BindingFlags flags =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var controller = typeof(BattleSceneController);
            var presenter = controller.GetMethod("GetPresenter", flags).Invoke(battle, new object[] { BattleTeamId.Player });
            AimState AimAt(int degrees)
            {
                var direction = (Vector2)(Quaternion.Euler(0,0,degrees) * Vector2.up);
                controller.GetField("_aimState", flags).SetValue(battle, new AimState(player.Position, direction, 1f, true));
                controller.GetMethod("FaceUnitTowardAim", flags).Invoke(battle, new[] { presenter });
                return ReadBattleField<AimState>(battle, "_aimState");
            }

            var plan = FindQuarrySwing(terrain, motor, heading, AimAt, Landed);
            var turn = sim.State.Turn.TurnNumber;
            var shot = AimAt(plan.angle);
            Assert.That(sim.TryFire(shot).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            int frame = 0;
            void Frame() => CaptureQuarryFrame(battle, $"{name}-rope/{frame++:D3}.png");
            Frame();
            for (int i = 0; i < 90 && !sim.IsPlayerRopeAttached; i++)
            {
                sim.Tick(QuarryTick);
                if (i % 6 == 0) Frame();
            }
            Assert.That(sim.IsPlayerRopeAttached, Is.True);
            for (int i = 0; i < plan.release; i++)
            {
                sim.SetRopeTraversalInput(i < plan.reel ? 0 : heading, -1);
                sim.Tick(QuarryTick);
                if (i % 8 == 0) Frame();
            }
            sim.TryFire(shot);
            Assert.That(sim.IsPlayerRopeAttached, Is.False);
            for (int i = 0; i < 360 && !motor.IsStable; i++)
            {
                sim.Tick(QuarryTick);
                if (i % 8 == 0) Frame();
            }
            Frame();
            Assert.That(motor.IsGrounded(player.Position) && Landed(player.Position), Is.True,
                $"Released onto {player.Position} on the {name} route.");
            Assert.That(sim.State.Turn.TurnNumber, Is.EqualTo(turn));
            Assert.That(sim.IsAttackCommitted, Is.False);

            var finish = PlanQuarryRoute(terrain.Grid, motor, mines, 0, AtCrown);
            ReplayQuarryRoute(battle, sim, motor, terrain.Grid, finish, name+"-summit");
            Assert.That(AtCrown(player.Position) && motor.IsGrounded(player.Position), Is.True);
        }

        private static (int angle, int reel, int release) FindQuarrySwing(BattleTerrain terrain,
            UnitMotor start, int heading, Func<int,AimState> aimAt, Func<Vector2,bool> landed)
        {
            foreach (int angle in new[] {0, 7, -7, 14, -14, 21, -21, 3, -3, 10, -10, 17, -17})
            {
                var aim = aimAt(angle);
                var hook = new RopeTraversal("probe", aim.Origin, aim.Direction,
                    WeaponUpgradeChoiceResolver.ResolveRopeLength(0), 18f, 8f);
                for (int tick = 0; tick < 90 && !hook.IsAttached; tick++)
                    if (!hook.StepHook(terrain, QuarryTick)) break;
                if (!hook.IsAttached) continue;
                foreach (int reel in new[] {48, 72, 24, 0, 96})
                for (int release = reel + 24; release <= 240; release += 6)
                {
                    var probe = new UnitMotor(terrain.Grid, start.Profile, start.Position, terrain.Grid.WorldMinY);
                    hook.Attach(probe);
                    probe.Step(QuarryTick);
                    for (int i = 0; i < release; i++)
                    {
                        hook.SetInput(probe, i < reel ? 0 : heading, -1);
                        probe.Step(QuarryTick);
                    }
                    hook.Detach(probe);
                    for (int i = 0; i < 360 && !probe.IsStable; i++) probe.Step(QuarryTick);
                    if (probe.IsStable && probe.IsGrounded(probe.Position) && landed(probe.Position))
                        return (angle, reel, release);
                }
            }
            Assert.Fail($"No first-rank rope landing from {start.Position}.");
            return default;
        }

        [UnityTest]
        public IEnumerator MinerSlot_WestForkCanBeExploredInBothDirections()
        {
            yield return EnterQuarry();
            var battle = Object.FindAnyObjectByType<BattleSceneController>();
            var sim = ReadBattleField<BattleSimulation>(battle, "_simulation");
            var grid = ReadBattleField<BattleTerrain>(battle, "_battleTerrain").Grid;
            var player = sim.State.GetTeam(BattleTeamId.Player).Units[0];
            var motor = ReadBattleField<Dictionary<string, UnitMotor>>(battle, "_unitMotors")[player.UnitId];
            var mines = ReadBattleField<Dictionary<int, GameObject>>(battle, "_mineVisuals")
                .Values.Select(m => (Vector2)m.transform.position).ToArray();
            bool Upper(Vector2 pos) => pos.x < QuarryPoint(-58,0).x &&
                Mathf.Abs(pos.y - QuarryPoint(0,483).y) < .35f;
            bool Lower(Vector2 pos) => pos.x < QuarryPoint(-10,0).x &&
                Mathf.Abs(pos.y - QuarryPoint(0,574).y) < .20f;
            ReplayQuarryRoute(battle, sim, motor, grid, PlanQuarryRoute(grid,motor,mines,0,Upper),"west-upper");
            Assert.That(Upper(player.Position), Is.True);
            ReplayQuarryRoute(battle, sim, motor, grid, PlanQuarryRoute(grid,motor,mines,0,Lower),"west-lower");
            Assert.That(Lower(player.Position), Is.True);
        }

        [UnityTest]
        public IEnumerator MinerSlot_FreightCaveCanBeEnteredAndCartSupportsPlayer()
        {
            yield return EnterQuarry();
            var battle = Object.FindAnyObjectByType<BattleSceneController>();
            var sim = ReadBattleField<BattleSimulation>(battle, "_simulation");
            var terrain = ReadBattleField<BattleTerrain>(battle, "_battleTerrain");
            var player = sim.State.GetTeam(BattleTeamId.Player).Units[0];
            var motor = ReadBattleField<Dictionary<string, UnitMotor>>(battle, "_unitMotors")[player.UnitId];
            var mines = ReadBattleField<Dictionary<int, GameObject>>(battle, "_mineVisuals")
                .Values.Select(mine => (Vector2)mine.transform.position).ToArray();
            var cart = GameObject.Find("quarry_ore_cart").GetComponent<SpriteRenderer>().bounds;
            bool OnCart(Vector2 position)
            {
                var feet = position.y - motor.Profile.HalfHeight;
                return position.x > cart.min.x + .12f && position.x < cart.max.x - .12f
                    && feet > cart.min.y + .18f && feet <= cart.max.y + .1f;
            }
            var route = PlanQuarryRoute(terrain.Grid, motor, mines, 1, OnCart);
            ReplayQuarryRoute(battle, sim, motor, terrain.Grid, route, "freight");
            Assert.That(OnCart(player.Position) && motor.IsGrounded(player.Position), Is.True);
            Assert.That(player.Health, Is.EqualTo(player.MaxHealth));
            Debug.Log($"Entered the right freight cave and stood on the cart at {player.Position}.");
            bool OutsideCave(Vector2 position) => position.x < 9.3f && position.y < -3.1f;
            var exit = PlanQuarryRoute(terrain.Grid, motor, mines, 1, OutsideCave);
            ReplayQuarryRoute(battle, sim, motor, terrain.Grid, exit, "freight-exit");
            Assert.That(OutsideCave(player.Position) && motor.IsGrounded(player.Position), Is.True);
            Assert.That(player.Health, Is.EqualTo(player.MaxHealth));
            Debug.Log($"Returned from the right freight cave to the main shaft at {player.Position}.");
        }

        [UnityTest]
        public IEnumerator MinerSlot_PlayerShotDetonatesMine()
        {
            yield return EnterQuarry();
            var battle = Object.FindAnyObjectByType<BattleSceneController>();
            var sim = ReadBattleField<BattleSimulation>(battle, "_simulation");
            var terrain = ReadBattleField<BattleTerrain>(battle, "_battleTerrain");
            var player = sim.State.GetTeam(BattleTeamId.Player).Units[0];
            var motor = ReadBattleField<Dictionary<string, UnitMotor>>(battle, "_unitMotors")[player.UnitId];
            var mines = ReadBattleField<Dictionary<int, GameObject>>(battle, "_mineVisuals");
            Assert.That(mines, Has.Count.EqualTo(3));
            var target = mines.OrderByDescending(pair => pair.Value.transform.position.x).First();
            Vector2 targetPosition = target.Value.transform.position;
            var minePositions = mines.Values.Select(mine => (Vector2)mine.transform.position).ToArray();
            var weapon = SelectQuarryWeapon(battle, "weapon.impulse");
            var probe = new TrajectoryProbe(terrain.Grid, Physics2D.gravity, QuarryTick,
                BattleSimulation.ProjectileSubStepLength, terrain.Grid.WorldMinY);
            var approach = PlanQuarryRoute(terrain.Grid, motor, minePositions, 1, position =>
                Vector2.Distance(position, targetPosition) is > 2.6f and < 5f &&
                TryQuarryShot(probe, weapon, position, targetPosition, out _));
            ReplayQuarryRoute(battle, sim, motor, terrain.Grid, approach, "mine-approach");
            Assert.That(TryQuarryShot(probe, weapon, player.Position, targetPosition, out var shot), Is.True);
            Assert.That(mines.ContainsKey(target.Key), Is.True);
            var exploded = false;
            sim.ProjectileExploded += (id, _) => exploded |= id == target.Key;
            CaptureQuarryFrame(battle, "mine/000.png");
            Assert.That(sim.TryFire(shot).Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickQuarryEffect(battle, sim, "mine", 24);
            Assert.That(exploded, Is.True, "The shot must detonate the actual planted mine.");
            Assert.That(mines.ContainsKey(target.Key), Is.False);
        }

        private static bool TryQuarryShot(TrajectoryProbe probe, WeaponDefinition weapon, Vector2 position,
            Vector2 targetPosition, out AimState aim)
        {
            var delta = targetPosition - position;
            var baseAngle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            for (var angle = baseAngle - 12f; angle <= baseAngle + 50f; angle += 3f)
            {
                var direction = (Vector2)(Quaternion.Euler(0, 0, angle) * Vector2.right);
                for (var speed = 6f; speed <= weapon.MaxPower; speed += 1f)
                {
                    var report = probe.Simulate(position + direction * 0.45f, direction * speed, weapon.GravityScale,
                        weapon.ProjectileRadius, weapon.TimeoutSeconds, TrajectoryObstacles.TerrainOnly(targetPosition), weapon);
                    if (report.EndKind == TrajectoryEndKind.Terrain && report.DistanceToTarget < 0.8f &&
                        Vector2.Distance(report.EndPoint, position) > 2.15f)
                    {
                        aim = new AimState(position, direction, speed, true);
                        return true;
                    }
                }
            }
            aim = default;
            return false;
        }

        [UnityTest]
        public IEnumerator MinerSlot_EastLipRejectsJumpButLowerDriftIsOpen()
        {
            yield return EnterQuarry();
            var battle = Object.FindAnyObjectByType<BattleSceneController>();
            var sim = ReadBattleField<BattleSimulation>(battle, "_simulation");
            var grid = ReadBattleField<BattleTerrain>(battle, "_battleTerrain").Grid;
            var player = sim.State.GetTeam(BattleTeamId.Player).Units[0];
            var motor = ReadBattleField<Dictionary<string, UnitMotor>>(battle, "_unitMotors")[player.UnitId];
            var mines = ReadBattleField<Dictionary<int, GameObject>>(battle, "_mineVisuals")
                .Values.Select(m => (Vector2)m.transform.position).ToArray();
            bool OnShoulder(Vector2 pos) => Mathf.Abs(pos.x - QuarryPoint(1589,0).x) < .11f &&
                Mathf.Abs(pos.y - motor.Profile.HalfHeight - QuarryPoint(0,523).y) < .07f;
            var approach = PlanQuarryRoute(grid, motor, mines, 0, OnShoulder);
            ReplayQuarryRoute(battle, sim, motor, grid, approach, "east-approach");
            Assert.That(OnShoulder(player.Position), Is.True);
            Assert.That(sim.TryStartJump(1), Is.EqualTo(BattleJumpOutcome.Jumped));
            var maxFeet = player.Position.y - motor.Profile.HalfHeight;
            for (int i = 0; i < 360; i++)
            {
                sim.Tick(QuarryTick);
                maxFeet = Mathf.Max(maxFeet, player.Position.y - motor.Profile.HalfHeight);
                if (i % 8 == 0) CaptureQuarryFrame(battle,$"east-jump/{i:D3}.png");
                if (motor.IsStable) break;
            }
            Assert.That(motor.IsStable, Is.True);
            Assert.That(maxFeet, Is.LessThan(QuarryPoint(0,444).y));
            var retreat = PlanQuarryRoute(grid, motor, mines, 0, pos => pos.x > QuarryPoint(1750,0).x &&
                pos.y < QuarryPoint(0,458).y);
            ReplayQuarryRoute(battle, sim, motor, grid, retreat, "east-heading");
            Debug.Log($"East attempt peaked {QuarryPoint(0,444).y-maxFeet:F2} below lip; explored lower heading.");
        }

        [UnityTest]
        public IEnumerator MinerSlot_DrillOpensMarkedEarthPlug()
        {
            yield return EnterQuarry();
            var battle = Object.FindAnyObjectByType<BattleSceneController>();
            var sim = ReadBattleField<BattleSimulation>(battle, "_simulation");
            var terrain = ReadBattleField<BattleTerrain>(battle, "_battleTerrain");
            var player = sim.State.GetTeam(BattleTeamId.Player).Units[0];
            var motor = ReadBattleField<Dictionary<string, UnitMotor>>(battle, "_unitMotors")[player.UnitId];
            var minePositions = ReadBattleField<Dictionary<int, GameObject>>(battle, "_mineVisuals")
                .Values.Select(mine => (Vector2)mine.transform.position).ToArray();
            var plug = new Vector2(3.88f, -3.13f);
            var samples = new[] { plug, plug + Vector2.left * .18f, plug + Vector2.right * .18f };
            Assert.That(samples.All(terrain.Grid.IsSolidWorld), Is.True, "The marked dirt starts as terrain.");
            var route = PlanQuarryRoute(terrain.Grid, motor, minePositions, 1,
                position => Mathf.Abs(position.x - plug.x) < .45f && position.y < plug.y - 1.3f &&
                    Vector2.Distance(position, plug) < 3.45f);
            ReplayQuarryRoute(battle, sim, motor, terrain.Grid, route, "drill-approach");
            var drill = SelectQuarryWeapon(battle, "weapon.bur");
            CaptureQuarryFrame(battle, "drill/000.png");
            var result = sim.TryFire(new AimState(player.Position, plug - player.Position, drill.MaxPower, true));
            Assert.That(result.Outcome, Is.EqualTo(BattleFireOutcome.Fired));
            TickQuarryEffect(battle, sim, "drill", 31);
            Assert.That(samples.Any(terrain.Grid.IsSolidWorld), Is.False, "The drill must remove the marked earth from collision.");
            Assert.That(terrain.Grid.Raycast(plug + Vector2.down * .42f, plug + Vector2.up * .42f, out _), Is.False);
        }

        private static WeaponDefinition SelectQuarryWeapon(BattleSceneController battle, string weaponId)
        {
            var inventory = ReadBattleField<WeaponInventoryRuntime>(battle, "_inventory");
            var index = inventory.Weapons.ToList().FindIndex(weapon => weapon.WeaponId == weaponId);
            Assert.That(index, Is.GreaterThanOrEqualTo(0));
            var select = typeof(BattleSceneController).GetMethod("SelectWeapon",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            select.Invoke(battle, new object[] { index });
            return inventory.Selected;
        }

        private static void TickQuarryEffect(BattleSceneController battle, BattleSimulation sim, string shot, int frames)
        {
            for (var frame = 1; frame <= frames; frame++)
            {
                sim.Tick(.099f);
                CaptureQuarryFrame(battle, $"{shot}/{frame:D3}.png");
            }
        }

        private IEnumerator EnterQuarry()
        {
            MenuSceneController.EnsureCreated();
            Click("Play Button");
            Click("Campaign Mode Tab Bosses");
            Click("Boss Slot 3");
            _startedHunterBattle = true;
            GameObject.Find("Start Miner Battle").GetComponent<Button>().onClick.Invoke();

            var deadline = Time.realtimeSinceStartup + 50f;
            while (SceneManager.GetActiveScene().name != GameSceneNames.Battle && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(GameSceneNames.Battle));
            yield return null;
            Assert.That(GameSessionContext.SelectedArenaId, Is.EqualTo(GameSessionContext.QuarryMinerArenaId));
        }

        private static float ReplayQuarryRoute(BattleSceneController battle, BattleSimulation sim, UnitMotor motor,
            TerrainGrid grid, IReadOnlyList<QuarryMove> moves, string routeName, bool stopForDeadline = false)
        {
            var frame = 0;
            var elapsedTicks = 0;
            CaptureQuarryFrame(battle, routeName + "/000.png");
            foreach (var move in moves)
            {
                if (stopForDeadline && sim.MovementTimeRemaining < 2.6f) break;
                if (move.Jump)
                {
                    sim.Walk(0, QuarryTick);
                    Assert.That(sim.TryStartJump(move.Direction), Is.EqualTo(BattleJumpOutcome.Jumped));
                }
                else
                {
                    sim.Walk(move.Direction, QuarryTick);
                }

                for (var i = 0; i < 300; i++)
                {
                    sim.Tick(QuarryTick);
                    if (++elapsedTicks % (stopForDeadline ? 60 : 15) == 0)
                        CaptureQuarryFrame(battle, $"{routeName}/{++frame:D3}.png");
                    if (motor.IsStable && (move.Jump ||
                        move.Direction * (motor.Position.x - move.Position.x) >= -grid.CellSize.x * 0.1f))
                        break;
                }

                // A landing on an edge can change the next jump. Replan the
                // multi-turn traversal from the actual settled position.
                if (stopForDeadline && Vector2.Distance(motor.Position, move.Position) >= 0.12f) break;
                Assert.That(Vector2.Distance(motor.Position, move.Position), Is.LessThan(0.24f),
                    $"{routeName}: {motor.Position} differs from the planned landing {move.Position}.");
            }

            sim.Walk(0, QuarryTick);
            CaptureQuarryFrame(battle, $"{routeName}/{++frame:D3}.png");
            return elapsedTicks * QuarryTick;
        }

        private readonly struct QuarryMove
        {
            public QuarryMove(int direction, bool jump, Vector2 position)
            {
                Direction = direction;
                Jump = jump;
                Position = position;
            }

            public int Direction { get; }
            public bool Jump { get; }
            public Vector2 Position { get; }
        }

        private static IReadOnlyList<QuarryMove> PlanQuarryRoute(TerrainGrid grid, UnitMotor start,
            IReadOnlyList<Vector2> minePositions, int side, Func<Vector2, bool> goal, bool allowNoRoute = false)
        {
            var jumps = new JumpCandidateGenerator(grid, start.Profile, PrototypeArchetypeLibrary.PlayerArchetype, grid.WorldMinY);
            var pending = new Queue<(Vector2 position, QuarryMove[] path)>();
            var visited = new HashSet<(int x, int y)>();
            pending.Enqueue((start.Position, Array.Empty<QuarryMove>()));
            var highest = start.Position;
            while (pending.Count > 0)
            {
                var (position, path) = pending.Dequeue();
                if (!visited.Add((Mathf.RoundToInt(position.x / 0.1f), Mathf.RoundToInt(position.y / 0.1f))))
                    continue;
                if (position.y > highest.y)
                    highest = position;
                if (goal(position))
                    return path;

                foreach (var direction in new[] { 1, -1 })
                {
                    var walker = new UnitMotor(grid, start.Profile, position, grid.WorldMinY);
                    for (var tick = 0; tick < (side == 0 ? 96 : 24) && walker.IsStable; tick++)
                    {
                        walker.Walk(direction, QuarryTick);
                        if (side == 0 && tick == 23 && walker.IsStable)
                            Enqueue(walker.Position, direction, false);
                    }
                    for (var tick = 0; tick < 240 && !walker.IsStable; tick++)
                    {
                        if (walker.Step(QuarryTick) == MotorStepOutcome.FellOutOfBounds)
                            break;
                    }
                    if (walker.IsStable)
                        Enqueue(walker.Position, direction, false);
                    if (jumps.TryJumpLanding(position, direction, out var landing))
                        Enqueue(landing, direction, true);
                }

                void Enqueue(Vector2 destination, int direction, bool jump)
                {
                    if (destination.x * side < -1f || Vector2.Distance(position, destination) < 0.025f ||
                        minePositions.Any(mine => Vector2.Distance(destination, mine) < 1.55f &&
                            !grid.Raycast(mine, destination, out _)))
                        return;
                    pending.Enqueue((destination, path.Append(new QuarryMove(direction, jump, destination)).ToArray()));
                }
            }
            if (allowNoRoute) return null;
            Assert.Fail($"No ordinary route from {start.Position} on side {side}. Highest reached {highest}.");
            return Array.Empty<QuarryMove>();
        }

        private static void CaptureQuarryFrame(BattleSceneController battle, string name)
        {
            var output = Environment.GetEnvironmentVariable("GAME_UI_QA_OUTPUT");
            if (string.IsNullOrEmpty(output))
                return;
            var path = Path.Combine(output, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            ReadBattleField<BattleTerrain>(battle, "_battleTerrain").FlushTextureUploads();
            typeof(BattleSceneController).GetMethod("UpdateRopeVisual",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(battle, null);
            typeof(BattleSceneController).GetMethod("RenderHud",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(battle, null);
            CaptureBattle(battle, path);
        }

        private static void VerifyQuarryWideFrame(BattleSceneController battle)
        {
            var camera = ReadBattleField<Camera>(battle, "_camera");
            var terrain = ReadBattleField<BattleTerrain>(battle, "_battleTerrain");
            var previousAspect = camera.aspect;
            var refresh = typeof(BattleSceneController).GetMethod("RefreshCameraFrameForViewport",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            try
            {
                camera.aspect = 1560f / 720f;
                refresh.Invoke(battle, null);
                var maxZoomOut = ReadBattleField<float>(battle, "_maximumCameraSize");
                Assert.That(camera.orthographicSize, Is.EqualTo(maxZoomOut).Within(.01f));
                foreach (var viewportX in new[] { .01f, .99f })
                {
                    Vector2 world = camera.ViewportToWorldPoint(new Vector3(viewportX, .1f, 10f));
                    Assert.That(terrain.Grid.IsSolidWorld(world), Is.True, "Stone should reach both viewport edges.");
                }
                var output = Environment.GetEnvironmentVariable("GAME_UI_QA_OUTPUT");
                if (!string.IsNullOrEmpty(output))
                {
                    Directory.CreateDirectory(output);
                    CaptureBattle(battle, Path.Combine(output, "quarry-miner-wide.png"), 1560);
                    var west = GameObject.Find("quarry_west_flank").GetComponent<SpriteRenderer>().bounds;
                    var east = GameObject.Find("quarry_east_flank").GetComponent<SpriteRenderer>().bounds;
                    const int height = 720;
                    var width = Mathf.CeilToInt((east.max.x - west.min.x) * height / (2f * maxZoomOut));
                    camera.aspect = (float)width / height;
                    refresh.Invoke(battle, null);
                    Assert.That(camera.orthographicSize, Is.EqualTo(maxZoomOut).Within(.01f));
                    Assert.That(camera.WorldToViewportPoint(west.min).x, Is.GreaterThanOrEqualTo(-.0001f));
                    Assert.That(camera.WorldToViewportPoint(east.max).x, Is.LessThanOrEqualTo(1.0001f));
                    CaptureBattle(battle, Path.Combine(output, "quarry-miner-panorama.png"), width);
                }
            }
            finally
            {
                camera.aspect = previousAspect;
                refresh.Invoke(battle, null);
            }
        }
    }
}
