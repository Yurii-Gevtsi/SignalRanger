using Game.Gameplay.Battle.Motion;
using Game.Gameplay.Battle.Terrain;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode.Gameplay
{
    public sealed class RopeTraversalTests
    {
        [TestCase(-1, 0)]
        [TestCase(1, 0)]
        [TestCase(-2, -1)]
        [TestCase(2, -1)]
        [TestCase(0, -1)]
        [TestCase(-1, 2)]
        public void Hook_FliesAlongSelectedBearing(int x, int y)
        {
            var rope = new RopeTraversal(
                "unit",
                Vector2.zero,
                new Vector2(x, y),
                maximumLength: 8f,
                hookSpeed: 18f,
                swingAcceleration: 8f);
            var expected = new Vector2(x, y).normalized;
            Assert.That(Vector2.Distance(rope.Direction, expected), Is.LessThan(0.001f));
            var terrain = BattleTerrain.CreateProcedural(new Rect(-4f, -2f, 8f, 8f));
            rope.StepHook(terrain, 1f / 60f);
            Assert.That(Vector2.Distance(rope.HookPosition.normalized, expected), Is.LessThan(0.001f));
        }

        [Test]
        public void Hook_AnchorsOnTheFirstSolidTerrainCell()
        {
            var terrain = BattleTerrain.CreateProcedural(new Rect(-4f, -2f, 8f, 8f));
            terrain.StampSolidRect(new Vector2(0f, 2f), new Vector2(1f, 0.25f));
            var rope = new RopeTraversal(
                "unit",
                Vector2.zero,
                Vector2.up,
                maximumLength: 6f,
                hookSpeed: 18f,
                swingAcceleration: 8f);

            for (var i = 0; i < 30 && !rope.IsAttached; i++)
            {
                rope.StepHook(terrain, 1f / 60f);
            }

            Assert.That(rope.IsAttached, Is.True);
            Assert.That(rope.Anchor.y, Is.GreaterThan(1.8f));
            Assert.That(rope.Anchor.y, Is.LessThan(2.2f));
        }

        [Test]
        public void Hook_ExpiresWhenItsMaximumLengthIsSpent()
        {
            var terrain = BattleTerrain.CreateProcedural(new Rect(-4f, -2f, 8f, 8f));
            var rope = new RopeTraversal(
                "unit",
                Vector2.zero,
                Vector2.up,
                maximumLength: 1f,
                hookSpeed: 18f,
                swingAcceleration: 8f);

            var remainsActive = true;
            for (var i = 0; i < 10 && remainsActive; i++)
            {
                remainsActive = rope.StepHook(terrain, 1f / 60f);
            }

            Assert.That(remainsActive, Is.False);
            Assert.That(rope.IsAttached, Is.False);
        }
    }
}
