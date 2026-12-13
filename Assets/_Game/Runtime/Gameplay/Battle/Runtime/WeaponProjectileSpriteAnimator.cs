using UnityEngine;

namespace Game.Gameplay.Battle.Runtime
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class WeaponProjectileSpriteAnimator : MonoBehaviour
    {
        private SpriteRenderer _renderer;
        private Sprite[] _frames;
        private float _elapsed;
        private bool _crawler;
        private bool _airborne;
        private float _distance;

        public void SetCrawlerMotion(float horizontalDelta, bool airborne)
        {
            _crawler = true;
            _airborne = airborne;
            if (airborne) return;
            _distance += Mathf.Abs(horizontalDelta);
        }

        public void SetFrames(params Sprite[] frames)
        {
            _frames = frames;
            _renderer = GetComponent<SpriteRenderer>();
            if (_frames.Length > 0 && _frames[0] != null)
            {
                _renderer.sprite = _frames[0];
            }
        }

        private void Update()
        {
            if (_frames == null || _frames.Length == 0)
            {
                return;
            }

            _elapsed += Time.deltaTime;
            var frame = _crawler
                ? _airborne ? 1 : Mathf.FloorToInt(_distance * 6.8f) % _frames.Length
                : Mathf.FloorToInt(_elapsed * 12f) % _frames.Length;
            if (_frames[frame] != null)
            {
                _renderer.sprite = _frames[frame];
            }

            if (_crawler)
            {
                // Widen the contact stride and tuck the feet at take-off.
                var stride = .5f + .5f * Mathf.Sin(_distance * Mathf.PI * 3.4f);
                var width = _airborne ? .85f : Mathf.Lerp(.91f, 1.16f, stride);
                var height = _airborne ? .86f : Mathf.Lerp(.91f, 1.06f, 1f - stride);
                var authored = _frames[0].bounds.size.x;
                var expectedScale = .76f / authored;
                transform.localScale = new Vector3(expectedScale * width, expectedScale * height, 1f);
            }
        }
    }
}
