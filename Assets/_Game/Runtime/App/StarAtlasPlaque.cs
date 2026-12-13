using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    // The bevel has a fixed width even when a translation needs a wider nameplate.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class StarAtlasPlaque : MaskableGraphic
    {
        protected StarAtlasPlaque() { useLegacyMeshGeneration = false; }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            Panel(mesh, rect, new Color32(255, 177, 60, 190));
            rect.xMin += 2; rect.xMax -= 2;
            rect.yMin += 2; rect.yMax -= 2;
            Panel(mesh, rect, new Color32(12, 17, 39, 250));
        }

        private static void Panel(VertexHelper mesh, Rect r, Color32 tint)
        {
            int start = mesh.currentVertCount;
            float bevel = Mathf.Min(r.height * .37f, r.width * .2f);
            mesh.AddVert(new Vector3(r.xMin, r.center.y), tint, Vector2.zero);
            mesh.AddVert(new Vector3(r.xMin + bevel, r.yMax), tint, Vector2.zero);
            mesh.AddVert(new Vector3(r.xMax - bevel, r.yMax), tint, Vector2.zero);
            mesh.AddVert(new Vector3(r.xMax, r.center.y), tint, Vector2.zero);
            mesh.AddVert(new Vector3(r.xMax - bevel, r.yMin), tint, Vector2.zero);
            mesh.AddVert(new Vector3(r.xMin + bevel, r.yMin), tint, Vector2.zero);
            for (int i = 1; i < 5; i++) mesh.AddTriangle(start, start + i, start + i + 1);
        }
    }
}
