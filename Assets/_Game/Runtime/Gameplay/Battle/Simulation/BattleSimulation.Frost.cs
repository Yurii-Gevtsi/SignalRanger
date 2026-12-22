using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Motion;
using Game.Gameplay.Battle.Terrain;
using UnityEngine;

namespace Game.Gameplay.Battle.Simulation
{
    // A marked floor is a snapshot. Missing samples are never reacquired during the cycle.
    public sealed class FrostFront
    {
        public const float WalkFactor = .30f;
        private const int Half = 22;
        private const float Step = .08f;
        internal const float EscapeDistance = Half * Step + .18f;
        private readonly TerrainGrid _grid;
        private readonly Vector2[] _floor = new Vector2[Half * 2 + 1];
        private readonly bool[] _valid = new bool[Half * 2 + 1];
        private int _count;
        internal int Age;
        internal Vector2 Center { get; private set; }
        internal int Count => _floor.Length;
        internal bool Sample(int i, out Vector2 point) { point = _floor[i]; return _valid[i]; }
        public bool Warning => Age < 2;
        public int Remaining => Warning ? 2 - Age : (7 - Age) / 2;
        public bool HasSurface => _count > 0;
        internal FrostFront(TerrainGrid grid) => _grid = grid;

        internal bool Mark(Vector2 feet, Vector2? previous)
        {
            if (!_grid.TryFindSurfaceBelow(feet.x, feet.y + .24f, .55f, out var y)) return false;
            var center = new Vector2(feet.x, y);
            if (previous.HasValue && Vector2.Distance(previous.Value, center) < Half * Step) return false;
            Center = center;
            _count = 1;
            _valid[Half] = true;
            _floor[Half] = center;
            for (int dir = -1; dir <= 1; dir += 2)
            {
                float last = y;
                for (int j = 1; j <= Half; j++)
                {
                    float x = center.x + dir * j * Step;
                    if (!_grid.TryFindSurfaceBelow(x, last + .19f, .38f, out last)) break;
                    int i = Half + j * dir;
                    _floor[i] = new Vector2(x, last);
                    _valid[i] = true;
                    _count++;
                }
            }
            if (_count >= Half && (_valid[0] || _valid[Count-1])) return true;
            System.Array.Clear(_valid, 0, Count);
            _count = 0;
            return false;
        }

        internal void CheckSupport()
        {
            float dy = _grid.CellSize.y * .5f;
            for (int i = 0; i < Count; i++)
            {
                if (!_valid[i]) continue;
                if (!_grid.IsSolidWorld(_floor[i] - Vector2.up * dy) ||
                    _grid.IsSolidWorld(_floor[i] + Vector2.up * dy))
                {
                    _valid[i] = false;
                    _count--;
                }
            }
        }

        internal void Melt(Vector2 point, float radius)
        {
            if (Warning) return;
            for (int i = 0; i < Count; i++)
                if (_valid[i] && (_floor[i] - point).sqrMagnitude <= radius * radius)
                {
                    _valid[i] = false;
                    _count--;
                }
        }

        internal bool Covers(Vector2 point)
        {
            int i = Half + Mathf.RoundToInt((point.x - Center.x) / Step);
            return !Warning && i >= 0 && i < Count && _valid[i] && Mathf.Abs(point.y - _floor[i].y) <= .18f;
        }

        internal bool Contains(UnitMotor motor)
        {
            if (motor == null || !motor.IsStable) return false;
            var i = Half + Mathf.RoundToInt((motor.Position.x - Center.x) / Step);
            return i >= 0 && i < Count && _valid[i] && Mathf.Abs(motor.BodyBounds.yMin - _floor[i].y) <= .18f;
        }
    }

    public sealed partial class BattleSimulation
    {
        public FrostFront Front { get; private set; }
        private int _frostCycle;
        private Vector2? _previousFront;
        public bool OnFront(string unitId) => Front != null && Front.Contains(GetMotor(unitId));

