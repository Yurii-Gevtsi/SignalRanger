using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.App;
using Game.Core;
using Game.Data.Save;
using Game.Gameplay.Battle.Assembly;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Net;
using Game.Gameplay.Battle.Runtime;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Terrain;
using Game.Gameplay.Battle.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using InputTouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Game.Tests.PlayMode
{
    /// <summary>
    /// Playtest findings checked in the production battle scene, where the presentation and the simulation run
    /// together: what the player sees in the hands, in flight and on the ground, and whether a turn comes back.
    /// </summary>
    public sealed class BattlePlaytestRegressionTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly string[] AnimatedDroidModels = { "02", "03", "04" };
        private static readonly string[] DragAimWeapons = { "weapon.titanium-disc", "weapon.granata" };
        private static readonly string[] JumpTrailDroidModels = { "04", "01" };
        private Func<string, bool> _previousUnlocks;
        private Func<string, SaveWeaponProgressData> _previousProgress;
        private string[] _previousOpponentWeapons;
        private string _previousDroid;
        private BattleSceneController _controller;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            AppServices.Initialize();
            _previousUnlocks = WeaponProgressionBridge.UnlockedResolver;
            _previousProgress = WeaponProgressionBridge.Resolver;
            _previousOpponentWeapons = GameSessionContext.SelectedOpponentWeaponIds;
            _previousDroid = GameSessionContext.SelectedDroidId;
            WeaponProgressionBridge.UnlockedResolver = _ => true;
            WeaponProgressionBridge.Resolver = _ => null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            SetOpponentWeapons(_previousOpponentWeapons);
            GameSessionContext.SelectDroid(_previousDroid);
            WeaponProgressionBridge.UnlockedResolver = _previousUnlocks;
            WeaponProgressionBridge.Resolver = _previousProgress;
            var battle = SceneManager.GetSceneByName(GameSceneNames.Battle);
            var cleanup = SceneManager.CreateScene("PlaytestRegressionCleanup" + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(cleanup);
            if (battle.IsValid() && battle.isLoaded)
                yield return SceneManager.UnloadSceneAsync(battle);
        }

        [UnityTest]
        public IEnumerator SelectedBattleDroid_AnimatesAndReturnsToIdle([ValueSource(nameof(AnimatedDroidModels))] string model)
        {
            GameSessionContext.SelectDroid($"droid.{model}");
            yield return Load(enabled: true);

            var unit = State.GetTeam(BattleTeamId.Player).Units[0];
            var player = GameObject.Find(unit.UnitId);
            var rig = player.transform.Find("Rig Visual");
            var animator = rig.GetComponent<Animator>();
            var renderer = rig.Find("Platform").GetComponent<SpriteRenderer>();
            var expected = Resources.Load<GameObject>($"Visuals/Characters/DroidRig{model}");
            Assert.That(expected, Is.Not.Null);
            Assert.That(animator.runtimeAnimatorController, Is.EqualTo(expected.GetComponent<Animator>().runtimeAnimatorController));
            var idleSprite = expected.transform.Find("Platform").GetComponent<SpriteRenderer>().sprite;
            Assert.That(renderer.sprite, Is.EqualTo(idleSprite));

            var commands = (IBattleCommandTarget)_controller;
            var separateIdlePose = model == "04";
            var upper = rig.Find("Upper Assembly")?.GetComponent<SpriteRenderer>();
            if (separateIdlePose) Assert.That(upper, Is.Not.Null, "the spider has a stationary upper layer");
            var upperSprite = upper != null ? upper.sprite : null;
            var upperPosition = upper != null ? upper.transform.localPosition : Vector3.zero;
            if (upper != null) Assert.That(upperSprite, Is.Not.Null);
            var expectedFrames = separateIdlePose ? 6 : 4;
            foreach (int direction in new[] { 1, -1 })
            {
                var visited = new HashSet<Sprite>();
                var startX = unit.Position.x;
                commands.SetWalkIntent(direction);
                try
                {
                    float deadline = Time.realtimeSinceStartup + 2f;
                    while (visited.Count < expectedFrames && Time.realtimeSinceStartup < deadline)
                    {
                        yield return null;
                        if (upper != null)
                        {
                            Assert.That(upper.sprite, Is.SameAs(upperSprite));
                            Assert.That(upper.transform.localPosition, Is.EqualTo(upperPosition));
                        }
                        if (animator.GetBool("IsMoving") && (!separateIdlePose || renderer.sprite != idleSprite))
                            visited.Add(renderer.sprite);
                    }
                }
                finally
                {
                    commands.SetWalkIntent(0);
                }

                Assert.That((unit.Position.x - startX) * direction, Is.GreaterThan(0.01f));
                Assert.That(visited.Count, Is.EqualTo(expectedFrames), "each locomotion sprite is presented in battle");
                if (!separateIdlePose) Assert.That(visited, Does.Contain(idleSprite));
                // Releasing input can leave the unit sliding on the training terrain before it settles.
                float stopDeadline = Time.realtimeSinceStartup + 4f;
                while ((animator.GetBool("IsMoving") || renderer.sprite != idleSprite)
                    && Time.realtimeSinceStartup < stopDeadline)
                    yield return null;
                Assert.That(animator.GetBool("IsMoving"), Is.False, "idle after the unit comes to rest");
                Assert.That(renderer.sprite, Is.EqualTo(idleSprite));
                var stoppedPosition = unit.Position;
                yield return new WaitForSecondsRealtime(0.15f);
                Assert.That(unit.Position.x, Is.EqualTo(stoppedPosition.x).Within(0.001f));
            }

            Select("weapon.impulse");
            var mount = player.transform.Find("Weapon Mount");
            Assert.That(Vector3.Distance(mount.position, rig.Find("WeaponCradle").position), Is.LessThan(0.002f));
        }

        [UnityTest]
        public IEnumerator JumpTrail_LightsAtTheSelectedDroidsNozzles([ValueSource(nameof(JumpTrailDroidModels))] string model)
        {
            GameSessionContext.SelectDroid($"droid.{model}");
            yield return Load(enabled: true);

            var unit = State.GetTeam(BattleTeamId.Player).Units[0];
            var player = GameObject.Find(unit.UnitId);
            var trails = player.GetComponentsInChildren<SpriteRenderer>(true)
                .Where(renderer => renderer.name == "Jump Jet Trail")
                .ToArray();
            Assert.That(trails.Any(renderer => renderer.enabled), Is.False, "no thrust while grounded");
            if (model == "04") CaptureDroidFlight(player.transform.Find("Rig Visual"), "standing");

            ((IBattleCommandTarget)_controller).Jump(1);
            var deadline = Time.realtimeSinceStartup + 3f;
            while (!trails.Any(renderer => renderer.enabled) && Time.realtimeSinceStartup < deadline)
                yield return null;

            var active = trails.Where(renderer => renderer.enabled && renderer.sprite != null).ToArray();
            Assert.That(active.Length, Is.EqualTo(model == "04" ? 4 : 1), "visible jet trails during a real jump");
            if (model == "04")
            {
                var nozzles = player.transform.Find("Rig Visual/JumpJetNozzles");
                Assert.That(nozzles, Is.Not.Null);
                Assert.That(active.Select(trail => trail.transform.parent).Distinct().Count(), Is.EqualTo(4));
                Assert.That(active[0].transform.parent, Is.Not.SameAs(active[1].transform.parent));
                Assert.That(Mathf.Abs(active[0].bounds.center.x - active[1].bounds.center.x), Is.GreaterThan(0.1f));
                foreach (var trail in active)
                {
                    var nozzle = trail.transform.parent;
                    Assert.That(nozzle.parent, Is.SameAs(nozzles));
                    Assert.That(trail.transform.position, Is.EqualTo(nozzle.position));
                    Assert.That(trail.bounds.center.y, Is.LessThan(nozzle.position.y));
                    var legHeight = player.transform.Find("Rig Visual/Platform").GetComponent<SpriteRenderer>().bounds.size.y;
                    Assert.That(trail.bounds.size.y, Is.LessThan(legHeight * 0.4f), "small exhaust below the legs");
                }
                yield return null;
                var rig = player.transform.Find("Rig Visual");
                var idle = Resources.Load<GameObject>("Visuals/Characters/DroidRig04")
                    .transform.Find("Platform").GetComponent<SpriteRenderer>().sprite;
                Assert.That(rig.Find("Platform").GetComponent<SpriteRenderer>().sprite, Is.SameAs(idle),
                    "powered flight uses the approved standing pose");
            }

            deadline = Time.realtimeSinceStartup + 4f;
            var captureFrame = 0;
            while (trails.Any(renderer => renderer.enabled) && Time.realtimeSinceStartup < deadline)
            {
                if (model == "04")
                {
                    var rig = player.transform.Find("Rig Visual");
                    Assert.That(trails.Count(renderer => renderer.enabled), Is.EqualTo(4), "all four jets stay synchronized");
                    Assert.That(rig.Find("Platform").GetComponent<SpriteRenderer>().sprite.name, Is.EqualTo("idle"));
                    if (captureFrame < 60 && captureFrame % 2 == 0) CaptureDroidFlight(rig, "jump_" + captureFrame.ToString("D3"));
                    captureFrame++;
                }
                yield return null;
            }
            Assert.That(trails.Any(renderer => renderer.enabled), Is.False, "thrust fades before landing");
        }

        [UnityTest]
        public IEnumerator SpiderPoweredHover_UsesFourSmallJetsAndTheStandingPoseWhileSteering()
        {
            GameSessionContext.SelectDroid("droid.04");
            yield return Load(enabled: true);
            var unit = State.GetTeam(BattleTeamId.Player).Units[0];
            var player = GameObject.Find(unit.UnitId);
            var rig = player.transform.Find("Rig Visual");
            var trails = rig.Find("JumpJetNozzles").GetComponentsInChildren<SpriteRenderer>(true);
            Assert.That(trails.Length, Is.EqualTo(4));
            Select("weapon.boost");
            FireAim(Vector2.up, 5f);
            var deadline = Time.realtimeSinceStartup + 2f;
            while (!Simulation.HasPlayerBoost && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(Simulation.HasPlayerBoost, Is.True, "actual powered hover started");
            var startX = unit.Position.x;
            ((IBattleCommandTarget)_controller).SetWalkIntent(1);
            for (var i = 0; i < 6; i++)
            {
                yield return new WaitForSecondsRealtime(.07f);
                Assert.That(trails.All(renderer => renderer.enabled && renderer.sprite != null), Is.True);
                Assert.That(rig.Find("Platform").GetComponent<SpriteRenderer>().sprite.name, Is.EqualTo("idle"));
                CaptureDroidFlight(rig, "hover_" + i.ToString("D3"));
            }
            Assert.That(unit.Position.x, Is.GreaterThan(startX + .05f), "standing flight art must retain real steering");
            ((IBattleCommandTarget)_controller).SetWalkIntent(0);
            deadline = Time.realtimeSinceStartup + 12f;
            while (Simulation.HasPlayerBoost && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(Simulation.HasPlayerBoost, Is.False);
            yield return null;
            Assert.That(trails.Any(renderer => renderer.enabled), Is.False, "no exhaust after fuel ends");
        }

        private static void CaptureDroidFlight(Transform rig, string name)
        {
            var folder = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,
                "../output/imagegen/droid4/production/flight/frames"));
            System.IO.Directory.CreateDirectory(folder);
            var holder = new GameObject("D4 Flight Evidence Camera");
            var camera = holder.AddComponent<Camera>();
            var target = RenderTexture.GetTemporary(512, 512, 24);
            var image = new Texture2D(512, 512, TextureFormat.RGBA32, false);
            var active = RenderTexture.active;
            try
            {
                if (Camera.main != null) camera.CopyFrom(Camera.main);
                var bounds = rig.Find("Platform").GetComponent<SpriteRenderer>().bounds;
                bounds.Encapsulate(rig.Find("Upper Assembly").GetComponent<SpriteRenderer>().bounds);
                camera.orthographic = true;
                camera.orthographicSize = bounds.extents.y * 1.5f;
                camera.transform.position = bounds.center + new Vector3(0, -.1f, -10);
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
                image.Apply();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".png"), image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(image);
                UnityEngine.Object.Destroy(holder);
            }
        }

        [UnityTest]
        public IEnumerator UnsupportedBattleDroid_UsesStarterRig()
        {
            GameSessionContext.SelectDroid("droid.05");
            yield return Load();

            var unit = State.GetTeam(BattleTeamId.Player).Units[0];
            var player = GameObject.Find(unit.UnitId);
            var starter = Resources.Load<GameObject>("Visuals/Characters/DroidRig").GetComponent<Animator>();
            Assert.That(player.GetComponentInChildren<Animator>().runtimeAnimatorController, Is.EqualTo(starter.runtimeAnimatorController));
        }

        [UnityTest]
        public IEnumerator GuardianDrone_FliesWithItsOwnSkinAndLeavesTheHandsAtOnce()
        {
            yield return Load();
            Select("weapon.guardian-drone");
            Assert.That(HeldWeaponVisible(), Is.True, "held before the throw");
            GameObject body = null;
            var visuals = Get<Dictionary<int, GameObject>>("_projectileVisuals");
            Simulation.ProjectileSpawned += projectile => body = visuals[projectile.Id];
            Set("_aimState", new AimState(Vector2.zero, Vector2.zero, 0f, false));
            Invoke("Fire");

            Assert.That(body, Is.Not.Null);
            var renderer = body.GetComponentInChildren<SpriteRenderer>();
            Assert.That(renderer.sprite, Is.Not.Null, "not the plain black ball");
            Assert.That(renderer.sprite.texture, Is.EqualTo(Resources.Load<Texture2D>("UI/Weapons/guardian_drone")));
            Assert.That(renderer.color, Is.EqualTo(Color.white));
            Assert.That(HeldWeaponVisible(), Is.False, "the hands are empty while it flies");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator AfterTheTurnsShot_TheHeldSkinAndAimStayHiddenWhenTheShellLands(
            [Values("weapon.granata", "weapon.titanium-disc", "weapon.cryo-grenade")] string weaponId)
        {
            yield return Load();
            Select(weaponId);
            Inventory.SetRemainingAmmo(Inventory.Selected, 5);
            Invoke("RefreshPlayerWeaponVisual");
            Assert.That(HeldWeaponVisible(), Is.True);
            FireAim(new Vector2(0.5f, 0.8f), 7f);
            Assert.That(HeldWeaponVisible(), Is.False, "hidden right after the shot");
            for (var tick = 0; tick < 2400 && Simulation.HasProjectilesInFlight; tick++) Simulation.Tick(1f / 120f);
            yield return null;

            Assume.That(State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player), "still the retreat of the player's turn");
            Assert.That(Get<bool>("_playerWeaponSelected"), Is.False, "nothing to aim with until the turn passes");
            Assert.That(HeldWeaponVisible(), Is.False, "the next item does not come back into the hands");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator PlacedDevices_StandOnTheGroundInsteadOfHalfSunkIntoIt(
            [Values("weapon.force-field", "weapon.grounder")] string weaponId)
        {
            yield return Load();
            Select(weaponId);
            Set("_aimState", new AimState(Vector2.zero, Vector2.zero, 0f, false));
            Invoke("Fire");

            var device = GameObject.Find(weaponId == "weapon.force-field" ? "Force Field Device" : "Grounder Placed");
            Assert.That(device, Is.Not.Null);
            var renderer = device.GetComponent<SpriteRenderer>();
            Assert.That(renderer.sprite, Is.Not.Null);
            var grid = Get<BattleTerrain>("_battleTerrain").Grid;
            Assert.That(grid.TryFindSurfaceBelow(renderer.bounds.center.x, renderer.bounds.max.y + 1f, 5f, out var surfaceY), Is.True);
            Assert.That(renderer.bounds.min.y, Is.EqualTo(surfaceY).Within(0.12f), "the bottom edge rests on the surface");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TerrainCrater_ReachesTheGpuTextureThroughTheRegionUpload()
        {
            yield return Load();
            var terrain = Get<BattleTerrain>("_battleTerrain");
            var grid = terrain.Grid;
            var unit = State.GetTeam(BattleTeamId.Player).Units[0];
            var point = Vector2.zero;
            for (var dx = 0.5f; dx < 8f && point == Vector2.zero; dx += 0.25f)
            {
                if (!grid.TryFindSurfaceBelow(unit.Position.x + dx, unit.Position.y + 3f, 10f, out var groundY)) continue;
                var candidate = new Vector2(unit.Position.x + dx, groundY - 0.2f);
                if (grid.IsSolidWorld(candidate) && grid.IsSolidWorld(candidate + Vector2.down * 0.2f)) point = candidate;
            }

            Assert.That(point, Is.Not.EqualTo(Vector2.zero), "a solid spot to cut");
            Assert.That(terrain.ApplyCraterAndGetDestroyedCellCount(point, 0.3f), Is.GreaterThan(0));
            terrain.FlushTextureUploads();

            var checkedVisuals = 0;
            foreach (var visual in (IList)typeof(BattleTerrain).GetField("_visuals", PrivateInstance).GetValue(terrain))
            {
                var type = visual.GetType();
                var texture = (Texture2D)type.GetProperty("Texture").GetValue(visual);
                var worldMin = (Vector2)type.GetProperty("WorldMin").GetValue(visual);
                var worldSize = (Vector2)type.GetProperty("WorldSize").GetValue(visual);
                var x = (int)type.GetProperty("TextureRectX").GetValue(visual)
                    + Mathf.FloorToInt((point.x - worldMin.x) / worldSize.x * (int)type.GetProperty("PixelWidth").GetValue(visual));
                var y = (int)type.GetProperty("TextureRectY").GetValue(visual)
                    + Mathf.FloorToInt((point.y - worldMin.y) / worldSize.y * (int)type.GetProperty("PixelHeight").GetValue(visual));
                if (texture == null || x < 0 || y < 0 || x >= texture.width || y >= texture.height) continue;

                Assert.That(ReadGpuAlpha(texture, x, y), Is.LessThan(0.05f), "the cut is on the GPU copy, not only on the CPU");
                checkedVisuals++;
            }

            Assert.That(checkedVisuals, Is.GreaterThan(0));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator IncendiaryDrops_ReachTheGroundAtOnceWithoutRisingFirst()
        {
            yield return Load();
            Select("weapon.incendiary-grenade");
            var drops = new List<FireBlobEvent>();
            Simulation.FireBlobSpawned += drops.Add;
            FireAim(new Vector2(0.4f, 0.6f), 6f);
            for (var tick = 0; tick < 2400 && drops.Count == 0; tick++) Simulation.Tick(1f / 120f);

            Assert.That(drops.Count, Is.EqualTo(8));
            Assert.That(drops, Has.All.Matches<FireBlobEvent>(drop => drop.TravelSeconds < 0.2f), "they land at once");
            Assert.That(drops, Has.All.Matches<FireBlobEvent>(drop => drop.InitialVelocity.y <= 0f), "none rises first");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator LaserFenceHull_AGrenadeComingToRestAgainstItLeavesItStanding()
        {
            yield return Load();
            var owner = State.GetTeam(BattleTeamId.Player).Units[0];
            Select("weapon.laser-fence");
            var nodes = new List<LaserFenceNodeDeployedEvent>();
            Simulation.LaserFenceNodeDeployed += nodes.Add;
            Set("_aimState", new AimState(owner.Position, Vector2.down, 4f, true));
            Invoke("Fire");
            for (var tick = 0; tick < 600 && nodes.Count < 1; tick++) Simulation.Tick(1f / 120f);
            Assert.That(nodes.Count, Is.EqualTo(1));

            var removed = 0;
            Simulation.LaserFenceNodeRemoved += _ => removed++;
            var enemy = State.GetTeam(BattleTeamId.Opponent).Units[0];
            Simulation.Spawn(new ProjectileSpawnRequest(
                Game.Gameplay.Battle.Projectiles.ProjectileDefinition.CreateRuntime("projectile.weapon.granata", 0.1f, 1f, 30f, 60, 1.2f),
                enemy.UnitId, nodes[0].Point + new Vector2(0.05f, 0.35f), new Vector2(-0.4f, 0f), 0.2f, Color.white));
            var closest = float.PositiveInfinity;
            for (var tick = 0; tick < 360; tick++)
            {
                Simulation.Tick(1f / 120f);
                var grenade = Simulation.Projectiles.FirstOrDefault(p => p.Definition.ProjectileId == "projectile.weapon.granata");
                if (grenade != null) closest = Mathf.Min(closest, Vector2.Distance(grenade.Position, nodes[0].Point));
            }

            Assert.That(closest, Is.LessThan(0.25f), "the grenade really touched the hull");
            Assert.That(removed, Is.Zero, "a touch is not a hit");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator Bot_PlacingAMineHandsTheTurnBack()
        {
            yield return Load(enabled: true, "weapon.mine");
            Time.timeScale = 4f;
            var mines = 0;
            Simulation.MineDeployed += _ => mines++;
            Simulation.AdvanceTurnDueToNoUsableWeapon();
            Assert.That(State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));
            var start = Time.realtimeSinceStartup;
            while (State.Turn.ActiveTeam == BattleTeamId.Opponent && Time.realtimeSinceStartup - start < 25f) yield return null;

            Assert.That(mines, Is.GreaterThan(0), "the bot placed a mine");
            Assert.That(State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player), "and the turn came back");
            Assert.That(Simulation.HasProjectilesInFlight || Simulation.HasActiveWeaponEffect || Simulation.HasActiveMotion,
                Is.False, "nothing keeps the player's turn busy");
        }

        [UnityTest]
        public IEnumerator DroneFlight_LeavesTheArenaFreeForTheCamera()
        {
            yield return Load(enabled: true);
            Select("weapon.bomber");
            Set("_aimState", new AimState(Vector2.zero, Vector2.zero, 0f, false));
            Invoke("Fire");
            yield return null;
            yield return null;
            Assert.That(Simulation.HasActiveControlledProjectile, Is.True);
            foreach (var point in new[] { new Vector2(0.5f, 0.5f), new Vector2(0.3f, 0.6f), new Vector2(0.7f, 0.4f) })
            {
                var data = new PointerEventData(EventSystem.current)
                {
                    position = new Vector2(Screen.width * point.x, Screen.height * point.y)
                };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(data, hits);
                Assert.That(hits, Is.Empty, "no interface covers the arena at " + point);
            }
        }

        [UnityTest]
        public IEnumerator PlacedMagnet_ShowsItsHealthAboveItAndKeepsTheTurn()
        {
            yield return Load();
            Select("weapon.grounder");
            Set("_aimState", new AimState(Vector2.zero, Vector2.zero, 0f, false));
            Invoke("Fire");
            Assert.That(State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player), "setting the magnet down keeps the turn");
            var magnet = GameObject.Find("Grounder Placed").GetComponent<SpriteRenderer>();
            var label = GameObject.Find("Device Health")?.GetComponent<TextMesh>();
            Assert.That(label, Is.Not.Null, "its health is shown");
            Assert.That(label.text, Is.EqualTo(State.GetTeam(BattleTeamId.Player).Units[0].MaxHealth.ToString()));
            Assert.That(label.transform.position.y, Is.GreaterThan(magnet.bounds.max.y), "above the magnet");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator DragAim_CameraMotionKeepsDisplayedShotAndReleaseFreezesIt(
            [ValueSource(nameof(DragAimWeapons))] string weaponId)
        {
            yield return Load();
            Select(weaponId);
#if UNITY_EDITOR
            // A batch-mode editor has no focused Game view. Route the virtual
            // pointer events to the player just as a standalone build does.
            var settings = InputSystem.settings;
            var previousFocus = settings.editorInputBehaviorInPlayMode;
            var previousBackground = settings.backgroundBehavior;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#endif
            var touch = InputSystem.AddDevice<Touchscreen>();
            var mouse = weaponId == "weapon.titanium-disc" ? InputSystem.AddDevice<Mouse>() : null;
            try
            {
                var center = new Vector2(Screen.width, Screen.height) * 0.5f;
                var position = center - new Vector2(0.18f, 0.08f) * Mathf.Min(Screen.width, Screen.height);
                IEnumerator Drag(InputTouchPhase phase, Vector2 point)
                {
                    if (mouse != null)
                        InputSystem.QueueStateEvent(mouse, new MouseState { position = point }
                            .WithButton(MouseButton.Left, phase != InputTouchPhase.Ended));
                    else
                        InputSystem.QueueStateEvent(touch, new TouchState
                            { touchId = 1, position = point, phase = phase });
                    yield return null;
                    Invoke("UpdateAim");
                }

                yield return null;
                Invoke("UpdateAim");
                yield return Drag(InputTouchPhase.Began, center);
                var circle = GameObject.Find("Aim Touch Circle")?.GetComponent<Image>();
                Assert.That(circle, Is.Not.Null, "a press shows the touch circle before the pull is valid");
                Assert.That(circle.isActiveAndEnabled, Is.True);
                Assert.That(circle.raycastTarget, Is.False);
                Assert.That(Vector2.Distance(circle.rectTransform.position, center), Is.LessThan(1f));
                var pointer = new object[] { false, false, false, Vector2.zero, false };
                typeof(BattleSceneController).GetMethod("TryReadPointer", PrivateInstance).Invoke(_controller, pointer);
                Assert.That(Get<bool>("_aimDragActive"), Is.True,
                    $"press at {center}, pointer [held, began, ended, position, over UI] = {string.Join(", ", pointer)}");
                yield return Drag(InputTouchPhase.Moved, center + Vector2.up * (0.015f * Mathf.Min(Screen.width, Screen.height)));
                Assert.That(Get<AimState>("_aimState").HasInput, Is.False, "a slight wobble is still a tap");
                yield return Drag(InputTouchPhase.Moved, position);
                Assert.That(Vector2.Distance(circle.rectTransform.position, position), Is.LessThan(1f));
                var aim = Get<AimState>("_aimState");
                Assert.That(aim.HasInput, Is.True, $"pull from {center} to {position}, screen {Screen.width}x{Screen.height}");
                Assert.That(Vector2.Angle(aim.Direction, center - position), Is.LessThan(0.1f),
                    "a down-left pull aims up-right");
                var camera = Get<Camera>("_camera");
                camera.transform.position += new Vector3(1.5f, 2f, 0f);
                camera.orthographicSize *= 0.8f;
                yield return Drag(InputTouchPhase.Stationary, position);
                var held = Get<AimState>("_aimState");
                Assert.That(Vector2.Distance(held.Direction, aim.Direction), Is.LessThan(0.001f));
                Assert.That(held.Power, Is.EqualTo(aim.Power).Within(0.001f));
                yield return Drag(InputTouchPhase.Ended, position);
                Assert.That(circle.isActiveAndEnabled, Is.False);
                Assert.That(Simulation.HasProjectilesInFlight, Is.False);
                Vector2? launched = null;
                Simulation.ProjectileSpawned += projectile => launched = projectile.Velocity;
                Invoke("Fire");
                Assert.That(launched.HasValue, Is.True);
                Assert.That(Vector2.Distance(launched.Value, held.Direction * held.Power), Is.LessThan(0.001f));
            }
            finally
            {
                InputSystem.RemoveDevice(touch);
                if (mouse != null) InputSystem.RemoveDevice(mouse);
#if UNITY_EDITOR
                settings.backgroundBehavior = previousBackground;
                settings.editorInputBehaviorInPlayMode = previousFocus;
#endif
            }
        }

        [UnityTest]
        public IEnumerator AimedShot_ReleasesAtHeldBodyOrGunOpening(
            [Values("weapon.bur-rocket", "weapon.missle", "weapon.granata", "weapon.hopping-grenade",
                "weapon.titanium-disc", "weapon.laser-fence", "weapon.teleport", "weapon.swap-jump",
                "weapon.impulse")] string weaponId)
        {
            yield return Load();
            Select(weaponId);
            var presenter = (BattleUnitPresenter)typeof(BattleSceneController)
                .GetMethod("GetActivePresenter", PrivateInstance).Invoke(_controller, null);
            var mount = presenter.View.transform.Find("Weapon Mount");
            var direction = new Vector2(1f, 0.7f).normalized;
            Set("_aimState", new AimState(presenter.State.Position, direction, 8f, true));
            Invoke("FaceUnitTowardAim", presenter);
            var heldCenter = (Vector2)mount.position;
            var release = weaponId == "weapon.impulse" ? presenter.View.WeaponMuzzlePosition : heldCenter;
            if (weaponId == "weapon.impulse")
                Assert.That(Vector2.Distance(release, heldCenter), Is.GreaterThan(0.1f), "separate round leaves the gun barrel");

            Vector2? spawned = null;
            Simulation.ProjectileSpawned += projectile => spawned ??= projectile.Position;
            Invoke("Fire");
            Assert.That(spawned.HasValue, Is.True);
            Assert.That(Vector2.Distance(spawned.Value, release), Is.LessThan(0.001f), weaponId);
        }

        [UnityTest]
        public IEnumerator ReversingAim_KeepsTheWeaponPivotOnTheDroid()
        {
            yield return Load();
            Select("weapon.bur");
            var presenter = (Game.Gameplay.Battle.Runtime.BattleUnitPresenter)
                typeof(BattleSceneController).GetMethod("GetActivePresenter", PrivateInstance).Invoke(_controller, null);
            var mount = presenter.View.transform.Find("Weapon Mount");
            var renderer = mount.GetComponent<SpriteRenderer>();
            var pivot = mount.localPosition;
            var hull = presenter.View.transform.Find("Rig Visual").GetComponentInChildren<SpriteRenderer>();
            var startingSide = presenter.State.FacingDirectionX;
            var paintedBarrel = Quaternion.Euler(0f, 0f, -15f) * Vector3.right;
            foreach (var aim in new[] { new Vector2(1f, 0.3f), Vector2.up, new Vector2(-1f, 0.3f),
                new Vector2(-1f, -0.3f), Vector2.down, new Vector2(1f, -0.3f) })
            {
                var direction = aim.normalized;
                var previousMirror = renderer.flipY;
                Set("_aimState", new AimState(presenter.State.Position, direction, 9f, true));
                Invoke("FaceUnitTowardAim", presenter);
                Assert.That(Vector3.Distance(mount.localPosition, pivot), Is.LessThan(0.0001f));
                if (presenter.State.FacingDirectionX == startingSide)
                    Assert.That(renderer.sortingOrder, Is.GreaterThan(hull.sortingOrder), "near-side grip is visible");
                else
                    Assert.That(renderer.sortingOrder, Is.LessThan(hull.sortingOrder), "the hull covers the far-side grip");
                var ySign = renderer.flipY ? -1f : 1f;
                var barrel = mount.TransformDirection(new Vector3(paintedBarrel.x, paintedBarrel.y * ySign, 0f));
                Assert.That(Vector2.Angle(barrel, direction), Is.LessThan(0.1f), "painted barrel follows aim");
                if (aim.x == 0f)
                    Assert.That(renderer.flipY, Is.EqualTo(previousMirror), "the last side is retained at vertical");
                else
                    Assert.That((mount.up * ySign).y, Is.GreaterThan(0f), "the top of the gun stays upright");
            }

            // Turning while carrying a device also mirrors its art on the starter rig.
            presenter.View.SetWeaponMountAimLocked(false);
            Select("weapon.mine");
            Assert.That(renderer.sortingOrder, Is.GreaterThan(hull.sortingOrder));
            foreach (var side in new[] { 1, -1, 1 })
            {
                presenter.SetFacing(side);
                Assert.That(mount.right.x * side, Is.GreaterThan(0.99f));
                Assert.That((mount.up * (renderer.flipY ? -1f : 1f)).y, Is.GreaterThan(0.99f));
            }
        }

        [UnityTest]
        public IEnumerator HoppingGrenade_TheAimIsNoLongerDrawnOnceItIsThrown()
        {
            yield return Load();
            Select("weapon.hopping-grenade");
            var unit = State.GetUnit(State.Turn.ActiveUnitId);
            Set("_aimState", new AimState(unit.Position, new Vector2(0.6f, 0.8f).normalized, 9f, true));
            Invoke("DrawTrajectoryPreview");
            var dots = Get<List<SpriteRenderer>>("_trajectoryDots");
            Assert.That(dots.Any(dot => dot.enabled), Is.True, "aimed before the throw");
            Invoke("Fire");
            Assert.That(Simulation.HasProjectilesInFlight, Is.True);
            Assert.That(dots.Any(dot => dot.enabled), Is.False, "the arc is gone once it flies");
            Assert.That(Simulation.CanContinueHoppingGrenade(), Is.True, "the extra jump is still there");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator WeaponsWithoutAim_LeaveTheDragToTheCamera()
        {
            yield return Load();
            foreach (var (weaponId, ownsTheDrag) in new[]
                     { ("weapon.mine", false), ("weapon.plasma-sword", false), ("weapon.grounder", false),
                       ("weapon.granata", true), (TitaniumBarrierRules.WeaponId, true) })
            {
                Select(weaponId);
                Assert.That((bool)typeof(BattleSceneController).GetMethod("SelectedWeaponOwnsTheDrag", PrivateInstance)
                    .Invoke(_controller, null), Is.EqualTo(ownsTheDrag), weaponId);
            }
        }

        [UnityTest]
        public IEnumerator TitaniumBarrier_TheNextBeamStartsOverTheDroidAgain()
        {
            yield return Load();
            Select(TitaniumBarrierRules.WeaponId);
            Inventory.SetRemainingAmmo(Inventory.Selected, 2);
            Invoke("UpdateTitaniumBarrierPlacement");
            var first = Get<AimState>("_aimState").Origin;
            var grid = Get<BattleTerrain>("_battleTerrain").Grid;
            Set("_aimState", new AimState(new Vector2(first.x, grid.WorldMaxY - 2f), Vector2.right, 1f, true));
            Invoke("Fire");
            Assert.That(Simulation.IsAttackCommitted, Is.False);
            Invoke("UpdateTitaniumBarrierPlacement");
            var second = Get<AimState>("_aimState").Origin;
            var droid = State.GetTeam(BattleTeamId.Player).Units[0].Position;
            Assert.That(Vector2.Distance(second, droid), Is.LessThan(2.5f), "over the droid, not in the middle of the map");
            Assert.That(second, Is.Not.EqualTo(Vector2.zero));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator SignalRocket_StandsAtTheFeetWhileTheDroidMayWalkAway()
        {
            yield return Load();
            Select("weapon.sky-hook");
            var droid = State.GetTeam(BattleTeamId.Player).Units[0];
            Set("_aimState", new AimState(Vector2.zero, Vector2.zero, 0f, false));
            Invoke("Fire");
            Assert.That(Simulation.HasProjectilesInFlight, Is.True);
            var rocket = Simulation.Projectiles[0];
            Assert.That(Mathf.Abs(rocket.Position.x - droid.Position.x), Is.LessThan(0.1f), "under the droid's feet");
            Assert.That(Simulation.IsActiveSkyHookArming, Is.True);
            Assert.That(Simulation.CanAcceptMovementInput(), Is.True, "free to step away");
            var start = rocket.Position;
            for (var tick = 0; tick < 300; tick++) Simulation.Tick(1f / 120f);
            Assert.That(rocket.Position, Is.EqualTo(start), "still standing after 2.5 s");
            for (var tick = 0; tick < 120; tick++) Simulation.Tick(1f / 120f);
            Assert.That(rocket.Position.y, Is.GreaterThan(start.y + 0.5f), "up it goes after three seconds");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator MovementControls_AreOwnedOnlyByThePlayerTurn()
        {
            yield return Load(enabled: true);
            var canvas = GameObject.Find("Battle HUD Canvas").transform;
            void AssertControls(bool visible)
            {
                foreach (var name in new[] { "Move Left", "Move Right", "Jump Left", "Jump Right", "Arsenal" })
                    Assert.That(canvas.Find(name).gameObject.activeInHierarchy, Is.EqualTo(visible), name);
            }
            Assert.That(State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Player));
            AssertControls(true);
            Simulation.AdvancePlayerTurnClock(Simulation.MovementTimeRemaining + .1f);
            yield return null;
            Assert.That(State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));
            AssertControls(false);
        }

        [UnityTest]
        public IEnumerator ArsenalAndSettingsLeaveTheBattleDeadlineRunning()
        {
            yield return Load(enabled: true);

            var arsenal = GameObject.Find("Arsenal").GetComponent<Button>();
            Assert.That(arsenal.IsInteractable(), Is.True);
            arsenal.onClick.Invoke();
            Assert.That(Get<bool>("_arsenalMenuOpen"), Is.True);
            var remaining = Simulation.MovementTimeRemaining;
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.That(Simulation.MovementTimeRemaining, Is.LessThan(remaining));
            arsenal.onClick.Invoke();

            GameObject.Find("Settings").GetComponent<Button>().onClick.Invoke();
            var settings = GameObject.Find("Settings Screen");
            Assert.That(settings, Is.Not.Null);
            try
            {
                Assert.That(Time.timeScale, Is.EqualTo(1f));
                Simulation.AdvancePlayerTurnClock(Simulation.MovementTimeRemaining - 0.2f);
                yield return new WaitForSecondsRealtime(0.3f);
                Assert.That(State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));
                Assert.That(settings.activeInHierarchy, Is.True);
            }
            finally
            {
                UnityEngine.Object.Destroy(settings);
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [UnityTest]
        public IEnumerator WeaponAuditRange_RepeatsLimitedWeaponWithSameShooterAndTurn()
        {
            Assert.That(UnityEditor.EditorApplication.ExecuteMenuItem("Tools/Game/Weapon Audit Range"), Is.True);
            var deadline = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < deadline)
            {
                _controller = UnityEngine.Object.FindAnyObjectByType<BattleSceneController>();
                if (_controller != null && _controller.IsWeaponAuditRange) break;
                yield return null;
            }
            Assert.That(_controller != null && _controller.IsWeaponAuditRange, Is.True);
            var shooter = State.GetUnit(State.Turn.ActiveUnitId);
            var target = State.GetTeam(BattleTeamId.Opponent).Units.Single();
            var turn = State.Turn.TurnNumber;
            Assert.That(State.GetTeam(BattleTeamId.Player).Units.Count, Is.EqualTo(2));
            Assert.That(Inventory.Weapons.Select(weapon => weapon.WeaponId), Is.EquivalentTo(
                PrototypeWeaponLibrary.CreateAll().Select(weapon => weapon.WeaponId)
                    .Append(PrototypeWeaponLibrary.CreateHunterEncounterBlaster().WeaponId)));
            var time = Simulation.MovementTimeRemaining;
            Simulation.AdvancePlayerTurnClock(300f);
            Assert.That(Simulation.MovementTimeRemaining, Is.EqualTo(time));

            var shots = 0;
            Simulation.ShotFired += (team, weapon, _) =>
            {
                if (team == BattleTeamId.Player && weapon.WeaponId == "weapon.heal") shots++;
            };
            for (var shot = 0; shot < 3; shot++)
            {
                shooter.ApplyDamage(25, "audit.test");
                if (shot == 0) Assert.That(_controller.TrySelectAuditWeapon("weapon.heal"), Is.True);
                FireAim(Vector2.right, 8f);
                yield return null;
                Assert.That(shots, Is.EqualTo(shot + 1));
                Assert.That(State.Turn.ActiveUnitId, Is.EqualTo(shooter.UnitId));
                Assert.That(State.Turn.TurnNumber, Is.EqualTo(turn));
                Assert.That(State.Turn.ActionSpent, Is.False);
            }
            target.ApplyDamage(target.MaxHealth * 2, "audit.test");
            Assert.That(target.Health, Is.EqualTo(1));
            Assert.That(Simulation.Result.IsFinished, Is.False);
        }
#endif

        private IEnumerator Load(bool enabled = false, params string[] opponentWeapons)
        {
            if (opponentWeapons != null && opponentWeapons.Length > 0) SetOpponentWeapons(opponentWeapons);
            yield return SceneManager.LoadSceneAsync(GameSceneNames.Battle, LoadSceneMode.Single);
            BattleSceneBootstrap.EnsureCreated();
            _controller = UnityEngine.Object.FindAnyObjectByType<BattleSceneController>();
            Assert.That(_controller, Is.Not.Null);
            _controller.enabled = enabled;
            Set("_firstBattleGuide", null);
            yield return null;
        }

        private static void SetOpponentWeapons(string[] ids)
        {
            typeof(GameSessionContext).GetProperty(nameof(GameSessionContext.SelectedOpponentWeaponIds))
                .SetValue(null, ids ?? Array.Empty<string>());
        }

        private static float ReadGpuAlpha(Texture2D texture, int x, int y)
        {
            var target = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(texture, target);
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var read = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(x, y, 1, 1), 0, 0);
            read.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            var alpha = read.GetPixel(0, 0).a;
            UnityEngine.Object.Destroy(read);
            return alpha;
        }

        private BattleSimulation Simulation => Get<BattleSimulation>("_simulation");
        private WeaponInventoryRuntime Inventory => Get<WeaponInventoryRuntime>("_inventory");
        private BattleState State => Get<BattleState>("_battleState");

        private void Select(string weaponId)
        {
            var index = -1;
            for (var i = 0; i < Inventory.Count; i++) if (Inventory.Weapons[i].WeaponId == weaponId) index = i;
            Assert.That(index, Is.GreaterThanOrEqualTo(0), weaponId + " is in the arsenal");
            Invoke("OnHudWeaponSelected", index);
            Assert.That(Inventory.Selected.WeaponId, Is.EqualTo(weaponId));
        }

        private void FireAim(Vector2 direction, float power)
        {
            var unit = State.GetUnit(State.Turn.ActiveUnitId);
            Set("_aimState", new AimState(unit.Position, direction.normalized, power, true));
            Invoke("Fire");
        }

        private bool HeldWeaponVisible()
        {
            var presenter = typeof(BattleSceneController).GetMethod("GetPresenter", PrivateInstance)
                .Invoke(_controller, new object[] { BattleTeamId.Player });
            var view = presenter.GetType().GetField("_view", PrivateInstance).GetValue(presenter);
            var renderer = (SpriteRenderer)view.GetType().GetField("_weaponRenderer", PrivateInstance).GetValue(view);
            return renderer != null && renderer.enabled && renderer.sprite != null;
        }

        private T Get<T>(string field) =>
            (T)typeof(BattleSceneController).GetField(field, PrivateInstance).GetValue(_controller);

        private void Set(string field, object value) =>
            typeof(BattleSceneController).GetField(field, PrivateInstance).SetValue(_controller, value);

        private void Invoke(string method, params object[] args) =>
            typeof(BattleSceneController).GetMethod(method, PrivateInstance).Invoke(_controller, args);
    }
}
