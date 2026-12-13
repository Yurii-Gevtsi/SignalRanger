using System;
using System.Collections.Generic;
using Game.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    // Build a UI figure from the very same idle pose and separate parts used in battle.
    internal sealed class BridgeCrewFigure
    {
        [Serializable] private sealed class StandingPose { public RoundFighterRig.Part[] idle_run; }
        internal RectTransform Root, Body, NearHand, FarHand, NearFoot, FarFoot;
        internal Vector2 BodyRest, NearRest, FarRest, NearFootRest, FarFootRest;
        private readonly Vector2 _home;
        private readonly float _facing;
        private readonly Sprite[] _expressions;
        private readonly Image _expression, _nearPalm, _farPalm, _nearRestImage, _farRestImage;
        private readonly Material _faceBlend;
        private static readonly int NextFrame = Shader.PropertyToID("_NextFrame");
        private readonly Vector2 _meetingPoint;
        private RectTransform _backParts;
        private readonly List<(RectTransform Part, Vector2 RestPosition)> _attachments = new();
        private BridgeFacialExpression _eyelids;
        private BridgeSleepingExhale _snore;
        private Image _dream, _gaze;
        private Vector2 _dreamRest;
        internal float BreathPhase { get; private set; }
        private bool _ready;
        private float _idleUntil;
        internal bool Ready
        {
            get => _ready;
            set
            {
                if (value && !_ready) BeginIdlePause();
                _ready = value;
            }
        }
        internal bool CanStartAmbient => Ready && !Emoting && Time.time >= _idleUntil;
        internal bool CanAdvanceAction => !HoldingAction && (!Ready || Time.time >= _idleUntil);
        internal void BeginIdlePause() => _idleUntil = Time.time + FighterExpressionClip.IdlePauseSeconds;
        internal bool CanReactWhileActive { get; set; }
        internal bool NativeAngerReserved { get; set; }
        internal bool Emoting { get; set; }
        internal bool HoldingAction { get; set; }

        internal BridgeCrewFigure(RectTransform parent, string name, string species, Vector2 home,
            float size, float facing, Func<string, Sprite> load)
        {
            _home = home;
            _facing = facing;
            Root = Node(name, parent, home, Vector2.zero);
            var pose = JsonUtility.FromJson<StandingPose>(Resources.Load<TextAsset>(RoundFighterRig.Art + species + "/rig").text);
            foreach (var part in pose.idle_run)
            {
                var rect = Draw(part.id, Root, new Vector2(part.x - 250f, 410f - part.y) * size,
                    new Vector2(part.width, part.height) * size, load(RoundFighterRig.Art + part.src[..^4])).rectTransform;
                rect.localRotation = Quaternion.Euler(0f, 0f, -part.angle);
                rect.localScale = new Vector3(part.flipX ? -1f : 1f, 1f, 1f);
                switch (part.id)
                {
                    case "tail":
                    case "wing_near":
                    case "wing_far":
                        if (!_backParts)
                        {
                            _backParts = Node("Back parts", Root, Vector2.zero, Vector2.zero);
                            _backParts.SetAsFirstSibling();
                        }
                        rect.SetParent(_backParts, false);
                        break;
                    case "body_skin": Body = rect; break;
                    case "idle_near": NearHand = rect; break;
                    case "idle_far": FarHand = rect; break;
                    case "foot_near": NearFoot = rect; break;
                    case "foot_far": FarFoot = rect; break;
                }
            }
            BodyRest = Body.anchoredPosition;
            if (_backParts)
            {
                foreach (RectTransform child in _backParts)
                {
                    child.anchoredPosition -= BodyRest;
                    _attachments.Add((child, child.anchoredPosition));
                }
                _backParts.anchoredPosition = BodyRest;
            }
            NearRest = NearHand.anchoredPosition;
            FarRest = FarHand.anchoredPosition;
            NearFootRest = NearFoot.anchoredPosition;
            FarFootRest = FarFoot.anchoredPosition;
            string atlas = species is "raccoon" or "robot"
                ? $"UI/Generated/MainMenu/{species}_bridge_faces" : RoundFighterRig.Art + species + "/combat_faces";
            _expressions = SpritePoseAtlas.Load(atlas, species + "_bridge_face", 24, 4);
            _expression = Draw("Bridge Expression", Body, Vector2.zero, Body.rect.size, _expressions[0]);
            _faceBlend = new Material(Resources.Load<Shader>("UI/Generated/MainMenu/BridgeFaceBlend"));
            _expression.material = _faceBlend;
            _expression.enabled = false;
            _meetingPoint = FighterPalmGesture.MeetingPoint(species);
            _nearRestImage = NearHand.GetComponent<Image>();
            _farRestImage = FarHand.GetComponent<Image>();
            _farPalm = Draw("Bridge Smirk Far Palm", Root, Vector2.zero, Vector2.zero, _farRestImage.sprite);
            _nearPalm = Draw("Bridge Smirk Near Palm", Root, Vector2.zero, Vector2.zero, _nearRestImage.sprite);
            _farPalm.enabled = _nearPalm.enabled = false;
        }

        internal void ShowExpression(FighterExpression emotion, float time, float turn)
        {
            bool customBlink = emotion == FighterExpression.Blink && _eyelids;
            bool customGaze = emotion == FighterExpression.Look && _gaze;
            float duration = DurationFor(emotion);
            if (_gaze)
            {
                _gaze.enabled = customGaze && time < duration;
                if (_gaze.enabled)
                {
                    _gaze.sprite = RaccoonGazeClip.Frame(time);
                    _gaze.color = new Color(1f, 1f, 1f, RaccoonGazeClip.Opacity(time));
                }
            }
            if (_eyelids)
            {
                float lid = Mathf.SmoothStep(0f, 1f, time / .115f) -
                            Mathf.SmoothStep(0f, 1f, (time - .20f) / .18f);
                _eyelids.SetAmount(customBlink ? lid : 0f);
            }
            _expression.enabled = emotion != FighterExpression.None && !customBlink && !customGaze && time < duration;
            if (_expression.enabled) BlendFace(emotion, time);
            if (turn != 0f)
            {
                float attention = Mathf.SmoothStep(0f, 1f, Mathf.Min(time / .18f, (duration - time) / .24f));
                Body.anchoredPosition += Vector2.right * (turn * 5f * attention);
                Body.Rotate(0f, 0f, -turn * 6f * attention);
            }
            if (emotion != FighterExpression.Smirk)
            {
                if (_nearPalm.enabled || _farPalm.enabled)
                {
                    _nearPalm.enabled = _farPalm.enabled = false;
                    _nearRestImage.color = _farRestImage.color = Color.white;
                }
                return;
            }
            var (gather, opacity, slide) = FighterPalmGesture.Sample(time);
            var contact = Body.rect.min + Vector2.Scale(Body.rect.size, _meetingPoint);
            var apex = (Vector2)Root.InverseTransformPoint(Body.TransformPoint(contact));
            RubPalm(_farPalm, _farRestImage, true, apex, gather, opacity, slide);
            RubPalm(_nearPalm, _nearRestImage, false, apex, gather, opacity, slide);
        }

        internal void Release() => UnityEngine.Object.Destroy(_faceBlend);

        internal void SetUpCaptain(Sprite dream)
        {
            _gaze = Draw("Raccoon Gaze", Body, RaccoonGazeClip.Offset(Body.rect.size),
                RaccoonGazeClip.Size(Body.rect.size), RaccoonGazeClip.Frame(0f));
            _gaze.enabled = false;
            _eyelids = BridgeFacialExpression.Attach(Body);
            _snore = BridgeSleepingExhale.Attach(Body);
            _dreamRest = BodyRest + new Vector2(-.43f * Body.rect.width, .55f * Body.rect.height);
            _dream = Draw("Champion Dream", Root, _dreamRest, new Vector2(96f, 67f), dream);
            _dream.preserveAspect = true;
            _dream.enabled = false;
        }

        internal void Doze(float weight, float exhale, float cloud, float drift)
        {
            _eyelids.SetAmount(weight);
            _snore.Sample(exhale, weight);
            _dream.enabled = cloud > .001f;
            if (_dream.enabled)
            {
                _dream.color = new Color(1f, 1f, 1f, cloud);
                _dream.rectTransform.anchoredPosition = _dreamRest + Vector2.up * (3f * cloud + 1.7f * drift);
            }
            Body.anchoredPosition += Vector2.down * (Body.rect.height * .07f * weight);
            Body.Rotate(0f, 0f, 12f * weight);
            NearHand.anchoredPosition += Vector2.down * (5f * weight);
            FarHand.anchoredPosition += Vector2.down * (5f * weight);
        }

        internal static float ExpressionDuration(FighterExpression emotion) => emotion switch
        {
            FighterExpression.Anger => 1.30f,
            FighterExpression.Blink => FighterExpressionClip.Duration(emotion) + .072f,
            FighterExpression.Look => FighterExpressionClip.Duration(emotion) + .083f,
            _ => FighterExpressionClip.Duration(emotion)
        };

        internal float DurationFor(FighterExpression emotion) => emotion == FighterExpression.Look && _gaze
            ? RaccoonGazeClip.Duration : ExpressionDuration(emotion);

        internal Image CreateNativeAnger()
        {
            var eyes = Draw("Angry Optics", Body, Vector2.zero, Body.rect.size, _expressions[4]);
            eyes.material = _faceBlend;
            eyes.enabled = false;
            return eyes;
        }

        internal void ShowNativeAnger(Image eyes, float amount)
        {
            eyes.enabled = amount > .002f;
            if (!eyes.enabled) return;
            float phase = 4f + 3f * amount;
            int first = Mathf.FloorToInt(phase);
            eyes.color = new Color(1f, 1f, 1f, amount);
            SetBlendedFrame(eyes, first, Mathf.CeilToInt(phase), phase - first);
        }

        private void BlendFace(FighterExpression emotion, float elapsed)
        {
            int first, next;
            float mix;
            if (emotion is FighterExpression.Anger or FighterExpression.Smirk)
            {
                float phase;
                if (emotion == FighterExpression.Anger)
                {
                    float rise = Mathf.SmoothStep(0f, 1f, elapsed / .36f);
                    float rest = Mathf.SmoothStep(0f, 1f, (elapsed - .86f) / .44f);
                    phase = 4f + 3f * (rise - rest);
                }
                else
                {
                    var (gather, _, _) = FighterPalmGesture.Sample(elapsed);
                    phase = 8f + 7f * gather;
                }
                first = Mathf.FloorToInt(phase);
                next = Mathf.CeilToInt(phase);
                mix = phase - first;
            }
            else
            {
                float keyTime = emotion == FighterExpression.Blink ? .072f : .083f;
                int step = Mathf.FloorToInt(elapsed / keyTime);
                int rest = emotion == FighterExpression.Blink ? 0 : 16;
                first = FighterExpressionClip.Frame(emotion, (step - .5f) * keyTime);
                next = FighterExpressionClip.Frame(emotion, (step + .5f) * keyTime);
                if (first < 0) first = rest;
                if (next < 0) next = rest;
                mix = Mathf.SmoothStep(0f, 1f, elapsed / keyTime - step);
            }
            SetBlendedFrame(_expression, first, next, mix);
        }

        private void SetBlendedFrame(Image layer, int first, int next, float mix)
        {
            var from = _expressions[first];
            var to = _expressions[next];
            layer.sprite = from;
            var shift = to.rect.position - from.rect.position;
            _faceBlend.SetVector(NextFrame, new Vector4(shift.x / from.texture.width, shift.y / from.texture.height, mix, 0f));
        }

        private static void RubPalm(Image palm, Image rest, bool far, Vector2 apex, float gather, float opacity, float slide)
        {
            var hand = palm.rectTransform;
            var restRect = rest.rectTransform;
            var size = restRect.rect.size;
            float span = Mathf.Max(size.x, size.y);
            hand.sizeDelta = Vector2.Lerp(size, new Vector2(.60f, .98f) * span, gather);
            hand.localScale = new Vector3(-1f, 1f, 1f);
            float side = far ? -1f : 1f;
            hand.localRotation = Quaternion.Slerp(restRect.localRotation, Quaternion.Euler(0f, 0f, side * (139f + 1.8f * slide)), gather);
            var pad = Vector2.Scale(hand.sizeDelta, new Vector2(far ? -.19f : .19f, -.4f));
            var target = apex + new Vector2(.014f, .057f * slide) * (side * span) - (Vector2)(hand.localRotation * pad);
            hand.anchoredPosition = Vector2.Lerp(restRect.anchoredPosition, target, gather) + Vector2.up * (span * .06f * Mathf.Sin(Mathf.PI * gather));
            palm.color = new Color(1f, 1f, 1f, opacity);
            rest.color = new Color(1f, 1f, 1f, 1f - opacity);
            palm.enabled = true;
        }

        // Hand offsets follow the facing of the artwork. Floor displacement stays in bridge space.
        internal void Pose(Vector2 offset, float tilt, Vector2 near, Vector2 far, float stride = 0f,
            float turn = 1f, float rise = 0f)
        {
            Root.anchoredPosition = _home + offset;
            Root.localScale = new Vector3(_facing * turn, 1f, 1f);
            Body.anchoredPosition = BodyRest + Vector2.up * rise;
            Body.localRotation = Quaternion.Euler(0, 0, tilt);
            if (_backParts)
            {
                _backParts.anchoredPosition = Body.anchoredPosition;
                _backParts.localRotation = Body.localRotation;
            }
            NearHand.anchoredPosition = NearRest + near + Vector2.up * rise;
            FarHand.anchoredPosition = FarRest + far + Vector2.up * rise;
            NearFoot.anchoredPosition = NearFootRest + new Vector2(7f * stride, 5f * Mathf.Max(0f, stride));
            FarFoot.anchoredPosition = FarFootRest + new Vector2(-7f * stride, 5f * Mathf.Max(0f, -stride));
        }

        // Apply after the action pose. Idle motion fades out as a gesture takes over.
        internal void Breathe(float phase, float idle)
        {
            BreathPhase = phase;
            float breath = .5f - .5f * Mathf.Cos(phase);
            float height = Mathf.Lerp(.014f, .039f, idle) * breath;
            float lift = Body.rect.height * height * .5f;
            float sway = Mathf.Sin(phase) * idle;
            Body.localScale = Vector3.one;
            Body.anchoredPosition += Vector2.up * lift;
            Body.Rotate(0, 0, .85f * sway);
            var wrists = FighterWristSway.Sample(phase, idle, Body.rect.height);
            NearHand.anchoredPosition += wrists.NearOffset;
            FarHand.anchoredPosition += wrists.FarOffset;
            NearHand.Rotate(0, 0, wrists.Angle);
            FarHand.Rotate(0, 0, -wrists.Angle);
            if (_backParts)
            {
                _backParts.anchoredPosition = Body.anchoredPosition;
                _backParts.localRotation = Body.localRotation;
            }
        }

        // Side rigs trade near/far roles at the frontal view. Positions are solved in deck space
        // so neither the chest nor a planted toe jumps when the root changes handedness.
        internal void PivotThroughFront(float progress)
        {
            float facing = Mathf.Sign(Root.localScale.x);
            float yaw = Mathf.SmoothStep(0f, 1f, progress);
            float front = Mathf.Sin(Mathf.PI*yaw);
            float width = Body.rect.width;
            Body.anchoredPosition = new Vector2(facing*Mathf.Lerp(-BodyRest.x, BodyRest.x, yaw), Body.anchoredPosition.y);
            _backParts.anchoredPosition = Body.anchoredPosition;
            foreach (var (part, rest) in _attachments)
            {
                if (part.name == "tail")
                {
                    part.anchoredPosition = new Vector2(rest.x*Mathf.Abs(2f*yaw-1f),rest.y-3f*front);
                    continue;
                }
                float side = Mathf.Sign(rest.x);
                part.anchoredPosition = Vector2.Lerp(rest, new Vector2(side*width*.55f,rest.y+4f),front);
                part.localRotation = Quaternion.Euler(0,0,-side*7f*front);
            }

            PlaceHand(NearHand, NearRest, -1f);
            PlaceHand(FarHand, FarRest, 1f);
            PlaceFoot(NearFoot, facing > 0f);
            PlaceFoot(FarFoot, facing < 0f);

            void PlaceHand(RectTransform hand, Vector2 rest, float side)
            {
                hand.anchoredPosition = Vector2.Lerp(rest, new Vector2(side*width*.45f, (NearRest.y+FarRest.y)*.5f+4f),front);
                hand.localRotation = Quaternion.Euler(0,0,side*9f*front);
                if (front>.6f && hand.GetSiblingIndex()<Body.GetSiblingIndex())
                    hand.SetSiblingIndex(Body.GetSiblingIndex());
            }

            void PlaceFoot(RectTransform foot, bool screenLeft)
            {
                Vector2 start = screenLeft ? FarFootRest : NearFootRest;
                Vector2 end = screenLeft ? NearFootRest : FarFootRest;
                start.x = -start.x;
                float swing = Mathf.Clamp01(progress*2f - (screenLeft ? 0f : 1f));
                float lift = Mathf.Sin(Mathf.PI*swing);
                Vector2 position = Vector2.Lerp(start, end, Mathf.SmoothStep(0f,1f,swing));
                position.x += (screenLeft ? -1f : 1f)*3f*lift;
                position.x *= facing;
                foot.anchoredPosition = position + Vector2.up*width*.066f*lift;
                float toe = (screenLeft ? -1f : 1f)*lift;
                foot.localRotation = Quaternion.Euler(0,25f*front, facing*toe*14f);
            }
        }

        // Every other landing belongs to the same foot. The supporting foot
        // remains at its painted tread while the free foot clears the next edge.
        internal void FollowFootsteps(Vector2[] landings, float progress, float depthAtEnd, float stance = 1f)
        {
            float phase = Mathf.Clamp01(progress) * (landings.Length - 1);
            int step = Mathf.Min(Mathf.FloorToInt(phase), landings.Length - 2);
            float swing = phase - step;
            Vector2 planted = landings[step];
            Vector2 previous = landings[Mathf.Max(0, step - 1)];
            Vector2 landing = landings[step + 1];
            Vector2 moving = Vector2.Lerp(previous, landing, Mathf.SmoothStep(0f, 1f, swing));
            var ground = (planted + moving) * .5f;
            float lift = Mathf.Sin(swing * Mathf.PI) * Mathf.Min(12f, (landing - previous).magnitude * .35f);
            moving.y += lift;
            float scale = Mathf.Lerp(1f, depthAtEnd, progress);
            Root.anchoredPosition += ground;
            float facing = Mathf.Sign(Root.localScale.x);
            Root.localScale = new Vector3(facing * scale, scale, 1f);
            Vector2 near = (step % 2 == 0 ? moving : planted) - ground;
            Vector2 far = (step % 2 == 0 ? planted : moving) - ground;
            Vector2 nearRest = NearFoot.anchoredPosition;
            Vector2 farRest = FarFoot.anchoredPosition;
            float center = (nearRest.x + farRest.x) * .5f;
            NearFoot.anchoredPosition = new Vector2(Mathf.Lerp(center, nearRest.x, stance), nearRest.y)
                + new Vector2(near.x * facing * stance, near.y) / scale;
            FarFoot.anchoredPosition = new Vector2(Mathf.Lerp(center, farRest.x, stance), farRest.y)
                + new Vector2(far.x * facing * stance, far.y) / scale;
        }

        // All inputs are the absolute pose for this sample. Project each joint about
        // the torso centre, then choose its draw plane from the resulting depth.
        internal void TurnJoints(float progress, float degrees, bool pivotFeet = true, bool orientToHeading = false)
        {
            float yaw = progress * degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(yaw), sin = Mathf.Sin(yaw);
            float radius = Body.rect.width * .38f;
            ProjectHand(NearHand, radius);
            ProjectHand(FarHand, -radius);
            // Wider paws need clearance around the chest when they turn across its front.
            ProjectFoot(NearFoot, radius * .60f + NearFoot.rect.width * .15f, Mathf.Clamp01(progress * 2f));
            ProjectFoot(FarFoot, -radius * .60f - FarFoot.rect.width * .15f, Mathf.Clamp01(progress * 2f - 1f));
            foreach (var (part, rest) in _attachments)
            {
                float depth = part.name == "wing_near" ? radius * .57f : -radius * .57f;
                part.anchoredPosition = new Vector2(rest.x*cos + depth*sin, rest.y);
                part.localRotation = Quaternion.Euler(0, 0, 9f*sin);
            }

            float Project(RectTransform joint, float z)
            {
                var point = joint.anchoredPosition;
                float x = point.x - BodyRest.x;
                joint.anchoredPosition = new Vector2(BodyRest.x + x*cos + z*sin, point.y);
                return z*cos - x*sin;
            }

            void ProjectHand(RectTransform joint, float z)
            {
                float depth = Project(joint, z);
                int bodyIndex = Body.GetSiblingIndex();
                bool inFront = joint.GetSiblingIndex() > bodyIndex;
                if (inFront != (depth >= 0)) joint.SetSiblingIndex(bodyIndex);
                joint.localRotation = Quaternion.Euler(0, 26f*sin, 13f*sin*Mathf.Sign(z));
                if (orientToHeading)
                    joint.localScale = new Vector3(FacingWidth(cos), 1f, 1f);
            }

            void ProjectFoot(RectTransform joint, float z, float phase)
            {
                if (!pivotFeet)
                {
                    joint.localRotation = Quaternion.identity;
                    return;
                }
                float angle = Mathf.SmoothStep(0f, degrees, phase) * Mathf.Deg2Rad;
                float lift = Mathf.Sin(phase * Mathf.PI);
                var point = joint.anchoredPosition;
                // The feet stay under the hips. A camera-depth shift as large as
                // the hand's makes both feet collapse into the same screen column.
                float footDepth = orientToHeading ? z * .28f : z;
                point.x = BodyRest.x + (point.x - BodyRest.x) * Mathf.Cos(angle) + footDepth * Mathf.Sin(angle);
                point.y += lift * radius * .17f;
                joint.anchoredPosition = point;
                if (orientToHeading)
                {
                    float facingWidth = FacingWidth(Mathf.Cos(angle));
                    joint.localScale = new Vector3(facingWidth, 1f, 1f);
                    joint.localRotation = Quaternion.Euler(0, 0, 11f * lift - 8f * Mathf.Sign(facingWidth) * Mathf.Abs(Mathf.Sin(angle)));
                }
                else
                {
                    joint.localRotation = Quaternion.Euler(0, 24f * Mathf.Sin(angle), 12f * (lift + Mathf.Sin(angle)));
                }
            }

            static float FacingWidth(float direction) =>
                Mathf.Sign(direction) * Mathf.Lerp(.16f, 1f, Mathf.Abs(direction));
        }

        // Aim the painted wrist-to-fingertip axis, then put that fingertip at the
        // physical contact. Both landmarks use fractions of the hand artwork.
        internal static void Reach(RectTransform hand, Vector2 wrist, Vector2 tip, Vector2 direction,
            Vector2 target, float weight)
        {
            if (weight <= 0f) return;
            var size = hand.rect.size;
            float angle = Vector2.SignedAngle(Vector2.Scale(tip - wrist, size), direction);
            var rotation = Quaternion.Euler(0, 0, angle);
            var center = target - (Vector2)(rotation * Vector2.Scale(tip, size));
            hand.localRotation = Quaternion.Slerp(hand.localRotation, rotation, weight);
            hand.anchoredPosition = Vector2.Lerp(hand.anchoredPosition, center, weight);
        }

        internal static Sprite[] LoadPoses(string name, int count, int columns = 0, string atlasPath = null) =>
            SpritePoseAtlas.Load(atlasPath ?? "UI/Generated/MainMenu/" + name + "_poses", name, count, columns);

        internal static Sprite AtPose(Sprite[] poses, float progress) =>
            poses[Mathf.RoundToInt(Mathf.Clamp01(progress) * (poses.Length - 1))];

        internal static RectTransform Node(string name, RectTransform parent, Vector2 position, Vector2 size)
        {
            var node = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            node.SetParent(parent, false);
            node.anchorMin = node.anchorMax = parent.pivot;
            node.sizeDelta = size;
            node.anchoredPosition = position;
            return node;
        }

        internal static Image Draw(string name, RectTransform parent, Vector2 position, Vector2 size, Sprite art)
        {
            var image = Node(name, parent, position, size).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.sprite = art;
            return image;
        }
    }
}
