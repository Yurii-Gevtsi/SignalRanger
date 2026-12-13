using System.Linq;
using Game.Data.Progression;
using Game.Data.Save;
using Game.Economy;
using Game.Progression;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode.Progression
{
    public sealed class DroidProgressionTests
    {
        [Test]
        public void Catalog_HasFiveDistinctDroidsAndTheStarterIsFirst()
        {
            Assert.That(DroidCatalog.All.Count, Is.EqualTo(5));
            Assert.That(DroidCatalog.All.Select(droid => droid.Id).Distinct().Count(), Is.EqualTo(5));
            Assert.That(DroidCatalog.All[0].Id, Is.EqualTo(DroidCatalog.StarterDroidId));
            Assert.That(DroidCatalog.TryGet("droid.missing", out _), Is.False);
        }

        [Test]
        public void StarterDroid_CanOnlyUpgradeBodyAndChassis()
        {
            Assert.That(DroidCatalog.TryGet(DroidCatalog.StarterDroidId, out var starter), Is.True);
            Assert.That(starter.GetPart(DroidPartKind.Head).IsAvailable, Is.False);
            Assert.That(starter.GetPart(DroidPartKind.Body).IsAvailable, Is.True);
            Assert.That(starter.GetPart(DroidPartKind.Chassis).IsAvailable, Is.True);
            Assert.That(starter.GetPart(DroidPartKind.Booster).IsAvailable, Is.False);
        }

        [Test]
        public void EveryAvailablePart_OwnsAtLeastOneStatAndLoadableArt()
        {
            foreach (var droid in DroidCatalog.All)
            {
                Assert.That(Resources.Load<Texture2D>(droid.PreviewResource), Is.Not.Null,
                    $"{droid.Id} preview art is missing");
                for (var kind = DroidPartKind.Head; kind <= DroidPartKind.Booster; kind++)
                {
                    var part = droid.GetPart(kind);
                    if (!part.IsAvailable)
                    {
                        Assert.That(part.Stats.Count, Is.EqualTo(0), $"{droid.Id} {kind} is missing but has stats");
                        continue;
                    }

                    Assert.That(part.Stats.Count, Is.GreaterThan(0), $"{droid.Id} {kind} has no stats");
                    Assert.That(Resources.Load<Texture2D>(part.IconResource), Is.Not.Null,
                        $"{droid.Id} {kind} icon is missing");
                }
            }
        }

        [Test]
        public void PartStats_GrowWithLevelAndClampToTheLevelRange()
        {
            Assert.That(DroidCatalog.TryGet("droid.02", out var droid), Is.True);
            var level1 = DroidCatalog.EvaluatePartStat(droid, DroidPartKind.Body, 1, DroidStatKind.Durability);
            var level2 = DroidCatalog.EvaluatePartStat(droid, DroidPartKind.Body, 2, DroidStatKind.Durability);
            var max = DroidCatalog.EvaluatePartStat(droid, DroidPartKind.Body, DroidCatalog.MaxPartLevel,
                DroidStatKind.Durability);
            Assert.That(level2, Is.GreaterThan(level1));
            Assert.That(DroidCatalog.EvaluatePartStat(droid, DroidPartKind.Body, 0, DroidStatKind.Durability),
                Is.EqualTo(level1));
            Assert.That(DroidCatalog.EvaluatePartStat(droid, DroidPartKind.Body, 99, DroidStatKind.Durability),
                Is.EqualTo(max));
            Assert.That(DroidCatalog.EvaluatePartStat(droid, DroidPartKind.Body, 5, DroidStatKind.Shield),
                Is.EqualTo(0f), "a part only reports the stats it owns");
        }

        [Test]
        public void StatCap_IsTheBestAnyDroidCanReach()
        {
            foreach (var stat in new[]
                     {
                         DroidStatKind.Shield, DroidStatKind.Armor, DroidStatKind.Durability,
                         DroidStatKind.Speed, DroidStatKind.FlightTime
                     })
            {
                var cap = DroidCatalog.GetStatCap(stat);
                Assert.That(cap, Is.GreaterThan(0f));
                foreach (var droid in DroidCatalog.All)
                {
                    Assert.That(DroidCatalog.EvaluateDroidStat(droid, _ => DroidCatalog.MaxPartLevel, stat),
                        Is.LessThanOrEqualTo(cap + 0.0001f));
                }
            }
        }

        [Test]
        public void NewSave_OwnsOnlyTheStarterDroidAndSelectsIt()
        {
            var save = SaveData.CreateNew();
            Assert.That(save.inventory.unlockedDroidIds, Is.EqualTo(new[] { DroidCatalog.StarterDroidId }));
            Assert.That(save.inventory.selectedDroidId, Is.EqualTo(DroidCatalog.StarterDroidId));
            Assert.That(save.inventory.IsDroidUnlocked("droid.02"), Is.False);
        }

        [Test]
        public void SaveDefaults_DropUnknownDroidsClampLevelsAndRepairTheSelection()
        {
            var save = SaveData.CreateNew();
            save.inventory.unlockedDroidIds = new System.Collections.Generic.List<string> { "droid.ghost", "droid.02" };
            save.inventory.selectedDroidId = "droid.ghost";
            save.inventory.droidProgress = new System.Collections.Generic.List<SaveDroidProgressData>
            {
                new SaveDroidProgressData
                {
                    droidId = "droid.01",
                    parts = new System.Collections.Generic.List<SaveDroidPartLevelData>
                    {
                        new SaveDroidPartLevelData { part = (int)DroidPartKind.Body, level = 99 },
                        new SaveDroidPartLevelData { part = 17, level = 3 }
                    }
                },
                new SaveDroidProgressData { droidId = "droid.ghost" },
                null
            };

            save.EnsureDefaults();

            Assert.That(save.inventory.unlockedDroidIds, Does.Contain(DroidCatalog.StarterDroidId));
            Assert.That(save.inventory.unlockedDroidIds, Does.Contain("droid.02"));
            Assert.That(save.inventory.unlockedDroidIds, Does.Not.Contain("droid.ghost"));
            Assert.That(save.inventory.selectedDroidId, Is.EqualTo(DroidCatalog.StarterDroidId));
            Assert.That(save.inventory.droidProgress.Count, Is.EqualTo(1));
            Assert.That(save.inventory.droidProgress[0].GetLevel(DroidPartKind.Body), Is.EqualTo(DroidCatalog.MaxPartLevel));
            Assert.That(save.inventory.droidProgress[0].parts.Count, Is.EqualTo(1));
        }

        [Test]
        public void DroidLevels_SurviveASaveRoundTrip()
        {
            var save = SaveData.CreateNew();
            save.inventory.GetOrCreateDroidProgress("droid.01").SetLevel(DroidPartKind.Chassis, 4);

            var restored = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save));
            restored.EnsureDefaults();

            Assert.That(restored.inventory.GetOrCreateDroidProgress("droid.01").GetLevel(DroidPartKind.Chassis),
                Is.EqualTo(4));
            Assert.That(restored.inventory.GetOrCreateDroidProgress("droid.01").GetLevel(DroidPartKind.Body),
                Is.EqualTo(1));
        }

        [Test]
        public void Upgrade_SpendsCreditsAndRaisesOnlyThatPart()
        {
            var save = SaveData.CreateNew();
            var economy = new EconomyService(save);
            economy.Grant(10000, "test.seed");
            var service = new DroidUpgradeService(save, economy);

            var result = service.TryUpgradePart("droid.01", DroidPartKind.Body);

            Assert.That(result.Applied, Is.True);
            Assert.That(result.Level, Is.EqualTo(2));
            Assert.That(DroidUpgradeEconomy.TryGetCost(2, out var cost), Is.True);
            Assert.That(result.Cost.Credits, Is.EqualTo(cost.Credits));
            Assert.That(save.economy.softCurrency, Is.EqualTo(10000 - cost.Credits));
            Assert.That(service.GetPartLevel("droid.01", DroidPartKind.Body), Is.EqualTo(2));
            Assert.That(service.GetPartLevel("droid.01", DroidPartKind.Chassis), Is.EqualTo(1));
        }

        [Test]
        public void Upgrade_CanPayWithCrystals()
        {
            var save = SaveData.CreateNew();
            var economy = new EconomyService(save);
            economy.GrantPremium(50, "test.seed", "crystals", "test.seed.crystals");
            var service = new DroidUpgradeService(save, economy);

            var result = service.TryUpgradePart("droid.01", DroidPartKind.Chassis, useCrystals: true);

            Assert.That(result.Applied, Is.True);
            Assert.That(save.economy.premiumCurrency, Is.EqualTo(50 - result.Cost.Crystals));
            Assert.That(save.economy.softCurrency, Is.EqualTo(0));
        }

        [Test]
        public void Upgrade_IsRefusedWithoutFundsAndLeavesTheLevelAlone()
        {
            var save = SaveData.CreateNew();
            var service = new DroidUpgradeService(save, new EconomyService(save));

            var result = service.TryUpgradePart("droid.01", DroidPartKind.Body);

            Assert.That(result.Applied, Is.False);
            Assert.That(result.Failure, Is.EqualTo(DroidUpgradeFailure.NotEnoughFunds));
            Assert.That(service.GetPartLevel("droid.01", DroidPartKind.Body), Is.EqualTo(1));
        }

        [Test]
        public void Upgrade_IsRefusedForMissingPartsLockedDroidsAndUnknownIds()
        {
            var save = SaveData.CreateNew();
            var economy = new EconomyService(save);
            economy.Grant(100000, "test.seed");
            var service = new DroidUpgradeService(save, economy);

            Assert.That(service.TryUpgradePart("droid.01", DroidPartKind.Head).Failure,
                Is.EqualTo(DroidUpgradeFailure.UnknownDroidOrPart));
            Assert.That(service.TryUpgradePart("droid.04", DroidPartKind.Booster).Failure,
                Is.EqualTo(DroidUpgradeFailure.DroidLocked));
            Assert.That(service.TryUpgradePart("droid.02", DroidPartKind.Body).Failure,
                Is.EqualTo(DroidUpgradeFailure.DroidLocked));
            Assert.That(service.TryUpgradePart("droid.nope", DroidPartKind.Body).Failure,
                Is.EqualTo(DroidUpgradeFailure.UnknownDroidOrPart));
            Assert.That(save.economy.softCurrency, Is.EqualTo(100000), "refused upgrades must not charge anything");
        }

        [Test]
        public void SpiderBooster_UpgradesFlightTimeWhenTheDroidIsUnlocked()
        {
            const string spiderId = "droid.04";
            var save = SaveData.CreateNew();
            save.inventory.unlockedDroidIds.Add(spiderId);
            var economy = new EconomyService(save);
            economy.Grant(1000, "test.seed");
            var service = new DroidUpgradeService(save, economy);
            Assert.That(DroidCatalog.TryGet(spiderId, out var spider), Is.True);
            Assert.That(spider.GetPart(DroidPartKind.Booster).IsAvailable, Is.True);
            var before = DroidCatalog.EvaluatePartStat(spider, DroidPartKind.Booster, 1, DroidStatKind.FlightTime);

            var purchase = service.TryUpgradePart(spiderId, DroidPartKind.Booster);

            Assert.That(purchase.Applied, Is.True);
            var level = service.GetPartLevel(spiderId, DroidPartKind.Booster);
            Assert.That(level, Is.EqualTo(2));
            Assert.That(save.economy.softCurrency, Is.EqualTo(1000 - purchase.Cost.Credits));
            Assert.That(DroidCatalog.EvaluatePartStat(spider, DroidPartKind.Booster, level, DroidStatKind.FlightTime),
                Is.GreaterThan(before));
        }

        [Test]
        public void Upgrade_AdminModeTreatsEveryDroidAsOwnedAndChargesNothing()
        {
            var save = SaveData.CreateNew();
            save.settings.adminModeEnabled = true;
            var service = new DroidUpgradeService(save, new EconomyService(save));

            var result = service.TryUpgradePart("droid.02", DroidPartKind.Head);

            Assert.That(result.Applied, Is.True);
            Assert.That(service.GetPartLevel("droid.02", DroidPartKind.Head), Is.EqualTo(2));
            Assert.That(save.economy.softCurrency, Is.EqualTo(0));
            Assert.That(save.inventory.IsDroidUnlocked("droid.02"), Is.False,
                "admin upgrades must not unlock the droid in the save");
        }

        [Test]
        public void Upgrade_StopsAtTheMaxLevel()
        {
            var save = SaveData.CreateNew();
            var economy = new EconomyService(save);
            economy.Grant(1000000, "test.seed");
            var service = new DroidUpgradeService(save, economy);

            for (var level = 2; level <= DroidCatalog.MaxPartLevel; level++)
            {
                Assert.That(service.TryUpgradePart("droid.01", DroidPartKind.Body).Applied, Is.True,
                    $"upgrade to level {level}");
            }

            var extra = service.TryUpgradePart("droid.01", DroidPartKind.Body);
            Assert.That(extra.Applied, Is.False);
            Assert.That(extra.Failure, Is.EqualTo(DroidUpgradeFailure.MaxLevel));
            Assert.That(service.GetPartLevel("droid.01", DroidPartKind.Body), Is.EqualTo(DroidCatalog.MaxPartLevel));
        }

        [Test]
        public void UpgradeCost_RisesWithEveryLevelAndHasNoPriceOutsideTheRange()
        {
            var previous = 0;
            for (var level = 2; level <= DroidCatalog.MaxPartLevel; level++)
            {
                Assert.That(DroidUpgradeEconomy.TryGetCost(level, out var cost), Is.True);
                Assert.That(cost.Credits, Is.GreaterThan(previous));
                Assert.That(cost.Crystals, Is.GreaterThan(0));
                previous = cost.Credits;
            }

            Assert.That(DroidUpgradeEconomy.TryGetCost(1, out _), Is.False);
            Assert.That(DroidUpgradeEconomy.TryGetCost(DroidCatalog.MaxPartLevel + 1, out _), Is.False);
        }
    }
}
