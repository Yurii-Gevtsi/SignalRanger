using Game.Gameplay.Battle.AI.Ballistics;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Weapons;
using UnityEngine;

namespace Game.Gameplay.Battle.AI
{
    /// <summary>
    /// Medium/hard shot planning: sample launch powers, solve the flat and
    /// lofted arc for each with <see cref="BallisticsSolver"/>, forward-simulate
    /// every candidate through <see cref="TrajectoryProbe"/> and score it. The
    /// arc is rounded to the aim step the player is limited to, and the winner is
    /// probed with the exact direction that will fire, so the plan can never
    /// surprise the simulation. Obstacles are respected because a blocked arc
    /// simply scores low on clear-path and never wins against one that reaches.
    /// </summary>
    public sealed class BallisticShotPlanner : IBotShotPlanner
    {
        // Must match ProjectileWeaponEffect.MuzzleOffset so the probe launches
        // from exactly where the real projectile spawns.
        private const float MuzzleOffset = 0.45f;

        // Scoring weights. Tunable; kept here (not in BotProfile) until difficulty
        // needs to differentiate them.
        private const float HitWeight = 1f;
        private const float ClearPathWeight = 0.35f;
        private const float AngleWeight = 0.1f;
        private const float SelfRiskWeight = 0.8f;

        private readonly TrajectoryProbe _probe;
        private readonly BotProfile _profile;
        private readonly IBotRandom _random;
        private readonly float _gravityMagnitudePerScale;

        public BallisticShotPlanner(TrajectoryProbe probe, BotProfile profile, IBotRandom random, Vector2 gravityBase)
        {
            _probe = probe;
            _profile = profile;
            _random = random;
            _gravityMagnitudePerScale = Mathf.Abs(gravityBase.y);
        }

        public BotShotPlan? PlanShot(in BotShotContext context)
        {
            var weapon = context.Weapon;
            if (weapon == null)
            {
                return null;
            }

            var acceleration = BattleWind.FlightAcceleration(Vector2.down * (_gravityMagnitudePerScale * _probe.GravityFactor),
                weapon.GravityScale, _probe.WindFor(weapon));
            var minPower = context.AimSettings.MinPower;
            var maxPower = context.AimSettings.MaxPower;
            var steps = Mathf.Approximately(minPower, maxPower) ? 1 : _profile.PowerSteps;

            BotShotPlan? best = null;
            var bestScore = float.NegativeInfinity;

            for (var i = 0; i < steps; i++)
            {
                var t = steps == 1 ? 1f : i / (float)(steps - 1);
                var speed = Mathf.Lerp(minPower, maxPower, t);

                var solutions = BallisticsSolver.SolveLaunchVelocities(
                    context.Origin, context.AimTarget, speed, acceleration, out var low, out var high);
                if (solutions == 0)
                {
                    continue;
                }

                EvaluateArc(context, weapon, speed, acceleration, low, ref best, ref bestScore);
                if (solutions == 2)
                {
                    EvaluateArc(context, weapon, speed, acceleration, high, ref best, ref bestScore);
                }
            }

            // Solving an arc to the enemy's centre assumes impact detonation. Fuse grenades can
            // roll or bounce through that point. Search short/long landing arcs against the same endpoint score.
            if (weapon.WeaponId is "weapon.granata" or "weapon.cryo-grenade" && (best?.Score ?? 0f) < 0.9f)
            {
                var facing = context.AimTarget.x >= context.Origin.x ? 1f : -1f;
                for (var i = 0; i < steps; i++)
                {
                    var power = Mathf.Lerp(minPower, maxPower, i / (float)Mathf.Max(1, steps - 1));
                    for (var degrees = 12; degrees <= 84; degrees += 12)
                    {
                        var angle = degrees * Mathf.Deg2Rad;
                        var velocity = new Vector2(facing * Mathf.Cos(angle), Mathf.Sin(angle)) * power;
                        EvaluateArc(context, weapon, power, acceleration, velocity, ref best, ref bestScore, false);
                    }
                }
            }
            return best;
        }

