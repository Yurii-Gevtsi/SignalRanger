using System;
using System.Collections.Generic;
using Game.Core.Battle;
using Game.Core.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Battle
{
    public sealed partial class BattleHudView
    {
        private const int ArsenalColumns = 6;
        private const int ArsenalVisibleRows = 3;
        private const float ArsenalCardGap = 11f;
        private const float ShopCardAspect = 224f / 160f;
        private const string UnlimitedUsesSymbol = "∞";
        private static readonly Vector2 Center = Vector2.one * .5f;
        private static readonly Color ArsenalScrim = new Color32(5, 20, 41, 184);
        private static readonly Color StatGold = new Color32(135, 79, 13, 255);
        private static readonly string[] ArsenalTabKeys = { "shop.filterAll", "shop.filterEngineering", "shop.filterCombat" };

        private enum ArsenalCategory { All, Engineering, Combat }

        private GameObject _arsenalRoot;
        private ScrollRect _arsenalScrollRect;
        private RectTransform _arsenalItemsRoot;
        private Vector2 _arsenalViewportSize;
        private IReadOnlyList<BattleWeaponHudItem> _arsenalWeapons = Array.Empty<BattleWeaponHudItem>();
        private int _arsenalSelectedIndex = -1;
        private bool _arsenalNeedsRefresh = true;
        private ArsenalCategory _arsenalCategory;
        private TMP_Text _arsenalTitle;
        private readonly Image[] _arsenalTabs = new Image[ArsenalTabKeys.Length];
        private readonly TMP_Text[] _arsenalTabLabels = new TMP_Text[ArsenalTabKeys.Length];
        private Sprite _tabSprite;
        private Sprite _selectedTabSprite;
        private Sprite _cardSprite;
        private Sprite _selectedCardSprite;
        private Sprite _usesReadySprite;
        private Sprite _usesSpentSprite;
        private readonly Dictionary<string, Rect> _arsenalIconBounds = new(StringComparer.Ordinal);
        private readonly Dictionary<string, Sprite> _arsenalIcons = new(StringComparer.Ordinal);

        private GameObject _weaponDetailsRoot;
        private TMP_Text _weaponDetailsName;
        private TMP_Text _weaponDetailsDescription;
        private readonly (TMP_Text Label, TMP_Text Value)[] _weaponDetailsStats = new (TMP_Text, TMP_Text)[4];

        private void BuildArsenal(Transform root)
        {
            LoadArsenalIconBounds();
            _tabSprite = LoadResourceSprite(PearlArt + "tab", GlassUiStyle.PearlTabBorder);
            _selectedTabSprite = LoadResourceSprite(PearlArt + "tab-selected", GlassUiStyle.PearlTabBorder);
            _cardSprite = LoadResourceSprite(PearlArt + "card", GlassUiStyle.PearlCardBorder);
            _selectedCardSprite = LoadResourceSprite(PearlArt + "card-selected", GlassUiStyle.PearlCardBorder);
            _usesReadySprite = LoadResourceSprite(PearlArt + "uses-ready", Vector4.zero);
            _usesSpentSprite = LoadResourceSprite(PearlArt + "uses-spent", Vector4.zero);

            var overlay = ArsenalImage("Arsenal Overlay", root, Vector2.zero, Vector2.one, _whiteSprite, ArsenalScrim);
            _arsenalRoot = overlay.gameObject;
            BindArsenalButton(overlay, () => SetArsenalVisible(false), tintOnPress: false);

            var frameArt = LoadResourceSprite(PearlArt + "frame", Vector4.zero);
            var frame = ArsenalImage("Arsenal Window", overlay, new Vector2(.03f, .019f), new Vector2(.97f, .985f),
                frameArt, Color.white);
            frame.raycastTarget = true;
            _arsenalTitle = ArsenalText("Arsenal Title", frame, new Vector2(.31f, .887f), new Vector2(.69f, .978f), 65);
            AddArsenalClose("Close Arsenal", frame, new Vector2(.954f, .896f), 72f, "shell-close",
                () => SetArsenalVisible(false));

            for (var i = 0; i < _arsenalTabs.Length; i++)
            {
                var category = (ArsenalCategory)i;
                var left = .041f + .307f * i;
                var tab = ArsenalImage("Arsenal Tab " + category, frame, new Vector2(left, .771f),
                    new Vector2(left + .296f, .853f), _tabSprite, Color.white, Image.Type.Sliced);
                tab.pixelsPerUnitMultiplier = .70f;
                BindArsenalButton(tab, () => SetArsenalCategory(category));
                _arsenalTabs[i] = tab;
                var tabIcon = category switch
                {
                    ArsenalCategory.Engineering => LoadArsenalIcon("titanium_barrier"),
                    ArsenalCategory.Combat => LoadArsenalIcon("impulse"),
                    _ => LoadResourceSprite(PearlArt + "filter-grid", Vector4.zero)
                };
                var icon = ArsenalImage("Category Icon", tab, new Vector2(category == ArsenalCategory.All ? .26f : .16f, .235f),
                    new Vector2(category == ArsenalCategory.All ? .43f : .36f, .765f),
                    tabIcon, Color.white);
                icon.preserveAspect = true;
                _arsenalTabLabels[i] = ArsenalText("Category Label", tab, new Vector2(category == ArsenalCategory.All ? .48f : .39f, .10f),
                    new Vector2(.91f, .92f), 36, TextAlignmentOptions.MidlineLeft);
            }

            var viewport = ArsenalImage("Arsenal Weapon Carousel Viewport", frame, new Vector2(.028f, .044f),
                new Vector2(.947f, .747f), _whiteSprite, Color.clear);
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            _arsenalScrollRect = viewport.gameObject.AddComponent<ScrollRect>();
            _arsenalScrollRect.horizontal = false;
            _arsenalScrollRect.movementType = ScrollRect.MovementType.Clamped;
            _arsenalScrollRect.viewport = viewport.rectTransform;
            _arsenalItemsRoot = CreateRect("Arsenal Items", viewport, Vector2.up, Vector2.one,
                new Vector2(.5f, 1f), Vector2.zero, Vector2.zero);
            _arsenalScrollRect.content = _arsenalItemsRoot;
            AddArsenalScrollbar(frame);

            BuildWeaponDetailsCard(overlay.transform);
            _arsenalRoot.SetActive(false);
        }

        private void AddArsenalScrollbar(Image frame)
        {
            var track = ArsenalImage("Arsenal Scroll Track", frame, new Vector2(.957f, .061f),
                new Vector2(.981f, .755f), LoadResourceSprite(PearlArt + "scroll-track", Vector4.zero), Color.white);
            track.raycastTarget = true;
            var area = CreateRect("Sliding Area", track, new Vector2(.14f, .069f), new Vector2(.86f, .924f),
                Center, Vector2.zero, Vector2.zero);
            var handle = ArsenalImage("Arsenal Scroll Thumb", area, Vector2.zero, Vector2.one,
                LoadResourceSprite(PearlArt + "scroll-thumb", new Vector4(0f, 21f, 0f, 21f)),
                Color.white, Image.Type.Sliced);
            handle.raycastTarget = true;
            var scrollbar = track.gameObject.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handle.rectTransform;
            scrollbar.targetGraphic = handle;
            _arsenalScrollRect.verticalScrollbar = scrollbar;
            _arsenalScrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        private void ToggleArsenal()
        {
            if (_arsenalButton.interactable)
                SetArsenalVisible(!_arsenalRoot.activeSelf);
        }

        private void SetArsenalVisible(bool visible)
        {
            if (_arsenalRoot.activeSelf == visible)
                return;

            _arsenalRoot.SetActive(visible);
            _settingsControl.SetActive(!visible);
            if (visible)
            {
                _arsenalTitle.text = GameText.ArsenalTitle();
                for (var i = 0; i < _arsenalTabs.Length; i++)
                    _arsenalTabLabels[i].text = GameText.Localized(ArsenalTabKeys[i], string.Empty);
                SetArsenalCategory(ArsenalCategory.All);
            }
            else
            {
                HideWeaponDetails();
            }

            ArsenalVisibilityChanged?.Invoke(visible);
        }

        private void SetArsenalCategory(ArsenalCategory category)
        {
            _arsenalNeedsRefresh |= _arsenalCategory != category;
            _arsenalCategory = category;
            for (var i = 0; i < _arsenalTabs.Length; i++)
                _arsenalTabs[i].sprite = i == (int)category ? _selectedTabSprite : _tabSprite;
            RenderArsenalEntries();
        }

        private void RenderArsenal(in BattleHudState state)
        {
            if (!state.CanOpenArsenal)
                SetArsenalVisible(false);

            if (!ReferenceEquals(_arsenalWeapons, state.ArsenalWeapons) || _arsenalSelectedIndex != state.SelectedWeaponIndex)
            {
                _arsenalWeapons = state.ArsenalWeapons;
                _arsenalSelectedIndex = state.SelectedWeaponIndex;
                _arsenalNeedsRefresh = true;
            }

            if (_arsenalRoot.activeSelf)
                RenderArsenalEntries();
        }

        private void RenderArsenalEntries()
        {
            var viewportSize = _arsenalScrollRect.viewport.rect.size;
            if (!_arsenalNeedsRefresh && viewportSize == _arsenalViewportSize)
                return;
            _arsenalNeedsRefresh = false;
            _arsenalViewportSize = viewportSize;
            for (var i = _arsenalItemsRoot.childCount - 1; i >= 0; i--)
            {
                var card = _arsenalItemsRoot.GetChild(i).gameObject;
                card.SetActive(false);
                Destroy(card);
            }

            var cardHeight = Mathf.Min(viewportSize.y / ArsenalVisibleRows - ArsenalCardGap,
                (viewportSize.x / ArsenalColumns - ArsenalCardGap) / ShopCardAspect);
            var cardSize = new Vector2(cardHeight * ShopCardAspect, cardHeight);
            var visibleCount = 0;
            foreach (var item in _arsenalWeapons)
            {
                if (_arsenalCategory == ArsenalCategory.All || item.IsCombat == (_arsenalCategory == ArsenalCategory.Combat))
                    AddArsenalWeapon(item, visibleCount++, cardSize);
            }

            var rows = Mathf.CeilToInt(visibleCount / (float)ArsenalColumns);
            _arsenalItemsRoot.sizeDelta = Vector2.up * (rows * (cardSize.y + ArsenalCardGap));
            _arsenalScrollRect.StopMovement();
            _arsenalItemsRoot.anchoredPosition = Vector2.zero;
        }

        private void AddArsenalWeapon(BattleWeaponHudItem item, int visibleIndex, Vector2 cardSize)
        {
            var row = visibleIndex / ArsenalColumns;
            var column = visibleIndex % ArsenalColumns;
            var topCenter = new Vector2(.5f, 1f);
            var slot = ArsenalImage($"Weapon {item.Index + 1}", _arsenalItemsRoot, topCenter, topCenter,
                item.Index == _arsenalSelectedIndex ? _selectedCardSprite : _cardSprite, Color.white, Image.Type.Sliced);
            slot.pixelsPerUnitMultiplier = .86f;
            var layout = slot.rectTransform;
            layout.pivot = topCenter;
            layout.sizeDelta = cardSize;
            layout.anchoredPosition = new Vector2(
                (column - (ArsenalColumns - 1) * .5f) * (cardSize.x + ArsenalCardGap),
                -ArsenalCardGap * .5f - row * (cardSize.y + ArsenalCardGap));

            var name = ArsenalText("Weapon Name", slot, new Vector2(.045f, .786f), new Vector2(.955f, .955f), 33);
            name.text = item.Label;
            var artCenter = new Vector2(.42f, .43f);
            var icon = ArsenalImage("Weapon Icon", slot, artCenter, artCenter,
                LoadArsenalIcon(item.IconId), item.IsUsable ? Color.white : new Color(1f, 1f, 1f, .48f));
            icon.preserveAspect = true;
            icon.enabled = icon.sprite != null;
            if (icon.enabled)
                icon.rectTransform.sizeDelta = GlassUiStyle.FitCatalogWeaponArt(icon.sprite.rect.size, cardSize, .78f);
            AddArsenalAmmo(slot, item);

            var detailsHold = slot.gameObject.AddComponent<WeaponDetailsLongPressRelay>();
            detailsHold.Configure(() => ShowWeaponDetails(item), null);
            var button = BindArsenalButton(slot, () =>
            {
                if (detailsHold.ConsumeClick())
                    return;
                SetArsenalVisible(false);
                WeaponSelected?.Invoke(item.Index);
            });
            var colors = button.colors;
            colors.disabledColor = Color.white;
            button.colors = colors;
            button.interactable = item.IsUsable;
        }

        private void AddArsenalAmmo(Image slot, BattleWeaponHudItem item)
        {
            var bottom = new Vector2(.82f, .085f);
            var top = new Vector2(.966f, .775f);
            if (!item.HasLimitedAmmo)
            {
                var infinity = ArsenalText("Unlimited Uses", slot, bottom, top, 37);
                infinity.text = UnlimitedUsesSymbol;
                return;
            }

            var stack = CreateRect("Uses Stack", slot, bottom, top, Center, Vector2.zero, Vector2.zero);
            var step = Mathf.Min(18f, stack.rect.height / Mathf.Max(1, item.AmmoCapacity));
            var width = stack.rect.width * .93f;
            var used = item.AmmoCapacity - Mathf.Clamp(item.AmmoRemaining, 0, item.AmmoCapacity);
            for (var i = 0; i < item.AmmoCapacity; i++)
            {
                var active = i >= used;
                var capsule = ArsenalImage(active ? "Use Ready" : "Use Spent", stack, Center, Center,
                    active ? _usesReadySprite : _usesSpentSprite, Color.white);
                capsule.rectTransform.sizeDelta = new Vector2(width, step * .79f);
                capsule.rectTransform.anchoredPosition = Vector2.up * ((item.AmmoCapacity - 1) * .5f - i) * step;
            }
        }

        private void BuildWeaponDetailsCard(Transform parent)
        {
            var overlay = ArsenalImage("Battle Weapon Details Overlay", parent, Vector2.zero, Vector2.one,
                _whiteSprite, new Color32(5, 13, 25, 133));
            overlay.raycastTarget = true;
            _weaponDetailsRoot = overlay.gameObject;
            var card = ArsenalImage("Battle Weapon Details", overlay, Center, Center,
                LoadResourceSprite(PearlArt + "detail", GlassUiStyle.PearlDetailsBorder), Color.white, Image.Type.Sliced);
            card.rectTransform.sizeDelta = new Vector2(806f, 650f);
            overlay.gameObject.AddComponent<WeaponDetailsOverlayClickHandler>().Configure(card.rectTransform, HideWeaponDetails);
            var description = ArsenalImage("Description Plate", card, new Vector2(.025f, .405f), new Vector2(.975f, .976f),
                LoadResourceSprite(PearlArt + "description", Vector4.zero), Color.white);
            _weaponDetailsName = ArsenalText("Battle Weapon Details Name", description, new Vector2(.053f, .681f),
                new Vector2(.908f, .951f), 62, TextAlignmentOptions.MidlineLeft);
            _weaponDetailsDescription = ArsenalText("Battle Weapon Details Description", description, new Vector2(.053f, .131f),
                new Vector2(.944f, .643f), 38, TextAlignmentOptions.TopLeft, GameTextRole.Body);
            _weaponDetailsDescription.textWrappingMode = TextWrappingModes.Normal;

            var stats = CreateRect("Weapon Stats Section", card, new Vector2(.032f, .065f), new Vector2(.968f, .367f), Center,
                Vector2.zero, Vector2.zero);
            var statChip = LoadResourceSprite(PearlArt + "stat-chip", Vector4.zero);
            for (var i = 0; i < _weaponDetailsStats.Length; i++)
            {
                var left = i % 2 * .51f;
                var bottom = i < 2 ? .525f : 0f;
                var chip = ArsenalImage("Stat", stats, new Vector2(left, bottom), new Vector2(left + .49f, bottom + .475f),
                    statChip, Color.white);
                var sprite = GlassUiStyle.PearlStatIcon(i);
                if (sprite != null)
                {
                    var icon = ArsenalImage("Stat Icon", chip, new Vector2(.035f, .13f), new Vector2(.24f, .89f), sprite, Color.white);
                    icon.preserveAspect = true;
                }

                var label = ArsenalText("Stat Label", chip, new Vector2(.27f, .06f), new Vector2(.75f, .94f), 31,
                    TextAlignmentOptions.MidlineLeft);
                var value = ArsenalText("Stat Value", chip, new Vector2(.75f, .06f), new Vector2(.92f, .94f), 37,
                    TextAlignmentOptions.MidlineRight);
                value.color = StatGold;
                _weaponDetailsStats[i] = (label, value);
            }

            AddArsenalClose("Close Weapon Details", card, new Vector2(.932f, .913f), 74f, "detail-close", HideWeaponDetails);
            _weaponDetailsRoot.SetActive(false);
        }

        private void ShowWeaponDetails(BattleWeaponHudItem item)
        {
            _weaponDetailsName.text = item.Label;
            _weaponDetailsDescription.text = item.Description;
            SetWeaponStat(0, item.CoreStatLabelKey, item.DamageValue);
            SetWeaponStat(1, "architect.detail.statAccuracy", item.AccuracyValue);
            SetWeaponStat(2, "architect.detail.statAmmo", item.HasLimitedAmmo ? item.AmmoCapacity : -1f);
            SetWeaponStat(3, "architect.detail.statRadius", item.RadiusValue);
            _weaponDetailsRoot.SetActive(true);
        }

        private void SetWeaponStat(int index, string key, float value)
        {
            var stat = _weaponDetailsStats[index];
            stat.Label.text = GameText.Localized(key, string.Empty);
            var format = Mathf.Abs(value - Mathf.Round(value)) < .01f ? "0" : "0.0";
            stat.Value.text = value < 0f ? UnlimitedUsesSymbol : value.ToString(format);
        }

        private void HideWeaponDetails() => _weaponDetailsRoot.SetActive(false);

        private void AddArsenalClose(string name, Image parent, Vector2 anchor, float size, string art, Action callback)
        {
            var close = ArsenalImage(name, parent, anchor, anchor, LoadResourceSprite(PearlArt + art, Vector4.zero), Color.white);
            close.rectTransform.sizeDelta = Vector2.one * size;
            close.preserveAspect = true;
            BindArsenalButton(close, callback);
            close.transform.SetAsLastSibling();
        }

        private static Image ArsenalImage(string name, Component parent, Vector2 min, Vector2 max, Sprite sprite,
            Color color, Image.Type type = Image.Type.Simple)
        {
            var rect = CreateRect(name, parent, min, max, Center, Vector2.zero, Vector2.zero);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = type;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private TMP_Text ArsenalText(string name, Component parent, Vector2 min, Vector2 max, int size,
            TextAlignmentOptions alignment = TextAlignmentOptions.Center, GameTextRole role = GameTextRole.Button)
        {
            var rect = CreateRect(name, parent, min, max, Center, Vector2.zero, Vector2.zero);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            SciFiTextStyle.ApplyPearlCatalog(text, role, size, alignment);
            return text;
        }

        [Serializable]
        private sealed class ArsenalIconCatalog
        {
            public ArsenalIconEntry[] Icons;
        }

        [Serializable]
        private struct ArsenalIconEntry
        {
            public string Id;
            public float Left;
            public float Bottom;
            public float Right;
            public float Top;
        }

        private void LoadArsenalIconBounds()
        {
            var metadata = Resources.Load<TextAsset>(PearlArt + "catalog-icon-bounds");
            var catalog = metadata != null ? JsonUtility.FromJson<ArsenalIconCatalog>(metadata.text) : null;
            if (catalog?.Icons == null)
                return;

            foreach (var icon in catalog.Icons)
                _arsenalIconBounds[icon.Id] = Rect.MinMaxRect(icon.Left, icon.Bottom, icon.Right, icon.Top);
        }

        // These bounds remove transparent padding while retaining the existing icon texture and skin.
        private Sprite LoadArsenalIcon(string iconId)
        {
            if (_arsenalIcons.TryGetValue(iconId, out var cropped))
                return cropped;

            var source = LoadWeaponSprite(iconId);
            if (source == null || !_arsenalIconBounds.TryGetValue(iconId, out var bounds))
                return source;

            var rect = source.rect;
            var crop = new Rect(rect.x + bounds.x * rect.width, rect.y + bounds.y * rect.height,
                bounds.width * rect.width, bounds.height * rect.height);
            cropped = Sprite.Create(source.texture, crop, Center, source.pixelsPerUnit);
            _arsenalIcons.Add(iconId, cropped);
            return cropped;
        }

        private static Button BindArsenalButton(Image image, Action click, bool tintOnPress = true)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = tintOnPress ? Selectable.Transition.ColorTint : Selectable.Transition.None;
            button.colors = CreateMovementButtonColors();
            button.onClick.AddListener(() => click());
            return button;
        }
    }
}
