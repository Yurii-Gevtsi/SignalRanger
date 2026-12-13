using System;
using System.Collections.Generic;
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
        // -1 shows every owned equipment item.
        private int _portalInventoryFilter = -1;
        // Filter and stat icons, in the order of the approved icon sheet.

        private Sprite PortalInventoryIcon(int index)
        {
            var sprite = LoadSprite(EquipmentCategories.IconResource(index));
            return sprite == _whiteSprite ? null : sprite;
        }

        private const string PortalWornFrame = GlassUiStyle.ActiveSlot;
        private Sprite _portalWornFrame;

        // A sliced copy of the glowing card frame, so worn-gear cards can take the shape of their item.
        private Sprite PortalWornFrameSprite()
        {
            if (_portalWornFrame) return _portalWornFrame;
            var source = LoadSprite(PortalWornFrame);
            if (!source || source == _whiteSprite) return null;
            float edge = source.rect.width * .2f;
            _portalWornFrame = Sprite.Create(source.texture, source.rect, new Vector2(.5f, .5f), source.pixelsPerUnit,
                0, SpriteMeshType.FullRect, new Vector4(edge, edge, edge, edge));
            return _portalWornFrame;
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
            var filter = CreateRect("Portal Inventory Filters", panel, new Vector2(.04f, .81f),
                new Vector2(.96f, .91f), CenterAnchor, Vector2.zero, Vector2.zero);
            int tabCount = 1 + EquipmentCategories.DisplayOrder.Length;
            float tabWidth = 1f / tabCount;
            for (int i = 0; i < tabCount; i++)
            {
                int selected = i == 0 ? -1 : EquipmentCategories.DisplayOrder[i - 1].Slot;
                var button = PortalButton("Portal Inventory Filter " + selected, filter,
                    i * tabWidth, 0f, (i + 1) * tabWidth - .012f, 1f,
                    _portalInventoryFilter == selected ? PortalTabActive : PortalTabInactive,
                    () => { _portalInventoryFilter = selected; redraw(); });
                button.anchorMin = button.anchorMax = new Vector2((i + .5f) * tabWidth, .5f);
                var sideLength = Mathf.Min(filter.rect.height, filter.rect.width * tabWidth * .9f);
                button.sizeDelta = Vector2.one * sideLength;
                float gap = Mathf.Max(0, (filter.rect.width * tabWidth - sideLength) * .5f - 1f);
                button.GetComponent<Image>().raycastPadding = new Vector4(-gap, -3f, -gap, -3f);
                button.GetComponent<Image>().sprite = LoadSprite(_portalInventoryFilter == selected ? GlassUiStyle.ActiveSlot : GlassUiStyle.Slot);
                if (selected < 0)
                    PortalLabel("All Label", button, .04f, .04f, .96f, .96f, 25,
                        PortalText("portalInventory.all"), GameTextRole.Button);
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
            var scrollPanel = CreateRect("Portal Inventory Grid Area", panel, new Vector2(.02f, .02f),
                new Vector2(.98f, gridTop), CenterAnchor, Vector2.zero, Vector2.zero);
            Canvas.ForceUpdateCanvases();
            var scroll = CreatePortalCollection(scrollPanel);
            var items = (from set in PortalGearCatalog.Current.sets
                         from category in EquipmentCategories.DisplayOrder
                         where (_portalInventoryFilter < 0 || category.Slot == _portalInventoryFilter)
                             && wardrobe.Owns(set.id, category.Slot)
                         select (Set: set.id, Slot: category.Slot)).ToList();
            if (items.Count == 0)
                BuildPortalEmptyCollection(scroll.content, "portalInventory.empty");
            else
            {
                Canvas.ForceUpdateCanvases();
                var grid = CreatePortalGrid(scroll.content, "Portal Owned Gear",
                    panel.rect.width - 70f, items.Count, 5);
                foreach (var item in items)
                {
                    var captured = item;
                    var card = PortalButton("Portal Inventory Item " + PortalGearCatalog.Key(item.Set, item.Slot),
                        grid, 0, 0, 1, 1, PortalWornFrame,
                        () => ShowPortalInventoryComparison(page, wardrobe, captured.Set, captured.Slot, preview, redraw));
                    ShowPortalItemIcon(card, PortalGearArt.Icon(PortalGearCatalog.Key(item.Set, item.Slot)),
                        .10f, .10f, .90f, .90f);
                }
            }

            var loadout = wardrobe.LoadoutFor(preview.Species);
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
                        ShowPortalInventoryComparison(page, wardrobe, set, category.Slot, preview, redraw);
                });
                if (category.Slot == PortalGearCatalog.HeadSlot)
                    preview.HeadwearSlot = wornSlot;
            }
            BuildPortalInventoryStats(root, loadout, shipHeader ? .845f : .89f);
            BuildPortalInventoryLevel(root);
        }

        private RectTransform BuildWornSlot(RectTransform root, (int Slot, int Icon, string Key, Vector2 Position) category,
            string set, Action onClick)
        {
            // In a compact viewport the two side columns have less room beside the stats panel.
            float side = Mathf.Min(root.rect.height * .10f, root.rect.width * .060f);
            bool worn = !string.IsNullOrEmpty(set);
            var icon = worn ? PortalGearArt.Icon(PortalGearCatalog.Key(set, category.Slot)) : PortalInventoryIcon(category.Icon);
            var point = category.Position;
            var wornCard = PortalButton("Portal Worn Slot " + category.Key, root,
                point.x, point.y, point.x, point.y, PortalWornFrame, onClick);
            float aspect = worn && icon ? icon.rect.width / icon.rect.height : 1f;
            wornCard.sizeDelta = PortalWornCardSize(aspect, side);
            var frame = wornCard.GetComponent<Image>();
            var wornFrame = PortalWornFrameSprite();
            if (wornFrame)
            {
                frame.sprite = wornFrame;
                frame.type = Image.Type.Sliced;
                frame.pixelsPerUnitMultiplier = wornFrame.rect.width * .2f / (side * .28f);
            }
            if (worn)
                ShowPortalItemIcon(wornCard, icon, .13f, .13f, .87f, .87f);
            else
            {
                frame.color = new Color(.76f, .85f, .94f, .95f);
                ShowPortalItemIcon(wornCard, icon, .22f, .22f, .78f, .78f);
                var hint = wornCard.Find("Item Icon");
                hint.name = "Slot Hint";
                hint.GetComponent<Image>().color = new Color(.80f, .92f, 1f, .82f);
            }
            return wornCard;
        }

        private void BuildPortalInventoryStats(RectTransform root, string[] equipped, float top)
        {
            var panel = PortalImage("Portal Inventory Stats", root, .81f, .17f, .99f, top, GlassUiStyle.TallPanel);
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
                var section = PortalImage("Section " + key, panel, .035f, bottom, .965f, y + .004f, GlassUiStyle.Section);
                var backing = section.GetComponent<Image>();
                backing.sprite = _whiteSprite;
                backing.color = new Color(.055f, .14f, .24f, .83f);
                PortalLabel("Heading " + key, panel, .09f, y - headingHeight, .92f, y, 23,
                    PortalText("portalInventory." + key), GameTextRole.Button, TextAlignmentOptions.MidlineLeft).color = SciFiTextStyle.CyanText;
                y -= headingHeight;

                foreach (var (stat, value) in rows)
                {
                    if (stat != rows[0].Key)
                        CreateModeBorderLine("Stat Divider", panel, new Vector2(.10f, y), new Vector2(.89f, y),
                            CenterAnchor, new Vector2(0f, 1f), Vector2.zero, _whiteSprite, new Color(.42f, .73f, .92f, .32f));
                    int icon = stat == "health" ? 5 : stat == "armor" ? 2 : stat == "damage" ? 1 : -1;
                    if (icon >= 0)
                        ShowPortalItemIcon(panel, PortalInventoryIcon(icon), .064f, y - rowHeight, .17f, y);
                    PortalLabel("Stat " + stat, panel, .19f, y - rowHeight, .72f, y, 21,
                        PortalText("portalInventory." + stat), GameTextRole.Body, TextAlignmentOptions.MidlineLeft);
                    var label = PortalLabel("Value " + stat, panel, .72f, y - rowHeight, .92f, y, 21,
                        value, GameTextRole.Numeric, TextAlignmentOptions.MidlineRight);
                    label.color = SciFiTextStyle.GoldText;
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
            string selected, int slot, PortalFighterPreview preview, Action redraw)
        {
            var overlay = CreateRect("Portal Item Comparison", page, Vector2.zero, Vector2.one,
                CenterAnchor, Vector2.zero, Vector2.zero);
            var dim = overlay.gameObject.AddComponent<Image>();
            dim.color = GlassUiStyle.Scrim;
            dim.raycastTarget = true;
            void Close() { overlay.gameObject.SetActive(false); Destroy(overlay.gameObject); }
            var dismiss = overlay.gameObject.AddComponent<Button>();
            dismiss.targetGraphic = dim;
            dismiss.transition = Selectable.Transition.None;
            dismiss.onClick.AddListener(Close);
            string current = wardrobe.LoadoutFor(preview.Species)[slot];
            void BuildCard(string id, bool active, float left, float right)
            {
                var card = PortalImage(active ? "Selected Item" : "Equipped Item", overlay,
                    left, .20f, right, .82f, GlassUiStyle.TallPanel);
                var blocker = card.gameObject.AddComponent<Button>();
                blocker.targetGraphic = card.GetComponent<Image>();
                blocker.targetGraphic.raycastTarget = true;
                blocker.transition = Selectable.Transition.None;
                var close = PortalButton("Portal Comparison Close", card, .81f, .85f, .94f, .95f,
                    GlassUiStyle.RoundButton, Close);
                var glyph = PortalLabel("Close Glyph", close, 0f, 0f, 1f, 1f, 29, GameText.CloseGlyph(), GameTextRole.Button);
                GlassUiStyle.ApplyClose(close.GetComponent<Image>(), glyph);
                PortalLabel("Comparison Heading", card, .08f, .84f, .80f, .94f, 27,
                    PortalText(active ? "portalInventory.selected" : "portalInventory.equipped"), GameTextRole.Button);
                if (string.IsNullOrEmpty(id))
                {
                    PortalLabel("Empty", card, .08f, .35f, .92f, .75f, 25,
                        PortalText("portalInventory.noEquipped"), GameTextRole.Body);
                    return;
                }
                var art = PortalImage("Comparison Icon", card, .17f, .555f, .83f, .83f, PortalSwordIcon, true).GetComponent<Image>();
                art.sprite = PortalGearArt.Icon(PortalGearCatalog.Key(id, slot));
                var set = PortalGearCatalog.GetSet(id);
                PortalLabel("Comparison Name", card, .04f, .452f, .96f, .553f, 28,
                    PortalText(PortalGearCatalog.NameKey(id, slot)), GameTextRole.Button).color = SciFiTextStyle.GoldText;
                var other = PortalGearCatalog.GetSet(active ? current : selected)?.Item(slot) ?? default;
                var basic = Rows(set.Item(slot), other);
                const float rowHeight = .09f;
                float cursor = .435f;
                ShowValues(basic);

                (string key, int value, int other)[] Rows(PortalStats stat, PortalStats compare) =>
                    new[] { ("damage", stat.damage, compare.damage), ("armor", stat.armor, compare.armor),
                        ("health", stat.hp, compare.hp), ("critChance", stat.crit, compare.crit),
                        ("evasion", stat.dodge, compare.dodge) }.Where(pair => pair.Item2 != 0 || pair.Item3 != 0).ToArray();

                void ShowValues((string key, int value, int other)[] rows)
                {
                    for (int i = 0; i < rows.Length; i++)
                    {
                        var (key, amount, _) = rows[i];
                        float x = .075f + (i % 2) * .435f, y = cursor - (i / 2 + 1) * rowHeight;
                        string value = amount.ToString() + (key is "critChance" or "evasion" ? "%" : "");
                        PortalLabel("Comparison " + key, card,
                            x, y, x + .427f, y + rowHeight, 22, PortalText("portalInventory." + key) + "  " + value,
                            GameTextRole.Body, TextAlignmentOptions.MidlineLeft);
                    }
                    cursor -= (rows.Length + 1) / 2 * rowHeight;
                }
                if (!active)
                {
                    var remove = PortalButton("Portal Unequip Current", card, .12f, .09f, .88f, .19f,
                        GlassUiStyle.Button, () =>
                        {
                            try
                            {
                                if (!wardrobe.Apply("", slot, false, () => AppServices.SaveService.Save(AppServices.SaveService.Current), preview.Species)) return;
                            }
                            catch (Exception error) when (error is System.IO.IOException || error is UnauthorizedAccessException)
                            {
                                PortalLabel("Save Error", card, .05f, .18f, .95f, .27f, 20,
                                    PortalText("portalGear.saveError"), GameTextRole.Body);
                                return;
                            }
                            preview.Build(page, wardrobe.LoadoutFor(preview.Species));
                            overlay.gameObject.SetActive(false);
                            Destroy(overlay.gameObject);
                            redraw();
                        });
                    var removeArt = remove.GetComponent<Image>();
                    removeArt.preserveAspect = false;
                    var removeLabel = PortalLabel("Unequip Label", remove, .05f, .05f, .95f, .95f, 25,
                        PortalText("portalGear.remove"), GameTextRole.Button);
                    GlassUiStyle.ApplyActionTone(removeArt, removeLabel, positive: false);
                    return;
                }
                var action = PortalButton("Portal Equip Selected", card, .12f, .09f, .88f, .19f,
                    GlassUiStyle.Button, () =>
                    {
                        try
                        {
                            if (!wardrobe.Apply(id, slot, false, () => AppServices.SaveService.Save(AppServices.SaveService.Current), preview.Species)) return;
                        }
                        catch (Exception error) when (error is System.IO.IOException || error is UnauthorizedAccessException)
                        {
                            PortalLabel("Save Error", card, .05f, .18f, .95f, .27f, 20,
                                PortalText("portalGear.saveError"), GameTextRole.Body);
                            return;
                        }
                        preview.Build(page, wardrobe.LoadoutFor(preview.Species));
                        overlay.gameObject.SetActive(false);
                        Destroy(overlay.gameObject);
                        redraw();
                    });
                action.GetComponent<Image>().preserveAspect = false;
                bool available = wardrobe.CanEquip(id, slot, preview.Species);
                action.GetComponent<Image>().color = available ? SciFiTextStyle.SuccessText : SciFiTextStyle.SecondaryText;
                action.GetComponent<Button>().interactable = available && id != current;
                PortalLabel("Equip Label", action, .05f, .05f, .95f, .95f, 25,
                    PortalText("portalInventory.equip"), GameTextRole.Button);
                if (!available)
                    PortalLabel("Equipment In Use", card, .08f, .19f, .92f, .29f, 19,
                        PortalText("portalGear.equippedByAnother"), GameTextRole.Body);
            }
            if (current == selected)
                BuildCard(current, false, .365f, .635f);
            else
            {
                BuildCard(current, false, .215f, .485f);
                BuildCard(selected, true, .515f, .785f);
            }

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
