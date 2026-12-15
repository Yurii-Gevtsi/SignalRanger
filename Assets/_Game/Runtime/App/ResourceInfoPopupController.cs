using System;
using System.Collections.Generic;
using Game.Core.Localization;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    public enum ResourceInfoKind
    {
        Chips,
        Coins,
        Crystals,
        TaskReward
    }

    /// <summary>
    /// Shared resource and requirement explanation popup for non-battle menus.
    /// The popup is owned by the screen canvas so it is destroyed with that screen.
    /// </summary>
    public sealed class ResourceInfoPopupController : MonoBehaviour
    {
        private static readonly Vector2 CardSize = new(800f, 520f);
        private static readonly Vector2 IconSize = new(128f, 128f);

        private readonly Dictionary<string, Sprite> _sprites = new(StringComparer.Ordinal);
        private Sprite _whiteSprite;
        private GameObject _overlay;
        private RectTransform _card;
        private Image _icon;
        private TMP_Text _title;
        private TMP_Text _description;
        private RectTransform _descriptionRect;
        private bool _workshopStyle;

        public static ResourceInfoPopupController Create(Transform owner, bool workshopStyle = true)
        {
            var root = new GameObject("Resource Info Popup", typeof(RectTransform));
            root.SetActive(false);
            root.transform.SetParent(owner, false);
            var rootRect = (RectTransform)root.transform;
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.pivot = new Vector2(0.5f, 0.5f);
            rootRect.sizeDelta = Vector2.zero;
            rootRect.anchoredPosition = Vector2.zero;
            var popup = root.AddComponent<ResourceInfoPopupController>();
            popup._workshopStyle = workshopStyle;
            root.SetActive(true);
            if (workshopStyle)
            {
                // The workshop and its settings already own sorted overlay canvases.
                // Keeping this dialog in the same canvas lets sibling order handle stacking.
                return popup;
            }

            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 240;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();
            return popup;
        }

        private void Awake()
        {
            _whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f),
                new Vector2(0.5f, 0.5f), 1f);
            Build();
        }

        public void BindResourceIcon(Image target, ResourceInfoKind kind)
        {
            Bind(target, () => Show(kind, null));
        }

        public void BindRewardIcon(Image target, ResourceInfoKind kind)
        {
            Bind(target, () => Show(kind, target != null ? target.sprite : null));
        }

        public void BindMessage(Image target, Func<string> title, Func<string> description)
        {
            Bind(target, () => ShowMessage(title?.Invoke(), description?.Invoke()));
        }

        public void Show(ResourceInfoKind kind, Sprite iconOverride)
        {
            var (title, description, iconResource) = kind switch
            {
                ResourceInfoKind.Chips => (GameText.ResourceChipsTitle(), GameText.ResourceChipsDescription(), "UI/Common/chip_2"),
                ResourceInfoKind.Coins => (GameText.ResourceCoinsTitle(), GameText.ResourceCoinsDescription(), "UI/Shop/coin"),
                ResourceInfoKind.Crystals => (GameText.ResourceCrystalsTitle(), GameText.ResourceCrystalsDescription(), "UI/Shop/vip_coin"),
                _ => (GameText.ResourceTaskRewardTitle(), GameText.ResourceTaskRewardDescription(), "UI/Common/chip_2")
            };

            ShowMessage(title, description, iconOverride != null ? iconOverride : LoadSprite(iconResource));
        }

        public void ShowMessage(string title, string description, ResourceInfoKind? kind = null)
        {
            ShowMessage(title, description, kind.HasValue ? LoadSprite(ResourceIconPath(kind.Value)) : null);
        }

        private void ShowMessage(string title, string description, Sprite icon)
        {
            _title.text = title ?? string.Empty;
            _description.text = description ?? string.Empty;
            _icon.sprite = icon ?? _whiteSprite;
            _icon.enabled = icon != null;
            _card.sizeDelta = new Vector2(CardSize.x, icon != null ? CardSize.y : 350f);
            _descriptionRect.anchorMax = new Vector2(.91f, icon != null ? .52f : .92f);
            if (_workshopStyle)
                transform.SetAsLastSibling();
            else
                _overlay.transform.SetAsLastSibling();
            _overlay.SetActive(true);
        }

        private void Bind(Image target, Action action)
        {
            if (target == null || action == null)
            {
                return;
            }

            target.raycastTarget = true;
            var button = target.GetComponent<Button>() ?? target.gameObject.AddComponent<Button>();
            button.targetGraphic = target;
            button.transition = Selectable.Transition.None;
            button.interactable = true;
            button.onClick.AddListener(() => action());
        }

        private void Build()
        {
            var overlayImage = CreateImage("Resource Info Overlay", transform, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, string.Empty);
            _overlay = overlayImage.gameObject;
            overlayImage.color = GlassUiStyle.Scrim;
            overlayImage.raycastTarget = true;
            var overlayButton = _overlay.AddComponent<Button>();
            overlayButton.targetGraphic = overlayImage;
            overlayButton.transition = Selectable.Transition.None;
            overlayButton.onClick.AddListener(Hide);

            var center = Vector2.one * .5f;
            var card = CreateImage("Resource Info Card", _overlay.transform, center, center, CardSize,
                Vector2.zero, string.Empty);
            _card = card.rectTransform;
            CompactDialogStyle.ApplyFrame(card);
            card.raycastTarget = true;
            card.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            var body = CompactDialogStyle.AddBody(_card, "Resource Info Body");
            CompactDialogStyle.AddClose(_card, "Resource Info Close", Hide);

            _title = CreateText("Resource Info Title", card, CompactDialogStyle.HeadingMin,
                CompactDialogStyle.HeadingMax, 39, TextAlignmentOptions.Center, GameTextRole.Button);
            var iconAnchor = new Vector2(.5f, .75f);
            _icon = CreateImage("Resource Info Icon", body, iconAnchor, iconAnchor, IconSize, Vector2.zero, string.Empty);
            _icon.preserveAspect = true;
            _description = CreateText("Resource Info Description", body, new Vector2(.09f, .08f),
                new Vector2(.91f, .92f), 30, TextAlignmentOptions.Center, GameTextRole.Body);
            _descriptionRect = _description.rectTransform;
            GlassUiStyle.ApplyPearlInk(_title);
            GlassUiStyle.ApplyPearlInk(_description);

            _overlay.SetActive(false);
        }

        private void Hide()
        {
            if (_overlay != null)
            {
                _overlay.SetActive(false);
            }
        }

        private static string ResourceIconPath(ResourceInfoKind kind)
        {
            return kind switch
            {
                ResourceInfoKind.Chips => "UI/Common/chip_2",
                ResourceInfoKind.Coins => "UI/Shop/coin",
                ResourceInfoKind.Crystals => "UI/Shop/vip_coin",
                _ => "UI/Common/chip_2"
            };
        }

        private Image CreateImage(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 size, Vector2 position, string resourceName)
        {
            var rect = CreateRect(name, parent, anchorMin, anchorMax, new Vector2(0.5f, 0.5f), size, position);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = string.IsNullOrWhiteSpace(resourceName) ? _whiteSprite : LoadSprite(resourceName);
            image.color = Color.white;
            image.raycastTarget = false;
            return image;
        }

        private TMP_Text CreateText(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax,
            int fontSize, TextAlignmentOptions alignment, GameTextRole role)
        {
            var rect = CreateRect(name, parent, anchorMin, anchorMax, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            SciFiTextStyle.Apply(text, role, fontSize, alignment);
            text.raycastTarget = false;
            return text;
        }

        private Sprite LoadSprite(string resourceName)
        {
            if (_sprites.TryGetValue(resourceName, out var cached))
            {
                return cached;
            }

            var texture = Resources.Load<Texture2D>(resourceName);
            if (texture == null)
            {
                return _whiteSprite;
            }

            var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 100f);
            _sprites[resourceName] = sprite;
            return sprite;
        }

        private static RectTransform CreateRect(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 size, Vector2 position)
        {
            var objectRoot = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)objectRoot.transform;
            rect.SetParent(parent.transform, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }
    }
}
