using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace Game.App
{
    internal sealed class BossMapGlass : MonoBehaviour
    {
        private static readonly int BackdropTexture = Shader.PropertyToID("_BackdropTex");
        private static readonly int BackdropRect = Shader.PropertyToID("_BackdropRect");

        private Image _panel;
        private Image _backdrop;
        private Material _glass;
        private RenderTexture _frostedMap;
        private Sprite _previousBackdrop;
        private Vector4 _spriteUv;
        private Vector4 _previousRect;

        internal static void Bind(Image panel, Image backdrop)
        {
            var shader = Resources.Load<Shader>("UI/Generated/Bosses/SteelTable/map-glass");
            if (shader == null || !shader.isSupported) return;

            var glass = panel.gameObject.AddComponent<BossMapGlass>();
            glass._panel = panel;
            glass._backdrop = backdrop;
            glass._glass = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            panel.material = glass._glass;
        }

        private void OnEnable() => Canvas.willRenderCanvases += AlignBackdrop;
        private void OnDisable() => Canvas.willRenderCanvases -= AlignBackdrop;

        private void OnDestroy()
        {
            if (_glass != null) Destroy(_glass);
            if (_frostedMap != null)
            {
                _frostedMap.Release();
                Destroy(_frostedMap);
            }
        }

        private void AlignBackdrop()
        {
            if (_glass == null || _backdrop == null || _backdrop.sprite == null) return;

            var map = _backdrop.rectTransform;
            var bounds = map.rect;
            if (bounds.width <= 0f || bounds.height <= 0f) return;

            var sprite = _backdrop.sprite;
            if (_previousBackdrop != sprite || _frostedMap == null || !_frostedMap.IsCreated())
            {
                if (!UpdateFrostedMap(sprite.texture)) return;
                _previousBackdrop = sprite;
                _spriteUv = DataUtility.GetOuterUV(sprite);
            }

            // Sample the actual map under the panel, including the backdrop's cover crop.
            var panel = _panel.rectTransform;
            Vector2 lower = map.InverseTransformPoint(panel.TransformPoint(panel.rect.min));
            Vector2 upper = map.InverseTransformPoint(panel.TransformPoint(panel.rect.max));
            var offset = (lower - bounds.min) / bounds.size;
            var size = (upper - lower) / bounds.size;
            var uvSize = new Vector2(_spriteUv.z - _spriteUv.x, _spriteUv.w - _spriteUv.y);
            offset = new Vector2(_spriteUv.x, _spriteUv.y) + offset * uvSize;
            size *= uvSize;

            var backdropRect = new Vector4(offset.x, offset.y, size.x, size.y);
            if (_previousRect == backdropRect) return;
            _previousRect = backdropRect;
            _glass.SetVector(BackdropRect, backdropRect);
        }

        private bool UpdateFrostedMap(Texture source)
        {
            // A single small mip chain provides a smooth blur and is reused on selection changes.
            _frostedMap ??= new RenderTexture(256, 128, 0, RenderTextureFormat.ARGB32)
            {
                name = "Boss Glass Territory",
                hideFlags = HideFlags.HideAndDontSave,
                useMipMap = true,
                autoGenerateMips = false,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            if (!_frostedMap.IsCreated() && !_frostedMap.Create()) return false;

            var previousTarget = RenderTexture.active;
            try
            {
                Graphics.Blit(source, _frostedMap);
                _frostedMap.GenerateMips();
            }
            finally
            {
                RenderTexture.active = previousTarget;
            }
            _glass.SetTexture(BackdropTexture, _frostedMap);
            return true;
        }
    }
}
