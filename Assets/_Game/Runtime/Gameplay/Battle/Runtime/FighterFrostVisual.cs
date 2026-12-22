using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay.Battle.Runtime
{
    // Paint ice through the animated skin's own alpha, including the feet as they lift.
    [DefaultExecutionOrder(100)]
    internal sealed class FighterFrostVisual : MonoBehaviour
    {
        private readonly List<(SpriteRenderer skin, SpriteRenderer frost)> _layers = new();
        private SpriteRenderer _body;
        private SpriteRenderer _rim;
        private float _feet, _height, _angle;
        private bool _locked;
        private Material _ice;
        private float _target, _coverage;
        private static readonly int Zone = Shader.PropertyToID("_FrostZone");

        internal void Bind(SpriteRenderer body, Transform rig, bool modular)
        {
            _body = body;
            _rim = new GameObject("A4 frozen feet").AddComponent<SpriteRenderer>();
            _rim.transform.SetParent(transform, false);
            _rim.sprite = Resources.Load<Sprite>("Visuals/frozen_feet");
            _rim.sortingOrder = 29;
            _rim.enabled = false;
            _ice = new Material(Resources.Load<Shader>("Visuals/FighterFrost"));
            var skins = rig ? rig.GetComponentsInChildren<SpriteRenderer>(true) : new[] { body };
            foreach (var skin in skins)
            {
                if (!skin) continue;
                if (modular && skin != body && skin.name != "foot_near" && skin.name != "foot_far") continue;
                var layer = new GameObject("Skin frost").AddComponent<SpriteRenderer>();
                layer.transform.SetParent(skin.transform, false);
                layer.sharedMaterial = _ice;
                layer.enabled = false;
                _layers.Add((skin, layer));
            }
        }

        internal void SetCoverage(bool chilled, bool frozen, float feet, float height, float angle)
        {
            _target = frozen ? .34f : chilled ? .19f : 0f;
            _locked = frozen;
            _feet = feet;
            _height = height;
            _angle = angle;
            if (_target > 0f) enabled = true;
        }

        private void LateUpdate()
        {
            _coverage = Mathf.MoveTowards(_coverage, _target, Time.deltaTime * 1.45f);
            if (_body)
            {
                var b = _body.bounds;
                _rim.enabled = _coverage > 0f && _rim.sprite && _body.gameObject.activeInHierarchy;
                if (_rim.enabled)
                {
                    _rim.sortingLayerID = _body.sortingLayerID;
                    float h = _height > 0 ? _height : b.size.y;
                    float y = _height > 0 ? _feet : b.min.y;
                    float height = h * _coverage;
                    float width = Mathf.Clamp(b.size.x, h * .88f, h * 1.4f);
                    var size = _rim.sprite.bounds.size;
                    var scale = transform.lossyScale;
                    _rim.transform.localScale = new Vector3(width / (.68f * size.x * Mathf.Max(.001f, Mathf.Abs(scale.x))),
                        height / (.49f * size.y * Mathf.Max(.001f, Mathf.Abs(scale.y))), 1);
                    _rim.transform.SetPositionAndRotation(new Vector3(transform.position.x, y + height * .42f, b.center.z),
                        Quaternion.Euler(0, 0, _angle));
                    _rim.color = new Color(1,1,1,(_locked ? 1f : .88f) * Mathf.Clamp01(_coverage * 10));
                }
                _ice.SetVector(Zone, new Vector4(b.center.x, b.min.y, 1f / Mathf.Max(0.01f, b.size.y), _coverage));
            }
            foreach (var (skin, layer) in _layers)
            {
                if (!layer) continue;
                layer.enabled = _coverage > 0f && skin && skin.enabled && skin.sprite;
                if (!layer.enabled) continue;
                layer.sprite = skin.sprite;
                layer.transform.localScale = new Vector3(skin.flipX ? -1f : 1f, skin.flipY ? -1f : 1f, 1f);
                layer.sortingLayerID = skin.sortingLayerID;
                layer.sortingOrder = skin.sortingOrder + 1;
            }
            if (_coverage == 0f) enabled = false;
        }

        private void OnDestroy()
        {
            if (_ice) Destroy(_ice);
        }
    }
}
