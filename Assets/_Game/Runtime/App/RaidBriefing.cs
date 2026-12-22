using Game.Core;
using Game.Core.Localization;
using Game.Core.Modes;
using Mission = Game.Core.Modes.RaidMission;
using Game.Gameplay.Battle.Assembly;
using Game.UI;
using Game.UI.Battle;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    internal sealed class RaidBriefing : MonoBehaviour
    {
        internal const string Art = "UI/Generated/Raid/";
        internal const string Icons = Art + "Missions/";
        internal const string Primary = "UI/Generated/SettingsPearl/primary";
        internal static readonly Mission[] Missions =
            { Mission.Intercept, Mission.Sabotage, Mission.Cargo, Mission.Hunt, Mission.Clear };
        internal static string Key(Mission mission) => mission.ToString().ToLowerInvariant();

        internal static string Icon(Mission mission) => Icons + Key(mission);
        internal static string EffectKey(RaidModifier effect) => effect switch
        {
            RaidModifier.FireRain => "fireRain",
            _ => effect.ToString().ToLowerInvariant()
        };

        private bool _incompatible;

        private static string Text(string suffix) => GameText.Localized("raidLobby." + suffix, string.Empty);
        private RectTransform _panel;
        private BattleSceneController _battle;
        private BattleHudView _hud;
        private bool _closing;

        internal static void Preview(Transform owner, Mission mission, int tier)
        {
            if (owner.GetComponentInChildren<RaidBriefing>() != null) return;
            var view = Create(owner);
            view.Build(mission,tier);
        }

        internal static void OnBattleLoaded()
        {
            if (GameSessionContext.SelectedBattleMode != BattleMode.Raid || GameSessionContext.IsAdminTestRaid) return;
            var battle = FindAnyObjectByType<BattleSceneController>();
            if (!battle || battle.AwaitingRaidConfirmation) return;
            var view = Create(null);
            view._battle = battle;
            view._incompatible = GameSessionContext.IsRaidExercise &&
                battle.RaidPlan.Mission != GameSessionContext.SelectedRaid.Mission;
            view.Build(view._incompatible ? GameSessionContext.SelectedRaid.Mission : battle.RaidPlan.Mission);
            view._hud = battle.GetComponentInChildren<BattleHudView>();
            if (view._hud)
            {
                if (battle.Objective != null)
                    battle.gameObject.AddComponent<RaidObjectiveView>().Bind(battle.Objective, view._hud);
                view._hud.gameObject.SetActive(false);
            }
            battle.AwaitingRaidConfirmation = true;
        }

        private static RaidBriefing Create(Transform owner)
        {
            var root = new GameObject("Raid Briefing", typeof(RectTransform));
            var view = root.AddComponent<RaidBriefing>();
            if (owner)
            {
                root.transform.SetParent(owner, false);
                Stretch((RectTransform)root.transform);
            }
            else
            {
                var canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 4200;
                var scaler = root.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1846,852);
                scaler.matchWidthOrHeight = 1;
                root.AddComponent<GraphicRaycaster>();
            }
            root.AddComponent<Image>().color = new Color(.025f,.075f,.18f,.65f);
            return view;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private void LateUpdate()
        {
            var available = ((RectTransform)transform).rect.size;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            var scale = available / new Vector2(Screen.width,Screen.height);
            var safe = Screen.safeArea;
            if (safe.width <= 0 || safe.height <= 0) safe = new Rect(0,0,Screen.width,Screen.height);
            _panel.localScale = Vector3.one * Mathf.Min(scale.x * safe.width / 895f, scale.y * safe.height / 850f);
            _panel.anchoredPosition = safe.center * scale - available * .5f;
        }

        private void Build(Mission mission, int tier = 0)
        {
            bool preview = !_battle;
            bool wind = !preview && GameSessionContext.WindEnabled;
            _panel = (RectTransform)new GameObject("Briefing Panel",typeof(RectTransform)).transform;
            _panel.SetParent(transform,false);
            _panel.sizeDelta = new Vector2(815,735);
            var frame = _panel.gameObject.AddComponent<Image>();
            frame.sprite = GlassUiStyle.Sprite(SatinMenuStyle.LargePanel,SatinMenuStyle.LargePanelBorder);
            frame.type = Image.Type.Sliced;
            Picture("Brief Art", Icon(mission), 34, 22, 220, 148);
            Label("Raid Brief Title", Text(Key(mission)), 278, 18, 505, 98, 67, true);
            string context = Text("preview");
            int inset = 0;
            if (!preview)
            {
                context = GameText.MissionDifficulty(GameSessionContext.SelectedAiDifficulty);
                foreach (var sector in CampaignPlanetCatalog.Sectors)
                {
                    int index = System.Array.FindIndex(sector.Planets, p => p.ArenaId == GameSessionContext.SelectedArenaId);
                    if (index < 0) continue;
                    var planet = sector.Planets[index];
                    context = AppServices.Localization.Translate(planet.LocalizationKey) + "  ·  " + context;
                    Picture("Raid Brief Planet", "UI/Generated/Campaign/" + planet.MapResource,278,112,54,54);
                    inset = 65;
                    break;
                }
            }
            Label("Raid Brief Context", context,278 + inset,113,496 - inset,54,32,true);
            var details = Box("Briefing Details",20,192,775,370).gameObject.AddComponent<StarAtlasPlaque>();
            details.Surface = StarAtlasPlaque.Finish.PearlInset;
            details.raycastTarget = false;
            var plan = preview ? new RaidPlan(mission,tier) : _incompatible ? GameSessionContext.SelectedRaid : _battle.RaidPlan;
            var goal = Row(0,"goal",Key(mission) + "Goal");
            if (mission == Mission.Cargo)
                goal.text = string.Format(goal.text, plan.Downloads, plan.Containers);
            Picture("Target","UI/Menu/Architect/aim",75,215,92,82);
            var effect = preview ? RaidModifier.None : GameSessionContext.ActiveRaidModifier;
            string key = effect == RaidModifier.None ? "calm" : EffectKey(effect);
            Row(1, key, key + "Info");
            if (effect is RaidModifier.None or RaidModifier.Wind)
            {
                var weather = Box("Weather",wind ? 120 : 133,375,145,74);
                weather.pivot = Vector2.one * .5f;
                var meter = weather.gameObject.AddComponent<WindIndicator>();
                meter.SetLevel(wind ? _battle.CurrentWindLevel : 0);
                meter.raycastTarget = false;
            }
            else
            {
                string icon = effect switch
                {
                    RaidModifier.Frost => "UI/Weapons/ice_shot",
                    RaidModifier.FireRain => "UI/Weapons/fire_shot_1",
                    RaidModifier.Toxic => "UI/Weapons/toxic_shot",
                    RaidModifier.Meteors => "UI/Generated/Campaign/atlas_planet_skelomist",
                    _ => "UI/Generated/Campaign/atlas_planet_valtara"
                };
                Picture("Weather", icon, 76, 335, 90, 82);
            }
            var loss = Row(2,"loss",plan.TurnLimit>0 ? "timedLoss" : "defeat");
            if (plan.TurnLimit>0) loss.text += "  ·  " + Text("turnsLeft") + " " + plan.TurnLimit;
            Picture("Heart","UI/Generated/Portal/Icons/portal_icon_heart",77,455,87,86).color = new Color32(255,64,85,255);
            if (_incompatible) loss.text = Text("unavailable");
            bool back = preview || _incompatible;
            var button = Picture(back ? "Raid Close Preview" : "Raid Begin Turn",Primary,45,578,725,132);
            button.preserveAspect = false;
            button.raycastTarget = true;
            var action = button.gameObject.AddComponent<Button>();
            action.targetGraphic = button;
            action.onClick.AddListener(Close);
            if (!back) Picture("Play",MenuSceneController.SectorViewArt + "play-mark",192,614,56,54).color = SatinMenuStyle.Ink;
            var caption = Label("Brief Action", Text(back ? "back":"fight"),back ? 70 : 250,590,
                back ? 675 : 420,99,59,true);
            caption.alignment = TextAlignmentOptions.Center;
        }

        private void Close()
        {
            if (_closing) return;
            _closing = true;
            if (_incompatible)
            {
                AppServices.SceneLoader.Load(GameSceneNames.Menu);
                return;
            }
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void OnDisable()
        {
            if (_hud) _hud.gameObject.SetActive(true);
            if (_battle) _battle.AwaitingRaidConfirmation = false;
        }

        private TMP_Text Row(int i, string heading, string value)
        {
            float y = 193 + i * 122;
            if (i > 0) Rule(53,y,710,2);
            Rule(208,y+19,2,82);
            Label("Brief " + heading,Text(heading),234,y+5,515,47,38,true);
            return Label("Brief " + value,Text(value),234,y+51,532,64,29,false);
        }

        private void Rule(float x,float y,float width,float height)
        {
            var rule = Box("Divider",x,y,width,height).gameObject.AddComponent<Image>();
            rule.color = new Color(.16f,.62f,.95f,.66f);
            rule.raycastTarget = false;
        }

        private RectTransform Box(string name,float x,float y,float w,float h)
        {
            var rect = (RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            rect.SetParent(_panel,false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0,1);
            rect.anchoredPosition = new Vector2(x,-y);
            rect.sizeDelta = new Vector2(w,h);
            return rect;
        }

        private Image Picture(string name,string resource,float x,float y,float w,float h)
        {
            var image = Box(name,x,y,w,h).gameObject.AddComponent<Image>();
            image.sprite = GlassUiStyle.Sprite(resource);
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private TMP_Text Label(string name,string value,float x,float y,float w,float h,int size,bool bold)
        {
            var label = Box(name,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            SciFiTextStyle.Apply(label, bold ? GameTextRole.Button : GameTextRole.Body,size,TextAlignmentOptions.MidlineLeft);
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.textWrappingMode = bold ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
            label.color = SatinMenuStyle.Ink;
            label.enableAutoSizing = true;
            label.fontSizeMin = 14;
            label.fontSizeMax = size;
            label.text = value;
            label.raycastTarget = false;
            return label;
        }
    }
}
