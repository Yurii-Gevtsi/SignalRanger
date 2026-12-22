using Game.Gameplay.Battle.Simulation;
using UnityEngine;

namespace Game.Gameplay.Battle.Runtime
{
    internal sealed partial class ElementalSurfaceVisual
    {
        private BattleSimulation _weather;
        private FrostFront _shown, _thaw;
        private float _stormStart = -10f, _thawStart;
        private bool _wasWarning;

        internal void Watch(BattleSimulation simulation, Material ink)
        {
            Initialize(default, simulation.Terrain.Grid, null, ink);
            _weather = simulation;
            GetComponent<MeshRenderer>().sortingOrder = 18;
        }

        private void DrawFront()
        {
            var zone = _weather.Front;
            if (zone == null || _weather.Result.IsFinished)
            {
                if (_mesh.vertexCount != 0) _mesh.Clear();
                return;
            }
            float now = Time.time;
            if (_shown != zone)
            {
                _thaw = _shown;
                _thawStart = now;
                _shown = zone;
                _wasWarning = true;
            }
            if (_wasWarning && !zone.Warning) _stormStart = now;
            _wasWarning = zone.Warning;
            _vertices.Clear();
            _colors.Clear();
            _triangles.Clear();
            if (_thaw != null)
            {
                float fade = (now - _thawStart) / .54f;
                if (fade < 1) DrawFloor(_thaw, fade);
                else _thaw = null;
            }
            DrawFloor(zone, 0);
            if (zone.HasSurface && zone.Warning)
            {
                foreach (var team in _weather.State.Teams)
                foreach (var unit in team.Units)
                    if (!unit.IsDefeated && _weather.OnFront(unit.UnitId))
                        Hazard(unit.Position + Vector2.up * 2.1f, now);
            }
            if (zone.HasSurface && now - _stormStart < 1.1f) Storm(zone, (now-_stormStart)/1.1f);
            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_triangles, 0);
        }

        private void DrawFloor(FrostFront zone, float fade)
        {
            int previous = -1;
            for (int i=0; i<zone.Count; i++)
            {
                float edge = Mathf.Min(i, zone.Count-1-i);
                if (!zone.Sample(i, out var p) || edge < fade * zone.Count * .5f ||
                    (fade > .34f && Mathf.Sin(i*.81f) < fade-1.2f))
                {
                    previous = -1;
                    continue;
                }
                float mask = Mathf.SmoothStep(.1f, 1, edge / 4);
                if (!zone.Warning)
                {
                    previous = AddIceColumn(previous,p.x,p.y,mask*(1-fade),1-fade,i);
                    continue;
                }
                previous = AddFrostTrace(previous,p.x,p.y,mask);
                if (i%2 == 1)
                {
                    float branch = Fract(i*.381966f);
                    Flake(p+Vector2.up*(branch*.05f), .13f+.15f*branch, new Color(.87f,.98f,1,.94f),.55f);
                    if (i%4 != 1) continue;
                    float f = Fract(Time.time*.46f + i*.327f);
                    Flake(p + new Vector2(.087f*Mathf.Sin(i+Time.time),.1f+1.7f*(1-f)),
                        .12f+.05f*Fract(i*.37f),new Color(.94f,.99f,1,Mathf.Sin(f*Mathf.PI)));
                }
            }
        }

        private void Stroke(Vector2 a, Vector2 b, float w, Color c)
        {
            var n = Vector2.Perpendicular(b-a).normalized * w;
            Facet(a-n,a+n,b-n,c);
            Facet(b-n,a+n,b+n,c);
        }

        private void Flake(Vector2 p, float r, Color color, float aspect=1)
        {
            for (int j=0; j<6; j++)
            {
                float a = j * Mathf.PI/3;
                var v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)*aspect)*r;
                var n = new Vector2(-Mathf.Sin(a), Mathf.Cos(a)*aspect)*r;
                Stroke(p,p+v,r*.096f,color);
                Stroke(p+v*.54f,p+v*.82f+n*.24f,r*.07f,color);
                Stroke(p+v*.54f,p+v*.82f-n*.24f,r*.07f,color);
            }
        }

        private void Hazard(Vector2 p, float now)
        {
            float alpha = .78f+.2f*Mathf.Cos(now*4.8f);
            void Badge(float r, Color c) => Facet(p+Vector2.up*r,p+new Vector2(.94f,-.63f)*r,p+new Vector2(-.94f,-.63f)*r,c);
            Badge(.43f,new Color(.02f,.12f,.28f,alpha));
            Badge(.38f,new Color(.65f,.97f,1,alpha));
            Badge(.31f,new Color(.02f,.23f,.53f,alpha));
            Flake(p,.16f,Color.white);
        }

        private void Storm(FrostFront zone,float f)
        {
            float a = Mathf.Clamp01(Mathf.Min(f*8,(1-f)*4));
            Vector2 cloud = zone.Center + Vector2.up*3.42f;
            for (int i=-2;i<=2;i++)
            {
                var p = cloud + new Vector2(i*.36f,-.04f*i*i);
                Puff(p,new Vector2(.73f,.5f),new Color(.06f,.39f,.85f,a));
                Puff(p+Vector2.up*.18f,new Vector2(.61f,.39f),new Color(.65f,.93f,1,a));
                Puff(p+Vector2.up*.26f,new Vector2(.44f,.22f),new Color(.95f,1,1,.83f*a));
            }
            for (int i=0;i<15;i++)
            {
                if (!zone.Sample(i*3,out var foot)) continue;
                var t = Fract(f*1.7f + i*.37f);
                Vector2 p = Vector2.Lerp(cloud+Vector2.right*(foot.x-cloud.x)*.64f,foot,t);
                p.x += .18f*Mathf.Sin(t*6+i);
                Stroke(p,p+new Vector2(.11f,.51f),.035f,new Color(.47f,.9f,1,.5f*a));
                Flake(p,.125f,new Color(.96f,1,1,a));
                Puff(foot,new Vector2(.28f,.14f),new Color(.67f,.96f,1,a*.68f));
            }
        }
    }
}
