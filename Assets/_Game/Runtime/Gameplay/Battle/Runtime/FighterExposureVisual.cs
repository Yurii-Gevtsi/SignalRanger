using UnityEngine;

namespace Game.Gameplay.Battle.Runtime
{
    [DefaultExecutionOrder(100)]
    internal sealed class FighterExposureVisual : MonoBehaviour
    {
        private SpriteRenderer _body;
        private SpriteRenderer[] _parts;
        private Color[] _sources, _tinted;
        private MeshRenderer _ink;
        private Material _material;
        private bool _poisoned, _shocked;
        private float _poison, _contactTime;
        private static readonly int Exposure = Shader.PropertyToID("_Exposure");

        internal static FighterExposureVisual Create(Transform owner, SpriteRenderer body, Transform rig)
        {
            var layer = new GameObject("Elemental contact");
            layer.transform.SetParent(owner, false);
            var view = layer.AddComponent<FighterExposureVisual>();
            view._body = body;
            view._parts = rig ? rig.GetComponentsInChildren<SpriteRenderer>(true) : new[] { body };
            view._sources = new Color[view._parts.Length];
            view._tinted = new Color[view._parts.Length];
            layer.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            view._ink = layer.AddComponent<MeshRenderer>();
            view._material = new Material(Resources.Load<Shader>("Visuals/FighterExposure"));
            view._ink.sharedMaterial = view._material;
            return view;
        }

        internal void SetExposure(bool poisoned, bool shocked)
        {
            if (shocked && !_shocked) _contactTime = Time.time;
            _poisoned = poisoned;
            _shocked = shocked;
            if (poisoned || shocked) enabled = true;
        }

        // Keep each layer's current colour, including species pulses and translucent equipment.
        private void Tint(float weight)
        {
            var filter = Color.Lerp(Color.white, new Color(.56f,1f,.28f), weight*.73f);
            for (int i = 0; i < _parts.Length; i++)
            {
                var part = _parts[i];
                if (!part) continue;
                if (part.color != _tinted[i]) _sources[i] = part.color;
                part.color = _sources[i] * filter;
                _tinted[i] = part.color;
            }
        }

        private void LateUpdate()
        {
            bool tinting = _poisoned || _poison > 0;
            _poison = Mathf.MoveTowards(_poison, _poisoned ? 1f : 0f, Time.deltaTime * 4f);
            if (tinting) Tint(_poison);
            enabled = _poison > 0f || _shocked;
            _ink.enabled = enabled && _body && _body.enabled && _body.gameObject.activeInHierarchy;
            if (!_ink.enabled) return;
            var bounds = _body.bounds;
            var scale = transform.parent.lossyScale;
            transform.position = bounds.center;
            transform.localScale = new Vector3(bounds.size.x * 1.40f / Mathf.Max(.001f, Mathf.Abs(scale.x)),
                bounds.size.y * 1.38f / Mathf.Max(.001f, Mathf.Abs(scale.y)), 1f);
            _ink.sortingLayerID = _body.sortingLayerID;
            _ink.sortingOrder = _body.sortingOrder + 8;
            _material.SetVector(Exposure, new Vector4(_poison, _shocked ? 1f : 0f, Time.time - _contactTime, Time.time));
        }

        private void OnDestroy() { if (_material) Destroy(_material); }
    }
}
