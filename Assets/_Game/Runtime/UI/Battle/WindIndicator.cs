using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Battle
{
    // Draw in the timer's reference units so the complete meter batches on the UI canvas.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class WindIndicator : MaskableGraphic
    {
        public WindIndicator() { useLegacyMeshGeneration = false; }
        private static readonly Color32 Ink = new(15, 43, 78, 255);
        private static readonly Color32[] Fill =
        {
            new(136, 165, 189, 255), new(81, 219, 73, 255),
            new(255, 204, 32, 255), new(249, 72, 52, 255)
        };
        private int _level;
        private float _pulseEnd;

        public void SetLevel(int level)
        {
            if (_level == level) return;
            _level = level;
            _pulseEnd = Time.unscaledTime + .38f;
            SetVerticesDirty();
        }

        private void Update()
        {
            if (_pulseEnd <= 0) return;
            float t = Mathf.Clamp01((_pulseEnd - Time.unscaledTime) / .38f);
            rectTransform.localScale = Vector3.one * (1f + .09f * Mathf.Sin(t * Mathf.PI));
            if (t == 0f) _pulseEnd = 0f;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Gust(mesh, -54, -32, 9, 1);
            Gust(mesh, -64, -23, 0, -1);
            Gust(mesh, -55, -38, -10, -1);
            int strength = Mathf.Abs(_level);
            if (strength == 0)
            {
                Ring(mesh, new Vector2(27, 0), 10, 14, 3.6f, 0, 360);
                return;
            }

            // The lit section closest to the tail is always green. Mirror geometry only.
            float sign = Mathf.Sign(_level);
            for (int i = 0; i < 3; i++)
            {
                int value = Mathf.Max(0, strength + i - 2);
                // Centre the asymmetric arrow inside the same slot in both directions.
                float x = 30f - 4f * sign + (i - 1) * 21f * sign;
                bool head = i == 2;
                Segment(mesh, x, sign, head, 0f, value == 0 ? Fill[0] : Ink);
                if (value > 0) Segment(mesh, x, sign, head, 2.2f, Fill[value]);
            }
        }

        private static void Segment(VertexHelper mesh, float x, float sign, bool head, float inset, Color32 tint)
        {
            float h = 9f - inset;
            float l = x - sign * (10f - inset);
            float r = x + sign * (head ? 2f + inset : 10f - inset);
            Quad(mesh, new(l, -h), new(l, h), new(r, h), new(r, -h), tint);
            if (!head) return;
            float height = 19f - 2.4f * inset;
            var tip = new Vector2(x + sign * (20f - 1.4f * inset), 0);
            Quad(mesh, new(r, -height), new(r, height), tip, tip, tint);
        }

        private static void Gust(VertexHelper mesh, float start, float end, float y, float side)
        {
            Quad(mesh, new(start, y - 2.1f), new(start, y + 2.1f),
                new(end, y + 2.1f), new(end, y - 2.1f), Ink);
            Ring(mesh, new Vector2(end, y + side * 6f), 6f, 6f, 2.1f, -90 * side, 260 * side);
        }

        private static void Ring(VertexHelper mesh, Vector2 center, float rx, float ry,
            float width, float start, float sweep)
        {
            Vector2 previousInner = default, previousOuter = default;
            for (int i = 0; i <= 24; i++)
            {
                float angle = (start + sweep * i / 24f) * Mathf.Deg2Rad;
                var normal = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var point = center + Vector2.Scale(new Vector2(rx, ry), normal);
                var inner = point - width * normal;
                var outer = point + width * normal;
                if (i > 0) Quad(mesh, previousInner, previousOuter, outer, inner, Ink);
                previousInner = inner;
                previousOuter = outer;
            }
        }

        private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
        {
            int n = mesh.currentVertCount;
            mesh.AddVert(a, tint, Vector2.zero);
            mesh.AddVert(b, tint, Vector2.zero);
            mesh.AddVert(c, tint, Vector2.zero);
            mesh.AddVert(d, tint, Vector2.zero);
            mesh.AddTriangle(n, n + 1, n + 2);
            mesh.AddTriangle(n, n + 2, n + 3);
        }
    }
}
