using TMPro;
using Game.Gameplay.Battle.Terrain;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Gameplay.Battle.Runtime
{
    public sealed class BattleUnitView : MonoBehaviour
    {
        private static readonly int IsMovingParameter = Animator.StringToHash("IsMoving");
        private const float MinimumMovementAnimationSeconds = 0.5f;
        // The whole rig renders through one sorting group, so overlapping
        // units can never interleave body parts. The active unit's group sits
        // above idle units but below projectiles and impact effects (30+).
        private const int IdleSortingOrder = 20;
        private const int ActiveTurnSortingOrder = 27;
        // The hull and chassis occupy orders 19–21 inside the unit's sorting group.
        private const int FarWeaponSortingOrder = 18;
        private const int NearWeaponSortingOrder = 24;
        private const float WeaponVisualScale = 0.085f;
        private const float JetTrailVisualScale = 0.13f;
        private const string JetTrailResourcePath = "UI/Common/jet_trail_light";
        private const string RepairJammerStatusIconResourcePath = "UI/Weapons/repair_jammer";
        private const string VirusStatusIconResourcePath = "UI/Weapons/virus";
        private const string SelfDestructIconResourcePath = "UI/Weapons/self_destruct";
        private static readonly Vector3 WeaponMountPosition = new(-0.68f, 0.42f, 0f);
        internal static readonly Vector2 DefaultWeaponCradlePosition = new(-0.48f, 0.27f);
        private static readonly Vector3 HealthLabelPosition = new(0f, 1.3f, 0f);
        private static readonly Vector3 HealthLabelScale = new(0.15f, 0.15f, 1f);
        private static readonly Vector3 RepairJammerStatusIconPosition = new(0.56f, 1.3f, 0f);
        private static readonly Vector3 RepairJammerStatusIconScale = new(0.12f, 0.12f, 1f);
        // The virus art is 1254 px wide (12.5 world units at 100 px/unit): this makes it about as wide as the jammer icon.
        private static readonly Vector3 VirusStatusIconPosition = new(-0.56f, 1.3f, 0f);
        private static readonly Vector3 VirusStatusIconScale = new(0.044f, 0.044f, 1f);
        private static Sprite _repairJammerStatusIconSprite;

        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private Transform firePoint;
        [SerializeField] private GameObject activeIndicator;
        private TextMeshPro healthLabel;
        private TextMeshPro _damageLabel;
        private SpriteRenderer _turnChevron;
        private SpriteRenderer _poisonMark;
        private bool _poisoned;
        private SpriteRenderer _helmet;
        private float _healthAnchorY = HealthLabelPosition.y;
        private float _healthScale = HealthLabelScale.x;
        private bool _hasTurn;
        private float _turnMarkUntil;
        private float _damageAt;
        private int _damageAmount;
        private string _damageSource;
        private int _displayedHealth = -1;
        private int _combatLabelSide = 1;
        private int _combatLabelRow;
        private static readonly Color DamageNumberColor = new(1f, .78f, .37f, 1f);
        [SerializeField] private bool preserveSpriteColor;

        private Color _baseColor = Color.white;
        private Color _healthColor = Color.green;
        private SortingGroup _sortingGroup;
        private int _artFacingDirectionX = 1;
        private Transform _visualRoot;
        private Vector2 _weaponScaleMultiplier = Vector2.one;
        private Vector3 _weaponMountPosition = WeaponMountPosition;
        private Vector3 _weaponCradleOffset;
        private float _weaponAimAngleOffset;
        private Vector2 _weaponMuzzle = Vector2.right;
        private Vector3 _visualRootBaseScale = Vector3.one;
        private Animator _locomotionAnimator;
        private Transform _weaponMount;
        private SpriteRenderer _weaponRenderer;
        private SpriteRenderer _jetTrailRenderer;
        private SpriteRenderer[] _rigJetTrails = System.Array.Empty<SpriteRenderer>();
        private SpriteRenderer _repairJammerStatusIconRenderer;
        private SpriteRenderer _virusStatusIconRenderer;
        private SpriteRenderer _selfDestructIconRenderer;
        private BattleDefeatVisual _defeatVisual;
        private bool _defeated;
        private FighterFrostVisual _frost;
        private FighterExposureVisual _exposure;
        private int _facingDirectionX = 1;
        private int? _aimMountFacingX;
        private bool _hasMovingParameter;
        private bool _movementSignalledThisFrame;
        private float _movementAnimationSecondsRemaining;
        private SpriteRenderer _trackRenderer;
        private Sprite[] _trackFrames;
        private float _trackCycle;

        public void SetTrackFrames(SpriteRenderer renderer, Sprite[] frames)
        {
            _trackRenderer = renderer;
            _trackFrames = frames;
        }

        public bool HasTracks => _trackRenderer != null;
        public bool HasRoundFighter => _fighter != null;
        public void SetAirborne(bool airborne)
        {
            if (!_fighter) return;
            if (_fighter.Airborne && !airborne) ForceMoving(false);
            _fighter.Airborne = airborne;
        }

        public void SetBattleFooting(bool grounded, float floorY)
        {
            if (_fighter) _fighter.SetBattleFooting(grounded, floorY);
        }

        private bool _oneHandedWeapon;
        private LineRenderer _weaponHose;
        private SpriteRenderer _jetpackExhaust;
        private SpriteRenderer[] _spentChargeLights;
        private Sprite _chargeLightSprite;
        private int _chargesRemaining;

        public void SetOneHandedWeapon(bool oneHanded) => _oneHandedWeapon = oneHanded;

        public void SetWeaponWearables(Sprite pack, Sprite belt, bool flamethrower,
            Sprite jetpackExhaust = null, Sprite jetpackControl = null)
        {
            if (_fighter == null) return;
            _fighter.SetEquipment(pack, belt, pack != null && !flamethrower, jetpackControl);
            SetJetpackExhaust(jetpackExhaust);
            var hoseVisible = flamethrower && pack != null && _weaponRenderer != null
                && _weaponRenderer.enabled && _weaponRenderer.sprite != null;
            if (!hoseVisible)
            {
                if (_weaponHose != null) _weaponHose.enabled = false;
                return;
            }

            EnsureWeaponHose();
            _weaponHose.enabled = true;
        }

        private void SetJetpackExhaust(Sprite sprite)
        {
            if (!_jetpackExhaust && !sprite) return;
            if (!_jetpackExhaust)
            {
                _jetpackExhaust = new GameObject("Jetpack Exhaust").AddComponent<SpriteRenderer>();
                _jetpackExhaust.transform.SetParent(transform, false);
                _jetpackExhaust.sortingOrder = _fighter.Body.sortingOrder + 1;
            }
            _jetpackExhaust.sprite = sprite;
            _jetpackExhaust.enabled = sprite != null;
        }

        private void UpdateJetpackExhaust()
        {
            if (!_jetpackExhaust || !_jetpackExhaust.enabled) return;
            var ripple = Mathf.Sin(Time.time * 41f) * .09f;
            var length = _fighter.Height * (.56f + ripple);
            var bounds = _jetpackExhaust.sprite.bounds.size;
            var flame = _jetpackExhaust.transform;
            flame.rotation = Quaternion.Euler(0f, 0f, 90f);
            flame.position = _fighter.JetpackNozzle + Vector3.down * length * .43f;
            flame.localScale = new Vector3(length / bounds.x, _fighter.Height * (.28f + ripple * .33f) / bounds.y, 1f);
        }

        private void EnsureWeaponHose()
        {
            if (_weaponHose != null) return;
            var hose = new GameObject("Flamethrower Hose");
            hose.transform.SetParent(transform, false);
            _weaponHose = hose.AddComponent<LineRenderer>();
            _weaponHose.useWorldSpace = true;
            _weaponHose.sharedMaterial = _weaponRenderer.sharedMaterial;
            _weaponHose.startColor = _weaponHose.endColor = new Color(.63f, .12f, .16f);
            _weaponHose.widthMultiplier = .045f;
            _weaponHose.sortingOrder = NearWeaponSortingOrder - 1;
            _weaponHose.positionCount = 13;
        }

        private void UpdateWeaponHose()
        {
            if (_weaponHose == null || !_weaponHose.enabled) return;
            var start = _fighter.EquipmentOutlet;
            var size = _weaponRenderer.sprite.bounds.extents;
            var grip = new Vector3(-size.x * .58f, _weaponRenderer.flipY ? size.y * .64f : -size.y * .64f);
            var end = _weaponMount.TransformPoint(grip);
            var sag = Vector3.down * (_fighter.Height * .26f);
            for (var i = 0; i < _weaponHose.positionCount; i++)
            {
                var t = i / (float)(_weaponHose.positionCount - 1);
                _weaponHose.SetPosition(i, Vector3.Lerp(start, end, t) + sag * (4f * t * (1f - t)));
            }
        }

        public void SetTrackFooting(float angle, float surfaceOffset, float halfHeight)
        {
            var chassis = _trackRenderer.transform;
            var rotation = Quaternion.Euler(0f, 0f, angle);
            chassis.localRotation = rotation;
            chassis.localPosition = Vector3.up * (surfaceOffset - halfHeight) + rotation * (Vector3.up * halfHeight);
            UpdateWeaponMount();
        }

        public void AdvanceTracks(float distance)
        {
            if (_trackRenderer == null || _trackFrames == null || _trackFrames.Length < 2)
            {
                return;
            }

            const float distancePerCycle = 0.8f;
            _trackCycle = Mathf.Repeat(_trackCycle + distance / distancePerCycle, 1f);
            _trackRenderer.sprite = _trackFrames[Mathf.FloorToInt(_trackCycle * _trackFrames.Length)];
        }

        public Transform FirePoint => firePoint != null ? firePoint : transform;
        public Vector2 WeaponMuzzlePosition
        {
            get
            {
                if (_weaponMount == null || _weaponRenderer == null || !_weaponRenderer.enabled || _weaponRenderer.sprite == null)
                {
                    return FirePoint.position;
                }

                var extents = Game.Core.GripAnchors.WeaponCanvas(_weaponRenderer.sprite).extents;
                var height = _weaponRenderer.flipY ? -_weaponMuzzle.y : _weaponMuzzle.y;
                return _weaponMount.TransformPoint(new Vector3(extents.x * _weaponMuzzle.x, extents.y * height, 0f));
            }
        }

        private void Awake()
        {
            EnsureReferences();
            if (bodyRenderer != null)
            {
                _baseColor = bodyRenderer.color;
            }
        }

        public void SetColor(Color color)
        {
            EnsureReferences();
            _baseColor = preserveSpriteColor ? Color.white : color;
            if (bodyRenderer != null)
            {
                bodyRenderer.color = _baseColor;
            }
        }

        public void SetPreserveSpriteColor(bool preserve)
        {
            preserveSpriteColor = preserve;
            if (preserveSpriteColor && bodyRenderer != null)
            {
                _baseColor = Color.white;
                bodyRenderer.color = Color.white;
            }
        }

        public void SetHealthColor(Color color)
        {
            _healthColor = color;
            EnsureReferences();
            if (healthLabel != null)
            {
                healthLabel.color = _healthColor;
            }
        }

        public void SetHealthLabelPositionY(float positionY)
        {
            _healthAnchorY = positionY;
            EnsureReferences();
            if (healthLabel != null)
            {
                var position = healthLabel.transform.localPosition;
                healthLabel.transform.localPosition = new Vector3(position.x, positionY, position.z);
            }
        }

        public void SetHealthLabelScale(float scale)
        {
            _healthScale = Mathf.Max(0.01f, scale);
            EnsureReferences();
            if (healthLabel != null)
            {
                var clampedScale = Mathf.Max(0.01f, scale);
                healthLabel.transform.localScale = new Vector3(clampedScale, clampedScale, 1f);
            }
        }

        /// <summary>Animated rig root; when set, facing flips its X scale instead of the sprite flipX.</summary>
        public void SetVisualRoot(Transform visualRoot)
        {
            ApplyRigJetTrails(false, 0f);
            _visualRoot = visualRoot;
            _fighter = visualRoot ? visualRoot.GetComponent<Game.Core.RoundFighterRig>() : null;
            _helmet = _fighter ? _fighter.transform.Find("helmet")?.GetComponent<SpriteRenderer>() : null;
            _visualRootBaseScale = visualRoot != null ? visualRoot.localScale : Vector3.one;
            _locomotionAnimator = visualRoot != null ? visualRoot.GetComponentInChildren<Animator>() : null;
            var nozzles = visualRoot != null ? visualRoot.Find("JumpJetNozzles") : null;
            _rigJetTrails = nozzles != null
                ? nozzles.GetComponentsInChildren<SpriteRenderer>(true)
                : System.Array.Empty<SpriteRenderer>();
            ApplyRigJetTrails(false, 0f);
            if (_jetTrailRenderer != null)
            {
                _jetTrailRenderer.enabled = false;
            }
            var cradle = visualRoot != null ? visualRoot.Find("WeaponCradle") : null;
            _weaponCradleOffset = cradle != null
                ? transform.InverseTransformPoint(cradle.position) - (Vector3)DefaultWeaponCradlePosition
                : Vector3.zero;
            _hasMovingParameter = HasAnimatorBoolParameter(_locomotionAnimator, IsMovingParameter);
            ForceMoving(false);
        }

        public void SetMoving(bool isMoving)
        {
            if (!isMoving)
            {
                return;
            }

            _movementSignalledThisFrame = true;
            _movementAnimationSecondsRemaining = Mathf.Max(
                _movementAnimationSecondsRemaining,
                MinimumMovementAnimationSeconds);
            ApplyMoving(true);
        }

        public void SetJetTrailActive(bool isActive, float scaleMultiplier = 1f)
        {
            if (_fighter) return;
            var strength = Mathf.Clamp01(scaleMultiplier);
            if (_rigJetTrails.Length > 0)
            {
                if (isActive)
                {
                    ForceMoving(false);
                }
                ApplyRigJetTrails(isActive, strength);
                return;
            }

            EnsureJetTrail();
            if (_jetTrailRenderer == null)
            {
                return;
            }

            var scale = strength * JetTrailVisualScale;
            _jetTrailRenderer.transform.localScale = new Vector3(scale, scale, 1f);
            _jetTrailRenderer.enabled = isActive && scale > 0.001f && _jetTrailRenderer.sprite != null;
        }

        private void ApplyRigJetTrails(bool isActive, float strength)
        {
            foreach (var trail in _rigJetTrails)
            {
                if (trail == null)
                {
                    continue;
                }

                trail.transform.localScale = new Vector3(strength, strength, 1f);
                trail.enabled = isActive && strength > 0.01f && trail.sprite != null;
            }
        }

        public void SetSelfDestructActive(bool isActive)
        {
            EnsureReferences();
            if (_selfDestructIconRenderer == null)
            {
                var texture = Resources.Load<Texture2D>(SelfDestructIconResourcePath);
                if (texture == null)
                {
                    return;
                }

                var iconObject = new GameObject("Self Destruct Status Icon");
                iconObject.transform.SetParent(transform, false);
                iconObject.transform.localPosition = new Vector3(0f, 1.62f, 0f);
                // The art is a large canvas; about 0.6 world units wide above the droid.
                var scale = 0.6f / (texture.width / 100f);
                iconObject.transform.localScale = new Vector3(scale, scale, 1f);
                _selfDestructIconRenderer = iconObject.AddComponent<SpriteRenderer>();
                _selfDestructIconRenderer.sprite = Sprite.Create(
                    texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
                _selfDestructIconRenderer.sortingOrder = 34;
                _selfDestructIconRenderer.enabled = false;
            }

            _selfDestructIconRenderer.enabled = isActive;
        }

        public void SetVirusActive(bool isActive)
        {
            EnsureReferences();
            if (_virusStatusIconRenderer == null)
            {
                var texture = Resources.Load<Texture2D>(VirusStatusIconResourcePath);
                if (texture == null)
                {
                    return;
                }

                var iconObject = new GameObject("Virus Status Icon");
                iconObject.transform.SetParent(transform, false);
                iconObject.transform.localPosition = VirusStatusIconPosition;
                iconObject.transform.localScale = VirusStatusIconScale;
                _virusStatusIconRenderer = iconObject.AddComponent<SpriteRenderer>();
                _virusStatusIconRenderer.sprite = Sprite.Create(
                    texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
                _virusStatusIconRenderer.sortingOrder = 34;
                _virusStatusIconRenderer.enabled = false;
            }

            _virusStatusIconRenderer.enabled = isActive;
        }

        public void SetRepairJammerActive(bool isActive)
        {
            EnsureReferences();
            EnsureRepairJammerStatusIcon();
            if (_repairJammerStatusIconRenderer != null)
            {
                _repairJammerStatusIconRenderer.enabled = isActive;
            }
        }

        public void SetFrost(bool chilled, bool frozen, float feet = 0, float height = 0, float angle = 0)
        {
            if (!_frost && (chilled || frozen))
            {
                _frost = gameObject.AddComponent<FighterFrostVisual>();
                _frost.Bind(_fighter ? _fighter.Body : bodyRenderer, _visualRoot, _fighter != null);
            }
            if (_frost) _frost.SetCoverage(chilled, frozen, feet, height, angle);
        }

        public void SetExposure(bool poisoned, bool shocked)
        {
            if (!_exposure && (poisoned || shocked))
                _exposure = FighterExposureVisual.Create(transform, _fighter ? _fighter.Body : bodyRenderer,
                    _fighter ? _fighter.transform : _visualRoot);
            _poisoned = poisoned;
            if (poisoned && !_poisonMark) _poisonMark = BattleCombatText.CreatePoisonMark(transform);
            if (!poisoned && _poisonMark) _poisonMark.enabled = false;
            if (_exposure) _exposure.SetExposure(poisoned, shocked);
        }

        private Game.Core.RoundFighterRig _fighter;
        internal Game.Core.RoundFighterRig Fighter => _fighter;
        private Material _fallSkin, _restSkin;

        internal void SetWallPose(float seconds, bool falling)
        {
            if (!_fighter) return;
            _fighter.WallSeconds = seconds;
            if (falling == _fighter.WallFall) return;
            _fighter.WallFall = falling;
            if (falling)
            {
                _restSkin = _fighter.Body.sharedMaterial;
                if (!_fallSkin)
                    _fallSkin = new Material(Resources.Load<Shader>("Visuals/AlienWallFall"));
                _fighter.Body.sharedMaterial = _fallSkin;
            }
            else _fighter.Body.sharedMaterial = _restSkin;
        }

        private const float SwordSwingDuration = .58f;
        private float _swordElapsed = -1f;
        private bool _clearAfterSwing;
        private bool _holdingSword;
        private Game.Core.BladeWake _swordWake;
        private float _swordLength;
        private int _swingFacing;

        public void StartSwordSwing(int facing)
        {
            _swingFacing = facing;
            _swordElapsed = 0;
            _clearAfterSwing = false;
        }

        private void PositionSword(Game.Core.RoundFighterRig.SwordPose pose, int facing)
        {
            if (!_weaponRenderer || !_weaponRenderer.sprite) return;
            float height = _fighter ? _fighter.Height : 1f;
            var sprite = _weaponRenderer.sprite;
            var flip = facing < 0;
            _weaponRenderer.flipY = flip;
            var grip = Game.Core.GripAnchors.For(sprite.texture.name, _weaponRenderer.flipX).near;
            var bounds = sprite.bounds;
            var point = new Vector3(bounds.center.x * (_weaponRenderer.flipX ? -1 : 1) + (grip.x - .5f) * bounds.size.x,
                (bounds.center.y + (grip.y - .5f) * bounds.size.y) * (flip ? -1 : 1));
            var hand = new Vector3(pose.Hand.x * facing, pose.Hand.y - .5f) * height;
            var shaft = Vector2.Scale(Game.Core.RoundFighterRig.SwordPose.TipInSprite(_weaponRenderer) - (Vector2)point,
                (Vector2)_weaponMount.localScale);
            _swordLength = shaft.magnitude;
            float artworkHeading = Mathf.Atan2(flip ? -shaft.y : shaft.y, shaft.x) * Mathf.Rad2Deg;
            float angle = pose.Heading - artworkHeading;
            _weaponMount.localRotation = Quaternion.Euler(0, 0, flip ? 180f - angle : angle);
            _weaponMount.localPosition = hand - _weaponMount.localRotation * Vector3.Scale(point, _weaponMount.localScale);
        }

        private void LateUpdate()
        {
            AdvanceMovementAnimation(Time.unscaledDeltaTime);
            UpdateImpactFlinch();
            if (_swordElapsed >= 0)
            {
                _swordElapsed += Time.deltaTime;
                var progress = _swordElapsed / SwordSwingDuration;
                PositionSword(Game.Core.RoundFighterRig.SwordPose.Sample(progress, .51f), _swingFacing);
                if (_weaponRenderer && _weaponRenderer.sprite)
                {
                    float height = _fighter ? _fighter.Height : 1f;
                    _swordWake ??= new Game.Core.BladeWake(_weaponMount.parent, _weaponRenderer);
                    _swordWake.DrawFighter(progress, .51f, SwordSwingDuration, height, -.5f * height, _swingFacing, _swordLength);
                }
                if (_swordElapsed >= SwordSwingDuration)
                {
                    _swordElapsed = -1;
                    if (_clearAfterSwing) ClearEquippedWeapon();
                }
            }
            if (_fighter)
            {
                if (_oneHandedWeapon && !_holdingSword) UpdateWeaponMount();
                _fighter.SyncGun(_weaponRenderer, _oneHandedWeapon);
            }
            UpdateWeaponHose();
            UpdateJetpackExhaust();
            if (_chargeLightSprite) UpdateWeaponChargeLights();
        }

        private void AdvanceMovementAnimation(float unscaledDeltaTime)
        {
            if (!_movementSignalledThisFrame)
            {
                _movementAnimationSecondsRemaining = Mathf.Max(
                    0f,
                    _movementAnimationSecondsRemaining - Mathf.Max(0f, unscaledDeltaTime));
            }

            ApplyMoving(_movementAnimationSecondsRemaining > 0f);
            _movementSignalledThisFrame = false;
        }

        /// <summary>Which way the source art looks; the flip in <see cref="SetFacing"/> is relative to it.</summary>
        public void SetArtFacing(int artFacingDirectionX)
        {
            _artFacingDirectionX = artFacingDirectionX >= 0 ? 1 : -1;
        }

        private Transform _somersaultPivot;
        private int _airFacing;
        // Give the rig time to show a readable tilt near 60% of the ascent height.
        private const float BackflipStartPhase = .16f;
        private const float BackflipReadyPhase = .88f;
        // The first key tilts the body immediately. The last key eases into the landing pose.
        private static readonly AnimationCurve BackflipRotation = new(
            new Keyframe(0f, 0f, .45f, .45f),
            new Keyframe(1f, 1f, 0f, 0f));

        internal void SetJumpWindup(float phase)
        {
            if (_fighter) _fighter.SetBattleJumpWindup(phase);
        }

        internal void LowerJumpArms()
        {
            if (_fighter) _fighter.LowerBattleJumpArms();
        }

        public void SetBackflip(int takeoffFacing, float phase)
        {
            if (!_fighter) return;
            _airFacing = takeoffFacing != 0 && phase < BackflipReadyPhase ? takeoffFacing : 0;
            if (takeoffFacing == 0)
            {
                if (_somersaultPivot && _visualRoot.parent == _somersaultPivot)
                {
                    _somersaultPivot.localRotation = Quaternion.identity;
                    _visualRoot.SetParent(transform, false);
                    if (_weaponMount) _weaponMount.SetParent(transform, false);
                }
                return;
            }

            if (!_somersaultPivot)
            {
                _somersaultPivot = new GameObject("Somersault Pivot").transform;
                _somersaultPivot.SetParent(transform, false);
            }
            if (_visualRoot.parent != _somersaultPivot) _visualRoot.SetParent(_somersaultPivot, false);
            if (_weaponMount && _weaponMount.parent != _somersaultPivot) _weaponMount.SetParent(_somersaultPivot, false);
            float progress = Mathf.InverseLerp(BackflipStartPhase, BackflipReadyPhase, phase);
            float rotation = 720f * BackflipRotation.Evaluate(progress);
            _somersaultPivot.localRotation = Quaternion.Euler(0, 0, takeoffFacing * rotation);
        }

        public void SetFacing(int facingDirectionX)
        {
            EnsureReferences();
            var sign = _airFacing != 0 ? _airFacing : (facingDirectionX >= 0 ? 1 : -1);
            if (sign != _facingDirectionX && !_aimMountFacingX.HasValue && _weaponMount != null)
            {
                var angle = _weaponMount.localEulerAngles.z;
                _weaponMount.localRotation = Quaternion.Euler(0f, 0f, 180f - angle);
                _weaponRenderer.flipY = sign < 0;
            }
            _facingDirectionX = sign;
            if (firePoint != null)
            {
                firePoint.localPosition = new Vector3(0.45f * sign, 0.2f, 0f);
            }

            if (_visualRoot != null)
            {
                var flip = sign != _artFacingDirectionX ? -1f : 1f;
                _visualRoot.localScale = new Vector3(_visualRootBaseScale.x * flip, _visualRootBaseScale.y, _visualRootBaseScale.z);
            }
            else if (bodyRenderer != null)
            {
                bodyRenderer.flipX = sign != _artFacingDirectionX;
            }

            UpdateWeaponMount();
        }

        public void SetWeaponMountAimLocked(bool locked)
        {
            if (locked == _aimMountFacingX.HasValue) return;
            _aimMountFacingX = locked ? _facingDirectionX : (int?)null;
            UpdateWeaponMount();
        }

        public void SetEquippedWeapon(Sprite sprite, bool sourceFacesRight, bool sword = false)
        {
            EnsureWeaponMount();
            _holdingSword = sword;
            _clearAfterSwing = false;
            if (!sword)
            {
                _swordElapsed = -1f;
                _swordWake?.Hide();
            }
            _weaponRenderer.sprite = sprite;
            _weaponRenderer.flipX = !sourceFacesRight;
            _weaponRenderer.enabled = sprite != null;
            if (_fighter && sprite)
            {
                _fighter.SwordGrip = sword;
                var fraction = sword ? .94f : _oneHandedWeapon ? .45f
                    : sprite.texture.name.StartsWith("emp", System.StringComparison.Ordinal) ? .56f
                    : Mathf.Clamp(.86f * _weaponScaleMultiplier.x, .62f, 1.02f);
                var uniformScale = FighterItemScale(sprite, fraction);
                var heightScale = sprite.texture.name == "fire_gun_held" ? .73f : 1f;
                _weaponMount.localScale = new Vector3(uniformScale, uniformScale * heightScale, uniformScale);
            }
            UpdateWeaponMount();
        }

        public void SetWeaponChargeLights(Sprite circle, int chargesRemaining)
        {
            _chargeLightSprite = circle;
            _chargesRemaining = chargesRemaining;
            UpdateWeaponChargeLights();
        }

        private void UpdateWeaponChargeLights()
        {
            var weaponSprite = _weaponRenderer && _weaponRenderer.enabled ? _weaponRenderer.sprite : null;
            var anchors = weaponSprite && _chargeLightSprite
                ? Game.Core.GripAnchors.For(weaponSprite.texture.name, _weaponRenderer.flipX) : default;
            var points = anchors.chargeLights;
            if (points == null)
            {
                if (_spentChargeLights != null)
                    foreach (var light in _spentChargeLights) light.enabled = false;
                return;
            }
            if (_spentChargeLights == null)
            {
                _spentChargeLights = new SpriteRenderer[points.Length];
                for (var i = 0; i < points.Length; i++)
                {
                    var light = new GameObject("Spent Charge Lamp " + (i + 1)).AddComponent<SpriteRenderer>();
                    light.transform.SetParent(_weaponRenderer.transform, false);
                    light.sprite = _chargeLightSprite;
                    light.color = new Color(.105f, .19f, .23f);
                    _spentChargeLights[i] = light;
                }
            }
            var size = Game.Core.GripAnchors.WeaponCanvas(weaponSprite).size;
            var width = size.x * anchors.chargeLightWidth;
            var ySign = _weaponRenderer.flipY ? -1f : 1f;
            for (var i = 0; i < points.Length; i++)
            {
                var light = _spentChargeLights[i];
                var point = points[i];
                light.sortingOrder = _weaponRenderer.sortingOrder + 1;
                light.transform.localPosition = new Vector3((point.x - .5f) * size.x, (point.y - .5f) * size.y * ySign);
                light.transform.localScale = Vector3.one * (width / _chargeLightSprite.bounds.size.x);
                light.enabled = i >= _chargesRemaining;
            }
        }

        public bool TryGetHeldScale(Sprite sprite, out float scale)
        {
            scale = 0f;
            if (!_weaponRenderer || !_weaponRenderer.enabled || _weaponRenderer.sprite != sprite) return false;
            scale = Mathf.Abs(_weaponRenderer.transform.lossyScale.x);
            return scale > 0f;
        }

        public float OneHandedItemWorldScale(Sprite sprite, float fallback) =>
            _fighter && sprite ? FighterItemScale(sprite, .45f) * Mathf.Abs(transform.lossyScale.x) : fallback;

        private float FighterItemScale(Sprite sprite, float heightFraction)
        {
            var size = Game.Core.GripAnchors.WeaponCanvas(sprite).size;
            var span = Game.Core.GripAnchors.For(sprite.texture.name, false).visibleSpan;
            var drawnSize = Mathf.Max(size.x, size.y) * (span > 0f ? span : 1f);
            return _fighter.Height * heightFraction / drawnSize;
        }

        public void SetWeaponPresentation(Vector2 scaleMultiplier, Vector2 localPosition, float aimAngleOffset, Vector2? muzzle = null)
        {
            EnsureWeaponMount();
            _weaponScaleMultiplier = new Vector2(
                Mathf.Max(0.1f, scaleMultiplier.x),
                Mathf.Max(0.1f, scaleMultiplier.y));
            _weaponMountPosition = new Vector3(localPosition.x, localPosition.y, 0f);
            SetWeaponArtAlignment(aimAngleOffset, muzzle);
            _weaponMount.localScale = new Vector3(
                WeaponVisualScale * _weaponScaleMultiplier.x,
                WeaponVisualScale * _weaponScaleMultiplier.y,
                1f);
            UpdateWeaponMount();
        }

        public void SetWeaponArtAlignment(float aimAngleOffset, Vector2? muzzle)
        {
            _weaponAimAngleOffset = aimAngleOffset;
            _weaponMuzzle = muzzle ?? Vector2.right;
        }

        public void ClearEquippedWeapon()
        {
            if (_swordElapsed >= 0) { _clearAfterSwing = true; return; }
            _holdingSword = false;
            _swordWake?.Hide();
            SetWeaponMountAimLocked(false);
            if (_weaponRenderer == null)
            {
                return;
            }

            _weaponRenderer.sprite = null;
            _weaponRenderer.enabled = false;
            if (_weaponHose != null) _weaponHose.enabled = false;
        }

        public void SetWeaponAim(Vector2 direction)
        {
            if (_weaponMount == null || _weaponRenderer == null || !_weaponRenderer.enabled || direction.sqrMagnitude < 0.0001f)
            {
                return;
            }

            if (_holdingSword)
            {
                if (_swordElapsed < 0) PositionSword(Game.Core.RoundFighterRig.SwordPose.Ready, _facingDirectionX);
                return;
            }

            if (_fighter && _oneHandedWeapon) return;

            // The grip stays at its locked pivot. The art follows the aim hemisphere independently.
            var horizontal = direction.normalized.x;
            var mirrorArt = Mathf.Abs(horizontal) < 0.01f ? _weaponRenderer.flipY : horizontal < 0f;
            _weaponRenderer.flipY = mirrorArt;
            var correction = mirrorArt ? -_weaponAimAngleOffset : _weaponAimAngleOffset;
            var angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + correction;
            _weaponMount.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        public void SetActiveTurn(bool isActive)
        {
            EnsureReferences();
            if (isActive && !_hasTurn) _turnMarkUntil = Time.time + .85f;
            _hasTurn = isActive;
            if (activeIndicator != null)
            {
                activeIndicator.SetActive(!preserveSpriteColor && isActive);
            }

            if (_sortingGroup != null)
            {
                _sortingGroup.sortingOrder = isActive ? ActiveTurnSortingOrder : IdleSortingOrder;
            }
        }

        internal void SetRegenerationGlow(float remaining)
        {
            if (!_fighter || !_fighter.Body) return;
            _fighter.Body.color = Color.Lerp(Color.white, Color.green, Mathf.Clamp01(remaining * 2.5f));
        }

        public void PlayDamageExpression()
        {
            if (_fighter) _fighter.PlayDamageExpression();
        }

        private Transform _flinchingVisual;
        private Quaternion _flinchRestRotation;
        private float _flinchStarted;
        private float _flinchAngle;

        internal void PlayImpactFlinch(Vector2 incoming)
        {
            var visual = _visualRoot ? _visualRoot : bodyRenderer ? bodyRenderer.transform : null;
            if (!visual || visual == transform) return;
            if (_flinchingVisual != visual) _flinchRestRotation = visual.localRotation;
            _flinchingVisual = visual;
            _flinchStarted = Time.time;
            float side = Mathf.Abs(incoming.x) > .08f ? Mathf.Sign(incoming.x) : -_facingDirectionX;
            _flinchAngle = -side * 9f;
            UpdateImpactFlinch();
        }

        private void UpdateImpactFlinch()
        {
            if (!_flinchingVisual) return;
            float progress = Mathf.Clamp01((Time.time - _flinchStarted) / .19f);
            _flinchingVisual.localRotation = _flinchRestRotation * Quaternion.Euler(0f, 0f,
                _flinchAngle * (1f - Mathf.SmoothStep(0f, 1f, progress)));
            if (progress >= 1f) _flinchingVisual = null;
        }

        internal void ShowDamageNumber(string source, int amount, Camera camera)
        {
            float now = Time.time;
            bool continuing = _damageLabel && _damageLabel.enabled && source == _damageSource && now - _damageAt < .24f;
            _damageAmount = continuing ? _damageAmount + amount : amount;
            _damageSource = source;
            _damageAt = now;
            if (!_damageLabel)
                _damageLabel = BattleCombatText.Create(transform, "Damage Number", 44f, DamageNumberColor, 34,
                    healthLabel ? healthLabel.transform.localScale : HealthLabelScale);
            _damageLabel.text = _damageAmount.ToString("'−'0", System.Globalization.CultureInfo.InvariantCulture);
            _damageLabel.enabled = true;
            RefreshCombatLabels(camera, _combatLabelSide, _combatLabelRow);
        }

        internal float RefreshCombatLabels(Camera camera, int side, int row)
        {
            if (!healthLabel || !camera) return float.NegativeInfinity;
            _combatLabelSide = side;
            _combatLabelRow = row;

            float scale = Mathf.Max(_healthScale, camera.orthographicSize * .022f);
            Vector3 anchor = transform.TransformPoint(0f, _healthAnchorY, 0f);
            var body = _fighter ? _fighter.Body : bodyRenderer;
            if (body && body.enabled)
                anchor.y = Mathf.Max(anchor.y, body.bounds.max.y + 1.7f * scale);
            if (_helmet && _helmet.enabled)
                anchor.y = Mathf.Max(anchor.y, _helmet.bounds.max.y + 1.7f * scale);
            anchor.y += row * scale * 2.45f;

            bool marker = _hasTurn && Time.time < _turnMarkUntil;
            Vector3 focus = camera.WorldToViewportPoint(transform.position);
            bool visible = focus.z > 0f && focus.x >= 0f && focus.x <= 1f && focus.y >= 0f && focus.y <= 1f;
            healthLabel.enabled = visible && !_defeated;
            healthLabel.transform.localScale = new Vector3(scale, scale, 1f);
            healthLabel.transform.position = anchor;
            if (_poisonMark && _poisoned)
            {
                _poisonMark.enabled = healthLabel.enabled;
                var offset = (healthLabel.preferredWidth * .5f + 1.55f) * scale;
                _poisonMark.transform.position = anchor + Vector3.right * (focus.x > .91f ? -offset : offset);
                _poisonMark.transform.localScale = Vector3.one * (scale * 2.45f);
            }

            if (marker && visible)
            {
                if (!_turnChevron) _turnChevron = BattleCombatText.CreateTurnChevron(transform);
                _turnChevron.enabled = true;
                _turnChevron.transform.position = healthLabel.transform.position + Vector3.up * (2.5f * scale);
                _turnChevron.transform.localScale = Vector3.one * (scale / HealthLabelScale.x);
                _turnChevron.color = new Color(1f, 1f, 1f, Mathf.Clamp01((_turnMarkUntil - Time.time) / .22f));
            }
            else if (_turnChevron) _turnChevron.enabled = false;

            RefreshDamageLabel(camera, side, scale, anchor, visible);
            return visible ? anchor.y + (marker ? 3.6f : 2.2f) * scale : float.NegativeInfinity;
        }

        private void RefreshDamageLabel(Camera camera, int side, float scale, Vector3 anchor, bool visible)
        {
            if (!_damageLabel || !_damageLabel.enabled) return;
            float progress = (Time.time - _damageAt) / .78f;
            if (progress >= 1f)
            {
                _damageLabel.enabled = false;
                return;
            }

            var color = DamageNumberColor;
            color.a = visible ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.62f, 1f, progress)) : 0f;
            _damageLabel.color = color;
            _damageLabel.transform.localScale = new Vector3(scale, scale, 1f);
            float damageWidth = _damageLabel.preferredWidth * scale;
            float separation = (healthLabel.preferredWidth + _damageLabel.preferredWidth) * .5f;
            float lift = separation > 4.2f || _poisoned ? 3.65f : 1.95f;
            var position = anchor + new Vector3(side * scale * 4.2f,
                scale * (lift + 2.65f * Mathf.SmoothStep(0f, 1f, progress)), 0f);
            _damageLabel.transform.position = ClampDamageLabel(camera, position, damageWidth);
        }

        private static Vector3 ClampDamageLabel(Camera camera, Vector3 world, float width)
        {
            var viewport = camera.WorldToViewportPoint(world);
            float horizontalMargin = Mathf.Clamp(.025f + width / (4f * camera.orthographicSize * camera.aspect), .025f, .45f);
            viewport.x = Mathf.Clamp(viewport.x, horizontalMargin, 1f - horizontalMargin);
            viewport.y = Mathf.Clamp(viewport.y, .045f, .955f);
            return camera.ViewportToWorldPoint(viewport);
        }

        public void SetHealth(int health, int maxHealth)
        {
            EnsureReferences();
            var healthRatio = maxHealth <= 0 ? 0f : Mathf.Clamp01((float)health / maxHealth);

            if (healthLabel != null && _displayedHealth != health)
            {
                healthLabel.text = health.ToString(System.Globalization.CultureInfo.InvariantCulture);
                _displayedHealth = health;
            }

            if (bodyRenderer != null && health > 0 && !preserveSpriteColor)
            {
                bodyRenderer.color = Color.Lerp(Color.red, _baseColor, healthRatio);
            }
        }

        public void SetDefeated(bool defeated)
        {
            if (_defeated == defeated) return;
            _defeated = defeated;
            if (defeated)
            {
                ForceMoving(false);
            }
            else if (_defeatVisual)
            {
                Destroy(_defeatVisual.gameObject);
                _defeatVisual = null;
            }

            if (_visualRoot) _visualRoot.gameObject.SetActive(!defeated);
            else if (bodyRenderer) bodyRenderer.enabled = !defeated;
            if (_trackRenderer) _trackRenderer.enabled = !defeated;
            if (_weaponRenderer && defeated) _weaponRenderer.enabled = false;
        }

        internal bool DefeatPresentationBlocksResult => _defeatVisual && _defeatVisual.ShowingFirstCycle;

        internal void ShowDefeat(BattleTerrain terrain, Vector2 feet, int facing, bool ringOut, Material ink)
        {
            if (_defeatVisual) return;
            var art = _fighter ? _fighter.Body : bodyRenderer;
            _defeatVisual = new GameObject("Battle Defeat").AddComponent<BattleDefeatVisual>();
            _defeatVisual.Initialize(terrain, feet, art, _fighter ? null : _visualRoot, facing, ringOut, ink);
            SetDefeated(true);
        }

        private void OnDestroy()
        {
            if (_fallSkin) Destroy(_fallSkin);
            if (_defeatVisual) Destroy(_defeatVisual.gameObject);
        }

        private void ForceMoving(bool isMoving)
        {
            _movementSignalledThisFrame = false;
            _movementAnimationSecondsRemaining = isMoving ? MinimumMovementAnimationSeconds : 0f;
            ApplyMoving(isMoving);
        }

        private void ApplyMoving(bool isMoving)
        {
            if (_fighter) _fighter.Moving = isMoving;
            if (_hasMovingParameter && _locomotionAnimator != null)
            {
                _locomotionAnimator.SetBool(IsMovingParameter, isMoving);
            }
        }

        private static bool HasAnimatorBoolParameter(Animator animator, int parameterHash)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return false;
            }

            foreach (var parameter in animator.parameters)
            {
                if (parameter.nameHash == parameterHash && parameter.type == AnimatorControllerParameterType.Bool)
                {
                    return true;
                }
            }

            return false;
        }

        private void EnsureWeaponMount()
        {
            if (_weaponMount != null && _weaponRenderer != null)
            {
                return;
            }

            var mountObject = new GameObject("Weapon Mount");
            _weaponMount = mountObject.transform;
            _weaponMount.SetParent(transform, false);
            _weaponMount.localScale = new Vector3(
                WeaponVisualScale * _weaponScaleMultiplier.x,
                WeaponVisualScale * _weaponScaleMultiplier.y,
                1f);
            _weaponRenderer = mountObject.AddComponent<SpriteRenderer>();
            _weaponRenderer.color = Color.white;
            _weaponRenderer.enabled = false;
            UpdateWeaponMount();
        }

        private void EnsureJetTrail()
        {
            if (_jetTrailRenderer != null)
            {
                return;
            }

            var sprite = Resources.Load<Sprite>(JetTrailResourcePath);
            if (sprite == null)
            {
                return;
            }

            var trailObject = new GameObject("Jump Jet Trail");
            var trailTransform = trailObject.transform;
            trailTransform.SetParent(transform, false);
            trailTransform.localPosition = new Vector3(0f, -0.76f, 0f);
            trailTransform.localScale = new Vector3(JetTrailVisualScale, JetTrailVisualScale, 1f);
            _jetTrailRenderer = trailObject.AddComponent<SpriteRenderer>();
            _jetTrailRenderer.sprite = sprite;
            _jetTrailRenderer.sortingOrder = IdleSortingOrder - 2;
            _jetTrailRenderer.color = Color.white;
            _jetTrailRenderer.enabled = false;
        }

        private void EnsureRepairJammerStatusIcon()
        {
            if (_repairJammerStatusIconRenderer != null)
            {
                return;
            }

            if (_repairJammerStatusIconSprite == null)
            {
                _repairJammerStatusIconSprite = CreateRepairJammerStatusIconSprite();
            }

            if (_repairJammerStatusIconSprite == null)
            {
                return;
            }

            var iconObject = new GameObject("Repair Jammer Status Icon");
            var iconTransform = iconObject.transform;
            iconTransform.SetParent(transform, false);
            iconTransform.localPosition = _fighter ? new Vector3(.29f, .27f) * _fighter.Height : RepairJammerStatusIconPosition;
            iconTransform.localScale = _fighter ? Vector3.one * FighterItemScale(_repairJammerStatusIconSprite, .45f)
                : RepairJammerStatusIconScale;
            _repairJammerStatusIconRenderer = iconObject.AddComponent<SpriteRenderer>();
            _repairJammerStatusIconRenderer.sprite = _repairJammerStatusIconSprite;
            _repairJammerStatusIconRenderer.sortingOrder = 34;
            _repairJammerStatusIconRenderer.color = Color.white;
            _repairJammerStatusIconRenderer.enabled = false;
        }

        private static Sprite CreateRepairJammerStatusIconSprite()
        {
            var texture = Resources.Load<Texture2D>(RepairJammerStatusIconResourcePath);
            if (texture == null)
            {
                return null;
            }

            return Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                100f);
        }

        private void UpdateWeaponMount()
        {
            if (_weaponMount == null)
            {
                return;
            }

            var mountSide = _aimMountFacingX ?? _facingDirectionX;
            var order = _fighter || mountSide == _facingDirectionX ? NearWeaponSortingOrder : FarWeaponSortingOrder;
            if (_weaponRenderer.sortingOrder != order) _weaponRenderer.sortingOrder = order;

            if (_holdingSword)
            {
                if (_swordElapsed < 0) PositionSword(Game.Core.RoundFighterRig.SwordPose.Ready, _facingDirectionX);
                return;
            }
            if (_fighter && _oneHandedWeapon && _weaponRenderer.sprite)
            {
                _weaponMount.localRotation = Quaternion.identity;
                _weaponRenderer.flipX = _facingDirectionX < 0;
                _weaponRenderer.flipY = false;
                var sprite = _weaponRenderer.sprite;
                var grip = Game.Core.GripAnchors.OneHanded(sprite.texture.name, _weaponRenderer.flipX);
                var size = Game.Core.GripAnchors.WeaponCanvas(sprite).size;
                var offset = Vector3.Scale(new Vector3(grip.x - .5f, grip.y - .5f), size);
                var hand = transform.InverseTransformPoint(_fighter.NearHandPosition);
                var raised = sprite.texture.name.StartsWith("heal", System.StringComparison.Ordinal)
                    || sprite.texture.name.StartsWith("C4", System.StringComparison.Ordinal);
                hand.y += _fighter.Height * (raised ? .12f : .042f);
                hand.x -= _facingDirectionX * _fighter.Height * .055f;
                _weaponMount.localPosition = hand - Vector3.Scale(offset, _weaponMount.localScale);
                return;
            }
            if (_fighter) mountSide = _facingDirectionX;
            var position = _fighter ? new Vector3(.20f, -.23f) * _fighter.Height :
                _weaponMountPosition + _weaponCradleOffset;
            position.x *= mountSide;
            if (HasTracks)
            {
                var chassis = _trackRenderer.transform;
                position = chassis.localPosition + chassis.localRotation * position;
            }
            _weaponMount.localPosition = position;
        }

        private void EnsureReferences()
        {
            if (_sortingGroup == null)
            {
                _sortingGroup = GetComponent<SortingGroup>();
                if (_sortingGroup == null)
                {
                    _sortingGroup = gameObject.AddComponent<SortingGroup>();
                }

                _sortingGroup.sortingOrder = IdleSortingOrder;
            }

            if (bodyRenderer == null)
            {
                bodyRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (firePoint == null)
            {
                var firePointObject = new GameObject("Fire Point");
                firePoint = firePointObject.transform;
                firePoint.SetParent(transform);
                firePoint.localPosition = new Vector3(0.45f, 0.2f, 0f);
            }

            if (activeIndicator == null)
            {
                activeIndicator = new GameObject("Active Indicator");
                activeIndicator.transform.SetParent(transform);
                activeIndicator.transform.localPosition = new Vector3(0f, 0.72f, 0f);
                activeIndicator.transform.localScale = new Vector3(0.24f, 0.24f, 1f);

                var indicatorRenderer = activeIndicator.AddComponent<SpriteRenderer>();
                indicatorRenderer.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
                indicatorRenderer.color = Color.white;
                indicatorRenderer.sortingOrder = 30;
                activeIndicator.SetActive(false);
            }

            if (healthLabel == null)
            {
                healthLabel = BattleCombatText.Create(transform, "Health Label", 30f, _healthColor, 33, HealthLabelScale);
                healthLabel.transform.localPosition = HealthLabelPosition;
            }
        }
    }
}
