using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.App;
using Game.Core;
using Game.Data.Save;
using Game.Data.Progression;
using Game.Gameplay.Battle.Assembly;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Net;
using Game.Gameplay.Battle.Motion;
using Game.Gameplay.Battle.Projectiles;
using Game.Gameplay.Battle.Runtime;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Terrain;
using Game.Gameplay.Battle.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Game.EditorTools
{
    public static class WeaponAuditCapture
    {
        private const string Menu = "Game/Playtest/Capture Weapon Audit";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static EventTrigger runner;
        private const string Pending = "WeaponAuditCapture.PendingRequest";
        private const string CommandLineFlag = "WeaponAuditCapture.CommandLine";

        public static void RunFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, "-weaponAuditRequest");
            var file = i >= 0 && i + 1 < args.Length ? args[i + 1] : "Temp/weapon-audit-request.json";
            if (!File.Exists(file)) throw new FileNotFoundException("Missing weapon audit request", file);
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Menu/MenuScene.unity");
            SessionState.SetString(Pending, Path.GetFullPath(file));
            SessionState.SetBool(CommandLineFlag, true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void ResumeAfterReload()
        {
            EditorApplication.update -= PollPendingRequest;
            EditorApplication.update += PollPendingRequest;
        }

        private static void PollPendingRequest()
        {
            var file = SessionState.GetString(Pending, "");
            if (file.Length == 0 || !EditorApplication.isPlaying || !Application.isPlaying) return;
            SessionState.EraseString(Pending);
            try { StartCapture(file); }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        [Serializable]
        private sealed class Request
        {
            public string output = "";
            public string[] weapons = Array.Empty<string>();
            public SaveWeaponProgressData[] progression = Array.Empty<SaveWeaponProgressData>();
            public int width = 960;
            public int fps = 15;
            public float fireDistance = 3.1f;
        }

        [MenuItem(Menu, true)]
        private static bool CanRun() => EditorApplication.isPlaying && runner == null;

        [MenuItem(Menu)]
        public static void Run() => StartCapture("Temp/weapon-audit-request.json");

        private static void StartCapture(string requestPath)
        {
            if (!CanRun()) throw new InvalidOperationException("Enter Play Mode before starting a capture.");
            var request = JsonUtility.FromJson<Request>(File.ReadAllText(requestPath));
            if (string.IsNullOrWhiteSpace(request.output) || request.fps < 5 || request.fps > 60 || request.width < 320)
                throw new ArgumentException("The request requires an output directory, width >= 320 and FPS from 5 to 60.");
            Directory.CreateDirectory(request.output);
            var owner = new GameObject("Weapon audit recorder");
            Object.DontDestroyOnLoad(owner);
            runner = owner.AddComponent<EventTrigger>();
            if (!Application.isBatchMode) EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
            runner.StartCoroutine(Supervise(request));
        }

        private static IEnumerator Supervise(Request request)
        {
            var previousDelta = Time.captureDeltaTime;
            bool success = true;
            try
            {
                Time.captureDeltaTime = 1f / 60f;
                yield return RunWithErrorHandler(Record(request), ex =>
                {
                    success = false;
                    File.WriteAllText(Path.Combine(request.output, "error.txt"), ex.ToString());
                    Debug.LogException(ex);
                });
            }
            finally
            {
                Time.captureDeltaTime = previousDelta;
                Object.Destroy(runner.gameObject);
                runner = null;
                if (SessionState.GetBool(CommandLineFlag, false))
                {
                    SessionState.EraseBool(CommandLineFlag);
                    EditorApplication.delayCall += () => EditorApplication.Exit(success ? 0 : 1);
                }
            }
        }

        private static IEnumerator RunWithErrorHandler(IEnumerator routine, Action<Exception> onFailure)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(routine);
            try
            {
                while (stack.Count > 0)
                {
                    var current = stack.Peek();
                    bool more;
                    try { more = current.MoveNext(); }
                    catch (Exception ex) { onFailure(ex); break; }
                    if (!more)
                    {
                        (stack.Pop() as IDisposable)?.Dispose();
                        continue;
                    }
                    var yielded = current.Current;
                    if (yielded is AsyncOperation || yielded is CustomYieldInstruction) yield return yielded;
                    else if (yielded is IEnumerator nested) stack.Push(nested);
                    else yield return yielded;
                }
            }
            finally { while (stack.Count > 0) (stack.Pop() as IDisposable)?.Dispose(); }
        }

        private static IEnumerator Record(Request request)
        {
            var definitions = PrototypeWeaponLibrary.CreateAll().Append(PrototypeWeaponLibrary.CreateHunterEncounterBlaster())
                .ToDictionary(w => w.WeaponId);
            var ids = request.weapons == null || request.weapons.Length == 0 ? definitions.Keys.ToArray() : request.weapons;
            if (ids.Distinct().Count() != ids.Length) throw new ArgumentException("Duplicate weapon ID in request.");
            var completed = new List<string>();
            var failed = new List<string>();
            AppServices.Initialize();
            var realProgress = WeaponProgressionBridge.Resolver;
            var previousSpecies = GameSessionContext.SelectedDroidId;
            var overrides = (request.progression ?? Array.Empty<SaveWeaponProgressData>()).ToDictionary(p => p.weaponId);
            // Reading a legacy save migrates its lists. Remember which scenario was requested before migration.
            var legacyRepair = overrides.TryGetValue("weapon.heal", out var repair) && repair.rank == 10
                && repair.branch == (int)WeaponUpgradeBranch.B
                && (repair.evolutionChoices == null || repair.evolutionChoices.Count == 0)
                && (repair.specialUpgrades == null || repair.specialUpgrades.Count == 0);
            foreach (var progress in overrides.Values) progress.EnsureDefaults();
            try
            {
                WeaponProgressionBridge.Resolver = id => overrides.TryGetValue(id, out var progress) ? progress : null;
                foreach (var id in ids)
                {
                    File.WriteAllText(Path.Combine(request.output, "current.txt"), id);
                    if (!definitions.TryGetValue(id, out var definition) || Directory.Exists(Path.Combine(request.output, id)))
                    {
                        failed.Add(id);
                        Debug.LogWarning("Unknown weapon or capture directory already exists: " + id);
                        continue;
                    }
                    Exception failure = null;
                    yield return RunWithErrorHandler(OpenRangeAndRecord(request, definition, legacyRepair && id == "weapon.heal"), ex => failure = ex);
                    if (failure == null) completed.Add(id);
                    else
                    {
                        failed.Add(id);
                        var folder = Path.Combine(request.output, id);
                        Directory.CreateDirectory(folder);
                        File.WriteAllText(Path.Combine(folder, "error.txt"), failure.ToString());
                        Debug.LogWarning("Weapon audit capture failed for " + id + ": " + failure.Message);
                    }
                }
            }
            finally { WeaponProgressionBridge.Resolver = realProgress; GameSessionContext.SelectDroid(previousSpecies); }
            File.WriteAllLines(Path.Combine(request.output, "completed.txt"), completed);
            File.WriteAllLines(Path.Combine(request.output, "failed.txt"), failed);
            if (failed.Count > 0) throw new InvalidOperationException("Incomplete clips: " + string.Join(", ", failed));
            File.WriteAllLines(Path.Combine(request.output, "complete.txt"), completed);
        }

        private static IEnumerator OpenRangeAndRecord(Request request, WeaponDefinition weapon, bool legacyRepair)
        {
            const double timeoutSeconds = 60d;
            if (SceneManager.GetActiveScene().name != GameSceneNames.Menu)
            {
                var load = SceneManager.LoadSceneAsync(GameSceneNames.Menu, LoadSceneMode.Single);
                if (load == null) throw new InvalidOperationException("Cannot load the menu before opening the range.");
                var menuDeadline = EditorApplication.timeSinceStartup + timeoutSeconds;
                while (!load.isDone && EditorApplication.timeSinceStartup < menuDeadline) yield return null;
                var menu = SceneManager.GetActiveScene();
                if (!load.isDone || !menu.isLoaded || menu.name != GameSceneNames.Menu)
                    throw new TimeoutException($"Return to menu timed out: scene={menu.name} progress={load.progress:F2}");
                // Allow Start and the destruction queue for the outgoing scene to finish.
                yield return null;
            }

            GameSessionContext.SelectDroid("raccoon");
            var menuHandle = SceneManager.GetActiveScene().handle;
            if (!EditorApplication.ExecuteMenuItem("Tools/Game/Weapon Audit Range"))
                throw new InvalidOperationException("The Weapon Audit Range menu command is unavailable.");
            var rangeDeadline = EditorApplication.timeSinceStartup + timeoutSeconds;
            while (EditorApplication.timeSinceStartup < rangeDeadline)
            {
                yield return null;
                var active = SceneManager.GetActiveScene();
                if (!active.isLoaded || active.handle == menuHandle || active.name != GameSceneNames.Battle) continue;
                var scene = Object.FindAnyObjectByType<BattleSceneController>();
                if (!scene || scene.gameObject.scene != active || !scene.IsWeaponAuditRange
                    || Field<BattleSimulation>(scene, "_simulation") == null) continue;
                    yield return RecordClip(request, scene, weapon, legacyRepair);
                yield break;
            }
            throw new TimeoutException("Weapon Audit Range did not initialize in 60 real seconds; active scene=" + SceneManager.GetActiveScene().name);
        }

        private static T Field<T>(object target, string name) =>
            (T)target.GetType().GetField(name, Private).GetValue(target);

        private static object Call(object target, string name, params object[] args) =>
            target.GetType().GetMethod(name, Private | BindingFlags.Public).Invoke(target, args);

        private static IEnumerator RecordClip(Request request, BattleSceneController scene, WeaponDefinition weapon, bool legacyRepair)
        {
            var id = weapon.WeaponId;
            var sim = Field<BattleSimulation>(scene, "_simulation");
            for (var i = 0; i < 180 && sim.HasActiveMotion; i++) yield return null;
            var player = sim.State.GetUnit(sim.State.Turn.ActiveUnitId);
            var enemy = sim.State.GetTeam(BattleTeamId.Opponent).Units.First();
            var terrain = Field<BattleTerrain>(scene, "_battleTerrain").Grid;
            var distance = id is "weapon.plasma-sword" or "weapon.bur" or "weapon.c4" or "weapon.self-destruct" ? 1.25f : 3.8f;
            float side = player.Position.x < (terrain.WorldMaxX + terrain.WorldMinX) * .5f ? 1f : -1f;
            if (id is "weapon.mortira" or "weapon.bur-rocket") distance = 10f;
            if (id == "weapon.laser-fence") distance = 6.5f;
            if (id == "weapon.spider-mine") distance = 12.5f;
            if (id == "weapon.fire-gun") distance = request.fireDistance;
            if (id is "weapon.virus" or "weapon.repair-jammer" or "weapon.electric-harpoon") distance = 1.8f;
            var x = player.Position.x + side * distance;
            if (terrain.TryFindSurfaceBelow(x, player.Position.y + 2f, 8f, out var floor))
                scene.TryPositionAuditUnit(enemy.UnitId, new Vector2(x, floor + .65f));
            for (var i = 0; i < 12; i++) yield return null;
            var frostAlly = id == "weapon.cryo-grenade"
                ? sim.State.GetTeam(BattleTeamId.Player).Units.First(u => u != player) : null;
            if (frostAlly != null)
                scene.TryPositionAuditUnit(frostAlly.UnitId, enemy.Position + Vector2.left * side * 0.70f);
            string fixtureGeometry = null;
            if (id is "weapon.rope" or "weapon.sky-hook" or "weapon.rail-rifle")
            {
                if (!scene.TrySelectAuditWeapon("weapon.titanium-barrier")) throw new InvalidOperationException("Cannot select overhead anchor.");
                var ledge = id == "weapon.rail-rifle" ? player.Position + new Vector2(side * 2.3f, .70f)
                    : player.Position + new Vector2(id == "weapon.rope" ? side * .8f : 0f, 2.4f);
                Call(scene, "SetTitaniumBarrierPlacement", ledge, id == "weapon.rail-rifle" ? Vector2.up : Vector2.right);
                Call(scene, "Fire");
                yield return null;
                if (id == "weapon.sky-hook")
                {
                    var motor = Field<Dictionary<string, UnitMotor>>(scene, "_unitMotors")[enemy.UnitId];
                    var profile = motor.Profile;
                    var targetX = player.Position.x + side * .12f;
                    var top = float.NegativeInfinity;
                    for (float dx = -profile.HalfWidth; dx <= profile.HalfWidth + terrain.CellSize.x; dx += terrain.CellSize.x)
                    {
                        var column = targetX + Mathf.Min(dx, profile.HalfWidth);
                        if (terrain.TryFindSurfaceBelow(column, ledge.y + 2.5f, 4f, out var hit))
                            top = Mathf.Max(top, hit);
                    }
                    if (!float.IsFinite(top)) throw new InvalidOperationException("No physical platform beneath the capture target.");
                    var place = new Vector2(targetX, top + profile.HalfHeight + terrain.CellSize.y * .15f);
                    // The rocket releases a passenger immediately when the next body position overlaps terrain.
                    // Check the same whole-body collision function for the entire initial lift, including the plate corners.
                    for (float dy = 0; dy < 3f; dy += terrain.CellSize.y * .5f)
                        if ((bool)Call(sim, "BodyOverlapsTerrain", place + Vector2.up * dy, profile.HalfWidth, profile.HalfHeight))
                            throw new InvalidOperationException("Obstructed sky-hook passenger corridor at " + (place + Vector2.up * dy));
                    if (!scene.TryPositionAuditUnit(enemy.UnitId, place)
                        || !(bool)Call(sim, "IsSkyHookBodyTouching", new Vector2(player.Position.x, place.y), enemy))
                        throw new InvalidOperationException("Target is outside the real rocket hitbox.");
                    fixtureGeometry = $"rocket x={player.Position.x:F3}; ledge top={top:F3}; target={place:F3}; body half-size={profile.HalfWidth:F3},{profile.HalfHeight:F3}";
                }
            }
            Vector2? cargoMine = null;
            if (id == "weapon.ufo-carrier")
            {
                if (!scene.TrySelectAuditWeapon("weapon.mine")) throw new InvalidOperationException("Cannot select carrier cargo.");
                sim.MineDeployed += e => cargoMine = e.Point;
                Call(scene, "Fire");
                for (var i = 0; i < 360 && (!cargoMine.HasValue || sim.HasProjectilesInFlight); i++) yield return null;
                if (!cargoMine.HasValue) throw new InvalidOperationException("The carrier's mine did not land.");
            }
            var selected = false;
            for (var i = 0; i < 360 && !selected; i++)
            {
                selected = scene.TrySelectAuditWeapon(id);
                if (!selected) yield return null;
            }
            if (!selected) throw new InvalidOperationException($"Cannot select {id}; team={sim.State.Turn.ActiveTeam} motion={sim.HasActiveMotion} effect={sim.HasActiveWeaponEffect} projectiles={sim.ProjectilesInFlight} committed={sim.IsAttackCommitted}");
            if (id == "weapon.heal")
            {
                player.ApplyDamage(legacyRepair ? player.Health - 2 : player.MaxHealth / 3, "audit setup");
                Call(scene, "RefreshUnitViews");
            }
            var startingHealth = player.Health;
            Vector2? drillAimPoint = null;
            if (id == "weapon.bur-rocket")
            {
                // Choose a solid pocket in the actual arena floor, with material below and along the shot.
                for (float d = 3.2f; d <= 5f && !drillAimPoint.HasValue; d += .25f)
                {
                    var probeX = player.Position.x + d * side;
                    if (!terrain.TryFindSurfaceBelow(probeX, player.Position.y + 1.4f, 5f, out var surface)) continue;
                    var point = new Vector2(probeX, surface - .35f);
                    if (terrain.IsSolidWorld(point) && terrain.IsSolidWorld(point + new Vector2(side * .6f, -.35f)))
                        drillAimPoint = point;
                }
                if (!drillAimPoint.HasValue) throw new InvalidOperationException("No drillable floor pocket on the line of fire.");
            }
            var cam = Camera.main;
            var center = Vector2.Lerp(player.Position, enemy.Position, id == "weapon.mortira" ? .19f : .4f) + Vector2.up * .45f;
            if (drillAimPoint.HasValue) center = Vector2.Lerp(player.Position, drillAimPoint.Value, .65f);
            Vector2 focus = cam.WorldToScreenPoint(center);
            Call(scene, "AdjustCameraZoom", 2.65f - cam.orthographicSize, focus);
            cam.transform.position = new Vector3(center.x, center.y, cam.transform.position.z);
            Call(scene, "ClampCameraToArena");
            var restingSize = cam.orthographicSize;
            var restingCenter = (Vector2)cam.transform.position;
            var clampView = (Action)Delegate.CreateDelegate(typeof(Action), scene,
                typeof(BattleSceneController).GetMethod("ClampCameraToArena", Private));
            var lastAction = restingCenter;
            var lastActionTick = -1000;
            var output = Path.Combine(request.output, id);
            Directory.CreateDirectory(output);
            var frame = 0;
            var views = Field<Dictionary<int, GameObject>>(scene, "_projectileVisuals");
            var events = new List<string>();
            void Log(string s) => events.Add(frame + "\t" + s);
            if (fixtureGeometry != null) Log(fixtureGeometry);
            var shotCount = 0;
            var serialChargeStates = new List<int>();
            var firingPoseCorrect = true;
            var targetDamage = 0;
            var observedEffect = false;
            var playerStart = player.Position;
            var enemyStart = enemy.Position;
            var frostCase = id is "weapon.freeze" or "weapon.cryo-grenade" || (request.progression ?? Array.Empty<SaveWeaponProgressData>())
                .Any(progress => progress.weaponId == id && progress.evolutionChoices.Exists(choice => choice.optionId == "spider-freeze"));
            var allyChilled = false;
            var poisonCase = id == "weapon.toxic" || (request.progression ?? Array.Empty<SaveWeaponProgressData>())
                .Any(progress => progress.weaponId == id && progress.evolutionChoices.Exists(choice =>
                    choice.optionId is "toxic-release" or "spider-poison"));
            var empCase = id == "weapon.emp";
            var elementalFx = false;
            var elementalCells = 0;
            var elementTurn = sim.State.Turn.TurnNumber;
            Vector2? toxicPoint = null;
            var toxicImpactFrame = -1000;
            var poisonWalkDirection = 0;
            var manuallySteppingToxicTurn = false;
            var newcomer = poisonCase && id == "weapon.toxic"
                ? sim.State.GetTeam(BattleTeamId.Player).Units.FirstOrDefault(unit => unit != player) : null;
            var newcomerMotor = newcomer == null ? null : Field<Dictionary<string, UnitMotor>>(scene, "_unitMotors")[newcomer.UnitId];
            var latePoison = false;
            var shockMotor = empCase ? Field<Dictionary<string, UnitMotor>>(scene, "_unitMotors")[enemy.UnitId] : null;
            var shockHop = false;
            sim.ImpactResolved += impact =>
            {
                if (impact.Weapon?.WeaponId != id || !poisonCase) return;
                toxicPoint = impact.Point;
                toxicImpactFrame = frame;
            };
            var fireTargetMotor = id == "weapon.fire-gun"
                ? Field<Dictionary<string, UnitMotor>>(scene, "_unitMotors")[enemy.UnitId] : null;
            var fireHops = 0;
            var fireCells = 0;
            var fireTargetWasRising = false;
            var fireOnBody = false;
            var checkBodyFlames = frostCase || id is "weapon.incendiary-grenade" or "weapon.fire-gun";
            var targetView = checkBodyFlames ? GameObject.Find(enemy.UnitId).GetComponent<BattleUnitView>() : null;
            var targetSprites = new List<SpriteRenderer>();
            var wallX = playerStart.x + side * 2.3f;
            var railCrossedWall = false;
            var bounceCount = 0;
            var fragmentCount = 0;
            var fragmentSpan = 0f;
            var targetExchanged = false;
            var drillCells = 0;
            var lastDrillFrame = -1;
            var drillFrames = 0;
            var drillSpan = 0f;
            Vector2? tunnelStart = null;
            bool drillBlast = false;
            bool IsDrilling() => id == "weapon.bur-rocket" && sim.Projectiles.Count > 0 && sim.Projectiles[0].IsTraversingTerrain;
            sim.TerrainCellsDestroyed += (_, cells) =>
            {
                if (IsDrilling()) drillCells += cells;
                if (fireTargetMotor != null) fireCells += cells;
                if (frostCase || poisonCase || empCase) elementalCells += cells;
            };
            sim.TerrainCraterApplied += (_, point, _) =>
            {
                if (IsDrilling())
                {
                    tunnelStart ??= point;
                    drillSpan = Mathf.Max(drillSpan, Vector2.Distance(tunnelStart.Value, point));
                    if (frame != lastDrillFrame)
                    {
                        lastDrillFrame = frame;
                        drillFrames++;
                        Log($"drilling point={point:F3} removedCells={drillCells} tunnelSpan={drillSpan:F2}");
                    }
                }
                if (id == "weapon.rail-rifle" && !railCrossedWall && Mathf.Abs(point.x - wallX) < .55f)
                {
                    railCrossedWall = true;
                    Log("bolt penetrated barrier at " + point);
                }
            };
            sim.ShotFired += (_, w, _) =>
            {
                if (w.WeaponId == id) shotCount++;
                Log("shot " + w.WeaponId);
                if (id != "weapon.blaster-caset" || w.WeaponId != id) return;
                var shooter = (BattleUnitPresenter)Call(scene, "GetActivePresenter");
                var mount = Field<SpriteRenderer>(shooter.View, "_weaponRenderer");
                var spent = mount.GetComponentsInChildren<SpriteRenderer>()
                    .Count(light => light.enabled && light.name.StartsWith("Spent Charge Lamp ", StringComparison.Ordinal));
                serialChargeStates.Add(3 - spent);
                Log("serial charge lamps lit=" + (3 - spent));
            };
            sim.ProjectileSpawned += p =>
            {
                string sprite = views.TryGetValue(p.Id, out var visual) && visual
                    ? visual.GetComponentInChildren<SpriteRenderer>()?.sprite?.texture?.name : null;
                if (id == "weapon.ion-shotgun" && visual)
                {
                    var pellet = visual.GetComponentInChildren<SpriteRenderer>();
                    if (!pellet || pellet.color != Color.black) throw new InvalidOperationException("Missing black pellet");
                    sprite = $"black pellet, width {pellet.bounds.size.x:F3}";
                }
                if (p.Definition.ProjectileId.Contains("mortira.fragment")) fragmentCount++;
                Log("projectile " + p.Id + " " + p.Position + " artwork=" + sprite + " type=" + p.Definition.ProjectileId);
            };
            sim.ProjectileExploded += (i, _) =>
            {
                if (id == "weapon.bur-rocket" && drillCells > 0) drillBlast = true;
                Log("exploded " + i);
            };
            sim.ImpactResolved += e =>
            {
                if (id == "weapon.self-destruct" && e.Weapon?.WeaponId == id) observedEffect = true;
                Log("impact " + e.Point);
            };
            sim.DamageApplied += (_, e) =>
            {
                if (e.TargetUnitId == enemy.UnitId && e.Damage > 0) targetDamage += e.Damage;
                Log("damage " + e.TargetUnitId + " " + e.Damage + " " + e.SourceId);
            };
            var repairTurns = new HashSet<int>();
            var previousRepairHp = startingHealth;
            var repairTurnAtFire = sim.State.Turn.TurnNumber;
            var initialRepair = false;
            sim.HealthRestored += recovery =>
            {
                if (id == "weapon.heal" && recovery.Team == player.TeamId && sim.State.Turn.ActiveUnitId == player.UnitId
                    && recovery.Amount > 0 && player.Health - previousRepairHp == recovery.Amount)
                {
                    var turn = sim.State.Turn.TurnNumber;
                    if (turn == repairTurnAtFire) initialRepair = true;
                    else if (turn > repairTurnAtFire && initialRepair) repairTurns.Add(turn);
                    Log($"owner repair turn={turn} HP {previousRepairHp}->{player.Health} (+{recovery.Amount})");
                    previousRepairHp = player.Health;
                }
                else Log("health restored " + recovery.Amount);
            };
            sim.CoverDeployed += _ => Log("cover deployed");
            Vector2? mine = null;
            Vector2? field = null;
            Vector2? magnet = null;
            var fence = new List<Vector2>();
            var fencePlacedTick = -1;
            var deviceId = -1;
            sim.MineDeployed += e => { mine = e.Point; Log("mine deployed " + e.Point); };
            sim.GroundObjectCarried += (_, held) => Log("cargo held=" + held);
            var mineTriggered = false;
            var mineBlasted = false;
            sim.MineTriggered += _ => { mineTriggered = true; Log("mine triggered"); };
            sim.ProjectileExploded += (_, _) => { if (mineTriggered) mineBlasted = true; };
            var spiderHops = 0;
            var spiderRaised = false;
            var lastSpiderHopFrame = -1000;
            var spiderLegFrames = new HashSet<string>();
            sim.GroundObjectRepositioned += e =>
            {
                if (id != "weapon.spider-mine") return;
                lastAction = e.Point;
                lastActionTick = Mathf.RoundToInt(frame * 60f / request.fps);
                if (!terrain.TryFindSurfaceBelow(e.Point.x, e.Point.y + .1f, 1.5f, out var surface)) return;
                var raised = e.Point.y - surface > .22f;
                if (raised && !spiderRaised && frame - lastSpiderHopFrame >= request.fps * 1.5f)
                {
                    lastSpiderHopFrame = frame;
                    spiderHops++;
                    Log("crawler airborne " + spiderHops);
                }
                spiderRaised = raised;
            };
            sim.ForceFieldDeployed += e => { field = e.Point; Log("field deployed " + e.Point); };
            sim.ForceFieldAbsorbed += (_, _) => { observedEffect = true; Log("field absorbed"); };
            sim.ChargeDeployed += _ => Log("charge deployed");
            sim.GrounderDeployed += e => { magnet = e.Point; deviceId = e.Id; Log("grounder deployed " + e.Point); };
            sim.PlacedDeviceHealthChanged += (device, hp, max) =>
            {
                if (device == deviceId && hp < max) { observedEffect = true; Log("magnet intercepted physical round"); }
            };
            sim.LaserFenceNodeDeployed += e => { fence.Add(e.Point); Log("fence node " + e.Point); };
            sim.LaserFenceLinkSpent += (_, _) => { observedEffect = true; Log("enemy crossed fence"); };
            sim.TurnTransferred += (a,b) => Log("transferred " + a + " to " + b);
            sim.TurnAdvanced += (team, why) => Log("turn " + team + " " + why);
            sim.OwnerRepositioned += a =>
            {
                Log("repositioned " + a);
                if (id == "weapon.swap-jump")
                {
                    targetExchanged = Vector2.Distance(enemy.Position, playerStart) < .7f
                        && Vector2.Distance(enemy.Position, enemyStart) > 1f && Vector2.Distance(player.Position, playerStart) > 1f;
                    Log("exchange owner " + playerStart + " -> " + player.Position + "; target " + enemyStart + " -> " + enemy.Position);
                }
            };
            sim.LinearWeaponEffectStarted += _ => Log("linear effect");
            sim.SwordSwingStarted += _ => Log("sword swing");
            sim.FireBlobSpawned += _ => Log("fire blob");
            var presenter = (BattleUnitPresenter)Call(scene, "GetActivePresenter");
            var direction = (enemy.Position - (player.Position + Vector2.up * .25f)).normalized;
            if (weapon.GravityScale > 0) direction = new Vector2(side, .32f).normalized;
            if (id == "weapon.fire-gun" && distance > 4f)
                direction = (enemy.Position + Vector2.up * (distance * 0.24f) - (Vector2)presenter.View.WeaponMuzzlePosition).normalized;
            if (drillAimPoint.HasValue) direction = (drillAimPoint.Value - (player.Position + Vector2.up * .35f)).normalized;
            if (id == "weapon.rail-rifle")
                direction = (enemy.Position + Vector2.up * .15f - (Vector2)presenter.View.WeaponMuzzlePosition).normalized;
            if (id == "weapon.sky-hook") direction = new Vector2(side, .1f).normalized;
            if (id == "weapon.rope") direction = new Vector2(side * .35f, 1).normalized;
            if (id == "weapon.hopping-grenade") direction = new Vector2(side, .85f).normalized;
            if (id == "weapon.titanium-disc") direction = (enemy.Position - presenter.View.WeaponMuzzlePosition).normalized;
            if (id == "weapon.mortira") direction = new Vector2(side, .65f).normalized;
            if (id == "weapon.laser-fence") direction = new Vector2(side * .1f, -1f).normalized;
            var power = Mathf.Clamp(7.5f, weapon.MinPower, weapon.MaxPower);
            void Aim(Vector2 vector)
            {
                presenter.SetFacing(vector.x < 0 ? -1 : 1);
                if (id == "weapon.titanium-barrier")
                {
                    Call(scene, "SetTitaniumBarrierPlacement", player.Position + new Vector2(side * 1.8f, 1f), Vector2.right);
                    return;
                }
                if (!BattleSimulation.RequiresAim(weapon)) return;
                typeof(BattleSceneController).GetField("_aimState", Private).SetValue(scene,
                    new AimState(presenter.View.FirePoint.position, vector, power, true));
                Call(scene, "FaceUnitTowardAim", presenter);
            }
            var controls = (IBattleCommandTarget)scene;
            var horizontal = typeof(BattleSceneController).GetField("_controlledUiHorizontalInput", Private);
            var vertical = typeof(BattleSceneController).GetField("_ropeVerticalInput", Private);
            void Pilot(Vector2 delta)
            {
                horizontal.SetValue(scene, Mathf.Abs(delta.x) < .12f ? 0 : (int)Mathf.Sign(delta.x));
                vertical.SetValue(scene, Mathf.Abs(delta.y) < .12f ? 0 : -(int)Mathf.Sign(delta.y));
            }
            bool cargoPicked = false, cargoDropped = false, secondFence = false, targetApproached = false;
            var end = 1.65f + Mathf.Min(11.5f, Mathf.Max(3f, weapon.TimeoutSeconds + 1f));
            if (id == "weapon.spider-mine") end = Mathf.Max(end, 7.5f);
            if (id is "weapon.fire-gun" or "weapon.incendiary-grenade") end = Mathf.Max(end, 10.5f);
            if (legacyRepair) end = Mathf.Max(end, 9f);
            var ticks = Mathf.CeilToInt(end * 60f);
            var contactTick = -1;
            var blastTick = -1;
            var captureTick = 0;
            sim.ProjectileExploded += (_, _) => { if (contactTick >= 0) blastTick = captureTick; };
            var batch = Application.isBatchMode;
            var width = batch ? request.width : Mathf.Min(request.width, Screen.width);
            var height = Mathf.RoundToInt(width * (batch ? 9f / 16f : Screen.height / (float)Screen.width));
            var screen = batch ? null : RenderTexture.GetTemporary(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
            var small = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var previousTarget = cam.targetTexture;
            var overlays = Object.FindObjectsByType<Canvas>()
                .Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay)
                .Select(c => (canvas: c, camera: c.worldCamera, distance: c.planeDistance)).ToArray();
            if (batch)
            {
                cam.targetTexture = small;
                foreach (var entry in overlays)
                {
                    entry.canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    entry.canvas.worldCamera = cam;
                    entry.canvas.planeDistance = cam.nearClipPlane + .1f;
                }
            }
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            var endOfFrame = new WaitForEndOfFrame();
            try
            {
                for (var tick = 0; tick < ticks; tick++)
                {
                    captureTick = tick;
                    if (checkBodyFlames && tick >= 72)
                    {
                        targetView.GetComponentsInChildren(false, targetSprites);
                        fireOnBody |= targetSprites.Any(r => r.enabled && r.sprite &&
                            r.sprite.texture.name is "flame_atlas" or "smolder_atlas");
                    }
                    if (tick > 72 && (frostCase || poisonCase || empCase))
                    {
                        if (frostAlly != null) allyChilled |= sim.IsUnitChilled(frostAlly.UnitId);
                        var name = frostCase ? "Frost Cloud and Surface"
                            : poisonCase ? "Toxic Cloud and Pool" : "EMP Arc Discharge";
                        if (!elementalFx && GameObject.Find(name) != null)
                        {
                            elementalFx = true;
                            Log("elemental visual " + name);
                        }
                        shockHop |= shockMotor != null && targetDamage > 0 && shockMotor.Velocity.y > .10f;
                    }
                    if (newcomerMotor != null && !latePoison && toxicPoint.HasValue && frame >= toxicImpactFrame + 21)
                    {
                        if (sim.State.Turn.TurnNumber == elementTurn)
                        {
                            // The range normally passes the opponent's turn immediately.
                            // Hold that turn open for this real walk across the pool boundary.
                            scene.enabled = false;
                            manuallySteppingToxicTurn = true;
                            sim.AdvanceTurnDueToNoUsableWeapon();
                        }
                        if (poisonWalkDirection == 0 && sim.State.Turn.TurnNumber == elementTurn + 1
                            && !sim.IsUnitPoisoned(newcomer.UnitId))
                        {
                            var edgeX = toxicPoint.Value.x - side * (weapon.ImpactRadius + 0.16f);
                            if (terrain.TryFindSurfaceBelow(edgeX, toxicPoint.Value.y + 0.5f, 2f, out var approachFloor)
                                && scene.TryPositionAuditUnit(newcomer.UnitId,
                                    new Vector2(edgeX, approachFloor + newcomerMotor.Profile.HalfHeight + .015f)))
                            {
                                poisonWalkDirection = (int)side;
                                newcomerMotor.ResetWalk();
                                Log("late visitor approaches in the next turn");
                            }
                        }
                        if (poisonWalkDirection != 0)
                        {
                            newcomerMotor.Walk(poisonWalkDirection, 1f / 60f);
                            newcomer.MoveTo(newcomerMotor.Position);
                            latePoison = sim.IsUnitPoisoned(newcomer.UnitId);
                            if (latePoison) Log("late visitor poisoned by ground contact");
                        }
                    }
                    if (manuallySteppingToxicTurn) Call(sim, "TickWorld", 1f / 60f);
                    if (fireTargetMotor != null && tick > 72)
                    {
                        var rising = fireTargetMotor.Velocity.y > .10f;
                        if (rising && !fireTargetWasRising)
                        {
                            fireHops++;
                            Log($"target hot-ground hop {fireHops} health={enemy.Health}");
                        }
                        fireTargetWasRising = rising;
                    }
                    if (id == "weapon.spider-mine" && mine.HasValue && !mineTriggered)
                    {
                        foreach (var crawler in Field<Dictionary<int, GameObject>>(scene, "_mineVisuals").Values)
                        {
                            var legs = crawler.GetComponent<SpriteRenderer>()?.sprite?.texture?.name;
                            if (legs != null && legs.Contains("_frame_") && spiderLegFrames.Add(legs))
                                Log("crawler legs " + legs);
                        }
                    }
                    if (ProjectileBounceRules.UsesGroundFuse(id) && contactTick < 0 && sim.Projectiles.Count > 0)
                    {
                        var rolling = sim.Projectiles[0];
                        if (rolling.BounceCount > 0 || rolling.IsRestingFuse)
                        {
                            contactTick = tick;
                            Log("first terrain contact at tick " + tick);
                        }
                    }
                    if (tick < 72)
                    {
                        var t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(53f, 71f, tick));
                        cam.orthographicSize = Mathf.Lerp(.99f, restingSize, t);
                        var pos = Vector2.Lerp(player.Position, restingCenter, t);
                        cam.transform.position = new Vector3(pos.x, pos.y, cam.transform.position.z);
                    }
                    if (tick == 0) Aim(new Vector2(-direction.x, direction.y));
                    if (tick == 36) Aim(direction);
                    if (tick == 22 || tick == 50)
                    {
                        var mount = Field<SpriteRenderer>(presenter.View, "_weaponRenderer");
                        Log("pose facing=" + player.FacingDirectionX + " artwork=" + mount?.sprite?.texture?.name
                            + " angle=" + mount?.transform.eulerAngles.z + " renderer=" + (mount && mount.enabled));
                    }
                    if (tick == 47 && BattleSimulation.IsMarkedStrikeWeapon(weapon) && sim.TrySetOrbitalTarget(enemy.Position))
                        Call(scene, "ShowOrbitalTargetMarker", enemy.Position);
                    if (id == "weapon.titanium-barrier" && tick == 55)
                        Call(scene, "SetTitaniumBarrierPlacement", player.Position + new Vector2(side * 1.8f, 1f), Vector2.right);
                    if (tick == 72) { Log("fire input"); Call(scene, "Fire"); }
                    if (tick == 73)
                    {
                        var held = Field<SpriteRenderer>(presenter.View, "_weaponRenderer");
                        var visible = held && held.enabled && held.sprite;
                        var emitter = id is "weapon.bur" or "weapon.impulse" or "weapon.ion-shotgun" or "weapon.rail-rifle"
                            or "weapon.mortira" or "weapon.emp" or "weapon.freeze" or "weapon.fire-gun"
                            or "weapon.toxic" or "weapon.blaster-caset" or "weapon.rope" or "weapon.electric-harpoon";
                        var thrown = id is "weapon.granata" or "weapon.sticky-grenade" or "weapon.hopping-grenade"
                            or "weapon.cryo-grenade" or "weapon.incendiary-grenade" or "weapon.titanium-disc";
                        if (emitter || thrown) firingPoseCorrect = visible == emitter;
                        Log("after trigger held=" + (visible ? held.sprite.name : "none"));
                    }
                    if (tick >= 112 && mine.HasValue && !targetApproached && (id is "weapon.mine" or "weapon.guardian-drone"))
                    {
                        scene.TryPositionAuditUnit(enemy.UnitId, mine.Value + new Vector2(side * .65f, .45f));
                        targetApproached = true;
                    }
                    if (id == "weapon.spider-mine" && tick == 319 && mine.HasValue && !mineTriggered)
                    {
                        var targetX = lastAction.x + side * .8f;
                        if (terrain.TryFindSurfaceBelow(targetX, lastAction.y + 1.2f, 3f, out var targetFloor))
                            scene.TryPositionAuditUnit(enemy.UnitId, new Vector2(targetX, targetFloor + .55f));
                    }
                    if (tick == 146 && (field.HasValue || magnet.HasValue))
                    {
                        var device = (field ?? magnet).Value;
                        var start = device + new Vector2(side * 3.5f, field.HasValue ? .3f : 1.4f);
                        if (magnet.HasValue)
                        {
                            var shotgun = Field<Dictionary<string, WeaponDefinition>>(scene, "_weaponsById")["weapon.ion-shotgun"];
                            new ProjectileWeaponEffect().Fire(new WeaponFireContext(shotgun, enemy.UnitId,
                                start, Vector2.left * side, shotgun.MinPower, sim));
                            Log("incoming opposing catalog ion volley");
                        }
                        else
                        {
                            var round = ProjectileDefinition.CreateRuntime("projectile.weapon.impulse", .1f, .1f, 3f, 24, .45f);
                            sim.Spawn(new ProjectileSpawnRequest(round, enemy.UnitId, start, Vector2.left * side * 8f, .2f, Color.white));
                            Log("incoming opposing energy round");
                        }
                    }
                    if (fence.Count == 1 && tick > 140 && !secondFence && !sim.HasProjectilesInFlight && scene.TrySelectAuditWeapon(id))
                    {
                        Aim(new Vector2(side, .22f).normalized);
                        Call(scene, "Fire");
                        secondFence = true;
                    }
                    if (fence.Count == 2 && fencePlacedTick < 0) fencePlacedTick = tick;
                    if (fencePlacedTick >= 0 && tick == fencePlacedTick + 30)
                    {
                        var midpoint = (fence[0] + fence[1]) * .5f;
                        scene.TryPositionAuditUnit(enemy.UnitId, midpoint + Vector2.up * 1.65f);
                        Field<Dictionary<string, UnitMotor>>(scene, "_unitMotors")[enemy.UnitId].WakeIfUnsupported();
                        Log("target approaching link length=" + Vector2.Distance(fence[0], fence[1]));
                    }
                    if (id == "weapon.hopping-grenade" && tick == 85 && sim.CanContinueHoppingGrenade())
                    {
                        var hops = sim.Projectiles[0].HopsRemaining;
                        Call(scene, "Fire");
                        observedEffect = sim.Projectiles.Count > 0 && sim.Projectiles[0].HopsRemaining < hops;
                        if (observedEffect) Log("midair hop consumed");
                    }
                    if (id == "weapon.sky-hook" && tick % 6 == 0 && sim.Projectiles.Count > 0)
                    {
                        var rocket = sim.Projectiles[0];
                        if (!rocket.IsSkyHookArming && rocket.Position.y <= enemyStart.y + 2f)
                            Log($"rocket {rocket.Position:F3}; target {enemy.Position:F3}; carried={rocket.SkyHookCarriedUnitId}");
                    }
                    if (id == "weapon.sky-hook" && !observedEffect && sim.Projectiles.Any(p => p.SkyHookCarriedUnitId == enemy.UnitId))
                    {
                        observedEffect = true;
                        Log("rocket carrying " + enemy.UnitId);
                    }
                    if (id == "weapon.ufo-carrier" && sim.HasPlayerCopter && cargoMine.HasValue && sim.Projectiles.Count > 0)
                    {
                        var copter = sim.Projectiles[0].Position;
                        if (sim.CopterHasCargo) cargoPicked = true;
                        if (!cargoPicked)
                        {
                            var delta = cargoMine.Value + Vector2.up * .25f - copter;
                            Pilot(delta);
                            if (Vector2.Distance(copter, cargoMine.Value) < .5f) Call(scene, "Fire");
                        }
                        else if (!cargoDropped)
                        {
                            var goal = cargoMine.Value + new Vector2(side * 2.25f, 1.25f);
                            Pilot(goal - copter);
                            if (Vector2.Distance(goal, copter) < .3f)
                            {
                                Call(scene, "Fire");
                                cargoDropped = true;
                                Pilot(Vector2.zero);
                            }
                        }
                    }
                    if (id == "weapon.rope" && !observedEffect && sim.IsPlayerRopeAttached)
                    {
                        observedEffect = true;
                        Log("rope attached " + sim.RopeAnchor);
                    }
                    if (tick == 200 && sim.IsPlayerRopeAttached) Call(scene, "Fire");
                    if (id == "weapon.titanium-disc" && sim.Projectiles.Count > 0 && sim.Projectiles[0].BounceCount > bounceCount)
                    {
                        bounceCount = sim.Projectiles[0].BounceCount;
                        Log("ricochet " + bounceCount + " " + sim.Projectiles[0].Position + " velocity=" + sim.Projectiles[0].Velocity);
                    }
                    if (id == "weapon.mortira" && sim.Projectiles.Count >= 2 && fragmentCount >= 2)
                    {
                        var span = Vector2.Distance(sim.Projectiles[0].Position, sim.Projectiles[1].Position);
                        if (fragmentSpan < .8f && span >= .8f) Log("fragments separated " + span + " world units");
                        fragmentSpan = Mathf.Max(fragmentSpan, span);
                    }
                    if (tick == 95 && (sim.HasPlayerBoost || sim.HasPlayerBomberCopter || sim.HasPlayerRopeTraversal))
                        Call(scene, "SetUiHorizontalInput", (int)side);
                    if (tick == 139 && sim.HasPlayerBomberCopter) Call(scene, "StopUiHorizontalInput", (int)side);
                    if (tick == 105 && sim.HasTurnTransferSelection) sim.SelectTurnTransferTarget(1);
                    if ((tick == 113 || tick == 145) && id == "weapon.titanium-disc")
                    {
                        Aim((enemy.Position - presenter.View.WeaponMuzzlePosition).normalized);
                        Log("throw input " + (shotCount + 1) + " turn=" + sim.State.Turn.TurnNumber);
                        Call(scene, "Fire");
                    }
                    if ((tick == 113 && (id is "weapon.teleport" or "weapon.boost" or "weapon.turn-transfer" or "weapon.blaster-caset"))
                        || (tick == 145 && id == "weapon.blaster-caset")
                        || (tick >= 130 && tick % 45 == 0 && sim.HasPlayerBomberCopter)) Call(scene, "Fire");
                    // There are two allied units. Advance ordinary turns until the owner has received both
                    // aftereffects, leaving a full second of game frames between player passes.
                    if (legacyRepair && initialRepair && repairTurns.Count < 2 && tick >= 145 && (tick - 145) % 65 == 0
                        && sim.State.Turn.ActiveTeam == BattleTeamId.Player)
                    {
                        Log($"pass turn={sim.State.Turn.TurnNumber} unit={sim.State.Turn.ActiveUnitId} ownerHP={player.Health}");
                        controls.EndTurn();
                    }
                    if (tick == 160 && (BattleSimulation.IsMarkedStrikeWeapon(weapon) || id == "weapon.self-destruct"))
                        controls.EndTurn();
                    if (tick >= 72)
                    {
                        // Retain the shooter for short shots; follow longer paths before they cross the edge.
                        // After impact keep its location framed long enough to see the result.
                        if (sim.Projectiles.Count > 0)
                        {
                            lastAction = sim.Projectiles[0].Position;
                            lastActionTick = tick;
                        }
                        var action = tick - lastActionTick < 65 ? lastAction : player.Position;
                        var delta = action - restingCenter;
                        var desired = Mathf.Clamp(Mathf.Max(restingSize, Mathf.Abs(delta.y) * .65f,
                            Mathf.Abs(delta.x) * .65f / cam.aspect), restingSize, restingSize * 1.8f);
                        var centerShift = new Vector2(
                            Mathf.Sign(delta.x) * Mathf.Max(0f, Mathf.Abs(delta.x) - desired * cam.aspect * .52f),
                            Mathf.Sign(delta.y) * Mathf.Max(0f, Mathf.Abs(delta.y) - desired * .47f));
                        var next = Vector2.Lerp(cam.transform.position, restingCenter + centerShift, .23f);
                        cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, desired, .23f);
                        cam.transform.position = new Vector3(next.x, next.y, cam.transform.position.z);
                        if (id == "weapon.spider-mine" && mine.HasValue && tick - lastActionTick < 65)
                        {
                            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, 1.45f, .65f);
                            var close = Vector2.Lerp(cam.transform.position, lastAction + new Vector2(side * .55f, .14f), .65f);
                            cam.transform.position = new Vector3(close.x, close.y, cam.transform.position.z);
                        }
                        clampView();
                    }
                    yield return batch ? null : endOfFrame;
                    if (tick == 0 || tick * request.fps / 60 != (tick - 1) * request.fps / 60)
                    {
                        if (batch)
                        {
                            Canvas.ForceUpdateCanvases();
                            cam.Render();
                        }
                        else
                        {
                            ScreenCapture.CaptureScreenshotIntoRenderTexture(screen);
                            if (SystemInfo.graphicsUVStartsAtTop)
                                Graphics.Blit(screen, small, new Vector2(1f, -1f), Vector2.up);
                            else Graphics.Blit(screen, small);
                        }
                        var old = RenderTexture.active;
                        try
                        {
                            RenderTexture.active = small;
                            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                            pixels.Apply(false);
                            File.WriteAllBytes(Path.Combine(output, frame.ToString("D4") + ".jpg"), pixels.EncodeToJPG(90));
                        }
                        finally { RenderTexture.active = old; }
                        frame++;
                    }
                }
                Log("final player=" + player.Position + " enemy=" + enemy.Position + " projectiles=" + sim.ProjectilesInFlight);
                if (contactTick >= 0) Log($"ground fuse {(blastTick - contactTick) / 60f:F3}s ({contactTick}..{blastTick} ticks)");
                if (fireTargetMotor != null)
                    Log($"fire ground cells={fireCells} hops={fireHops} bodyFlames={fireOnBody} damage={targetDamage}");
                if (frostCase || poisonCase || empCase)
                    Log($"element visual={elementalFx} terrain cells={elementalCells} shock hop={shockHop} late poison={latePoison}");
                if (frostAlly != null) Log($"ally chilled in grenade burst={allyChilled}");
                if (checkBodyFlames) Log($"target flame or smoke sprite visible={fireOnBody}");
                var outcome = id switch
                {
                    "weapon.spider-mine" => spiderHops >= 2 && spiderLegFrames.Count == 4 && mineBlasted && targetDamage > 0,
                    "weapon.mine" => mineTriggered && mineBlasted,
                    "weapon.granata" or "weapon.cryo-grenade" => contactTick >= 0 && Mathf.Abs(blastTick - contactTick - 180) <= 3,
                    "weapon.self-destruct" => observedEffect && targetDamage > 0,
                    "weapon.fire-gun" => fireHops >= 2 && fireCells > 0 && targetDamage > 0 && !fireOnBody,
                    "weapon.heal" => initialRepair && (!legacyRepair || repairTurns.Count == 2),
                    "weapon.bur-rocket" => drillCells > 0 && drillFrames >= 2 && drillSpan >= .5f && drillBlast,
                    "weapon.rail-rifle" => railCrossedWall && targetDamage > 0,
                    "weapon.titanium-disc" => shotCount == 3 && bounceCount == 0 && targetDamage > 0,
                    "weapon.mortira" => fragmentCount >= 2 && fragmentSpan >= .8f,
                    "weapon.swap-jump" => targetExchanged,
                    "weapon.laser-fence" => fence.Count >= 2 && observedEffect && targetDamage > 0,
                    "weapon.hopping-grenade" => observedEffect && shotCount >= 2,
                    "weapon.rope" or "weapon.sky-hook" or "weapon.force-field" or "weapon.grounder" => observedEffect,
                    "weapon.ufo-carrier" => cargoPicked && cargoDropped,
                    "weapon.guardian-drone" => mineTriggered && targetDamage > 0,
                    "weapon.blaster-caset" => serialChargeStates.SequenceEqual(new[] { 2, 1, 0 }),
                    _ => shotCount > 0
                };
                var elementalOutcome = !(frostCase || poisonCase || empCase) || elementalFx
                    && elementalCells == 0 && (frostAlly == null || allyChilled)
                    && (id != "weapon.toxic" || latePoison)
                    && (!empCase || shockHop && targetDamage > 0);
                if (!outcome || !firingPoseCorrect || !elementalOutcome || fireOnBody)
                {
                    Log("MISSING EXPECTED OUTCOME " + id);
                    throw new InvalidOperationException("Expected gameplay event did not occur for " + id + "; see events.txt.");
                }
            }
            finally
            {
                if (manuallySteppingToxicTurn && scene) scene.enabled = true;
                File.WriteAllLines(Path.Combine(output, "events.txt"), events);
                if (batch)
                {
                    foreach (var entry in overlays)
                    {
                        if (!entry.canvas) continue;
                        entry.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                        entry.canvas.worldCamera = entry.camera;
                        entry.canvas.planeDistance = entry.distance;
                    }
                    cam.targetTexture = previousTarget;
                }
                RenderTexture.ReleaseTemporary(small);
                if (screen) RenderTexture.ReleaseTemporary(screen);
                Object.Destroy(pixels);
            }
        }
    }
}
