using Game.Data.Progression;
using Game.Gameplay.Battle.AI.Ballistics;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Motion;
using Game.Gameplay.Battle.Weapons;
using UnityEngine;

namespace Game.Gameplay.Battle.Simulation
{
    public sealed partial class BattleSimulation
    {
        internal int ActiveRepairAmount(WeaponDefinition weapon) => ResolveRepairHealAmount(GetActiveUnitOrNull(), weapon);
        internal bool NeedsFlightClearance(int direction) => GetMotor(_state.Turn.ActiveUnitId)?.NeedsLift(direction) == true;

        internal bool TryPlanFenceNode(Vector2 origin, Vector2 target, WeaponDefinition weapon, bool second, out AimState aim)
        {
            aim = default;
            var side = target.x >= origin.x ? 1f : -1f;
            var x = target.x + (second ? 1f : -1f) * side;
            if (!_terrain.Grid.TryFindSurfaceBelow(x, target.y + 0.7f, 3f, out var floor)) return false;
            var point = new Vector2(x, floor);
            var speed = Mathf.Lerp(weapon.MinPower, weapon.MaxPower, 0.55f);
            var gravity = BattleWind.FlightAcceleration(ProjectileGravity,
                LaserFenceGravityScale, _state.Wind?.Acceleration ?? 0f);
            if (BallisticsSolver.SolveLaunchVelocities(origin, point, speed, gravity, out var low, out _) == 0)
                return false;
            var muzzle = origin + low.normalized * 0.45f;
            if (BallisticsSolver.SolveLaunchVelocities(muzzle, point, speed, gravity, out low, out _) == 0)
                return false;
            aim = new AimState(origin, low, speed, true);
            return true;
        }

        internal Vector2 BombReleasePoint(Vector2 target)
        {
            const float height = 2f;
            // A dropped bomb starts at rest below the copter. The ratio of
            // horizontal drift to fall distance is independent of flight time.
            float gravity = Mathf.Abs(ProjectileGravity.y);
            float drift = gravity > .001f
                ? (_state.Wind?.Acceleration ?? 0f) * (height - BombDropOffset) / gravity : 0f;
            return target + new Vector2(-drift, height);
        }

        internal float ActiveDrillRange(WeaponDefinition weapon)
        {
            var purchases = ProgressionFor(_state.Turn.ActiveTeam).ResolveUpgradeCount(weapon.WeaponId, WeaponUpgradePath.Radius);
            return WeaponUpgradeChoiceResolver.ResolveDrillLaserRange(purchases);
        }

        internal float ActiveHookRange(WeaponDefinition weapon)
        {
            var purchases = ProgressionFor(_state.Turn.ActiveTeam).ResolveUpgradeCount(weapon.WeaponId, WeaponUpgradePath.Radius);
            return WeaponUpgradeChoiceResolver.ResolveRopeLength(purchases);
        }

        private Vector2 ChargePlacement(BattleUnitState unit, Vector2 origin, int facing)
        {
            var floor = ResolveGroundDeployPoint(origin + new Vector2(facing * C4DeployDistance, 0.08f), unit.TeamId);
            var feet = origin.y - ArchetypeFor(unit.TeamId).BodyHeight * 0.5f;
            return floor.y <= feet + 0.6f ? floor : new Vector2(origin.x + facing * 0.3f, feet + 0.06f);
        }

        internal bool PlanGroundEscape(WeaponDefinition weapon, Vector2 origin, Vector2 target, out Vector2 destination)
        {
            destination = origin;
            var actor = GetActiveUnitOrNull();
            var motor = actor == null ? null : GetMotor(actor.UnitId);
            if (motor == null || !CanAcceptMovementInput()) return false;
            var facing = target.x >= origin.x ? 1 : -1;
            var placement = ChargePlacement(actor, origin, facing);
            var modifiers = ResolveModifiersFor(actor.TeamId, weapon);
            var evolution = ResolveEvolutionFor(actor.TeamId, weapon);
            var radius = weapon.ImpactRadius * modifiers.ImpactRadiusMultiplier;
            if (weapon.WeaponId == C4WeaponId)
                radius *= evolution.C4ImpactRadiusMultiplier > 0f ? evolution.C4ImpactRadiusMultiplier : 1f;
            if (Vector2.Distance(placement, target) > radius + (weapon.WeaponId == C4WeaponId ? 0f : 1f))
                return false;
            foreach (var ally in _state.GetLivingUnits(actor.TeamId))
                if (ally != actor && Vector2.Distance(ally.Position, placement) < radius + 0.45f) return false;

            var preview = new UnitMotor(_terrain.Grid, motor.Profile, origin, _settings.FallDeathY) { EnvironmentGravity = _state.Gravity };
            var dt = _settings.SimulationTickSeconds;
            var movementFactor = ResolveManualMovementFactor(actor.UnitId);
            var ticks = Mathf.FloorToInt((C4FuseSeconds - 0.4f) / dt);
            for (var i = 0; i < ticks; i++)
            {
                var outcome = preview.Walk(-facing, dt * movementFactor);
                if (!preview.IsStable || outcome == WalkOutcome.Blocked || IsHazardousForWalker(preview.Position))
                    return false;
                if (Vector2.Distance(preview.Position, placement) > radius + 0.65f)
                {
                    destination = preview.Position;
                    return true;
                }
            }
            return false;
        }

