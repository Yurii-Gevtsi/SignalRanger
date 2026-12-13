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
using Game.Gameplay.Battle.Motion;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Terrain;
using Game.Gameplay.Battle.Weapons;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class AlliedCombatExpressionTests
    {
        private static readonly string[] Crew = { "raccoon", "alien", "golem", "robot", "dragon" };
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [UnityTest]
        public IEnumerator Campaign([ValueSource(nameof(Crew))] string species) => Encounter(species, false, false);
        [UnityTest]
        public IEnumerator Dungeon([ValueSource(nameof(Crew))] string species) => Encounter(species, true, false);
        [UnityTest]
        public IEnumerator CampaignWithHeadwear([ValueSource(nameof(Crew))] string species) => Encounter(species, false, true);
        [UnityTest]
        public IEnumerator DungeonWithHeadwear([ValueSource(nameof(Crew))] string species) => Encounter(species, true, true);
        [UnityTest]
        public IEnumerator CampaignFooting([ValueSource(nameof(Crew))] string species) => Encounter(species, false, false, inspectFooting: true);
        [UnityTest]
        public IEnumerator MonumentFooting() => Encounter("raccoon", false, false, inspectMonument: true);
        [UnityTest]
        public IEnumerator ForestEdgeTurningAndJumpArcs() => Encounter("raccoon", false, false, inspectNavigation: true);

        [UnityTest]
        public IEnumerator FittingWindowsSwayBothWrists()
        {
            AppServices.Initialize();
            var previous = AppServices.SaveService;
            var previousSpecies = GameSessionContext.SelectedDroidId;
            var slot = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var save = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".json"));
            var data = save.LoadOrCreate().Data;
            data.profile.introCompleted = true;
            data.inventory.selectedSpecies = "raccoon";
            save.Save(data);
            try
            {
                slot.SetValue(null, save);
                GameSessionContext.SelectDroid("raccoon");
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                MenuSceneController.EnsureCreated();
                yield return null;
                foreach (var back in new[] { "Rewards Back", "Arsenal Back" })
                    if (GameObject.Find(back)) { Click(back); yield return null; }
                Click("Menu Character");
                Click("Crew Equipment");
                yield return null;
                yield return CheckFittingWrists("Crew Gear Fighter Preview", "idle_near Preview", "wardrobe");
                Click("Crew Gear Back");
                yield return null;
                Click("Crew Profile Close");
                foreach (string button in new[] { "Play Button", "Campaign Mode Tab Portal", "Enter Portal" })
                {
                    Click(button);
                    yield return null;
                }
                yield return CheckFittingWrists("Portal Raccoon Preview", "sword_near Preview", "portal");
            }
            finally
            {
                slot.SetValue(null, previous);
                GameSessionContext.SelectDroid(previousSpecies);
                save.Delete();
            }
        }

        private static IEnumerator CheckFittingWrists(string preview, string nearName, string scene)
        {
            var root = GameObject.Find(preview).transform;
            var near = (RectTransform)root.Find(nearName);
            var far = (RectTransform)root.Find("idle_far Preview");
            var chest = (RectTransform)root.Find("body_skin Preview");
            Assert.That(near && far && chest, Is.True, preview);
            var nearRest = near.anchoredPosition - chest.anchoredPosition;
            var farRest = far.anchoredPosition - chest.anchoredPosition;
            var nearRotation = near.localRotation;
            var farRotation = far.localRotation;
            float nearOrbit = 0f, farOrbit = 0f, nearAngle = 0f, farAngle = 0f;
            string directory = Environment.GetEnvironmentVariable("GAME_WRIST_CAPTURE_DIR");
            for (int frame = 0; frame < 48; ++frame)
            {
                yield return new WaitForSecondsRealtime(1f / 16f);
                nearOrbit = Mathf.Max(nearOrbit, Vector2.Distance(near.anchoredPosition - chest.anchoredPosition, nearRest));
                farOrbit = Mathf.Max(farOrbit, Vector2.Distance(far.anchoredPosition - chest.anchoredPosition, farRest));
                nearAngle = Mathf.Max(nearAngle, Quaternion.Angle(near.localRotation, nearRotation));
                farAngle = Mathf.Max(farAngle, Quaternion.Angle(far.localRotation, farRotation));
                if (!string.IsNullOrEmpty(directory))
                    CrewLoungeTests.Capture(frame.ToString("D3"), Path.Combine(directory, scene));
            }
            Assert.That(Mathf.Min(nearOrbit, farOrbit), Is.GreaterThan(.3f), preview);
            Assert.That(Mathf.Min(nearAngle, farAngle), Is.GreaterThan(2f), preview);
        }

        private static IEnumerator Encounter(string species, bool dungeon, bool withHeadwear,
            bool inspectFooting = false, bool inspectNavigation = false, bool inspectMonument = false)
        {
            AppServices.Initialize();
            var previous = AppServices.SaveService;
            var previousSpecies = GameSessionContext.SelectedDroidId;
            var slot = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var save = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".json"));
            var data = save.LoadOrCreate().Data;
            var crew = data.inventory.crew;
            if (!crew.hired.Contains(species)) crew.hired.Add(species);
            crew.TryAssign(species, 0);
            data.inventory.selectedSpecies = species;
            Array.Clear(data.inventory.portalGear.equipped, 0, data.inventory.portalGear.equipped.Length);
            if (withHeadwear)
            {
                string headwear = species == "robot" ? "crusader" : "caesar";
                var wardrobe = data.inventory.portalGear;
                wardrobe.owned.Add(PortalGearCatalog.Key(headwear, PortalGearCatalog.HeadSlot));
                Assert.That(wardrobe.Equip(headwear, PortalGearCatalog.HeadSlot, species), Is.True);
            }
            data.settings.adminModeEnabled = inspectNavigation || inspectMonument;
            data.campaign.lastPlayedPlanetChapterId = inspectNavigation ? "chapter.grib"
                : inspectMonument ? "chapter.city" : "chapter.basics";
            save.Save(data);
            var oldDelta = Time.captureDeltaTime;
            try
            {
                string capture = Environment.GetEnvironmentVariable("GAME_CREW_FRAMES");
                bool saveFrames = capture == "1";
                bool captureDungeon = capture == "dungeon" && dungeon && !withHeadwear;
                bool captureWrist = Environment.GetEnvironmentVariable("GAME_WRIST_CAPTURE_DIR") != null &&
                    !withHeadwear && (dungeon || species == "alien");
                slot.SetValue(null, save);
                GameSessionContext.SelectDroid(species);
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                MenuSceneController.EnsureCreated();
                yield return null;
                foreach (var back in new[] { "Rewards Back", "Arsenal Back" })
                    if (GameObject.Find(back)) { Click(back); yield return null; }
                string[] path = dungeon ? new[] { "Play Button", "Campaign Mode Tab Portal", "Enter Portal", "Portal Start Dungeon" }
                    : new[] { "Play Button", "Atlas Sector 1",
                        inspectNavigation ? "Campaign Planet 4" : inspectMonument ? "Campaign Planet 3" : "Campaign Planet 1", "Open Selected Mission" };
                foreach (string button in path)
                {
                    if (withHeadwear && button == "Portal Start Dungeon") PortalLobbyTests.CaptureGear("combat-preview-" + species);
                    Click(button);
                    yield return null;
                }
                string scene = dungeon ? GameSceneNames.Dungeon : GameSceneNames.Battle;
                float deadline = Time.realtimeSinceStartup + 45f;
                while (SceneManager.GetActiveScene().name != scene && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.AreEqual(scene, SceneManager.GetActiveScene().name);
                yield return null;
                var controller = UnityEngine.Object.FindAnyObjectByType<BattleSceneController>();
                BattleUnitState unit = null;
                if (!dungeon)
                {
                    var sim = Field<BattleSimulation>(controller, "_simulation");
                    unit = sim.State.GetUnit(sim.State.Turn.ActiveUnitId);
                    Assert.That(unit.TeamId, Is.EqualTo(BattleTeamId.Player));
                    // Rendering each PNG is offline work; the campaign clock counts real wall time.
                    if (saveFrames) Field<TurnMovementState>(sim, "_playerMovement").Reset(300f);
                }
                var hero = dungeon ? GameObject.Find("RouteAction").GetComponentInParent<Canvas>().transform.parent
                    .GetComponentsInChildren<RoundFighterRig>().Single(r => r.transform.parent.name == "RaccoonRig")
                    : GameObject.Find(unit.UnitId).GetComponentInChildren<RoundFighterRig>();
                Assert.That(hero.name, Is.EqualTo("Round Fighter " + (dungeon && species == "raccoon" ? "raccoon_dungeon" : species)));
                if (withHeadwear)
                {
                    var helmet = hero.transform.Find("helmet").GetComponent<SpriteRenderer>();
                    Assert.That(helmet.sortingOrder, Is.GreaterThan(hero.Body.sortingOrder));
                }
                var cam = dungeon ? GameObject.Find("DungeonCamera").GetComponent<Camera>() : Field<Camera>(controller, "_camera");
                if (inspectNavigation)
                {
                    yield return CheckForestNavigation(controller, unit, cam);
                    yield break;
                }
                if (inspectFooting)
                {
                    yield return CheckCampaignFooting(controller, unit, hero, cam, species);
                    yield break;
                }
                if (inspectMonument)
                {
                    yield return CheckMonumentFooting(controller, unit, hero, cam);
                    yield break;
                }
                var health = dungeon ? GameObject.Find("Hero Health").GetComponent<TMP_Text>() : null;
                string Health() => dungeon ? health.text : unit.Health.ToString();
                string hp = Health();
                string folder = (withHeadwear ? "crew-headwear/" : "crew-emotions/") +
                    (dungeon ? "dungeon/" : "campaign/") + species;
                Time.captureDeltaTime = 1f / 16f;
                int actionFrame = dungeon ? 204 : 365;
                var originalScale = hero.Body.transform.localScale;
                float low = float.MaxValue, high = float.MinValue;
                var idleKeys = new HashSet<int>();
                var gazeKeys = new HashSet<Sprite>();
                bool captureGaze = !dungeon && !withHeadwear && species == "raccoon" &&
                    Environment.GetEnvironmentVariable("GAME_GAZE_CAPTURE") == "1";
                bool captureIdlePace = !dungeon && !withHeadwear && species == "raccoon" &&
                    Environment.GetEnvironmentVariable("GAME_IDLE_PACE_CAPTURE") == "1";
                int lastExpressionFrame = -1, pausedTransitions = 0;
                var angryKeys = new HashSet<int>();
                var face = hero.Body.transform.Find("Painted face").GetComponent<SpriteRenderer>();
                var vapor = hero.Body.transform.Find("Nostril vapor")?.GetComponent<SpriteRenderer>();
                Assert.That(vapor != null, Is.EqualTo(species == "dragon"));
                var vaporKeys = new HashSet<Sprite>();
                int blinkFrame = -1, chuckleFrame = -1, smirkPeaks = 0, holdFrames = 0, previousKey = -1;
                var nearPalm = hero.transform.Find("Smirk near palm")?.GetComponent<SpriteRenderer>();
                var farPalm = hero.transform.Find("Smirk far palm")?.GetComponent<SpriteRenderer>();
                var sword = dungeon ? hero.Held.Find("weapon").GetComponent<SpriteRenderer>() : null;
                var nearWrist = dungeon ? hero.Held : hero.transform.Find("idle_near");
                var farWrist = hero.transform.Find("idle_far");
                var nearWristRest = nearWrist.localPosition;
                var farWristRest = farWrist.localPosition;
                var nearWristRotation = nearWrist.localRotation;
                var farWristRotation = farWrist.localRotation;
                var bladeAtGrip = sword ? sword.transform.localPosition : Vector3.zero;
                float nearTravel = 0f, farTravel = 0f, nearRock = 0f, farRock = 0f;
                int impact = -1, latestImpact = -1;
                var nearFoot = hero.transform.Find("foot_near");
                var farFoot = hero.transform.Find("foot_far");
                Vector3 nearRest = nearFoot.localPosition, farRest = farFoot.localPosition;
                for (int frame = 0; frame < actionFrame + 96; frame++)
                {
                    if (frame == actionFrame)
                    {
                        Assert.That(high - low, Is.GreaterThan(.003f * hero.Height), "The chest must lift while standing.");
                        Assert.That(Mathf.Min(nearTravel, farTravel), Is.GreaterThan(2f), "Both wrists must sway.");
                        Assert.That(Mathf.Min(nearRock, farRock), Is.GreaterThan(2f), "Both wrists must rock in place.");
                        if (dungeon) Click("RouteAction");
                        else
                        {
                            CollectionAssert.IsSubsetOf(new[] { 1, 2, 3, 9, 10, 11, 12, 13, 14, 15 }, idleKeys);
                            if (species == "raccoon") Assert.That(gazeKeys.Count, Is.GreaterThan(40));
                            else CollectionAssert.IsSubsetOf(new[] { 18, 19, 22, 23 }, idleKeys);
                            Assert.That(smirkPeaks, Is.EqualTo(1), "The face should settle once.");
                            Assert.That(holdFrames, Is.InRange(15, 17), "Hold the expression for one second.");
                            Assert.That(pausedTransitions, Is.EqualTo(2), "Blink, look and smirk need separate breathing intervals.");
                            typeof(BattleSceneController).GetField("_firstBattleGuide", Private).SetValue(controller, null);
                            var weapons = Field<WeaponInventoryRuntime>(controller, "_inventory");
                            int index = weapons.Weapons.ToList().FindIndex(w => w.WeaponId == "weapon.impulse");
                            Assert.That(index, Is.GreaterThanOrEqualTo(0));
                            typeof(BattleSceneController).GetMethod("OnHudWeaponSelected", Private).Invoke(controller, new object[] { index });
                            typeof(BattleSceneController).GetField("_aimState", Private).SetValue(controller, new AimState(unit.Position, Vector2.down, 3f, true));
                            typeof(BattleSceneController).GetMethod("Fire", Private).Invoke(controller, null);
                        }
                    }
                    yield return null;
                    if (!dungeon && frame < actionFrame && face.enabled)
                    {
                        if (lastExpressionFrame >= 0 && frame > lastExpressionFrame + 1)
                        {
                            Assert.That(frame - lastExpressionFrame - 1, Is.InRange(79, 82), "The fighter breathes for five seconds between expressions.");
                            ++pausedTransitions;
                        }
                        lastExpressionFrame = frame;
                    }
                    int key = -1;
                    if (face.enabled && face.sprite.texture.name == "gaze")
                    {
                        Assert.That(!dungeon && species == "raccoon", Is.True);
                        Assert.That((Vector2)face.transform.localPosition, Is.EqualTo((Vector2)hero.Body.sprite.bounds.center +
                            Vector2.Scale(RaccoonGazeClip.Offset(hero.Body.sprite.bounds.size),
                                new Vector2(hero.Body.flipX ? -1f : 1f, 1f))));
                        gazeKeys.Add(face.sprite);
                        if (captureGaze) Record(cam, hero, $"raccoon-gaze/campaign/{frame:D3}");
                    }
                    else if (face.enabled)
                    {
                        var rect = face.sprite.rect;
                        Assert.That(face.sprite.texture.name, Is.EqualTo("combat_faces"));
                        key = 4 * Mathf.RoundToInt((face.sprite.texture.height - rect.yMax) / rect.height) + Mathf.RoundToInt(rect.x / rect.width);
                    }
                    Assert.That(hero.Body.transform.localScale, Is.EqualTo(originalScale), "The original body must keep its proportions.");
                    string currentHp = Health();
                    if (currentHp != hp)
                    {
                        hp = currentHp;
                        if (impact < 0) impact = frame;
                        latestImpact = frame;
                    }
                    if (dungeon)
                    {
                        Assert.That((nearPalm && nearPalm.enabled) || (farPalm && farPalm.enabled), Is.False);
                        if (impact < 0) Assert.That(key, Is.EqualTo(-1), "Dungeon face stays neutral until actual HP loss.");
                        else if (key >= 0) Assert.That(key, Is.InRange(4, 7), "Only anger plays after damage.");
                    }
                    if (frame < actionFrame)
                    {
                        Assert.That(nearFoot.localPosition, Is.EqualTo(nearRest), "The near foot must stay planted at rest.");
                        Assert.That(farFoot.localPosition, Is.EqualTo(farRest), "The far foot must stay planted at rest.");
                        float chest = hero.Body.transform.position.y;
                        low = Mathf.Min(low, chest);
                        high = Mathf.Max(high, chest);
                        if (sword) Assert.That(sword.color.a, Is.GreaterThan(.99f));
                        if (frame < 64)
                        {
                            nearTravel = Mathf.Max(nearTravel, Vector3.Distance(nearWristRest, nearWrist.localPosition));
                            farTravel = Mathf.Max(farTravel, Vector3.Distance(farWristRest, farWrist.localPosition));
                            nearRock = Mathf.Max(nearRock, Quaternion.Angle(nearWristRotation, nearWrist.localRotation));
                            farRock = Mathf.Max(farRock, Quaternion.Angle(farWristRotation, farWrist.localRotation));
                        }
                        if (sword) Assert.That(sword.transform.localPosition, Is.EqualTo(bladeAtGrip));
                        if (key >= 0) idleKeys.Add(key);
                        if (key == 1 && blinkFrame < 0) blinkFrame = frame;
                        if (key == 8 && chuckleFrame < 0) chuckleFrame = frame;
                        if (key == 15)
                        {
                            if (previousKey != 15) smirkPeaks++;
                            holdFrames++;
                            Assert.That(nearPalm && nearPalm.enabled && farPalm && farPalm.enabled, Is.True);
                        }
                    }
                    previousKey = key;
                    if (impact >= 0 && key >= 4 && key <= 7) angryKeys.Add(key);
                    if (vapor && vapor.enabled)
                    {
                        Assert.That(impact, Is.GreaterThanOrEqualTo(0));
                        if (vaporKeys.Count == 0) Assert.That(key, Is.EqualTo(7), "Exhale begins at the peak snarl.");
                        vaporKeys.Add(vapor.sprite);
                    }
                    if (saveFrames) Record(cam, hero, folder + "/" + frame.ToString("D3"));
                    if (captureIdlePace && frame is >= 60 and <= 246 && frame % 2 == 0)
                        Record(cam, hero, $"idle-pace/campaign/{frame:D3}");
                    if (captureDungeon && (frame < 64 || frame >= actionFrame))
                        Record(cam, hero, $"dungeon-breath-damage/{species}/{frame:D3}");
                    if (captureWrist && (!dungeon || frame < 64))
                        Record(cam, hero, $"wrist-sway/{(dungeon ? "dungeon" : "campaign")}/{species}/{frame:D3}");
                    if (latestImpact >= 0 && frame >= latestImpact + 14) break;
                }
                Assert.That(impact, Is.GreaterThanOrEqualTo(actionFrame), "The selected hero must actually lose HP.");
                CollectionAssert.AreEquivalent(new[] { 4, 5, 6, 7 }, angryKeys, "Damage should play every painted anger key.");
                Assert.That(face.enabled, Is.False, $"The original face should be visible after recovering from the last hit at frame {latestImpact}.");
                if (vapor)
                {
                    Assert.That(vaporKeys.Count, Is.GreaterThanOrEqualTo(6));
                    Assert.That(vapor.enabled, Is.False, "Nasal vapor must dissipate.");
                }
                Debug.Log($"Crew acting {folder} blink {blinkFrame} chuckle {chuckleFrame}");
                Debug.Log($"Crew recording {folder} impact {impact}");
            }
            finally
            {
                Time.captureDeltaTime = oldDelta;
                slot.SetValue(null, previous);
                GameSessionContext.SelectDroid(previousSpecies);
                save.Delete();
            }
        }

        private static T Field<T>(object target, string name) =>
            (T)target.GetType().GetField(name, Private).GetValue(target);

        private static IEnumerator CheckForestNavigation(BattleSceneController controller, BattleUnitState unit, Camera camera)
        {
            Assert.That(GameSessionContext.SelectedArenaId, Is.EqualTo("arena.forest"));
            var grid = Field<BattleTerrain>(controller, "_battleTerrain").Grid;
            var motor = Field<Dictionary<string, UnitMotor>>(controller, "_unitMotors")[unit.UnitId];
            var fighter = GameObject.Find(unit.UnitId).GetComponentInChildren<RoundFighterRig>();
            var nearFoot = fighter.transform.Find("foot_near");
            var farFoot = fighter.transform.Find("foot_far");
            var refresh = controller.GetType().GetMethod("RefreshUnitViews", Private);
            var bounds = GameObject.Find("reconstructed").GetComponent<SpriteRenderer>().bounds;
            float shelfX = bounds.min.x + bounds.size.x * .245f;
            float scanY = bounds.max.y - bounds.size.y * .39f;
            var pointer = new PointerEventData(EventSystem.current);
            GameObject left = GameObject.Find("Move Left");
            GameObject right = GameObject.Find("Move Right");
            GameObject jump = GameObject.Find("Jump Right");
            bool capture = Environment.GetEnvironmentVariable("GAME_FOREST_NAVIGATION_CAPTURE") == "1";
            bool found = false;
            Vector2 footing = default, beyond = default;
            for (float x = shelfX - .45f; x <= shelfX + .85f; x += grid.CellSize.x)
            {
                float sideX = x - motor.Profile.HalfWidth;
                if (!grid.TryFindSurfaceBelow(sideX, scanY, bounds.size.y * .12f, out float top)) continue;
                var candidate = new Vector2(x, top + motor.Profile.HalfHeight + .25f * grid.CellSize.y);
                if (motor.IsGrounded(candidate))
                    footing = candidate;
                else if (footing != default)
                {
                    beyond = candidate;
                    found = true;
                    break;
                }
            }
            Assert.That(found, Is.True, "The outer flank extends past real foothold at the forest shelf.");

            void Place(Vector2 position, int facing)
            {
                unit.MoveTo(position);
                unit.SetFacing(facing);
                motor.Teleport(position);
                refresh.Invoke(controller, null);
            }
            void RecordAt(Vector2 framing, string sequence, int frame)
            {
                if (!capture) return;
                var position = camera.transform.position;
                float size = camera.orthographicSize;
                camera.orthographicSize = 1.7f;
                camera.transform.position = new Vector3(framing.x, framing.y, position.z);
                DungeonCombatPreviewTests.Capture(camera, $"forest-navigation/{sequence}/{frame:D3}", 720, 405);
                camera.orthographicSize = size;
                camera.transform.position = position;
            }

            Time.captureDeltaTime = 1f / 30f;
            Place(footing, -1);
            Vector2 shelfFraming = footing + new Vector2(.5f, -.4f);
            for (int i = 0; i < 7; ++i) { yield return null; RecordAt(shelfFraming, "edge", i); }
            ExecuteEvents.Execute(right, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(right, pointer, ExecuteEvents.pointerUpHandler);
            for (int i = 7; i < 18; ++i) { yield return null; RecordAt(shelfFraming, "edge", i); }
            Assert.That(unit.FacingDirectionX, Is.EqualTo(1));
            Assert.That(unit.Position, Is.EqualTo(footing), "Tapping outward only turns at the edge.");
            Assert.That(motor.IsStable, Is.True);
            ExecuteEvents.Execute(right, pointer, ExecuteEvents.pointerDownHandler);
            for (int i = 18; i < 39; ++i) { yield return null; RecordAt(shelfFraming, "edge", i); }
            ExecuteEvents.Execute(right, pointer, ExecuteEvents.pointerUpHandler);
            Assert.That(unit.Position.x, Is.GreaterThanOrEqualTo(beyond.x));
            Assert.That(unit.Position.y, Is.LessThan(beyond.y - .15f), "The unit falls once its stance leaves the ledge.");

            float startX = bounds.min.x + bounds.size.x * .34f;
            float groundScan = bounds.min.y + bounds.size.y * .40f;
            Assert.That(grid.TryFindSurfaceBelow(startX, groundScan, bounds.size.y * .22f, out float ground), Is.True);
            var start = new Vector2(startX, ground + motor.Profile.HalfHeight + .25f * grid.CellSize.y);
            Place(start, 1);
            ExecuteEvents.Execute(left, pointer, ExecuteEvents.pointerDownHandler);
            Assert.That(unit.FacingDirectionX, Is.EqualTo(-1));
            Assert.That(unit.Position, Is.EqualTo(start));
            yield return new WaitForSecondsRealtime(.27f);
            for (int i = 0; i < 5; i++) yield return null;
            ExecuteEvents.Execute(left, pointer, ExecuteEvents.pointerUpHandler);
            Assert.That(unit.Position.x, Is.LessThan(start.x - .05f), "Holding the reverse button starts walking.");

            var jumpFraming = start + new Vector2(.95f, .55f);
            var heights = new float[2];
            var distances = new float[2];
            float earlyBackflipTravel = 0f, apexBackflipTravel = 0f;
            int backflipLanding = -1;
            for (int arc = 0; arc < 2; ++arc)
            {
                Place(start, 1);
                if (arc == 1)
                {
                    ExecuteEvents.Execute(left, pointer, ExecuteEvents.pointerDownHandler);
                    ExecuteEvents.Execute(left, pointer, ExecuteEvents.pointerUpHandler);
                    Assert.That(unit.FacingDirectionX, Is.EqualTo(-1));
                }
                RecordAt(jumpFraming, "jump-" + arc, 0);
                var nearWrist = fighter.transform.Find("idle_near");
                var farWrist = fighter.transform.Find("idle_far");
                float nearInitialY = nearWrist.localPosition.y;
                float farInitialY = farWrist.localPosition.y;
                float takeoffFacing = Mathf.Sign(fighter.transform.localScale.x);
                ExecuteEvents.Execute(jump, pointer, ExecuteEvents.pointerDownHandler);
                Assert.That(motor.IsJumping, Is.False, "The jump starts with the vertical arm swing on the ground.");
                float nearPeak = nearInitialY, farPeak = farInitialY;
                for (int prep = 0; prep < 7 && !motor.IsJumping; prep++)
                {
                    yield return null;
                    nearPeak = Mathf.Max(nearPeak, nearWrist.localPosition.y);
                    farPeak = Mathf.Max(farPeak, farWrist.localPosition.y);
                    RecordAt(jumpFraming, "windup-" + arc, prep);
                }
                Assert.That(nearPeak - nearInitialY, Is.GreaterThan(6f), "The near wrist rises before launch.");
                Assert.That(farPeak - farInitialY, Is.GreaterThan(6f), "The far wrist rises before launch.");
                Assert.That(motor.IsJumping, Is.True, "The wind-up leads into the jump.");
                float twist = 0f, previousAngle = 0f;
                float firstVisibleTurnRise = -1f, turnedToLanding = -1f;
                float nearAtLift = 0f, farAtLift = 0f;
                for (int i = 1; i < 61; ++i)
                {
                    bool wasStable = motor.IsStable;
                    yield return null;
                    RecordAt(jumpFraming, "jump-" + arc, i);
                    if (i == 1)
                    {
                        nearAtLift = nearWrist.localPosition.y;
                        farAtLift = farWrist.localPosition.y;
                        Assert.That(nearAtLift, Is.GreaterThanOrEqualTo(nearPeak - 2f));
                        Assert.That(farAtLift, Is.GreaterThanOrEqualTo(farPeak - 2f));
                    }
                    if (i == 4)
                    {
                        Assert.That(motor.IsJumping, Is.True);
                        Assert.That(nearWrist.localPosition.y, Is.LessThan(nearAtLift - 6f));
                        Assert.That(farWrist.localPosition.y, Is.LessThan(farAtLift - 6f));
                    }
                    heights[arc] = Mathf.Max(heights[arc], unit.Position.y - start.y);
                    if (arc == 1 && motor.IsJumping)
                    {
                        float angle = fighter.transform.parent.localEulerAngles.z;
                        twist += Mathf.Abs(Mathf.DeltaAngle(previousAngle, angle));
                        previousAngle = angle;
                        if (firstVisibleTurnRise < 0f && twist > 2f)
                        {
                            Assert.That(motor.Velocity.y, Is.GreaterThan(0f), "The first visible rotation is on the ascent.");
                            firstVisibleTurnRise = unit.Position.y - start.y;
                            Debug.Log($"Forest backflip first turn at frame {i}, jump phase {motor.JumpProgress:P1}, angle {twist:F1}°.");
                        }
                        if (turnedToLanding < 0f && Mathf.Sign(fighter.transform.localScale.x) != takeoffFacing)
                        {
                            Assert.That(twist, Is.EqualTo(720f).Within(4f), "Facing changes after both rotations.");
                            turnedToLanding = motor.JumpProgress;
                        }
                        float travel = Mathf.Abs(unit.Position.x - start.x);
                        if (motor.JumpProgress <= .28f) earlyBackflipTravel = travel;
                        if (motor.JumpProgress <= .50f) apexBackflipTravel = travel;
                    }
                    if (arc != 1 || !motor.IsStable) continue;
                    if (backflipLanding < 0) backflipLanding = i;
                    // The coroutine resumes before LateUpdate. Read the pose
                    // that was rendered after the first ground contact.
                    if (!wasStable) continue;
                    var split = nearFoot.position - farFoot.position;
                    Assert.That(Mathf.Abs(split.x) / fighter.Height, Is.LessThan(.335f),
                        $"The landing stance stays compact at frame {i}.");
                    Assert.That(Mathf.Abs(split.y) / fighter.Height, Is.LessThan(.085f),
                        $"The paws follow a shallow stagger at frame {i}.");
                    Assert.That(fighter.Moving, Is.False, "The last airborne displacement does not start a walking cycle.");
                }
                if (arc == 1)
                {
                    Assert.That(twist, Is.EqualTo(720f).Within(4f), "The fighter completes two turns before touching down.");
                    float firstVisibleTurnHeight = firstVisibleTurnRise / heights[arc];
                    Debug.Log($"Forest backflip first visible rotation at {firstVisibleTurnHeight:P1} of measured rise.");
                    Assert.That(firstVisibleTurnHeight, Is.InRange(.55f, .67f),
                        "The first visible rotation is close to 60% of the measured rise, within a rendered frame.");
                    Assert.That(turnedToLanding, Is.InRange(.85f, .96f), "The fighter faces the landing on the late descent.");
                }
                ExecuteEvents.Execute(jump, pointer, ExecuteEvents.pointerUpHandler);
                distances[arc] = unit.Position.x - start.x;
            }
            Assert.That(heights[1] - heights[0], Is.GreaterThan(.12f), "Backflip apex.");
            Assert.That(distances[0] - distances[1], Is.GreaterThan(.25f), "Forward reach.");
            Assert.That(earlyBackflipTravel, Is.LessThan(distances[1] * .08f), "The backflip starts almost vertically.");
            Assert.That(apexBackflipTravel, Is.InRange(distances[1] * .12f, distances[1] * .36f),
                "Horizontal travel begins near the apex and continues into the descent.");
            Assert.That(backflipLanding, Is.InRange(20, 50), "Capture must include landing and the settled pose.");
            Debug.Log($"Forest jump arcs {heights[0]:F2}/{heights[1]:F2} high, {distances[0]:F2}/{distances[1]:F2} long");
            Debug.Log($"Forest backflip contact frame {backflipLanding}");
        }

        private static IEnumerator CheckCampaignFooting(BattleSceneController controller, BattleUnitState unit,
            RoundFighterRig hero, Camera camera, string species)
        {
            var terrain = Field<BattleTerrain>(controller, "_battleTerrain");
            var grid = terrain.Grid;
            var motor = Field<Dictionary<string, UnitMotor>>(controller, "_unitMotors")[unit.UnitId];
            var feet = new[] { hero.transform.Find("foot_near"), hero.transform.Find("foot_far") };
            float initialSpan = Mathf.Abs(feet[0].position.x - feet[1].position.x);
            var start = unit.Position;
            var testPosition = start;
            float floor = start.y - motor.Profile.HalfHeight;
            if (species == "raccoon")
            {
                var sole = feet[0].GetComponent<SpriteRenderer>().sprite.bounds;
                float notchX = feet[0].TransformPoint(new Vector2(sole.center.x + sole.extents.x * .83f, sole.min.y)).x;
                Assert.That(grid.TryFindSurfaceBelow(notchX, floor + .2f, .4f, out float notchY), Is.True);
                Vector3 before = feet[0].localPosition;
                Assert.That(terrain.ApplyCrater(new Vector2(notchX, notchY), grid.CellSize.x * 1.35f), Is.True);
                terrain.FlushTextureUploads();
                yield return null;
                yield return null;
                Assert.That(feet[0].localPosition.x, Is.EqualTo(before.x).Within(.001f));
                Assert.That(Mathf.Abs(hero.transform.TransformVector(feet[0].localPosition - before).y),
                    Is.LessThanOrEqualTo(grid.CellSize.y));
                Assert.That(Quaternion.Angle(feet[0].localRotation, Quaternion.identity), Is.LessThan(.01f));
            }
            float craterX = start.x - 1.7f;
            Assert.That(grid.TryFindSurfaceBelow(craterX, floor + .65f, 1.3f, out float craterFloor), Is.True);
            Assert.That(terrain.ApplyCrater(new Vector2(craterX, craterFloor), .60f), Is.True);
            terrain.FlushTextureUploads();
            float bestRise = 0f;
            for (float x = craterX - .60f; x <= craterX + .60f; x += grid.CellSize.x)
            {
                float far = x + feet[1].position.x - start.x;
                float near = x + feet[0].position.x - start.x;
                if (!grid.TryFindSurfaceBelow(near, floor + .65f, 1.30f, out float a) ||
                    !grid.TryFindSurfaceBelow(far, floor + .65f, 1.30f, out float b)) continue;
                float rise = Mathf.Abs(a - b);
                if (rise <= bestRise || rise > hero.Height * .16f) continue;
                bestRise = rise;
                testPosition = new Vector2(x, Mathf.Max(a, b) + motor.Profile.HalfHeight);
            }
            Assert.That(bestRise, Is.GreaterThan(grid.CellSize.y), "The stand uses the curved edge of a fresh crater.");

            motor.Teleport(testPosition);
            unit.MoveTo(testPosition);
            // Hold the location chosen for this test while the live rendering loop still animates the stance.
            var refresh = controller.GetType().GetMethod("RefreshUnitViews", Private);
            controller.enabled = false;
            refresh.Invoke(controller, null);
            yield return null;
            yield return null;

            float heightDifference = Mathf.Abs(feet[0].position.y - feet[1].position.y) / hero.Height;
            Assert.That(heightDifference, Is.LessThan(.09f),
                "The paws retain a small vertical stagger at the edge.");
            Assert.That(Mathf.Abs(feet[0].position.x - feet[1].position.x), Is.EqualTo(initialSpan).Within(.001f),
                "The terrain cannot slide the paws together.");
            float closest = float.PositiveInfinity;
            foreach (var foot in feet)
            {
                Assert.That(Quaternion.Angle(foot.localRotation, Quaternion.identity), Is.LessThan(.01f));
                var bounds = foot.GetComponent<SpriteRenderer>().sprite.bounds;
                for (int i = -8; i <= 8; ++i)
                {
                    var point = foot.TransformPoint(new Vector2(bounds.center.x + bounds.extents.x * .105f * i,
                        bounds.min.y + bounds.size.y * .06f));
                    if (!terrain.TryFindVisibleSoleSurface(point.x, testPosition.y - motor.Profile.HalfHeight + hero.Height * .24f,
                        hero.Height * .48f, out float y))
                        continue;
                    closest = Mathf.Min(closest, Mathf.Abs(point.y - y));
                }
            }
            Assert.That(closest, Is.LessThan(.012f * hero.Height), species + " has a supporting sole at the lip.");

            if (Environment.GetEnvironmentVariable("GAME_CAMPAIGN_FOOTING_CAPTURE") == "1")
            {
                Time.captureDeltaTime = 1f / 16f;
                camera.orthographicSize = hero.Height * 1.40f;
                camera.transform.position = new Vector3(testPosition.x, testPosition.y + .12f, camera.transform.position.z);
                for (int frame = 0; frame < 30; ++frame)
                {
                    DungeonCombatPreviewTests.Capture(camera, $"campaign-footing/{species}/{frame:D3}", 720, 405);
                    yield return null;
                }
            }
            controller.enabled = true;
        }

        private static IEnumerator CheckMonumentFooting(BattleSceneController controller, BattleUnitState unit,
            RoundFighterRig hero, Camera camera)
        {
            Assert.That(GameSessionContext.SelectedArenaId, Is.EqualTo("arena.monument"));
            var terrain = Field<BattleTerrain>(controller, "_battleTerrain");
            var motor = Field<Dictionary<string, UnitMotor>>(controller, "_unitMotors")[unit.UnitId];
            var bounds = GameObject.Find("reconstructed").GetComponent<SpriteRenderer>().bounds;
            var near = hero.transform.Find("foot_near");
            var far = hero.transform.Find("foot_far");
            float stance = Mathf.Abs(near.localPosition.x - far.localPosition.x);
            var refresh = controller.GetType().GetMethod("RefreshUnitViews", Private);
            bool capture = Environment.GetEnvironmentVariable("GAME_CAMPAIGN_FOOTING_CAPTURE") == "1";
            int frame = 0;
            controller.enabled = false;
            Time.captureDeltaTime = 1f / 16f;
            foreach (float position in new[] { .275f, .312f, .342f })
            {
                float x = bounds.min.x + bounds.size.x * position;
                Assert.That(terrain.Grid.TryFindSurfaceBelow(x, bounds.max.y, bounds.size.y * .50f, out float floor), Is.True);
                var center = new Vector2(x, floor + motor.Profile.HalfHeight);
                unit.SetFacing(position < .3f ? -1 : 1);
                motor.Teleport(center);
                unit.MoveTo(center);
                refresh.Invoke(controller, null);
                // Wait for the walk blend triggered by fixture placement to finish before measuring the standing pose.
                float settleDeadline = Time.realtimeSinceStartup + 1f;
                while (hero.Moving && Time.realtimeSinceStartup < settleDeadline) yield return null;
                Assert.That(hero.Moving, Is.False);
                yield return null;
                camera.orthographicSize = hero.Height * 1.32f;
                camera.transform.position = new Vector3(center.x, center.y + hero.Height * .23f, camera.transform.position.z);
                for (int sample = 0; sample < 14; ++sample)
                {
                    Assert.That(Quaternion.Angle(near.localRotation, Quaternion.identity), Is.LessThan(.01f));
                    Assert.That(Quaternion.Angle(far.localRotation, Quaternion.identity), Is.LessThan(.01f));
                    Assert.That(Mathf.Abs(near.localPosition.x - far.localPosition.x), Is.EqualTo(stance).Within(.001f));
                    Assert.That(Mathf.Abs(near.position.y - far.position.y), Is.LessThan(hero.Height * .067f));
                    if (capture) DungeonCombatPreviewTests.Capture(camera, $"monument-footing/{frame++:D3}", 720, 405);
                    yield return null;
                }
            }
            controller.enabled = true;
        }

        private static void Click(string name)
        {
            var button = GameObject.Find(name)?.GetComponent<Button>();
            Assert.That(button && button.interactable, Is.True, name);
            button.onClick.Invoke();
        }

        private static void Record(Camera cam, RoundFighterRig hero, string name)
        {
            var previousPosition = cam.transform.position;
            float previousSize = cam.orthographicSize;
            try
            {
                cam.orthographicSize = hero.Height * .93f;
                cam.transform.position = new Vector3(hero.transform.parent.position.x + hero.Height * .22f,
                    hero.transform.position.y + hero.Height * .53f, previousPosition.z);
                DungeonCombatPreviewTests.Capture(cam, name, 384, 264);
            }
            finally { cam.transform.position = previousPosition; cam.orthographicSize = previousSize; }
        }
    }
}
