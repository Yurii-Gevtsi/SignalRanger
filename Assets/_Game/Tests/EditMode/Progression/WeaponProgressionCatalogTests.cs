using System;
using System.Linq;
using Game.Data.Progression;
using Game.Data.Save;
using Game.Gameplay.Battle.Weapons;
using Game.Economy;
using Game.Progression;
using NUnit.Framework;

namespace Game.Tests.EditMode.Progression
{
    public sealed class WeaponProgressionCatalogTests
    {
        [Test]
        public void Mortar_FivePaidFeatureStepsSurviveSaveAndDoNotInventTthPurchases()
        {
            const string id = "weapon.mortira";
            var save=SaveData.CreateNew();
            save.inventory.unlockedWeaponIds.Add(id);
            var progress=save.inventory.GetOrCreateWeaponProgress(id);
            progress.blueprints=10000;
            var service=new WeaponUpgradeService(save,SeedEconomy(save));
            // Canonical TTH limits are 4/4/2/4 (core/aim/loadout/radius): the loadout is capped at two
            // purchases, so rank five is reached with those two plus two aim steps.
            for(var i=0;i<2;i++) Assert.That(service.TryUpgrade(id,WeaponUpgradePath.Loadout).Applied,Is.True);
            Assert.That(service.TryUpgrade(id,WeaponUpgradePath.Loadout).Applied,Is.False);
            for(var i=0;i<2;i++) Assert.That(service.TryUpgrade(id,WeaponUpgradePath.Aim).Applied,Is.True);
            Assert.That(progress.rank,Is.EqualTo(5));
            for(var i=0;i<5;i++)
            {
                Assert.That(service.TryPurchaseEvolution(id,5,"cascade-mortar").Applied,Is.True);
                save.EnsureDefaults();
                var weapon=PrototypeWeaponLibrary.CreateAll().Single(w=>w.WeaponId==id);
                var battle=BattleWeaponProgression.FromResolver(new[]{weapon},_=>progress);
                Assert.That(battle.ResolveEvolution(id).MortarCascadeCount,Is.EqualTo(i+2));
                Assert.That(battle.ResolveUpgradeCount(id,WeaponUpgradePath.Core),Is.Zero);
                Assert.That(battle.ResolveUpgradeCount(id,WeaponUpgradePath.Radius),Is.Zero);
            }
            Assert.That(service.TryPurchaseEvolution(id,5,"cascade-mortar").Applied,Is.False);
            Assert.That(service.TryPurchaseEvolution(id,5,"fragment-mortar").Applied,Is.False);
            Assert.That(progress.rank,Is.EqualTo(10));
            var restored = UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(save));
            restored.EnsureDefaults();
            Assert.That(restored.inventory.GetOrCreateWeaponProgress(id).specialUpgrades
                .Single(item => item.rank == 5).purchaseCount, Is.EqualTo(5));
        }

        [Test]
        public void CatalogContainsTheCanonicalFortyOneWeaponsWithPerWeaponCaps()
        {
            Assert.That(WeaponProgressionCatalog.All.Count, Is.EqualTo(41));
            Assert.That(WeaponProgressionCatalog.All.Select(item => item.WeaponId).Distinct().Count(), Is.EqualTo(41));

            Assert.That(WeaponProgressionCatalog.TryGet("weapon.impulse", out var impulse), Is.True);
            Assert.That(impulse.CoreUpgradeLimit, Is.EqualTo(4));
            Assert.That(impulse.AimUpgradeLimit, Is.EqualTo(4));
            Assert.That(impulse.LoadoutUpgradeLimit, Is.Zero);
            Assert.That(impulse.RadiusUpgradeLimit, Is.EqualTo(4));
            Assert.That(impulse.Special5PurchaseCount, Is.EqualTo(3));
            Assert.That(impulse.Special10PurchaseCount, Is.Zero);
            Assert.That(impulse.MaxRank, Is.EqualTo(16));

            Assert.That(WeaponProgressionCatalog.TryGet("weapon.mortira", out var mortar), Is.True);
            Assert.That(mortar.GetEvolutionOptions(5).Select(option => option.Id),
                Is.EquivalentTo(new[] { "cascade-mortar" }));
            Assert.That(mortar.Special5PurchaseCount, Is.EqualTo(5));
            Assert.That(mortar.MaxRank, Is.EqualTo(20));

            Assert.That(WeaponProgressionCatalog.TryGet("weapon.rope", out var rope), Is.True);
            Assert.That(rope.HasEvolutionOptions, Is.False);
            Assert.That(rope.MaxRank, Is.EqualTo(9));
        }

