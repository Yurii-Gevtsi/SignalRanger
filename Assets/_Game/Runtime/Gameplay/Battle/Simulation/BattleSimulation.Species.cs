using System.Collections.Generic;
using Game.Gameplay.Battle.Domain;
using UnityEngine;

namespace Game.Gameplay.Battle.Simulation
{
    public sealed partial class BattleSimulation
    {
        public readonly struct Ember
        {
            public readonly BattleUnitState Owner;
            public readonly Vector2 Position;
            public readonly int Id, Turn;
            public Ember(BattleUnitState owner, Vector2 position, int id, int turn)
            {
                Owner = owner;
                Position = position;
                Id = id;
                Turn = turn;
            }
        }

        private readonly List<Ember> _embers = new();
        private readonly HashSet<(string, string)> _burnedByTrail = new();
        public IReadOnlyList<Ember> Embers => _embers;
        private int _jumpHeld;
        private float _climbSpent;
        private bool _dragonGliding, _dragonLiftReady, _dragonDiving;
        private int _dragonHeading, _emberId;
        private float _walkSinceEmber;
        private const int DragonTrailLimit = 12;
        public bool DragonGliding => _dragonGliding && GetMotor(_state.Turn.ActiveUnitId)?.IsJumping == true;
        private bool _airImpulseUsed, _flightUsed, _clingEligible, _climbing;
        public float EmberStrength(Ember ember)
        {
            // The oldest footprint fades over the final stride before it leaves the trail.
            if (ember.Id != _emberId - DragonTrailLimit + 1 ||
                ember.Owner != GetActiveUnitOrNull()) return 1f;
            return 1f - Mathf.Clamp01(_walkSinceEmber / EmberStride(GetMotor(ember.Owner.UnitId)));
        }

        private static float EmberStride(Game.Gameplay.Battle.Motion.UnitMotor motor) =>
            Mathf.Max(.12f, motor.Profile.HalfWidth * .85f);

        public bool ReleaseSpeciesJump()
        {
            if (_jumpHeld == 0) return false;
            _jumpHeld = 0;
            return true;
        }

        private void ResetSpeciesTurn()
        {
            _jumpHeld = 0;
            _climbSpent = _walkSinceEmber = 0f;
            _dragonGliding = _dragonLiftReady = _dragonDiving = false;
            _airImpulseUsed = _flightUsed = _clingEligible = _climbing = false;
            _burnedByTrail.Clear();
            var active = GetActiveUnitOrNull();
            if (active == null) return;
            _embers.RemoveAll(e => e.Owner == active);
            active.ChargeReady = true;
            if (active.Species == "alien" && active.Health < active.MaxHealth / 2)
            {
                var amount = Mathf.Min(Mathf.CeilToInt(active.MaxHealth * .05f), active.MaxHealth / 2 - active.Health);
                if (active.RestoreHealth(amount) > 0) active.SpeciesFlash = .5f;
            }
        }

        private void StepSpeciesMotion(float dt)
        {
            var active = GetActiveUnitOrNull();
            if (active == null || !CanAcceptMovementInput())
            {
                _dragonGliding = false;
                return;
            }
            var motor = GetMotor(active.UnitId);
            if (motor == null || motor.HasRope || motor.IsHovering || !motor.IsJumping)
                _dragonGliding = false;
            if (motor == null || motor.HasRope || motor.IsHovering) return;
            if (motor.IsStable)
            {
                _clingEligible = _climbing = false;
                _jumpHeld = 0;
                return;
            }

            var direction = _walkIntentDirection != 0 ? _walkIntentDirection : _jumpHeld;
            if (_dragonGliding)
            {
                if (motor.Velocity.y <= 0f && motor.IsGrounded(motor.Position))
                {
                    _dragonGliding = false;
                    return;
                }
                if (_walkIntentDirection != 0) _dragonHeading = _walkIntentDirection;
                if (_dragonHeading != 0) active.SetFacing(_dragonHeading);
                var velocity = motor.Velocity;
                velocity.x = Mathf.MoveTowards(velocity.x, _dragonHeading * motor.WalkSpeed, motor.Gravity * dt);
                float sink = _dragonDiving ? -motor.WalkSpeed : -motor.WalkSpeed * .32f;
                // The motor applies normal gravity after this step and resolves terrain contact.
                velocity.y = Mathf.MoveTowards(velocity.y, sink, motor.Gravity * .38f * dt) + motor.Gravity * dt;
                motor.SetAirVelocity(velocity);
                return;
            }

            if (!_clingEligible || active.Species != "alien") return;
            var maxClimb = 2f * ArchetypeFor(active.TeamId).FrontJumpHeight;
            if (direction == 0 || _climbSpent >= maxClimb)
            {
                _climbing = false;
                return;
            }
            if (motor.TouchesWall(direction))
            {
                _climbing = true;
                float rise = Mathf.Min(motor.WalkSpeed * dt, maxClimb - _climbSpent);
                if (motor.TrySpeciesStep(Vector2.up * rise)) _climbSpent += rise;
                motor.SetAirVelocity(Vector2.up * (motor.Gravity * dt));
            }
            else if (_climbing)
            {
                _climbing = false;
                motor.SetAirVelocity(new Vector2(direction * motor.WalkSpeed, 0f));
            }
        }

