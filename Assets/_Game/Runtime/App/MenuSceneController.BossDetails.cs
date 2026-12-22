using System;
using Game.Core;
using Game.Core.Localization;
using Game.Gameplay.Battle.Units;
using Game.Gameplay.Battle.Weapons;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Finish = Game.App.StarAtlasPlaque.Finish;

namespace Game.App
{
    public sealed partial class MenuSceneController
    {
        private const string BossCheck = "UI/Menu/Rewards/Icons/check";

        private void BuildBossDetails(int index, BossAccess access)
        {
            // Keep the territory glass and its render texture while replacing the contents.
            foreach (Transform child in _bossPanel)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            _startBossBattle = null;
            var boss = BossRoster[index];
            _bossPanel.sizeDelta = new Vector2(604, access.Ready ? 682 : 604);
            _bossPanel.anchoredPosition = new Vector2(1196, access.Ready ? -19 : -56);
            var edge = AtlasDisc(_bossPanel, "Boss Number Rim", 93, -211, Finish.Pearl);
            edge.anchoredPosition = new Vector2(-211, _bossPanel.sizeDelta.y * .5f - 83);
            var disc = AtlasDisc(edge, "Boss Number Badge", 80, 0, Finish.Navy);
            var number = AtlasLabel("Boss Number", disc, (index + 1).ToString("00"), 41, new Vector2(71,63));
            number.color = Color.white;
            BossLabel(_bossPanel, "Boss Name", T(boss.NameKey), 153, 40, 414, 84, 53);

            if (!access.Ready)
            {
                BossTactics(boss, 149, 273, 116);
                var notice = BossInset("Boss Development", 420, 124);
                ArenaPicture(notice, "Hourglass", "UI/Battle/Pearl/hourglass", 26, 23, 74, 77, true);
                BossLabel(notice, "Development Status", T("bossLobby.development"), 112, 15, 404, 94, 39, true);
                return;
            }

            var weapons = AppServices.Content.Weapons;
            var mainId = GameSessionContext.BossWeapons(boss.Id)[0];
            var primary = Array.Find(weapons, w => w != null && w.WeaponId == mainId);
            if (PrototypeArchetypeLibrary.TryGetById(GameSessionContext.BossArchetype(boss.Id), out var archetype))
                BossStat("Health", 34, T("portalInventory.health"), archetype.MaxHealth.ToString(),
                    LoadSprite("UI/Generated/Portal/Icons/portal_icon_heart"));
            if (primary != null)
                BossStat("Damage", 313, T("architect.detail.statDamage"), primary.Damage.ToString(), GlassUiStyle.PearlStatIcon(0));
            BossTactics(boss, 216, 288, 76);
            if (!access.CanLaunch)
            {
                BossRequirements(access);
                return;
            }

            string trophy = GameSessionService.BossWeaponReward(boss.Id);
            var reward = trophy == null ? null : Array.Find(weapons, w => w != null && w.WeaponId == trophy);
            bool owned = reward != null && AppServices.SaveService.Current.inventory.unlockedWeaponIds.Contains(trophy);
            if (reward != null && (!access.Defeated || owned))
                BossWeaponRow(reward, T(owned ? "bossLobby.received" : "bossLobby.firstWin"));
            else if (access.Defeated)
            {
                var completed = BossInset("Boss Completion", 365, 138);
                ArenaPicture(completed, "Check", BossCheck, 33, 34, 68, 68, true);
                BossLabel(completed, "Boss Cleared Label", T("bossLobby.defeated"), 120, 9, 390, 120, 32, true);
            }
            else if (primary != null)
                BossWeaponRow(primary, GameText.Weapon);

            var start = ArenaButton(_bossPanel, boss.LaunchName, T("bossLobby.startBattle"), 48, 534, 508, 110,
                StartSelectedBossBattle, art: "UI/Generated/SettingsPearl/primary", pearl: true);
            _startBossBattle = start.GetComponent<Button>();
            var label = start.Find("Title").GetComponent<TMP_Text>();
            label.name = "Boss Launch Label";
            label.fontStyle |= FontStyles.Bold;
            label.fontSizeMax = 46;
            label.fontSizeMin = 18;
        }

        private void BossTactics(LobbyBoss boss, float y, float tipY, float height)
        {
            var text = BossLabel(_bossPanel, "Boss Description", T(boss.TextPrefix + "Action"),
                42, y, 519, height, 30, true);
            text.fontStyle = FontStyles.Normal;
            var target = ArenaBox(_bossPanel, "Boss Target", 36, tipY + (height - 55) * .5f, 55, 55)
                .gameObject.AddComponent<Image>();
            target.sprite = GlassUiStyle.PearlStatIcon(3);
            target.raycastTarget = false;
            BossLabel(_bossPanel, "Boss Tip", T(boss.TextPrefix + "Tip"), 101, tipY, 465, height, 28, true);
        }

