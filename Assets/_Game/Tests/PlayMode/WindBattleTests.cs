using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.App;
using Game.Core;
using Game.Data.Save;
using Game.Economy;
using Game.Gameplay.Battle.Assembly;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Runtime;
using Game.Progression.Missions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using static Game.Tests.PlayMode.CampaignCombatTextTests;

namespace Game.Tests.PlayMode
{
    public sealed class WindBattleTests
    {
        [UnityTest]
        public IEnumerator A3_ArrowTipAndSegmentsFollowStrengthInBothDirections()
        {
            var root = new GameObject("Meter Test", typeof(Canvas));
            try
            {
                var meter = new GameObject("Meter", typeof(RectTransform)).AddComponent<Game.UI.Battle.WindIndicator>();
                meter.transform.SetParent(root.transform, false);
                meter.rectTransform.sizeDelta = new Vector2(158, 70);
                var colors = new Color32[] { new(81, 219, 73, 255), new(255, 204, 32, 255), new(249, 72, 52, 255) };
                for (int level = -3; level <= 3; level++)
                {
                    meter.SetLevel(level);
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    var mesh = meter.canvasRenderer.GetMesh();
                    Assert.IsNotNull(mesh);
                    var vertices = mesh.vertices;
                    var fills = mesh.colors32;
                    int strength = Mathf.Abs(level);
                    float previous = float.NegativeInfinity;
                    for (int i = 0; i < colors.Length; i++)
                    {
                        var active = Enumerable.Range(0, fills.Length).Where(j => fills[j].Equals(colors[i])).ToArray();
                        Assert.AreEqual(i < strength, active.Length > 0);
                        if (i >= strength) continue;
                        float front = active.Max(j => vertices[j].x * Mathf.Sign(level));
                        Assert.Greater(front, previous);
                        previous = front;
                    }
                }
            }
            finally { UnityEngine.Object.Destroy(root); }
        }

        [UnityTest] public IEnumerator StormFrontier() => Battle(false);
        [UnityTest] public IEnumerator Raid() => Battle(true);

