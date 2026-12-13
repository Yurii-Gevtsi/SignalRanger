using System.Collections;
using System.Collections.Generic;
using System.IO;
using Game.App;
using Game.Data.Save;
using Game.Economy;
using Game.Infrastructure;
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
        public IEnumerator EachDoorRoutesItsEmblemSignAndWholeOpeningToTheSameShop()
        {
            MenuSceneController.EnsureCreated();
            try
            {
                yield return null;
                Click("Shop Button");
                yield return null;
                foreach (var (store, exemplar, points) in new[] {
                    ("Arena", "weapon.emp", new[] { new Vector2(338, 194), new(337, 280), new(119, 444), new(207, 409), new(479, 496), new(336, 594) }),
                    ("Core", "weapon.plasma-sword", new[] { new Vector2(924, 194), new(923, 280), new(715, 444), new(795, 420), new(1053, 490), new(924, 567) }),
                    ("Dungeon", "weapon.spider-mine", new[] { new Vector2(1518, 194), new(1518, 280), new(1725, 454), new(1370, 433), new(1648, 495), new(1501, 581) })
                })
                {
                    foreach (var point in points)
                        Assert.That(DoorAt(point)?.name, Is.EqualTo("Shop Door " + store), point.ToString());

                    var chosen = DoorAt(points[3]);
                    ExecuteEvents.Execute(chosen, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left },
                        ExecuteEvents.pointerClickHandler);
                    yield return null;
                    Assert.That(GameObject.Find("Trading Deck"), Is.Not.Null);
                    Assert.That(GameObject.Find("Shop Deck Header"), Is.Not.Null);
                    Assert.That(DoorAt(points[3]), Is.Null, "The modal intercepts input to the deck.");
                    Assert.That(GameObject.Find("Shop Item " + exemplar), Is.Not.Null, store);
                    Assert.That(GameObject.Find("Shop Title"), Is.Null);
                    var illustration = GameObject.Find("Shop Mode Artwork").GetComponent<Image>();
                    Assert.That(illustration.sprite.texture.name, Is.EqualTo("shop_panorama_" + store.ToLowerInvariant()));
                    var modal = (RectTransform)GameObject.Find("Shop Catalog Modal").transform;
                    Assert.That(modal.GetComponent<Image>().sprite.name, Is.EqualTo("shop_preview_mask"));
                    var modalRim = GameObject.Find("Shop Outer Rim").GetComponent<Image>();
                    Assert.That(modalRim.sprite.name, Is.EqualTo("shop_preview_rim"));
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
                    Assert.That(GameObject.Find("Shop Mode Panel").GetComponent<Image>(), Is.Null);
                    Assert.That(GameObject.Find("Item Description").GetComponent<TMP_Text>().alignment,
                        Is.EqualTo(TextAlignmentOptions.Center));
                    var descriptionPlate = (RectTransform)GameObject.Find("Description Plate").transform;
                    Assert.That(TopEdge(descriptionPlate), Is.EqualTo(TopEdge(GameObject.Find("Weapon Type All").transform)).Within(.01f));
                    var catalogLock = (RectTransform)GameObject.Find("Shop Item " + exemplar).transform.Find("Catalog Lock");
                    Assert.That(catalogLock.gameObject.activeSelf, Is.True);
                    Assert.That(catalogLock.anchorMin.x, Is.GreaterThan(.75f));
                    Assert.That(catalogLock.anchorMin.y, Is.GreaterThan(.75f));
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
                        Assert.That(GameObject.Find("Item Owned Plate"), Is.Not.Null);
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
                        Assert.That(stats.GetChild(0).GetComponent<Image>().sprite.name, Is.EqualTo("shop_stat_plate"));
                        Assert.That(GameObject.Find("Purchase Primary").GetComponent<Image>().sprite.name,
                            Is.EqualTo("shop_purchase_plate"));
                        var player = preview.GetComponentInChildren<VideoPlayer>();
                        Assert.That(player.isLooping, Is.True);
                        Assert.That(player.clip.length, Is.InRange(3d, 5d));
                        Assert.That(player.clip.height, Is.EqualTo(720));
                        Assert.That(GameObject.Find("Shop Tabs"), Is.Null);
                        float deadline = Time.realtimeSinceStartup + 8f;
                        while (player.time < 1.37d && Time.realtimeSinceStartup < deadline)
                            yield return null;
                        Assert.That(player.time, Is.GreaterThanOrEqualTo(1.37d), "The embedded video must play in the shop.");
                        Capture("details");
                        bool looped = false;
                        player.loopPointReached += OnLoop;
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
                        Assert.That(TopEdge(descriptionPlate), Is.EqualTo(TopEdge(GameObject.Find("Equipment Type -1").transform)).Within(.01f));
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

        private static GameObject DoorAt(Vector2 point)
        {
            Canvas.ForceUpdateCanvases();
            var art = (RectTransform)GameObject.Find("Trading Deck Background").transform;
            var rect = art.rect;
            var local = new Vector2(rect.xMin + point.x / 1846f * rect.width, rect.yMax - point.y / 852f * rect.height);
            var pointer = new PointerEventData(EventSystem.current) {
                position = RectTransformUtility.WorldToScreenPoint(null, art.TransformPoint(local))
            };
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, results);
            return results.Count > 0 && results[0].gameObject.name.StartsWith("Shop Door ")
                ? results[0].gameObject : null;
        }
    }
}
