using System.Collections.Generic;
using Game.Core.Modes;
using UnityEngine;

namespace Game.Gameplay.Battle.Domain
{
    /// <summary>One deterministic weather value per pair of team turns. No shared RNG.</summary>
    public sealed class BattleWind
    {
        private readonly uint _seed;
        private readonly int _limit;
        private readonly bool _steady;
        private readonly List<int> _rounds = new();

        public BattleWind(uint seed, int difficulty, bool steady = false)
        {
            _seed = seed;
            _limit = Mathf.Clamp(difficulty + 1, 1, 3);
            _steady = steady;
            Level = Draw(0, 2) == 0 ? -1 : 1;
            _rounds.Add(Level);
        }

        public int Level { get; private set; }
        public float Acceleration => ForLevel(Level);

        public static float ForLevel(int level) => level switch
        {
            -3 => -3f, -2 => -1.5f, -1 => -0.6f,
            1 => 0.6f, 2 => 1.5f, 3 => 3f, _ => 0f
        };

        internal void OnTurn(int turn)
        {
            if (_steady) return;
            int round = Mathf.Max(0, turn - 1) / 2;
            while (_rounds.Count <= round)
            {
                int index = _rounds.Count;
                int last = _rounds[index - 1];
                bool mayRepeat = last != 0 && (index < 2 || last != _rounds[index - 2]);
                int min = Mathf.Max(-_limit, last - 2);
                int max = Mathf.Min(_limit, last + 2);
                int next = min + Draw(index, max - min + (mayRepeat ? 1 : 0));
                if (!mayRepeat && next >= last) next++;
                _rounds.Add(next);
            }
            Level = _rounds[round];
        }

        private int Draw(int round, int count)
        {
            // Mix the bits before scaling, including when the candidate count is two.
            uint bits = DeterministicSeed.Hash("wind.v1", _seed.ToString("X8"), round.ToString("X8"));
            return (int)(((ulong)bits * (uint)count) >> 32);
        }

        public float ForAim(string weaponId) => weaponId is "weapon.missle" or "weapon.orbital-rocket"
            or "weapon.nuclear-charge" ? 0f : Acceleration;

        public static Vector2 FlightAcceleration(Vector2 gravity, float scale, float wind)
        {
            var acceleration = gravity * scale;
            if (scale > 0f) acceleration.x += wind;
            return acceleration;
        }

        // Semi-implicit Euler, interpolated within the last collision segment.
        public static Vector2 PreviewPoint(Vector2 start, Vector2 velocity, Vector2 acceleration,
            float time, float tick)
        {
            int n = Mathf.FloorToInt(time / tick);
            float factor = (n + 1) * tick * (time - n * tick * 0.5f);
            return start + velocity * time + acceleration * factor;
        }
    }
}
