using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Core.Localization;
using Game.Progression;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    public sealed class RewardsScreenController : MonoBehaviour
    {
        private enum Category { Daily, Weekly, Bosses, Arena, Dungeons }

        private sealed class QuestRowView
        {
            public RectTransform Root;
            public string QuestId;
            public Image Frame;
            public TMP_Text Title;
            public TMP_Text Progress;
            public TMP_Text Amount;
            public Image TaskIcon;
            public Image IconWell;
            public Image RewardIcon;
            public Image ProgressFill;
            public RectTransform Action;
            public Image ActionBackground;
            public TMP_Text ActionLabel;
            public RectTransform Check;
            public RectTransform ClaimedStatus;
        }

        private sealed class TabView
        {
            public Image Plate;
            public Image Medallion;
            public TMP_Text Count;
            public RectTransform Badge;
        }

        private static readonly (string Name, Func<string> Label, string Icon, ActivityPeriod? Period)[] Categories =
        {
            ("Daily", GameText.DailyRewards, "UI/Generated/Arena/arena_clock", ActivityPeriod.Daily),
            ("Weekly", GameText.WeeklyRewards, "UI/Generated/Arena/arena_calendar", ActivityPeriod.Weekly),
            ("Bosses", GameText.ModeBosses, "UI/Generated/Bosses/quarry_miner_portrait", null),
            ("Arena", GameText.ModeArena, "UI/Generated/Arena/arena_cup", null),
            ("Dungeons", GameText.DungeonTitle, "UI/Generated/Portal/portal_gate_open", null)
        };

        private const string Backdrop = "UI/Generated/rewards_vault";
        private const string RewardIcons = "UI/Menu/Rewards/Icons/";
        private const int RowCount = ActivityQuestCatalog.VisibleQuestCount;
        private const float RowStep = 91f;
        private const float ProgressWidth = 165f;
        private static readonly Vector2 Center = Vector2.one * .5f;
        private static readonly Vector2 WindowSize = new(1557f, 870f);
        private static readonly Vector2 RowSize = new(1464f, 81f);
        private static readonly Vector2 ViewportSize = new(1470f, 640f);
        private static readonly Color Ink = new Color32(0x14, 0x33, 0x53, 255);
        private static readonly Color ProgressInk = new Color32(0x35, 0x58, 0x77, 255);
        private static readonly Color ClaimedInk = new Color32(0x19, 0x4d, 0x45, 255);
        private static readonly Color ReadyInk = new Color32(0x80, 0x54, 0x10, 255);
        private static readonly Color TrackColor = new Color32(0xa2, 0xc3, 0xdd, 255);
        private static RewardsScreenArt _art;

        private readonly QuestRowView[] _rows = new QuestRowView[RowCount];
        private readonly TabView[] _tabs = new TabView[Categories.Length];
        private readonly Image[] _dots = new Image[RowCount];
        private RectTransform _layout;
        private RectTransform _canvasRect;
        private Image _windowAccent;
        private RectTransform _summary;
        private RectTransform _emptyState;
        private Image _emptyIcon;
        private ScrollRect _scroll;
        private TMP_Text _title;
        private TMP_Text _summaryLabel;
        private TMP_Text _timer;
        private Image _summaryFill;
        private ResourceInfoPopupController _resourceInfoPopup;
        private Rect _lastSafe;
        private Vector2 _lastCanvasSize;
        private Action _onClosed;
        private Category _category;
        private float _nextRefresh;
        private long _displayedPeriodStart;

        public static void Open(Action onClosed)
        {
            if (FindAnyObjectByType<RewardsScreenController>() != null)
                return;

            var root = new GameObject("Rewards Screen");
            root.AddComponent<RewardsScreenController>()._onClosed = onClosed;
        }

        private void Awake()
        {
            _art ??= new RewardsScreenArt();
            Build();
            Select(Category.Daily);
        }

        private void OnEnable() => Canvas.preWillRenderCanvases += FitToScreen;
        private void OnDisable() => Canvas.preWillRenderCanvases -= FitToScreen;

        private void LateUpdate()
        {
            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 1f;
            RefreshQuestRows();
        }

        private void Build()
        {
            var canvasObject = new GameObject("Rewards Canvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            _canvasRect = (RectTransform)canvasObject.transform;
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 125;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            MenuScreenInputShield.Create(_canvasRect, "Rewards Input Shield");
            var background = Stretch("Rewards Background", _canvasRect, GlassUiStyle.Sprite(Backdrop), Color.white);
            var fit = background.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = background.sprite.rect.width / background.sprite.rect.height;
            Stretch("Rewards Background Shade", _canvasRect, null, new Color(.015f, .043f, .105f, .23f));
            _resourceInfoPopup = ResourceInfoPopupController.Create(_canvasRect, workshopStyle: true);
            _layout = Rect("Rewards Layout", _canvasRect, Vector2.zero, Vector2.zero);
            var panel = Picture("Rewards Main Panel", _layout, WindowSize, new Vector2(85f, -28f), _art.Window).rectTransform;
            _windowAccent = Picture("Rewards Window Accent", panel, WindowSize, Vector2.zero, _art.WindowAccent);

            _title = Label("Quest Screen Title", panel, new(1225f, 72f), new(-118f, 355f), 56,
                GameText.RewardsTitle(), TextAlignmentOptions.MidlineLeft, GameTextRole.ScreenTitle);
            var close = Picture("Rewards Close", panel, new(70f, 70f), new(710f, 378f), GlassUiStyle.Sprite(GlassUiStyle.RoundButton));
            var closeGlyph = Label("Close Glyph", close.rectTransform, new(70f, 70f), Vector2.zero, 38,
                GameText.CloseGlyph(), TextAlignmentOptions.Center, GameTextRole.ScreenTitle);
            GlassUiStyle.ApplyClose(close, closeGlyph);
            BindButton(close, Close);

            BuildSummary(panel);
            BuildRows(panel);
            BuildEmptyState(panel);
            BuildTabs(panel);
            GlassMenuHeader.Create(_canvasRect, "Rewards", GameText.RewardsTitle(), Close)
                .BindCommanderBalances("Rewards Coins", "Rewards Crystals", _resourceInfoPopup, () => ShopScreenController.Open(null));
            _resourceInfoPopup.transform.SetAsLastSibling();
            FitToScreen();
        }

        private void FitToScreen()
        {
            if (_layout == null) return;
            var safe = Screen.safeArea;
            var size = _canvasRect.rect.size;
            if (_lastSafe == safe && _lastCanvasSize == size) return;
            _lastSafe = safe;
            _lastCanvasSize = size;
            var screen = new Vector2(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
            var safeFraction = safe.size / screen;
            var center = safe.center / screen;
            _layout.anchorMin = _layout.anchorMax = center;
            var available = Vector2.Scale(size, safeFraction);
            var scale = Mathf.Min(1f, available.x / 2110f, available.y / 1030f);
            _layout.localScale = new Vector3(scale, scale, 1f);
        }

        private void BuildSummary(RectTransform panel)
        {
            _summary = Picture("Quest Summary", panel, new(1468f, 60f), new(0f, 289f), _art.Summary).rectTransform;
            _summaryLabel = Label("Completed Quest Count", _summary, new(218f, 44f), new(-600f, 0f), 24, string.Empty);
            const float firstDot = -480f;
            const float spacing = 39f;
            var trackWidth = spacing * (RowCount - 1);
            Picture("Quest Summary Track", _summary, new(trackWidth, 3f), new(firstDot + trackWidth * .5f, 0f),
                color: TrackColor);
            _summaryFill = Picture("Completed Quest Track", _summary, new(trackWidth, 3f), new(firstDot, 0f),
                color: new Color32(0x3b, 0xbd, 0xdd, 255));
            _summaryFill.rectTransform.pivot = new Vector2(0f, .5f);
            for (var i = 0; i < _dots.Length; i++)
                _dots[i] = Picture($"Quest Progress Dot {i + 1}", _summary, new(23f, 23f),
                    new(firstDot + spacing * i, 0f), _art.DarkDot);

            var timer = Rect("Quest Reset Timer", _summary, new(454f, 44f), new(490f, 0f));
            Picture("Timer Divider", timer, new(2f, 35f), new(-220f, 0f), color: TrackColor);
            Picture("Timer Icon", timer, new(31f, 31f), new(-190f, 0f),
                GlassUiStyle.Sprite("UI/Generated/Arena/arena_clock"), preserveAspect: true);
            _timer = Label("Reset Countdown", timer, new(391f, 44f), new(22f, 0f), 23,
                string.Empty, TextAlignmentOptions.MidlineRight);
        }

        private void BuildRows(RectTransform panel)
        {
            var viewport = Picture("Quest Scroll Viewport", panel, ViewportSize, new(0f, -75f),
                color: Color.clear).rectTransform;
            viewport.GetComponent<Image>().raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();

            var content = Rect("Quest Scroll Content", viewport, ViewportSize, Vector2.zero);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f, 1f);
            _scroll = viewport.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = viewport;
            _scroll.content = content;
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 48f;
            for (var i = 0; i < _rows.Length; i++)
            {
                var frame = Picture($"Reward Row {i + 1}", content, RowSize, Vector2.zero, _art.ActiveRow);
                var row = frame.rectTransform;
                row.anchorMin = row.anchorMax = new Vector2(.5f, 1f);
                row.anchoredPosition = new Vector2(0f, -RowSize.y * .5f - i * RowStep);
                _rows[i] = BuildRow(frame);
            }
        }

        private QuestRowView BuildRow(Image frame)
        {
            var row = frame.rectTransform;
            var view = new QuestRowView { Root = row, Frame = frame };
            view.IconWell = Pill("Task Icon Frame", row, new(66f, 62f), new(-683f, 0f), new(.15f, .34f, .54f));
            view.TaskIcon = Picture("Task Icon", row, new(59f, 58f), new(-683f, 0f), preserveAspect: true);
            view.Title = Label("Task Title", row, new(537f, 72f), new(-352f, 0f), 28, string.Empty);
            view.Title.textWrappingMode = TextWrappingModes.Normal;

            Pill("Progress Background", row, new(ProgressWidth, 10f), new(18f, 0f), TrackColor);
            view.ProgressFill = Pill("Progress Fill", row, new(ProgressWidth, 10f), new(18f - ProgressWidth / 2f, 0f),
                new Color32(0x0d, 0x83, 0xa6, 255));
            view.ProgressFill.rectTransform.pivot = new Vector2(0f, .5f);
            view.Progress = Label("Task Progress", row, new(175f, 54f), new(201f, 0f), 22, string.Empty,
                TextAlignmentOptions.MidlineRight);

            Picture("Reward Divider", row, new(2f, 46f), new(314f, 0f), color: TrackColor);
            view.RewardIcon = Picture("Reward Icon", row, new(52f, 47f), new(378f, 0f), preserveAspect: true);
            _resourceInfoPopup.BindRewardIcon(view.RewardIcon, ResourceInfoKind.TaskReward);
            view.Amount = Label("Reward Amount", row, new(92f, 56f), new(445f, 0f), 26,
                string.Empty, TextAlignmentOptions.Center);

            view.ActionBackground = Picture("Quest Action", row, new(208f, 58f), new(611f, 0f), GlassUiStyle.Sprite(GlassUiStyle.Button));
            view.Action = view.ActionBackground.rectTransform;
            BindButton(view.ActionBackground, () => HandleQuestAction(view));
            view.ActionLabel = Label("Claim Label", view.Action, new(170f, 46f), Vector2.zero, 26,
                string.Empty, TextAlignmentOptions.Center, GameTextRole.Button);

            var badge = Picture("Claimed Check", row, new(32f, 32f), new(-661f, -16f),
                _art.RoundMask, new Color32(0x2a, 0x7c, 0x64, 255));
            view.Check = badge.rectTransform;
            Picture("Check Icon", view.Check, new(22f, 22f), Vector2.zero,
                GlassUiStyle.Sprite(RewardIcons + "check"), preserveAspect: true);
            view.ClaimedStatus = Pill("Claimed Stamp", row, new(172f, 43f), new(611f, 0f),
                new Color32(0xd6, 0xf3, 0xdf, 255)).rectTransform;
            Label("Claimed Status", view.ClaimedStatus, new(148f, 38f), Vector2.zero, 22,
                GameText.RewardClaimed(), TextAlignmentOptions.Center).color = ClaimedInk;
            return view;
        }

        private void BuildEmptyState(RectTransform panel)
        {
            _emptyState = Picture("Quest Category Empty State", panel, new(1468f, 665f), new(0f, -72f),
                _art.Summary).rectTransform;
            _emptyIcon = Picture("Quest Category Icon", _emptyState, new(110f, 110f), new(0f, 34f), preserveAspect: true);
            Label("Quest Category Empty Label", _emptyState, new(1215f, 61f), new(0f, -64f), 27,
                GameText.QuestCategoryEmpty(), TextAlignmentOptions.Center);
        }

        private void BuildTabs(RectTransform panel)
        {
            for (var i = 0; i < _tabs.Length; i++)
            {
                var category = (Category)i;
                var definition = Categories[i];
                var button = Picture(definition.Name + " Rewards Tab", panel, new(316f, 88f),
                    new(-954f, 270f - 101f * i), color: Color.clear);
                BindButton(button, () => Select(category));
                var tab = new TabView();
                _tabs[i] = tab;
                tab.Plate = Picture("Tab Plate", button.rectTransform, new(272f, 58f), new(20f, 0f), _art.Tabs[i].Idle);
                tab.Medallion = Picture("Tab Medallion", button.rectTransform, new(81f, 81f), new(-109f, 0f), _art.Tabs[i].Medallion);
                var iconSize = category is Category.Bosses or Category.Dungeons ? 65f : 54f;
                Picture("Tab Icon", tab.Medallion.rectTransform, Vector2.one * iconSize, Vector2.zero,
                    GlassUiStyle.Sprite(definition.Icon), preserveAspect: true);
                Label("Tab Label", button.rectTransform, new(205f, 70f), new(41f, 0f), 25, definition.Label())
                    .color = SciFiTextStyle.MainText;
                tab.Badge = Picture(definition.Name + " Rewards Available Badge", button.rectTransform, new(32f, 32f),
                    new(119f, 33f), _art.RoundMask, new Color32(0x65, 0xf5, 0x9a, 255)).rectTransform;
                tab.Count = Label("Ready Quest Count", tab.Badge, new(31f, 31f), Vector2.zero, 17,
                    string.Empty, TextAlignmentOptions.Center);
                tab.Badge.gameObject.SetActive(false);
            }
        }

        private void Select(Category category)
        {
            _category = category;
            _windowAccent.color = _art.Tabs[(int)category].WindowAccent;
            for (var i = 0; i < _tabs.Length; i++)
            {
                var active = i == (int)category;
                var tab = _tabs[i];
                tab.Plate.sprite = active ? _art.Tabs[i].Selected : _art.Tabs[i].Idle;
                tab.Plate.rectTransform.sizeDelta = new Vector2(active ? 287f : 272f, active ? 66f : 58f);
                tab.Plate.rectTransform.anchoredPosition = new Vector2(active ? 26f : 20f, 0f);
                tab.Medallion.sprite = active ? _art.Tabs[i].SelectedMedallion : _art.Tabs[i].Medallion;
                tab.Medallion.rectTransform.localScale = Vector3.one * (active ? 1.11f : 1f);
            }

            RefreshQuestRows();
            Canvas.ForceUpdateCanvases();
            _scroll.StopMovement();
            _scroll.content.anchoredPosition = Vector2.zero;
        }

        private void RefreshQuestRows()
        {
            var progress = AppServices.ActivityProgress;
            var definition = Categories[(int)_category];
            var showQuests = progress != null && definition.Period.HasValue;
            _title.text = definition.Period.HasValue ? GameText.RewardsTitle() : definition.Label();
            _summary.gameObject.SetActive(showQuests);
            _scroll.gameObject.SetActive(showQuests);
            _emptyState.gameObject.SetActive(!showQuests);
            _emptyIcon.sprite = GlassUiStyle.Sprite(definition.Icon);

            if (progress == null) return;
            var dailyStart = progress.GetPeriodStartUtcTicks(ActivityPeriod.Daily);
            var weeklyStart = progress.GetPeriodStartUtcTicks(ActivityPeriod.Weekly);
            var daily = ActivityQuestCatalog.GetVisibleQuests(ActivityPeriod.Daily, dailyStart);
            var weekly = ActivityQuestCatalog.GetVisibleQuests(ActivityPeriod.Weekly, weeklyStart);
            UpdateBadge(Category.Daily, CountClaimable(daily, ActivityPeriod.Daily, progress));
            UpdateBadge(Category.Weekly, CountClaimable(weekly, ActivityPeriod.Weekly, progress));
            if (!showQuests) return;

            var period = definition.Period.Value;
            var list = period == ActivityPeriod.Daily ? daily : weekly;
            _displayedPeriodStart = period == ActivityPeriod.Daily ? dailyStart : weeklyStart;
            var count = Mathf.Min(_rows.Length, list.Length);
            var completedCount = 0;
            for (var i = 0; i < _rows.Length; i++)
            {
                _rows[i].Root.gameObject.SetActive(i < count);
                if (i >= count) continue;
                var quest = list[i];
                var current = Mathf.Min(progress.GetProgress(quest.Metric, period), quest.Target);
                var claimed = progress.IsClaimed(period, quest.Id);
                if (claimed || current >= quest.Target) completedCount++;
                UpdateRow(_rows[i], quest, current, claimed);
            }

            _summaryLabel.text = GameText.QuestCompletedCount(completedCount, count);
            _summaryFill.rectTransform.sizeDelta = new Vector2(Mathf.Max(0, completedCount - 1) * 39f, 3f);
            for (var i = 0; i < _dots.Length; i++)
            {
                _dots[i].gameObject.SetActive(i < count);
                _dots[i].sprite = i < completedCount ? _art.LitDot : _art.DarkDot;
            }

            var remaining = progress.GetTimeUntilReset(period);
            var time = remaining.ToString(remaining.Days > 0 ? @"hh\:mm" : @"hh\:mm\:ss", CultureInfo.InvariantCulture);
            _timer.text = GameText.RewardsRefresh(remaining.Days > 0 ? GameText.QuestMultiDayTime(remaining.Days, time) : time);
        }

        private void UpdateRow(QuestRowView view, ActivityQuestDefinition quest, int current, bool claimed)
        {
            var ready = !claimed && current >= quest.Target;
            view.QuestId = quest.Id;
            view.Frame.sprite = claimed ? _art.ClaimedRow : ready ? _art.ReadyRow : _art.ActiveRow;
            view.Title.text = GameText.RewardQuest(quest.Id, string.Empty);
            view.Title.color = claimed ? ClaimedInk : Ink;
            view.Progress.text = GameText.CampaignSectorMissionProgress(current, quest.Target);
            view.Progress.color = claimed ? ClaimedInk : ready ? ReadyInk : ProgressInk;
            view.ProgressFill.enabled = current > 0;
            view.ProgressFill.color = claimed ? new Color32(0x28, 0x86, 0x66, 255) :
                ready ? new Color32(0xd4, 0x96, 0x2c, 255) : new Color32(0x13, 0x9e, 0xb4, 255);
            view.ProgressFill.rectTransform.sizeDelta = new Vector2(ProgressWidth * current / quest.Target, 10f);

            view.IconWell.color = claimed ? new Color32(0x33, 0x79, 0x63, 255) : new Color32(0x26, 0x57, 0x8a, 255);
            view.TaskIcon.sprite = GlassUiStyle.Sprite("UI/Menu/Rewards/QuestIcons/" + quest.IconId);
            view.TaskIcon.color = claimed ? new Color(1f, 1f, 1f, .76f) : Color.white;
            view.RewardIcon.sprite = GlassUiStyle.Sprite(RewardSpritePath(quest.RewardKind));
            view.RewardIcon.color = claimed ? new Color(1f, 1f, 1f, .80f) : Color.white;
            var singleChest = quest.RewardKind == ActivityRewardKind.Chest && quest.RewardAmount == 1;
            view.RewardIcon.rectTransform.anchoredPosition = new Vector2(singleChest ? 411f : 378f, 0f);
            view.Amount.gameObject.SetActive(!singleChest);
            view.Amount.text = quest.RewardAmount.ToString("N0", CultureInfo.CurrentCulture);
            view.Amount.color = claimed ? ClaimedInk : Ink;

            view.Action.gameObject.SetActive(!claimed);
            view.ActionBackground.sprite = ready ? _art.GoldButton : GlassUiStyle.Sprite(GlassUiStyle.Button);
            view.ActionLabel.text = ready ? GameText.ClaimReward() : GameText.GoToQuest();
            view.ActionLabel.color = ready ? new Color32(0xff, 0xec, 0xb2, 255) : Color.white;
            view.Check.gameObject.SetActive(claimed);
            view.ClaimedStatus.gameObject.SetActive(claimed);
        }

        private void UpdateBadge(Category category, int count)
        {
            var tab = _tabs[(int)category];
            tab.Count.text = count.ToString(CultureInfo.CurrentCulture);
            tab.Badge.gameObject.SetActive(count > 0);
        }

        internal static bool HasClaimableQuest(ActivityPeriod period, ActivityProgressService progress) =>
            CountClaimable(VisibleQuests(period, progress), period, progress) > 0;

        private static int CountClaimable(IReadOnlyList<ActivityQuestDefinition> quests, ActivityPeriod period, ActivityProgressService progress)
        {
            var count = 0;
            foreach (var quest in quests)
                if (!progress.IsClaimed(period, quest.Id) && progress.GetProgress(quest.Metric, period) >= quest.Target)
                    count++;
            return count;
        }

        private static ActivityQuestDefinition[] VisibleQuests(ActivityPeriod period, ActivityProgressService progress) =>
            ActivityQuestCatalog.GetVisibleQuests(period, progress.GetPeriodStartUtcTicks(period));

        private void HandleQuestAction(QuestRowView view)
        {
            var selectedPeriod = Categories[(int)_category].Period;
            var progress = AppServices.ActivityProgress;
            if (!selectedPeriod.HasValue || progress == null || string.IsNullOrEmpty(view.QuestId)) return;

            var period = selectedPeriod.Value;
            var periodStart = progress.GetPeriodStartUtcTicks(period);
            if (periodStart != _displayedPeriodStart)
            {
                RefreshQuestRows();
                return;
            }

            foreach (var quest in ActivityQuestCatalog.GetVisibleQuests(period, periodStart))
            {
                if (!string.Equals(quest.Id, view.QuestId, StringComparison.Ordinal)) continue;
                if (progress.IsClaimed(period, quest.Id)) return;

                if (progress.GetProgress(quest.Metric, period) >= quest.Target)
                {
                    if (ActivityQuestRewards.TryClaim(period, periodStart, quest))
                        RefreshQuestRows();
                    return;
                }

                if (quest.Metric == ActivityMetric.RewardedAdsWatched)
                    AppServices.Ads?.ShowRewardedAd("reward.default");
                else
                {
                    Close();
                    MenuSceneController.OpenBattleModeSelection();
                }
                return;
            }

            RefreshQuestRows();
        }

        private static string RewardSpritePath(ActivityRewardKind kind) => kind switch
        {
            ActivityRewardKind.Crystals => RewardIcons + "reward_crystal",
            ActivityRewardKind.Chip => "UI/Common/chip_2",
            ActivityRewardKind.Chest => "UI/Weapons/bonus_box",
            _ => "UI/Shop/coin"
        };

        private void Close()
        {
            var callback = _onClosed;
            _onClosed = null;
            Destroy(gameObject);
            callback?.Invoke();
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 size, Vector2 position)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Center;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        private static Image Picture(string name, Transform parent, Vector2 size, Vector2 position,
            Sprite sprite = null, Color? color = null, bool preserveAspect = false)
        {
            var image = Rect(name, parent, size, position).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = preserveAspect;
            image.color = color ?? Color.white;
            image.raycastTarget = false;
            return image;
        }

        private static Image Stretch(string name, Transform parent, Sprite sprite, Color color)
        {
            var image = Picture(name, parent, Vector2.zero, Vector2.zero, sprite, color);
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            return image;
        }

        private static Image Pill(string name, Transform parent, Vector2 size, Vector2 position, Color color)
        {
            var image = Picture(name, parent, size, position, _art.RoundedMask, color);
            image.type = Image.Type.Sliced;
            return image;
        }

        private static TMP_Text Label(string name, Transform parent, Vector2 size, Vector2 position, int fontSize,
            string value, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, GameTextRole role = GameTextRole.Body)
        {
            var text = Rect(name, parent, size, position).gameObject.AddComponent<TextMeshProUGUI>();
            SciFiTextStyle.Apply(text, role, fontSize, alignment);
            text.text = value;
            text.color = Ink;
            text.fontStyle |= FontStyles.Bold;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }

        private static void BindButton(Image image, Action onClick)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClick());
        }
    }
}
