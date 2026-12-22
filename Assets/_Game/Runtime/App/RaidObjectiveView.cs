using Game.Core;
using Game.Core.Localization;
using Game.Core.Modes;
using Game.Gameplay.Battle.Assembly;
using Game.Gameplay.Battle.Domain;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    internal sealed class RaidObjectiveView : MonoBehaviour
    {
        private RaidObjective _raid;
        private BattleSceneController _battle;
        private SpriteRenderer[] _items, _markers, _recruits;
        private TMP_Text[] _labels;
        private SpriteRenderer _tower, _exit;
        private LineRenderer _zone;
        private RectTransform _root, _progress;
        private TMP_Text _counter;
        private Button _action;
        private Camera _camera;
        private readonly Color _cyan = new Color(.1f,1f,1f);
        private const string Arrow = "UI/Generated/Campaign/SectorView/route-arrow";
        private const string Platform = "UI/Shop/hologram_platform";

        internal void Bind(RaidObjective raid, Game.UI.Battle.BattleHudView hud)
        {
            _raid = raid;
            _battle = GetComponent<BattleSceneController>();
            _camera = Camera.main;
            var timer = System.Array.Find(hud.GetComponentsInChildren<Image>(true),i=>i.name=="Turn Timer");
            _root = (RectTransform)timer.transform.parent;
            var mission = raid.Plan.Mission;
            string art = RaidBriefing.Icon(mission);
            _progress = Box("Raid Progress",_root,380,70);
            _progress.anchorMin = _progress.anchorMax = new Vector2(.5f,1);
            _progress.pivot = new Vector2(1,1);
            // All raid modifiers share the slot immediately left of the timer.
            float offset = GameSessionContext.ActiveRaidModifier == RaidModifier.None ? -80 : -252;
            _progress.anchoredPosition = new Vector2(offset,-24);
            var icon = Box("Mission",_progress,65,60).gameObject.AddComponent<Image>();
            icon.sprite = GlassUiStyle.Sprite(art);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.rectTransform.anchoredPosition = new Vector2(raid.Plan.TurnLimit>0 ? -120 : 42,0);
            _counter = Caption("Raid Counter",_progress,raid.Plan.TurnLimit>0 ? 268 : 106,40);
            _counter.rectTransform.anchoredPosition = new Vector2(raid.Plan.TurnLimit>0 ? 53 : 132,0);

            foreach (var deck in raid.LandingDecks)
            {
                var pad = World("Landing Deck", Platform, deck.width * 1.10f, deck.center, 15);
                var scale = pad.transform.localScale;
                scale.y = deck.height / pad.sprite.bounds.size.y;
                pad.transform.localScale = scale;
            }
            _items = new SpriteRenderer[raid.Count];
            _markers = new SpriteRenderer[raid.Count];
            _labels = new TMP_Text[raid.Count];
            bool relay = mission == RaidMission.Sabotage;
            string itemArt = relay ? RaidBriefing.Art + "Props/power_terminal" : art;
            // The terminal's bottom edge is 48% of its sprite width below the pivot.
            float itemWidth = relay ? 1.12f : mission == RaidMission.Hunt ? 1.56f : 1.04f;
            if (mission == RaidMission.Intercept) _recruits = new SpriteRenderer[raid.Count];
            for (int i=0;i<raid.Count;i++)
            {
                Vector2 p = raid.Point(i);
                _items[i] = World("Raid " + mission + " " + i, itemArt, itemWidth, p);
                _markers[i] = World("Raid Marker " + i,Arrow,.49f,p,38);
                _markers[i].transform.localRotation = Quaternion.Euler(0,0,-90);
                _markers[i].color = new Color32(255,193,32,255);
                if (_recruits != null)
                {
                    string skin = raid.Plan.ClassAt(i + 1) switch { 0 => "scout", 1 => "assault", _ => "heavy" };
                    _recruits[i] = World("Drop Class " + i, $"Visuals/Species/sigma/{skin}/sigma_{skin}", .78f, p, 39);
                }
                _labels[i] = Caption("Raid Status " + i,_root,114,29);
                if (mission == RaidMission.Cargo || mission == RaidMission.Sabotage)
                    World("Support",Platform,1.38f,p+Vector2.down*.49f,14);
            }
            if (mission == RaidMission.Sabotage)
            {
                // The reactor and cargo textures include different transparent bottom margins.
                _tower = World("Reactor",art,raid.BodySize.x,raid.Target + Vector2.down * .15f);
                _exit = World("Reactor Access",Arrow,.56f,raid.Target+Vector2.up*1.43f,38);
                _exit.transform.localRotation = Quaternion.Euler(0,0,-90);
                _exit.color = _cyan;
                _zone = Ring(raid.Target,RaidObjective.RadiationRadius,1,new Color(1f,.32f,.13f,.88f));
                var image = Box("Disable Relay",_root,294,76).gameObject.AddComponent<Image>();
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(.5f,1);
                image.rectTransform.anchoredPosition = new Vector2(344,-63);
                image.sprite = GlassUiStyle.Sprite(RaidBriefing.Primary);
                _action = image.gameObject.AddComponent<Button>();
                _action.targetGraphic=image;
                _action.onClick.AddListener(()=>_battle.TryDisableRelay());
                Caption("Relay Action",image.rectTransform,264,31).text=T("disableRelay");
            }
            if (mission == RaidMission.Cargo)
            {
                World("Extraction",Platform,2.1f,raid.Target+Vector2.down*.48f);
                _exit = World("Extraction Arrow",Arrow,.62f,raid.Target+Vector2.up*.55f,37);
                _exit.transform.localRotation = Quaternion.Euler(0,0,90);
                _exit.color = _cyan;
                _zone=Ring(raid.Target+Vector2.down*.39f,RaidObjective.ZoneRadius,.22f,_cyan);
            }
            raid.Detonated += Burst;
            LateUpdate();
        }

        private static string T(string key) => GameText.Localized("raidLobby."+key,string.Empty);

        private static RectTransform Box(string name,Transform parent,float w,float h)
        {
            var r = (RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            r.SetParent(parent,false);
            r.sizeDelta=new Vector2(w,h);
            return r;
        }

        private static TMP_Text Caption(string name,RectTransform parent,float width,int size)
        {
            var label=Box(name,parent,width,60).gameObject.AddComponent<TextMeshProUGUI>();
            SciFiTextStyle.Apply(label,GameTextRole.Button,size,TextAlignmentOptions.Center);
            label.enableAutoSizing=true;
            label.fontSizeMax=size;
            label.fontSizeMin=16;
            label.fontStyle=FontStyles.Bold;
            label.color=Color.white;
            label.outlineWidth=.32f;
            label.outlineColor=new Color32(8,21,53,255);
            label.raycastTarget=false;
            label.textWrappingMode=TextWrappingModes.NoWrap;
            return label;
        }

        private SpriteRenderer World(string name,string path,float width,Vector2 pos,int order=17)
        {
            var sprite=GlassUiStyle.Sprite(path);
            var r=new GameObject(name).AddComponent<SpriteRenderer>();
            r.transform.SetParent(transform,false);
            r.sprite=sprite;
            r.sortingOrder=order;
            r.transform.position=pos;
            r.transform.localScale=Vector3.one*(width/sprite.bounds.size.x);
            return r;
        }

        private LineRenderer Ring(Vector2 p,float radius,float scale,Color color)
        {
            var r=new GameObject("Raid Zone").AddComponent<LineRenderer>();
            r.transform.SetParent(transform,false);
            r.sharedMaterial=_items[0].sharedMaterial;
            r.startWidth=r.endWidth=.055f;
            r.startColor=r.endColor=color;
            r.sortingOrder=19;
            r.loop=true;
            r.positionCount=64;
            for(int i=0;i<64;i++)
            {
                float a=i*Mathf.PI/32;
                r.SetPosition(i,p+radius*new Vector2(Mathf.Cos(a),Mathf.Sin(a)*scale));
            }
            return r;
        }

        private void Burst(Vector2 p,bool pod) => StartCoroutine(Expand(Ring(p,1,1,Color.yellow),pod ? 2.1f : 1.85f,p));
        private System.Collections.IEnumerator Expand(LineRenderer ring,float radius,Vector2 p)
        {
            ring.useWorldSpace=false;
            ring.transform.position=p;
            for(int i=0;i<ring.positionCount;i++) ring.SetPosition(i,ring.GetPosition(i)-(Vector3)p);
            for(float t=0;t<1;t+=Time.deltaTime*3.3f)
            {
                ring.transform.localScale=Vector3.one*radius*Mathf.Sqrt(t);
                ring.startColor=ring.endColor=new Color(1,.65f,.1f,1-t);
                yield return null;
            }
            Destroy(ring.gameObject);
        }

        private void LateUpdate()
        {
            if (!_progress || !_battle) return;
            bool done=_raid.Evaluate().IsFinished;
            var mission=_raid.Plan.Mission;
            if (_action) _action.gameObject.SetActive(!done && _battle.CanDisableRelay);
            _progress.gameObject.SetActive(!done);
            int count=mission==RaidMission.Intercept ? _raid.WaveProgress : _raid.Completed;
            string value=count+"/"+_raid.Required;
            if (mission==RaidMission.Cargo && count==_raid.Required) value=T("evac");
            if (_raid.Plan.TurnLimit>0) value+="   "+T("turnsLeft")+" "+_raid.TurnsLeft;
            if (_counter.text!=value) _counter.text=value;
            if (_tower)
            {
                _tower.enabled=!_raid.Destroyed;
                _tower.color=_raid.CoreOpen ? Color.white : new Color(.55f,.71f,.89f);
                _zone.enabled=_raid.CoreOpen && !done;
                _exit.enabled=_zone.enabled;
            }
            else if (_exit)
            {
                _exit.enabled=!done && count>=_raid.Required;
                _zone.enabled=_exit.enabled;
            }
            for(int i=0;i<_items.Length;i++)
            {
                var item=_items[i];
                var marker=_markers[i];
                var label=_labels[i];
                int progress=_raid.Progress(i);
                Vector2 p=_raid.Point(i);
                bool station=mission==RaidMission.Cargo || mission==RaidMission.Sabotage;
                int eta=mission==RaidMission.Intercept ? _raid.TurnToLanding(i) : 0;
                item.enabled=station || (progress<100 && eta==0);
                if (station && progress == 100)
                    item.color = mission == RaidMission.Sabotage
                        ? new Color(.24f,.32f,.42f) : new Color(.47f,.58f,.64f);
                if (mission==RaidMission.Hunt && (Vector2)item.transform.position!=p)
                    item.transform.position=Vector2.MoveTowards(item.transform.position,p,22f*Time.deltaTime);
                else item.transform.position = mission == RaidMission.Cargo ? p + Vector2.down * .105f : p;
                marker.enabled=!done && progress<100 && eta<=1 && mission!=RaidMission.Hunt;
                marker.transform.position=p+Vector2.up*(eta==1 ? .18f : .88f);
                if (_recruits != null)
                {
                    _recruits[i].enabled = marker.enabled;
                    _recruits[i].transform.position = marker.transform.position + Vector3.up * .56f;
                }
                label.enabled=!done && _camera && (mission==RaidMission.Cargo || mission==RaidMission.Intercept && marker.enabled && eta>0);
                if (!label.enabled) continue;
                var anchor = p + Vector2.up * 1.4f;
                if (mission == RaidMission.Cargo)
                {
                    var uv = _camera.WorldToViewportPoint(p);
                    anchor = p + Vector2.right * (uv.x > .5f ? -1.28f : 1.28f) + Vector2.up * .44f;
                }
                var pos=_camera.WorldToScreenPoint(anchor);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_root,pos,null,out var xy);
                label.rectTransform.localPosition=xy;
                label.color=progress==100 ? _cyan : Color.white;
                string next=mission==RaidMission.Cargo ? progress+"%" : T("landing");
                if (label.text!=next) label.text=next;
            }
        }

        private void OnDestroy()
        {
            if (_raid!=null) _raid.Detonated-=Burst;
        }
    }
}
