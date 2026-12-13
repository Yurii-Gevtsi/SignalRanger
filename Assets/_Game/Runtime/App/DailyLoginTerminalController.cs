using System;
using System.Globalization;
using Game.Core.Localization;
using Game.Progression;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Game.App.FestiveRewardUi;

namespace Game.App
{
    internal sealed class DailyLoginTerminalController : MonoBehaviour
    {
        private const string RewardIcons = "UI/Menu/Rewards/Icons/";
        private const float PreviewCenterX = -505f;
        private const float PreviewAmountOffset = 273f;
        private static readonly Color MutedText = new(.65f, .78f, .88f);
        private readonly DayCard[] _cards = new DayCard[DailyLoginRewards.DayCount];
        private Action _onClosed;
        private int _today;
        private long _period;
        private Button _claim;
        private TMP_Text _claimLabel;

        private sealed class DayCard
        {
            public Image Frame;
            public Image Icon;
            public TMP_Text Label;
            public TMP_Text Amount;
            public Image StateGlow;
            public GameObject Check;
        }

        public static void Open(Action onClosed)
        {
            var progress = AppServices.ActivityProgress;
            var claimedToday = progress?.IsDailyLoginRewardClaimed() == true;
            if (progress == null || (claimedToday && !AppServices.PreviewDailyLoginTerminalOnEveryLaunch))
            {
                onClosed?.Invoke();
                return;
            }

            var root = new GameObject("Daily Login Terminal");
            var terminal = root.AddComponent<DailyLoginTerminalController>();
            terminal._onClosed = onClosed;
            terminal._period = progress.GetPeriodStartUtcTicks(ActivityPeriod.Daily);
            terminal._today = progress.GetDailyLoginStreakDay();
            terminal.Build(claimedToday);
        }

        private void Build(bool claimedToday)
        {
            var panel = CreateWindow(transform, "Daily Login", new Vector2(1740f, 948f), "Daily Login Terminal Canvas");
            CreateTitle(panel, "Daily Login Title", 392f, 1160f, GameText.DailyLoginTitle(), 58);
            var close = Picture("Daily Login Close", panel, Vector2.zero, new Vector2(70f, 70f), GlassUiStyle.RoundButton);
            var closeGlyph = Label("Close Glyph", close.transform, Vector2.zero, new Vector2(70f, 70f),
                GameText.CloseGlyph(), 38, GameTextRole.DisplayTitle);
            GlassUiStyle.ApplyClose(close, closeGlyph);
            MakeButton(close, Close);

            BuildPreview(panel, DailyLoginRewards.ForDay(_today));
            for (var day = 1; day <= _cards.Length; day++)
                BuildDay(panel, day, DailyLoginRewards.ForDay(day));

            var claimArt = Picture("Login Reward Claim", panel, new Vector2(PreviewCenterX, -348f),
                new Vector2(535f, 113f), GlassUiStyle.Button);
            _claim = MakeButton(claimArt, Claim);
            var claimColors = _claim.colors;
            claimColors.disabledColor = new Color(.80f, .88f, .95f);
            _claim.colors = claimColors;
            _claimLabel = Label("Login Reward Claim Label", claimArt.transform, Vector2.zero,
                new Vector2(460f, 72f), GameText.ClaimReward(), 49, GameTextRole.Button);
            Refresh(claimedToday);
        }

        private void BuildPreview(Transform panel, DailyLoginRewards.Reward reward)
        {
            var dayPlaque = Picture("Login Day Plaque", panel, new Vector2(PreviewCenterX, 252f), new Vector2(401f, 70f),
                TerminalArt + "day_plaque");
            Label("Login Preview Day", dayPlaque.transform, Vector2.zero, new Vector2(341f, 56f),
                GameText.RewardDayProgress(_today, _cards.Length), 42, GameTextRole.DisplayTitle);

            var stage = Rect("Login Hologram Stage", panel, new Vector2(PreviewCenterX, -184f), new Vector2(554f, 200f));
            stage.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(40, 25);
            Picture("Login Hologram Platform", stage, Vector2.zero, stage.sizeDelta, "UI/Shop/hologram_platform", true);
            Picture("Login Hologram Glow", panel, new Vector2(PreviewCenterX, -16f), new Vector2(560f, 400f),
                TerminalArt + "hologram");
            var isSuperChest = reward.Kind == DailyLoginRewards.Kind.SuperChest;
            Picture("Login Preview Icon", panel, new Vector2(PreviewCenterX, 13f),
                isSuperChest ? FinaleChestSize * 1.25f : new Vector2(350f, 302f), SpritePath(reward.Kind), !isSuperChest);
            if (!ShowsAmount(reward.Kind)) return;

            var amountPlaque = Picture("Login Amount Plaque", panel, new Vector2(PreviewCenterX + PreviewAmountOffset, 32f),
                new Vector2(193f, 84f), TerminalArt + "amount_plaque");
            Label("Login Preview Amount", amountPlaque.transform, Vector2.zero, new Vector2(149f, 70f),
                Amount(reward), 61, GameTextRole.Numeric);
        }