        [Test]
        public void StandardShopCrystalPricesFollowCommanderTiers()
        {
            Assert.That(WeaponProgressionCatalog.TryGet("weapon.titanium-disc", out var disc), Is.True);
            Assert.That(disc.PremiumPrice, Is.EqualTo(99));
            Assert.That(WeaponProgressionCatalog.TryGet("weapon.rail-rifle", out var rifle), Is.True);
            Assert.That(rifle.PremiumPrice, Is.EqualTo(149));
            Assert.That(WeaponProgressionCatalog.TryGet("weapon.orbital-rocket", out var rocket), Is.True);
            Assert.That(rocket.PremiumPrice, Is.EqualTo(199));
            Assert.That(WeaponProgressionCatalog.All.Where(item => !WeaponCatalogAvailability.IsVisibleInBaseShop(item))
                .All(item => item.PremiumPrice == 0), Is.True);
        }

        [Test]
        public void RepairJammer_AllowsExactlyTwoDurationUpgrades()
        {
            Assert.That(WeaponProgressionCatalog.TryGet("weapon.repair-jammer", out var jammer), Is.True);
            Assert.That(jammer.RadiusUpgradeLimit, Is.EqualTo(2));
        }

        [Test]
        public void Grounder_AllowsFourCoreAndFourRadiusUpgrades()
        {
            Assert.That(WeaponProgressionCatalog.TryGet("weapon.grounder", out var grounder), Is.True);
            Assert.That(grounder.CoreUpgradeLimit, Is.EqualTo(4));
            Assert.That(grounder.RadiusUpgradeLimit, Is.EqualTo(4));
        }

