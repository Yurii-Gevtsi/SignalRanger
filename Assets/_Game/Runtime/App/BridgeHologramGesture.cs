using System;
using static Game.App.BridgeCrewFigure;
using static Game.App.BridgeCrewDirector;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    internal sealed class BridgeHologramGesture : MonoBehaviour
    {
        private const string Art = "UI/Generated/MainMenu/";
        private const float ActorScale = .4f;
        private const float Cycle = 34.8f;
        // Walking retains its established pace. The still poses allow more breathing time.
        private static readonly (float From, float Until, float Stretch)[] Timing = {
            (0f, .65f, IdleStretch), (3.30f, 3.55f, IdleStretch), (3.55f, 6.44f, 1.5f),
            (8.45f, 11.65f, 1.5f), (12.16f, 12.45f, IdleStretch), (17.55f, 19.04f, IdleStretch),
            (19.7f, 23.25f, 1.5f), (26.5f, 30.3f, 1.5f), (30.3f, Cycle, IdleStretch)
        };
        private float _orbitTime;

        private RectTransform _stage, _actor, _shadow, _console, _body, _hand, _nearHand, _nearFoot, _farFoot;
        private Vector2 _referenceSize, _bodyRest, _handRest, _nearHandRest, _nearFootRest, _farFootRest;
        private BridgeCrewFigure _figure;
        private BridgeCrewDirector _director;
        private Image _face, _orbLight, _sideLight;
        private Sprite[] _turnFaces;
        private Sprite _restFace;
        private RawImage _projection;
        private float _time, _breathClock;

        internal void Bind(Vector2 referenceSize, Func<string, Sprite> load, BridgeCrewDirector director)
        {
            _director = director;
            _referenceSize = referenceSize;
            _console = (RectTransform)transform.Find("alien_console");
            var consoleSpan = _console.anchorMax - _console.anchorMin;
            var contact = new Vector2(.48f, .89423f);
            _stage = Node("Hologram Station", (RectTransform)transform, Vector2.zero, Vector2.zero);
            _stage.anchorMin = _stage.anchorMax = _console.anchorMin + Vector2.Scale(consoleSpan, contact);
            _stage.anchoredPosition = Vector2.zero;
            FitToBridge();

            _console.SetParent(_stage, false);
            _console.anchorMin = _console.anchorMax = _stage.pivot;
            _console.sizeDelta = Vector2.Scale(consoleSpan, referenceSize);
            _console.anchoredPosition = Vector2.Scale(_console.pivot - contact, _console.sizeDelta);
            _orbLight = Draw("Sphere Illumination", _console, Vector2.zero, _console.sizeDelta,
                load(Art + "alien_console_lit"));
            const float emitterX = -161f;
            const float planetY = 127f;
            _sideLight = Draw("Port Projector Beam", _stage, new Vector2(emitterX * .5f, planetY),
                new Vector2(-emitterX, 28f), load(Art + "alien_side_beam"));
            _sideLight.transform.SetAsFirstSibling();
            _shadow = Draw("Alien Floor Shadow", _stage, Vector2.zero, new Vector2(190, 30),
                load(Art + "alien_floor_shadow")).rectTransform;
            _shadow.SetAsFirstSibling();
            var figure = _figure = new BridgeCrewFigure(_stage, "Alien Walking Rig", "alien", Vector2.zero, ActorScale, 1f, load);
            _actor = figure.Root;
            _body = figure.Body;
            _hand = figure.FarHand;
            _nearHand = figure.NearHand;
            _nearHandRest = _nearHand.anchoredPosition;
            _nearFoot = figure.NearFoot;
            _farFoot = figure.FarFoot;
            _bodyRest = _body.anchoredPosition;
            _handRest = _hand.anchoredPosition;
            _nearFootRest = _nearFoot.anchoredPosition;
            _farFootRest = _farFoot.anchoredPosition;
            _face = _body.GetComponent<Image>();
            _restFace = _face.sprite;
            _turnFaces = LoadPoses("alien_turn", 10);
            _director.Register(figure, travels: true, startsWithBlink: true);

            // The painted planet's center is 35 pixels up from the projection sprite's center.
            var screen = Node("Alien Orbital Projection", _stage, new Vector2(0, planetY - 35f), new Vector2(192, 220));
            _projection = screen.gameObject.AddComponent<RawImage>();
            _projection.raycastTarget = false;
            _projection.texture = Resources.Load<Texture2D>(Art + "alien_orbit_24fps");
            Sample();
        }

        private void OnRectTransformDimensionsChange() => FitToBridge();

        private void FitToBridge()
        {
            if (!_stage) return;
            var scale = ((RectTransform)transform).rect.size / _referenceSize;
            _stage.localScale = new Vector3(scale.x, scale.y, 1f);
        }

        private void OnEnable()
        {
            _orbitTime = _time = 0f;
            if (_projection) Sample();
            _figure?.BeginIdlePause();
        }

        private void OnDisable()
        {
            if (_director) _director.EndTrip(_figure);
        }

        private void OnDestroy() => _figure?.Release();

        private void Update()
        {
            _breathClock = Mathf.Repeat(_breathClock + Time.deltaTime * 1.67f, 2f*Mathf.PI);
            if (_figure.CanAdvanceAction)
            {
                float next = AdvanceTimeline(_time, Time.deltaTime, Timing);
                const float exit = 19.04f, home = 30.3f;
                if (next < exit || next >= home || _director.TryBeginTrip(_figure))
                {
                    if (_time < home && next >= home) _director.EndTrip(_figure);
                    if (next >= 1.55f && next < 17.55f) _orbitTime += Time.deltaTime;
                    if (next >= Cycle)
                    {
                        next -= Cycle;
                        _orbitTime = 0f;
                    }
                    _time = next;
                }
            }
            Sample();
            if (_time >= 23.25f && _time < 26.5f) _director.OffDeck(_figure);
        }

        private float Ease(float from, float to) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, _time));

        private void Sample()
        {
            var reach = Ease(.65f, 1.48f) - Ease(2.65f, 3.30f);
            var outward = Ease(3.55f, 6.65f);
            var homeward = Ease(8.45f, 11.65f);
            var behind = Mathf.Sin(outward * Mathf.PI);
            var inFront = Mathf.Sin(homeward * Mathf.PI);
            var travel = outward - homeward;
            var depth = 1f - .19f * behind + .055f * inFront;
            var floor = new Vector2(-102f + 218f * travel + 24f * reach, -80f + 53f * behind - 19f * inFront);
            var step = (outward + homeward) * 12f * Mathf.PI;
            var walking = Mathf.Clamp01((behind + inFront) * 4f);
            var stride = Mathf.Sin(step) * walking;
            var bob = (1f - Mathf.Cos(step * 2f)) * 2.3f * walking;
            float turn = Ease(6.44f, 6.95f) - Ease(11.65f, 12.16f);
            float depart = Ease(19.7f, 23.25f);
            float arrive = Ease(26.5f, 30.3f);
            // Stage origin is anchored at the console within the bridge painting.
            float exitDistance = _stage.anchorMin.x * _referenceSize.x + _body.rect.width + 35f;
            floor.x -= exitDistance * (depart - arrive);
            turn += Ease(19.04f, 19.60f) - Ease(24.5f, 25.05f);
            float awaySteps = (depart+arrive) * exitDistance / 37f * Mathf.PI;
            float gait = Mathf.Sin(depart*Mathf.PI) + Mathf.Sin(arrive*Mathf.PI);
            stride += Mathf.Sin(awaySteps)*gait;
            bob += (1f-Mathf.Cos(awaySteps*2f))*gait*2f;
            _actor.anchoredPosition = floor;
            _actor.localScale = new Vector3(depth, depth, 1f);
            _face.sprite = turn > 0f ? AtPose(_turnFaces, turn) : _restFace;
            _shadow.anchoredPosition = floor;
            _shadow.localScale = new Vector3(depth, depth, 1f);
            // On the far arc the plinth overlaps the walker. The return path crosses in front of it.
            var actorOrder = homeward > 0f ? _stage.childCount - 1 : _console.GetSiblingIndex() - (_actor.GetSiblingIndex() < _console.GetSiblingIndex() ? 1 : 0);
            if (_actor.GetSiblingIndex() != actorOrder) _actor.SetSiblingIndex(actorOrder);

            _nearFoot.anchoredPosition = _nearFootRest + new Vector2(8f * stride, 6f * Mathf.Max(0, stride));
            _farFoot.anchoredPosition = _farFootRest + new Vector2(-8f * stride, 6f * Mathf.Max(0, -stride));
            // After completing the circuit, trace the amber satellite from the landing spot.
            var trace = Ease(12.45f, 13.20f) - Ease(15.96f, 16.72f);
            float orbitFrame = Mathf.Floor(_orbitTime * 24f);
            var orbitAngle = orbitFrame * (2f * Mathf.PI / 128f) + .6f;
            var trackX = trace * Mathf.Cos(orbitAngle);
            var trackY = trace * Mathf.Sin(orbitAngle);
            _body.anchoredPosition = _bodyRest + new Vector2(3f * trackX, bob + 2f * trace);
            _body.localRotation = Quaternion.Euler(0, 0, 2f * stride + trace * 6f - trackX * 4f + 7f * (Ease(6.88f, 7.45f) - Ease(8.03f, 8.44f)));
            _nearHand.anchoredPosition = _nearHandRest + new Vector2(3f * stride, bob);
            _hand.anchoredPosition = _handRest + new Vector2(-3f * stride + 20f * trace + 9f * trackX,
                bob + 103f * trace + 10f * trackY);
            _figure.TurnJoints(turn, -140f, orientToHeading: true);
            var turning = Mathf.Sin(Mathf.PI * turn);
            _figure.Ready = _time < .65f || (_time >= 17.55f && _time < 19.04f) || _time >= 30.3f;
            _figure.Breathe(_breathClock, 1f - Mathf.Max(reach, trace, walking, Mathf.Clamp01(gait * 4f), turning));
            var sphereContact = (Vector2)_actor.InverseTransformPoint(_stage.position);
            BridgeCrewFigure.Reach(_nearHand, new Vector2(.29f,.28f), new Vector2(-.08f,-.32f),
                sphereContact - _nearHandRest, sphereContact, reach);
            _hand.Rotate(0, 0, 38f * trace - 8f * trackX);

            var power = Ease(1.55f, 2.12f) - Ease(16.78f, 17.55f);
            _sideLight.color = new Color(.63f, .89f, 1f, power * .79f);
            _orbLight.color = new Color(1, 1, 1, power);
            _projection.enabled = power > 0f;
            if (!_projection.enabled) return;
            _projection.color = new Color(1, 1, 1, power);
            var frame = (int)orbitFrame % 128;
            _projection.uvRect = new Rect((frame % 16) / 16f, (7 - frame / 16) / 8f, 1f / 16f, 1f / 8f);
        }
    }
}
