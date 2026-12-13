using System.Linq;
using Game.App.Content;
using Game.Core;
using Game.Core.Localization;
using Game.Core.Modes;
using Game.Data.Progression;
using Game.Data.Save;
using Game.Progression.Missions;
using Game.Progression.Modes;

namespace Game.App
{
    public sealed class GameSessionService
    {
        private const string TrainingArenaId = "arena.training-meadow";
        private readonly SaveData _saveData;
        private readonly CampaignProgressionService _campaign;
        private readonly RuntimeGameContentCatalog _content;
        private readonly RaidSetupService _raids;
        private readonly PvpSetupService _duels;

        public GameSessionService(SaveData saveData, CampaignProgressionService campaign, RuntimeGameContentCatalog content)
        {
            _saveData = saveData ?? SaveData.CreateNew();
            _campaign = campaign;
            _content = content;
            _raids = new RaidSetupService(content?.Missions);
            _duels = new PvpSetupService(content?.Missions);
            SelectedMissionIndex = _saveData.campaign.highestUnlockedMissionIndex;
            PublishSelectedMission();
        }

        public int SelectedMissionIndex { get; private set; }
        public MissionDefinition SelectedMission => _campaign?.GetMission(SelectedMissionIndex);

        /// <summary>Arenas the repeatable modes may use; empty until a planet is liberated.</summary>
        public string[] UnlockedArenaIds => _raids.GetUnlockedArenas(_saveData?.campaign?.completedMissionIds);

        public bool AreRepeatableModesUnlocked => UnlockedArenaIds.Length > 0;

        /// <summary>Commander level the opponent scaling is built from.</summary>
        public int CommanderLevel => CommanderProgressionTable.GetLevel(_saveData?.profile?.commanderExperience ?? 0);

        public void SelectNextMission()
        {
            SelectedMissionIndex = _saveData.campaign.highestUnlockedMissionIndex;
            PublishSelectedMission();
        }

        public void SelectMission(int missionIndex)
        {
            SelectedMissionIndex = missionIndex < 0 ? 0 : missionIndex;
            PublishSelectedMission();
        }

        public void SelectTrainingSkirmish()
        {
            SelectMission(0);
            GameSessionContext.ConfigureTrainingSkirmish();
            GameSessionContext.SelectArena(
                _content?.ResolveArenaIndexById(TrainingArenaId) ?? 0,
                TrainingArenaId);
        }

        public void SelectSalvageBoss()
        {
            GameSessionContext.ConfigureSalvageBoss();
            GameSessionContext.SelectLoadout(_saveData?.inventory?.selectedLoadoutWeaponIds?.ToArray());
        }

        public void SelectDroidBoss(string rig, string nameKey, string bossId)
        {
            GameSessionContext.ConfigureDroidBoss(rig, nameKey, bossId);
            GameSessionContext.SelectLoadout(_saveData?.inventory?.selectedLoadoutWeaponIds?.ToArray());
        }

        public void SelectQuarryMinerBoss()
        {
            GameSessionContext.ConfigureQuarryMinerBoss();
            GameSessionContext.SelectLoadout(_saveData?.inventory?.selectedLoadoutWeaponIds?.ToArray());
        }

        public void SelectHunterBoss()
        {
            GameSessionContext.ConfigureHunterBoss();
            GameSessionContext.SelectLoadout(_saveData?.inventory?.selectedLoadoutWeaponIds?.ToArray());
        }

        public void RecordBossResult(bool playerWon)
        {
            var id = GameSessionContext.SelectedBossId;
            if (!playerWon || GameSessionContext.SelectedBattleMode != BattleMode.Bosses || string.IsNullOrEmpty(id))
                return;
            var defeated = _saveData.campaign.defeatedBossIds;
            if (!defeated.Contains(id)) defeated.Add(id);
        }

        /// <summary>
        /// Builds a raid without starting it, so a screen can show the arena, the
        /// opponent and the stakes before the player commits.
        /// </summary>
        public RaidBattleSetup PrepareRaid(RaidDifficulty difficulty, string seed)
        {
            // The test tier is usable even on a fresh profile.
            string testArena = difficulty == RaidDifficulty.Test && AppServices.IsAdminModeEnabled
                ? UnlockedArenaIds.FirstOrDefault() ?? TrainingArenaId
                : null;
            return _raids.CreateSetup(
                _saveData?.campaign?.completedMissionIds,
                CommanderLevel,
                difficulty,
                seed,
                adminTestArenaId: testArena);
        }

