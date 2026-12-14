using System;
using System.Globalization;
using Game.Core.Localization;
using Game.UI;
using UnityEngine;
using static Game.App.FestiveRewardUi;

namespace Game.App
{
    internal sealed class FestiveRewardPopupController : MonoBehaviour
    {
        internal static bool TryOpen(Action onClosed)
        {
            var offer = FestiveRewardOffer.Pending();
            if (offer == null) return false;

            var root = new GameObject("Festive Reward Popup");
            root.AddComponent<FestiveRewardPopupController>().Build(offer, onClosed);
            return true;
        }

        private void Build(FestiveRewardOffer offer, Action onClosed)
        {
            var panel = CreateWindow(transform, "Festive Reward", new Vector2(1060f, 500f));
            CreateTitle(panel, "Festive Reward Title", 171f, 920f, GameText.FestiveRewardTitle(), 48);

            float step = 166f;
            float start = -step * (offer.Rewards.Count - 1) * .5f;
            for (int i = 0; i < offer.Rewards.Count; i++)
            {
                var reward = offer.Rewards[i];
                var tile = Picture("Festive Reward " + reward.Kind, panel, new Vector2(start + i * step, -6f),
                    new Vector2(146f, 162f), TerminalArt + "reward_festive").rectTransform;
                var iconSize = reward.Kind switch
                {
                    FestiveRewardOffer.Kind.SuperChest => FinaleChestSize * .38f,
                    FestiveRewardOffer.Kind.SupplyChest => Vector2.one * 122f,
                    _ => new Vector2(110f, 94f)
                };
                Picture("Reward Icon", tile, new Vector2(0f, 22f), iconSize, Icon(reward.Kind),
                    preserveAspect: reward.Kind != FestiveRewardOffer.Kind.SuperChest);
                Label("Reward Amount", tile, new Vector2(0f, -55f), new Vector2(120f, 36f),
                    reward.Amount.ToString(CultureInfo.CurrentCulture), 32, GameTextRole.Numeric).color = SatinMenuStyle.Ink;
            }

            var claim = Picture("Festive Reward Claim", panel, new Vector2(0f, -159f), new Vector2(376f, 86f), ClaimButton);
            var button = MakeButton(claim, () =>
            {
                if (!isActiveAndEnabled) return;
                offer.TryClaim();
                gameObject.SetActive(false);
                Destroy(gameObject);
                onClosed?.Invoke();
            });
            Label("Festive Reward Claim Label", button.transform, Vector2.zero, new Vector2(310f, 56f),
                GameText.ClaimReward(), 40, GameTextRole.Button).color = SatinMenuStyle.Ink;
        }

        private static string Icon(FestiveRewardOffer.Kind kind) => kind switch
        {
            FestiveRewardOffer.Kind.Credits => "UI/Shop/coin",
            FestiveRewardOffer.Kind.Crystals => "UI/Menu/Rewards/Icons/reward_crystal",
            FestiveRewardOffer.Kind.SupplyChest => "UI/Weapons/bonus_box",
            FestiveRewardOffer.Kind.SuperChest => "UI/Generated/rewards_week_chest",
            FestiveRewardOffer.Kind.Experience => "UI/Generated/Raid/raid_xp",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }
}
