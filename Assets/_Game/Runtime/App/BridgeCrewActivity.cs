using System;
using Game.Core;
using UnityEngine;
using UnityEngine.UI;
using static Game.App.BridgeCrewFigure;
using static Game.App.BridgeCrewDirector;

namespace Game.App
{
    // Coordinates in this component are the painted bridge's reference pixels, with Y up.
    internal sealed class BridgeCrewActivity : MonoBehaviour
    {
        private const string Art = "UI/Generated/MainMenu/";
        private const float Period = 26f;
        private RectTransform _stage;
        private Vector2 _referenceSize;
        private BridgeCrewFigure _figure;
        private Sprite[] _turn, _slides, _jawFrames;
        private Image _jaw;
        private float _breathClock, _breathRate;
        private Sprite _original;
        private BridgeCrewDirector _director;
        private bool _dragon;
        private float _cycle = Period;
        private Sprite[] _flameFrames;
        private Vector2[] _dragonRoute, _returnRoute, _resumeRoute;
        private RectTransform _viewport;
        private float _flameStop = float.NaN;
        private Image _flame, _shock, _angryEyes;
        private Material _shockMaterial;
        private static readonly int Exposure = Shader.PropertyToID("_Exposure");
        private float _airHeight;
        private Image _body, _tool, _shadow, _scanTarget;
        private Image _prop, _effect, _secondary, _portrait;
        private RectTransform _lever;
        private Action<float> _sample;
        private (float From, float Until, float Stretch)[] _timing;
        private float _clock, _phase, _previousClock;
        private int _loop;
        private Func<string, Sprite> _load;

        private BridgeConsoleScreen[] _screens;
        private Material _consoleMaterial;
        private static readonly int[][] CommandSequences =
        {
            new[] { 0, 2, 1, 3, 2, 0, 1, 3 },
            new[] { 3, 1, 0, 2, 1, 3, 2, 0 },
            new[] { 1, 3, 2, 0, 3, 2, 0, 1 }
        };
        // These intervals separate the authored station actions. Only the command
        // sequence is played more slowly while a character is actively gesturing.
        private static readonly (float, float, float)[] CaptainTiming = {
            (0f, 1f, IdleStretch), (6.7f, 8.3f, IdleStretch), (8.3f, 13.3f, 1.65f),
            (13.3f, 16.5f, IdleStretch), (23.5f, Period, IdleStretch)
        };
        private static readonly (float, float, float)[] GolemTiming = {
            (0f, .65f, IdleStretch), (6.08f, 8.18f, IdleStretch), (14.1f, 17.6f, IdleStretch),
            (30.1f, 31f, IdleStretch)
        };
        private static readonly (float, float, float)[] RobotTiming = {
            (0f, .74f, IdleStretch), (7.92f, 8.05f, IdleStretch), (13.40f, 14.45f, IdleStretch),
            (27.76f, 30f, IdleStretch)
        };
        private static readonly (float, float, float)[] DragonTiming = {
            (1.56f, 1.75f, IdleStretch), (6.28f, 6.32f, IdleStretch), (8.38f, 11.37f, IdleStretch),
            (13.03f, 16.02f, IdleStretch), (17.68f, 18.38f, IdleStretch), (23.80f, 25.32f, IdleStretch),
            (42.05f, 42.25f, IdleStretch), (47.94f, 48f, IdleStretch)
        };
        // On a wide screen the final fire is already at the home station. On a
        // narrower screen this same stretch of the pose clock is the walk home.
        private static readonly (float, float, float)[] DragonHomeTiming = { (44.24f, 48f, IdleStretch) };

        // Ground contacts are expressed relative to each station's home.
        // The repeated terminal landing brings both feet together at the glass.
        private static readonly Vector2[] GolemRoute = {
            Vector2.zero, new(-16, 8), new(-36, 18), new(-57, 29), new(-80, 39),
            new(-102, 49), new(-124, 59), new(-145, 67), new(-145, 67)
        };
        private static readonly Vector2[] RobotRoute = {
            Vector2.zero, new(8, -12), new(16, -24), new(25, -43), new(35, -62),
            new(45, -80), new(56, -87), new(66, -86), new(76, -82),
            new(86, -76), new(96, -71), new(96, -71)
        };

