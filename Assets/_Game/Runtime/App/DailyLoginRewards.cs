using System.Globalization;
using Game.Progression;

namespace Game.App
{
    internal static class DailyLoginRewards
    {
        internal enum Kind { Credits, Crystals, SupplyChest, Chip, SuperChest }

        internal readonly struct Reward
        {
            public Reward(Kind kind, int amount)
            {
                Kind = kind;
                Amount = amount;
            }

            public Kind Kind { get; }
            public int Amount { get; }
        }

        private static readonly Reward[] Track =
        {
            new(Kind.Credits, 500), new(Kind.Crystals, 10), new(Kind.SupplyChest, 1),
            new(Kind.Credits, 500), new(Kind.Crystals, 20), new(Kind.Chip, 20), new(Kind.SuperChest, 1)
        };

        public static int DayCount => Track.Length;

        public static Reward ForDay(int day) => Track[day - 1];

        public static bool TryClaim(long period, int day)
        {
            var progress = AppServices.ActivityProgress;
            var save = AppServices.SaveService;
            if (save == null || progress == null || progress.GetPeriodStartUtcTicks(ActivityPeriod.Daily) != period
                || progress.GetDailyLoginStreakDay() != day || !progress.TryClaimDailyLoginReward())
                return false;

            var reward = ForDay(day);
            const string source = "rewards.dailyLogin";
            var sourceId = "day." + day.ToString(CultureInfo.InvariantCulture);
            var transactionId = source + "." + period.ToString(CultureInfo.InvariantCulture);
            switch (reward.Kind)
            {
                case Kind.Credits:
                    AppServices.Economy.Grant(reward.Amount, source, sourceId, transactionId);
                    break;
                case Kind.Crystals:
                    AppServices.Economy.GrantPremium(reward.Amount, source, sourceId, transactionId);
                    break;
                case Kind.Chip:
                    AppServices.GrantWeaponBlueprintReward(reward.Amount, source, sourceId, transactionId);
                    break;
                case Kind.SupplyChest:
                    save.Current.inventory.supplyChests += reward.Amount;
                    break;
                case Kind.SuperChest:
                    save.Current.inventory.superChests += reward.Amount;
                    break;
            }

            save.Save(save.Current);
            return true;
        }
    }
}
