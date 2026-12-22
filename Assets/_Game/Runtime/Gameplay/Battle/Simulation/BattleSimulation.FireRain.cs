using System.Collections.Generic;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Motion;
using Game.Gameplay.Battle.Terrain;
using UnityEngine;

namespace Game.Gameplay.Battle.Simulation
{
    public sealed class SurfaceRain
    {
        // Forecast and active surface use the same columns. Only the forecast may move up to a new roof.
        internal const int Half = 13, Width = 2 * Half + 1;
        internal const float Step = .08f;
        private readonly TerrainGrid _grid;
        private readonly Vector2[] _points = new Vector2[Width * 3];
        private readonly bool[] _live = new bool[Width * 3];
        private readonly HashSet<string> _touching = new();
        private readonly int _lead;
        internal int Count { get; private set; }
        internal int Age;
        internal float ForecastTime;
        public bool Warning => Age < _lead;
        public bool Toxic { get; }
        private int Round => Toxic ? _lead : 2;
        public bool Quiet => Age >= _lead + 2 * Round;
        public int Remaining => Warning ? _lead - Age : Quiet ? 0 : 2 - (Age - _lead) / Round;
        internal bool Ignite => Age == _lead;
        internal bool Expired => Age >= _lead + (Toxic ? 4 : 2) * Round;
        internal bool Erode => Age == _lead + 2 || Expired;
        internal SurfaceRain(TerrainGrid grid, int lead, bool toxic) { _grid = grid; _lead = lead; Toxic = toxic; }

        internal bool Sample(int i, out Vector2 p) { p = _points[i]; return _live[i]; }
        internal bool Overlaps(float x, float gap)
        {
            for (int i = Half; i < Count; i += Width)
                if (Mathf.Abs(_points[i].x - x) < gap) return true;
            return false;
        }

        internal bool Mark(float x)
        {
            if (Count >= _points.Length || Overlaps(x, 3.1f)) return false;
            int found = 0;
            for (int j = 0; j < Width; j++)
            {
                float dx = x + (j - Half) * Step;
                _live[Count+j] = _grid.TryFindSurfaceBelow(dx, _grid.WorldMaxY, _grid.WorldMaxY - _grid.WorldMinY, out float y);
                _points[Count+j] = new Vector2(dx, y);
                if (_live[Count+j]) found++;
            }
            if (found < Half || !_live[Count + Half]) return false;
            Count += Width;
            return true;
        }

        internal void Refresh()
        {
            float probe = _grid.CellSize.y * .5f;
            for (int i = 0; i < Count; i++)
            {
                if (!_live[i]) continue;
                var p = _points[i];
                if (Warning && _grid.TryFindSurfaceBelow(p.x, _grid.WorldMaxY, _grid.WorldMaxY - p.y + probe, out float y)
                    && y >= p.y - probe)
                    _points[i].y = y;
                else if (!_grid.IsSolidWorld(p - Vector2.up * probe) || _grid.IsSolidWorld(p + Vector2.up * probe))
                    _live[i] = false;
            }
        }

        internal void Extinguish(Vector2 point, float radius)
        {
            if (Warning) return;
            for (int i = 0; i < Count; i++)
                if ((_points[i] - point).sqrMagnitude <= radius * radius) _live[i] = false;
        }

        // Only weather erosion may lower a marked column. Never acquire exposed shelves after a weapon blast.
        internal void Settle(float depth)
        {
            float dy = _grid.CellSize.y;
            for (int i = 0; i < Count; i++)
            {
                if (!_live[i]) continue;
                var p = _points[i];
                if (_grid.TryFindSurfaceBelow(p.x, p.y + dy, depth + 2 * dy, out float y) && y >= p.y - depth - dy)
                    _points[i].y = y;
                else _live[i] = false;
            }
        }

        public bool Contains(Vector2 feet, float tolerance = .15f, bool fromSky = false)
        {
            if (Quiet) return false;
            for (int start = 0; start < Count; start += Width)
            {
                int j = Mathf.RoundToInt((feet.x - _points[start].x) / Step);
                if (j < 0 || j >= Width || !_live[start+j]) continue;
                float height = feet.y - _points[start+j].y;
                if (height >= -tolerance && (fromSky || height <= tolerance))
                    return true;
            }
            return false;
        }

        internal bool Entered(string id, bool inside)
        {
            if (inside) return _touching.Add(id);
            _touching.Remove(id);
            return false;
        }
    }

    public sealed partial class BattleSimulation
    {
        public SurfaceRain Rain { get; private set; }
        private int _rainCycle;

        public void EnableFireRain() => EnableRain(false);
        public void EnableToxicRain() => EnableRain(true);

        private void EnableRain(bool toxic)
        {
            if (_state.Gravity.Active || Meteors != null || Rain != null || Front != null || _state.Wind != null || _terrain == null) return;
            _rainCycle = 0;
            StartRainCycle(toxic);
        }

