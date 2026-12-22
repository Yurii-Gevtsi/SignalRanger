using System.Collections.Generic;
using Game.Core.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>Reusable chrome for the ship's menus and the game's dialogs.</summary>
    public static class GlassUiStyle
    {
        public const string Art = "UI/Generated/Workshop/";
        public const string Button = Art + "button";
        public const string RoundButton = Art + "round_button";
        public const string BackIcon = Art + "back_icon";
        public const string SettingsIcon = Art + "settings_icon";
        public const string Title = Art + "title_tall";
        public const string Wallet = Art + "wallet_plain";
        public const string Plus = Art + "plus";
        public const string Dialog = Art + "dialog_glass";
        public const string Section = Art + "section_glass";
        public const string Slot = Art + "slot";
        public const string ActiveSlot = Art + "upgrade_open";
        public const string PearlCatalogArt = "UI/Battle/Pearl/";
        public const string PearlCard = PearlCatalogArt + "card";
        public const string PearlSelectedCard = PearlCatalogArt + "card-selected";
        public const string PearlDetails = PearlCatalogArt + "detail";
        public const string PearlDescription = PearlCatalogArt + "description";

        public static readonly Color Scrim = new(.015f, .036f, .09f, .72f);
        public static readonly Color Secondary = new(.60f, .78f, .94f, .92f);
        public static readonly Color Destructive = new(1f, .57f, .76f);
        public static readonly Color CoolBackground = new(.55f, .68f, .88f);
        public static readonly Vector4 PearlCardBorder = new(26f, 37f, 26f, 25f);
        public static readonly Vector4 PearlTabBorder = new(32f, 0f, 66f, 0f);
        public static readonly Vector4 PearlDetailsBorder = new(25f, 22f, 25f, 22f);
        private static readonly Dictionary<(string Path, Vector4 Border), Sprite> Sprites = new();
        private static readonly Sprite[] PearlStatIcons = new Sprite[4];
        private static Dictionary<string, Rect> _catalogArtBounds;
        private static Sprite _frame;
        private static Sprite _walletFrame;
        private static Sprite _attachedTab;

        public static Sprite AttachedTab
        {
            get
            {
                if (_attachedTab != null)
                    return _attachedTab;
                var section = Sprite(Section);
                var bounds = section.rect;
                bounds.yMin += bounds.height * .28f;
                _attachedTab = UnityEngine.Sprite.Create(section.texture, bounds, Vector2.one * .5f, 100f, 0, SpriteMeshType.FullRect);
                return _attachedTab;
            }
        }

        public static Sprite WalletFrame
        {
            get
            {
                if (_walletFrame != null)
                    return _walletFrame;
                var source = Sprite(Wallet);
                _walletFrame = UnityEngine.Sprite.Create(source.texture, source.rect, Vector2.one * .5f,
                    100f, 0, SpriteMeshType.FullRect, new Vector4(source.rect.width * .21f, 0f, source.rect.width * .085f, 0f));
                return _walletFrame;
            }
        }

        public static Image AddSection(string name, Transform parent, Vector2 min, Vector2 max, string resource = Section)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = rect.gameObject.AddComponent<Image>();
            if (!ApplyPearlSurface(image, resource))
                image.sprite = Sprite(resource);
            image.raycastTarget = false;
            return image;
        }

        public static void ApplyActionTone(Image image, TMP_Text label, bool positive)
        {
            image.color = positive ? new Color(.42f, 1f, .57f) : new Color(1f, .46f, .64f);
            label.color = positive ? new Color(.75f, 1f, .77f) : new Color(1f, .73f, .77f);
        }

        public static void ApplyPearlInk(TMP_Text label)
        {
            label.color = SciFiTextStyle.PearlCatalogInk;
            if (label.TryGetComponent<Shadow>(out var shadow))
                shadow.enabled = false;
        }

        public static bool ApplyPearlSurface(Image image, string resource)
        {
            var border = resource switch
            {
                PearlDetails => PearlDetailsBorder,
                PearlCard or PearlSelectedCard => PearlCardBorder,
                _ => Vector4.zero
            };
            if (border == Vector4.zero)
                return false;

            image.sprite = Sprite(resource, border);
            image.type = Image.Type.Sliced;
            image.preserveAspect = false;
            return true;
        }

        public static Sprite SettingsInset => Sprite("UI/Generated/SettingsPearl/rows", Vector4.one * 54f);

        public static Sprite Sprite(string path) => Sprite(path, Vector4.zero);

        public static Sprite Sprite(string path, Vector4 border)
        {
            var key = (path, border);
            if (Sprites.TryGetValue(key, out var sprite) && sprite != null)
                return sprite;

            var texture = Resources.Load<Texture2D>(path);
            if (texture == null)
                return null;

            sprite = UnityEngine.Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                Vector2.one * .5f, 100f, 0, SpriteMeshType.FullRect, border);
            Sprites[key] = sprite;
            return sprite;
        }

        public static Sprite PearlStatIcon(int index)
        {
            if (PearlStatIcons[index] != null)
                return PearlStatIcons[index];

            var atlas = Resources.Load<Texture2D>("UI/Menu/Architect/icons");
            if (atlas == null)
                return null;

            var cell = Mathf.Min(atlas.width, atlas.height) * .5f;
            var rect = new Rect(index % 2 * cell, (1 - index / 2) * cell, cell, cell);
            return PearlStatIcons[index] = UnityEngine.Sprite.Create(atlas, rect, Vector2.one * .5f);
        }

        public static (Image Icon, TMP_Text Label, TMP_Text Value) BuildPearlStatChip(
            RectTransform root, Sprite icon, string label, int labelSize = 24, int valueSize = 31)
        {
            var surface = root.gameObject.AddComponent<Image>();
            surface.sprite = Sprite(PearlCatalogArt + "stat-chip");
            surface.raycastTarget = false;
            return BuildPearlStatContent(root, icon, label, labelSize, valueSize);
        }

        public static (Image Icon, TMP_Text Label, TMP_Text Value) BuildPearlStatContent(
            RectTransform root, Sprite icon, string label, int labelSize, int valueSize)
        {
            RectTransform Part(string name, Vector2 min, Vector2 max)
            {
                var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
                rect.SetParent(root, false);
                rect.anchorMin = min;
                rect.anchorMax = max;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                return rect;
            }

            TMP_Text Text(string name, Vector2 min, Vector2 max, int size, string value)
            {
                var text = Part(name, min, max).gameObject.AddComponent<TextMeshProUGUI>();
                SciFiTextStyle.ApplyPearlCatalog(text, GameTextRole.Button, size, TextAlignmentOptions.Center);
                text.enableAutoSizing = true;
                text.fontSizeMin = size * .64f;
                text.fontSizeMax = size;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.raycastTarget = false;
                text.text = value;
                return text;
            }

            var iconImage = Part("Icon", new(.035f, .13f), new(.27f, .87f)).gameObject.AddComponent<Image>();
            iconImage.sprite = icon;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            var title = Text("Label", new(.29f, .49f), new(.94f, .94f), labelSize, label);
            var number = Text("Value", new(.29f, .07f), new(.94f, .56f), valueSize, string.Empty);
            number.color = new Color32(127, 75, 18, 255);
            return (iconImage, title, number);
        }

        public static Vector2 FitCatalogWeaponArt(Vector2 art, Vector2 card, float widthFraction = .84f)
        {
            // Use the cropped art area as a size target, then keep the icon inside its allotted space.
            var areaScale = Mathf.Sqrt(.445f * card.x * card.y / (art.x * art.y));
            var widthScale = card.x * widthFraction / art.x;
            var heightScale = card.y * .65f / art.y;
            return art * Mathf.Min(areaScale, Mathf.Min(widthScale, heightScale));
        }

        [System.Serializable]
        private sealed class CatalogCrop
        {
            public string name;
            public float x, y, width, height;
            public Rect Bounds => new(x, y, width, height);
        }

        [System.Serializable]
        private sealed class CatalogCrops
        {
            public CatalogCrop[] entries;
        }

        public static Sprite CropCatalogWeaponSprite(Sprite source)
        {
            if (source == null)
                return null;
            var texture = source.texture;
            if (_catalogArtBounds == null)
            {
                _catalogArtBounds = new Dictionary<string, Rect>(System.StringComparer.Ordinal);
                var framing = Resources.Load<TextAsset>("UI/Shop/catalog_art_bounds");
                var entries = framing != null ? JsonUtility.FromJson<CatalogCrops>(framing.text)?.entries : null;
                if (entries != null)
                    foreach (var entry in entries)
                        _catalogArtBounds[entry.name] = entry.Bounds;
            }

            if (!_catalogArtBounds.TryGetValue(texture.name, out var bounds))
                return source;
            var rect = Rect.MinMaxRect(Mathf.Round(bounds.xMin * texture.width), Mathf.Round(bounds.yMin * texture.height),
                Mathf.Round(bounds.xMax * texture.width), Mathf.Round(bounds.yMax * texture.height));
            return UnityEngine.Sprite.Create(texture, rect, Vector2.one * .5f, 100f);
        }

        public static Sprite Frame
        {
            get
            {
                if (_frame != null)
                    return _frame;

                var sheet = Sprite(Dialog);
                var horizontal = sheet.rect.width * .113f;
                var vertical = sheet.rect.height * .166f;
                _frame = UnityEngine.Sprite.Create(sheet.texture, sheet.rect, Vector2.one * .5f, 235f, 0,
                    SpriteMeshType.FullRect, new Vector4(horizontal, vertical, horizontal, vertical));
                return _frame;
            }
        }

        public static void ApplyFrame(Image image)
        {
            image.sprite = Frame;
            image.type = Image.Type.Sliced;
            image.preserveAspect = false;
            image.color = Color.white;
        }

        public static void ApplyClose(Image image, TMP_Text glyph, float size = 70f)
        {
            image.sprite = Sprite(RoundButton);
            image.preserveAspect = true;
            image.color = Color.white;
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.one * .5f;
            rect.sizeDelta = Vector2.one * size;
            rect.anchoredPosition = new Vector2(-23f, -22f) - Vector2.one * (size * .5f);
            glyph.text = GameText.CloseGlyph();
            glyph.rectTransform.localScale = Vector3.one;
            glyph.enableAutoSizing = false;
            glyph.fontSize = 38f * size / 70f;
            glyph.color = new Color(.79f, .95f, 1f);
            glyph.verticalAlignment = VerticalAlignmentOptions.Geometry;
            glyph.raycastTarget = false;
        }
    }
}