        internal bool IsHazardousForWalker(Vector2 position, bool includeWeather = true)
        {
            if (includeWeather && (Rain != null || Meteors != null) && GetMotor(_state.Turn.ActiveUnitId) is { } motor)
            {
                var feet = position - Vector2.up * motor.Profile.HalfHeight;
                if (Rain?.Contains(feet) == true || Meteors?.Threatens(feet) == true) return true;
            }
            foreach (var mine in _activeMines)
                if (!mine.IsGuardian && !mine.IsCarried && Vector2.Distance(position, mine.Position) <= ResolveMineTriggerRange(mine))
                    return true;
            foreach (var charge in _activeCharges)
                if (Vector2.Distance(position, charge.Position) <= charge.Weapon.ImpactRadius + 0.35f) return true;
            return false;
        }

        internal bool TryFindTacticalLanding(Vector2 origin, Vector2 target, out Vector2 landing)
        {
            landing = origin;
            var actor = GetActiveUnitOrNull();
            var motor = actor == null ? null : GetMotor(actor.UnitId);
            if (motor == null) return false;
            var facing = target.x > origin.x ? 1f : -1f;
            var best = 0f;
            for (var i = 1; i <= 12; i++)
            {
                var x = origin.x + i * 0.6f * facing;
                var grid = _terrain.Grid;
                if (x <= grid.WorldMinX + 0.5f || x >= grid.WorldMaxX - 0.5f
                    || !grid.TryFindSurfaceBelow(x, Mathf.Max(origin.y, target.y) + 2f, 5f, out var y)) continue;
                var candidate = new Vector2(x, y + motor.Profile.HalfHeight + 0.002f);
                if (!motor.CanStandAt(candidate) || IsHazardousForWalker(candidate)
                    || Vector2.Distance(candidate, target) < 1.5f) continue;
                var gain = Vector2.Distance(origin, target) - Vector2.Distance(candidate, target);
                if (grid.Raycast(candidate, target, out _)) gain -= 2f;
                if (gain <= best) continue;
                best = gain;
                landing = candidate;
            }
            return best > 0.75f;
        }

        internal bool HasLocalDefense(string id, Vector2 origin)
        {
            if (id == TitaniumBarrierRules.WeaponId) return _titaniumBarrierTexture == null;
            foreach (var field in _activeForceFields)
                if (id == ForceFieldWeaponId && field.TeamId == _state.Turn.ActiveTeam
                    && Vector2.Distance(origin, field.Position) < field.Radius) return true;
            foreach (var grounder in _activeGrounders)
                if (id == GrounderWeaponId && grounder.TeamId == _state.Turn.ActiveTeam
                    && Vector2.Distance(origin, grounder.Position) < grounder.DetectionRadius) return true;
            foreach (var mine in _activeMines)
                if (id == GuardianDroneWeaponId && mine.IsGuardian && mine.TeamId == _state.Turn.ActiveTeam
                    && Vector2.Distance(origin, mine.Position) < ResolveMineTriggerRange(mine)) return true;
            return false;
        }

        internal bool TryFindCarrierPayload(Vector2 origin, out Vector2 point)
        {
            var distance = float.PositiveInfinity;
            point = origin;
            foreach (var mine in _activeMines)
            {
                var candidate = Vector2.Distance(mine.Position, origin);
                if (mine.Triggered || mine.IsSpider || mine.IsCarried || candidate >= distance) continue;
                point = mine.Position;
                distance = candidate;
            }
            foreach (var node in _activeLaserFenceNodes)
            {
                var candidate = Vector2.Distance(node.Position, origin);
                if (node.IsCarried || candidate >= distance) continue;
                point = node.Position;
                distance = candidate;
            }
            foreach (var pickup in _carryablePickups)
            {
                var candidate = Vector2.Distance(pickup.Position, origin);
                if (pickup.IsCarried || candidate >= distance) continue;
                point = pickup.Position;
                distance = candidate;
            }
            return !float.IsPositiveInfinity(distance);
        }
    }
}
