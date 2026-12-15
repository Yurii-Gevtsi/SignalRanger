using System;
using System.Collections.Generic;
using Game.Core.Localization;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Game.App
{
    /// <summary>
    /// Wide profile-name modal opened from the main menu profile panel.
    /// </summary>
    public sealed class PlayerNameScreenController : MonoBehaviour
    {
        private const string PearlArt = "UI/Generated/SettingsPearl/";
        private const int MinimumNameLength = 3;
        private const int MaximumNameLength = 12;

        private static readonly Color OverlayColor = new(.046f, .105f, .185f, .48f);
        private static readonly Color ErrorColor = new Color32(161, 38, 54, 255);
        private static readonly Color AvailableColor = new Color32(29, 110, 65, 255);
        private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "player",
            "гравець",
            "admin",
            "commander",
            "rocketmaster17"
        };

        private Sprite _whiteSprite;
        private Action _onClosed;
        private GameObject _canvasObject;
        private TMP_InputField _nameInput;
        private TMP_Text _counter;
        private TMP_Text _state;
        private Button _saveButton;
        private string _originalName;

        public static void Open(Action onClosed)
        {
            if (FindAnyObjectByType<PlayerNameScreenController>() != null
                || FindAnyObjectByType<SettingsScreenController>() != null)
            {
                return;
            }

            var root = new GameObject("Player Name Screen");
            root.SetActive(false);
            var controller = root.AddComponent<PlayerNameScreenController>();
            controller._onClosed = onClosed;
            root.SetActive(true);
        }

        private void Awake()
        {
            _whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f),
                new Vector2(0.5f, 0.5f), 1f);
            _originalName = AppServices.SaveService?.Current?.profile?.playerName ?? string.Empty;
            Build();
        }

        private void Build()
        {
            EnsureEventSystem();

            _canvasObject = new GameObject("Player Name Canvas");
            _canvasObject.transform.SetParent(transform, false);
            var canvas = _canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 160;

            var scaler = _canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            _canvasObject.AddComponent<GraphicRaycaster>();

            var overlay = CreatePanel("Overlay", _canvasObject.transform, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, OverlayColor);
            var overlayButton = overlay.gameObject.AddComponent<Button>();
            overlayButton.targetGraphic = overlay;
            overlayButton.transition = Selectable.Transition.None;
            overlayButton.onClick.AddListener(Close);

            var panel = CreatePanel("Change Name Panel", overlay.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(980f, 680f),
                Vector2.zero, Color.white);
            CompactDialogStyle.ApplyFrame(panel);
            var panelBlocker = panel.gameObject.AddComponent<Button>();
            panelBlocker.targetGraphic = panel;
            panelBlocker.transition = Selectable.Transition.None;

            var body = CompactDialogStyle.AddBody(panel.transform, "Profile Body");
            var overview = CreateRect("Profile Overview", body, Vector2.zero, Vector2.one,
                Vector2.one * .5f, Vector2.zero, Vector2.zero);
            var editor = CreateRect("Profile Name Editor", body, Vector2.zero, Vector2.one,
                Vector2.one * .5f, Vector2.zero, Vector2.zero);
            var save = AppServices.SaveService.Current;
            var current = Game.Economy.HistoricalPowerService.CalculateCrewCombatPower(save);
            var center = Vector2.one * .5f;
            TMP_Text Row(string name, string value, float bottom, float top, int size, GameTextRole role)
                => CreateText(name, overview, new Vector2(.10f, bottom), new Vector2(.90f, top),
                    center, Vector2.zero, Vector2.zero, size, TextAlignmentOptions.Center, value, role);
            var overviewTitle = T("profile.overview", string.Empty);
            var editorTitle = T("profile.changeName", string.Empty);
            var heading = CreateText("Title", panel, CompactDialogStyle.HeadingMin, CompactDialogStyle.HeadingMax,
                center, Vector2.zero, Vector2.zero, 52, TextAlignmentOptions.Center, overviewTitle, GameTextRole.Button);
            var displayName = ResolveDisplayName(_originalName);
            Row("Player Name", string.IsNullOrEmpty(displayName) ? GameText.DefaultPlayerName() : displayName,
                .78f, .96f, 44, GameTextRole.Button);
            Row("Profile Level", GameText.LevelLabel() + "  " + Game.Data.Progression.CommanderProgressionTable.GetLevel(save.profile.commanderExperience),
                .64f, .77f, 30, GameTextRole.Body);
            Row("Profile Power", T("profile.combatPower", string.Empty) + "  " + current, .47f, .60f, 33, GameTextRole.Button);
            Row("Peak Power", T("profile.peakPower", string.Empty) + "  " + Math.Max(current, save.profile.peakCrewCombatPower),
                .34f, .46f, 27, GameTextRole.Body);
            CreateButton("Edit Player Name", overview, new Vector2(.5f, .17f), new Vector2(.5f, .17f),
                new Vector2(385f, 78f), Vector2.zero, editorTitle, () =>
                {
                    heading.text = editorTitle;
                    overview.gameObject.SetActive(false);
                    editor.gameObject.SetActive(true);
                    _nameInput.text = ResolveDisplayName(_originalName);
                    _nameInput.Select();
                    _nameInput.ActivateInputField();
                }, "primary");
            CreateText("New Name Label", editor, new Vector2(.12f, .77f), new Vector2(.50f, .91f),
                new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, 30, TextAlignmentOptions.MidlineLeft,
                T("profile.newName", string.Empty), GameTextRole.Button);
            _counter = CreateText("Name Counter", editor, new Vector2(.54f, .77f), new Vector2(.88f, .91f),
                new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero, 28, TextAlignmentOptions.MidlineRight,
                string.Empty, GameTextRole.Caption);

            CreateNameInput(editor);
            _state = CreateText("Name State", editor, new Vector2(.13f, .44f), new Vector2(.87f, .55f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, 26, TextAlignmentOptions.MidlineLeft,
                string.Empty, GameTextRole.Caption);

            CreateText("Name Rules", editor, new Vector2(.13f, .29f), new Vector2(.87f, .43f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, 23, TextAlignmentOptions.MidlineLeft,
                T("profile.nameHint", string.Empty), GameTextRole.Caption);

            CreateButton("Cancel", editor, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(274f, 76f), new Vector2(-155f, 78f), T("ui.cancel", string.Empty),
                () =>
                {
                    heading.text = overviewTitle;
                    editor.gameObject.SetActive(false);
                    overview.gameObject.SetActive(true);
                }, "button");
            _saveButton = CreateButton("Save Name", editor, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(274f, 76f), new Vector2(155f, 78f), T("ui.save", string.Empty),
                SaveName, "primary");
            var saveColors = _saveButton.colors;
            saveColors.disabledColor = new Color32(178, 199, 219, 255);
            _saveButton.colors = saveColors;

            _nameInput.text = ResolveDisplayName(_originalName);
            editor.gameObject.SetActive(false);
            RefreshState(_nameInput.text);
            CompactDialogStyle.AddClose(panel.transform, "Close Name Dialog", Close);
        }

        private void CreateNameInput(Transform parent)
        {
            var rect = CreateRect("Name Input", parent, new Vector2(.12f, .56f), new Vector2(.88f, .76f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var background = rect.gameObject.AddComponent<Image>();
            GlassUiStyle.ApplyPearlSurface(background, GlassUiStyle.PearlDetails);
            background.raycastTarget = true;

            var textRect = CreateRect("Name Text", rect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(-54f, -12f), Vector2.zero);
            textRect.offsetMin = new Vector2(28f, 6f);
            textRect.offsetMax = new Vector2(-28f, -6f);
            var text = textRect.gameObject.AddComponent<TextMeshProUGUI>();
            SciFiTextStyle.Apply(text, GameTextRole.Button, 35, TextAlignmentOptions.MidlineLeft);
            SatinMenuStyle.ApplyInk(text);
            text.raycastTarget = false;

            _nameInput = rect.gameObject.AddComponent<TMP_InputField>();
            _nameInput.targetGraphic = background;
            _nameInput.textComponent = text;
            _nameInput.customCaretColor = true;
            _nameInput.caretColor = SatinMenuStyle.Ink;
            _nameInput.characterLimit = MaximumNameLength;
            _nameInput.lineType = TMP_InputField.LineType.SingleLine;
            _nameInput.onValueChanged.AddListener(RefreshState);
        }

        private void RefreshState(string value)
        {
            var length = value?.Length ?? 0;
            if (length == 0)
            {
                SetState(string.Empty, SatinMenuStyle.Ink, false);
                return;
            }

            if (!IsValidCharacters(value) || length < MinimumNameLength || length > MaximumNameLength)
            {
                SetState(T("profile.nameInvalid", string.Empty),
                    ErrorColor, false);
                return;
            }

            if (IsReservedName(value) && !string.Equals(value, _originalName, StringComparison.OrdinalIgnoreCase))
            {
                SetState(T("profile.nameTaken", string.Empty), ErrorColor, false);
                return;
            }

            SetState(T("profile.nameAvailable", string.Empty), AvailableColor, true);
        }

        private void SetState(string message, Color color, bool canSave)
        {
            if (_state != null)
            {
                _state.text = message;
                _state.color = color;
            }

            if (_counter != null)
            {
                _counter.text = GameText.NameCharacterCount(_nameInput?.text?.Length ?? 0, MaximumNameLength);
            }

            if (_saveButton != null)
            {
                _saveButton.interactable = canSave;
            }
        }

        private void SaveName()
        {
            var value = _nameInput?.text?.Trim();
            if (!CanSave(value))
            {
                RefreshState(value);
                return;
            }

            var saveData = AppServices.SaveService?.Current;
            if (saveData == null)
            {
                return;
            }

            saveData.profile.playerName = value;
            AppServices.SaveService.Save(saveData);
            Close();
        }

        private bool CanSave(string value) => IsValidCharacters(value)
            && value.Length >= MinimumNameLength
            && value.Length <= MaximumNameLength
            && (!IsReservedName(value) || string.Equals(value, _originalName, StringComparison.OrdinalIgnoreCase));

        private static bool IsValidCharacters(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return false;
            }

            foreach (var character in value)
            {
                if (!char.IsLetterOrDigit(character) && character != '_')
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsReservedName(string value) => ReservedNames.Contains(value.Trim());

        private void Close()
        {
            var callback = _onClosed;
            _onClosed = null;
            Destroy(gameObject);
            callback?.Invoke();
        }

        private Button CreateButton(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 size, Vector2 anchoredPosition, string label, Action onClick, string artwork)
        {
            var rect = CreateRect(name, parent, anchorMin, anchorMax, new Vector2(0.5f, 0.5f), size, anchoredPosition);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = GlassUiStyle.Sprite(PearlArt + artwork);
            image.color = Color.white;
            image.preserveAspect = false;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClick?.Invoke());
            CreateText($"{name} Label", rect, new Vector2(.08f, 0f), new Vector2(.92f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, 32, TextAlignmentOptions.Center, label, GameTextRole.Button);
            return button;
        }

        private Image CreatePanel(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 sizeDelta, Vector2 anchoredPosition, Color color, Sprite sprite = null)
        {
            var rect = CreateRect(name, parent, anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite ?? _whiteSprite;
            image.color = color;
            return image;
        }

        private TMP_Text CreateText(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 sizeDelta, Vector2 anchoredPosition, int fontSize,
            TextAlignmentOptions alignment, string value, GameTextRole role)
        {
            var rect = CreateRect(name, parent, anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            SciFiTextStyle.Apply(text, role, fontSize, alignment);
            SatinMenuStyle.ApplyInk(text);
            text.enableAutoSizing = true;
            text.fontSizeMin = fontSize * .65f;
            text.fontSizeMax = fontSize;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            text.text = value;
            return text;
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

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null)
            {
                return;
            }

            var eventSystem = new GameObject("Name EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<InputSystemUIInputModule>();
        }

        private static string ResolveDisplayName(string value) => string.IsNullOrWhiteSpace(value)
            || string.Equals(value, "Гравець", StringComparison.OrdinalIgnoreCase)
            ? string.Empty
            : value;

        private static string T(string key, string fallback) => AppServices.Localization?.Translate(key) ?? fallback;
    }
}