        internal void Bind(string species, Vector2 referenceSize, Func<string, Sprite> load, BridgeCrewDirector director)
        {
            _director = director;
            _dragon = species == "dragon";
            _breathRate = species switch { "raccoon" => CaptainBreathRate, "golem" => 1.28f, "robot" => 1.55f, _ => 1.90f };
            _load = load;
            _referenceSize = referenceSize;
            _stage = Node("Bridge Activity " + species, (RectTransform)transform, Vector2.zero, referenceSize);
            _stage.anchorMin = _stage.anchorMax = _stage.pivot = new Vector2(0f, 1f);
            _stage.anchoredPosition = Vector2.zero;
            Fit();
            switch (species)
            {
                case "raccoon":
                    ArtImage("Empty Command Seat", "captain_seat_back", 775.5f, 576.5f, 347, 255);
                    MakeFigure(species, 753, 659, .52f, 1f, false);
                    var rail = ArtImage("Command Rail", "captain_seat_front", 775.5f, 576.5f, 347, 255);
                    _consoleMaterial = new Material(Resources.Load<Shader>(Art + "BridgeConsoleDisplay"));
                    var radar = load(Art + "captain_radar").texture;
                    _screens = new BridgeConsoleScreen[4];
                    for (int i = 0; i < _screens.Length; ++i)
                        _screens[i] = BridgeConsoleScreen.Attach(rail.rectTransform, i, _consoleMaterial, radar);
                    _effect = ArtImage("Command Key Light", "bridge_key_glint", 722, 604, 31, 17);
                    _figure.SetUpCaptain(load(Art + "captain_champion_dream"));
                    _timing = CaptainTiming;
                    _sample = Captain;
                    break;
                case "golem":
                    MakeFigure(species, 1121, 655, .41f, 1f);
                    _lever = Node("Lever Hinge", _stage, new Vector2(1248, -596), Vector2.zero);
                    Draw("Pressure Lever", _lever, new Vector2(-9, 6.5f), new Vector2(78, 63), load(Art + "golem_handle"));
                    _lever.SetSiblingIndex(_figure.Root.GetSiblingIndex());
                    _prop = Draw("Rum Bottle", _figure.Root, Vector2.zero, new Vector2(35, 48), load(Art + "golem_rum"));
                    _prop.transform.SetSiblingIndex(_figure.NearHand.GetSiblingIndex());
                    _effect = ArtImage("Vapour", "golem_vapour", 1060, 621, 83, 52);
                    _effect.transform.SetSiblingIndex(_figure.Root.GetSiblingIndex());
                    _phase = 5.6f;

                    _turn = LoadPoses("golem_turn", 32, 8);

                    MakeJaw("Drinking Mouth", "golem_sip", 16, new Rect(199,230,233,104));
                    _cycle = 31f;
                    _timing = GolemTiming;
                    _sample = Golem;
                    break;
                case "robot":
                    MakeFigure(species, 456, 514, .35f, -1f);
                    _effect = Draw("Palm Scan", _figure.Root, Vector2.zero, new Vector2(45, 25), load(Art + "robot_scan"));
                    _scanTarget = ArtImage("Scan Contact", "bridge_key_glint", 377, 409, 20, 14);
                    _prop = ArtImage("Panel Diagnostic", "bridge_key_glint", 387, 424, 28, 16);
                    _phase = 13.4f;
                    
                    _tool = Draw("Panel Screwdriver", _figure.FarHand, Vector2.zero, new Vector2(46, 12), load(Art + "robot_screwdriver"));
                    _tool.rectTransform.SetParent(_figure.Root, false);
                    _tool.rectTransform.SetSiblingIndex(_figure.FarHand.GetSiblingIndex());
                    _tool.rectTransform.localScale = new Vector3(-1, 1, 1);
                    _shock = Draw("Electrical Discharge", _figure.Body, Vector2.zero,
                        _figure.Body.rect.size * 1.40f, null);
                    _shockMaterial = new Material(Resources.Load<Shader>("Visuals/FighterExposure"));
                    _shock.material = _shockMaterial;
                    _angryEyes = _figure.CreateNativeAnger();
                    _cycle = 30f;
                    _timing = RobotTiming;
                    _sample = Robot;
                    break;
                case "dragon":
                    _portrait = transform.Find("dragon_monitor").GetComponent<Image>();
                    _prop = ArtImage("Mission Route Display", "dragon_route_display", 1568, 440, 164, 178);
                    MakeFigure(species, 1451, 681, .48f, 1f);
                    _effect = ArtImage("Humming Notes", "dragon_notes", 1531, 572, 33, 33);
                    _secondary = ArtImage("Humming Echo", "dragon_notes", 1531, 572, 24, 24);
                    _turn = LoadPoses("dragon_front", 32, 8);
                    _slides = new[] { _portrait.sprite, _prop.sprite, load(Art + "dragon_screen_hunter"),
                        load(Art + "dragon_screen_quarry_miner"), load(Art + "dragon_screen_relay") };
                    MakeJaw("Whistling Lips", "dragon_jaw", 16, new Rect(305,425,433,245));
                    _flameFrames = LoadPoses("bridge_flame", 24, 6, "Visuals/Burn/flame_atlas");
                    _flame = Draw("Return Flame", _figure.Body, Vector2.zero, new Vector2(250, 340), _flameFrames[0]);
                    var muzzle = _flame.rectTransform;
                    muzzle.anchorMin = muzzle.anchorMax = new Vector2(611f/745f, 1f-545f/756f);
                    muzzle.pivot = new Vector2(.5f, 28f/256f);
                    muzzle.anchoredPosition = Vector2.zero;
                    float exitDistance = _referenceSize.x - 1451f + _figure.Body.rect.width + 60f;
                    _dragonRoute = DragonDeckRoute(0f, exitDistance);
                    _viewport = (RectTransform)GetComponentInParent<Canvas>().rootCanvas.transform;
                    _cycle = 48f;
                    _timing = DragonTiming;
                    _sample = Dragon;
                    break;
            }
            _body = _figure.Body.GetComponent<Image>();
            _original = _body.sprite;
            _director.Register(_figure, captain: species == "raccoon", travels: _dragon);
            _clock = _previousClock = _phase;
            _sample(_clock);
        }