        private void StartRainCycle(bool toxic)
        {
            int living = 1;
            foreach (var team in _state.Teams)
            {
                int count = 0;
                foreach (var u in team.Units) if (!u.IsDefeated) count++;
                living = Mathf.Max(living, count);
            }
            var last = Rain;
            // The admin range has a spare ally for transfers but advances just two simulated sides.
            Rain = new SurfaceRain(_terrain.Grid, _stationaryTarget ? 2 : living * 2, toxic);
            var side = _state.Teams[_rainCycle % _state.Teams.Count];
            float origin = 0, other = 0;
            foreach (var unit in side.Units)
                if (!unit.IsDefeated) { origin = unit.Position.x; break; }
            foreach (var team in _state.Teams)
            {
                if (team == side) continue;
                foreach (var unit in team.Units)
                    if (!unit.IsDefeated) { other = unit.Position.x; break; }
            }
            float dir = other >= origin ? 1 : -1;
            void Try(float x)
            {
                if (last == null || !last.Overlaps(x, SurfaceRain.Half * SurfaceRain.Step * 2)) Rain.Mark(x);
            }
            Try(origin);
            Try(Mathf.Lerp(origin, other, .53f));
            Try(other + dir * 3.6f);
            if (Rain.Count < 2 * SurfaceRain.Width) Try(origin - dir * 3.6f);
            if (Rain.Count < 2 * SurfaceRain.Width) Try(Mathf.Lerp(origin, other, .28f));
            if (toxic && Rain.Count < 2 * SurfaceRain.Width)
                for (int i = 0; i <= 6 && Rain.Count < 2 * SurfaceRain.Width; i++)
                    Rain.Mark(Mathf.Lerp(origin, other, i / 6f));
            _rainCycle++;
        }

        private static Vector2 Feet(UnitMotor motor) => new(motor.Position.x, motor.BodyBounds.yMin);
        public bool OnRain(string id) => Rain != null && GetMotor(id) is UnitMotor motor &&
            (!Rain.Toxic || motor.IsStable) && Rain.Contains(Feet(motor));

        private void RainBurn(BattleUnitState unit)
        {
            ApplyDamage(unit, (unit.MaxHealth * 6 + 99) / 100, "environment.fire-rain", BattleTeamId.None, false);
            _lavaOverlayRemainingSeconds[unit.UnitId] = LavaOverlayDurationSeconds;
        }

        private void StepRain(float dt)
        {
            if (Rain.Quiet) return;
            if (Rain.Warning && (Rain.ForecastTime += dt) < .15f) return;
            Rain.ForecastTime = 0;
            Rain.Refresh();
            if (Rain.Warning) return;
            foreach (var team in _state.Teams)
            foreach (var unit in team.Units)
            {
                if (unit.IsDefeated) continue;
                if (Rain.Toxic)
                {
                    if (OnRain(unit.UnitId)) ApplyRainPoison(unit);
                }
                else if (Rain.Entered(unit.UnitId, OnRain(unit.UnitId))) RainBurn(unit);
            }
        }

        private bool AdvanceRain(BattleUnitState ending)
        {
            Rain.Refresh();
            if (!Rain.Toxic && !Rain.Warning && ending != null && !ending.IsDefeated && OnRain(ending.UnitId)) RainBurn(ending);
            Rain.Age++;
            if (Rain.Ignite && Rain.Toxic)
            {
                foreach (var team in _state.Teams)
                foreach (var unit in team.Units)
                {
                    if (unit.IsDefeated || GetMotor(unit.UnitId) is not UnitMotor motor ||
                        !Rain.Contains(Feet(motor), fromSky: true)) continue;
                    ApplyDamage(unit, RainDose(unit), "environment.toxic-rain", BattleTeamId.None, false);
                    if (!unit.IsDefeated) ApplyRainPoison(unit);
                }
            }
            else if (Rain.Ignite) StepRain(0);
            if (!Rain.Toxic && Rain.Erode) ScorchRain();
            if (Rain.Expired) StartRainCycle(Rain.Toxic);
            Result = BattleResultEvaluator.Evaluate(_state);
            if (!Result.IsFinished) return true;
            BattleFinished?.Invoke(Result, BattleFinishReason.InstantActionCompleted);
            return false;
        }

        private void ScorchRain()
        {
            // Cut the lower cap of each circle against the pre-round contour, never against an earlier cut.
            const float radius = .16f, depth = .05f;
            bool changed = false;
            for (int i = 0; i < Rain.Count; i++)
            {
                if (!Rain.Sample(i, out var p)) continue;
                changed |= ApplyTerrainCrater(p + Vector2.up * (radius - depth), radius,
                    BattleTeamId.None, TerrainMaterial.Soil);
            }
            if (!changed) return;
            Rain.Settle(depth);
            WakeUnitsWithoutSupport();
        }

        internal void StepRangeRain(bool toxic = false)
        {
            if (!_stationaryTarget || Result.IsFinished || HasActiveMotion || HasProjectilesInFlight ||
                HasPendingGroundAction || HasActiveWeaponEffect || _ropeTraversal != null || HasPlayerCopter || _boost != null) return;
            if (Rain == null || Rain.Toxic != toxic)
            {
                if (Front != null && !Front.Warning && Front.Age < 4) return;
                Front = null;
                Meteors = null;
                _state.Gravity.Stop();
                Rain = null;
                EnableRain(toxic);
            }
            else
            {
                var team = _state.GetTeam(Rain.Age % 2 == 0 ? BattleTeamId.Player : BattleTeamId.Opponent);
                var ending = Rain.Age % 2 == 0 ? GetActiveUnitOrNull() : team.Units[0];
                if (toxic && ending != null) ProcessPoisonForUnit(ending);
                AdvanceRain(ending);
            }
            UnitsMoved?.Invoke();
        }
    }
}
