using System;
using UnityEngine;

namespace Game.Core
{
    public sealed class BladeWake
    {
        private const float HistorySeconds = .075f;
        private const float FadeSeconds = .055f;
        private readonly LineRenderer _line;
        private readonly SpriteRenderer _blade;
        private readonly Vector3[] _points = new Vector3[8];

        public BladeWake(Transform frame, SpriteRenderer blade)
        {
            _blade = blade;
            _line = new GameObject("BladeWake").AddComponent<LineRenderer>();
            _line.transform.SetParent(frame, false);
            _line.useWorldSpace = false;
            _line.sharedMaterial = blade.sharedMaterial;
            _line.positionCount = _points.Length;
            _line.widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(.75f, 1f), new Keyframe(1f, .5f));
            _line.startColor = new Color(.73f, .91f, 1f, 0f);
            _line.endColor = new Color(.88f, .96f, 1f, .64f);
            _line.numCapVertices = 2;
            Hide();
        }

        public void Hide() => _line.enabled = false;

        public void Draw<T>(float time, float cutStart, float cutEnd, float edgeLength,
            T path, Func<T, float, Vector2> sampleEdge)
        {
            _line.enabled = time > cutStart && time < cutEnd && _blade.enabled;
            if (!_line.enabled) return;

            _line.sortingLayerID = _blade.sortingLayerID;
            _line.sortingOrder = _blade.sortingOrder - 1;
            var from = Mathf.Max(cutStart, time - HistorySeconds);
            for (var i = 0; i < _points.Length; i++)
                _points[i] = sampleEdge(path, Mathf.Lerp(from, time, (float)i / (_points.Length - 1)));
            _line.SetPositions(_points);
            _line.widthMultiplier = edgeLength * .075f * Mathf.Clamp01((cutEnd - time) / FadeSeconds);
        }

        public void DrawFighter(float progress, float contact, float duration, float height, float floorY,
            int facing, float bladeLength, float? readyHandX = null, RoundFighterRig.SwordPose? readyOverride = null)
        {
            var edge = .9f * bladeLength;
            var path = (height, floorY, facing, edge, readyHandX, contact, duration, readyOverride);
            // Retiming the original cut window around impact keeps the wake off during recovery.
            var start = duration * contact * (.425f / .56f);
            var end = duration * Mathf.Lerp(contact, 1f, .25f);
            Draw(progress * duration, start, end, edge, path, static (p, seconds) =>
            {
                var pose = RoundFighterRig.SwordPose.Sample(seconds / p.duration, p.contact, p.readyHandX, readyOverride: p.readyOverride);
                var angle = pose.Heading * Mathf.Deg2Rad;
                var point = pose.Hand * p.height + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * p.edge;
                return new Vector2(point.x * p.facing, p.floorY + point.y);
            });
        }
    }
}
