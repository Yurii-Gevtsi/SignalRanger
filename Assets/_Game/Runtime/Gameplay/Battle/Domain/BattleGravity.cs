using System;

namespace Game.Gameplay.Battle.Domain
{
    // One shared, battle-local cycle. A transfer keeps the turn number, so it cannot advance gravity.
    public sealed class BattleGravity
    {
        private static readonly int[] Levels = { -1, 0, 1, 0 };
        private int _start, _index;
        private bool _steady;
        public bool Active { get; private set; }
        public int Level => Active ? Levels[_index] : 0;
        public int NextLevel => Active && !_steady ? Levels[(_index + 1) % 4] : Level;
        public float Scale => Level switch { -1 => .65f, 1 => 1.4f, _ => 1f };

        internal void Start(uint seed, bool steady, int turn)
        {
            _start = (int)(seed % 4u);
            Active = true;
            _steady = steady;
            OnTurn(turn);
        }

        internal void OnTurn(int turn)
        {
            if (Active) _index = (_start + (_steady ? 0 : Math.Max(0, turn - 1) / 2)) % 4;
        }

        internal void Stop() => Active = false;
    }
}
