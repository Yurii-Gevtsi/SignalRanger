using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Battle
{
    // B: a ringed planet and a shape readable even with all the colour removed.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class GravitySymbol : MaskableGraphic
    {
        private static readonly Color32 Ink = new(13, 38, 79, 255);
        private int? _level;
        private float _changedAt = -1f;

        public GravitySymbol() { useLegacyMeshGeneration = false; }

        internal void Show(int? level)
        {
            if (_level != level)
            {
                _level = level;
                _changedAt = Time.unscaledTime;
                SetVerticesDirty();
            }
            float t = Mathf.Clamp01((Time.unscaledTime - _changedAt) / .55f);
            rectTransform.localScale = Vector3.one * (1 + .11f * Mathf.Sin(Mathf.PI * t));
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 ink)
            {
                int i = vh.currentVertCount;
                vh.AddVert(a,ink,Vector2.zero);
                vh.AddVert(b,ink,Vector2.zero);
                vh.AddVert(c,ink,Vector2.zero);
                vh.AddVert(d,ink,Vector2.zero);
                vh.AddTriangle(i,i+1,i+2);
                vh.AddTriangle(i,i+2,i+3);
            }

            var center = new Vector2(_level.HasValue ? -24 : 0, 0);
            Vector2 Orbit(float a) => center + new Vector2(21*Mathf.Cos(a) - 3*Mathf.Sin(a),
                11*Mathf.Cos(a) + 6*Mathf.Sin(a));
            Vector2 Disc(float a) => center + new Vector2(Mathf.Cos(a),Mathf.Sin(a))*15.5f;
            void Ring(int start, int end, float width, Color32 ink)
            {
                var n = new Vector2(-.46f,.89f)*width;
                for (int i=start;i<end;i++)
                {
                    var p = Orbit(i*Mathf.PI/20);
                    var q = Orbit((i+1)*Mathf.PI/20);
                    Quad(p+n,p-n,q-n,q+n,ink);
                }
            }
            Ring(0,20,1.8f,Ink);
            for (int i=0;i<40;i++)
                Quad(center,Disc(i*Mathf.PI/20),Disc((i+1)*Mathf.PI/20),center,Ink);
            Ring(26,34,3.4f,new Color32(198,220,250,255));
            Ring(20,40,1.8f,Ink);

            void Chevron(float y, int sign, Color32 fill)
            {
                void Layer(float w, float h, Color32 ink)
                {
                    var tip = new Vector2(24,y+sign*7);
                    var n = new Vector2(0,h);
                    for (int side=-1;side<=1;side+=2)
                    {
                        var p = tip + new Vector2(side*w,-sign*w*.79f);
                        Quad(tip+n,p+n,p-n,tip-n,ink);
                    }
                }
                Layer(18,6.2f,Ink);
                Layer(15.6f,3.4f,fill);
            }
            if (_level < 0) Chevron(0,1,new Color32(62,232,24,255));
            else if (_level > 0)
            {
                Chevron(9,-1,new Color32(255,221,0,255));
                Chevron(-9,-1,new Color32(255,52,30,255));
            }
            else if (_level.HasValue)
            {
                Quad(new(6,5),new(42,5),new(42,-5),new(6,-5),Ink);
                Quad(new(8,3),new(40,3),new(40,-3),new(8,-3),new Color32(213,222,236,255));
            }
        }
    }
}
