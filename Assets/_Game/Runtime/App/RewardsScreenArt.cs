using System;
using UnityEngine;

namespace Game.App
{
    internal sealed class RewardsScreenArt
    {
        private const int WindowWidth = 780;
        private const int WindowHeight = 435;

        internal readonly struct TabArt
        {
            public readonly Sprite Idle;
            public readonly Sprite Selected;
            public readonly Sprite Medallion;
            public readonly Sprite SelectedMedallion;
            public readonly Color WindowAccent;

            public TabArt(Color light, Color face, Color shade, Color rim, Color well)
            {
                Idle = MakeTab(light, face, shade, rim, false);
                Selected = MakeTab(light, face, shade, rim, true);
                Medallion = MakeMedallion(light, shade, rim, well, false);
                SelectedMedallion = MakeMedallion(light, shade, rim, well, true);
                WindowAccent = Color.Lerp(face, rim, .4f);
            }
        }

        public readonly Sprite Window = MakeWindow();
        public readonly Sprite WindowAccent = MakeWindowAccent();
        public readonly Sprite Summary = Card(new(0xe5, 0xf4, 0xfd, 255), new(0xf1, 0xf9, 0xff, 255), Color.white);
        public readonly Sprite ActiveRow = Card(new(0xe1, 0xf4, 0xfd, 255), new(0xe1, 0xeb, 0xfd, 255), new(0xf0, 0xf9, 0xff, 255));
        public readonly Sprite ReadyRow = Card(new(0xff, 0xf1, 0xd0, 255), new(0xff, 0xf5, 0xdd, 255), new(0xff, 0xe4, 0xa5, 255), new Color32(0xe5, 0xa3, 0x37, 255));
        public readonly Sprite ClaimedRow = Card(new(0x91, 0xd7, 0xb8, 255), new(0xa9, 0xdf, 0xce, 255), new(0x64, 0xab, 0x94, 255), new Color32(0x2c, 0x86, 0x69, 255));
        public readonly Sprite GoldButton = MakeGoldButton();
        public readonly Sprite DarkDot = Dot(false);
        public readonly Sprite LitDot = Dot(true);
        public readonly Sprite RoundMask = Paint(36, 36, (x, y) =>
            WithCoverage(Color.white, Vector2.Distance(new Vector2(x, y), new Vector2(18f, 18f)) - 17f));
        public readonly Sprite RoundedMask = Paint(44, 28, (x, y) =>
            WithCoverage(Color.white, RoundedDistance(x, y, 44f, 28f, 9f)), Vector4.one * 10f);

        public readonly TabArt[] Tabs =
        {
            new(new Color32(0x22, 0xde, 0xff, 255), new Color32(0x00, 0x92, 0xe5, 255), new Color32(0x07, 0x37, 0x75, 255), new Color32(0x8a, 0xf4, 0xff, 255), new Color32(0x03, 0x1d, 0x40, 255)),
            new(new Color32(0xbc, 0x60, 0xff, 255), new Color32(0x7f, 0x2e, 0xe7, 255), new Color32(0x38, 0x19, 0x76, 255), new Color32(0xe0, 0x98, 0xff, 255), new Color32(0x22, 0x0d, 0x53, 255)),
            new(new Color32(0xff, 0x5b, 0x59, 255), new Color32(0xdd, 0x23, 0x4c, 255), new Color32(0x79, 0x15, 0x45, 255), new Color32(0xff, 0x89, 0x91, 255), new Color32(0x3a, 0x10, 0x2a, 255)),
            new(new Color32(0xff, 0xbe, 0x32, 255), new Color32(0xde, 0x6a, 0x00, 255), new Color32(0x78, 0x35, 0x09, 255), new Color32(0xff, 0xd8, 0x66, 255), new Color32(0x42, 0x20, 0x0c, 255)),
            new(new Color32(0x00, 0xf1, 0xb7, 255), new Color32(0x00, 0xb7, 0x92, 255), new Color32(0x0a, 0x58, 0x50, 255), new Color32(0x77, 0xff, 0xce, 255), new Color32(0x07, 0x30, 0x35, 255))
        };

