using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class StarAtlasRoute : MaskableGraphic
    {
        protected StarAtlasRoute() { useLegacyMeshGeneration = false; }

        public int VisibleSectors { get; set; }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (VisibleSectors > 1)
                Leg(mesh, new(836,298), new(930,252), new(1000,278), new(1080,352));
            if (VisibleSectors > 2)
                Leg(mesh, new(1200,364), new(1352,412), new(1310,557), new(1116,632));
            if (VisibleSectors > 3)
                Leg(mesh, new(1010,650), new(900,726), new(717,724), new(634,604));
        }

        private void Leg(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            var bounds = rectTransform.rect;
            Vector2 Local(Vector2 p) => new(bounds.xMin + p.x, bounds.yMax - p.y);
            a = Local(a); b = Local(b); c = Local(c); d = Local(d);
            DrawCurve(mesh, a, b, c, d, 3, new Color32(255, 162, 53, 48));
            DrawCurve(mesh, a, b, c, d, 1.55f, new Color32(255, 239, 194, 250));
            var middle = (a + 3*b + 3*c + d) / 8;
            var tangent = (d + c - b - a).normalized;
            var normal = Vector2.Perpendicular(tangent);
            int start = mesh.currentVertCount;
            Color32 gold = new(255, 236, 184, 255);
            mesh.AddVert(middle + tangent * 12, gold, Vector2.zero);
            mesh.AddVert(middle - tangent * 7 + normal * 8, gold, Vector2.zero);
            mesh.AddVert(middle - tangent * 7 - normal * 8, gold, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
        }

        private static void DrawCurve(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
            float halfWidth, Color32 tint)
        {
            int steps = 2 * Mathf.CeilToInt((Vector2.Distance(a,b) + Vector2.Distance(b,c) + Vector2.Distance(c,d)) / 10);
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps, u = 1 - t;
                var point = u*u*u*a + 3*u*u*t*b + 3*u*t*t*c + t*t*t*d;
                var tangent = u*u*(b-a) + 2*u*t*(c-b) + t*t*(d-c);
                var offset = Vector2.Perpendicular(tangent).normalized * halfWidth;
                int vertex = mesh.currentVertCount;
                mesh.AddVert(point + offset, tint, Vector2.zero);
                mesh.AddVert(point - offset, tint, Vector2.zero);
                if (i % 2 == 0) continue;
                mesh.AddTriangle(vertex-2, vertex-1, vertex);
                mesh.AddTriangle(vertex, vertex-1, vertex+1);
            }
        }
    }
}
