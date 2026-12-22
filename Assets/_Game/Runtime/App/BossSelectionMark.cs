using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    // A single small mesh keeps the marker aligned to the base of every globe.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class BossSelectionMark : MaskableGraphic
    {
        private BossSelectionMark() { useLegacyMeshGeneration = false; }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            var center = new Vector2(rect.center.x, rect.yMin + 31);
            var left = new Vector2(rect.center.x - 19, rect.yMax - 6);
            var tip = new Vector2(rect.center.x, rect.yMax - 24);
            var right = new Vector2(rect.center.x + 19, left.y);
            void Mark(float half, Color32 tone)
            {
                const int count = 40;
                for (int i = 0; i <= count; i++)
                {
                    float angle = Mathf.Lerp(-.12f, Mathf.PI + .12f, i / (float)count);
                    var point = center + new Vector2(Mathf.Cos(angle)*99, -Mathf.Sin(angle)*22);
                    var normal = new Vector2(Mathf.Cos(angle)*22, -Mathf.Sin(angle)*99).normalized;
                    Pair(mesh, point, normal*half, tone, i > 0);
                }
                Pair(mesh, left, new Vector2(-.7f,.72f)*half*2, tone, false);
                Pair(mesh, tip, Vector2.up*half*2.7f, tone, true);
                Pair(mesh, right, new Vector2(.7f,.72f)*half*2, tone, true);
            }
            Mark(7, new Color32(255, 140, 0, 61));
            Mark(4, new Color32(255, 144, 0, 250));
            Mark(2, new Color32(255, 241, 144, 255));
        }

        private static void Pair(VertexHelper mesh, Vector2 center, Vector2 offset, Color32 tint, bool join)
        {
            int v = mesh.currentVertCount;
            mesh.AddVert(center + offset, tint, Vector2.zero);
            mesh.AddVert(center - offset, tint, Vector2.zero);
            if (!join) return;
            mesh.AddTriangle(v-2,v-1,v);
            mesh.AddTriangle(v,v-1,v+1);
        }
    }
}
