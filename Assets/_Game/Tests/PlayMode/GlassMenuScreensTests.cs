using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.App;
using Game.Core;
using Game.Core.Localization;
using Game.Data.Progression;
using Game.Data.Save;
using Game.Economy;
using Game.Gameplay.Battle.Assembly;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Simulation;
using Game.Inventory;
using Game.Progression.Missions;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class GlassMenuScreensTests
    {
        [UnityTest]
        public IEnumerator NavigationUsesOneHeaderAcrossTheShip()
        {
            AppServices.Initialize();
            var previousSave = AppServices.SaveService;
            var previousEconomy = AppServices.Economy;
            var previousInventory = AppServices.Inventory;
            var previousHistoricalPower = AppServices.HistoricalPower;
            var introFlag = typeof(IntroSceneController).GetField("_shownThisSession", BindingFlags.Static | BindingFlags.NonPublic);
            var previousIntro = introFlag.GetValue(null);
            var saveSlot = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var economySlot = typeof(AppServices).GetProperty(nameof(AppServices.Economy));
            var path = Path.Combine(Application.temporaryCachePath, "glass-ui-" + Guid.NewGuid() + ".json");
            var fixture = new JsonFileSaveService(path);
            fixture.LoadOrCreate();
            fixture.Current.profile.introCompleted = false;
            fixture.Current.settings.hasSelectedLanguage = false;
            fixture.Current.economy.softCurrency = 100_000;
            fixture.Current.economy.premiumCurrency = 500;
            fixture.Current.profile.commanderExperience = CommanderProgressionTable.GetExperienceRequiredForLevel(50);
            fixture.Current.campaign.lastPlayedPlanetChapterId = "chapter.basics";
            fixture.Save(fixture.Current);
            saveSlot.SetValue(null, fixture);
            economySlot.SetValue(null, new EconomyService(fixture.Current));
            SetService(nameof(AppServices.Inventory), new InventoryService(fixture.Current));
            SetService(nameof(AppServices.HistoricalPower), new HistoricalPowerService(fixture.Current));
            introFlag.SetValue(null, false);

            try
            {
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                yield return null;
                Capture("00-language", "Initial Language Picker Canvas");
                Click("Language Link " + AppServices.Localization.LanguageCode);
                yield return null;
                Capture("00-intro", "Intro Canvas");
                for (var page = 0; page < 3; page++)
                {
                    Click("Intro Next Button");
                    yield return null;
                }
                Assert.That(fixture.Current.profile.introCompleted, Is.True);
                foreach (var back in new[] { "Rewards Back", "Arsenal Back" })
                {
                    if (GameObject.Find(back) != null)
                        Click(back);
                    yield return null;
                }

                var headerSizes = MeasureHeader("Profile Header");
                Capture("01-home");
                Click("Profile Title Panel");
                yield return null;
                Capture("02-name", "Player Name Canvas");
                Click("Close Name Dialog");
                yield return null;
                Click("Profile Settings");
                yield return null;
                Capture("03-settings", "Settings Canvas");
                Click("Close Settings");
                yield return null;
                Find("Coins").transform.Find("Plus").GetComponent<Button>().onClick.Invoke();
                yield return null;
                MeasureHeader("Shop Deck Header");
                Click("Shop Deck Back");
                yield return null;

                foreach (var (entry, header, back, canvas, file) in new[]
                {
                    ("Arsenal Button", "Arsenal Header", "Arsenal Back", "Weapons Canvas", "04-arsenal"),
                    ("Architect Button", "Architect Header", "Architect Back", "Architect Canvas", "05-workshop"),
                    ("Inventory Button", "Crew Gear Header", "Crew Gear Back", "Menu Canvas", "06-inventory"),
                    ("Crew Button", "Crew Header", "Crew Back", "Menu Canvas", "07-crew"),
                    ("Rewards Button", "Rewards Header", "Rewards Back", "Rewards Canvas", "08-tasks"),
                    ("Shop Button", "Shop Deck Header", "Shop Deck Back", "Shop Canvas", "09-shop")
                })
                {
                    Click(entry);
                    yield return null;
                    var measured = MeasureHeader(header);
                    float titleWidth = header == "Shop Deck Header" ? headerSizes.Title.x * 1337f / 633f : headerSizes.Title.x;
                    Assert.That(measured.Title.x, Is.EqualTo(titleWidth).Within(1f), header);
                    Assert.That(measured.Title.y, Is.EqualTo(headerSizes.Title.y).Within(1f), header);
                    Assert.That(measured.Wallet.x, Is.EqualTo(headerSizes.Wallet.x).Within(1f), header);
                    Assert.That(measured.Wallet.y, Is.EqualTo(headerSizes.Wallet.y).Within(1f), header);
                    Capture(file, canvas);
                    if (entry == "Arsenal Button")
                    {
                        Click("Shelf Weapon 0");
                        yield return null;
                        Capture("04b-arsenal-details", canvas);
                    }
                    if (entry == "Crew Button")
                    {
                        Click("Crew Seat golem");
                        yield return null;
                        Capture("07b-crew-profile");
                        Click("Crew Profile Close");
                    }
                    if (entry == "Shop Button")
                    {
                        var coreDoor = Find("Shop Door Core");
                        Click(coreDoor.name);
                        yield return null;
                        var section = Find("Shop Deck Section").GetComponent<TMP_Text>();
                        Assert.That(section.text, Is.EqualTo(coreDoor.transform.Find("Door Title").GetComponent<TMP_Text>().text));
                        Capture("09-shop-catalog", canvas);
                        Click("Shop Item weapon.plasma-sword");
                        yield return null;
                        var action = Find("Purchase Primary");
                        var coinsBefore = fixture.Current.economy.softCurrency;
                        var crystalsBefore = fixture.Current.economy.premiumCurrency;
                        Capture("09a-shop-payment", canvas);
                        Click(action.name);
                        yield return null;
                        var confirmation = Find("Shop Confirm Purchase");
                        Assert.That(confirmation.transform.Find("Currency").GetComponent<Image>().sprite.texture.name, Is.EqualTo("coin"));
                        Capture("09b-shop-confirmation", canvas);
                        Click("Shop Confirmation Close");
                        Assert.That(fixture.Current.economy.softCurrency, Is.EqualTo(coinsBefore));
                        Click("Purchase Secondary");
                        yield return null;
                        Assert.That(confirmation.transform.Find("Currency").GetComponent<Image>().sprite.texture.name, Is.EqualTo("vip_coin"));
                        Capture("09c-shop-crystal-confirmation", canvas);
                        var price = int.Parse(confirmation.transform.Find("Price").GetComponent<TMP_Text>().text);
                        Click("Shop Confirm Purchase");
                        yield return null;
                        Assert.That(fixture.Current.economy.softCurrency, Is.EqualTo(coinsBefore));
                        Assert.That(fixture.Current.economy.premiumCurrency, Is.EqualTo(crystalsBefore - price));
                        Assert.That(GameObject.Find("Purchase Secondary"), Is.Null);
                        Capture("09d-shop-purchased", canvas);
                        Click("Shop Details Close");
                        Click("Shop Deck Back");
                        Assert.That(section.text, Is.Empty);
                        Capture("09-shop-return", canvas);
                    }
                    Click(back);
                    yield return null;
                    if (entry == "Shop Button")
                        Capture("09-shop-return-home");
                }

                Click("Play Button");
                yield return null;
                MeasureHeader("Atlas Header");
                Capture("10-atlas");
                Click("Atlas Sector 1");
                MeasureHeader("Campaign Header");
                Capture("10-campaign");
                foreach (var tab in new[] { "Raid", "Arena", "Bosses", "Portal" })
                {
                    Click("Close Campaign Card");
                    yield return null;
                    Click("Campaign Mode Tab " + tab);
                    yield return null;
                    // The portal gate is a dialog over the atlas; the full portal page owns its own header.
                    MeasureHeader(tab == "Portal" ? "Atlas Header" : "Campaign Header");
                    Capture("11-lobby-" + tab.ToLowerInvariant());
                    if (tab == "Arena")
                    {
                        Click("Find Arena Match");
                        yield return null;
                        MeasureHeader("Duel Header");
                        Capture("11b-arena-duel", "Duel Canvas");
                        Click("Duel Back");
                        yield return null;
                    }
                }

                Click("Enter Portal");
                yield return null;
                MeasureHeader("Portal Header");
                Capture("12-portal-equipment");
                foreach (var tab in new[] { "Cards", "Inventory", "Shop" })
                {
                    Click("Portal Page Tab " + tab);
                    yield return null;
                    if (tab == "Cards")
                    {
                        var grid = Find("Skill Grid Viewport").GetComponent<RectTransform>();
                        var detail = Find("Skill Detail").GetComponent<RectTransform>();
                        var playButton = Find("Portal Start Dungeon").GetComponent<RectTransform>();
                        Assert.That(grid.TransformPoint(grid.rect.min).y,
                            Is.GreaterThan(playButton.TransformPoint(playButton.rect.max).y));
                        Assert.That(grid.TransformPoint(grid.rect.max).x,
                            Is.LessThan(detail.TransformPoint(detail.rect.min).x));
                    }
                    Capture("13-portal-" + tab.ToLowerInvariant());
                    if (tab == "Shop")
                    {
                        MeasureHeader("Shop Deck Header");
                        Capture("13-portal-shop-catalog", "Shop Canvas");
                        Click("Shop Deck Back");
                        yield return null;
                    }
                }
                Click("Portal Back");
                yield return null;
                Click("Close Campaign Card");
                yield return null;
                Assert.That(GameObject.Find("Campaign Header"), Is.Null);
                Click("Atlas Back");

                Click("Play Button");
                Click("Campaign Mode Tab Portal");
                Click("Enter Portal");
                Click("Portal Start Dungeon");
                yield return WaitForScene(GameSceneNames.Dungeon);
                Capture("14-dungeon", "DungeonCanvas");
                Click("DungeonBack");
                yield return WaitForScene(GameSceneNames.Menu);
            }
            finally
            {
                saveSlot.SetValue(null, previousSave);
                economySlot.SetValue(null, previousEconomy);
                SetService(nameof(AppServices.Inventory), previousInventory);
                SetService(nameof(AppServices.HistoricalPower), previousHistoricalPower);
                introFlag.SetValue(null, previousIntro);
                fixture.Delete();
            }
        }

        [UnityTest]
        public IEnumerator SettingsConsoleRetainsTheShipAndBattleControls()
        {
            AppServices.Initialize();
            var previousSave = AppServices.SaveService;
            var previousEconomy = AppServices.Economy;
            var previousCampaign = AppServices.Campaign;
            var previousSession = AppServices.Session;
            var previousMusic = AppServices.Audio.MusicVolume;
            var previousSfx = AppServices.Audio.SfxVolume;
            var previousMaxLevel = CommanderProgressionTable.ForceMaxLevel;
            var previousDroid = GameSessionContext.SelectedDroidId;
            var path = Path.Combine(Application.temporaryCachePath, "settings-console-" + Guid.NewGuid() + ".json");
            var fixture = new JsonFileSaveService(path);
            fixture.LoadOrCreate();
            fixture.Current.profile.introCompleted = true;
            fixture.Current.settings.hasSelectedLanguage = true;
            fixture.Current.campaign.lastPlayedPlanetChapterId = "chapter.basics";
            fixture.Current.economy.softCurrency = 137;
            fixture.Save(fixture.Current);
            var economy = new EconomyService(fixture.Current);
            var campaign = new CampaignProgressionService(fixture.Current, AppServices.Missions, economy);
            SetService(nameof(AppServices.SaveService), fixture);
            SetService(nameof(AppServices.Economy), economy);
            SetService(nameof(AppServices.Campaign), campaign);
            SetService(nameof(AppServices.Session), new GameSessionService(fixture.Current, campaign, AppServices.Content));
            AppServices.Audio.SetVolumes(1f, 0f);
            string T(string key) => AppServices.Localization.Translate(key);

            try
            {
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                yield return null;
                foreach (var back in new[] { "Rewards Back", "Arsenal Back", "Daily Login Close" })
                {
                    if (GameObject.Find(back) != null)
                        Click(back);
                    yield return null;
                }

                Click("Profile Settings");
                yield return null;
                var panel = Find("Settings Panel");
                Assert.That(panel.GetComponent<Image>().sprite.texture.name, Is.EqualTo("frame"));
                AssertFooterInsideSettingsFrame();
                Assert.That(panel.transform.Find("Title").GetComponent<TMP_Text>().alignment, Is.EqualTo(TextAlignmentOptions.Center));
                var musicRow = panel.transform.Find("music Row").GetComponent<RectTransform>();
                var soundsRow = panel.transform.Find("sound Row").GetComponent<RectTransform>();
                var languageRow = panel.transform.Find("language Row").GetComponent<RectTransform>();
                Assert.That(musicRow.anchorMin.y, Is.GreaterThan(soundsRow.anchorMin.y));
                Assert.That(soundsRow.anchorMin.y, Is.GreaterThan(languageRow.anchorMin.y));
                Assert.That(panel.transform.Find("vibration Row"), Is.Null);
                var adminButton = Find("Admin Mode").GetComponent<Button>();
                Assert.That(adminButton.GetComponentInChildren<TMP_Text>().text, Is.EqualTo(T("ui.adminMode")));
                Assert.That(adminButton.GetComponent<RectTransform>().rect.height,
                    Is.LessThan(Find("Reset Progression").GetComponent<RectTransform>().rect.height));
                Assert.That(((Image)adminButton.targetGraphic).sprite.texture.name, Is.EqualTo("button"));

                string musicName = T("ui.music") + " Value";
                string soundsName = T("ui.sounds") + " Value";
                AssertSwitch(musicName, true);
                AssertSwitch(soundsName, false);
                yield return CaptureSettings("01-ship");

                Click(musicName);
                Click(soundsName);
                Assert.That(AppServices.Audio.MusicVolume, Is.Zero);
                Assert.That(AppServices.Audio.SfxVolume, Is.EqualTo(1f));
                AssertSwitch(musicName, false);
                AssertSwitch(soundsName, true);
                Click("Admin Mode");
                Assert.That(AppServices.IsAdminModeEnabled, Is.True);
                Assert.That(new JsonFileSaveService(path).LoadOrCreate().Data.settings.adminModeEnabled, Is.True);
                Assert.That(((Image)adminButton.targetGraphic).sprite.texture.name, Is.EqualTo("primary"));
                yield return CaptureSettings("02-controls-toggled");
                Click("Admin Mode");
                Assert.That(AppServices.IsAdminModeEnabled, Is.False);
                Assert.That(((Image)adminButton.targetGraphic).sprite.texture.name, Is.EqualTo("button"));

                Click(musicName);
                Click(soundsName);
                Click(T("ui.languageName") + " Value");
                Assert.That(Find("Language Picker Panel").GetComponent<Image>().sprite.texture.name, Is.EqualTo("frame"));
                var language = AppServices.Localization.LanguageCode;
                var pickerFlag = Find("Language Link " + language).transform.Find("Flag " + language).GetComponent<Image>();
                Assert.That(pickerFlag.sprite, Is.Not.Null);
                yield return CaptureSettings("03-language");
                Click("Close Language Picker");
                yield return null;
                Click("Reset Progression");
                yield return CaptureSettings("04-reset-confirmation");
                Click("Cancel Reset");
                yield return null;
                Assert.That(fixture.Current.economy.softCurrency, Is.EqualTo(137));
                Click("Close Settings");
                yield return null;

                Click("Play Button");
                Click("Atlas Sector 1");
                Click("Campaign Planet 1");
                Click("Open Selected Mission");
                yield return WaitForScene(GameSceneNames.Battle);
                if (GameObject.Find("Tutorial Skip") != null)
                {
                    Click("Tutorial Skip");
                    yield return null;
                }
                Click("Settings");
                yield return null;
                Assert.That(Find("Settings Panel").GetComponent<Image>().sprite.texture.name, Is.EqualTo("frame"));
                AssertFooterInsideSettingsFrame();
                Assert.That(Find("Restart Battle").GetComponent<Button>().interactable, Is.True);
                var exitButton = Find("Exit To Menu").GetComponent<Button>();
                Assert.That(exitButton.interactable, Is.True);
                Assert.That(exitButton.GetComponentInChildren<TMP_Text>().text, Is.EqualTo(T("ui.exitBattle")));
                Assert.That(Find("Admin Mode").GetComponent<Button>().interactable, Is.True);
                Assert.That(GameObject.Find("Reset Progression"), Is.Null);
                AssertSwitch(musicName, true);
                AssertSwitch(soundsName, false);
                yield return CaptureSettings("05-battle-pause");
                Click("Close Settings");
                yield return null;
                Assert.That(GameObject.Find("Settings Canvas"), Is.Null);
            }
            finally
            {
                AppServices.Audio.SetVolumes(previousMusic, previousSfx);
                CommanderProgressionTable.ForceMaxLevel = previousMaxLevel;
                GameSessionContext.SelectDroid(previousDroid);
                SetService(nameof(AppServices.SaveService), previousSave);
                SetService(nameof(AppServices.Economy), previousEconomy);
                SetService(nameof(AppServices.Campaign), previousCampaign);
                SetService(nameof(AppServices.Session), previousSession);
                fixture.Delete();
            }
            yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
        }

        private static void AssertFooterInsideSettingsFrame()
        {
            var inset = Find("Settings Rows").GetComponent<Image>();
            Assert.That(inset.sprite.texture.name, Is.EqualTo("rows"));
            Assert.That(inset.type, Is.EqualTo(Image.Type.Sliced));
            var footer = Find("Settings Footer").GetComponent<RectTransform>();
            foreach (RectTransform button in footer)
            {
                var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(inset.rectTransform, button);
                Assert.That(bounds.min.x, Is.GreaterThan(inset.rectTransform.rect.xMin), button.name);
                Assert.That(bounds.max.x, Is.LessThan(inset.rectTransform.rect.xMax), button.name);
                Assert.That(bounds.min.y, Is.GreaterThan(inset.rectTransform.rect.yMin), button.name);
                Assert.That(bounds.max.y, Is.LessThan(inset.rectTransform.rect.yMax), button.name);
            }
        }

        private static void AssertSwitch(string name, bool enabled)
        {
            var track = Find(name).GetComponent<Image>();
            var thumb = (RectTransform)track.transform.Find("toggle_thumb");
            Assert.That(track.sprite.texture.name, Is.EqualTo(enabled ? "toggle_on" : "toggle_off"));
            Assert.That(thumb.anchoredPosition.x, Is.EqualTo(enabled ? 34f : -34f));
            Assert.That(track.GetComponentInChildren<TMP_Text>(), Is.Null);
        }

        private static IEnumerator CaptureSettings(string name)
        {
            yield return new WaitForEndOfFrame();
            var directory = Path.Combine(Application.dataPath, "..", "output", "settings-pearl-inset-verification");
            Directory.CreateDirectory(directory);
            var frame = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), frame.EncodeToPNG());
            UnityEngine.Object.Destroy(frame);
        }

        [UnityTest]
        public IEnumerator BattleDialogsUseSharedGlassInTheFirstMission()
        {
            AppServices.Initialize();
            var previousSave = AppServices.SaveService;
            var previousEconomy = AppServices.Economy;
            var previousCampaign = AppServices.Campaign;
            var previousSession = AppServices.Session;
            var path = Path.Combine(Application.temporaryCachePath, "glass-battle-" + Guid.NewGuid() + ".json");
            var fixture = new JsonFileSaveService(path);
            fixture.LoadOrCreate();
            fixture.Current.profile.introCompleted = true;
            fixture.Current.campaign.lastPlayedPlanetChapterId = "chapter.basics";
            fixture.Save(fixture.Current);
            var economy = new EconomyService(fixture.Current);
            var campaign = new CampaignProgressionService(fixture.Current, AppServices.Missions, economy);
            SetService(nameof(AppServices.SaveService), fixture);
            SetService(nameof(AppServices.Economy), economy);
            SetService(nameof(AppServices.Campaign), campaign);
            SetService(nameof(AppServices.Session), new GameSessionService(fixture.Current, campaign, AppServices.Content));
            try
            {
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                MenuSceneController.EnsureCreated();
                yield return null;
                foreach (var back in new[] { "Rewards Back", "Arsenal Back" })
                {
                    if (GameObject.Find(back) != null)
                        Click(back);
                    yield return null;
                }
                Click("Play Button");
                Click("Atlas Sector 1");
                Click("Campaign Planet 1");
                Click("Open Selected Mission");
                Assert.That(GameObject.Find("Mission Description Card"), Is.Null);
                Assert.That(GameObject.Find("Loading Mission Coins Icon"), Is.Null);
                Capture("15-loading", "Loading Canvas");
                yield return WaitForScene(GameSceneNames.Battle);
                Capture("16-battle", "Battle HUD Canvas");
                if (GameObject.Find("Tutorial Skip") != null)
                {
                    Click("Tutorial Skip");
                    yield return null;
                }
                Click("Arsenal");
                yield return null;
                Assert.That(Find("Arsenal Window").GetComponent<Image>().sprite.texture.name, Is.EqualTo("dialog_glass"));
                Capture("17-battle-arsenal", "Battle HUD Canvas");
                var slot = Find("Weapon 1");
                var pointer = new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute(slot, pointer, ExecuteEvents.pointerDownHandler);
                yield return new WaitForSecondsRealtime(.6f);
                ExecuteEvents.Execute(slot, pointer, ExecuteEvents.pointerUpHandler);
                Assert.That(Find("Battle Weapon Details").transform.Find("Weapon Stats Section"), Is.Not.Null);
                Capture("17b-battle-weapon-details", "Battle HUD Canvas");
                ExecuteEvents.Execute(Find("Battle Weapon Details Overlay"), pointer, ExecuteEvents.pointerClickHandler);
                Click("Close Arsenal");
                Click("Settings");
                yield return null;
                Capture("18-battle-settings", "Settings Canvas");
                Click("Close Settings");
                yield return null;

                yield return FinishBattleAndCheckCard(BattleTeamId.Player, "defeat_card");
                Assert.That(Find("Result Retry").GetComponent<Button>().interactable, Is.True);
                Capture("19a-battle-defeat", "Battle HUD Canvas");
                Click("Result Retry");
                yield return WaitForScene(GameSceneNames.Battle);
                Assert.That(GameObject.Find("Result Panel"), Is.Null);

                if (GameObject.Find("Tutorial Skip") != null)
                    Click("Tutorial Skip");
                yield return FinishBattleAndCheckCard(BattleTeamId.Opponent, "victory_card");
                Assert.That(GameObject.Find("Result Retry"), Is.Null);
                Capture("19-battle-result", "Battle HUD Canvas");
                Click("Result Menu");
                yield return WaitForScene(GameSceneNames.Menu);
            }
            finally
            {
                SetService(nameof(AppServices.SaveService), previousSave);
                SetService(nameof(AppServices.Economy), previousEconomy);
                SetService(nameof(AppServices.Campaign), previousCampaign);
                SetService(nameof(AppServices.Session), previousSession);
                previousSession.SelectNextMission();
                fixture.Delete();
            }
        }

        private static IEnumerator FinishBattleAndCheckCard(BattleTeamId losingTeam, string artwork)
        {
            var battle = UnityEngine.Object.FindAnyObjectByType<BattleSceneController>();
            var simulation = (BattleSimulation)typeof(BattleSceneController)
                .GetField("_simulation", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(battle);
            foreach (var unit in simulation.State.GetTeam(losingTeam).Units)
                unit.ApplyDamage(unit.MaxHealth, "glass-ui-test");
            typeof(BattleSimulation).GetMethod("ResolveBattleAfterMotion", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(simulation, null);

            var deadline = Time.realtimeSinceStartup + 10f;
            while (GameObject.Find("Result Panel") == null && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(Find("Result Panel").GetComponent<Image>().sprite.texture.name, Is.EqualTo(artwork));
            Assert.That(Find("Result Menu").GetComponent<Image>().sprite.texture.name, Is.EqualTo("map-button-base"));
            Assert.That(Find("Result Title").GetComponent<TMP_Text>().text,
                Is.EqualTo(losingTeam == BattleTeamId.Player ? GameText.DefeatTitle() : GameText.VictoryTitle()));
        }

        private static void SetService(string name, object service) =>
            typeof(AppServices).GetProperty(name).SetValue(null, service);

        private static IEnumerator WaitForScene(string scene)
        {
            var deadline = Time.realtimeSinceStartup + 40f;
            while ((SceneManager.GetActiveScene().name != scene || GameObject.Find("Loading Screen") != null)
                   && Time.realtimeSinceStartup < deadline)
                yield return null;
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(scene));
            Assert.That(GameObject.Find("Loading Screen"), Is.Null, "The previous load must finish before starting another transition.");
        }

        private static (Vector2 Title, Vector2 Wallet) MeasureHeader(string name)
        {
            Canvas.ForceUpdateCanvases();
            var header = Find(name).GetComponent<GlassMenuHeader>();
            Assert.That(header, Is.Not.Null, name);
            var title = header.Title.transform.parent.GetComponent<Image>();
            Assert.That(title.sprite.texture.name,
                Is.EqualTo(name == "Shop Deck Header" ? "navigation_shop" : "navigation_compact"));
            float titleInset = header.Title.rectTransform.anchorMin.x * title.rectTransform.rect.width;
            Assert.That(titleInset, Is.EqualTo((name == "Profile Header" ? 24f : 68f)
                * title.rectTransform.rect.height / 82f).Within(1f));
            if (name == "Profile Header")
                Assert.That(title.GetComponentsInChildren<Image>().Any(image => image.sprite?.texture.name == "back_arrow"), Is.False);
            else
                Assert.That(title.GetComponentsInChildren<Image>().Any(image => image.sprite?.texture.name == "back_arrow"), Is.True);
            Assert.That(header.GetComponentsInChildren<Image>().Count(image => image.sprite?.texture.name == "level"), Is.EqualTo(1));
            var canvas = header.GetComponentInParent<Canvas>();
            var wallets = header.GetComponentsInChildren<Image>().Where(image => image.sprite?.texture.name == "currency_panel").ToArray();
            Assert.That(wallets, Has.Length.EqualTo(4), name);
            foreach (var panel in wallets)
                Assert.That(panel.transform.Find("Currency Icon").GetComponent<Image>().sprite, Is.Not.Null);
            var wallet = wallets[0];
            return (title.rectTransform.rect.size * canvas.scaleFactor, wallet.rectTransform.rect.size * canvas.scaleFactor);
        }

        private static void Capture(string name, string canvas = "Menu Canvas")
        {
            if (Application.isEditor)
                CrewLoungeTests.Capture(name, Path.Combine(Application.dataPath, "..", "output", "modular-menu-header-verification", "frames"), canvas);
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
