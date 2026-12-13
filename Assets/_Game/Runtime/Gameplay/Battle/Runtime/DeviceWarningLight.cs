using UnityEngine;

namespace Game.Gameplay.Battle.Runtime
{
    public sealed class DeviceWarningLight : MonoBehaviour
    {
        private SpriteRenderer _lamp;
        private SpriteRenderer _halo;
        private float _triggerTime = -1f;

        public void Initialize(SpriteRenderer mine, Sprite circle)
        {
            var bounds = mine.sprite.bounds;
            var authored = Game.Core.GripAnchors.For(mine.sprite.texture.name, false).statusLight;
            if (authored == Vector2.zero) authored = new Vector2(.5f, .553f);
            var centre = new Vector3((authored.x - .5f) * bounds.size.x, (authored.y - .5f) * bounds.size.y);
            _lamp = AddLight("Mine Status Lamp", circle, centre, bounds.size.x * .115f, mine.sortingOrder + 2);
            _halo = AddLight("Mine Warning Pulse", circle, centre, bounds.size.x * .19f, mine.sortingOrder + 1);
            Update();
        }

        public void Trigger() => _triggerTime = Time.time;

        private void Update()
        {
            if (!_lamp) return;
            if (_triggerTime < 0f)
            {
                _lamp.color = new Color(.16f, .92f, 1f);
                _halo.color = new Color(.08f, .75f, 1f, .25f);
                return;
            }

            var elapsed = Time.time - _triggerTime;
            var pulse = .5f + .5f * Mathf.Sin((5f * elapsed + 3f * elapsed * elapsed) * 2f * Mathf.PI);
            _lamp.color = new Color(1f, .10f + pulse * .38f, .05f, .72f + pulse * .28f);
            _halo.color = new Color(1f, .035f, .02f, .16f + pulse * .64f);
        }

        private SpriteRenderer AddLight(string objectName, Sprite circle, Vector3 position, float width, int order)
        {
            var light = new GameObject(objectName).AddComponent<SpriteRenderer>();
            light.transform.SetParent(transform, false);
            light.transform.localPosition = position;
            light.transform.localScale = Vector3.one * (width / circle.bounds.size.x);
            light.sprite = circle;
            light.sortingOrder = order;
            return light;
        }
    }
}
