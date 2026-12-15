using System.Collections.Generic;
using Game.Gameplay.Battle.Terrain;
using Game.Gameplay.Battle.Weapons;
using UnityEngine;

namespace Game.Gameplay.Battle.Runtime
{
    internal sealed class BattleImpactVisual : MonoBehaviour
    {
        internal enum Style { Explosion, Frost, Electric, Toxic }

        internal const float FrostBurstWidth = .42f;
        private const float Duration = .57f;
        private const int RingSides = 12;
        private const float CraterExplosionScale = 1.65f;
        private const float MinimumCraterExplosionScale = .40f;

        private readonly List<Vector3> _vertices = new(256);
        private readonly List<Color32> _colors = new(256);
        private readonly List<int> _triangles = new(720);
        private static Material _flashMaterial;
        private Mesh _mesh;
        private Vector2 _normal;
        private Vector2 _tangent;
        private Style _style;
        private Color _debris;
        private float _born;
        private float _scale;
        private float _rotation;
        private bool _surface;
        private bool _fighter;
        private bool _additiveFlash;

        internal static Style? ResolveStyle(string weaponId, SpiderElement spiderElement)
        {
            return weaponId switch
            {
                "weapon.fire-gun" => null,
                "weapon.emp" or "weapon.guardian-drone" or "weapon.laser-fence" or "weapon.electric-harpoon" => Style.Electric,
                "weapon.freeze" or "weapon.cryo-grenade" => Style.Frost,
                "weapon.toxic" => Style.Toxic,
                "weapon.spider-mine" when spiderElement == SpiderElement.Cold => Style.Frost,
                "weapon.spider-mine" when spiderElement == SpiderElement.Poison => Style.Toxic,
                _ => Style.Explosion
            };
        }

        internal void Initialize(Vector2 position, Vector2 normal, float impactRadius, float craterRadius, Style style,
            TerrainMaterial? material, bool fighter, Material renderMaterial)
        {
            transform.position = position;
            _normal = normal.sqrMagnitude > .01f ? normal.normalized : Vector2.up;
            _tangent = Vector2.Perpendicular(_normal);
            _surface = material.HasValue;
            _fighter = fighter;
            _style = style;
            // The flash's outer radius starts at .57 mesh units. Scale the whole effect so it
            // reaches the edge of the cut, including large charges whose crater radius is uncapped.
            _scale = style == Style.Explosion && craterRadius > 0f
                ? Mathf.Max(MinimumCraterExplosionScale, craterRadius * CraterExplosionScale)
                : Mathf.Clamp(.56f + .34f * impactRadius, .54f, 1.58f) * (fighter ? .78f : 1f);
            _rotation = Mathf.Sin(position.x * 7.4f + position.y * 5.9f) * .28f;
            _born = Time.time;
            _debris = material is TerrainMaterial.LightMetal or TerrainMaterial.Titanium
                ? new Color(.41f, .32f, .26f) : new Color(.44f, .24f, .11f);

            _mesh = new Mesh { name = "Impact effects" };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = renderMaterial;
            renderer.sortingOrder = 29;
            if (style == Style.Explosion)
            {
                if (!_flashMaterial && Resources.Load<Shader>("Visuals/BlastFlash") is Shader shader)
                    _flashMaterial = new Material(shader) { name = "Blast Flash Emission" };
                _additiveFlash = _flashMaterial != null;
                if (_additiveFlash) renderer.sharedMaterials = new[] { renderMaterial, _flashMaterial };
            }
            Draw(0f);
        }

        private void LateUpdate()
        {
            float age = Time.time - _born;
            if (age >= Duration)
            {
                Destroy(gameObject);
                return;
            }
            Draw(age);
        }

        private void Draw(float age)
        {
            _vertices.Clear();
            _colors.Clear();
            _triangles.Clear();

            switch (_style)
            {
                case Style.Explosion:
                    DrawExplosion(age);
                    break;
                case Style.Frost:
                    DrawFrost(age);
                    break;
                case Style.Electric:
                    DrawElectric(age);
                    break;
                case Style.Toxic:
                    DrawToxic(age);
                    break;
            }

            int particleIndexCount = _triangles.Count;
            if (_style == Style.Explosion) DrawExplosionFlash(age);
            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.subMeshCount = _additiveFlash ? 2 : 1;
            if (_additiveFlash)
            {
                _mesh.SetTriangles(_triangles, 0, particleIndexCount, 0, false);
                _mesh.SetTriangles(_triangles, particleIndexCount, _triangles.Count - particleIndexCount, 1, false);
                _mesh.RecalculateBounds();
            }
            else _mesh.SetTriangles(_triangles, 0);
        }

