using System.Collections;
using System.IO;
using Game.App;
using Game.Core;
using Game.Core.Battle;
using Game.Data.Save;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    /// <summary>
    /// Phase 13.2 smoke tests: confirm the app composition root wires services and that
    /// the boot pipeline reaches the menu without touching real infrastructure.
    /// These are intentionally shallow — they catch broken bootstrap wiring, not gameplay.
    /// </summary>
    public sealed class AppFlowSmokeTests
    {
        [Test]
        public void Initialize_RebuildsDestroyedRuntimeContent()
        {
            AppServices.Initialize();
            var previousCampaign = AppServices.Campaign;
            Object.DestroyImmediate(AppServices.Missions[0]);

            AppServices.Initialize();

            Assert.That(AppServices.Campaign, Is.Not.SameAs(previousCampaign));
            foreach (var mission in AppServices.Missions)
            {
                Assert.That(mission != null, Is.True, "Runtime missions must survive as live Unity objects.");
            }
            foreach (var weapon in AppServices.Content.Weapons)
            {
                Assert.That(weapon != null, Is.True);
            }
            foreach (var arena in AppServices.Content.Arenas)
            {
                Assert.That(arena != null, Is.True);
            }
            AppServices.Session.SelectMission(0);
            Assert.That(AppServices.Session.SelectedMission != null, Is.True);
            Assert.That(GameSessionContext.SelectedMissionId, Is.EqualTo("mission.training.01"));

            var save = AppServices.SaveService.Current;
            var adminBefore = save.settings.adminModeEnabled;
            var progressBefore = save.campaign.highestUnlockedMissionIndex;
            try
            {
                save.settings.adminModeEnabled = true;
                var last = AppServices.Missions.Length - 1;
                Assert.That(AppServices.Campaign.IsUnlocked(last), Is.True);
                AppServices.Session.SelectMission(last);
                Assert.That(AppServices.Session.SelectedMission != null, Is.True);
                Assert.That(GameSessionContext.SelectedMissionId, Is.EqualTo(AppServices.Missions[last].MissionId));
                Assert.That(save.campaign.highestUnlockedMissionIndex, Is.EqualTo(progressBefore));
            }
            finally
            {
                save.settings.adminModeEnabled = adminBefore;
                AppServices.Session.SelectNextMission();
            }

            var rebuiltCampaign = AppServices.Campaign;
            AppServices.Initialize();
            Assert.That(AppServices.Campaign, Is.SameAs(rebuiltCampaign));
        }

        [Test]
        public void Initialize_WiresCoreServicesAndBridges()
        {
            AppServices.Initialize();

            Assert.That(AppServices.IsInitialized, Is.True);
            Assert.That(AppServices.SceneLoader, Is.Not.Null);
            Assert.That(AppServices.SaveService?.Current, Is.Not.Null);
            Assert.That(AppServices.Campaign, Is.Not.Null);
            Assert.That(AppServices.Session, Is.Not.Null);
            Assert.That(AppServices.Missions, Is.Not.Empty);
            Assert.That(AppServices.Inventory?.UnlockedWeaponIds, Is.Not.Empty);
            Assert.That(AppServices.Audio, Is.Not.Null);

            Assert.That(BattleTutorialBridge.Feed, Is.Not.Null, "Tutorial feed must be registered.");
            Assert.That(BattleFeedbackBridge.Sink, Is.Not.Null, "Feedback sink must be registered.");
            Assert.That(BattleHudFactoryBridge.Factory, Is.Not.Null, "HUD factory must be registered.");
        }

        [Test]
        public void Session_HasSelectedMissionAfterInitialize()
        {
            AppServices.Initialize();

            var mission = AppServices.Session.SelectedMission;

            Assert.That(mission, Is.Not.Null);
            Assert.That(mission.MissionId, Is.Not.Empty);
            Assert.That(GameSessionContext.SelectedMissionId, Is.EqualTo(mission.MissionId));
        }

        [UnityTest]
        public IEnumerator FirstBoot_OpensLanguagePickerThenMainMenu()
        {
            AppServices.Initialize();
            var previousSave = AppServices.SaveService;
            var saveSlot = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var path = Path.Combine(Application.temporaryCachePath, "first-boot-" + System.Guid.NewGuid() + ".json");
            var fixture = new JsonFileSaveService(path);
            fixture.LoadOrCreate();
            saveSlot.SetValue(null, fixture);

            try
            {
                var load = SceneManager.LoadSceneAsync(GameSceneNames.Boot, LoadSceneMode.Single);
                Assert.That(load, Is.Not.Null, "BootScene must be in Build Settings.");
                var deadline = Time.realtimeSinceStartup + 15f;
                while (!load.isDone || SceneManager.GetActiveScene().name != GameSceneNames.Menu)
                {
                    Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline));
                    Assert.That(GameObject.Find("Startup Splash Canvas"), Is.Null);
                    yield return null;
                }

                Assert.That(Object.FindAnyObjectByType<GameBootstrapper>(), Is.Not.Null);
                Assert.That(GameObject.Find("Startup Splash Canvas"), Is.Null);
                Assert.That(GameObject.Find("Initial Language Picker Canvas"), Is.Not.Null);
                Assert.That(GameObject.Find("Menu Canvas"), Is.Null);
                var panel = GameObject.Find("Language Picker Panel").GetComponent<Image>();
                Assert.That(panel.sprite, Is.SameAs(Game.UI.GlassUiStyle.Sprite("UI/Generated/SettingsPearl/frame")));
                Assert.That(GameObject.Find("Language Picker Body").GetComponent<Image>().sprite,
                    Is.SameAs(Game.UI.GlassUiStyle.SettingsInset));
                Assert.That(GameObject.Find("Close Language Picker"), Is.Null);

                var language = AppServices.Localization.LanguageCode;
                var option = GameObject.Find("Language Link " + language).GetComponent<Button>();
                Assert.That(((Image)option.targetGraphic).sprite,
                    Is.SameAs(Game.UI.GlassUiStyle.Sprite("UI/Generated/SettingsPearl/primary")));
                option.onClick.Invoke();
                yield return null;

                Assert.That(GameObject.Find("Home Navigation"), Is.Not.Null);
                Assert.That(GameObject.Find("Initial Language Picker Canvas"), Is.Null);
                Assert.That(GameObject.Find("Intro Canvas"), Is.Null);
                Assert.That(GameObject.Find("Daily Login Terminal"), Is.Null);
                Assert.That(new JsonFileSaveService(path).LoadOrCreate().Data.settings.hasSelectedLanguage, Is.True);
            }
            finally
            {
                saveSlot.SetValue(null, previousSave);
                fixture.Delete();
            }
        }
    }
}
