using System.Collections.Generic;
using Game.Core.Localization;
using Game.Progression;
using Game.Progression.Modes;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    public sealed partial class MenuSceneController
    {
        private const string RaidArt = "UI/Generated/Raid/";
        private const float RaidRewardRowY = -214f;
        private readonly List<(RaidDifficulty Difficulty, Image Image)> _raidDifficultyCards = new(3);
        private TMP_Text _raidCoinAmount;
        private TMP_Text _raidExperienceAmount;
        private TMP_Text _raidChipAmount;

        private void BuildRaidModeContent(Transform parent)
        {
            var left = CreateRect("Raid Illustration Panel", parent, CenterAnchor, CenterAnchor,
                CenterAnchor, new Vector2(1056f, 684f), new Vector2(-302f, -1f));
            CreateLobbyIllustration(left, "Raid Preview", RaidArt + "raid_scene",
                new Vector2(0f, 51f), new Vector2(1056f, 582f));
            var footer = CreateLobbyImage(left, "Raid Footer", GlassUiStyle.Section,
                new Vector2(0f, -291f), new Vector2(1056f, 102f));
            CreateLobbyImage(footer, "Sigma Emblem", RaidArt + "raid_sigma",
                new Vector2(-375f, 0f), new Vector2(90f, 78f), keepAspect: true);
            CreateLobbyLabel(footer, "Raid Descent Caption", RaidText("sigmaDrop"), new Vector2(-171f, 0f),
                new Vector2(290f, 78f), 31, GameTextRole.Button, gold: true);
            CreateLobbyImage(footer, "Terrain Pin", RaidArt + "raid_pin",
                new Vector2(95f, 0f), new Vector2(74f, 72f), keepAspect: true);
            CreateLobbyLabel(footer, "Raid Arena Caption", RaidText("autoArena"), new Vector2(321f, 0f),
                new Vector2(344f, 78f), 27, GameTextRole.Body);

            var right = CreateLobbyImage(parent, "Raid Difficulty Panel", GlassUiStyle.PearlDetails,
                new Vector2(538f, -1f), new Vector2(596f, 684f));
            CreateLobbyIllustration(right, "Raid Header Art", RaidArt + "raid_banner",
                new Vector2(0f, 291f), new Vector2(580f, 92f));
            GlassUiStyle.ApplyPearlInk(CreateLobbyLabel(right, "Raid Difficulty Label", GameText.RaidDifficultyLabel(), new Vector2(0f, 214f),
                new Vector2(540f, 34f), 29, GameTextRole.Button, TextAlignmentOptions.Center));

            _raidDifficultyCards.Clear();
            bool admin = AppServices.IsAdminModeEnabled;
            float cardHeight = admin ? 78f : 112f;
            CreateRaidDifficultyCard(right, RaidDifficulty.Easy, admin ? 155f : 136f, "scout", new Vector2(128f, 66f), cardHeight);
            CreateRaidDifficultyCard(right, RaidDifficulty.Normal, admin ? 73f : 18f, "assault", new Vector2(144f, 74f), cardHeight);
            CreateRaidDifficultyCard(right, RaidDifficulty.Hard, admin ? -9f : -98f, "heavy", new Vector2(174f, 89f), cardHeight);
            if (admin)
                CreateRaidDifficultyCard(right, RaidDifficulty.Test, -91f, "scout", new Vector2(128f, 66f), cardHeight);
            GlassUiStyle.ApplyPearlInk(CreateLobbyLabel(right, "Raid Rewards Title", RaidText("rewards"), new Vector2(0f, -166f),
                new Vector2(540f, 35f), 28, GameTextRole.Button, TextAlignmentOptions.Center));
            _raidCoinAmount = CreateRaidReward(right, "Coin", "UI/Shop/coin", -170f);
            _raidExperienceAmount = CreateRaidReward(right, "Experience", RaidArt + "raid_xp", 0f);
            GlassUiStyle.ApplyPearlInk(CreateLobbyLabel(right, "Experience Emblem", GameText.CampaignExperienceAbbreviation(), new Vector2(-27f, RaidRewardRowY),
                new Vector2(41f, 26f), 20, GameTextRole.Button, TextAlignmentOptions.Center));
            _raidChipAmount = CreateRaidReward(right, "Chip", "UI/Common/chip_2", 170f);
            SelectRaidDifficulty(_selectedRaidDifficulty);

            CreateModeButton(right, "Start Raid", GameText.EnterBattle(), new Vector2(0f, -288f),
                StartSelectedRaid, true);
        }

        private void CreateRaidDifficultyCard(Transform parent, RaidDifficulty difficulty, float y, string icon,
            Vector2 iconSize, float height)
        {
            var rect = CreateImageButton($"Raid {difficulty}", parent, CenterAnchor, CenterAnchor, CenterAnchor,
                new Vector2(556f, height), new Vector2(0f, y), GlassUiStyle.PearlCard,
                () => SelectRaidDifficulty(difficulty));
            var image = rect.GetComponent<Image>();
            image.preserveAspect = false;
            _raidDifficultyCards.Add((difficulty, image));
            bool test = difficulty == RaidDifficulty.Test;
            CreateLobbyImage(rect, "Droid", RaidArt + "raid_" + icon, new Vector2(-172f, 0f),
                iconSize * Mathf.Min(1f, height * .83f / iconSize.y), keepAspect: true);
            GlassUiStyle.ApplyPearlInk(CreateLobbyLabel(rect, "Title", test ? GameText.RaidDifficultyTest() : GameText.MissionDifficulty((int)difficulty),
                new Vector2(51f, test ? 0f : height < 100f ? 12f : 18f),
                new Vector2(276f, 39f), 33, GameTextRole.Button));
            if (!test)
                GlassUiStyle.ApplyPearlInk(CreateLobbyLabel(rect, "Droid Class", RaidText(icon), new Vector2(51f, height < 100f ? -18f : -23f),
                    new Vector2(276f, 35f), 24, GameTextRole.Body));
            CreateLobbyImage(rect, "Chevron", ArenaArt + "arena_chevron",
                new Vector2(237f, 0f), new Vector2(18f, 28f));
        }

        private void SelectRaidDifficulty(RaidDifficulty difficulty)
        {
            if (difficulty == RaidDifficulty.Test && !AppServices.IsAdminModeEnabled)
                difficulty = RaidDifficulty.Normal;
            _selectedRaidDifficulty = difficulty;
            foreach (var (tier, image) in _raidDifficultyCards)
            {
                GlassUiStyle.ApplyPearlSurface(image, tier == difficulty ? GlassUiStyle.PearlSelectedCard : GlassUiStyle.PearlCard);
            }

            var battles = AppServices.ActivityProgress?.GetProgress(ActivityMetric.ArenaBattlesPlayed, ActivityPeriod.Daily) ?? 0;
            var reward = difficulty == RaidDifficulty.Test
                ? default
                : AppServices.RepeatableBattleRewards?.PreviewRaidVictory(difficulty, battles) ?? default;
            _raidCoinAmount.text = reward.Credits.ToString();
            _raidExperienceAmount.text = reward.CommanderExperience.ToString();
            _raidChipAmount.text = reward.Blueprints.ToString();
        }

        private TMP_Text CreateRaidReward(Transform parent, string name, string resource, float x)
        {
            CreateLobbyImage(parent, name + " Icon", resource, new Vector2(x - 27f, RaidRewardRowY), new Vector2(67f, 60f),
                keepAspect: true);
            var amount = CreateLobbyLabel(parent, name + " Amount", string.Empty, new Vector2(x + 49f, RaidRewardRowY),
                new Vector2(78f, 46f), 28, GameTextRole.Numeric);
            GlassUiStyle.ApplyPearlInk(amount);
            return amount;
        }

        private static string RaidText(string suffix) => GameText.Localized("raidLobby." + suffix, string.Empty);
    }
}