        private Image ArtImage(string name, string file, float x, float y, float w, float h) =>
            Draw(name, _stage, new Vector2(x, -y), new Vector2(w, h), _load(Art + file));

        private void MakeFigure(string species, float x, float y, float size, float facing, bool shadow = true)
        {
            if (shadow)
                _shadow = ArtImage("Feet Shadow", "alien_floor_shadow", x, y, size * 380f, size * 62f);
            _figure = new BridgeCrewFigure(_stage, "Bridge Figure " + species, species, new Vector2(x, -y), size, facing, _load);
        }

        private void OnDestroy()
        {
            _figure?.Release();
            if (_shockMaterial) Destroy(_shockMaterial);
            if (_consoleMaterial) Destroy(_consoleMaterial);
        }

        private void OnRectTransformDimensionsChange() => Fit();
        private void Fit()
        {
            if (!_stage) return;
            var fit = ((RectTransform)transform).rect.size / _referenceSize;
            _stage.localScale = new Vector3(fit.x, fit.y, 1f);
        }

        private void OnEnable()
        {
            _clock = _previousClock = _phase;
            _loop = 0;
            _sample?.Invoke(_clock);
            _figure?.BeginIdlePause();
        }

        private void OnDisable()
        {
            if (_director) _director.EndTrip(_figure);
        }

        private void Update()
        {
            _breathClock = Mathf.Repeat(_breathClock + Time.deltaTime * _breathRate, 2f * Mathf.PI);
            _previousClock = _clock;
            if (_figure.CanAdvanceAction)
            {
                var timing = _dragon && _clock >= 44.13f && _resumeRoute == null ? DragonHomeTiming : _timing;
                float next = AdvanceTimeline(_clock, Time.deltaTime, timing);
                if (!_dragon || next < Period || _director.TryBeginTrip(_figure)) _clock = next;
                if (_clock >= _cycle)
                {
                    if (_dragon) _director.EndTrip(_figure);
                    _clock %= _cycle;
                    ++_loop;
                }
            }
            _sample(_clock);
            if (_dragon && _clock >= Period)
            {
                _figure.Ready = false;
                if (_clock >= 32f) _director.OffDeck(_figure);
            }
            if (_shadow)
            {
                _shadow.rectTransform.anchoredPosition = _figure.Root.anchoredPosition - Vector2.up * _airHeight;
                float depth = _figure.Root.localScale.y;
                _shadow.rectTransform.localScale = new Vector3(depth, depth, 1f);
            }
        }

