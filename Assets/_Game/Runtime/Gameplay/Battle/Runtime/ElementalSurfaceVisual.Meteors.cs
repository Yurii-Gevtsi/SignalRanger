using Game.Gameplay.Battle.Simulation;
using UnityEngine;

namespace Game.Gameplay.Battle.Runtime
{
    internal sealed partial class ElementalSurfaceVisual
    {
        private static readonly Color Amber = new(1,.64f,.045f);
        private static readonly Color Umber = new(.52f,.15f,.03f);
        private static readonly Color Basalt = new(.12f,.105f,.15f);
        private static readonly Vector2[] Rock =
        {
            new(.94f,.42f), new(.4f,.91f), new(-.34f,.98f), new(-.86f,.53f),
            new(-1,-.19f), new(-.63f,-.79f), new(.08f,-.98f), new(.73f,-.71f), new(1,-.14f)
        };

        private void DrawMeteors(MeteorShower shower)
        {
            _vertices.Clear();
            _triangles.Clear();
            _colors.Clear();
            if (shower.Warning || shower.Resolving)
            foreach (var path in shower.Paths)
            {
                if (!path.Hits) continue;
                float t = shower.Elapsed - path.Arrival;
                if (shower.Warning || shower.WaitingForMotion) Predict(path, shower.Direction, true);
                else if (!path.Landed)
                {
                    Predict(path, shower.Direction, false);
                    float travel = Mathf.Clamp01(-t / .56f);
                    if (travel < 1)
                        Incoming(path.Point - shower.Direction * (travel * 9f + path.Size*.13f),
                            shower.Direction, path.Size*.21f, travel);
                }
                else if (t < .96f) Burst(path, t);
            }
            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_triangles,0);
        }

        private static Vector2 Polar(float a) => new(Mathf.Cos(a),Mathf.Sin(a));

        private void Predict(MeteorPath path, Vector2 down, bool warning)
        {
            var center = path.Point;
            // Sample the same circle that removes solid cells, including ceilings and steps.
            const int steps = 72;
            for (int i=0;i<steps;i++)
            {
                float a = i * Mathf.PI * 2 / steps;
                Vector2 p = center + Polar(a)*path.Radius;
                if (!_grid.IsSolidWorld(p) || (i%3)==2) continue;
                Vector2 q = center + Polar(a+.091f)*path.Radius;
                Stroke(p,q,.042f,Umber);
                Stroke(p,q,.022f,Core);
            }
            float ring = .34f + .085f * path.Size;
            for (int i=0;i<32;i++)
            {
                if (i%8==0 || i%8==7) continue;
                float a = i*Mathf.PI/16;
                var p = center + Polar(a)*ring;
                var q = center + Polar(a+.2f)*ring;
                Stroke(p,q,.049f,Umber);
                Stroke(p,q,.028f,Amber);
            }
            for (int i=0;i<4;i++)
            {
                var n = Polar(i*Mathf.PI/2);
                Stroke(center,center+n*.25f,.049f,Umber);
                Stroke(center,center+n*.25f,.026f,Core);
                Stroke(center+n*ring*.8f,center+n*ring*1.25f,.033f,Core);
            }
            if (!warning) return;
            float length = 2.1f;
            foreach (var team in _weather.State.Teams)
            foreach (var unit in team.Units)
                if (!unit.IsDefeated && Mathf.Abs(unit.Position.x - center.x)<2 && Mathf.Abs(unit.Position.y-center.y)<1.25f)
                    length = 3.12f;
            for (float d = ring+.25f; d<length-.55f; d+=.26f)
            {
                var p = center-down*d;
                Stroke(p,p-down*.115f,.04f,Umber);
                Stroke(p,p-down*.115f,.025f,Amber);
            }
            Vector2 badge = center-down*length;
            void Edge(float s, Color c) => Facet(badge+Vector2.up*s,badge+new Vector2(.96f,-.65f)*s,
                badge+new Vector2(-.96f,-.65f)*s,c);
            Edge(.54f, Umber);
            Edge(.5f, Color.Lerp(Hot,Core,.57f+.4f*Mathf.Cos(Time.time*5)));
            Edge(.42f, new Color(.28f,.12f,.07f));
            var rock = badge+down*.09f;
            var side = Vector2.Perpendicular(down)*.13f;
            Facet(rock+side,rock-side,rock-down*.37f,Amber);
            Puff(rock,Vector2.one*.17f,Core);
            Puff(rock,Vector2.one*.09f,Umber);
        }

