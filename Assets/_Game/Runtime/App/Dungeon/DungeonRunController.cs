using System;
using System.Collections.Generic;
using Game.Core;
using Game.Core.Localization;
using Game.Data;
using Game.Data.Save;
using Game.Data.Progression;
using System.Linq;
using Game.Gameplay.Battle.Weapons;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Game.App.Dungeon
{
    public sealed partial class DungeonRunController : MonoBehaviour
    {
        internal const string AnchorArt = "Visuals/DungeonPreview/route_anchor";
        private const float RunSpeed = 2.9f;
        private const float HeroHeight = 1.85f;
        private const float MeleeClearance = HeroHeight * .055f;
        private const float PlasmaSpeed = 13f;
        private const float PlasmaLifetime = 2.4f;
        private const float ShotFlashSeconds = 0.16f;
        private const float HurtDuration = 0.55f;
        // Duration and normalized contact time of the three existing sword attacks.
        private static readonly (float Duration, float Impact)[] Strikes =
        {
            (.875f, .48f), (.875f, .48f), (.62f, .395f)
        };

        [SerializeField] private Camera routeCamera;
        private Transform hero;

        private enum Phase { Start, Travel, Combat, Camp, Complete, Falling }

        private sealed class Stop
        {
            public float DestinationX;
            public GameObject View;
            public DungeonPreviewEnemy Enemy;
        }

        private Stop[] _route;
        private Phase _phase;
        private int _index;
        private readonly List<PlasmaBolt> _bolts = new();
        private readonly List<ShotFlash> _flashes = new();
        private RoundFighterRig _rig;
        private PortalStats _stats;
        private DungeonSkillRun _skills;
        private readonly Dictionary<SkillOpponent, DungeonPreviewEnemy> _opponents = new();
        private int _earned;
        private TMP_Text _vitals;
        private TMP_Text _combatFeedback;
        private float _feedbackUntil;
        private float _fallTime = -1f;
        private float _strikeTime;
        private bool _strikeStarted;
        private int _strikeIndex;
        private float _hurtRemaining;
        private bool _impactApplied;
        private Sprite _campSprite;
        private SpriteRenderer _face;
        private Sprite _plasmaSprite;
        private Vector3 _start;
        private Vector3 _cameraOffset;
        private DungeonLoopingBackground _background;
        private ILocalizationService _localization;
        private Button _action;
        private TMP_Text _actionText;
        private Image _continueIcon;
        private DungeonRouteHud _hud;
        private TMP_Text _campPrompt;
        private TMP_Text _complete;
        private RectTransform _cards;
        [NonSerialized] private bool _initialized;

        private Vector2 _bodyHitRange;
        private static (string species, string[] worn)? _entryLoadout;
        internal static void PrepareLoadout(string species, string[] worn) =>
            _entryLoadout = (species, (string[])worn.Clone());

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearEntryEquipment() => _entryLoadout = null;

        private void Start()
        {
            if (!routeCamera) { enabled = false; return; }
            hero = new GameObject("RaccoonRig").transform;
            hero.SetParent(transform, false);
            _start = hero.position;
            _cameraOffset = routeCamera.transform.position - _start;
            var inventory = AppServices.SaveService?.Current?.inventory;
            string species = _entryLoadout?.species ?? RoundFighterRig.PlayableId(inventory?.selectedSpecies);
            var worn = _entryLoadout?.worn ?? (inventory?.portalGear ?? new PortalWardrobe()).LoadoutFor(species);
            _entryLoadout = null;
            _rig = PortalGearArt.Build(hero, worn, HeroHeight, species);
            _rig.EnableCombatExpressions(species, CombatExpressionMode.DamageOnly);
            _stats = PortalGearCatalog.Resolve(worn);
            _face = _rig.Body;
            var bounds = _face.bounds;
            _bodyHitRange = new Vector2(bounds.min.y + bounds.size.y * .1f, bounds.max.y) - Vector2.one * hero.position.y;
            _plasmaSprite = CreatePlasmaArtwork();
            CreateWorld();
            _localization = LocalizationRuntime.Service ?? new JsonLocalizationService(JsonLocalizationService.DefaultLanguageCode);
            CreateUi();
            _localization.LanguageChanged += RefreshText;
            _initialized = true;
            ResetRoute();
        }

        private void SetMotionArtwork(bool moving) => _rig.Moving = moving;

        private void CreateWorld()
        {
            _background = new DungeonLoopingBackground(transform, _start.x);
            var heavy = CreateEnemy(2, 46f, false);
            var gunner = CreateEnemy(2, 49.6f, true);
            float lastCamp = (heavy.DestinationX + gunner.DestinationX) / 2;
            _route = new[]
            {
                CreateEnemy(0, 8f, false),
                CreateEnemy(0, 11.6f, true),
                CreateCamp(18.8f, 1),
                CreateEnemy(1, 27f, false),
                CreateEnemy(1, 30.6f, true),
                CreateCamp(37f, 2),
                heavy,
                CreateCamp(lastCamp + .9f, 3),
                gunner
            };
        }

        private Stop CreateEnemy(int tier, float x, bool ranged)
        {
            var enemy = new DungeonPreviewEnemy(transform, tier, x, ranged, HeroHeight);
            _opponents.Add(enemy.State, enemy);
            float heroFrontOffset = _rig.GetStandingSkinBounds().max.x - hero.position.x;
            return new Stop { DestinationX = enemy.StandingFrontX - heroFrontOffset - MeleeClearance,
                View = enemy.View, Enemy = enemy };
        }

        private Stop CreateCamp(float x, int ordinal)
        {
            var camp = new GameObject(ordinal == 1 ? "Camp" : "Camp " + ordinal);
            camp.transform.SetParent(transform, false);
            camp.transform.localPosition = new Vector3(x + 1.05f, -0.04f);
            if (!_campSprite)
            {
                var texture = Resources.Load<Texture2D>(AnchorArt);
                _campSprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    new Vector2(0.5f, 0.045f), texture.height / 2.12f, 0, SpriteMeshType.FullRect);
                _campSprite.name = texture.name;
            }
            var view = camp.AddComponent<SpriteRenderer>();
            view.sprite = _campSprite;
            view.sortingOrder = -2;
            return new Stop { DestinationX = x - .9f, View = camp };
        }

        private void Update()
        {
            if (!_initialized)
                return;

            var deltaTime = Time.deltaTime;
            if (_combatFeedback.enabled && Time.time >= _feedbackUntil)
                _combatFeedback.enabled = false;
            if (_hurtRemaining > 0f && _phase != Phase.Falling)
            {
                _hurtRemaining -= deltaTime;
                if (_hurtRemaining <= 0f)
                    _face.color = Color.white;
            }

            if (_phase is Phase.Travel or Phase.Combat)
                TickSkills(deltaTime);
            switch (_phase)
            {
                case Phase.Travel:
                    if (!GiftOpen) Travel(deltaTime);
                    break;
                case Phase.Combat:
                    Fight();
                    break;
                case Phase.Camp:
                    SetMotionArtwork(false);
                    break;
                case Phase.Falling:
                    _fallTime += deltaTime;
                    _rig.Fall(_fallTime, -1f);
                    if (_fallTime >= 2f)
                    {
                        hero.gameObject.SetActive(false);
                        _phase = Phase.Complete;
                        RefreshUi();
                    }
                    break;
                case Phase.Complete:
                    if (_fallTime < 0f)
                        SetMotionArtwork(false);
                    break;
            }

            if (_fallTime < 0f)
                routeCamera.transform.position = hero.position + _cameraOffset;
            _background.Follow(routeCamera);
            _hud.SetPosition(hero.position.x);
            TickEnemies(deltaTime);
            TickPlasma(deltaTime);
        }

        private void Travel(float deltaTime)
        {
            if (_skills.Kills == _opponents.Count) { AdvanceStop(); return; }
            var stop = _route[_index];
            var destination = stop.DestinationX;
            var position = hero.position;
            position.x = Mathf.MoveTowards(position.x, destination, RunSpeed * deltaTime);
            hero.position = position;
            if (position.x < destination)
                return;

            if (stop.Enemy == null)
            {
                _phase = Phase.Camp;
                _skills.EnterCamp();
                RefreshUi();
                return;
            }

            if (!stop.Enemy.Alive) { AdvanceStop(); return; }
            _phase = Phase.Combat;
            _skills.BeginEncounter(stop.Enemy.State);
            _strikeStarted = false;
            SetMotionArtwork(false);
            RefreshUi();
        }

        private void BeginStrike()
        {
            _strikeStarted = true;
            _strikeTime = 0;
            _impactApplied = false;
        }

        private void Fight()
        {
            var enemy = _route[_index].Enemy;
            if (!_strikeStarted)
            {
                if (!enemy.Alive) { AdvanceStop(); return; }
                BeginStrike();
                return;
            }

            var strike = Strikes[_strikeIndex];
            _strikeTime += Time.deltaTime * _skills.AttackSpeed;
            var progress = _strikeTime / strike.Duration;
            _rig.SetSwordPose(progress, strike.Impact, duration: strike.Duration);
            if (!_impactApplied && progress >= strike.Impact)
            {
                _impactApplied = true;
                _skills.Strike(enemy.State);
            }
            if (progress < 1f)
                return;

            _rig.SetSwordPose(0, .5f);
            if (enemy.Health > 0)
            {
                BeginStrike();
                _strikeIndex = (_strikeIndex + 1) % Strikes.Length;
                return;
            }
            _strikeIndex = (_strikeIndex + 1) % Strikes.Length;
            AdvanceStop();
        }

        private void AdvanceStop()
        {
            _skills.LeaveEncounter();
            _index++;
            _phase = _index < _route.Length && _skills.Kills < _opponents.Count ? Phase.Travel : Phase.Complete;
            SetMotionArtwork(_phase == Phase.Travel);
            RefreshUi();
        }

        private void TickEnemies(float deltaTime)
        {
            var fighting = _phase == Phase.Combat;
            var activeRoute = fighting || _phase == Phase.Travel;
            foreach (var stop in _route)
            {
                var enemy = stop.Enemy;
                if (enemy == null)
                    continue;
                var canAct = activeRoute && (enemy.Ranged
                    ? enemy.InForwardView(routeCamera, hero.position)
                    : fighting && stop == _route[_index]);

                bool stunned = enemy.Alive && _skills.Stunned(enemy.State);
                float elapsed = deltaTime;
                if (enemy.Alive) elapsed = activeRoute && !stunned ? deltaTime * _skills.EnemySpeed(enemy.State) : 0f;
                if (!enemy.Tick(elapsed, canAct, stunned))
                    continue;
                if (enemy.Ranged)
                {
                    if (!_skills.RedirectEnemyShot(enemy.State)) FirePlasma(enemy);
                }
                else
                    ShowHeroImpact(enemy.State, enemy.HitDamage, false);
            }
        }

        private void ShowHeroImpact(SkillOpponent source, int raw, bool ranged)
        {
            if (_fallTime >= 0f)
                return;
            int previousHealth = _skills.HP;
            int hit = _skills.Incoming(source, raw, ranged, _phase == Phase.Travel);
            if (_skills.HP < previousHealth) _rig.PlayDamageExpression();
            RefreshVitals();
            if (_skills.HP == 0) { BeginFall(); return; }
            if (hit == 0) return;
            _hurtRemaining = HurtDuration;
            _face.color = new Color(1f,.65f,.65f);
        }

        // Also exposed in the editor to inspect the shared death animation.
        [ContextMenu("Preview Hero Death")]
        public void PreviewHeroDeath()
        {
            if (!_initialized || _fallTime >= 0f)
                return;
            ClearPlasma();
            BeginFall();
        }

        private void BeginFall()
        {
            _phase = Phase.Falling;
            _fallTime=0f;
            _rig.Moving=false;
            RefreshUi();
        }

        private sealed class PlasmaBolt
        {
            public Transform View;
            public float Remaining;
            public int Damage;
            public SkillOpponent Shooter;
        }

        private sealed class ShotFlash
        {
            public SpriteRenderer View;
            public Color Color;
            public float Age;
            public Vector3 RayScale;
        }

        private Vector3 HeroChest => hero.position + Vector3.up * (HeroHeight * 0.57f);

        private void FirePlasma(DungeonPreviewEnemy enemy)
        {
            var origin = enemy.Muzzle;
            var bolt = CreatePlasmaView("EnemyPlasmaBolt", origin, enemy.Plasma);
            bolt.transform.rotation = Quaternion.Euler(0f, 0f, 180f);
            bolt.transform.localScale = new Vector3(0.55f, 0.18f, 1f);
            _bolts.Add(new PlasmaBolt { View = bolt.transform, Remaining = PlasmaLifetime, Damage = enemy.HitDamage, Shooter = enemy.State });
            MakeFlash("PlasmaMuzzleFlash_" + enemy.View.name, origin, enemy.Plasma);
        }

        private void MakeFlash(string name, Vector3 position, Color color)
        {
            var flash = CreatePlasmaView(name, position, color);
            flash.transform.localScale = Vector3.one * 0.30f;
            _flashes.Add(new ShotFlash { View = flash, Color = color });
        }

        private SpriteRenderer CreatePlasmaView(string label, Vector3 point, Color color)
        {
            var view = new GameObject(label).AddComponent<SpriteRenderer>();
            view.transform.SetParent(transform, false);
            view.transform.position = point;
            view.sprite = _plasmaSprite;
            view.color = color;
            view.sortingOrder = 60;
            return view;
        }

        private void TickPlasma(float deltaTime)
        {
            for (var i = _bolts.Count - 1; i >= 0; i--)
            {
                var bolt = _bolts[i];
                var start = bolt.View.position;
                var end = start + Vector3.left * (PlasmaSpeed * deltaTime);
                bolt.Remaining -= deltaTime;
                // The hero is the only target of enemy plasma. Allies never resolve an impact.
                if ((_phase == Phase.Travel || _phase == Phase.Combat) && TryHitHero(start, end, out var impact))
                {
                    ShowHeroImpact(bolt.Shooter, bolt.Damage, true);
                    MakeFlash("PlasmaHeroImpact", impact, new Color(1f, 0.68f, 0.41f));
                }
                else if (bolt.Remaining > 0f)
                {
                    bolt.View.position = end;
                    continue;
                }
                Destroy(bolt.View.gameObject);
                _bolts.RemoveAt(i);
            }

            for (var i = _flashes.Count - 1; i >= 0; i--)
            {
                var flash = _flashes[i];
                flash.Age += deltaTime;
                var progress = Mathf.Clamp01(flash.Age / ShotFlashSeconds);
                var color = flash.Color;
                color.a = 1f - DungeonPreviewEnemy.Ease(progress);
                flash.View.color = color;
                flash.View.transform.localScale = flash.RayScale == Vector3.zero
                    ? Vector3.one * Mathf.Lerp(0.30f, 0.68f, progress) : flash.RayScale;
                if (progress >= 1f)
                {
                    Destroy(flash.View.gameObject);
                    _flashes.RemoveAt(i);
                }
            }
        }

        private bool TryHitHero(Vector3 start, Vector3 end, out Vector3 impact)
        {
            var chest = HeroChest;
            var halfWidth = HeroHeight * 0.22f;
            impact = start;
            impact.x = Mathf.Min(start.x, chest.x + halfWidth);
            return end.x <= impact.x && impact.x >= chest.x - halfWidth &&
                start.y >= hero.position.y + _bodyHitRange.x && start.y <= hero.position.y + _bodyHitRange.y;
        }

        private void ClearPlasma()
        {
            foreach (var bolt in _bolts)
                Destroy(bolt.View.gameObject);
            foreach (var flash in _flashes)
                Destroy(flash.View.gameObject);
            _bolts.Clear();
            _flashes.Clear();
        }

        private static Sprite CreatePlasmaArtwork()
        {
            const int size = 48;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "DungeonPreviewPlasma",
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var offset = new Vector2((x + 0.5f) * 2f / size - 1f, (y + 0.5f) * 2f / size - 1f);
                var radius = offset.magnitude;
                var alpha = 1f - DungeonPreviewEnemy.Ease(Mathf.InverseLerp(0.28f, 1f, radius));
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, size);
        }

        private void ResetRoute()
        {
            _combatFeedback.enabled = false;
            _earned = 0;
            _phase = Phase.Start;
            _index = 0;
            _strikeIndex = 0;
            _fallTime=-1f;
            hero.gameObject.SetActive(true);
            _rig.Fall(0f, -1f);
            _rig.SetSwordPose(0, .5f);
            ClearPlasma();
            _hurtRemaining = 0f;
            _face.color = Color.white;
            SetMotionArtwork(false);
            hero.position = _start;
            routeCamera.transform.position = _start + _cameraOffset;
            _background.Follow(routeCamera);
            foreach (var stop in _route)
            {
                stop.View.SetActive(true);
                stop.Enemy?.Reset();
            }
            StartSkills();
            RefreshUi();
        }

        private void UseAction()
        {
            switch (_phase)
            {
                case Phase.Start:
                    _phase = Phase.Travel;
                    break;
                case Phase.Camp when _skills.LeaveCamp():
                    _index++;
                    _phase = Phase.Travel;
                    // The run resumes when the automatically granted card is dismissed.
                    if (ShowSkillGift()) { RefreshUi(); return; }
                    break;
                case Phase.Complete:
                    ResetRoute();
                    return;
                default:
                    return;
            }
            SetMotionArtwork(true);
            RefreshUi();
        }

        private void CreateUi()
        {
            var canvas = new GameObject("DungeonCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)canvas.transform;
            var bottom = new Vector2(0.5f, 0f);
            var right = new Vector2(1f, 0.5f);
            _combatFeedback=Label(root,"Combat Feedback",new Vector2(.5f,1f),new Vector2(0,-108),new Vector2(400,30),GameTextRole.Caption,21);
            _vitals=Label(root,"Hero Health",new Vector2(.5f,1f),new Vector2(0,-77),new Vector2(360,38),GameTextRole.Numeric,24);
            _action = ButtonAt(root, "RouteAction", right, new Vector2(-118f, 0f), new Vector2(182f, 72f),
                Color.white, UseAction, out _actionText);
            _complete = Label(root, "RouteComplete", bottom, new Vector2(0f, 146f),
                new Vector2(560f, 40f), GameTextRole.Success, 28);
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var events = new GameObject("DungeonEvents", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform, false);
            }

            var camps = _route.Where(stop => stop.Enemy == null).Select(stop => stop.DestinationX).ToArray();
            _hud = new DungeonRouteHud(root, _start.x, camps, _route[^1].DestinationX,
                _opponents.Count, _campSprite, MenuSceneController.ReturnFromDungeon);
            CreateSkillCards(root);
            _action.image.sprite = _hud.GreenButton;
            _continueIcon = Rect(_action.transform, "ContinueIcon", Vector2.one * 0.5f, Vector2.zero,
                new Vector2(42f, 42f)).gameObject.AddComponent<Image>();
            _continueIcon.sprite = _hud.Chevron;
            _continueIcon.preserveAspect = true;
            _continueIcon.raycastTarget = false;
            _continueIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);
        }

        private static RectTransform Rect(Transform parent, string objectName, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static TMP_Text Label(Transform parent, string objectName, Vector2 anchor, Vector2 position, Vector2 size,
            GameTextRole role, int fontSize)
        {
            var text = Rect(parent, objectName, anchor, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            text.raycastTarget = false;
            SciFiTextStyle.Apply(text, role, fontSize, TextAlignmentOptions.Center);
            return text;
        }

        private static Button ButtonAt(Transform parent, string objectName, Vector2 anchor, Vector2 position, Vector2 size,
            Color color, UnityEngine.Events.UnityAction click, out TMP_Text label)
        {
            var rect = Rect(parent, objectName, anchor, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(click);
            label = Label(rect, "Label", Vector2.one * 0.5f, Vector2.zero, size - new Vector2(18f, 6f),
                GameTextRole.Button, 26);
            return button;
        }

        private void RefreshUi()
        {
            var camp = _phase == Phase.Camp;
            _cards.gameObject.SetActive(camp);
            _complete.gameObject.SetActive(_phase == Phase.Complete);
            _action.gameObject.SetActive(_phase is Phase.Start or Phase.Camp or Phase.Complete);
            _action.interactable = !camp || _skills.CanLeaveCamp;
            _continueIcon.gameObject.SetActive(camp);
            _actionText.enabled = !camp;
            _hud.SetCleared(_skills.Kills);
            RefreshText();
        }

        private void ShowFeedback(string message)
        {
            _combatFeedback.text = message;
            _combatFeedback.enabled = true;
            _feedbackUntil = Time.time + .7f;
        }

        private void RefreshVitals()
        {
            _shownHP = _skills.HP;
            _shownMax = _skills.MaxHP;
            _shownPlate = _skills.Plate;
            _vitals.text=GameText.Localized("portalGear.vitals",string.Empty,new LocalizationArgument("hp",_skills.HP),new LocalizationArgument("max",_skills.MaxHP));
            if (_skills.PlateCapacity > 0)
                _vitals.text += "    " + _localization.Translate("portalMenu.shields") + "  " + _shownPlate + "/" + _skills.PlateCapacity;
        }

        private void RefreshText()
        {
            if (_phase == Phase.Camp) RefreshSkillCards();
            RefreshSkillGift();
            RefreshVitals();
            _complete.text = _localization.Translate(_fallTime>=0 ? "portalGear.defeat" : "dungeon.test.complete")+
                "  "+GameText.Localized("portalGear.reward",string.Empty,new LocalizationArgument("value",_earned));
            _actionText.text = _localization.Translate(_phase switch
            {
                Phase.Camp => "dungeon.test.continue",
                Phase.Complete => "dungeon.test.restart",
                _ => "dungeon.run.start"
            });
            _hud.SetLabels(
                GameText.Localized("dungeon.run.depth", string.Empty, new LocalizationArgument("depth", "01")),
                _localization.Translate("dungeon.run.returnToPortal"),
                _skills.LastSelected == PortalSkill.None || _phase == Phase.Camp ? string.Empty :
                    _localization.Translate(_skills.LastSelected.NameKey()),
                _localization.Translate("portalSkill.runOnly"));
        }

        private void OnDestroy()
        {
            if (_localization != null)
                _localization.LanguageChanged -= RefreshText;
            if (_route != null)
                foreach (var stop in _route)
                    stop.Enemy?.Dispose();
            _background?.Dispose();
            _hud?.Dispose();
            if (_plasmaSprite != null)
            {
                Destroy(_plasmaSprite.texture);
                Destroy(_plasmaSprite);
            }
            Destroy(_campSprite);
        }
    }
}
