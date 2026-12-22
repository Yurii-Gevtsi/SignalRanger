using System.Linq;
using Game.Core.Modes;
using System.Collections.Generic;
using Game.Core.Localization;
using Game.Progression;
using Game.Progression.Modes;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Finish = Game.App.StarAtlasPlaque.Finish;

namespace Game.App
{
    public sealed partial class MenuSceneController
    {
        private const string RaidArt = RaidBriefing.Art;
        private readonly List<(RaidDifficulty Difficulty, StarAtlasPlaque Surface, GameObject Check)> _raidDifficultyCards = new(4);
        private TMP_Text _raidCoinAmount, _raidExperienceAmount, _raidChipAmount;

        private void BuildRaidModeContent(Transform parent)
        {
            var backdrop = CreateImage("Raid Preview Art", _campaignCardOverlay.transform, Vector2.zero, Vector2.one,
                CenterAnchor, Vector2.zero, Vector2.zero, RaidArt + "raid_scene", false, null);
            backdrop.SetAsFirstSibling();
            var page = CreateRect("Raid Preview", parent, CenterAnchor, CenterAnchor, CenterAnchor, ArenaPageSize, Vector2.zero);
            RaidDroid(page, "scout", 581, 365, 121, true);
            RaidDroid(page, "assault", 758, 375, 147, true);
            RaidDroid(page, "heavy", 990, 372, 181, true);
            BuildRaidMissions(page);

            var backing = ArenaPicture(page, "Raid Difficulty Panel", SatinMenuStyle.LargePanel, 1200, 15, 610, 704);
            ApplyCampaignPearl(backing);
            var panel = _raidRegularPanel = ArenaBox(backing, "Raid Standard", 0, 0, 610, 704);
            ArenaPicture(panel, "Shield", "UI/Generated/Portal/Icons/portal_icon_shield", 80, 13, 85, 85, true);
            ArenaInk(panel, "Raid Difficulty Label", GameText.RaidDifficultyLabel(), 178, 5, 410, 88, 53);
            _raidDifficultyCards.Clear();
            bool admin = AppServices.IsAdminModeEnabled;
            float step = admin ? 81 : 108;
            CreateRaidDifficultyCard(panel, RaidDifficulty.Easy, "scout", 98, step, .73f);
            CreateRaidDifficultyCard(panel, RaidDifficulty.Normal, "assault", 98 + step, step, .84f);
            CreateRaidDifficultyCard(panel, RaidDifficulty.Hard, "heavy", 98 + step * 2, step, .95f);
            if (admin) CreateRaidDifficultyCard(panel, RaidDifficulty.Test, "scout", 98 + step * 3, step, .73f);

            ArenaInk(panel, "Raid Rewards Title", RaidText("victory"), 40, 424, 530, 57, 37, TextAlignmentOptions.Center);
            _raidCoinAmount = CreateRaidReward(panel, "Coin", "UI/Shop/coin", 35);
            _raidExperienceAmount = CreateRaidReward(panel, "Experience", RaidArt + "raid_xp", 228);
            ArenaInk(panel, "Experience Emblem", GameText.CampaignExperienceAbbreviation(), 239, 504, 48, 35, 22,
                TextAlignmentOptions.Center);
            _raidChipAmount = CreateRaidReward(panel, "Chip", "UI/Common/chip_2", 420);
            _raidTestPanel = null;
            if (admin) BuildRaidTestPanel(backing);
            SelectRaidDifficulty(_selectedRaidDifficulty);
            var start = ArenaButton(backing, "Start Raid", GameText.EnterBattle(), 22, 566, 566, 119, StartSelectedRaid,
                art: RaidBriefing.Primary, pearl: true);
            var title = start.Find("Title").GetComponent<TMP_Text>();
            title.name = "Start Raid Label";
            title.fontStyle = FontStyles.Bold;
            title.fontSizeMax = 48;
            title.fontSize = 48;
            title.fontSizeMin = 19;
            title.rectTransform.offsetMin += new Vector2(90,0);
            title.rectTransform.offsetMax -= new Vector2(52,0);
            ArenaPicture(start, "Play", SectorViewArt + "play-mark", 82, 33, 48, 47, true).GetComponent<Image>().color = SatinMenuStyle.Ink;
        }

