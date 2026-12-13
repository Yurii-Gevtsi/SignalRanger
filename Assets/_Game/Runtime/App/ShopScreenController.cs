using System;
using System.Collections.Generic;
using System.Linq;
using Game.App.Dungeon;
using Game.Core.Localization;
using Game.Data.Progression;
using Game.Data.Save;
using Game.Gameplay.Battle.Weapons;
using Game.Economy;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Game.App
{
    public sealed partial class ShopScreenController : MonoBehaviour
    {
        private const string ShopResourceRoot = "UI/Shop/";
        private const string ShopChromeRoot = "UI/Generated/Shop/";
        private const float CatalogFiltersTop = .975f;
        private const string WeaponResourceRoot = "UI/Weapons/";
        private const string ShopStatIconsResource = "UI/Menu/Architect/icons";
        private const int Columns = 4;
        private const int VisibleRows = 3;
        private const float Gap = 18f;
        private static readonly Color TextShadowColor = new(.02f, .03f, .05f, .9f);
        private static readonly Vector2 Center = Vector2.one * .5f;
        private static readonly string[] WeaponFilterKeys = { "shop.filterAll", "shop.filterEngineering", "shop.filterCombat" };

        private enum Store { Core, Arena, Dungeon }
        private enum Currency { Coins, Crystals, Glory, Trophies, DarkMatter, DungeonTokens }
        private enum WeaponCategory { All, Engineering, Combat }

        private readonly struct Price
        {
            public Price(Currency currency, int amount) => (Currency, Amount) = (currency, amount);
            public Currency Currency { get; }
            public int Amount { get; }
        }

        private sealed class Offer
        {
            public Store Source;
            public WeaponDefinition Weapon;
            public WeaponProgressionDefinition Progression;
            public Sprite Art;
            public Sprite CatalogArt;
            public string Name;
            public PortalGearSet Gear;
            public int Slot;
            public Price Primary;
            public Price Secondary;

            public bool Owned => Gear != null
                ? Save.inventory.portalGear.Owns(Gear.id, Slot)
                : AppServices.Inventory.IsWeaponUnlocked(Weapon.WeaponId);
            public int RequiredLevel => Progression?.RequiredCommanderLevel ?? 1;
        }

        private readonly struct PaymentButton
        {
            public PaymentButton(Button button, Image icon, TMP_Text label, TMP_Text caption, Image lockIcon)
                => (Button, Icon, Label, Caption, LockIcon) = (button, icon, label, caption, lockIcon);
            public Button Button { get; }
            public Image Icon { get; }
            public TMP_Text Label { get; }
            public TMP_Text Caption { get; }
            public Image LockIcon { get; }
        }

        private readonly Dictionary<string, Sprite> _sprites = new();
        private readonly List<Offer> _offers = new();
        private readonly List<(Offer Offer, RectTransform Status)> _cards = new();
        private readonly Image[] _tabs = new Image[2];
        private readonly Image[] _filters = new Image[EquipmentCategories.DisplayOrder.Length + 1];
        private readonly Image[] _weaponFilters = new Image[3];
        private Sprite _whiteSprite;
        private Sprite _roundedBarSprite;
        private WeaponDefinition[] _weapons;
        private IEconomyService _economy;
        private Action _onClosed;
        private RectTransform _safeBounds;
        private RectTransform _catalogFrame;
        private Image _adRewardIcon;
        private TMP_Text _adRewardAmount;
        private TMP_Text _watchAdLabel;
        private RectTransform _filterStrip;
        private RectTransform _weaponFilterStrip;
        private Image _storeArtwork;
        private RectTransform _catalogColumn;
        private ScrollRect _scroll;
        private GridLayoutGroup _grid;
        private TMP_Text _empty;
        private ResourceInfoPopupController _resourceInfoPopup;
        private RectTransform _detailPanel;
        private RectTransform _previewPanel;
        private TMP_Text _backToCatalogLabel;
        private VideoPlayer _videoPlayer;
        private RenderTexture _videoTarget;
        private TMP_Text _description;
        private TMP_Text _detailStatus;
        private RectTransform _statsSection;
        private ShopStatRow[] _ownedStats;
        private RectTransform _actions;
        private PaymentButton _primaryButton;
        private PaymentButton _secondaryButton;
        private GameObject _purchaseConfirmationRoot;
        private TMP_Text _purchaseConfirmationTitle;
        private PaymentButton _confirmButton;
        private Offer _selected;
        private Price _pending;
        private Store _store;
        private bool _directDungeonEntry;
        private RectTransform _screen;
        private RectTransform _deck;
        private RectTransform _catalog;
        private WeaponCategory _weaponCategory;
        private int _gearFilter = -1;
        private Rect _safeArea;
        private Vector2 _screenSize;
        private Vector2 _shopCanvasSize;
        private Vector2 _viewportSize;
        private bool _buying;

        private static SaveData Save => AppServices.SaveService.Current;

        private void OnEnable() => Canvas.preWillRenderCanvases += RefreshGridLayout;
        private void OnDisable() => Canvas.preWillRenderCanvases -= RefreshGridLayout;

        private sealed class ShopStatRow
        {
            public TMP_Text Label;
            public TMP_Text Value;
        }

        public static void Open(Action onClosed) => Open(onClosed, directDungeonEntry: false);

        internal static void OpenDungeonShop(Action onClosed) => Open(onClosed, directDungeonEntry: true);

        private static void Open(Action onClosed, bool directDungeonEntry)
        {
            if (FindAnyObjectByType<ShopScreenController>() != null)
            {
                return;
            }

            var root = new GameObject("Shop Screen");
            root.SetActive(false);
            var shop = root.AddComponent<ShopScreenController>();
            shop._onClosed = onClosed;
            shop._directDungeonEntry = directDungeonEntry;
            root.SetActive(true);
        }

        private void Awake()
        {
            _whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), Center, 1f);
            _economy = AppServices.Economy;
            Build();
            if (!_directDungeonEntry)
                BuildTradingDeck();
            BuildShopHeader();
            if (_directDungeonEntry)
                OpenCatalog(Store.Dungeon);
            _economy.BalanceChanged += RefreshWallet;
            AppServices.ShopAdRewardGranted += RefreshWallet;
            if (AppServices.Localization != null)
                AppServices.Localization.LanguageChanged += RefreshShopLanguage;
        }

        private void OnDestroy()
        {
            if (_economy != null)
                _economy.BalanceChanged -= RefreshWallet;
            AppServices.ShopAdRewardGranted -= RefreshWallet;
            if (AppServices.Localization != null)
                AppServices.Localization.LanguageChanged -= RefreshShopLanguage;
            if (_weapons != null)
                foreach (var weapon in _weapons)
                    Destroy(weapon);
            foreach (var sprite in _sprites.Values)
                Destroy(sprite);
            if (_roundedBarSprite != null)
            {
                Destroy(_roundedBarSprite.texture);
                Destroy(_roundedBarSprite);
            }
            Destroy(_whiteSprite);
            if (_videoTarget != null)
            {
                _videoTarget.Release();
                Destroy(_videoTarget);
            }
        }

        [Serializable] private sealed class CatalogCrop
        {
            public string name;
            public float x, y, width, height;
            public Rect Bounds => new Rect(x, y, width, height);
        }
        [Serializable] private sealed class CatalogCrops { public CatalogCrop[] entries; }

        private Sprite CatalogSprite(Sprite source, Dictionary<string, Rect> crops)
        {
            if (!source || !crops.TryGetValue(source.texture.name, out var bounds)) return source;
            var texture = source.texture;
            var key = "Catalog/" + texture.name;
            if (_sprites.TryGetValue(key, out var cached)) return cached;
            var rect = Rect.MinMaxRect(Mathf.Round(bounds.xMin * texture.width), Mathf.Round(bounds.yMin * texture.height),
                Mathf.Round(bounds.xMax * texture.width), Mathf.Round(bounds.yMax * texture.height));
            var sprite = Sprite.Create(texture, rect, Center, 100f);
            _sprites.Add(key, sprite);
            return sprite;
        }

        private void BuildOffers()
        {
            var crops = new Dictionary<string, Rect>();
            var framing = Resources.Load<TextAsset>("UI/Shop/catalog_art_bounds");
            if (framing)
                foreach (var crop in JsonUtility.FromJson<CatalogCrops>(framing.text).entries)
                    crops[crop.name] = crop.Bounds;
            _weapons = PrototypeWeaponLibrary.CreateAll();
            foreach (var progression in WeaponProgressionCatalog.All)
            {
                var source = WeaponCatalogAvailability.GetSource(progression.WeaponId);
                var store = source switch
                {
                    WeaponAcquisitionSource.ArenaShop => Store.Arena,
                    WeaponAcquisitionSource.DungeonShop => Store.Dungeon,
                    _ => Store.Core
                };
                bool ownedStarter = source == WeaponAcquisitionSource.Starter && AppServices.Inventory.IsWeaponUnlocked(progression.WeaponId);
                if (source != WeaponAcquisitionSource.CoreShop && store == Store.Core && !ownedStarter && !AppServices.IsAdminModeEnabled)
                    continue;

                var weapon = Array.Find(_weapons, entry => entry != null && entry.WeaponId == progression.WeaponId);
                if (weapon == null)
                    continue;

                var progress = Save.inventory.weaponProgress.Find(entry => entry.weaponId == weapon.WeaponId);
                var art = WeaponEvolutionIconResolver.ResolveCurrentIconResource(weapon.IconId, progression, progress);
                var sprite = LoadSprite(art == "ion_shotgun" || art == "UI/Weapons/ion_shotgun" ? "UI/Generated/ion_catalog" : art, true);
                _offers.Add(new Offer
                {
                    Source = store,
                    Weapon = weapon,
                    Progression = progression,
                    Name = WeaponDisplayNames.Get(weapon.WeaponId),
                    Art = sprite,
                    CatalogArt = CatalogSprite(sprite, crops),
                    Primary = store switch
                    {
                        Store.Arena => new Price(Currency.Glory, progression.ModeShopPrice),
                        Store.Dungeon => new Price(Currency.DungeonTokens, progression.ModeShopPrice),
                        _ => new Price(Currency.Coins, progression.CreditPrice)
                    },
                    Secondary = store switch
                    {
                        Store.Arena => new Price(Currency.Trophies, progression.ModeShopAlternatePrice),
                        Store.Dungeon => new Price(Currency.DarkMatter, progression.ModeShopAlternatePrice),
                        _ => new Price(Currency.Crystals, progression.PremiumPrice)
                    }
                });
            }

            foreach (var set in PortalGearCatalog.Current.sets)
            foreach (var (slot, _, _, _) in EquipmentCategories.DisplayOrder)
                _offers.Add(new Offer
                {
                    Source = Store.Dungeon,
                    Gear = set,
                    Slot = slot,
                    Name = Text(PortalGearCatalog.NameKey(set.id, slot)),
                    Art = PortalGearArt.Icon(PortalGearCatalog.Key(set.id, slot)),
                    Primary = new Price(Currency.DungeonTokens, set.Price(slot))
                });
        }

        private void Build()
        {
            var canvasObject = new GameObject("Shop Canvas");
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 130;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            canvasObject.AddComponent<GraphicRaycaster>();

            _screen = (RectTransform)canvasObject.transform;
            MenuScreenInputShield.Create(_screen, "Shop Input Shield");
        }

        private void OpenCatalog(Store store)
        {
            _store = store;
            _gearFilter = -1;
            _weaponCategory = WeaponCategory.All;
            if (_catalog == null)
            {
                _roundedBarSprite = CreateRoundedRectSprite();
                BuildOffers();
                BuildCatalog();
            }
            _catalog.gameObject.SetActive(true);
            _deckHeader.SetShopSection(Text(StoreKey(store)));
            HidePurchaseConfirmation();
            CloseDetails();
            var mode = store switch
            {
                Store.Arena => "arena",
                Store.Dungeon => "dungeon",
                _ => "core"
            };
            _storeArtwork.sprite = LoadSprite("UI/Generated/Shop/shop_panorama_" + mode, false)
                ?? LoadSprite("UI/Generated/Shop/shop_scene_" + mode, false);
            SelectCategory(false);
        }

        private void BuildCatalog()
        {
            var root = _catalog = Area("Shop Catalog Page", _screen, 0f, 0f, 1f, 1f);
            root.SetSiblingIndex(_deckHeader.transform.GetSiblingIndex());
            var shade = MenuScreenInputShield.Create(root, "Catalog Shade");
            shade.GetComponent<Image>().color = new Color(.015f, .028f, .06f, .29f);
            _safeBounds = CreateRect("Shop Safe Area", root, Vector2.zero, Vector2.one, Center, Vector2.zero, Vector2.zero);
            _catalogFrame = Area("Shop Catalog Modal", _safeBounds, 0f, 0f, 1f, 1f);
            ShopChrome(_catalogFrame, "shop_preview_mask", 40f, .76f).color = new Color32(4, 20, 40, 255);
            var artMask = Area("Shop Panorama Mask", _catalogFrame, .002f, .004f, .998f, .996f);
            ShopChrome(artMask, "shop_preview_mask", 40f, .76f);
            artMask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            _storeArtwork = Picture("Shop Mode Artwork", artMask, Vector2.zero, Vector2.one, _whiteSprite, false);
            _catalogColumn = Area("Shop Catalog Column", _catalogFrame, .011f, .032f, .649f, CatalogFiltersTop);
            var cards = Area("Shop Product Grid", _catalogColumn, .066f, 0f, 1f, 1f);
            BuildTabs(_catalogColumn);
            BuildGrid(cards);
            BuildPreview(_catalogFrame);
            var sidebar = Area("Shop Mode Panel", _catalogFrame, .665f, .033f, .986f, .922f);
            BuildAdRewardRow(sidebar);
            BuildDetails(sidebar);
            var rim = ShopChrome(Area("Shop Outer Rim", _catalogFrame, 0f, 0f, 1f, 1f), "shop_preview_rim", 40f, .76f);
            rim.fillCenter = false;
            CloseButton("Back Button", _catalogFrame, BackFromCatalog);

            _resourceInfoPopup = ResourceInfoPopupController.Create(root);
            BuildPurchaseConfirmation(root);
            UpdateSafeArea();
        }

        private Image FrameSurface(RectTransform rect, Color color, float scale)
        {
            var image = Picture(rect, _roundedBarSprite, false);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = scale;
            image.color = color;
            return image;
        }

        private Image ShopChrome(RectTransform rect, string name, float border, float scale = 1f)
        {
            if (!_sprites.TryGetValue(name, out var sprite))
            {
                var texture = Resources.Load<Texture2D>(ShopChromeRoot + name);
                if (texture != null)
                {
                    sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), Center,
                        100f, 0, SpriteMeshType.FullRect, Vector4.one * border);
                    sprite.name = name;
                    _sprites.Add(name, sprite);
                }
            }

            var image = Picture(rect, sprite ?? _roundedBarSprite, false);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = scale;
            return image;
        }

        private Currency RewardCurrency => AdCurrency switch
        {
            AppServices.ShopAdCurrency.ArenaTokens => Currency.Glory,
            AppServices.ShopAdCurrency.DungeonDarkMatter => Currency.DarkMatter,
            _ => Currency.Coins
        };

        private AppServices.ShopAdCurrency AdCurrency => _store switch
        {
            Store.Arena => AppServices.ShopAdCurrency.ArenaTokens,
            Store.Dungeon => AppServices.ShopAdCurrency.DungeonDarkMatter,
            _ => AppServices.ShopAdCurrency.Coins
        };

        private void BuildAdRewardRow(RectTransform sidebar)
        {
            var row = Area("Shop Ad Reward Row", sidebar, .024f, .022f, .976f, .124f);
            ShopChrome(row, "shop_ad_banner", 24f, .92f);
            _adRewardIcon = Picture("Shop Ad Currency", row, new Vector2(.05f, .15f), new Vector2(.155f, .85f), _whiteSprite);
            _adRewardAmount = Label("Shop Ad Amount", row, .17f, .08f, .38f, .92f, 37, string.Empty,
                GameTextRole.CurrencyGold, TextAlignmentOptions.MidlineLeft);
            var hitArea = CreatePanel("Shop Watch Ad", row, new Vector2(.395f, 0f), Vector2.one,
                Center, Vector2.zero, Vector2.zero, Color.clear);
            var watchButton = BindButton(hitArea, WatchRewardedAd);
            watchButton.targetGraphic = Picture("Video Icon", hitArea.transform,
                new Vector2(.068f, .13f), new Vector2(.255f, .87f),
                LoadSprite(ShopChromeRoot + "shop_ad_video", false));
            _watchAdLabel = Label("Shop Watch Ad Label", hitArea.transform, .277f, .10f, .935f, .90f, 30, Text("shop.watchVideo"),
                GameTextRole.Button);
            _watchAdLabel.textWrappingMode = TextWrappingModes.NoWrap;
        }

        private void WatchRewardedAd()
        {
            var status = AppServices.ShowShopAd(AdCurrency);
            if (status == AppServices.ShopAdStatus.Started)
                return;

            _resourceInfoPopup.ShowMessage(Text("shop.watchAd"),
                Text(status == AppServices.ShopAdStatus.DailyLimit ? "shop.adDailyLimit" : "shop.adUnavailable"));
        }

        private void RefreshWallet()
        {
            if (_arenaBalance != null)
                _arenaBalance.text = Balance(Currency.Glory).ToString();
            if (_matterBalance != null)
                _matterBalance.text = Balance(Currency.DarkMatter).ToString();
            if (_catalog == null)
                return;
            var rewardCurrency = RewardCurrency;
            _adRewardIcon.sprite = CurrencyIcon(rewardCurrency);
            _adRewardAmount.color = PriceColor(rewardCurrency);
            _adRewardAmount.text = AppServices.ShopAdAmount(AdCurrency).ToString("'+'0");
        }

        private void BuildTabs(RectTransform column)
        {
            var bar = Area("Shop Tabs", column, 0f, 0f, .06f, .868f);
            _tabs[0] = BuildTab("Shop Tab Weapons", bar, .51f, 1f, "shop.weapons", () => SelectCategory(false));
            _tabs[1] = BuildTab("Shop Tab Equipment", bar, 0f, .49f, "shop.artifacts", () => SelectCategory(true));

            _weaponFilterStrip = Area("Weapon Types", column, .023f, .884f, 1f, 1f);
            var allIcon = CropSprite(ShopChromeRoot + "filter_all", new Rect(.23f, .24f, .54f, .53f));
            var combatIcon = CropSprite("UI/Weapons/impulse", new Rect(.234f, .367f, .544f, .526f));
            var engineeringIcon = CropSprite("UI/Weapons/titanium_barrier", new Rect(.28f, .03f, .44f, .94f));
            var weaponIcons = new[] { allIcon, engineeringIcon, combatIcon };
            for (int index = 0; index < _weaponFilters.Length; index++)
            {
                var category = (WeaponCategory)index;
                var rect = Area("Weapon Type " + category, _weaponFilterStrip,
                    index / 3f + .008f, .07f, (index + 1) / 3f - .008f, 1f);
                var frame = ShopChrome(rect, "shop_filter_plate", 26f, 1.10f);
                BindButton(frame, () =>
                {
                    _weaponCategory = category;
                    SelectCategory(false);
                });
                float labelStart = category == WeaponCategory.All ? .46f : .38f;
                Picture("Filter Icon", rect, new Vector2(labelStart - .235f, .15f),
                    new Vector2(labelStart - .026f, .85f), weaponIcons[index]);
                var label = Label("Filter Label", rect, labelStart, .09f, .94f, .91f, 31, Text(WeaponFilterKeys[index]),
                    GameTextRole.Button, TextAlignmentOptions.MidlineLeft);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                _weaponFilters[index] = frame;
            }

            _filterStrip = Area("Equipment Types", column, .023f, .884f, 1f, 1f);
            for (var index = 0; index < _filters.Length; index++)
            {
                int slot = index == 0 ? -1 : EquipmentCategories.DisplayOrder[index - 1].Slot;
                var icon = index == 0 ? allIcon :
                    LoadSprite(EquipmentCategories.IconResource(EquipmentCategories.DisplayOrder[index - 1].Icon), false);
                _filters[index] = BuildFilter("Equipment Type " + slot, _filterStrip, index, _filters.Length, icon, () =>
                {
                    _gearFilter = slot;
                    SelectCategory(true);
                });
            }
        }

        private Image BuildFilter(string name, Transform parent, int index, int count, Sprite icon, Action click)
        {
            float x = (index - (count - 1) * .5f) * 88f;
            var topCenter = new Vector2(.5f, 1f);
            var rect = CreateRect(name, parent, topCenter, topCenter, topCenter, Vector2.one * 70f, new Vector2(x, 0f));
            var image = ShopChrome(rect, "shop_filter_plate", 26f, 1.25f);
            BindButton(image, click);
            Picture("Filter Icon", rect, Vector2.one * .16f, Vector2.one * .84f, icon);
            return image;
        }

        private Image BuildTab(string name, RectTransform parent, float bottom, float top, string key, Action click)
        {
            var rect = Area(name, parent, 0f, bottom, 1f, top);
            var image = ShopChrome(rect, "shop_vertical_tab", 24f, .90f);
            BindButton(image, click);
            var label = Label("Tab Label", rect, .5f, .5f, .5f, .5f, 34, Text(key), GameTextRole.Button);
            // The label's width becomes its vertical extent after rotation.
            label.rectTransform.sizeDelta = new Vector2(230f, 48f);
            label.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return image;
        }

        private static string StoreKey(Store store) => store switch
        {
            Store.Core => "shop.core",
            Store.Arena => "mode.arena",
            Store.Dungeon => "shop.dungeon",
            _ => throw new ArgumentOutOfRangeException(nameof(store))
        };

        private void BuildGrid(Transform column)
        {
            var viewport = Area("Shop Catalog", column, 0f, 0f, 1f, .868f);
            var surface = viewport.gameObject.AddComponent<Image>();
            surface.color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            _scroll = viewport.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = viewport;
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 84f;
            var content = CreateRect("Catalog Cards", viewport, new Vector2(0f, 1f), Vector2.one, new Vector2(.5f, 1f),
                Vector2.zero, Vector2.zero);
            _scroll.content = content;
            _grid = content.gameObject.AddComponent<GridLayoutGroup>();
            _grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            _grid.constraintCount = Columns;
            _grid.spacing = new Vector2(Gap, Gap);
            _grid.padding = new RectOffset(4, 4, 4, 4);
            _empty = Label("Empty Catalog", viewport, .12f, .66f, .88f, .84f, 36, Text("portalInventory.empty"), GameTextRole.Body);
        }

        private void SelectCategory(bool showArtifacts)
        {
            for (var i = 0; i < _tabs.Length; i++)
                RenderTab(_tabs[i], showArtifacts == (i == 1));
            for (var i = 0; i < _filters.Length; i++)
                RenderFilter(_filters[i], _gearFilter == (i == 0 ? -1 : EquipmentCategories.DisplayOrder[i - 1].Slot));
            for (var i = 0; i < _weaponFilters.Length; i++)
                RenderFilter(_weaponFilters[i], (int)_weaponCategory == i);

            _filterStrip.gameObject.SetActive(showArtifacts);
            _weaponFilterStrip.gameObject.SetActive(!showArtifacts);
            foreach (var card in _cards)
            {
                var cardObject = card.Status.parent.gameObject;
                cardObject.SetActive(false);
                Destroy(cardObject);
            }

            _cards.Clear();
            foreach (var offer in _offers)
                if (offer.Source == _store && (showArtifacts
                    ? offer.Gear != null && (_gearFilter < 0 || offer.Slot == _gearFilter)
                    : offer.Weapon != null && MatchesWeaponCategory(offer.Weapon)))
                    BuildCard(offer);

            _empty.gameObject.SetActive(_cards.Count == 0);
            _selected = _cards.Count > 0 ? _cards[0].Offer : null;
            _detailPanel.gameObject.SetActive(_selected != null);
            if (_selected != null)
                ShowDetails(_selected);
            Canvas.ForceUpdateCanvases();
            LayoutGrid();
            _scroll.StopMovement();
            _scroll.content.anchoredPosition = Vector2.zero;
            RefreshWallet();
        }

        private bool MatchesWeaponCategory(WeaponDefinition weapon)
        {
            if (_weaponCategory == WeaponCategory.All)
                return true;

            // Repair tools store their healing strength in the same field as weapon damage.
            bool dealsDamage = weapon.Damage > 0 && weapon.Tags?.Contains("repair") != true;
            return _weaponCategory == (dealsDamage ? WeaponCategory.Combat : WeaponCategory.Engineering);
        }

        private static void RenderFilter(Image image, bool active)
        {
            image.color = active ? Color.white : new Color32(106, 163, 189, 255);
        }

        private static void RenderTab(Image image, bool active)
        {
            RenderFilter(image, active);
            image.GetComponentInChildren<TMP_Text>().color = active ? SciFiTextStyle.GoldText : SciFiTextStyle.MainText;
        }

        private void BuildCard(Offer offer)
        {
            var card = Area("Shop Item " + (offer.Weapon?.WeaponId ?? PortalGearCatalog.Key(offer.Gear.id, offer.Slot)),
                _scroll.content, 0f, 0f, 1f, 1f);
            var frame = FrameSurface(card, new Color32(119, 209, 245, 255), .39f);
            BindButton(frame, () => SelectOffer(offer));
            var fill = Area("Card Surface", card, 0f, 0f, 1f, 1f);
            fill.offsetMin = Vector2.one * 2f;
            fill.offsetMax = Vector2.one * -2f;
            FrameSurface(fill, new Color32(27, 87, 137, 255), .44f);
            var artBounds = Area("Item Artwork Bounds", card, .035f, .204f, .965f, .813f);
            artBounds.gameObject.AddComponent<RectMask2D>();
            var art = Picture("Item Art", artBounds, new Vector2(.105f, .03f), new Vector2(.895f, .97f), offer.Art);
            if (offer.Weapon != null)
            {
                switch (offer.Weapon.WeaponId)
                {
                    case "weapon.titanium-disc":
                    case "weapon.plasma-sword":
                    case "weapon.cryo-grenade":
                    case "weapon.incendiary-grenade":
                    case "weapon.emp":
                    case "weapon.grounder":
                        WeaponIconVisualTuning.ApplyShopSlot(art.rectTransform, offer.Weapon.WeaponId, Vector2.zero);
                        break;
                    default:
                        art.sprite = offer.CatalogArt;
                        art.rectTransform.anchorMin = new Vector2(.085f, .06f);
                        art.rectTransform.anchorMax = new Vector2(.915f, .94f);
                        var (scale, angle) = offer.Weapon.WeaponId switch
                        {
                            "weapon.sky-hook" or "weapon.orbital-rocket" => (1.32f, -38f),
                            "weapon.rail-rifle" => (1.04f, -15f),
                            "weapon.mine" => (.86f, 0f),
                            "weapon.rope" or "weapon.ion-shotgun" => (.93f, 0f),
                            _ => (1f, 0f)
                        };
                        art.rectTransform.localScale = Vector3.one * scale;
                        art.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
                        break;
                }
            }
            Label("Item Name", card, .05f, .827f, .95f, .975f, 31, offer.Name, GameTextRole.DisplayTitle,
                TextAlignmentOptions.Midline);
            Picture("Catalog Lock", card, new Vector2(.841f, .782f), new Vector2(.977f, .962f), PurchaseLockSprite());
            var status = Area("Catalog Price or Status", card, .034f, .032f, .966f, .194f);
            FrameSurface(status, new Color32(9, 55, 96, 255), .46f);
            CenterRow(status);
            RowIcon("Price Currency", status, _whiteSprite, 29f);
            var statusLabel = Label("Price or Status", status, 0f, 0f, 1f, 1f, 26, string.Empty, GameTextRole.Numeric);
            statusLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _cards.Add((offer, status));
            RenderCard(offer, status);
        }

        private void RenderCard(Offer offer, RectTransform status)
        {
            var price = offer.Primary.Amount > 0 ? offer.Primary : offer.Secondary;
            var icon = status.Find("Price Currency").GetComponent<Image>();
            var label = status.GetComponentInChildren<TMP_Text>();
            var message = Status(offer);
            bool showPrice = message.Length == 0 && price.Amount > 0;
            icon.gameObject.SetActive(showPrice);
            icon.sprite = CurrencyIcon(price.Currency);
            bool owned = offer.Owned;
            bool locked = !owned && CommanderLevel < offer.RequiredLevel;
            status.parent.Find("Catalog Lock").gameObject.SetActive(locked);
            var title = (RectTransform)status.parent.Find("Item Name");
            title.anchorMax = new Vector2(locked ? .824f : .95f, title.anchorMax.y);
            status.GetComponent<Image>().color = owned ? new Color32(8, 73, 58, 255) : new Color32(9, 55, 96, 255);
            label.color = owned ? SciFiTextStyle.SuccessText : showPrice ? PriceColor(price.Currency) : SciFiTextStyle.SecondaryText;
            label.text = showPrice ? price.Amount.ToString() : message;
        }

        private void LateUpdate()
        {
            if (_deck != null)
                UpdateDeckSafeArea();
            if (_safeBounds == null)
                return;
            UpdateSafeArea();
            RefreshGridLayout();
        }

        private void RefreshGridLayout()
        {
            if (_scroll != null && _scroll.isActiveAndEnabled && _viewportSize != _scroll.viewport.rect.size)
                LayoutGrid();
        }

        private void UpdateSafeArea()
        {
            var size = new Vector2(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
            var canvasSize = _screen.rect.size;
            if (_screenSize == size && _safeArea == Screen.safeArea && _shopCanvasSize == canvasSize)
                return;
            _screenSize = size;
            _shopCanvasSize = canvasSize;
            _safeArea = Screen.safeArea;
            var safe = _safeArea.width > 0f && _safeArea.height > 0f ? _safeArea : new Rect(Vector2.zero, size);
            _safeBounds.anchorMin = safe.min / size;
            _safeBounds.anchorMax = safe.max / size;
            LayoutModalInsets(canvasSize);
        }

        private void LayoutModalInsets(Vector2 canvasSize)
        {
            float margin = GlassMenuHeader.TopInset(canvasSize) + 33f;
            float side = Mathf.Min(40f, canvasSize.x * .025f);
            _catalogFrame.offsetMin = new Vector2(side, 62f);
            _catalogFrame.offsetMax = new Vector2(-side, -margin);
        }

        private void LayoutGrid()
        {
            _viewportSize = _scroll.viewport.rect.size;
            var width = Mathf.Max(1f, (_viewportSize.x - _grid.padding.horizontal - (Columns - 1) * Gap) / Columns);
            var height = Mathf.Max(1f, (_viewportSize.y - _grid.padding.vertical - (VisibleRows - 1) * Gap) / VisibleRows);
            _grid.cellSize = new Vector2(width, height);
            var rows = Mathf.CeilToInt((float)_cards.Count / Columns);
            _scroll.content.sizeDelta = new Vector2(0f, rows * height + Mathf.Max(0, rows - 1) * Gap + _grid.padding.vertical);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_scroll.content);
        }

        private void BuildPreview(RectTransform frame)
        {
            _previewPanel = Area("Shop Weapon Preview", frame, .008f, .027f, .655f, .974f);
            var window = Area("Gameplay Rounded Mask", _previewPanel, .0015f, .003f, .9985f, .997f);
            var mask = ShopChrome(window, "shop_preview_mask", 40f, .84f);
            mask.raycastTarget = false;
            window.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var fill = Area("Gameplay Preview Background", window, 0f, 0f, 1f, 1f);
            Picture(fill, _whiteSprite, false).color = new Color32(4, 17, 36, 255);

            var area = Area("Gameplay Video Fit", window, 0f, 0f, 1f, 1f);
            var video = area.gameObject.AddComponent<RawImage>();
            video.raycastTarget = false;
            var aspect = area.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            aspect.aspectRatio = 16f / 9f;
            _videoPlayer = area.gameObject.AddComponent<VideoPlayer>();
            _videoPlayer.playOnAwake = false;
            _videoPlayer.isLooping = true;
            _videoPlayer.waitForFirstFrame = true;
            _videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
            _videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            _videoPlayer.errorReceived += (_, _) => CloseDetails();

            var border = ShopChrome(Area("Gameplay Preview Rim", _previewPanel, 0f, 0f, 1f, 1f),
                "shop_preview_rim", 40f, .84f);
            border.fillCenter = false;

            var back = Area("Shop Details Close", _previewPanel, .019f, .869f, .257f, .981f);
            BindButton(ShopChrome(back, "shop_filter_plate", 26f, .95f), CloseDetails);
            Picture("Back Icon", back, new Vector2(.07f, .22f), new Vector2(.22f, .78f),
                LoadSprite(GlassUiStyle.BackIcon, false));
            _backToCatalogLabel = Label("Back to Catalog Label", back, .24f, .09f, .96f, .91f, 29,
                Text("shop.backToCatalog"), GameTextRole.Button);
            _backToCatalogLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _previewPanel.gameObject.SetActive(false);
        }

        private void SelectOffer(Offer offer)
        {
            ShowDetails(offer);
            if (offer.Weapon?.WeaponId != "weapon.plasma-sword")
                return;

            var clip = Resources.Load<VideoClip>("UI/Shop/Previews/plasma_sword");
            if (clip == null)
                return;
            if (_videoTarget == null)
            {
                _videoTarget = new RenderTexture((int)clip.width, (int)clip.height, 0, RenderTextureFormat.ARGB32);
                _videoPlayer.targetTexture = _videoTarget;
                _videoPlayer.GetComponent<RawImage>().texture = _videoTarget;
            }

            _catalogColumn.gameObject.SetActive(false);
            _previewPanel.gameObject.SetActive(true);
            _videoPlayer.clip = clip;
            _videoPlayer.Play();
        }

        private void BuildDetails(RectTransform sidebar)
        {
            _detailPanel = Area("Shop Item Details", sidebar, .024f, .137f, .976f, .974f);
            // Match the filter edge in modal space while keeping the stats and payments anchored to the sidebar.
            float sidebarTop = (CatalogFiltersTop - sidebar.anchorMin.y) / (sidebar.anchorMax.y - sidebar.anchorMin.y);
            float descriptionTop = (sidebarTop - _detailPanel.anchorMin.y) / (_detailPanel.anchorMax.y - _detailPanel.anchorMin.y);
            var descriptionPlate = Area("Description Plate", _detailPanel, 0f, .585f, 1f, descriptionTop);
            ShopChrome(descriptionPlate, "shop_stat_plate", 24f, 1.2f);
            _description = Label("Item Description", descriptionPlate, 0f, 0f, 1f, 1f, 36,
                string.Empty, GameTextRole.Body, TextAlignmentOptions.Center);
            _description.rectTransform.offsetMin = new Vector2(18f, 12f);
            _description.rectTransform.offsetMax = new Vector2(-18f, -12f);
            _description.fontSizeMin = 19f;
            _statsSection = Area("Weapon Stats", _detailPanel, 0f, .226f, 1f, .449f);
            _ownedStats = new[]
            {
                CreateStatRow("Damage", 0, 1, 0),
                CreateStatRow("Accuracy", 1, 1, 1),
                CreateStatRow("Ammo", 0, 0, 2),
                CreateStatRow("Radius", 1, 0, 3)
            };

            var ownedPlate = Area("Item Owned Plate", _detailPanel, 0f, .013f, 1f, .184f);
            ShopChrome(ownedPlate, "shop_purchase_plate", 32f, .84f).color = new Color32(93, 187, 143, 255);
            _detailStatus = Label("Item Status", ownedPlate, .05f, .08f, .95f, .92f, 36, string.Empty, GameTextRole.Button);
            _actions = Area("Item Payments", _detailPanel, 0f, .013f, 1f, .184f);
            _primaryButton = CreatePaymentButton("Purchase Primary", _actions, Vector2.zero, new Vector2(.48f, 1f),
                () => ShowPurchaseConfirmation(_selected.Primary), stacked: true);
            _secondaryButton = CreatePaymentButton("Purchase Secondary", _actions, new Vector2(.52f, 0f), Vector2.one,
                () => ShowPurchaseConfirmation(_selected.Secondary), stacked: true);
        }

        private void ShowDetails(Offer offer)
        {
            _selected = offer;
            _detailPanel.gameObject.SetActive(true);
            foreach (var (cardOffer, status) in _cards)
                status.parent.GetComponent<Image>().color = cardOffer == offer
                    ? new Color32(76, 240, 255, 255) : new Color32(119, 209, 245, 255);

            _statsSection.gameObject.SetActive(offer.Weapon != null);
            if (offer.Weapon != null)
            {
                var progress = Save.inventory.weaponProgress.Find(entry => entry.weaponId == offer.Weapon.WeaponId)
                    ?? new SaveWeaponProgressData { weaponId = offer.Weapon.WeaponId, rank = 1 };
                _description.text = offer.Owned
                    ? WeaponUpgradePresentation.GetCurrentDescription(offer.Weapon, offer.Progression, progress)
                    : WeaponPresentationText.Describe(offer.Weapon);
                RefreshStats(offer, progress);
            }
            else
            {
                var stats = offer.Gear.Item(offer.Slot);
                _description.text = GameText.Localized("portalGear.stats", string.Empty,
                    new LocalizationArgument("hp", stats.hp), new LocalizationArgument("armor", stats.armor),
                    new LocalizationArgument("damage", stats.damage), new LocalizationArgument("crit", stats.crit),
                    new LocalizationArgument("dodge", stats.dodge));
            }

            var owned = offer.Owned;
            _detailStatus.transform.parent.gameObject.SetActive(owned);
            _detailStatus.text = owned ? Text("shop.owned") : string.Empty;
            bool levelLocked = CommanderLevel < offer.RequiredLevel;
            RenderPayment(_primaryButton, offer.Primary, !owned, levelLocked);
            RenderPayment(_secondaryButton, offer.Secondary, !owned, levelLocked);
            bool both = offer.Primary.Amount > 0 && offer.Secondary.Amount > 0;
            SetPaymentWidth(_primaryButton, Vector2.zero, new Vector2(both ? .48f : 1f, 1f));
            SetPaymentWidth(_secondaryButton, new Vector2(both ? .52f : 0f, 0f), Vector2.one);
        }

        private static string Status(Offer offer)
        {
            if (offer.Owned)
                return Text("shop.owned");
            if (CommanderLevel < offer.RequiredLevel)
                return GameText.Localized("shop.requiredLevel", string.Empty, new LocalizationArgument("level", offer.RequiredLevel));
            return string.Empty;
        }

        private void CloseDetails()
        {
            _videoPlayer.Stop();
            _previewPanel.gameObject.SetActive(false);
            _catalogColumn.gameObject.SetActive(true);
        }

        private void CloseButton(string name, RectTransform parent, Action click)
        {
            var rect = CreateRect(name, parent, Vector2.one, Vector2.one, Center, new Vector2(70f, 70f), new Vector2(-58f, -59f));
            var image = Picture(rect, GlassUiStyle.RoundButton);
            BindButton(image, click);
            var glyph = Label("Close Glyph", rect, 0f, 0f, 1f, 1f, 38, GameText.CloseGlyph(), GameTextRole.Button);
            WorkshopDialogStyle.ApplyClose(image, glyph);
        }

        private PaymentButton CreatePaymentButton(string name, RectTransform parent, Vector2 min, Vector2 max, Action click,
            bool stacked = false)
        {
            var rect = CreateRect(name, parent, min, max, Center, Vector2.zero, Vector2.zero);
            var image = stacked ? ShopChrome(rect, "shop_purchase_plate", 32f, .84f)
                : Picture(rect, GlassUiStyle.Button, false);
            var button = BindButton(image, click);
            if (!stacked)
            {
                var inlineIcon = Picture("Currency", rect, new Vector2(.43f, .17f), new Vector2(.61f, .83f), _whiteSprite);
                var inlinePrice = Label("Price", rect, .615f, .14f, .94f, .86f, 32, string.Empty,
                    GameTextRole.Numeric, TextAlignmentOptions.MidlineLeft);
                var inlineCaption = Label("Buy Label", rect, .045f, .14f, .425f, .86f, 29, Text("shop.buy"), GameTextRole.Button);
                return new PaymentButton(button, inlineIcon, inlinePrice, inlineCaption, null);
            }

            var titleRow = Area("Purchase Caption Row", rect, .05f, .51f, .95f, .94f);
            CenterRow(titleRow);
            var lockIcon = RowIcon("Purchase Lock", titleRow, PurchaseLockSprite(), 27f);
            var caption = Label("Buy Label", titleRow, 0f, 0f, 1f, 1f, 32, Text("shop.buy"), GameTextRole.Button);
            caption.textWrappingMode = TextWrappingModes.NoWrap;
            var priceRow = Area("Purchase Price Row", rect, .05f, .07f, .95f, .50f);
            CenterRow(priceRow);
            var icon = RowIcon("Currency", priceRow, _whiteSprite, 36f);
            var label = Label("Price", priceRow, 0f, 0f, 1f, 1f, 36, string.Empty, GameTextRole.Numeric);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return new PaymentButton(button, icon, label, caption, lockIcon);
        }

        private Sprite PurchaseLockSprite() => CropSprite("lock", new Rect(.282f, .20f, .437f, .64f));

        private static void CenterRow(RectTransform row)
        {
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(7, 7, 2, 2);
            layout.spacing = 7f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
        }

        private static Image RowIcon(string name, Transform parent, Sprite sprite, float width)
        {
            var image = Picture(name, parent, Vector2.zero, Vector2.one, sprite);
            var layout = image.gameObject.AddComponent<LayoutElement>();
            layout.minWidth = width;
            layout.preferredWidth = width;
            return image;
        }

        private static void SetPaymentWidth(PaymentButton button, Vector2 min, Vector2 max)
        {
            var rect = (RectTransform)button.Button.transform;
            rect.anchorMin = min;
            rect.anchorMax = max;
        }

        private void RenderPayment(PaymentButton button, Price price, bool visible, bool levelLocked = false)
        {
            button.Button.gameObject.SetActive(visible && price.Amount > 0);
            button.Icon.sprite = CurrencyIcon(price.Currency);
            button.Label.text = price.Amount.ToString();
            button.Label.color = levelLocked ? SciFiTextStyle.GoldText
                : CanAfford(price) ? PriceColor(price.Currency) : SciFiTextStyle.WarningText;
            if (button.LockIcon == null)
                return;

            button.LockIcon.gameObject.SetActive(levelLocked);
            button.Caption.color = levelLocked ? new Color32(227, 237, 246, 255) : Color.white;
            button.Button.targetGraphic.color = levelLocked ? new Color32(218, 229, 241, 255) : Color.white;
        }

        private void BuildPurchaseConfirmation(Transform root)
        {
            var overlay = CreatePanel("Shop Purchase Confirmation Overlay", root, Vector2.zero, Vector2.one, Center,
                Vector2.zero, Vector2.zero, GlassUiStyle.Scrim);
            _purchaseConfirmationRoot = overlay.gameObject;
            BindButton(overlay, HidePurchaseConfirmation, tint: false);
            var card = Area("Shop Purchase Confirmation Card", overlay.transform, .25f, .32f, .75f, .68f);
            var frame = Picture(card, GlassUiStyle.Dialog, false);
            GlassUiStyle.ApplyFrame(frame);
            BlockClick(frame);
            CloseButton("Shop Confirmation Close", card, HidePurchaseConfirmation);
            _purchaseConfirmationTitle = Label("Confirm Item", card, .09f, .43f, .88f, .74f, 38,
                string.Empty, GameTextRole.DisplayTitle);
            _confirmButton = CreatePaymentButton("Shop Confirm Purchase", card, new Vector2(.29f, .14f),
                new Vector2(.71f, .41f), ConfirmPurchase);
            _purchaseConfirmationRoot.SetActive(false);
        }

        private void ShowPurchaseConfirmation(Price price)
        {
            if (!CanBuy(_selected, price))
                return;
            _pending = price;
            _purchaseConfirmationTitle.text = GameText.Localized("shop.confirmWeaponPurchase", string.Empty,
                new LocalizationArgument("weapon", _selected.Name));
            RenderPayment(_confirmButton, price, true);
            _purchaseConfirmationRoot.transform.SetAsLastSibling();
            _purchaseConfirmationRoot.SetActive(true);
        }

        private void HidePurchaseConfirmation() => _purchaseConfirmationRoot.SetActive(false);

        private bool CanBuy(Offer offer, Price price)
        {
            if (offer == null || offer.Owned || price.Amount <= 0 || (!offer.Primary.Equals(price) && !offer.Secondary.Equals(price)))
                return false;

            if (CommanderLevel < offer.RequiredLevel)
            {
                _resourceInfoPopup.ShowMessage(GameText.ResourceRequirementsTitle(),
                    GameText.ResourceInsufficientLevel(offer.RequiredLevel));
                return false;
            }

            if (CanAfford(price))
                return true;

            _resourceInfoPopup.ShowMessage(GameText.ResourceRequirementsTitle(), GameText.ResourceInsufficientBalance());
            return false;
        }

        private bool CanAfford(Price price) => price.Currency switch
        {
            Currency.Coins => _economy.CanSpend(price.Amount),
            Currency.Crystals => _economy.CanSpendPremium(price.Amount),
            _ => Balance(price.Currency) >= price.Amount
        };

        private void ConfirmPurchase()
        {
            if (_buying || !_purchaseConfirmationRoot.activeSelf)
                return;
            HidePurchaseConfirmation();
            var offer = _selected;
            var price = _pending;
            if (!CanBuy(offer, price))
                return;

            _buying = true;
            try
            {
                if (offer.Gear != null)
                {
                    if (!BuyGear(offer))
                        return;
                }
                else if (!BuyWeapon(offer, price))
                {
                    return;
                }

                RefreshWallet();
                foreach (var card in _cards)
                    if (card.Offer == offer)
                        RenderCard(card.Offer, card.Status);
                ShowDetails(offer);
            }
            finally
            {
                _buying = false;
            }
        }

        private bool BuyGear(Offer offer)
        {
            var wardrobe = Save.inventory.portalGear;
            if (!wardrobe.Buy(offer.Gear.id, offer.Slot))
                return false;

            try
            {
                AppServices.SaveService.Save(Save);
                return true;
            }
            catch (Exception error) when (error is System.IO.IOException || error is UnauthorizedAccessException)
            {
                wardrobe.tokens += offer.Primary.Amount;
                wardrobe.owned.Remove(PortalGearCatalog.Key(offer.Gear.id, offer.Slot));
                _resourceInfoPopup.ShowMessage(GameText.ResourceRequirementsTitle(), Text("portalGear.saveError"));
                return false;
            }
        }

        private bool BuyWeapon(Offer offer, Price price)
        {
            var save = Save;
            var id = offer.Weapon.WeaponId;
            var originalBalance = Balance(price.Currency);
            var historicalPower = save.profile.historicalPower;
            var crewPeak = save.profile.peakCrewCombatPower;
            var previousWrite = save.lastWriteUtcTicks;
            var hadProgress = save.inventory.weaponProgress.Exists(entry => entry.weaponId == id);
            var ledger = save.ledger.entries.ToArray();
            if (!SpendWeaponPrice(price, id))
                return false;
            AppServices.Inventory.UnlockWeapon(id);
            try
            {
                AppServices.HistoricalPower?.Refresh();
                AppServices.SaveService.Save(save);
                return true;
            }
            catch (Exception error) when (error is System.IO.IOException || error is UnauthorizedAccessException)
            {
                SetBalance(price.Currency, originalBalance);
                save.inventory.unlockedWeaponIds.Remove(id);
                if (!hadProgress)
                    save.inventory.weaponProgress.RemoveAll(entry => entry.weaponId == id);
                save.ledger.entries.Clear();
                save.ledger.entries.AddRange(ledger);
                save.profile.historicalPower = historicalPower;
                save.profile.peakCrewCombatPower = crewPeak;
                save.lastWriteUtcTicks = previousWrite;
                RefreshWallet();
                _resourceInfoPopup.ShowMessage(GameText.ResourceRequirementsTitle(), Text("portalGear.saveError"));
                return false;
            }
        }

        private bool SpendWeaponPrice(Price price, string weaponId)
        {
            switch (price.Currency)
            {
                case Currency.Coins:
                    return _economy.TrySpend(price.Amount, "shop.weapon", weaponId, $"shop.weapon.{weaponId}").Success;
                case Currency.Crystals:
                    return _economy.TrySpendPremium(price.Amount, "shop.weapon.premium", weaponId, $"shop.weapon.premium.{weaponId}").Success;
                default:
                    SetBalance(price.Currency, Balance(price.Currency) - price.Amount);
                    return true;
            }
        }

        private static void SetBalance(Currency currency, int value)
        {
            var economy = Save.economy;
            switch (currency)
            {
                case Currency.Coins: economy.softCurrency = value; break;
                case Currency.Crystals: economy.premiumCurrency = value; break;
                case Currency.Glory: economy.arenaGlory = value; break;
                case Currency.Trophies: economy.arenaTrophies = value; break;
                case Currency.DarkMatter: economy.dungeonDarkMatter = value; break;
                case Currency.DungeonTokens: Save.inventory.portalGear.tokens = value; break;
            }
        }

        private int Balance(Currency currency) => currency switch
        {
            Currency.Coins => _economy.SoftCurrency,
            Currency.Crystals => _economy.PremiumCurrency,
            Currency.Glory => Save.economy.arenaGlory,
            Currency.Trophies => Save.economy.arenaTrophies,
            Currency.DarkMatter => PortalWalletDisplay.Matter(Save),
            Currency.DungeonTokens => PortalWalletDisplay.Tokens(Save),
            _ => 0
        };

        private Sprite CurrencyIcon(Currency currency) => currency switch
        {
            Currency.Coins => LoadSprite("coin", false),
            Currency.Crystals => LoadSprite("vip_coin", false),
            Currency.Glory => LoadSprite("UI/Generated/Arena/arena_token", false),
            Currency.Trophies => LoadSprite("UI/Generated/Arena/arena_cup", false),
            Currency.DarkMatter => PortalWalletDisplay.MatterSprite,
            _ => LoadSprite(PortalWalletDisplay.TokenIcon, false)
        };

        private static Color PriceColor(Currency currency) => currency is Currency.Coins or Currency.Glory
            ? SciFiTextStyle.GoldText : SciFiTextStyle.CyanText;

        private static int CommanderLevel => CommanderProgressionTable.GetLevel(AppServices.Economy.CommanderExperience);
        private static string Text(string key) => GameText.Localized(key, string.Empty);

        private void Close()
        {
            var callback = _onClosed;
            _onClosed = null;
            gameObject.SetActive(false);
            Destroy(gameObject);
            callback?.Invoke();
        }

        private void BackFromCatalog()
        {
            if (_deck == null)
            {
                Close();
                return;
            }
            CloseDetails();
            HidePurchaseConfirmation();
            _catalog.gameObject.SetActive(false);
            _deckHeader.SetShopSection(null);
        }

        private ShopStatRow CreateStatRow(string name, int column, int line, int iconIndex)
        {
            float x = column * .517f;
            float y = line * .53f;
            var row = Area(name, _statsSection, x, y, x + .483f, y + .47f);
            ShopChrome(row, "shop_stat_plate", 24f, 1.2f);
            Picture("Icon", row, new Vector2(.045f, .14f), new Vector2(.22f, .86f), LoadStatIcon(iconIndex));
            var label = Label("Label", row, .24f, 0f, .75f, 1f, 29, string.Empty, GameTextRole.Body,
                TextAlignmentOptions.MidlineLeft);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            var value = Label("Value", row, .76f, 0f, .945f, 1f, 34, string.Empty, GameTextRole.Numeric,
                TextAlignmentOptions.MidlineRight);
            return new ShopStatRow { Label = label, Value = value };
        }

        private void RefreshStats(Offer offer, SaveWeaponProgressData progress)
        {
            var weapon = offer.Weapon;
            var grounder = weapon.WeaponId == "weapon.grounder";
            var paths = new[] { WeaponUpgradePath.Core, WeaponUpgradePath.Aim, WeaponUpgradePath.Loadout, WeaponUpgradePath.Radius };
            var keys = new[]
            {
                grounder ? "architect.detail.statDuration" : "architect.detail.statDamage",
                "architect.detail.statAccuracy", "architect.detail.statAmmo", "architect.detail.statRadius"
            };
            for (var i = 0; i < _ownedStats.Length; i++)
            {
                var stat = _ownedStats[i];
                var value = WeaponUpgradeChoiceResolver.ResolveValue(weapon, offer.Progression, progress, paths[i]);
                stat.Label.text = Text(keys[i]);
                stat.Value.text = value < 0f ? "\u221e" : value.ToString("0.#");
            }
        }

        private Sprite LoadStatIcon(int index)
        {
            return CropSprite(ShopStatIconsResource, new Rect((index % 2) * .5f, (1 - index / 2) * .5f, .5f, .5f));
        }

        private Sprite CropSprite(string path, Rect normalized)
        {
            var key = (path, normalized).ToString();
            if (_sprites.TryGetValue(key, out var cached))
                return cached;
            var source = LoadSprite(path, false).texture;
            var rect = new Rect(normalized.x * source.width, normalized.y * source.height,
                normalized.width * source.width, normalized.height * source.height);
            var sprite = Sprite.Create(source, rect, Center, 100f);
            _sprites.Add(key, sprite);
            return sprite;
        }

        private Sprite LoadSprite(string name, bool weapon)
        {
            var path = name.Contains("/") ? name : (weapon ? WeaponResourceRoot : ShopResourceRoot) + name;
            if (_sprites.TryGetValue(path, out var cached))
                return cached;
            var texture = Resources.Load<Texture2D>(path);
            if (texture == null)
                return null;
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), Center, 100f);
            _sprites.Add(path, sprite);
            return sprite;
        }

        private static Sprite CreateRoundedRectSprite()
        {
            const int size = 16;
            const float radius = 5f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var corner = new Vector2(Mathf.Abs(x - 7.5f), Mathf.Abs(y - 7.5f)) - Vector2.one * (7.5f - radius);
                var depth = Vector2.Max(Vector2.zero, corner).magnitude;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(radius + .5f - depth)));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), Center, 100f,
                0, SpriteMeshType.FullRect, Vector4.one * (radius + 1f));
        }


        private static Button BindButton(Image image, Action click, bool tint = true)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = tint ? Selectable.Transition.ColorTint : Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => click());
            return button;
        }

        private static void BlockClick(Image image)
        {
            image.raycastTarget = true;
            image.gameObject.AddComponent<EventTrigger>();
        }

        private static RectTransform Area(string name, Transform parent, float xMin, float yMin, float xMax, float yMax)
            => CreateRect(name, parent, new Vector2(xMin, yMin), new Vector2(xMax, yMax), Center, Vector2.zero, Vector2.zero);

        private static RectTransform CreateRect(string name, Transform parent, Vector2 min, Vector2 max, Vector2 pivot,
            Vector2 size, Vector2 offset)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = offset;
            return rect;
        }

        private static Image CreatePanel(string name, Transform parent, Vector2 min, Vector2 max, Vector2 pivot,
            Vector2 size, Vector2 offset, Color tint)
        {
            var rect = CreateRect(name, parent, min, max, pivot, size, offset);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = tint;
            return image;
        }

        private static Image Picture(RectTransform rect, string path, bool preserveAspect = true)
            => Picture(rect, GlassUiStyle.Sprite(path), preserveAspect);

        private static Image Picture(string name, Transform parent, Vector2 min, Vector2 max, Sprite sprite,
            bool preserveAspect = true) => Picture(CreateRect(name, parent, min, max, Center, Vector2.zero, Vector2.zero),
            sprite, preserveAspect);

        private static Image Picture(RectTransform rect, Sprite sprite, bool preserveAspect)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = preserveAspect;
            image.raycastTarget = false;
            image.enabled = sprite != null;
            return image;
        }

        private static TMP_Text Label(string name, Transform parent, float left, float bottom, float right, float top,
            int size, string value, GameTextRole role, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var rect = Area(name, parent, left, bottom, right, top);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            SciFiTextStyle.Apply(label, role, size, alignment);
            label.enableAutoSizing = true;
            label.fontSizeMin = Mathf.Max(15f, size * .58f);
            label.fontSizeMax = size;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.text = value;
            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = TextShadowColor;
            shadow.effectDistance = new Vector2(0f, -2f);
            return label;
        }
    }
}
