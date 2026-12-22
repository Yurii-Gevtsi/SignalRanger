using System;
using System.Collections.Generic;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Terrain;
using UnityEngine;

namespace Game.Gameplay.Battle.Runtime
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    internal sealed partial class ElementalSurfaceVisual : MonoBehaviour
    {
        private const float FrostSurfaceWidth = .50f;
        private readonly List<Vector3> _vertices = new();
        private readonly List<Color> _colors = new();
        private readonly List<int> _triangles = new();
        private ElementalGroundImpact _impact;
        private TerrainGrid _grid;
        private Func<int, bool> _active;
        private Mesh _mesh;
        private float _started;
        private float _cooled = -1f;
        private bool Frost => _impact.Element == GroundElement.Frost;

        internal void Initialize(ElementalGroundImpact impact, TerrainGrid grid, Func<int, bool> active, Material ink)
        {
            _impact = impact;
            _grid = grid;
            _active = active;
            _started = Time.time;
            _mesh = new Mesh { name = gameObject.name };
            _mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            var art = GetComponent<MeshRenderer>();
            art.sharedMaterial = ink;
            art.sortingOrder = 31;
        }

        private void LateUpdate()
        {
            if (_weather != null)
            {
                if (_weather.Meteors != null && !_weather.Result.IsFinished) DrawMeteors(_weather.Meteors);
                else if (_weather.Rain != null && !_weather.Result.IsFinished) DrawRain();
                else DrawFront();
                return;
            }
            var age = Time.time - _started;
            const float burstDuration = 1.05f;
            if (_cooled < 0f && !_active(_impact.FieldId)) _cooled = Time.time;
            var opacity = _cooled < 0f ? 1f : Mathf.Clamp01(1f - (Time.time - _cooled) / 0.34f);
            if (age >= burstDuration && opacity == 0f)
            {
                Destroy(gameObject);
                return;
            }

            _vertices.Clear();
            _colors.Clear();
            _triangles.Clear();
            if (_impact.FieldId != 0 && opacity > 0f) AddSurface(age, opacity);
            if (age < burstDuration) AddCloud(age / burstDuration);
            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_triangles, 0);
        }

        private void AddSurface(float age, float opacity)
        {
            var radius = _impact.Radius;
            var extent = radius * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / 0.28f));
            var center = _impact.Floor;
            const float step = 0.096f;
            var previous = -1;
            var previousFrostTrace = -1;
            for (var column = -Mathf.FloorToInt(radius / step); column * step <= extent; column++)
            {
                var offset = column * step;
                var x = center.x + offset;
                if (offset < -extent || !BattleSimulation.TrySampleElementalFloor(_grid, center, radius, x, out var floor))
                {
                    previous = -1;
                    previousFrostTrace = -1;
                    continue;
                }
                var mask = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((extent - Mathf.Abs(offset)) / 0.27f));
                if (Frost)
                {
                    previousFrostTrace = AddFrostTrace(previousFrostTrace, x, floor, mask * opacity);
                    float iceMask = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((extent * FrostSurfaceWidth - Mathf.Abs(offset)) / .13f));
                    previous = iceMask > 0f ? AddIceColumn(previous, x, floor, iceMask, opacity, column) : -1;
                    continue;
                }
                var wave = Mathf.Sin(x * 6.4f - age * 2.2f);
                var level = (0.064f + 0.034f * Mathf.PerlinNoise(x * 2.9f, 1f) + 0.018f * wave) * mask;
                var edge = new Vector2(x, floor + level);
                var segment = _vertices.Count;
                var alpha = mask * opacity;
                Vertex(new Vector2(x, floor - 0.075f * mask), new Color(.09f,.29f,.12f,0));
                Vertex(new Vector2(x, floor + level * .20f), new Color(.13f,.46f,.15f,alpha * .93f));
                Vertex(edge, new Color(.60f,.89f,.18f,alpha * .94f));
                if (previous >= 0)
                {
                    Triangle(previous, previous + 1, segment);
                    Triangle(segment, previous + 1, segment + 1);
                    Triangle(previous + 1, previous + 2, segment + 1);
                    Triangle(segment + 1, previous + 2, segment + 2);
                    if (wave > 0.28f)
                        Facet(_vertices[previous + 2], edge, edge - Vector2.up * level * .32f,
                            new Color(.86f,1f,.50f,alpha * wave * .8f));
                }
                previous = segment;

                if (column % 4 != 0 || mask < 0.38f) continue;
                var cycle = Fract(age * .82f + column * .38197f);
                var swell = Mathf.Sin(Mathf.PI * cycle);
                var bubble = edge + Vector2.up * (.018f + .08f * cycle);
                var size = new Vector2(.069f,.057f) * swell;
                Puff(bubble, size, new Color(.29f,.65f,.10f,alpha * swell));
                Puff(bubble + size * .21f, size * .42f, new Color(.88f,1f,.57f,alpha * swell));
            }
        }

        private int AddFrostTrace(int previous, float x, float floor, float opacity)
        {
            int segment = _vertices.Count;
            Vertex(new Vector2(x, floor + .012f), new Color(.39f, .73f, .93f, .28f * opacity));
            Vertex(new Vector2(x, floor + .050f), new Color(.67f, .89f, 1f, 0f));
            if (previous >= 0)
            {
                Triangle(previous, previous + 1, segment);
                Triangle(previous + 1, segment + 1, segment);
            }
            return segment;
        }

        private int AddIceColumn(int last, float x, float floor, float mask, float opacity, int column)
        {
            // Opaque blue core with a lighter frosted rim, shared with environmental ice.
            var grain = Mathf.PerlinNoise(x * 3.7f, 1.8f);
            var depth = (0.14f + 0.12f * grain) * mask;
            var lip = (0.035f + 0.037f * grain) * mask;
            var alpha = mask * opacity;
            var strip = _vertices.Count;
            Vertex(new Vector2(x, floor - depth), new Color(.08f,.32f,.66f,alpha));
            Vertex(new Vector2(x, floor - depth * .72f), new Color(.28f,.67f,.96f,alpha));
            Vertex(new Vector2(x, floor - depth * .14f), new Color(.72f,.93f,1f,alpha));
            Vertex(new Vector2(x, floor + lip), new Color(.96f,.99f,1f,alpha));
            if (last < 0) return strip;
            for (var row = 0; row < 3; row++)
            {
                Triangle(last + row, last + row + 1, strip + row);
                Triangle(strip + row, last + row + 1, strip + row + 1);
            }

            var a = (Vector2)_vertices[last + 2];
            var b = (Vector2)_vertices[strip + 2];
            var glint = Mathf.PerlinNoise(x * 5f, 3.2f);
            Facet(a, b, b - Vector2.up * (0.04f + 0.045f * grain) * mask,
                new Color(0.85f, 0.97f, 1f, glint * 0.55f * alpha));
            if (Fract(column * 0.381966f) < 0.32f)
            {
                var joint = Vector2.Lerp(a,b,0.28f) - Vector2.up * depth * 0.32f;
                var end = b - Vector2.up * depth * 0.68f;
                var silver = new Color(0.77f, 0.93f, 1f, alpha * 0.79f);
                Facet(a, joint + Vector2.right * 0.012f, joint, silver);
                Facet(joint, joint + Vector2.right * 0.012f, end, silver);
            }
            return strip;
        }

        private void AddCloud(float time)
        {
            var spread = 1f - (1f - time) * (1f - time);
            var alpha = Mathf.SmoothStep(0.95f, 0f, Mathf.Clamp01((time - 0.16f) / 0.84f));
            var origin = _impact.Point + Vector2.up * 0.07f;
            float width = Frost ? BattleImpactVisual.FrostBurstWidth : 1f;
            if (time < 0.35f)
            {
                var flash = Frost ? new Color(0.85f, 0.99f, 1f) : new Color(0.89f, 1f, 0.41f);
                flash.a = (1f - time / 0.35f) * 0.87f;
                Puff(origin, new Vector2(0.22f * width, 0.20f) * (1f + 2f * spread), flash);
            }
            for (var i = 0; i < 9; i++)
            {
                var seed = Fract(i * 0.618f + 0.21f);
                var x = (i / 4f - 1f) * _impact.Radius * (0.22f + 0.72f * spread) * width;
                var y = (0.20f + seed * 0.54f) * spread;
                if (!Frost)
                {
                    x += .14f * Mathf.Sin(i * 2.1f + spread * 4f) * spread;
                    y = (.20f + seed * .92f) * spread * spread;
                }
                var cloud = Frost
                    ? Color.Lerp(new Color(0.27f, 0.62f, 0.96f), new Color(0.82f, 0.98f, 1f), seed)
                    : Color.Lerp(new Color(0.11f, 0.49f, 0.19f), new Color(0.75f, 0.96f, 0.31f), seed);
                cloud.a = alpha * 0.79f;
                var size = Mathf.Lerp(0.11f, 0.33f + seed * 0.19f, spread);
                var p = origin + new Vector2(x, y);
                Puff(p, new Vector2(size * 1.35f * width, size), cloud);
                if (!Frost)
                {
                    var drop = origin + new Vector2((i / 4f - 1f) * _impact.Radius * .76f * spread,
                        (.30f + seed * .48f) * 4f * time * (1f-time));
                    Puff(drop, new Vector2(.044f,.067f), new Color(.72f,.98f,.24f,alpha * .83f));
                    continue;
                }
                var shard = p + Vector2.up * (0.10f + seed * 0.29f) * spread;
                var light = new Color(0.86f, 1f, 1f, alpha);
                Facet(shard + Vector2.left * (0.043f * width), shard + Vector2.up * 0.12f,
                    shard + Vector2.right * (0.043f * width), light);
            }
        }

        private static float Fract(float value) => value - Mathf.Floor(value);

        private void Puff(Vector2 center, Vector2 size, Color color)
        {
            const int segments = 14;
            var start = _vertices.Count;
            Vertex(center, color);
            for (var i = 0; i < segments; i++)
            {
                var angle = i * (2f * Mathf.PI / segments);
                var delta = Vector2.Scale(size, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)));
                Vertex(center + delta * 0.61f, color);
                Vertex(center + delta, new Color(color.r, color.g, color.b, 0f));
            }
            for (var i = 0; i < segments; i++)
            {
                var a = start + 1 + 2 * i;
                var b = start + 1 + 2 * ((i + 1) % segments);
                Triangle(start, a, b);
                Triangle(a, a + 1, b);
                Triangle(b, a + 1, b + 1);
            }
        }

        private void Facet(Vector2 a, Vector2 b, Vector2 c, Color ink)
        {
            var start = _vertices.Count;
            Vertex(a, ink);
            Vertex(b, ink);
            Vertex(c, ink);
            Triangle(start, start + 1, start + 2);
        }

        private void Vertex(Vector2 point, Color color)
        {
            _vertices.Add(point);
            _colors.Add(color);
        }

        private void Triangle(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
