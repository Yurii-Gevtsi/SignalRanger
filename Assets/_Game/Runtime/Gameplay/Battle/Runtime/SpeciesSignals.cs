using System.Collections.Generic;
using Game.Gameplay.Battle.Domain;
using UnityEngine;

namespace Game.Gameplay.Battle.Runtime
{
    // One transient mesh for the whole encounter. All coordinates are in battle space.
    [DefaultExecutionOrder(150)] // Sample palms and feet after pose and weapon updates.
    [RequireComponent(typeof(MeshRenderer), typeof(MeshFilter))]
    internal sealed class SpeciesSignals : MonoBehaviour
    {
        private readonly List<Vector3> _points = new();
        private readonly List<Color> _colors = new();
        private readonly List<int> _indices = new();
        private readonly List<(BattleUnitState source, BattleUnitState target, float until)> _bolts = new();
        private static readonly Color Blue = new(.08f,.82f,1);
        private static readonly Color Ink = new(.035f,.09f,.18f);
        private Mesh _mesh;

        internal void Initialize(Material ink)
        {
            _mesh = new Mesh { name = "Species signals" };
            _mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = GetComponent<MeshRenderer>();
            renderer.sharedMaterial = ink;
            renderer.sortingOrder = 33;
        }

        private void OnDestroy() { if (_mesh) Destroy(_mesh); }

        internal void Pulse(BattleUnitState robot, BattleUnitState target) =>
            _bolts.Add((robot, target, Time.time + .42f));


        internal void DrawGrip(Vector2 center, float h, int facing, float remaining)
        {
            var pos = center - Vector2.right * (facing * h * .63f);
            var tip = Vector2.up * (.45f * h);
            Line(pos-tip, pos+tip, .158f*h, new Color(.64f,.82f,.93f));
            Line(pos-tip, pos+tip, .132f*h, Ink);
            for (int i = 0; i < 5; i++)
            {
                var y = pos + Vector2.up * ((i-2)*.17f*h);
                var color = i >= remaining ? new Color(.14f,.24f,.34f) :
                    remaining <= 2 ? new Color(1,.65f,.12f) : Blue;
                Line(y - tip*.15f, y + tip*.15f, .092f*h, color);
            }
        }

        internal void DrawFall(Vector2 center, float h, int facing)
        {
            Vector2 At(float x, float y) => center + new Vector2(x*facing,y)*h;
            for (int i = 0; i < 3; i++)
            {
                float x = i == 0 ? -.31f : i == 1 ? -.2f : .31f;
                float y = .4f + Mathf.Repeat(Time.time * 2 + .14f*i, .22f);
                Triangle(At(x-.018f,y), At(x+.018f,y), At(x,y+.39f), new Color(.92f,1,1,.84f));
            }
        }

        private readonly List<(Game.Core.RoundFighterRig rig, float strength)> _impulses = new();

        internal void QueueImpulse(Game.Core.RoundFighterRig rig, float remaining) =>
            _impulses.Add((rig, Mathf.Clamp01(remaining / .25f)));