        private void Incoming(Vector2 center, Vector2 down, float r, float progress)
        {
            Vector2 side = Vector2.Perpendicular(down);
            for (int i=1; i<=7; i++)
            {
                float k = i/7f;
                Puff(center-down*(k*6*r),Vector2.one*r*(.7f+.2f*k),new Color(.27f,.23f,.26f,.25f*(1-k)));
            }
            Puff(center,Vector2.one*r*1.65f,new Color(1,.32f,.04f,.44f));
            void Tail(float width, float length, Color color) =>
                Facet(center-side*r*width,center+side*r*width,center-down*r*length,color);
            Tail(1.07f,5.1f,new Color(.92f,.21f,.025f,.84f));
            Tail(.96f,4.1f,Amber);
            Tail(.82f,3.3f,Core);
            for (int i=0;i<7;i++)
            {
                float k = Fract(progress*2.1f+i*.618f);
                var spark = center - down*(.8f+3*k)*r + side*(i%2==0?1:-1)*r*(.55f+k*.8f);
                Stroke(spark,spark-down*r*.48f,.023f,Amber);
            }
            float angle = progress*2.4f;
            Vector2 At(float x,float y) => center + (Polar(angle)*x+Vector2.Perpendicular(Polar(angle))*y)*r;
            Vector2 Rim(int i) => At(Rock[i%9].x,Rock[i%9].y);
            Vector2 core = At(-.18f,.13f);
            for (int i=0;i<9;i++)
            {
                float light = .4f+.26f*Rock[i].y-.2f*Rock[i].x;
                Facet(core,Rim(i),Rim(i+1),Color.Lerp(Basalt,new Color(.54f,.44f,.41f),light));
                Stroke(Rim(i),Rim(i+1),.026f,Basalt);
            }
            void Seam(Vector2 a,Vector2 b)
            {
                Stroke(a,b,r*.065f,Hot);
                Stroke(a,b,r*.028f,Amber);
            }
            Seam(Rim(3),core);
            Seam(core,At(.34f,.02f));
            Seam(At(.34f,.02f),Rim(0));
            Seam(core,At(-.24f,-.45f));
            Seam(At(-.24f,-.45f),Rim(6));
        }

        private void Burst(MeteorPath path,float t)
        {
            var p = path.Point;
            float radius = path.Radius;
            float fade = Mathf.Clamp01(1-t/.6f);
            float shock = Mathf.Sqrt(Mathf.Clamp01(t/.46f));
            for (int i=0; i<64; i++)
            {
                var v = Polar(i*Mathf.PI/32);
                var w = Polar((i+1)*Mathf.PI/32);
                var lip = p + v*radius;
                if (_grid.IsSolidWorld(lip+v*.06f))
                {
                    Stroke(lip,p+w*radius,.071f,new Color(1,.27f,0,fade));
                    Stroke(lip,p+w*radius,.034f,new Color(1,.83f,.19f,fade));
                }
                float range = radius*1.22f*shock;
                Stroke(p+v*range,p+w*range,.034f,new Color(1,.87f,.64f,.84f*(1-shock)));
            }
            float flash = Mathf.Clamp01(1-t/.32f);
            Puff(p,Vector2.one*radius*(1-flash*.65f),new Color(1,.33f,.035f,flash*.86f));
            for (int i=0;i<11;i++)
            {
                float seed = Fract(i*.618f);
                var dir = Polar(.18f+2.78f*i/10);
                var side = Vector2.Perpendicular(dir);
                var eject = dir * radius*(.45f+seed*.72f);
                Facet(p-side*.14f,p+side*.14f,p+eject*flash,new Color(1,.81f,.22f,flash));
                var stone = p+eject*(t*3.3f)-Vector2.up*(t*t*6f);
                float size = (.07f+.1f*seed)*fade;
                Facet(stone+dir*size,stone+side*size,stone-side*size, new Color(.98f,.62f,.24f));
                Facet(stone-dir*size,stone+side*size,stone-side*size, new Color(.42f,.21f,.13f));
                Puff(p+eject*(1-fade),Vector2.one*(.12f+.33f*t),new Color(.91f,.68f,.45f,fade*.53f));
            }
        }
    }
}
