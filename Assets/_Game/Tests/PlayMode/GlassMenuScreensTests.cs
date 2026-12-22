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
        public IEnumerator ShopConfirmationUsesSharedArtAndOnlyPricedOffersCanBeBought()
        {
            AppServices.Initialize();
            var previousSave = AppServices.SaveService;
            var previousEconomy = AppServices.Economy;
            var previousInventory = AppServices.Inventory;
            var previousHistoricalPower = AppServices.HistoricalPower;
            var previousLevelOverride = CommanderProgressionTable.ForceMaxLevel;
            var path = Path.Combine(Application.temporaryCachePath, "shop-ui-" + Guid.NewGuid() + ".json");
            var fixture = new JsonFileSaveService(path);
            fixture.LoadOrCreate();
            fixture.Current.settings.hasSelectedLanguage = true;
            fixture.Current.settings.adminModeEnabled = true;
            fixture.Current.profile.commanderExperience = CommanderProgressionTable.GetExperienceRequiredForLevel(50);
            fixture.Current.economy.softCurrency = 100_000;
            fixture.Current.economy.premiumCurrency = 500;
            fixture.Save(fixture.Current);
            SetService(nameof(AppServices.SaveService), fixture);
            SetService(nameof(AppServices.Economy), new EconomyService(fixture.Current));
            SetService(nameof(AppServices.Inventory), new InventoryService(fixture.Current));
            SetService(nameof(AppServices.HistoricalPower), new HistoricalPowerService(fixture.Current));
            CommanderProgressionTable.ForceMaxLevel = true;

            try
            {
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                yield return null;
                foreach (var back in new[] { "Rewards Back", "Arsenal Back" })
                {
                    if (GameObject.Find(back) != null)
                        Click(back);
                    yield return null;
                }

                Click("Shop Button");
                yield return null;
                var modeCaptureDir = System.Environment.GetEnvironmentVariable("GAME_SHOP_CONFIRMATION_CAPTURE_DIR");
                fixture.Current.economy.arenaGlory = 2400;
                fixture.Current.inventory.portalGear.tokens = 5600;
                fixture.Current.settings.adminModeEnabled = false;

                foreach (var (mode, item, expectedPrice) in new[]
                         { ("Arena", "weapon.guardian-drone", 300), ("Dungeon", "weapon.spider-mine", 1500) })
                {
                    Click("Shop Door " + mode);
                    yield return null;
                    Click("Shop Item " + item);
                    var catalogPrice = Find("Purchase Primary").transform;
                    Assert.That(catalogPrice.Find("Price").GetComponent<TMP_Text>().text, Is.EqualTo(expectedPrice.ToString()));
                    var catalogCurrency = catalogPrice.Find("Currency").GetComponent<Image>().sprite;
                    var expectedName = Find("Item Details Name").GetComponent<TMP_Text>().text;
                    var gloryBefore = fixture.Current.economy.arenaGlory;
                    var tokensBefore = fixture.Current.inventory.portalGear.tokens;
                    Click("Purchase Primary");
                    yield return null;
                    var modeConfirm = Find("Shop Confirm Purchase");
                    Assert.That(Find("Shop Purchase Confirmation Card").GetComponent<Image>().sprite.texture.name, Is.EqualTo("frame"));
                    Assert.That(Find("Purchase Confirmation Heading").GetComponent<TMP_Text>().text,
                        Is.EqualTo(AppServices.Localization.Translate("shop.confirmationTitle")));
                    Assert.That(Find("Confirm Item").GetComponent<TMP_Text>().text, Is.EqualTo(expectedName));
                    Assert.That(modeConfirm.transform.Find("Price").GetComponent<TMP_Text>().text, Is.EqualTo(expectedPrice.ToString()));
                    var dialogCurrency = modeConfirm.transform.Find("Currency").GetComponent<Image>().sprite;
                    Assert.That(dialogCurrency, Is.SameAs(catalogCurrency));
                    Assert.That(dialogCurrency.texture, Is.SameAs(Resources.Load<Texture2D>("UI/Generated/Arena/arena_token")));
                    CrewLoungeTests.Capture("mode-confirmation-" + mode.ToLowerInvariant(), modeCaptureDir, "Shop Canvas");
                    Click("Shop Confirm Purchase");
                    Assert.That(AppServices.Inventory.IsWeaponUnlocked(item), Is.True);
                    Assert.That(fixture.Current.economy.arenaGlory, Is.EqualTo(gloryBefore - (mode == "Arena" ? expectedPrice : 0)));
                    Assert.That(fixture.Current.inventory.portalGear.tokens, Is.EqualTo(tokensBefore - (mode == "Dungeon" ? expectedPrice : 0)));
                    Click("Back Button");
                }

                foreach (var (wallet, expectedTitle, hasIcon) in new[]
                         { ("Shop Deck Coins", GameText.ResourceCoinsTitle(), true),
                             ("Shop Arena Tokens", AppServices.Localization.Translate("shop.arenaTokens"), false) })
                {
                    Find(wallet).transform.Find("Currency Icon").GetComponent<Button>().onClick.Invoke();
                    yield return null;
                    var infoCard = Find("Resource Info Card");
                    Assert.That(infoCard.GetComponent<Image>().sprite.texture.name, Is.EqualTo("frame"), "Resource info should use the same frame as confirmations");
                    Assert.That(Find("Resource Info Title").GetComponent<TMP_Text>().text, Is.EqualTo(expectedTitle));
                    Assert.That(Find("Resource Info Description").GetComponent<TMP_Text>().text, Is.Not.Empty);
                    Assert.That(Find("Resource Info Icon").GetComponent<Image>().enabled, Is.EqualTo(hasIcon));
                    Assert.That(Find("Resource Info Body").GetComponent<Image>().sprite, Is.SameAs(Game.UI.GlassUiStyle.SettingsInset));
                    if (hasIcon)
                        CrewLoungeTests.Capture("mode-currency-information", modeCaptureDir, "Shop Canvas");
                    Click("Resource Info Close");
                    Assert.That(infoCard.activeInHierarchy, Is.False);
                }

                Click("Shop Deck Settings");
                yield return null;
                Click("Reset Progression");
                yield return null;
                Assert.That(Find("Reset Confirmation Body").GetComponent<Image>().sprite, Is.SameAs(Game.UI.GlassUiStyle.SettingsInset));
                CrewLoungeTests.Capture("mode-reset-confirmation", modeCaptureDir, "Settings Canvas");
                Click("Close Reset Confirmation");
                yield return null;
                Assert.That(GameObject.Find("Confirmation Dialog"), Is.Null);
                Assert.That(fixture.Current.economy.arenaGlory, Is.EqualTo(2100));
                Assert.That(fixture.Current.inventory.portalGear.tokens, Is.EqualTo(4100));
                Click("Close Settings");
                yield return null;

                fixture.Current.settings.adminModeEnabled = true;
                Click("Shop Deck Back");
                yield return null;
                Click("Shop Button");
                yield return null;
                foreach (var (door, source) in new[] { ("Arena", WeaponAcquisitionSource.ArenaShop),
                             ("Dungeon", WeaponAcquisitionSource.DungeonShop), ("Core", WeaponAcquisitionSource.CoreShop) })
                {
                    Click("Shop Door " + door);
                    yield return null;
                    foreach (var offer in WeaponProgressionCatalog.All)
                    {
                        var acquisition = WeaponCatalogAvailability.GetSource(offer.WeaponId);
                        bool corePreview = source == WeaponAcquisitionSource.CoreShop &&
                            (acquisition == WeaponAcquisitionSource.Starter || acquisition == WeaponAcquisitionSource.BossReward);
                        if (acquisition != source && !corePreview)
                            continue;

                        Click("Shop Item " + offer.WeaponId);
                        bool owned = AppServices.Inventory.IsWeaponUnlocked(offer.WeaponId);
                        int primary = source == WeaponAcquisitionSource.CoreShop ? offer.CreditPrice : offer.ModeShopPrice;
                        int secondary = source == WeaponAcquisitionSource.CoreShop ? offer.PremiumPrice : offer.ModeShopAlternatePrice;
                        Assert.That(GameObject.Find("Purchase Primary") != null, Is.EqualTo(!owned && primary > 0), offer.WeaponId);
                        Assert.That(GameObject.Find("Purchase Secondary") != null, Is.EqualTo(!owned && secondary > 0), offer.WeaponId);
                        if (GameObject.Find("Shop Details Close") != null)
                            Click("Shop Details Close");
                    }

                    if (source != WeaponAcquisitionSource.CoreShop)
                        Click("Back Button");
                }

                fixture.Current.settings.adminModeEnabled = false;
                CommanderProgressionTable.ForceMaxLevel = false;
                const string weaponId = "weapon.titanium-barrier";
                Click("Shop Item " + weaponId);
                Canvas.ForceUpdateCanvases();
                var coinPlate = Find("Purchase Primary").GetComponent<Image>();
                var crystalPlate = Find("Purchase Secondary").GetComponent<Image>();
                Assert.That(crystalPlate.sprite, Is.SameAs(coinPlate.sprite));
                Assert.That(crystalPlate.type, Is.EqualTo(Image.Type.Sliced));
                Assert.That(crystalPlate.rectTransform.rect.width, Is.EqualTo(coinPlate.rectTransform.rect.width).Within(.01f));
                Assert.That(crystalPlate.rectTransform.rect.height, Is.EqualTo(coinPlate.rectTransform.rect.height).Within(.01f));
                Assert.That(coinPlate.material.shader.name, Is.EqualTo("Game/UI/Shop Payment Plate"));
                Assert.That(crystalPlate.material.shader, Is.SameAs(coinPlate.material.shader));
                Assert.That(coinPlate.material.GetFloat("_Cool"), Is.Zero);
                Assert.That(crystalPlate.material.GetFloat("_Cool"), Is.EqualTo(1f));
                var paymentIcon = (RectTransform)crystalPlate.transform.Find("Currency");
                Assert.That(paymentIcon.rect.height, Is.GreaterThan(crystalPlate.rectTransform.rect.height * .9f));
                var captureDir = System.Environment.GetEnvironmentVariable("GAME_SHOP_CONFIRMATION_CAPTURE_DIR");
                CrewLoungeTests.Capture("shop-catalog", captureDir, "Shop Canvas");
                var coinsBefore = fixture.Current.economy.softCurrency;
                var crystalsBefore = fixture.Current.economy.premiumCurrency;
                var itemName = Find("Item Details Name").GetComponent<TMP_Text>().text;
                var titaniumOffer = WeaponProgressionCatalog.All.Single(entry => entry.WeaponId == weaponId);
                Click("Purchase Primary");
                yield return null;
                var dialog = Find("Shop Purchase Confirmation Card");
                var confirm = Find("Shop Confirm Purchase");
                Assert.That(dialog.GetComponent<Image>().sprite.texture.name, Is.EqualTo("frame"));
                Assert.That(confirm.GetComponent<Image>().sprite.texture.name, Is.EqualTo("primary"));
                var heading = Find("Purchase Confirmation Heading").GetComponent<TMP_Text>();
                var summary = Find("Purchase Item Label").GetComponent<TMP_Text>();
                var name = Find("Confirm Item").GetComponent<TMP_Text>();
                Assert.That(heading.text, Is.EqualTo(AppServices.Localization.Translate("shop.confirmationTitle")));
                Assert.That(summary.text, Is.EqualTo(AppServices.Localization.Translate("shop.purchaseItem")));
                Assert.That(name.text, Is.EqualTo(itemName));
                Assert.That(heading.transform.position.y, Is.GreaterThan(summary.transform.position.y));
                Assert.That(summary.transform.position.y, Is.GreaterThan(name.transform.position.y));
                Assert.That(name.transform.position.y, Is.GreaterThan(confirm.transform.position.y));
                var currency = confirm.transform.Find("Currency").GetComponent<Image>();
                var amount = confirm.transform.Find("Price").GetComponent<TMP_Text>();
                Assert.That(currency.sprite.texture.name, Is.EqualTo("coin"));
                Assert.That(amount.text, Is.EqualTo(titaniumOffer.CreditPrice.ToString()));
                foreach (var close in new[] { "Back Button", "Shop Confirmation Close" })
                {
                    Assert.That(Find(close).GetComponent<Image>().sprite.texture.name, Is.EqualTo("settings-base"));
                    Assert.That(Find(close).transform.Find("Close Glyph").GetComponent<Image>().sprite.texture.name, Is.EqualTo("close"));
                }
                CrewLoungeTests.Capture("shop-confirmation", captureDir, "Shop Canvas");
                Click("Shop Confirmation Close");
                Assert.That(dialog.activeInHierarchy, Is.False);
                Assert.That(fixture.Current.economy.softCurrency, Is.EqualTo(coinsBefore));
                Assert.That(AppServices.Inventory.IsWeaponUnlocked(weaponId), Is.False);
                CrewLoungeTests.Capture("shop-canceled", captureDir, "Shop Canvas");
                Click("Purchase Secondary");
                Assert.That(currency.sprite.texture.name, Is.EqualTo("vip_coin"));
                Assert.That(amount.text, Is.EqualTo(titaniumOffer.PremiumPrice.ToString()));
                CrewLoungeTests.Capture("shop-crystal-confirmation", captureDir, "Shop Canvas");
                Click("Shop Confirmation Close");
                Assert.That(fixture.Current.economy.premiumCurrency, Is.EqualTo(crystalsBefore));
                Click("Purchase Primary");
                Click("Shop Confirm Purchase");
                Assert.That(fixture.Current.economy.softCurrency, Is.EqualTo(coinsBefore - titaniumOffer.CreditPrice));
                Assert.That(AppServices.Inventory.IsWeaponUnlocked(weaponId), Is.True);
                Assert.That(GameObject.Find("Purchase Primary"), Is.Null);
                CrewLoungeTests.Capture("shop-purchased", captureDir, "Shop Canvas");

                Click("Back Button");
                Click("Shop Deck Back");
                yield return null;
                fixture.Current.inventory.GetOrCreateWeaponProgress("weapon.impulse").blueprints = 25;
                Click("Architect Button");
                yield return null;
                var workshopBalance = fixture.Current.economy.softCurrency;
                Click("Architect Upgrade Coins");
                yield return null;
                Assert.That(Find("Architect Weapon Details Card").GetComponent<Image>().sprite,
                    Is.SameAs(Find("Architect Current Weapon Frame").GetComponent<Image>().sprite));
                Assert.That(Find("Architect Confirm Chips Icon").GetComponent<Image>().sprite,
                    Is.SameAs(Find("Architect Required Chips Icon").GetComponent<Image>().sprite));
                CrewLoungeTests.Capture("mode-workshop-confirmation", modeCaptureDir, "Architect Canvas");
                Click("Architect Weapon Details Close");
                Assert.That(GameObject.Find("Architect Confirm Purchase"), Is.Null);
                Assert.That(fixture.Current.economy.softCurrency, Is.EqualTo(workshopBalance));
            }
            finally
            {
                SetService(nameof(AppServices.SaveService), previousSave);
                SetService(nameof(AppServices.Economy), previousEconomy);
                SetService(nameof(AppServices.Inventory), previousInventory);
                SetService(nameof(AppServices.HistoricalPower), previousHistoricalPower);
                CommanderProgressionTable.ForceMaxLevel = previousLevelOverride;
                if (File.Exists(path))
                    File.Delete(path);
            }
        }

        [UnityTest]
        public IEnumerator NavigationUsesOneHeaderAcrossTheShip()
        {
            AppServices.Initialize();
            var previousSave = AppServices.SaveService;
            var previousEconomy = AppServices.Economy;
            var previousInventory = AppServices.Inventory;
            var previousHistoricalPower = AppServices.HistoricalPower;
            var dailyLoginPending = typeof(AppServices).GetProperty("IsDailyLoginTerminalPending", BindingFlags.Static | BindingFlags.NonPublic);
            var previousDailyLoginPending = dailyLoginPending.GetValue(null);
            var saveSlot = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var economySlot = typeof(AppServices).GetProperty(nameof(AppServices.Economy));
            var path = Path.Combine(Application.temporaryCachePath, "glass-ui-" + Guid.NewGuid() + ".json");
            var fixture = new JsonFileSaveService(path);
            fixture.LoadOrCreate();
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
            dailyLoginPending.SetValue(null, true);

            try
            {
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                yield return null;
                Assert.That(GameObject.Find("Menu Canvas"), Is.Null);
                Assert.That(GameObject.Find("Intro Canvas"), Is.Null);
                Capture("00-language", "Initial Language Picker Canvas");
                var languageCode = AppServices.Localization.LanguageCode;
                Click("Language Link " + languageCode);
                Assert.That(GameObject.Find("Home Navigation"), Is.Not.Null, "Choosing a language opens the main menu immediately.");
                yield return null;
                Assert.That(GameObject.Find("Initial Language Picker Canvas"), Is.Null);
                Assert.That(GameObject.Find("Intro Canvas"), Is.Null);
                Assert.That(GameObject.Find("Daily Login Terminal"), Is.Null);
                Assert.That(GameObject.Find("Festive Reward Popup"), Is.Null);
                Assert.That(dailyLoginPending.GetValue(null), Is.EqualTo(true));
                var savedSettings = new JsonFileSaveService(path).LoadOrCreate().Data.settings;
                Assert.That(savedSettings.hasSelectedLanguage, Is.True);
                Assert.That(savedSettings.languageCode, Is.EqualTo(languageCode));

                var headerSizes = MeasureHeader("Profile Header");
                var dock = Find("Home Navigation");
                Assert.That(dock.GetComponentsInChildren<Button>().Length, Is.EqualTo(6));
                Assert.That(Find("Crew Button").transform.parent, Is.EqualTo(dock.transform));
                CaptureBridgeMoonCrossing();
                Capture("01-home");
                Click("Profile Title Panel");
                yield return null;
                var profileSkin = Find("Change Name Panel").GetComponent<Image>().sprite;
                Assert.That(Find("Profile Body").GetComponent<Image>().sprite, Is.SameAs(Game.UI.GlassUiStyle.SettingsInset));
                Assert.That(Find("Close Name Dialog").transform.Find("Close Glyph"), Is.Not.Null);
                var profileCaptureDir = System.Environment.GetEnvironmentVariable("GAME_MENU_HEADER_CAPTURE_DIR");
                if (!string.IsNullOrEmpty(profileCaptureDir)) yield return CaptureGameView(profileCaptureDir, "02-name");
                Click("Edit Player Name");
                var nameInput = Find("Name Input").GetComponent<TMP_InputField>();
                var saveName = Find("Save Name").GetComponent<Button>();
                // The real input field accepts focus in LateUpdate after an end-of-frame capture.
                for (int frame = 0; frame < 8 && !nameInput.isFocused; frame++) yield return null;
                Assert.That(nameInput.isFocused, Is.True, "Opening the name editor should focus the field.");
                Assert.That(nameInput.GetComponent<Image>().sprite.texture.name, Is.EqualTo("detail"));
                Assert.That(nameInput.GetComponent<Image>().type, Is.EqualTo(Image.Type.Sliced));
                Assert.That(saveName.colors.disabledColor.a, Is.EqualTo(1f));
                nameInput.text = "A";
                Assert.That(saveName.interactable, Is.False);
                if (!string.IsNullOrEmpty(profileCaptureDir)) yield return CaptureGameView(profileCaptureDir, "02b-name-editor");
                nameInput.text = "Kite42";
                Assert.That(saveName.interactable, Is.True);
                if (!string.IsNullOrEmpty(profileCaptureDir)) yield return CaptureGameView(profileCaptureDir, "02c-name-valid");
                Click("Cancel");
                yield return null;
                Assert.That(GameObject.Find("Profile Overview"), Is.Not.Null);
                Click("Close Name Dialog");
                yield return null;
                Click("Profile Settings");
                yield return null;
                Assert.That(Find("Settings Panel").GetComponent<Image>().sprite, Is.SameAs(profileSkin));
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
                    Assert.That(measured.Title.x, Is.EqualTo(headerSizes.Title.x).Within(1f), header);
                    Assert.That(measured.Title.y, Is.EqualTo(headerSizes.Title.y).Within(1f), header);
                    Assert.That(measured.Wallet.x, Is.EqualTo(headerSizes.Wallet.x).Within(1f), header);
                    Assert.That(measured.Wallet.y, Is.EqualTo(headerSizes.Wallet.y).Within(1f), header);
                    Capture(file, canvas);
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
                        var catalogHeader = MeasureHeader("Shop Deck Header");
                        Assert.That(catalogHeader.Title.x, Is.EqualTo(measured.Title.x * 472f / 360f).Within(1f));
                        Assert.That(catalogHeader.Wallet, Is.EqualTo(measured.Wallet));
                        Assert.That(Find("Shop Breadcrumb Divider").GetComponent<Image>().sprite.texture.name, Is.EqualTo("panel-divider"));
                        var filters = Find("Weapon Types").GetComponent<RectTransform>();
                        var sidebar = Find("Shop Mode Panel").GetComponent<RectTransform>();
                        Assert.That(sidebar.TransformPoint(sidebar.rect.max).y,
                            Is.EqualTo(filters.TransformPoint(filters.rect.min).y).Within(1f));
                        Assert.That(Find("Back Button").transform.parent.name, Is.EqualTo("Shop Catalog Modal"));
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
                        Assert.That(section.gameObject.activeSelf, Is.False);
                        Capture("09-shop-return", canvas);
                        foreach (string store in new[] { "Arena", "Dungeon" })
                        {
                            Click("Shop Door " + store);
                            yield return null;
                            Assert.That(MeasureHeader("Shop Deck Header"), Is.EqualTo(catalogHeader));
                            Assert.That(Find("Back Button").GetComponent<RectTransform>().rect.width, Is.EqualTo(78f));
                            Capture("09-shop-" + store.ToLowerInvariant(), canvas);
                            Click("Back Button");
                            yield return null;
                        }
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
                Click("Close Campaign Card");
                yield return null;
                Click("Atlas Sector 2");
                Capture("10b-storm-sector");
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
                        Click("Arena Standings Open");
                        yield return null;
                        Capture("11a-arena-standings");
                        Click("Arena My Place");
                        yield return null;
                        Capture("11a-arena-my-place");
                        Click("Close Standings");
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
                dailyLoginPending.SetValue(null, previousDailyLoginPending);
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
                Assert.That(Find("Language Picker Body").GetComponent<Image>().sprite, Is.SameAs(Game.UI.GlassUiStyle.SettingsInset));
                Assert.That(Find("Close Language Picker").transform.Find("Close Glyph"), Is.Not.Null);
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

        private static IEnumerator CaptureSettings(string name) => CaptureGameView(
            System.Environment.GetEnvironmentVariable("GAME_SETTINGS_CAPTURE_DIR")
                ?? Path.Combine(Application.dataPath, "..", "output", "settings-pearl-inset-verification"), name);

        private static IEnumerator CaptureGameView(string directory, string name)
        {
            yield return new WaitForEndOfFrame();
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
                Assert.That(Find("Arsenal Window").GetComponent<Image>().sprite.texture.name, Is.EqualTo("frame"));
                Capture("17-battle-arsenal", "Battle HUD Canvas");
                var slot = Find("Weapon 1");
                var pointer = new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute(slot, pointer, ExecuteEvents.pointerDownHandler);
                yield return new WaitForSecondsRealtime(.6f);
                ExecuteEvents.Execute(slot, pointer, ExecuteEvents.pointerUpHandler);
                var details = (RectTransform)Find("Battle Weapon Details").transform;
                Assert.That(details.anchorMin, Is.EqualTo(Vector2.one * .5f));
                Assert.That(details.anchoredPosition, Is.EqualTo(Vector2.zero));
                Assert.That(details.Find("Weapon Stats Section"), Is.Not.Null);
                Assert.That(details.Find("Advertisement"), Is.Null);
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

        [UnityTest]
        public IEnumerator WeaponsScreen_ShowsShelfActionsAndDetailsWithoutPurchaseButtons()
        {
            AppServices.Initialize();
            var originalSave = AppServices.SaveService;
            var originalInventory = AppServices.Inventory;
            var originalEconomy = AppServices.Economy;
            var fixture = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath,
                "shelf-" + Guid.NewGuid() + ".json"));
            var save = fixture.LoadOrCreate().Data;
            save.settings.hasSelectedLanguage = true;
            var inventory = new InventoryService(save);
            foreach (var entry in WeaponProgressionCatalog.All)
                inventory.UnlockWeapon(entry.WeaponId);
            SetService(nameof(AppServices.SaveService), fixture);
            SetService(nameof(AppServices.Inventory), inventory);
            SetService(nameof(AppServices.Economy), new EconomyService(save));
            try
            {
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                yield return null;
                WeaponsScreenController.Open(null);
                yield return null;
                var canvas = Find("Weapons Canvas").transform;
                RectTransform RequireRect(Transform parent, string name)
                {
                    var rect = parent.Find(name) as RectTransform;
                    Assert.That(rect, Is.Not.Null, name);
                    return rect;
                }

                MeasureHeader("Arsenal Header");
                Assert.IsNotNull(Find("Arsenal Settings").GetComponent<Button>());
                var bureau = RequireRect(canvas, "Constructor Bureau Button");
                Assert.AreEqual(new Vector2(320f, 88f), bureau.sizeDelta);
                Assert.That(bureau.anchoredPosition.x, Is.EqualTo(-35f).Within(0.01f));
                Assert.That(bureau.anchoredPosition.y, Is.EqualTo(35f).Within(0.01f));
                Assert.That(bureau.localScale.x, Is.EqualTo(1f).Within(0.01f));
                Assert.That(bureau.localScale.y, Is.EqualTo(1f).Within(0.01f));
                Assert.That(bureau.GetComponent<Image>().sprite, Is.SameAs(Game.UI.GlassUiStyle.Sprite(Game.UI.GlassUiStyle.Button)));
                Assert.IsNotNull(RequireRect(bureau, "Workshop Icon").GetComponent<Image>().sprite);
                Assert.IsNotNull(bureau.Find("Constructor Bureau Label"));

                var firstWeapon = RequireRect(canvas, "Shelf Weapon 0");
                Assert.AreEqual(new Vector2(172f, 130f), firstWeapon.sizeDelta);
                Assert.That(firstWeapon.anchoredPosition.x, Is.EqualTo(-730f).Within(0.01f));
                Assert.That(firstWeapon.anchoredPosition.y, Is.EqualTo(330f).Within(0.01f));
                Assert.IsNotNull(firstWeapon.GetComponent<Button>());

                var detailsOverlay = canvas.Find("Weapon Details Overlay");
                Assert.IsNotNull(detailsOverlay);
                Assert.IsFalse(detailsOverlay.gameObject.activeSelf);

                firstWeapon.GetComponent<Button>().onClick.Invoke();
                Assert.IsTrue(detailsOverlay.gameObject.activeSelf);
                var details = RequireRect(detailsOverlay, "Weapon Details");
                Assert.AreEqual(new Vector2(580f, 720f), details.sizeDelta);
                Assert.That(details.anchoredPosition, Is.EqualTo(Vector2.zero));
                var detailsFrame = RequireRect(details, "Weapon Details Frame");
                Assert.AreEqual(new Vector2(560f, 720f), detailsFrame.sizeDelta);
                var detailsHitArea = RequireRect(details, "Weapon Details Hit Area");
                Assert.AreEqual(new Vector2(580f, 720f), detailsHitArea.sizeDelta);
                Assert.IsTrue(detailsHitArea.GetComponent<Image>().raycastTarget);
                var detailChildren = detailsOverlay.GetComponentsInChildren<Transform>(true);
                Assert.IsFalse(System.Array.Exists(detailChildren, child => child.name == "Buy Coins"));
                Assert.IsFalse(System.Array.Exists(detailChildren, child => child.name == "Buy Crystals"));
                Assert.IsFalse(System.Array.Exists(detailChildren, child => child.name == "Weapon Details Icon"));
                Assert.IsTrue(System.Array.Exists(detailChildren, child => child.name == "Weapon Details Level"));
                Assert.IsFalse(System.Array.Exists(detailChildren, child => child.name == "Close Weapon Details"));
                var name = RequireRect(details, "Weapon Details Name");
                Assert.That(name.anchorMin.x, Is.EqualTo(0.08f).Within(0.01f));
                Assert.That(name.anchorMax.x, Is.EqualTo(0.92f).Within(0.01f));
                var description = RequireRect(details, "Weapon Details Description");
                Assert.That(description.anchoredPosition.y, Is.EqualTo(-20f).Within(0.01f));
                Assert.That(description.anchorMin.x, Is.EqualTo(0.17f).Within(0.01f));
                Assert.That(description.anchorMax.x, Is.EqualTo(0.83f).Within(0.01f));
                for (var i = 0; i < 4; i++)
                {
                    var stat = RequireRect(details, i switch
                    {
                        0 => "Weapon Details Damage",
                        1 => "Weapon Details Accuracy",
                        2 => "Weapon Details Ammo",
                        _ => "Weapon Details Radius"
                    });
                    Assert.AreEqual(new Vector2(70f, 70f), RequireRect(stat, stat.name + " Icon").sizeDelta);
                }

                Capture("shelf-details", "Weapons Canvas");
                detailsOverlay.GetComponent<Button>().onClick.Invoke();
                Assert.IsFalse(detailsOverlay.gameObject.activeSelf);
                var rightSideWeapon = RequireRect(canvas, "Shelf Weapon 5");
                rightSideWeapon.GetComponent<Button>().onClick.Invoke();
                Assert.IsTrue(detailsOverlay.gameObject.activeSelf);
                Assert.That(details.anchoredPosition, Is.EqualTo(Vector2.zero));
            }
            finally
            {
                var screen = UnityEngine.Object.FindAnyObjectByType<WeaponsScreenController>();
                if (screen) UnityEngine.Object.DestroyImmediate(screen.gameObject);
                SetService(nameof(AppServices.Economy), originalEconomy);
                SetService(nameof(AppServices.Inventory), originalInventory);
                SetService(nameof(AppServices.SaveService), originalSave);
                fixture.Delete();
            }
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
            Assert.That(title.sprite.texture.name, Is.EqualTo("navigation_compact"));
            float titleInset = header.Title.rectTransform.anchorMin.x * title.rectTransform.rect.width;
            Assert.That(titleInset, Is.EqualTo((name == "Profile Header" ? 25f : 88f)
                * title.rectTransform.rect.height / 98f).Within(1f));
            if (name == "Profile Header")
                Assert.That(title.GetComponentsInChildren<Image>().Any(image => image.sprite?.texture.name == "back_arrow"), Is.False);
            else
            {
                Assert.That(title.GetComponentsInChildren<Image>().Any(image => image.sprite?.texture.name == "back_arrow"), Is.True);
                var back = title.GetComponentInChildren<Button>().transform as RectTransform;
                Assert.That(back.rect.size, Is.EqualTo(title.rectTransform.rect.size), name);
                Assert.That(header.Title.raycastTarget, Is.False, name);
            }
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
            {
                var output = System.Environment.GetEnvironmentVariable("GAME_MENU_HEADER_CAPTURE_DIR")
                    ?? Path.Combine(Application.dataPath, "..", "output", "modular-menu-header-verification", "frames");
                CrewLoungeTests.Capture(name, output, canvas);
            }
        }

        private static void CaptureBridgeMoonCrossing()
        {
            var moon = Find("Small Blue Moon").GetComponent<Image>();
            var orbit = moon.GetComponentsInParent<MonoBehaviour>().Single(component => component.GetType().Name == "HomeBridgeOrbit");
            var type = orbit.GetType();
            const BindingFlags privateInstance = BindingFlags.NonPublic | BindingFlags.Instance;
            var start = type.GetField("_startedAt", privateInstance);
            var update = type.GetMethod("Update", privateInstance);
            var previous = start.GetValue(orbit);
            try
            {
                for (int x = 866; x <= 994; x += 8)
                {
                    var phase = (x - 738d) / 639d - .12d;
                    start.SetValue(orbit, Time.unscaledTimeAsDouble - 24d * phase);
                    update.Invoke(orbit, null);
                    if (x == 938) Assert.That(moon.color.a, Is.Zero);
                    if (x == 954) Assert.That(moon.color.a, Is.InRange(.2f, .8f));
                    if (x == 970) Assert.That(moon.color.a, Is.EqualTo(1f));
                    Capture($"orbit-{x:D4}");
                }
            }
            finally
            {
                start.SetValue(orbit, previous);
                update.Invoke(orbit, null);
            }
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