        private void BossStat(string id, int x, string caption, string value, Sprite icon)
        {
            var root = ArenaBox(_bossPanel, "Boss " + id, x, 140, 260, 68);
            var panel = root.gameObject.AddComponent<StarAtlasPlaque>();
            panel.raycastTarget = false;
            var symbol = ArenaBox(root, "Icon", 11, 10, 48, 48).gameObject.AddComponent<Image>();
            symbol.raycastTarget = false;
            symbol.sprite = icon;
            symbol.preserveAspect = true;
            if (id == "Health") symbol.color = new Color(1f,.24f,.27f);
            BossLabel(root, "Boss " + id + " Caption", caption, 65, 4, 111, 60, 23, false, true);
            BossLabel(root, "Boss " + id + " Value", value, 178, 3, 65, 62, 35, false, true);
        }

        private void BossWeaponRow(WeaponDefinition weapon, string caption)
        {
            var row = BossInset("Boss Weapon Row", 368, 140);
            var icon = AtlasIcon("Weapon Icon", row, "UI/Weapons/" + weapon.IconId, 123, new Vector2(-182,0));
            var key = "Catalog/" + weapon.IconId;
            if (!_sprites.TryGetValue(key, out var sprite))
                _sprites[key] = sprite = GlassUiStyle.CropCatalogWeaponSprite(icon.sprite);
            icon.sprite = sprite;
            var title = BossLabel(row, "Weapon Caption", caption, 178, 10, 340, 44, 23);
            title.color = new Color32(59,84,125,255);
            BossLabel(row, "Boss Weapon", WeaponDisplayNames.Get(weapon.WeaponId), 178, 50, 340, 80, 32, true);
        }

        private void BossRequirements(BossAccess access)
        {
            var inset = BossInset("Boss Requirements", 370, 153);
            BossLabel(inset, "Requirements Heading", T("bossLobby.requirements"), 30, 6, 475, 45, 29);
            string level = GameText.Localized("bossLobby.reachLevel", string.Empty, new LocalizationArgument("level", access.Level));
            BossRequirement(inset, "Level", level, access.LevelMet, 53);
            if (access.Previous != null)
                BossRequirement(inset, "Victory", T("bossLobby.defeat." + access.Previous), access.PreviousMet, 98);

            var status = ArenaBox(_bossPanel, "Boss Battle Locked", 48, 541, 508, 98);
            var plate = status.gameObject.AddComponent<StarAtlasPlaque>();
            plate.Surface = Finish.Muted;
            plate.raycastTarget = false;
            ArenaPicture(status, "Lock", AtlasLock, 35, 22, 53, 54, true);
            BossLabel(status, "Boss Locked Label", T("bossLobby.blocked"), 100, 5, 376, 88, 36, true, true);
        }

        private void BossRequirement(RectTransform row, string id, string text, bool met, float y)
        {
            var icon = ArenaBox(row, "Boss " + id + " Requirement", 31, y+4, 33, 33);
            var badge = icon.gameObject.AddComponent<StarAtlasPlaque>();
            badge.Surface = Finish.Navy;
            badge.raycastTarget = false;
            if (met) AtlasIcon("Check", icon, BossCheck, 26);
            else AtlasDisc(icon, "Pending", 24, 0, Finish.Pearl);
            BossLabel(row, "Boss " + id + " Condition", text, 79, y, 430, 42, 26);
        }

        private RectTransform BossInset(string name, float y, float height)
        {
            var row = ArenaBox(_bossPanel, name, 32, y, 540, height);
            var inset = row.gameObject.AddComponent<Image>();
            inset.raycastTarget = false;
            inset.sprite = GlassUiStyle.SettingsInset;
            inset.type = Image.Type.Sliced;
            inset.pixelsPerUnitMultiplier = 2;
            inset.color = new Color(.80f,.91f,1f);
            return row;
        }

        private TMP_Text BossLabel(Transform parent, string name, string text, float x, float y, float w,
            float h, int size, bool wrap = false, bool center = false)
        {
            var label = ArenaText(parent, name, text, x, y, w, h, size,
                alignment: center ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft, pearl: true);
            label.fontSizeMin = 13;
            label.fontStyle |= FontStyles.Bold;
            label.characterSpacing = -2;
            if (wrap) label.textWrappingMode = TextWrappingModes.Normal;
            return label;
        }
    }
}
