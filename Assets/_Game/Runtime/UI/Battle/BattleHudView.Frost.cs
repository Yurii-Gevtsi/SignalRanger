using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Battle
{
    public sealed partial class BattleHudView
    {
        private sealed class WeatherPanel
        {
            internal Image Panel;
            internal MaskableGraphic Icon;
            internal TMP_Text Time;
            internal Action Step;
        }

        private readonly WeatherPanel _frost = new(), _rain = new(), _meteors = new(), _gravity = new(), _toxin = new();

        private readonly Image[] _rangeFighters = new Image[3];
        public void RenderRangeFighter(string species, int index, bool active, Action select)
        {
            var panel = _rangeFighters[index];
            if (!panel)
            {
                var anchor = new Vector2(.5f, 1);
                panel = _rangeFighters[index] = CreatePanel("Range " + species, _turnPanel.transform.parent,
                    anchor, anchor, new Vector2(0,1), new Vector2(98,70), new Vector2(190 + index*106, TimerPositionY),
                    Color.white, _turnPanel.sprite);
                panel.pixelsPerUnitMultiplier = _turnPanel.pixelsPerUnitMultiplier;
                var button = panel.gameObject.AddComponent<Button>();
                button.targetGraphic = panel;
                button.onClick.AddListener(() => select());
                var center = Vector2.one * .5f;
                var icon = CreateRect("Portrait", panel, center, center, center, Vector2.one * 59, Vector2.zero)
                    .gameObject.AddComponent<Image>();
                icon.sprite = Resources.Load<Sprite>(Game.Core.RoundFighterRig.Art + species + "/body");
                icon.preserveAspect = true;
                icon.raycastTarget = false;
            }
            panel.gameObject.SetActive(!_arsenalRoot.activeSelf);
            panel.color = active ? new Color(.36f, 1f, 1f) : Color.white;
        }

        public void RenderToxicRain(int? remaining, bool warning, Action stepRange) =>
            RenderWeather(_toxin, remaining, warning, stepRange);

        public void RenderGravity(int? level, Action stepRange)
        {
            RenderWeather(_gravity, level, false, stepRange);
            if (_gravity.Panel && _gravity.Panel.gameObject.activeSelf)
                ((GravitySymbol)_gravity.Icon).Show(level);
        }

        public void RenderFrost(int? remaining, bool warning, Action stepRange) =>
            RenderWeather(_frost, remaining, warning, stepRange);

        public void RenderRain(int? remaining, bool warning, Action stepRange) =>
            RenderWeather(_rain, remaining, warning, stepRange);

        public void RenderMeteors(int? remaining, bool warning, float tilt, Action stepRange)
        {
            RenderWeather(_meteors, remaining, warning, stepRange);
            if (_meteors.Icon)
                _meteors.Icon.rectTransform.localRotation = Quaternion.Euler(0,0,Mathf.Asin(tilt)*Mathf.Rad2Deg);
        }

        private void RenderWeather(WeatherPanel item, int? remaining, bool warning, Action stepRange)
        {
            bool fire = item == _rain;
            bool toxic = item == _toxin;
            bool meteor = item == _meteors;
            bool gravity = item == _gravity;
            item.Step = stepRange;
            bool visible = (remaining.HasValue || stepRange != null) && !_arsenalRoot.activeSelf;
            if (visible && !item.Panel)
            {
                var anchor = new Vector2(.5f, 1);
                string name = toxic ? "Toxic Rain" : gravity ? "Gravity" : meteor ? "Meteor Shower" : fire ? "Fire Rain" : "Frost";
                float offset = stepRange == null ? -80 : toxic ? -632 : gravity ? -494 : meteor ? -356 : fire ? -218 : -80;
                item.Panel = CreatePanel(name + " Indicator", _turnPanel.transform.parent, anchor, anchor, Vector2.one,
                    new Vector2(128,70), new Vector2(offset,TimerPositionY), Color.white, _turnPanel.sprite);
                item.Panel.pixelsPerUnitMultiplier = _turnPanel.pixelsPerUnitMultiplier;
                var button = item.Panel.gameObject.AddComponent<Button>();
                button.targetGraphic = item.Panel;
                button.onClick.AddListener(() => item.Step?.Invoke());
                var icon = CreateRect(toxic ? "Biohazard" : gravity ? "Gravity Symbol" : meteor ? "Meteor" : fire ? "Flame" : "Snowflake",
                    item.Panel, Vector2.one*.5f, Vector2.one*.5f, Vector2.one*.5f,
                    gravity ? new Vector2(108,52) : Vector2.one*48, Vector2.zero);
                item.Icon = toxic ? icon.gameObject.AddComponent<ToxicSymbol>() :
                    gravity ? icon.gameObject.AddComponent<GravitySymbol>() :
                    meteor ? icon.gameObject.AddComponent<MeteorSymbol>() :
                    fire ? icon.gameObject.AddComponent<FireSymbol>() : icon.gameObject.AddComponent<FrostSymbol>();
                item.Icon.raycastTarget = false;
                if (!gravity)
                {
                    item.Time = CreateText(name + " Count", item.Panel, new Vector2(.49f,0), new Vector2(.92f,1),
                        Vector2.one*.5f, Vector2.zero, Vector2.zero, 40, TextAlignmentOptions.Center);
                    item.Time.color = PearlInk;
                    DisableGraphicEffects(item.Time);
                    item.Time.raycastTarget = false;
                }
            }
            if (!item.Panel) return;
            item.Panel.gameObject.SetActive(visible);
            if (!visible) return;
            item.Panel.raycastTarget = stepRange != null;
            if (gravity) return;
            item.Icon.rectTransform.anchoredPosition = remaining.HasValue ? Vector2.left*23 : Vector2.zero;
            float pulse = .8f + .2f * Mathf.Cos(Time.time * 4.8f);
            item.Icon.color = fire || meteor || toxic ? new Color(1,1,1,warning ? pulse : 1)
                : warning ? new Color(.08f,.36f,.73f,pulse) : PearlInk;
            item.Time.text = remaining?.ToString() ?? string.Empty;
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ToxicSymbol : MaskableGraphic
    {
        public ToxicSymbol() { useLegacyMeshGeneration = false; }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            void Circle(Vector2 centre, float radius, Color ink)
            {
                int k = vh.currentVertCount;
                vh.AddVert(centre, color * ink, Vector2.zero);
                for (int j = 0; j < 32; j++)
                {
                    float a = j * Mathf.PI / 16;
                    vh.AddVert(centre + new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius, color * ink, Vector2.zero);
                    vh.AddTriangle(k,k+1+j,k+1+(j+1)%32);
                }
            }
            Color dark = new(.04f,.16f,.18f), lime = new(.72f,.98f,.07f);
            Circle(Vector2.zero,24,dark);
            Circle(Vector2.zero,22,lime);
            Circle(Vector2.zero,12,dark);
            Circle(Vector2.zero,9,lime);
            for (int i=0; i<3; i++)
            {
                var d = new Vector2(Mathf.Sin(i*2.094395f),Mathf.Cos(i*2.094395f));
                Circle(d*10,10,dark);
                Circle(d*13,7.3f,lime);
            }
            Circle(Vector2.zero,5,dark);
            Circle(Vector2.zero,2,lime);
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class MeteorSymbol : MaskableGraphic
    {
        public MeteorSymbol() { useLegacyMeshGeneration = false; }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            void Face(Vector2 a, Vector2 b, Vector2 c, Color ink)
            {
                int k = vh.currentVertCount;
                vh.AddVert(a,color*ink,Vector2.zero);
                vh.AddVert(b,color*ink,Vector2.zero);
                vh.AddVert(c,color*ink,Vector2.zero);
                vh.AddTriangle(k,k+1,k+2);
            }
            Face(new(-16,-7),new(0,25),new(16,-7),new Color(.94f,.24f,.015f));
            Face(new(-11,-7),new(0,18),new(11,-7),new Color(1,.8f,.05f));
            Vector2 center = new(0,-8);
            Vector2 Corner(int i) => center + new Vector2(Mathf.Cos(i*.785398f),Mathf.Sin(i*.785398f))*15;
            for (int i=0;i<8;i++)
                Face(center,Corner(i),Corner(i+1), i < 4 ? new Color(.32f,.29f,.33f) : new Color(.11f,.11f,.16f));
            Face(Corner(3),Corner(0),center+Vector2.down*4,new Color(1,.4f,.04f));
            Face(Corner(6),center,center+Vector2.right*4,new Color(1,.57f,.03f));
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class FireSymbol : MaskableGraphic
    {
        public FireSymbol() { useLegacyMeshGeneration = false; }
        private static readonly Vector2[] Rim = { new(-2,24), new(8,14), new(10,6), new(15,12), new(19,-3),
            new(17,-13), new(10,-20), new(0,-23), new(-10,-20), new(-17,-13), new(-19,-4), new(-14,9),
            new(-9,4), new(-4,13) };

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            void Layer(float scale, float y, Color ink)
            {
                var start = vh.currentVertCount;
                var offset = Vector2.up*y;
                vh.AddVert(offset + Vector2.down * (6 * scale), ink * color, Vector2.zero);
                foreach (var p in Rim) vh.AddVert(offset + p*scale, ink * color, Vector2.zero);
                for (int i = 0; i < Rim.Length; i++)
                    vh.AddTriangle(start, start+1+i, start+1+(i+1)%Rim.Length);
            }
            Layer(1,0,new Color(.55f,.09f,.015f));
            Layer(.86f,-1,new Color(1,.24f,.015f));
            Layer(.56f,-7,new Color(1,.7f,.02f));
            Layer(.29f,-12,new Color(1,1,.56f));
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class FrostSymbol : MaskableGraphic
    {
        public FrostSymbol() { useLegacyMeshGeneration = false; }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            void Line(Vector2 a, Vector2 b, float width)
            {
                var n = Vector2.Perpendicular(b-a).normalized * width;
                var k = vh.currentVertCount;
                vh.AddVert(a-n,color,Vector2.zero); vh.AddVert(a+n,color,Vector2.zero);
                vh.AddVert(b+n,color,Vector2.zero); vh.AddVert(b-n,color,Vector2.zero);
                vh.AddTriangle(k,k+1,k+2); vh.AddTriangle(k,k+2,k+3);
            }
            for (int i=0; i<6; i++)
            {
                float angle = i*Mathf.PI/3;
                var dir = new Vector2(Mathf.Sin(angle),Mathf.Cos(angle));
                var side = Vector2.Perpendicular(dir)*6.5f;
                Line(Vector2.zero,dir*23,2.3f);
                Line(dir*10,dir*16+side,1.9f);
                Line(dir*10,dir*16-side,1.9f);
            }
        }
    }
}
