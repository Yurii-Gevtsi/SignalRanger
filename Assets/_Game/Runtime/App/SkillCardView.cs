using System;
using Game.Data.Progression;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    // One skill card drawn from its rarity frame. Compact cards show only the illustration; expanded
    // cards add the description under the same illustration. The card is laid out in the frame's own
    // pixel space and scaled uniformly to fit the rect the caller gives it.
    internal sealed class SkillCardView : MonoBehaviour
    {
        [Serializable] private sealed class Frame { public int[] size; public int[] opening; }
        [Serializable] private sealed class Layout { public Frame[] compact; public Frame[] expanded; public int glowPad; }

        private const string FramePath = "PortalSkills/Frames/";
        private static readonly Color WindowColor = new(.035f, .07f, .11f, 1f);
        // Opaque coloured backing fills the frame behind both the artwork and the description.
        private static readonly Color[] ExpandedBackings =
        {
            new(.045f, .155f, .29f, 1f), new(.035f, .18f, .16f, 1f),
            new(.035f, .16f, .31f, 1f), new(.13f, .085f, .28f, 1f), new(.19f, .123f, .065f, 1f)
        };
        private static Layout _layout;

        // Grey, green, blue, purple, gold: the frame colours of the five rarities.
        public static readonly Color[] RarityColors =
        {
            new(.74f, .78f, .84f), new(.36f, .9f, .45f), new(.3f, .7f, 1f), new(.78f, .45f, 1f), new(1f, .78f, .3f)
        };

        private RectTransform _root;
        private RectTransform _card;
        private Image _glow, _border;
        private bool _glassFrame;
        private bool _dimmed;
        private bool _highlighted;
        private Vector2 _size;

        public PortalSkill Skill { get; private set; }
        public Image Art { get; private set; }
        public TMP_Text Description { get; private set; }

        public static float Aspect(PortalSkill skill, bool expanded)
        {
            var frame = FrameOf(skill, expanded);
            return frame.size[0] / (float)frame.size[1];
        }

        public static SkillCardView Create(Transform parent, string name, PortalSkill skill, bool expanded, string description, bool glassFrame = false)
        {
            var root = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(parent, false);
            var view = root.gameObject.AddComponent<SkillCardView>();
            view._root = root;
            view._glassFrame = glassFrame;
            view.Show(skill, expanded, description);
            return view;
        }

        public void Show(PortalSkill skill, bool expanded, string description)
        {
            if (_card) { _card.gameObject.SetActive(false); Destroy(_card.gameObject); }
            Skill = skill;
            int tier = Mathf.Clamp(skill.Rarity(), 0, PortalSkillCatalog.Tiers - 1);
            var frame = FrameOf(skill, expanded);
            string kind = expanded ? "expanded_" : "compact_";
            _size = new Vector2(frame.size[0], frame.size[1]);
            _card = Child("Card", _root, Vector2.zero, _size);

            // Selection halo: a soft glow around the card silhouette, tinted in the rarity colour.
            _glow = Child("Glow", _card, Vector2.zero, _size + Vector2.one * (_layout.glowPad * 2f)).gameObject.AddComponent<Image>();
            _glow.sprite = Resources.Load<Sprite>(FramePath + kind + "glow_" + tier);
            _glow.color = RarityColors[tier];
            _glow.raycastTarget = false;
            _glow.enabled = _highlighted;

            var window = Child("Window", _card, Vector2.zero, _size).gameObject.AddComponent<Image>();
            window.sprite = Resources.Load<Sprite>(FramePath + kind + "opening_" + tier);
            window.color = expanded ? ExpandedBackings[tier] : WindowColor;
            window.raycastTarget = false;
            window.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            // Opening box in the frame's top-left pixel space, converted to a centred rect.
            var box = _glassFrame
                ? new[] { Mathf.RoundToInt(_size.x * .08f), Mathf.RoundToInt(_size.y * .065f),
                    Mathf.RoundToInt(_size.x * .92f), Mathf.RoundToInt(_size.y * .935f) }
                : frame.opening;
            float width = box[2] - box[0], height = box[3] - box[1];
            var openingCenter = new Vector2((box[0] + box[2]) * .5f - _size.x * .5f, _size.y * .5f - (box[1] + box[3]) * .5f);
            float artSide = expanded ? width : Mathf.Max(width, height);
            var artCenter = expanded ? new Vector2(openingCenter.x, openingCenter.y + height * .5f - artSide * .5f) : openingCenter;
            Art = Child("Illustration", window.transform, artCenter, Vector2.one * artSide).gameObject.AddComponent<Image>();
            Art.sprite = skill.Illustration();
            Art.raycastTarget = false;

            _border = Child("Frame", _card, Vector2.zero, _size).gameObject.AddComponent<Image>();
            if (_glassFrame)
            {
                GlassUiStyle.ApplyPearlSurface(_border, expanded ? GlassUiStyle.PearlDetails : GlassUiStyle.PearlCard);
                _border.transform.SetSiblingIndex(window.transform.GetSiblingIndex());
                // Clip the illustration inside the glass rim, independent of the old metal stencil.
                var bounds = window.rectTransform;
                bounds.sizeDelta = new Vector2(width, height);
                bounds.anchoredPosition = openingCenter;
                window.sprite = GlassUiStyle.Sprite(GlassUiStyle.Section);
                window.type = Image.Type.Sliced;
                Art.rectTransform.anchoredPosition -= openingCenter;
            }
            else _border.sprite = Resources.Load<Sprite>(FramePath + kind + tier);
            _border.raycastTarget = false;

            Description = null;
            if (expanded)
            {
                const float padding = 22f;
                float textHeight = height - artSide - padding * 1.5f;
                var center = new Vector2(openingCenter.x, openingCenter.y - height * .5f + padding + textHeight * .5f);
                if (_glassFrame) center -= openingCenter;
                var captionSize = new Vector2(width - padding * 1.1f, textHeight + padding);
                var caption = Child("Description Section", window.transform, center, captionSize).gameObject.AddComponent<Image>();
                caption.sprite = GlassUiStyle.Sprite(_glassFrame ? GlassUiStyle.PearlDescription : GlassUiStyle.Section);
                caption.color = Color.Lerp(Color.white, RarityColors[tier], _glassFrame ? .12f : .32f);
                caption.raycastTarget = false;
                var text = Child("Description", _card, center, new Vector2(width - padding * 2.4f, textHeight - padding * .45f))
                    .gameObject.AddComponent<TextMeshProUGUI>();
                SciFiTextStyle.Apply(text, GameTextRole.Body, 34, TextAlignmentOptions.Center);
                text.fontSizeMin = 18;
                text.color = SciFiTextStyle.MainText;
                text.text = description;
                Description = text;
            }
            SetDimmed(_dimmed);
            Fit();
        }

        public void SetHighlight(bool on)
        {
            _highlighted = on;
            if (_glow) _glow.enabled = on;
        }

        // Cards that can no longer be picked are darkened, never made see-through.
        public void SetDimmed(bool on)
        {
            _dimmed = on;
            var shade = on ? new Color(.42f, .45f, .5f, 1f) : Color.white;
            if (Art) Art.color = shade;
            if (_border) _border.color = _glassFrame ? shade * Color.Lerp(Color.white, RarityColors[Skill.Rarity()], .16f) : shade;
            if (Description)
                Description.color = on ? SciFiTextStyle.DisabledText
                    : _glassFrame ? SciFiTextStyle.PearlCatalogInk : SciFiTextStyle.MainText;
        }

        private void OnRectTransformDimensionsChange() => Fit();

        private void Fit()
        {
            if (!_card || !_root) return;
            var rect = _root.rect;
            // Leave room for the selection halo around the frame.
            float scale = Mathf.Min(rect.width / _size.x, rect.height / _size.y) / 1.07f;
            _card.localScale = Vector3.one * Mathf.Max(0f, scale);
        }

        private static Frame FrameOf(PortalSkill skill, bool expanded)
        {
            _layout ??= JsonUtility.FromJson<Layout>(Resources.Load<TextAsset>(FramePath + "layout").text);
            int tier = Mathf.Clamp(skill.Rarity(), 0, PortalSkillCatalog.Tiers - 1);
            return (expanded ? _layout.expanded : _layout.compact)[tier];
        }

        private static RectTransform Child(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }
    }
}
