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

        private RaidMission? _previousRaid;
        private readonly System.Func<string> _raidSeed;

        public GameSessionService(SaveData saveData, CampaignProgressionService campaign, RuntimeGameContentCatalog content,
            System.Func<string> raidSeed = null)
        {
            _raidSeed = raidSeed;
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

        internal static string BossWeaponReward(string id) => id switch
        {
            "hunter" => "weapon.laser-fence",
            _ => null
        };

        public void RecordBossResult(bool playerWon)
        {
            var id = GameSessionContext.SelectedBossId;
            if (!playerWon || GameSessionContext.SelectedBattleMode != BattleMode.Bosses || string.IsNullOrEmpty(id))
                return;
            var defeated = _saveData.campaign.defeatedBossIds;
            if (defeated.Contains(id)) return;
            defeated.Add(id);
            string reward = BossWeaponReward(id);
            if (reward != null)
                new Game.Inventory.InventoryService(_saveData).UnlockWeapon(reward);
        }

        /// <summary>
        /// Builds a raid without starting it, so a screen can show the arena, the
        /// opponent and the stakes before the player commits.
        /// </summary>
        public RaidBattleSetup PrepareRaid(RaidDifficulty difficulty, string seed = null)
        {
            // The test tier is usable even on a fresh profile.
            string testArena = difficulty == RaidDifficulty.Test && AppServices.IsAdminModeEnabled
                ? UnlockedArenaIds.FirstOrDefault() ?? TrainingArenaId
                : null;
            return _raids.CreateSetup(
                _saveData?.campaign?.completedMissionIds,
                CommanderLevel,
                difficulty,
                seed ?? _raidSeed?.Invoke() ?? System.Guid.NewGuid().ToString("N"),
                adminTestArenaId: testArena, previous: _previousRaid);
        }

        private bool CanExerciseOn(string id) => AppServices.IsAdminModeEnabled &&
            _content?.Arenas.Any(a => a != null && a.ArenaId == id) == true;

        public RaidBattleSetup PrepareRaidExercise(string arenaId, RaidMission mission,
            RaidModifier modifier, RaidDifficulty difficulty)
        {
            if (!CanExerciseOn(arenaId)) return default;
            return RaidSetupService.CreateExercise(arenaId, CommanderLevel, difficulty, mission, modifier,
                _raidSeed?.Invoke() ?? System.Guid.NewGuid().ToString("N"));
        }

        /// <summary>
        /// Commits a prepared raid to the session context. Returns false when the
        /// setup is unavailable, so the caller shows the "liberate a planet first"
        /// path instead of loading into nothing.
        /// </summary>
        public bool SelectRaid(RaidBattleSetup setup)
        {
            bool adminTest = setup.Rules.Difficulty == RaidDifficulty.Test;
            bool exercise = setup.TestModifier.HasValue;
            if (!setup.IsAvailable || (adminTest && !AppServices.IsAdminModeEnabled) ||
                (exercise && (adminTest || !CanExerciseOn(setup.ArenaId))))
            {
                return false;
            }

            var archetypeId = ResolveArchetypeId(setup.Rules.DifficultyProfileId);
            // Sectors can share arenas, so familiarity follows chapters.
            var knowsWind = !adminTest && _content?.Missions.Any(m => IsWindChapter(m.ChapterId)
                && _saveData.campaign.completedMissionIds.Contains(m.MissionId)) == true;
            var knowsIce = !adminTest && _content?.Missions.Any(m => IsIceChapter(m.ChapterId)
                && _saveData.campaign.completedMissionIds.Contains(m.MissionId)) == true;
            var knowsRain = !adminTest && _content?.Missions.Any(m => IsFireChapter(m.ChapterId)
                && _saveData.campaign.completedMissionIds.Contains(m.MissionId)) == true;
            var rainIndex = 1 + (knowsWind ? 1 : 0) + (knowsIce ? 1 : 0);
            var knowsMeteors = !adminTest && _content?.Missions.Any(m => IsMeteorChapter(m.ChapterId)
                && _saveData.campaign.completedMissionIds.Contains(m.MissionId)) == true;
            var meteorIndex = rainIndex + (knowsRain ? 1 : 0);
            var knowsGravity = !adminTest && _content?.Missions.Any(m => GravityPlanet(m.ChapterId) >= 0
                && _saveData.campaign.completedMissionIds.Contains(m.MissionId)) == true;
            var gravityIndex = meteorIndex + (knowsMeteors ? 1 : 0);
            var knowsToxin = !adminTest && _content?.Missions.Any(m => IsToxicChapter(m.ChapterId)
                && _saveData.campaign.completedMissionIds.Contains(m.MissionId)) == true;
            var toxicIndex = gravityIndex + (knowsGravity ? 1 : 0);
            var weather = (int)(((ulong)setup.EnvironmentSeed * (uint)(toxicIndex + (knowsToxin ? 1 : 0))) >> 32);
            var effect = setup.TestModifier ?? (
                knowsWind && weather == 1 ? RaidModifier.Wind :
                knowsIce && weather == (knowsWind ? 2 : 1) ? RaidModifier.Frost :
                knowsRain && weather == rainIndex ? RaidModifier.FireRain :
                knowsMeteors && weather == meteorIndex ? RaidModifier.Meteors :
                knowsGravity && weather == gravityIndex ? RaidModifier.Gravity :
                knowsToxin && weather == toxicIndex ? RaidModifier.Toxic : RaidModifier.None);
            GameSessionContext.ConfigureRaid(
                _content?.ResolveArenaIndexById(setup.ArenaId) ?? 0,
                setup.ArenaId,
                setup.Rules.DifficultyProfileId,
                archetypeId,
                setup.OpponentWeaponIds,
                setup.OpponentWeaponRanks,
                setup.OpponentWeaponBranches,
                setup.Rules.AiDifficultyTier,
                adminTest: adminTest, plan: setup.Plan, exercise: exercise,
                windSeed: effect == RaidModifier.Wind ? setup.EnvironmentSeed : null,
                frostFront: effect == RaidModifier.Frost, fireRain: effect == RaidModifier.FireRain,
                meteorShower: effect == RaidModifier.Meteors, toxicRain: effect == RaidModifier.Toxic,
                gravitySeed: effect == RaidModifier.Gravity ? setup.EnvironmentSeed : null);
            if (!adminTest && !exercise) _previousRaid = setup.Plan.Mission;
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

        private static bool IsWindChapter(string chapterId) =>
            !string.IsNullOrEmpty(chapterId) &&
            CampaignPlanetCatalog.Sectors[1].Planets.Any(p => p.ChapterId == chapterId);

        private static int GravityPlanet(string chapterId) => string.IsNullOrEmpty(chapterId) ? -1 :
            System.Array.FindIndex(CampaignPlanetCatalog.AtlasSectors[7].Planets, p => p.ChapterId == chapterId);

        private static bool IsMeteorChapter(string chapterId) =>
            !string.IsNullOrEmpty(chapterId) && CampaignPlanetCatalog.AtlasSectors[2].Planets.Any(p => p.ChapterId == chapterId);

        private static bool IsFireChapter(string chapterId) =>
            !string.IsNullOrEmpty(chapterId) && CampaignPlanetCatalog.AtlasSectors[6].Planets.Any(p => p.ChapterId == chapterId);

        private static bool IsToxicChapter(string chapterId) =>
            !string.IsNullOrEmpty(chapterId) && CampaignPlanetCatalog.AtlasSectors[4].Planets.Any(p => p.ChapterId == chapterId);

        private static bool IsIceChapter(string chapterId) =>
            !string.IsNullOrEmpty(chapterId) && CampaignPlanetCatalog.AtlasSectors[5].Planets.Any(p => p.ChapterId == chapterId);

        private void PublishSelectedMission()
        {
            var mission = SelectedMission;
            var wind = IsWindChapter(mission?.ChapterId);
            int gravityPlanet = GravityPlanet(mission?.ChapterId);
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
                    : string.Empty,
                windSeed: wind ? DeterministicSeed.Hash(System.Guid.NewGuid().ToString("N")) : null,
                steadyWind: wind && mission.ChapterId == CampaignPlanetCatalog.Sectors[1].Planets[0].ChapterId
                    && mission.Difficulty == 0, frostFront: IsIceChapter(mission?.ChapterId),
                fireRain: IsFireChapter(mission?.ChapterId), meteorShower: IsMeteorChapter(mission?.ChapterId),
                gravitySeed: gravityPlanet < 0 ? null : gravityPlanet == 1 ? 2u : 0u,
                toxicRain: IsToxicChapter(mission?.ChapterId),
                steadyGravity: gravityPlanet is 0 or 1);
            GameSessionContext.SelectLoadout(_saveData?.inventory?.selectedLoadoutWeaponIds?.ToArray());
        }
    }
}
