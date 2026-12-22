using Game.Core.Modes;

namespace Game.Core
{
    public static class GameSessionContext
    {
        public const string HunterArenaId = "arena.hunter";
        public const string SalvageArenaId = "arena.salvage";
        public const string QuarryMinerArenaId = "arena.quarry-miner";
        public static bool IsHunterEncounter => SelectedBattleMode == BattleMode.Bosses && SelectedArenaId == HunterArenaId;
        public static bool IsSalvageEncounter => SelectedBattleMode == BattleMode.Bosses && SelectedArenaId == SalvageArenaId;
        public static bool IsQuarryMinerEncounter => SelectedBattleMode == BattleMode.Bosses && SelectedArenaId == QuarryMinerArenaId;

        public static int SelectedMissionIndex { get; private set; }
        public static int SelectedArenaIndex { get; private set; }
        public static string SelectedMissionId { get; private set; } = string.Empty;

        /// <summary>Briefing line for the mission, shown on the battle result card.</summary>
        public static string SelectedMissionText { get; private set; } = string.Empty;
        public static string SelectedArenaId { get; private set; } = string.Empty;
        public static string[] SelectedAllowedWeaponIds { get; private set; } = System.Array.Empty<string>();
        public static string[] SelectedTutorialStepIds { get; private set; } = System.Array.Empty<string>();
        public static string SelectedEnemyLoadoutId { get; private set; } = string.Empty;
        public static string[] SelectedOpponentWeaponIds { get; private set; } = System.Array.Empty<string>();
        public static string SelectedDifficultyProfileId { get; private set; } = string.Empty;
        public static string SelectedOpponentArchetypeId { get; private set; } = string.Empty;
        public static string[] SelectedLoadoutWeaponIds { get; private set; } = System.Array.Empty<string>();
        public static string SelectedDroidId { get; private set; } = string.Empty;
        public static string AdminRaidPartner => IsAdminTestRaid ? (SelectedDroidId == "robot" ? "alien" : "robot") : null;
        public static int SelectedMissionRewardSoftCurrency { get; private set; }
        public static string SelectedMissionRewardUnlockWeaponId { get; private set; } = string.Empty;
        public static int SelectedAiDifficulty { get; private set; }
        public static uint? WindSeed { get; private set; }
        public static bool WindEnabled => WindSeed.HasValue;
        public static bool SteadyWind { get; private set; }
        public static bool FrostFrontEnabled { get; private set; }
        public static bool ToxicRainEnabled { get; private set; }
        public static bool FireRainEnabled { get; private set; }
        public static bool MeteorShowerEnabled { get; private set; }
        private static bool HasOtherWeather => WindEnabled || FrostFrontEnabled || FireRainEnabled || MeteorShowerEnabled || GravitySeed.HasValue;
        public static uint? GravitySeed { get; private set; }
        public static bool SteadyGravity { get; private set; }

        /// <summary>Rank per opponent weapon, aligned by index with <see cref="SelectedOpponentWeaponIds"/>.</summary>
        public static int[] SelectedOpponentWeaponRanks { get; private set; } = System.Array.Empty<int>();

        /// <summary>Evolution branch per opponent weapon, aligned the same way; 0 below rank 5.</summary>
        public static int[] SelectedOpponentWeaponBranches { get; private set; } = System.Array.Empty<int>();

        /// <summary>Which mode the next battle belongs to; the single source of truth.</summary>
        public static BattleMode SelectedBattleMode { get; private set; } = BattleMode.Story;

        /// <summary>Opponent shown on the duel card; null outside <see cref="BattleMode.Pvp"/>.</summary>
        public static PvpOpponentProfile SelectedPvpOpponent { get; private set; }

        /// <summary>Shared match seed for the duel; empty outside <see cref="BattleMode.Pvp"/>.</summary>
        public static string SelectedMatchId { get; private set; } = string.Empty;

        /// <summary>This commander's id, so the battle knows which units it may drive.</summary>
        public static string LocalPlayerId { get; private set; } = string.Empty;

