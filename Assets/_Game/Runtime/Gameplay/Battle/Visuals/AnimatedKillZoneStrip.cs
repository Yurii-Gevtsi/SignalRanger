using UnityEngine;

namespace Game.Gameplay.Battle.Visuals
{
    public sealed class KillZoneAnimation
    {
        public static readonly KillZoneAnimation HazardPulse = new(
            "Visuals/Arenas/KillZones/robots_pulse", 4.75f, 41.5f / 56f, 0.08f, Color.white, 21f / 56f);

        public static KillZoneAnimation Water(Color tint) => new(
            "Visuals/Arenas/KillZones/tidal_water", 9.5f, 0.7f, 0.12f, tint, 19f / 32f, 0.48f);

        public readonly string ResourcePath;
        public readonly float TileWidth;
        public readonly Vector2 Pivot;
        public readonly float FrameSeconds;
        public readonly Color Tint;
        public readonly float PaintedDepthFraction;
        public readonly float? FrameBottomInset;

        private KillZoneAnimation(string path, float tileWidth, float pivotY, float frameSeconds,
            Color tint, float paintedDepthFraction, float? frameBottomInset = null)
        {
            ResourcePath = path;
            TileWidth = tileWidth;
            Pivot = new Vector2(0.5f, pivotY);
            FrameSeconds = frameSeconds;
            Tint = tint;
            PaintedDepthFraction = paintedDepthFraction;
            FrameBottomInset = frameBottomInset;
        }
    }

    public sealed class AnimatedKillZoneStrip : MonoBehaviour
    {
        // The approved sheet is arranged left to right, starting in the top row.
        private const int Columns = 6;
        private const int Rows = 4;
        private float _frameSeconds;
        private readonly Sprite[] _frames = new Sprite[Columns * Rows];
        private SpriteRenderer _renderer;
        private float _elapsed;
        private int _frame;

        public void Initialize(SpriteRenderer target, Texture2D sheet, KillZoneAnimation animation)
        {
            _renderer = target;
            _renderer.color = animation.Tint;
            _frameSeconds = animation.FrameSeconds;
            int width = sheet.width / Columns;
            int height = sheet.height / Rows;
            for (int i = 0; i < _frames.Length; i++)
            {
                int row = Rows - 1 - i / Columns;
                var rect = new Rect(i % Columns * width, row * height, width, height);
                _frames[i] = Sprite.Create(sheet, rect, animation.Pivot, width / animation.TileWidth, 0, SpriteMeshType.FullRect);
            }

            _renderer.sprite = _frames[0];
            _renderer.drawMode = SpriteDrawMode.Tiled;
            _renderer.tileMode = SpriteTileMode.Continuous;
        }

        private void Update()
        {
            _elapsed = Mathf.Repeat(_elapsed + Time.deltaTime, _frames.Length * _frameSeconds);
            int frame = Mathf.Min((int)(_elapsed / _frameSeconds), _frames.Length - 1);
            if (frame == _frame) return;
            _frame = frame;
            _renderer.sprite = _frames[frame];
        }

        private void OnDestroy()
        {
            foreach (var frame in _frames)
                if (frame != null) Destroy(frame);
        }
    }
}
