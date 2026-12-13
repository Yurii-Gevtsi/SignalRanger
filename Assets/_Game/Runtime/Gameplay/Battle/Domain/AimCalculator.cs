using UnityEngine;

namespace Game.Gameplay.Battle.Domain
{
    public static class AimCalculator
    {
        // Below this pull length the direction is unreadable noise; the current
        // aim direction is held instead.
        private const float MinReadablePullDistance = 0.05f;
        // Gesture distances are fractions of the shorter screen edge.
        private const float FullPowerDrag = 0.42f;
        private const float FineSteeringRadius = 0.16f;
        private const float FineDrag = 0.045f;
        private const float DirectEngageRadius = 0.032f;

        public static Vector2 ReadDirectDrag(Vector2 pointer, Vector2 previousPointer, ref Vector2 anchor,
            ref float orbitRadius, float viewportShortSide)
        {
            var shortSide = Mathf.Max(1f, viewportShortSide);
            var offset = pointer - anchor;
            var step = pointer - previousPointer;
            var previousOffset = previousPointer - anchor;
            var outward = Vector2.Dot(step, previousOffset);
            var sideways = Mathf.Abs(step.x * previousOffset.y - step.y * previousOffset.x);
            // The first sweep establishes the player's own lever length. Shortening a long
            // lever during the initial pull would magnify every subsequent angle change.
            if (orbitRadius == 0f && sideways > Mathf.Abs(outward)
                && previousOffset.magnitude >= DirectEngageRadius * shortSide)
                orbitRadius = previousOffset.magnitude;
            if (orbitRadius > 0f && offset.sqrMagnitude > orbitRadius * orbitRadius && Vector2.Dot(step, offset) > sideways)
            {
                offset = offset.normalized * orbitRadius;
                anchor = pointer - offset;
            }
            return offset / shortSide;
        }

        public static AimState TrackScreenDrag(Vector2 origin, Vector2 dragFraction, AimSettings settings,
            AimState previous, bool continuing, bool straightShot, float deltaTime, Vector2 pointerStep = default)
        {
            var radius = dragFraction.magnitude;
            var pull = dragFraction * (settings.MaxInputDistance / FullPowerDrag);

            var target = continuing
                ? ContinueFromPull(origin, pull, settings, previous)
                : CalculateFromPull(origin, pull, settings);
            if (!target.HasInput) return target;
            var power = straightShot ? settings.MaxPower : target.Power;
            if (!previous.HasInput) return new AimState(origin, target.Direction, power, true);

            var response = 1f - Mathf.Exp(-28f * deltaTime);
            var from = Mathf.Atan2(previous.Direction.y, previous.Direction.x) * Mathf.Rad2Deg;
            var to = Mathf.Atan2(target.Direction.y, target.Direction.x) * Mathf.Rad2Deg;
            var turn = Mathf.DeltaAngle(from, to) * response;
            if (continuing && radius < FineSteeringRadius)
            {
                // Only the sideways part of a short stroke steers. Pulling straight back
                // changes power, and a resting finger cannot accumulate angle over time.
                var radial = (dragFraction - 0.5f * pointerStep).normalized;
                var sideways = radial.x * pointerStep.y - radial.y * pointerStep.x;
                var fineTurn = sideways * Mathf.Rad2Deg / FineSteeringRadius;
                var blend = Mathf.InverseLerp(FineDrag, FineSteeringRadius, radius);
                turn = Mathf.Lerp(fineTurn, turn, Mathf.SmoothStep(0f, 1f, blend));
            }
            var angle = (from + turn) * Mathf.Deg2Rad;
            if (!straightShot) power = Mathf.Lerp(previous.Power, target.Power, response);
            return new AimState(origin, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), power, true);
        }

        /// <summary>
        /// Slingshot aiming: the player presses anywhere comfortable and pulls.
        /// The shot launches opposite the pull (like drawing a bow), and power
        /// scales with how far the pull is dragged across
        /// [MinInputDistance, MaxInputDistance]. The pull is measured from the
        /// press anchor, not from <paramref name="origin"/>, so the finger can
        /// rest anywhere on screen while the arc is drawn from the firing unit.
        /// </summary>
        public static AimState CalculateFromPull(Vector2 origin, Vector2 pull, AimSettings settings)
        {
            var distance = pull.magnitude;
            if (distance < settings.MinInputDistance)
            {
                return new AimState(origin, settings.FallbackDirection, settings.MinPower, false);
            }

            var t = Mathf.InverseLerp(settings.MinInputDistance, settings.MaxInputDistance, distance);
            var power = Mathf.Lerp(settings.MinPower, settings.MaxPower, t);
            var launchDirection = -pull;
            return new AimState(origin, launchDirection, power, true);
        }

        /// <summary>
        /// Continues an aim already established earlier in the same drag. The
        /// dead zone only guards the *start* of a pull; once the player is
        /// aiming, sweeping the finger back near the anchor (e.g. across the
        /// firing unit) must keep the aim live and tracking — power simply
        /// rests at MinPower while the pull is short. Pulls too short to read
        /// a direction from keep the current direction.
        /// </summary>
        public static AimState ContinueFromPull(Vector2 origin, Vector2 pull, AimSettings settings, AimState current)
        {
            var distance = pull.magnitude;
            if (distance < MinReadablePullDistance)
            {
                return new AimState(origin, current.Direction, settings.MinPower, true);
            }

            var t = Mathf.InverseLerp(settings.MinInputDistance, settings.MaxInputDistance, distance);
            var power = Mathf.Lerp(settings.MinPower, settings.MaxPower, t);
            return new AimState(origin, -pull, power, true);
        }
    }
}
