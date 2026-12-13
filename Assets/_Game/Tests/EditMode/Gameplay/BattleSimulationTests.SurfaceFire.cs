using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode.Gameplay
{
    public sealed partial class BattleSimulationTests
    {
        [Serializable] private sealed class SurfaceFireFrame
        {
            public float[] floor;
            public Vector2[] flames;
            public Vector2[] projectiles;
        }

        [Serializable] private sealed class SurfaceFireCapture
        {
            public float firstX = -9f, interval = 0.0625f, secondsPerFrame = 0.10f;
            public List<SurfaceFireFrame> frames = new();
        }

        [TestCase("weapon.fire-gun")]
        [TestCase("weapon.incendiary-grenade")]
        public void SurfaceFire_CreatesAConnectedBasinThatCanReceiveADroid(string weaponId)
        {
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == weaponId);
            var harness = CreateHarness(weapon, terrainDepth: 9f);
            var sim = harness.Simulation;
            var capture = new SurfaceFireCapture();
            var blobs = new Dictionary<int, (FireBlobEvent blob, float start)>();
            var contacts = new Dictionary<int, Vector2>();
            var time = 0f;
            var releaseTimes = new List<float>();
            var muzzleTimes = new List<float>();
            var longestFlow = 0f;
            var largestStep = 0f;
            var removedCells = 0;
            var blastCells = 0;
            var largestScorch = 0f;
            var impactMinX = float.PositiveInfinity;
            var impactMaxX = float.NegativeInfinity;
            sim.TerrainCellsDestroyed += (_, cells) => removedCells += cells;
            sim.TerrainCraterApplied += (_, _, radius) =>
            {
                if (blobs.Count != 0) largestScorch = Mathf.Max(largestScorch, radius);
            };
            sim.FireBlobSpawned += blob =>
            {
                blobs.Add(blob.PuddleId, (blob, time));
                releaseTimes.Add(time);
                if ((blob.Origin - LavaAim.Origin).sqrMagnitude < 0.0001f) muzzleTimes.Add(time);
                Assert.That(blob.LifetimeSeconds, Is.InRange(3.5f, 3.9f));
                impactMinX = Mathf.Min(impactMinX, blob.ImpactPoint.x);
                impactMaxX = Mathf.Max(impactMaxX, blob.ImpactPoint.x);
            };
            sim.FirePuddleMoved += (id, point) =>
            {
                var last = contacts.TryGetValue(id, out var previous) ? previous : blobs[id].blob.ImpactPoint;
                largestStep = Mathf.Max(largestStep, Mathf.Abs(point.x - last.x));
                contacts[id] = point;
                longestFlow = Mathf.Max(longestFlow, Mathf.Abs(point.x - blobs[id].blob.ImpactPoint.x));
            };
            sim.FirePuddleExtinguished += id => { blobs.Remove(id); contacts.Remove(id); };
            float[] Profile()
            {
                var floor = new float[289];
                for (var i = 0; i < floor.Length; i++)
                    if (!harness.Terrain.Grid.TryFindSurfaceBelow(capture.firstX + i * capture.interval, 6f, 18f, out floor[i]))
                        floor[i] = -12f;
                return floor;
            }
            var initial = Profile();
            var afterBlast = initial;
            sim.ImpactResolved += impact =>
            {
                if (impact.Weapon != weapon) return;
                afterBlast = Profile();
                blastCells = removedCells;
            };
            var aim = weaponId == "weapon.fire-gun" ? LavaAim : new AimState(Vector2.zero, Vector2.down, 6f, true);
            Assert.AreEqual(BattleFireOutcome.Fired, sim.TryFire(aim).Outcome);
            var output = Environment.GetEnvironmentVariable("GAME_SURFACE_FIRE_CAPTURE");
            for (var tick = 0; tick < 960; tick++)
            {
                time = tick / 120f;
                sim.Tick(1f / 120f);
                if (string.IsNullOrEmpty(output) || tick % 12 != 0) continue;
                var flames = new List<Vector2>();
                foreach (var entry in blobs.Values)
                {
                    var blob = entry.blob;
                    var t = time - entry.start;
                    flames.Add(t < blob.TravelSeconds
                        ? blob.Origin + blob.InitialVelocity * t + 0.5f * blob.Gravity * t * t
                        : contacts.TryGetValue(blob.PuddleId, out var point) ? point : blob.ImpactPoint);
                }
                capture.frames.Add(new SurfaceFireFrame { floor = Profile(), flames = flames.ToArray(),
                    projectiles = sim.Projectiles.Select(p => p.Position).ToArray() });
            }
            if (!string.IsNullOrEmpty(output))
            {
                Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output, weaponId + ".json"), JsonUtility.ToJson(capture));
            }
            var final = Profile();
            var depths = initial.Zip(final, (a, b) => a - b).ToArray();
            var deepest = Array.IndexOf(depths, depths.Max());
            var left = deepest;
            var right = deepest;
            while (left > 0 && depths[left - 1] >= depths[deepest] * 0.5f) left--;
            while (right + 1 < depths.Length && depths[right + 1] >= depths[deepest] * 0.5f) right++;
            var width = (right - left + 1) * capture.interval;
            var spread = afterBlast.Zip(final, (a,b) => a - b).Count(d => d >= 0.10f) * capture.interval;
            TestContext.WriteLine($"Half-depth width {width:F2}, depth {depths[deepest]:F2}, ground-fire erosion span {spread:F2}, largest sideways flow {longestFlow:F2}.");
            TestContext.WriteLine(FormattableString.Invariant($"Removed cells {removedCells}, ground only {removedCells-blastCells}, landing span {impactMaxX-impactMinX:F3}, largest scorch {largestScorch:F3}."));
            Assert.That(largestScorch, Is.InRange(0.01f, 0.31f), "single-drop terrain footprint");
            var grenade = weaponId == "weapon.incendiary-grenade";
            Assert.That(releaseTimes.Count, Is.EqualTo(grenade ? 18 : 48));
            if (grenade)
            {
                Assert.That(releaseTimes.Distinct().Count(), Is.EqualTo(3));
                Assert.That(releaseTimes.Last() - releaseTimes.First(), Is.InRange(0.075f, 0.11f));
            }
            else
            {
                Assert.That(muzzleTimes.Count, Is.EqualTo(12));
                for (var n = 1; n < muzzleTimes.Count; n++)
                    Assert.That(muzzleTimes[n] - muzzleTimes[n - 1], Is.EqualTo(0.125f).Within(1f / 120f + 0.001f));
            }
            // Compare the shape at fighter scale, including only excavation after the initial impact.
            var cell = harness.Terrain.Grid.CellSize;
            var groundArea = (removedCells - blastCells) * cell.x * cell.y;
            var bodyHeight = harness.Motors["opponent.test.01"].Profile.HalfHeight * 2f;
            Assert.That(depths[deepest] / bodyHeight, Is.InRange(1.0f, 3.3f), "localized excavation in fighter heights");
            Assert.That(groundArea / (spread * bodyHeight), Is.InRange(0.45f, 2.6f), "average excavation under the flames");
            var landingSpan = impactMaxX - impactMinX;
            if (grenade)
                Assert.That(landingSpan, Is.EqualTo(3.89f).Within(0.12f), "compact incendiary fan on flat ground");
            else
                Assert.That(landingSpan, Is.InRange(3.0f, 7.2f), "drops spread across the ground");
            if (grenade) Assert.That(Mathf.Abs(impactMaxX + impactMinX), Is.LessThan(0.12f), "balanced fan from vertical throw");
            // Pin erosion volume after checking the independently specified visual proportions.
            var expectedCells = grenade ? 4758 : 10120;
            var expectedGroundCells = grenade ? 3570 : 10120;
            Assert.That(removedCells, Is.EqualTo(expectedCells).Within(expectedCells * 0.03f));
            Assert.That(removedCells - blastCells, Is.EqualTo(expectedGroundCells).Within(expectedGroundCells * 0.03f));
            // Disconnected fire may leave intact dividers outside this basin.
            // Measure ridges inside the opening that actually takes the fighter.
            var highestTooth = 0f;
            for (var i = left + 4; i <= right - 4; i++)
            {
                var leftDepth = 0f;
                var rightDepth = 0f;
                for (var offset = 1; offset <= 4; offset++)
                {
                    leftDepth = Mathf.Max(leftDepth, depths[i - offset]);
                    rightDepth = Mathf.Max(rightDepth, depths[i + offset]);
                }
                highestTooth = Mathf.Max(highestTooth, Mathf.Min(leftDepth, rightDepth) - depths[i]);
            }
            Assert.That(highestTooth, Is.LessThanOrEqualTo(0.32f), "no tall narrow ridges inside the crater");
            var bodyWidth = harness.Motors["opponent.test.01"].Profile.HalfWidth * 2f;
            Assert.That(width, Is.GreaterThan(grenade ? bodyWidth + 0.20f : 2.85f));
            Assert.That(longestFlow, Is.GreaterThan(0.45f), "ground contact travels sideways");
            Assert.That(longestFlow, Is.LessThan(0.75f), "viscous material comes to rest near where it lands");
            Assert.That(largestStep, Is.LessThan(0.10f), "the edge creeps continuously along the ground");
            Assert.That(spread, Is.GreaterThan(1f), "the ground flame itself must carve beyond one body width");
            var shoulders = Enumerable.Range(left, right - left + 1).Count(i => depths[i] > bodyHeight * 0.5f);
            Assert.That(shoulders * capture.interval, Is.GreaterThan(bodyWidth), "body clearance below the lip");
            var motor = harness.Motors["opponent.test.01"];
            var centerX = capture.firstX + (left + right) * 0.5f * capture.interval;
            motor.Teleport(new Vector2(centerX, initial[deepest] + 0.75f));
            motor.WakeIfUnsupported(); // Teleport explicitly places a resting body.
            TickMany(sim, 240, 1f / 120f);
            Assert.IsTrue(motor.IsStable);
            Assert.That(motor.Position.y - 0.5f, Is.LessThan(initial[deepest] - bodyHeight * 0.50f));
        }

        [TestCase(-1)]
        [TestCase(1)]
        public void SurfaceFire_FirstContactsCreepDownEitherSlope(int downhill)
        {
            var weapon = PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == "weapon.fire-gun");
            var harness = CreateHarness(weapon);
            for (var i = -32; i <= 32; i++)
            {
                var x = i * 0.125f;
                var height = 2.5f - downhill * x * 0.5f;
                harness.Terrain.StampSolidRect(new Vector2(x, -1f + height / 2f), new Vector2(0.125f, height));
            }
            var contacts = new Dictionary<int, float>();
            var advances = new Dictionary<int, float>();
            harness.Simulation.FireBlobSpawned += blob =>
            {
                if (contacts.Count < 3) contacts.Add(blob.PuddleId, blob.ImpactPoint.x);
            };
            harness.Simulation.FirePuddleMoved += (id, point) =>
            {
                if (contacts.TryGetValue(id, out var start)) advances[id] = (point.x - start) * downhill;
            };
            Assert.AreEqual(BattleFireOutcome.Fired, harness.Simulation.TryFire(
                new AimState(new Vector2(0f, 3f), Vector2.down, 6f, true)).Outcome);
            TickMany(harness.Simulation, 150, 1f / 120f);
            Assert.AreEqual(3, advances.Count);
            Assert.That(advances.Values.Min(), Is.GreaterThan(0.30f));
        }
    }
}
