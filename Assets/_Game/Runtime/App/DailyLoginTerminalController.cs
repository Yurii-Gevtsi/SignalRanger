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
        private static readonly Color ClaimedInk = new Color32(25, 92, 67, 255);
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
            var close = Picture("Daily Login Close", panel, Vector2.zero, Vector2.one * 70f, PearlControls + "button");
            close.rectTransform.anchorMin = close.rectTransform.anchorMax = Vector2.one;
            close.rectTransform.anchoredPosition = new Vector2(-58f, -57f);
            Picture("Close Glyph", close.transform, Vector2.zero, Vector2.one * 43f, PearlControls + "close", true);
            MakeButton(close, Close);

            BuildPreview(panel, DailyLoginRewards.ForDay(_today));
            for (var day = 1; day <= _cards.Length; day++)
                BuildDay(panel, day, DailyLoginRewards.ForDay(day));

            var claimArt = Picture("Login Reward Claim", panel, new Vector2(PreviewCenterX, -348f),
                new Vector2(535f, 113f), ClaimButton);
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
                CardArt(featured, false));
            var root = card.transform;
            var iconPosition = featured ? new Vector2(0f, 3f) : Vector2.zero;
            var label = Label("Day Label", root, featured ? new Vector2(-283f, 47f) : new Vector2(0f, 82f),
                featured ? new Vector2(186f, 56f) : new Vector2(190f, 40f),
                GameText.RewardDay(day), featured ? 39 : 29, GameTextRole.Body);
            var icon = Picture("Day Reward Icon", root, iconPosition,
                featured ? FinaleChestSize : new Vector2(148f, 112f), SpritePath(reward.Kind), !featured);
            var amount = ShowsAmount(reward.Kind) ? Label("Day Reward Amount", root, new Vector2(0f, -76f),
                new Vector2(185f, 43f), Amount(reward), 36, GameTextRole.Numeric) : null;
            var check = Picture("Day Reward Claimed", root, iconPosition, new Vector2(157f, 157f),
                TerminalArt + "check", true);
            _cards[day - 1] = new DayCard
            {
                Frame = card, Icon = icon, Label = label, Amount = amount, Check = check.gameObject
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
                card.Frame.sprite = GlassUiStyle.Sprite(CardArt(featured, current));
                card.Frame.color = claimed && !featured ? new Color32(194, 240, 219, 255) : Color.white;
                card.Icon.color = claimed ? new Color(1f, 1f, 1f, .45f) : Color.white;
                card.Label.color = claimed ? ClaimedInk : SatinMenuStyle.Ink;
                if (card.Amount != null)
                    card.Amount.color = card.Label.color;
            }

            _claim.interactable = !claimedToday;
            _claimLabel.text = claimedToday ? GameText.RewardClaimed() : GameText.ClaimReward();
            _claim.image.sprite = GlassUiStyle.Sprite(claimedToday ? PearlControls + "button" : ClaimButton);
            _claimLabel.color = claimedToday ? ClaimedInk : SatinMenuStyle.Ink;
        }

        private static string CardArt(bool featured, bool current)
        {
            var artwork = featured ? "reward_finale" : "reward_card";
            return TerminalArt + artwork + (current ? "_active" : string.Empty);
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
