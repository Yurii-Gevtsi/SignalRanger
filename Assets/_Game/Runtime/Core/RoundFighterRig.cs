using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    // Art coordinates are pixels measured from the upper left in the approved pose sheets.
    public sealed class RoundFighterRig : MonoBehaviour
    {
        public static readonly string[] Playable = { "raccoon", "alien", "golem", "robot", "dragon" };
        public static string PlayableId(string id) => Array.IndexOf(Playable, id) >= 0 ? id : Playable[0];
        public const string Art = "Visuals/Species/";
        [Serializable] public sealed class Part
        {
            public string id, src, flightSrc;
            [NonSerialized] public Sprite artwork;
            public float x,y,width,height,angle;
            public float[] pivot;
            public float[] hinge;
            public bool flipX;
        }
        [Serializable] private sealed class Poses { public Part[] idle_run, sword, two_handed; }
        private static Poses ReadPoses(string skin) =>
            JsonUtility.FromJson<Poses>(Resources.Load<TextAsset>(Art + skin + "/rig").text);

        public static Part[] ReadIdleParts(string skin) => ReadPoses(skin).idle_run;
        public static Part ReadWeaponHand(string skin) => Array.Find(ReadPoses(skin).two_handed, p => p.id == "fire_near");
        private Poses poses;
        private Transform nearFoot, farFoot, nearHand, farHand, swing;
        private Vector3 nearRest, farRest, nearFootRest, farFootRest;
        private Vector3 nearRestScale, jetpackGrip;
        private Quaternion nearRestRotation, farRestRotation;
        private float clock;
        private Transform nearWingHinge, farWingHinge;
        private SpriteRenderer nearWing, farWing, nearFlightWing, farFlightWing;
        private float flapPhase, flapStrength;
        public bool Airborne { get; set; }
        private SpriteRenderer palm, tips, supportPalm;
        private SpriteRenderer rearEquipment, waistEquipment, jetpackControl;
        private int farHandOrder, nearHandOrder;
        private bool nearRestFlipX;
        private CombatFaceMotion combatFace;
        private CombatPalmMotion combatPalms;
        private SpriteRenderer swordHand;
        private Sprite wornGlove;
        private bool wornGloveInwardThumb;
        private bool aimingWeapon, usingSword;
        private bool defeated;

        public delegate bool FindGroundBelow(float worldX, float startY, float maxDrop, out float surfaceY);

        private const float MaximumStanceRise = .065f;
        private const float LandingPlantSeconds = .12f;
        private FindGroundBelow _battleGround;
        private SpriteRenderer _nearSole, _farSole;
        private SpriteRenderer _nearPalm, _farPalm;
        private Quaternion _nearSoleRest, _farSoleRest;
        private Vector3 _battleRigRest;
        private bool _hasBattleFooting;
        private float _battleFloorY, _landingPlantUntil;

        public void EnableCombatExpressions(string species, CombatExpressionMode mode = CombatExpressionMode.Ambient)
        {
            if (combatFace != null) return;
            combatFace = new CombatFaceMotion(Body, transform.Find("helmet"), species, mode);
            if (mode != CombatExpressionMode.DamageOnly)
                combatPalms = new CombatPalmMotion(Body, nearHand ? nearHand.GetComponent<SpriteRenderer>() : swordHand,
                    farHand.GetComponent<SpriteRenderer>(), species);
        }

        public void SetDefeatedPose(bool value)
        {
            if (defeated == value) return;
            defeated = value;
            combatFace?.Reset();
            combatPalms?.Reset();
        }

        public void PlayDamageExpression()
        {
            combatFace?.Hurt();
            combatPalms?.Reset();
        }

        private void OnDisable()
        {
            combatFace?.Reset();
            combatPalms?.Reset();
        }

        public Vector3 NearHandPosition => nearHand ? nearHand.position : transform.position;

        // Follow equipped gloves, boots and alternate grips using their final world bounds.
        public Vector2 ImpulseOutlet(bool hand, bool near)
        {
            var part = near ? _nearSole : _farSole;
            if (hand)
            {
                part = near ? _nearPalm : _farPalm;
                if (!part || !part.gameObject.activeInHierarchy)
                    part = near ? palm : supportPalm && supportPalm.enabled ? supportPalm : tips;
            }
            if (!part) return transform.position;
            var bounds = part.bounds;
            return new Vector2(bounds.center.x, bounds.min.y + bounds.size.y * .055f);
        }
        public Vector3 EquipmentOutlet => rearEquipment
            ? rearEquipment.transform.TransformPoint(Vector3.down * rearEquipment.sprite.bounds.extents.y * .82f)
            : transform.position;

        public Vector3 JetpackNozzle
        {
            get
            {
                if (!rearEquipment || !rearEquipment.sprite) return transform.position;
                var size = rearEquipment.sprite.bounds.size;
                return rearEquipment.transform.TransformPoint(new Vector3(-.015f * size.x, -.445f * size.y));
            }
        }

        public void SetEquipment(Sprite rear, Sprite waist, bool jetpack = false, Sprite control = null)
        {
            if (!Body) return;
            var flightControl = jetpack && rear ? control : null;
            if ((rearEquipment ? rearEquipment.sprite : null) == rear
                && (waistEquipment ? waistEquipment.sprite : null) == waist
                && (jetpackControl ? jetpackControl.sprite : null) == flightControl)
                return;

            var centre = Body.transform.localPosition;
            var width = Body.sprite.bounds.size.x * Body.transform.localScale.x;
            var bodyHeight = Body.sprite.bounds.size.y * Body.transform.localScale.y;
            var isRaccoon = Body.sprite.name.StartsWith("raccoon", StringComparison.OrdinalIgnoreCase)
                || gameObject.name.Contains("raccoon");
            // Trim the tail's horizontal footprint from the raccoon body anchor.
            if (isRaccoon)
            {
                centre.x += width * .105f;
                width *= .79f;
            }

            if (jetpack && rear)
            {
                var height = bodyHeight * .77f;
                var size = rear.bounds.size;
                // Set the visible turbine over the raccoon's tail in either facing direction.
                var backOffset = isRaccoon ? .585f : .455f;
                FitEquipment(ref rearEquipment, "Back Equipment", rear,
                    centre + new Vector3(-width * backOffset, -bodyHeight * .05f),
                    height * size.x / size.y, height, Body.sortingOrder + 1);
            }
            else
            {
                FitEquipment(ref rearEquipment, "Back Equipment", rear,
                    centre + new Vector3(-width * .44f, -17f), width * .32f, 150f, Body.sortingOrder + 1);
            }
            FitEquipment(ref waistEquipment, "Belt Equipment", waist,
                centre + new Vector3(0f, -137f), width * .94f, 100f, Body.sortingOrder + 1);
            FitJetpackControl(flightControl, bodyHeight);
            if (farHand && farHand.TryGetComponent<SpriteRenderer>(out var hand))
                hand.sortingOrder = waist ? Mathf.Max(Body.sortingOrder + 2, farHandOrder) : farHandOrder;
            if (nearHand && nearHand.TryGetComponent<SpriteRenderer>(out var near))
            {
                near.sortingOrder = waist || flightControl ? Mathf.Max(Body.sortingOrder + 3, nearHandOrder) : nearHandOrder;
                near.flipX = nearRestFlipX ^ (isRaccoon && flightControl != null);
                nearHand.localScale = nearRestScale * (flightControl ? .8f : 1f);
                nearHand.localPosition = flightControl ? jetpackGrip : nearRest;
                if (flightControl) nearHand.localRotation = nearRestRotation;
            }
        }

        private void FitJetpackControl(Sprite sprite, float bodyHeight)
        {
            if (!sprite)
            {
                FitEquipment(ref jetpackControl, "Jetpack Control", null, Vector3.zero, 0f, 0f, 0);
                return;
            }

            var pack = rearEquipment.transform;
            var packSize = rearEquipment.sprite.bounds.size;
            var mount = pack.localPosition + new Vector3(packSize.x * pack.localScale.x * .38f,
                -packSize.y * pack.localScale.y * .31f);
            var size = sprite.bounds.size;
            var width = bodyHeight * .445f;
            var height = width * size.y / size.x;
            // Match the hinge to the turbine collar and centre the paw on the black grip.
            var centre = mount + new Vector3(width * .345f, height * .335f);
            FitEquipment(ref jetpackControl, "Jetpack Control", sprite, centre,
                width, height, Body.sortingOrder + 2);
            jetpackGrip = centre + new Vector3(width * .25f, -height * .015f);
        }

        private void FitEquipment(ref SpriteRenderer renderer, string name, Sprite sprite,
            Vector3 position, float width, float height, int sortingOrder)
        {
            if (!sprite)
            {
                if (renderer)
                {
                    renderer.sprite = null;
                    renderer.enabled = false;
                }
                return;
            }
            if (!renderer)
            {
                renderer = new GameObject(name).AddComponent<SpriteRenderer>();
                renderer.transform.SetParent(transform, false);
            }
            renderer.sprite = sprite;
            renderer.enabled = true;
            renderer.sortingOrder = sortingOrder;
            renderer.transform.localPosition = position;
            var size = sprite.bounds.size;
            renderer.transform.localScale = new Vector3(width / size.x, height / size.y, 1f);
        }
        public SpriteRenderer Body { get; private set; }
        public float Height { get; private set; }
        public bool SwordGrip { get; set; }
        public bool Moving { get; set; }
        private float strike;
        public float Strike
        {
            get => strike;
            set
            {
                strike = value;
                if (swing && !Moving) swing.localRotation = Quaternion.Euler(0, 0, value);
            }
        }

        // Grip coordinates in body heights, measured from the floor in right-facing space.
        public readonly struct SwordPose
        {
            public readonly Vector2 Hand;
            public readonly float Heading;
            public SwordPose(Vector2 hand, float heading) { Hand = hand; Heading = heading; }

            public static readonly SwordPose Ready = new(new Vector2(.19f, .39f), 56f);
            private static readonly SwordPose FighterWindup = new(new Vector2(0f, .31f), 120f);
            // The player's wrist has a shorter horizontal throw than the overhead enemy swing.
            private const float FighterReachScale = .32f;
            public static readonly SwordPose EnemyOverhead = new(new Vector2(-.13f, .89f), 145f);
            // Opaque tip of the plasma blade in the full sprite rectangle.
            public static Vector2 TipInSprite(SpriteRenderer blade)
            {
                var sprite = blade.sprite;
                var tip = (Vector2.Scale(sprite.rect.size, new Vector2(.968f, .978f)) - sprite.pivot) / sprite.pixelsPerUnit;
                return new Vector2(blade.flipX ? -tip.x : tip.x, blade.flipY ? -tip.y : tip.y);
            }

            public static SwordPose Sample(float progress, float contact, float? readyHandX = null,
                SwordPose? windupPose = null, SwordPose? readyOverride = null)
            {
                var ready = readyHandX.HasValue
                    ? new SwordPose(new Vector2(readyHandX.Value, Ready.Hand.y), Ready.Heading)
                    : Ready;
                ready = readyOverride ?? ready;
                var lifted = windupPose ?? FighterWindup;
                float reachScale = windupPose.HasValue ? 1f : FighterReachScale;
                var finish = new SwordPose(new Vector2(.34f * reachScale, .49f), windupPose.HasValue ? -35f : -70f);
                var windup = contact * .55f;
                var end = contact + (1f - contact) * .48f;
                if (progress < windup)
                    return Blend(ready, lifted, Mathf.InverseLerp(0, windup, progress));
                if (progress >= end)
                    return Blend(finish, ready, Mathf.InverseLerp(end, 1, progress));

                float t = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(windup, end, progress));
                var hand = Vector2.Lerp(lifted.Hand, finish.Hand, t);
                hand += new Vector2(.31f * reachScale, .12f) * Mathf.Sin(t * Mathf.PI);
                return new SwordPose(hand, Mathf.Lerp(lifted.Heading, finish.Heading, t));
            }

            private static SwordPose Blend(SwordPose a, SwordPose b, float t)
            {
                t = Mathf.SmoothStep(0, 1, t);
                return new SwordPose(Vector2.Lerp(a.Hand, b.Hand, t), Mathf.Lerp(a.Heading, b.Heading, t));
            }
        }

        private SwordPose? artworkReady;
        private float swordRestHeading;
        private float swordLength;
        private float? swordReadyHandX;
        private SpriteRenderer swordRenderer;
        private BladeWake swordWake;
        private Vector3 swordPosePosition;

        public void SetSwordPose(float progress, float contact, SwordPose? windupPose = null, float duration = 0f)
        {
            usingSword = duration > 0f && progress < 1f;
            if (usingSword) combatPalms?.Reset();
            var pose = SwordPose.Sample(progress, contact, swordReadyHandX, windupPose, artworkReady);
            swordPosePosition = swing.localPosition = pose.Hand * 385f;
            Strike = pose.Heading - swordRestHeading;
            if (duration > 0f && swordRenderer.enabled)
            {
                swordWake ??= new BladeWake(transform.parent, swordRenderer);
                swordWake.DrawFighter(progress, contact, duration, Height, 0f, 1, swordLength, swordReadyHandX, artworkReady);
            }
            else swordWake?.Hide();
        }
        public Transform Held => swing;
        public Transform Muzzle { get; private set; }

        public Bounds GetStandingSkinBounds()
        {
            var bounds = Body.bounds;
            // Body, armor and free limbs sit directly on the rig. The held weapon swings on its own pivot.
            foreach (Transform part in transform)
                if (part.TryGetComponent<SpriteRenderer>(out var renderer) && renderer.enabled
                    && renderer != rearEquipment && renderer != waistEquipment && renderer != jetpackControl)
                    bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        public static RoundFighterRig Create(Transform parent, string skin, float height, bool sword = false,
            bool gun = false, bool useArtworkSwordGrip = false, Part[] swordParts = null, bool showBlade = true,
            Part headwear = null, Sprite helmetedBody = null)
        {
            var rig = new GameObject("Round Fighter " + skin).AddComponent<RoundFighterRig>();
            rig.transform.SetParent(parent, false);
            rig.transform.localScale = Vector3.one * (height / 385f);
            rig.Height = height;
            if (swordParts == null) rig.poses = ReadPoses(skin);
            var parts = swordParts ?? (sword ? rig.poses.sword : gun ? rig.poses.two_handed : rig.poses.idle_run);
            if (headwear != null)
            {
                var equipped = new List<Part>(parts);
                int bodyIndex = equipped.FindIndex(part => part.id == "body_skin");
                equipped.Insert(bodyIndex + 1, headwear);
                parts = equipped.ToArray();
            }
            Transform farGrip = null;
            int order = 14;
            int rearOrder = 11;
            foreach (var part in parts)
            {
                var sprite = part.id == "body_skin" && helmetedBody ? helmetedBody
                    : part.artwork ? part.artwork : Load(part.src);
                var node = new GameObject(part.id).AddComponent<SpriteRenderer>();
                node.transform.SetParent(rig.transform, false);
                node.sprite = sprite;
                node.sortingOrder = part.id is "tail" or "wing_near" or "wing_far" ? rearOrder++ : order++;
                var rotation = Quaternion.Euler(0,0,-part.angle);
                var offset = new Vector3((.5f-part.pivot[0])*part.width*(part.flipX?-1:1),
                    (part.pivot[1]-.5f)*part.height);
                node.transform.localPosition = new Vector3(part.x-250,410-part.y) + rotation*offset;
                node.transform.localRotation = rotation;
                node.transform.localScale = new Vector3(part.width/sprite.bounds.size.x,part.height/sprite.bounds.size.y,1);
                node.flipX = part.flipX;
                switch(part.id)
                {
                    case "wing_near":
                    case "wing_far":
                        var hinge = new GameObject(part.id + " hinge").transform;
                        hinge.SetParent(rig.transform, false);
                        hinge.localPosition = node.transform.localPosition + new Vector3(
                            (part.hinge[0] - .5f) * part.width, (.5f - part.hinge[1]) * part.height);
                        node.transform.SetParent(hinge, true);
                        bool near = part.id == "wing_near";
                        var spread = new GameObject(part.id + " deployed").AddComponent<SpriteRenderer>();
                        spread.transform.SetParent(hinge, false);
                        spread.sprite = Load(part.flightSrc);
                        float width = part.width * 1.5f;
                        float scale = width / spread.sprite.bounds.size.x;
                        spread.transform.localScale = Vector3.one * scale;
                        spread.transform.localPosition = new Vector3((near ? -.47f : .47f) * width,
                            .33f * scale * spread.sprite.bounds.size.y);
                        spread.sortingOrder = node.sortingOrder;
                        spread.enabled = false;
                        if (near) { rig.nearWingHinge = hinge; rig.nearWing = node; rig.nearFlightWing = spread; }
                        else { rig.farWingHinge = hinge; rig.farWing = node; rig.farFlightWing = spread; }
                        break;
                    case "foot_near": rig.nearFoot=node.transform; break;
                    case "foot_far": rig.farFoot=node.transform; break;
                    case "idle_near":
                        rig.nearHand = node.transform;
                        rig.nearHandOrder = node.sortingOrder;
                        rig.nearRestFlipX = node.flipX;
                        break;
                    case "idle_far": rig.farHand=node.transform; rig.farHandOrder=node.sortingOrder; break;
                    case "body_skin": rig.Body=node; break;
                    case "fire_far_tips": farGrip = node.transform; break;
                    case "weapon":
                        rig.swing=new GameObject("Grip Pivot").transform;
                        rig.swing.SetParent(rig.transform,false);
                        rig.swing.localPosition=new Vector3(part.x-250,410-part.y);
                        if (useArtworkSwordGrip)
                            rig.swordReadyHandX = rig.swing.localPosition.x / 385f;
                        node.transform.SetParent(rig.swing,true);
                        if (sword)
                        {
                            rig.swordRenderer = node;
                            node.enabled = showBlade;
                            var tip = node.transform.TransformPoint(SwordPose.TipInSprite(node));
                            var shaft = (Vector2)(rig.transform.InverseTransformPoint(tip) - rig.swing.localPosition);
                            rig.swordRestHeading = Mathf.Atan2(shaft.y, shaft.x) * Mathf.Rad2Deg;
                            if (swordParts != null) rig.artworkReady = new SwordPose((Vector2)rig.swing.localPosition / 385f, rig.swordRestHeading);
                            rig.swordLength = shaft.magnitude * height / 385f;
                        }
                        if (gun)
                        {
                            rig.Muzzle = new GameObject("Muzzle").transform;
                            rig.Muzzle.SetParent(node.transform, false);
                            rig.Muzzle.localPosition = new Vector3(sprite.bounds.extents.x * .91f, sprite.bounds.extents.y * .10f);
                        }
                        break;
                    case "sword_near": case "fire_near":
                        if (part.id == "sword_near") rig.swordHand = node;
                        node.transform.SetParent(rig.swing,true); break;
                }
            }
            if (farGrip && rig.swing) farGrip.SetParent(rig.swing, true);
            rig.nearFootRest=rig.nearFoot.localPosition;
            rig.farFootRest=rig.farFoot.localPosition;
            if (rig.nearHand)
            {
                rig.nearRest = rig.nearHand.localPosition;
                rig.nearRestScale = rig.nearHand.localScale;
                rig.nearRestRotation = rig.nearHand.localRotation;
            }
            if (rig.farHand)
            {
                rig.farRest = rig.farHand.localPosition;
                rig.farRestRotation = rig.farHand.localRotation;
            }
            if (sword) rig.SetSwordPose(0, .5f);
            return rig;
        }

        private static Sprite Load(string file) => Resources.Load<Sprite>(Art + file.Substring(0,file.Length-4));

        private SpriteRenderer idleArtifact, idleShield;

        public Vector2 SetIdleWearables(Sprite boots, Sprite gloves, bool holdingArtifact, float gripAngle,
            bool inwardThumb = false, float soleGap = 0f, Vector2? gripOffset = null)
        {
            if (boots)
            {
                const float nearWidth = 1.09f, farWidth = 1.06f;
                float fit = 1f;
                if (soleGap > 0f)
                {
                    var near = nearFoot.GetComponent<SpriteRenderer>();
                    var far = farFoot.GetComponent<SpriteRenderer>();
                    float span = (near.sprite.bounds.size.x * nearFoot.localScale.x * nearWidth
                        + far.sprite.bounds.size.x * farFoot.localScale.x * farWidth) * .5f;
                    float clearance = Mathf.Abs(nearFoot.localPosition.x - farFoot.localPosition.x) - soleGap;
                    fit = Mathf.Clamp(clearance / span, .01f, 1f);
                }
                FitWearable(nearFoot, boots, nearWidth * fit, 1.83f, alignSole: true);
                FitWearable(farFoot, boots, farWidth * fit, 1.79f, alignSole: true);
                nearFootRest = nearFoot.localPosition;
                farFootRest = farFoot.localPosition;
            }
            if (!gloves) return Vector2.zero;

            wornGlove = gloves;
            wornGloveInwardThumb = inwardThumb;
            FitWearable(farHand, gloves, 1f, 1.16f);
            var size = FitWearable(nearHand, gloves, 1f, 1.14f);
            if (!nearHand) return Vector2.zero;
            if (inwardThumb && farHand) farHand.GetComponent<SpriteRenderer>().flipX = !nearRestFlipX;
            nearRestScale = nearHand.localScale;
            if (!holdingArtifact) return Vector2.zero;

            // Rotate the fingers across the shaft while keeping the weapon upright.
            var rotation = Quaternion.Euler(0f, 0f, gripAngle);
            nearRestRotation = nearHand.localRotation = rotation;
            return rotation * Vector2.Scale(gripOffset ?? new Vector2(.115f, -.19f), size);
        }

        private static Vector2 FitWearable(Transform node, Sprite art, float widthFactor, float heightFactor,
            bool alignSole = false)
        {
            if (!node) return Vector2.zero;
            var renderer = node.GetComponent<SpriteRenderer>();
            var previous = Vector2.Scale(renderer.sprite.bounds.size, node.localScale);
            Vector2 sourceSize = art.bounds.size;
            float scale = Mathf.Min(previous.x * widthFactor / sourceSize.x, previous.y * heightFactor / sourceSize.y);
            Vector2 size = sourceSize * scale;
            renderer.sprite = art;
            node.localScale = new Vector3(scale, scale, 1f);
            if (alignSole) node.localPosition += Vector3.up * ((size.y - previous.y) * .5f);
            return size;
        }

        public void SetIdleHandItem(bool near, Sprite sprite, Vector2 size, Vector2 grip,
            Vector2 handOffset = default, float angle = 0f)
        {
            var hand = near ? nearHand : farHand;
            if (!hand || !sprite) return;

            // Props attach to the animated hand, with the handle registered in rig space
            // so a rotated glove does not tilt the resting weapon.
            var rotation = Quaternion.Euler(0f, 0f, angle);
            var position = hand.localPosition + (Vector3)handOffset
                + rotation * Vector2.Scale(Vector2.one * .5f - grip, size);
            int order = Body.sortingOrder + (near ? 4 : 3);
            int handOrder = order + (near ? 1 : -1);
            hand.GetComponent<SpriteRenderer>().sortingOrder = handOrder;
            if (near)
            {
                nearHandOrder = handOrder;
                FitEquipment(ref idleArtifact, "Equipped Artifact", sprite, position, size.x, size.y, order);
            }
            else
            {
                farHandOrder = handOrder;
                FitEquipment(ref idleShield, "Equipped Shield", sprite, position, size.x, size.y, order);
            }
            var held = near ? idleArtifact : idleShield;
            held.transform.localRotation = rotation;
            held.transform.SetParent(hand, true);
        }

        public void SyncGun(SpriteRenderer gun, bool oneHanded = false)
        {
            bool active=gun && gun.enabled && gun.sprite && gameObject.activeInHierarchy;
            aimingWeapon = active;
            if (active) combatPalms?.Reset();
            if (idleShield) idleShield.enabled = !active;
            if (idleArtifact) idleArtifact.enabled = !active;
            if(nearHand) nearHand.gameObject.SetActive(!active);
            if(farHand) farHand.gameObject.SetActive(!active || SwordGrip || oneHanded);
            if (!active)
            {
                if(palm) palm.enabled=false;
                if(tips) tips.enabled=false;
                if(supportPalm) supportPalm.enabled=false;
                return;
            }
            if (!palm)
            {
                palm=NewGrip(gun,Array.Find(poses.two_handed, part => part.id == "fire_near"));
                tips=NewGrip(gun,Array.Find(poses.two_handed, part => part.id == "fire_far_tips"));
            }
            var bounds=GripAnchors.WeaponCanvas(gun.sprite);
            var anchors = GripAnchors.For(gun.sprite.texture.name, gun.flipX);
            var near = oneHanded ? GripAnchors.OneHanded(gun.sprite.texture.name, gun.flipX) : anchors.near;
            var handUnit = Height / Mathf.Max(.0001f, Mathf.Abs(gun.transform.lossyScale.x));
            var nearSize = anchors.nearSize > 0f ? anchors.nearSize : .21f;
            var nearAngle = SwordGrip ? 162f : anchors.nearAngle > 0f ? anchors.nearAngle : 90f;
            PlaceGrip(palm, gun, bounds, near.x, near.y, handUnit * nearSize, nearAngle, 2);
            var hasSupport = !SwordGrip && !oneHanded;
            if (hasSupport && anchors.farPalm && !supportPalm)
            {
                supportPalm = NewGrip(gun, Array.Find(poses.two_handed, part => part.id == "fire_near"));
                supportPalm.name = "fire_far_palm";
            }
            tips.enabled = hasSupport && !anchors.farPalm;
            if (supportPalm) supportPalm.enabled = hasSupport && anchors.farPalm;
            if (!hasSupport) return;
            var farSize = anchors.farSize > 0f ? anchors.farSize : .15f;
            var farAngle = anchors.farAngle > 0f ? anchors.farAngle : 177f;
            PlaceGrip(anchors.farPalm ? supportPalm : tips, gun, bounds,
                anchors.far.x, anchors.far.y, handUnit * farSize, farAngle, anchors.farPalm ? 1 : -1);
        }
        private static SpriteRenderer NewGrip(SpriteRenderer weapon, Part part)
        {
            var grip=new GameObject(part.id).AddComponent<SpriteRenderer>();
            grip.transform.SetParent(weapon.transform,false);
            grip.sprite=Load(part.src);
            return grip;
        }
        private static void PlaceGrip(SpriteRenderer grip, SpriteRenderer gun, Bounds b, float u,float v,float size,float angle,int order)
        {
            var cx=b.center.x*(gun.flipX?-1:1);
            var cy=b.center.y*(gun.flipY?-1:1);
            var sy=gun.flipY?-1:1;
            grip.transform.localPosition=new Vector3(cx+(u-.5f)*b.size.x,cy+(v-.5f)*b.size.y*sy);
            grip.transform.localEulerAngles=new Vector3(0,0,-angle*sy);
            var scale=size / Mathf.Max(grip.sprite.bounds.size.x,grip.sprite.bounds.size.y);
            grip.transform.localScale=new Vector3(scale,scale*sy,1);
            grip.flipX=order==2;
            grip.sortingOrder=gun.sortingOrder+order;
            grip.enabled=true;
        }

        public void Fall(float time, float side)
        {
            SetDefeatedPose(time > 0f);
            swordWake?.Hide();
            if (swing) swing.gameObject.SetActive(time < .1f);
            float angle = 90f * Mathf.SmoothStep(0,1,Mathf.Clamp01(time/.42f));
            transform.localRotation = Quaternion.Euler(0,0,angle*side);
            float radius = 185f * Mathf.Abs(transform.localScale.y);
            transform.localPosition = new Vector3(radius*Mathf.Sin(angle*Mathf.Deg2Rad)*side,
                radius*(1-Mathf.Cos(angle*Mathf.Deg2Rad)),0);
            if (time >= .42f)
            {
                float correction = transform.parent.position.y - Body.bounds.min.y;
                transform.localPosition += transform.parent.InverseTransformVector(Vector3.up * correction);
            }
        }

        public void BindBattleGround(FindGroundBelow ground)
        {
            _battleGround = ground;
            _battleRigRest = transform.localPosition;
            _nearSole = nearFoot.GetComponent<SpriteRenderer>();
            _farSole = farFoot.GetComponent<SpriteRenderer>();
            _nearPalm = nearHand ? nearHand.GetComponent<SpriteRenderer>() : swordHand;
            _farPalm = farHand.GetComponent<SpriteRenderer>();
            _nearSoleRest = nearFoot.localRotation;
            _farSoleRest = farFoot.localRotation;
        }

        public void SetBattleFooting(bool grounded, float floorY)
        {
            if (grounded && !_hasBattleFooting) _landingPlantUntil = Time.time + LandingPlantSeconds;
            _hasBattleFooting = grounded;
            _battleFloorY = floorY;
        }

        private void ApplyBattleFooting(float nearLift, float farLift)
        {
            transform.localPosition = _battleRigRest;
            nearFoot.localRotation = _nearSoleRest;
            farFoot.localRotation = _farSoleRest;
            if (!_hasBattleFooting || Airborne || defeated) return;

            nearFoot.localRotation = farFoot.localRotation = Quaternion.identity;
            nearFoot.localPosition -= Vector3.up * nearLift;
            farFoot.localPosition -= Vector3.up * farLift;
            var nearContact = SampleSoleSupport(_nearSole);
            var farContact = SampleSoleSupport(_farSole);
            float maxRise = Height * MaximumStanceRise;
            float nearY = nearFoot.position.y, farY = farFoot.position.y;
            float support = Mathf.Max(nearY + (nearContact ?? float.NegativeInfinity),
                farY + (farContact ?? float.NegativeInfinity));
            if (float.IsNegativeInfinity(support))
            {
                nearFoot.localPosition += Vector3.up * nearLift;
                farFoot.localPosition += Vector3.up * farLift;
                return;
            }

            // Keep the higher sole planted and the other within reach, without sliding the stance sideways.
            float nearTarget = Mathf.Max(nearY + (nearContact ?? float.NegativeInfinity), support - maxRise);
            float farTarget = Mathf.Max(farY + (farContact ?? float.NegativeInfinity), support - maxRise);
            float torsoOffset = Mathf.Clamp(Mathf.Max(nearContact ?? float.NegativeInfinity,
                farContact ?? float.NegativeInfinity), -Height * .12f, Height * .12f) - Height * .03f;
            transform.position += Vector3.up * torsoOffset;
            nearFoot.position += Vector3.up * (nearTarget - nearFoot.position.y);
            farFoot.position += Vector3.up * (farTarget - farFoot.position.y);
            nearFoot.localPosition += Vector3.up * nearLift;
            farFoot.localPosition += Vector3.up * farLift;
        }

        private float? SampleSoleSupport(SpriteRenderer sole)
        {
            var foot = sole.transform;
            var bounds = sole.sprite.bounds;
            // Ignore the tips of the painted toes and the texture padding.
            var bottom = new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * .06f);
            float span = bounds.extents.x * .84f;
            float previous = float.NegativeInfinity, contact = previous, edgeContact = previous;
            for (int i = -3; i <= 3; ++i)
            {
                var sample = foot.TransformPoint(bottom + Vector3.right * (span * i / 3f));
                if (FindSurface(sample.x, out float y))
                {
                    float offset = y - sample.y;
                    // Require adjacent support when possible so an isolated bump cannot lift the sole.
                    contact = Mathf.Max(contact, Mathf.Min(previous, offset));
                    edgeContact = Mathf.Max(edgeContact, offset);
                    previous = offset;
                }
                else previous = float.NegativeInfinity;
            }
            if (float.IsNegativeInfinity(contact)) contact = edgeContact;
            return float.IsNegativeInfinity(contact) ? null : contact;
        }

        private bool FindSurface(float x, out float y)
        {
            // Skip distant floors beneath a ledge and ceilings above the stance.
            float rise = Height * .24f;
            return _battleGround(x, _battleFloorY + rise, rise * 2f, out y)
                && Mathf.Abs(y - _battleFloorY) <= rise;
        }

        private void LateUpdate()
        {
            if (!defeated) combatFace?.Sample(Time.deltaTime, !Moving && !Airborne && !usingSword);
            if (nearWingHinge && farWingHinge) AnimateWings(Time.deltaTime);
            bool onBattleGround = _battleGround != null && _hasBattleFooting && !Airborne;
            bool planting = onBattleGround && Time.time < _landingPlantUntil;
            clock = Moving && !planting ? clock + Time.deltaTime * 13f : 0f;
            float step = Mathf.Sin(clock);
            float stride = onBattleGround ? 9f : 15f;
            float lift = onBattleGround ? 5f : 9f;
            float inset = onBattleGround ? (farFootRest.x - nearFootRest.x) * .035f : 0f;
            float nearLift = lift * Mathf.Max(0f, step), farLift = lift * Mathf.Max(0f, -step);
            nearFoot.localPosition = nearFootRest + new Vector3(inset + stride * step, nearLift);
            farFoot.localPosition = farFootRest + new Vector3(-inset - stride * step, farLift);
            if (_battleGround != null) ApplyBattleFooting(nearLift, farLift);
            float phase = combatFace?.BreathingPhase ?? 0f;
            float weight = defeated ? 0f : combatFace?.BreathingWeight ?? 0f;
            ApplyWristSway(step, phase, weight);
            if (combatPalms != null)
                combatPalms.Sample(defeated || aimingWeapon ? -1f : combatFace.SmirkTime, wornGlove,
                    wornGloveInwardThumb, swordRenderer, idleShield, idleArtifact);
            if (!defeated && !aimingWeapon) ApplyWallPose();
        }

        public float WallSeconds { get; set; } = -1;
        public bool WallFall { get; set; }
        public const float WallClearance = .19f;

        private void ApplyWallPose()
        {
            if (WallSeconds < 0 && !WallFall) return;
            // Foot planting restores the rest transform each frame. Apply the wall
            // clearance here, after planting, so the torso, helmet and palms stay together.
            transform.localPosition = _battleRigRest - Vector3.right *
                (Mathf.Sign(transform.localScale.x) * Height * WallClearance);
            if (WallSeconds >= 0)
            {
                // Local artwork pixels. Mirroring the whole rig also mirrors the wall.
                float phase = WallSeconds * 12f;
                float reach = Mathf.Cos(phase);
                float lift = Mathf.Sin(phase);
                nearHand.localPosition = new Vector3(195 - 25 * Mathf.Max(0, lift), 264 + 58 * reach);
                farHand.localPosition = new Vector3(215 + 20 * Mathf.Min(0, lift), 267 - 58 * reach);
                nearHand.localRotation = Quaternion.Euler(0, 0, 52 + 10 * reach);
                farHand.localRotation = Quaternion.Euler(0, 0, 68 - 10 * reach);
                nearFoot.localPosition = new Vector3(193 + 40 * Mathf.Min(0, lift), 79 - 38 * reach);
                farFoot.localPosition = new Vector3(210 - 36 * Mathf.Max(0, lift), 78 + 38 * reach);
                nearFoot.localRotation = Quaternion.Euler(0, 0, 64 - 13 * reach);
                farFoot.localRotation = Quaternion.Euler(0, 0, 78 + 11 * reach);
            }
            else if (WallFall)
            {
                nearHand.localPosition = new Vector3(-96, 239);
                farHand.localPosition = new Vector3(195, 244);
                nearHand.localRotation = Quaternion.Euler(0, 0, -40);
                farHand.localRotation = Quaternion.Euler(0, 0, 40);
            }
        }

        private const float JumpArmReturnSeconds = .13f;
        private float _jumpWristOffset;
        private float _jumpArmReturnAt = -1f;

        private float JumpArmLift => .14f * Body.sprite.bounds.size.y * Body.transform.localScale.y;

        public void SetBattleJumpWindup(float phase)
        {
            _jumpArmReturnAt = -1f;
            _jumpWristOffset = phase < 0f ? 0f : Mathf.SmoothStep(0f, JumpArmLift, phase);
        }

        public void LowerBattleJumpArms()
        {
            _jumpWristOffset = JumpArmLift;
            _jumpArmReturnAt = Time.time;
        }

        public void SamplePreviewWrists(float phase) => ApplyWristSway(0f, phase, 1f);

        private void ApplyWristSway(float step, float phase, float weight)
        {
            if (_jumpArmReturnAt >= 0f)
            {
                float progress = Mathf.Clamp01((Time.time - _jumpArmReturnAt) / JumpArmReturnSeconds);
                _jumpWristOffset = Airborne ? Mathf.SmoothStep(JumpArmLift, 0f, progress) : 0f;
                if (!Airborne || progress >= 1f) _jumpArmReturnAt = -1f;
            }
            var sway = weight > 0f
                ? FighterWristSway.Sample(phase, weight, Body.sprite.bounds.size.y * Body.transform.localScale.y)
                : default;
            float stepLift = 3f * Mathf.Abs(step) + _jumpWristOffset;
            if (nearHand && !(jetpackControl && jetpackControl.enabled))
            {
                nearHand.localPosition = nearRest + new Vector3(-7f * step, stepLift) + (Vector3)sway.NearOffset;
                nearHand.localRotation = nearRestRotation * Quaternion.Euler(0f, 0f, sway.Angle);
            }
            if (farHand)
            {
                farHand.localPosition = farRest + new Vector3(7f * step, stepLift) + (Vector3)sway.FarOffset;
                farHand.localRotation = farRestRotation * Quaternion.Euler(0f, 0f, -sway.Angle);
            }
            if (!swing) return;
            float swordRock = 0f;
            if (swordHand)
            {
                float idleGrip = usingSword ? 0f : .85f;
                swing.localPosition = swordPosePosition + (Vector3)sway.NearOffset * idleGrip
                    + Vector3.up * (_jumpWristOffset * idleGrip);
                swordRock = sway.Angle * idleGrip;
            }
            swing.localRotation = Quaternion.Euler(0f, 0f, 5f * step + Strike + swordRock);
        }

        private void AnimateWings(float dt)
        {
            if (!Airborne && flapStrength <= 0f) return;
            flapStrength = Mathf.MoveTowards(flapStrength, Airborne ? 1f : 0f, dt * (Airborne ? 5f : 3.5f));
            flapPhase = flapStrength > 0f ? Mathf.Repeat(flapPhase + dt * 12.8f, 2f * Mathf.PI) : 0f;
            float strength = Mathf.SmoothStep(0f, 1f, flapStrength);
            DeployWing(nearWing, nearFlightWing, strength);
            DeployWing(farWing, farFlightWing, strength);
            SetWingStroke(nearWingHinge, flapPhase, strength, -1f);
            SetWingStroke(farWingHinge, flapPhase - .12f, strength, 1f);
        }

        private static void DeployWing(SpriteRenderer folded, SpriteRenderer spread, float amount)
        {
            folded.enabled = amount < 1f;
            folded.color = new Color(1f, 1f, 1f, 1f - amount);
            spread.enabled = amount > 0f;
            spread.color = new Color(1f, .55f, .72f, amount);
        }

        private static void SetWingStroke(Transform hinge, float phase, float strength, float side)
        {
            // Accelerate through the downstroke and ease into the folded recovery.
            float stroke = Mathf.Sin(phase + .23f * Mathf.Sin(phase));
            hinge.localRotation = Quaternion.Euler(0f, 0f, side * strength * (8f + 33f * stroke));
            hinge.localScale = new Vector3(1f, 1f - strength * .16f * (1f - stroke), 1f);
        }
    }
}
