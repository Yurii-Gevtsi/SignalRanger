using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    internal static class SatinMenuStyle
    {
        internal const string Art = "UI/Generated/MainMenu/Satin/";
        internal const string LargePanel = Art + "panel-base";
        internal const string PanelDivider = Art + "panel-divider";
        internal const string PrimaryButton = Art + "map-button-base";
        internal static readonly Vector4 LargePanelBorder = new(38f, 38f, 38f, 38f);
        internal static readonly Color Ink = new Color32(16, 41, 81, 255);
        internal static readonly Color Divider = new Color32(157, 178, 204, 255);
        internal static readonly Color Indicator = new Color32(72, 205, 231, 255);
        internal static readonly Color Plus = new Color32(154, 96, 13, 255);
        private static Sprite _pill;

        internal static Sprite Pill
        {
            get
            {
                if (_pill == null)
                {
                    var source = GlassUiStyle.Sprite(Art + "shared-pill");
                    _pill = Sprite.Create(source.texture, source.rect, Vector2.one * .5f, 100f, 0,
                        SpriteMeshType.FullRect, new Vector4(62f, 0f, 62f, 0f));
                }
                return _pill;
            }
        }

        internal static Image Detail(Transform parent, string name, Vector2 min, Vector2 max, Color color)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        internal static void AddIndicator(Transform parent, Color? tone = null)
        {
            var detail = Detail(parent, "Panel Indicator", new Vector2(.5f, 1f), new Vector2(.5f, 1f), tone ?? Indicator);
            detail.sprite = GlassUiStyle.Sprite(Art + "indicator");
            detail.rectTransform.sizeDelta = new Vector2(58f, 4f);
            detail.rectTransform.anchoredPosition = new Vector2(0f, -7f);
        }

        internal static void ApplyInk(TMP_Text label, Color? tone = null)
        {
            label.color = tone ?? Ink;
            if (label.TryGetComponent<Shadow>(out var shadow))
                shadow.enabled = false;
        }
    }
}
