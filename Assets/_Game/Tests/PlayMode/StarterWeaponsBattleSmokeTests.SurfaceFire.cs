using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.App;
using Game.Core;
using Game.Data.Save;
using Game.Gameplay.Battle.Assembly;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Runtime;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Terrain;
using Game.Gameplay.Battle.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    public sealed partial class StarterWeaponsBattleSmokeTests
    {
        [UnityTest]
        public IEnumerator SurfaceFire_ContactFilmBuildsAndCoolsInBattle(
            [Values("weapon.fire-gun", "weapon.incendiary-grenade")] string id,
            [Values(SurfaceFireVisual.Finish.MoltenGlass, SurfaceFireVisual.Finish.Obsidian, SurfaceFireVisual.Finish.EmberCrust, SurfaceFireVisual.Finish.SurfaceFlame)] SurfaceFireVisual.Finish finish)
        {
            Assert.That(Game.Core.Modes.EditorDuelScenario.IsActive, Is.False,
                "The PvE capture requires a single-player editor session.");
            WeaponProgressionBridge.UnlockedResolver = weaponId => weaponId == id || Array.IndexOf(StarterIds, weaponId) >= 0;
            MenuSceneController.EnsureCreated();
            yield return EnterFirstCampaignMission();
            var deadline = Time.realtimeSinceStartup + 50f;
            while (SceneManager.GetActiveScene().name != GameSceneNames.Battle && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.AreEqual(GameSceneNames.Battle, SceneManager.GetActiveScene().name);
            Assert.AreEqual("arena.training-meadow", GameSessionContext.SelectedArenaId);
            yield return null;
            BattleSceneBootstrap.EnsureCreated();
            var scene = Object.FindAnyObjectByType<BattleSceneController>();
            var controls = typeof(BattleSceneController).GetMethod("CanUseLocalTurnControls", PrivateInstance);
            var simulation = Get<BattleSimulation>(scene, "_simulation");
            var inventory = Get<WeaponInventoryRuntime>(scene, "_inventory");
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id);
            inventory.TryAddTemporaryWeapon(weapon, 2);
            Assert.That((bool)controls.Invoke(scene, null), Is.True,
                "The campaign battle must accept input before recording the shot.");
            deadline = Time.realtimeSinceStartup + 6f;
            while ((simulation.HasActiveMotion || simulation.HasActiveWeaponEffect || simulation.HasProjectilesInFlight)
                   && Time.realtimeSinceStartup < deadline) yield return null;
            scene.enabled = false;
            Set(scene, "_firstBattleGuide", null);
            var terrain = Get<BattleTerrain>(scene, "_battleTerrain");
            Invoke(scene, "OnHudWeaponSelected", inventory.Weapons.ToList().FindIndex(w => w.WeaponId == id));
            Assert.That(inventory.Selected.WeaponId, Is.EqualTo(id),
                $"team={simulation.State.Turn.ActiveTeam} motion={simulation.HasActiveMotion} effect={simulation.HasActiveWeaponEffect} committed={simulation.IsAttackCommitted}");
            var player = simulation.State.GetUnit(simulation.State.Turn.ActiveUnitId);
            var presenter = (BattleUnitPresenter)typeof(BattleSceneController).GetMethod("GetActivePresenter", PrivateInstance).Invoke(scene, null);
            var facing = PreferredSide(terrain.Grid, player.Position);
            var stream = id == "weapon.fire-gun";
            var surfaceFlame = finish == SurfaceFireVisual.Finish.SurfaceFlame;
            var approved = surfaceFlame || finish == SurfaceFireVisual.Finish.EmberCrust;
            var shotTurn = simulation.State.Turn.TurnNumber;
            var solidBefore = approved ? CountTerrainCells(terrain.Grid) : 0;
            var direction = new Vector2(facing, stream ? 0.32f : 0.35f).normalized;
            Set(scene, "_aimState", new AimState(player.Position, direction, stream ? 6.4f : 8.25f, true));
            Invoke(scene, "FaceUnitTowardAim", presenter);
            var center = player.Position + new Vector2(facing * 3f, -0.15f);
            var output = Environment.GetEnvironmentVariable("GAME_SURFACE_FIRE_FRAMES");
            if (approved) output = Environment.GetEnvironmentVariable(surfaceFlame ? "GAME_SURFACE_FLAME_FRAMES" : "GAME_EMBER_CRUST_FRAMES") ?? output;
            var stills = stream && finish == SurfaceFireVisual.Finish.MoltenGlass
                ? Environment.GetEnvironmentVariable("GAME_SURFACE_FIRE_STILLS") : null;
            if (stream && surfaceFlame) stills = Environment.GetEnvironmentVariable("GAME_SURFACE_FLAME_STILLS");
            var checkedAir = false;
            var checkedPool = false;
            var camera = Camera.main;
            var oldSize = camera.orthographicSize;
            var oldPosition = camera.transform.position;
            var oldDelta = Time.captureDeltaTime;
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            RenderTexture target = null;
            Texture2D image = null;
            var peakVertices = 0;
            var watched = -1;
            var reachedGround = false;
            var sawSurfaceFlame = false;
            var nextFlameSample = -1;
            var flameSamples = 0;
            var observedFlight = false;
            var observedBlend = false;
            simulation.FireBlobSpawned += _ =>
            {
                var visual = Get<SurfaceFireVisual>(scene, "_surfaceFireVisual");
                if (visual != null && !surfaceFlame) visual.Appearance = finish;
            };
            var fired = false;
            var muzzle = presenter.View.WeaponMuzzlePosition;
            var firstOrigin = (Vector2?)null;
            simulation.FireBlobSpawned += blob => firstOrigin ??= blob.Origin;
            simulation.ShotFired += (_, w, _) => fired |= w.WeaponId == id;
            try
            {
                Time.captureDeltaTime = 1f / 30f;
                if (!string.IsNullOrEmpty(output))
                {
                    output = Path.Combine(output, finish.ToString(), id);
                    Directory.CreateDirectory(output);
                }
                var highRes = approved && !string.IsNullOrEmpty(output);
                target = FireCameraTarget(camera, highRes ? 960 : 640, highRes ? 540 : 360);
                image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                camera.targetTexture = target;
                camera.orthographicSize = 3.18f;
                camera.transform.position = new Vector3(center.x, center.y + 0.30f, oldPosition.z);
                var widePosition = camera.transform.position;
                var focusFrame = -1;
                var closePosition = widePosition;
                var closeSize = camera.orthographicSize;
                var positions = new List<Vector3>();
                var bands = new List<Vector2>();
                for (var frame = 0; frame < 240; frame++)
                {
                    if (frame == 9)
                    {
                        Invoke(scene, "Fire");
                        Assert.IsTrue(fired, "the weapon was fired through the battle controls");
                    }
                    for (var tick = 0; tick < 4; tick++) simulation.Tick(1f / 120f);
                    terrain.FlushTextureUploads();
                    yield return null;
                    if (stream && frame == 45)
                        Assert.That(Vector2.Distance(presenter.View.WeaponMuzzlePosition, muzzle), Is.LessThan(0.05f),
                            "The mounted nozzle holds the firing pose throughout the burst.");
                    var film = Get<SurfaceFireVisual>(scene, "_surfaceFireVisual");
                    if (surfaceFlame && frame == nextFlameSample)
                    {
                        CheckGroundFireTongues(camera, target, image, film, simulation);
                        flameSamples++;
                    }
                    if (film != null) peakVertices = Mathf.Max(peakVertices, film.GetComponent<MeshFilter>().sharedMesh.vertexCount);
                    if (approved && film != null && frame % 8 == 0 && !sawSurfaceFlame
                        && simulation.State.Turn.TurnNumber == shotTurn
                        && Enumerable.Range(0, simulation.ActiveFireBlobCount).Any(i => simulation.GetFireBlobPose(i).Contact > 0.85f))
                    {
                        sawSurfaceFlame = CountBurnOverlayPixels(camera, target, image, film, false) >= 4;

                    }
                    for (var i = 0; i < simulation.ActiveFireBlobCount; i++)
                    {
                        var drop = simulation.GetFireBlobPose(i);
                        if (watched < 0) watched = drop.Id;
                        if (drop.Id != watched || film == null || reachedGround) continue;
                        if ((drop.Contact == 0f && observedFlight) ||
                            (drop.Contact > 0f && drop.Contact < 1f && observedBlend)) continue;
                        if (!HasShadedLavaNear(camera, target, image, film, drop.Position, surfaceFlame)) continue;
                        observedFlight |= drop.Contact == 0f;
                        observedBlend |= drop.Contact > 0f && drop.Contact < 1f;
                        reachedGround |= drop.Contact == 1f;
                    }
                    if (!string.IsNullOrEmpty(stills) && frame == 48)
                        SaveSurfaceFireStill(camera, center + Vector2.up * 0.30f, 2.65f, stills, "flight");
                    if (film != null && !checkedPool && simulation.ActiveFireBlobCount > 0)
                    {
                        var inFlight = false;
                        var lowest = float.PositiveInfinity;
                        var allAirborne = true;
                        for (var i = 0; i < simulation.ActiveFireBlobCount; i++)
                        {
                            var pose = simulation.GetFireBlobPose(i);
                            inFlight |= pose.InLaunchFlight;
                            allAirborne &= pose.InLaunchFlight;
                            if (pose.Contact > 0.9f && pose.Heat > 0.55f) lowest = Mathf.Min(lowest, pose.Position.y);
                        }
                        if (!checkedAir && allAirborne)
                        {
                            Assert.Zero(CountSmokePixels(camera, target, image, film), "No smoke at the muzzle or in flight.");
                            checkedAir = true;
                        }
                        if (surfaceFlame && allAirborne && !reachedGround)
                        {
                            film.GetComponent<MeshFilter>().sharedMesh.GetUVs(1, bands);
                            if (stream) Assert.That(bands.Any(b => b.y >= 7f && b.y < 9f), Is.True, "A slender pulse leaves the nozzle.");
                        }
                        if (frame >= (stream ? 130 : 65) && !inFlight && !float.IsInfinity(lowest))
                        {
                            if (surfaceFlame)
                            {
                                CheckGroundFireTongues(camera, target, image, film, simulation);
                                flameSamples++;
                                nextFlameSample = frame + 6;
                            }
                            if (!string.IsNullOrEmpty(stills))
                            {
                                var pool = Vector2.zero;
                                var count = 0;
                                for (var i = 0; i < simulation.ActiveFireBlobCount; i++)
                                {
                                    var pose = simulation.GetFireBlobPose(i);
                                    if (pose.Contact <= 0.9f || pose.Heat <= 0.55f || pose.Position.y > lowest + 0.60f) continue;
                                    pool += pose.Position;
                                    count++;
                                }
                                SaveSurfaceFireStill(camera, pool / count + Vector2.up * 0.28f, 1.27f, stills, "ground");
                            }
                            var visibleSmoke = CountSmokePixels(camera, target, image, film);
                            TestContext.WriteLine($"Smoke above hot ground at frame {frame}: {visibleSmoke} pixels.");
                            if (!approved)
                                Assert.That(visibleSmoke, Is.GreaterThanOrEqualTo(8), "A small visible wisp rises above hot ground.");
                            checkedPool = true;
                        }
                    }
                    if (string.IsNullOrEmpty(output)) continue;
                    if (approved && film != null && frame >= (stream ? 83 : 55))
                    {
                        var mesh = film.GetComponent<MeshFilter>().sharedMesh;
                        mesh.GetVertices(positions);
                        mesh.GetUVs(1, bands);
                        var found = false;
                        var bounds = new Bounds();
                        for (var i = 0; i < bands.Count; i++)
                        {
                            if (surfaceFlame ? bands[i].y < 9f : Mathf.Abs(bands[i].y) != 1f) continue;
                            if (found) bounds.Encapsulate(positions[i]);
                            else { bounds = new Bounds(positions[i], Vector3.zero); found = true; }
                        }
                        if (found)
                        {
                            var targetSize = Mathf.Max(1.16f, bounds.extents.x / camera.aspect + 0.45f, bounds.extents.y + 0.68f);
                            var targetPosition = new Vector3(bounds.center.x, bounds.center.y + 0.25f, oldPosition.z);
                            closeSize = Mathf.Lerp(closeSize, targetSize, focusFrame < 0 ? 1f : 0.21f);
                            closePosition = Vector3.Lerp(closePosition, targetPosition, focusFrame < 0 ? 1f : 0.21f);
                            if (focusFrame < 0) focusFrame = frame;
                        }
                    }
                    if (focusFrame >= 0)
                    {
                        var blend = Mathf.SmoothStep(0f, 1f, (frame - focusFrame) / 25f);
                        camera.orthographicSize = Mathf.Lerp(3.18f, closeSize, blend);
                        camera.transform.position = Vector3.Lerp(widePosition, closePosition, blend);
                    }
                    camera.Render();
                    ReadFireCamera(target, image, new Rect(0f, 0f, target.width, target.height));
                    image.Apply();
                    File.WriteAllBytes(Path.Combine(output, $"{frame:D3}.png"), image.EncodeToPNG());
                    RenderTexture.active = previousActive;
                }
                Assert.That(checkedAir && checkedPool, Is.True, "Both airborne and burning phases were sampled.");
                if (surfaceFlame) Assert.AreEqual(2, flameSamples, "Sample two distinct phases of the ground fire.");
                Assert.Greater(peakVertices, 24, "several contacts fed the surface film");
                Assert.IsTrue(observedFlight && observedBlend && reachedGround,
                    $"Shaded lava at the same physical sample: flight={observedFlight}, landing={observedBlend}, pool={reachedGround}.");
                if (id == "weapon.fire-gun") Assert.That(Vector2.Distance(firstOrigin.Value, muzzle), Is.LessThan(0.05f));
                Assert.Zero(simulation.ActiveFireBlobCount);
                var finalVisual = Get<SurfaceFireVisual>(scene, "_surfaceFireVisual");
                Assert.AreEqual(finish, finalVisual.Appearance);
                if (approved)
                {
                    var material = finalVisual.GetComponent<MeshRenderer>().sharedMaterial;
                    foreach (var atlas in new[] { ("_FlameAtlas", "flame_atlas"), ("_SmolderAtlas", "smolder_atlas") })
                    {
                        if (surfaceFlame && atlas.Item1 == "_FlameAtlas") continue;
                        var shared = Resources.Load<Texture2D>("Visuals/Burn/" + atlas.Item2);
                        Assert.IsNotNull(shared);
                        Assert.AreSame(shared, material.GetTexture(atlas.Item1), "Ground and droid use the same imported atlas.");
                    }
                    Assert.AreEqual(shotTurn + 1, simulation.State.Turn.TurnNumber);
                    Assert.Greater(finalVisual.GetComponent<MeshFilter>().sharedMesh.vertexCount, 0,
                        "Grounded crust must persist throughout the next turn after physical fire expires.");
                    Assert.IsTrue(sawSurfaceFlame, "An incandescent flame tip is visible on the deposited material during its own turn.");
                    Assert.That(CountTerrainCells(terrain.Grid), Is.LessThan(solidBefore), "The shot erodes playable ground.");
                    Assert.That(CountBurnOverlayPixels(camera, target, image, finalVisual, true), Is.GreaterThanOrEqualTo(4),
                        "The next turn has a visible neutral smoke plume over the surviving crust.");
                    Assert.That(CountBurnOverlayPixels(camera, target, image, finalVisual, false), Is.Zero,
                        "The flame vanishes when the turn changes.");
                    if (!stream)
                    {
                        terrain.Grid.ClearSolidCells();
                        yield return null;
                        yield return null;
                        Assert.Zero(finalVisual.GetComponent<MeshFilter>().sharedMesh.vertexCount,
                            "Residue disappears if its supporting ground is destroyed.");
                    }
                    simulation.EndActiveTurn();
                    yield return null;
                    yield return null;
                }
                Assert.Zero(finalVisual.GetComponent<MeshFilter>().sharedMesh.vertexCount);
            }
            finally
            {
                Time.captureDeltaTime = oldDelta;
                camera.targetTexture = previousTarget;
                camera.transform.position = oldPosition;
                camera.orthographicSize = oldSize;
                RenderTexture.active = previousActive;
                if (target != null) RenderTexture.ReleaseTemporary(target);
                if (image != null) Object.Destroy(image);
            }
        }

        private static IEnumerator EnterFirstCampaignMission()
        {
            // Restoring the last played planet would compare materials on different terrain.
            var previous = AppServices.SaveService;
            var slot = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var path = Path.Combine(Application.temporaryCachePath, $"surface-fire-{Guid.NewGuid():N}.json");
            var profile = new JsonFileSaveService(path);
            try
            {
                profile.LoadOrCreate();
                profile.Current.campaign.lastPlayedPlanetChapterId = "chapter.basics";
                slot.SetValue(null, profile);
                foreach (var label in new[] { "Play Button", "Campaign Planet 1", "Open Selected Mission" })
                {
                    var button = GameObject.Find(label)?.GetComponent<Button>();
                    Assert.That(button != null && button.interactable, Is.True, label);
                    button.onClick.Invoke();
                    yield return null;
                }
            }
            finally
            {
                slot.SetValue(null, previous);
                profile.Delete();
            }
        }

        private static bool HasShadedLavaNear(Camera camera, RenderTexture target, Texture2D image,
            SurfaceFireVisual visual, Vector2 point, bool surfaceFlame)
        {
            const int size = 32;
            var pixel = camera.WorldToViewportPoint(point);
            var x = Mathf.RoundToInt(pixel.x * target.width);
            var y = Mathf.RoundToInt(pixel.y * target.height);
            if (x < size / 2 || y < size / 2 || x + size / 2 >= target.width || y + size / 2 >= target.height)
                return false;
            ReadIsolatedEffect(camera, target, image, visual, new Rect(x - size / 2, y - size / 2, size, size));
            var crust = false;
            var heat = false;
            for (var row = 0; row < size; row++)
            for (var col = 0; col < size; col++)
            {
                Color32 colour = image.GetPixel(col, row);
                crust |= colour.r > 22 && colour.r < 145 && colour.g < colour.r * 0.6f && colour.b < 100;
                heat |= colour.r > 195 && colour.g > 54 && colour.b < colour.g;
                if (heat && (surfaceFlame ? colour.r > colour.b + 85 : crust)) return true;
            }
            return false;
        }

        private static void CheckGroundFireTongues(Camera camera, RenderTexture target, Texture2D image,
            SurfaceFireVisual visual, BattleSimulation simulation)
        {
            ReadIsolatedEffect(camera, target, image, visual, new Rect(0, 0, target.width, target.height));
            var pixels = image.GetPixels32();
            var scale = target.height / (2f * camera.orthographicSize);
            var visible = 0;
            for (var i = 0; i < simulation.ActiveFireBlobCount; i++)
            {
                var pose = simulation.GetFireBlobPose(i);
                if (pose.Contact < 0.9f || pose.Heat < 0.55f) continue;
                var p = camera.WorldToViewportPoint(pose.Position);
                var x = Mathf.RoundToInt(p.x * target.width);
                var y = Mathf.RoundToInt(p.y * target.height);
                if (x < 3 || x + 3 >= target.width || y < 0 || y + scale >= target.height) continue;
                bool LitAt(float height)
                {
                    var row = y + Mathf.RoundToInt(height * scale);
                    for (var dx = -3; dx <= 3; dx++)
                    {
                        var c = pixels[row * target.width + x + dx];
                        if (c.r > 195 && c.g > 82 && c.g > c.b + 35) return true;
                    }
                    return false;
                }
                if (LitAt(0.02f) && LitAt(0.16f)) visible++;
            }
            Assert.GreaterOrEqual(visible, 2, "Several burning contacts must have luminous feet and upright tips.");
        }

        private static int CountTerrainCells(TerrainGrid grid)
        {
            var count = 0;
            for (var y = 0; y < grid.Height; y++)
                for (var x = 0; x < grid.Width; x++)
                    if (grid.IsSolidCell(x, y)) count++;
            return count;
        }

        private static int CountBurnOverlayPixels(Camera camera, RenderTexture target, Texture2D image,
            SurfaceFireVisual film, bool smoke)
        {
            ReadIsolatedEffect(camera, target, image, film, new Rect(0, 0, target.width, target.height));
            return image.GetPixels32().Count(c => smoke
                ? c.g > 22 && Mathf.Abs(c.g - c.b) < 17 && Mathf.Abs(c.r - c.g) < 15
                : c.r > 200 && c.g > 145 && c.g > c.b + 42);
        }

        private static int CountSmokePixels(Camera camera, RenderTexture target, Texture2D image, SurfaceFireVisual visual)
        {
            ReadIsolatedEffect(camera, target, image, visual, new Rect(0, 0, target.width, target.height));
            var pixels = image.GetPixels32();
            var smoke = 0;
            for (var x = 0; x < target.width; x++)
            {
                var lastHot = -target.height;
                for (var y = 0; y < target.height; y++)
                {
                    var c = pixels[y * target.width + x];
                    if (c.r > 175 && c.g < c.r * 0.85f) lastHot = y;
                    if (y - lastHot <= 45 && c.g >= c.r && c.b > c.r + 3 && c.g > 14) smoke++;
                }
            }
            return smoke;
        }

        private static void ReadIsolatedEffect(Camera camera, RenderTexture target, Texture2D image,
            SurfaceFireVisual visual, Rect region)
        {
            var oldMask = camera.cullingMask;
            var oldFlags = camera.clearFlags;
            var oldColor = camera.backgroundColor;
            var oldLayer = visual.gameObject.layer;
            var oldTarget = RenderTexture.active;
            try
            {
                const int sampleLayer = 31;
                visual.gameObject.layer = sampleLayer;
                camera.cullingMask = 1 << sampleLayer;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.Render();
                ReadFireCamera(target, image, region);
            }
            finally
            {
                visual.gameObject.layer = oldLayer;
                camera.cullingMask = oldMask;
                camera.clearFlags = oldFlags;
                camera.backgroundColor = oldColor;
                RenderTexture.active = oldTarget;
            }
        }

        private static RenderTexture FireCameraTarget(Camera camera, int width, int height)
        {
            // URP uses the external target's format for its scene buffer before applying the battle volume.
            var format = camera.allowHDR ? RenderTextureFormat.DefaultHDR : RenderTextureFormat.Default;
            return RenderTexture.GetTemporary(width, height, 24, format);
        }

        private static void ReadFireCamera(RenderTexture scene, Texture2D pixels, Rect region)
        {
            // Resolve graded scene color to the same sRGB bytes that the display and the PNG use.
            var previous = RenderTexture.active;
            var previousWrite = GL.sRGBWrite;
            var display = RenderTexture.GetTemporary(scene.width, scene.height, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB);
            try
            {
                GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
                Graphics.Blit(scene, display);
                RenderTexture.active = display;
                pixels.ReadPixels(region, 0, 0, false);
            }
            finally
            {
                GL.sRGBWrite = previousWrite;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(display);
            }
        }

        private static void SaveSurfaceFireStill(Camera camera, Vector2 center, float size, string folder, string name)
        {
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            var previousPosition = camera.transform.position;
            var previousSize = camera.orthographicSize;
            var still = FireCameraTarget(camera, 2560, 1440);
            var pixels = new Texture2D(still.width, still.height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = still;
                camera.transform.position = new Vector3(center.x, center.y, previousPosition.z);
                camera.orthographicSize = size;
                camera.Render();
                ReadFireCamera(still, pixels, new Rect(0, 0, still.width, still.height));
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                camera.orthographicSize = previousSize;
                camera.transform.position = previousPosition;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(still);
                Object.Destroy(pixels);
            }
        }

        private static int PreferredSide(TerrainGrid grid, Vector2 origin)
        {
            int Score(int side)
            {
                var score = 0;
                for (var offset = 1f; offset <= 4.5f; offset += 0.25f)
                {
                    var x = origin.x + offset * side;
                    if (grid.TryFindSurfaceBelow(x, origin.y + 0.35f, 2.5f, out _)) score++;
                }
                return score;
            }
            return Score(1) >= Score(-1) ? 1 : -1;
        }
    }
}