        private static float Ease(float t, float a, float b) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));
        private static float Hold(float t, float a, float b, float c, float d) => Ease(t, a, b) - Ease(t, c, d);
        private static void Opacity(Image image, float value)
        {
            image.enabled = value > .002f;
            if (image.enabled) image.color = new Color(1f, 1f, 1f, value);
        }

        private void Breathe(float activity)
        {
            _figure.Ready = activity < .002f;
            _figure.Breathe(_breathClock + _phase, 1f - activity);
        }

        private void CueAt(float time, float marker, FighterExpression emotion, float facing)
        {
            if (_previousClock < marker && time >= marker) _director.React(emotion, facing);
        }

        private void MakeJaw(string name, string atlas, int count, Rect pixels)
        {
            var body = _figure.Body;
            Vector2 source = body.GetComponent<Image>().sprite.rect.size;
            _jawFrames = LoadPoses(atlas, count, 4);
            _jaw = Draw(name, body, Vector2.zero, Vector2.zero, _jawFrames[0]);
            var rect = _jaw.rectTransform;
            rect.anchorMin = new Vector2(pixels.xMin/source.x, 1f-pixels.yMax/source.y);
            rect.anchorMax = new Vector2(pixels.xMax/source.x, 1f-pixels.yMin/source.y);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private void SetJaw(float amount)
        {
            _jaw.enabled = amount > .002f;
            if (_jaw.enabled) _jaw.sprite = AtPose(_jawFrames, amount);
        }

        private void Captain(float t)
        {
            var stand = Hold(t, 1f, 2.3f, 5.5f, 6.7f);
            var look = stand * (1f - 2f * Ease(t, 3.35f, 4.45f));
            var typing = Hold(t, 8.3f, 8.8f, 12.77f, 13.3f);
            var switchMode = Hold(t, 16.5f, 17.5f, 18.34f, 19f);
            var survey = Hold(t, 17.67f, 18.18f, 22.8f, 23.5f);
            float beats = Mathf.Clamp((t - 8.62f) / .54f, 0f, 7.99f);
            int beat = (int)beats;
            var sequence = CommandSequences[_loop % CommandSequences.Length];
            int panel = sequence[beat];
            bool radarTap = t >= 16.5f && t < 19f;
            if (radarTap) panel = 2;
            var target = _screens[panel].TouchPoint(_stage);
            float stroke = Hold(beats - beat, .02f, .42f, .58f, .96f) * typing;
            if (radarTap) stroke = Hold(t, 16.5f, 17.45f, 17.65f, 18.2f);
            float contact = radarTap ? 17.5f : 8.62f + (beat + .46f) * .54f;
            if (_previousClock < contact && t >= contact)
                _screens[panel].enabled = !_screens[panel].enabled;
            float previousTargetX = _screens[sequence[Mathf.Max(0, beat - 1)]].TouchPoint(_stage).x;
            float gazeX = Mathf.Lerp(previousTargetX, target.x, Ease(beats - beat, .02f, .40f));
            float glance = (gazeX - 765f) / 75f * typing;
            var near = new Vector2(9f * stand, 23f + 12f * stand);
            var far = new Vector2(13f + 12f * switchMode, 17f + 16f * stand - 12f * switchMode);
            var turn = Hold(t, 1.7f, 2.25f, 4.75f, 5.30f);
            _figure.Pose(new Vector2(3f * look + 5f * glance, 0), -5f * look - 4f * glance, near, far);
            _figure.TurnJoints(turn, -24f);
            Breathe(Mathf.Max(stand, typing, switchMode, survey));
            _figure.CanReactWhileActive = survey > 0f && Mathf.Max(stand, typing, switchMode) < .002f;
            _figure.FarHand.Rotate(0, 0, -16f * switchMode);
            bool left = panel <= 1;
            var hand = left ? _figure.NearHand : _figure.FarHand;
            var local = (Vector2)_figure.Root.InverseTransformPoint(_stage.TransformPoint(target));
            var direction = local - hand.anchoredPosition;
            BridgeCrewFigure.Reach(hand, new Vector2(left ? .27f : -.27f, .23f),
                new Vector2(left ? -.24f : .24f, -.31f), direction, local, stroke);
            _effect.rectTransform.anchoredPosition = target;
            Opacity(_effect, radarTap ? Hold(t, 17.46f, 17.5f, 17.63f, 17.76f)
                : typing * Hold(beats - beat, .39f, .46f, .57f, .72f));
        }

        private void Golem(float t)
        {
            CueAt(t, 18.05f, FighterExpression.Smirk, 1f);
            var grip = Hold(t, .65f, 1.60f, 5.12f, 6.08f);
            var pull = Hold(t, 1.78f, 3.08f, 3.94f, 5f);
            var drink = Hold(t, 8.6f, 10.35f, 12.20f, 13.65f);
            var sip = Hold(t, 10.35f, 10.85f, 11.76f, 12.25f);
            SetJaw(sip);
            var twist = Quaternion.Euler(0, 0, 29f * pull);
            _lever.localRotation = twist;
            var handle = new Vector2(127, 59) + (Vector2)(twist * new Vector3(-37, 27));
            var glance = Hold(t, 19.25f, 20.05f, 21.55f, 22.48f);
            var wave = glance * Mathf.Sin((t - 19.6f) * 7f);
            var walk = Hold(t, 20.9f, 24.25f, 26f, 29.9f);
            var turn = Hold(t, 20.25f, 20.89f, 25.10f, 25.76f);
            _body.sprite = turn > 0f ? AtPose(_turn, turn) : _original;
            var near = Vector2.Lerp(Vector2.zero, new Vector2(100, 26), drink) + new Vector2(12f * wave, 28f * glance);
            var far = Vector2.Lerp(Vector2.zero, handle - _figure.FarRest, grip);
            _figure.Pose(new Vector2(4f * pull - 4f * glance , 0f), -7f * pull + 6f * sip + 5f * glance, near, far);
            _figure.TurnJoints(turn, 136f, orientToHeading: true);
            _figure.FollowFootsteps(GolemRoute, walk, .80f);
            var walking = Hold(t, 20.78f, 21f, 24.17f, 24.47f)
                + Hold(t, 25.83f, 26.14f, 29.78f, 30.10f);
            Breathe(Mathf.Max(grip, drink, glance, turn, walking));
            var hand = _figure.NearHand;
            hand.Rotate(0, 0, -22f * glance + 24f * wave);
            _figure.FarHand.Rotate(0, 0, 23f * grip + 29f * pull);
            PutBehindHand(_prop, _figure.NearHand);
            var bottle = _prop.rectTransform;
            bottle.localRotation = Quaternion.Euler(0, 0, 8f + 59f * sip);
            Vector2 neck = Vector2.Scale(bottle.rect.size, new Vector2(0, .29f));
            Vector2 rim = Vector2.up * bottle.rect.height * .48f;
            Vector2 lips = _figure.Root.InverseTransformPoint(_figure.Body.TransformPoint(
                Vector2.Scale(_figure.Body.rect.size, new Vector2(.35f, -.14f))));
            var hold = hand.anchoredPosition + new Vector2(10f, 3f);
            var gripPoint = Vector2.Lerp(hold, lips + (Vector2)(bottle.localRotation * (neck-rim)), sip);
            var tip = new Vector2(-.15f, -.28f);
            float grasp = Hold(t, 8.18f, 8.57f, 13.75f, 14.1f);
            BridgeCrewFigure.Reach(hand, new Vector2(.22f,.26f), tip, Vector2.right, gripPoint, grasp);
            bottle.anchoredPosition = hand.anchoredPosition + (Vector2)(hand.localRotation *
                Vector2.Scale(hand.rect.size, tip)) - (Vector2)(bottle.localRotation * neck);
            Opacity(_prop, Hold(t, 8.22f, 8.68f, 13.58f, 14.06f));
            var drift = Ease(t, 17.6f, 20.5f);
            _effect.rectTransform.anchoredPosition = new Vector2(1066f - 48f * drift, -627f + 34f * drift);
            _effect.rectTransform.localScale = Vector3.one * (.35f + .75f * drift);
            _effect.rectTransform.localRotation = Quaternion.Euler(0, 0, 14f * drift);
            Opacity(_effect, .78f * Hold(t, 17.6f, 18.26f, 19.28f, 20.7f));
        }

        private void Robot(float t)
        {
            CueAt(t, 4.51f, FighterExpression.Smirk, -1f);
            // Reserve the natural red-eyed aftermath before the electricity lands.
            _figure.NativeAngerReserved = t >= 3.75f && t < 7.61f;
            var inspect = Hold(t, .74f, 1.7f, 4.86f, 5.84f);
            var probe = inspect * (.5f + .5f * Mathf.Cos((t - 1.85f) * 4.7f));
            var palm = Hold(t, 8.05f, 9.16f, 12.29f, 13.40f);
            var window = Hold(t, 15.05f, 20.05f, 22.1f, 27.6f);
            var heading = Hold(t, 14.45f, 15.04f, 21.3f, 21.89f);

            float contactAge = t - 4.51f;
            float hop = Mathf.Clamp01((t-4.58f)/.48f);
            _airHeight = 19f * 4f * hop * (1f-hop);
            var recoil = Hold(t, 4.63f, 5.17f, 6.94f, 7.92f);
            var anger = Hold(t, 5.1f, 5.58f, 7.02f, 7.61f);
            _shock.enabled = contactAge >= 0f && contactAge < .74f;
            if (_shock.enabled) _shockMaterial.SetVector(Exposure, new Vector4(0f, 1f, contactAge, t));
            _figure.ShowNativeAnger(_angryEyes, anger);
            var scan = .5f + .5f * Mathf.Sin((t - 9.2f) * 4.1f);
            var near = new Vector2(115f * palm, 40f * palm);
            var far = new Vector2(26f * inspect, 57f * inspect + 5f * probe);
            _figure.Pose(new Vector2(-7f * inspect + 26f * recoil, _airHeight),
                -7f * inspect + 5f * palm + 9f * window + 10f * recoil - 6f * anger, near, far);
            var away = Hold(t, 14.82f, 15.25f, 27.25f, 27.76f);
            _figure.FollowFootsteps(RobotRoute, window, .84f, Mathf.Lerp(1f, .60f, away));
            _figure.TurnJoints(heading, -25f, pivotFeet: false);
            Breathe(Mathf.Max(inspect, palm, away, heading, recoil, anger));
            _figure.NearHand.Rotate(0, 0, 58f * palm);
            var toolHand = _figure.FarHand;
            float recoilGrip = Hold(t, 4.51f, 4.82f, 5.84f, 6.32f);
            toolHand.Rotate(0, 0, Mathf.Lerp(77f * inspect - 10f * probe, 103f, recoilGrip));
            PutBehindHand(_tool, toolHand);
            var tool = _tool.rectTransform;
            tool.localRotation = Quaternion.Euler(0f, 0f, 10f - 11f * probe);
            // The handle lies under the curled distal pads. Set the prop's handle on
            // the painted fingers while its metal tip continues to face the panel.
            Vector2 fingers = _figure.Root.InverseTransformPoint(toolHand.TransformPoint(
                Vector2.Scale(toolHand.rect.size, new Vector2(.20f, -.32f))));
            tool.anchoredPosition = fingers - (Vector2)(tool.localRotation *
                Vector2.Scale(tool.rect.size, new Vector2(-.24f, 0f)));
            Opacity(_tool, inspect);
            var origin = _figure.NearHand.anchoredPosition + new Vector2(8f, 2f);
            _scanTarget.rectTransform.anchoredPosition = new Vector2(364f + 19f * scan, -428f);
            var target = (Vector2)_figure.Root.InverseTransformPoint(_scanTarget.transform.position);
            var ray = target - origin;
            _effect.rectTransform.anchoredPosition = (origin + target) * .5f;
            _effect.rectTransform.sizeDelta = new Vector2(ray.magnitude, 13f);
            _effect.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(ray.y, ray.x) * Mathf.Rad2Deg);
            Opacity(_scanTarget, palm * Hold(t, 9.16f, 9.45f, 12.08f, 12.35f));
            Opacity(_effect, palm * Hold(t, 9.16f, 9.45f, 12.08f, 12.35f));
            Opacity(_prop, inspect * probe);
        }

        private void Dragon(float t)
        {
            if (t >= Period) { DragonAway(t); return; }
            Opacity(_flame, 0f);
            _body.sprite = _original;
            _body.rectTransform.localScale = Vector3.one;
            var stepBack = Hold(t, 1.75f, 3.4f, 4.45f, 6.28f);
            var stride = Mathf.Sin(stepBack * 3f * Mathf.PI);
            var study = Hold(t, 2.42f, 3.16f, 4.56f, 5.14f);
            // Leave time for the excursion. The next keystroke starts after the
            // dragon has returned within reach of the fixed control panel.
            const float secondSlide = 7.4f;
            float slideTime = t < secondSlide ? t / secondSlide
                : 1f + (t - secondSlide) * (_slides.Length - 1) / (Period - secondSlide);
            float keyPhase = Mathf.Repeat(slideTime + .18f, 1f);
            var select = Hold(keyPhase, .035f, .18f, .22f, .39f);

            var hum = Hold(t, 18.38f, 19.15f, 22.9f, 23.80f);
            var beat = hum * Mathf.Sin((t - 19f) * 4.7f);
            var turn = Mathf.Max(Hold(keyPhase, .075f, .175f, .25f, .35f), study * .67f);
            var near = new Vector2(-4f * stride, 4f * beat);
            var far = new Vector2(-4f * stride, 3f * beat);
            _figure.Pose(new Vector2(-68f * stepBack, 14f * stepBack),
                8f * study - 4f * select + 2.8f * beat, near, far,
                stride: stride, rise: 1.9f * Mathf.Abs(stride) + 1.8f * beat);
            _figure.TurnJoints(turn, 22f, pivotFeet: false);
            Breathe(Mathf.Max(stepBack, study, select, hum));
            var keyInStation = new Vector3(1451f + _figure.FarRest.x + 48f, -681f + _figure.FarRest.y + 51f);
            var keyInFigure = (Vector2)_figure.Root.InverseTransformPoint(_stage.TransformPoint(keyInStation));
            float press = Hold(keyPhase, .15f, .18f, .22f, .27f);
            BridgeCrewFigure.Reach(_figure.FarHand, new Vector2(-.24f,.25f), new Vector2(.13f,-.32f),
                new Vector2(1f, -.12f-.21f*press), keyInFigure, select);
            SetJaw(hum * (.58f + .22f * Mathf.Sin((t-19f)*4.7f)));
            var frame = Mathf.FloorToInt(slideTime);
            _prop.sprite = _slides[frame];
            Opacity(_prop, frame == 0 ? 0f : 1f);
            Opacity(_portrait, frame == 0 ? 1f : 0f);
            Note(_effect, t - 18.85f, hum, 1.87f, 0f);
            Note(_secondary, t - 19.56f, hum, 2.15f, 7f);
        }

        private static Vector2[] DragonDeckRoute(float start, float end)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt((end-start)/32f));
            var route = new Vector2[steps+2];
            for (int i=0; i<=steps; i++)
            {
                float x = Mathf.Lerp(start, end, (float)i/steps);
                float depth = x >= 0f ? -72f : -36f;
                route[i] = new Vector2(x, depth*Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Abs(x)/155f)));
            }
            route[steps+1] = route[steps];
            return route;
        }

        private void FitFlameStop()
        {
            Vector2 rightEdge = new Vector2(_viewport.rect.xMax, _viewport.rect.center.y);
            float visibleRight = _stage.InverseTransformPoint(_viewport.TransformPoint(rightEdge)).x;
            // In the lifted pose the mouth is 65 bridge pixels ahead of the feet;
            // reserve another 150 for the painted plume and a clear margin.
            float stop = Mathf.Min(0f, visibleRight - (1451f + 65f + 150f));
            if (Mathf.Abs(stop-_flameStop) < .5f) return;
            _flameStop = stop;
            _returnRoute = stop < -.5f ? DragonDeckRoute(stop,_dragonRoute[^1].x) : _dragonRoute;
            _resumeRoute = stop < -.5f ? DragonDeckRoute(stop,0f) : null;
        }

        private void DragonAway(float t)
        {
            float outwards = Ease(t, 26.4f, 32.0f);
            float returning = Ease(t, 35.5f, 41.2f);
            FitFlameStop();
            var route = t < 35.5f ? _dragonRoute : _returnRoute;
            float travel = t < 35.5f ? outwards : 1f-returning;
            bool resume = t >= 44.24f && _resumeRoute != null;
            if (resume)
            {
                route = _resumeRoute;
                travel = Ease(t, 44.24f, 47.75f);
            }
            float step = travel * (route.Length - 1) * Mathf.PI;
            float stride = Mathf.Sin(step) * (t < 35.5f || resume ? 1f : -1f);
            float leftFacing = Ease(t, 32.15f, 32.85f) - Ease(t, 41.35f, 42.05f);
            float frontView = 1f - Mathf.Abs(2f * leftFacing - 1f);
            float facing = leftFacing > .5f ? -1f : 1f;
            float inhale = Hold(t, 42.25f, 42.58f, 42.61f, 42.78f);
            const float ignition = 42.65f;
            float puff = Hold(t, ignition, 42.91f, 43.80f, 44.13f);
            float liftHead = Hold(t, 42.39f, 42.92f, 43.79f, 44.2f);
            _body.sprite = frontView > 0f ? AtPose(_turn, frontView) : _original;
            // Both three-quarter views meet at a painted face-on key.
            _figure.Pose(Vector2.zero, -2f*stride + 2f*inhale + 15f*liftHead,
                Vector2.up*3f*stride, Vector2.down*3f*stride, turn: facing,
                rise: Mathf.Abs(stride)*2f + 2f*inhale);
            _figure.FollowFootsteps(route, travel, 1f);
            _figure.TurnJoints(0f, 0f);
            if (frontView > 0f) _figure.PivotThroughFront(1f-leftFacing);
            float walking = Hold(t, 26.33f, 26.62f, 31.82f, 32.16f)
                + Hold(t, 35.4f, 35.68f, 41.05f, 41.36f);
            if (resume) walking = Hold(t, 44.24f, 44.52f, 47.59f, 47.94f);
            Breathe(Mathf.Max(walking, frontView, inhale, liftHead));
            SetJaw(.40f*inhale + puff);
            if (puff > 0f)
            {
                float age = t - ignition;
                float extension = Ease(t, ignition, 43.04f);
                _flame.sprite = _flameFrames[(int)(age * 24f) % _flameFrames.Length];
                // The painted tip bends upward past the console. Lift it as it grows
                // so the full tongue of fire stays inside the right edge of the bridge.
                float pitch = Mathf.Lerp(29f, 69f, extension);
                _flame.rectTransform.localRotation = Quaternion.Euler(0, 0,
                    pitch - 90f - _body.rectTransform.localEulerAngles.z);
                _flame.rectTransform.localScale = new Vector3(.30f + .70f*puff,
                    (.13f + .87f*extension)*(.70f + .30f*puff), 1f);
            }
            Opacity(_flame, puff);
            Opacity(_effect, 0f);
            Opacity(_secondary, 0f);
        }

        private static void PutBehindHand(Image prop, RectTransform hand)
        {
            int handIndex = hand.GetSiblingIndex();
            int index = prop.transform.GetSiblingIndex();
            int target = index < handIndex ? handIndex - 1 : handIndex;
            if (index != target) prop.transform.SetSiblingIndex(target);
        }

        private static void Note(Image image, float elapsed, float strength, float period, float offset)
        {
            var u = Mathf.Repeat(Mathf.Max(0f, elapsed), period) / period;
            var arc = Mathf.Sin(u * Mathf.PI);
            image.rectTransform.anchoredPosition = new Vector2(1530 + offset + 53f * u + 5f * arc, -607 + 64f * u);
            image.rectTransform.localRotation = Quaternion.Euler(0, 0, 10f - 20f * u);
            Opacity(image, elapsed > 0f ? strength * arc : 0f);
        }
    }
}
