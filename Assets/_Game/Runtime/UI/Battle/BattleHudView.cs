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
    public sealed class BattleHudView : MonoBehaviour, IBattleHud
    {
        private const float SafeMargin = 24f;
        private const float TutorialCardPositionY = -24f;
        private const float TimerPositionY = -24f;
        private const float SettingsPositionY = -14f;
        private const float OpponentBarPositionY = -116f;
        private const float ArsenalPositionY = -30f;
        private const float WalkButtonSize = 202f;
        private const float AimTouchSize = WalkButtonSize * 1.15f;
        private const float JumpButtonSize = 134f;
        private const float WeaponButtonSize = 180f;
        private const float FireWeaponIconSize = 120f;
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
        private static readonly Vector2 WeaponDetailsCardSize = new(580f, 720f);
        private static readonly Vector2 WeaponDetailsFrameSize = new(560f, 720f);
        private static readonly Vector2 WeaponDetailsHitAreaSize = new(580f, 720f);
        private const string WorkshopStatIconsResource = "UI/Menu/Architect/icons";

        private static readonly Color InkSolid = new(0.055f, 0.085f, 0.13f, 0.96f);
        private static readonly Color Fire = new(0.14f, 0.78f, 0.36f, 1f);
        private static readonly Color Gold = new(1f, 0.72f, 0.18f, 1f);
        private static readonly Color Neutral = new(0.17f, 0.24f, 0.34f, 1f);
        private static readonly Color Disabled = new(0.20f, 0.23f, 0.28f, 0.42f);
        private static readonly Color TutorialHighlight = new(1f, 0.83f, 0.26f, 0.98f);
        private static readonly Color ControlVisual = new(1f, 1f, 1f, 0.4f);
        private static readonly Color FireControlVisual = new(1f, 1f, 1f, 0.68f);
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
        private Image _aimTouchCircle;
        private Sprite _jumpButtonSprite;
        private Sprite _arsenalButtonSprite;
        private Sprite _resetButtonSprite;
        private Sprite _settingsButtonSprite;
        private Sprite _weaponsCardSprite;
        private Sprite _weaponMiniCardSprite;
        private Sprite _roundedBarSprite;
        private GameObject _weaponDetailsRoot;
        private TMP_Text _weaponDetailsName;
        private TMP_Text _weaponDetailsLevel;
        private TMP_Text _weaponDetailsDescription;
        private BattleDetailsStatRow[] _weaponDetailsStats;

        private TMP_Text _statusTitleText;
        private TMP_Text _statusText;
        private TMP_Text _turnText;
        private TMP_Text _controlledSecondsText;
        private TMP_Text _controlledBombsText;
        private Image _statusPanel;
        private Image _turnPanel;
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
        private GameObject _arsenalRoot;
        private Image _arsenalWindow;
        private Transform _arsenalItemsRoot;
        private ScrollRect _arsenalScrollRect;
        private IReadOnlyList<BattleWeaponHudItem> _renderedArsenalWeapons;
        private int _renderedSelectedWeaponIndex = -1;
        private Button _fireButton;
        private Image _firePanel;
        private Image _fireIcon;
        private Button _weaponResetButton;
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
        private TMP_Text _opponentBarText;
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
            _roundedBarSprite = CreateRoundedRectSprite();
            _buttonSprite = CreateRoundedSprite(128, 28, 9);
            _circleSprite = CreateRoundedSprite(128, 62, 10);
            _fireRingSprite = CreateCircleFrameSprite(256, 7f);
            _tutorialCardSprite = LoadResourceSprite("UI/Generated/Arena/arena_panel", new Vector4(18f, 18f, 18f, 18f));
            _tutorialSkipButtonSprite = GlassUiStyle.Sprite(GlassUiStyle.Button);
            _moveButtonSprite = LoadResourceSprite(BattleResourceRoot + "btn_move", Vector4.zero);
            _jumpButtonSprite = LoadResourceSprite(BattleResourceRoot + "btn_jump", Vector4.zero);
            _arsenalButtonSprite = LoadResourceSprite(BattleResourceRoot + "arsenal", Vector4.zero);
            _resetButtonSprite = LoadResourceSprite(BattleResourceRoot + "reset_btn", Vector4.zero);
            _settingsButtonSprite = GlassUiStyle.Sprite(GlassUiStyle.RoundButton);
            _weaponsCardSprite = GlassUiStyle.Frame;
            _weaponMiniCardSprite = GlassUiStyle.Sprite(GlassUiStyle.Slot);

            EnsureEventSystem();
            BuildCanvas();
        }

        public void Render(in BattleHudState state)
        {
            _ropeControlsActive = state.RopeControlsActive;
            ApplyMovementControlLayout();
            if (_statusText == null)
            {
                return;
            }

            RenderTutorialCopy(state.Status);
            _statusPanel.gameObject.SetActive(state.ShowTutorialCard);
            _turnPanel.gameObject.SetActive(state.ShowTurnTimer);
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
            _moveLeftPanel.gameObject.SetActive(state.ShowTurnControls);
            _moveRightPanel.gameObject.SetActive(state.ShowTurnControls);
            _jumpLeftPanel.gameObject.SetActive(state.ShowTurnControls);
            _jumpRightPanel.gameObject.SetActive(state.ShowTurnControls);
            _arsenalPanel.gameObject.SetActive(state.ShowTurnControls);
            var movementEnabled = state.CanUseMovement
                && (!state.TutorialBlocksMovement
                    || tutorialTarget == "battle.jump-left"
                    || tutorialTarget == "battle.jump-right");
            SetControlState(_moveLeftButton, _moveLeftPanel, movementEnabled && AllowsControl(tutorialTarget, "battle.move-left"));
            SetControlState(_moveRightButton, _moveRightPanel, movementEnabled && AllowsControl(tutorialTarget, "battle.move-right"));
            SetControlState(_jumpLeftButton, _jumpLeftPanel, movementEnabled && AllowsControl(tutorialTarget, "battle.jump-left"));
            SetControlState(_jumpRightButton, _jumpRightPanel, movementEnabled && AllowsControl(tutorialTarget, "battle.jump-right"));

            _arsenalButton.interactable = state.CanOpenArsenal && AllowsControl(tutorialTarget, "battle.arsenal");
            _arsenalPanel.color = Color.white;
            RenderArsenal(state);

            var fireIcon = LoadWeaponSprite(state.WeaponIconId);
            _fireIcon.sprite = fireIcon;
            var fireIconScale = FireIconScale(state.WeaponIconId);
            _fireIcon.rectTransform.localScale = new Vector3(fireIconScale, fireIconScale, 1f);
            _firePanel.gameObject.SetActive(state.ShowFireButton && fireIcon != null);
            _fireButton.interactable = state.CanFire && AllowsControl(tutorialTarget, "battle.fire-button");
            _firePanel.color = FireControlVisual;
            _fireIcon.color = Color.white;

            var showWeaponReset = ShouldShowWeaponReset(state.HasSelectedWeapon, state.RopeControlsActive);
            _weaponResetButton.gameObject.SetActive(showWeaponReset);
            _weaponResetButton.interactable = showWeaponReset && state.CanOpenArsenal;
            _tutorialSkipButton.gameObject.SetActive(state.ShowTutorialSkip);

            RenderOpponentBar(state);
            RenderTutorialHighlight(state.TutorialTargetId, state.ShowTutorialCard);
            RenderResult(state);
        }

        /// <summary>
        /// Per-weapon scale inside the fire ring: bulky square-ish icons
        /// (grenade, teleport orb) read too large at the shared size.
        /// </summary>
        private static float FireIconScale(string iconId)
        {
            return iconId switch
            {
                "granata" => 0.55f,
                "teleport" => 0.55f,
                _ => 0.8f
            };
        }

        private static bool ShouldShowWeaponReset(bool hasSelectedWeapon, bool ropeControlsActive)
        {
            return hasSelectedWeapon && !ropeControlsActive;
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
                new Vector2(156f, 70f), new Vector2(0f, TimerPositionY), InkSolid, _pillSprite);
            _turnPanel.raycastTarget = false;
            var clock = CreatePanel("Turn Clock Icon", _turnPanel.transform, new Vector2(0.24f, 0.5f), new Vector2(0.24f, 0.5f),
                Vector2.one * 0.5f, new Vector2(48f, 48f), Vector2.zero, Color.white,
                LoadResourceSprite("UI/Generated/Arena/arena_clock", Vector4.zero));
            clock.type = Image.Type.Simple;
            clock.preserveAspect = true;
            clock.raycastTarget = false;
            _turnText = CreateText("Turn Seconds", _turnPanel.transform, new Vector2(0.43f, 0f), new Vector2(0.94f, 1f),
                Vector2.one * 0.5f, Vector2.zero, Vector2.zero, 43, TextAlignmentOptions.Center);
            SciFiTextStyle.Apply(_turnText, GameTextRole.Numeric, 43, TextAlignmentOptions.Center);

            // Seconds left of a copter flight or of rocket fuel, just under the turn timer.
            _controlledSecondsText = CreateText("Controlled Seconds", _turnPanel.transform, new Vector2(0.2f, -0.52f),
                new Vector2(0.8f, -0.04f), Vector2.one * 0.5f, Vector2.zero, Vector2.zero, 30, TextAlignmentOptions.Center);
            SciFiTextStyle.Apply(_controlledSecondsText, GameTextRole.Numeric, 30, TextAlignmentOptions.Center);
            _controlledSecondsText.color = ControlledCounterColor;
            _controlledSecondsText.raycastTarget = false;
            _controlledSecondsText.gameObject.SetActive(false);

            // Opponent readout, centred under the turn timer. Text only: the strip has
            // to work for any name length and no artwork exists that would frame it.
            _opponentBarText = CreateText("Opponent Bar", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(560f, 52f), new Vector2(0f, OpponentBarPositionY),
                26, TextAlignmentOptions.Center);
            _opponentBarText.enableAutoSizing = true;
            _opponentBarText.fontSizeMin = 18f;
            _opponentBarText.fontSizeMax = 26f;
            _opponentBarText.raycastTarget = false;
            _opponentBarText.gameObject.SetActive(false);

            var settingsRect = CreateRect("Settings", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(100f, 100f), new Vector2(142f, SettingsPositionY));
            var settingsImage = settingsRect.gameObject.AddComponent<Image>();
            settingsImage.sprite = _settingsButtonSprite;
            settingsImage.type = Image.Type.Simple;
            settingsImage.preserveAspect = true;
            settingsImage.color = Color.white;
            var gear = CreatePanel("Settings Icon", settingsRect, Vector2.one * .24f, Vector2.one * .76f,
                Vector2.one * .5f, Vector2.zero, Vector2.zero, Color.white, GlassUiStyle.Sprite(GlassUiStyle.SettingsIcon));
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
            var jumpBottom = MovementBottomMargin + WalkButtonSize + MovementButtonGap;
            _moveLeftButton = CreateMovementButton("Move Left", root, new Vector2(0f, 0f), new Vector2(0f, 0f),
                WalkButtonSize, new Vector2(36f + WalkButtonSize, MovementBottomMargin), _moveButtonSprite, true, null);
            _moveLeftPanel = _moveLeftButton.GetComponent<Image>();
            WireHold(_moveLeftButton.gameObject, () => MoveLeftStarted?.Invoke(), () => MoveLeftStopped?.Invoke());

            _jumpLeftButton = CreateMovementButton("Jump Left", root, new Vector2(0f, 0f), new Vector2(0f, 0f),
                JumpButtonSize, new Vector2(58f + JumpButtonSize, jumpBottom), _jumpButtonSprite, true, null);
            WireHold(_jumpLeftButton.gameObject,
                () => { if (_ropeControlsActive) RopeUpStarted?.Invoke(); else JumpLeftRequested?.Invoke(); },
                () => { if (_ropeControlsActive) RopeUpStopped?.Invoke(); else JumpReleased?.Invoke(); });
            _jumpLeftPanel = _jumpLeftButton.GetComponent<Image>();

            _moveRightButton = CreateMovementButton("Move Right", root, new Vector2(1f, 0f), new Vector2(1f, 0f),
                WalkButtonSize, new Vector2(-36f, MovementBottomMargin), _moveButtonSprite, false, null);
            _moveRightPanel = _moveRightButton.GetComponent<Image>();
            WireHold(_moveRightButton.gameObject, () => MoveRightStarted?.Invoke(), () => MoveRightStopped?.Invoke());

            _jumpRightButton = CreateMovementButton("Jump Right", root, new Vector2(1f, 0f), new Vector2(1f, 0f),
                JumpButtonSize, new Vector2(-58f, jumpBottom), _jumpButtonSprite, false, null);
            WireHold(_jumpRightButton.gameObject,
                () => { if (_ropeControlsActive) RopeDownStarted?.Invoke(); else JumpRightRequested?.Invoke(); },
                () => { if (_ropeControlsActive) RopeDownStopped?.Invoke(); else JumpReleased?.Invoke(); });
            _jumpRightPanel = _jumpRightButton.GetComponent<Image>();
        }

        private void ApplyMovementControlLayout()
        {
            if (_moveLeftButton == null || _moveRightButton == null || _jumpLeftButton == null || _jumpRightButton == null)
            {
                return;
            }

            var leftPosition = new Vector2(36f + WalkButtonSize, MovementBottomMargin);
            var leftUpperPosition = new Vector2(leftPosition.x, MovementBottomMargin + WalkButtonSize + MovementButtonGap);
            var rightPosition = new Vector2(-36f, MovementBottomMargin);

            if (!_ropeControlsActive)
            {
                ConfigureMovementControl(_moveLeftButton, _moveButtonSprite, WalkButtonSize, new Vector2(0f, 0f),
                    new Vector2(0f, 0f), leftPosition, new Vector3(-1f, 1f, 1f), 0f);
                ConfigureMovementControl(_jumpLeftButton, _jumpButtonSprite, JumpButtonSize, new Vector2(0f, 0f),
                    new Vector2(0f, 0f), new Vector2(58f + JumpButtonSize, leftUpperPosition.y), new Vector3(-1f, 1f, 1f), 0f);
                ConfigureMovementControl(_moveRightButton, _moveButtonSprite, WalkButtonSize, new Vector2(1f, 0f),
                    new Vector2(1f, 0f), rightPosition, Vector3.one, 0f);
                ConfigureMovementControl(_jumpRightButton, _jumpButtonSprite, JumpButtonSize, new Vector2(1f, 0f),
                    new Vector2(1f, 0f), new Vector2(-58f, leftUpperPosition.y), Vector3.one, 0f);
                return;
            }

            // Rope controls repurpose the same four input targets: up/down stack on
            // the left, while left/right use explicitly centred slots on the right.
            // Centre pivots avoid a mirrored left arrow inheriting the right button's
            // edge pivot and visually overlapping it on narrow phone screens.
            var ropeBottomY = MovementBottomMargin + RopeVerticalOffset;
            var ropeDownPosition = new Vector2(36f + WalkButtonSize * 0.5f, ropeBottomY);
            var ropeUpPosition = new Vector2(
                ropeDownPosition.x,
                ropeBottomY + WalkButtonSize + MovementButtonGap);
            var ropeRightPosition = new Vector2(-36f - WalkButtonSize * 0.5f, ropeBottomY);
            var ropeLeftPosition = new Vector2(
                ropeRightPosition.x - WalkButtonSize - RopeHorizontalButtonGap,
                ropeBottomY);
            ConfigureMovementControl(_jumpLeftButton, _moveButtonSprite, WalkButtonSize, new Vector2(0f, 0f),
                new Vector2(0.5f, 0.5f), ropeUpPosition, Vector3.one, 270f);
            ConfigureMovementControl(_jumpRightButton, _moveButtonSprite, WalkButtonSize, new Vector2(0f, 0f),
                new Vector2(0.5f, 0.5f), ropeDownPosition, Vector3.one, -90f);
            ConfigureMovementControl(_moveLeftButton, _moveButtonSprite, WalkButtonSize, new Vector2(1f, 0f),
                new Vector2(0.5f, 0.5f), ropeLeftPosition, new Vector3(-1f, 1f, 1f), 0f);
            ConfigureMovementControl(_moveRightButton, _moveButtonSprite, WalkButtonSize, new Vector2(1f, 0f),
                new Vector2(0.5f, 0.5f), ropeRightPosition, Vector3.one, 0f);
        }

        private static void ConfigureMovementControl(Button button, Sprite sprite, float size, Vector2 anchor,
            Vector2 pivot, Vector2 position, Vector3 scale, float rotationDegrees)
        {
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = position;
            rect.localScale = scale;
            rect.localRotation = Quaternion.Euler(0f, 0f, rotationDegrees);
            button.GetComponent<Image>().sprite = sprite;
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

            var weaponButtonCenterY = MovementBottomMargin + WalkButtonSize * 0.5f;
            var fireButtonCenterY = MovementBottomMargin + WalkButtonSize + MovementButtonGap + JumpButtonSize + 198f;
            var fireRect = CreateRect("Fire Weapon", root, new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(0.5f, 0.5f), new Vector2(WeaponButtonSize, WeaponButtonSize), new Vector2(-148f, fireButtonCenterY));
            _firePanel = fireRect.gameObject.AddComponent<Image>();
            _firePanel.sprite = _fireRingSprite;
            _firePanel.type = Image.Type.Simple;
            _firePanel.preserveAspect = true;
            _firePanel.color = FireControlVisual;
            _fireButton = _firePanel.gameObject.AddComponent<Button>();
            _fireButton.targetGraphic = _firePanel;
            _fireButton.transition = Selectable.Transition.None;
            _fireButton.onClick.AddListener(() => FireRequested?.Invoke());

            var fireIconRect = CreateRect("Selected Weapon Icon", _firePanel, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), new Vector2(FireWeaponIconSize, FireWeaponIconSize), new Vector2(0f, -10f));
            fireIconRect.localScale = new Vector3(0.8f, 0.8f, 1f);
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

            var resetRect = CreateRect("Reset Weapon", root, new Vector2(0.25f, 0f), new Vector2(0.25f, 0f),
                new Vector2(0.5f, 0.5f), new Vector2(WeaponButtonSize, WeaponButtonSize), new Vector2(0f, weaponButtonCenterY));
            var resetImage = resetRect.gameObject.AddComponent<Image>();
            resetImage.sprite = _resetButtonSprite;
            resetImage.type = Image.Type.Simple;
            resetImage.preserveAspect = true;
            resetImage.color = ControlVisual;
            _weaponResetButton = resetRect.gameObject.AddComponent<Button>();
            _weaponResetButton.targetGraphic = resetImage;
            _weaponResetButton.transition = Selectable.Transition.None;
            _weaponResetButton.onClick.AddListener(() => WeaponResetRequested?.Invoke());
            _weaponResetButton.gameObject.SetActive(false);

            var overlayRect = CreateRect("Arsenal Overlay", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            var overlay = overlayRect.gameObject.AddComponent<Image>();
            overlay.sprite = _whiteSprite;
            overlay.color = GlassUiStyle.Scrim;
            overlay.raycastTarget = true;
            _arsenalRoot = overlay.gameObject;
            var overlayButton = overlay.gameObject.AddComponent<Button>();
            overlayButton.targetGraphic = overlay;
            overlayButton.transition = Selectable.Transition.None;
            overlayButton.onClick.AddListener(() => SetArsenalVisible(false));

            _arsenalWindow = CreatePanel("Arsenal Window", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(1460f, 900f), new Vector2(0f, -22f), Color.white, _weaponsCardSprite);
            _arsenalWindow.type = Image.Type.Sliced;
            _arsenalWindow.preserveAspect = false;
            DisableGraphicEffects(_arsenalWindow);

            // Keep the weapon shelf deliberately constrained to four rows. The
            // content grows with the inventory and a swipe reveals later rows.
            var arsenalViewport = CreateRect("Arsenal Weapon Carousel Viewport", _arsenalWindow,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(1320f, 688f), new Vector2(0f, 12f));
            var viewportImage = arsenalViewport.gameObject.AddComponent<Image>();
            viewportImage.sprite = _whiteSprite;
            viewportImage.color = new Color(1f, 1f, 1f, 0.001f);
            viewportImage.raycastTarget = true;
            arsenalViewport.gameObject.AddComponent<RectMask2D>();
            _arsenalScrollRect = arsenalViewport.gameObject.AddComponent<ScrollRect>();
            _arsenalScrollRect.horizontal = false;
            _arsenalScrollRect.vertical = true;
            _arsenalScrollRect.movementType = ScrollRect.MovementType.Elastic;
            _arsenalScrollRect.inertia = true;
            _arsenalScrollRect.decelerationRate = 0.12f;
            _arsenalScrollRect.viewport = arsenalViewport;

            _arsenalItemsRoot = CreateRect("Arsenal Items", arsenalViewport, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(1320f, 688f), Vector2.zero);
            _arsenalScrollRect.content = _arsenalItemsRoot as RectTransform;
            CreateArsenalCloseButton(_arsenalWindow.transform);
            BuildWeaponDetailsCard(_arsenalRoot.transform);
            _arsenalRoot.SetActive(false);
        }

        private void ToggleArsenal()
        {
            if (_arsenalRoot != null && _arsenalButton != null && _arsenalButton.interactable)
            {
                SetArsenalVisible(!_arsenalRoot.activeSelf);
            }
        }

        private void SetArsenalVisible(bool visible)
        {
            if (_arsenalRoot == null || _arsenalRoot.activeSelf == visible)
            {
                return;
            }

            _arsenalRoot.SetActive(visible);
            if (!visible)
            {
                HideWeaponDetails();
            }
            ArsenalVisibilityChanged?.Invoke(visible);
        }

        private void BuildWeaponDetailsCard(Transform parent)
        {
            var overlayRect = CreateRect("Battle Weapon Details Overlay", parent, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var overlay = overlayRect.gameObject.AddComponent<Image>();
            overlay.sprite = _whiteSprite;
            overlay.color = GlassUiStyle.Scrim;
            overlay.raycastTarget = true;
            _weaponDetailsRoot = overlay.gameObject;

            var cardRect = CreateRect("Battle Weapon Details", overlayRect, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), WeaponDetailsCardSize, Vector2.zero);
            var frame = CreatePanel("Battle Weapon Details Frame", cardRect, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), WeaponDetailsFrameSize, Vector2.zero,
                Color.white, GlassUiStyle.Sprite(GlassUiStyle.TallPanel));
            frame.type = Image.Type.Simple;
            frame.preserveAspect = false;
            frame.raycastTarget = false;
            DisableGraphicEffects(frame);

            var overlayClick = overlayRect.gameObject.AddComponent<WeaponDetailsOverlayClickHandler>();
            overlayClick.Configure(cardRect, HideWeaponDetails);

            GlassUiStyle.AddWeaponDetailSections(cardRect);

            _weaponDetailsName = CreateText("Battle Weapon Details Name", cardRect,
                new Vector2(0.08f, 0.80f), new Vector2(0.92f, 0.89f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, 30, TextAlignmentOptions.Center);
            _weaponDetailsName.fontStyle = FontStyles.Bold;
            _weaponDetailsLevel = CreateText("Battle Weapon Details Level", cardRect,
                new Vector2(0.12f, 0.76f), new Vector2(0.88f, 0.81f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, 24, TextAlignmentOptions.Center);
            _weaponDetailsDescription = CreateText("Battle Weapon Details Description", cardRect,
                new Vector2(.17f, .60f), new Vector2(.83f, .735f), new Vector2(0.5f, 1f),
                Vector2.zero, Vector2.zero, 20, TextAlignmentOptions.TopLeft);
            _weaponDetailsDescription.textWrappingMode = TextWrappingModes.Normal;
            _weaponDetailsDescription.overflowMode = TextOverflowModes.Truncate;
            _weaponDetailsStats = new[]
            {
                CreateBattleDetailsStatRow(cardRect, "Battle Weapon Details Damage", "architect.detail.statDamage", 0.45f, 0),
                CreateBattleDetailsStatRow(cardRect, "Battle Weapon Details Accuracy", "architect.detail.statAccuracy", 0.36f, 1),
                CreateBattleDetailsStatRow(cardRect, "Battle Weapon Details Ammo", "architect.detail.statAmmo", 0.27f, 2),
                CreateBattleDetailsStatRow(cardRect, "Battle Weapon Details Radius", "architect.detail.statRadius", 0.18f, 3)
            };
            _weaponDetailsRoot.SetActive(false);
        }

        private BattleDetailsStatRow CreateBattleDetailsStatRow(
            Component parent,
            string name,
            string labelKey,
            float normalizedY,
            int iconIndex)
        {
            var iconPositionX = iconIndex switch
            {
                1 => 105f,
                2 => 94f,
                3 => 103f,
                _ => 98f
            };
            var row = CreateRect(name, parent, new Vector2(0.08f, normalizedY),
                new Vector2(0.92f, normalizedY + 0.065f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var icon = CreatePanel($"{name} Icon", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(70f, 70f), new Vector2(iconPositionX, 0f), Color.white,
                LoadBattleStatIcon(iconIndex));
            icon.type = Image.Type.Simple;
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            var labelText = CreateText($"{name} Label", row, new Vector2(0.10f, 0f), new Vector2(0.10f, 1f),
                new Vector2(0f, 0.5f), new Vector2(220f, 0f), new Vector2(90f, 0f), 20,
                TextAlignmentOptions.MidlineLeft);
            labelText.text = GameText.Localized(labelKey, string.Empty);

            var outer = CreatePanel($"{name} Bar Outer", row, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(160f, 17f), new Vector2(10f, 0f),
                new Color32(0x12, 0x2F, 0x49, 0xFF), _roundedBarSprite);
            outer.type = Image.Type.Sliced;
            outer.fillCenter = true;
            outer.raycastTarget = false;
            var bar = CreatePanel($"{name} Bar", row, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(156f, 13f), new Vector2(10f, 0f),
                new Color32(0x09, 0x34, 0x5D, 0xFF), _roundedBarSprite);
            bar.type = Image.Type.Sliced;
            bar.fillCenter = true;
            bar.raycastTarget = false;
            var fill = CreatePanel($"{name} Bar Fill", row, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(0f, 13f), new Vector2(-68f, 0f),
                new Color32(0x29, 0xD8, 0xFF, 0xFF), _roundedBarSprite);
            fill.type = Image.Type.Sliced;
            fill.fillCenter = true;
            fill.gameObject.SetActive(false);
            fill.raycastTarget = false;
            var value = CreateText($"{name} Value", row, new Vector2(0.72f, 0f), new Vector2(0.90f, 1f),
                new Vector2(1f, 0.5f), Vector2.zero, new Vector2(-40f, 0f), 25,
                TextAlignmentOptions.MidlineRight);
            return new BattleDetailsStatRow
            {
                Row = row,
                Icon = icon,
                Label = labelText,
                Outer = outer,
                Bar = bar,
                Fill = fill,
                Value = value
            };
        }

        private void ShowWeaponDetails(BattleWeaponHudItem item)
        {
            if (_weaponDetailsRoot == null)
            {
                return;
            }

            _weaponDetailsName.text = item.Label;
            _weaponDetailsLevel.text = GameText.LevelLabel() + " " + Mathf.Max(1, item.Level);
            _weaponDetailsDescription.text = item.Description;
            _weaponDetailsStats[0].Label.text = GameText.Localized(
                item.CoreStatLabelKey, string.Empty);
            var values = new[] { item.DamageValue, item.AccuracyValue, item.AmmoValue, item.RadiusValue };
            var maxValues = new[]
            {
                item.CoreStatLabelKey == "architect.detail.statDuration"
                    ? 6f : Mathf.Max(1f, item.DamageValue * 1.5f),
                100f,
                item.HasLimitedAmmo ? Mathf.Max(1f, item.AmmoValue + 6f) : 1f,
                Mathf.Max(0.1f, item.RadiusValue * 1.5f)
            };
            for (var index = 0; index < _weaponDetailsStats.Length; index++)
            {
                var stat = _weaponDetailsStats[index];
                var value = values[index];
                var fillAmount = item.HasLimitedAmmo || index != 2
                    ? Mathf.Clamp01(value / maxValues[index])
                    : 1f;
                stat.Value.text = FormatBattleDetailsValue(value);
                Canvas.ForceUpdateCanvases();
                var rowWidth = Mathf.Max(1f, stat.Row.rect.width);
                var barRight = rowWidth * 0.19f + 10f;
                var labelLeft = rowWidth * (stat.Label.rectTransform.anchorMin.x - 0.5f)
                    + stat.Label.rectTransform.anchoredPosition.x;
                var barLeft = labelLeft + stat.Label.preferredWidth + 8f;
                barLeft = Mathf.Min(barLeft, barRight - 40f);
                var barWidth = Mathf.Max(40f, barRight - barLeft);
                var barCenter = (barLeft + barRight) * 0.5f;
                stat.Outer.rectTransform.anchoredPosition = new Vector2(barCenter, 0f);
                stat.Outer.rectTransform.sizeDelta = new Vector2(barWidth + 4f, 17f);
                stat.Bar.rectTransform.anchoredPosition = new Vector2(barCenter, 0f);
                stat.Bar.rectTransform.sizeDelta = new Vector2(barWidth, 13f);
                stat.Fill.rectTransform.anchoredPosition = new Vector2(barLeft, 0f);
                stat.Fill.rectTransform.sizeDelta = new Vector2(barWidth * fillAmount, 13f);
                stat.Fill.gameObject.SetActive(fillAmount > 0f);
            }

            _weaponDetailsRoot.transform.SetAsLastSibling();
            _weaponDetailsRoot.SetActive(true);
        }

        private void HideWeaponDetails()
        {
            _weaponDetailsRoot?.SetActive(false);
        }

        private Sprite LoadBattleStatIcon(int iconIndex)
        {
            var texture = Resources.Load<Texture2D>("UI/Menu/Architect/icons");
            if (texture == null || texture.width < 2 || texture.height < 2)
            {
                return _whiteSprite;
            }

            iconIndex = Mathf.Clamp(iconIndex, 0, 3);
            var cellSize = Mathf.Min(texture.width, texture.height) / 2f;
            var column = iconIndex % 2;
            var rowFromTop = iconIndex / 2;
            return Sprite.Create(texture,
                new Rect(column * cellSize, texture.height - (rowFromTop + 1) * cellSize, cellSize, cellSize),
                new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateRoundedRectSprite(float radius = 8f)
        {
            const int width = 64;
            const int height = 32;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color32[width * height];
            var center = new Vector2((width - 1) * 0.5f, (height - 1) * 0.5f);
            var halfSize = new Vector2(width * 0.5f - 1f, height * 0.5f - 1f);

            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var local = new Vector2(Mathf.Abs(x - center.x), Mathf.Abs(y - center.y));
                    var corner = local - (halfSize - Vector2.one * radius);
                    var outside = new Vector2(Mathf.Max(corner.x, 0f), Mathf.Max(corner.y, 0f)).magnitude;
                    var inside = Mathf.Min(Mathf.Max(corner.x, corner.y), 0f);
                    var signedDistance = outside + inside - radius;
                    var alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.5f - signedDistance) * 255f);
                    pixels[y * width + x] = new Color32(255, 255, 255, alpha);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            texture.name = "Battle Weapon Details Rounded Bar";
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f,
                0, SpriteMeshType.FullRect, new Vector4(radius + 1f, radius + 1f, radius + 1f, radius + 1f));
        }

        private static string FormatBattleDetailsValue(float value)
        {
            return value < 0f ? "∞" : Mathf.Abs(value - Mathf.Round(value)) < 0.01f
                ? Mathf.RoundToInt(value).ToString()
                : value.ToString("0.0");
        }

        private void CreateArsenalCloseButton(Transform parent)
        {
            var rect = CreateRect("Close Arsenal", parent, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(132f, 132f), new Vector2(-168f, -132f));
            var hitArea = rect.gameObject.AddComponent<Image>();
            hitArea.sprite = _whiteSprite;
            hitArea.color = new Color(1f, 1f, 1f, 0f);
            hitArea.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = hitArea;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => SetArsenalVisible(false));

            var label = CreateText("Close Arsenal Label", rect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, 87, TextAlignmentOptions.Center);
            GlassUiStyle.ApplyClose(hitArea, label);
        }

        private void RenderArsenal(in BattleHudState state)
        {
            if (_arsenalRoot == null)
            {
                return;
            }

            if (!state.CanOpenArsenal)
            {
                SetArsenalVisible(false);
            }

            if (ReferenceEquals(_renderedArsenalWeapons, state.ArsenalWeapons)
                && _renderedSelectedWeaponIndex == state.SelectedWeaponIndex)
            {
                return;
            }

            _renderedArsenalWeapons = state.ArsenalWeapons;
            _renderedSelectedWeaponIndex = state.SelectedWeaponIndex;
            for (var index = _arsenalItemsRoot.childCount - 1; index >= 0; index--)
            {
                Destroy(_arsenalItemsRoot.GetChild(index).gameObject);
            }

            var realCount = state.ArsenalWeapons.Count;
            if (realCount == 0)
            {
                return;
            }

            var count = realCount;
            const int columns = 7;
            const float cardSize = 162f;
            const float cardScaleX = 1f;
            const float cardScaleY = 1f;
            const float visualCardWidth = cardSize * cardScaleX;
            const float visualCardHeight = cardSize * cardScaleY;
            const float columnGap = 23f;
            const float rowGap = 12f;
            var totalWidth = columns * visualCardWidth + (columns - 1) * columnGap;
            const float visibleHeight = 4f * visualCardHeight + 3f * rowGap;
            var rowCount = Mathf.CeilToInt(count / (float)columns);
            var totalHeight = rowCount * visualCardHeight + Mathf.Max(0, rowCount - 1) * rowGap;
            var contentRect = _arsenalItemsRoot as RectTransform;
            if (contentRect != null)
            {
                contentRect.sizeDelta = new Vector2(1320f, Mathf.Max(visibleHeight, totalHeight));
                contentRect.anchoredPosition = Vector2.zero;
            }
            if (_arsenalScrollRect != null)
            {
                _arsenalScrollRect.verticalNormalizedPosition = 1f;
            }
            var startX = -totalWidth * 0.5f + visualCardWidth * 0.5f;
            // Item anchors are centred inside a top-pivoted content rect. Start
            // at the content's top edge rather than its centre, otherwise the
            // first row is rendered at the bottom of the carousel.
            var startY = contentRect.sizeDelta.y * 0.5f - visualCardHeight * 0.5f;
            for (var index = 0; index < count; index++)
            {
                var item = state.ArsenalWeapons[index];
                var row = index / columns;
                var column = index % columns;
                var position = new Vector2(startX + column * (visualCardWidth + columnGap), startY - row * (visualCardHeight + rowGap));
                var slot = CreatePanel($"Weapon {item.Index + 1}", _arsenalItemsRoot, new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(cardSize, cardSize),
                    position, item.IsUsable ? Color.white : new Color(1f, 1f, 1f, 0.48f), _weaponMiniCardSprite);
                slot.type = Image.Type.Simple;
                slot.preserveAspect = true;
                slot.rectTransform.localScale = new Vector3(cardScaleX, cardScaleY, 1f);
                DisableGraphicEffects(slot);

                var button = slot.gameObject.AddComponent<Button>();
                button.targetGraphic = slot;
                button.interactable = item.IsUsable;
                button.colors = CreateButtonColors(Color.white);
                var weaponIndex = item.Index;
                var detailsHold = slot.gameObject.AddComponent<WeaponDetailsLongPressRelay>();
                detailsHold.Configure(
                    () => ShowWeaponDetails(item),
                    null);
                button.onClick.AddListener(() =>
                {
                    if (detailsHold.ConsumeClick())
                    {
                        return;
                    }

                    SetArsenalVisible(false);
                    WeaponSelected?.Invoke(weaponIndex);
                });

                var icon = CreatePanel("Weapon Icon", slot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f), new Vector2(156f, 156f), new Vector2(0f, 0f), item.IsUsable ? Color.white : new Color(1f, 1f, 1f, 0.42f),
                    LoadWeaponSprite(item.IconId));
                icon.type = Image.Type.Simple;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                DisableGraphicEffects(icon);

                var badgeText = CreateText("Ammo Count", slot.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(0.5f, 0.5f), new Vector2(74f, 48f), new Vector2(-45f, -24f), 26, TextAlignmentOptions.Center);
                badgeText.text = item.HasLimitedAmmo ? Mathf.Max(0, item.AmmoRemaining).ToString() : "\u221E";
                badgeText.fontStyle = FontStyles.Bold;
                badgeText.color = item.IsUsable ? Color.white : new Color(1f, 1f, 1f, 0.56f);
                badgeText.raycastTarget = false;
            }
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

        private void RenderOpponentBar(in BattleHudState state)
        {
            if (_opponentBarText == null)
            {
                return;
            }

            _opponentBarText.gameObject.SetActive(state.ShowOpponentBar);
            if (!state.ShowOpponentBar)
            {
                return;
            }

            _opponentBarText.text = state.ShowOpponentRank
                ? GameText.OpponentBarRanked(state.OpponentName, state.OpponentWeaponLabel, state.OpponentWeaponRank)
                : GameText.OpponentBar(state.OpponentName, state.OpponentWeaponLabel);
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
            ApplyHighlight(_moveLeftPanel, tutorialTargetId == "battle.move-left", ControlVisual, pulse);
            ApplyHighlight(_moveRightPanel, tutorialTargetId == "battle.move-right", ControlVisual, pulse);
            ApplyHighlight(_jumpLeftPanel, tutorialTargetId == "battle.jump-left", ControlVisual, pulse);
            ApplyHighlight(_jumpRightPanel, tutorialTargetId == "battle.jump-right", ControlVisual, pulse);
            ApplyHighlight(_arsenalPanel, tutorialTargetId == "battle.arsenal", Color.white, pulse);
            ApplyHighlight(_firePanel, tutorialTargetId == "battle.fire-button", FireControlVisual, pulse);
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

        private static void SetControlState(Button button, Image panel, bool enabled)
        {
            if (button != null)
            {
                button.interactable = enabled;
            }

            if (panel != null)
            {
                panel.color = ControlVisual;
            }
        }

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

        private Button CreateMovementButton(string name, Component parent, Vector2 anchor, Vector2 pivot, float size,
            Vector2 anchoredPosition, Sprite sprite, bool mirrorHorizontally, Action onClick)
        {
            var image = CreatePanel(name, parent, anchor, anchor, pivot, new Vector2(size, size), anchoredPosition, ControlVisual, sprite ?? _circleSprite);
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.rectTransform.localScale = mirrorHorizontally ? new Vector3(-1f, 1f, 1f) : Vector3.one;

            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.colors = CreateMovementButtonColors();
            if (onClick != null)
            {
                button.onClick.AddListener(() => onClick());
            }

            return button;
        }

        private static void WireHold(GameObject target, Action onStart, Action onStop)
        {
            var relay = target.GetComponent<HoldInputRelay>() ?? target.AddComponent<HoldInputRelay>();
            relay.Configure(onStart, onStop);
        }

        private sealed class BattleDetailsStatRow
        {
            public RectTransform Row;
            public Image Icon;
            public TMP_Text Label;
            public Image Outer;
            public Image Bar;
            public Image Fill;
            public TMP_Text Value;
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
                pressedColor = Color.white,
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
