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
        private const string PearlArt = "UI/Generated/SettingsPearl/";
        private static readonly Color OverlayColor = new(.046f, .105f, .185f, .48f);
        private static readonly Color ConfirmationOverlayColor = new(.046f, .105f, .185f, .57f);
        private static readonly Color Separator = new Color32(140, 165, 213, 186);
        private static readonly Color ResetTint = new Color32(255, 205, 212, 255);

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
        private Button _musicToggle;
        private Button _soundsToggle;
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
            scaler.matchWidthOrHeight = 1f;
            canvasObject.AddComponent<GraphicRaycaster>();

            var root = canvasObject.transform;
            _resourceInfoPopup = ResourceInfoPopupController.Create(root, workshopStyle: _workshopStyle);
            var overlay = CreatePanel("Overlay", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, OverlayColor);
            var overlayButton = overlay.gameObject.AddComponent<Button>();
            overlayButton.targetGraphic = overlay;
            overlayButton.transition = Selectable.Transition.None;
            overlayButton.onClick.AddListener(Close);

            var center = Vector2.one * .5f;
            var panel = CreatePanel("Settings Panel", overlay.transform, center, center, center,
                new Vector2(980f, 680f), Vector2.zero, Color.white, PearlSprite("frame"));
            var panelBlocker = panel.gameObject.AddComponent<Button>();
            panelBlocker.targetGraphic = panel;
            panelBlocker.transition = Selectable.Transition.None;

            var title = CreateText("Title", panel.transform, new Vector2(.13f, .814f), new Vector2(.87f, .972f),
                center, Vector2.zero, Vector2.zero, 59, TextAlignmentOptions.Center, T("ui.settings"), GameTextRole.Button);
            StyleLabel(title, 34f, 59f);
            CreateClose("Close Settings", panel.transform, Close);

            var inset = CreatePanel("Settings Rows", panel.transform, new Vector2(.027f, .055f),
                new Vector2(.973f, .804f), center, Vector2.zero, Vector2.zero, Color.white, GlassUiStyle.SettingsInset);
            inset.type = Image.Type.Sliced;
            inset.raycastTarget = false;
            _musicToggle = CreateAudioRow(panel.transform, "ui.music", "music", .710f, ToggleMusic);
            _soundsToggle = CreateAudioRow(panel.transform, "ui.sounds", "sound", .554f, ToggleSfx);

            var languageRow = CreateRow(panel.transform, "ui.languageName", "language", .395f);
            var language = CreateButton(T("ui.languageName") + " Value", languageRow, new Vector2(.55f, .5f),
                new Vector2(.92f, .5f), new Vector2(0f, 76f), Vector2.zero, Color.white,
                AppServices.Localization.GetLanguageDisplayName(), 38, ToggleLanguageOptions);
            var languageLabel = language.GetComponentInChildren<TMP_Text>();
            languageLabel.rectTransform.anchorMin = new Vector2(.08f, 0f);
            languageLabel.rectTransform.anchorMax = new Vector2(.85f, 1f);
            AddIcon(language, "chevron", new Vector2(.89f, .5f), new Vector2(50f, 50f));

            var footer = CreateRect("Settings Footer", panel.transform, new Vector2(.05f, .158f),
                new Vector2(.95f, .158f), center, Vector2.zero, Vector2.zero);
            BuildFooter(footer);
            RefreshValues();
        }

        private RectTransform CreateRow(Transform parent, string labelKey, string icon, float height)
        {
            var center = Vector2.one * .5f;
            var row = CreateRect(icon + " Row", parent, new Vector2(0f, height), new Vector2(1f, height),
                center, new Vector2(0f, 106f), Vector2.zero);
            AddIcon(row, icon, new Vector2(.132f, .5f), new Vector2(72f, 72f));
            var heading = CreateText(icon + " Label", row, new Vector2(.208f, 0f), new Vector2(.545f, 1f),
                center, Vector2.zero, Vector2.zero, 45, TextAlignmentOptions.MidlineLeft, T(labelKey), GameTextRole.Button);
            StyleLabel(heading, 27f, 45f);

            var line = SatinMenuStyle.Detail(row, "Row Divider", new Vector2(.095f, 0f), new Vector2(.905f, 0f), Separator);
            line.rectTransform.sizeDelta = new Vector2(0f, 2f);
            return row;
        }

        private Button CreateAudioRow(Transform parent, string labelKey, string icon, float height, Action onClick)
        {
            var row = CreateRow(parent, labelKey, icon, height);
            var anchor = new Vector2(.836f, .5f);
            var track = CreatePanel(T(labelKey) + " Value", row, anchor, anchor, Vector2.one * .5f,
                new Vector2(142f, 73f), Vector2.zero, Color.white, PearlSprite("toggle_off"));
            var button = track.gameObject.AddComponent<Button>();
            button.targetGraphic = track;
            button.onClick.AddListener(() => onClick());
            AddIcon(track, "toggle_thumb", Vector2.one * .5f, new Vector2(64f, 64f));
            return button;
        }

        private void BuildFooter(RectTransform footer)
        {
            bool bothBattleActions = _onRestart != null && _onMenu != null;
            var left = new Vector2(bothBattleActions ? 0f : .11f, .5f);
            var middle = new Vector2(.366f, .5f);
            var right = new Vector2(bothBattleActions ? .732f : .625f, .5f);
            var size = new Vector2(-14f, 105f);
            _adminToggle = CreateButton("Admin Mode", footer, right,
                new Vector2(bothBattleActions ? 1f : .89f, .5f), new Vector2(-14f, 64f), Vector2.zero,
                Color.white, T("ui.adminMode"), 25, ToggleAdminMode);
            RefreshAdminButton();

            if (_onRestart == null && _onMenu == null)
            {
                CreateButton("Reset Progression", footer, left, right, size, Vector2.zero,
                    ResetTint, T("ui.resetProgression"), 39, ShowResetConfirmation);
                return;
            }

            if (_onRestart != null)
            {
                CreateButton("Restart Battle", footer, left, bothBattleActions ? middle : right,
                    size, Vector2.zero, Color.white, T("ui.restart"),
                    42, RestartBattle, "primary", "restart");
            }

            if (_onMenu != null)
            {
                CreateButton("Exit To Menu", footer, bothBattleActions ? middle : left, right,
                    size, Vector2.zero, Color.white, T("ui.exitBattle"),
                    42, ExitBattleToMenu, "button", "menu");
            }
        }

        private void ToggleAdminMode()
        {
            AppServices.SetAdminMode(!AppServices.IsAdminModeEnabled);
            RefreshAdminButton();
        }

        private void RefreshAdminButton()
        {
            ((Image)_adminToggle.targetGraphic).sprite = PearlSprite(AppServices.IsAdminModeEnabled ? "primary" : "button");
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

        private void RefreshValues()
        {
            SetToggle(_musicToggle, _music > 0f);
            SetToggle(_soundsToggle, _sfx > 0f);
        }

        private static void SetToggle(Button button, bool enabled)
        {
            var track = (Image)button.targetGraphic;
            track.sprite = PearlSprite(enabled ? "toggle_on" : "toggle_off");
            var thumb = (RectTransform)track.transform.Find("toggle_thumb");
            thumb.anchoredPosition = new Vector2(enabled ? 34f : -34f, 0f);
        }

        private void ShowResetConfirmation()
        {
            if (_resetConfirmationRoot != null)
            {
                return;
            }

            var overlay = CreatePanel("Reset Confirmation", _canvasObject.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, GlassUiStyle.Scrim);
            _resetConfirmationRoot = overlay.gameObject;

            var dialog = CreatePanel("Confirmation Dialog", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(780f, 440f), Vector2.zero, Color.white);
            CompactDialogStyle.ApplyFrame(dialog);
            var body = CompactDialogStyle.AddBody(dialog.transform, "Reset Confirmation Body");
            CompactDialogStyle.AddClose(dialog.transform, "Close Reset Confirmation", HideResetConfirmation);
            var title = CreateText("Confirmation Title", dialog.transform, CompactDialogStyle.HeadingMin,
                CompactDialogStyle.HeadingMax, Vector2.one * .5f, Vector2.zero, Vector2.zero, 34,
                TextAlignmentOptions.Center, T("ui.resetProgressionTitle"), GameTextRole.ScreenTitle);
            StyleLabel(title, 22f, 34f);
            var warning = CreateText("Confirmation Warning", body, new Vector2(.075f, .38f), new Vector2(.925f, .92f),
                Vector2.one * .5f, Vector2.zero, Vector2.zero, 24, TextAlignmentOptions.Center, T("ui.resetProgressionWarning"));
            SatinMenuStyle.ApplyInk(warning);

            CreateButton("Confirm Reset", body, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(306f, 78f), new Vector2(-163f, 65f), ResetTint, T("ui.confirmReset"), 26,
                ConfirmResetProgression);
            CreateButton("Cancel Reset", body, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(306f, 78f), new Vector2(163f, 65f), Color.white, T("ui.cancel"), 26,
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
                _isLanguagePickerOnly ? WorkshopDialogStyle.Frame : PearlSprite("frame"));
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
            var listParent = panel.transform;
            if (!_isLanguagePickerOnly)
            {
                StyleLabel(languagePickerTitle, 27f, 46f);
                listParent = CompactDialogStyle.AddBody(panel.transform, "Language Picker Body");
                CompactDialogStyle.AddClose(panel.transform, "Close Language Picker", HideLanguageOptions);
            }

            var languages = AppServices.Localization.AvailableLanguageCodes;
            CreateLanguageScrollList(listParent, languages);
        }

        private void CreateLanguageScrollList(Transform parent, IReadOnlyList<string> languages)
        {
            var min = _isLanguagePickerOnly ? new Vector2(.072f, .105f) : new Vector2(.035f, .04f);
            var max = _isLanguagePickerOnly ? new Vector2(.928f, .775f) : new Vector2(.965f, .96f);
            var viewport = CreatePanel("Language Scroll Viewport", parent, min, max,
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
            hitArea.sprite = _isLanguagePickerOnly ? _whiteSprite : PearlSprite(selected ? "primary" : "button");
            hitArea.color = _isLanguagePickerOnly ? Color.clear : Color.white;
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
                StyleLabel(label, 19f, 24f);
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

        private static Sprite PearlSprite(string name) => GlassUiStyle.Sprite(PearlArt + name);

        private Button CreateButton(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 size, Vector2 anchoredPosition, Color tint, string label, int fontSize, Action onClick,
            string artwork = "button", string icon = null)
        {
            var image = CreatePanel(name, parent, anchorMin, anchorMax, Vector2.one * .5f, size,
                anchoredPosition, tint, PearlSprite(artwork));
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClick());
            float labelStart = icon == null ? .08f : .32f;
            var alignment = icon == null ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
            if (icon != null)
                AddIcon(image, icon, new Vector2(.20f, .5f), new Vector2(56f, 56f));
            var text = CreateText(name + " Label", image.transform, new Vector2(labelStart, 0f), new Vector2(.95f, 1f),
                Vector2.one * .5f, Vector2.zero, Vector2.zero, fontSize, alignment, label, GameTextRole.Button);
            StyleLabel(text, fontSize * .6f, fontSize);
            return button;
        }

        private static void StyleLabel(TMP_Text label, float minimum, float maximum)
        {
            SatinMenuStyle.ApplyInk(label);
            label.enableAutoSizing = true;
            label.fontSizeMin = minimum;
            label.fontSizeMax = maximum;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
        }

        private void AddIcon(Component parent, string icon, Vector2 anchor, Vector2 size)
        {
            var image = CreatePanel(icon, parent, anchor, anchor, Vector2.one * .5f,
                size, Vector2.zero, Color.white, PearlSprite(icon));
            image.raycastTarget = false;
        }

        private void CreateClose(string name, Transform parent, Action onClose)
        {
            var image = CreatePanel(name, parent, Vector2.one, Vector2.one, Vector2.one * .5f,
                new Vector2(80f, 80f), new Vector2(-83f, -73f), Color.clear);
            AddIcon(image, "close", Vector2.one * .5f, new Vector2(66f, 66f));
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClose());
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
