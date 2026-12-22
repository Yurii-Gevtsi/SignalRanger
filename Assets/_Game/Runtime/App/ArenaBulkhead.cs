using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    // The wall fills the entire canvas independently of the safe-area display.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ArenaBulkhead : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            float unit = r.height / 852f;
            void Band(float left, float right, float top, float bottom, Color32 light, Color32 shade, float skew = 0)
            {
                int start = mesh.currentVertCount;
                float y = r.yMax - top * unit;
                float end = r.yMax - bottom * unit;
                mesh.AddVert(new Vector2(left, y), light, Vector2.zero);
                mesh.AddVert(new Vector2(right, y), light, Vector2.zero);
                mesh.AddVert(new Vector2(right + skew, end), shade, Vector2.zero);
                mesh.AddVert(new Vector2(left + skew, end), shade, Vector2.zero);
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start, start + 2, start + 3);
            }

            var edge = new Color32(22, 31, 50, 255);
            var highlight = new Color32(101, 119, 152, 255);
            Band(r.xMin, r.xMax, 0, 410, new Color32(39, 50, 76, 255), highlight);
            Band(r.xMin, r.xMax, 410, 810, highlight, new Color32(40, 53, 78, 255));
            Band(r.xMin, r.xMax, 406, 412, edge, highlight);
            for (int i = 1; i <= 3; i++)
            {
                float x = r.xMin + r.width * i / 4f;
                float offset = (i - 2) * 112 * unit;
                Band(x, x + 4 * unit, 0, 406, edge, edge, offset);
                Band(x + 4 * unit, x + 6 * unit, 0, 406, highlight, edge, offset);
                Band(x + offset, x + offset + 4 * unit, 412, 810, edge, edge, -offset);
            }
            Band(r.xMin, r.xMax, 810, 817, edge, new Color32(94, 110, 147, 255));
            Band(r.xMin, r.xMax, 817, 852, highlight, edge);
        }
    }
}
