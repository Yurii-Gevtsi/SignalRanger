using System;
using Game.Data.Progression;
using Game.Data.Save;
using Game.Economy;

namespace Game.Progression
{
    public readonly struct DroidUpgradeCost
    {
        public DroidUpgradeCost(int credits, int crystals)
        {
            Credits = credits;
            Crystals = crystals;
        }

        public int Credits { get; }
        public int Crystals { get; }
    }

    public enum DroidUpgradeFailure
    {
        None = 0,
        UnknownDroidOrPart,
        DroidLocked,
        MaxLevel,
        NotEnoughFunds
    }

    public readonly struct DroidUpgradeResult
    {
        public DroidUpgradeResult(bool applied, int level, DroidUpgradeCost cost, DroidUpgradeFailure failure)
        {
            Applied = applied;
            Level = level;
            Cost = cost;
            Failure = failure;
        }

        public bool Applied { get; }

        /// <summary>The part level after the call (unchanged when the upgrade was refused).</summary>
        public int Level { get; }

        public DroidUpgradeCost Cost { get; }
        public DroidUpgradeFailure Failure { get; }
    }

    /// <summary>Price of raising a droid part to a level; the crystal price is the credit price / 100.</summary>
    public static class DroidUpgradeEconomy
    {
        private const int CreditsPerStep = 100;
        private const int CreditsPerCrystal = 100;

        public static bool TryGetCost(int targetLevel, out DroidUpgradeCost cost)
        {
            if (targetLevel < 2 || targetLevel > DroidCatalog.MaxPartLevel)
            {
                cost = default;
                return false;
            }

            var credits = CreditsPerStep * (targetLevel - 1) * targetLevel / 2;
            cost = new DroidUpgradeCost(credits, (credits + CreditsPerCrystal - 1) / CreditsPerCrystal);
            return true;
        }
    }

    /// <summary>Buys droid part levels with credits or crystals and persists them in the save data.</summary>
    public sealed class DroidUpgradeService
    {
        private readonly SaveData _saveData;
        private readonly IEconomyService _economy;

        public DroidUpgradeService(SaveData saveData, IEconomyService economy)
        {
            _saveData = saveData ?? throw new ArgumentNullException(nameof(saveData));
            _economy = economy ?? throw new ArgumentNullException(nameof(economy));
            _saveData.EnsureDefaults();
        }

        public int GetPartLevel(string droidId, DroidPartKind kind)
        {
            // Read-only: viewing a droid must not create save entries for droids that were never touched.
            var all = _saveData.inventory.droidProgress;
            for (var index = 0; all != null && index < all.Count; index++)
            {
                if (all[index] != null && all[index].droidId == droidId)
                {
                    return all[index].GetLevel(kind);
                }
            }

            return 1;
        }

        public DroidUpgradeResult TryUpgradePart(string droidId, DroidPartKind kind, bool useCrystals = false)
        {
            if (!DroidCatalog.TryGet(droidId, out var droid) || !droid.GetPart(kind).IsAvailable)
            {
                return new DroidUpgradeResult(false, 1, default, DroidUpgradeFailure.UnknownDroidOrPart);
            }

            var progress = _saveData.inventory.GetOrCreateDroidProgress(droidId);
            var level = progress.GetLevel(kind);
            if (!_economy.AdminModeEnabled && !_saveData.inventory.IsDroidUnlocked(droidId))
            {
                return new DroidUpgradeResult(false, level, default, DroidUpgradeFailure.DroidLocked);
            }

            var targetLevel = level + 1;
            if (!DroidUpgradeEconomy.TryGetCost(targetLevel, out var cost))
            {
                return new DroidUpgradeResult(false, level, default, DroidUpgradeFailure.MaxLevel);
            }

            var currency = useCrystals ? "crystals" : "credits";
            var transactionId = $"droid.upgrade.{droidId}.{kind}.l{targetLevel}.{currency}";
            var sourceId = $"{droidId}.{kind}.level.{targetLevel}";
            var spend = useCrystals
                ? _economy.TrySpendPremium(cost.Crystals, "droid.upgrade.premium", sourceId, transactionId)
                : _economy.TrySpend(cost.Credits, "droid.upgrade", sourceId, transactionId);
            if (!spend.Success || spend.WasDuplicate)
            {
                return new DroidUpgradeResult(false, level, cost, DroidUpgradeFailure.NotEnoughFunds);
            }

            progress.SetLevel(kind, targetLevel);
            return new DroidUpgradeResult(true, targetLevel, cost, DroidUpgradeFailure.None);
        }
    }
}