        private bool TryOpenDragonWings(BattleUnitState unit, int direction)
        {
            var motor = GetMotor(unit.UnitId);
            if (_flightUsed || motor == null || !motor.IsJumping || !CanAcceptMovementInput()) return false;
            _flightUsed = _dragonGliding = _dragonLiftReady = true;
            _dragonDiving = false;
            _dragonHeading = System.Math.Sign(direction);
            LiftDragon(motor);
            return true;
        }

        private static void LiftDragon(Game.Gameplay.Battle.Motion.UnitMotor motor)
        {
            float lift = Mathf.Sqrt(2f * motor.Gravity * motor.Profile.HalfHeight) * .84f;
            motor.SetAirVelocity(new Vector2(motor.Velocity.x, lift));
        }

        public bool ControlDragonFlight(int vertical)
        {
            if (!DragonGliding || !CanAcceptMovementInput()) return false;
            _dragonDiving = vertical < 0;
            if (vertical <= 0) return true;
            if (!_dragonLiftReady) return false;
            _dragonLiftReady = false;
            LiftDragon(GetMotor(_state.Turn.ActiveUnitId));
            return true;
        }

        private void DischargeNearbyRobots(BattleUnitState active)
        {
            if (active == null || active.IsDefeated || _terrain == null || Result.IsFinished) return;
            foreach (var team in _state.Teams)
            {
                if (team.TeamId == active.TeamId) continue;
                foreach (var defender in team.Units)
                {
                    if (defender.Species != "robot" || !defender.ChargeReady || defender.IsDefeated) continue;
                    float range = ArchetypeFor(defender.TeamId).BodyHeight * 1.5f;
                    if (Vector2.Distance(defender.Position, active.Position) > range ||
                        _terrain.Grid.Raycast(defender.Position, active.Position, out _)) continue;
                    defender.ChargeReady = false;
                    defender.SpeciesFlash = .32f;
                    ApplySpeciesDamage(active, 8, "species.robot", defender.TeamId);
                    if (active.IsDefeated) return;
                }
            }
        }

        private void ApplySpeciesDamage(BattleUnitState unit, int amount, string id, BattleTeamId source)
        {
            ApplyDamage(unit, amount, id, source);
            if (!unit.IsDefeated) return;
            UnitDefeated?.Invoke(new UnitDefeatedEvent(unit.UnitId, id));
            Result = BattleResultEvaluator.Evaluate(_state);
            if (Result.IsFinished) BattleFinished?.Invoke(Result, BattleFinishReason.ProjectileImpactResolved);
        }

        private void StepSpeciesContacts(float dt)
        {
            foreach (var team in _state.Teams)
                foreach (var unit in team.Units)
                    if (unit.SpeciesFlash > 0) unit.SpeciesFlash = Mathf.Max(0, unit.SpeciesFlash - dt);
            var active = GetActiveUnitOrNull();
            if (active == null || _terrain == null || Result.IsFinished) return;
            DischargeNearbyRobots(active);
            if (active.IsDefeated) return;
            var motor = GetMotor(active.UnitId);
            if (motor == null) return;
            var feet = motor.Position - Vector2.up * motor.Profile.HalfHeight;
            for (int i = _embers.Count - 1; i >= 0; i--)
            {
                var e = _embers[i];
                if (!_terrain.Grid.IsSolidWorld(e.Position)) { _embers.RemoveAt(i); continue; }
                if (e.Turn >= _turnSequence || !motor.IsStable ||
                    Vector2.Distance(feet, e.Position) > motor.Profile.HalfWidth + _terrain.Grid.CellSize.y) continue;
                if (e.Owner.TeamId == active.TeamId)
                {
                    if (_freezes.Remove(active.UnitId)) _embers.RemoveAt(i);
                    continue;
                }
                if (!_burnedByTrail.Add((e.Owner.UnitId, active.UnitId))) continue;
                _embers.RemoveAt(i);
                ApplySpeciesDamage(active, 5, "species.dragon", e.Owner.TeamId);
            }
        }

        private void LeaveDragonFootprint(BattleUnitState unit, Game.Gameplay.Battle.Motion.UnitMotor motor, float distance)
        {
            _walkSinceEmber += distance;
            var stride = EmberStride(motor);
            if (_walkSinceEmber < stride) return;
            var foot = motor.Position - Vector2.up * motor.Profile.HalfHeight;
            var grid = _terrain.Grid;
            if (!grid.TryFindSurfaceBelow(foot.x, foot.y + grid.CellSize.y, 3f * grid.CellSize.y, out var height)) return;
            _walkSinceEmber %= stride;
            int count = 0, oldest = -1;
            for (int i = 0; i < _embers.Count; i++)
                if (_embers[i].Owner == unit) { if (oldest < 0) oldest = i; count++; }
            if (count >= DragonTrailLimit) _embers.RemoveAt(oldest);
            _embers.Add(new Ember(unit, new Vector2(foot.x, height - grid.CellSize.y * .25f), ++_emberId, _turnSequence));
        }
    }
}
