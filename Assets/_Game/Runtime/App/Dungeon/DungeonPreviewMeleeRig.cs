using Game.Core;
using UnityEngine;

namespace Game.App.Dungeon
{
    internal sealed class DungeonPreviewMeleeRig : DungeonPreviewArmedRig
    {
        internal const float ContactTime = 0.56f;
        internal const float Duration = 1.04f;

        // Absolute headings in the left-facing artwork plane. Each skin supplies only its
        // joint locations and the direction in which its unrotated blade was drawn.
        private static readonly float[] Times = { 0f, 0.16f, 0.34f, 0.40f, ContactTime, 0.70f, 0.85f, Duration };
        private static readonly AnimationCurve UpperHeading = Curve(-115f, -166f, -232f, -232f, -153f, -95f, -106f, -115f);
        private static readonly AnimationCurve ElbowFlex = Curve(30f, 42f, 29f, 31f, 33f, 23f, 26f, 30f);
        private static readonly AnimationCurve WristFlex = Curve(-10f, -14f, -12f, -12f, 18f, 24f, 8f, -10f);
        private const float BladeToHandAngle = -48f;

        private const float CutStart = 0.425f, CutEnd = 0.68f;
        private readonly BladeWake _wake;
        private readonly Vector2 _bladeEdge;
        public DungeonPreviewMeleeRig(Transform artwork, string resourceStem, float pixelsPerUnit)
            : base(artwork, resourceStem, pixelsPerUnit)
        {
            var tip = Vector2.zero;
            foreach (var point in WeaponOutline)
                if (point.sqrMagnitude > tip.sqrMagnitude)
                    tip = point;
            _bladeEdge = tip * 0.90f;
            _wake = new BladeWake(artwork, Weapon);
            Sample(0f);
        }

        public override void Sample(float time)
        {
            var grip = SampleGrip(time, true, out var angle);
            Place(Weapon.transform, grip, angle, PixelsPerUnit);
            _wake.Draw(time, CutStart, CutEnd, _bladeEdge.magnitude, this, static (rig, t) =>
            {
                var oldGrip = rig.SampleGrip(t, false, out var oldAngle);
                return oldGrip / rig.PixelsPerUnit + Rotate(rig._bladeEdge, oldAngle);
            });
        }

        public void HideWake() => _wake.Hide();

        private Vector2 SampleGrip(float time, bool poseArm, out float bladeAngle)
        {
            var upper = UpperHeading.Evaluate(time);
            var lower = upper - ElbowFlex.Evaluate(time);
            var wrist = WristFlex.Evaluate(time);
            bladeAngle = lower + wrist + BladeToHandAngle - BladeHeading;
            return Grip(upper, lower, wrist, poseArm);
        }

        private static AnimationCurve Curve(params float[] values)
        {
            var keys = new Keyframe[Times.Length];
            for (var i = 0; i < Times.Length; i++)
            {
                var slope = 0f;
                if (i > 0 && i < Times.Length - 1)
                {
                    var incoming = (values[i] - values[i - 1]) / (Times[i] - Times[i - 1]);
                    var outgoing = (values[i + 1] - values[i]) / (Times[i + 1] - Times[i]);
                    if (incoming * outgoing > 0f)
                        slope = 2f * incoming * outgoing / (incoming + outgoing);
                }
                keys[i] = new Keyframe(Times[i], values[i], slope, slope);
            }
            return new AnimationCurve(keys);
        }

    }
}
