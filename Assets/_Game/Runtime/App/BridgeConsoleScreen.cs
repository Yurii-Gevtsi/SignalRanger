using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class BridgeConsoleScreen : MaskableGraphic
    {
        private BridgeConsoleScreen() { useLegacyMeshGeneration = false; }

        // Inner corners of each glass panel on the 347 x 255 command rail, clockwise.
        private static readonly Vector2[][] Glass = {
            new Vector2[] {new(58,139), new(107,154), new(107,183), new(61,167)},
            new Vector2[] {new(119,154), new(171,159), new(171,188), new(118,183)},
            new Vector2[] {new(183,159), new(238,153), new(237,185), new(183,190)},
            new Vector2[] {new(249,152), new(301,138), new(297,170), new(248,182)}
        };
        private int _index;
        private Texture _radar;
        public override Texture mainTexture => _radar;

        internal static BridgeConsoleScreen Attach(RectTransform rail, int index, Material material, Texture radar)
        {
            var rect = BridgeCrewFigure.Node("Console Screen " + (index + 1), rail, Vector2.zero, rail.rect.size);
            var screen = rect.gameObject.AddComponent<BridgeConsoleScreen>();
            screen._index = index;
            screen._radar = radar;
            screen.material = material;
            screen.raycastTarget = false;
            screen.enabled = false;
            return screen;
        }

        private Vector2 OnRail(Vector2 pixel) => new(rectTransform.rect.xMin + pixel.x, rectTransform.rect.yMax - pixel.y);

        internal Vector2 TouchPoint(RectTransform stage)
        {
            var corners = Glass[_index];
            var pixel = Vector2.Lerp((corners[0] + corners[1]) * .5f, (corners[2] + corners[3]) * .5f, .28f);
            return stage.InverseTransformPoint(rectTransform.TransformPoint(OnRail(pixel)));
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var corners = Glass[_index];
            for (int i = 0; i < 4; ++i)
            {
                // Each panel occupies one horizontal quarter in the shader's UV space.
                float u = i == 1 || i == 2 ? .9999f : 0f;
                mesh.AddVert(OnRail(corners[i]), color, new Vector2((_index + u) * .25f, i < 2 ? 1f : 0f));
            }
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(0, 2, 3);
        }
    }
}
