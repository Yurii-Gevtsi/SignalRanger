using UnityEngine;

namespace Game.Gameplay.Battle.Terrain
{
    internal static class CraterRimColor
    {
        internal const float MaxWidth = .29f;

        internal static Color32 Scorch(Color32 rock, float depth, float cutRadius, float edgeX, float edgeY)
        {
            float bandScale = Mathf.Min(1f, cutRadius / .55f);
            if (rock.a == 0 || depth >= MaxWidth * bandScale) return rock;
            depth /= bandScale;

            // Sample width along the cut, so the wider pools grow outward from a continuous dark lip.
            float swell = Mathf.PerlinNoise(edgeX * 3.2f + 27.4f, edgeY * 3.2f + 13.7f);
            float fold = Mathf.PerlinNoise(edgeX * 7.6f + 21f, edgeY * 7.6f + 47f);
            float pool = Ramp(.37f, .69f, .74f * swell + .26f * fold);
            float width = Mathf.Lerp(.092f, .254f, pool);
            float ash = .33f * (1f - Ramp(width * .79f, width + .036f, depth));
            if (ash <= 0f) return rock;

            float distance = depth / width;
            float crust = .98f * (1f - Ramp(.74f, 1f, distance));
            float lip = Ramp(.08f, .31f, distance);
            float grain = Mathf.PerlinNoise(edgeX * 37f + depth * 19f + 7f, edgeY * 37f - depth * 21f + 29f);
            // Uneven, muted flow bands give the cooled surface relief inside each pool.
            float phase = (distance * 1.72f + (fold - .5f) * .48f) * (2f * Mathf.PI);
            float layers = Ramp(.52f, .94f, .5f + .5f * Mathf.Cos(phase)) * lip * (.23f + .77f * pool);
            float relief = lip * (11f + 14f * grain) + 35f * layers;
            return new Color32(
                (byte)Mathf.RoundToInt(Mathf.Lerp(Mathf.Lerp(rock.r, 103f, ash), 29f + relief, crust)),
                (byte)Mathf.RoundToInt(Mathf.Lerp(Mathf.Lerp(rock.g, 77f, ash), 27f + .81f * relief, crust)),
                (byte)Mathf.RoundToInt(Mathf.Lerp(Mathf.Lerp(rock.b, 48f, ash), 25f + .63f * relief, crust)),
                rock.a);
        }

        private static float Ramp(float start, float end, float value)
            => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));
    }
}
