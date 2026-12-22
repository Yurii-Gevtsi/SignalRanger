using Game.App;
using Game.App.Content;
using Game.Core;
using Game.Core.Modes;
using Game.Data.Save;
using Game.Progression.Missions;
using NUnit.Framework;

namespace Game.Tests.EditMode.App
{
    public sealed class GameSessionServiceTests
    {
        [Test]
        public void Raid_OnlyDrawsWindAfterStormFrontierVictory()
        {
            var content = DefaultGameContentCatalog.Create();
            var save = SaveData.CreateNew();
            save.EnsureDefaults();
            var session = new GameSessionService(save, new CampaignProgressionService(save, content.Missions), content);
            try
            {
                for (int i = 0; i < 12; i++) save.campaign.completedMissionIds.Add(content.Missions[i].MissionId);
                bool calm = false, windy = false;
                for (int i = 0; i < 32; i++)
                {
                    var raid = session.PrepareRaid(Game.Progression.Modes.RaidDifficulty.Hard, "weather-" + i);
                    Assert.IsTrue(session.SelectRaid(raid));
                    Assert.IsFalse(GameSessionContext.WindEnabled);
                    save.campaign.completedMissionIds.Add(content.Missions[12].MissionId);
                    Assert.IsTrue(session.SelectRaid(raid));
                    windy |= GameSessionContext.WindEnabled;
                    calm |= !GameSessionContext.WindEnabled;
                    var seed = GameSessionContext.WindSeed;
                    Assert.IsTrue(session.SelectRaid(raid));
                    Assert.AreEqual(seed, GameSessionContext.WindSeed);
                    save.campaign.completedMissionIds.Remove(content.Missions[12].MissionId);
                }
                Assert.That(calm && windy, Is.True);
                session.SelectHunterBoss();
                Assert.IsFalse(GameSessionContext.WindEnabled);
            }
            finally { session.SelectMission(0); }
        }

        [Test]
        public void StormFrontier_PublishesWindOnlyForSecondSector()
        {
            var content = DefaultGameContentCatalog.Create();
            var save = SaveData.CreateNew();
            var session = new GameSessionService(save, new CampaignProgressionService(save, content.Missions), content);
            try
            {
                session.SelectMission(12);
                Assert.That(GameSessionContext.SelectedMissionId, Is.EqualTo("mission.training.13"));
                Assert.That(GameSessionContext.WindEnabled, Is.True, "First Atolia battle must start with wind.");
                Assert.That(GameSessionContext.SteadyWind, Is.True);
                session.SelectMission(8);
                Assert.That(GameSessionContext.WindEnabled, Is.False);
                session.SelectMission(15);
                Assert.That(GameSessionContext.WindEnabled, Is.True);
                Assert.That(GameSessionContext.SteadyWind, Is.False);
                session.SelectTrainingSkirmish();
                Assert.That(GameSessionContext.WindEnabled, Is.False);
            }
            finally { session.SelectMission(0); }
        }

        [TestCase(BattleMode.Story)]
        [TestCase(BattleMode.Training)]
        [TestCase(BattleMode.Raid)]
        [TestCase(BattleMode.Pvp)]
        public void PendingBattleModeView_IsConsumedOnce(BattleMode expectedMode)
        {
            GameSessionContext.RequestBattleModeView(expectedMode);

            Assert.That(GameSessionContext.TryConsumePendingBattleModeView(out var mode), Is.True);
            Assert.That(mode, Is.EqualTo(expectedMode));
            Assert.That(GameSessionContext.TryConsumePendingBattleModeView(out _), Is.False);
        }

        [Test]
        public void SelectTrainingSkirmish_UsesDedicatedTrainingArena()
        {
            var content = DefaultGameContentCatalog.Create();
            var save = SaveData.CreateNew();
            save.EnsureDefaults();
            var campaign = new CampaignProgressionService(save, content.Missions);
            var session = new GameSessionService(save, campaign, content);

            session.SelectTrainingSkirmish();

            Assert.That(GameSessionContext.IsTrainingSkirmish, Is.True);
            Assert.That(GameSessionContext.SelectedArenaId, Is.EqualTo("arena.training-meadow"));
            Assert.That(GameSessionContext.SelectedArenaIndex, Is.EqualTo(0));
        }

        [Test]
        public void NewCampaign_SelectsKerionsBattleArenaForTheFirstMission()
        {
            var content = DefaultGameContentCatalog.Create();
            var save = SaveData.CreateNew();
            var campaign = new CampaignProgressionService(save, content.Missions);
            var session = new GameSessionService(save, campaign, content);

            session.SelectNextMission();

            Assert.That(GameSessionContext.SelectedMissionId, Is.EqualTo("mission.training.01"));
            Assert.That(GameSessionContext.SelectedArenaId, Is.EqualTo("arena.training-meadow"));
            Assert.That(GameSessionContext.SelectedArenaIndex, Is.EqualTo(0));
        }

        [TestCase(8, "mission.training.09", "arena.monument", 6)]
        [TestCase(10, "mission.training.11", "arena.forest", 2)]
        [TestCase(12, "mission.training.13", "arena.laguna", 5)]
        public void SelectMission_NewPlanetMissionPublishesItsDedicatedArena(
            int missionIndex,
            string missionId,
            string arenaId,
            int arenaIndex)
        {
            var content = DefaultGameContentCatalog.Create();
            var save = SaveData.CreateNew();
            var campaign = new CampaignProgressionService(save, content.Missions);
            var session = new GameSessionService(save, campaign, content);

            Assert.That(campaign.MissionCount, Is.EqualTo(27));
            session.SelectMission(missionIndex);

            Assert.That(GameSessionContext.SelectedMissionId, Is.EqualTo(missionId));
            Assert.That(GameSessionContext.SelectedArenaId, Is.EqualTo(arenaId));
            Assert.That(GameSessionContext.SelectedArenaIndex, Is.EqualTo(arenaIndex));
        }
    }
}
