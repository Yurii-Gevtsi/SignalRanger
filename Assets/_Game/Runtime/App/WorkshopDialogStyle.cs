using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    internal static class WorkshopDialogStyle
    {
        public const string ButtonResource = GlassUiStyle.Button;
        public static Color Scrim => GlassUiStyle.Scrim;
        public static Color DestructiveTint => GlassUiStyle.Destructive;
        public static Sprite Frame => GlassUiStyle.Frame;
        public static Sprite Action => GlassUiStyle.Sprite(GlassUiStyle.Button);

        public static void ApplyClose(Image image, TMP_Text glyph) => GlassUiStyle.ApplyClose(image, glyph);
    }
}
