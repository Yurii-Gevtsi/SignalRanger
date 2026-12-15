using System;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    internal sealed class HomeBridgeOrbit : MonoBehaviour
    {
        private const float CycleLength = 24f;
        private const float Turn = Mathf.PI * 2f;
        private const int LampCount = 16;
        private static readonly Vector2 PlateSize = new(1672f, 941f);
        private static readonly Color Amber = new Color32(255, 208, 121, 255);
        private static readonly Color Ice = new Color32(169, 234, 255, 255);

        private Image _moon;
        private RectTransform _station;
        private Image _amberStar;
        private Image _iceStar;
        private readonly Image[] _lamps = new Image[LampCount];
        private double _startedAt;

        internal void Bind(RectTransform bridge, Func<string, Sprite> loadSprite)
        {
            var mask = Layer(bridge, "Orbit Window Mask", loadSprite(SatinMenuStyle.Art + "orbit-mask"));
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            _amberStar = Layer(mask.transform, "Amber Star", loadSprite(SatinMenuStyle.Art + "orbit-star"));
            _amberStar.color = Amber;
            _iceStar = Layer(mask.transform, "Blue Star", _amberStar.sprite);
            _iceStar.color = Ice;
            _moon = Layer(mask.transform, "Small Blue Moon", loadSprite(SatinMenuStyle.Art + "orbit-moon"));
            var station = Layer(mask.transform, "Orbital Station", loadSprite(SatinMenuStyle.Art + "orbit-station"));
            _station = station.rectTransform;
            var lampSprite = loadSprite(SatinMenuStyle.Art + "indicator");
            for (var index = 0; index < _lamps.Length; index++)
                _lamps[index] = Layer(_station, "Station Lamp " + index, lampSprite);
            _startedAt = Time.unscaledTimeAsDouble;
            Update();
        }

        private void Update()
        {
            if (_moon == null)
                return;

            var phase = (float)(((Time.unscaledTimeAsDouble - _startedAt) / CycleLength) % 1d);
            var angle = Turn * phase;
            var moonPhase = Mathf.Repeat(phase + .12f, 1f);
            // This arc crosses both main panes; its endpoints sit beyond the glass.
            float moonX = 738f + 639f * moonPhase;
            Move(_moon.rectTransform, moonX,
                475f - 550f * moonPhase + 199f * moonPhase * moonPhase, 31f, 31f);
            // The moon clears the right edge of the metal strut slightly after the shared window mask.
            var tint = Color.white;
            tint.a = moonX < 917f ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(946f, 963f, moonX));
            _moon.color = tint;
            MoveStar(_amberStar.rectTransform, 1110f, angle - 1f, 36f, 14f);
            MoveStar(_iceStar.rectTransform, 1255f, angle - 2.3f, 43f, 13f);

            var stationPhase = Mathf.Repeat(phase + .36f, 1f);
            Move(_station, 750f + 35f * Mathf.Sin(Turn * stationPhase - .8f),
                94f + 432f * stationPhase, 176f, 87f);
            UpdateLamps(angle * 2f, angle * 8f);
        }

        private void UpdateLamps(float spin, float pulse)
        {
            for (var index = 0; index < _lamps.Length; index++)
            {
                var azimuth = spin + Turn * index / LampCount;
                var depth = Mathf.Cos(azimuth);
                var x = .5f + Mathf.Sin(azimuth) * .468f;
                var lamp = _lamps[index];
                lamp.enabled = depth > 0f && Mathf.Abs(x - .5f) > .045f;
                if (!lamp.enabled)
                    continue;
                var halfWidth = .028f * depth;
                var y = .475f - depth * .006f;
                lamp.rectTransform.anchorMin = new Vector2(x - halfWidth, y - .015f);
                lamp.rectTransform.anchorMax = new Vector2(x + halfWidth, y + .015f);
                var toggle = Mathf.Pow(.5f + .5f * Mathf.Cos(pulse + Mathf.PI * (index % 2)), 2.3f);
                var color = index % 4 < 2 ? Amber : Ice;
                color.a = (.05f + .95f * toggle) * Mathf.Sqrt(depth);
                lamp.color = color;
            }
        }

        private static void MoveStar(RectTransform star, float center, float angle, float travel, float size)
        {
            var x = center + 23f * Mathf.Cos(angle);
            var delta = x - 925f;
            // The sky mask occludes the light along the stationary planet's limb.
            var horizon = 398f - .50f * delta + .00038f * delta * delta;
            Move(star, x, horizon + travel * Mathf.Sin(angle), size, size);
        }

        private static void Move(RectTransform rect, float x, float y, float width, float height)
        {
            var center = new Vector2(x / PlateSize.x, 1f - y / PlateSize.y);
            var radius = new Vector2(width / PlateSize.x, height / PlateSize.y) * .5f;
            rect.anchorMin = center - radius;
            rect.anchorMax = center + radius;
        }

        private static Image Layer(Transform parent, string name, Sprite sprite)
        {
            var image = SatinMenuStyle.Detail(parent, name, Vector2.zero, Vector2.one, Color.white);
            image.sprite = sprite;
            return image;
        }
    }
}