        private void Jet(Game.Core.RoundFighterRig rig, bool hand, bool near, float strength)
        {
            Vector2 origin = rig.ImpulseOutlet(hand, near);
            float side = Mathf.Sign(origin.x - rig.transform.position.x);
            float radius = rig.Height * (hand ? .055f : .062f) * (.52f + .48f * strength);
            float length = rig.Height * (hand ? .197f : .22f) * (.28f + .72f * strength);
            var axis = new Vector2(side * (hand ? .108f : .026f), -1f);
            var cross = Vector2.Perpendicular(axis);
            float alpha = Mathf.Min(1, 1.5f * strength);

            // Small local halo, a short cyan plume, and a bright core at the outlet.
            var halo = origin + axis * radius * .54f;
            var bright = new Color(.16f,.81f,1,.68f * alpha);
            var edge = new Color(.05f,.42f,1,0);
            for (int i = 0; i < 16; i++)
            {
                var a = Vector2.Scale(Dir(i * Mathf.PI / 8), new Vector2(2.25f,2.65f)) * radius;
                var b = Vector2.Scale(Dir((i+1) * Mathf.PI / 8), new Vector2(2.25f,2.65f)) * radius;
                Gradient(halo, halo+a, halo+b, bright, edge, edge);
            }
            var blue = new Color(.025f,.65f,1,.96f*alpha);
            var white = new Color(.88f,1,1,alpha);
            var l = origin - cross*radius;
            var r = origin + cross*radius;
            var mid = origin + axis * (length*.38f);
            var ml = mid - cross*radius*.71f;
            var mr = mid + cross*radius*.71f;
            Gradient(l, r, mr, white, white, blue);
            Gradient(l, mr, ml, white, blue, blue);
            Gradient(ml, mr, origin+axis*length, blue, blue, edge);
            Gradient(origin-cross*radius*.65f, origin+cross*radius*.65f, origin+axis*(length*.72f),
                white, white, new Color(.55f,.99f,1,.32f*alpha));
            Oval(origin, radius, radius*.27f, white);
        }

        private void LateUpdate()
        {
            foreach (var (rig, strength) in _impulses)
            {
                if (!rig || !rig.isActiveAndEnabled) continue;
                Jet(rig, true, true, strength);
                Jet(rig, true, false, strength);
                Jet(rig, false, true, strength);
                Jet(rig, false, false, strength);
            }
            _impulses.Clear();
            for (int i = _bolts.Count - 1; i >= 0; i--)
            {
                var bolt = _bolts[i];
                if (Time.time > bolt.until) { _bolts.RemoveAt(i); continue; }
                Vector2 from = bolt.source.Position, to = bolt.target.Position;
                var axis = (to-from).normalized;
                var normal = Vector2.Perpendicular(axis);
                var last = from + axis * .33f;
                float phase = Mathf.Floor(Time.time * 22);
                for (int j = 1; j <= 10; j++)
                {
                    var next = Vector2.Lerp(from + axis*.33f, to - axis*.23f, j*.1f);
                    if (j < 10) next += normal * (.13f * Mathf.Sin(j*2.44f + phase));
                    Line(last, next, .078f, new Color(.12f,.64f,1,.56f));
                    Line(last, next, .045f, Blue);
                    Line(last, next, .021f, Color.white);
                    last = next;
                }
                for (int j = 0; j < 8; j++)
                {
                    var ray = Dir(j * .7854f + phase);
                    Line(last + ray*.06f, last + ray*(j%2 == 0 ? .25f : .16f), .031f, j%2==0 ? Blue : Color.white);
                }
            }
            if (_mesh.vertexCount == 0 && _points.Count == 0) return;
            _mesh.Clear();
            _mesh.SetVertices(_points);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_indices, 0);
            _points.Clear();
            _colors.Clear();
            _indices.Clear();
        }

        private static Vector2 Dir(float a) => new(Mathf.Cos(a), Mathf.Sin(a));

        private void Oval(Vector2 center, float w, float h, Color color)
        {
            Vector2 Edge(int i) => center + Vector2.Scale(Dir(i * Mathf.PI / 12), new Vector2(w,h));
            for (int i = 0; i < 24; i++) Triangle(center, Edge(i), Edge(i+1), color);
        }

        private void Line(Vector2 a, Vector2 b, float width, Color color)
        {
            var side = Vector2.Perpendicular((b-a).normalized) * (width*.5f);
            Triangle(a-side, a+side, b+side, color);
            Triangle(b+side, b-side, a-side, color);
        }

        private void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color) =>
            Gradient(a, b, c, color, color, color);

        private void Gradient(Vector2 a, Vector2 b, Vector2 c, Color ca, Color cb, Color cc)
        {
            int index = _points.Count;
            _points.Add(a); _points.Add(b); _points.Add(c);
            _colors.Add(ca); _colors.Add(cb); _colors.Add(cc);
            _indices.Add(index); _indices.Add(index+1); _indices.Add(index+2);
        }
    }
}
