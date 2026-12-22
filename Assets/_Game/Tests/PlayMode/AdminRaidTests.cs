using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.App;
using Game.Core;
using Game.Data.Save;
using Game.Gameplay.Battle.Assembly;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Weapons;
using Game.Progression.Modes;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class AdminRaidTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [UnityTest]
        public IEnumerator FaceFramesStayRegisteredInTheRaid([ValueSource(typeof(RoundFighterRig), nameof(RoundFighterRig.Playable))] string species)
            => CheckRaidGesture(species);

        [UnityTest]
        public IEnumerator EquippedGlovesFollowTheFingerPads() => CheckRaidGesture("robot", "crusader");

        private static IEnumerator CheckRaidGesture(string species, string gloves = null)
        {
            AppServices.Initialize();
            var slot = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var previous = AppServices.SaveService;
            string previousSpecies = GameSessionContext.SelectedDroidId;
            float previousDelta = Time.captureDeltaTime;
            var save = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".json"));
            try
            {
                var data = save.LoadOrCreate().Data;
                data.settings.hasSelectedLanguage = true;
                data.settings.adminModeEnabled = true;
                if (!data.inventory.crew.hired.Contains(species)) data.inventory.crew.hired.Add(species);
                data.inventory.crew.TryAssign(species, 0);
                data.inventory.selectedSpecies = species;
                if (gloves != null)
                {
                    var wardrobe = data.inventory.portalGear;
                    wardrobe.owned.Add(PortalGearCatalog.Key(gloves, PortalGearCatalog.GloveSlot));
                    Assert.That(wardrobe.Equip(gloves, PortalGearCatalog.GloveSlot, species), Is.True);
                }
                save.Save(data);
                slot.SetValue(null, save);
                GameSessionContext.SelectDroid(species);
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                MenuSceneController.EnsureCreated();
                yield return null;
                foreach (string back in new[] { "Rewards Back", "Arsenal Back" })
                    if (GameObject.Find(back)) { Click(back); yield return null; }
                foreach (string button in new[] { "Play Button", "Campaign Mode Tab Raid", "Raid Test", "Start Raid" })
                {
                    Click(button);
                    yield return null;
                }
                float deadline = Time.realtimeSinceStartup + 45;
                while (SceneManager.GetActiveScene().name != GameSceneNames.Battle && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(GameSessionContext.IsAdminTestRaid, Is.True);
                yield return null;
                var controller = UnityEngine.Object.FindAnyObjectByType<BattleSceneController>();
                var sim = Field<BattleSimulation>(controller, "_simulation");
                var rig = GameObject.Find(sim.State.Turn.ActiveUnitId).GetComponentInChildren<RoundFighterRig>();
                Assert.That(rig.name, Is.EqualTo("Round Fighter " + species));
                var body = rig.Body;
                var face = body.transform.Find("Painted face").GetComponent<SpriteRenderer>();
                var camera = Field<Camera>(controller, "_camera");
                var observed = new HashSet<int>();
                bool capture = Environment.GetEnvironmentVariable("GAME_FACE_REGISTRATION_CAPTURE") == "1";
                var gestureFrames = Environment.GetEnvironmentVariable("GAME_GESTURE_CAPTURE_DIR");
                Vector3 centre = body.bounds.center;
                void CapturePose(string name)
                {
                    var position = camera.transform.position;
                    float size = camera.orthographicSize;
                    try
                    {
                        camera.orthographicSize = rig.Height * 1.1f;
                        camera.transform.position = new Vector3(centre.x, centre.y, position.z);
                        DungeonCombatPreviewTests.Capture(camera, Path.Combine(gestureFrames, name), 600, 380);
                    }
                    finally
                    {
                        camera.transform.position = position;
                        camera.orthographicSize = size;
                    }
                }
                var bodySprite = body.sprite;
                var restScale = body.transform.localScale;
                var samples = new List<string>();
                string actor = gloves == null ? species : species + "-" + gloves;
                float glovePadX = gloves != null &&
                    PortalGearCatalog.Current.Rect(PortalGearCatalog.Key(gloves, PortalGearCatalog.GloveSlot)).inwardThumb ? .31f : .55f;
                var smirkKeys = new List<int>();
                int hold = 0, longestHold = 0;
                var nearHand = rig.transform.Find("idle_near");
                var farHand = rig.transform.Find("idle_far");
                var nearPalm = rig.transform.Find("Smirk near palm").GetComponent<SpriteRenderer>();
                var farPalm = rig.transform.Find("Smirk far palm").GetComponent<SpriteRenderer>();
                float restGap = Vector3.Distance(nearHand.localPosition, farHand.localPosition);
                float minGap = restGap, minWristY = nearHand.localPosition.y, maxWristY = minWristY;
                float minSlide = 0, maxSlide = 0;
                Time.captureDeltaTime = 1f / 24f;
                for (int frame = 0; frame < 520; frame++)
                {
                    yield return null;
                    if (frame < 22)
                    {
                        minWristY = Mathf.Min(minWristY, nearHand.localPosition.y);
                        maxWristY = Mathf.Max(maxWristY, nearHand.localPosition.y);
                    }
                    Assert.That(body.sprite, Is.SameAs(bodySprite));
                    Assert.That(body.transform.localScale, Is.EqualTo(restScale));
                    bool first = false;
                    int key = -1;
                    if (face.enabled)
                    {
                        var rect = face.sprite.rect;
                        key = 4 * (Mathf.RoundToInt((face.sprite.texture.height - rect.yMax) / rect.height)) + Mathf.RoundToInt(rect.x / rect.width);
                        if (key >= 8)
                        {
                            if (smirkKeys.Count == 0 || smirkKeys[^1] != key) { smirkKeys.Add(key); hold = 0; }
                            longestHold = Mathf.Max(longestHold, ++hold);
                            if (key == 15)
                            {
                                if (gloves != null && !string.IsNullOrEmpty(gestureFrames))
                                    CapturePose("gloves-" + frame.ToString("D3"));
                                Assert.That(nearPalm.enabled && farPalm.enabled, Is.True);
                                Assert.That(nearPalm.sprite, Is.SameAs(nearHand.GetComponent<SpriteRenderer>().sprite));
                                Assert.That(farPalm.sprite, Is.SameAs(farHand.GetComponent<SpriteRenderer>().sprite));
                                if (gloves != null) Assert.That(nearPalm.sprite.name, Is.EqualTo(gloves + "_gloves"));
                                Vector3 Point(SpriteRenderer palm, float x, float y)
                                {
                                    var local = (Vector2.Scale(palm.sprite.rect.size, new Vector2(x,y)) - palm.sprite.pivot) / palm.sprite.pixelsPerUnit;
                                    if (palm.flipX) local.x = -local.x;
                                    return rig.transform.InverseTransformPoint(palm.transform.TransformPoint(local));
                                }
                                var a = Point(nearPalm, gloves == null ? .31f : glovePadX, .10f);
                                var b = Point(farPalm, gloves == null ? .69f : glovePadX, .10f);
                                var wristA = Point(nearPalm, .50f, .83f);
                                var wristB = Point(farPalm, .50f, .83f);
                                Assert.That(wristA.y, Is.LessThan(a.y));
                                Assert.That(wristB.y, Is.LessThan(b.y));
                                Assert.That(wristB.x - wristA.x, Is.GreaterThan(18f), "The wrists must remain apart.");
                                Assert.That(Vector3.Angle(a - wristA, b - wristB), Is.LessThan(90f));
                                minGap = Mathf.Min(minGap, rig.transform.InverseTransformVector(nearPalm.bounds.center - farPalm.bounds.center).magnitude);
                                Assert.That(Vector3.Distance(a,b), Is.LessThan(14f), "Finger pads lost contact.");
                                minSlide = Mathf.Min(minSlide, a.y-b.y);
                                maxSlide = Mathf.Max(maxSlide, a.y-b.y);
                            }
                        }
                        first = observed.Add(key);
                        if (first)
                        {
                            // Overlay UVs must map to the authored sprite rectangle including transparent margins.
                            var bodyOrigin = -bodySprite.pivot / bodySprite.pixelsPerUnit;
                            var bodySize = bodySprite.rect.size / bodySprite.pixelsPerUnit;
                            var patchOrigin = (Vector2)face.transform.localPosition -
                                Vector2.Scale(face.sprite.pivot / face.sprite.pixelsPerUnit, face.transform.localScale);
                            var patchSize = Vector2.Scale(rect.size / face.sprite.pixelsPerUnit, face.transform.localScale);
                            Assert.That(Vector2.Distance(patchOrigin, bodyOrigin) * bodySprite.pixelsPerUnit, Is.LessThan(.1f), species);
                            Assert.That(Vector2.Distance(patchSize, bodySize) * bodySprite.pixelsPerUnit, Is.LessThan(.1f), species);
                        }
                    }
                    if (!capture) continue;
                    var lastPosition = camera.transform.position;
                    float lastSize = camera.orthographicSize;
                    camera.orthographicSize = rig.Height * .83f;
                    camera.transform.position = new Vector3(centre.x, centre.y - .04f * rig.Height, lastPosition.z);
                    string folder = "registered-raid/" + actor + "/";
                    DungeonCombatPreviewTests.Capture(camera, folder + frame.ToString("D3"), 384, 300);
                    if (key >= 8 || (smirkKeys.Count > 0 && frame < 230))
                        DungeonCombatPreviewTests.Capture(camera, folder + "hands/" + frame.ToString("D3"), 768, 600);
                    if (first)
                    {
                        face.enabled = false;
                        DungeonCombatPreviewTests.Capture(camera, folder + "base/" + frame.ToString("D3") + "-" + key, 384, 300);
                        face.enabled = true;
                        Vector2 Project(Vector2 uv)
                        {
                            var local = (Vector2.Scale(bodySprite.rect.size, uv) - bodySprite.pivot) / bodySprite.pixelsPerUnit;
                            if (body.flipX) local.x = -local.x;
                            if (body.flipY) local.y = -local.y;
                            var p = camera.transform.InverseTransformPoint(body.transform.TransformPoint(local));
                            return new Vector2(192 + 150 * p.x / camera.orthographicSize, 150 - 150 * p.y / camera.orthographicSize);
                        }
                        var tl = Project(Vector2.up);
                        var tr = Project(Vector2.one);
                        var bl = Project(Vector2.zero);
                        samples.Add(FormattableString.Invariant($"{frame},{key},{tl.x:F4},{tl.y:F4},{tr.x:F4},{tr.y:F4},{bl.x:F4},{bl.y:F4}"));
                    }
                    camera.transform.position = lastPosition;
                    camera.orthographicSize = lastSize;
                }
                Assert.That(longestHold, Is.InRange(23, 27), "The sly expression should settle for one second.");
                CollectionAssert.AreEqual(new[] {8,9,10,11,12,13,14,15,14,13,12,11,10,9,8}, smirkKeys);
                CollectionAssert.AreEquivalent(Enumerable.Range(1, 15), observed);
                Assert.That(minGap, Is.LessThan(restGap * .42f), "The palms must come together.");
                Assert.That(minSlide, Is.LessThan(-4f));
                Assert.That(maxSlide, Is.GreaterThan(4f));
                Assert.That(nearPalm.enabled || farPalm.enabled, Is.False, "The hands should return to their resting pose.");
                Assert.That(maxWristY - minWristY, Is.GreaterThan(.75f), "The free wrist should sway as the chest rises.");
                if (capture)
                    File.WriteAllLines(Path.Combine(Application.dataPath, "../Logs/dungeon-combat-preview/registered-raid",
                        actor, "projection.csv"), samples);

                // Begin aiming during the next gesture and verify that it yields the hands immediately.
                for (int frame = 0; frame < 650 && !nearPalm.enabled; ++frame) yield return null;
                Assert.That(nearPalm.enabled && farPalm.enabled, Is.True);
                var inventory = Field<WeaponInventoryRuntime>(controller, "_inventory");
                int impulse = inventory.Weapons.ToList().FindIndex(w => w.WeaponId == "weapon.impulse");
                Assert.That(impulse, Is.GreaterThanOrEqualTo(0));
                typeof(BattleSceneController).GetMethod("OnHudWeaponSelected", Private).Invoke(controller, new object[] { impulse });
                yield return null;
                yield return null;
                Assert.That(Field<bool>(controller, "_playerWeaponSelected"), Is.True);
                Assert.That(nearPalm.enabled || farPalm.enabled, Is.False);
                if (gloves != null && !string.IsNullOrEmpty(gestureFrames))
                    CapturePose("equipped");
            }
            finally
            {
                Time.captureDeltaTime = previousDelta;
                slot.SetValue(null, previous);
                GameSessionContext.SelectDroid(previousSpecies);
                AppServices.Session.SelectNextMission();
                save.Delete();
            }
        }

        [UnityTest]
        public IEnumerator TestDifficultyUsesRaidMenuAndKeepsThePlayerInBattle()
        {
            AppServices.Initialize();
            var slot = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var previous = AppServices.SaveService;
            var previousSpecies = GameSessionContext.SelectedDroidId;
            var capture = Environment.GetEnvironmentVariable("GAME_ADMIN_RAID_CAPTURE") == "1";
            bool captureWristCycle = Environment.GetEnvironmentVariable("GAME_WRIST_CAPTURE_DIR") != null;
            var oldDelta = Time.captureDeltaTime;
            var save = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".json"));
            var data = save.LoadOrCreate().Data;
            data.settings.adminModeEnabled = false;
            data.settings.hasSelectedLanguage = true;
            var chapters = CampaignPlanetCatalog.Sectors[0].Planets.Select(p => p.ChapterId);
            foreach (var mission in AppServices.Missions.Where(m => chapters.Contains(m.ChapterId)))
                data.campaign.completedMissionIds.Add(mission.MissionId);

            try
            {
                slot.SetValue(null, save);
                foreach (bool admin in new[] { false, true })
                {
                    if (admin) data.campaign.completedMissionIds.Clear();
                    data.settings.adminModeEnabled = admin;
                    yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                    MenuSceneController.EnsureCreated();
                    yield return null;
                    foreach (var back in new[] { "Rewards Back", "Arsenal Back" })
                        if (GameObject.Find(back)) { Click(back); yield return null; }
                    Click("Play Button");
                    yield return null;
                    Click("Campaign Mode Tab Raid");
                    yield return null;
                    Assert.That(GameObject.Find("Raid Normal"), Is.Not.Null);
                    if (!admin)
                    {
                        Assert.That(GameObject.Find("Raid Test"), Is.Null);
                        Assert.That(AppServices.Session.PrepareRaid(RaidDifficulty.Test, "denied").IsAvailable, Is.False);
                    }
                }

                GameSessionContext.SelectDroid("raccoon");
                Click("Raid Test");
                yield return null;
                if (capture) PortalLobbyTests.CaptureGear("admin-test-raid");
                var prepared = AppServices.Session.PrepareRaid(RaidDifficulty.Test, "authorized");
                Assert.That(prepared.IsAvailable, Is.True);
                data.settings.adminModeEnabled = false;
                Assert.That(AppServices.Session.SelectRaid(prepared), Is.False);
                data.settings.adminModeEnabled = true;
                Click("Start Raid");
                float deadline = Time.realtimeSinceStartup + 50;
                while (SceneManager.GetActiveScene().name != GameSceneNames.Battle && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(GameSceneNames.Battle));
                yield return null;
                Assert.That(GameObject.Find("Raid Briefing"), Is.Null);

                var controller = UnityEngine.Object.FindAnyObjectByType<BattleSceneController>();
                var simulation = Field<BattleSimulation>(controller, "_simulation");
                var inventory = Field<WeaponInventoryRuntime>(controller, "_inventory");
                var player = simulation.State.GetUnit(simulation.State.Turn.ActiveUnitId);
                Assert.That(player.TeamId, Is.EqualTo(BattleTeamId.Player));
                Assert.That(GameSessionContext.SelectedArenaId, Is.EqualTo(prepared.ArenaId));
                var target = simulation.State.GetTeam(BattleTeamId.Opponent).Units.Single();
                Assert.That(player.Health, Is.EqualTo(10_000_000));
                Assert.That(target.Health, Is.EqualTo(10_000_000));
                var targetPosition = target.Position;
                var turn = simulation.State.Turn.TurnNumber;
                var rig = GameObject.Find(player.UnitId).GetComponentInChildren<RoundFighterRig>();
                var face = rig.Body.transform.Find("Painted face").GetComponent<SpriteRenderer>();
                var camera = Field<Camera>(controller, "_camera");
                Time.captureDeltaTime = 1f / 16f;

                var sequence = new List<int>();
                var gazeKeys = new HashSet<Sprite>();
                bool captureGaze = Environment.GetEnvironmentVariable("GAME_GAZE_CAPTURE") == "1";
                bool captureIdlePace = Environment.GetEnvironmentVariable("GAME_IDLE_PACE_CAPTURE") == "1";
                int quiet = 0;
                for (int frame = 0; frame < 530; frame++)
                {
                    yield return null;
                    if (!face.enabled) quiet++;
                    else
                    {
                        var rect = face.sprite.rect;
                        int row = Mathf.RoundToInt((face.sprite.texture.height - rect.yMax) / rect.height);
                        bool gaze = face.sprite.texture.name == "gaze";
                        if (gaze) gazeKeys.Add(face.sprite);
                        int expression = gaze ? 3 : row <= 1 ? row : row <= 3 ? 2 : 3;
                        if (sequence.Count == 0 || sequence[^1] != expression)
                        {
                            if (sequence.Count > 0) Assert.That(quiet, Is.InRange(79, 82), "Each pose leaves five seconds to breathe.");
                            sequence.Add(expression);
                            quiet = 0;
                        }
                    }
                    bool gazeFrame = captureGaze && face.enabled && face.sprite.texture.name == "gaze";
                    bool paceFrame = captureIdlePace && frame is >= 60 and <= 246 && frame % 2 == 0;
                    if (capture || captureWristCycle || gazeFrame || paceFrame)
                    {
                        var pos = camera.transform.position;
                        float size = camera.orthographicSize;
                        camera.orthographicSize = rig.Height * (captureWristCycle ? .92f : 1.2f);
                        camera.transform.position = new Vector3(rig.Body.bounds.center.x, rig.Body.bounds.center.y, pos.z);
                        string folder = paceFrame ? "idle-pace/raid" : gazeFrame ? "raccoon-gaze/raid" :
                            captureWristCycle ? "wrist-sway/raid" : "admin-raid/face";
                        DungeonCombatPreviewTests.Capture(camera, $"{folder}/{frame:D3}", 384, 264);
                        camera.orthographicSize = size;
                        camera.transform.position = pos;
                    }
                }
                CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 0 }, sequence,
                    "The test raid previews blink, anger, smirk and look before looping.");
                Assert.That(gazeKeys.Count, Is.GreaterThan(40));

                simulation.AdvancePlayerTurnClock(1000);
                simulation.EndActiveTurn();
                Assert.That(simulation.State.Turn.ActiveUnitId, Is.EqualTo(player.UnitId));
                var index = inventory.Weapons.ToList().FindIndex(w => w.WeaponId == "weapon.impulse");
                Assert.That(index, Is.GreaterThanOrEqualTo(0));
                typeof(BattleSceneController).GetMethod("OnHudWeaponSelected", Private)
                    .Invoke(controller, new object[] { index });
                int originalAmmo = inventory.GetSelectedRemainingAmmo();
                int frameIndex = 0;
                var motorPosition = target.Position;
                for (int shot = 0; shot < 2; shot++)
                {
                    int before = target.Health;
                    // Aim down at the body so the first crater cannot change the second impact point.
                    var aim = new AimState(motorPosition + Vector2.up * 1.6f, Vector2.down, 6, true);
                    Assert.That(Field<bool>(controller, "_playerWeaponSelected"), Is.True, "The fire control must stay armed.");
                    typeof(BattleSceneController).GetField("_aimState", Private).SetValue(controller, aim);
                    typeof(BattleSceneController).GetMethod("Fire", Private).Invoke(controller, null);
                    for (int i = 0; i < 38; i++)
                    {
                        yield return null;
                        if (capture)
                        {
                            var pos = camera.transform.position;
                            float size = camera.orthographicSize;
                            camera.orthographicSize = 4f;
                            camera.transform.position = new Vector3(target.Position.x, target.Position.y + 1f, pos.z);
                            DungeonCombatPreviewTests.Capture(camera, $"admin-raid/fire/{frameIndex++:D3}", 576, 324);
                            camera.orthographicSize = size;
                            camera.transform.position = pos;
                        }
                    }
                    Assert.That(target.Health, Is.LessThan(before));
                    Assert.That(target.Position, Is.EqualTo(targetPosition));
                    Assert.That(simulation.State.Turn.ActiveUnitId, Is.EqualTo(player.UnitId));
                    Assert.That(simulation.State.Turn.TurnNumber, Is.EqualTo(turn));
                    Assert.That(inventory.GetSelectedRemainingAmmo(), Is.EqualTo(originalAmmo));
                }
            }
            finally
            {
                Time.captureDeltaTime = oldDelta;
                slot.SetValue(null, previous);
                GameSessionContext.SelectDroid(previousSpecies);
                AppServices.Session.SelectNextMission();
                save.Delete();
            }
        }

        private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Private).GetValue(owner);

        private static void Click(string name)
        {
            var button = GameObject.Find(name)?.GetComponent<Button>();
            Assert.That(button && button.interactable, Is.True, name);
            button.onClick.Invoke();
        }
    }
}