        private static IEnumerator Battle(bool raid)
        {
            AppServices.Initialize();
            var originalSave = AppServices.SaveService;
            var originalSession = AppServices.Session;
            var originalCampaign = AppServices.Campaign;
            var originalEconomy = AppServices.Economy;
            var save = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".json"));
            var data = save.LoadOrCreate().Data;
            data.settings.adminModeEnabled = false;
            data.settings.hasSelectedLanguage = true;
            data.campaign.completedMissionIds.AddRange(AppServices.Missions.Take(14).Select(m => m.MissionId));
            data.campaign.highestUnlockedMissionIndex = 14;
            save.Save(data);
            var economy = new EconomyService(data);
            var campaign = new CampaignProgressionService(data, AppServices.Missions, economy);
            var oldDelta = Time.captureDeltaTime;
            Touchscreen finger = null;
#if UNITY_EDITOR
            var input = InputSystem.settings;
            var oldFocus = input.editorInputBehaviorInPlayMode;
            var oldBackground = input.backgroundBehavior;
#endif
            void Set(string name, object value) => typeof(AppServices).GetProperty(name).SetValue(null, value);
            var folder = Path.Combine(Application.dataPath, "..", "Temp", "WindFrames", raid ? "Raid" : "Story");
            bool capture = Directory.Exists(folder);
            try
            {
                Set(nameof(AppServices.SaveService), save);
                Set(nameof(AppServices.Economy), economy);
                Set(nameof(AppServices.Campaign), campaign);
                Set(nameof(AppServices.Session), new GameSessionService(data, campaign, AppServices.Content));
                for (int attempt = 0; ; attempt++)
                {
                    yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                    MenuSceneController.EnsureCreated();
                    yield return null;
                    foreach (var close in new[] {"Daily Login Close", "Rewards Back", "Arsenal Back"})
                        if (GameObject.Find(close)) { Click(close); yield return null; }
                    var route = raid
                        ? new[] {"Play Button", "Campaign Mode Tab Raid", "Raid Hard", "Start Raid"}
                        : new[] {"Play Button", "Atlas Sector 2", "Campaign Planet 1", "Open Selected Mission"};
                    foreach (string button in route)
                    {
                        Click(button);
                        yield return null;
                    }
                    float deadline = Time.realtimeSinceStartup + 50;
                    while (SceneManager.GetActiveScene().name != GameSceneNames.Battle && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    Assert.AreEqual(GameSceneNames.Battle, SceneManager.GetActiveScene().name);
                    if (raid)
                    {
                        yield return null;
                        Click("Raid Begin Turn");
                    }
                    for (int i = 0; i < 10; i++) yield return null;
                    if (GameSessionContext.WindEnabled) break;
                    Assert.IsTrue(raid);
                    Assert.IsNull(GameObject.Find("Wind Indicator"));
                    if (!capture) yield break;
                    Assert.Less(attempt, 8, "No wind draw during capture.");
                }

                var view = UnityEngine.Object.FindAnyObjectByType<BattleSceneController>();
                var sim = (BattleSimulation)typeof(BattleSceneController).GetField("_simulation",
                    BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
                Assert.IsNotNull(sim.State.Wind);
                Assert.IsNotNull(GameObject.Find("Wind Indicator"));
                var meter = GameObject.Find("Wind Meter").GetComponent<Graphic>();
                Assert.IsTrue(meter.isActiveAndEnabled);
                Assert.Greater(meter.canvasRenderer.GetMesh().vertexCount, 0);
                Assert.Greater(meter.rectTransform.rect.width, 100);
                Assert.AreEqual(1, Mathf.Abs(sim.State.Wind.Level));
                int initial = sim.State.Wind.Level;
                if (!capture) yield break;
                Time.captureDeltaTime = 1f / 24f;
                int frame = 0;
                IEnumerator Record()
                {
                    yield return new WaitForEndOfFrame();
                    var shot = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(folder, $"{frame++:D4}.jpg"), shot.EncodeToJPG(90));
                    UnityEngine.Object.Destroy(shot);
                }
                for (int i = 0; i < 120 && !GameObject.Find("Arsenal").GetComponent<Button>().IsInteractable(); i++)
                    yield return null;
                yield return Record();
                Click("Arsenal");
                yield return null;
                var impulse = sim.ActiveInventory.Weapons.ToList().FindIndex(w => w.WeaponId == "weapon.impulse");
                Assert.GreaterOrEqual(impulse, 0);
                Click("Weapon " + (impulse + 1));
                yield return null;
#if UNITY_EDITOR
                input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#endif
                finger = InputSystem.AddDevice<Touchscreen>();
                yield return null;
                var player = sim.State.GetLivingUnits(BattleTeamId.Player).First();
                var opponent = sim.State.GetLivingUnits(BattleTeamId.Opponent).First();
                float side = Mathf.Sign(opponent.Position.x - player.Position.x);
                var anchor = new Vector2(Screen.width * .55f, Screen.height * .65f);
                for (int i = 0; i <= 14; i++)
                {
                    var drag = new Vector2(side * .22f, raid ? .21f : .08f) * Screen.height * Mathf.Min(1f, i / 9f);
                    InputSystem.QueueStateEvent(finger, new TouchState {touchId = 1, position = anchor - drag,
                        phase = i == 0 ? UnityEngine.InputSystem.TouchPhase.Began :
                            i == 14 ? UnityEngine.InputSystem.TouchPhase.Ended : UnityEngine.InputSystem.TouchPhase.Moved});
                    yield return null;
                    typeof(BattleSceneController).GetMethod("UpdateAim", BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(view, null);
                    yield return Record();
                }
                bool shotByPlayer = false, shotByBot = false;
                yield return null;
                sim.ProjectileSpawned += p =>
                {
                    if (p.OwnerUnitId == player.UnitId) shotByPlayer = true;
                    if (p.OwnerUnitId == opponent.UnitId) shotByBot = true;
                };
                for (int i = 0; i < 120; i++)
                {
                    var button = GameObject.Find("Fire Weapon")?.GetComponent<Button>();
                    if (button != null && button.IsInteractable()) break;
                    yield return null;
                }
                Click("Fire Weapon");
                int after = 0;
                for (int i = 0; i < 540; i++)
                {
                    yield return null;
                    if (sim.State.Turn.TurnNumber <= 2) Assert.AreEqual(initial, sim.State.Wind.Level);
                    if (i % 2 == 0) yield return Record();
                    if (sim.State.Turn.TurnNumber >= 3 && ++after >= 18) break;
                }
                Assert.IsTrue(shotByPlayer, "player shot");
                Assert.IsTrue(shotByBot, "bot shot");
                Assert.GreaterOrEqual(sim.State.Turn.TurnNumber, 3);
            }
            finally
            {
                if (finger != null) InputSystem.RemoveDevice(finger);
#if UNITY_EDITOR
                input.editorInputBehaviorInPlayMode = oldFocus;
                input.backgroundBehavior = oldBackground;
#endif
                Time.captureDeltaTime = oldDelta;
                Set(nameof(AppServices.SaveService), originalSave);
                Set(nameof(AppServices.Economy), originalEconomy);
                Set(nameof(AppServices.Campaign), originalCampaign);
                Set(nameof(AppServices.Session), originalSession);
                save.Delete();
            }
        }
    }
}
