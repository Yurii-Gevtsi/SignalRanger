using System.Collections;
using System.IO;
using System.Linq;
using Game.App;
using Game.Core;
using Game.Data.Progression;
using Game.Data.Save;
using Game.Gameplay.Battle.Units;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed partial class BossesLobbyTests
    {
        private sealed class BossProfile : System.IDisposable
        {
            private readonly object _oldSave = AppServices.SaveService;
            private readonly object _oldEconomy = AppServices.Economy;
            private readonly object _oldConfig = AppServices.RemoteConfig;
            private readonly bool _force = CommanderProgressionTable.ForceMaxLevel;
            internal readonly JsonFileSaveService Save = new(Path.Combine(Application.temporaryCachePath,
                $"boss-{System.Guid.NewGuid():N}.json"));

            private static void Set(string key, object value) =>
                typeof(AppServices).GetProperty(key).SetValue(null, value);

            internal BossProfile(int level)
            {
                Save.LoadOrCreate();
                Save.Current.settings.adminModeEnabled = false;
                Save.Current.settings.hasSelectedLanguage = true;
                Save.Current.campaign.defeatedBossIds.Clear();
                Save.Current.profile.commanderExperience = CommanderProgressionTable.GetExperienceRequiredForLevel(level);
                CommanderProgressionTable.ForceMaxLevel = false;
                Set(nameof(AppServices.SaveService), Save);
                Set(nameof(AppServices.Economy), new Game.Economy.EconomyService(Save.Current));
                Set(nameof(AppServices.RemoteConfig), new Game.Infrastructure.NoOpRemoteConfigService());
            }

            public void Dispose()
            {
                Set(nameof(AppServices.SaveService), _oldSave);
                Set(nameof(AppServices.Economy), _oldEconomy);
                Set(nameof(AppServices.RemoteConfig), _oldConfig);
                CommanderProgressionTable.ForceMaxLevel = _force;
                Save.Delete();
            }
        }

        private static string BossText(string name) => GameObject.Find(name).GetComponent<TMP_Text>().text;

        private static void AssertHunterBriefing()
        {
            var l = AppServices.Localization;
            Assert.That(BossText("Boss Description") + " " + BossText("Boss Tip"),
                Is.EqualTo(l.Translate("bossLobby.hunterDescription")));
            Assert.That(BossText("Boss Health Caption"), Is.EqualTo(l.Translate("portalInventory.health")));
            Assert.That(BossText("Boss Health Value"), Is.EqualTo(PrototypeArchetypeLibrary.Hunter.MaxHealth.ToString()));
            var impulse = AppServices.Content.Weapons.First(w => w.WeaponId == "weapon.impulse");
            Assert.That(BossText("Boss Damage Value"), Is.EqualTo(impulse.Damage.ToString()));
        }

        private static void BossCapture(string name, int width = 1846, int height = 852)
        {
            string folder = Path.Combine(Application.dataPath, "../Logs/BossesQa");
            if (File.Exists(Path.Combine(folder, "capture.enabled")))
                CrewLoungeTests.Capture(name, folder, width:width, height:height);
        }

        [UnityTest]
        public IEnumerator PreviewRequirementsAndUnreleasedSlotsStayDistinct()
        {
            AppServices.Initialize();
            using var player = new BossProfile(6);
            var language = AppServices.Localization.LanguageCode;
            MenuSceneController.EnsureCreated();
            var menu = Object.FindAnyObjectByType<MenuSceneController>();
            try
            {
                AppServices.Localization.SetLanguage("uk");
                yield return null;
                foreach (var n in new[] {"Daily Login Close", "Rewards Back", "Arsenal Back"})
                    if (GameObject.Find(n) != null) { Click(n); yield return null; }
                Click("Play Button");
                yield return null;
                Click("Campaign Mode Tab Bosses");
                yield return null;
                AssertHunterBriefing();
                Canvas.ForceUpdateCanvases();
                var selection = GameObject.Find("Boss Selection").GetComponent<CanvasRenderer>();
                Assert.That(selection, Is.Not.Null);
                Assert.That(selection.GetMesh().vertexCount, Is.GreaterThan(3));
                float initialX = selection.transform.position.x;
                Assert.That(FindButton("Start Hunter Battle").IsInteractable(), Is.True);
                Assert.That(BossText("Boss Weapon"), Is.EqualTo(AppServices.Localization.Translate("content.weapon.weapon.laser-fence")));
                BossCapture("01-hunter");
                BossCapture("regular",1600,900);
                Click("Boss Slot 2");
                yield return null;
                Assert.That(selection.transform.position.x, Is.GreaterThan(initialX));
                Assert.That(GameObject.Find("Start Salvager Battle"), Is.Null);
                Assert.That(GameObject.Find("Boss Battle Locked").GetComponent<Button>(), Is.Null);
                Assert.That(BossText("Boss Level Condition"), Does.Contain("8"));
                Assert.That(GameObject.Find("Boss Victory Requirement/Pending"), Is.Not.Null);
                BossCapture("02-salvager");
                Click("Boss Page Right");
                yield return null;
                Assert.That(GameObject.Find("Boss Launch Label"), Is.Null);
                Assert.That(GameObject.Find("Boss Requirements"), Is.Null);
                Assert.That(BossText("Development Status"), Is.EqualTo(AppServices.Localization.Translate("bossLobby.development")));
                BossCapture("03-tugs");
                Click("Boss Page Left");
                yield return null;
                BossCapture("04-return");
                var cleared = player.Save.Current.campaign.defeatedBossIds;
                cleared.Add("hunter");
                Click("Boss Slot 2");
                yield return null;
                Assert.That(GameObject.Find("Boss Victory Requirement/Check"), Is.Not.Null);
                Assert.That(GameObject.Find("Boss Level Requirement/Pending"), Is.Not.Null);
                Assert.That(GameObject.Find("Start Salvager Battle"), Is.Null);
                cleared.Clear();
                int delta = CommanderProgressionTable.GetExperienceRequiredForLevel(8) - AppServices.Economy.CommanderExperience;
                AppServices.Economy.Grant(new ProgressionReward(0,delta,0), "test","boss","boss-level-8");
                Click("Boss Slot 2");
                yield return null;
                Assert.That(GameObject.Find("Boss Level Requirement/Check"), Is.Not.Null);
                Assert.That(GameObject.Find("Boss Victory Requirement/Pending"), Is.Not.Null);
                Assert.That(GameObject.Find("Start Salvager Battle"), Is.Null);
                BossCapture("05-level");
                cleared.Add("hunter");
                Click("Boss Slot 2");
                yield return null;
                Assert.That(FindButton("Start Salvager Battle").IsInteractable(), Is.True);
                Assert.That(GameObject.Find("Boss Requirements"), Is.Null);
                Assert.That(GameObject.Find("Boss Slot 2/Boss Status"), Is.Null);
                Assert.That(GameObject.Find("Boss Slot 1/Boss Status"), Is.Not.Null);
                BossCapture("06-ready");
                Click("Close Campaign Card");
                yield return null;
                Assert.That(GameObject.Find("Star Atlas"), Is.Not.Null);
                Click("Atlas Back");
            }
            finally { Cleanup(menu, language); }
        }

        [UnityTest]
        public IEnumerator BossBriefingsFitLongTranslations()
        {
            AppServices.Initialize();
            using var player = new BossProfile(6);
            var language = AppServices.Localization.LanguageCode;
            MenuSceneController.EnsureCreated();
            var menu = Object.FindAnyObjectByType<MenuSceneController>();
            try
            {
                yield return null;
                if (GameObject.Find("Daily Login Close") != null) Click("Daily Login Close");
                Click("Play Button");
                Click("Campaign Mode Tab Bosses");
                foreach (var code in new[] {"de","es","it","fr","pl","pt-BR","tr","ja","ko","zh-Hans","ar","uk","en"})
                {
                    AppServices.Localization.SetLanguage(code);
                    yield return null;
                    for (int page = 0; page < 2; page++)
                    {
                        for (int slot = 1; slot <= 5; slot++)
                        {
                            Click("Boss Slot " + slot);
                            Canvas.ForceUpdateCanvases();
                            foreach (var text in GameObject.Find("Boss Details Panel").GetComponentsInChildren<TMP_Text>())
                            {
                                text.ForceMeshUpdate();
                                Assert.That(text.isTextTruncated, Is.False, code + " " + text.name + " " + text.text);
                                Assert.That(text.text, Does.Not.StartWith("[bossLobby."));
                            }
                        }
                        Click("Boss Page Right");
                        yield return null;
                    }
                }
            }
            finally { Cleanup(menu, language); }
        }
    }
}
