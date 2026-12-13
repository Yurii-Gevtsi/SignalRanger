using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay.Battle.Runtime
{
    internal sealed class ProjectileFlightTrail : MonoBehaviour
    {
        internal enum Style { Exhaust, Air, Electric }

        private const int MaxSamples = 96;
        private const int PuffSides = 10;
        private readonly List<Sample> _samples = new(MaxSamples);
        private readonly List<Vector3> _vertices = new(512);
        private readonly List<Color32> _colors = new(512);
        private readonly List<int> _triangles = new(768);
        private static Material _material;

        private Mesh _mesh;
        private Style _style;
        private Vector2 _previous;
        private float _carry;
        private float _spacing;
        private float _lifetime;
        private bool _tracking;
        private bool _finished;
        private int _sequence;

        private readonly struct Sample
        {
            public readonly Vector2 Position;
            public readonly Vector2 Direction;
            public readonly float Born;
            public readonly int Index;
            public readonly bool Confined;

            public Sample(Vector2 position, Vector2 direction, float born, int index, bool confined)
            {
                Position = position;
                Direction = direction;
                Born = born;
                Index = index;
                Confined = confined;
            }
        }

        internal void Initialize(Style style)
        {
            _style = style;
            (_spacing, _lifetime) = style switch
            {
                Style.Exhaust => (.09f, .58f),
                Style.Electric => (.24f, .29f),
                _ => (.27f, .21f)
            };
            _mesh = new Mesh { name = "Projectile flight trail" };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            if (!_material) _material = new Material(Shader.Find("Sprites/Default"));
            renderer.sharedMaterial = _material;
            renderer.sortingOrder = 28;
        }

        internal void Follow(Vector2 position, bool emitting = true, bool confined = false)
        {
            if (_finished) return;
            var delta = position - _previous;
            float distance = delta.magnitude;
            if (!emitting || !_tracking || distance > 3f)
            {
                _tracking = emitting;
                _previous = position;
                _carry = 0f;
                return;
            }
            if (distance < .0001f) return;

            var direction = delta / distance;
            float offset = _spacing - _carry;
            float now = Time.time;
            for (; offset <= distance; offset += _spacing)
            {
                if (_samples.Count == MaxSamples) _samples.RemoveAt(0);
                _samples.Add(new Sample(_previous + direction * offset, direction, now, _sequence++, confined));
            }
            _carry = distance + _spacing - offset;
            _previous = position;
        }

        internal void Finish() => _finished = true;

        private void LateUpdate()
        {
            float now = Time.time;
            int expired = 0;
            while (expired < _samples.Count && now - _samples[expired].Born >= _lifetime) expired++;
            if (expired > 0) _samples.RemoveRange(0, expired);
            if (_samples.Count == 0)
            {
                if (_finished) Destroy(gameObject);
                else if (_mesh.vertexCount > 0) _mesh.Clear();
                return;
            }

            _vertices.Clear();
            _colors.Clear();
            _triangles.Clear();
            foreach (var sample in _samples)
            {
                float age = (now - sample.Born) / _lifetime;
                float fade = 1f - Mathf.SmoothStep(0f, 1f, age);
                var side = Vector2.Perpendicular(sample.Direction);
                float sign = (sample.Index & 1) == 0 ? -1f : 1f;
                switch (_style)
                {
                    case Style.Exhaust:
                        float eddy = Mathf.Sin(sample.Index * 2.4f);
                        // The bore is only .24 units wide from its center to the wall.
                        var puff = sample.Confined
                            ? sample.Position + side * eddy * .018f + Vector2.up * (.02f * age)
                            : sample.Position + side * eddy * (.025f + .10f * age) + Vector2.up * (.23f * age);
                        float radius = sample.Confined
                            ? .095f + .07f * age
                            : (.135f + .24f * age) * (1f + .16f * eddy);
                        AddPuff(puff, radius, new Color(.29f, .31f, .37f, .53f * fade));
                        var warm = Color.Lerp(new Color(1f, .59f, .27f), new Color(.82f, .86f, .92f), Mathf.Clamp01(3f * age));
                        warm.a = .68f * fade;
                        AddPuff(puff - side * (sample.Confined ? .018f : .027f), radius * .74f, warm);
                        break;
                    case Style.Air:
                        var slip = sample.Position + side * sign * (.07f + .15f * age);
                        var end = slip + sample.Direction * .15f;
                        var tip = slip - sample.Direction * (.19f + .10f * age) + side * sign * .055f;
                        AddStreak(tip, end, .042f, new Color(.22f, .38f, .51f, .59f * fade));
                        AddStreak(tip, end, .025f, new Color(.89f, .98f, 1f, .86f * fade));
                        break;
                    case Style.Electric:
                        var spark = sample.Position + side * sign * (.05f + .27f * age);
                        var joint = spark - sample.Direction * .075f + side * sign * .076f;
                        AddStreak(spark + sample.Direction * .12f, joint, .061f, new Color(.48f, .27f, 1f, fade));
                        AddStreak(spark + sample.Direction * .12f, joint, .032f, new Color(.54f, .97f, 1f, fade));
                        AddStreak(joint, joint - sample.Direction * .14f - side * sign * .09f, .033f,
                            new Color(.78f, .64f, 1f, .9f * fade));
                        AddPuff(spark + side * sign * .13f, .055f, new Color(.66f, .93f, 1f, fade));
                        break;
                }
            }
            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_triangles, 0);
        }

        private void AddStreak(Vector2 from, Vector2 to, float width, Color color)
        {
            var midpoint = Vector2.Lerp(from, to, .66f);
            var normal = Vector2.Perpendicular((to - from).normalized) * width * .5f;
            int index = _vertices.Count;
            var transparent = color;
            transparent.a = 0f;
            AddVertex(from, transparent);
            AddVertex(midpoint - normal, color);
            AddVertex(to, color);
            AddVertex(midpoint + normal, color);
            AddTriangle(index, index + 1, index + 2);
            AddTriangle(index, index + 2, index + 3);
        }

        private void AddPuff(Vector2 center, float radius, Color color)
        {
            int index = _vertices.Count;
            AddVertex(center, color);
            color.a = 0f;
            for (int i = 0; i < PuffSides; i++)
            {
                float angle = i * (2f * Mathf.PI / PuffSides);
                AddVertex(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, color);
                AddTriangle(index, index + i + 1, index + (i + 1) % PuffSides + 1);
            }
        }

        private void AddVertex(Vector2 position, Color color)
        {
            _vertices.Add(position);
            _colors.Add(color);
        }

        private void AddTriangle(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }

        private void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
        }
    }
}