        internal bool TryEscapeWeather(float budget, out float targetX)
        {
            targetX = 0;
            if ((Rain == null && Front?.Warning != true && Meteors?.Warning != true) || !CanUseMovement()) return false;
            var unit = GetActiveUnitOrNull();
            var motor = GetMotor(unit?.UnitId);
            if (motor == null || (!OnFront(unit.UnitId) && !OnRain(unit.UnitId)
                && Meteors?.Threatens(Feet(motor)) != true)) return false;
            var dt = _settings.SimulationTickSeconds;
            float best = float.PositiveInfinity;
            for (int dir = -1; dir <= 1; dir += 2)
            {
                var probe = new UnitMotor(_terrain.Grid, motor.Profile, unit.Position, _settings.FallDeathY);
                for (float time = 0; time < budget && time < best; time += dt)
                {
                    var step = probe.Walk(dir, dt * ResolveManualMovementFactor(unit.UnitId));
                    if (!probe.IsStable || step == WalkOutcome.Blocked || IsHazardousForWalker(probe.Position, false)) break;
                    if (Front != null && (Front.Contains(probe) || Mathf.Abs(probe.Position.x - Front.Center.x) < FrostFront.EscapeDistance)) continue;
                    if (Rain != null && (Rain.Contains(Feet(probe)) || Rain.Contains(Feet(probe) - Vector2.right * (.2f * dir)))) continue;
                    if (Meteors?.Threatens(Feet(probe)) == true) continue;
                    best = time;
                    targetX = probe.Position.x;
                    break;
                }
            }
            return !float.IsPositiveInfinity(best);
        }

        public void EnableFrostFront()
        {
            if (!_state.Gravity.Active && Meteors == null && Front == null && Rain == null && _state.Wind == null && _terrain != null) StartFrostCycle();
        }

        private void StartFrostCycle()
        {
            Front = new FrostFront(_terrain.Grid);
            for (int t = 0; t < _state.Teams.Count; t++)
            {
                var team = _state.Teams[(t + _frostCycle) % _state.Teams.Count];
                foreach (var unit in team.Units)
                {
                    var motor = GetMotor(unit.UnitId);
                    if (unit.IsDefeated || motor == null || !motor.IsStable) continue;
                    var foot = new Vector2(motor.Position.x, motor.BodyBounds.yMin);
                    if (!Front.Mark(foot, _previousFront)) continue;
                    _previousFront = Front.Center;
                    _frostCycle++;
                    return;
                }
            }
            _previousFront = null;
        }

        private bool AdvanceFrost()
        {
            Front.CheckSupport();
            if (++Front.Age >= 6) { StartFrostCycle(); return true; }
            if (Front.Age != 2) return true;
            foreach (var team in _state.Teams)
            foreach (var unit in team.Units)
            {
                if (unit.IsDefeated || !OnFront(unit.UnitId)) continue;
                ApplyDamage(unit, (unit.MaxHealth + 9) / 10, "environment.frost", BattleTeamId.None, false);
                if (!unit.IsDefeated) ApplyFreeze(unit.UnitId, 1);
            }
            Result = BattleResultEvaluator.Evaluate(_state);
            if (!Result.IsFinished) return true;
            BattleFinished?.Invoke(Result, BattleFinishReason.InstantActionCompleted);
            return false;
        }

        // The stationary range never hands control to the target. Its snowflake steps the weather alone.
        internal void StepRangeFrost()
        {
            if (!_stationaryTarget || Result.IsFinished || HasActiveMotion || HasProjectilesInFlight ||
                HasPendingGroundAction || HasActiveWeaponEffect) return;
            if (Front == null)
            {
                Rain = null;
                Meteors = null;
                _state.Gravity.Stop();
                EnableFrostFront();
            }
            else
            {
                if (Front.Age == 2 || Front.Age == 3)
                {
                    var side = Front.Age == 2 ? BattleTeamId.Player : BattleTeamId.Opponent;
                    foreach (var unit in _state.GetTeam(side).Units)
                        if (_freezes.TryGetValue(unit.UnitId, out var effect) && --effect.TurnsRemaining <= 0)
                            _freezes.Remove(unit.UnitId);
                }
                AdvanceFrost();
                _turnSequence++;
            }
            UnitsMoved?.Invoke();
        }
    }
}
