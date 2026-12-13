using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class BridgeSleepingExhale : MaskableGraphic
    {
        private Vector2 _sourceSize;
        private float _progress, _strength;

        internal static BridgeSleepingExhale Attach(RectTransform body)
        {
            var rect = BridgeCrewFigure.Node("Sleeping Exhale", body, Vector2.zero, body.rect.size);
            var graphic = rect.gameObject.AddComponent<BridgeSleepingExhale>();
            graphic._sourceSize = body.GetComponent<Image>().sprite.rect.size;
            graphic.raycastTarget = false;
            graphic.enabled = false;
            return graphic;
        }

        internal void Sample(float progress, float strength)
        {
            _progress = progress;
            _strength = strength;
            enabled = progress > 0f && progress < 1f && strength > .01f;
            if (enabled) SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float swell = Mathf.Sin(Mathf.PI * _progress) * _strength;
            // Open the right half of the painted lip, keeping the corners attached.
            for (int i = 0; i <= 12; ++i)
            {
                float u = i / 12f;
                float x = 336f + 37f * u, y = 291f - 2.5f * u;
                float gap = 8f * Mathf.Sin(Mathf.PI * u) * swell;
                Vertex(mesh, x, y, new Color32(36, 24, 27, 255));
                Vertex(mesh, x, y + gap, new Color32(69, 39, 43, 255));
                if (i > 0) Join(mesh);
            }
            DrawWave(mesh, _progress / .83f, 0f);
            DrawWave(mesh, (_progress - .19f) / .81f, 10f);
        }

        private void DrawWave(VertexHelper mesh, float t, float separation)
        {
            if (t <= 0f || t >= 1f) return;
            float strength = Mathf.Sin(Mathf.PI * t) * _strength;
            float length = Mathf.Lerp(29f, 66f, t);
            for (int i = 0; i <= 14; ++i)
            {
                float u = i / 14f;
                // The dozing head tilts upward on this side. Carry the breath past the cheek,
                // keeping the detached ends below the cybernetic lens.
                float x = 379f + 94f * t + length * u;
                float y = 293f + separation + 7f * t + 10f * u - 10f * u * u + 4f * Mathf.Sin(Mathf.PI * u);
                float width = 3.3f * Mathf.Sin(Mathf.PI * u);
                var tint = new Color32(166, 230, 248, (byte)(235f * strength));
                Vertex(mesh, x, y - width, tint);
                Vertex(mesh, x, y + width, tint);
                if (i > 0) Join(mesh);
            }
        }

        private void Vertex(VertexHelper mesh, float x, float y, Color32 tint)
        {
            var rect = rectTransform.rect;
            mesh.AddVert(new Vector2(rect.xMin + rect.width * x / _sourceSize.x,
                rect.yMax - rect.height * y / _sourceSize.y), tint, Vector2.zero);
        }

        private static void Join(VertexHelper mesh)
        {
            int i = mesh.currentVertCount - 4;
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i + 2, i + 1, i + 3);
        }
    }
}
