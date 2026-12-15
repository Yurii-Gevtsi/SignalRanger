using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Game.App.Dungeon;
using Game.Core.Localization;
using Game.Data;
using Game.Data.Progression;
using Game.Data.Save;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    public sealed partial class MenuSceneController
    {
        private const float CrewGearHeroCenter = .573f;
        // -1 shows every owned equipment item.
        private int _portalInventoryFilter = -1;
        private const string CrewGearChevron = "UI/Generated/Arena/arena_chevron";
        private const string InventoryPrimary = "UI/Generated/SettingsPearl/primary";

        private Sprite PortalInventoryIcon(int index)
        {
            var sprite = LoadSprite(EquipmentCategories.IconResource(index));
            return sprite == _whiteSprite ? null : sprite;
        }

        // Equal-area card sized to the item's proportions, plus a frame margin around the image.
        private static Vector2 PortalWornCardSize(float aspect, float side)
        {
            aspect = Mathf.Clamp(aspect, .6f, 3f);
            var image = new Vector2(side * Mathf.Sqrt(aspect), side / Mathf.Sqrt(aspect));
            return image + Vector2.one * side * .3f;
        }

        private void BuildPortalInventory(RectTransform root, RectTransform panel, PortalWardrobe wardrobe,
            PortalFighterPreview preview, RectTransform page, Action redraw, bool shipHeader = false)
        {
            var filter = CreateRect("Portal Inventory Filters", panel, new Vector2(.045f, .804f),
                new Vector2(.955f, .897f), CenterAnchor, Vector2.zero, Vector2.zero);
            int tabCount = 1 + EquipmentCategories.DisplayOrder.Length;
            float tabWidth = 1f / tabCount;
            for (int i = 0; i < tabCount; i++)
            {
                int selected = i == 0 ? -1 : EquipmentCategories.DisplayOrder[i - 1].Slot;
                var tabArt = GlassUiStyle.PearlCatalogArt + (_portalInventoryFilter == selected ? "tab-selected" : "tab");
                var button = PortalButton("Portal Inventory Filter " + selected, filter,
                    i * tabWidth + .007f, 0f, (i + 1) * tabWidth - .007f, 1f, tabArt,
                    () => { _portalInventoryFilter = selected; redraw(); });
                var tab = button.GetComponent<Image>();
                tab.sprite = GlassUiStyle.Sprite(tabArt, GlassUiStyle.PearlTabBorder);
                tab.type = Image.Type.Sliced;
                tab.preserveAspect = false;
                if (selected < 0)
                    GlassUiStyle.ApplyPearlInk(PortalLabel("All Label", button, .04f, .04f, .96f, .96f, 25,
                        PortalText("portalInventory.all"), GameTextRole.Button));
                else
                    ShowPortalItemIcon(button, PortalInventoryIcon(EquipmentCategories.DisplayOrder[i - 1].Icon), .15f, .10f, .85f, .90f);
            }

            float gridTop = .80f;
            if (_portalInventoryFilter >= 0)
            {
                var category = Array.Find(EquipmentCategories.DisplayOrder, entry => entry.Slot == _portalInventoryFilter);
                PortalLabel("Portal Inventory Category Name", panel, .04f, .715f, .96f, .80f, 25,
                    PortalText(category.Key), GameTextRole.Button).color = SciFiTextStyle.CyanText;
                gridTop = .71f;
            }
            var scrollPanel = CreateRect("Portal Inventory Grid Area", panel, new Vector2(.045f, .035f),
                new Vector2(.955f, gridTop), CenterAnchor, Vector2.zero, Vector2.zero);
            Canvas.ForceUpdateCanvases();
            var scroll = CreatePortalCollection(scrollPanel);
            var items = (from set in PortalGearCatalog.Current.sets
                         from category in EquipmentCategories.DisplayOrder
                         where (_portalInventoryFilter < 0 || category.Slot == _portalInventoryFilter)
                             && wardrobe.Owns(set.id, category.Slot)
                         select (Set: set.id, Slot: category.Slot)).ToList();
            var loadout = wardrobe.LoadoutFor(preview.Species);
            var itemCards = new Dictionary<(string Set, int Slot), Image>();
            void OpenItem(string set, int slot)
            {
                itemCards.TryGetValue((set, slot), out var item);
                if (item) GlassUiStyle.ApplyPearlSurface(item, GlassUiStyle.PearlSelectedCard);
                ShowPortalInventoryComparison(page, wardrobe, set, slot, preview, redraw, () =>
                {
                    if (item) GlassUiStyle.ApplyPearlSurface(item, GlassUiStyle.PearlCard);
                });
            }

            if (items.Count == 0)
            {
                BuildPortalEmptyCollection(scroll.content, "portalInventory.empty");
                GlassUiStyle.ApplyPearlInk(scroll.content.Find("Portal Empty Collection").GetComponent<TMP_Text>());
            }
            else
            {
                Canvas.ForceUpdateCanvases();
                var grid = CreatePortalGrid(scroll.content, "Portal Owned Gear",
                    scroll.viewport.rect.width - 3f, items.Count, shipHeader ? 3 : 5,
                    shipHeader ? scroll.viewport.rect.height : 0f);
                foreach (var item in items)
                {
                    var captured = item;
                    var card = PortalButton("Portal Inventory Item " + PortalGearCatalog.Key(item.Set, item.Slot),
                        grid, 0, 0, 1, 1, GlassUiStyle.PearlCard, () => OpenItem(captured.Set, captured.Slot));
                    itemCards.Add(item, card.GetComponent<Image>());
                    ShowPortalItemIcon(card, PortalGearArt.Icon(PortalGearCatalog.Key(item.Set, item.Slot)),
                        .10f, .10f, .90f, .90f);
                }
            }

            foreach (var category in EquipmentCategories.DisplayOrder)
            {
                var set = loadout[category.Slot];
                var wornSlot = BuildWornSlot(root, category, set, () =>
                {
                    if (string.IsNullOrEmpty(set))
                    {
                        _portalInventoryFilter = category.Slot;
                        redraw();
                    }
                    else
                        OpenItem(set, category.Slot);
                }, shipHeader);
                if (category.Slot == PortalGearCatalog.HeadSlot)
                    preview.HeadwearSlot = wornSlot;
            }
            BuildPortalInventoryStats(root, loadout, shipHeader);
            if (!shipHeader) BuildPortalInventoryLevel(root);
        }

        private RectTransform BuildWornSlot(RectTransform root, (int Slot, int Icon, string Key, Vector2 Position) category,
            string set, Action onClick, bool shipHeader)
        {
            // In a compact viewport the two side columns have less room beside the stats panel.
            float side = Mathf.Min(root.rect.height * .11f, root.rect.width * .062f);
            bool worn = !string.IsNullOrEmpty(set);
            var icon = worn ? PortalGearArt.Icon(PortalGearCatalog.Key(set, category.Slot)) : PortalInventoryIcon(category.Icon);
            var point = category.Position;
            if (shipHeader)
                point.x = category.Slot == PortalGearCatalog.HeadSlot ? CrewGearHeroCenter
                    : point.x < PortalInventoryHeroCenter ? .428f : .740f;
            var wornCard = PortalButton("Portal Worn Slot " + category.Key, root,
                point.x, point.y, point.x, point.y, GlassUiStyle.PearlCard, onClick);
            float aspect = worn && icon ? icon.rect.width / icon.rect.height : 1f;
            wornCard.sizeDelta = shipHeader ? Vector2.one * side : PortalWornCardSize(aspect, side);
            var frame = wornCard.GetComponent<Image>();
            frame.pixelsPerUnitMultiplier = GlassUiStyle.PearlCardBorder.x / Mathf.Max(1f, side * .28f);
            if (worn)
            {
                frame.color = new Color(.72f, .87f, 1f);
                ShowPortalItemIcon(wornCard, icon, .13f, .13f, .87f, .87f);
            }
            else
            {
                frame.color = new Color(.88f, .92f, .98f, .95f);
                ShowPortalItemIcon(wornCard, icon, .22f, .22f, .78f, .78f);
                var hint = wornCard.Find("Item Icon");
                hint.name = "Slot Hint";
                hint.GetComponent<Image>().color = new Color(.30f, .43f, .63f, .85f);
            }
            return wornCard;
        }

        private void BuildPortalInventoryStats(RectTransform root, string[] equipped, bool shipHeader)
        {
            var panel = PortalImage("Portal Inventory Stats", root, shipHeader ? .782f : .81f,
                shipHeader ? .095f : .17f, .985f, shipHeader ? .87f : .89f, GlassUiStyle.PearlDetails);
            panel.GetComponent<Image>().color = new Color(.90f, .95f, 1f);
            var stats = PortalGearCatalog.Resolve(equipped);
            var baseStats = PortalGearCatalog.Resolve(new string[PortalGearCatalog.Slots.Length]);
            var bonuses = new List<(string, string)>();
            if (stats.damage != baseStats.damage) bonuses.Add(("damage", "+" + (stats.damage - baseStats.damage)));
            if (stats.hp != baseStats.hp) bonuses.Add(("health", "+" + (stats.hp - baseStats.hp)));
            if (stats.armor != baseStats.armor) bonuses.Add(("armor", "+" + (stats.armor - baseStats.armor)));
            if (stats.crit != baseStats.crit) bonuses.Add(("critChance", "+" + (stats.crit - baseStats.crit) + "%"));
            if (stats.dodge != baseStats.dodge) bonuses.Add(("evasion", "+" + (stats.dodge - baseStats.dodge) + "%"));
            const float headingHeight = .061f;
            float rowHeight = (.86f - 4 * (headingHeight + .025f)) / (7 + bonuses.Count);
            float y = .93f;

            void Section(string key, IReadOnlyList<(string Key, string Value)> rows)
            {
                var bottom = y - headingHeight - rows.Count * rowHeight - .012f;
                var section = CreateSlicedImage("Section " + key, panel, new Vector2(.035f, bottom),
                    new Vector2(.965f, y + .004f), CenterAnchor, Vector2.zero, Vector2.zero,
                    GlassUiStyle.PearlDescription, new Vector4(22f, 58f, 72f, 19f));
                section.GetComponent<Image>().color = new Color(.95f, .975f, 1f);
                GlassUiStyle.ApplyPearlInk(PortalLabel("Heading " + key, panel, .09f, y - headingHeight, .92f, y, 23,
                    PortalText("portalInventory." + key), GameTextRole.Button, TextAlignmentOptions.MidlineLeft));
                y -= headingHeight;

                foreach (var (stat, value) in rows)
                {
                    if (stat != rows[0].Key)
                        CreateModeBorderLine("Stat Divider", panel, new Vector2(.10f, y), new Vector2(.89f, y),
                            CenterAnchor, new Vector2(0f, 1f), Vector2.zero, _whiteSprite, new Color(.42f, .64f, .81f, .42f));
                    int icon = stat == "health" ? 5 : stat == "armor" ? 2 : stat == "damage" ? 1 : -1;
                    if (icon >= 0)
                        ShowPortalItemIcon(panel, PortalInventoryIcon(icon), .064f, y - rowHeight, .17f, y);
                    GlassUiStyle.ApplyPearlInk(PortalLabel("Stat " + stat, panel, .19f, y - rowHeight, .72f, y, 21,
                        PortalText("portalInventory." + stat), GameTextRole.Body, TextAlignmentOptions.MidlineLeft));
                    GlassUiStyle.ApplyPearlInk(PortalLabel("Value " + stat, panel, .72f, y - rowHeight, .92f, y, 21,
                        value, GameTextRole.Numeric, TextAlignmentOptions.MidlineRight));
                    y -= rowHeight;
                }
                y = bottom - .011f;
            }

            Section("attack", new[] { ("damage", stats.damage.ToString()), ("critChance", stats.crit + "%"), ("critDamage", "150%") });
            Section("defense", new[] { ("health", stats.hp.ToString()), ("armor", stats.armor.ToString()) });
            Section("evasion", new[] { ("melee", stats.dodge + "%"), ("ranged", stats.dodge + "%") });
            Section("itemBonuses", bonuses);
        }

        private void BuildPortalInventoryLevel(RectTransform root)
        {
            var track = PortalImage("Portal XP Track", root, .47f, .18f, .78f, .23f, PortalTabInactive);
            var fill = PortalImage("Portal XP Fill", track, .02f, .20f, .98f, .80f, PortalTabActive);
            PortalImage("Portal Current Level Badge", root, .442f, .168f, .488f, .242f, PortalTabInactive);
            PortalImage("Portal Next Level Badge", root, .76f, .168f, .806f, .242f, PortalTabInactive);
            var current = PortalLabel("Portal Level Number", root, .445f, .17f, .485f, .24f, 25, "", GameTextRole.Numeric);
            var next = PortalLabel("Portal Next Level", root, .763f, .17f, .803f, .24f, 25, "", GameTextRole.Numeric);
            var value = PortalLabel("Portal XP Value", track, .10f, .08f, .90f, .92f, 22, "", GameTextRole.Numeric);
            root.gameObject.AddComponent<PortalInventoryExperienceView>().Initialize(fill, current, next, value);
        }

        private void ShowPortalInventoryComparison(RectTransform page, PortalWardrobe wardrobe,
            string selected, int slot, PortalFighterPreview preview, Action redraw, Action clearSelection)
        {
            var overlay = CreateRect("Portal Item Comparison", page, Vector2.zero, Vector2.one,
                CenterAnchor, Vector2.zero, Vector2.zero);
            var dim = overlay.gameObject.AddComponent<Image>();
            dim.color = new Color(.015f, .036f, .09f, .32f);
            dim.raycastTarget = true;
            void Close()
            {
                clearSelection();
                overlay.gameObject.SetActive(false);
                Destroy(overlay.gameObject);
            }

            var dismiss = overlay.gameObject.AddComponent<Button>();
            dismiss.targetGraphic = dim;
            dismiss.transition = Selectable.Transition.None;
            dismiss.onClick.AddListener(Close);

            string current = wardrobe.LoadoutFor(preview.Species)[slot];
            bool comparing = !string.IsNullOrEmpty(current) && current != selected;
            var proposed = PortalGearCatalog.GetSet(selected).Item(slot);
            var equipped = PortalGearCatalog.GetSet(current)?.Item(slot) ?? default;
            var rows = new (string Key, int Current, int Selected, bool Percent)[]
            {
                ("damage", equipped.damage, proposed.damage, false),
                ("armor", equipped.armor, proposed.armor, false),
                ("health", equipped.hp, proposed.hp, false),
                ("critChance", equipped.crit, proposed.crit, true),
                ("evasion", equipped.dodge, proposed.dodge, true)
            }.Where(row => row.Current != 0 || row.Selected != 0).ToArray();

            RectTransform BuildCard(string id, bool active, float left, float right)
            {
                var card = PortalImage(active ? "Selected Item" : "Equipped Item", overlay,
                    left, .245f, right, .765f, GlassUiStyle.PearlDetails);
                var blocker = card.gameObject.AddComponent<Button>();
                blocker.targetGraphic = card.GetComponent<Image>();
                blocker.targetGraphic.raycastTarget = true;
                blocker.transition = Selectable.Transition.None;

                TMP_Text Ink(string name, float x0, float y0, float x1, float y1, int size, string text,
                    GameTextRole role, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
                {
                    var label = PortalLabel(name, card, x0, y0, x1, y1, size, text, role, alignment);
                    GlassUiStyle.ApplyPearlInk(label);
                    return label;
                }

                Ink("Comparison Heading", .08f, .86f, .92f, .97f, 28,
                    PortalText(active ? "portalInventory.selected" : "portalInventory.equipped"), GameTextRole.Button);
                var art = PortalImage("Comparison Icon", card, .12f, .47f, .88f, .85f, PortalSwordIcon, true).GetComponent<Image>();
                art.sprite = PortalGearArt.Icon(PortalGearCatalog.Key(id, slot));
                Ink("Comparison Name", .06f, .378f, .94f, .47f, 26,
                    PortalText(PortalGearCatalog.NameKey(id, slot)), GameTextRole.Button);

                float rowHeight = Mathf.Min(.087f, .27f / Mathf.Max(1, rows.Length));
                for (int index = 0; index < rows.Length; index++)
                {
                    var (key, oldValue, newValue, percent) = rows[index];
                    float top = .372f - index * rowHeight;
                    float bottom = top - rowHeight + .005f;
                    var chip = PortalImage("Comparison Row " + key, card, .055f, bottom, .945f, top,
                        GlassUiStyle.PearlCatalogArt + "stat-chip");
                    chip.GetComponent<Image>().sprite = GlassUiStyle.Sprite(GlassUiStyle.PearlCatalogArt + "stat-chip",
                        new Vector4(30f, 0f, 30f, 0f));
                    chip.GetComponent<Image>().type = Image.Type.Sliced;
                    Ink("Comparison " + key, .095f, bottom, .60f, top, 21,
                        PortalText("portalInventory." + key), GameTextRole.Body, TextAlignmentOptions.MidlineLeft);
                    string suffix = percent ? "%" : string.Empty;
                    string value = (active ? newValue : oldValue).ToString(CultureInfo.CurrentCulture) + suffix;
                    int delta = newValue - oldValue;
                    if (active && comparing && delta != 0)
                    {
                        string sign = delta > 0 ? "+" : "−";
                        string tone = delta > 0 ? "#19733D" : "#A32236";
                        value += $" <color={tone}>({sign}{Mathf.Abs(delta)}{suffix})</color>";
                    }
                    Ink("Comparison Value " + key, .60f, bottom, .905f, top, 21,
                        value, GameTextRole.Numeric, TextAlignmentOptions.MidlineRight);
                }

                if (!active && comparing)
                    return card;

                bool available = !active || wardrobe.CanEquip(id, slot, preview.Species);
                TMP_Text notice = null;
                var action = PortalButton(active ? "Portal Equip Selected" : "Portal Unequip Current",
                    card, .10f, .031f, .90f, .151f,
                    active ? InventoryPrimary : GlassUiStyle.PearlCatalogArt + "tab", () =>
                    {
                        try
                        {
                            if (!wardrobe.Apply(active ? id : "", slot, false,
                                () => AppServices.SaveService.Save(AppServices.SaveService.Current), preview.Species)) return;
                        }
                        catch (Exception error) when (error is System.IO.IOException || error is UnauthorizedAccessException)
                        {
                            notice ??= Ink("Save Error", .06f, .154f, .94f, .218f, 19,
                                PortalText("portalGear.saveError"), GameTextRole.Body);
                            return;
                        }

                        preview.Build(page, wardrobe.LoadoutFor(preview.Species));
                        Close();
                        redraw();
                    });
                action.GetComponent<Image>().preserveAspect = false;
                action.GetComponent<Button>().interactable = available;
                GlassUiStyle.ApplyPearlInk(PortalLabel(active ? "Equip Label" : "Unequip Label", action,
                    .05f, .05f, .95f, .95f, 27, PortalText(active ? "portalInventory.equip" : "portalGear.remove"),
                    GameTextRole.Button));
                if (!available)
                    Ink("Equipment In Use", .07f, .153f, .93f, .227f, 19,
                        PortalText("portalGear.equippedByAnother"), GameTextRole.Body);
                return card;
            }

            RectTransform last;
            if (comparing)
            {
                var shell = PortalImage("Comparison Frame", overlay, .331f, .230f, .809f, .782f, GlassUiStyle.PearlDetails);
                shell.GetComponent<Image>().raycastTarget = true;
                BuildCard(current, false, .342f, .571f);
                last = BuildCard(selected, true, .600f, .799f);
                var chevronTone = new Color(.22f, .70f, .96f);
                PortalImage("Comparison Chevron 1", overlay, .572f, .477f, .588f, .541f, CrewGearChevron, true)
                    .GetComponent<Image>().color = chevronTone;
                PortalImage("Comparison Chevron 2", overlay, .582f, .477f, .598f, .541f, CrewGearChevron, true)
                    .GetComponent<Image>().color = chevronTone;
            }
            else
            {
                last = BuildCard(selected, current != selected, .447f, .755f);
            }

            var corner = Vector2.one;
            CreateImageButton("Portal Comparison Close", last, corner, corner, CenterAnchor,
                Vector2.one * 57f, new Vector2(-9f, -9f), GlassUiStyle.PearlCatalogArt + "detail-close", Close);
        }

    }

    internal static class EquipmentCategories
    {
        private static readonly string[] IconNames = { "helmet", "sword", "shield", "glove", "boot", "heart" };
        internal static string IconResource(int index) => "UI/Generated/Portal/Icons/portal_icon_" + IconNames[index];

        private const float LeftColumn = .460f, RightColumn = .765f;
        internal const float HeroCenter = (LeftColumn + RightColumn) * .5f;

        // The visible equipment layout is independent of which items are currently sold or owned.
        // Slot indices correspond to the serialized order in PortalGearCatalog.Slots.
        internal static readonly (int Slot, int Icon, string Key, Vector2 Position)[] DisplayOrder =
        {
            (0, 0, "portalMenu.helmets", new Vector2(HeroCenter, .78f)),
            (4, 2, "portalMenu.shields", new Vector2(RightColumn, .62f)),
            (2, 3, "portalMenu.gloves", new Vector2(LeftColumn, .365f)),
            (1, 4, "portalMenu.boots", new Vector2(RightColumn, .365f)),
            (3, 1, "portalGear.artifacts", new Vector2(LeftColumn, .62f))
        };

    }

    internal sealed class PortalInventoryExperienceView : MonoBehaviour
    {
        private RectTransform _fill;
        private TMP_Text _current, _next, _value;
        private int _lastExperience = int.MinValue;
        private int _lastLevel = -1;

        public void Initialize(RectTransform fill, TMP_Text current, TMP_Text next, TMP_Text value)
        {
            _fill = fill;
            _current = current;
            _next = next;
            _value = value;
            Refresh();
        }

        private void Update() => Refresh();

        private void Refresh()
        {
            int experience = AppServices.Economy?.CommanderExperience
                ?? AppServices.SaveService?.Current?.profile?.commanderExperience ?? 0;
            int level = CommanderProgressionTable.GetLevel(experience);
            if (experience == _lastExperience && level == _lastLevel) return;
            _lastExperience = experience;
            _lastLevel = level;
            int nextLevel = Math.Min(level + 1, CommanderProgressionTable.MaxLevel);
            int start = CommanderProgressionTable.GetExperienceRequiredForLevel(level);
            int end = CommanderProgressionTable.GetExperienceRequiredForLevel(nextLevel);
            int span = end - start;
            int progress = Mathf.Clamp(experience - start, 0, Math.Max(0, span));
            _fill.anchorMax = new Vector2(.02f + .96f * (span == 0 ? 1 : (float)progress / span), .80f);
            _current.text = level.ToString();
            _next.text = nextLevel.ToString();
            _value.text = GameText.Localized("portalInventory.xpProgress", string.Empty,
                new LocalizationArgument("current", experience.ToString("N0")),
                new LocalizationArgument("required", end.ToString("N0")));
        }
    }
}
