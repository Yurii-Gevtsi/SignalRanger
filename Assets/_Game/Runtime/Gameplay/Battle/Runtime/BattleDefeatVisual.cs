using System.Collections.Generic;
using System.Linq;
using Game.Core.Localization;
using Game.Gameplay.Battle.Terrain;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Gameplay.Battle.Runtime
{
    internal sealed class BattleDefeatVisual : MonoBehaviour
    {
        private const float SpiritDuration = 1.32f;
        private const float MarkerArrival = .16f;
        private const float LightCycle = 3.05f;
        private const int SpiritOrder = 34;
        private static readonly Color InscriptionColor = new(.67f, 1f, 1f);
        private static readonly Dictionary<Texture, Material> PoseMaterials = new();
        private static Material _spiritMaterial;
        private BattleTerrain _terrain;
        private Transform _plaque;
        private (Transform Root, SpriteRenderer[] Parts)[] _spirit;
        private Vector3 _spiritOrigin;
        private float _spiritFit;
        private float _drift;
        private float _born;
        private float _verticalSpeed;
        private TextMeshPro _inscription;
        private Mesh _lights;
        private Color32[] _litColors;
        private Color32[] _lightFrame;

        internal bool ShowingFirstCycle => Time.time - _born < (_plaque ? 2.65f : SpiritDuration);

        internal void Initialize(BattleTerrain terrain, Vector2 feet, SpriteRenderer art, Transform compositeRig,
            int facing, bool ringOut, Material ink)
        {
            _terrain = terrain;
            _born = Time.time;
            _drift = -.34f * facing;
            if (art && art.sprite) CreateSpirit(art, compositeRig);
            if (ringOut) return;

            _plaque = new GameObject("Glass Memorial").transform;
            _plaque.SetParent(transform, false);
            _plaque.position = feet + Vector2.up * .035f;
            _plaque.gameObject.SetActive(false);
            AddSurface(_plaque, "Glass and metal", BattleMemorialArt.Structure, ink, 24);
            _lights = Instantiate(BattleMemorialArt.Lighting);
            _lights.MarkDynamic();
            _litColors = _lights.colors32;
            _lightFrame = new Color32[_litColors.Length];
            AddSurface(_plaque, "Holographic lighting", _lights, ink, 25);

            _inscription = BattleCombatText.Create(_plaque, "Memorial Inscription", 31f, InscriptionColor, 26,
                new Vector3(.073f, .112f, 1f));
            _inscription.transform.localPosition = new Vector3(0f, .51f);
            _inscription.text = LocalizationRuntime.Get("battle.memorial.inscription", string.Empty);
            _inscription.maxVisibleCharacters = 0;
            _inscription.enabled = false;
        }

        private void CreateSpirit(SpriteRenderer art, Transform compositeRig)
        {
            var pose = compositeRig
                ? compositeRig.GetComponentsInChildren<SpriteRenderer>()
                    .Where(part => part.enabled && part.sprite && part.color.a > 0f).ToArray()
                : new[] { art };
            if (pose.Length == 0) return;
            var bounds = pose[0].bounds;
            for (int i = 1; i < pose.Length; i++) bounds.Encapsulate(pose[i].bounds);
            _spiritOrigin = pose.Length == 1 ? art.transform.position : bounds.center;
            _spiritFit = Mathf.Min(1f, 1.35f / Mathf.Max(bounds.size.x, bounds.size.y));
            if (!_spiritMaterial && Resources.Load<Shader>("Visuals/DefeatSpirit") is Shader shader)
                _spiritMaterial = new Material(shader) { name = "Defeat Spirit Projection" };

            _spirit = new (Transform, SpriteRenderer[])[3];
            for (int i = _spirit.Length - 1; i >= 0; i--)
            {
                var layer = new GameObject(i == 0 ? "Defeat Spirit" : "Spirit Echo");
                layer.transform.SetParent(transform, false);
                layer.AddComponent<SortingGroup>().sortingOrder = SpiritOrder - i;
                var parts = new SpriteRenderer[pose.Length];
                for (int j = 0; j < pose.Length; j++)
                {
                    var source = pose[j];
                    var part = new GameObject(source.name).AddComponent<SpriteRenderer>();
                    var scale = source.transform.lossyScale;
                    part.transform.SetParent(layer.transform, false);
                    part.transform.localPosition = source.transform.position - _spiritOrigin;
                    part.transform.localRotation = source.transform.rotation;
                    part.transform.localScale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), 1f);
                    part.sprite = source.sprite;
                    part.flipX = source.flipX ^ (scale.x < 0f);
                    part.flipY = source.flipY ^ (scale.y < 0f);
                    part.sortingOrder = source.sortingOrder;
                    if (_spiritMaterial)
                        part.sharedMaterial = pose.Length == 1 ? _spiritMaterial : MaterialForPose(source.sprite.texture);
                    parts[j] = part;
                }
                _spirit[i] = (layer.transform, parts);
            }
            UpdateSpirit(0f);
        }

        private static Material MaterialForPose(Texture texture)
        {
            if (PoseMaterials.TryGetValue(texture, out var material) && material) return material;

            // Each texture in a multipart pose must stay bound even when the renderers share a sorting group.
            material = new Material(_spiritMaterial) { name = "Defeat Spirit Pose" };
            material.SetTexture("_SpiritTexture", texture);
            material.SetFloat("_UseSpiritTexture", 1f);
            PoseMaterials[texture] = material;
            return material;
        }

        private void LateUpdate()
        {
            float age = Time.time - _born;
            if (_spirit != null) UpdateSpirit(age);
            if (!_plaque) return;
            SettleMarker();
            if (!_plaque || age < MarkerArrival) return;
            SetLighting((age - MarkerArrival) % LightCycle);
            if (!_plaque.gameObject.activeSelf) _plaque.gameObject.SetActive(true);
        }

        private void UpdateSpirit(float age)
        {
            for (int i = 0; i < _spirit.Length; i++)
            {
                var (root, parts) = _spirit[i];
                float t = (age - i * .10f) / SpiritDuration;
                bool visible = t >= 0f && t < 1f;
                root.gameObject.SetActive(visible);
                if (!visible) continue;
                float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.39f, 1f, t));
                float lift = t * (1.90f - .27f * t) - i * .085f;
                root.position = _spiritOrigin + new Vector3(_drift * t * t, lift);
                root.localScale = Vector3.one * (_spiritFit * Mathf.Lerp(1f, .66f, t) * (1f - i * .09f));
                var tint = new Color(.63f, .93f, 1f, fade * (i == 0 ? .92f : .26f / i));
                foreach (var part in parts) part.color = tint;
            }
            if (age < SpiritDuration + .20f) return;
            foreach (var layer in _spirit) Destroy(layer.Root.gameObject);
            _spirit = null;
        }

        private void SettleMarker()
        {
            var p = _plaque.position;
            _verticalSpeed += 12f * Time.deltaTime;
            float step = _verticalSpeed * Time.deltaTime;
            if (_terrain.TryFindVisibleSoleSurface(p.x, p.y + .11f, step + .16f, out float surface))
            {
                p.y = surface - .018f;
                _verticalSpeed = 0f;
            }
            else
            {
                p.y -= step;
            }

            _plaque.position = p;
            if (p.y >= _terrain.Grid.WorldMinY - .45f) return;
            Destroy(_plaque.gameObject);
            _plaque = null;
        }

        private void SetLighting(float time)
        {
            float power = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.16f, .34f, time))
                * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.96f, 2.26f, time)));
            if (time >= 1.57f && time < 1.67f) power *= .21f;
            if (time >= 1.79f && time < 1.90f) power *= .14f;
            int visible = Mathf.Clamp(Mathf.FloorToInt((time - .35f) / .12f) + 1, 0, _inscription.text.Length);
            _inscription.enabled = visible > 0 && power > .02f;
            _inscription.maxVisibleCharacters = visible;
            _inscription.alpha = power;
            for (int i = 0; i < _lightFrame.Length; i++)
            {
                var color = _litColors[i];
                color.a = (byte)(color.a * power);
                _lightFrame[i] = color;
            }
            _lights.colors32 = _lightFrame;
        }

        private static void AddSurface(Transform parent, string name, Mesh mesh, Material ink, int order)
        {
            var surface = new GameObject(name);
            surface.transform.SetParent(parent, false);
            surface.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = surface.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ink;
            renderer.sortingOrder = order;
        }

        private void OnDestroy()
        {
            if (_lights) Destroy(_lights);
        }
    }
}
