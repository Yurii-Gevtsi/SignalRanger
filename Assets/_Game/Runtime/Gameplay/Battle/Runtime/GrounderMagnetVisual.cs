using UnityEngine;

namespace Game.Gameplay.Battle.Runtime
{
    public sealed class GrounderMagnetVisual : MonoBehaviour
    {
        private readonly LineRenderer[] _waves = new LineRenderer[3];
        private Transform _magnet;
        private float _lastCapture = -10f;
        private float _canvasHeight;

        public void Initialize(SpriteRenderer whole)
        {
            var sprite = whole.sprite;
            var rect = sprite.rect;
            _canvasHeight = sprite.bounds.size.y;
            // The joint sits between the horseshoe and the stationary base.
            var measured = Game.Core.GripAnchors.For(sprite.texture.name, false).magnetSplit;
            var split = Mathf.Round(rect.height * (measured > 0f ? measured : .29f));
            var top = new Rect(rect.x, rect.y + split, rect.width, rect.height - split);
            var bottom = new Rect(rect.x, rect.y, rect.width, split);
            _magnet = AddPiece("Magnet Horseshoe", sprite, top, whole.sortingOrder + 1).transform;
            var mount = AddPiece("Magnet Base", sprite, bottom, whole.sortingOrder);
            mount.transform.localPosition = new Vector3(0f, (bottom.center.y - rect.center.y) / sprite.pixelsPerUnit);
            whole.enabled = false;

            for (var i = 0; i < _waves.Length; i++)
            {
                var line = new GameObject("Magnetic Field Wave").AddComponent<LineRenderer>();
                line.transform.SetParent(transform, false);
                line.sharedMaterial = whole.sharedMaterial;
                line.positionCount = 31;
                line.loop = true;
                line.widthMultiplier = .022f;
                line.sortingOrder = whole.sortingOrder - 1;
                line.enabled = false;
                _waves[i] = line;
            }

            RestHeight = (top.center.y - rect.center.y) / sprite.pixelsPerUnit;
            _magnet.localPosition = Vector3.up * RestHeight;
        }

        private float RestHeight { get; set; }

        public void Capture() => _lastCapture = Time.time;

        private void LateUpdate()
        {
            if (!_magnet) return;
            var elapsed = Time.time - _lastCapture;
            var active = elapsed < .60f;
            var lift = active ? Mathf.Clamp01(elapsed / .085f) * (1f - Mathf.SmoothStep(0f, 1f, (elapsed - .26f) / .34f)) : 0f;
            _magnet.localPosition = Vector3.up * (RestHeight + _canvasHeight * .43f * lift);
            for (var j = 0; j < _waves.Length; j++)
            {
                var line = _waves[j];
                line.enabled = active;
                if (!active) continue;
                var phase = Mathf.Repeat(elapsed * 4f + j / (float)_waves.Length, 1f);
                var radius = Mathf.Lerp(.82f, .14f, phase);
                line.startColor = line.endColor = new Color(.15f, .84f, 1f, Mathf.Sin(Mathf.PI * phase) * .7f);
                for (var i = 0; i < line.positionCount; i++)
                {
                    var angle = i * 2f * Mathf.PI / line.positionCount;
                    line.SetPosition(i, _magnet.position + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle) * .65f) * radius);
                }
            }
        }

        private SpriteRenderer AddPiece(string objectName, Sprite whole, Rect region, int order)
        {
            var part = new GameObject(objectName).AddComponent<SpriteRenderer>();
            part.transform.SetParent(transform, false);
            part.sprite = Sprite.Create(whole.texture, region, new Vector2(.5f, .5f), whole.pixelsPerUnit);
            part.sortingOrder = order;
            return part;
        }
    }
}
