using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    // The far arc passes behind the planet. The near arc follows its lower limb.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class CampaignOrbit : MaskableGraphic
    {
        internal bool NearSide;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var radius = rectTransform.rect.size * .5f;
            const int segments = 56;
            for (int i = 0; i <= segments; i++)
            {
                float angle = Mathf.PI * i / segments * (NearSide ? -1f : 1f);
                float x = Mathf.Cos(angle), y = Mathf.Sin(angle);
                var point = new Vector2(x * radius.x, y * radius.y);
                var normal = new Vector2(x * radius.y, y * radius.x).normalized;
                int v = mesh.currentVertCount;
                mesh.AddVert(point - normal * 5, new Color32(255,128,5,0), Vector2.zero);
                mesh.AddVert(point - normal * 1.6f, new Color32(255,175,33,255), Vector2.zero);
                mesh.AddVert(point + normal * 1.6f, new Color32(255,234,137,255), Vector2.zero);
                mesh.AddVert(point + normal * 5, new Color32(255,129,6,0), Vector2.zero);
                if (i == 0) continue;
                for (int j = v; j < v + 3; j++)
                {
                    mesh.AddTriangle(j-4,j-3,j);
                    mesh.AddTriangle(j,j-3,j+1);
                }
            }
        }
    }
}
