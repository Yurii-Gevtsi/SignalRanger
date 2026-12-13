using System;
using System.Collections.Generic;
using Game.Core.Localization;
using Game.Data.Save;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    public sealed class GlassMenuHeader : MonoBehaviour
    {
        private static readonly Vector2 Center = Vector2.one * .5f;
        private static readonly Vector2 Left = new(0f, 1f);
        private static readonly Vector2 Right = Vector2.one;
        private readonly List<(RectTransform Rect, Vector2 Size, Vector2 Offset)> _parts = new();
        private const string Art = "UI/Generated/TopBar/";
        private const float NavigationHeight = 82f;
        private const float WalletHeight = 94f;
        private const float RowCenter = 64f;
        private static readonly Vector2 LevelPosition = new(650f, -RowCenter + NavigationHeight * .5f);
        private RectTransform _parent;
        private RectTransform _bounds;
        private Canvas _canvas;
        private Vector2 _lastSize;
        private Rect _lastSafeArea;
        private TMP_Text _shopSection;

        public TMP_Text Title { get; private set; }
        internal RectTransform SettingsControl { get; private set; }

        private static float LayoutScale(Vector2 size) => Mathf.Min(size.x / 1920f, size.y / 1080f);

        // Lowest edge of the currency controls, measured from the top of the safe area.
        internal static float TopInset(Vector2 parentSize) => 121f * LayoutScale(parentSize);

        public static GlassMenuHeader Create(Transform parent, string name, string title, Action back,
            Action onTitle = null, string backName = null, bool wideNavigation = false)
        {
            var rect = Rect(name + " Header", parent, Vector2.zero, Vector2.one);
            var header = rect.gameObject.AddComponent<GlassMenuHeader>();
            header._bounds = rect;
            header._parent = (RectTransform)parent;
            header._canvas = parent.GetComponentInParent<Canvas>();

            if (title != null)
                header.AddNavigation(name, name + " Title", title, backName ?? name + " Back", back,
                    onTitle, wideNavigation);

            var levelSprite = GlassUiStyle.Sprite(Art + "level");
            var size = AtHeight(levelSprite, NavigationHeight);
            var level = MenuPlayerLevelPanel.Create(rect, name + " Player Level Panel", LevelPosition, size,
                levelSprite, SatinMenuStyle.Ink);
            level.anchorMin = level.anchorMax = Left;
            header._parts.Add((level, size, LevelPosition));
            header.SettingsControl = header.AddSettings(name + " Settings");
            header.Layout();
            return header;
        }

        internal void AddBreadcrumb(string name, string backName, Action back, string section)
        {
            AddNavigation(name, "Campaign Sector Header", section, backName, back);
            Layout();
        }

        internal void SetBreadcrumbSection(string title) => Title.text = title;

        internal void SetShopSection(string title) => _shopSection.text = title ?? string.Empty;

        private void AddNavigation(string name, string titleName, string title, string backName, Action back,
            Action onTitle = null, bool wide = false)
        {
            var sprite = GlassUiStyle.Sprite(Art + (wide ? "navigation_shop" : "navigation_compact"));
            var size = AtHeight(sprite, NavigationHeight);
            var plate = Part(name + " Title Panel", Left, size, new Vector2(24f, -RowCenter + size.y * .5f));
            var plateImage = Picture(plate, sprite, false);
            if (onTitle != null)
                BindButton(plateImage, onTitle);
            if (back != null)
            {
                var target = HitArea(Rect(backName, plate, Vector2.zero, new Vector2(66f / size.x, 1f)), back);
                Picture(Rect("Back Icon", target.transform, new Vector2(.23f, .22f), new Vector2(.92f, .78f)),
                    Art + "back_arrow");
            }

            var titleStart = (back == null ? 24f : 68f) / size.x;
            Title = Text(titleName, plate, new Vector2(titleStart, .08f), new Vector2(wide ? .482f : .81f, .92f),
                title, 36, GameTextRole.Button, TextAlignmentOptions.MidlineLeft);
            Title.color = SatinMenuStyle.Ink;
            if (wide)
            {
                _shopSection = Text(name + " Section", plate, new Vector2(.53f, .08f), new Vector2(.86f, .92f),
                    string.Empty, 36, GameTextRole.Button, TextAlignmentOptions.MidlineLeft);
                _shopSection.color = SatinMenuStyle.Ink;
            }
        }

        public void BindCommanderBalances(string coinsName, string premiumName, ResourceInfoPopupController popup,
            Action openShop = null, string arenaName = null, string matterName = null)
        {
            AddBalance(coinsName, 3, GlassUiStyle.Sprite("UI/Shop/coin"), string.Empty, GameTextRole.CurrencyGold, openShop,
                icon => popup.BindResourceIcon(icon, ResourceInfoKind.Coins), premium: false);
            AddBalance(premiumName, 2, GlassUiStyle.Sprite("UI/Shop/vip_coin"), string.Empty, GameTextRole.CurrencyCrystal, openShop,
                icon => popup.BindResourceIcon(icon, ResourceInfoKind.Crystals), premium: true);
            BindSavedBalance(arenaName ?? _bounds.name + " Arena Tokens", 1, GlassUiStyle.Sprite(PortalWalletDisplay.TokenIcon),
                "shop.arenaTokens", GameTextRole.CurrencyGold, save => save.economy.arenaGlory, popup, openShop);
            BindSavedBalance(matterName ?? _bounds.name + " Dark Matter", 0, PortalWalletDisplay.MatterSprite,
                PortalWalletDisplay.MatterLabel, GameTextRole.CurrencyCrystal, PortalWalletDisplay.Matter, popup, openShop);
        }

        private void BindSavedBalance(string name, int slot, Sprite icon, string key, GameTextRole role,
            Func<SaveData, int> balance, ResourceInfoPopupController popup, Action openShop)
        {
            string CurrentBalance() => AppServices.SaveService?.Current is { } save
                ? balance(save).ToString() : string.Empty;
            var label = AddBalance(name, slot, icon, CurrentBalance(), role, openShop,
                image => popup.BindMessage(image, () => GameText.Localized(key, string.Empty), CurrentBalance));
            CurrencyBalanceText.BindSaved(label, balance);
        }

        public TMP_Text AddBalance(string name, int indexFromRight, Sprite icon, string value, GameTextRole role,
            Action plus = null, Action<Image> bindIcon = null, bool? premium = null)
        {
            var sprite = GlassUiStyle.Sprite(Art + "currency_panel");
            var size = AtHeight(sprite, WalletHeight);
            var wallet = Part(name, Right, size,
                new Vector2(-108f - indexFromRight * (size.x + 12f), -RowCenter + size.y * .5f));
            Picture(wallet, sprite, false);
            var iconImage = Picture(Rect("Currency Icon", wallet, new Vector2(.084f, .22f), new Vector2(.293f, .79f)), icon);
            bindIcon?.Invoke(iconImage);
            if (plus != null)
                HitArea(Rect("Plus", wallet, new Vector2(.782f, .26f), new Vector2(.947f, .73f)), plus);

            var label = Text(name + " Value", wallet, new Vector2(.35f, .08f), new Vector2(.77f, .92f),
                value, 36, role, TextAlignmentOptions.Center);
            label.color = SatinMenuStyle.Ink;
            if (premium.HasValue)
                CurrencyBalanceText.Bind(label, premium.Value);
            Layout();
            return label;
        }

        private static Vector2 AtHeight(Sprite sprite, float height)
            => new(height * sprite.rect.width / sprite.rect.height, height);

        private RectTransform AddSettings(string name)
        {
            var control = Part(name, Right, new Vector2(70f, 70f), new Vector2(-24f, -RowCenter + 35f));
            BindButton(Picture(control, SatinMenuStyle.Art + "settings-base"), () => SettingsScreenController.Open(null));
            var glyph = Picture(Rect("Icon", control, Vector2.one * .22f, Vector2.one * .78f), GlassUiStyle.SettingsIcon);
            glyph.color = SatinMenuStyle.Ink;
            return control;
        }

        private static Image HitArea(RectTransform rect, Action click)
        {
            var image = Picture(rect, (Sprite)null);
            image.color = Color.clear;
            BindButton(image, click);
            rect.GetComponent<Button>().transition = Selectable.Transition.None;
            return image;
        }

        private RectTransform Part(string name, Vector2 anchor, Vector2 size, Vector2 offset)
        {
            var rect = Rect(name, _bounds, anchor, anchor);
            rect.pivot = anchor;
            _parts.Add((rect, size, offset));
            return rect;
        }

        private void OnEnable() => Canvas.preWillRenderCanvases += RefreshLayout;
        private void OnDisable() => Canvas.preWillRenderCanvases -= RefreshLayout;

        private void RefreshLayout()
        {
            if (_parent == null) return;
            var safe = SafeArea();
            if (_lastSize != _parent.rect.size || _lastSafeArea != safe)
                Layout();
        }

        private Rect SafeArea() => _canvas == null || _canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? new Rect(0f, 0f, Screen.width, Screen.height) : Screen.safeArea;

        private void Layout()
        {
            _lastSize = _parent.rect.size;
            _lastSafeArea = SafeArea();
            var screen = new Vector2(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
            _bounds.anchorMin = _lastSafeArea.min / screen;
            _bounds.anchorMax = _lastSafeArea.max / screen;
            var scale = LayoutScale(Vector2.Scale(_lastSize, _lastSafeArea.size / screen));
            foreach (var (rect, size, offset) in _parts)
            {
                rect.sizeDelta = size * scale;
                rect.anchoredPosition = offset * scale;
            }
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = Center;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Image Picture(RectTransform rect, string path, bool preserveAspect = true)
            => Picture(rect, GlassUiStyle.Sprite(path), preserveAspect);

        private static Image Picture(RectTransform rect, Sprite sprite, bool preserveAspect = true)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = preserveAspect;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text Text(string name, Transform parent, Vector2 min, Vector2 max, string value,
            int size, GameTextRole role, TextAlignmentOptions alignment)
        {
            var label = Rect(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
            SciFiTextStyle.Apply(label, role, size, alignment);
            label.enableAutoSizing = true;
            label.fontSizeMin = 12;
            label.fontSizeMax = size;
            label.verticalAlignment = VerticalAlignmentOptions.Geometry;
            label.overflowMode = TextOverflowModes.Truncate;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.text = value;
            return label;
        }

        private static void BindButton(Image image, Action click)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => click());
        }
    }
}
