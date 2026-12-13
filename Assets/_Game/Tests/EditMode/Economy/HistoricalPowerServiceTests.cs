using Game.Data.Progression;
using Game.Data.Save;
using Game.Economy;
using NUnit.Framework;

namespace Game.Tests.EditMode.Economy
{
    public sealed class HistoricalPowerServiceTests
    {
        [Test]
        public void CurrentPowerIncludesLevelOwnershipRanksEvolutionAndDrone()
        {
            var data = SaveData.CreateNew();
            data.profile.commanderExperience = CommanderProgressionTable.GetExperienceRequiredForLevel(2);
            data.inventory.unlockedWeaponIds.Clear();
            data.inventory.unlockedWeaponIds.AddRange(new[] { "weapon.rope", "weapon.impulse", "weapon.bur" });
            var impulse = data.inventory.GetOrCreateWeaponProgress("weapon.impulse");
            impulse.rank = 5;
            impulse.branch = (int)WeaponUpgradeBranch.A;
            data.inventory.droneUpgradePower = 100;

            const int expected = 2 * 100 + 3 * 250 + 4 * 75 + 150 + 100;
            Assert.That(HistoricalPowerService.CalculateCurrentAccountPower(data), Is.EqualTo(expected));
        }

        [Test]
        public void RefreshIsMonotonicWhenProgressIsResetOrCorrupted()
        {
            var data = SaveData.CreateNew();
            var service = new HistoricalPowerService(data);
            data.profile.commanderExperience = CommanderProgressionTable.GetExperienceRequiredForLevel(5);
            data.inventory.GetOrCreateWeaponProgress("weapon.impulse").rank = 10;
            data.inventory.droneUpgradePower = 240;
            var highWaterMark = service.Refresh();

            data.profile.commanderExperience = 0;
            data.inventory.weaponProgress.Clear();
            data.inventory.droneUpgradePower = 0;

            Assert.That(service.Refresh(), Is.EqualTo(highWaterMark));
            Assert.That(service.HistoricalPower, Is.EqualTo(highWaterMark));
        }

        [Test]
        public void HiringAfterLosingPowerDoesNotRetroactivelyIncreaseThePeak()
        {
            var data = SaveData.CreateNew();
            var service = new HistoricalPowerService(data);
            data.inventory.droneUpgradePower = 1000;
            long basePeak = service.Refresh();
            long crewPeak = data.profile.peakCrewCombatPower;
            data.inventory.droneUpgradePower = 0;
            data.inventory.crew.hired.Add("robot");

            Assert.That(service.Refresh(), Is.EqualTo(basePeak));
            Assert.That(HistoricalPowerService.CalculateCrewCombatPower(data), Is.LessThan(crewPeak));
            Assert.That(data.profile.peakCrewCombatPower, Is.EqualTo(crewPeak));
        }

        [Test]
        public void LegacySaveMigratesWithSafeHistoricalPowerAndDroneDefaults()
        {
            var restored = SaveDataSerializer.FromJson(@"{
                ""schemaVersion"": 7,
                ""profile"": { ""profileId"": ""legacy"" },
                ""inventory"": { ""unlockedWeaponIds"": [""weapon.impulse""] }
            }");

            Assert.That(restored.schemaVersion, Is.EqualTo(SaveData.CurrentSchemaVersion));
            Assert.That(restored.profile.historicalPower, Is.Zero);
            Assert.That(restored.inventory.droneUpgradePower, Is.Zero);
            Assert.That(new HistoricalPowerService(restored).Refresh(), Is.GreaterThan(0));
        }
    }
}
