using UnityEngine;

namespace Game.Gameplay.Battle.Runtime
{
    internal sealed partial class ElementalSurfaceVisual
    {
        private static readonly Color AcidEdge = new(.12f,.41f,.055f);
        private static readonly Color Acid = new(.57f,.91f,.035f);
        private static readonly Color AcidLight = new(.89f,1,.26f);

        private void AcidColumn(int index, Vector2 last, Vector2 p, bool connected, float elapsed, float now)
        {
            float seed = Fract(index*.381966f);
            if (connected)
            {
                float width = _forecast ? .035f : .069f + .016f * Mathf.Sin(now*3+index*.83f);
                Stroke(last,p,width,AcidEdge);
                Stroke(last,p,width*.79f,Acid);
                var lift = Vector2.up * width*.46f;
                Stroke(last+lift,p+lift,width*.22f,AcidLight);
            }
            if (_forecast) return;
            if (index%4 == 0)
            {
                float age = Fract(now*.88f+seed);
                float r = (.045f + .068f*seed)*Mathf.Sin(age*Mathf.PI);
                var bead = p + Vector2.up * (.035f + age*age*.22f);
                Puff(bead,Vector2.one*r*1.25f,AcidEdge);
                Puff(bead,Vector2.one*r,Acid);
                Puff(bead+new Vector2(-.25f,.29f)*r,Vector2.one*r*.34f,AcidLight);
            }
            if (elapsed >= 1.45f || index%2 != 0) return;
            float t = Fract(elapsed*1.72f+seed);
            float height = (1-t)*8;
            if (height > (1.45f-elapsed)*14) return;
            var drop = p + Vector2.up*height;
            float radius = .036f+.024f*seed;
            var tip = drop + Vector2.up*(.48f+seed*.63f);
            Facet(drop-Vector2.right*radius,tip,drop+Vector2.right*radius,Acid);
            Puff(drop,new Vector2(radius,radius*1.6f),AcidLight);
            if (t < .24f)
                Puff(p+new Vector2((seed-.5f)*t*3,t*3.5f*(1-4*t)),Vector2.one*.05f,Acid);
        }

        private void Vapor(Vector2 p, float fade, int seed)
        {
            var prev = p + Vector2.up * fade*.57f;
            for (int i=1;i<=10;i++)
            {
                var q = p + new Vector2(.08f*Mathf.Sin(i*.53f+fade*4+seed),fade*.57f+i*.061f);
                Stroke(prev,q,.034f,new Color(.71f,1,.53f,(1-fade)*(1-i*.08f)));
                prev = q;
            }
        }

        private void ToxicBadge(Vector2 p, float size)
        {
            Color dark = new(.035f,.09f,.17f);
            void TriangleLayer(float r, Color color) =>
                Facet(p+Vector2.up*r,p+new Vector2(1,-.7f)*r,p+new Vector2(-1,-.7f)*r,color);
            TriangleLayer(size,dark);
            TriangleLayer(size*.84f,AcidLight);
            p.y -= size*.18f;
            for (int i=0;i<3;i++)
            {
                float a = i*2.094395f;
                var dir = new Vector2(Mathf.Sin(a),Mathf.Cos(a));
                var center = p + dir*size*.20f;
                var side = Vector2.Perpendicular(dir);
                Vector2 Arc(float t) => center + (dir*Mathf.Cos(t) + side*Mathf.Sin(t))*size*.177f;
                for (int j=0;j<12;j++)
                    Stroke(Arc(.44f+j*.45f),Arc(.44f+(j+1)*.45f),size*.047f,dark);
            }
            Puff(p,Vector2.one*size*.105f,dark);
        }
    }
}
