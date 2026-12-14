using System;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    internal static class FestiveRewardUi
    {
        internal const string TerminalArt = "UI/Generated/daily_login_terminal/";
        internal const string PearlControls = "UI/Generated/SettingsPearl/";
        internal const string ClaimButton = PearlControls + "primary";
        internal static readonly Vector2 FinaleChestSize = new(346f, 183f);

        internal static RectTransform CreateWindow(Transform root, string name, Vector2 size, string canvasName = null)
        {
            var canvas = new GameObject(canvasName ?? name + " Canvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(root, false);
            var display = canvas.GetComponent<Canvas>();
            display.renderMode = RenderMode.ScreenSpaceOverlay;
            display.sortingOrder = 125;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var shield = MenuScreenInputShield.Create(canvas.transform, name + " Input Shield");
            shield.GetComponent<Image>().color = GlassUiStyle.Scrim;
            return Picture(name + " Card", canvas.transform, Vector2.zero, size, TerminalArt + "festive_window").rectTransform;
        }

        internal static void CreateTitle(Transform panel, string name, float y, float width, string value, int fontSize)
        {
            float scale = width / 1160f;
            var ribbon = Picture(name + " Ribbon", panel, new Vector2(0f, y), new Vector2(width, 133f * scale),
                TerminalArt + "festive_title", preserveAspect: true);
            // The red face sits slightly above the sprite center because of the lower folds.
            Label(name, ribbon.transform, Vector2.up * (5f * scale), new Vector2(645f, 68f) * scale,
                value, fontSize, GameTextRole.DisplayTitle);
        }

        internal static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = Vector2.one * .5f;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        internal static Image Picture(string name, Transform parent, Vector2 position, Vector2 size,
            string path, bool preserveAspect = false)
        {
            var image = Rect(name, parent, position, size).gameObject.AddComponent<Image>();
            image.sprite = GlassUiStyle.Sprite(path);
            image.preserveAspect = preserveAspect;
            image.raycastTarget = false;
            return image;
        }

        internal static TMP_Text Label(string name, Transform parent, Vector2 position, Vector2 size,
            string value, int fontSize, GameTextRole role)
        {
            var text = Rect(name, parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            SciFiTextStyle.Apply(text, role, fontSize);
            text.alignment = TextAlignmentOptions.Midline;
            text.text = value;
            text.enableAutoSizing = true;
            text.fontSizeMin = fontSize * .60f;
            text.fontSizeMax = fontSize;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }

        internal static Button MakeButton(Image image, Action action)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => action());
            return button;
        }
    }
}
