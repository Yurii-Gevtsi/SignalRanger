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
        private const string PearlCatalogArt = GlassUiStyle.PearlCatalogArt;
        private const string SettingsPearlArt = "UI/Generated/SettingsPearl/";
        private static readonly int CoolPaymentTint = Shader.PropertyToID("_Cool");
        private static Material _goldPaymentMaterial;
        private static Material _bluePaymentMaterial;
        private const string OwnedCheckArt = "UI/Menu/Rewards/Icons/check";
        private const string PearlShopArt = ShopChromeRoot + "Pearl/";
        private const float CatalogBottom = .033f;
        private const float CatalogFiltersTop = .975f;
        private const float CatalogFiltersBottom = .869f;
        private const float CatalogGridTop = .849f;
        private const float FiltersBottomInColumn = (CatalogFiltersBottom - CatalogBottom) / (CatalogFiltersTop - CatalogBottom);
        private const float GridTopInColumn = (CatalogGridTop - CatalogBottom) / (CatalogFiltersTop - CatalogBottom);
        private static readonly Color PearlStatGold = new Color32(135, 79, 13, 255);
        private const string WeaponResourceRoot = "UI/Weapons/";
        private const int Columns = 4;
        private const int VisibleRows = 3;
        private const float Gap = 9f;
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
            public PaymentButton(Button button, Image icon, TMP_Text label, Image lockIcon)
                => (Button, Icon, Label, LockIcon) = (button, icon, label, lockIcon);
            public Button Button { get; }
            public Image Icon { get; }
            public TMP_Text Label { get; }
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
        private TMP_Text _detailName;
        private RectTransform _statsSection;
        private ShopStatRow[] _ownedStats;
        private RectTransform _actions;
        private TMP_Text _purchaseCaption;
        private PaymentButton _primaryButton;
        private PaymentButton _secondaryButton;
        private GameObject _purchaseConfirmationRoot;
        private TMP_Text _purchaseItemName;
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

        private Sprite CatalogSprite(Sprite source)
        {
            if (source == null)
                return null;
            var key = "Catalog/" + source.texture.name;
            if (_sprites.TryGetValue(key, out var sprite))
                return sprite;
            sprite = GlassUiStyle.CropCatalogWeaponSprite(source);
            if (sprite != source)
                _sprites.Add(key, sprite);
            return sprite;
        }

        private void BuildOffers()
        {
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
                    CatalogArt = CatalogSprite(sprite),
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
            var ambient = Picture("Shop Catalog Backdrop", root, Vector2.zero, Vector2.one,
                LoadSprite(ShopChromeRoot + "trading_deck", false), false);
            var backdropAspect = ambient.gameObject.AddComponent<AspectRatioFitter>();
            backdropAspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            backdropAspect.aspectRatio = DeckArtSize.x / DeckArtSize.y;
            var shade = MenuScreenInputShield.Create(root, "Catalog Shade");
            shade.GetComponent<Image>().color = new Color(.015f, .028f, .06f, .29f);
            _safeBounds = CreateRect("Shop Safe Area", root, Vector2.zero, Vector2.one, Center, Vector2.zero, Vector2.zero);
            _catalogFrame = Area("Shop Catalog Modal", _safeBounds, 0f, 0f, 1f, 1f);
            ShopChrome(_catalogFrame, "shop_preview_mask", 40f, .76f).color = new Color32(4, 20, 40, 255);
            var artMask = Area("Shop Panorama Mask", _catalogFrame, .002f, .004f, .998f, .996f);
            ShopChrome(artMask, "shop_preview_mask", 40f, .76f);
            artMask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            _storeArtwork = Picture("Shop Mode Artwork", artMask, Vector2.zero, Vector2.one, _whiteSprite, false);
            _catalogColumn = Area("Shop Catalog Column", _catalogFrame, .011f, CatalogBottom, .658f, CatalogFiltersTop);
            var cards = Area("Shop Product Grid", _catalogColumn, .076f, 0f, 1f, 1f);
            BuildTabs(_catalogColumn);
            BuildGrid(cards);
            BuildPreview(_catalogFrame);
            var sidebar = Area("Shop Mode Panel", _catalogFrame, .664f, .029f, .989f, CatalogFiltersBottom);
            ShopChrome(sidebar, PearlCatalogArt + "detail", GlassUiStyle.PearlDetailsBorder, .78f);
            BuildDetails(sidebar);
            BuildAdRewardRow(sidebar);
            var rim = ShopChrome(Area("Shop Outer Rim", _catalogFrame, 0f, 0f, 1f, 1f), PearlShopArt + "catalog-rim", 39f, 1f);
            rim.fillCenter = false;
            CompactDialogStyle.AddClose(_catalogFrame, "Back Button", BackFromCatalog, 78f);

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

        private Image ShopChrome(RectTransform rect, string name, float border, float scale = 1f) =>
            ShopChrome(rect, name, Vector4.one * border, scale);

        private Image ShopChrome(RectTransform rect, string name, Vector4 border, float scale = 1f)
        {
            var image = Picture(rect, LoadChrome(name, border) ?? _roundedBarSprite, false);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = scale;
            return image;
        }

        private Sprite LoadChrome(string name, Vector4 border)
        {
            var path = name.Contains("/") ? name : ShopChromeRoot + name;
            if (path.StartsWith(PearlCatalogArt, StringComparison.Ordinal))
                return GlassUiStyle.Sprite(path, border);

            var key = "Chrome/" + path;
            if (_sprites.TryGetValue(key, out var sprite))
                return sprite;

            var texture = Resources.Load<Texture2D>(path);
            if (texture == null)
                return null;

            sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), Center, 100f, 0,
                SpriteMeshType.FullRect, border);
            sprite.name = texture.name;
            _sprites.Add(key, sprite);
            return sprite;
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
            var row = Area("Shop Ad Reward Row", sidebar, .025f, .041f, .975f, .166f);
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
                _arenaBalance.text = AppServices.DisplayCurrency(Balance(Currency.Glory)).ToString();
            if (_matterBalance != null)
                _matterBalance.text = AppServices.DisplayCurrency(Balance(Currency.DarkMatter)).ToString();
            if (_catalog == null)
                return;
            var rewardCurrency = RewardCurrency;
            _adRewardIcon.sprite = CurrencyIcon(rewardCurrency);
            _adRewardAmount.color = PriceColor(rewardCurrency);
            _adRewardAmount.text = AppServices.ShopAdAmount(AdCurrency).ToString("'+'0");
        }

        private void BuildTabs(RectTransform column)
        {
            var bar = Area("Shop Tabs", column, 0f, 0f, .07f, GridTopInColumn);
            _tabs[0] = BuildTab("Shop Tab Weapons", bar, .51f, 1f, "shop.weapons", () => SelectCategory(false));
            _tabs[1] = BuildTab("Shop Tab Equipment", bar, 0f, .49f, "shop.artifacts", () => SelectCategory(true));

            _weaponFilterStrip = Area("Weapon Types", column, .025f, FiltersBottomInColumn, .99f, 1f);
            var allIcon = LoadSprite(PearlCatalogArt + "filter-grid", false);
            var combatIcon = CropSprite("UI/Weapons/impulse", new Rect(.234f, .367f, .544f, .526f));
            var engineeringIcon = CropSprite("UI/Weapons/titanium_barrier", new Rect(.28f, .03f, .44f, .94f));
            var weaponIcons = new[] { allIcon, engineeringIcon, combatIcon };
            for (int index = 0; index < _weaponFilters.Length; index++)
            {
                var category = (WeaponCategory)index;
                var rect = Area("Weapon Type " + category, _weaponFilterStrip,
                    index / 3f + .006f, 0f, (index + 1) / 3f - .006f, 1f);
                var frame = ShopChrome(rect, PearlCatalogArt + "tab", GlassUiStyle.PearlTabBorder, .70f);
                BindButton(frame, () =>
                {
                    _weaponCategory = category;
                    SelectCategory(false);
                });
                float labelStart = category == WeaponCategory.All ? .46f : .38f;
                Picture("Filter Icon", rect, new Vector2(labelStart - .235f, .15f),
                    new Vector2(labelStart - .026f, .85f), weaponIcons[index]);
                var label = PearlLabel("Filter Label", rect, labelStart, .09f, .94f, .91f, 35, Text(WeaponFilterKeys[index]),
                    GameTextRole.Button, TextAlignmentOptions.MidlineLeft);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                _weaponFilters[index] = frame;
            }

            _filterStrip = Area("Equipment Types", column, .025f, FiltersBottomInColumn, .99f, 1f);
            var gearSets = PortalGearCatalog.Current.sets;
            for (var index = 0; index < _filters.Length; index++)
            {
                int slot = index == 0 ? -1 : EquipmentCategories.DisplayOrder[index - 1].Slot;
                var icon = index == 0 ? allIcon :
                    (gearSets.Length > 0 ? PortalGearArt.Icon(PortalGearCatalog.Key(gearSets[0].id, slot)) : null)
                    ?? LoadSprite(EquipmentCategories.IconResource(EquipmentCategories.DisplayOrder[index - 1].Icon), false);
                _filters[index] = BuildFilter("Equipment Type " + slot, _filterStrip, index, _filters.Length, icon, () =>
                {
                    _gearFilter = slot;
                    SelectCategory(true);
                });
            }
        }

        private Image BuildFilter(string name, Transform parent, int index, int count, Sprite icon, Action click)
        {
            float x = (index - (count - 1) * .5f) * 105f;
            var topCenter = new Vector2(.5f, 1f);
            var rect = CreateRect(name, parent, topCenter, topCenter, topCenter, new Vector2(87f, 74f), new Vector2(x, 0f));
            var image = ShopChrome(rect, GlassUiStyle.PearlCard, GlassUiStyle.PearlCardBorder, 1.35f);
            BindButton(image, click);
            Picture("Filter Icon", rect, Vector2.one * .16f, Vector2.one * .84f, icon);
            return image;
        }

        private Image BuildTab(string name, RectTransform parent, float bottom, float top, string key, Action click)
        {
            var rect = Area(name, parent, 0f, bottom, 1f, top);
            var image = Picture(rect, LoadSprite(PearlShopArt + "vertical-tab", false), false);
            BindButton(image, click);
            var label = PearlLabel("Tab Label", rect, .5f, .5f, .5f, .5f, 36, Text(key), GameTextRole.Button);
            // The label's width becomes its vertical extent after rotation.
            label.rectTransform.sizeDelta = new Vector2(290f, 50f);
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
            var viewport = Area("Shop Catalog", column, 0f, 0f, 1f, GridTopInColumn);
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
            _grid.padding = new RectOffset(2, 2, 2, 2);
            _empty = Label("Empty Catalog", viewport, .12f, .66f, .88f, .84f, 36, Text("portalInventory.empty"), GameTextRole.Body);
        }

        private void SelectCategory(bool showArtifacts)
        {
            for (var i = 0; i < _tabs.Length; i++)
                RenderTab(_tabs[i], showArtifacts == (i == 1));
            for (var i = 0; i < _filters.Length; i++)
                GlassUiStyle.ApplyPearlSurface(_filters[i],
                    _gearFilter == (i == 0 ? -1 : EquipmentCategories.DisplayOrder[i - 1].Slot)
                        ? GlassUiStyle.PearlSelectedCard : GlassUiStyle.PearlCard);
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
                if (showArtifacts
                    ? offer.Gear != null && (_gearFilter < 0 || offer.Slot == _gearFilter)
                    : offer.Source == _store && offer.Weapon != null && MatchesWeaponCategory(offer.Weapon))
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

            return _weaponCategory == (weapon.IsCombatCatalogWeapon ? WeaponCategory.Combat : WeaponCategory.Engineering);
        }

        private void RenderFilter(Image image, bool active)
        {
            image.sprite = LoadChrome(PearlCatalogArt + (active ? "tab-selected" : "tab"), GlassUiStyle.PearlTabBorder);
        }

        private void RenderTab(Image image, bool active)
        {
            image.sprite = LoadSprite(PearlShopArt + (active ? "vertical-tab-selected" : "vertical-tab"), false);
        }

        private void BuildCard(Offer offer)
        {
            var card = Area("Shop Item " + (offer.Weapon?.WeaponId ?? PortalGearCatalog.Key(offer.Gear.id, offer.Slot)),
                _scroll.content, 0f, 0f, 1f, 1f);
            var frame = ShopChrome(card, PearlCatalogArt + "card", GlassUiStyle.PearlCardBorder, .84f);
            BindButton(frame, () => SelectOffer(offer));
            var artBounds = offer.Weapon != null
                ? Area("Item Artwork Bounds", card, .5f, .515f, .5f, .515f)
                : Area("Item Artwork Bounds", card, .025f, .199f, .975f, .831f);
            if (offer.Weapon != null)
                Picture("Item Art", artBounds, Vector2.zero, Vector2.one, offer.CatalogArt);
            else
                Picture("Item Art", artBounds, new Vector2(.048f, .025f), new Vector2(.952f, .975f), offer.Art);

            PearlLabel("Item Name", card, .037f, .826f, .963f, .979f, 31, offer.Name, GameTextRole.Button,
                TextAlignmentOptions.Midline);

            var badge = Area("Catalog Level Badge", card, .715f, .026f, .977f, .265f);
            PearlLabel("Level", badge, .005f, 0f, .389f, .72f, 29, string.Empty, GameTextRole.Button,
                TextAlignmentOptions.MidlineRight);
            Picture("Catalog Lock", badge, new Vector2(.41f, .0f), Vector2.one, PurchaseLockSprite());
            Picture("Owned Check", card, new Vector2(.811f, .025f), new Vector2(.97f, .258f),
                GlassUiStyle.Sprite(OwnedCheckArt));

            var status = Area("Catalog Price or Status", card, .05f, .041f, .95f, .174f);
            FrameSurface(status, new Color32(201, 212, 228, 255), .44f);
            Picture("Price Currency", status, new Vector2(.27f, .08f), new Vector2(.415f, .92f), _whiteSprite);
            var priceLabel = PearlLabel("Price or Status", status, .418f, 0f, .845f, 1f, 26,
                string.Empty, GameTextRole.Button, TextAlignmentOptions.MidlineLeft);
            priceLabel.color = PearlStatGold;

            _cards.Add((offer, status));
            RenderCard(offer, status);
        }

        private void RenderCard(Offer offer, RectTransform status)
        {
            var price = offer.Primary.Amount > 0 ? offer.Primary : offer.Secondary;
            var card = status.parent;
            card.Find("Item Name").GetComponent<TMP_Text>().text = offer.Name;
            var owned = offer.Owned;
            var locked = !owned && CommanderLevel < offer.RequiredLevel;
            var badge = card.Find("Catalog Level Badge");
            badge.gameObject.SetActive(locked);
            if (locked)
                badge.Find("Level").GetComponent<TMP_Text>().text = offer.RequiredLevel.ToString();
            card.Find("Owned Check").gameObject.SetActive(owned);

            var showPrice = !owned && !locked && price.Amount > 0;
            status.gameObject.SetActive(showPrice);
            if (showPrice)
            {
                status.Find("Price Currency").GetComponent<Image>().sprite = CurrencyIcon(price.Currency);
                status.Find("Price or Status").GetComponent<TMP_Text>().text = price.Amount.ToString();
            }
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
            float margin = GlassMenuHeader.TopInset(canvasSize) + 14f;
            float side = Mathf.Min(35f, canvasSize.x * .020f);
            _catalogFrame.offsetMin = new Vector2(side, 55f);
            _catalogFrame.offsetMax = new Vector2(-side, -margin);
        }

        private void LayoutGrid()
        {
            _viewportSize = _scroll.viewport.rect.size;
            var width = Mathf.Max(1f, (_viewportSize.x - _grid.padding.horizontal - (Columns - 1) * Gap) / Columns);
            var height = Mathf.Max(1f, (_viewportSize.y - _grid.padding.vertical - (VisibleRows - 1) * Gap) / VisibleRows);
            var cell = new Vector2(width, height);
            _grid.cellSize = cell;
            foreach (var (offer, status) in _cards)
            {
                if (offer.Weapon != null && offer.CatalogArt != null)
                {
                    var artwork = (RectTransform)status.parent.Find("Item Artwork Bounds");
                    artwork.sizeDelta = GlassUiStyle.FitCatalogWeaponArt(offer.CatalogArt.rect.size, cell);
                }
            }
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
                PearlShopArt + "catalog-rim", 39f);
            border.fillCenter = false;

            var back = Area("Shop Details Close", _previewPanel, .019f, .869f, .257f, .981f);
            BindButton(ShopChrome(back, PearlCatalogArt + "tab", GlassUiStyle.PearlTabBorder, .95f), CloseDetails);
            Picture("Back Icon", back, new Vector2(.07f, .22f), new Vector2(.22f, .78f),
                LoadSprite(GlassUiStyle.BackIcon, false));
            _backToCatalogLabel = PearlLabel("Back to Catalog Label", back, .24f, .09f, .96f, .91f, 29,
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
            _detailPanel = Area("Shop Item Details", sidebar, .024f, .18f, .976f, .979f);
            var descriptionPlate = Area("Description Plate", _detailPanel, 0f, .488f, 1f, 1f);
            Picture(descriptionPlate, PearlCatalogArt + "description", false);
            _detailName = PearlLabel("Item Details Name", descriptionPlate, .047f, .72f, .954f, .95f, 53,
                string.Empty, GameTextRole.Button, TextAlignmentOptions.MidlineLeft);
            _description = PearlLabel("Item Description", descriptionPlate, .047f, .149f, .95f, .69f, 35,
                string.Empty, GameTextRole.Body, TextAlignmentOptions.TopLeft);
            _description.fontSizeMin = 19f;
            _statsSection = Area("Weapon Stats", _detailPanel, 0f, .151f, 1f, .454f);
            _ownedStats = new[]
            {
                CreateStatRow("Damage", 0, 1, 0),
                CreateStatRow("Accuracy", 1, 1, 1),
                CreateStatRow("Ammo", 0, 0, 2),
                CreateStatRow("Radius", 1, 0, 3)
            };

            _actions = Area("Item Payments", _detailPanel, 0f, .012f, 1f, .139f);
            _purchaseCaption = PearlLabel("Purchase Caption", _actions, .36f, 0f, .64f, 1f, 30,
                Text("shop.buy"), GameTextRole.Button);
            _primaryButton = CreatePaymentButton("Purchase Primary", _actions, Vector2.zero, new Vector2(.36f, 1f),
                () => ShowPurchaseConfirmation(_selected.Primary), compactPrice: true);
            _secondaryButton = CreatePaymentButton("Purchase Secondary", _actions, new Vector2(.64f, 0f), Vector2.one,
                () => ShowPurchaseConfirmation(_selected.Secondary), compactPrice: true);
        }

        private void ShowDetails(Offer offer)
        {
            _selected = offer;
            _detailPanel.gameObject.SetActive(true);
            _detailName.text = offer.Name;
            foreach (var (cardOffer, status) in _cards)
            {
                var art = cardOffer == offer ? "card-selected" : "card";
                status.parent.GetComponent<Image>().sprite = LoadChrome(PearlCatalogArt + art, GlassUiStyle.PearlCardBorder);
            }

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
            _actions.gameObject.SetActive(!owned && (offer.Primary.Amount > 0 || offer.Secondary.Amount > 0));
            bool levelLocked = CommanderLevel < offer.RequiredLevel;
            RenderPayment(_primaryButton, offer.Primary, !owned, levelLocked);
            RenderPayment(_secondaryButton, offer.Secondary, !owned, levelLocked);
            bool both = offer.Primary.Amount > 0 && offer.Secondary.Amount > 0;
            _purchaseCaption.rectTransform.anchorMin = new Vector2(both ? .35f : .14f, 0f);
            _purchaseCaption.rectTransform.anchorMax = new Vector2(both ? .65f : .56f, 1f);
            SetPaymentPosition(_primaryButton, both ? .01f : .56f);
            SetPaymentPosition(_secondaryButton, both ? .65f : .56f);
        }

        private void CloseDetails()
        {
            _videoPlayer.Stop();
            _previewPanel.gameObject.SetActive(false);
            _catalogColumn.gameObject.SetActive(true);
        }

        private PaymentButton CreatePaymentButton(string name, RectTransform parent, Vector2 min, Vector2 max, Action click,
            bool compactPrice = false)
        {
            var rect = CreateRect(name, parent, min, max, Center, Vector2.zero, Vector2.zero);
            var image = compactPrice
                ? Picture(rect, GlassUiStyle.Sprite(PearlCatalogArt + "tab-selected", GlassUiStyle.PearlTabBorder), false)
                : Picture(rect, SettingsPearlArt + "primary", false);
            var button = BindButton(image, click);
            if (!compactPrice)
            {
                var divider = SatinMenuStyle.Detail(rect, "Currency Divider", new Vector2(.49f, .24f),
                    new Vector2(.49f, .76f), new Color32(24, 81, 122, 105));
                divider.rectTransform.sizeDelta = new Vector2(2f, 0f);
                var inlineIcon = Picture("Currency", rect, new Vector2(.514f, .075f), new Vector2(.69f, .925f), _whiteSprite);
                var inlinePrice = PearlLabel("Price", rect, .70f, .14f, .93f, .86f, 36, string.Empty,
                    GameTextRole.Numeric, TextAlignmentOptions.MidlineLeft);
                inlinePrice.enableAutoSizing = true;
                inlinePrice.fontSizeMin = 22f;
                inlinePrice.fontSizeMax = 36f;
                var inlineCaption = PearlLabel("Buy Label", rect, .07f, .14f, .46f, .86f, 32, Text("shop.buy"), GameTextRole.Button);
                inlineCaption.enableAutoSizing = true;
                inlineCaption.fontSizeMin = 20f;
                inlineCaption.fontSizeMax = 32f;
                return new PaymentButton(button, inlineIcon, inlinePrice, null);
            }

            image.type = Image.Type.Sliced;
            var icon = Picture("Currency", rect, new Vector2(.055f, .025f), new Vector2(.43f, .975f), _whiteSprite);
            var label = PearlLabel("Price", rect, .43f, .07f, .91f, .93f, 37, string.Empty, GameTextRole.Numeric,
                TextAlignmentOptions.Center);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            var lockIcon = Picture("Purchase Lock", rect, new Vector2(.79f, .54f), new Vector2(.96f, .94f), PurchaseLockSprite());
            return new PaymentButton(button, icon, label, lockIcon);
        }

        private Sprite PurchaseLockSprite() => LoadSprite("UI/Generated/Campaign/SectorView/planet-lock", false);

        private static void SetPaymentPosition(PaymentButton button, float left)
        {
            var rect = (RectTransform)button.Button.transform;
            rect.anchorMin = new Vector2(left, .06f);
            rect.anchorMax = new Vector2(left + .34f, .94f);
        }

        private void RenderPayment(PaymentButton button, Price price, bool visible, bool levelLocked = false)
        {
            button.Button.gameObject.SetActive(visible && price.Amount > 0);
            button.Icon.sprite = CurrencyIcon(price.Currency);
            button.Label.text = price.Amount.ToString();
            if (button.LockIcon == null)
                return;

            bool available = !levelLocked && CanAfford(price);
            button.Label.color = !available && !levelLocked ? SciFiTextStyle.PearlWarningText : SatinMenuStyle.Ink;
            button.LockIcon.gameObject.SetActive(levelLocked);
            bool cool = price.Currency != Currency.Coins;
            button.Button.image.material = cool
                ? GetPaymentMaterial(ref _bluePaymentMaterial, cool: true)
                : GetPaymentMaterial(ref _goldPaymentMaterial, cool: false);
        }

        private static Material GetPaymentMaterial(ref Material material, bool cool)
        {
            if (material == null)
            {
                var shader = Resources.Load<Shader>(PearlShopArt + "payment-plate");
                if (shader == null || !shader.isSupported) return null;
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                material.SetFloat(CoolPaymentTint, cool ? 1f : 0f);
            }
            return material;
        }

        private void BuildPurchaseConfirmation(Transform root)
        {
            var overlay = CreatePanel("Shop Purchase Confirmation Overlay", root, Vector2.zero, Vector2.one, Center,
                Vector2.zero, Vector2.zero, GlassUiStyle.Scrim);
            _purchaseConfirmationRoot = overlay.gameObject;
            BindButton(overlay, HidePurchaseConfirmation, tint: false);
            var card = CreateRect("Shop Purchase Confirmation Card", overlay.transform, Center, Center, Center,
                new Vector2(780f, 440f), Vector2.zero);
            var frame = card.gameObject.AddComponent<Image>();
            CompactDialogStyle.ApplyFrame(frame);
            BlockClick(frame);
            CompactDialogStyle.AddClose(card, "Shop Confirmation Close", HidePurchaseConfirmation, topInset: 8f);
            var heading = PearlLabel("Purchase Confirmation Heading", card, .12f, .81f, .88f, .967f, 39,
                Text("shop.confirmationTitle"), GameTextRole.Button);
            heading.enableAutoSizing = true;
            heading.fontSizeMin = 24f;
            heading.fontSizeMax = 39f;

            var summary = CompactDialogStyle.AddBody(card, "Purchase Summary");
            PearlLabel("Purchase Item Label", summary, .09f, .70f, .91f, .89f, 29,
                Text("shop.purchaseItem"), GameTextRole.Body).color = new Color32(64, 87, 120, 255);
            _purchaseItemName = PearlLabel("Confirm Item", summary, .07f, .40f, .93f, .70f, 48,
                string.Empty, GameTextRole.Button);
            _purchaseItemName.textWrappingMode = TextWrappingModes.Normal;
            _purchaseItemName.enableAutoSizing = true;
            _purchaseItemName.fontSizeMin = 27f;
            _purchaseItemName.fontSizeMax = 48f;
            _confirmButton = CreatePaymentButton("Shop Confirm Purchase", summary, new Vector2(.245f, .095f),
                new Vector2(.755f, .365f), ConfirmPurchase);
            _purchaseConfirmationRoot.SetActive(false);
        }

        private void ShowPurchaseConfirmation(Price price)
        {
            if (!CanBuy(_selected, price))
                return;
            _pending = price;
            _purchaseItemName.text = _selected.Name;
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

        private bool CanAfford(Price price) => AppServices.IsAdminModeEnabled || (price.Currency switch
        {
            Currency.Coins => _economy.CanSpend(price.Amount),
            Currency.Crystals => _economy.CanSpendPremium(price.Amount),
            _ => Balance(price.Currency) >= price.Amount
        });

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
            var previousTokens = wardrobe.tokens;
            if (!wardrobe.Buy(offer.Gear.id, offer.Slot, AppServices.IsAdminModeEnabled))
                return false;

            try
            {
                AppServices.SaveService.Save(Save);
                return true;
            }
            catch (Exception error) when (error is System.IO.IOException || error is UnauthorizedAccessException)
            {
                wardrobe.tokens = previousTokens;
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
            if (AppServices.IsAdminModeEnabled)
                return true;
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
            var (_, label, value) = GlassUiStyle.BuildPearlStatChip(row, GlassUiStyle.PearlStatIcon(iconIndex),
                string.Empty, 27, 35);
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
            if (path.StartsWith(PearlCatalogArt, StringComparison.Ordinal))
                return GlassUiStyle.Sprite(path);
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

        private static TMP_Text PearlLabel(string name, Transform parent, float left, float bottom, float right, float top,
            int size, string value, GameTextRole role, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var label = Area(name, parent, left, bottom, right, top).gameObject.AddComponent<TextMeshProUGUI>();
            SciFiTextStyle.ApplyPearlCatalog(label, role, size, alignment);
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.text = value;
            return label;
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