        [Test]
        public void Grounder_FourRadiusPurchasesAddFortyPercentToDetectionRange()
        {
            var weapon = Game.Gameplay.Battle.Weapons.WeaponDefinition.CreateRuntime(
                "weapon.grounder", "weapon.grounder.name",
                Game.Gameplay.Battle.Weapons.WeaponRole.DefensiveTool,
                0, 1.4f, 0.14f, 0f, 8f, 6f, 20f, 1, null, null);
            var progress = new SaveWeaponProgressData
            {
                weaponId = weapon.WeaponId,
                rank = 5,
                upgradeChoices = new System.Collections.Generic.List<SaveWeaponUpgradeChoiceData>
                {
                    new() { rank = 2, path = (int)WeaponUpgradePath.Radius },
                    new() { rank = 3, path = (int)WeaponUpgradePath.Radius },
                    new() { rank = 4, path = (int)WeaponUpgradePath.Radius },
                    new() { rank = 5, path = (int)WeaponUpgradePath.Radius }
                }
            };

            Assert.That(WeaponUpgradeChoiceResolver.ResolveImpactRadiusPercent(weapon, progress),
                Is.EqualTo(40));
            Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(
                    weapon, null, progress, WeaponUpgradePath.Radius),
                Is.EqualTo(1.96f).Within(0.0001f));
        }

        [TestCase("weapon.force-field", WeaponUpgradePath.Core, 4, 6f)]
        [TestCase("weapon.force-field", WeaponUpgradePath.Radius, 4, 1.96f)]
        [TestCase("weapon.swap-jump", WeaponUpgradePath.Radius, 4, 1.96f)]
        public void NearbyDistanceDevices_ShowTheirDurationAndTenPercentRadiusSteps(
            string weaponId, WeaponUpgradePath path, int steps, float expected)
        {
            var weapon = Game.Gameplay.Battle.Weapons.WeaponDefinition.CreateRuntime(
                weaponId, weaponId + ".name", Game.Gameplay.Battle.Weapons.WeaponRole.DefensiveTool,
                0, 1.4f, 0.14f, 0f, 8f, 6f, 20f, 1, null, null);
            var progress = new SaveWeaponProgressData { weaponId = weaponId, rank = 1 + steps };
            progress.EnsureDefaults();
            for (var i = 0; i < steps; i++)
                progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = 2 + i, path = (int)path });
            Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(weapon, null, progress, path),
                Is.EqualTo(expected).Within(0.0001f));
            if (path == WeaponUpgradePath.Radius)
                Assert.That(WeaponUpgradeChoiceResolver.ResolveImpactRadiusPercent(weapon, progress), Is.EqualTo(40));
        }

        [Test]
        public void UpgradeEconomyUsesTheRankCurveAndSpecialChoiceMultipliers()
        {
            Assert.That(WeaponUpgradeEconomy.TryGetCost(14, out var plateau), Is.True);
            Assert.That(plateau.Rank, Is.EqualTo(14));
            Assert.That(plateau.Credits, Is.EqualTo(7000));
            Assert.That(plateau.Blueprints, Is.EqualTo(220));

            Assert.That(WeaponUpgradeEconomy.TryGetSpecialCost(6, 5, true, out var initialFive), Is.True);
            Assert.That(initialFive.Credits, Is.EqualTo(3240));
            Assert.That(initialFive.Blueprints, Is.EqualTo(108));
            Assert.That(initialFive.Crystals, Is.EqualTo(33));

            Assert.That(WeaponUpgradeEconomy.TryGetSpecialCost(11, 10, true, out var initialTen), Is.True);
            Assert.That(initialTen.Credits, Is.EqualTo(17500));
            Assert.That(initialTen.Blueprints, Is.EqualTo(550));
            Assert.That(initialTen.Crystals, Is.EqualTo(175));
        }

        [Test]
        public void CrystalUpgradeStillRequiresWeaponChips()
        {
            var save = SaveData.CreateNew();
            var economy = SeedEconomy(save);
            var progress = save.inventory.GetOrCreateWeaponProgress("weapon.impulse");
            Assert.That(WeaponUpgradeEconomy.TryGetCost(2, WeaponUpgradePath.Core, out var cost), Is.True);
            economy.GrantPremium(cost.Crystals, "test", "", "premium-seed");
            var service = new WeaponUpgradeService(save, economy);

            Assert.That(service.TryUpgrade("weapon.impulse", WeaponUpgradePath.Core, true).Applied, Is.False);
            Assert.That(economy.PremiumCurrency, Is.EqualTo(cost.Crystals));
            Assert.That(progress.rank, Is.EqualTo(1));

            economy.Grant(new ProgressionReward(0, 0, cost.Blueprints, "weapon.impulse"), "test", "", "chips-seed");
            Assert.That(service.TryUpgrade("weapon.impulse", WeaponUpgradePath.Core, true).Applied, Is.True);
            Assert.That(progress.blueprints, Is.EqualTo(0));
            Assert.That(economy.PremiumCurrency, Is.EqualTo(0));
        }

        [Test]
        public void BaseTthCannotBePurchasedBeyondItsCanonicalLimit()
        {
            var saveData = SaveData.CreateNew();
            var economy = SeedEconomy(saveData);
            var progress = saveData.inventory.GetOrCreateWeaponProgress("weapon.impulse");
            progress.rank = 6;
            progress.upgradeChoices.AddRange(new[]
            {
                new SaveWeaponUpgradeChoiceData { rank = 2, path = (int)WeaponUpgradePath.Core },
                new SaveWeaponUpgradeChoiceData { rank = 3, path = (int)WeaponUpgradePath.Core },
                new SaveWeaponUpgradeChoiceData { rank = 4, path = (int)WeaponUpgradePath.Core },
                new SaveWeaponUpgradeChoiceData { rank = 5, path = (int)WeaponUpgradePath.Core }
            });

            var result = new WeaponUpgradeService(saveData, economy)
                .TryUpgrade("weapon.impulse", WeaponUpgradePath.Core);

            Assert.That(result.Applied, Is.False);
            Assert.That(progress.rank, Is.EqualTo(6));
        }

        [Test]
        public void SelectedMortarSpecialCanBePurchasedFiveTimesAndThenStops()
        {
            var saveData = SaveData.CreateNew();
            if (!saveData.inventory.unlockedWeaponIds.Contains("weapon.mortira"))
            {
                saveData.inventory.unlockedWeaponIds.Add("weapon.mortira");
            }
            var economy = SeedEconomy(saveData);
            var progress = saveData.inventory.GetOrCreateWeaponProgress("weapon.mortira");
            progress.rank = 5;
            progress.blueprints = 10000;
            var service = new WeaponUpgradeService(saveData, economy);

            for (var i = 0; i < 5; i++)
                Assert.That(service.TryPurchaseEvolution("weapon.mortira", 5, "cascade-mortar").Applied, Is.True);
            Assert.That(service.TryPurchaseEvolution("weapon.mortira", 5, "cascade-mortar").Applied, Is.False);

            Assert.That(progress.rank, Is.EqualTo(10));
            Assert.That(progress.specialUpgrades.Single(item => item.rank == 5).purchaseCount, Is.EqualTo(5));
        }

        [Test]
        public void ResetClearsBothBaseAndSpecialPurchaseHistory()
        {
            var saveData = SaveData.CreateNew();
            var progress = saveData.inventory.GetOrCreateWeaponProgress("weapon.impulse");
            progress.rank = 7;
            progress.upgradeChoices.Add(new SaveWeaponUpgradeChoiceData { rank = 2, path = (int)WeaponUpgradePath.Aim });
            progress.evolutionChoices.Add(new SaveWeaponEvolutionChoiceData { rank = 5, optionId = "double-impulse" });
            progress.specialUpgrades.Add(new SaveWeaponSpecialUpgradeData { rank = 5, purchaseCount = 2 });

            Assert.That(new WeaponUpgradeService(saveData, SeedEconomy(saveData)).TryReset("weapon.impulse"), Is.True);
            Assert.That(progress.rank, Is.EqualTo(1));
            Assert.That(progress.upgradeChoices, Is.Empty);
            Assert.That(progress.evolutionChoices, Is.Empty);
            Assert.That(progress.specialUpgrades, Is.Empty);
        }

        private static EconomyService SeedEconomy(SaveData saveData)
        {
            var economy = new EconomyService(saveData);
            economy.Grant(new ProgressionReward(300000, 100000, 10000, "test"), "test", string.Empty, Guid.NewGuid().ToString());
            return economy;
        }

        [Test]
        public void TitaniumBarrier_SizeFeatureAndFourLaterRadiusPurchasesUseThePaidService()
        {
            const string weaponId = "weapon.titanium-barrier";
            var save = SaveData.CreateNew();
            save.inventory.unlockedWeaponIds.Add(weaponId);
            var economy = SeedEconomy(save);
            var progress = save.inventory.GetOrCreateWeaponProgress(weaponId);
            progress.blueprints = 10000;
            var service = new WeaponUpgradeService(save, economy);
            Assert.That(service.TryUpgrade(weaponId, WeaponUpgradePath.Radius).Applied, Is.False);
            Assert.That(service.TryPurchaseEvolution(weaponId, 5, "size-unlock").Applied, Is.False);
            Assert.That(progress.rank, Is.EqualTo(1));
            for (var i = 0; i < 4; i++)
                Assert.That(service.TryUpgrade(weaponId, WeaponUpgradePath.Loadout).Applied, Is.True);
            Assert.That(progress.rank, Is.EqualTo(5));
            Assert.That(service.TryUpgrade(weaponId, WeaponUpgradePath.Radius).Applied, Is.False,
                "rank five alone does not buy resizing");
            Assert.That(service.TryPurchaseEvolution(weaponId, 5, "size-unlock").Applied, Is.True);
            Assert.That(service.TryPurchaseEvolution(weaponId, 5, "size-unlock").Applied, Is.False);
            for (var i = 0; i < 4; i++)
                Assert.That(service.TryUpgrade(weaponId, WeaponUpgradePath.Radius).Applied, Is.True);
            Assert.That(service.TryUpgrade(weaponId, WeaponUpgradePath.Radius).Applied, Is.False);
            Assert.That(progress.rank, Is.EqualTo(10));
            Assert.That(WeaponProgressionCatalog.TryGet(weaponId, out var definition), Is.True);
            Assert.That(definition.CountBaseUpgrades(progress, WeaponUpgradePath.Radius), Is.EqualTo(4));
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(item => item.WeaponId == weaponId);
            Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(weapon, definition, progress, WeaponUpgradePath.Radius),
                Is.EqualTo(weapon.ImpactRadius * 1.5f).Within(0.001f));
            Assert.That(WeaponUpgradeChoiceResolver.ResolveValue(weapon, definition, progress, WeaponUpgradePath.Loadout),
                Is.EqualTo(6f));
        }
    }
}
