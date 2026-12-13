using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    // Landmarks are in pixels of the original body painting, measured from its top left.
    internal sealed class BridgeFacialExpression : MaskableGraphic
    {
        // Upper and lower lid margins on the source painting, including its antialiased edge.
        private static readonly Vector3[] NaturalEye = {
            new(240,196,202), new(244,192,213), new(251,193,226), new(259,195,234),
            new(267,197,239), new(275,199,241), new(283,201,242), new(291,203,242),
            new(299,205,239), new(307,208,234), new(313,210,226), new(319,212,215)
        };
        private float _amount;
        private Vector2 _canvas;

        internal static BridgeFacialExpression Attach(RectTransform body)
        {
            var node = new GameObject("Captain Eyelids", typeof(RectTransform), typeof(CanvasRenderer));
            var rect = (RectTransform)node.transform;
            rect.SetParent(body, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var expression = node.AddComponent<BridgeFacialExpression>();
            expression.raycastTarget = false;
            expression._canvas = body.GetComponent<Image>().sprite.rect.size;
            return expression;
        }

        internal void SetAmount(float amount)
        {
            if (Mathf.Approximately(_amount, amount)) return;
            _amount = amount;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_amount < .001f) return;
            for (int i = 0; i < NaturalEye.Length; i++)
            {
                var edge = NaturalEye[i];
                float lid = Mathf.Lerp(edge.y, edge.z, _amount);
                Vertex(mesh, edge.x, edge.y, new Color32(84,67,63,255));
                Vertex(mesh, edge.x, Mathf.Max(edge.y, lid-2.5f*_amount), new Color32(108,87,79,255));
                Vertex(mesh, edge.x, lid, new Color32(47,38,37,255));
                if (i == 0) continue;
                int k = 3*i-3;
                mesh.AddTriangle(k,k+1,k+3);
                mesh.AddTriangle(k+3,k+1,k+4);
                mesh.AddTriangle(k+1,k+2,k+4);
                mesh.AddTriangle(k+4,k+2,k+5);
            }
            // Six overlapping iris leaves leave a shrinking aperture over the original lens.
            for (int i = 0; i < 6; i++)
            {
                float a = i*Mathf.PI/3, b = a+Mathf.PI/3;
                var shade = new Color32((byte)(42+3*i), (byte)(65+4*i), (byte)(76+4*i), 255);
                int start = mesh.currentVertCount;
                for (int j = 0; j <= 6; j++)
                {
                    float angle = Mathf.Lerp(a,b,j/6f);
                    LensVertex(mesh, angle, 1, shade);
                    LensVertex(mesh, angle + .55f*_amount, 1-_amount, shade);
                    if (j > 0) Strip(mesh, start+2*j-2);
                }
            }
        }

        private void LensVertex(VertexHelper mesh, float angle, float radius, Color32 shade) =>
            Vertex(mesh, 406+25f*radius*Mathf.Cos(angle), 216+28f*radius*Mathf.Sin(angle), shade);

        private void Vertex(VertexHelper mesh, float x, float y, Color32 shade)
        {
            var rect = rectTransform.rect;
            mesh.AddVert(new Vector3(rect.xMin + rect.width*x/_canvas.x, rect.yMax - rect.height*y/_canvas.y), shade, Vector2.zero);
        }

        private static void Strip(VertexHelper mesh, int start)
        {
            mesh.AddTriangle(start,start+1,start+2);
            mesh.AddTriangle(start+2,start+1,start+3);
        }
    }
}