        public static bool IsTrainingSkirmish => SelectedBattleMode == BattleMode.Training;
        public static System.Func<bool> AdminModeEnabled { private get; set; }
        private static bool _adminTestRaid;
        // Sticky for the entire exercise, including when admin access is revoked mid-fight.
        public static bool IsRaidExercise { get; private set; }
        public static bool ExerciseAccessRevoked => IsRaidExercise && AdminModeEnabled?.Invoke() != true;
        public static RaidModifier ActiveRaidModifier => WindEnabled ? RaidModifier.Wind :
            FrostFrontEnabled ? RaidModifier.Frost : FireRainEnabled ? RaidModifier.FireRain :
            MeteorShowerEnabled ? RaidModifier.Meteors : GravitySeed.HasValue ? RaidModifier.Gravity :
            ToxicRainEnabled ? RaidModifier.Toxic : RaidModifier.None;
        public static RaidPlan SelectedRaid { get; private set; }
        public static bool IsAdminTestRaid => SelectedBattleMode == BattleMode.Raid
            && _adminTestRaid && AdminModeEnabled?.Invoke() == true;
        public static bool SupportDropsEnabled { get; private set; } = true;
        public static bool HasPendingMissionCompletion { get; private set; }
        public static int PendingCompletedMissionIndex { get; private set; }

