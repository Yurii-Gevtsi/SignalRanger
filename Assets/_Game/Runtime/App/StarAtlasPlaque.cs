using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    // Draw the same bevel at any aspect ratio, from a number medallion to a localized caption.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class StarAtlasPlaque : MaskableGraphic
    {
        internal enum Finish { Pearl, Amber, Ice, Navy, Muted, Completed, Pending, Inset, PearlInset }
        private Finish _finish;
        internal Finish Surface
        {
            get => _finish;
            set { if (value != _finish) { _finish = value; SetVerticesDirty(); } }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            if (Surface == Finish.PearlInset)
            {
                Panel(mesh, rect, Color.white, new Color32(118, 175, 226, 255), 36);
                Panel(mesh, Inset(rect, 2), new Color32(216, 235, 255, 255), new Color32(240, 247, 255, 255), 34);
                return;
            }
            if (Surface == Finish.Inset)
            {
                Panel(mesh, rect, new Color32(58,105,171,255), new Color32(136,204,255,255), 50);
                Panel(mesh, Inset(rect, 3), new Color32(12,31,67,255), new Color32(17,46,88,255), 47);
                return;
            }
            if (Surface == Finish.Pending || Surface == Finish.Completed)
            {
                bool done = Surface == Finish.Completed;
                Panel(mesh, rect, done ? new Color32(67,160,168,255) : new Color32(122,175,224,255),
                    done ? new Color32(56,255,205,255) : new Color32(104,195,255,255));
                Panel(mesh, Inset(rect, 3), done ? new Color32(30,99,111,255) : new Color32(65,111,162,255),
                    done ? new Color32(7,54,66,255) : new Color32(30,61,97,255));
                return;
            }
            bool gold = Surface == Finish.Amber;
            bool dark = Surface == Finish.Navy;
            var border = gold ? new Color32(248,149,21,255) : new Color32(135,164,202,255);
            var light = gold ? new Color32(255,244,182,255) : new Color32(246,252,255,255);
            var baseColor = Surface switch
            {
                Finish.Amber => new Color32(255,187,75,255),
                Finish.Ice => new Color32(88,218,255,255),
                Finish.Muted => new Color32(148,169,205,255),
                _ => new Color32(179,196,230,255)
            };
            if (dark)
            {
                Panel(mesh, rect, new Color32(44,78,118,255), new Color32(10,31,62,255));
                return;
            }
            var shadow = rect;
            shadow.y -= 4;
            Panel(mesh, shadow, new Color32(5,20,49,90), new Color32(5,20,49,145));
            Panel(mesh, rect, light, border);
            rect = Inset(rect, 2);
            Panel(mesh, rect, border, gold ? light : new Color32(112,209,255,255));
            Panel(mesh, Inset(rect, 2), light, baseColor);
        }

        private static Rect Inset(Rect r, float inset) =>
            new(r.x + inset, r.y + inset, r.width - 2*inset, r.height - 2*inset);

        private void Panel(VertexHelper mesh, Rect r, Color top, Color bottom, float maxRadius = float.MaxValue)
        {
            const int steps = 24;
            float radius = Mathf.Min(Mathf.Min(r.height, r.width) * .5f, maxRadius);
            for (int i = 0; i <= steps; i++)
            {
                float angle = Mathf.PI * i / steps;
                float dx = radius * Mathf.Sin(angle);
                float offset = Mathf.Cos(angle) * radius;
                float y = i <= steps / 2 ? r.yMax - radius + offset : r.yMin + radius + offset;
                var tint = Color.Lerp(bottom, top, Mathf.InverseLerp(r.yMin,r.yMax,y)) * color;
                int v = mesh.currentVertCount;
                mesh.AddVert(new Vector2(r.xMin + radius - dx, y), tint, Vector2.zero);
                mesh.AddVert(new Vector2(r.xMax - radius + dx, y), tint, Vector2.zero);
                if (i == 0) continue;
                mesh.AddTriangle(v-2,v-1,v);
                mesh.AddTriangle(v,v-1,v+1);
            }
        }
    }
}
