using System;
using System.Collections.Generic;
using System.Linq;
using Game.Data.Save;
using Game.App.Dungeon;
using Game.Core.Localization;
using Game.Data;
using Game.Data.Progression;
using Game.Gameplay.Battle.Weapons;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    internal static class PortalWalletDisplay
    {
        internal const string TokenIcon = "UI/Generated/Arena/arena_token";
        internal const string TokenLabel = "shop.dungeonTokens";
        internal const string MatterLabel = "shop.darkMatter";
        internal static readonly Rect IconCrop = new(.051f, .18f, .183f, .64f);
        internal static int Tokens(SaveData save) => save.inventory.portalGear.tokens;
        internal static int Matter(SaveData save) => save.economy.dungeonDarkMatter;

        internal static Sprite MatterSprite => GlassUiStyle.Sprite(SatinMenuStyle.Art + "dark-matter-icon");
    }

    public sealed partial class MenuSceneController
    {
        private enum PortalMenuTab { Cards, Inventory, Shop }

        private const string PortalTabActive = GlassUiStyle.Button;
        private const string PortalTabInactive = GlassUiStyle.Section;
        private const string PortalChargeIcon = PortalArt + "portal_charge";
        private const string PortalSwordIcon = "UI/Weapons/plasma_sword";
        private const string PortalItemFrame = GlassUiStyle.PearlCard;
        private const string PortalSelectedItemFrame = GlassUiStyle.PearlSelectedCard;
        private const float PortalBodyBottom = 0.177f;
        private const float PortalBodyTop = 0.825f;
        private const float PortalStatsRight = 0.181f;
        private const float PortalCollectionLeft = 0.015f;
        private const float PortalCollectionRight = 0.531f;
        private const float PortalHeroCenter = 0.695f;
        // Inventory screens: the raccoon stands on the pedestal between the left and right worn-gear columns.
        private const float PortalInventoryHeroCenter = EquipmentCategories.HeroCenter;
        private const string PortalHallBackground = PortalArt + "portal_ship_workshop";
        private const float PortalInventoryHeroScale = .82f;
        private const int PortalEntryCost = 1;

        private static readonly (PortalMenuTab Tab, string Key, string Art, float Center)[] PortalMenuTabs =
        {
            (PortalMenuTab.Cards, "portalMenu.cards", PortalArt + "portal_nav_cards", 0.058f),
            (PortalMenuTab.Inventory, "portalMenu.inventory", HomeArt + "icon_inventory", 0.849f),
            (PortalMenuTab.Shop, "portalMenu.shop", HomeArt + "icon_shop", 0.942f)
        };

        private PortalMenuTab _portalMenuTab = PortalMenuTab.Inventory;

        private void BuildPortalPageContents(RectTransform page, GlassMenuHeader header)
        {
            _portalInventoryFilter = -1;
            var feet = new Vector2(PortalHeroCenter, 0.272f);
            var raccoon = CreateRect("Portal Raccoon Preview", page, feet, feet, CenterAnchor,
                Vector2.zero, Vector2.zero);
            var preview = raccoon.gameObject.AddComponent<PortalFighterPreview>();
            preview.ShowDungeonLoadout = true;
            preview.Species = Game.Core.RoundFighterRig.PlayableId(AppServices.SaveService.Current.inventory.selectedSpecies);
            var wardrobe = AppServices.SaveService.Current.inventory.portalGear;
            var trial = (string[])wardrobe.LoadoutFor(preview.Species).Clone();
            preview.Build(page, trial);
            var panels = new RectTransform[PortalMenuTabs.Length];
            Action render = null;
            var pages = new RectTransform[PortalMenuTabs.Length];
            var buttons = new (Image Image, TMP_Text Label)[PortalMenuTabs.Length];
            var title = header.Title;
            TMP_Text matter = null, tokens = null;

            void SelectTab(PortalMenuTab tab)
            {
                if (tab == PortalMenuTab.Shop)
                {
                    ShopScreenController.OpenDungeonShop(() => SelectTab(PortalMenuTab.Inventory));
                    return;
                }
                if (tab != _portalMenuTab)
                {
                    Array.Copy(wardrobe.LoadoutFor(preview.Species), trial, trial.Length);
                    preview.Build(page, trial);
                }
                _portalMenuTab = tab;
                // The card catalogue uses the whole width, so the raccoon steps aside there.
                raccoon.gameObject.SetActive(tab != PortalMenuTab.Cards);
                bool inventory = tab == PortalMenuTab.Inventory;
                var stand = new Vector2(inventory ? PortalInventoryHeroCenter : PortalHeroCenter, 0.272f);
                raccoon.anchorMin = raccoon.anchorMax = stand;
                preview.SizeScale = inventory ? PortalInventoryHeroScale : 1f;
                for (var index = 0; index < pages.Length; index++)
                {
                    var selected = index == (int)tab;
                    pages[index].gameObject.SetActive(selected);
                    buttons[index].Image.color = selected ? Color.white : new Color(0.68f, 0.82f, 0.92f);
                    buttons[index].Label.color = selected ? SciFiTextStyle.GoldText : SciFiTextStyle.CyanText;
                }

                render?.Invoke();
                title.text = PortalText(tab == PortalMenuTab.Inventory ? "portalMenu.inventory" : "mode.portal");
            }

            for (var index = 0; index < pages.Length; index++)
            {
                var (tab, key, art, center) = PortalMenuTabs[index];
                var tabPage = CreateRect("Portal " + tab + " Page", page, Vector2.zero, Vector2.one,
                    CenterAnchor, Vector2.zero, Vector2.zero);
                pages[index] = tabPage;
                var panel = PortalImage(tab == PortalMenuTab.Inventory ? "Portal Inventory Items" : "Portal Collections Panel",
                    tabPage, PortalCollectionLeft, PortalBodyBottom,
                    tab == PortalMenuTab.Inventory ? .405f : tab == PortalMenuTab.Cards ? .985f : PortalCollectionRight,
                    tab == PortalMenuTab.Inventory ? .89f : PortalBodyTop, GlassUiStyle.Dialog);

                panels[index] = panel;
                const float padding = 0.039f;
                var button = PortalButton("Portal Page Tab " + tab, page, center - padding, .017f, center + padding,
                    .150f, GlassUiStyle.Slot, () => SelectTab(tab));
                button.GetComponent<Image>().preserveAspect = false;
                var icon = PortalImage("Icon", button, .17f, .34f, .83f, .89f, art, true).GetComponent<Image>();
                if (tab == PortalMenuTab.Cards)
                    icon.sprite = CropPortalArt(art, new Rect(.14f, .16f, .72f, .65f));
                var label = PortalLabel("Portal Page Tab Label " + tab, button, .045f, .07f, .955f, .33f,
                    24, PortalText(key), GameTextRole.Button);
                buttons[index] = (button.GetComponent<Image>(), label);
            }

            GameObject dynamicRoot = null;
            render = () =>
            {
                if (dynamicRoot) { dynamicRoot.SetActive(false); Destroy(dynamicRoot); }
                var selectedTab = _portalMenuTab;
                var target = pages[(int)selectedTab];
                var root = CreateRect("Portal Tab Content", target, Vector2.zero, Vector2.one, CenterAnchor, Vector2.zero, Vector2.zero);
                dynamicRoot = root.gameObject;
                var template = panels[(int)selectedTab];
                var panel = CreateRect("Portal Item List", root, template.anchorMin, template.anchorMax, CenterAnchor, Vector2.zero, Vector2.zero);
                if (selectedTab == PortalMenuTab.Cards)
                    BuildPortalSkills(panel, render);
                else if (selectedTab == PortalMenuTab.Inventory)
                    BuildPortalInventory(root, panel, wardrobe, preview, page, render);

                matter.text = PortalWalletDisplay.Matter(AppServices.SaveService.Current).ToString();
                tokens.text = PortalWalletDisplay.Tokens(AppServices.SaveService.Current).ToString();
                if (selectedTab == PortalMenuTab.Inventory) preview.Build(page, wardrobe.LoadoutFor(preview.Species));
            };
            tokens = BuildPortalBalance(header, "Dungeon Tokens", PortalWalletDisplay.TokenLabel, 2, LoadSprite(PortalWalletDisplay.TokenIcon), () => SelectTab(PortalMenuTab.Shop));
            matter = BuildPortalBalance(header, "Dark Matter", PortalWalletDisplay.MatterLabel, 3, PortalWalletDisplay.MatterSprite, () => SelectTab(PortalMenuTab.Shop));
            BuildPortalBalance(header, "Skill Core", "portalMenu.skillCore", 1, CropPortalArt(PortalArt + "portal_balance_core", PortalWalletDisplay.IconCrop), () => SelectTab(PortalMenuTab.Cards));
            BuildPortalBalance(header, "Charges", "portalLobby.charges", 0, CropPortalArt(PortalArt + "portal_balance_bolt", PortalWalletDisplay.IconCrop), () => SelectTab(PortalMenuTab.Shop));
            BuildPortalEntryButton(page);
            SelectTab(_portalMenuTab);
        }

        private void BuildPortalEntryButton(RectTransform page)
        {
            var start = PortalButton("Portal Start Dungeon", page, 0.392f, 0.023f, 0.608f, 0.133f,
                GlassUiStyle.Button, StartDungeonRun);
            PortalLabel("Portal Start Dungeon Label", start, 0.10f, 0.22f, 0.64f, 0.78f, 36,
                PortalText("portalMenu.enterBattle"), GameTextRole.Button);
            PortalImage("Portal Entry Cost Icon", start, 0.65f, 0.25f, 0.76f, 0.75f, PortalChargeIcon, true);
            PortalLabel("Portal Entry Cost", start, 0.76f, 0.22f, 0.86f, 0.78f, 29,
                PortalEntryCost.ToString(), GameTextRole.Numeric);
        }

        private TMP_Text BuildPortalBalance(GlassMenuHeader header, string name, string key, int slot, Sprite icon, Action open)
        {
            var value = header.AddBalance("Portal Page " + name, slot, icon, PortalMissingValue, GameTextRole.CurrencyGold, open);
            var panel = (RectTransform)value.transform.parent;
            // The resource name is revealed when focused, without painting labels into the balances.
            var label = PortalLabel("Portal Resource Name", panel, 0.14f, -.24f, 0.94f, 0.11f, 16,
                PortalText(key), GameTextRole.Caption);
            label.gameObject.SetActive(false);
            var trigger = panel.Find("Plus").gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            AddPortalFocusEvent(trigger, UnityEngine.EventSystems.EventTriggerType.Select, () => label.gameObject.SetActive(true));
            AddPortalFocusEvent(trigger, UnityEngine.EventSystems.EventTriggerType.Deselect, () => label.gameObject.SetActive(false));
            return value;
        }

        private Sprite CropPortalArt(string resource, Rect normalized)
        {
            var key = resource + "#icon";
            if (_sprites.TryGetValue(key, out var icon))
                return icon;

            var source = LoadSprite(resource);
            var image = source.rect;
            var region = new Rect(image.position + normalized.position * image.size, normalized.size * image.size);
            icon = Sprite.Create(source.texture, region, CenterAnchor, 100f, 0, SpriteMeshType.FullRect);
            _sprites.Add(key, icon);
            return icon;
        }

        private static void AddPortalFocusEvent(UnityEngine.EventSystems.EventTrigger trigger,
            UnityEngine.EventSystems.EventTriggerType type, Action action)
        {
            var entry = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }

        private ScrollRect CreatePortalCollection(RectTransform panel, float left = 0f)
        {
            var root = CreateRect("Portal Collection Scroll", panel, new Vector2(left, 0f), Vector2.one,
                CenterAnchor, new Vector2(-34f, -34f), Vector2.zero);
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 44f;

            var viewport = CreateRect("Viewport", root, Vector2.zero, Vector2.one, CenterAnchor,
                new Vector2(-18f, 0f), new Vector2(-9f, 0f));
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = CreateRect("Content", viewport, new Vector2(0f, 1f), Vector2.one,
                new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 10f;
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;

            var track = CreateRect("Portal Scroll Track", root, new Vector2(1f, 0f), Vector2.one,
                new Vector2(1f, 0.5f), new Vector2(10f, 0f), Vector2.zero);
            track.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.14f, 0.23f);
            var handle = CreateRect("Handle", track, Vector2.zero, Vector2.one, CenterAnchor,
                Vector2.zero, Vector2.zero);
            var handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.color = SciFiTextStyle.CyanText;
            var scrollbar = track.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImage;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return scroll;
        }

        private readonly struct PortalItem
        {
            public PortalItem(string name, Sprite icon, string note = "")
            {
                Name = name;
                Icon = icon;
                Note = note;
            }

            public string Name { get; }
            public Sprite Icon { get; }
            public string Note { get; }
        }

        private void BuildPortalShop(ScrollRect scroll)
        {
            var content = scroll.content;
            AddPortalSection(content, "portalMenu.combatItems");
            var items = ReadPortalShopItems(ownedOnly: false);
            var grid = CreatePortalGrid(content, "Portal Shop Items", scroll.viewport.rect.width, items.Count);
            foreach (var item in items)
                BuildPortalItem(grid, item);

            AddPortalSection(content, "portalMenu.bonusItems", divider: true);
            var bonuses = CreatePortalGrid(content, "Portal Shop Bonuses", scroll.viewport.rect.width, 3);
            BuildPortalItem(bonuses, new PortalItem(PortalText("portalMenu.bonusItems"),
                LoadSprite("UI/Menu/Rewards/Icons/super_chest_clean"), PortalMissingValue));
            BuildPortalItem(bonuses, new PortalItem(PortalText("portalMenu.skillCore"),
                LoadSprite("UI/Menu/Rewards/Icons/reward_crystal"), PortalMissingValue));
            BuildPortalItem(bonuses, new PortalItem(PortalText("portalLobby.charges"),
                LoadSprite(PortalChargeIcon), PortalMissingValue));
        }

        private List<PortalItem> ReadPortalShopItems(bool ownedOnly)
        {
            var items = new List<PortalItem>();
            var weapons = PrototypeWeaponLibrary.CreateAll();
            foreach (var item in WeaponProgressionCatalog.All)
            {
                if (WeaponCatalogAvailability.GetSource(item.WeaponId) != WeaponAcquisitionSource.DungeonShop ||
                    (ownedOnly && AppServices.Inventory?.IsWeaponUnlocked(item.WeaponId) != true))
                    continue;

                var weapon = Array.Find(weapons, entry => entry.WeaponId == item.WeaponId);
                if (weapon == null)
                    continue;

                items.Add(new PortalItem(WeaponDisplayNames.Get(weapon.WeaponId), LoadSprite("UI/Weapons/" + weapon.IconId),
                    ownedOnly ? string.Empty : PortalMissingValue));
            }

            foreach (var weapon in weapons)
                Destroy(weapon);
            return items;
        }

        private void AddPortalSection(RectTransform content, string key, bool divider = false)
        {
            if (divider)
            {
                var line = CreateRect("Portal Section Divider", content, Vector2.zero, Vector2.one,
                    CenterAnchor, Vector2.zero, Vector2.zero);
                line.gameObject.AddComponent<LayoutElement>().preferredHeight = 2f;
                var image = line.gameObject.AddComponent<Image>();
                image.color = new Color(0.19f, 0.51f, 0.66f);
                image.raycastTarget = false;
            }

            var label = PortalLabel("Portal Section " + key, content, 0f, 0f, 1f, 1f, 29,
                PortalText(key), GameTextRole.Button, TextAlignmentOptions.MidlineLeft);
            label.color = SciFiTextStyle.GoldText;
            label.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;
        }

        private RectTransform CreatePortalGrid(RectTransform parent, string name, float width, int count, int columns = 4,
            float visibleHeight = 0f)
        {
            var grid = CreateRect(name, parent, Vector2.zero, Vector2.one, CenterAnchor, Vector2.zero, Vector2.zero);
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            const float gap = 6f;
            var size = Mathf.Max(1f, (width - (columns - 1) * gap) / columns);
            layout.spacing = new Vector2(gap, gap);
            float height = visibleHeight > 0f ? Mathf.Min(size, Mathf.Max(1f, (visibleHeight - 2 * gap) / 3f)) : size;
            layout.cellSize = new Vector2(size, height);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = columns;
            var rows = Mathf.CeilToInt((float)count / columns);
            grid.gameObject.AddComponent<LayoutElement>().preferredHeight = rows > 0 ? rows * (height + gap) - gap : 0f;
            return grid;
        }

        private RectTransform BuildPortalItem(RectTransform grid, PortalItem item, bool selected = false, Action action = null)
        {
            var art = selected ? PortalSelectedItemFrame : PortalItemFrame;
            var tile = action == null
                ? PortalImage("Portal Item", grid, 0f, 0f, 1f, 1f, art)
                : PortalButton("Portal Item", grid, 0f, 0f, 1f, 1f, art, action);
            ShowPortalItemIcon(tile, item.Icon, 0.16f, 0.32f, 0.84f, 0.86f);
            var label = PortalLabel("Item Name", tile, 0.06f, 0.17f, 0.94f, 0.42f, 24, item.Name,
                GameTextRole.Button);
            label.fontSizeMin = 11f;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.textWrappingMode = TextWrappingModes.Normal;
            GlassUiStyle.ApplyPearlInk(label);
            if (!string.IsNullOrEmpty(item.Note))
                GlassUiStyle.ApplyPearlInk(PortalLabel("Item Value", tile, 0.10f, 0.055f, 0.90f, 0.17f, 20, item.Note, GameTextRole.Numeric));
            return tile;
        }

        private void ShowPortalItemIcon(RectTransform frame, Sprite sprite, float left, float bottom, float right, float top)
        {
            var image = PortalImage("Item Icon", frame, left, bottom, right, top, PortalSwordIcon, true).GetComponent<Image>();
            image.sprite = sprite;
            // A missing sprite must never show up as a blank white box.
            image.enabled = sprite != null;
        }

        private void BuildPortalEmptyCollection(RectTransform content, string key)
        {
            var empty = PortalLabel("Portal Empty Collection", content, 0f, 0f, 1f, 1f, 30,
                PortalText(key), GameTextRole.Body);
            empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 130f;
        }

        private RectTransform PortalImage(string name, RectTransform parent, float left, float bottom, float right,
            float top, string art, bool preserveAspect = false) =>
            CreateImage(name, parent, new Vector2(left, bottom), new Vector2(right, top), CenterAnchor,
                Vector2.zero, Vector2.zero, art, preserveAspect, null);

        private RectTransform PortalButton(string name, RectTransform parent, float left, float bottom, float right,
            float top, string art, Action action) =>
            CreateImageButton(name, parent, new Vector2(left, bottom), new Vector2(right, top), CenterAnchor,
                Vector2.zero, Vector2.zero, art, action);

        private TMP_Text PortalLabel(string name, RectTransform parent, float left, float bottom, float right,
            float top, int size, string value, GameTextRole role, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var text = CreateLabel(name, parent, new Vector2(left, bottom), new Vector2(right, top), size, alignment, value, role);
            text.enableAutoSizing = true;
            text.raycastTarget = false;
            return text;
        }
    }
}
