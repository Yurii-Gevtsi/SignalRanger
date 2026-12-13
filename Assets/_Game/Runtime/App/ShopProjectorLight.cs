using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ShopProjectorLight : MaskableGraphic
    {
        private Image _platform;

        public void Configure(Image platform)
        {
            _platform = platform;
            raycastTarget = false;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_platform == null || _platform.sprite == null) return;
            var rect = _platform.rectTransform.rect;
            var sprite = _platform.sprite.rect;
            var size = sprite.size * Mathf.Min(rect.width / sprite.width, rect.height / sprite.height);
            var center = (Vector2)rectTransform.InverseTransformPoint(_platform.rectTransform.TransformPoint(rect.center));
            // The emitter sits at the rear of the physical platform cut from the shop backdrop.
            center.y += size.y * .24f;
            var radius = size.x * .345f;
            var height = rectTransform.rect.height * .56f;
            const int columns = 32;
            const int rows = 18;
            for (int y = 0; y <= rows; ++y)
            {
                float t = (float)y / rows;
                for (int x = 0; x <= columns; ++x)
                {
                    float u = 2f * x / columns - 1f;
                    float alpha = .66f * Mathf.Pow(1f - t, 2.6f) * Mathf.Pow(1f - u * u, 1.15f);
                    var tint = Color.Lerp(new Color(.02f, .82f, 1f), new Color(.08f, .42f, 1f), Mathf.Min(1f, t * 3f));
                    tint.a = alpha;
                    var xy = center + new Vector2(u * radius * (1f + t * .28f),
                        t * height - size.y * .032f * (1f - u * u));
                    mesh.AddVert(xy, tint, Vector2.zero);
                    if (x == 0 || y == 0) continue;
                    int end = mesh.currentVertCount - 1;
                    mesh.AddTriangle(end - columns - 2, end - 1, end);
                    mesh.AddTriangle(end - columns - 2, end, end - columns - 1);
                }
            }

            // Sparse, uneven filaments follow the fan painted into the original shop window.
            Filament(mesh, center, radius, height, -.90f, .83f, .16f);
            Filament(mesh, center, radius, height, -.56f, .52f, .20f);
            Filament(mesh, center, radius, height, -.34f, .92f, .10f);
            Filament(mesh, center, radius, height, .05f, .60f, .15f);
            Filament(mesh, center, radius, height, .53f, .86f, .18f);
            Filament(mesh, center, radius, height, .94f, .63f, .13f);
        }

        private static void Filament(VertexHelper mesh, Vector2 center, float radius, float height,
            float offset, float length, float intensity)
        {
            int start = mesh.currentVertCount;
            for (int y = 0; y <= 5; ++y)
            {
                float t = y / 5f;
                for (int x = -1; x <= 1; ++x)
                {
                    var pos = center + new Vector2(radius * (offset * (1f + .26f * t) + x * .012f), height * length * t);
                    mesh.AddVert(pos, new Color(.17f, .79f, 1f, x == 0 ? intensity * (1f-t) * (1f-t) : 0f), Vector2.zero);
                    if (y == 0 || x == -1) continue;
                    int end = start + 3 * y + x + 1;
                    mesh.AddTriangle(end - 4, end - 1, end);
                    mesh.AddTriangle(end - 4, end, end - 3);
                }
            }
        }
    }
}