        /// <summary>
        /// Commits a prepared raid to the session context. Returns false when the
        /// setup is unavailable, so the caller shows the "liberate a planet first"
        /// path instead of loading into nothing.
        /// </summary>
        public bool SelectRaid(RaidBattleSetup setup)
        {
            bool adminTest = setup.Rules.Difficulty == RaidDifficulty.Test;
            if (!setup.IsAvailable || (adminTest && !AppServices.IsAdminModeEnabled))
            {
                return false;
            }

            var archetypeId = ResolveArchetypeId(setup.Rules.DifficultyProfileId);
            GameSessionContext.ConfigureRaid(
                _content?.ResolveArenaIndexById(setup.ArenaId) ?? 0,
                setup.ArenaId,
                setup.Rules.DifficultyProfileId,
                archetypeId,
                setup.OpponentWeaponIds,
                setup.OpponentWeaponRanks,
                setup.OpponentWeaponBranches,
                setup.Rules.AiDifficultyTier,
                adminTest: adminTest);
            GameSessionContext.SelectLoadout(_saveData?.inventory?.selectedLoadoutWeaponIds?.ToArray());
            return true;
        }

        /// <summary>What the local commander brings to the duel queue.</summary>
        public MatchmakingRequest CreateMatchmakingRequest()
        {
            return new MatchmakingRequest(
                DuelPlayerId,
                _saveData?.profile?.playerName,
                CommanderLevel,
                _saveData?.profile?.historicalPower ?? 0,
                UnlockedArenaIds,
                _saveData?.inventory?.selectedLoadoutWeaponIds?.ToArray(),
                RoundFighterRig.PlayableId(_saveData?.inventory?.selectedSpecies));
        }

        public PvpBattleSetup PrepareDuel(MatchmakingRequest request, MatchmakingResult match)
        {
            return _duels.CreateSetup(request, match);
        }

        public bool SelectDuel(PvpBattleSetup setup)
        {
            if (!setup.IsAvailable || setup.Opponent == null)
            {
                return false;
            }

            GameSessionContext.ConfigurePvpMatch(
                _content?.ResolveArenaIndexById(setup.ArenaId) ?? 0,
                setup.ArenaId,
                setup.MatchId,
                DuelPlayerId,
                setup.Opponent,
                setup.Opponent.ArchetypeId,
                setup.OpponentWeaponIds,
                setup.OpponentWeaponRanks,
                setup.OpponentWeaponBranches,
                setup.AiDifficultyTier);
            GameSessionContext.SelectLoadout(_saveData?.inventory?.selectedLoadoutWeaponIds?.ToArray());
            return true;
        }

        private string DuelPlayerId => AppServices.Auth?.IsSignedIn == true
            ? AppServices.Auth.PlayerId
            : _saveData?.profile?.profileId;

        private string ResolveArchetypeId(string difficultyProfileId)
        {
            return _content != null && _content.TryGetDifficultyProfile(difficultyProfileId, out var profile)
                ? profile.OpponentArchetypeId
                : string.Empty;
        }

        private void PublishSelectedMission()
        {
            var mission = SelectedMission;
            var arenaIndex = _content?.ResolveArenaIndex(mission) ?? (mission != null ? mission.ArenaIndex : SelectedMissionIndex);
            var enemyLoadout = mission != null && _content != null && _content.TryGetEnemyLoadout(mission.EnemyLoadoutId, out var resolvedLoadout)
                ? resolvedLoadout
                : null;
            var difficultyProfile = mission != null && _content != null && _content.TryGetDifficultyProfile(mission.DifficultyProfileId, out var resolvedProfile)
                ? resolvedProfile
                : null;
            GameSessionContext.SelectMission(
                SelectedMissionIndex,
                arenaIndex,
                mission != null ? mission.MissionId : string.Empty,
                mission != null ? mission.ArenaId : string.Empty,
                mission != null ? mission.AllowedWeaponIds : null,
                mission != null ? mission.TutorialStepIds : null,
                mission != null ? mission.EnemyLoadoutId : string.Empty,
                enemyLoadout != null ? enemyLoadout.WeaponIds : null,
                mission != null ? mission.DifficultyProfileId : string.Empty,
                difficultyProfile != null ? difficultyProfile.OpponentArchetypeId : string.Empty,
                mission != null ? mission.Reward.softCurrency : 0,
                mission != null ? mission.Reward.unlockWeaponId : string.Empty,
                difficultyProfile != null ? difficultyProfile.AiDifficultyTier : mission != null ? mission.Difficulty : 0,
                mission == null || mission.SupportDropsEnabled,
                mission != null
                    ? (string.IsNullOrWhiteSpace(mission.Description)
                        ? GameText.Localized(mission.DisplayNameKey, mission.Title)
                        : GameText.Localized(mission.DescriptionKey, mission.Description))
                    : string.Empty);
            GameSessionContext.SelectLoadout(_saveData?.inventory?.selectedLoadoutWeaponIds?.ToArray());
        }
    }
}
