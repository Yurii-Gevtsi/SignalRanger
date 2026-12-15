using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class BattleImpactPresentationTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [TestCase("weapon.bur-rocket", SpiderElement.None, "Explosion")]
        [TestCase("weapon.granata", SpiderElement.None, "Explosion")]
        [TestCase("weapon.mine", SpiderElement.None, "Explosion")]
        [TestCase("weapon.freeze", SpiderElement.None, "Frost")]
        [TestCase("weapon.cryo-grenade", SpiderElement.None, "Frost")]
        [TestCase("weapon.spider-mine", SpiderElement.Cold, "Frost")]
        [TestCase("weapon.spider-mine", SpiderElement.Poison, "Toxic")]
        [TestCase("weapon.emp", SpiderElement.None, "Electric")]
        [TestCase("weapon.laser-fence", SpiderElement.None, "Electric")]
        [TestCase("weapon.guardian-drone", SpiderElement.None, "Electric")]
        [TestCase("weapon.fire-gun", SpiderElement.None, null)]
        public void ImpactStyleMatchesWeaponPayload(string weapon, SpiderElement element, string expected)
        {
            var visual = typeof(BattleSceneController).Assembly.GetType("Game.Gameplay.Battle.Runtime.BattleImpactVisual", true);
            var resolve = visual.GetMethod("ResolveStyle", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(resolve.Invoke(null, new object[] { weapon, element })?.ToString(), Is.EqualTo(expected));
        }

        [UnityTest]
        public IEnumerator RaidShowsDifferentExplosionFrostAndElectricalImpacts()
        {
            AppServices.Initialize();
            var slot = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var previous = AppServices.SaveService;
            var oldDroid = GameSessionContext.SelectedDroidId;
            var oldDelta = Time.captureDeltaTime;
            var save = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".json"));
            var data = save.LoadOrCreate().Data;
            data.settings.hasSelectedLanguage = true;
            data.settings.adminModeEnabled = true;
            save.Save(data);

            try
            {
                slot.SetValue(null, save);
                GameSessionContext.SelectDroid("raccoon");
                bool capture = Environment.GetEnvironmentVariable("GAME_TYPED_IMPACT_CAPTURE") == "1";
                foreach (var (weapon, clip) in new[] { ("weapon.impulse", "explosion"), ("weapon.freeze", "frost"), ("weapon.emp", "electric") })
                {
                    yield return ProjectileFlightTrailTests.OpenTestRaid();
                    Time.captureDeltaTime = 1f / 30f;
                    var controller = UnityEngine.Object.FindAnyObjectByType<BattleSceneController>();
                    var type = typeof(BattleSceneController);
                    var simulation = (BattleSimulation)type.GetField("_simulation", Private).GetValue(controller);
                    var grid = ((BattleTerrain)type.GetField("_battleTerrain", Private).GetValue(controller)).Grid;
                    var player = simulation.State.GetUnit(simulation.State.Turn.ActiveUnitId);
                    var enemy = simulation.State.GetLivingUnits(BattleTeamId.Opponent).First();
                    float side = Mathf.Sign(enemy.Position.x - player.Position.x);
                    float targetX = player.Position.x + side * 2.4f;
                    Assert.That(grid.TryFindSurfaceBelow(targetX, player.Position.y + 4f, 12f, out var floorY), Is.True);
                    var point = new Vector2(targetX, floorY);

                    Assert.That(controller.TrySelectAuditWeapon(weapon), Is.True, weapon);
                    yield return null;
                    var view = GameObject.Find(player.UnitId).GetComponentInChildren<BattleUnitView>();
                    var origin = (Vector2)view.FirePoint.position;
                    var aim = clip == "electric" ? new AimState(origin, point - origin, 9f, true)
                        : CampaignCombatTextTests.AimAt(origin, point);
                    type.GetField("_aimState", Private).SetValue(controller, aim);
                    var camera = Camera.main;
                    SetCamera(camera, point + new Vector2(-.44f * side, .95f), 2.6f);
                    var canvas = UnityEngine.Object.FindObjectsByType<Canvas>()
                        .FirstOrDefault(root => root.isRootCanvas && root.renderMode == RenderMode.ScreenSpaceOverlay);

                    var impact = default(ImpactResolvedEvent);
                    simulation.ImpactResolved += result => impact = result;
                    type.GetMethod("Fire", Private).Invoke(controller, null);
                    int contact = -1;
                    int brightFlashFrames = 0;
                    bool matchingParticles = false;
                    for (int frame = 0; frame < 100; frame++)
                    {
                        yield return null;
                        if (impact.Projectile.HasValue && contact < 0) contact = frame;
                        var mesh = GameObject.Find("Ground Impact")?.GetComponent<MeshFilter>()?.sharedMesh;
                        if (mesh && mesh.vertexCount > 0)
                        {
                            var colors = mesh.colors32;
                            matchingParticles |= colors.Any(color => color.a > 55 && (clip switch
                            {
                                "explosion" => color.r > color.g + 65 && color.g > color.b + 26,
                                "frost" => color.b > color.r + 48 && color.g > color.r + 27,
                                _ => color.b > color.g + 60 && color.r > 65
                            }));
                            if (clip == "explosion" && contact >= 0 && frame <= contact + 4
                                && colors.Any(color => color.r >= 245 && color.g >= 219 && color.b >= 153 && color.a >= 180))
                                brightFlashFrames++;
                        }
                        if (capture) CampaignCombatTextTests.Capture(camera, canvas, $"typed-impact/{clip}/{frame:D3}");
                        if (contact >= 0 && frame >= contact + 25) break;
                    }
                    Assert.That(contact, Is.GreaterThanOrEqualTo(0), weapon);
                    Assert.That(impact.Weapon.WeaponId, Is.EqualTo(weapon));
                    Assert.That(impact.SurfaceMaterial.HasValue, Is.True, "The projectile actually hit terrain.");
                    Assert.That(impact.TerrainChanged, Is.EqualTo(clip == "explosion"));
                    Assert.That(matchingParticles, Is.True, clip + " must render its own impact palette.");
                    if (clip == "explosion")
                        Assert.That(brightFlashFrames, Is.GreaterThanOrEqualTo(2), "The bright explosion core is readable across frames at 30 fps.");
                    Debug.Log($"Typed impact {clip}: contact frame {contact}");
                }
            }
            finally
            {
                Time.captureDeltaTime = oldDelta;
                slot.SetValue(null, previous);
                GameSessionContext.SelectDroid(oldDroid);
                AppServices.Session.SelectNextMission();
                save.Delete();
            }
        }

        [UnityTest]
        public IEnumerator RaidExplosionFlashScalesWithTheActualCrater()
        {
            AppServices.Initialize();
            var slot = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var previous = AppServices.SaveService;
            var oldDroid = GameSessionContext.SelectedDroidId;
            var oldDelta = Time.captureDeltaTime;
            var save = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".json"));
            var data = save.LoadOrCreate().Data;
            data.settings.hasSelectedLanguage = true;
            data.settings.adminModeEnabled = true;
            save.Save(data);

            try
            {
                slot.SetValue(null, save);
                GameSessionContext.SelectDroid("raccoon");
                bool captureReveal = Environment.GetEnvironmentVariable("GAME_CRATER_REVEAL_CAPTURE") == "1";
                bool capture = captureReveal || Environment.GetEnvironmentVariable("GAME_BLAST_SCALE_CAPTURE") == "1";
                string captureFolder = captureReveal ? "crater-reveal" : "blast-scale";
                float smallRadius = 0f;
                float smallFlash = 0f;
                foreach (var (weapon, clip) in new[] { ("weapon.impulse", "impulse"), ("weapon.nuclear-charge", "nuclear") })
                {
                    yield return ProjectileFlightTrailTests.OpenTestRaid();
                    Time.captureDeltaTime = 1f / 30f;
                    var controller = UnityEngine.Object.FindAnyObjectByType<BattleSceneController>();
                    var type = typeof(BattleSceneController);
                    var simulation = (BattleSimulation)type.GetField("_simulation", Private).GetValue(controller);
                    var terrain = (BattleTerrain)type.GetField("_battleTerrain", Private).GetValue(controller);
                    var grid = terrain.Grid;
                    var player = simulation.State.GetUnit(simulation.State.Turn.ActiveUnitId);
                    var enemy = simulation.State.GetLivingUnits(BattleTeamId.Opponent).First();
                    float side = Mathf.Sign(enemy.Position.x - player.Position.x);
                    float targetX = player.Position.x + side * 2.4f;
                    Assert.That(grid.TryFindSurfaceBelow(targetX, player.Position.y + 4f, 12f, out var floor), Is.True);
                    var point = new Vector2(targetX, floor);
                    Assert.That(controller.TrySelectAuditWeapon(weapon), Is.True, weapon);
                    yield return null;

                    var view = GameObject.Find(player.UnitId).GetComponentInChildren<BattleUnitView>();
                    type.GetField("_aimState", Private).SetValue(controller, CampaignCombatTextTests.AimAt(view.FirePoint.position, point));
                    var camera = Camera.main;
                    camera.aspect = 1000f / 481f;
                    SetCamera(camera, point + Vector2.up * .65f, 2.85f);
                    var canvas = GameObject.Find("Battle HUD Canvas").GetComponent<Canvas>();
                    var impact = default(ImpactResolvedEvent);
                    float cutRadius = 0f;
                    Vector2 cutCenter = default;
                    simulation.TerrainCraterApplied += (_, center, radius) => { cutCenter = center; cutRadius = radius; };
                    simulation.ImpactResolved += hit => { if (hit.Weapon?.WeaponId == weapon) impact = hit; };
                    if (BattleSimulation.IsMarkedStrikeWeapon(simulation.ActiveInventory.Selected))
                        Assert.That(simulation.TrySetOrbitalTarget(point), Is.True, weapon);
                    type.GetMethod("Fire", Private).Invoke(controller, null);

                    int contact = -1;
                    float flashWidth = 0f;
                    for (int frame = 0; frame < 180; frame++)
                    {
                        yield return null;
                        if (contact < 0 && impact.TerrainChanged)
                        {
                            contact = frame;
                            Assert.That(grid.IsSolidWorld(cutCenter - Vector2.up * (cutRadius * .50f)), Is.False,
                                "Collision must already be carved on the first flash frame.");
                        }
                        if (contact >= 0 && frame - contact <= 1)
                        {
                            var mesh = GameObject.Find("Ground Impact")?.GetComponent<MeshFilter>()?.sharedMesh;
                            if (mesh && mesh.subMeshCount > 1)
                            {
                                var positions = mesh.vertices;
                                var flash = mesh.GetTriangles(1).Select(index => positions[index].x).ToArray();
                                if (flash.Length > 0) flashWidth = Mathf.Max(flashWidth, flash.Max() - flash.Min());
                            }
                        }
                        if (capture)
                        {
                            terrain.FlushTextureUploads();
                            CampaignCombatTextTests.Capture(camera, canvas, $"{captureFolder}/{clip}/{frame:D3}");
                        }
                        if (contact >= 0 && frame - contact >= 28) break;
                    }

                    Assert.That(contact, Is.GreaterThanOrEqualTo(0), weapon);
                    Assert.That(impact.Point, Is.EqualTo(cutCenter));
                    Assert.That(impact.TerrainCraterRadius, Is.EqualTo(cutRadius).Within(.001f));
                    Assert.That(flashWidth / (2f * cutRadius), Is.InRange(.85f, 1.12f), weapon);
                    if (clip == "impulse")
                    {
                        smallRadius = cutRadius;
                        smallFlash = flashWidth;
                    }
                    else
                    {
                        Assert.That(cutRadius / smallRadius, Is.GreaterThan(1.40f));
                        Assert.That(flashWidth / smallFlash, Is.EqualTo(cutRadius / smallRadius).Within(.10f));
                    }
                    var pixel = camera.WorldToViewportPoint(impact.Point);
                    Debug.Log(FormattableString.Invariant($"Blast scale {clip}: contact={contact} radius={cutRadius:F3} flash={flashWidth:F3} x={pixel.x:F3} y={pixel.y:F3}"));
                }
            }
            finally
            {
                Time.captureDeltaTime = oldDelta;
                slot.SetValue(null, previous);
                GameSessionContext.SelectDroid(oldDroid);
                AppServices.Session.SelectNextMission();
                save.Delete();
            }
        }

        [UnityTest]
        public IEnumerator CampaignLethalShotShowsRisingSpiritAndTypingMemorial()
        {
            AppServices.Initialize();
            var slot = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var previous = AppServices.SaveService;
            var oldDroid = GameSessionContext.SelectedDroidId;
            var oldDelta = Time.captureDeltaTime;
            var save = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".json"));
            var data = save.LoadOrCreate().Data;
            data.settings.hasSelectedLanguage = true;
            save.Save(data);
            try
            {
                slot.SetValue(null, save);
                GameSessionContext.SelectDroid("raccoon");
                yield return OpenFirstCampaignBattle();
                var controller = UnityEngine.Object.FindAnyObjectByType<BattleSceneController>();
                var type = typeof(BattleSceneController);
                var simulation = (BattleSimulation)type.GetField("_simulation", Private).GetValue(controller);
                type.GetField("_firstBattleGuide", Private).SetValue(controller, null);
                type.GetField("_botTurnController", Private).SetValue(controller, null);
                var ally = simulation.State.GetLivingUnits(BattleTeamId.Player).Single();
                var enemy = simulation.State.GetLivingUnits(BattleTeamId.Opponent).Single();
                ally.ApplyDamage(ally.Health - 15, "fixture");
                simulation.EndActiveTurn();
                Assert.That(simulation.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));
                var weapons = simulation.ActiveInventory.Weapons;
                simulation.ActiveInventory.Select(weapons.ToList().FindIndex(weapon => weapon.WeaponId == "weapon.impulse"));
                var camera = Camera.main;
                var canvas = UnityEngine.Object.FindObjectsByType<Canvas>()
                    .FirstOrDefault(root => root.isRootCanvas && root.renderMode == RenderMode.ScreenSpaceOverlay);
                Time.captureDeltaTime = 1f / 30f;
                SetCamera(camera, ally.Position + new Vector2(.60f, 1.02f), 2.55f);
                Assert.That(simulation.TryFire(CampaignCombatTextTests.AimAt(enemy.Position, ally.Position)).Outcome,
                    Is.EqualTo(BattleFireOutcome.Fired));
                bool capture = Environment.GetEnvironmentVariable("GAME_MEMORIAL_CAPTURE") == "1";
                int death = -1;
                var inscriptions = new System.Collections.Generic.List<string>();
                var spiritRise = float.NegativeInfinity;
                var spiritStart = float.NaN;
                bool wasDark = false;
                float minLit = 1f;
                float inscriptionWidth = 0f;
                for (int frame = 0; frame < 225; frame++)
                {
                    yield return null;
                    if (ally.IsDefeated && death < 0) death = frame;
                    var spirit = GameObject.Find("Defeat Spirit");
                    if (spirit)
                    {
                        if (float.IsNaN(spiritStart)) spiritStart = spirit.transform.position.y;
                        spiritRise = Mathf.Max(spiritRise, spirit.transform.position.y - spiritStart);
                    }
                    var plaque = GameObject.Find("Glass Memorial");
                    var text = plaque ? plaque.GetComponentInChildren<TMPro.TextMeshPro>() : null;
                    if (text)
                    {
                        if (text.enabled && text.color.a > .08f)
                        {
                            string visible = text.text[..text.maxVisibleCharacters];
                            if (!inscriptions.Contains(visible)) inscriptions.Add(visible);
                            if (visible == "R.I.P.")
                            {
                                minLit = Mathf.Min(minLit, text.color.a);
                                inscriptionWidth = Mathf.Max(inscriptionWidth, text.textBounds.size.x * text.transform.lossyScale.x);
                            }
                        }
                        else if (inscriptions.Contains("R.I.P.")) wasDark = true;
                    }
                    if (capture) CampaignCombatTextTests.Capture(camera, canvas, $"crater-and-memorial/defeat/{frame:D3}");
                    if (death >= 0 && frame >= death + 76) break;
                }
                Assert.That(death, Is.GreaterThanOrEqualTo(0), "The actual enemy shot must defeat the raccoon.");
                Assert.That(spiritRise, Is.GreaterThan(.75f), "A visible spirit must rise from the defeated fighter.");
                Assert.That(inscriptions, Is.EqualTo(new[] { "R", "R.", "R.I", "R.I.", "R.I.P", "R.I.P." }));
                Assert.That(inscriptionWidth, Is.InRange(.30f, .60f), "The text stays within the glass.");
                Assert.That(minLit, Is.LessThan(.6f), "The finished inscription flickers before it goes dark.");
                Assert.That(wasDark, Is.True, "The inscription turns off while the physical marker remains.");
                Debug.Log($"Memorial presentation: defeat frame {death}, spirit rose {spiritRise:F2}.");
            }
            finally
            {
                Time.captureDeltaTime = oldDelta;
                slot.SetValue(null, previous);
                GameSessionContext.SelectDroid(oldDroid);
                save.Delete();
            }
        }

        [UnityTest]
        public IEnumerator CampaignShowsGroundImpactAndFighterReactionWithPhysicalKnockback()
        {
            AppServices.Initialize();
            var slot = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var previous = AppServices.SaveService;
            var oldDroid = GameSessionContext.SelectedDroidId;
            var oldDelta = Time.captureDeltaTime;
            var save = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".json"));
            var data = save.LoadOrCreate().Data;
            data.settings.hasSelectedLanguage = true;
            data.settings.adminModeEnabled = false;
            save.Save(data);
            try
            {
                slot.SetValue(null, save);
                GameSessionContext.SelectDroid("raccoon");
                yield return OpenFirstCampaignBattle();

                var controller = UnityEngine.Object.FindAnyObjectByType<BattleSceneController>();
                var type = typeof(BattleSceneController);
                var simulation = (BattleSimulation)type.GetField("_simulation", Private).GetValue(controller);
                var grid = ((BattleTerrain)type.GetField("_battleTerrain", Private).GetValue(controller)).Grid;
                type.GetField("_firstBattleGuide", Private).SetValue(controller, null);
                type.GetField("_botTurnController", Private).SetValue(controller, null);

                var ally = simulation.State.GetLivingUnits(BattleTeamId.Player).Single();
                var enemy = simulation.State.GetLivingUnits(BattleTeamId.Opponent).Single();
                var allyView = GameObject.Find(ally.UnitId).GetComponentInChildren<BattleUnitView>();
                var fighter = allyView.GetComponentInChildren<RoundFighterRig>();
                var camera = Camera.main;
                var canvas = UnityEngine.Object.FindObjectsByType<Canvas>()
                    .FirstOrDefault(root => root.isRootCanvas && root.renderMode == RenderMode.ScreenSpaceOverlay);
                bool capture = Environment.GetEnvironmentVariable("GAME_BATTLE_IMPACT_CAPTURE") == "1";
                Time.captureDeltaTime = 1f / 30f;

                var groundX = Mathf.Lerp(ally.Position.x, enemy.Position.x, .23f);
                Assert.That(grid.TryFindSurfaceBelow(groundX, Mathf.Max(ally.Position.y, enemy.Position.y) + 4f, 12f, out var groundY), Is.True);
                Assert.That(groundY, Is.LessThan(ally.Position.y - .2f), "The ground fixture aims at the floor before the crates.");
                var groundPoint = new Vector2(groundX, groundY);
                var impact = default(ImpactResolvedEvent);
                int impacts = 0;
                var damage = default(DamageEvent);
                int damageEvents = 0;
                simulation.ImpactResolved += result => { impacts++; impact = result; };
                simulation.DamageApplied += (_, result) => { damageEvents++; damage = result; };

                int index = simulation.ActiveInventory.Weapons.ToList().FindIndex(weapon => weapon.WeaponId == "weapon.impulse");
                Assert.That(index, Is.GreaterThanOrEqualTo(0));
                type.GetMethod("OnHudWeaponSelected", Private).Invoke(controller, new object[] { index });
                yield return null;
                SetCamera(camera, groundPoint + Vector2.up * 1.1f, 3.6f);
                type.GetField("_aimState", Private).SetValue(controller, CampaignCombatTextTests.AimAt(allyView.FirePoint.position, groundPoint));
                type.GetMethod("Fire", Private).Invoke(controller, null);

                bool sawGroundVisual = false;
                int groundFrame = -1;
                for (int frame = 0; frame < 135; frame++)
                {
                    yield return null;
                    if (impacts > 0 && groundFrame < 0) groundFrame = frame;
                    var visual = GameObject.Find("Ground Impact")?.GetComponent<MeshFilter>();
                    sawGroundVisual |= visual && visual.sharedMesh.vertexCount > 0;
                    if (capture) CampaignCombatTextTests.Capture(camera, canvas, $"impact-presentation/ground/{frame:D3}");
                    if (groundFrame >= 0 && frame > groundFrame + 22) break;
                }
                Assert.That(groundFrame, Is.GreaterThanOrEqualTo(0));
                Assert.That(impact.TerrainChanged && impact.SurfaceMaterial.HasValue, Is.True, "The projectile actually hit and changed the surface.");
                Assert.That(impact.Point.y, Is.EqualTo(groundY).Within(.55f), "This shot must hit the floor itself.");
                Assert.That(sawGroundVisual, Is.True, "The ground impact must render a visible mesh.");
                Assert.That(damageEvents, Is.Zero, "A ground-only hit does not produce character damage.");

                for (int frame = 0; frame < 270 && simulation.State.Turn.ActiveTeam != BattleTeamId.Opponent; frame++)
                    yield return null;
                Assert.That(simulation.State.Turn.ActiveTeam, Is.EqualTo(BattleTeamId.Opponent));
                index = simulation.ActiveInventory.Weapons.ToList().FindIndex(weapon => weapon.WeaponId == "weapon.impulse");
                Assert.That(index, Is.GreaterThanOrEqualTo(0));
                simulation.ActiveInventory.Select(index);
                SetCamera(camera, ally.Position + new Vector2(1.25f, .65f), 2.9f);
                var start = ally.Position;
                var baseRotation = fighter.transform.localRotation;
                Assert.That(simulation.TryFire(CampaignCombatTextTests.AimAt(enemy.Position, ally.Position)).Outcome,
                    Is.EqualTo(BattleFireOutcome.Fired));

                bool sawFighterVisual = false, sawFlinch = false;
                float displacement = 0f;
                int fighterFrame = -1;
                for (int frame = 0; frame < 170; frame++)
                {
                    yield return null;
                    if (impacts > 1 && fighterFrame < 0) fighterFrame = frame;
                    var visual = GameObject.Find("Fighter Impact")?.GetComponent<MeshFilter>();
                    sawFighterVisual |= visual && visual.sharedMesh.vertexCount > 0;
                    sawFlinch |= Quaternion.Angle(fighter.transform.localRotation, baseRotation) > 2f;
                    if (fighterFrame >= 0) displacement = Mathf.Max(displacement, Mathf.Abs(ally.Position.x - start.x));
                    if (capture) CampaignCombatTextTests.Capture(camera, canvas, $"impact-presentation/fighter/{frame:D3}");
                    if (fighterFrame >= 0 && frame > fighterFrame + 28) break;
                }
                Assert.That(fighterFrame, Is.GreaterThanOrEqualTo(0));
                Assert.That(impact.DamagedDirectTargetId, Is.EqualTo(ally.UnitId));
                Assert.That(damageEvents, Is.EqualTo(1));
                Assert.That(damage.HealthAfter, Is.LessThan(damage.HealthBefore));
                Assert.That(sawFighterVisual && sawFlinch, Is.True, "The actual contact drives both the impact layers and flinch.");
                Assert.That(displacement, Is.GreaterThan(.15f), "The motor displaces the fighter after the shot.");
                Debug.Log($"Impact presentation: ground contact frame {groundFrame}, fighter contact frame {fighterFrame}, knockback {displacement:F2}.");
            }
            finally
            {
                Time.captureDeltaTime = oldDelta;
                slot.SetValue(null, previous);
                GameSessionContext.SelectDroid(oldDroid);
                save.Delete();
            }
        }

        private static IEnumerator OpenFirstCampaignBattle()
        {
            yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
            MenuSceneController.EnsureCreated();
            yield return null;
            foreach (string name in new[] { "Daily Login Close", "Rewards Back", "Arsenal Back" })
                if (GameObject.Find(name)) CampaignCombatTextTests.Click(name);
            foreach (string name in new[] { "Play Button", "Atlas Sector 1", "Campaign Planet 1", "Open Selected Mission" })
            {
                CampaignCombatTextTests.Click(name);
                yield return null;
            }
            float deadline = Time.realtimeSinceStartup + 40f;
            while (SceneManager.GetActiveScene().name != GameSceneNames.Battle && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(GameSceneNames.Battle));
            yield return null;
        }

        private static void SetCamera(Camera camera, Vector2 center, float size)
        {
            camera.orthographicSize = size;
            camera.transform.position = new Vector3(center.x, center.y, camera.transform.position.z);
        }
    }
}