        private void BuildRaidMissions(RectTransform page)
        {
            var panel = _missionStrip = ArenaInset(page, "Raid Missions", 22, 406, 1165, 316, Finish.Inset);
            ArenaText(panel, "Raid Missions Title", RaidText("missions"), 28, 6, 355, 55, 36,
                alignment: TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
            ArenaText(panel, "Raid Random Mission", RaidText("random"), 399, 6, 335, 55, 25,
                alignment: TextAlignmentOptions.Center).color = new Color32(255, 212, 120, 255);
            ArenaText(panel, "Raid Arena Caption", RaidText("autoArena"), 744, 6, 388, 55, 24,
                alignment: TextAlignmentOptions.MidlineRight).color = new Color32(160, 225, 255, 255);
            ArenaRule(panel, 36, 63, 1093);
            for (int i = 0; i < RaidBriefing.Missions.Length; i++)
            {
                var mission = RaidBriefing.Missions[i];
                var x = 15 + i * 227;
                var key = RaidBriefing.Key(mission);
                var slot = ArenaBox(panel, "Raid Mission " + key, x, 69, 227, 235);
                var hit = slot.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                var button = slot.gameObject.AddComponent<Button>();
                button.targetGraphic = hit;
                int slotIndex = i;
                button.onClick.AddListener(() =>
                {
                    if (_selectedRaidDifficulty != RaidDifficulty.Test)
                        RaidBriefing.Preview(_campaignCardOverlay.transform, mission, (int)_selectedRaidDifficulty);
                    else if (AppServices.IsAdminModeEnabled)
                    {
                        _testMission = slotIndex;
                        RefreshRaidExercise();
                    }
                });
                if (x > 15)
                {
                    var line = ArenaBox(slot, "Divider", 0, 19, 2, 190).gameObject.AddComponent<Image>();
                    line.color = new Color(.28f,.74f,1,.52f);
                    line.raycastTarget = false;
                }
                float size = mission == Game.Core.Modes.RaidMission.Hunt ? 199 : 160;
                ArenaPicture(slot, "Icon", RaidBriefing.Icon(mission), 11, 81 - size / 2, 205, size, true);
                var label = ArenaText(slot, "Title", RaidText(key), 9, 157, 209,
                    72, 29, alignment: TextAlignmentOptions.Center);
                label.textWrappingMode = TextWrappingModes.Normal;
                label.fontStyle = FontStyles.Bold;
                label.fontSizeMin = 14;
            }
        }

        // Static UI pose. Keep the small soles separate from the body as in the crew rig.
        private void RaidDroid(RectTransform parent, string skin, float x, float floor, float height, bool shadow)
        {
            const string art = "Visuals/Species/sigma/";
            bool heavy = skin == "heavy", scout = skin == "scout";
            if (shadow) ArenaPicture(parent, "Contact", "UI/Generated/MainMenu/alien_floor_shadow",
                x - height * .7f, floor - height * .09f, height * 1.4f, height * .17f);
            var root = ArenaBox(parent, "Droid", x - height * .75f, floor - height, height * 1.5f, height);
            void Part(string name, string path, float dx, float y, float w, float h)
                => ArenaPicture(root, name, art + path, .75f * height + dx * height / 110,
                    y * height / 110, w * height / 110, h * height / 110);
            Part("Foot Near", "shared/foot_near", heavy ? -42 : scout ? -29 : -35, 100, 32, 10);
            Part("Foot Far", "shared/foot_far", heavy ? 10 : scout ? 10 : 5, 100, 30, 10);
            Part("Hand Far", "shared/idle_far", heavy ? 40 : scout ? 39 : 33, 70, 28, 26);
            float width = scout ? 132 : heavy ? 114 : 92;
            Part("Body", skin + "/sigma_" + skin, scout ? -82 : -width / 2, 0, width, 100);
            Part("Hand Near", "shared/idle_near", heavy ? -53 : scout ? -43 : -47, 70, 29, 27);
        }

        private void CreateRaidDifficultyCard(RectTransform panel, RaidDifficulty difficulty, string icon,
            float y, float step, float ratio)
        {
            float height = step - 9;
            var rect = CampaignCapsule("Raid " + difficulty, panel, 352 - y - height / 2, 566, height, Finish.Pearl,
                true, () => SelectRaidDifficulty(difficulty));
            var check = ArenaInset(rect, "Check", 488, height / 2 - 26, 52, 52, Finish.Navy);
            ArenaPicture(check, "Tick", "UI/Generated/daily_login_terminal/check", 6, 6, 40, 40, true);
            _raidDifficultyCards.Add((difficulty, rect.GetComponent<StarAtlasPlaque>(), check.gameObject));
            var h = height * ratio;
            RaidDroid(rect, icon, 100, (height + h) / 2, h, false);
            bool test = difficulty == RaidDifficulty.Test;
            ArenaInk(rect, "Title", test ? GameText.RaidDifficultyTest() : GameText.MissionDifficulty((int)difficulty),
                178, 1, 303, test ? height : height * .56f, 39);
            if (!test)
                ArenaInk(rect, "Droid Class", RaidText(icon), 180, height * .51f, 301, height * .43f, 27)
                    .fontStyle = FontStyles.Normal;
        }

        private void SelectRaidDifficulty(RaidDifficulty difficulty)
        {
            if (difficulty == RaidDifficulty.Test && !AppServices.IsAdminModeEnabled)
                difficulty = RaidDifficulty.Normal;
            _selectedRaidDifficulty = difficulty;
            bool testing = difficulty == RaidDifficulty.Test;
            _raidRegularPanel.gameObject.SetActive(!testing);
            if (_raidTestPanel) _raidTestPanel.gameObject.SetActive(testing);
            _missionStrip.Find("Raid Random Mission").gameObject.SetActive(!testing);
            _missionStrip.Find("Raid Arena Caption").gameObject.SetActive(!testing);
            if (testing) RefreshRaidExercise();
            foreach (var (tier, surface, check) in _raidDifficultyCards)
            {
                surface.Surface = tier == difficulty ? Finish.Amber : Finish.Pearl;
                check.SetActive(tier == difficulty);
            }

            var battles = AppServices.ActivityProgress?.GetProgress(ActivityMetric.ArenaBattlesPlayed, ActivityPeriod.Daily) ?? 0;
            var reward = difficulty == RaidDifficulty.Test
                ? default
                : AppServices.RepeatableBattleRewards?.PreviewRaidVictory(difficulty, battles) ?? default;
            _raidCoinAmount.text = reward.Credits.ToString();
            _raidExperienceAmount.text = reward.CommanderExperience.ToString();
            _raidChipAmount.text = reward.Blueprints.ToString();
        }

        private TMP_Text CreateRaidReward(Transform panel, string name, string resource, float x)
        {
            ArenaPicture(panel, name + " Icon", resource, x, 485, 70, 69, true);
            return ArenaInk(panel, name + " Amount", string.Empty, x+75, 485, 87, 69, 37, TextAlignmentOptions.Center);
        }

        private RectTransform _raidRegularPanel, _raidTestPanel, _missionStrip;
        private readonly TMP_Text[] _exerciseValues = new TMP_Text[4];
        private CampaignPlanetCatalog.Planet[] _testMaps;
        private int _testMission = -1, _testMap;
        private RaidModifier _testEffect;
        private RaidDifficulty _testTier = RaidDifficulty.Normal;

        private void BuildRaidTestPanel(RectTransform backing)
        {
            _testMaps = CampaignPlanetCatalog.Sectors.SelectMany(s => s.Planets)
                .Where(p => AppServices.Content.Arenas.Any(a => a && a.ArenaId == p.ArenaId))
                .GroupBy(p => p.ArenaId).Select(g => g.First()).ToArray();
            if (_testMaps.Length == 0) return;
            _testMap %= _testMaps.Length;
            var panel = _raidTestPanel = ArenaBox(backing, "Raid Exercise", 0, 0, 610, 704);
            ArenaInk(panel, "Test Title", RaidText("testTitle"), 82, 8, 500, 78, 48, TextAlignmentOptions.Center);
            TestArrow(panel, "Test Back", 0, false, () => SelectRaidDifficulty(_testTier));
            ArenaInk(panel, "No Reward", RaidText("noReward"), 30, 502, 550, 60, 34, TextAlignmentOptions.Center);
            void Row(int i, string id, string label, System.Action<int> change)
            {
                var row = ArenaInset(panel, id, 22, 90 + 103 * i, 566, 95, Finish.Pearl);
                ArenaInk(row, "Label", label.ToUpperInvariant(), 82, 3, 402, 33, 25, TextAlignmentOptions.Center);
                _exerciseValues[i] = ArenaInk(row, "Value", string.Empty, 76, 31, 414, 57, 39, TextAlignmentOptions.Center);
                void Apply(int step) { change(step); RefreshRaidExercise(); }
                TestArrow(row, id + " Previous", 0, false, () => Apply(-1));
                TestArrow(row, id + " Next", 476, true, () => Apply(1));
            }

            int Wrap(int index, int step, int size) => (index + step + size) % size;
            Row(0, "Test Mission", RaidText("mission"), d =>
                _testMission = Wrap(_testMission + 1, d, RaidBriefing.Missions.Length + 1) - 1);
            Row(1, "Test Map", RaidText("map"), d => _testMap = Wrap(_testMap, d, _testMaps.Length));
            Row(2, "Test Modifier", RaidText("modifier"), d =>
                _testEffect = (RaidModifier)Wrap((int)_testEffect, d, System.Enum.GetValues(typeof(RaidModifier)).Length));
            Row(3, "Test Difficulty", GameText.RaidDifficultyLabel(), d =>
                _testTier = (RaidDifficulty)Wrap((int)_testTier, d, 3));
        }

        private void TestArrow(Transform parent, string id, int x, bool right, System.Action action)
        {
            var hit = ArenaBox(parent, id, x, 0, 90, 94);
            var area = hit.gameObject.AddComponent<Image>();
            area.color = new Color(1, 1, 1, .012f);
            var button = hit.gameObject.AddComponent<Button>();
            var arrow = ArenaPicture(hit, "Arrow", SectorViewArt + "route-arrow", 20, 21, 50, 52, true);
            arrow.pivot = new Vector2(.5f, .5f);
            arrow.anchoredPosition = new Vector2(45, -47);
            arrow.localScale = new Vector3(right ? 1 : -1, 1, 1);
            var icon = arrow.GetComponent<Image>();
            icon.color = new Color32(20, 158, 211, 255);
            icon.raycastTarget = true;
            button.targetGraphic = icon;
            button.onClick.AddListener(() => { if (AppServices.IsAdminModeEnabled) action(); });
        }

        private void RefreshRaidExercise()
        {
            if (!_raidTestPanel) return;
            bool free = _testMission < 0;
            _exerciseValues[0].text = RaidText(free ? "sandbox" : RaidBriefing.Key(RaidBriefing.Missions[_testMission]));
            var map = _testMaps[_testMap];
            if (free)
            {
                var arena = AppServices.Session.PrepareRaid(RaidDifficulty.Test, "preview").ArenaId;
                map = _testMaps.FirstOrDefault(p => p.ArenaId == arena);
            }
            _exerciseValues[1].text = GameText.Localized(map.LocalizationKey, string.Empty);
            _exerciseValues[2].text = RaidText(RaidBriefing.EffectKey(free ? RaidModifier.None : _testEffect));
            _exerciseValues[3].text = free ? GameText.RaidDifficultyTest() : GameText.MissionDifficulty((int)_testTier);
            for (int i = 1; i < 4; i++)
                foreach (var button in _exerciseValues[i].transform.parent.GetComponentsInChildren<Button>(true))
                    button.interactable = !free;
        }

        private static string RaidText(string suffix) => GameText.Localized("raidLobby." + suffix, string.Empty);
    }
}
