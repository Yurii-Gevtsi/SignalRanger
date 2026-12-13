using System;
using UnityEngine;

namespace Game.Gameplay.Battle.Visuals
{
    internal sealed class CreatureFlightPath
    {
        private const int SegmentCount = 4;
        private const int SamplesPerSegment = 16;
        private readonly Vector2[] _positions = new Vector2[SegmentCount * SamplesPerSegment + 1];
        private readonly float[] _distances = new float[SegmentCount * SamplesPerSegment + 1];
        private readonly float[] _speed = new float[SegmentCount + 1];
        private readonly float[] _speedIntegral = new float[SegmentCount + 1];

        public float Generate(Camera camera, System.Random random, Vector2 focus, bool isRay, int direction)
        {
            const float edgeMargin = .17f;
            float entryX = direction > 0 ? -edgeMargin : 1f + edgeMargin;
            float exitX = 1f - entryX;
            float grade = Range(random, -.16f, .16f);
            float bow = Range(random, -.16f, .16f);
            float skew = Range(random, -.12f, .12f);
            float anchor = HeightAt(Mathf.InverseLerp(entryX, exitX, focus.x), grade, bow, skew);
            // X is monotonic by construction. The polynomial changes altitude and
            // slope, and the cached distance keeps the speed independent of both.
            for (int i = 0; i < _positions.Length; i++)
            {
                float u = (float)i / (_positions.Length - 1);
                float altitude = focus.y + HeightAt(u, grade, bow, skew) - anchor;
                _positions[i] = camera.ViewportToWorldPoint(new Vector3(Mathf.Lerp(entryX, exitX, u), altitude));
                if (i > 0) _distances[i] = _distances[i - 1] + Vector2.Distance(_positions[i - 1], _positions[i]);
            }

            bool slower = random.Next(2) == 0;
            for (int i = 0; i < _speed.Length; i++)
            {
                _speed[i] = slower ? Range(random, .57f, .83f) : Range(random, 1.12f, 1.48f);
                if (i > 0) _speedIntegral[i] = _speedIntegral[i - 1] + (_speed[i - 1] + _speed[i]) * .5f;
                slower = !slower;
            }
            float width = camera.orthographicSize * 2f * camera.aspect;
            float secondsPerWidth = isRay ? Range(random, 13f, 16f) : Range(random, 11f, 14f);
            return Mathf.Clamp(_distances[^1] / width * secondsPerWidth, isRay ? 12f : 10f, isRay ? 23f : 20f);
        }

        public Vector2 Sample(float time, out Vector2 tangent)
        {
            float phase = Mathf.Clamp01(time) * SegmentCount;
            int band = Mathf.Min(SegmentCount - 1, (int)phase);
            float u = phase - band;
            // Integrate linearly changing speed, then resolve the distance on the cached spline.
            float integral = _speedIntegral[band] + _speed[band] * u + (_speed[band + 1] - _speed[band]) * u * u * .5f;
            float distance = integral / _speedIntegral[^1] * _distances[^1];
            int right = Array.BinarySearch(_distances, distance);
            if (right < 0) right = ~right;
            right = Mathf.Clamp(right, 1, _distances.Length - 1);
            int left = right - 1;
            float blend = Mathf.InverseLerp(_distances[left], _distances[right], distance);
            var startTangent = _positions[right] - _positions[Mathf.Max(0, left - 1)];
            var endTangent = _positions[Mathf.Min(_positions.Length - 1, right + 1)] - _positions[left];
            tangent = Vector2.Lerp(startTangent, endTangent, blend).normalized;
            return Vector2.Lerp(_positions[left], _positions[right], blend);
        }

        private static float HeightAt(float u, float grade, float bow, float skew) =>
            grade * u + (4f * u * (1f - u)) * (bow + skew * (2f * u - 1f));

        private static float Range(System.Random random, float min, float max) =>
            min + (max - min) * (float)random.NextDouble();
    }
}
