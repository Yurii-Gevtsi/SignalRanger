using Game.Gameplay.Battle.Domain;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode.Gameplay
{
    public sealed class AimCalculatorTests
    {
        [TestCase(30, false)]
        [TestCase(60, false)]
        [TestCase(120, false)]
        [TestCase(30, true)]
        [TestCase(60, true)]
        [TestCase(120, true)]
        public void ShortStrokesMakeFineCorrectionsAndRadialRetractionKeepsBearing(int fps, bool direct)
        {
            var settings = new AimSettings(1.6f, 18f, 6.8f, 0.5f, Vector2.right);
            var pull = Vector2.down * 0.42f;
            var aim = AimCalculator.TrackScreenDrag(Vector2.zero, pull, settings, default, false, direct, 1f / fps);
            Assert.That(aim.Power, Is.EqualTo(settings.MaxPower).Within(0.001f));

            void Move(Vector2 next)
            {
                aim = AimCalculator.TrackScreenDrag(Vector2.zero, next, settings, aim, true, direct,
                    1f / fps, next - pull);
                pull = next;
            }

            var nearCenter = Vector2.down * 0.009f;
            Move(nearCenter);
            for (var i = 1; i <= fps; i++)
                Move(nearCenter + Vector2.right * (0.009f * i / fps));
            var correction = Vector2.SignedAngle(Vector2.up, aim.Direction);
            Assert.That(correction, Is.InRange(1f, 4f));
            Assert.That(aim.Power, Is.EqualTo(direct ? settings.MaxPower : settings.MinPower).Within(0.001f));

            var held = aim.Direction;
            for (var i = 0; i < fps; i++) Move(pull);
            Assert.That(Vector2.Distance(held, aim.Direction), Is.LessThan(0.0001f));
            Move(Vector2.zero);
            Assert.That(Vector2.Distance(held, aim.Direction), Is.LessThan(0.0001f));

            for (var i = 0; i < fps; i++) Move(Vector2.right * 0.42f);
            Assert.That(Vector2.Angle(Vector2.left, aim.Direction), Is.LessThan(0.1f));
            Assert.That(aim.Power, Is.EqualTo(settings.MaxPower).Within(0.001f));
        }

        [TestCase(38f)]
        [TestCase(115f)]
        public void DirectDrag_CirclesTurnFullyOnEitherSideOfOneHeldGesture(float radius)
        {
            const float shortSide = 1000f;
            var right = new Vector2(1200f, 500f);
            var left = new Vector2(400f, 500f);
            var anchor = right;
            var pointer = right;
            float orbitRadius = 0f;

            Vector2 Move(Vector2 next)
            {
                var drag = AimCalculator.ReadDirectDrag(next, pointer, ref anchor, ref orbitRadius, shortSide);
                pointer = next;
                return drag;
            }

            float Turn(Vector2 center, int sign)
            {
                var bearing = Move(center + Vector2.left * radius);
                var total = 0f;
                for (int i = 1; i <= 90; i++)
                {
                    var angle = (180f + sign * i * 4f) * Mathf.Deg2Rad;
                    var next = Move(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                    total += Vector2.SignedAngle(bearing, next);
                    bearing = next;
                }
                return total;
            }

            Assert.That(Turn(right, -1), Is.EqualTo(-360f).Within(3f));
            Assert.That(Turn(left, 1), Is.EqualTo(360f).Within(3f));
            var stopped = Move(pointer);
            Assert.That(Move(pointer), Is.EqualTo(stopped));
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void StraightDrag_MirrorsPullAndTurnsAtTheBallisticRate(int fps)
        {
            var settings = AimSettings.Default;
            var stepTime = 1f / fps;
            var left = Vector2.left * 0.25f;
            var down = Vector2.down * 0.25f;
            var direct = AimCalculator.TrackScreenDrag(Vector2.zero, left, settings, default, false, true, stepTime);
            var arc = AimCalculator.TrackScreenDrag(Vector2.zero, left, settings, default, false, false, stepTime);
            Assert.That(direct.Direction, Is.EqualTo(Vector2.right));
            for (var frame = 0; frame < fps / 2; frame++)
            {
                var step = frame == 0 ? down - left : Vector2.zero;
                direct = AimCalculator.TrackScreenDrag(Vector2.zero, down, settings, direct, true, true, stepTime, step);
                arc = AimCalculator.TrackScreenDrag(Vector2.zero, down, settings, arc, true, false, stepTime, step);
                Assert.That(Vector2.Distance(arc.Direction, direct.Direction), Is.LessThan(0.0001f));
                if (frame == 0)
                    Assert.That(Vector2.SignedAngle(Vector2.right, direct.Direction), Is.InRange(1f, 89f));
            }
            Assert.That(Vector2.Angle(Vector2.up, direct.Direction), Is.LessThan(0.1f));
            Assert.That(direct.Power, Is.EqualTo(settings.MaxPower));
            Assert.That(arc.Power, Is.LessThan(direct.Power));
        }

        [TestCase(90f)]
        [TestCase(260f)]
        [TestCase(550f)]
        public void DirectDrag_UsesThePlayersSweepRadiusBeforeAndAfterTranslation(float radius)
        {
            const float shortSide = 1000f;
            var center = new Vector2(350f, 400f);
            var anchor = center;
            var pointer = anchor;
            var settings = new AimSettings(12f, 12f, 6.8f, .5f, Vector2.right);
            var aim = default(AimState);
            float orbit = 0f;
            void Move(Vector2 destination)
            {
                var step = (destination - pointer) / shortSide;
                var drag = AimCalculator.ReadDirectDrag(destination, pointer, ref anchor, ref orbit, shortSide);
                aim = AimCalculator.TrackScreenDrag(Vector2.zero, drag, settings, aim, aim.HasInput, true, 1f / 60f, step);
                pointer = destination;
            }
            for (int sweep = 0; sweep < 2; sweep++)
            {
                foreach (float degrees in new[] { 0f, 1f, 15f, 16f, 0f })
                {
                    float radians = degrees * Mathf.Deg2Rad;
                    var destination = center + radius * new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
                    for (int frame = 0; frame < 90; frame++) Move(destination);
                    Assert.That(Vector2.SignedAngle(Vector2.left, aim.Direction), Is.EqualTo(degrees).Within(.02f));
                }
                center.x += 600f;
            }
        }

        [Test]
        public void CalculateFromPull_ReturnsFallback_WhenPullTooShort()
        {
            var settings = new AimSettings(5f, 15f, 2f, 1f, Vector2.up);

            var aim = AimCalculator.CalculateFromPull(Vector2.zero, new Vector2(0.1f, 0.1f), settings);

            Assert.IsFalse(aim.HasInput);
            Assert.AreEqual(Vector2.up, aim.Direction);
            Assert.AreEqual(5f, aim.Power);
        }

        [Test]
        public void CalculateFromPull_LaunchesOppositeToPull()
        {
            // Pull down-left => the shot launches up-right, like a slingshot.
            var aim = AimCalculator.CalculateFromPull(Vector2.zero, new Vector2(-3f, -4f), AimSettings.Default);

            Assert.IsTrue(aim.HasInput);
            Assert.That(Vector2.Distance(new Vector2(0.6f, 0.8f), aim.Direction), Is.LessThan(0.001f));
        }

        [Test]
        public void CalculateFromPull_ScalesPowerWithPullLength()
        {
            // minInput 0, maxInput 10, power range 0..10 => power equals pull distance.
            var settings = new AimSettings(0f, 10f, 10f, 0f, Vector2.right);

            var aim = AimCalculator.CalculateFromPull(Vector2.zero, new Vector2(0f, -5f), settings);

            Assert.That(aim.Power, Is.EqualTo(5f).Within(0.001f));
        }

        [Test]
        public void CalculateFromPull_ClampsPowerAtMaxInputDistance()
        {
            var settings = new AimSettings(5f, 10f, 10f, 0.1f, Vector2.right);

            var aim = AimCalculator.CalculateFromPull(Vector2.zero, new Vector2(-100f, 0f), settings);

            Assert.AreEqual(10f, aim.Power);
        }

        [Test]
        public void ContinueFromPull_InsideDeadZone_StaysLiveAtMinPower()
        {
            // Mid-drag the dead zone must not freeze the aim: direction keeps
            // tracking the pull, power rests at the minimum.
            var settings = new AimSettings(5f, 15f, 10f, 2f, Vector2.right);
            var current = new AimState(Vector2.zero, Vector2.up, 10f, true);

            var aim = AimCalculator.ContinueFromPull(Vector2.zero, new Vector2(-1f, 0f), settings, current);

            Assert.IsTrue(aim.HasInput);
            Assert.AreEqual(5f, aim.Power);
            Assert.That(Vector2.Distance(Vector2.right, aim.Direction), Is.LessThan(0.001f));
        }

        [Test]
        public void ContinueFromPull_NearZeroPull_KeepsCurrentDirection()
        {
            var settings = new AimSettings(5f, 15f, 10f, 2f, Vector2.right);
            var current = new AimState(Vector2.zero, Vector2.up, 10f, true);

            var aim = AimCalculator.ContinueFromPull(Vector2.zero, new Vector2(0.01f, 0f), settings, current);

            Assert.IsTrue(aim.HasInput);
            Assert.AreEqual(Vector2.up, aim.Direction);
            Assert.AreEqual(5f, aim.Power);
        }

        [Test]
        public void ContinueFromPull_PastDeadZone_MatchesCalculateFromPull()
        {
            var settings = new AimSettings(0f, 10f, 10f, 0f, Vector2.right);
            var pull = new Vector2(0f, -5f);
            var current = new AimState(Vector2.zero, Vector2.up, 3f, true);

            var continued = AimCalculator.ContinueFromPull(Vector2.zero, pull, settings, current);
            var fresh = AimCalculator.CalculateFromPull(Vector2.zero, pull, settings);

            Assert.AreEqual(fresh.Direction, continued.Direction);
            Assert.That(continued.Power, Is.EqualTo(fresh.Power).Within(0.001f));
        }

        [Test]
        public void CalculateFromPull_KeepsOrigin_AndProjectsTargetAlongLaunch()
        {
            // The pull is independent of the origin, so the arc still starts at the
            // firing unit while the finger rests wherever the press began.
            var settings = new AimSettings(0f, 10f, 10f, 0f, Vector2.right);
            var origin = new Vector2(2f, 1f);

            var aim = AimCalculator.CalculateFromPull(origin, new Vector2(-3f, 0f), settings);

            Assert.AreEqual(origin, aim.Origin);
            Assert.That(Vector2.Distance(new Vector2(5f, 1f), aim.Target), Is.LessThan(0.001f));
        }
    }
}