        private void BuildDay(Transform panel, int day, DailyLoginRewards.Reward reward)
        {
            var featured = day == _cards.Length;
            var xy = featured ? new Vector2(350f, -330f)
                : new Vector2(69f + ((day - 1) % 3) * 281f, 188f - ((day - 1) / 3) * 254f);
            var size = featured ? new Vector2(804f, 200f) : new Vector2(244f, 244f);
            var card = Picture($"Login Day {day}", panel, xy, size,
                featured ? TerminalArt + "finale" : GlassUiStyle.Slot);
            var root = card.transform;
            var stateGlow = Picture("Card State Glow", root, Vector2.zero, size,
                TerminalArt + (featured ? "finale_current" : "current"));
            var iconPosition = featured ? new Vector2(0f, 3f) : Vector2.zero;
            var label = Label("Day Label", root, featured ? new Vector2(-283f, 47f) : new Vector2(0f, 82f),
                featured ? new Vector2(186f, 56f) : new Vector2(190f, 40f),
                GameText.RewardDay(day), featured ? 39 : 29, GameTextRole.Body);
            var icon = Picture("Day Reward Icon", root, iconPosition,
                featured ? FinaleChestSize : new Vector2(148f, 100f), SpritePath(reward.Kind), !featured);
            var amount = ShowsAmount(reward.Kind) ? Label("Day Reward Amount", root, new Vector2(0f, -76f),
                new Vector2(185f, 43f), Amount(reward), 36, GameTextRole.Numeric) : null;
            var check = Picture("Day Reward Claimed", root, iconPosition, new Vector2(157f, 157f),
                TerminalArt + "check", true);
            _cards[day - 1] = new DayCard
            {
                Frame = card, Icon = icon, Label = label, Amount = amount, StateGlow = stateGlow, Check = check.gameObject
            };
        }

        private void Refresh(bool claimedToday)
        {
            for (var day = 1; day <= _cards.Length; day++)
            {
                var card = _cards[day - 1];
                var claimed = day < _today || day == _today && claimedToday;
                var current = day == _today && !claimedToday;
                var featured = day == _cards.Length;
                card.Check.SetActive(claimed);
                if (!featured)
                {
                    card.Frame.sprite = GlassUiStyle.Sprite(current ? GlassUiStyle.ActiveSlot : GlassUiStyle.Slot);
                    card.StateGlow.sprite = GlassUiStyle.Sprite(TerminalArt + (claimed ? "claimed" : "current"));
                }
                card.StateGlow.gameObject.SetActive(current || claimed && !featured);
                card.Frame.color = claimed && !featured ? new Color(.50f, .80f, .63f) : Color.white;
                card.Icon.color = claimed ? new Color(1f, 1f, 1f, .28f) : Color.white;
                card.Label.color = claimed ? SciFiTextStyle.SuccessText : current || featured
                    ? SciFiTextStyle.GoldText : MutedText;
                if (card.Amount != null)
                    card.Amount.color = claimed ? MutedText : current ? SciFiTextStyle.GoldText : SciFiTextStyle.MainText;
            }

            _claim.interactable = !claimedToday;
            _claimLabel.text = claimedToday ? GameText.RewardClaimed() : GameText.ClaimReward();
            _claimLabel.color = claimedToday ? SciFiTextStyle.SuccessText : SciFiTextStyle.GoldText;
        }

        private void Claim()
        {
            if (DailyLoginRewards.TryClaim(_period, _today))
                Refresh(true);
            else if (AppServices.ActivityProgress.GetPeriodStartUtcTicks(ActivityPeriod.Daily) != _period)
                Close();
        }

        private void Close()
        {
            var onClosed = _onClosed;
            _onClosed = null;
            gameObject.SetActive(false);
            Destroy(gameObject);
            onClosed?.Invoke();
        }

        private static string Amount(DailyLoginRewards.Reward reward) => reward.Amount.ToString(CultureInfo.CurrentCulture);

        private static bool ShowsAmount(DailyLoginRewards.Kind kind) =>
            kind is not (DailyLoginRewards.Kind.SupplyChest or DailyLoginRewards.Kind.SuperChest);

        private static string SpritePath(DailyLoginRewards.Kind kind) => kind switch
        {
            DailyLoginRewards.Kind.Credits => "UI/Shop/coin",
            DailyLoginRewards.Kind.Crystals => RewardIcons + "reward_crystal",
            DailyLoginRewards.Kind.SupplyChest => "UI/Weapons/bonus_box",
            DailyLoginRewards.Kind.Chip => "UI/Common/chip_2",
            DailyLoginRewards.Kind.SuperChest => "UI/Generated/rewards_week_chest",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

    }
}
