using System.Collections.Generic;
using Game.Gameplay.Battle.AI.Ballistics;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Weapons;
using UnityEngine;

namespace Game.Gameplay.Battle.AI
{
    // Instant actions, placed devices and piloted weapons each resolve through different simulation commands.
    // Give them meaningful targets before comparing them to an ordinary ballistic shot.
    internal sealed class BotWeaponTactics : IBotShotPlanner
    {
        private readonly BattleSimulation _world;
        private readonly BotProfile _profile;
        private readonly IBotShotPlanner _ballistics;

        internal static bool UsesProjectilePositionSearch(WeaponDefinition weapon) =>
            weapon.WeaponId is not ("weapon.mine" or "weapon.spider-mine" or "weapon.guardian-drone"
                or "weapon.sky-hook" or "weapon.virus" or "weapon.bomber" or "weapon.self-destruct")
            && weapon.Role is WeaponRole.ArcingExplosive or WeaponRole.DirectProjectile;

        internal BotWeaponTactics(BattleSimulation world, BotProfile profile, IBotShotPlanner ballistics)
        {
            _world = world;
            _profile = profile;
            _ballistics = ballistics;
        }

        public BotShotPlan? PlanShot(in BotShotContext context)
        {
            var actor = _world.State.GetUnit(_world.State.Turn.ActiveUnitId);
            var weapon = context.Weapon;
            if (actor == null || weapon == null) return null;
            var origin = context.Origin;
            var target = context.AimTarget;
            foreach (var body in context.Bodies)
                if (body.IsTarget) { target = body.Position; break; }
            var distance = Vector2.Distance(origin, target);
            var grid = _world.Terrain.Grid;
            var blocked = grid.Raycast(origin, target, out var wall);
            var id = weapon.WeaponId;
            var aim = new AimState(origin, (context.AimTarget - origin).normalized, weapon.MaxPower, true);
            var accurate = new AimState(origin, (target - origin).normalized, weapon.MaxPower, true);
            float value;
            switch (id)
            {
                case "weapon.bur":
                    var reach = _world.ActiveDrillRange(weapon);
                    if (FriendlyInLine(origin, origin + accurate.Direction * reach, context.Bodies)) return null;
                    value = distance <= reach ? weapon.Damage : blocked && Vector2.Distance(origin, wall) < reach - 0.3f ? 7f : 0f;
                    break;
                case "weapon.plasma-sword":
                    value = distance <= Mathf.Max(1.75f, weapon.ImpactRadius * 1.75f) ? weapon.Damage : 0f;
                    break;
                case "weapon.fire-gun":
                    value = !blocked && distance <= BattleSimulation.FireStreamRange ? weapon.Damage : 0f;
                    break;
                case "weapon.c4":
                case "weapon.mine":
                case "weapon.spider-mine":
                    if (!_profile.MovementEnabled || !_world.PlanGroundEscape(weapon, origin, target, out var escape)) return null;
                    return new BotShotPlan(accurate, id, weapon.Damage * (id == "weapon.c4" ? 1f : 0.65f), escape);
                case "weapon.heal":
                    value = Mathf.Min(actor.MaxHealth - actor.Health, _world.ActiveRepairAmount(weapon));
                    if (actor.Health < actor.MaxHealth * 0.45f) value *= 2f;
                    break;
                case "weapon.titanium-barrier":
                    if (blocked || distance < 2.5f || _world.HasLocalDefense(id, origin)) return null;
                    var x = origin.x + Mathf.Sign(target.x - origin.x) * 1.65f;
                    if (!grid.TryFindSurfaceBelow(x, origin.y + 1f, 3f, out var floor)) return null;
                    var center = new Vector2(x, floor + _world.TitaniumBarrierBaseSize.x * 0.5f + 0.06f);
                    return new BotShotPlan(new AimState(center, Vector2.up, 1f, true), id,
                        Mathf.Lerp(12f, 65f, 1f - (float)actor.Health / actor.MaxHealth));
                case "weapon.force-field":
                case "weapon.grounder":
                    value = !blocked && distance > 2f && !_world.HasLocalDefense(id, origin)
                        ? Mathf.Lerp(14f, 68f, 1f - (float)actor.Health / actor.MaxHealth) : 0f;
                    break;
                case "weapon.guardian-drone":
                    value = distance < 4.7f && !blocked && !_world.HasLocalDefense(id, origin) ? 32f : 0f;
                    break;
                case "weapon.virus":
                case "weapon.repair-jammer":
                    value = distance < 2.8f && !blocked ? (id == "weapon.virus" ? 44f : 19f) : 0f;
                    break;
                case "weapon.electric-harpoon":
                    value = !blocked && distance < _world.ActiveHookRange(weapon)
                        && !FriendlyInLine(origin, target, context.Bodies) ? weapon.Damage : 0f;
                    break;
                case "weapon.sky-hook":
                    value = Mathf.Abs(origin.x - target.x) < 0.5f && target.y > origin.y + 2f && _profile.MovementEnabled
                        ? weapon.Damage : 0f;
                    break;
                case "weapon.orbital-rocket":
                case "weapon.nuclear-charge":
                    value = !grid.Raycast(target + Vector2.up * 0.6f, new Vector2(target.x, grid.WorldMaxY), out _)
                        && SafeBlast(origin, target, weapon.ImpactRadius, context.Bodies) ? weapon.Damage * 0.76f : 0f;
                    break;
                case "weapon.self-destruct":
                    var survivors = 0;
                    foreach (var ally in _world.State.GetLivingUnits(actor.TeamId))
                        if (ally != actor && Vector2.Distance(origin, ally.Position) > weapon.ImpactRadius + 1f) survivors++;
                    value = survivors > 0 && actor.Health < weapon.Damage / 3f && distance < weapon.ImpactRadius * 0.7f
                        && SafeBlast(origin, origin, weapon.ImpactRadius, context.Bodies, false) ? weapon.Damage : 0f;
                    break;
                case "weapon.turn-transfer":
                    value = 0f;
                    foreach (var ally in _world.State.GetLivingUnits(actor.TeamId))
                        if (ally != actor && Vector2.Distance(ally.Position, target) + 1f < distance
                            && !grid.Raycast(ally.Position, target, out _)) value = 19f;
                    break;
                case "weapon.bomber":
                    value = distance > weapon.ImpactRadius + 1.5f && !grid.Raycast(target, target + Vector2.up * 2f, out _)
                        && SafeBlast(origin, target, weapon.ImpactRadius, context.Bodies) ? 42f : 0f;
                    break;
                case "weapon.ufo-carrier":
                    value = _world.TryFindCarrierPayload(origin, out _) && distance > 3f ? 28f : 0f;
                    break;
                case "weapon.rope":
                    return null;
                case "weapon.boost":
                case "weapon.teleport":
                case "weapon.swap-jump":
                    if (!_profile.JumpEnabled || !blocked || distance < 3f) return null;
                    if (!_world.TryFindTacticalLanding(origin, target, out var landing)) return null;
                    if (id == "weapon.boost")
                    {
                        if (Vector2.Distance(origin, landing) > _world.ActiveHookRange(weapon) * 1.5f) return null;
                        var anchor = Vector2.Lerp(origin, landing, 0.35f) + Vector2.up * _world.ActiveHookRange(weapon);
                        var traverseAim = new AimState(origin, (anchor - origin).normalized, weapon.MaxPower, true);
                        return new BotShotPlan(traverseAim, id, 25f, landing);
                    }
                    var landingContext = new BotShotContext(origin, landing, weapon, context.AimSettings, context.Bodies);
                    var sphere = _ballistics.PlanShot(landingContext);
                    return sphere.HasValue ? new BotShotPlan(sphere.Value.Aim, id, 26f, landing) : null;
                case "weapon.laser-fence":
                    if (!_profile.MovementEnabled || distance > BattleSimulation.LaserFenceLinkRange + 1f
                        || !SafeBlast(origin, target, 1f, context.Bodies)) return null;
                    return _world.TryPlanFenceNode(origin, target, weapon, false, out var first)
                        ? new BotShotPlan(first, id, 24f, target) : null;
                default:
                    // The rest of the inventory consists of projectile attacks. The probe owns landing and bounce scoring.
                    var shot = _ballistics.PlanShot(context);
                    if (!shot.HasValue)
                    {
                        // A low-skill straight shot may honestly miss its intended target. Preserve it
                        // when both the true and scattered firing lanes are clear of hazards.
                        if (_profile.MovementEnabled || weapon.Role != WeaponRole.DirectProjectile || blocked
                            || grid.Raycast(origin, context.AimTarget, out _)
                            || !SafeBlast(origin, target, weapon.ImpactRadius, context.Bodies)
                            || FriendlyInLine(origin, context.AimTarget, context.Bodies)) return null;
                        return new BotShotPlan(aim, id, weapon.Damage * 0.38f);
                    }
                    var quality = Mathf.Clamp01(shot.Value.Score);
                    // The legacy easy planner is an unscored aim source supplied by older callers.
                    if (quality <= 0f && _ballistics is HeuristicShotPlanner) quality = blocked ? 0f : 0.5f;
                    else if (_ballistics is not BallisticShotPlanner && shot.Value.Score < 0f)
                        quality = 1f / (1f - shot.Value.Score);
                    var close = id == "weapon.ion-shotgun" && distance < 4f ? 1.4f : 1f;
                    value = quality * weapon.Damage * close;
                    return value > 0f ? new BotShotPlan(shot.Value.Aim, id, value) : null;
            }
            return value > 0f ? new BotShotPlan(accurate, id, value) : null;
        }

        private static bool FriendlyInLine(Vector2 from, Vector2 to, IReadOnlyList<TrajectoryUnitBody> bodies)
        {
            var segment = to - from;
            foreach (var body in bodies)
            {
                if (!body.IsAlly) continue;
                var t = Mathf.Clamp01(Vector2.Dot(body.Position - from, segment) / Mathf.Max(0.001f, segment.sqrMagnitude));
                if (Vector2.Distance(body.Position, from + segment * t) <= body.HalfWidth + 0.2f) return true;
            }
            return false;
        }

        private static bool SafeBlast(Vector2 origin, Vector2 point, float radius, IReadOnlyList<TrajectoryUnitBody> bodies, bool includeOwner = true)
        {
            if (includeOwner && Vector2.Distance(origin, point) <= radius + 0.3f) return false;
            foreach (var body in bodies)
                if (body.IsAlly && Vector2.Distance(body.Position, point) <= radius + body.HalfWidth) return false;
            return true;
        }
    }
}
