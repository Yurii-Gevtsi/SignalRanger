using System.Globalization;
using Game.Progression;

namespace Game.App
{
    /// <summary>Grants the configured reward and persists the claim for a single quest period.</summary>
    internal static class ActivityQuestRewards
    {
        public static bool TryClaim(ActivityPeriod period, long periodStart, ActivityQuestDefinition quest)
        {
            var progress = AppServices.ActivityProgress;
            var save = AppServices.SaveService;
            var economy = AppServices.Economy;
            if (progress == null || save?.Current == null || economy == null ||
                progress.GetPeriodStartUtcTicks(period) != periodStart ||
                !progress.TryClaim(period, quest.Id, quest.Metric, quest.Target))
                return false;

            const string source = "rewards.activityQuest";
            var transaction = source + "." + period + "." + periodStart.ToString(CultureInfo.InvariantCulture) + "." + quest.Id;
            switch (quest.RewardKind)
            {
                case ActivityRewardKind.Credits:
                    economy.Grant(quest.RewardAmount, source, quest.Id, transaction);
                    break;
                case ActivityRewardKind.Crystals:
                    economy.GrantPremium(quest.RewardAmount, source, quest.Id, transaction);
                    break;
                case ActivityRewardKind.Chip:
                    AppServices.GrantWeaponBlueprintReward(quest.RewardAmount, source, quest.Id, transaction);
                    break;
                case ActivityRewardKind.Chest:
                    save.Current.inventory.supplyChests += quest.RewardAmount;
                    break;
            }

            save.Save(save.Current);
            return true;
        }
    }
}