        public static void SelectMission(
            int missionIndex,
            int arenaIndex,
            string missionId,
            string arenaId,
            string[] allowedWeaponIds,
            string[] tutorialStepIds,
            string enemyLoadoutId,
            string[] opponentWeaponIds,
            string difficultyProfileId,
            string opponentArchetypeId,
            int rewardSoftCurrency,
            string rewardUnlockWeaponId,
            int aiDifficulty,
            bool supportDropsEnabled = true,
            string missionText = "",
            uint? windSeed = null,
            bool steadyWind = false, bool frostFront = false, bool fireRain = false, bool meteorShower = false,
            uint? gravitySeed = null, bool steadyGravity = false, bool toxicRain = false)
        {
            WindSeed = windSeed;
            FrostFrontEnabled = frostFront && !WindEnabled;
            FireRainEnabled = fireRain && !WindEnabled && !FrostFrontEnabled;
            MeteorShowerEnabled = meteorShower && !WindEnabled && !FrostFrontEnabled && !FireRainEnabled;
            GravitySeed = WindEnabled || FrostFrontEnabled || FireRainEnabled || MeteorShowerEnabled ? null : gravitySeed;
            ToxicRainEnabled = toxicRain && !HasOtherWeather;
            SteadyGravity = GravitySeed.HasValue && steadyGravity;
            SteadyWind = WindEnabled && steadyWind;
            SelectedMissionText = missionText ?? string.Empty;
            SelectedBossId = null;
            SelectedMissionIndex = missionIndex < 0 ? 0 : missionIndex;
            SelectedArenaIndex = arenaIndex < 0 ? 0 : arenaIndex;
            SelectedMissionId = missionId ?? string.Empty;
            SelectedArenaId = arenaId ?? string.Empty;
            SelectedAllowedWeaponIds = allowedWeaponIds ?? System.Array.Empty<string>();
            SelectedTutorialStepIds = tutorialStepIds ?? System.Array.Empty<string>();
            SelectedEnemyLoadoutId = enemyLoadoutId ?? string.Empty;
            SelectedOpponentWeaponIds = opponentWeaponIds ?? System.Array.Empty<string>();
            SelectedDifficultyProfileId = difficultyProfileId ?? string.Empty;
            SelectedOpponentArchetypeId = opponentArchetypeId ?? string.Empty;
            SelectedMissionRewardSoftCurrency = rewardSoftCurrency < 0 ? 0 : rewardSoftCurrency;
            SelectedMissionRewardUnlockWeaponId = rewardUnlockWeaponId ?? string.Empty;
            SelectedAiDifficulty = ClampDifficulty(aiDifficulty);
            SelectedOpponentWeaponRanks = System.Array.Empty<int>();
            SelectedOpponentWeaponBranches = System.Array.Empty<int>();
            SupportDropsEnabled = supportDropsEnabled;
            SelectedPvpOpponent = null;
            SelectedMatchId = string.Empty;
            SelectedBattleMode = BattleMode.Story;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public static void ConfigureWeaponAuditRange()
        {
            ClearMissionSelection();
            ConfigureTrainingSkirmish();
            SupportDropsEnabled = false;
        }
#endif

        public static void ConfigureTrainingSkirmish()
        {
            WindSeed = null;
            FrostFrontEnabled = false;
            FireRainEnabled = false;
            ToxicRainEnabled = false;
            MeteorShowerEnabled = false;
            GravitySeed = null;
            SteadyGravity = false;
            SteadyWind = false;
            SelectedBattleMode = BattleMode.Training;
            SelectedDifficultyProfileId = "difficulty.normal";
            SelectedOpponentArchetypeId = "archetype.striker";
            SelectedAiDifficulty = 1;
            SupportDropsEnabled = true;
            SelectedPvpOpponent = null;
            SelectedMatchId = string.Empty;
        }

        public static string SelectedBossId { get; private set; }
        public static string BossArchetype(string id) => id switch
        {
            "hunter" => "archetype.hunter",
            "salvager" => "archetype.salvage",
            "miner" => "archetype.bulwark",
            _ => "archetype.striker"
        };

        public static string[] BossWeapons(string id) => id == "miner"
            ? new[] { "weapon.hopping-grenade", "weapon.impulse" }
            : new[] { "weapon.impulse", "weapon.rail-rifle", "weapon.mortira" };

        public static void ConfigureHunterBoss() => ConfigureBoss("hunter", HunterArenaId);
        public static void ConfigureSalvageBoss() => ConfigureBoss("salvager", SalvageArenaId);
        public static void ConfigureQuarryMinerBoss()
        {
            ConfigureBoss("miner", QuarryMinerArenaId);
            BossDroidNameKey = "bossLobby.miner";
        }

        public static string BossDroidRig { get; private set; }
        public static string BossDroidNameKey { get; private set; }

        public static void ConfigureDroidBoss(string rig, string nameKey, string bossId)
        {
            ConfigureBoss(bossId, string.Empty);
            BossDroidRig = rig;
            BossDroidNameKey = nameKey;
        }

        private static void ConfigureBoss(string bossId, string arenaId)
        {
            ClearMissionSelection();
            BossDroidRig = null;
            BossDroidNameKey = null;
            SelectedBattleMode = BattleMode.Bosses;
            SelectedBossId = bossId;
            SelectedArenaIndex = 0;
            SelectedArenaId = arenaId;
            SelectedDifficultyProfileId = "difficulty.hard";
            SelectedOpponentArchetypeId = BossArchetype(bossId);
            SelectedOpponentWeaponIds = BossWeapons(bossId);
            SelectedOpponentWeaponRanks = System.Array.Empty<int>();
            SelectedAiDifficulty = 2;
            SupportDropsEnabled = BattleMode.Bosses.AllowsSupportDrops();
        }

        /// <summary>
        /// Configures an offline raid on a liberated arena. Raids carry no mission,
        /// so the mission id is deliberately cleared - anything asking "is this a
        /// story battle" must read the mode, not the presence of an id.
        /// </summary>
        public static void ConfigureRaid(
            int arenaIndex,
            string arenaId,
            string difficultyProfileId,
            string opponentArchetypeId,
            string[] opponentWeaponIds,
            int[] opponentWeaponRanks,
            int[] opponentWeaponBranches,
            int aiDifficulty,
            bool adminTest = false,
            uint? windSeed = null, RaidPlan plan = default, bool frostFront = false, bool fireRain = false,
            bool meteorShower = false, uint? gravitySeed = null, bool toxicRain = false, bool exercise = false)
        {
            ClearMissionSelection();
            SelectedBattleMode = BattleMode.Raid;
            IsRaidExercise = exercise;
            SelectedRaid = adminTest ? default : plan;
            WindSeed = adminTest ? null : windSeed;
            FrostFrontEnabled = !adminTest && frostFront && !WindEnabled;
            FireRainEnabled = !adminTest && fireRain && !WindEnabled && !FrostFrontEnabled;
            MeteorShowerEnabled = !adminTest && meteorShower && !WindEnabled && !FrostFrontEnabled && !FireRainEnabled;
            GravitySeed = adminTest || WindEnabled || FrostFrontEnabled || FireRainEnabled || MeteorShowerEnabled
                ? null : gravitySeed;
            ToxicRainEnabled = !adminTest && toxicRain && !HasOtherWeather;
            _adminTestRaid = adminTest && AdminModeEnabled?.Invoke() == true;
            SelectedArenaIndex = arenaIndex < 0 ? 0 : arenaIndex;
            SelectedArenaId = arenaId ?? string.Empty;
            SelectedDifficultyProfileId = difficultyProfileId ?? string.Empty;
            SelectedOpponentArchetypeId = opponentArchetypeId ?? string.Empty;
            SelectedOpponentWeaponIds = opponentWeaponIds ?? System.Array.Empty<string>();
            SelectedOpponentWeaponRanks = opponentWeaponRanks ?? System.Array.Empty<int>();
            SelectedOpponentWeaponBranches = opponentWeaponBranches ?? System.Array.Empty<int>();
            SelectedAiDifficulty = ClampDifficulty(aiDifficulty);
            SupportDropsEnabled = !exercise && BattleMode.Raid.AllowsSupportDrops();
        }

        /// <summary>
        /// Configures a duel against a matched commander. Support drops stay off:
        /// handing one side a random weapon mid-fight is not a fair 1v1.
        /// </summary>
        public static void ConfigurePvpMatch(
            int arenaIndex,
            string arenaId,
            string matchId,
            string localPlayerId,
            PvpOpponentProfile opponent,
            string opponentArchetypeId,
            string[] opponentWeaponIds,
            int[] opponentWeaponRanks,
            int[] opponentWeaponBranches,
            int aiDifficulty)
        {
            ClearMissionSelection();
            SelectedBattleMode = BattleMode.Pvp;
            SelectedArenaIndex = arenaIndex < 0 ? 0 : arenaIndex;
            SelectedArenaId = arenaId ?? string.Empty;
            SelectedMatchId = matchId ?? string.Empty;
            LocalPlayerId = localPlayerId ?? string.Empty;
            SelectedPvpOpponent = opponent;
            SelectedDifficultyProfileId = string.Empty;
            SelectedOpponentArchetypeId = opponentArchetypeId ?? string.Empty;
            SelectedOpponentWeaponIds = opponentWeaponIds ?? System.Array.Empty<string>();
            SelectedOpponentWeaponRanks = opponentWeaponRanks ?? System.Array.Empty<int>();
            SelectedOpponentWeaponBranches = opponentWeaponBranches ?? System.Array.Empty<int>();
            SelectedAiDifficulty = ClampDifficulty(aiDifficulty);
            SupportDropsEnabled = BattleMode.Pvp.AllowsSupportDrops();
        }

        private static void ClearMissionSelection()
        {
            WindSeed = null;
            FrostFrontEnabled = false;
            FireRainEnabled = false;
            ToxicRainEnabled = false;
            MeteorShowerEnabled = false;
            GravitySeed = null;
            SteadyGravity = false;
            SteadyWind = false;
            _adminTestRaid = false;
            IsRaidExercise = false;
            SelectedRaid = default;
            SelectedBossId = null;
            SelectedMissionIndex = 0;
            SelectedMissionId = string.Empty;
            SelectedMissionText = string.Empty;
            SelectedAllowedWeaponIds = System.Array.Empty<string>();
            SelectedTutorialStepIds = System.Array.Empty<string>();
            SelectedEnemyLoadoutId = string.Empty;
            SelectedOpponentWeaponBranches = System.Array.Empty<int>();
            SelectedMissionRewardSoftCurrency = 0;
            SelectedMissionRewardUnlockWeaponId = string.Empty;
            SelectedPvpOpponent = null;
            SelectedMatchId = string.Empty;
        }

        private static int ClampDifficulty(int aiDifficulty)
        {
            return aiDifficulty < 0 ? 0 : aiDifficulty > 2 ? 2 : aiDifficulty;
        }

        /// <summary>
        /// Training reuses a mission loadout but owns its arena explicitly, so
        /// campaign arena assignments cannot redirect the training mode.
        /// </summary>
        public static void SelectArena(int arenaIndex, string arenaId)
        {
            SelectedArenaIndex = arenaIndex < 0 ? 0 : arenaIndex;
            SelectedArenaId = arenaId ?? string.Empty;
        }

        public static void SelectLoadout(string[] loadoutWeaponIds)
        {
            SelectedLoadoutWeaponIds = loadoutWeaponIds ?? System.Array.Empty<string>();
        }

        public static void SelectDroid(string droidId)
        {
            SelectedDroidId = droidId ?? string.Empty;
        }

        /// <summary>
        /// Mission whose planet the campaign map should open on the next visit. Set when
        /// the player leaves a finished battle through "continue", so they land on the
        /// planet card and can see what they just cleared and what comes next. Carries
        /// the mission id rather than a planet index: mapping missions onto planets is
        /// the app layer's business, not the battle layer's.
        /// </summary>
        public static string PendingCampaignMissionId { get; private set; } = string.Empty;

        public static void RequestCampaignMissionView(string missionId)
        {
            PendingCampaignMissionId = missionId ?? string.Empty;
        }

        public static string ConsumePendingCampaignMissionView()
        {
            var missionId = PendingCampaignMissionId;
            PendingCampaignMissionId = string.Empty;
            return missionId;
        }

        private static bool _hasPendingBattleModeView;
        private static BattleMode _pendingBattleModeView;

        /// <summary>
        /// Requests that the mode-selection card opens on the section that owns the
        /// battle the player has just left. This is consumed once by the menu scene.
        /// </summary>
        public static void RequestBattleModeView(BattleMode mode)
        {
            _pendingBattleModeView = mode;
            _hasPendingBattleModeView = true;
        }

        public static bool TryConsumePendingBattleModeView(out BattleMode mode)
        {
            if (!_hasPendingBattleModeView)
            {
                mode = BattleMode.Story;
                return false;
            }

            mode = _pendingBattleModeView;
            _pendingBattleModeView = BattleMode.Story;
            _hasPendingBattleModeView = false;
            return true;
        }

        /// <summary>
        /// How the last battle actually ended, for judging the mission's objective once
        /// the menu scene banks it. Kept as plain values rather than a progression type
        /// so the battle layer stays free of the progression assembly.
        /// </summary>
        public static bool LastBattlePlayerWon { get; private set; }
        public static int LastBattleHealthPercent { get; private set; }
        public static bool LastBattleOpponentRingOut { get; private set; }

        public static void ReportBattleFacts(bool playerWon, int healthPercent, bool opponentRingOut)
        {
            LastBattlePlayerWon = playerWon;
            LastBattleHealthPercent = healthPercent < 0 ? 0 : healthPercent > 100 ? 100 : healthPercent;
            LastBattleOpponentRingOut = opponentRingOut;
        }

        public static void ReportMissionCompleted()
        {
            HasPendingMissionCompletion = true;
            PendingCompletedMissionIndex = SelectedMissionIndex;
        }

        public static int ConsumePendingMissionCompletion()
        {
            var missionIndex = PendingCompletedMissionIndex;
            HasPendingMissionCompletion = false;
            PendingCompletedMissionIndex = 0;
            return missionIndex;
        }
    }
}
