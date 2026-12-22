using UnityEngine;

namespace Game.App
{
    internal sealed class ShopDoorHitArea : MonoBehaviour, ICanvasRaycastFilter
    {
        private Vector2[] _outline;
        private Vector2 _artSize;
        private RectTransform _rect;
        private RectTransform _title;
        private RectTransform _emblem;

        internal void SetOutline(Vector2[] outline, Vector2 artSize, RectTransform title, RectTransform emblem)
        {
            _outline = outline;
            _artSize = artSize;
            _rect = (RectTransform)transform;
            _title = title;
            _emblem = emblem;
        }

        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            if (_outline == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _rect, screenPoint, eventCamera, out var point))
                return false;

            var bounds = _rect.rect;
            var artPoint = new Vector2(
                (point.x - bounds.xMin) / bounds.width * _artSize.x,
                (bounds.yMax - point.y) / bounds.height * _artSize.y);
            bool inside = false;
            for (int index = 0; index < _outline.Length; index++)
            {
                var a = _outline[index];
                var b = _outline[(index + 1) % _outline.Length];
                if ((a.y > artPoint.y) == (b.y > artPoint.y))
                    continue;
                float crossing = a.x + (artPoint.y - a.y) * (b.x - a.x) / (b.y - a.y);
                if (artPoint.x < crossing)
                    inside = !inside;
            }
            // On narrow screens the sign and emblem shift into the safe area independently of the art.
            return inside
                || RectTransformUtility.RectangleContainsScreenPoint(_title, screenPoint, eventCamera)
                || RectTransformUtility.RectangleContainsScreenPoint(_emblem, screenPoint, eventCamera);
        }
    }
}
