using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay.Battle.Runtime
{
    // Point attachments follow individual sprite parts, while flames and smoke stay upright.
    internal sealed class BurnContactVisual : MonoBehaviour
    {
        private const int MaxSites = 3;
        private const int Frames = 24;
        private static Sprite[] _flame;
        private static Sprite[] _smoke;
        private readonly Site[] _sites = new Site[MaxSites];
        private readonly List<Vector2> _outline = new();
        private int _count;
        private bool _smolder;
        private float _elapsed;

        public bool IsSmoldering => _smolder;

        private struct Site
        {
            public SpriteRenderer Body;
            public Vector2 LocalPoint;
            public SpriteRenderer Effect;
        }

        public void Bind(SpriteRenderer[] parts, float hitOffsetX)
        {
            var bounds = new Bounds();
            var found = false;
            foreach (var part in parts)
            {
                if (!HasArt(part)) continue;
                if (!found) bounds = part.bounds;
                else bounds.Encapsulate(part.bounds);
                found = true;
            }
            if (!found) return;

            var first = Mathf.Clamp(Mathf.InverseLerp(bounds.min.x, bounds.max.x,
                transform.position.x + hitOffsetX), 0.22f, 0.78f);
            var opposite = first < 0.5f ? 0.78f : 0.22f;
            var middle = (first + opposite) * 0.5f;
            var height = Mathf.Min(bounds.size.y * 0.80f, bounds.size.x * 0.66f);
            for (var i = 0; i < MaxSites; i++)
            {
                var fraction = i == 0 ? first : i == 1 ? opposite : middle;
                var x = Mathf.Lerp(bounds.min.x, bounds.max.x, fraction);
                var bestY = float.NegativeInfinity;
                SpriteRenderer carrier = null;
                foreach (var part in parts)
                {
                    if (!HasArt(part) || x < part.bounds.min.x || x > part.bounds.max.x) continue;
                    var y = SurfaceY(part, x);
                    if (y <= bestY) continue;
                    bestY = y;
                    carrier = part;
                }
                if (carrier == null)
                {
                    // Multipart skins may have a gap between the chosen columns.
                    foreach (var part in parts)
                    {
                        if (!HasArt(part)) continue;
                        var sampleX = part.bounds.center.x;
                        var y = SurfaceY(part, sampleX);
                        if (float.IsNegativeInfinity(y)) continue;
                        if (carrier != null && Mathf.Abs(sampleX - x) >= Mathf.Abs(carrier.bounds.center.x - x)) continue;
                        bestY = y;
                        carrier = part;
                    }
                    if (carrier == null) continue;
                    x = carrier.bounds.center.x;
                }
                var contact = new Vector3(x, bestY - carrier.bounds.size.y * 0.05f, carrier.transform.position.z);
                var site = _sites[i];
                site.Body = carrier;
                site.LocalPoint = Mirror(carrier, carrier.transform.InverseTransformPoint(contact));
                if (site.Effect == null)
                {
                    site.Effect = new GameObject("Burn Contact").AddComponent<SpriteRenderer>();
                    site.Effect.transform.SetParent(transform, false);
                    site.Effect.sortingOrder = 28;
                    site.Effect.enabled = false;
                }
                site.Effect.transform.localScale = Vector3.one * (height * (1f - i * 0.12f));
                _sites[i] = site;
            }
        }

        private static bool HasArt(SpriteRenderer part) =>
            part != null && part.enabled && part.gameObject.activeInHierarchy && part.sprite != null;

        // Intersect a vertical line with the imported sprite outline, including rotations and flips.
        private float SurfaceY(SpriteRenderer part, float x)
        {
            var sprite = part.sprite;
            var outlines = sprite.GetPhysicsShapeCount();
            if (outlines == 0) return part.bounds.center.y + part.bounds.extents.y * 0.48f;
            var highest = float.NegativeInfinity;
            for (var shape = 0; shape < outlines; shape++)
            {
                sprite.GetPhysicsShape(shape, _outline);
                if (_outline.Count < 3) continue;
                var a = part.transform.TransformPoint(Mirror(part, _outline[_outline.Count - 1]));
                foreach (var vertex in _outline)
                {
                    var b = part.transform.TransformPoint(Mirror(part, vertex));
                    if ((a.x <= x && b.x > x) || (b.x <= x && a.x > x))
                        highest = Mathf.Max(highest, Mathf.Lerp(a.y, b.y, (x - a.x) / (b.x - a.x)));
                    a = b;
                }
            }
            return highest;
        }

        private static Vector2 Mirror(SpriteRenderer part, Vector2 p) =>
            new(part.flipX ? -p.x : p.x, part.flipY ? -p.y : p.y);

        public void SetState(int count, bool smolder)
        {
            if (_count == count && _smolder == smolder) return;
            if (_count == 0 || _smolder != smolder) _elapsed = 0f;
            _count = count;
            _smolder = smolder;
            enabled = count > 0;
            Draw();
        }

        private void LateUpdate()
        {
            _elapsed += Time.deltaTime;
            Draw();
        }

        private void Draw()
        {
            Sprite[] frames = null;
            if (_count > 0)
                frames = _smolder ? (_smoke ??= LoadFrames("smolder_atlas")) : (_flame ??= LoadFrames("flame_atlas"));
            var frame = Mathf.FloorToInt(_elapsed / (_smolder ? 0.08f : 0.04f));
            for (var i = 0; i < MaxSites; i++)
            {
                var site = _sites[i];
                if (site.Effect == null) continue;
                site.Effect.enabled = i < _count && HasArt(site.Body) && frames != null;
                if (!site.Effect.enabled) continue;
                site.Effect.transform.position = site.Body.transform.TransformPoint(Mirror(site.Body, site.LocalPoint));
                site.Effect.sprite = frames[(frame + i * 7) % Frames];
            }
        }

        private static Sprite[] LoadFrames(string name)
        {
            var texture = Resources.Load<Texture2D>("Visuals/Burn/" + name);
            if (texture == null) return null;
            var frames = new Sprite[Frames];
            var cell = texture.width / 6;
            var pivot = new Vector2(0.5f, 28f / 256f);
            for (var i = 0; i < Frames; i++)
            {
                var rect = new Rect(i % 6 * cell, (3 - i / 6) * cell, cell, cell);
                frames[i] = Sprite.Create(texture, rect, pivot, cell, 0, SpriteMeshType.FullRect);
            }
            return frames;
        }
    }
}
