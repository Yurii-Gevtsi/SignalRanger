using System.Collections.Generic;
using Game.Core.Modes;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Terrain;
using UnityEngine;

namespace Game.Gameplay.Battle.Simulation
{
    // The line is fixed for the whole warning. Only its first solid intersection can change.
    public sealed class MeteorPath
    {
        private readonly Vector2 _sky, _bottom;
        public Vector2 Point { get; private set; }
        public int Size { get; }
        public float Radius { get; }
        public bool Hits { get; private set; }
        public float Arrival { get; }
        public bool Landed { get; internal set; }

        internal MeteorPath(TerrainGrid grid, Vector2 through, Vector2 direction, int size, float halfWidth, int index)
        {
            Size = size;
            Radius = halfWidth * (2 * size + 1);
            Arrival = .56f + .21f * index;
            _sky = through + direction * ((grid.WorldMaxY - through.y) / direction.y);
            _bottom = through + direction * ((grid.WorldMinY - through.y) / direction.y);
        }

        internal void Trace(TerrainGrid grid, RaidObjective objective)
        {
            Hits = grid.Raycast(_sky, _bottom, out var point);
            Point = point;
            if (objective == null || !Hits) return;
            // A retargeted shot must still leave mission fixtures and cargo supports intact.
            if (Vector2.Distance(point, objective.Target) < Radius + 1.6f) Hits = false;
            if (objective.Plan.Mission == RaidMission.Hunt) return;
            for (int i = 0; i < objective.Count; i++)
                if (objective.Progress(i) < 100 && Vector2.Distance(point, objective.Point(i)) < Radius + .7f)
                    Hits = false;
        }
    }

    public sealed class MeteorShower
    {
        private readonly TerrainGrid _grid;
        private readonly BattleState _state;
        private readonly System.Random _random;
        private readonly float _halfWidth;
        private readonly bool _range;
        private readonly List<MeteorPath> _paths = new(4);
        private readonly List<Vector2> _previous = new(4);
        private int _cycle;
        private float _refresh;
        public IReadOnlyList<MeteorPath> Paths => _paths;
        public Vector2 Direction { get; private set; }
        public int Remaining { get; private set; }
        public bool Warning { get; private set; }
        public bool Resolving { get; private set; }
        public float Elapsed { get; internal set; }
        internal TurnAdvanceReason Reason;
        internal bool WaitingForMotion;

        internal MeteorShower(TerrainGrid grid, BattleState state, int seed, float halfWidth, bool range)
        {
            _grid = grid;
            _state = state;
            _halfWidth = halfWidth;
            _random = new System.Random(seed);
            _range = range;
            Forecast();
        }

        private Vector2 Fighter(int side)
        {
            var team = _state.Teams[side];
            foreach (var unit in team.Units)
                if (!unit.IsDefeated) return unit.Position;
            return team.Units[0].Position;
        }

        private void Forecast()
        {
            _paths.Clear();
            Warning = true;
            Remaining = 2;
            Elapsed = 0;
            bool demo = _range && _cycle == 0;
            int tilt = demo ? 0 : _random.Next(-1,2);
            Direction = new Vector2(tilt * .445f,-1).normalized;
            var actor = Fighter(_cycle % 2);
            var other = Fighter(1 - _cycle % 2);
            _cycle++;
            float span = _grid.WorldMaxX - _grid.WorldMinX;
            // Count columns supporting a standing fighter, not solid pixels deep under the arena.
            int shelves = 0;
            for (int i = 0; i < 48; i++)
            {
                float x = _grid.WorldMinX + span * (i + .5f) / 48;
                if (_grid.TryFindSurfaceBelow(x, _grid.WorldMaxY, _grid.WorldMaxY - _grid.WorldMinY, out _)) shelves++;
            }
            float land = shelves * span / 48;
            int limit = land < 6 ? 1 : land < 14 ? 2 : demo ? 3 : _random.Next(2,5);
            bool large = false;
            for (int i = 0; i < 36 && _paths.Count < limit; i++)
            {
                int roll = _random.Next(100);
                int size = roll < 50 ? 1 : roll < 85 ? 2 : 3;
                Vector2 aim;
                int target = _random.Next(100);
                if (demo && i < 3)
                {
                    aim = i == 0 ? actor + Vector2.right * .85f :
                        i == 1 ? (actor + other)*.5f : other + Vector2.right * 3.3f;
                    size = 3 - i;
                }
                else if (target < 40)
                    aim = actor + Vector2.right * ((float)_random.NextDouble() * 2 - 1);
                else if (target < 75)
                    aim = Vector2.Lerp(actor, other, .25f + (float)_random.NextDouble() * .5f);
                else
                    aim = new Vector2(_grid.WorldMinX + span * (float)_random.NextDouble(), actor.y);

                if (land < 8) size = 1;
                else if (size == 3 && (large || land < 14)) size = 2;
                var path = new MeteorPath(_grid, aim, Direction, size, _halfWidth, _paths.Count);
                path.Trace(_grid, _state.Raid);
                if (!path.Hits || !Separated(path) || !HasExit(path)) continue;
                _paths.Add(path);
                large |= size == 3;
            }
        }

        private bool Separated(MeteorPath candidate)
        {
            foreach (var point in _previous)
                if (Vector2.Distance(candidate.Point, point) < candidate.Radius + .4f) return false;
            foreach (var path in _paths)
            {
                // Parallel tracks remain separate even after a roof is blown away.
                var across = Vector2.Perpendicular(Direction);
                if (Mathf.Abs(Vector2.Dot(candidate.Point-path.Point, across)) < path.Radius+candidate.Radius+.45f)
                    return false;
            }
            return true;
        }

        private bool HasExit(MeteorPath path)
        {
            foreach (var team in _state.Teams)
            foreach (var unit in team.Units)
            {
                if (unit.IsDefeated || Vector2.Distance(unit.Position, path.Point) > path.Radius + .5f) continue;
                bool safe = false;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    float x = path.Point.x + sign * (path.Radius + .65f);
                    if (_grid.TryFindSurfaceBelow(x, unit.Position.y + 1.4f, 3.4f, out float y)
                        && !Threatens(new Vector2(x,y))) safe = true;
                }
                if (!safe) return false;
            }
            return true;
        }

        public bool Threatens(Vector2 point)
        {
            if (!Warning) return false;
            foreach (var path in _paths)
                if (path.Hits && Vector2.Distance(point,path.Point) < path.Radius + .45f) return true;
            return false;
        }

        internal void Refresh(float dt)
        {
            if (!Warning || (_refresh -= dt) > 0) return;
            _refresh = .05f;
            foreach (var path in _paths) path.Trace(_grid, _state.Raid);
        }

        internal bool EndTurn(TurnAdvanceReason reason)
        {
            if (Resolving) return true;
            if (--Remaining > 0) return false;
            if (!Warning) { Forecast(); return false; }
            Reason = reason;
            Resolving = WaitingForMotion = true;
            Warning = false;
            return true;
        }

        internal void Finish()
        {
            _previous.Clear();
            foreach (var path in _paths)
                if (path.Hits) _previous.Add(path.Point);
            Resolving = false;
            Remaining = 4;
        }
    }
}
