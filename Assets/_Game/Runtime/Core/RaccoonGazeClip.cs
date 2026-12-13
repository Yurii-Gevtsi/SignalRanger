using UnityEngine;

namespace Game.Core
{
    public static class RaccoonGazeClip
    {
        private const float FrameSeconds = .04f;
        private const int FrameCount = 89;
        public const float Duration = FrameCount * FrameSeconds;
        private static readonly Vector2 BodyPixels = new(485f, 433f);
        private static readonly Rect Crop = new(238f, 186f, 196f, 60f);

        public static Vector2 Size(Vector2 bodySize) => new(
            bodySize.x * Crop.width / BodyPixels.x, bodySize.y * Crop.height / BodyPixels.y);

        public static Vector2 Offset(Vector2 bodySize) => new(
            bodySize.x * (Crop.center.x / BodyPixels.x - .5f),
            bodySize.y * (.5f - Crop.center.y / BodyPixels.y));

        public static Sprite Frame(float time)
        {
            var frames = SpritePoseAtlas.Load(RoundFighterRig.Art + "raccoon/gaze", "raccoon_gaze", 96, 8);
            return frames[Mathf.Clamp(Mathf.FloorToInt(time / FrameSeconds), 0, FrameCount - 1)];
        }

        public static float Opacity(float time) => Mathf.SmoothStep(0f, 1f,
            Mathf.Min(time, Duration - time) / .24f);
    }
}
