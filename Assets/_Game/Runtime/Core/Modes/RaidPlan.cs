using System;

namespace Game.Core.Modes
{
    public enum RaidModifier { None, Wind, Frost, FireRain, Meteors, Gravity, Toxic }
    public enum RaidMission { Clear, Intercept, Sabotage, Cargo, Hunt }

    public readonly struct RaidPlan
    {
        public RaidMission Mission { get; }
        public int Tier { get; }
        public uint Seed { get; }

        public RaidPlan(RaidMission mission, int tier = 0, uint seed = 0)
        {
            Mission = mission;
            Tier = Math.Max(0, Math.Min(2, tier));
            Seed = seed;
        }

        public int TurnLimit => Mission switch
        {
            RaidMission.Sabotage => 8 - Tier,
            RaidMission.Cargo or RaidMission.Hunt => Tier == 0 ? 8 : 7,
            _ => 0
        };

        public int Containers => 3;
        public int Downloads => Containers - 1;
        public int Relays => Tier == 0 ? 1 : 2;
        public int Drones => 3 + Tier;
        public int Waves => Tier == 0 ? 2 : 3;
        public int PodCount => Waves + (Tier == 2 ? 1 : 0);
        public int LandingTurn(int i) => Tier == 2 ? (i == 0 ? 1 : i == 1 ? 2 : 4) : 1 + 2 * i;

        public int SquadSize => Mission switch
        {
            RaidMission.Clear => 1 + (Tier == 2 ? 1 : 0) + (int)(Seed % 2),
            RaidMission.Sabotage => 1 + Tier,
            RaidMission.Cargo => Tier == 0 ? 1 : 2,
            RaidMission.Hunt => Tier == 2 ? 2 : 1,
            _ => 1
        };

        // 0 scout, 1 assault, 2 heavy. Keep the lead class aligned with the lobby.
        public int ClassAt(int index) => index == 0 ? Tier : (int)((Seed / 2 + (uint)index) % (Tier == 0 ? 2u : 3u));
    }
}
