using System;
using System.Collections.Generic;
using Game.Core.Battle;
using Game.Core.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Game.UI.Battle
{
    public sealed partial class BattleHudView : MonoBehaviour, IBattleHud
    {
        private const float SafeMargin = 24f;
        private const float TutorialCardPositionY = -24f;
        private const float TimerPositionY = -24f;
        private const float SettingsPositionY = -14f;
        private const string PearlArt = GlassUiStyle.PearlCatalogArt;
        private static readonly Color PearlInk = new Color32(16, 41, 81, 255);
        private const float ArsenalPositionY = -30f;
        private const float WalkButtonSize = 202f;
        private const float AimTouchSize = WalkButtonSize * 1.15f;
        private const float JumpButtonSize = 134f;
        private const float WeaponButtonSize = 270f;
        private const float ArsenalButtonSize = 264f;
        private const float MovementBottomMargin = 34f;
        private const float MovementButtonGap = 24f;
        private const float RopeHorizontalButtonGap = 52f;
        private const float RopeVerticalOffset = 80f;
        private const string BattleResourceRoot = "UI/Battle/";
        private const string WeaponResourceRoot = "UI/Weapons/";
        private const string VictoryCardResource = "UI/Menu/BattleResult/victory_card";
        private const string DefeatCardResource = "UI/Menu/BattleResult/defeat_card";
        private const string CheckmarkResource = "UI/Menu/Rewards/Icons/check";
        private const string ResultButtonResource = "UI/Generated/MainMenu/Satin/map-button-base";
        private static readonly Vector2 ResultCardSize = new(800f, 875f);
        private static readonly Vector2 ResultButtonSize = new(250f, 60f);

        private static readonly Color Fire = new(0.14f, 0.78f, 0.36f, 1f);
        private static readonly Color Gold = new(1f, 0.72f, 0.18f, 1f);
        private static readonly Color Neutral = new(0.17f, 0.24f, 0.34f, 1f);
        private static readonly Color Disabled = new(0.20f, 0.23f, 0.28f, 0.42f);
        private static readonly Color TutorialHighlight = new(1f, 0.83f, 0.26f, 0.98f);
        private static readonly Color ControlVisual = new(1f, 1f, 1f, 0.4f);
        private static readonly Color ControlledCounterColor = new(0.45f, 0.92f, 1f, 1f);

        private readonly Dictionary<string, Sprite> _weaponSprites = new(StringComparer.Ordinal);
        private readonly Dictionary<RectTransform, Vector3> _tutorialBaseScales = new();
        private Sprite _whiteSprite;
        private Sprite _panelSprite;
        private Sprite _pillSprite;
        private Sprite _buttonSprite;
        private Sprite _circleSprite;
        private Sprite _fireRingSprite;
        private Sprite _tutorialCardSprite;
        private Sprite _tutorialSkipButtonSprite;
        private Sprite _moveButtonSprite;
        private Sprite _movementBase;
        private Sprite _fireBase;
        private Sprite _straightArrow;
        private Sprite _forwardJumpArrow;
        private Sprite _backJumpArrow;
        private int _movementFacingDirection;
        private bool _movementLayoutIsRope;
        private Image _aimTouchCircle;
        private Sprite _arsenalButtonSprite;

        private TMP_Text _statusTitleText;
        private TMP_Text _statusText;
        private TMP_Text _turnText;
        private TMP_Text _controlledSecondsText;
        private TMP_Text _controlledBombsText;
        private Image _statusPanel;
        private Image _turnPanel;
        private WindIndicator _windIndicator;
        private GameObject _settingsControl;
        private Button _moveLeftButton;
        private Button _moveRightButton;
        private Button _jumpLeftButton;
        private Button _jumpRightButton;
        private Image _moveLeftPanel;
        private Image _moveRightPanel;
        private Image _jumpLeftPanel;
        private Image _jumpRightPanel;
        private Button _arsenalButton;
        private Image _arsenalPanel;
        private Button _fireButton;
        private Image _firePanel;
        private Image _fireIcon;
        private Button _tutorialSkipButton;
        private GameObject _tutorialOverlayRoot;
        private Image _tutorialDimOverlay;
        private readonly List<Canvas> _tutorialCanvases = new();
        private Canvas _statusTutorialCanvas;
        private Canvas _turnTutorialCanvas;
        private Canvas _moveLeftTutorialCanvas;
        private Canvas _moveRightTutorialCanvas;
        private Canvas _jumpLeftTutorialCanvas;
        private Canvas _jumpRightTutorialCanvas;
        private Canvas _arsenalTutorialCanvas;
        private Canvas _arsenalOverlayTutorialCanvas;
        private Canvas _fireTutorialCanvas;
        private bool _ropeControlsActive;
        private GameObject _resultRoot;
        private Image _resultPanel;
        private TMP_Text _resultTitleText;
        private Sprite _victoryCard;
        private Sprite _defeatCard;
        private TMP_Text _resultSubtitleText;
        private Button _resultMenuButton;
        private Button _resultRetryButton;
        private TMP_Text _resultRetryLabel;
        private TMP_Text _resultMissionText;
        private TMP_Text _resultRewardText;
        private Image _resultMissionMark;
        private TMP_Text _resultMissionCross;

        public event Action FireRequested;
        public event Action<int> WeaponSelected;
        public event Action<bool> ArsenalVisibilityChanged;
        public event Action WeaponResetRequested;
        public event Action SettingsRequested;
        public event Action MoveLeftStarted;
        public event Action MoveLeftStopped;
        public event Action MoveRightStarted;
        public event Action MoveRightStopped;
        public event Action JumpReleased;
        public event Action JumpLeftRequested;
        public event Action JumpRightRequested;
        public event Action RopeUpStarted;
        public event Action RopeUpStopped;
        public event Action RopeDownStarted;
        public event Action RopeDownStopped;
        public event Action RestartRequested;
        public event Action ContinueRequested;
        public event Action MenuRequested;
        public event Action TutorialSkipRequested;

        private void Awake()
        {
            _whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            _panelSprite = CreateRoundedSprite(128, 30, 8);
            _pillSprite = CreateRoundedSprite(128, 42, 9);
            _buttonSprite = CreateRoundedSprite(128, 28, 9);
            _circleSprite = CreateRoundedSprite(128, 62, 10);
            _fireRingSprite = CreateCircleFrameSprite(256, 7f);
            _tutorialCardSprite = LoadResourceSprite("UI/Generated/Arena/arena_panel", new Vector4(18f, 18f, 18f, 18f));
            _tutorialSkipButtonSprite = GlassUiStyle.Sprite(GlassUiStyle.Button);
            _moveButtonSprite = LoadResourceSprite(BattleResourceRoot + "btn_move", Vector4.zero);
            _movementBase = LoadResourceSprite(PearlArt + "pearl-button", Vector4.zero);
            _fireBase = LoadResourceSprite(PearlArt + "fire-button", Vector4.zero);
            _straightArrow = LoadResourceSprite(PearlArt + "straight", Vector4.zero);
            _forwardJumpArrow = LoadResourceSprite(PearlArt + "jump-forward", Vector4.zero);
            _backJumpArrow = LoadResourceSprite(PearlArt + "jump-back", Vector4.zero);
            _arsenalButtonSprite = LoadResourceSprite(BattleResourceRoot + "arsenal", Vector4.zero);

            EnsureEventSystem();
            BuildCanvas();
        }

        public void Render(in BattleHudState state)
        {
            _ropeControlsActive = state.RopeControlsActive;
            if (_movementLayoutIsRope != _ropeControlsActive || _movementFacingDirection != state.MoveFacingDirection)
            {
                _movementFacingDirection = state.MoveFacingDirection;
                ApplyMovementControlLayout();
            }
            if (_statusText == null)
            {
                return;
            }

            RenderArsenal(state);
            var arsenalOpen = _arsenalRoot.activeSelf;
            var showMovement = state.ShowTurnControls && !arsenalOpen;
            RenderTutorialCopy(state.Status);
            _statusPanel.gameObject.SetActive(state.ShowTutorialCard);
            _turnPanel.gameObject.SetActive(state.ShowTurnTimer && !arsenalOpen);
            if (state.WindLevel.HasValue && _windIndicator == null)
            {
                var panel = CreatePanel("Wind Indicator", _turnPanel.transform.parent, new Vector2(.5f, 1f),
                    new Vector2(.5f, 1f), new Vector2(1f, 1f), new Vector2(158f, 70f),
                    new Vector2(-80f, TimerPositionY), Color.white, _turnPanel.sprite);
                panel.pixelsPerUnitMultiplier = _turnPanel.pixelsPerUnitMultiplier;
                panel.raycastTarget = false;
                var meter = CreateRect("Wind Meter", panel, Vector2.zero, Vector2.one,
                    Vector2.one * .5f, Vector2.zero, Vector2.zero);
                _windIndicator = meter.gameObject.AddComponent<WindIndicator>();
                _windIndicator.raycastTarget = false;
            }
            if (_windIndicator != null)
            {
                _windIndicator.transform.parent.gameObject.SetActive(state.WindLevel.HasValue
                    && state.ShowTurnTimer && !arsenalOpen && !state.ShowResult);
                _windIndicator.SetLevel(state.WindLevel.GetValueOrDefault());
            }
            _turnText.text = state.TurnSecondsRemaining > 0f
                ? Mathf.CeilToInt(state.TurnSecondsRemaining).ToString()
                : "--";
            _controlledSecondsText.gameObject.SetActive(state.ShowControlledSeconds && state.ShowTurnTimer);
            if (state.ShowControlledSeconds)
            {
                _controlledSecondsText.text = Mathf.CeilToInt(state.ControlledSecondsRemaining).ToString();
            }

            _controlledBombsText.gameObject.SetActive(state.ShowControlledBombs);
            if (state.ShowControlledBombs)
            {
                _controlledBombsText.text = state.ControlledBombsRemaining.ToString();
            }
            var tutorialTarget = state.TutorialTargetId;
            _moveLeftPanel.gameObject.SetActive(showMovement);
            _moveRightPanel.gameObject.SetActive(showMovement);
            _jumpLeftPanel.gameObject.SetActive(showMovement);
            _jumpRightPanel.gameObject.SetActive(showMovement);
            _arsenalPanel.gameObject.SetActive(state.ShowTurnControls);
            var movementEnabled = state.CanUseMovement
                && (!state.TutorialBlocksMovement
                    || tutorialTarget == "battle.jump-left"
                    || tutorialTarget == "battle.jump-right");
            SetControlState(_moveLeftButton, movementEnabled && AllowsControl(tutorialTarget, "battle.move-left"));
            SetControlState(_moveRightButton, movementEnabled && AllowsControl(tutorialTarget, "battle.move-right"));
            SetControlState(_jumpLeftButton, movementEnabled && AllowsControl(tutorialTarget, "battle.jump-left"));
            SetControlState(_jumpRightButton, movementEnabled && AllowsControl(tutorialTarget, "battle.jump-right"));

            _arsenalButton.interactable = state.CanOpenArsenal && AllowsControl(tutorialTarget, "battle.arsenal");
            _arsenalPanel.color = Color.white;

            var fireIcon = LoadArsenalIcon(state.WeaponIconId ?? string.Empty);
            FrameFireIcon(fireIcon);
            _firePanel.gameObject.SetActive(state.ShowFireButton && fireIcon != null && !arsenalOpen);
            _fireButton.interactable = state.CanFire && AllowsControl(tutorialTarget, "battle.fire-button");
            _fireIcon.color = Color.white;

            _tutorialSkipButton.gameObject.SetActive(state.ShowTutorialSkip);

            RenderTutorialHighlight(state.TutorialTargetId, state.ShowTutorialCard);
            RenderResult(state);
        }

        private void FrameFireIcon(Sprite sprite)
        {
            if (_fireIcon.sprite == sprite) return;
            _fireIcon.sprite = sprite;
            if (sprite == null) return;

            // Fill the round face with the visible art. Diagonal allowance keeps square corners clear of the rim.
            var size = sprite.rect.size;
            float fittedDiameter = Mathf.Lerp(Mathf.Max(size.x, size.y), size.magnitude, .55f);
            _fireIcon.rectTransform.sizeDelta = size * (WeaponButtonSize * .84f / fittedDiameter);
        }

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null)
            {
                return;
            }

            var eventSystem = new GameObject("Battle EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<InputSystemUIInputModule>();
        }

        private void BuildCanvas()
        {
            var canvasObject = new GameObject("Battle HUD Canvas");
            canvasObject.transform.SetParent(transform, false);

            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasObject.AddComponent<GraphicRaycaster>();

            var root = canvasObject.transform;
            BuildAimTouchCircle(root);
            BuildTopLayer(root);
            BuildMovementControls(root);
            BuildWeaponControls(root);
            BuildTutorialOverlay(root);
            BuildResultOverlay(root);
        }

        private void BuildAimTouchCircle(Transform root)
        {
            var center = new Vector2(0.5f, 0.5f);
            var rect = CreateRect("Aim Touch Circle", root, center, center, center, Vector2.one * AimTouchSize, Vector2.zero);
            _aimTouchCircle = rect.gameObject.AddComponent<Image>();
            _aimTouchCircle.sprite = _fireRingSprite;
            if (_moveButtonSprite != null)
            {
                // The center slice contains the arrow. Keep the eight outer slices at their original proportions.
                var source = _moveButtonSprite;
                var border = Mathf.Round(source.rect.width * 0.275f);
                _aimTouchCircle.sprite = Sprite.Create(source.texture, source.rect, center, source.pixelsPerUnit,
                    0, SpriteMeshType.FullRect, Vector4.one * border);
                _aimTouchCircle.type = Image.Type.Sliced;
                _aimTouchCircle.fillCenter = false;
                _aimTouchCircle.pixelsPerUnitMultiplier = source.rect.width / AimTouchSize;
            }
            _aimTouchCircle.color = ControlVisual;
            _aimTouchCircle.raycastTarget = false;
            _aimTouchCircle.enabled = false;
        }

        public void SetAimTouchPosition(Vector2? screenPosition)
        {
            if (_aimTouchCircle == null) return;
            _aimTouchCircle.enabled = screenPosition.HasValue;
            if (!screenPosition.HasValue) return;

            var rect = _aimTouchCircle.rectTransform;
            var canvas = _aimTouchCircle.canvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)rect.parent,
                    screenPosition.Value, camera, out var local))
                rect.anchoredPosition = local;
        }

        private void BuildTopLayer(Transform root)
        {
            _statusPanel = CreatePanel("Tutorial Card", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(478f, 236f), new Vector2(SafeMargin, TutorialCardPositionY), Color.white, _tutorialCardSprite);
            var accent = CreatePanel("Tutorial Accent", _statusPanel.transform, new Vector2(0.056f, 0.74f), new Vector2(0.066f, 0.89f),
                Vector2.one * 0.5f, Vector2.zero, Vector2.zero, ControlledCounterColor, _whiteSprite);
            accent.raycastTarget = false;
            DisableGraphicEffects(accent);
            _statusTitleText = CreateText("Tutorial Title", _statusPanel.transform, new Vector2(0.095f, 0.73f), new Vector2(0.93f, 0.90f),
                Vector2.one * 0.5f, Vector2.zero, Vector2.zero, 32, TextAlignmentOptions.MidlineLeft);
            SciFiTextStyle.Apply(_statusTitleText, GameTextRole.DisplayTitle, 32, TextAlignmentOptions.MidlineLeft);
            _statusTitleText.enableAutoSizing = true;
            _statusTitleText.fontSizeMin = 23f;
            _statusTitleText.fontSizeMax = 32f;
            _statusText = CreateText("Tutorial Description", _statusPanel.transform, new Vector2(0.095f, 0.30f), new Vector2(0.93f, 0.70f),
                Vector2.one * 0.5f, Vector2.zero, Vector2.zero, 26, TextAlignmentOptions.TopLeft);
            _statusText.textWrappingMode = TextWrappingModes.Normal;
            _statusText.enableAutoSizing = true;
            _statusText.fontSizeMin = 21f;
            _statusText.fontSizeMax = 26f;

            _turnPanel = CreatePanel("Turn Timer", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(132f, 70f), new Vector2(0f, TimerPositionY), Color.white,
                LoadResourceSprite("UI/Generated/TopBar/level", new Vector4(112f, 0f, 112f, 0f)));
            _turnPanel.pixelsPerUnitMultiplier = 219f / 70f;
            _turnPanel.raycastTarget = false;
            var hourglass = CreatePanel("Turn Hourglass Icon", _turnPanel.transform, new Vector2(.28f, .5f), new Vector2(.28f, .5f),
                Vector2.one * .5f, Vector2.one * 45f, Vector2.zero, Color.white,
                LoadResourceSprite(PearlArt + "hourglass", Vector4.zero));
            hourglass.type = Image.Type.Simple;
            hourglass.preserveAspect = true;
            hourglass.raycastTarget = false;
            DisableGraphicEffects(hourglass);
            _turnText = CreateText("Turn Seconds", _turnPanel.transform, new Vector2(.46f, .06f), new Vector2(.89f, .98f),
                Vector2.one * .5f, Vector2.zero, Vector2.zero, 40, TextAlignmentOptions.Center);
            SciFiTextStyle.Apply(_turnText, GameTextRole.Numeric, 40, TextAlignmentOptions.Center);
            _turnText.color = PearlInk;
            DisableGraphicEffects(_turnText);

            // Seconds left of a copter flight or of rocket fuel, just under the turn timer.
            _controlledSecondsText = CreateText("Controlled Seconds", _turnPanel.transform, new Vector2(0.2f, -0.52f),
                new Vector2(0.8f, -0.04f), Vector2.one * 0.5f, Vector2.zero, Vector2.zero, 30, TextAlignmentOptions.Center);
            SciFiTextStyle.Apply(_controlledSecondsText, GameTextRole.Numeric, 30, TextAlignmentOptions.Center);
            _controlledSecondsText.color = ControlledCounterColor;
            _controlledSecondsText.raycastTarget = false;
            _controlledSecondsText.gameObject.SetActive(false);

            var settingsRect = CreateRect("Settings", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(100f, 100f), new Vector2(122f, SettingsPositionY));
            _settingsControl = settingsRect.gameObject;
            var settingsImage = settingsRect.gameObject.AddComponent<Image>();
            settingsImage.sprite = GlassUiStyle.Sprite("UI/Generated/MainMenu/Satin/settings-base");
            settingsImage.type = Image.Type.Simple;
            settingsImage.preserveAspect = true;
            settingsImage.color = Color.white;
            var gear = CreatePanel("Settings Icon", settingsRect, Vector2.one * .24f, Vector2.one * .76f,
                Vector2.one * .5f, Vector2.zero, Vector2.zero, PearlInk, GlassUiStyle.Sprite(GlassUiStyle.SettingsIcon));
            gear.type = Image.Type.Simple;
            gear.preserveAspect = true;
            gear.raycastTarget = false;
            var settingsButton = settingsRect.gameObject.AddComponent<Button>();
            settingsButton.targetGraphic = settingsImage;
            settingsButton.colors = CreateButtonColors(Color.white);
            settingsButton.onClick.AddListener(() => SettingsRequested?.Invoke());

            var skipImage = CreatePanel("Tutorial Skip", _statusPanel.transform,
                new Vector2(0.09f, 0f), new Vector2(0.09f, 0f), new Vector2(0f, 0.5f),
                new Vector2(286f, 54f), new Vector2(0f, 43f), Color.white, _tutorialSkipButtonSprite);
            skipImage.type = Image.Type.Simple;
            skipImage.preserveAspect = false;
            _tutorialSkipButton = skipImage.gameObject.AddComponent<Button>();
            _tutorialSkipButton.targetGraphic = skipImage;
            _tutorialSkipButton.transition = Selectable.Transition.ColorTint;
            _tutorialSkipButton.colors = CreateButtonColors(Color.white);
            _tutorialSkipButton.onClick.AddListener(() => TutorialSkipRequested?.Invoke());
            var skipLabel = CreateText("Tutorial Skip Label", skipImage.transform, Vector2.zero, Vector2.one,
                Vector2.one * 0.5f, new Vector2(-28f, -8f), Vector2.zero, 22, TextAlignmentOptions.Center);
            skipLabel.text = GameText.SkipTutorial();
            skipLabel.fontStyle = FontStyles.Bold;
            skipLabel.enableAutoSizing = true;
            skipLabel.fontSizeMin = 15f;
            skipLabel.fontSizeMax = 22f;
            _tutorialSkipButton.gameObject.SetActive(false);
        }

        private void BuildTutorialOverlay(Transform root)
        {
            var overlay = CreatePanel("Tutorial Dimming Overlay", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.62f), _whiteSprite);
            overlay.type = Image.Type.Simple;
            overlay.raycastTarget = false;
            _tutorialOverlayRoot = overlay.gameObject;
            _tutorialDimOverlay = overlay;
            _tutorialOverlayRoot.SetActive(false);

            _statusTutorialCanvas = RegisterTutorialCanvas(_statusPanel);
            _turnTutorialCanvas = RegisterTutorialCanvas(_turnPanel);
            _moveLeftTutorialCanvas = RegisterTutorialCanvas(_moveLeftPanel);
            _moveRightTutorialCanvas = RegisterTutorialCanvas(_moveRightPanel);
            _jumpLeftTutorialCanvas = RegisterTutorialCanvas(_jumpLeftPanel);
            _jumpRightTutorialCanvas = RegisterTutorialCanvas(_jumpRightPanel);
            _arsenalTutorialCanvas = RegisterTutorialCanvas(_arsenalPanel);
            _arsenalOverlayTutorialCanvas = RegisterTutorialCanvas(_arsenalRoot.GetComponent<Image>());
            _fireTutorialCanvas = RegisterTutorialCanvas(_firePanel);
        }

        private void BuildMovementControls(Transform root)
        {
            _moveLeftButton = CreateMovementButton("Move Left", root);
            _moveLeftPanel = _moveLeftButton.GetComponent<Image>();
            WireHold(_moveLeftButton.gameObject, () => MoveLeftStarted?.Invoke(), () => MoveLeftStopped?.Invoke());

            _jumpLeftButton = CreateMovementButton("Jump Left", root);
            _jumpLeftPanel = _jumpLeftButton.GetComponent<Image>();
            WireHold(_jumpLeftButton.gameObject,
                () => { if (_ropeControlsActive) RopeUpStarted?.Invoke(); else JumpLeftRequested?.Invoke(); },
                () => { if (_ropeControlsActive) RopeUpStopped?.Invoke(); else JumpReleased?.Invoke(); });

            _moveRightButton = CreateMovementButton("Move Right", root);
            _moveRightPanel = _moveRightButton.GetComponent<Image>();
            WireHold(_moveRightButton.gameObject, () => MoveRightStarted?.Invoke(), () => MoveRightStopped?.Invoke());

            _jumpRightButton = CreateMovementButton("Jump Right", root);
            _jumpRightPanel = _jumpRightButton.GetComponent<Image>();
            WireHold(_jumpRightButton.gameObject,
                () => { if (_ropeControlsActive) RopeDownStarted?.Invoke(); else JumpRightRequested?.Invoke(); },
                () => { if (_ropeControlsActive) RopeDownStopped?.Invoke(); else JumpReleased?.Invoke(); });

            _movementFacingDirection = 1;
            ApplyMovementControlLayout();
        }

        private void ApplyMovementControlLayout()
        {
            _movementLayoutIsRope = _ropeControlsActive;
            var left = Vector2.zero;
            var right = Vector2.right;
            if (!_ropeControlsActive)
            {
                var jumpBottom = MovementBottomMargin + WalkButtonSize + MovementButtonGap;
                var facingRight = _movementFacingDirection >= 0;
                ConfigureMovementControl(_moveLeftButton, _straightArrow, WalkButtonSize, left,
                    new Vector2(36f + WalkButtonSize * .5f, MovementBottomMargin + WalkButtonSize * .5f), 180f);
                ConfigureMovementControl(_moveRightButton, _straightArrow, WalkButtonSize, right,
                    new Vector2(-36f - WalkButtonSize * .5f, MovementBottomMargin + WalkButtonSize * .5f), 0f);
                ConfigureMovementControl(_jumpLeftButton, facingRight ? _backJumpArrow : _forwardJumpArrow, JumpButtonSize, left,
                    new Vector2(58f + JumpButtonSize * .5f, jumpBottom + JumpButtonSize * .5f), 0f, !facingRight);
                ConfigureMovementControl(_jumpRightButton, facingRight ? _forwardJumpArrow : _backJumpArrow, JumpButtonSize, right,
                    new Vector2(-58f - JumpButtonSize * .5f, jumpBottom + JumpButtonSize * .5f), 0f, !facingRight);
                return;
            }

            // While controlling a device, the four inputs still use the same layout and bindings.
            var ropeBottomY = MovementBottomMargin + RopeVerticalOffset;
            var ropeDown = new Vector2(36f + WalkButtonSize * .5f, ropeBottomY);
            var ropeUp = ropeDown + Vector2.up * (WalkButtonSize + MovementButtonGap);
            var ropeRight = new Vector2(-36f - WalkButtonSize * .5f, ropeBottomY);
            var ropeLeft = ropeRight - Vector2.right * (WalkButtonSize + RopeHorizontalButtonGap);
            ConfigureMovementControl(_jumpLeftButton, _straightArrow, WalkButtonSize, left, ropeUp, 90f);
            ConfigureMovementControl(_jumpRightButton, _straightArrow, WalkButtonSize, left, ropeDown, -90f);
            ConfigureMovementControl(_moveLeftButton, _straightArrow, WalkButtonSize, right, ropeLeft, 180f);
            ConfigureMovementControl(_moveRightButton, _straightArrow, WalkButtonSize, right, ropeRight, 0f);
        }

        private static void ConfigureMovementControl(Button button, Sprite sprite, float size, Vector2 anchor,
            Vector2 position, float rotation, bool mirror = false)
        {
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = position;

            var glyph = rect.GetChild(0).GetComponent<Image>();
            glyph.sprite = sprite;
            glyph.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotation);
            glyph.rectTransform.localScale = new Vector3(mirror ? -1f : 1f, 1f, 1f);
        }

        private void BuildWeaponControls(Transform root)
        {
            _arsenalPanel = CreatePanel("Arsenal", root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(ArsenalButtonSize, ArsenalButtonSize), new Vector2(-24f, ArsenalPositionY), Color.white, _arsenalButtonSprite);
            _arsenalPanel.type = Image.Type.Simple;
            _arsenalPanel.preserveAspect = true;
            DisableGraphicEffects(_arsenalPanel);
            _arsenalButton = _arsenalPanel.gameObject.AddComponent<Button>();
            _arsenalButton.targetGraphic = _arsenalPanel;
            _arsenalButton.transition = Selectable.Transition.None;
            _arsenalButton.onClick.AddListener(ToggleArsenal);

            var fireButtonCenterY = MovementBottomMargin + WalkButtonSize + MovementButtonGap + JumpButtonSize + 198f;
            var fireRect = CreateRect("Fire Weapon", root, new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(0.5f, 0.5f), new Vector2(WeaponButtonSize, WeaponButtonSize), new Vector2(-160f, fireButtonCenterY));
            _firePanel = fireRect.gameObject.AddComponent<Image>();
            _firePanel.sprite = _fireBase ?? _fireRingSprite;
            _firePanel.type = Image.Type.Simple;
            _firePanel.preserveAspect = true;
            _firePanel.color = Color.white;
            _fireButton = _firePanel.gameObject.AddComponent<Button>();
            _fireButton.targetGraphic = _firePanel;
            _fireButton.colors = CreateMovementButtonColors();
            _fireButton.onClick.AddListener(() => FireRequested?.Invoke());

            var fireIconRect = CreateRect("Selected Weapon Icon", _firePanel, Vector2.one * .5f, Vector2.one * .5f,
                Vector2.one * .5f, Vector2.zero, Vector2.zero);
            _fireIcon = fireIconRect.gameObject.AddComponent<Image>();
            _fireIcon.type = Image.Type.Simple;
            _fireIcon.preserveAspect = true;
            _fireIcon.color = Color.white;
            _fireIcon.raycastTarget = false;

            // Bombs left in the player's copter, as a number on the fire button.
            _controlledBombsText = CreateText("Controlled Bombs", _firePanel.transform, new Vector2(0.62f, 0.62f),
                new Vector2(1.02f, 1.02f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, 34, TextAlignmentOptions.Center);
            SciFiTextStyle.Apply(_controlledBombsText, GameTextRole.Numeric, 34, TextAlignmentOptions.Center);
            _controlledBombsText.color = ControlledCounterColor;
            _controlledBombsText.raycastTarget = false;
            _controlledBombsText.gameObject.SetActive(false);
            _firePanel.gameObject.SetActive(false);

            BuildArsenal(root);
        }

        private void BuildResultOverlay(Transform root)
        {
            var blocker = CreatePanel("Result Overlay", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, GlassUiStyle.Scrim, _whiteSprite);
            blocker.raycastTarget = true;
            _resultRoot = blocker.gameObject;

            _victoryCard = GlassUiStyle.Sprite(VictoryCardResource);
            _defeatCard = GlassUiStyle.Sprite(DefeatCardResource);
            _resultPanel = CreatePanel("Result Panel", blocker.transform, Vector2.one * .5f, Vector2.one * .5f,
                Vector2.one * .5f, ResultCardSize, Vector2.zero, Color.white, _victoryCard);
            _resultPanel.type = Image.Type.Simple;
            DisableGraphicEffects(_resultPanel);
            _resultPanel.raycastTarget = true;

            // Normalized positions follow the plaque and row separators in the card art.
            _resultTitleText = CreateResultText("Result Title", .24f, .76f, .507f, 57f, 44, 24);
            SciFiTextStyle.Apply(_resultTitleText, GameTextRole.DisplayTitle, 44, TextAlignmentOptions.Center);
            _resultSubtitleText = CreateResultText("Result Subtitle", .13f, .87f, .413f, 56f, 25, 18);
            _resultMissionText = CreateResultText("Result Mission", .20f, .87f, .338f, 56f, 25, 18,
                TextAlignmentOptions.MidlineLeft);
            _resultRewardText = CreateResultText("Result Reward", .13f, .87f, .262f, 58f, 25, 17);

            var markAnchor = new Vector2(.161f, .338f);
            var markSize = new Vector2(38f, 38f);
            _resultMissionMark = CreatePanel("Result Mission Mark", _resultPanel.transform, markAnchor,
                markAnchor, Vector2.one * .5f, markSize, Vector2.zero, Color.white, GlassUiStyle.Sprite(CheckmarkResource));
            _resultMissionMark.preserveAspect = true;
            _resultMissionMark.raycastTarget = false;

            _resultMissionCross = CreateText("Result Mission Cross", _resultPanel.transform, markAnchor,
                markAnchor, Vector2.one * .5f, markSize, Vector2.zero, 32, TextAlignmentOptions.Center);
            _resultMissionCross.text = "×";
            _resultMissionCross.color = SciFiTextStyle.WarningText;
            _resultMissionCross.raycastTarget = false;

            _resultMenuButton = CreateResultButton("Result Menu", _resultPanel.transform, ResultButtonResource,
                new Vector2(0f, 93f), GameText.Menu, () => MenuRequested?.Invoke());
            _resultRetryButton = CreateResultButton("Result Retry", _resultPanel.transform, ResultButtonResource,
                new Vector2(140f, 93f), GameText.Restart, () => RestartRequested?.Invoke());
            _resultRetryLabel = _resultRetryButton.GetComponentInChildren<TMP_Text>();

            _resultRoot.SetActive(false);
        }

        private TMP_Text CreateResultText(string name, float left, float right, float heightAnchor, float height,
            int fontSize, int minimumSize, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var text = CreateText(name, _resultPanel.transform, new Vector2(left, heightAnchor),
                new Vector2(right, heightAnchor), Vector2.one * .5f, new Vector2(0f, height), Vector2.zero, fontSize, alignment);
            text.enableAutoSizing = true;
            text.fontSizeMin = minimumSize;
            text.fontSizeMax = fontSize;
            text.raycastTarget = false;
            return text;
        }

        private void RenderResult(in BattleHudState state)
        {
            if (_resultRoot == null)
            {
                return;
            }

            _resultRoot.SetActive(state.ShowResult);
            if (!state.ShowResult)
            {
                return;
            }

            _resultPanel.sprite = state.ResultPlayerWon ? _victoryCard : _defeatCard;
            _resultTitleText.text = state.ResultTitle;
            _resultSubtitleText.text = state.ResultSubtitle;
            _resultRetryButton.gameObject.SetActive(state.CanRetryResult);
            _resultRetryLabel.text = state.RetryLabel;
            var menuImage = (Image)_resultMenuButton.targetGraphic;
            menuImage.rectTransform.anchoredPosition = new Vector2(state.CanRetryResult ? -140f : 0f, 93f);
            menuImage.color = state.CanRetryResult ? GlassUiStyle.Secondary : Color.white;

            // The mission only counts when the battle itself was won, so a cleared
            // objective in a lost battle still shows as outstanding.
            _resultMissionText.text = state.ResultMissionTitle;
            _resultMissionText.gameObject.SetActive(!string.IsNullOrWhiteSpace(state.ResultMissionTitle));
            _resultMissionText.color = state.ResultMissionCleared
                ? SciFiTextStyle.SuccessText
                : SciFiTextStyle.WarningText;
            var hasMission = !string.IsNullOrWhiteSpace(state.ResultMissionTitle);
            _resultMissionMark.gameObject.SetActive(hasMission && state.ResultMissionCleared);
            _resultMissionCross.gameObject.SetActive(hasMission && !state.ResultMissionCleared);

            var hasReward = !string.IsNullOrWhiteSpace(state.ResultReward);
            _resultRewardText.text = state.ResultReward;
            _resultRewardText.gameObject.SetActive(hasReward);
            _resultRewardText.color = SciFiTextStyle.GoldText;

        }

        private void RenderTutorialHighlight(string tutorialTargetId, bool showTutorialCard)
        {
            var pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.2f);
            var spotlightActive = !string.IsNullOrWhiteSpace(tutorialTargetId) && showTutorialCard;
            // Tutorial guidance uses a light pulse on the target controls. The
            // battle scene remains fully visible so the player can understand
            // the arena and the unit's position while learning.
            _tutorialOverlayRoot.SetActive(false);
            _tutorialDimOverlay.raycastTarget = false;

            ApplyHighlight(_statusPanel, false, Color.white, pulse);
            ApplyHighlight(_moveLeftPanel, tutorialTargetId == "battle.move-left", ControlTint(_moveLeftButton), pulse);
            ApplyHighlight(_moveRightPanel, tutorialTargetId == "battle.move-right", ControlTint(_moveRightButton), pulse);
            ApplyHighlight(_jumpLeftPanel, tutorialTargetId == "battle.jump-left", ControlTint(_jumpLeftButton), pulse);
            ApplyHighlight(_jumpRightPanel, tutorialTargetId == "battle.jump-right", ControlTint(_jumpRightButton), pulse);
            ApplyHighlight(_arsenalPanel, tutorialTargetId == "battle.arsenal", Color.white, pulse);
            ApplyHighlight(_firePanel, tutorialTargetId == "battle.fire-button", ControlTint(_fireButton), pulse);
            // The result card is real artwork now, so it must keep its own colours - the
            // old ink tint turned it into a dark silhouette of itself every frame.
            ApplyHighlight(_resultPanel, tutorialTargetId == "battle.result", Color.white, pulse);

            SetTutorialLayer(_statusTutorialCanvas, spotlightActive && showTutorialCard, 122);
            SetTutorialLayer(_turnTutorialCanvas, spotlightActive && tutorialTargetId == "battle.turn-label", 123);
            SetTutorialLayer(_moveLeftTutorialCanvas, spotlightActive && tutorialTargetId == "battle.move-left", 123);
            SetTutorialLayer(_moveRightTutorialCanvas, spotlightActive && tutorialTargetId == "battle.move-right", 123);
            SetTutorialLayer(_jumpLeftTutorialCanvas, spotlightActive && tutorialTargetId == "battle.jump-left", 123);
            SetTutorialLayer(_jumpRightTutorialCanvas, spotlightActive && tutorialTargetId == "battle.jump-right", 123);
            SetTutorialLayer(_arsenalTutorialCanvas, spotlightActive && tutorialTargetId == "battle.arsenal", 123);
            SetTutorialLayer(_arsenalOverlayTutorialCanvas, spotlightActive && tutorialTargetId == "battle.arsenal" && _arsenalRoot.activeSelf, 124);
            SetTutorialLayer(_fireTutorialCanvas, spotlightActive && tutorialTargetId == "battle.fire-button", 123);

            if (spotlightActive)
            {
                // All controls share the same screen-space canvas. Raising the
                // target sibling keeps it above the dimmer and preserves the
                // original Button/GraphicRaycaster setup.
                if (showTutorialCard)
                {
                    _statusPanel.transform.SetAsLastSibling();
                }

                GetTutorialTargetPanel(tutorialTargetId)?.transform.SetAsLastSibling();
            }

            // The open arsenal is a modal interaction and must remain above the
            // tutorial card even when the current tutorial target is elsewhere.
            if (_arsenalRoot.activeSelf)
            {
                _arsenalRoot.transform.SetAsLastSibling();
            }
        }

        private void RenderTutorialCopy(string copy)
        {
            copy ??= string.Empty;
            var separatorIndex = copy.IndexOf('\n');
            var hasTitle = separatorIndex >= 0;
            _statusTitleText.gameObject.SetActive(hasTitle);
            _statusTitleText.text = hasTitle ? copy[..separatorIndex].Trim() : string.Empty;
            _statusText.rectTransform.anchorMax = new Vector2(0.93f, hasTitle ? 0.70f : 0.88f);
            _statusText.text = hasTitle ? copy[(separatorIndex + 1)..].Trim() : copy;
        }

        private Canvas RegisterTutorialCanvas(Image panel)
        {
            // Panels already belong to the HUD Canvas. Adding nested Canvas
            // components here breaks Unity's UI hierarchy on some versions.
            return null;
        }

        private Image GetTutorialTargetPanel(string tutorialTargetId)
        {
            return tutorialTargetId switch
            {
                "battle.turn-label" => _turnPanel,
                "battle.move-left" => _moveLeftPanel,
                "battle.move-right" => _moveRightPanel,
                "battle.jump-left" => _jumpLeftPanel,
                "battle.jump-right" => _jumpRightPanel,
                "battle.arsenal" => _arsenalRoot.activeSelf ? _arsenalRoot.GetComponent<Image>() : _arsenalPanel,
                "battle.fire-button" => _firePanel,
                _ => null
            };
        }

        private static void SetTutorialLayer(Canvas canvas, bool elevated, int sortingOrder)
        {
            if (canvas == null)
            {
                return;
            }

            canvas.overrideSorting = elevated;
            if (elevated)
            {
                canvas.sortingOrder = sortingOrder;
            }
        }

        private static bool AllowsControl(string tutorialTargetId, string controlId)
        {
            return string.IsNullOrWhiteSpace(tutorialTargetId) || tutorialTargetId == controlId;
        }

        private static void SetControlState(Button button, bool enabled) => button.interactable = enabled;

        private static Color ControlTint(Button button) =>
            button.interactable ? Color.white : new Color(1f, 1f, 1f, .58f);

        private Sprite LoadWeaponSprite(string iconId)
        {
            iconId ??= string.Empty;
            if (!_weaponSprites.TryGetValue(iconId, out var sprite))
            {
                sprite = LoadResourceSprite(WeaponResourceRoot + iconId, Vector4.zero);
                _weaponSprites[iconId] = sprite;
            }

            return sprite;
        }

        private Button CreateMovementButton(string name, Component parent)
        {
            var center = Vector2.one * .5f;
            var image = CreatePanel(name, parent, Vector2.zero, Vector2.zero, center,
                Vector2.zero, Vector2.zero, Color.white, _movementBase ?? _circleSprite);
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            DisableGraphicEffects(image);
            var glyph = CreatePanel("Arrow", image, Vector2.one * .06f, Vector2.one * .94f, center,
                Vector2.zero, Vector2.zero, Color.white, _straightArrow);
            glyph.type = Image.Type.Simple;
            glyph.preserveAspect = true;
            glyph.raycastTarget = false;
            DisableGraphicEffects(glyph);

            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.colors = CreateMovementButtonColors();
            return button;
        }

        private static void WireHold(GameObject target, Action onStart, Action onStop)
        {
            var relay = target.GetComponent<HoldInputRelay>() ?? target.AddComponent<HoldInputRelay>();
            relay.Configure(onStart, onStop);
        }

        private sealed class WeaponDetailsOverlayClickHandler : MonoBehaviour, IPointerClickHandler
        {
            private RectTransform _card;
            private Action _onOutsideClick;

            public void Configure(RectTransform card, Action onOutsideClick)
            {
                _card = card;
                _onOutsideClick = onOutsideClick;
            }

            public void OnPointerClick(PointerEventData eventData)
            {
                if (_card == null || !RectTransformUtility.RectangleContainsScreenPoint(
                        _card, eventData.position, eventData.pressEventCamera))
                {
                    _onOutsideClick?.Invoke();
                }
            }
        }

        private sealed class WeaponDetailsLongPressRelay : MonoBehaviour,
            IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
        {
            private const float LongPressSeconds = 0.45f;
            private Action _onLongPress;
            private Action _onRelease;
            private Coroutine _longPressRoutine;
            private bool _longPressed;
            private bool _suppressClick;

            public void Configure(Action onLongPress, Action onRelease)
            {
                _onLongPress = onLongPress;
                _onRelease = onRelease;
            }

            public void OnPointerDown(PointerEventData eventData)
            {
                StopLongPress();
                _longPressed = false;
                _suppressClick = false;
                _longPressRoutine = StartCoroutine(WaitForLongPress());
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                if (_longPressed)
                {
                    _suppressClick = true;
                }

                StopLongPress();
                if (!_longPressed)
                {
                    _onRelease?.Invoke();
                }
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                if (_longPressed)
                {
                    _suppressClick = true;
                }

                StopLongPress();
                if (!_longPressed)
                {
                    _onRelease?.Invoke();
                }
            }

            public bool ConsumeClick()
            {
                var suppress = _suppressClick;
                _suppressClick = false;
                return suppress;
            }

            private System.Collections.IEnumerator WaitForLongPress()
            {
                yield return new WaitForSecondsRealtime(LongPressSeconds);
                _longPressRoutine = null;
                _longPressed = true;
                _onLongPress?.Invoke();
            }

            private void StopLongPress()
            {
                if (_longPressRoutine != null)
                {
                    StopCoroutine(_longPressRoutine);
                    _longPressRoutine = null;
                }
            }
        }

        private sealed class HoldInputRelay : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
        {
            private Action _onStart;
            private Action _onStop;

            public void Configure(Action onStart, Action onStop)
            {
                _onStart = onStart;
                _onStop = onStop;
            }

            public void OnPointerDown(PointerEventData eventData) => _onStart?.Invoke();
            public void OnPointerUp(PointerEventData eventData) => _onStop?.Invoke();
            public void OnPointerExit(PointerEventData eventData) => _onStop?.Invoke();
        }

        private Sprite LoadResourceSprite(string path, Vector4 border)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            if (path.StartsWith(PearlArt, StringComparison.Ordinal))
                return GlassUiStyle.Sprite(path, border);

            var texture = Resources.Load<Texture2D>(path);
            return texture == null
                ? null
                : Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        private static bool TargetsStatus(string tutorialTargetId)
        {
            return tutorialTargetId == "battle.status"
                || tutorialTargetId == "battle.turn-label"
                || tutorialTargetId == "battle.impact";
        }

        private void ApplyHighlight(Image image, bool highlighted, Color baseColor, float pulse)
        {
            if (image == null)
            {
                return;
            }

            var rectTransform = image.rectTransform;
            if (!_tutorialBaseScales.TryGetValue(rectTransform, out var baseScale))
            {
                baseScale = rectTransform.localScale;
                _tutorialBaseScales[rectTransform] = baseScale;
            }

            image.color = highlighted ? Color.Lerp(baseColor, TutorialHighlight, pulse) : baseColor;
            rectTransform.localScale = highlighted
                ? baseScale * (1f + 0.10f * pulse)
                : baseScale;
        }

        private Button CreateGameButton(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 size,
            Vector2 anchoredPosition, Color color, string icon, int iconSize, string label, int labelSize, Action onClick,
            Vector2? pivotOverride = null)
        {
            var pivot = pivotOverride ?? new Vector2(anchorMin.x, anchorMin.y);
            var image = CreatePanel(name, parent, anchorMin, anchorMax, pivot, size, anchoredPosition, color, size.x <= 132f ? _circleSprite : _buttonSprite);
            AddOuterStroke(image.gameObject, Color.Lerp(color, Color.white, 0.28f), new Vector2(1.4f, -1.4f));
            AddTopSheen(image.transform, 0.18f);

            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = CreateButtonColors(color);
            button.onClick.AddListener(() => onClick?.Invoke());

            var iconText = CreateText($"{name} Icon", image.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(0f, labelSize > 0 ? 9f : 0f), iconSize, TextAlignmentOptions.Center);
            iconText.text = icon;
            iconText.fontStyle = FontStyles.Bold;

            if (labelSize > 0)
            {
                var labelText = CreateText($"{name} Label", image.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0f),
                    new Vector2(-22f, 28f), new Vector2(0f, 10f), labelSize, TextAlignmentOptions.Bottom);
                labelText.text = label;
                labelText.fontStyle = FontStyles.Bold;
            }

            return button;
        }

        private Image CreateGlassPanel(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 sizeDelta, Vector2 anchoredPosition, Color color, Color accent)
        {
            var panel = CreatePanel(name, parent, anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition, color, _panelSprite);
            AddOuterStroke(panel.gameObject, accent, new Vector2(1.3f, -1.3f));
            AddTopSheen(panel.transform, 0.22f);
            return panel;
        }

        /// <summary>
        /// Result-card button: plain artwork plus a centred label, deliberately not the
        /// icon-and-caption <see cref="CreateGameButton"/> style used by in-battle controls.
        /// </summary>
        private Button CreateResultButton(string name, Component parent, string resourceName,
            Vector2 anchoredPosition, string label, Action onClick)
        {
            var image = CreatePanel(name, parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                ResultButtonSize, anchoredPosition, Color.white, GlassUiStyle.Sprite(resourceName));
            image.type = Image.Type.Simple;
            DisableGraphicEffects(image);
            image.raycastTarget = true;

            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = CreateButtonColors(Color.white);
            button.onClick.AddListener(() => onClick?.Invoke());

            var labelText = CreateText($"{name} Label", image.transform, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, 32, TextAlignmentOptions.Center);
            labelText.text = label;
            SciFiTextStyle.Apply(labelText, GameTextRole.Button, 29, TextAlignmentOptions.Center);
            labelText.enableAutoSizing = true;
            labelText.fontSizeMin = 18f;
            labelText.fontSizeMax = 29f;
            labelText.raycastTarget = false;
            return button;
        }

        private Image CreatePanel(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 sizeDelta, Vector2 anchoredPosition, Color color, Sprite sprite)
        {
            var rect = CreateRect(name, parent, anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite ?? _panelSprite ?? _whiteSprite;
            image.type = Image.Type.Sliced;
            image.color = color;

            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
            shadow.effectDistance = new Vector2(0f, -4f);
            return image;
        }

        private static void DisableGraphicEffects(Graphic graphic)
        {
            foreach (var effect in graphic.GetComponents<Shadow>())
            {
                effect.enabled = false;
            }
        }

        private TMP_Text CreateText(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 sizeDelta, Vector2 anchoredPosition, int fontSize, TextAlignmentOptions alignment)
        {
            var rect = CreateRect(name, parent, anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            var role = fontSize >= 42 ? GameTextRole.ScreenTitle : GameTextRole.Body;
            SciFiTextStyle.Apply(text, role, fontSize, alignment);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Truncate;

            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = SciFiTextStyle.ShadowText;
            shadow.effectDistance = new Vector2(1.6f, -1.8f);
            return text;
        }

        private void AddTopSheen(Transform parent, float alpha)
        {
            var sheen = CreatePanel("Top Sheen", parent, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-30f, 12f), new Vector2(0f, -8f), new Color(1f, 1f, 1f, alpha), _pillSprite);
            sheen.raycastTarget = false;
        }

        private void AddOuterStroke(GameObject target, Color color, Vector2 distance)
        {
            var outline = target.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = distance;
        }

        private void AddRibbon(Transform parent, Color color)
        {
            var ribbon = CreatePanel("Result Ribbon", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(460f, 54f), new Vector2(0f, -18f), color, _pillSprite);
            ribbon.raycastTarget = false;
            AddOuterStroke(ribbon.gameObject, new Color(1f, 0.78f, 0.42f, 0.58f), new Vector2(1.4f, -1.4f));
        }

        private static Sprite CreateRoundedSprite(int size, int radius, int border)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;

            var pixels = new Color32[size * size];
            var edge = size - 1;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = Mathf.Max(Mathf.Max(radius - x, x - (edge - radius)), 0);
                    var dy = Mathf.Max(Mathf.Max(radius - y, y - (edge - radius)), 0);
                    var distance = Mathf.Sqrt(dx * dx + dy * dy);
                    var alpha = Mathf.Clamp01(radius + 0.5f - distance);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.one * border);
        }

        private static Sprite CreateCircleFrameSprite(int size, float thickness)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Battle Fire Ring",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color32[size * size];
            var center = (size - 1) * 0.5f;
            var outerRadius = center - 1f;
            var innerRadius = outerRadius - Mathf.Max(1f, thickness);
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var distance = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    var outerAlpha = Mathf.Clamp01(outerRadius + 0.5f - distance);
                    var innerAlpha = Mathf.Clamp01(distance - innerRadius + 0.5f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, outerAlpha * innerAlpha);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            var sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect);
            sprite.name = "Battle Fire Ring";
            return sprite;
        }

        private static ColorBlock CreateButtonColors(Color baseColor)
        {
            return new ColorBlock
            {
                normalColor = baseColor,
                highlightedColor = Color.Lerp(baseColor, Color.white, 0.18f),
                pressedColor = Color.Lerp(baseColor, Color.black, 0.24f),
                selectedColor = Color.Lerp(baseColor, Color.white, 0.10f),
                disabledColor = Disabled,
                colorMultiplier = 1f,
                fadeDuration = 0.075f
            };
        }

        private static ColorBlock CreateMovementButtonColors()
        {
            return new ColorBlock
            {
                normalColor = Color.white,
                highlightedColor = Color.white,
                pressedColor = new Color(.82f, .86f, .92f, 1f),
                selectedColor = Color.white,
                disabledColor = Color.white,
                colorMultiplier = 1f,
                fadeDuration = 0.075f
            };
        }

        private static RectTransform CreateRect(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 sizeDelta, Vector2 anchoredPosition)
        {
            var rectObject = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)rectObject.transform;
            rect.SetParent(parent.transform, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.sizeDelta = sizeDelta;
            rect.anchoredPosition = anchoredPosition;
            return rect;
        }
    }

    public sealed class BattleHudViewFactory : IBattleHudFactory
    {
        public IBattleHud Create(Transform parent)
        {
            var hudObject = new GameObject("Battle HUD");
            hudObject.transform.SetParent(parent, false);
            return hudObject.AddComponent<BattleHudView>();
        }
    }
}
