using Game.Gameplay.Battle.Domain;
using UnityEngine;

namespace Game.Gameplay.Battle.Simulation
{
    public sealed partial class BattleSimulation
    {
        public MeteorShower Meteors { get; private set; }

        public void EnableMeteorShower(int seed)
        {
            if (_terrain == null || _state.Gravity.Active || _state.Wind != null || Rain != null || Front != null || Meteors != null) return;
            Meteors = new MeteorShower(_terrain.Grid, _state, seed, _settings.UnitCollisionHalfWidth, _stationaryTarget);
        }

        internal void StepRangeMeteors()
        {
            if (!_stationaryTarget || Result.IsFinished || HasActiveMotion || HasProjectilesInFlight ||
                HasPendingGroundAction || HasActiveWeaponEffect) return;
            if (Meteors == null)
            {
                if (Front != null && !Front.Warning && Front.Age < 4) return;
                Front = null;
                Rain = null;
                _state.Gravity.Stop();
                EnableMeteorShower(37);
            }
            else AdvanceMeteors(TurnAdvanceReason.InstantActionCompleted);
            UnitsMoved?.Invoke();
        }

        private bool AdvanceMeteors(TurnAdvanceReason reason)
        {
            if (!Meteors.EndTurn(reason)) return false;
            _walkIntentDirection = 0;
            EndBoost();
            if (_ropeTraversal != null)
            {
                _ropeTraversal.Detach(GetMotor(_ropeTraversal.OwnerUnitId));
                _ropeTraversal = null;
            }
            return true;
        }

        private void StepMeteors(float dt)
        {
            var shower = Meteors;
            if (!shower.Resolving) { shower.Refresh(dt); return; }
            if (shower.WaitingForMotion)
            {
                if (HasActiveMotion || HasProjectilesInFlight || HasPendingGroundAction) return;
                ResolveBattleAfterMotion();
                if (Result.IsFinished) return;
                foreach (var path in shower.Paths) path.Trace(_terrain.Grid, _state.Raid);
                shower.WaitingForMotion = false;
            }

            shower.Elapsed += dt;
            float finish = 0;
            foreach (var path in shower.Paths)
            {
                if (!path.Hits) continue;
                finish = path.Arrival + .66f;
                if (path.Landed || shower.Elapsed < path.Arrival) continue;
                path.Landed = true;
                path.Trace(_terrain.Grid, _state.Raid);
                if (path.Hits) StrikeMeteor(path);
            }

            if (shower.Elapsed < finish || HasActiveMotion || HasProjectilesInFlight || HasPendingGroundAction) return;
            shower.Finish();
            _state.Raid?.SettlePods();
            _state.Raid?.Observe(true);
            ResolveBattleAfterMotion();
            if (!Result.IsFinished && !_stationaryTarget) BeginNextTeam(shower.Reason);
        }

        private void StrikeMeteor(MeteorPath path)
        {
            ApplyTerrainCrater(path.Point, path.Radius, BattleTeamId.None);
            // Crater size is independent of the original damage envelope.
            float blast = _settings.UnitCollisionHalfWidth * (1.5f * path.Size + .5f);
            foreach (var team in _state.Teams)
            foreach (var unit in team.Units)
            {
                if (unit.IsDefeated) continue;
                var motor = GetMotor(unit.UnitId);
                if (motor == null) continue;
                var body = motor.BodyBounds;
                var nearest = new Vector2(Mathf.Clamp(path.Point.x, body.xMin, body.xMax),
                    Mathf.Clamp(path.Point.y, body.yMin, body.yMax));
                float distance = Vector2.Distance(nearest, path.Point);
                if (distance >= blast || _terrain.Grid.Raycast(path.Point, motor.Position, out _)) continue;
                float strength = 1f - distance / blast;
                foreach (var field in _activeForceFields)
                    if (field.TeamId == unit.TeamId && Vector2.Distance(motor.Position,field.Position) < field.Radius)
                    {
                        strength *= .5f;
                        break;
                    }
                int damage = Mathf.CeilToInt(unit.MaxHealth * (5 * path.Size) / 100f * strength);
                ApplyDamage(unit, damage, "environment.meteor", BattleTeamId.None);
                if (unit.IsDefeated) continue;
                float dx = motor.Position.x - path.Point.x;
                float sign = Mathf.Abs(dx) > .05f ? Mathf.Sign(dx) : Mathf.Sign(Meteors.Direction.x);
                motor.AddImpulse(new Vector2(sign * (1.45f + path.Size), 1.6f + path.Size * .75f) * strength);
            }
            WakeUnitsWithoutSupport();
        }
    }
}
