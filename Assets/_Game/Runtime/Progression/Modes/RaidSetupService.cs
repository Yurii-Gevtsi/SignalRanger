using System;
using System.Collections.Generic;
using Game.Core.Modes;
using Game.Data.Progression;
using Game.Progression.Missions;

namespace Game.Progression.Modes
{
    /// <summary>Everything needed to start one raid, resolved before the scene loads.</summary>
    public readonly struct RaidBattleSetup
    {
        public RaidBattleSetup(
            bool isAvailable,
            string arenaId,
            RaidDifficultyRules rules,
            string[] opponentWeaponIds,
            int[] opponentWeaponRanks,
            int[] opponentWeaponBranches,
            uint environmentSeed = 0, RaidPlan plan = default, RaidModifier? testModifier = null)
        {
            Plan = plan;
            TestModifier = testModifier;
            EnvironmentSeed = environmentSeed;
            IsAvailable = isAvailable;
            ArenaId = arenaId ?? string.Empty;
            Rules = rules;
            OpponentWeaponIds = opponentWeaponIds ?? Array.Empty<string>();
            OpponentWeaponRanks = opponentWeaponRanks ?? Array.Empty<int>();
            OpponentWeaponBranches = opponentWeaponBranches ?? Array.Empty<int>();
        }

        /// <summary>False when no planet has been liberated yet; the arena id is then empty.</summary>
        public bool IsAvailable { get; }
        public uint EnvironmentSeed { get; }
        public RaidModifier? TestModifier { get; }
        public RaidPlan Plan { get; }
        public string ArenaId { get; }
        public RaidDifficultyRules Rules { get; }
        public string[] OpponentWeaponIds { get; }
        public int[] OpponentWeaponRanks { get; }

        /// <summary>Evolution branch per weapon, aligned by index; 0 below rank 5.</summary>
        public int[] OpponentWeaponBranches { get; }

        /// <summary>
        /// Localization key naming the raid opponent. Every raid is an incursion by
        /// the campaign's antagonist onto a planet the player already liberated, so
        /// the opponent is always Sigma - no per-raid identity to author.
        /// </summary>
        public string OpponentNameKey => RaidSetupService.OpponentNameKey;
    }

    /// <summary>
    /// Assembles a raid: an arena the player has liberated, an opponent scaled to
    /// their commander level and the chosen difficulty, and nothing that touches
    /// campaign progression.
    /// </summary>
    public sealed class RaidSetupService
    {
        /// <summary>The antagonist behind every raid; see <see cref="RaidBattleSetup.OpponentNameKey"/>.</summary>
        public const string OpponentNameKey = "content.opponent.sigma";

        private readonly IReadOnlyList<MissionDefinition> _missions;

        public RaidSetupService(IReadOnlyList<MissionDefinition> missions)
        {
            _missions = missions ?? Array.Empty<MissionDefinition>();
        }

        /// <summary>Arenas the player may raid right now, in campaign order.</summary>
        public string[] GetUnlockedArenas(IReadOnlyCollection<string> completedMissionIds)
        {
            return CampaignArenaUnlockService.ResolveUnlockedArenas(_missions, completedMissionIds);
        }

        /// <summary>
        /// Builds the raid. The arena is drawn from the liberated pool by the seed
        /// rather than chosen: the player picks a difficulty and Sigma picks where it
        /// lands, which is both the fiction and one fewer screen to walk through.
        /// </summary>
        public RaidBattleSetup CreateSetup(
            IReadOnlyCollection<string> completedMissionIds,
            int commanderLevel,
            RaidDifficulty difficulty,
            string seed,
            string adminTestArenaId = null, RaidMission? previous = null)
        {
            var rules = RaidDifficultyRules.For(difficulty);
            if (difficulty == RaidDifficulty.Test)
                return new RaidBattleSetup(!string.IsNullOrEmpty(adminTestArenaId), adminTestArenaId,
                    rules, Array.Empty<string>(), Array.Empty<int>(), Array.Empty<int>());

            var unlocked = GetUnlockedArenas(completedMissionIds);
            if (unlocked.Length == 0)
            {
                return new RaidBattleSetup(
                    false, string.Empty, rules, Array.Empty<string>(), Array.Empty<int>(), Array.Empty<int>());
            }

            var arenaId = unlocked[DeterministicSeed.Index(DeterministicSeed.Hash(seed), unlocked.Length)];
            int count = Enum.GetValues(typeof(RaidMission)).Length;
            int roll = DeterministicSeed.Index(DeterministicSeed.Hash("raid.objective.v1", seed),
                previous.HasValue ? count - 1 : count);
            if (previous.HasValue && roll >= (int)previous.Value) roll++;
            var plan = new RaidPlan((RaidMission)roll, (int)difficulty, DeterministicSeed.Hash("raid.squad", seed));
            return Build(arenaId, commanderLevel, rules, seed, plan, null);
        }

        public static RaidBattleSetup CreateExercise(string arenaId, int commanderLevel, RaidDifficulty difficulty,
            RaidMission mission, RaidModifier modifier, string seed)
        {
            if (string.IsNullOrEmpty(arenaId) || (uint)difficulty > (uint)RaidDifficulty.Hard ||
                !Enum.IsDefined(typeof(RaidMission), mission) || !Enum.IsDefined(typeof(RaidModifier), modifier))
                return default;
            var plan = new RaidPlan(mission, (int)difficulty, DeterministicSeed.Hash("raid.squad", seed));
            return Build(arenaId, commanderLevel, RaidDifficultyRules.For(difficulty), seed, plan, modifier);
        }

        private static RaidBattleSetup Build(string arenaId, int commanderLevel, RaidDifficultyRules rules,
            string seed, RaidPlan plan, RaidModifier? modifier)
        {
            var loadout = OpponentLoadoutBuilder.Build(commanderLevel, rules.RankBonus, rules.RankCap,
                DeterministicSeed.Hash(seed, arenaId, rules.Difficulty.ToString()).ToString());
            return new RaidBattleSetup(true, arenaId, rules, loadout.WeaponIds, loadout.WeaponRanks,
                loadout.WeaponBranches, DeterministicSeed.Hash("raid.environment.v1", seed), plan, modifier);
        }
    }
}