        private static Sprite MakeWindow()
        {
            var rim = new Color32(0xda, 0xec, 0xf7, 255);
            var glassStart = new Color32(0xcb, 0xe1, 0xed, 255);
            var glassEnd = new Color32(0xe1, 0xeb, 0xf5, 255);
            var frost = new Color32(0xe7, 0xf1, 0xfa, 255);
            var seam = new Color32(0x26, 0x47, 0x68, 255);
            return Paint(WindowWidth, WindowHeight, (x, y) =>
            {
                var d = WindowDistance(x, y);
                var u = x / WindowWidth;
                var v = y / WindowHeight;
                Color color;
                if (d > -2.5f)
                    color = Color.Lerp(rim, Color.white, v * .4f);
                else if (d > -5f)
                    color = seam;
                else
                {
                    color = Color.Lerp(glassStart, glassEnd, u * (.94f - v * .38f));
                    color = Color.Lerp(color, frost, Mathf.Sin(Mathf.PI * u) * .59f);
                    var upperWave = .83f - .04f * u + .135f * u * u;
                    var lowerWave = .04f + .072f * u - .05f * Mathf.Cos(u * Mathf.PI);
                    var wave = Mathf.Min(Mathf.Abs(v - upperWave), Mathf.Abs(v - lowerWave));
                    color = Color.Lerp(color, Color.white, .51f * Mathf.Clamp01(1f - wave * 190f));
                    if (d > -8f)
                        color = Color.Lerp(color, rim, (-5f - d) / -3.2f + .93f);
                }
                return WithCoverage(color, d);
            });
        }

        private static Sprite MakeWindowAccent() =>
            Paint(WindowWidth, WindowHeight, (x, y) =>
            {
                var d = WindowDistance(x, y);
                var edge = Mathf.Clamp01((d + 90f) / 82f);
                var tint = d > -2.5f ? .88f
                    : d > -5f ? .25f
                    : d > -8f ? .68f
                    : .15f + .11f * edge;
                return new Color(1f, 1f, 1f, tint * Mathf.Clamp01(.5f - d));
            });

        private static float WindowDistance(float x, float y) =>
            RoundedDistance(x, y, WindowWidth, WindowHeight, 29f);

        private static Sprite Card(Color32 left, Color32 right, Color32 border, Color32? leading = null)
        {
            const int width = 510;
            const int height = 65;
            return Paint(width, height, (x, y) =>
            {
                var d = RoundedDistance(x, y, width, height, 11f);
                var color = Color.Lerp(left, right, x / width);
                color = Color.Lerp(color, Color.white, .20f * Mathf.Max(0f, y / height - .25f));
                if (d > -1.4f) color = border;
                else if (leading.HasValue && x < 4.5f) color = leading.Value;
                return WithCoverage(color, d);
            });
        }

        private static Sprite MakeTab(Color light, Color face, Color shade, Color rim, bool active)
        {
            const int width = 298;
            const int height = 86;
            return Paint(width, height, (x, y) =>
            {
                var d = RoundedDistance(x, y, width, height, height * .5f);
                var horizontal = x / width;
                var vertical = y / height;
                var fill = Color.Lerp(shade, face, .06f + (1f - horizontal) * .46f + vertical * .13f);
                var bevel = Mathf.Clamp01(1f - Mathf.Abs(d + 3f) / 4f);
                fill = Color.Lerp(fill, light, bevel * .25f);
                if (d > -2.4f)
                    fill = active
                        ? Color.Lerp(light, new Color32(0xff, 0xda, 0x8b, 255), horizontal)
                        : Color.Lerp(light, rim, vertical * .58f);
                if (active && x > width - 29f && x < width - 23f && Mathf.Abs(y - height * .5f) < 13f)
                    fill = new Color32(0xff, 0xe8, 0xa3, 255);
                return WithCoverage(fill, d);
            });
        }

