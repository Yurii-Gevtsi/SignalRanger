using TMPro;
using UnityEngine;

namespace Game.Gameplay.Battle.Runtime
{
    internal static class BattleCombatText
    {
        private static TMP_FontAsset _font;
        private static Material _outlinedMaterial;
        private static Sprite _chevron;

        internal static TextMeshPro Create(Transform parent, string name, float size, Color color, int order, Vector3 scale)
        {
            if (!_font)
            {
                _font = Resources.Load<TMP_FontAsset>("Fonts/Exo2 SDF");
                if (!_font && Resources.Load<Font>("Fonts/Exo2") is Font source)
                    _font = TMP_FontAsset.CreateFontAsset(source);
                if (!_font) _font = TMP_Settings.defaultFontAsset;
            }

            var labelObject = new GameObject(name);
            labelObject.transform.SetParent(parent, false);
            labelObject.transform.localScale = scale;
            var label = labelObject.AddComponent<TextMeshPro>();
            if (_font)
            {
                if (!_outlinedMaterial)
                {
                    _outlinedMaterial = new Material(_font.material);
                    _outlinedMaterial.SetColor(ShaderUtilities.ID_FaceColor, new Color(1.22f, 1.22f, 1.22f));
                    _outlinedMaterial.SetColor(ShaderUtilities.ID_OutlineColor, new Color(.06f, .05f, .10f));
                    _outlinedMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, .24f);
                    _outlinedMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, .25f);
                    _outlinedMaterial.EnableKeyword("OUTLINE_ON");
                }

                label.font = _font;
                label.fontSharedMaterial = _outlinedMaterial;
                label.UpdateMeshPadding();
            }

            label.rectTransform.sizeDelta = new Vector2(36f, 9f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.alignment = TextAlignmentOptions.Center;
            label.fontStyle = FontStyles.Bold;
            label.fontSize = size;
            label.color = color;
            label.renderer.sortingOrder = order;
            return label;
        }

        internal static SpriteRenderer CreateTurnChevron(Transform parent)
        {
            if (!_chevron)
            {
                const int width = 28, height = 16;
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                var pixels = new Color32[width * height];
                for (int y = 1; y < height - 1; y++)
                for (int x = 1; x < width - 1; x++)
                {
                    float distance = Mathf.Abs(y - (.95f * Mathf.Abs(x - 13.5f) + 1f));
                    if (distance < 2.5f)
                        pixels[y * width + x] = distance < 1.3f
                            ? new Color32(195, 248, 255, 255)
                            : new Color32(19, 45, 62, 255);
                }

                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                _chevron = Sprite.Create(texture, new Rect(0f, 0f, width, height), Vector2.one * .5f, 72f);
            }

            var renderer = new GameObject("Active Turn Chevron").AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.sprite = _chevron;
            renderer.sortingOrder = 35;
            return renderer;
        }
    }
}
