using System;
using System.Collections.Generic;
using System.Globalization;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.App.Dungeon
{
    internal sealed class DungeonRouteHud : IDisposable
    {
        private const float RailWidth = 590f;
        private static readonly Color Cyan = new(0.51f, 0.89f, 1f);
        private static readonly Vector2 Center = new(0.5f, 0.5f);
        private readonly List<Sprite> _ownedSprites = new();
        private readonly float _start;
        private readonly float _finish;
        private readonly int _totalEnemies;
        private readonly TMP_Text _counter;
        private readonly TMP_Text _level;
        private readonly Image _counterFill;
        private readonly TMP_Text _depth;
        private readonly TMP_Text _backLabel;
        private readonly TMP_Text _modifierTitle;
        private readonly TMP_Text _modifierValue;
        private readonly RectTransform _routeFill;
        private readonly RectTransform _pointer;

        public Sprite GreenButton { get; }
        public Sprite Chevron { get; }
        public Sprite ModifierFrame { get; }

        public DungeonRouteHud(RectTransform root, float start, float[] camps, float finish, int totalEnemies,
            Sprite campSprite, Action leave)
        {
            _start = start;
            _finish = finish;
            _totalEnemies = totalEnemies;
            GreenButton = GlassUiStyle.Sprite(GlassUiStyle.Button);
            Chevron = Load("UI/Common/chevron", new Rect(347, 246, 563, 777), new Vector2(1254f, 1254f));
            ModifierFrame = GlassUiStyle.Sprite(GlassUiStyle.Section);

            var top = new Vector2(0.5f, 1f);
            var counterPanel = Picture(root, "RunProgress", top, new Vector2(0f, -34f),
                new Vector2(308f, 41f), ModifierFrame).rectTransform;
            _level = Print(counterPanel, "Level", new Vector2(-132f, 0f), new Vector2(32f, 30f), GameTextRole.Numeric, 22);
            _counter = Print(counterPanel, "EnemiesDefeated", new Vector2(105f, 0f), new Vector2(78f, 28f),
                GameTextRole.Numeric, 21);
            var counterRail = Picture(counterPanel, "CounterRail", Center, new Vector2(-18f, 0f),
                new Vector2(158f, 10f), null, new Color(0.09f, 0.18f, 0.29f));
            _counterFill = Picture(counterRail.rectTransform, "CounterFill", Center, Vector2.zero,
                counterRail.rectTransform.sizeDelta, null, Cyan);
            _counterFill.sprite = LoadWhite();
            _counterFill.type = Image.Type.Filled;
            _counterFill.fillMethod = Image.FillMethod.Horizontal;

            var depthPanel = Picture(root, "DepthPanel", Vector2.one, new Vector2(-99f, -34f),
                new Vector2(164f, 52f), GlassUiStyle.Sprite(GlassUiStyle.Button));
            _depth = Print(depthPanel.rectTransform, "Depth", Vector2.zero, new Vector2(138f, 27f), GameTextRole.Button, 20);

            var back = Picture(root, "DungeonBack", new Vector2(0f, 1f), new Vector2(112f, -34f),
                new Vector2(198f, 42f), ModifierFrame);
            back.raycastTarget = true;
            _backLabel = Print(back.rectTransform, "Label", Vector2.zero, new Vector2(178f, 29f), GameTextRole.Button, 20);
            var backButton = back.gameObject.AddComponent<Button>();
            backButton.targetGraphic = back;
            backButton.onClick.AddListener(() => leave());

            var bottom = new Vector2(0.5f, 0f);
            var route = Picture(root, "DungeonRoute", bottom, new Vector2(0f, 40f),
                new Vector2(676f, 58f), ModifierFrame).rectTransform;
            Picture(route, "RouteRail", Center, new Vector2(0f, -12f), new Vector2(RailWidth, 4f), null,
                new Color(0.23f, 0.36f, 0.5f));
            _routeFill = Picture(route, "RouteFill", Center, Vector2.zero, new Vector2(0f, 4f), null, Cyan).rectTransform;
            _routeFill.pivot = new Vector2(0f, 0.5f);
            _routeFill.anchoredPosition = new Vector2(-RailWidth / 2f, -12f);
            var startIcon = Picture(route, "RouteStart", Center, new Vector2(-RailWidth / 2f, 3f),
                new Vector2(12f, 12f), null, Cyan);
            startIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            for (int i = 0; i < camps.Length; i++)
                Picture(route, i == 0 ? "RouteCamp" : "RouteCamp " + (i + 1), Center,
                    new Vector2(RailX(camps[i]), 5f), new Vector2(46f, 30f), campSprite).preserveAspect = true;
            Picture(route, "RouteFinish", Center, new Vector2(RailWidth / 2f, 5f), new Vector2(55f, 36f),
                Load("UI/Menu/Rewards/Icons/super_chest_clean")).preserveAspect = true;
            _pointer = Picture(route, "RoutePosition", Center, Vector2.zero, new Vector2(7f, 7f), null, Cyan).rectTransform;
            _pointer.localRotation = Quaternion.Euler(0f, 0f, 45f);

            var modifier = Picture(root, "AcquiredModifier", bottom, new Vector2(0f, 99f),
                new Vector2(355f, 48f), ModifierFrame).rectTransform;
            _modifierTitle = Print(modifier, "Title", new Vector2(0f, 10f), new Vector2(333f, 22f), GameTextRole.Caption, 16);
            _modifierValue = Print(modifier, "Value", new Vector2(0f, -11f), new Vector2(333f, 22f), GameTextRole.Button, 20);
            SetPosition(start);
        }

        public void SetPosition(float position)
        {
            _pointer.anchoredPosition = new Vector2(RailX(position), -19f);
            _routeFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.InverseLerp(_start, _finish, position) * RailWidth);
        }

        public void SetCleared(int count)
        {
            _level.text = (1 + count / 2).ToString(CultureInfo.CurrentCulture);
            _counter.text = count.ToString(CultureInfo.CurrentCulture) + " / " + _totalEnemies.ToString(CultureInfo.CurrentCulture);
            _counterFill.fillAmount = (float)count / _totalEnemies;
        }

        public void SetLabels(string depth, string back, string modifier, string modifierTitle)
        {
            _depth.text = depth;
            _backLabel.text = back;
            _modifierValue.text = modifier;
            _modifierTitle.text = modifierTitle;
            _modifierValue.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(modifier));
        }

        private float RailX(float worldX) => (Mathf.InverseLerp(_start, _finish, worldX) - 0.5f) * RailWidth;

        private Sprite Load(string resource, Rect? crop = null, Vector2 sourceSize = default)
        {
            var texture = Resources.Load<Texture2D>(resource);
            if (texture == null)
                return null;
            if (!crop.HasValue)
                return MakeSprite(texture, new Rect(0, 0, texture.width, texture.height));

            var rect = crop.Value;
            var ratio = new Vector2(texture.width / sourceSize.x, texture.height / sourceSize.y);
            return MakeSprite(texture, new Rect(rect.position * ratio, rect.size * ratio));
        }

        private Sprite LoadWhite() => MakeSprite(Texture2D.whiteTexture,
            new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height));

        private Sprite MakeSprite(Texture2D texture, Rect crop)
        {
            var sprite = Sprite.Create(texture, crop, Center, 100f, 0, SpriteMeshType.FullRect);
            _ownedSprites.Add(sprite);
            return sprite;
        }

        private static RectTransform RectAt(Transform parent, string name, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
            return rect;
        }

        private static Image Picture(Transform parent, string name, Vector2 anchor, Vector2 offset,
            Vector2 size, Sprite sprite, Color? tint = null)
        {
            var picture = RectAt(parent, name, anchor, offset, size).gameObject.AddComponent<Image>();
            picture.sprite = sprite;
            picture.color = tint ?? Color.white;
            picture.raycastTarget = false;
            return picture;
        }

        private static TMP_Text Print(Transform parent, string name, Vector2 offset, Vector2 size, GameTextRole role, int fontSize)
        {
            var label = RectAt(parent, name, Center, offset, size).gameObject.AddComponent<TextMeshProUGUI>();
            SciFiTextStyle.Apply(label, role, fontSize, TextAlignmentOptions.Center);
            label.enableAutoSizing = true;
            label.fontSizeMin = 12f;
            label.fontSizeMax = fontSize;
            label.raycastTarget = false;
            return label;
        }

        public void Dispose()
        {
            foreach (var sprite in _ownedSprites)
                Object.Destroy(sprite);
        }
    }
}
