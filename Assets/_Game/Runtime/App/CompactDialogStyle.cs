using System;
using Game.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    internal static class CompactDialogStyle
    {
        private const string PearlArt = "UI/Generated/SettingsPearl/";
        internal static readonly Vector2 HeadingMin = new(.12f, .81f);
        internal static readonly Vector2 HeadingMax = new(.88f, .967f);

        internal static void ApplyFrame(Image image)
        {
            image.sprite = GlassUiStyle.Sprite(PearlArt + "frame");
            image.type = Image.Type.Simple;
            image.preserveAspect = false;
            image.color = Color.white;
        }

        internal static RectTransform AddBody(Transform parent, string name)
        {
            var image = AddImage(parent, name, new Vector2(.045f, .068f), new Vector2(.955f, .795f),
                GlassUiStyle.SettingsInset);
            image.type = Image.Type.Sliced;
            return image.rectTransform;
        }

        internal static void AddClose(Transform parent, string name, Action onClose, float size = 70f, float topInset = 24f)
        {
            var baseImage = AddImage(parent, name, Vector2.one, Vector2.one,
                GlassUiStyle.Sprite(SatinMenuStyle.Art + "settings-base"));
            baseImage.preserveAspect = true;
            baseImage.raycastTarget = true;
            var rect = baseImage.rectTransform;
            rect.sizeDelta = Vector2.one * size;
            rect.anchoredPosition = new Vector2(-23f, -topInset) - Vector2.one * (size * .5f);
            var glyph = AddImage(rect, "Close Glyph", Vector2.one * .20f, Vector2.one * .80f,
                GlassUiStyle.Sprite(PearlArt + "close"));
            glyph.preserveAspect = true;

            var button = baseImage.gameObject.AddComponent<Button>();
            button.targetGraphic = baseImage;
            button.onClick.AddListener(() => onClose());
        }

        private static Image AddImage(Transform parent, string name, Vector2 min, Vector2 max, Sprite sprite)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }
    }
}