        private static Sprite MakeMedallion(Color light, Color shade, Color rim, Color well, bool active)
        {
            const int size = 96;
            var midpoint = Vector2.one * (size * .5f);
            return Paint(size, size, (x, y) =>
            {
                var point = new Vector2(x, y) - midpoint;
                var d = point.magnitude - 46f;
                var luster = .5f + .5f * Mathf.Cos(Mathf.Atan2(point.y, point.x) - 2.1f);
                var color = Color.Lerp(well, shade, y / size);
                if (d > -5.5f)
                {
                    color = active
                        ? Color.Lerp(new Color32(0xed, 0xa2, 0x37, 255), new Color32(0xff, 0xe7, 0xa8, 255), luster)
                        : Color.Lerp(light, rim, luster);
                }
                else if (d > -8f)
                    color = Color.Lerp(well, light, .12f + luster * .28f);
                return WithCoverage(color, d);
            });
        }

        private static Sprite MakeGoldButton()
        {
            const int width = 270;
            const int height = 78;
            var dark = new Color32(0x36, 0x21, 0x15, 255);
            var warm = new Color32(0x9c, 0x51, 0x0e, 255);
            var gold = new Color32(0xff, 0xbe, 0x39, 255);
            return Paint(width, height, (x, y) =>
            {
                var d = RoundedDistance(x, y, width, height, height / 2f);
                var inner = Color.Lerp(dark, warm, Mathf.Pow(Mathf.Clamp01(y / height), 2f));
                var ray = Mathf.Max(0f, 1f - Mathf.Abs(d + 5f) / 6f);
                var highlight = Color.Lerp(gold, new Color32(0xff, 0xf2, 0xb4, 255), Mathf.Clamp01((x / width + y / height) * .65f));
                var color = Color.Lerp(inner, highlight, Mathf.SmoothStep(0f, 1f, ray));
                if (d > -2f) color = Color.Lerp(dark, gold, .28f);
                return WithCoverage(color, d);
            });
        }

        private static Sprite Dot(bool lit)
        {
            const int size = 40;
            return Paint(size, size, (x, y) =>
            {
                var radius = Vector2.Distance(new Vector2(x, y), new Vector2(size * .5f, size * .5f));
                var border = lit ? new Color32(0xc2, 0xfc, 0xff, 255) : new Color32(0x80, 0xa8, 0xd2, 255);
                var dark = lit ? new Color32(0x24, 0x94, 0xd9, 255) : new Color32(0x13, 0x2d, 0x53, 255);
                var light = lit ? new Color32(0x90, 0xf4, 0xff, 255) : new Color32(0x40, 0x66, 0x92, 255);
                var fill = radius > 14f ? (Color)border : Color.Lerp(dark, light, y / size);
                return WithCoverage(fill, radius - 17f);
            });
        }

        private static float RoundedDistance(float x, float y, float width, float height, float radius)
        {
            var dx = Mathf.Abs(x - width * .5f) - (width * .5f - radius - 1f);
            var dy = Mathf.Abs(y - height * .5f) - (height * .5f - radius - 1f);
            var outside = Mathf.Sqrt(Mathf.Max(0f, dx) * Mathf.Max(0f, dx) + Mathf.Max(0f, dy) * Mathf.Max(0f, dy));
            return outside + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;
        }

        private static Color WithCoverage(Color color, float distance)
        {
            color.a = Mathf.Clamp01(.5f - distance);
            return color;
        }

        private static Sprite Paint(int width, int height, Func<float, float, Color> shade, Vector4 border = default)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[width * height];
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                    pixels[y * width + x] = shade(x + .5f, y + .5f);
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one * .5f,
                100f, 0, SpriteMeshType.FullRect, border);
        }
    }
}
