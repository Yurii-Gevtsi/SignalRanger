using System;
using Game.Core;
using Game.Core.Localization;
using System.Collections.Generic;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Game.App
{
    /// <summary>
    /// Modal settings screen built on demand from the menu. Adjusts music/SFX
    /// volume through <see cref="Game.Audio.IAudioService"/> and persists to save.
    /// </summary>
    public sealed class SettingsScreenController : MonoBehaviour
    {
        private const string FlagResourceRoot = "UI/Flags/CircleFlags/";
        private const string ConsoleArt = "UI/Generated/SettingsConsole/";
        private static readonly Color OverlayColor = new(.01f, .027f, .058f, .62f);
        private static readonly Color ConfirmationOverlayColor = new(.01f, .027f, .058f, .72f);
        private static readonly Color Seal = new Color32(94, 173, 225, 103);
        private static readonly Color TextInk = new Color32(222, 239, 255, 255);
        private static readonly Color SignalInk = new Color32(111, 255, 230, 255);
        private static readonly Color NeutralTint = new Color32(186, 210, 235, 255);
        private static readonly Color ActionTint = Color.white;
        private static readonly Color ActiveTint = new Color32(120, 255, 237, 255);
        private static readonly Color WarningTint = new Color32(255, 212, 168, 255);
        private static readonly Color ResetTint = new Color32(255, 140, 133, 255);
        private static Sprite _actionPlate;

        private Sprite _whiteSprite;
        private Action _onClosed;
        private Action _onRestart;
        private Action _onMenu;
        private Action _onLanguageSelected;
        private GameObject _resetConfirmationRoot;
        private GameObject _languageOptionsRoot;
        private GameObject _canvasObject;
        private ResourceInfoPopupController _resourceInfoPopup;
        private bool _isLanguagePickerOnly;
        private bool _workshopStyle;

        private float _music;
        private float _sfx;
        private bool _adminMode;
        private bool _vibrationEnabled;
        private Button _musicToggle;
        private Button _soundsToggle;
        private Button _vibrationToggle;
        private Button _adminToggle;

        public static void Open(Action onClosed, Action onRestart = null, Action onMenu = null, bool workshopStyle = true)
        {
            if (FindAnyObjectByType<SettingsScreenController>() != null)
            {
                return;
            }

            var root = new GameObject("Settings Screen");
            root.SetActive(false);
            var controller = root.AddComponent<SettingsScreenController>();
            controller._onClosed = onClosed;
            controller._onRestart = onRestart;
            controller._onMenu = onMenu;
            controller._workshopStyle = workshopStyle;
            root.SetActive(true);
        }

        public static void OpenLanguagePicker(Action onLanguageSelected)
        {
            if (FindAnyObjectByType<SettingsScreenController>() != null)
            {
                return;
            }

            var root = new GameObject("Initial Language Picker");
            root.SetActive(false);
            var controller = root.AddComponent<SettingsScreenController>();
            controller._isLanguagePickerOnly = true;
            controller._workshopStyle = true;
            controller._onLanguageSelected = onLanguageSelected;
            root.SetActive(true);
        }

        private void Awake()
        {
            _whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            _music = Mathf.Clamp01(AppServices.Audio.MusicVolume);
            _sfx = Mathf.Clamp01(AppServices.Audio.SfxVolume);
            var settings = AppServices.SaveService.Current.settings;
            _adminMode = settings.adminModeEnabled;
            _vibrationEnabled = settings.vibrationEnabled;
            if (_isLanguagePickerOnly)
            {
                BuildLanguagePickerCanvas();
            }
            else
            {
                Build();
            }
        }

        private void BuildLanguagePickerCanvas()
        {
            EnsureEventSystem();
            var canvasObject = new GameObject("Initial Language Picker Canvas");
            _canvasObject = canvasObject;
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1100;

            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            ShowLanguageOptions();
        }

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null)
            {
                return;
            }

            var eventSystem = new GameObject("Language EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<InputSystemUIInputModule>();
        }

        private void Build()
        {
            var canvasObject = new GameObject("Settings Canvas");
            _canvasObject = canvasObject;
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 150;

            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            var root = canvasObject.transform;
            _resourceInfoPopup = ResourceInfoPopupController.Create(root, workshopStyle: _workshopStyle);
            var overlay = CreatePanel("Overlay", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, OverlayColor);
            var overlayButton = overlay.gameObject.AddComponent<Button>();
            overlayButton.targetGraphic = overlay;
            overlayButton.transition = Selectable.Transition.None;
            overlayButton.onClick.AddListener(Close);

            var panel = CreatePanel("Settings Panel", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.one * 0.5f, new Vector2(1180f, 670f), Vector2.zero, Color.white, ConsoleFrame());
            panel.preserveAspect = false;
            var panelBlocker = panel.gameObject.AddComponent<Button>();
            panelBlocker.targetGraphic = panel;
            panelBlocker.transition = Selectable.Transition.None;

            var title = CreateText("Title", panel.transform, new Vector2(.16f, .815f),
                new Vector2(.84f, .947f), Vector2.one * .5f, Vector2.zero, Vector2.zero,
                48, TextAlignmentOptions.Center, T("ui.settings"), GameTextRole.ScreenTitle);
            title.color = TextInk;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            FitLabel(title, 26f, 48f);
            CreateConsoleClose("Close Settings", panel.transform, Close);

            SatinMenuStyle.Detail(panel.transform, "Settings Header Divider", new Vector2(.067f, .793f),
                new Vector2(.933f, .796f), Seal);

            _musicToggle = CreateCard(panel.transform, new Vector2(.047f, .525f), T("ui.music"),
                ConsoleSprite("settings_music"), ToggleMusic);
            var soundBadge = ConsoleSprite("settings_sound");
            _soundsToggle = CreateCard(panel.transform, new Vector2(.507f, .525f), T("ui.sounds"),
                soundBadge, ToggleSfx);
            _vibrationToggle = CreateCard(panel.transform, new Vector2(.047f, .253f), T("ui.vibration"),
                ConsoleSprite("settings_vibration"), ToggleVibration);
            CreateCard(panel.transform, new Vector2(.507f, .253f), T("ui.languageName"), soundBadge,
                ToggleLanguageOptions, AppServices.Localization.GetLanguageDisplayName(), AppServices.Localization.LanguageCode);

            SatinMenuStyle.Detail(panel.transform, "Settings Footer Divider", new Vector2(.067f, .221f),
                new Vector2(.933f, .224f), Seal);
            var footer = CreateRect("Settings Footer", panel.transform, new Vector2(.065f, .077f), new Vector2(.935f, .197f),
                Vector2.one * .5f, Vector2.zero, Vector2.zero);
            BuildFooter(footer);
            RefreshValues();
        }

        private Button CreateCard(Transform parent, Vector2 lowerLeft, string label, Sprite icon,
            Action onClick, string value = "", string languageCode = null)
        {
            var card = CreatePanel(label + " Card", parent, lowerLeft, lowerLeft + new Vector2(.446f, .248f),
                Vector2.one * .5f, Vector2.zero, Vector2.zero, Color.white, ConsoleSprite("settings_card"));
            card.raycastTarget = false;
            var iconMin = new Vector2(.052f, .133f);
            var iconMax = new Vector2(.30f, .867f);
            var badge = CreatePanel("Icon", card.transform, iconMin, iconMax, Vector2.one * .5f,
                Vector2.zero, Vector2.zero, Color.white, icon);
            badge.preserveAspect = true;
            badge.raycastTarget = false;
            if (languageCode != null)
            {
                // The circular flag covers the center of the existing badge and leaves its metal rim visible.
                var inset = Vector2.one * .116f;
                var flag = CreateRect($"Flag {languageCode}", badge, inset, Vector2.one - inset,
                    Vector2.one * .5f, Vector2.zero, Vector2.zero);
                DrawFlag(flag, languageCode);
            }

            var heading = CreateText(label + " Label", card.transform, new Vector2(.325f, .115f),
                new Vector2(.609f, .885f), Vector2.one * .5f, Vector2.zero, Vector2.zero,
                32, TextAlignmentOptions.MidlineLeft, label, GameTextRole.Button);
            SatinMenuStyle.ApplyInk(heading);
            FitLabel(heading, 18f, 32f);
            heading.raycastTarget = false;
            return CreateButton(label + " Value", card.transform, new Vector2(.617f, .217f),
                new Vector2(.956f, .783f), Vector2.zero, Vector2.zero, Color.white, value, 26, onClick);
        }

        private void BuildFooter(RectTransform footer)
        {
            var center = Vector2.one * .5f;
            bool bothBattleActions = _onRestart != null && _onMenu != null;
            if (_onRestart == null && _onMenu == null)
            {
                CreateButton("Reset Progression", footer, center, center, new Vector2(411f, 70f),
                    new Vector2(-111f, 0f), ResetTint, T("ui.resetProgression"), 29, ShowResetConfirmation);
            }
            else
            {
                if (_onRestart != null)
                    CreateButton("Restart Battle", footer, center, center, new Vector2(244f, 66f),
                        new Vector2(bothBattleActions ? -247f : -114f, 0f), WarningTint, T("ui.restart"), 28, RestartBattle);
                if (_onMenu != null)
                    CreateButton("Exit To Menu", footer, center, center, new Vector2(244f, 66f),
                        new Vector2(bothBattleActions ? 12f : -114f, 0f), ActionTint, T("ui.menu"), 28, ExitBattleToMenu);
            }

            _adminToggle = CreateButton(T("ui.adminMode") + " Value", footer, center, center, new Vector2(214f, 50f),
                new Vector2(bothBattleActions ? 259f : 220f, 0f), NeutralTint, T("ui.adminMode"), 21, ToggleAdminMode);
        }

        private void ToggleMusic()
        {
            _music = _music > 0f ? 0f : 1f;
            RefreshValues();
            SaveSettings();
        }

        private void ToggleSfx()
        {
            _sfx = _sfx > 0f ? 0f : 1f;
            RefreshValues();
            SaveSettings();
        }

        private void ToggleVibration()
        {
            _vibrationEnabled = !_vibrationEnabled;
            RefreshValues();
            SaveSettings();
        }

        private void ToggleAdminMode()
        {
            _adminMode = !_adminMode;
            RefreshValues();
            AppServices.SetAdminMode(_adminMode);
        }

        private void RefreshValues()
        {
            SetToggle(_musicToggle, _music > 0f);
            SetToggle(_soundsToggle, _sfx > 0f);
            SetToggle(_vibrationToggle, _vibrationEnabled);
            var admin = (Image)_adminToggle.targetGraphic;
            admin.sprite = ConsoleSprite(_adminMode ? "settings_rocker_on" : "settings_rocker_off");
            admin.type = Image.Type.Simple;
            admin.color = _adminMode ? Color.white : NeutralTint;
            _adminToggle.GetComponentInChildren<TMP_Text>().color = _adminMode ? SignalInk : TextInk;
        }

        private static void SetToggle(Button button, bool enabled)
        {
            var image = (Image)button.targetGraphic;
            image.sprite = ConsoleSprite(enabled ? "settings_rocker_on" : "settings_rocker_off");
            image.type = Image.Type.Simple;
            var text = button.GetComponentInChildren<TMP_Text>();
            text.text = T(enabled ? "ui.enabled" : "ui.disabled");
            text.color = enabled ? SignalInk : TextInk;
        }

        private void ShowResetConfirmation()
        {
            if (_resetConfirmationRoot != null)
            {
                return;
            }

            var overlay = CreatePanel("Reset Confirmation", _canvasObject.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, ConfirmationOverlayColor);
            _resetConfirmationRoot = overlay.gameObject;

            var dialog = CreatePanel("Confirmation Dialog", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(780f, 440f), Vector2.zero, Color.white, ConsoleFrame());
            var title = CreateText("Confirmation Title", dialog.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-80f, 64f), new Vector2(0f, -52f), 34, TextAlignmentOptions.Center, T("ui.resetProgressionTitle"), GameTextRole.ScreenTitle);
            title.color = TextInk;
            FitLabel(title, 22f, 34f);
            var warning = CreateText("Confirmation Warning", dialog.transform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-100f, 150f), new Vector2(0f, 16f), 24, TextAlignmentOptions.Center, T("ui.resetProgressionWarning"));
            warning.color = TextInk;

            CreateButton("Confirm Reset", dialog.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(322f, 78f), new Vector2(-172f, 69f), ResetTint, T("ui.confirmReset"), 26,
                ConfirmResetProgression);
            CreateButton("Cancel Reset", dialog.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(322f, 78f), new Vector2(172f, 69f), NeutralTint, T("ui.cancel"), 26,
                HideResetConfirmation);
        }

        private void HideResetConfirmation()
        {
            if (_resetConfirmationRoot == null)
            {
                return;
            }

            Destroy(_resetConfirmationRoot);
            _resetConfirmationRoot = null;
        }

        private void ConfirmResetProgression()
        {
            AppServices.Audio.SetVolumes(_music, _sfx);
            AppServices.ResetProgression();
            _onClosed = null;
            Destroy(gameObject);
            AppServices.SceneLoader.Load(GameSceneNames.Menu);
        }

        private void ToggleLanguageOptions()
        {
            if (_languageOptionsRoot != null)
            {
                HideLanguageOptions();
                return;
            }

            if (_canvasObject == null || AppServices.Localization == null)
            {
                return;
            }

            ShowLanguageOptions();
        }

        private void ShowLanguageOptions()
        {
            if (_languageOptionsRoot != null || _canvasObject == null || AppServices.Localization == null)
            {
                return;
            }

            var overlay = CreatePanel("Language Picker Overlay", _canvasObject.transform, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, _isLanguagePickerOnly ? Color.clear : ConfirmationOverlayColor);
            _languageOptionsRoot = overlay.gameObject;
            if (!_isLanguagePickerOnly)
            {
                var overlayButton = overlay.gameObject.AddComponent<Button>();
                overlayButton.targetGraphic = overlay;
                overlayButton.transition = Selectable.Transition.None;
                overlayButton.onClick.AddListener(HideLanguageOptions);
            }

            var panel = CreatePanel("Language Picker Panel", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(1190f, _isLanguagePickerOnly ? 820f : 665f), Vector2.zero, Color.white,
                _isLanguagePickerOnly ? WorkshopDialogStyle.Frame : ConsoleFrame());
            panel.type = _isLanguagePickerOnly ? Image.Type.Sliced : Image.Type.Simple;
            panel.preserveAspect = false;
            var panelBlocker = panel.gameObject.AddComponent<Button>();
            panelBlocker.targetGraphic = panel;
            panelBlocker.transition = Selectable.Transition.None;
            var languagePickerTitle = CreateText("Language Picker Title", panel.transform,
                new Vector2(0.10f, 0.79f), new Vector2(0.90f, 0.94f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, 48, TextAlignmentOptions.Center,
                T("ui.selectLanguage"), GameTextRole.DisplayTitle);
            languagePickerTitle.textWrappingMode = TextWrappingModes.Normal;
            languagePickerTitle.maxVisibleLines = 2;
            if (!_isLanguagePickerOnly)
            {
                languagePickerTitle.color = TextInk;
                FitLabel(languagePickerTitle, 27f, 46f);
                CreateConsoleClose("Close Language Picker", panel.transform, HideLanguageOptions);
            }

            var languages = AppServices.Localization.AvailableLanguageCodes;
            CreateLanguageScrollList(panel.transform, languages);
        }

        private void CreateLanguageScrollList(Transform parent, IReadOnlyList<string> languages)
        {
            var viewport = CreatePanel("Language Scroll Viewport", parent, new Vector2(.072f, .105f), new Vector2(.928f, .775f),
                Vector2.one * .5f, Vector2.zero, Vector2.zero, Color.clear);
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();

            var scrollRect = viewport.gameObject.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Elastic;
            scrollRect.scrollSensitivity = 34f;
            scrollRect.viewport = viewport.rectTransform;

            const int columns = 3;
            const float rowHeight = 78f;
            var rowCount = Mathf.CeilToInt(languages.Count / (float)columns);
            var content = CreateRect("Language Scroll Content", viewport.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, Mathf.Max(viewport.rectTransform.rect.height, rowCount * rowHeight)), Vector2.zero);
            scrollRect.content = content;

            for (var index = 0; index < languages.Count; index++)
            {
                var row = index / columns;
                var column = index % columns;
                var y = -(row + .5f) * rowHeight;
                CreateLanguageLink(content, languages[index], column, columns, y);
            }
        }

        private void CreateLanguageLink(Transform parent, string languageCode, int column, int columns, float y)
        {
            var columnMin = (column + .035f) / columns;
            var columnMax = (column + .965f) / columns;
            var link = CreateRect($"Language Link {languageCode}", parent, new Vector2(columnMin, 1f), new Vector2(columnMax, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, 68f), new Vector2(0f, y));
            var hitArea = link.gameObject.AddComponent<Image>();
            bool selected = string.Equals(languageCode, AppServices.Localization.LanguageCode, StringComparison.OrdinalIgnoreCase);
            hitArea.sprite = _isLanguagePickerOnly ? _whiteSprite : ActionPlate();
            hitArea.type = _isLanguagePickerOnly ? Image.Type.Simple : Image.Type.Sliced;
            hitArea.pixelsPerUnitMultiplier = 3.4f;
            hitArea.color = _isLanguagePickerOnly ? Color.clear : selected ? ActiveTint : NeutralTint;
            var button = link.gameObject.AddComponent<Button>();
            button.targetGraphic = hitArea;
            button.transition = Selectable.Transition.None;
            button.colors = new ColorBlock
            {
                normalColor = new Color(0.1f, 0.55f, 0.85f, 0.01f),
                highlightedColor = new Color(0.16f, 0.68f, 1f, 0.2f),
                pressedColor = new Color(0.1f, 0.42f, 0.7f, 0.32f),
                selectedColor = new Color(0.16f, 0.68f, 1f, 0.2f),
                disabledColor = Color.clear,
                colorMultiplier = 1f,
                fadeDuration = 0.06f
            };
            button.onClick.AddListener(() => SelectLanguage(languageCode));

            CreateFlag(link, languageCode);
            var displayName = AppServices.Localization.GetLanguageDisplayName(languageCode);
            var label = CreateText($"Language Link Label {languageCode}", link, new Vector2(0.25f, 0.5f), new Vector2(0.96f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(0f, 54f), Vector2.zero, 24, TextAlignmentOptions.MidlineLeft,
                _isLanguagePickerOnly ? $"<u>{displayName}</u>" : displayName, GameTextRole.Button);
            label.raycastTarget = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            if (_isLanguagePickerOnly)
                label.color = selected ? new Color(1f, 0.78f, 0.24f, 1f) : new Color(0.40f, 0.85f, 1f, 1f);
            else
            {
                FitLabel(label, 19f, 24f);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.color = selected ? SignalInk : TextInk;
            }
        }

        private void CreateFlag(Transform parent, string languageCode)
        {
            var flag = CreateRect($"Flag {languageCode}", parent, new Vector2(0.06f, 0.5f), new Vector2(0.06f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(34f, 34f), Vector2.zero);
            DrawFlag(flag, languageCode);
        }

        private void DrawFlag(RectTransform flag, string languageCode)
        {
            var flagResourceName = GetFlagResourceName(languageCode);
            var flagSprite = string.IsNullOrWhiteSpace(flagResourceName)
                ? null
                : GlassUiStyle.Sprite(FlagResourceRoot + flagResourceName);
            if (flagSprite != null)
            {
                var image = flag.gameObject.AddComponent<Image>();
                image.sprite = flagSprite;
                image.preserveAspect = true;
                image.raycastTarget = false;
                return;
            }

            // A simple fallback keeps language selection usable if a future locale has no flag asset yet.
            var definition = GetFlagDefinition(languageCode);
            var border = flag.gameObject.AddComponent<Image>();
            border.sprite = _whiteSprite;
            border.color = new Color(0.92f, 0.96f, 1f, 0.88f);

            for (var index = 0; index < definition.Colors.Length; index++)
            {
                var band = CreatePanel($"Band {index}", flag, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, definition.Colors[index]);
                var min = index / (float)definition.Colors.Length;
                var max = (index + 1) / (float)definition.Colors.Length;
                if (definition.Vertical)
                {
                    band.rectTransform.anchorMin = new Vector2(0.08f + 0.84f * min, 0.08f);
                    band.rectTransform.anchorMax = new Vector2(0.08f + 0.84f * max, 0.92f);
                }
                else
                {
                    band.rectTransform.anchorMin = new Vector2(0.08f, 0.08f + 0.84f * min);
                    band.rectTransform.anchorMax = new Vector2(0.92f, 0.08f + 0.84f * max);
                }
                band.rectTransform.offsetMin = Vector2.zero;
                band.rectTransform.offsetMax = Vector2.zero;
                band.raycastTarget = false;
            }
        }

        private static string GetFlagResourceName(string languageCode)
        {
            return languageCode.ToLowerInvariant() switch
            {
                "uk" => "ua",
                "en" => "gb",
                "pl" => "pl",
                "de" => "de",
                "es" => "es",
                "fr" => "fr",
                "it" => "it",
                "pt-br" => "br",
                "ja" => "jp",
                "ko" => "kr",
                "tr" => "tr",
                "ar" => "sa",
                "zh-hans" => "cn",
                _ => null
            };
        }

        private static FlagDefinition GetFlagDefinition(string languageCode)
        {
            return languageCode.ToLowerInvariant() switch
            {
                "uk" => new FlagDefinition(false, new Color(0f, 0.34f, 0.71f), new Color(1f, 0.84f, 0f)),
                "pl" => new FlagDefinition(false, Color.white, new Color(0.86f, 0.10f, 0.16f)),
                "de" => new FlagDefinition(false, Color.black, new Color(0.82f, 0.05f, 0.10f), new Color(1f, 0.80f, 0f)),
                "es" => new FlagDefinition(false, new Color(0.76f, 0.04f, 0.12f), new Color(1f, 0.78f, 0f), new Color(0.76f, 0.04f, 0.12f)),
                "fr" => new FlagDefinition(true, new Color(0f, 0.33f, 0.64f), Color.white, new Color(0.94f, 0.16f, 0.23f)),
                "it" => new FlagDefinition(true, new Color(0f, 0.57f, 0.30f), Color.white, new Color(0.81f, 0.10f, 0.16f)),
                "pt-br" => new FlagDefinition(false, new Color(0f, 0.55f, 0.28f), new Color(1f, 0.85f, 0f), new Color(0f, 0.20f, 0.55f)),
                "ja" => new FlagDefinition(false, Color.white, new Color(0.86f, 0.12f, 0.20f)),
                "ko" => new FlagDefinition(false, Color.white, new Color(0f, 0.30f, 0.72f), new Color(0.82f, 0.12f, 0.18f)),
                "tr" => new FlagDefinition(false, new Color(0.80f, 0.05f, 0.10f), Color.white),
                "ar" => new FlagDefinition(false, new Color(0.05f, 0.05f, 0.05f), Color.white, new Color(0f, 0.48f, 0.25f)),
                "zh-hans" => new FlagDefinition(false, new Color(0.85f, 0.06f, 0.10f), new Color(1f, 0.84f, 0f)),
                _ => new FlagDefinition(false, new Color(0.12f, 0.35f, 0.75f), Color.white, new Color(0.85f, 0.12f, 0.18f))
            };
        }

        private void SelectLanguage(string languageCode)
        {
            HideLanguageOptions();
            AppServices.SetLanguage(languageCode);

            if (_isLanguagePickerOnly)
            {
                var callback = _onLanguageSelected;
                _onLanguageSelected = null;
                Destroy(gameObject);
                callback?.Invoke();
                return;
            }

            ReturnToMainMenuAfterLanguageChange();
        }

        private void ReturnToMainMenuAfterLanguageChange()
        {
            HideResetConfirmation();
            _onClosed = null;
            _onRestart = null;
            _onMenu = null;
            Destroy(gameObject);
            AppServices.SceneLoader.Load(GameSceneNames.Menu);
        }

        private void HideLanguageOptions()
        {
            if (_languageOptionsRoot == null)
            {
                return;
            }

            Destroy(_languageOptionsRoot);
            _languageOptionsRoot = null;
        }

        private readonly struct FlagDefinition
        {
            public FlagDefinition(bool vertical, params Color[] colors)
            {
                Vertical = vertical;
                Colors = colors;
            }

            public bool Vertical { get; }
            public Color[] Colors { get; }
        }

        private void RestartBattle()
        {
            CloseForBattleAction(_onRestart);
        }

        private void ExitBattleToMenu()
        {
            CloseForBattleAction(_onMenu);
        }

        private void CloseForBattleAction(Action action)
        {
            SaveSettings();
            _onClosed = null;
            _onRestart = null;
            _onMenu = null;
            Destroy(gameObject);
            action?.Invoke();
        }

        private void SaveSettings()
        {
            AppServices.Audio.SetVolumes(_music, _sfx);
            var save = AppServices.SaveService.Current;
            save.settings.vibrationEnabled = _vibrationEnabled;
            AppServices.SaveService.Save(save);
        }

        private void Close()
        {
            SaveSettings();
            var callback = _onClosed;
            _onClosed = null;
            _onRestart = null;
            _onMenu = null;
            Destroy(gameObject);
            callback?.Invoke();
        }

        private Image CreatePanel(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 sizeDelta, Vector2 anchoredPosition, Color color, Sprite sprite = null)
        {
            var rect = CreateRect(name, parent, anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite ?? _whiteSprite;
            image.color = color;
            return image;
        }

        private TMP_Text CreateText(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 sizeDelta, Vector2 anchoredPosition, int fontSize, TextAlignmentOptions alignment, string value,
            GameTextRole? roleOverride = null)
        {
            var rect = CreateRect(name, parent, anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            var role = roleOverride ?? (fontSize >= 40 ? GameTextRole.ScreenTitle : GameTextRole.Body);
            SciFiTextStyle.Apply(text, role, fontSize, alignment);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.text = value;
            return text;
        }

        private static Sprite ConsoleSprite(string name) => GlassUiStyle.Sprite(ConsoleArt + name);

        private static Sprite ConsoleFrame() => ConsoleSprite("settings_frame_balanced");

        private static Sprite ActionPlate()
            => _actionPlate ??= LoadResourceSprite(ConsoleArt + "settings_action", new Vector4(160f, 0f, 160f, 0f));

        private Button CreateButton(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 size, Vector2 anchoredPosition, Color tint, string label, int fontSize, Action onClick)
        {
            var image = CreatePanel(name, parent, anchorMin, anchorMax, Vector2.one * .5f, size,
                anchoredPosition, tint, ActionPlate());
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 3.4f;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClick?.Invoke());
            var text = CreateText($"{name} Label", image.transform, new Vector2(.1f, 0f), new Vector2(.9f, 1f),
                Vector2.one * .5f, Vector2.zero, Vector2.zero, fontSize, TextAlignmentOptions.Center, label,
                GameTextRole.Button);
            FitLabel(text, 17f, fontSize);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.color = tint == ResetTint ? new Color32(255, 201, 198, 255) : TextInk;
            text.raycastTarget = false;
            return button;
        }

        private static void FitLabel(TMP_Text label, float minimum, float maximum)
        {
            label.enableAutoSizing = true;
            label.fontSizeMin = minimum;
            label.fontSizeMax = maximum;
        }

        private void CreateConsoleClose(string name, Transform parent, Action onClose)
        {
            var corner = Vector2.one;
            var image = CreatePanel(name, parent, corner, corner, Vector2.one * .5f,
                new Vector2(67f, 67f), new Vector2(-92f, -76f), Color.white, ConsoleSprite("settings_close"));
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClose());
            var label = CreateText($"{name} Label", image.transform, Vector2.zero, Vector2.one, Vector2.one * .5f,
                Vector2.zero, Vector2.zero, 42, TextAlignmentOptions.Center, GameText.CloseGlyph(), GameTextRole.Button);
            label.color = SatinMenuStyle.Ink;
            label.raycastTarget = false;
        }

        private static Sprite LoadResourceSprite(string path, Vector4 border, Rect? normalizedBounds = null)
        {
            var texture = Resources.Load<Texture2D>(path);
            if (texture == null)
            {
                return null;
            }

            var bounds = normalizedBounds ?? new Rect(0f, 0f, 1f, 1f);
            var pixels = new Rect(bounds.x * texture.width, bounds.y * texture.height,
                bounds.width * texture.width, bounds.height * texture.height);
            return Sprite.Create(texture, pixels, Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect, border);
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

        private static string T(string key, params LocalizationArgument[] arguments) =>
            AppServices.Localization.Translate(key, arguments);
    }
}