        private void EvaluateArc(
            in BotShotContext context,
            WeaponDefinition weapon,
            float speed,
            Vector2 acceleration,
            Vector2 arcVelocity,
            ref BotShotPlan? best,
            ref float bestScore,
            bool refine = true)
        {
            if (arcVelocity.sqrMagnitude < 1e-6f)
            {
                return;
            }

            // Refine once from the muzzle point so the offset does not bias the aim.
            var approxDirection = arcVelocity.normalized;
            var muzzle = context.Origin + approxDirection * MuzzleOffset;
            var direction = approxDirection;
            var refinedCount = BallisticsSolver.SolveLaunchVelocities(
                muzzle, context.AimTarget, speed, acceleration, out var refinedLow, out var refinedHigh);
            if (refine && refinedCount > 0)
            {
                direction = ClosestDirection(approxDirection, refinedLow, refinedHigh, refinedCount);
            }

            // Round to the aim step the player is limited to; charge the rounding as a penalty.
            var angle = Mathf.Atan2(direction.y, direction.x);
            var step = _profile.AngleStepDegrees * Mathf.Deg2Rad;
            var roundedAngle = Mathf.Round(angle / step) * step;
            var anglePenalty = Mathf.Clamp01(Mathf.Abs(roundedAngle - angle) / step);
            var firedDirection = new Vector2(Mathf.Cos(roundedAngle), Mathf.Sin(roundedAngle));

            var firedMuzzle = context.Origin + firedDirection * MuzzleOffset;
            var report = _probe.Simulate(
                firedMuzzle,
                firedDirection * speed,
                weapon.GravityScale,
                weapon.ProjectileRadius,
                weapon.TimeoutSeconds,
                new TrajectoryObstacles(context.Bodies, context.AimTarget),
                weapon);

            // Never fire on a friendly: a direct ally hit disqualifies the arc
            // outright. Graded ally-splash risk (distance along the trajectory)
            // only matters once team battles exist and can be added to Score then.
            if (report.EndedOnAllyUnit || report.EndKind == TrajectoryEndKind.OutOfWorld
                || Vector2.Distance(report.EndPoint, context.Origin) < weapon.ImpactRadius + 0.2f)
            {
                return;
            }
            foreach (var body in context.Bodies)
            {
                if (body.IsAlly && Vector2.Distance(body.Position, report.EndPoint) < weapon.ImpactRadius + body.HalfWidth)
                    return;
            }
            if (!report.EndedOnTargetUnit && report.DistanceToTarget > weapon.ImpactRadius * 1.7f)
            {
                return;
            }

            var score = Score(report, anglePenalty, weapon, context.Origin);
            if (_profile.JumpEnabled && report.DistanceToTarget < weapon.ImpactRadius &&
                _probe.CanPushOverEdge(report.EndPoint, context.AimTarget))
                score += .2f;
            score *= 1f + _random.NextFloat() * _profile.ScoreJitter;

            if (score <= bestScore)
            {
                return;
            }

            bestScore = score;
            best = new BotShotPlan(new AimState(context.Origin, firedDirection, speed, true), weapon.WeaponId, score);
        }

        private static Vector2 ClosestDirection(Vector2 reference, Vector2 low, Vector2 high, int count)
        {
            var lowDir = low.normalized;
            if (count < 2)
            {
                return lowDir;
            }

            var highDir = high.normalized;
            return Vector2.Dot(lowDir, reference) >= Vector2.Dot(highDir, reference) ? lowDir : highDir;
        }

        private static float Score(TrajectoryReport report, float anglePenalty, WeaponDefinition weapon, Vector2 origin)
        {
            var impactRadius = weapon.ImpactRadius;
            var hit = Mathf.Clamp01(1f - report.DistanceToTarget / (2f * impactRadius));
            var selfDistance = Vector2.Distance(report.EndPoint, origin);
            var selfRisk = Mathf.Clamp01(1f - selfDistance / impactRadius);

            return HitWeight * hit
                + ClearPathWeight * report.ClearPathRatio
                - AngleWeight * anglePenalty
                - SelfRiskWeight * selfRisk;
        }
    }
}
