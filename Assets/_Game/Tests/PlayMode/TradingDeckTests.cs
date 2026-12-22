using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Game.App;
using Game.Data.Save;
using Game.Economy;
using Game.Infrastructure;
using Game.Inventory;
using Game.Progression;
using Game.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Game.Tests.PlayMode
{
    public sealed class TradingDeckTests
    {
        [UnityTest]
        public IEnumerator AllStoresCarryArtifactsAndAdminPurchasesKeepRealBalances()
        {
            AppServices.Initialize();
            var previousSave = AppServices.SaveService;
            var previousEconomy = AppServices.Economy;
            var previousInventory = AppServices.Inventory;
            var saveProperty = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var economyProperty = typeof(AppServices).GetProperty(nameof(AppServices.Economy));
            var inventoryProperty = typeof(AppServices).GetProperty(nameof(AppServices.Inventory));
            var previousLevelOverride = Game.Data.Progression.CommanderProgressionTable.ForceMaxLevel;
            var fixture = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".json"));
            var save = fixture.LoadOrCreate().Data;
            save.settings.hasSelectedLanguage = true;
            save.settings.adminModeEnabled = true;
            save.inventory.portalGear.tokens = 0;
            fixture.Save(save);
            saveProperty.SetValue(null, fixture);
            economyProperty.SetValue(null, new EconomyService(save));
            inventoryProperty.SetValue(null, new InventoryService(save));
            Game.Data.Progression.CommanderProgressionTable.ForceMaxLevel = true;
            try
            {
                yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(Game.Core.GameSceneNames.Menu);
                yield return null;
                foreach (var name in new[] { "Daily Login Close", "Festive Reward Close", "Arsenal Back" })
                    if (GameObject.Find(name) != null) { Click(name); yield return null; }
                Click("Shop Button");
                yield return null;
                foreach (var store in new[] { "Core", "Arena", "Dungeon" })
                {
                    Click("Shop Door " + store);
                    yield return null;
                    Assert.That(GameObject.Find("Shop Arena Tokens Value").GetComponent<TMP_Text>().text, Is.EqualTo("100000"));
                    Assert.That(GameObject.Find("Shop Dark Matter Value").GetComponent<TMP_Text>().text, Is.EqualTo("100000"));
                    if (store == "Arena")
                    {
                        Click("Shop Item weapon.guardian-drone");
                        var primary = AssertSinglePaymentGeometry();
                        Assert.That(primary.transform.Find("Currency").GetComponent<Image>().sprite.texture.name, Is.EqualTo("arena_token"));
                        Capture("arena-buy");
                    }
                    Click("Shop Tab Equipment");
                    yield return null;
                    Assert.That(GameObject.Find("Empty Catalog"), Is.Null, store);
                    var itemId = PortalGearCatalog.Key(PortalGearCatalog.Current.sets[0].id, PortalGearCatalog.HeadSlot);
                    Click("Shop Item " + itemId);
                    AssertSinglePaymentGeometry();
                    Capture("gear-" + store.ToLowerInvariant());
                    if (store == "Dungeon")
                    {
                        Click("Purchase Primary");
                        Click("Shop Confirm Purchase");
                        Assert.That(save.inventory.portalGear.owned, Does.Contain(itemId));
                        Assert.That(save.inventory.portalGear.tokens, Is.Zero);
                        yield return null;
                        Capture("gear-purchased-dungeon");
                    }
                    Click("Back Button");
                    yield return null;
                }
                Click("Shop Deck Back");
            }
            finally
            {
                saveProperty.SetValue(null, previousSave);
                economyProperty.SetValue(null, previousEconomy);
                inventoryProperty.SetValue(null, previousInventory);
                Game.Data.Progression.CommanderProgressionTable.ForceMaxLevel = previousLevelOverride;
                fixture.Delete();
            }
        }

        private static Image AssertSinglePaymentGeometry()
        {
            var plate = GameObject.Find("Purchase Primary").GetComponent<Image>();
            Assert.That(plate.sprite, Is.SameAs(GlassUiStyle.Sprite(GlassUiStyle.PearlCatalogArt + "tab-selected", GlassUiStyle.PearlTabBorder)));
            Assert.That(plate.rectTransform.anchorMax.x - plate.rectTransform.anchorMin.x, Is.EqualTo(.34f).Within(.001f));
            Assert.That(plate.material.shader.name, Is.EqualTo("Game/UI/Shop Payment Plate"));
            Assert.That(plate.material.GetFloat("_Cool"), Is.EqualTo(1f));
            Assert.That(GameObject.Find("Purchase Secondary"), Is.Null);
            return plate;
        }

        [UnityTest]
        public IEnumerator TradingDeckKeepsArtworkFullBleedAndDoorsInTheSafeArea()
        {
            MenuSceneController.EnsureCreated();
            yield return null;
            foreach (string name in new[] { "Daily Login Close", "Rewards Back", "Arsenal Back" })
            {
                if (GameObject.Find(name) != null) Click(name);
                yield return null;
            }
            Click("Shop Button");
            yield return null;
            yield return null; // Measure after LateUpdate has applied the scaled canvas bounds.
            var shop = Object.FindAnyObjectByType<ShopScreenController>();
            try
            {
                var layout = typeof(ShopScreenController).GetMethod("LayoutTradingDeck", BindingFlags.Instance | BindingFlags.NonPublic);
                var deck = (RectTransform)GameObject.Find("Trading Deck").transform;
                var art = (RectTransform)GameObject.Find("Trading Deck Background").transform;
                var safe = (RectTransform)GameObject.Find("Trading Deck Safe Area").transform;
                var doorFrame = (RectTransform)GameObject.Find("Trading Deck Door Frame").transform;
                Assert.That(art.parent, Is.SameAs(deck));
                Assert.That(doorFrame.parent, Is.SameAs(safe));
                var baseline = art.rect.size;
                foreach (var (name, viewport) in new[]
                {
                    ("left-cutout", Rect.MinMaxRect(.065f, .035f, 1f, .97f)),
                    ("right-cutout", Rect.MinMaxRect(0f, .035f, .935f, .97f))
                })
                {
                    layout.Invoke(shop, new object[] { viewport });
                    Canvas.ForceUpdateCanvases();
                    Assert.That(art.rect.size, Is.EqualTo(baseline));
                    Assert.That(art.rect.width, Is.GreaterThanOrEqualTo(deck.rect.width - .01f));
                    Assert.That(art.rect.height, Is.GreaterThanOrEqualTo(deck.rect.height - .01f));
                    Assert.That(Vector3.Distance(art.position, doorFrame.position), Is.LessThan(.01f));
                    Assert.That(doorFrame.rect.size, Is.EqualTo(art.rect.size));

                    foreach (var (store, point) in new[]
                    {
                        ("Arena", new Vector2(337, 280)), ("Core", new Vector2(923, 280)), ("Dungeon", new Vector2(1518, 280))
                    })
                    {
                        var door = doorFrame.Find("Shop Door " + store);
                        AssertDoorPoint(door, point);
                        foreach (var child in new[] { "Door Title", "Door Emblem" })
                        {
                            var control = (RectTransform)door.Find(child);
                            var min = safe.InverseTransformPoint(control.TransformPoint(control.rect.min));
                            var max = safe.InverseTransformPoint(control.TransformPoint(control.rect.max));
                            Assert.That(min.x, Is.GreaterThanOrEqualTo(safe.rect.xMin - .01f));
                            Assert.That(min.y, Is.GreaterThanOrEqualTo(safe.rect.yMin - .01f));
                            Assert.That(max.x, Is.LessThanOrEqualTo(safe.rect.xMax + .01f));
                            Assert.That(max.y, Is.LessThanOrEqualTo(safe.rect.yMax + .01f));
                            AssertDoorControl(door, control);
                        }
                    }
                    var clip = safe.GetComponent<RectMask2D>();
                    var outside = RectTransformUtility.WorldToScreenPoint(null,
                        safe.TransformPoint(new Vector2(name == "left-cutout" ? safe.rect.xMin - 1f : safe.rect.xMax + 1f, 0f)));
                    Assert.That(clip.IsRaycastLocationValid(outside, null), Is.False);
                    Capture("full-bleed-" + name);
                }
            }
            finally
            {
                if (shop) Object.DestroyImmediate(shop.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator EachDoorRoutesItsEmblemSignAndWholeOpeningToTheSameShop()
        {
            AppServices.Initialize();
            var previousSave = AppServices.SaveService;
            var previousEconomy = AppServices.Economy;
            var previousInventory = AppServices.Inventory;
            var previousLevelOverride = Game.Data.Progression.CommanderProgressionTable.ForceMaxLevel;
            var fixture = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath,
                "deck-doors-" + System.Guid.NewGuid() + ".json"));
            var save = fixture.LoadOrCreate().Data;
            save.settings.hasSelectedLanguage = true;
            fixture.Save(save);
            try
            {
                typeof(AppServices).GetProperty(nameof(AppServices.SaveService)).SetValue(null, fixture);
                typeof(AppServices).GetProperty(nameof(AppServices.Inventory)).SetValue(null, new InventoryService(save));
                typeof(AppServices).GetProperty(nameof(AppServices.Economy)).SetValue(null, new EconomyService(save));
                Game.Data.Progression.CommanderProgressionTable.ForceMaxLevel = false;
                yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(Game.Core.GameSceneNames.Menu);
                yield return null;
                foreach (var back in new[] { "Daily Login Close", "Rewards Back", "Arsenal Back" })
                    if (GameObject.Find(back)) { Click(back); yield return null; }
                Click("Shop Button");
                yield return null;
                yield return null; // The CanvasScaler and deck cover layout need a complete frame.
                foreach (var (store, exemplar, points) in new[] {
                    ("Arena", "weapon.emp", new[] { new Vector2(338, 194), new(337, 280), new(119, 444), new(207, 409), new(479, 496), new(336, 594) }),
                    ("Core", "weapon.plasma-sword", new[] { new Vector2(924, 194), new(923, 280), new(715, 444), new(795, 420), new(1053, 490), new(924, 567) }),
                    ("Dungeon", "weapon.spider-mine", new[] { new Vector2(1518, 194), new(1518, 280), new(1725, 454), new(1370, 433), new(1648, 495), new(1501, 581) })
                })
                {
                    var door = GameObject.Find("Shop Door " + store).transform;
                    foreach (var point in points)
                        AssertDoorPoint(door, point);
                    AssertDoorControl(door, (RectTransform)door.Find("Door Title"));
                    AssertDoorControl(door, (RectTransform)door.Find("Door Emblem"));
                    var chosen = DoorAtScreen(RectTransformUtility.WorldToScreenPoint(null,
                        door.Find("Door Emblem").position));
                    var capture = System.Environment.GetEnvironmentVariable("GAME_SHOP_MODALS_CAPTURE_DIR");
                    if (!string.IsNullOrEmpty(capture))
                        CrewLoungeTests.Capture("door-" + store, capture, "Shop Canvas", Screen.width, Screen.height);
                    ExecuteEvents.Execute(chosen, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left },
                        ExecuteEvents.pointerClickHandler);
                    yield return null;
                    Assert.That(GameObject.Find("Trading Deck"), Is.Not.Null);
                    Assert.That(GameObject.Find("Shop Deck Header"), Is.Not.Null);
                    Assert.That(DoorAtScreen(RectTransformUtility.WorldToScreenPoint(null,
                        door.Find("Door Emblem").position)), Is.Null, "The modal intercepts input to the deck.");
                    Assert.That(GameObject.Find("Shop Item " + exemplar), Is.Not.Null, store);
                    Assert.That(GameObject.Find("Shop Title"), Is.Null);
                    var illustration = GameObject.Find("Shop Mode Artwork").GetComponent<Image>();
                    Assert.That(illustration.sprite.texture.name, Is.EqualTo("shop_panorama_" + store.ToLowerInvariant()));
                    var modal = (RectTransform)GameObject.Find("Shop Catalog Modal").transform;
                    Assert.That(modal.GetComponent<Image>().sprite.name, Is.EqualTo("shop_preview_mask"));
                    var modalRim = GameObject.Find("Shop Outer Rim").GetComponent<Image>();
                    Assert.That(modalRim.sprite.texture.name, Is.EqualTo("catalog-rim"));
                    Assert.That(modalRim.fillCenter, Is.False);
                    var safe = (RectTransform)modal.parent;
                    var headerTitle = GameObject.Find("Shop Deck Title").GetComponent<TMP_Text>().rectTransform;
                    Assert.That(modal.TransformPoint(modal.rect.max).y, Is.LessThan(headerTitle.TransformPoint(headerTitle.rect.min).y));
                    Assert.That(modal.offsetMin.y, Is.LessThan(-modal.offsetMax.y));
                    Assert.That(modal.rect.width, Is.GreaterThan(safe.rect.width * .94f));
                    foreach (var wallet in new[] { "Shop Deck Coins", "Shop Deck Crystals", "Shop Arena Tokens", "Shop Dark Matter" })
                        Assert.That(GameObject.Find(wallet).transform.Find("Plus"), Is.Not.Null);
                    var scroll = GameObject.Find("Shop Catalog").GetComponent<ScrollRect>();
                    var grid = scroll.content.GetComponent<GridLayoutGroup>();
                    float occupied = 4f * grid.cellSize.x + 3f * grid.spacing.x + grid.padding.horizontal;
                    Assert.That(occupied, Is.EqualTo(scroll.viewport.rect.width).Within(1f));
                    var sidebar = GameObject.Find("Shop Mode Panel").GetComponent<Image>();
                    Assert.That(sidebar.sprite.texture.name, Is.EqualTo("detail"));
                    Assert.That(GameObject.Find("Item Description").GetComponent<TMP_Text>().alignment,
                        Is.EqualTo(TextAlignmentOptions.TopLeft));
                    var descriptionPlate = (RectTransform)GameObject.Find("Description Plate").transform;
                    var filters = (RectTransform)GameObject.Find("Weapon Types").transform;
                    Assert.That(TopEdge(sidebar.transform), Is.EqualTo(filters.TransformPoint(filters.rect.min).y).Within(.01f));
                    Assert.That(TopEdge(descriptionPlate), Is.LessThan(TopEdge(sidebar.transform)));
                    var badge = (RectTransform)GameObject.Find("Shop Item " + exemplar).transform.Find("Catalog Level Badge");
                    Assert.That(badge.gameObject.activeInHierarchy, Is.True, exemplar);
                    Assert.That(badge.anchorMin.x, Is.GreaterThan(.70f));
                    Assert.That(badge.anchorMax.y, Is.LessThan(.30f));
                    var catalogLock = badge.Find("Catalog Lock").GetComponent<Image>();
                    Assert.That(catalogLock.sprite.texture.name, Is.EqualTo("planet-lock"));
                    Assert.That(badge.Find("Level").GetComponent<RectTransform>().anchorMax.x,
                        Is.LessThan(catalogLock.rectTransform.anchorMin.x));
                    Assert.That(GameObject.Find("Shop Tab Weapons").transform.Find("Tab Icon"), Is.Null);
                    Assert.That(GameObject.Find("Shop Tab Equipment").transform.Find("Tab Icon"), Is.Null);
                    Capture(store.ToLowerInvariant());
                    if (store == "Arena")
                    {
                        Click("Weapon Type Engineering");
                        Click("Shop Item weapon.force-field");
                        yield return null;
                        Capture("arena-engineering");
                    }
                    if (store == "Core")
                    {
                        Assert.That(GameObject.Find("Owned Check").GetComponent<Image>().sprite.texture.name, Is.EqualTo("check"));
                        Assert.That(GameObject.Find("Item Owned Plate"), Is.Null);
                        Assert.That(GameObject.Find("Purchase Primary"), Is.Null);
                        Click("Weapon Type Engineering");
                        Assert.That(GameObject.Find("Shop Item weapon.heal"), Is.Not.Null);
                        Assert.That(GameObject.Find("Shop Item weapon.plasma-sword"), Is.Null);
                        yield return null;
                        Capture("core-engineering");
                        Click("Shop Item weapon.teleport");
                        yield return null;
                        float shortHeight = descriptionPlate.rect.height;
                        Capture("description-short");
                        Click("Shop Item weapon.heal");
                        yield return null;
                        Assert.That(descriptionPlate.rect.height, Is.EqualTo(shortHeight).Within(.01f));
                        Capture("description-long");
                        Click("Weapon Type Combat");
                        Assert.That(GameObject.Find("Shop Item weapon.heal"), Is.Null);
                        Assert.That(GameObject.Find("Shop Item weapon.plasma-sword"), Is.Not.Null);
                        Click("Shop Item weapon.plasma-sword");
                        yield return null;
                        Assert.That(GameObject.Find("Shop Item Details"), Is.Not.Null);
                        var preview = GameObject.Find("Shop Weapon Preview");
                        Assert.That(preview, Is.Not.Null);
                        var mask = preview.GetComponentInChildren<Mask>();
                        Assert.That(mask.showMaskGraphic, Is.False);
                        Assert.That(mask.GetComponent<Image>().sprite.name, Is.EqualTo("shop_preview_mask"));
                        Assert.That(preview.GetComponentInChildren<AspectRatioFitter>().aspectMode,
                            Is.EqualTo(AspectRatioFitter.AspectMode.EnvelopeParent));
                        Assert.That(GameObject.Find("Shop Outer Rim").GetComponent<Image>(), Is.SameAs(modalRim));
                        var stats = GameObject.Find("Weapon Stats").transform;
                        Assert.That(stats.GetChild(0).GetComponent<Image>().sprite.texture.name, Is.EqualTo("stat-chip"));
                        Assert.That(GameObject.Find("Purchase Primary").GetComponent<Image>().sprite.texture.name,
                            Is.EqualTo("tab-selected"));
                        var player = preview.GetComponentInChildren<VideoPlayer>();
                        Assert.That(player.isLooping, Is.True);
                        Assert.That(player.clip.length, Is.InRange(3d, 5d));
                        Assert.That(player.clip.height, Is.EqualTo(720));
                        Assert.That(GameObject.Find("Shop Tabs"), Is.Null);
                        bool looped = false;
                        player.loopPointReached += OnLoop;
                        float deadline = Time.realtimeSinceStartup + 8f;
                        while (player.time < 1.37d && Time.realtimeSinceStartup < deadline)
                            yield return null;
                        Assert.That(player.time, Is.GreaterThanOrEqualTo(1.37d), "The embedded video must play in the shop.");
                        Capture("details");
                        while (!looped && Time.realtimeSinceStartup < deadline)
                            yield return null;
                        player.loopPointReached -= OnLoop;
                        Assert.That(looped, Is.True);
                        Click("Shop Details Close");
                        Assert.That(GameObject.Find("Shop Catalog"), Is.Not.Null);
                        Assert.That(GameObject.Find("Shop Outer Rim").GetComponent<Image>(), Is.SameAs(modalRim));
                        Assert.That(player.isPlaying, Is.False);

                        void OnLoop(VideoPlayer _) => looped = true;
                    }
                    if (store == "Dungeon")
                    {
                        Click("Weapon Type Engineering");
                        yield return null;
                        Capture("dungeon-engineering");
                        Click("Shop Tab Equipment");
                        Assert.That(GameObject.Find("Equipment Types").transform.childCount, Is.EqualTo(6));
                        Assert.That(GameObject.Find("Weapon Types"), Is.Null);
                        yield return null;
                        var equipment = (RectTransform)GameObject.Find("Equipment Types").transform;
                        Assert.That(TopEdge(sidebar.transform), Is.EqualTo(equipment.TransformPoint(equipment.rect.min).y).Within(.01f));
                        Capture("dungeon-artifacts");
                    }
                    Click("Back Button");
                    yield return null;
                    Assert.That(GameObject.Find("Trading Deck"), Is.Not.Null);
                }

                foreach (var point in new[] { new Vector2(615, 450), new(1235, 450), new(927, 680), new(134, 180) })
                    Assert.That(DoorAt(point), Is.Null, point.ToString());
            }
            finally
            {
                typeof(AppServices).GetProperty(nameof(AppServices.SaveService)).SetValue(null, previousSave);
                typeof(AppServices).GetProperty(nameof(AppServices.Inventory)).SetValue(null, previousInventory);
                typeof(AppServices).GetProperty(nameof(AppServices.Economy)).SetValue(null, previousEconomy);
                Game.Data.Progression.CommanderProgressionTable.ForceMaxLevel = previousLevelOverride;
                fixture.Delete();
                var shop = Object.FindAnyObjectByType<ShopScreenController>();
                if (shop != null) Object.DestroyImmediate(shop.gameObject);
                var menu = Object.FindAnyObjectByType<MenuSceneController>();
                if (menu != null) Object.DestroyImmediate(menu.gameObject);
                foreach (var name in new[] { "Menu Canvas", "Menu Camera", "Menu EventSystem" })
                {
                    var obj = GameObject.Find(name);
                    if (obj != null) Object.DestroyImmediate(obj);
                }
            }
        }

        [UnityTest]
        public IEnumerator ShopAdCreditsTheOriginatingWalletOnceAndHonorsTheSavedLimit()
        {
            AppServices.Initialize();
            var oldSave = AppServices.SaveService;
            var oldEconomy = AppServices.Economy;
            var oldProgress = AppServices.ActivityProgress;
            var oldPolicy = AppServices.RewardedAdsPolicy;
            var oldAds = AppServices.Ads;
            var file = Path.Combine(Application.temporaryCachePath, $"shop-ad-{System.Guid.NewGuid():N}.json");
            var save = new JsonFileSaveService(file);
            save.LoadOrCreate();
            var data = save.Current;
            var ads = new TestAds();
            try
            {
                SetService(nameof(AppServices.SaveService), save);
                SetService(nameof(AppServices.Economy), new EconomyService(data));
                SetService(nameof(AppServices.ActivityProgress), new ActivityProgressService(data));
                SetService(nameof(AppServices.RewardedAdsPolicy), new RewardedAdPolicy(System.DateTime.UtcNow));
                AppServices.AttachAdsService(ads);
                ShopScreenController.Open(null);
                yield return null;

                foreach (var (store, amount, readBalance) in new (string, int, System.Func<int>)[]
                {
                    ("Core", 100, () => data.economy.softCurrency),
                    ("Arena", 10, () => data.economy.arenaGlory),
                    ("Dungeon", 20, () => data.economy.dungeonDarkMatter)
                })
                {
                    Click("Shop Door " + store);
                    yield return null;
                    var icon = GameObject.Find("Shop Ad Currency").GetComponent<Image>();
                    string walletName = store switch
                    {
                        "Arena" => "Shop Arena Tokens",
                        "Dungeon" => "Shop Dark Matter",
                        _ => "Shop Deck Coins"
                    };
                    var wallet = GameObject.Find(walletName).transform;
                    var walletIcon = wallet.Find("Currency Icon").GetComponent<Image>().sprite;
                    Assert.That(icon.sprite.texture, Is.SameAs(walletIcon.texture));
                    Assert.That(icon.sprite.rect, Is.EqualTo(walletIcon.rect));
                    Assert.That(GameObject.Find("Shop Ad Amount").GetComponent<TMP_Text>().text, Is.EqualTo("+" + amount));
                    var before = readBalance();
                    var tokensBefore = data.inventory.portalGear.tokens;
                    Click("Shop Watch Ad");
                    Assert.That(readBalance(), Is.EqualTo(before));
                    var placement = ads.LastPlacement;
                    Assert.That(placement, Does.StartWith("reward.shop."));
                    if (store == "Arena")
                    {
                        Click("Back Button");
                        Click("Shop Door Core");
                    }

                    ads.Complete(placement);
                    ads.Complete(placement);
                    Assert.That(readBalance(), Is.EqualTo(before + amount));
                    Assert.That(data.inventory.portalGear.tokens, Is.EqualTo(tokensBefore));
                    if (store != "Arena")
                        Assert.That(GameObject.Find(walletName + " Value").GetComponent<TMP_Text>().text,
                            Is.EqualTo((before + amount).ToString()));
                    Click("Back Button");
                }

                Click("Shop Door Dungeon");
                ads.Ready = false;
                var lastPlacement = ads.LastPlacement;
                Click("Shop Watch Ad");
                Assert.That(ads.LastPlacement, Is.EqualTo(lastPlacement));
                Assert.That(GameObject.Find("Resource Info Description").GetComponent<TMP_Text>().text,
                    Is.EqualTo(AppServices.Localization.Translate("shop.adUnavailable")));
                Click("Resource Info Close");
                data.activity.rewardedAdCompletions = RewardedAdPolicy.MaxRewardedCompletionsPerUtcDay;
                ads.Ready = true;
                Click("Shop Watch Ad");
                Assert.That(ads.LastPlacement, Is.EqualTo(lastPlacement));
                Assert.That(GameObject.Find("Resource Info Description").GetComponent<TMP_Text>().text,
                    Is.EqualTo(AppServices.Localization.Translate("shop.adDailyLimit")));

                var reloaded = new JsonFileSaveService(file);
                reloaded.LoadOrCreate();
                Assert.That(reloaded.Current.economy.dungeonDarkMatter, Is.EqualTo(data.economy.dungeonDarkMatter));
                Assert.That(reloaded.Current.activity.rewardedAdCompletions, Is.EqualTo(3));
            }
            finally
            {
                var shop = Object.FindAnyObjectByType<ShopScreenController>();
                if (shop != null) Object.DestroyImmediate(shop.gameObject);
                AppServices.AttachAdsService(oldAds);
                SetService(nameof(AppServices.SaveService), oldSave);
                SetService(nameof(AppServices.Economy), oldEconomy);
                SetService(nameof(AppServices.ActivityProgress), oldProgress);
                SetService(nameof(AppServices.RewardedAdsPolicy), oldPolicy);
            }
        }

        private static void SetService(string name, object value) =>
            typeof(AppServices).GetProperty(name).SetValue(null, value);

        private sealed class TestAds : IAdsService
        {
            public event System.Action<string> RewardedAdCompleted;
            public string LastPlacement { get; private set; }
            public bool Ready { get; set; } = true;
            public bool IsRewardedAdReady(string placementId) => Ready;
            public void ShowRewardedAd(string placementId) => LastPlacement = placementId;
            public void ShowInterstitial(string placementId) { }
            public void Complete(string placementId) => RewardedAdCompleted?.Invoke(placementId);
        }

        private static void Click(string name) => GameObject.Find(name).GetComponent<Button>().onClick.Invoke();

        private static float TopEdge(Transform transform)
        {
            var rect = (RectTransform)transform;
            return rect.TransformPoint(rect.rect.max).y;
        }

        private static void Capture(string name)
        {
            var directory = System.Environment.GetEnvironmentVariable("GAME_SHOP_MODALS_CAPTURE_DIR");
            if (!string.IsNullOrEmpty(directory))
                CrewLoungeTests.Capture(name, directory, "Shop Canvas");
        }

        private static void AssertDoorControl(Transform door, RectTransform control)
        {
            var center = RectTransformUtility.WorldToScreenPoint(null, control.TransformPoint(control.rect.center));
            Assert.That(DoorAtScreen(center), Is.SameAs(door.gameObject), door.name + " / " + control.name);
        }

        private static void AssertDoorPoint(Transform door, Vector2 point)
        {
            var screen = DeckPoint(point);
            var safe = (RectTransform)door.parent.parent;
            // A cover-scaled illustration can extend beyond the viewport on tablets.
            var filter = (ICanvasRaycastFilter)door.GetComponent("ShopDoorHitArea");
            Assert.That(filter.IsRaycastLocationValid(screen, null), Is.True, point.ToString());
            var expected = RectTransformUtility.RectangleContainsScreenPoint(safe, screen) ? door.gameObject : null;
            Assert.That(DoorAtScreen(screen), Is.SameAs(expected), point.ToString());
        }

        private static GameObject DoorAt(Vector2 point) => DoorAtScreen(DeckPoint(point));

        private static Vector2 DeckPoint(Vector2 point)
        {
            Canvas.ForceUpdateCanvases();
            var art = (RectTransform)GameObject.Find("Trading Deck Background").transform;
            var rect = art.rect;
            var local = new Vector2(rect.xMin + point.x / 1846f * rect.width, rect.yMax - point.y / 852f * rect.height);
            return RectTransformUtility.WorldToScreenPoint(null, art.TransformPoint(local));
        }

        private static GameObject DoorAtScreen(Vector2 screen)
        {
            var pointer = new PointerEventData(EventSystem.current) { position = screen };
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, results);
            return results.Count > 0 && results[0].gameObject.name.StartsWith("Shop Door ")
                ? results[0].gameObject : null;
        }
    }
}
