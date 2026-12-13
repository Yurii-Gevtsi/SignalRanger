using UnityEngine;

namespace Game.Gameplay.Battle.Runtime
{
    public sealed class ArcDischargeVisual : MonoBehaviour
    {
        private LineRenderer _glow;
        private LineRenderer _core;
        private Vector2 _origin;
        private Vector2 _impact;
        private Transform _tip;
        private float _retireTime;

        public void Initialize(Vector2 origin, Transform tip, Material material)
        {
            _origin = origin;
            _tip = tip;
            _glow = CreateLine("Blue Arc", material, .094f, 34);
            _core = CreateLine("White Arc", material, .034f, 35);
        }

        public void FinishAt(Vector2 impact)
        {
            _impact = impact;
            _tip = null;
            _retireTime = Time.time + .24f;
            Destroy(gameObject, .24f);
        }

        private void LateUpdate()
        {
            var end = _tip ? (Vector2)_tip.position : _impact;
            var direction = end - _origin;
            var perpendicular = Vector2.Perpendicular(direction.normalized);
            var fade = _tip ? 1f : Mathf.Clamp01((_retireTime - Time.time) / .24f);
            _glow.startColor = _glow.endColor = new Color(.10f, .70f, 1f, fade * .68f);
            _core.startColor = _core.endColor = new Color(.73f, .97f, 1f, fade);
            var phase = Mathf.Floor(Time.time * 30f);
            for (var i = 0; i < _core.positionCount; i++)
            {
                var step = i / (float)(_core.positionCount - 1);
                var envelope = 4f * step * (1f - step);
                var offset = Mathf.Sin(i * 4.23f + phase * 1.31f) * envelope
                    * Mathf.Min(.18f, direction.magnitude * .13f);
                var point = Vector2.Lerp(_origin, end, step) + perpendicular * offset;
                _core.SetPosition(i, point);
                _glow.SetPosition(i, point);
            }
        }

        private LineRenderer CreateLine(string objectName, Material material, float width, int order)
        {
            var line = new GameObject(objectName).AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.sharedMaterial = material;
            line.positionCount = 11;
            line.widthMultiplier = width;
            line.sortingOrder = order;
            return line;
        }
    }
}
