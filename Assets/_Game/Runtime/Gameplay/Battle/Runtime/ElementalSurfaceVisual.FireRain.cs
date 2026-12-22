using Game.Gameplay.Battle.Simulation;
using UnityEngine;

namespace Game.Gameplay.Battle.Runtime
{
    internal sealed partial class ElementalSurfaceVisual
    {
        private SurfaceRain _rain, _cooling;
        private float _cooledAt, _ignitedAt;
        private bool _forecast, _evaporating;
        private static readonly Color Hot = new(1,.27f,.015f);
        private static readonly Color Core = new(1,.88f,.17f);

        private void DrawRain()
        {
            float now = Time.time;
            if (_rain != _weather.Rain)
            {
                _cooling = _rain is { Toxic: false, Warning: false } && !_weather.Rain.Toxic ? _rain : null;
                _evaporating = false;
                _cooledAt = now;
                _rain = _weather.Rain;
                _forecast = true;
            }
            if (_forecast && !_rain.Warning) _ignitedAt = now;
            _forecast = _rain.Warning;
            _vertices.Clear();
            _triangles.Clear();
            _colors.Clear();
            if (_rain.Quiet && !_evaporating)
            {
                _evaporating = true;
                _cooledAt = now;
            }
            float fade = Mathf.Clamp01((now - _cooledAt) / 1.1f);
            if (_cooling != null && fade < 1)
            {
                for (int i = 0; i < _cooling.Count; i += 2)
                {
                    if (!_cooling.Sample(i, out var p)) continue;
                    Puff(p, new Vector2(.16f,.06f), new Color(.25f,.1f,.05f,1-fade));
                    Puff(p, new Vector2(.044f,.024f), new Color(1,.31f,.05f,1-fade));
                    if (i%8 == 0)
                        Puff(p + new Vector2(.1f*Mathf.Sin(i+fade*6),fade*1.1f),
                            Vector2.one*(.08f+.26f*fade),new Color(.69f,.74f,.82f,.4f*(1-fade)));
                }
            }
            else _cooling = null;

            float elapsed = now - _ignitedAt;
            for (int start = 0; start < _rain.Count; start += SurfaceRain.Width)
            {
                int marker = -1;
                Vector2 last = default;
                bool connected = false;
                for (int j = 0; j < SurfaceRain.Width; j++)
                {
                    if (!_rain.Sample(start+j, out var p)) { connected = false; continue; }
                    if (_evaporating)
                    {
                        if (fade < 1 && j % 9 == 4) Vapor(p, fade, j);
                        continue;
                    }
                    if (marker < 0 || Mathf.Abs(j - SurfaceRain.Half) < Mathf.Abs(marker - SurfaceRain.Half)) marker = j;
                    if (_rain.Toxic)
                    {
                        AcidColumn(start+j, last, p, connected && Mathf.Abs(p.y-last.y) < .18f, elapsed, now);
                        connected = true;
                        last = p;
                        continue;
                    }
                    if (connected && Mathf.Abs(p.y-last.y) < .18f)
                    {
                        Stroke(last,p,.063f,new Color(.68f,.09f,.01f,.91f));
                        Stroke(last,p,.041f,Hot);
                        Stroke(last,p,.019f,Core);
                    }
                    connected = true;
                    last = p;
                    if (j%3 != 1) continue;
                    float seed = Fract((start+j)*.381966f);
                    float spark = Fract(now*1.35f+seed);
                    Puff(p + new Vector2(.065f*Mathf.Sin(j+now*3),spark*(.44f+seed*.4f)),
                        new Vector2(.03f,.05f),new Color(1,.45f,.03f,1-spark));
                    if (_forecast || elapsed > 1.5f) continue;
                    float t = Fract(elapsed*1.65f + seed);
                    float height = (1-t) * 7;
                    if (height > (1.5f-elapsed)*12) continue;
                    var drop = p + Vector2.up*height;
                    float r = .088f + .064f*seed;
                    Facet(drop+Vector2.left*r,drop+Vector2.up*(r*10),drop+Vector2.right*r,Hot);
                    Puff(drop,Vector2.one*r*1.35f,Hot);
                    Puff(drop,Vector2.one*r*.84f,Core);
                    if (t < .22f)
                    {
                        for (int dir=-1; dir<=1; dir+=2)
                            Puff(p+new Vector2(dir*t*1.6f,1.5f*t*(1-t*4)),Vector2.one*.058f,Hot);
                    }
                }
                if (_forecast && marker >= 0 && _rain.Sample(start+marker,out var basePoint))
                {
                    var p = basePoint + Vector2.up * 1.85f;
                    // Leave the full health row clear, including the long range HP labels.
                    foreach (var team in _weather.State.Teams)
                    foreach (var unit in team.Units)
                        if (!unit.IsDefeated && Mathf.Abs(unit.Position.x - p.x) < 1.8f &&
                            Mathf.Abs(p.y - unit.Position.y - 1.3f) < 1f)
                            p.y = Mathf.Max(p.y, unit.Position.y + 2.43f);
                    if (_rain.Toxic) ToxicBadge(p, .53f + .05f*Mathf.Cos(now*5));
                    else FlameBadge(p, .54f + .035f*Mathf.Cos(now*5));
                }
            }
            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_triangles,0);
        }

        private void FlameBadge(Vector2 p, float size)
        {
            void Border(float r, Color ink) => Facet(p+Vector2.up*r,p+new Vector2(1,-.7f)*r,p+new Vector2(-1,-.7f)*r,ink);
            Border(size,new Color(.53f,.065f,.005f));
            Border(size*.89f,Hot);
            Border(size*.76f,new Color(1,.72f,.06f));
            var ink = new Color(.21f,.045f,.01f);
            p.y -= size*.2f;
            Puff(p,Vector2.one*size*.29f,ink);
            Facet(p+new Vector2(-.23f,0)*size,p+new Vector2(.04f,.58f)*size,p+Vector2.right*size*.22f,ink);
            Facet(p,p+new Vector2(.29f,.32f)*size,p+Vector2.right*size*.24f,ink);
            Puff(p-Vector2.up*size*.13f,Vector2.one*size*.12f,Core);
        }
    }
}
