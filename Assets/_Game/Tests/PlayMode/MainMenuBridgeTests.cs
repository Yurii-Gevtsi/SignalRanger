using System.Collections;
using System.Collections.Generic;
using System.IO;
using Game.App;
using Game.Core;
using Game.Data.Progression;
using Game.Data.Save;
using Game.Economy;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class MainMenuBridgeTests
    {
        private static readonly string[] Stations = { "golem", "alien", "robot", "dragon" };

        [UnityTest, Timeout(600000)] // The optional full-deck recording encodes over 1,400 screenshots.
        public IEnumerator BridgeCoordinatesSharedExpressionsAndExcursions()
        {
            AppServices.Initialize();
            var previous = AppServices.SaveService;
            var previousEconomy = AppServices.Economy;
            var saveProperty = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var economyProperty = typeof(AppServices).GetProperty(nameof(AppServices.Economy));
            var fixture = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, $"bridge-cues-{System.Guid.NewGuid()}.json"));
            fixture.LoadOrCreate();
            foreach (string id in Stations) fixture.Current.inventory.crew.hired.Add(id);
            fixture.Save(fixture.Current);
            float previousDelta = Time.captureDeltaTime;
            var polishCapture = System.Environment.GetEnvironmentVariable("GAME_BRIDGE_POLISH_CAPTURE_DIR");
            var dreamCapture = System.Environment.GetEnvironmentVariable("GAME_BRIDGE_DREAM_CAPTURE_DIR");
            var gazeCapture = System.Environment.GetEnvironmentVariable("GAME_BRIDGE_GAZE_CAPTURE_DIR");
            var paceCapture = System.Environment.GetEnvironmentVariable("GAME_BRIDGE_IDLE_PACE_CAPTURE_DIR");
            RenderTexture recordingTarget = null;
            Camera recordingCamera = null;
            Canvas recordingCanvas = null;
            bool ownsRecordingCamera = false;
            RenderTexture previousTarget = null;
            RenderMode previousMode = default;
            Camera previousCamera = null;
            float previousDistance = 0f;
            try
            {
                saveProperty.SetValue(null, fixture);
                economyProperty.SetValue(null, new EconomyService(fixture.Current));
                yield return OpenMenu();
                var bridge = (RectTransform)Find("Main Background").transform;
                var canvas = bridge.GetComponentInParent<Canvas>().rootCanvas;
                var viewport = (RectTransform)canvas.transform;
                if (!string.IsNullOrEmpty(polishCapture) || !string.IsNullOrEmpty(dreamCapture) ||
                    !string.IsNullOrEmpty(gazeCapture) || !string.IsNullOrEmpty(paceCapture))
                {
                    // The recorded view and the live departure checks need the same screen edge.
                    recordingCanvas = canvas;
                    previousMode = canvas.renderMode;
                    previousCamera = canvas.worldCamera;
                    previousDistance = canvas.planeDistance;
                    recordingCamera = Camera.main;
                    if (recordingCamera == null)
                    {
                        recordingCamera = new GameObject("Bridge Recording Camera").AddComponent<Camera>();
                        recordingCamera.tag = "MainCamera";
                        ownsRecordingCamera = true;
                    }
                    previousTarget = recordingCamera.targetTexture;
                    recordingTarget = RenderTexture.GetTemporary(1560, 720, 24);
                    recordingCamera.targetTexture = recordingTarget;
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = recordingCamera;
                    canvas.planeDistance = recordingCamera.nearClipPlane + .5f;
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    Assert.That(viewport.rect.width / viewport.rect.height, Is.EqualTo(1560f / 720f).Within(.01f));
                }
                var captain = Find("Bridge Figure raccoon").transform;
                var alien = Find("Alien Walking Rig").transform;
                var dragon = Find("Bridge Figure dragon").transform;
                var crew = new[] { captain, alien, dragon, Find("Bridge Figure robot").transform, Find("Bridge Figure golem").transform };
                var painted = new Image[crew.Length];
                var bodies = new RectTransform[crew.Length];
                var bodySizes = new Vector2[crew.Length];
                var previousCentre = new Vector2[crew.Length];
                var maxStep = new float[crew.Length];
                for (int i = 0; i < crew.Length; ++i)
                {
                    bodies[i] = (RectTransform)crew[i].Find("body_skin");
                    bodySizes[i] = bodies[i].rect.size;
                    painted[i] = bodies[i].Find("Bridge Expression")?.GetComponent<Image>();
                }
                var seen = new HashSet<int>();
                var gazeKeys = new HashSet<Sprite>();
                var gaze = bodies[0].Find("Raccoon Gaze").GetComponent<Image>();
                Vector2 gazeAnchor = gaze.rectTransform.anchoredPosition;
                int firstGaze = -1;
                var stationsSeen = new HashSet<int>();
                var targets = new HashSet<Vector2>();
                var recordedCues = new HashSet<string>();
                var keyLight = Find("Command Key Light").GetComponent<Image>();
                var screens = new MaskableGraphic[4];
                var rail = (RectTransform)Find("Command Rail").transform;
                var glassCentres = new[] { 82f, 145f, 211f, 275f };
                var screenState = new bool[4];
                var switched = new int[4];
                for (int i = 0; i < 4; i++) screens[i] = Find("Console Screen " + (i + 1)).GetComponent<MaskableGraphic>();
                var redOptics = Find("Angry Optics").GetComponent<Image>();
                var shock = Find("Electrical Discharge").GetComponent<Image>();
                var screwdriver = Find("Panel Screwdriver").GetComponent<Image>();
                var bottle = Find("Rum Bottle").GetComponent<Image>();
                var vapour = Find("Vapour").GetComponent<Image>();
                var cape = captain.Find("body_skin");
                float captainHomeX = ((RectTransform)cape).anchoredPosition.x;
                var nativeLid = cape.Find("Captain Eyelids").GetComponent<CanvasRenderer>();
                var dream = Find("Champion Dream").GetComponent<Image>();
                var snore = Find("Sleeping Exhale").GetComponent<Graphic>();
                Assert.That(dream.sprite.texture.name, Is.EqualTo("captain_champion_dream"));
                var idleWrist = (RectTransform)captain.Find("idle_near");
                var farWrist = (RectTransform)captain.Find("idle_far");
                var nearRest = idleWrist.localRotation;
                var farRest = farWrist.localRotation;
                float nearRock = 0f, farRock = 0f;
                float wristLow = float.PositiveInfinity, wristHigh = float.NegativeInfinity;
                float lastReturn = -10, robotShock = -10, golemCloud = -10;
                float captainRestY = bodies[0].anchoredPosition.y;
                int alienEdgeFrame = -1, dragonEdgeFrame = -1;
                int sleepFrames = 0, naps = 0;
                int leftDeckDuringNap = -1;
                int firstWave = -1, firstCloud = -1, firstStep = -1, lastSleepFrame = -100;
                int previousKey = -1, pacedKeyPairs = 0;
                int ambientEnded = -1, measuredPauses = 0;
                int bottleEnded = -1;
                bool litLastFrame = false, ambientLastFrame = false, bottleLastFrame = false;
                bool shockReaction = false, cloudReaction = false, sleptThroughShock = false, sleptThroughCloud = false;
                bool alienAway = false, dragonAway = false;
                int trips = 0;
                var directory = System.Environment.GetEnvironmentVariable("GAME_BRIDGE_CUE_CAPTURE_DIR");
                var wristCapture = System.Environment.GetEnvironmentVariable("GAME_WRIST_CAPTURE_DIR");
                var corners = new Vector3[4];
                float BodyEdge(int actor, float direction)
                {
                    bodies[actor].GetWorldCorners(corners);
                    float furthest = float.NegativeInfinity;
                    foreach (var corner in corners)
                        furthest = Mathf.Max(furthest, direction * viewport.InverseTransformPoint(corner).x);
                    return furthest;
                }
                void Mark(string cue, int frame)
                {
                    if (recordedCues.Add(cue)) Debug.Log($"Bridge cue {cue} frame {frame}");
                }
                Time.captureDeltaTime = 1f / 16f;
                const int bridgeFrames = 16 * 200;
                for (int frame = 0; frame < bridgeFrames; ++frame)
                {
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    float elapsed = frame / 16f;
                    var left = RectTransformUtility.CalculateRelativeRectTransformBounds(bridge, alien.Find("body_skin"));
                    var right = RectTransformUtility.CalculateRelativeRectTransformBounds(bridge, dragon.Find("body_skin"));
                    bool outLeft = left.max.x < bridge.rect.xMin;
                    bool outRight = right.min.x > bridge.rect.xMax;
                    if ((alienAway && !outLeft) || (dragonAway && !outRight)) lastReturn = elapsed;
                    if ((outLeft && !alienAway) || (outRight && !dragonAway))
                    {
                        ++trips;
                        Assert.That(elapsed - lastReturn, Is.GreaterThanOrEqualTo(2.8f));
                    }
                    bool lidDrawn = nativeLid.GetMesh() && nativeLid.GetMesh().vertexCount > 0;
                    bool asleep = lidDrawn && bodies[0].anchoredPosition.y < captainRestY - 5f &&
                        Mathf.DeltaAngle(0f, bodies[0].localEulerAngles.z) > 8f;
                    if (asleep)
                    {
                        if (sleepFrames++ == 0) Mark("captain-dozes", frame);
                        lastSleepFrame = frame;
                        if (leftDeckDuringNap < 0 && (outLeft || outRight)) leftDeckDuringNap = frame;
                        bool waves = snore.enabled && snore.canvasRenderer.GetMesh() &&
                            snore.canvasRenderer.GetMesh().vertexCount > 0;
                        if (waves && firstWave < 0)
                        {
                            firstWave = frame;
                            Mark("exhale-" + naps, frame);
                        }
                        if (dream.enabled && dream.color.a > .04f && firstCloud < 0)
                        {
                            Assert.That(firstWave, Is.GreaterThanOrEqualTo(0));
                            Assert.That(frame - firstWave, Is.GreaterThan(10), "A full exhale precedes the dream.");
                            firstCloud = frame;
                            Mark("champion-dream-" + naps, frame);
                        }
                        bool steppingOut = ((RectTransform)alien).anchoredPosition.x < -102.15f ||
                            ((RectTransform)dragon).anchoredPosition.x > 1451.15f;
                        if (steppingOut && firstStep < 0)
                        {
                            Assert.That(firstCloud, Is.GreaterThanOrEqualTo(0), "The crew waits for the dream.");
                            Assert.That(frame - firstCloud, Is.InRange(0, 15), "The first outgoing step accompanies the cloud.");
                            firstStep = frame;
                        }
                        Assert.That(keyLight.enabled, Is.False, "Console input stops while the captain sleeps.");
                        sleptThroughShock |= shock.enabled || elapsed - robotShock < 2f;
                        sleptThroughCloud |= vapour.enabled || elapsed - golemCloud < 2f;
                    }
                    else if (sleepFrames > 0)
                    {
                        if (sleepFrames >= 16)
                        {
                            Assert.That(firstStep, Is.GreaterThanOrEqualTo(0));
                            Assert.That(leftDeckDuringNap, Is.GreaterThanOrEqualTo(0));
                            Assert.That(frame - leftDeckDuringNap, Is.GreaterThanOrEqualTo(16 * 5),
                                "The captain stays asleep for five more seconds after the departure.");
                            Mark("wake-" + naps, frame);
                            ++naps;
                            Mark("captain-wakes", frame);
                        }
                        firstWave = firstCloud = firstStep = -1;
                        leftDeckDuringNap = -1;
                        sleepFrames = 0;
                    }
                    if (alienEdgeFrame < 0 && ((RectTransform)alien).anchoredPosition.x < -102.01f && BodyEdge(1, -1f) >= -viewport.rect.xMin)
                    {
                        alienEdgeFrame = frame;
                        Assert.That(sleepFrames, Is.GreaterThan(0), "The captain is asleep as the alien leaves.");
                        Assert.That(dream.enabled && dream.color.a > .90f);
                        Mark("alien-departure", frame);
                    }
                    if (dragonEdgeFrame < 0 && ((RectTransform)dragon).anchoredPosition.x > 1451.01f && BodyEdge(2, 1f) >= viewport.rect.xMax)
                    {
                        dragonEdgeFrame = frame;
                        Assert.That(sleepFrames, Is.GreaterThan(0), "The captain is asleep as the dragon leaves.");
                        Assert.That(dream.enabled && dream.color.a > .90f);
                        Mark("dragon-departure", frame);
                    }
                    Assert.That(outLeft && outRight, Is.False, "Both actors cannot be outside the bridge.");
                    (alienAway, dragonAway) = (outLeft, outRight);
                    if (shock.enabled)
                    {
                        robotShock = elapsed;
                        Mark("robot-discharge", frame);
                    }
                    if (screwdriver.enabled && screwdriver.color.a > .94f) Mark("screwdriver", frame);
                    if (bottleLastFrame && !bottle.enabled && bottleEnded < 0)
                    {
                        bottleEnded = frame;
                        Mark("bottle-away", frame);
                    }
                    bottleLastFrame = bottle.enabled;
                    if (vapour.enabled)
                    {
                        golemCloud = elapsed;
                        if (!recordedCues.Contains("golem-vapour"))
                        {
                            Assert.That(bottleEnded, Is.GreaterThanOrEqualTo(0));
                            Assert.That(frame - bottleEnded, Is.GreaterThanOrEqualTo(16 * 10), "The golem takes three times its former breathing pause after putting the bottle down.");
                            Mark("golem-vapour", frame);
                        }
                    }
                    var active = new HashSet<int>();
                    if (redOptics.enabled) active.Add(1);
                    if (lidDrawn && !asleep && Mathf.Abs(Mathf.DeltaAngle(0, bodies[0].localEulerAngles.z)) < 1f) active.Add(0);
                    if (redOptics.enabled) seen.Add(1);
                    if (gaze.enabled)
                    {
                        Assert.That(active.Add(3), Is.True);
                        Assert.That(painted[0].enabled, Is.False);
                        Assert.That(gaze.rectTransform.anchoredPosition, Is.EqualTo(gazeAnchor));
                        if (firstGaze < 0) firstGaze = frame;
                        if (frame - firstGaze < 58 && !string.IsNullOrEmpty(gazeCapture))
                            CrewLoungeTests.Capture(frame.ToString("D4"), gazeCapture);
                        gazeKeys.Add(gaze.sprite);
                        seen.Add(3);
                        stationsSeen.Add(0);
                        Mark("captain-gaze", frame);
                    }
                    bool otherAmbient = false;
                    for (int i = 0; i < painted.Length; ++i)
                    {
                        Assert.That(bodies[i].rect.size, Is.EqualTo(bodySizes[i]));
                        Assert.That(bodies[i].localScale, Is.EqualTo(Vector3.one));
                        var stageScale = crew[i].localScale;
                        Assert.That(Mathf.Abs(stageScale.x), Is.EqualTo(stageScale.y).Within(.001f), crew[i].name);
                        var centre = (Vector2)bridge.InverseTransformPoint(bodies[i].position);
                        if (frame > 0) maxStep[i] = Mathf.Max(maxStep[i], Vector2.Distance(centre, previousCentre[i]));
                        previousCentre[i] = centre;
                        var overlay = painted[i];
                        if (!overlay || !overlay.enabled) continue;
                        var rect = overlay.sprite.rect;
                        int row = Mathf.RoundToInt((overlay.sprite.texture.height - rect.yMax) / rect.height);
                        int emotion = row <= 1 ? row : row <= 3 ? 2 : 3;
                        Assert.That(active.Add(emotion), Is.True, $"Duplicate expression {emotion} on {crew[i].name} at frame {frame}");
                        seen.Add(emotion);
                        stationsSeen.Add(i);
                        if (i != 0)
                        {
                            otherAmbient = true;
                            continue;
                        }
                        float facing = bodies[0].anchoredPosition.x - captainHomeX;
                        Assert.That(emotion, Is.Not.EqualTo(1), "The captain never scowls on the bridge.");
                        shockReaction |= emotion == 2 && facing < 0 && elapsed - robotShock < 4;
                        cloudReaction |= emotion == 2 && facing > 0 && elapsed - golemCloud < 4;
                        if (shockReaction) Mark("shock-reaction", frame);
                        if (cloudReaction) Mark("cloud-reaction", frame);
                    }
                    int changedPanels = 0;
                    for (int i = 0; i < screens.Length; i++)
                    {
                        if (screens[i].enabled == screenState[i]) continue;
                        var hand = i < 2 ? idleWrist : farWrist;
                        var tip = hand.TransformPoint(Vector2.Scale(hand.rect.size, new Vector2(i < 2 ? -.24f : .24f, -.31f)));
                        float paintedX = rail.InverseTransformPoint(tip).x - rail.rect.xMin;
                        Assert.That(paintedX, Is.EqualTo(glassCentres[i]).Within(20f), "The changed display is under the fingertip.");
                        float distance = keyLight.transform.parent.InverseTransformVector(tip - keyLight.transform.position).magnitude;
                        Assert.That(distance, Is.LessThan(5f), "A screen changes on fingertip contact.");
                        Assert.That(keyLight.enabled, Is.True);
                        Assert.That(screens[i].material.shader.isSupported, Is.True);
                        screenState[i] = screens[i].enabled;
                        switched[i]++;
                        changedPanels++;
                        Mark("screen-" + (i + 1), frame);
                    }
                    Assert.That(changedPanels, Is.LessThanOrEqualTo(1));
                    if (active.Contains(0)) seen.Add(0);
                    if (ambientLastFrame && !otherAmbient) ambientEnded = frame;
                    if (!ambientLastFrame && otherAmbient && ambientEnded >= 0)
                    {
                        Assert.That(frame - ambientEnded, Is.GreaterThanOrEqualTo(80), "A shared expression leaves at least five seconds for breathing.");
                        ++measuredPauses;
                    }
                    ambientLastFrame = otherAmbient;
                    if (!string.IsNullOrEmpty(paceCapture) && firstGaze >= 0 && frame - firstGaze < 16 * 13 && frame % 2 == 0)
                        CrewLoungeTests.Capture(frame.ToString("D4"), paceCapture);
                    if (keyLight.enabled && targets.Add(keyLight.rectTransform.anchoredPosition) && targets.Count == 1)
                        Mark("console", frame);
                    bool lit = keyLight.enabled && keyLight.color.a > .55f;
                    if (lit && !litLastFrame)
                    {
                        if (previousKey >= 0 && frame - previousKey < 32)
                        {
                            Assert.That(frame - previousKey, Is.InRange(12, 17), "Consecutive console contacts are about 0.9 seconds apart.");
                            ++pacedKeyPairs;
                        }
                        previousKey = frame;
                    }
                    litLastFrame = lit;
                    if (elapsed < 2.5f)
                    {
                        wristLow = Mathf.Min(wristLow, idleWrist.anchoredPosition.y);
                        wristHigh = Mathf.Max(wristHigh, idleWrist.anchoredPosition.y);
                        nearRock = Mathf.Max(nearRock, Quaternion.Angle(nearRest, idleWrist.localRotation));
                        farRock = Mathf.Max(farRock, Quaternion.Angle(farRest, farWrist.localRotation));
                    }
                    if (!string.IsNullOrEmpty(wristCapture) && frame < 64)
                        CrewLoungeTests.Capture(frame.ToString("D3"), Path.Combine(wristCapture, "bridge"));
                    if (!string.IsNullOrEmpty(directory) && frame < 16 * 68)
                        CrewLoungeTests.Capture(frame.ToString("D4"), directory);
                    if (!string.IsNullOrEmpty(polishCapture) && frame < 16 * 89)
                        CrewLoungeTests.Capture(frame.ToString("D4"), polishCapture);
                    if (frame - lastSleepFrame > 16)
                        Assert.That(dream.enabled || snore.enabled, Is.False, "Sleep effects clear on waking.");
                    bool beginningNod = lidDrawn && Mathf.DeltaAngle(0f, bodies[0].localEulerAngles.z) > .8f;
                    if (!string.IsNullOrEmpty(dreamCapture) && (naps < 2 && beginningNod ||
                        naps <= 2 && frame - lastSleepFrame < 18))
                        CrewLoungeTests.Capture(frame.ToString("D4"), dreamCapture);
                }
                CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3 }, seen, "All four shared expressions must appear.");
                Assert.That(gazeKeys.Count, Is.GreaterThan(40));
                Assert.That(stationsSeen.Count, Is.EqualTo(5), "Every crew member uses the shared expression system.");
                Assert.That(trips, Is.GreaterThanOrEqualTo(2));
                Assert.That(alienEdgeFrame >= 0 && dragonEdgeFrame >= 0 && naps >= 2, Is.True, "Sleeps through both exits and wakes afterwards.");
                foreach (int changes in switched) Assert.That(changes, Is.GreaterThanOrEqualTo(2));
                for (int i = 0; i < crew.Length; i++)
                    Assert.That(maxStep[i], Is.LessThan(bridge.rect.width * .028f), $"Jarring displacement of {crew[i].name}");
                Debug.Log($"Bridge polish {bridgeFrames} consecutive samples, {naps} naps, max torso steps {string.Join(", ", maxStep)}");
                Assert.That(shockReaction || cloudReaction, Is.True, "The awake captain still reacts to the crew.");
                Assert.That((shockReaction || sleptThroughShock) && (cloudReaction || sleptThroughCloud), Is.True);
                Assert.That(targets.Count, Is.InRange(3, 6), "Contacts should land on several discrete console keys.");
                Assert.That(pacedKeyPairs, Is.GreaterThanOrEqualTo(6));
                Assert.That(measuredPauses, Is.GreaterThanOrEqualTo(3));
                Assert.That(recordedCues.Contains("golem-vapour"), Is.True);
                Assert.That(wristHigh - wristLow, Is.GreaterThan(.2f), "The free wrist follows idle breathing.");
                Assert.That(Mathf.Min(nearRock, farRock), Is.GreaterThan(2.6f), "Both bridge wrists swing during idle.");
            }
            finally
            {
                if (recordingTarget != null)
                {
                    recordingCanvas.renderMode = previousMode;
                    recordingCanvas.worldCamera = previousCamera;
                    recordingCanvas.planeDistance = previousDistance;
                    recordingCamera.targetTexture = previousTarget;
                    RenderTexture.ReleaseTemporary(recordingTarget);
                    if (ownsRecordingCamera) Object.DestroyImmediate(recordingCamera.gameObject);
                    Canvas.ForceUpdateCanvases();
                }
                Time.captureDeltaTime = previousDelta;
                saveProperty.SetValue(null, previous);
                economyProperty.SetValue(null, previousEconomy);
                fixture.Delete();
            }
        }

        [UnityTest]
        public IEnumerator CaptainNapsWithTheStarterCrew()
        {
            AppServices.Initialize();
            var previous = AppServices.SaveService;
            var previousEconomy = AppServices.Economy;
            var previousMaxLevel = CommanderProgressionTable.ForceMaxLevel;
            var saveProperty = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var economyProperty = typeof(AppServices).GetProperty(nameof(AppServices.Economy));
            var fixture = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, $"starter-nap-{System.Guid.NewGuid()}.json"));
            fixture.LoadOrCreate();
            fixture.Save(fixture.Current);
            float previousDelta = Time.captureDeltaTime;
            try
            {
                CommanderProgressionTable.ForceMaxLevel = false;
                saveProperty.SetValue(null, fixture);
                economyProperty.SetValue(null, new EconomyService(fixture.Current));
                yield return OpenMenu();
                foreach (var species in Stations) AssertStation(species, false);
                var captain = Find("Bridge Figure raccoon").transform;
                var head = captain.Find("body_skin");
                var eyelids = head.Find("Captain Eyelids").GetComponent<CanvasRenderer>();
                var exhale = head.Find("Sleeping Exhale").GetComponent<Graphic>();
                var dream = Find("Champion Dream").GetComponent<Image>();
                var directory = System.Environment.GetEnvironmentVariable("GAME_STARTER_NAP_CAPTURE_DIR");
                int asleep = -1, firstExhale = -1, firstDream = -1, awake = -1;
                Time.captureDeltaTime = 1f / 16f;
                for (int frame = 0; frame < 16 * 52; frame++)
                {
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    var mesh = eyelids.GetMesh();
                    if (asleep < 0 && mesh && mesh.vertexCount > 0 && Mathf.DeltaAngle(0f, head.localEulerAngles.z) > .8f)
                        asleep = frame;
                    if (firstExhale < 0 && exhale.enabled) firstExhale = frame;
                    if (firstDream < 0 && dream.enabled && dream.color.a > .8f) firstDream = frame;
                    if (firstDream >= 0 && !dream.enabled && !exhale.enabled && (!mesh || mesh.vertexCount == 0))
                    {
                        if (awake < 0) awake = frame;
                        if (frame >= awake + 10) break;
                    }
                    if (asleep >= 0 && frame % 2 == 0 && !string.IsNullOrEmpty(directory))
                        CrewLoungeTests.Capture(frame.ToString("D4"), directory);
                }
                Assert.That(asleep, Is.GreaterThanOrEqualTo(0));
                Assert.That(firstExhale, Is.GreaterThan(asleep));
                Assert.That(firstDream, Is.GreaterThan(firstExhale));
                Assert.That(awake - firstDream, Is.InRange(16 * 8, 16 * 10), "The settled dream lasts five extra seconds before waking.");
                Debug.Log($"Starter captain nap: lids {asleep}, exhale {firstExhale}, dream {firstDream}, awake {awake}");
            }
            finally
            {
                Time.captureDeltaTime = previousDelta;
                CommanderProgressionTable.ForceMaxLevel = previousMaxLevel;
                saveProperty.SetValue(null, previous);
                economyProperty.SetValue(null, previousEconomy);
                fixture.Delete();
            }
        }

        [UnityTest]
        public IEnumerator BridgeReflectsPurchasedCrewAndSurvivesReload()
        {
            AppServices.Initialize();
            var originalSave = AppServices.SaveService;
            var originalEconomy = AppServices.Economy;
            var originalMaxLevel = CommanderProgressionTable.ForceMaxLevel;
            var saveProperty = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var economyProperty = typeof(AppServices).GetProperty(nameof(AppServices.Economy));
            var path = Path.Combine(Application.temporaryCachePath, "bridge-" + System.Guid.NewGuid() + ".json");
            var fixture = new JsonFileSaveService(path);
            fixture.LoadOrCreate();
            fixture.Current.settings.hasSelectedLanguage = true;
            fixture.Save(fixture.Current);
            saveProperty.SetValue(null, fixture);
            economyProperty.SetValue(null, new EconomyService(fixture.Current));
            CommanderProgressionTable.ForceMaxLevel = false;

            try
            {
                yield return OpenMenu();
                foreach (var id in Stations)
                    AssertStation(id, false);
                Assert.That(Find("Main Background").GetComponent<Image>().sprite.texture.name, Is.EqualTo("bridge_satin"));
                var dockButtons = Find("Home Navigation").GetComponentsInChildren<Button>();
                Assert.That(dockButtons.Length, Is.EqualTo(6));
                Assert.That(Find("Home Navigation").GetComponent<Image>().sprite.texture.name, Is.EqualTo("panel"));
                Assert.That(Find("Play Button").transform.Find("Map Button Base").GetComponent<Image>().sprite.texture.name,
                    Is.EqualTo("atlas"));
                AssertDockLabels();
                Capture("01-starter");

                var captain = Find("Menu Character");
                var pointer = new PointerEventData(EventSystem.current);
                yield return AssertInvisibleHover(captain, pointer);
                Capture("05-captain-hover");
                ExecuteEvents.Execute(captain, pointer, ExecuteEvents.pointerClickHandler);
                yield return null;
                Capture("06-captain-open");
                Click("Crew Profile Close");
                ExecuteEvents.Execute(captain, pointer, ExecuteEvents.pointerExitHandler);
                yield return null;

                foreach (var dockButton in dockButtons)
                {
                    yield return AssertInvisibleHover(dockButton.gameObject, pointer);
                    if (dockButton.name == "Play Button")
                        Capture("08-dock-hover");
                    ExecuteEvents.Execute(dockButton.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                }

                foreach (var name in new[] { "Coins", "Premium" })
                {
                    var wallet = (RectTransform)Find(name).transform;
                    var icon = (RectTransform)wallet.Find("Currency Icon");
                    var image = icon.GetComponent<Image>();
                    Assert.That(image.preserveAspect, Is.True);
                    Assert.That(image.sprite.texture.name, Is.EqualTo(name == "Coins" ? "coin" : "vip_coin"));
                    Assert.That(icon.rect.width / wallet.rect.width, Is.EqualTo(.251f).Within(.001f));
                    Assert.That(icon.rect.height / wallet.rect.height, Is.EqualTo(.72f).Within(.001f));
                    Assert.That(icon.anchorMax.x, Is.LessThan(wallet.Find(name + " Value").GetComponent<RectTransform>().anchorMin.x));
                }

                Click("Architect Button");
                yield return null;
                Capture("07-workshop-wallets", "Architect Canvas");
                Click("Architect Back");
                Click("Inventory Button");
                yield return null;
                Click("Crew Gear Back");
                Click("Rewards Button");
                yield return null;
                Click("Rewards Back");
                Click("Shop Button");
                yield return null;
                Click("Shop Deck Back");
                Click("Play Button");
                yield return null;
                Capture("09-dock-campaign");
                Click("Atlas Back");

                Click("Crew Button");
                Capture("unhired");
                Click("Crew Recruit");
                Click("Crew Candidate golem");
                Assert.That(Find("Crew Hire").GetComponent<Button>().interactable, Is.False);
                Click("Crew Profile Close");
                Click("Crew Back");
                AssertStation("golem", false);

                fixture.Current.profile.commanderExperience = CommanderProgressionTable.GetExperienceRequiredForLevel(9);
                fixture.Current.economy.softCurrency = 1000;
                fixture.Save(fixture.Current);
                for (var i = 0; i < Stations.Length; i++)
                {
                    var id = Stations[i];
                    Click("Crew Button");
                    Click("Crew Recruit");
                    Click("Crew Candidate " + id);
                    yield return null;
                    if (i == 0)
                        Capture("02-hire");
                    Click("Crew Hire");
                    Click("Crew Profile Close");
                    Click("Crew Back");
                    if (id == "alien")
                        yield return CheckHologramGesture();
                    yield return null;
                    for (var j = 0; j < Stations.Length; j++)
                        AssertStation(Stations[j], j <= i);
                    if (i == 0)
                        Capture("03-golem");
                }

                var reopened = new JsonFileSaveService(path);
                reopened.LoadOrCreate();
                Assert.That(reopened.Current.economy.softCurrency, Is.EqualTo(340));
                Assert.That(reopened.Current.inventory.selectedSpecies, Is.EqualTo(SaveCrewRoster.Starter));
                saveProperty.SetValue(null, reopened);
                economyProperty.SetValue(null, new EconomyService(reopened.Current));
                yield return OpenMenu();
                foreach (var id in Stations)
                    AssertStation(id, true);
                Capture("04-full-after-reload");
                AssertDockLabels();
                var captureDir = System.Environment.GetEnvironmentVariable("GAME_BRIDGE_CAPTURE_DIR");
                if (!string.IsNullOrEmpty(captureDir))
                    CrewLoungeTests.Capture("04-full-16x9", captureDir, width: 1280, height: 720);
                yield return CheckCrewAtWork();
            }
            finally
            {
                saveProperty.SetValue(null, originalSave);
                economyProperty.SetValue(null, originalEconomy);
                CommanderProgressionTable.ForceMaxLevel = originalMaxLevel;
                fixture.Delete();
            }
        }

        private static IEnumerator CheckHologramGesture()
        {
            var stage = Find("Hologram Station").transform;
            var actor = (RectTransform)stage.Find("Alien Walking Rig");
            var hand = (RectTransform)actor.Find("idle_far");
            var face = actor.Find("body_skin").GetComponent<Image>();
            var expression = face.transform.Find("Bridge Expression").GetComponent<Image>();
            var projection = stage.Find("Alien Orbital Projection").GetComponent<RawImage>();
            var wallBeam = (RectTransform)stage.Find("Port Projector Beam");
            Assert.That(wallBeam.localEulerAngles.z, Is.Zero.Within(.01f));
            Assert.That(wallBeam.anchoredPosition.y, Is.EqualTo(projection.rectTransform.anchoredPosition.y + 35f).Within(1f));
            var console = stage.Find("alien_console");
            var sphere = console.Find("Sphere Illumination").GetComponent<Image>();
            var origin = actor.anchoredPosition;
            Assert.That(projection.enabled, Is.False, "Cold start");
            Assert.That(sphere.color.a, Is.Zero);
            Assert.That(hand.GetComponent<Image>().sprite, Is.SameAs(Resources.Load<Sprite>("Visuals/Species/alien/idle_far")));
            Assert.That(face.sprite, Is.Not.Null);
            var touched = false;
            var farSide = false;
            var tracingFromHome = false;
            var nearHand = actor.Find("idle_near");
            var torso = actor.Find("body_skin");
            var nearFoot = (RectTransform)actor.Find("foot_near");
            var initialFoot = nearFoot.anchoredPosition;
            var pivotedFoot = false;
            var leftwardSteps = 0;
            var previousX = origin.x;
            int offscreenFrames = 0;
            var behindPlinth = false;
            var inFrontOfPlinth = false;
            var blink = 0f;
            var atlasCells = new HashSet<Rect>();
            var oldDelta = Time.captureDeltaTime;
            var directory = System.Environment.GetEnvironmentVariable("GAME_HOLOGRAM_CAPTURE_DIR");
            var turnCapture = System.Environment.GetEnvironmentVariable("GAME_CREW_LIMB_BRIDGE_CAPTURE_DIR");
            var sampledTurnPoses = new HashSet<string>();
            var stills = System.Environment.GetEnvironmentVariable("GAME_BRIDGE_REVIEW_STILLS");
            try
            {
                Time.captureDeltaTime = 1f / 16f;
                for (var frame = 0; frame < 16 * 100; frame++)
                {
                    yield return null;
                    var palm = (Vector2)stage.InverseTransformPoint(hand.position);
                    var nearRect = (RectTransform)nearHand;
                    Vector2 fingertip = stage.InverseTransformPoint(nearHand.TransformPoint(
                        Vector2.Scale(nearRect.rect.size, new Vector2(-.08f, -.32f))));
                    Vector2 wrist = stage.InverseTransformPoint(nearHand.TransformPoint(
                        Vector2.Scale(nearRect.rect.size, new Vector2(.29f, .28f))));
                    touched |= nearHand.GetSiblingIndex() > torso.GetSiblingIndex() && fingertip.magnitude < 2f &&
                        Vector2.Dot((fingertip-wrist).normalized, -wrist.normalized) > .95f;
                    var bridge = (RectTransform)stage.parent;
                    Vector2 actorInBridge = bridge.InverseTransformPoint(actor.position);
                    if (actorInBridge.x < bridge.rect.xMin - nearRect.rect.width) offscreenFrames++;
                    if (projection.enabled)
                    {
                        Assert.That(touched, Is.True, "Light must follow physical contact");
                        Assert.That(sphere.color.a, Is.EqualTo(projection.color.a).Within(.01f));
                        atlasCells.Add(projection.uvRect);
                    }
                    behindPlinth |= Mathf.Abs(actor.anchoredPosition.x) < 16f &&
                        actor.anchoredPosition.y > origin.y + 30f && actor.GetSiblingIndex() < console.GetSiblingIndex();
                    inFrontOfPlinth |= Mathf.Abs(actor.anchoredPosition.x) < 16f &&
                        actor.anchoredPosition.y < origin.y - 10f &&
                        actor.GetSiblingIndex() > projection.transform.GetSiblingIndex();
                    farSide |= actor.anchoredPosition.x > 100f && face.sprite.name == "alien_turn_9" && projection.enabled;
                    if (face.sprite.name == "alien_turn_9")
                        pivotedFoot |= Mathf.Abs(nearFoot.anchoredPosition.x - initialFoot.x) > 10f;
                    if (face.sprite.name == "alien_turn_9" && actor.anchoredPosition.x < previousX - 1f)
                    {
                        Assert.That(nearFoot.localScale.x, Is.LessThan(0f), "Front toes follow the leftward walk");
                        Assert.That(actor.Find("foot_far").localScale.x, Is.LessThan(0f), "Rear toes follow the leftward walk");
                        if (leftwardSteps++ == 10)
                            CrewLoungeTests.Capture("alien-left-and-projector", stills);
                    }
                    previousX = actor.anchoredPosition.x;
                    tracingFromHome |= farSide && projection.enabled && hand.GetSiblingIndex() < torso.GetSiblingIndex() &&
                        Vector2.Distance(actor.anchoredPosition, origin) < 1f && palm.y > 54f;
                    if (expression.enabled && expression.sprite.name == "alien_bridge_face_3") blink = 1f;
                    if (!string.IsNullOrEmpty(directory))
                        CrewLoungeTests.Capture(frame.ToString("D3"), directory);
                    if (!string.IsNullOrEmpty(turnCapture) && actor.anchoredPosition.x > 100f
                        && face.sprite.name.StartsWith("alien_turn_") && sampledTurnPoses.Add(face.sprite.name))
                        CrewLoungeTests.Capture("bridge-" + frame.ToString("D3"), turnCapture);
                    if (offscreenFrames > 32 && blink > 0f && !projection.enabled &&
                        Vector2.Distance(actor.anchoredPosition, origin) < 1f)
                        break;
                }
            }
            finally
            {
                Time.captureDeltaTime = oldDelta;
            }
            Assert.That(atlasCells.Count, Is.GreaterThan(96), "Globe and satellites advance across the doubled atlas");
            Assert.That(behindPlinth && inFrontOfPlinth && farSide, Is.True, "Walks around the plinth and looks back");
            Assert.That(offscreenFrames, Is.GreaterThan(32), "Alien steps beyond the left edge and pauses");
            Assert.That(pivotedFoot, Is.True, "Feet follow the change of facing");
            Assert.That(leftwardSteps, Is.GreaterThan(10));
            Assert.That(tracingFromHome, Is.True, "Follows the still-lit satellite after returning");
            Assert.That(blink, Is.GreaterThan(.98f), "Eyelids fully close");
            Assert.That(projection.enabled, Is.False, "Powers down");
            Assert.That(Vector2.Distance(actor.anchoredPosition, origin), Is.LessThan(1f));
        }

        private static IEnumerator CheckCrewAtWork()
        {
            var captain = (RectTransform)Find("Bridge Figure raccoon").transform;
            var robot = (RectTransform)Find("Bridge Figure robot").transform;
            var dragon = (RectTransform)Find("Bridge Figure dragon").transform;
            var lever = Find("Lever Hinge").transform;
            var bottle = Find("Rum Bottle").GetComponent<Image>();
            var golem = (RectTransform)bottle.transform.parent;
            var golemBody = golem.Find("body_skin").GetComponent<Image>();
            var captainBody = captain.Find("body_skin").GetComponent<Image>();
            var robotBody = robot.Find("body_skin").GetComponent<Image>();
            var captainSprite = Resources.Load<Sprite>("Visuals/Species/raccoon/body");
            var robotSprite = Resources.Load<Sprite>("Visuals/Species/robot/body");
            var golemSprite = Resources.Load<Sprite>("Visuals/Species/golem/body");
            var captainSize = captainBody.rectTransform.rect.size;
            var lid = captainBody.transform.Find("Captain Eyelids").GetComponent<CanvasRenderer>();
            var lips = dragon.Find("body_skin/Whistling Lips").GetComponent<Image>();
            int dragonAwayFrames = 0;
            var dragonHand = (RectTransform)dragon.Find("idle_far");
            var dragonSprite = Resources.Load<Sprite>("Visuals/Species/dragon/body");
            var dragonBody = dragon.Find("body_skin").GetComponent<Image>();


            var flame = Find("Return Flame").GetComponent<Image>();
            var shock = Find("Electrical Discharge").GetComponent<Image>();
            var eyes = Find("Angry Optics").GetComponent<Image>();
            var golemMouth = golemBody.transform.Find("Drinking Mouth").GetComponent<Image>();
            var dragonParts = new[] {"body_skin","foot_near","foot_far","idle_near","idle_far",
                "Back parts/tail","Back parts/wing_near","Back parts/wing_far"};
            var nearFoot = (RectTransform)dragon.Find("foot_near");
            var farFoot = (RectTransform)dragon.Find("foot_far");
            var dragonPose = RoundFighterRig.ReadIdleParts("dragon");
            float FootRestY(string part) => (410f - System.Array.Find(dragonPose, p => p.id == part).y) * .48f;
            float nearFootRestY = FootRestY("foot_near"), farFootRestY = FootRestY("foot_far");
            var shadow = (RectTransform)robot.parent.Find("Feet Shadow");
            var stage = (RectTransform)dragon.parent;
            float previousDragonX = dragon.anchoredPosition.x;
            var flameCells = new HashSet<Rect>();
            // Pixel-space envelope of the fire paint across its 24 cells (origin at bottom left).
            var flameEdge = new Vector2[] {new(80,121), new(83,94), new(128,20), new(206,155),
                new(184,184), new(150,217), new(117,220), new(100,206)};
            int sustainedFlameFrames = 0;
            float turnLandingX = float.NaN;
            var canvas = flame.GetComponentInParent<Canvas>().rootCanvas;
            var uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var whistleFrames = new HashSet<Rect>();
            var breathing = new[] {captainBody.transform, robotBody.transform, golemBody.transform,
                dragonBody.transform, Find("Alien Walking Rig").transform.Find("body_skin")};
            var minChest = new float[breathing.Length];
            var maxChest = new float[breathing.Length];
            System.Array.Fill(minChest, float.PositiveInfinity);
            System.Array.Fill(maxChest, float.NegativeInfinity);
            bool frontAtConsole = false, leftPawLift = false, rightPawLift = false;
            bool closedNaturalEye = false, intake = false, brightEyes = false, jolted = false;
            Vector2 lastNear = stage.InverseTransformPoint(nearFoot.position);
            Vector2 lastFar = stage.InverseTransformPoint(farFoot.position);
            int walkingSamples = 0, plantedSamples = 0;
            bool leftOnDeck = false, rightOnDeck = false, plantedAtKeyboard = false, whistle = false;
            float previousGolemX = golem.anchoredPosition.x;
            var vapour = Find("Vapour").GetComponent<Image>();
            var key = Find("Command Key Light").GetComponent<Image>();
            var radar = Find("Console Screen 3").GetComponent<MaskableGraphic>();
            var panel = Find("Panel Diagnostic").GetComponent<Image>();
            var screwdriver = Find("Panel Screwdriver").GetComponent<Image>();
            var screwdriverHand = (RectTransform)robot.Find("idle_far");
            var chair = (RectTransform)Find("Command Rail").transform;
            bool fingerGrip = false, recoilFingersUp = false, chairClearance = false;
            int lastDischarge = -100;
            var scanner = Find("Palm Scan").GetComponent<Image>();
            var route = Find("Mission Route Display").GetComponent<Image>();
            var portrait = Find("dragon_monitor").GetComponent<Image>();
            Sprite previousSlide = route.sprite;
            var notes = Find("Humming Notes").GetComponent<Image>();
            var seen = new HashSet<string>();
            var directory = System.Environment.GetEnvironmentVariable("GAME_BRIDGE_CREW_CAPTURE_DIR");
            var stills = System.Environment.GetEnvironmentVariable("GAME_BRIDGE_REVIEW_STILLS");
            bool robotStanceCaptured = false;
            var oldDelta = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = 1f / 16f;
                for (var frame = 0; frame < 16 * 165; frame++)
                {
                    yield return null;
                    for (int i=0; i<breathing.Length; i++)
                    {
                        float height = ((RectTransform)breathing[i]).anchoredPosition.y;
                        minChest[i] = Mathf.Min(minChest[i],height);
                        maxChest[i] = Mathf.Max(maxChest[i],height);
                    }
                    Assert.That(captainBody.sprite, Is.SameAs(captainSprite));
                    Assert.That(robotBody.sprite, Is.SameAs(robotSprite));
                    Assert.That(captainBody.rectTransform.rect.size, Is.EqualTo(captainSize));
                    if (lid.GetMesh() && lid.GetMesh().vertexCount > 0)
                    {
                        seen.Add("captain blinks");
                        // Independent lower-margin samples from the sclera in the source painting.
                        var vertices = lid.GetMesh().vertices;
                        var rect = captainBody.rectTransform.rect;
                        bool covered = true;
                        foreach (var sample in new[] {new Vector2(251,223),new Vector2(267,236),
                            new Vector2(283,239),new Vector2(299,236),new Vector2(313,222)})
                        {
                            Vector2 point = new(rect.xMin+rect.width*sample.x/485f,rect.yMax-rect.height*sample.y/433f);
                            var triangles = lid.GetMesh().triangles;
                            bool inside = false;
                            for (int i=0; i<triangles.Length && !inside; i+=3)
                            {
                                Vector2 a=vertices[triangles[i]], b=vertices[triangles[i+1]], c=vertices[triangles[i+2]];
                                float ab=Cross(b-a,point-a), bc=Cross(c-b,point-b), ca=Cross(a-c,point-c);
                                const float epsilon = .0001f;
                                inside = Mathf.Abs(Cross(b-a,c-a))>epsilon &&
                                    ((ab>=-epsilon && bc>=-epsilon && ca>=-epsilon) || (ab<=epsilon && bc<=epsilon && ca<=epsilon));
                            }
                            covered &= inside;
                        }
                        closedNaturalEye |= covered;
                    }
                    if (Mathf.Abs(Mathf.DeltaAngle(0, captainBody.rectTransform.localEulerAngles.z)) > 4f) seen.Add("captain surveys");
                    if (key.enabled && key.color.a > .7f) seen.Add("captain types");
                    if (radar.enabled && radar.color.a > .95f) seen.Add("captain changes readout");
                    if (lever.localEulerAngles.z > 25f) seen.Add("golem pulls lever");
                    var grip = (RectTransform)golem.Find("idle_near");
                    if (bottle.enabled)
                    {
                        Assert.That(golemBody.sprite, Is.SameAs(golemSprite), "Original closed-mouth body while drinking");
                        Assert.That(bottle.transform.GetSiblingIndex(), Is.LessThan(grip.GetSiblingIndex()));
                        Vector2 neck = Vector2.Scale(bottle.rectTransform.rect.size, new Vector2(0, .29f));
                        Vector2 contact = grip.InverseTransformPoint(bottle.transform.TransformPoint(neck));
                        Assert.That(grip.rect.Contains(contact) && contact.y < 0f, Is.True);
                        if (Mathf.DeltaAngle(0, bottle.transform.localEulerAngles.z) > 50f)
                        {
                            var wristToTip = grip.TransformVector(Vector2.Scale(grip.rect.size, new Vector2(-.37f,-.54f)));
                            Assert.That(Vector3.Dot(wristToTip.normalized, Vector3.right), Is.GreaterThan(.94f));
                            intake |= golemMouth.enabled && golemMouth.sprite.name == "golem_sip_15";
                            seen.Add("golem drinks");
                        }
                    }
                    if (golem.anchoredPosition.x < 983f && golemBody.sprite.name == "golem_turn_31")
                    {
                        Assert.That(grip.anchoredPosition.x-golemBody.rectTransform.anchoredPosition.x,
                            Is.GreaterThan(.34f*golemBody.rectTransform.rect.width));
                        Assert.That(grip.localScale.x, Is.LessThan(0f));
                        Assert.That(golem.Find("foot_near").localScale.x, Is.LessThan(0f));
                        Assert.That(golem.Find("foot_far").localScale.x, Is.LessThan(0f));
                        if (seen.Add("hand beside back")) CrewLoungeTests.Capture("golem-toward-porthole", stills);
                    }
                    if (golem.anchoredPosition.x < 996f && golem.anchoredPosition.x-previousGolemX > .2f)
                    {
                        Assert.That(golemBody.sprite, Is.SameAs(golemSprite));
                        seen.Add("turn before return");
                    }
                    previousGolemX = golem.anchoredPosition.x;
                    if (vapour.enabled && vapour.rectTransform.anchoredPosition.x < 1048f) seen.Add("golem vents");
                    if (panel.enabled && panel.color.a > .9f) seen.Add("robot probes");
                    if (screwdriver.enabled && screwdriver.color.a > .92f)
                    {
                        var tool = screwdriver.rectTransform;
                        var handle = tool.TransformPoint(new Vector3(.24f * tool.rect.width, 0f));
                        var tip = tool.TransformPoint(new Vector3(-.47f * tool.rect.width, 0f));
                        var contact = screwdriverHand.InverseTransformPoint(handle);
                        Assert.That(contact.y / screwdriverHand.rect.height, Is.InRange(-.39f, -.22f), "The handle must touch the finger pads.");
                        Assert.That(contact.x / screwdriverHand.rect.width, Is.InRange(.12f, .30f), "The handle must stay at the finger side of the grip.");
                        Assert.That(Vector3.Dot((tip - handle).normalized, Vector3.left), Is.GreaterThan(.92f));
                        fingerGrip = true;
                    }
                    if (shock.enabled) lastDischarge = frame;
                    if (frame - lastDischarge is > 0 and <= 10 && screwdriver.enabled && screwdriver.color.a is > .10f and < .75f)
                    {
                        // Source artwork landmarks at the wrist light and the middle fingertip.
                        var direction = screwdriverHand.TransformVector(Vector2.Scale(screwdriverHand.rect.size, new Vector2(.44f, -.72f)));
                        Assert.That(Vector3.Dot(direction.normalized, Vector3.up), Is.GreaterThan(.45f), "Fingers point up as the hand withdraws after the discharge.");
                        recoilFingersUp = true;
                    }
                    if (robot.anchoredPosition.x > 510f)
                    {
                        var station = (RectTransform)robot.parent;
                        float chairLeft = station.InverseTransformPoint(chair.TransformPoint(chair.rect.xMin, 0f, 0f)).x;
                        foreach (string foot in new[] { "foot_near", "foot_far" })
                        {
                            var tread = RectTransformUtility.CalculateRelativeRectTransformBounds(station, robot.Find(foot));
                            Assert.That(tread.max.x, Is.LessThan(chairLeft - 3f), "Keep each toe clear of the chair during both passes.");
                        }
                        chairClearance = true;
                    }
                    if (shock.enabled && shock.material.GetVector("_Exposure").y > 0f && robot.anchoredPosition.y-shadow.anchoredPosition.y > 9f)
                        jolted = true;
                    if (eyes.enabled && eyes.color.a>.9f && robot.anchoredPosition.x>470 && jolted)
                    {
                        Assert.That(eyes.material.shader.isSupported, Is.True);
                        Assert.That(Mathf.Abs(robot.anchoredPosition.y-shadow.anchoredPosition.y), Is.LessThan(.1f));
                        brightEyes = true;
                    }
                    if (scanner.enabled && scanner.color.a > .9f) seen.Add("robot scans");
                    if (robot.anchoredPosition.x > 500f && robotBody.rectTransform.localEulerAngles.z > 4f) seen.Add("robot watches window");
                    if (!robotStanceCaptured && robot.anchoredPosition.x > 570f)
                    {
                        robotStanceCaptured = true;
                        CrewLoungeTests.Capture("robot-by-chair", stills);
                    }
                    if (dragon.anchoredPosition.x < 1420f) seen.Add("dragon steps back");
                    if (route.enabled && !portrait.enabled) seen.Add("dragon selects route");
                    if (route.sprite != previousSlide)
                    {
                        Assert.That(dragonBody.sprite, Is.SameAs(dragonSprite), "Original dragon while pressing the keyboard");
                        Vector2 direction = dragonHand.TransformVector(Vector2.Scale(dragonHand.rect.size, new Vector2(.37f,-.57f)));
                        Assert.That(Vector2.Dot(direction.normalized, Vector2.right), Is.GreaterThan(.90f));
                        Assert.That(dragonHand.GetSiblingIndex(), Is.LessThan(dragonBody.transform.GetSiblingIndex()));
                        Assert.That(nearFoot.anchoredPosition.y, Is.EqualTo(nearFootRestY).Within(.15f));
                        Assert.That(farFoot.anchoredPosition.y, Is.EqualTo(farFootRestY).Within(.15f));
                        Assert.That(Quaternion.Angle(nearFoot.localRotation,Quaternion.identity), Is.LessThan(.1f));
                        plantedAtKeyboard = true;
                        previousSlide = route.sprite;
                    }
                    if (notes.enabled && notes.rectTransform.anchoredPosition.y > -566f && lips.enabled && lips.sprite.texture.name == "dragon_jaw_poses")
                        seen.Add("dragon hums");
                    if (dragon.anchoredPosition.x > ((RectTransform)dragon.parent).rect.width+80f) dragonAwayFrames++;
                    if (notes.enabled && lips.enabled)
                    {
                        whistleFrames.Add(lips.sprite.rect);
                        whistle |= lips.sprite.name == "dragon_jaw_12";
                    }
                    float x = dragon.anchoredPosition.x;
                    if (x <= 1451.1f && dragonBody.sprite.name.StartsWith("dragon_front_"))
                    {
                        float side = Mathf.Sign(dragon.localScale.x);
                        float nearLift = nearFoot.anchoredPosition.y-nearFootRestY;
                        float farLift = farFoot.anchoredPosition.y-farFootRestY;
                        leftPawLift |= (side > 0f ? nearLift : farLift) > 5f;
                        rightPawLift |= (side > 0f ? farLift : nearLift) > 5f;
                        if (int.Parse(dragonBody.sprite.name.Substring("dragon_front_".Length)) > 23)
                        {
                            var left = (RectTransform)dragon.Find("Back parts/wing_near");
                            var right = (RectTransform)dragon.Find("Back parts/wing_far");
                            float span = Mathf.Abs(stage.InverseTransformVector(right.position-left.position).x);
                            Assert.That(span,Is.GreaterThan(dragonBody.rectTransform.rect.width*.94f));
                            frontAtConsole = true;
                            turnLandingX = x;
                        }
                    }
                    Vector2 nearOnDeck = stage.InverseTransformPoint(nearFoot.position);
                    Vector2 farOnDeck = stage.InverseTransformPoint(farFoot.position);
                    if (x>1610 && x<stage.rect.width-40 && Mathf.Abs(x-previousDragonX)>.05f)
                    {
                        walkingSamples++;
                        if (Vector2.Distance(lastNear,nearOnDeck)<.08f || Vector2.Distance(lastFar,farOnDeck)<.08f)
                            plantedSamples++;
                        float heading = Mathf.Sign(x-previousDragonX);
                        foreach (var partName in dragonParts)
                        {
                            var part = dragon.Find(partName);
                            Assert.That(Mathf.Sign(stage.InverseTransformVector(part.TransformVector(Vector3.right)).x),
                                Is.EqualTo(heading),partName);
                        }
                        var tail = (RectTransform)dragon.Find("Back parts/tail");
                        var tailRoot = tail.TransformPoint(new Vector3(tail.rect.xMax,0));
                        var tailTip = tail.TransformPoint(new Vector3(tail.rect.xMin,0));
                        Assert.That((tailRoot-dragonBody.transform.position).sqrMagnitude,
                            Is.LessThan((tailTip-dragonBody.transform.position).sqrMagnitude));
                        float sole = Mathf.Min(stage.InverseTransformPoint(nearFoot.TransformPoint(0,nearFoot.rect.yMin,0)).y,
                            stage.InverseTransformPoint(farFoot.TransformPoint(0,farFoot.rect.yMin,0)).y);
                        Assert.That(sole, Is.InRange(-756f,-749f),"Deck below the console plinth");
                        if (heading<0) leftOnDeck = true; else rightOnDeck = true;
                    }
                    previousDragonX = x;
                    lastNear = nearOnDeck;
                    lastFar = farOnDeck;
                    if (flame.enabled)
                    {
                        Assert.That(leftOnDeck && rightOnDeck, Is.True, "A puff follows a complete excursion");
                        Assert.That(x, Is.EqualTo(turnLandingX).Within(.1f), "Feet stay on the landing throughout the breath");
                        Vector2 mouth = dragonBody.rectTransform.InverseTransformPoint(flame.transform.position);
                        var r = dragonBody.rectTransform.rect;
                        Assert.That(Vector2.Distance(mouth,new Vector2(r.xMin+r.width*611/745,r.yMax-r.height*545/756)),Is.LessThan(.1f));
                        var plume = flame.rectTransform;
                        Vector2 direction = stage.InverseTransformVector(plume.TransformVector(Vector3.up)).normalized;
                        Assert.That(direction.x, Is.Positive);
                        Assert.That(direction.y, Is.Positive);
                        foreach (Vector2 pixel in flameEdge)
                        {
                            Vector2 point = plume.rect.min + Vector2.Scale(plume.rect.size, pixel/256f);
                            Vector2 screen = RectTransformUtility.WorldToScreenPoint(uiCamera,plume.TransformPoint(point));
                            Assert.That(canvas.pixelRect.Contains(screen),Is.True,$"Flame at {screen}, viewport {canvas.pixelRect}");
                        }
                        // Every painted cell extends at least 179 px beyond the pivot and spans 84 px across.
                        float length = stage.InverseTransformVector(plume.TransformVector(Vector3.up*plume.rect.height)).magnitude*179f/256f;
                        float width = stage.InverseTransformVector(plume.TransformVector(Vector3.right*plume.rect.width)).magnitude*84f/256f;
                        if (flame.color.a>.95f && length>1.5f*r.width && width>.5f*r.width) sustainedFlameFrames++;
                        Assert.That(lips.enabled, Is.True, "Flame must emerge from an open jaw");
                        if (flame.color.a>.95f) Assert.That(lips.sprite.name, Is.EqualTo("dragon_jaw_15").Or.EqualTo("dragon_jaw_14"));
                        flameCells.Add(flame.sprite.rect);
                    }
                    if (dragonAwayFrames > 32 && Mathf.Abs(dragon.anchoredPosition.x-1451f)<2f) seen.Add("dragon returns");
                    if (!string.IsNullOrEmpty(directory))
                        CrewLoungeTests.Capture(frame.ToString("D3"), directory);
                }
            }
            finally
            {
                Time.captureDeltaTime = oldDelta;
            }
            Debug.Log($"Bridge sampled: lid={closedNaturalEye} hop={jolted} eyes={brightEyes} sip={intake} feet={plantedAtKeyboard} whistle={whistle} deck={leftOnDeck}/{rightOnDeck} flameCells={flameCells.Count} contacts={plantedSamples}/{walkingSamples} fullFlameFrames={sustainedFlameFrames} viewport={canvas.pixelRect.size} flameStop={turnLandingX}");
            Assert.That(frontAtConsole && leftPawLift && rightPawLift, Is.True, $"Front {frontAtConsole}, alternating steps {leftPawLift}/{rightPawLift}");
            Assert.That(whistleFrames.Count, Is.GreaterThan(4));
            for (int i=0; i<breathing.Length; i++)
                Assert.That(maxChest[i]-minChest[i], Is.GreaterThan(.8f), breathing[i].parent.name);
            Assert.That(closedNaturalEye, Is.True, "Natural eyelid covers the full lower eye margin");
            Assert.That(jolted && brightEyes && intake, Is.True, $"Hop {jolted}, red optics after landing {brightEyes}, sip {intake}");
            Assert.That(fingerGrip && recoilFingersUp && chairClearance, Is.True, "The grip, fingers-up recoil and both steps beside the chair must occur.");
            Assert.That(plantedAtKeyboard && whistle, Is.True, $"Planted paws {plantedAtKeyboard}, visible mouth {whistle}");
            Assert.That(leftOnDeck && rightOnDeck, Is.True);
            // A sample crossing a change of support can contain movement of both feet.
            Assert.That(plantedSamples, Is.GreaterThan(walkingSamples*.55f), $"Stationary supporting foot in {plantedSamples}/{walkingSamples} walking samples");
            Assert.That(sustainedFlameFrames, Is.GreaterThanOrEqualTo(10),"Full plume persists for at least 0.625 seconds");
            Assert.That(flameCells.Count, Is.GreaterThan(12));
            Assert.That(seen.Count, Is.EqualTo(16), string.Join(", ", seen));
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x*b.y-a.y*b.x;

        private static IEnumerator AssertInvisibleHover(GameObject target, PointerEventData pointer)
        {
            pointer.position = RectTransformUtility.WorldToScreenPoint(null, target.transform.position);
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits.Count, Is.Positive, target.name);
            Assert.That(hits[0].gameObject, Is.SameAs(target), target.name);
            ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerEnterHandler);
            yield return new WaitForSecondsRealtime(.2f);
            var image = target.GetComponent<Image>();
            Assert.That(image.color.a * image.canvasRenderer.GetColor().a, Is.Zero, target.name);
        }

        private static IEnumerator OpenMenu()
        {
            yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
            MenuSceneController.EnsureCreated();
            yield return null;
            foreach (var name in new[] { "Daily Login Close", "Rewards Back", "Arsenal Back" })
            {
                if (GameObject.Find(name) != null)
                    Click(name);
                yield return null;
            }
        }

        private static void AssertDockLabels()
        {
            Canvas.ForceUpdateCanvases();
            var lastX = float.NegativeInfinity;
            foreach (var (button, key) in new[]
            {
                ("Architect Button", "loadout.constructor"), ("Inventory Button", "portalMenu.inventory"),
                ("Play Button", "mode.map"), ("Crew Button", "crew.title"),
                ("Rewards Button", "ui.rewards"), ("Shop Button", "shop.title")
            })
            {
                var target = Find(button).GetComponent<Button>();
                var label = target.GetComponentInChildren<TMPro.TMP_Text>();
                Assert.That(label, Is.Not.Null, button);
                label.ForceMeshUpdate();
                Assert.That(label.text, Is.EqualTo(AppServices.Localization.Translate(key)), button);
                Assert.That(label.isTextTruncated || label.isTextOverflowing, Is.False, button);
                Assert.That(label.raycastTarget, Is.False, button);
                Assert.That(label.transform.position.x, Is.GreaterThan(lastX), button);
                lastX = label.transform.position.x;
            }
        }

        private static void AssertStation(string id, bool occupied)
        {
            Assert.That(GameObject.Find("Bridge Station " + id + " Occupied") != null, Is.EqualTo(occupied), id);
            Assert.That(GameObject.Find("Bridge Station " + id + " Vacant") != null, Is.EqualTo(!occupied), id);
        }

        private static void Capture(string name, string canvasName = "Menu Canvas")
        {
            if (Application.isEditor)
                CrewLoungeTests.Capture(name, System.Environment.GetEnvironmentVariable("GAME_BRIDGE_CAPTURE_DIR")
                    ?? Path.Combine(Application.dataPath, "..", "output", "main-menu-bridge"), canvasName);
        }

        private static GameObject Find(string name)
        {
            var target = GameObject.Find(name);
            Assert.That(target, Is.Not.Null, name);
            return target;
        }

        private static void Click(string name)
        {
            var button = Find(name).GetComponent<Button>();
            Assert.That(button != null && button.interactable, Is.True, name);
            button.onClick.Invoke();
        }
    }
}
