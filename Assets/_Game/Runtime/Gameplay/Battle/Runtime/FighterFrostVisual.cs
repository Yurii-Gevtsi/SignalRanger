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
        private Material _ice;
        private float _target, _coverage;
        private static readonly int Zone = Shader.PropertyToID("_FrostZone");

        internal void Bind(SpriteRenderer body, Transform rig, bool modular)
        {
            _body = body;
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

        internal void SetCoverage(float coverage)
        {
            _target = coverage;
            if (_target > 0f) enabled = true;
        }

        private void LateUpdate()
        {
            _coverage = Mathf.MoveTowards(_coverage, _target, Time.deltaTime * 1.45f);
            if (_body)
            {
                var b = _body.bounds;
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