        private void DrawExplosion(float age)
        {
            DrawVapour(age, new Color(.29f, .27f, .25f), new Color(.53f, .48f, .42f),
                _fighter ? .63f : .95f, puffs: 10, sizeMultiplier: _fighter ? 1.17f : 1.32f);
            DrawEarth(age);

            const int embers = 6;
            float emberFade = FadeAfter(age, .045f, .25f);
            if (emberFade > 0f)
            {
                for (int i = 0; i < embers; i++)
                {
                    var direction = Spread(i, embers, 1.32f);
                    var point = direction * (.13f + age * (2.21f + .40f * (i % 5))) + Vector2.down * (2f * age * age);
                    var amber = Color.Lerp(new Color(1f, .74f, .30f), new Color(1f, .30f, .07f), age / .25f);
                    AddShard(point, direction, .085f + .018f * (i % 3), .036f, WithAlpha(amber, .82f * emberFade));
                }
            }

        }

        private void DrawExplosionFlash(float age)
        {
            float flash = FadeAfter(age, .052f, .132f);
            if (flash <= 0f) return;
            AddGlow(Vector2.zero, .57f + .64f * age, .48f + .55f * age, new Color(1f, .31f, .045f, .52f * flash));
            for (int i = 0; i < 5; i++)
            {
                var ray = Spread(i, 5, 1.83f);
                AddShard(ray * .29f, ray, .29f + .042f * (i % 3), .078f, new Color(1f, .62f, .13f, .59f * flash));
            }
            AddGlow(Vector2.zero, .33f, .275f, new Color(1f, .62f, .16f, .79f * flash));
            AddGlow(Vector2.zero, .227f, .193f, new Color(1f, .96f, .71f, flash));
        }

        private void DrawVapour(float age, Color shade, Color rim, float opacity, int puffs = 6, float sizeMultiplier = 1f)
        {
            age -= .021f;
            for (int i = 0; i < puffs; i++)
            {
                float time = age - .011f * (i % 3);
                if (time < 0f) continue;
                var drift = Spread(i, puffs, 1.23f) * (.15f + time * (.84f + .16f * (i % 3))) + Vector2.up * (.47f * time);
                float size = (.16f + (i % 3) * .038f + time * (.66f + .07f * (i % 3))) * sizeMultiplier;
                float alpha = opacity * Mathf.InverseLerp(-.03f, .059f, time) * FadeAfter(time, .13f, Duration - .037f);
                AddGlow(drift, size * 1.19f, size, WithAlpha(shade, alpha));
                AddGlow(drift + Vector2.up * (size * .27f), size * .82f, size * .72f, WithAlpha(rim, alpha * .63f));
            }
        }

        private void DrawEarth(float age)
        {
            float fade = FadeAfter(age, .19f, .46f);
            if (fade <= 0f) return;
            int count = _surface ? 10 : _fighter ? 5 : 6;
            for (int i = 0; i < count; i++)
            {
                var direction = Spread(i, count, 1.43f);
                var center = direction * (.06f + age * (1.7f + .34f * (i % 4))) + Vector2.down * (3.65f * age * age);
                float turn = i * 2.4f + (i % 2 == 0 ? 8f : -7f) * age;
                float size = (_surface ? .092f : .064f) + .019f * (i % 4);
                var color = Color.Lerp(_debris, new Color(.77f, .51f, .26f), .15f * (i % 4));
                AddEarthChip(center, turn, size, WithAlpha(color, fade), i);
            }
        }

        private void DrawFrost(float age)
        {
            DrawVapour(age, new Color(.46f, .73f, .89f), new Color(.80f, .96f, 1f), .53f);
            float flash = FadeAfter(age, 0f, .076f);
            if (flash > 0f)
            {
                AddGlow(Vector2.zero, .46f, .35f, new Color(.17f, .73f, 1f, flash));
                AddGlow(Vector2.zero, .20f, .17f, new Color(.83f, .98f, 1f, flash));
            }

            float fade = FadeAfter(age, .26f, .50f);
            if (fade <= 0f) return;
            for (int i = 0; i < 9; i++)
            {
                var direction = Spread(i, 9, 1.44f);
                var point = direction * (.14f + age * (1.65f + .32f * (i % 5))) + Vector2.down * (1.68f * age * age);
                var turn = (direction + _tangent * Mathf.Sin(i * 1.12f + 5f * age) * .32f).normalized;
                AddIceShard(point, turn, .19f + .076f * (i % 4), .065f + .022f * (i % 3), fade);
            }
        }

        private void DrawElectric(float age)
        {
            float flash = FadeAfter(age, 0f, .081f);
            if (flash > 0f)
            {
                AddGlow(Vector2.zero, .47f, .37f, new Color(.49f, .26f, 1f, .98f * flash));
                AddGlow(Vector2.zero, .18f, .16f, new Color(.61f, .96f, 1f, flash));
            }

            float fade = FadeAfter(age, .053f, .28f);
            if (fade <= 0f) return;
            for (int i = 0; i < 9; i++)
            {
                var direction = Spread(i, 9, 1.69f);
                var point = direction * (.09f + age * (2.2f + .46f * (i % 4)));
                var side = Vector2.Perpendicular(direction) * (i % 2 == 0 ? .078f : -.078f);
                var bend = point + direction * .09f + side;
                var tip = bend + direction * .09f - side * 1.38f;
                var tint = i % 2 == 0 ? new Color(.43f, .89f, 1f, fade) : new Color(.72f, .47f, 1f, fade);
                AddSegment(point, bend, .044f, tint);
                AddSegment(bend, tip, .032f, WithAlpha(tint, fade * .89f));
                AddGlow(bend, .058f, .052f, new Color(.75f, .97f, 1f, fade * .63f));
            }
        }

        private void DrawToxic(float age)
        {
            DrawVapour(age, new Color(.30f, .50f, .14f), new Color(.67f, .82f, .32f), .64f);
            float flash = FadeAfter(age, 0f, .11f);
            if (flash > 0f) AddGlow(Vector2.zero, .37f, .31f, new Color(.72f, .95f, .28f, flash));
            float fade = FadeAfter(age, .07f, .36f);
            if (fade <= 0f) return;
            for (int i = 0; i < 6; i++)
                AddGlow(Spread(i, 6, 1.3f) * (.12f + 2.2f * age) + Vector2.down * (2.8f * age * age),
                    .065f, .095f, new Color(.65f, .85f, .21f, fade));
        }

        private Vector2 Spread(int index, int count, float arc)
        {
            float angle = Mathf.Lerp(-arc, arc, (index + .5f) / count) + _rotation;
            return _normal * Mathf.Cos(angle) + _tangent * Mathf.Sin(angle);
        }

        private static float FadeAfter(float age, float from, float to) =>
            1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, age));

        private void AddEarthChip(Vector2 center, float rotation, float size, Color color, int seed)
        {
            const int Sides = 5;
            int start = _vertices.Count;
            AddVertex(center + Direction(rotation) * size * .11f, color);
            for (int side = 0; side < Sides; side++)
            {
                float angle = rotation + side * (2f * Mathf.PI / Sides);
                var offset = Direction(angle) * (size * (.63f + .15f * ((side + seed * 2) % 4)));
                var shade = offset.y > 0f ? new Color(.85f, .62f, .36f) : new Color(.20f, .105f, .057f);
                AddVertex(center + offset, WithAlpha(Color.Lerp(color, shade, .34f), color.a));
                AddTriangle(start, start + side + 1, start + (side + 1) % Sides + 1);
            }
        }

        private void AddIceShard(Vector2 point, Vector2 forward, float length, float width, float alpha)
        {
            var side = Vector2.Perpendicular(forward) * width;
            int start = _vertices.Count;
            AddVertex(point + forward * length, new Color(.85f, .98f, 1f, alpha));
            AddVertex(point + side, new Color(.18f, .55f, .79f, alpha));
            AddVertex(point - forward * (length * .30f), new Color(.24f, .65f, .91f, alpha));
            AddVertex(point - side, new Color(.43f, .86f, 1f, alpha));
            AddVertex(point + forward * (length * .21f) - side * .16f, new Color(.72f, .97f, 1f, alpha));
            for (int i = 0; i < 4; i++) AddTriangle(start + 4, start + i, start + (i + 1) % 4);
        }

        private void AddSegment(Vector2 from, Vector2 to, float width, Color color)
        {
            var normal = Vector2.Perpendicular((to - from).normalized) * (width * .5f);
            int start = _vertices.Count;
            AddVertex(from + normal, color);
            AddVertex(from - normal, color);
            AddVertex(to - normal * .46f, color);
            AddVertex(to + normal * .46f, color);
            AddTriangle(start, start + 1, start + 2);
            AddTriangle(start, start + 2, start + 3);
        }

        private void AddTriangle(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }

        private void AddGlow(Vector2 center, float width, float height, Color color)
        {
            int start = _vertices.Count;
            AddVertex(center, color);
            color.a = 0f;
            for (int i = 0; i < RingSides; i++)
            {
                var offset = Direction(i * (2f * Mathf.PI / RingSides));
                AddVertex(center + new Vector2(offset.x * width, offset.y * height), color);
                _triangles.Add(start);
                _triangles.Add(start + i + 1);
                _triangles.Add(start + (i + 1) % RingSides + 1);
            }
        }

        private void AddShard(Vector2 center, Vector2 forward, float length, float width, Color color)
        {
            var side = Vector2.Perpendicular(forward) * width * .5f;
            int start = _vertices.Count;
            AddVertex(center + forward * length * .55f, color);
            AddVertex(center + side, color);
            AddVertex(center - forward * length * .45f, WithAlpha(color, color.a * .35f));
            AddVertex(center - side, WithAlpha(Color.Lerp(color, Color.black, .25f), color.a));
            _triangles.Add(start);
            _triangles.Add(start + 1);
            _triangles.Add(start + 2);
            _triangles.Add(start);
            _triangles.Add(start + 2);
            _triangles.Add(start + 3);
        }

        private void AddVertex(Vector2 position, Color color)
        {
            if (_style == Style.Frost) position.x *= FrostBurstWidth;
            _vertices.Add(position * _scale);
            _colors.Add(color);
        }

        private static Vector2 Direction(float angle) => new(Mathf.Cos(angle), Mathf.Sin(angle));
        private static Color WithAlpha(Color color, float alpha) => new(color.r, color.g, color.b, alpha);

        private void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
        }
    }
}
