using System;
using System.Collections;
using System.Collections.Generic;
using Game.Core.Localization;
using Game.Data.Progression;
using Game.Data.Save;
using Game.Gameplay.Battle.Weapons;
using Game.Progression;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.App
{
    /// <summary>
    /// Blueprint-style architecture screen opened from the Architect Bureau button.
    /// The empty nodes are part of the supplied artwork and are intentionally left
    /// ready for future construction and progression content.
    /// </summary>
    public sealed partial class ArchitectScreenController : MonoBehaviour
    {
        private const string MenuResourceRoot = "UI/Menu/";
        private const string ShopResourceRoot = "UI/Shop/";
        private const string CheckmarkResource = "UI/Menu/Rewards/Icons/check";
        private const string ChevronResource = "UI/Common/chevron";
        private static readonly Color TextShadowColor = new(0.02f, 0.03f, 0.05f, 0.9f);
        private static readonly Vector2 SelectedWeaponNodePosition = new(-820f, 20f);
        // Sized to fill the enlarged rank-1/5/10 cells painted on the background.
        private static readonly Vector2 SelectedWeaponNodeSize = new(182f, 182f);
        private static readonly Vector2 EvolutionIconSize = new(185f, 157f);
        private static readonly Vector2 BlueprintChevronSize = new(83f, 83f);
        // Tall enough to stack the evolution art and its own (smaller) checkmark without
        // the two touching; plain ranks show only the full-size chevron/checkmark.
        private static readonly Vector2 EvolutionNodeHitAreaSize = new(136f, 200f);
        private static readonly Vector2 EvolutionCheckmarkSize = new(44f, 44f);
        // Per-rank because the rank-5 and rank-10 cells differ in width.
        private static readonly Vector2 EvolutionCheckmarkPositionRank5 = new(-70f, 50f);
        private static readonly Vector2 EvolutionCheckmarkPositionRank10 = new(-55f, 60f);
        private static readonly Vector2 DetailsCardSize = new(920f, 525f);
        private static readonly Vector2 DetailsCardSizeEvolution = new(1100f, 890f);
        private static readonly Vector2 DetailsArtMaxSize = new(430f, 280f);
        private static readonly Vector2 DetailsArtCenterOffset = new(0f, 130f);
        private static readonly Vector2 DetailsLeftPosition = new(-240f, 0f);
        private static readonly Vector2 DetailsRightPosition = new(240f, 0f);
        private static readonly Vector2 PurchaseButtonSize = new(290f, 85f);
        private static readonly Vector2 PurchaseIconSize = new(60f, 60f);
        private static readonly Vector2 ResetButtonSize = new(300f, 130f);
        private static readonly Vector2 ResetButtonPosition = new(750f, 300f);
        private static readonly Vector2 ResetButtonIconSize = new(50f, 50f);
        private static readonly Vector2 BlueprintBalanceSize = new(210f, 90f);
        private static readonly Vector2 BlueprintBalanceIconSize = new(96f, 96f);
        private const float BlueprintBalanceGap = 24f;
        private static readonly Color BlueprintBalanceColor = new Color32(0x00, 0xFF, 0x00, 0xFF);
        private const string ProjectionArt = "UI/Generated/Workshop/Projection/";
        private const string CatalogArt = GlassUiStyle.PearlCatalogArt;
        private static readonly Vector2 Center = Vector2.one * .5f;
        private static readonly Vector2 BottomCenter = new(.5f, 0f);
        private static readonly Color WorkshopDisabledContentColor = new(.55f, .61f, .70f, .31f);
        private const float WorkshopCheckpointSpacing = 23f;
        private const float WorkshopCheckpointTrackHeight = 8f;
        private const float ProjectionSpacing = .1235f;
        private const float WorkshopSideMargin = .049f;
        private const float CarouselFadeEdge = 3.65f;
        private const string WorkshopUpgradeGreenHex = "236A30";
        // Artwork that carries enough empty margin to read far smaller than the rest once
        // aspect-fitted, so it gets a per-weapon boost on the detail card.
        private static readonly Dictionary<string, DetailsArtBoost> DetailsArtBoosts = new(StringComparer.Ordinal)
        {
            { "weapon.impulse", new DetailsArtBoost(1.2f, true, WeaponUpgradeBranch.None) },
            { "weapon.blaster-caset", new DetailsArtBoost(1.5f, true, WeaponUpgradeBranch.None) },
            { "weapon.mortira", new DetailsArtBoost(1.5f, true, WeaponUpgradeBranch.None) },
            { "weapon.granata", new DetailsArtBoost(1.2f, true, WeaponUpgradeBranch.None) },
            { "weapon.mine", new DetailsArtBoost(1f, true, WeaponUpgradeBranch.None) },
            { "weapon.heal", new DetailsArtBoost(1.5f, true, WeaponUpgradeBranch.None) },
            { "weapon.toxic", new DetailsArtBoost(1.5f, true, WeaponUpgradeBranch.None) },
            { "weapon.missle", new DetailsArtBoost(1.5f, true, WeaponUpgradeBranch.None) },
            { "weapon.bur", new DetailsArtBoost(1.3f, true, WeaponUpgradeBranch.None) },
            { "weapon.fire-gun", new DetailsArtBoost(1.3f, true, WeaponUpgradeBranch.None) },
            { "weapon.rail-rifle", new DetailsArtBoost(new Vector2(1.4f, 1.5f), true, WeaponUpgradeBranch.None) },
            // Only the upper branch's art needs the boost at ranks 5/10.
            { "weapon.freeze", new DetailsArtBoost(1.3f, true, WeaponUpgradeBranch.A) },
            // Base configuration only - the evolution art is already large enough.
            { "weapon.c4", new DetailsArtBoost(1.3f, false, WeaponUpgradeBranch.None) }
        };
        private const float CarouselStartCenter = -180f;

        private readonly Dictionary<string, Sprite> _sprites = new(StringComparer.Ordinal);
        private readonly List<WeaponDefinition> _items = new();
        private readonly List<SlotView> _slots = new();
        private readonly List<EvolutionIconView> _evolutionIcons = new();
        private readonly List<ChevronIconView> _chevronIcons = new();
        private readonly List<WorkshopCardView> _workshopCards = new();
        private readonly Dictionary<WeaponUpgradeBranch, List<GameObject>> _branchObjects = new();
        private Sprite _whiteSprite;
        private Sprite _carouselRing;
        private Sprite _workshopCheckpointTrack;
        private Sprite _workshopCheckpoint;
        private Sprite _workshopLitCheckpoint;
        private Transform _screenRoot;
        private RectTransform _weaponsContent;
        private RectTransform _workshopLeftPanel;
        private RectTransform _workshopRightPanel;
        private Vector2 _projectionCanvasSize;
        private Rect _projectionSafeArea = new(0f, 0f, 1f, 1f);
        private float _projectionSpacing = ProjectionSpacing;
        private RectTransform _workshopNextStatRow;
        private RectTransform _workshopNextChipRow;
        private Image _workshopNextStatIcon;
        private Action _onClosed;
        private Image _selectedWeaponNodeImage;
        private GameObject _detailsOverlay;
        private RectTransform _detailsCard;
        private TMP_Text _detailsNameText;
        private RectTransform _workshopPurchaseContent;
        private TMP_Text _workshopPurchaseItem;
        private TMP_Text _workshopPurchaseName;
        private TMP_Text _workshopPurchaseChips;
        private Image _workshopPurchaseIcon;
        private Material _workshopPearl;
        private (Button Button, TMP_Text Price, Image Icon) _workshopConfirmation;
        private (string WeaponId, int TargetRank, WeaponUpgradeCost Cost, bool UseCrystals) _workshopPurchase;
        private RectTransform _detailsDescriptionViewport;
        private ScrollRect _detailsDescriptionScroll;
        private TMP_Text _detailsDescriptionText;
        private Image _detailsArtImage;
        private Image _detailsOwnedCheckmark;
        private TMP_Text _detailsPrimaryStatLabel;
        private Image _detailsPrimaryStatIcon;
        private TMP_Text _detailsDamageText;
        private TMP_Text _detailsSecondaryStatLabel;
        private TMP_Text _detailsUsesText;
        private TMP_Text _detailsCoinPriceText;
        private TMP_Text _detailsCrystalPriceText;
        private Button _detailsCoinBuyButton;
        private Button _detailsCrystalBuyButton;
        private Button _detailsResetButton;
        private TMP_Text _blueprintBalanceText;
        private int _selectedWeaponIndex;
        private Vector2 _carouselDragStart;
        private float _carouselScroll;
        private Coroutine _carouselSnapRoutine;
        private float _carouselDragStartScroll;
        private float _carouselDragLastPosition;
        private float _carouselDragLastTime;
        private float _carouselDragVelocity;
        private bool _carouselDragMoved;
        private bool _suppressNextCarouselClick;
        private WeaponUpgradeBranch _pendingBranch;
        private WeaponUpgradePath _pendingPath;
        private string _pendingEvolutionOptionId;
        private string _selectedWorkshopEvolutionOptionId;
        private GameObject _evolutionChoiceRoot;
        private int _pendingUpgradeRank;
        private TMP_Text _workshopCurrentName;
        private TMP_Text _workshopCurrentDescription;
        private ScrollRect _workshopCurrentDescriptionScroll;
        private TMP_Text[] _workshopCurrentStats;
        private Image _workshopNextIcon;
        private TMP_Text _workshopNextName;
        private TMP_Text _workshopNextLevel;
        private TMP_Text _workshopNextDescription;
        private ScrollRect _workshopNextDescriptionScroll;
        private TMP_Text _workshopNextStatLabel;
        private TMP_Text _workshopNextStatValue;
        private TMP_Text _workshopNextChips;
        private TMP_Text _workshopNextCostLabel;
        private TMP_Text _workshopNextMaxLevelText;
        private (Button Button, TMP_Text Price, Image Icon) _workshopNextCoinPayment;
        private (Button Button, TMP_Text Price, Image Icon) _workshopNextCrystalPayment;
        private ResourceInfoPopupController _resourceInfoPopup;
        private int _selectedWorkshopCardIndex;

        private struct SlotView
        {
            public RectTransform Root;
            public Image Ring;
            public RectTransform Weapon;
            public Image WeaponImage;
            public TMP_Text Label;
            public CanvasGroup Group;
        }

        /// <summary>
        /// How much a weapon's detail-card art is enlarged, and where that applies:
        /// rank 1 always, the rank 5/10 evolutions only when <see cref="IncludesEvolutions"/>
        /// is set, and then only on <see cref="EvolutionBranch"/> unless that is
        /// <see cref="WeaponUpgradeBranch.None"/>, which means both branches.
        /// </summary>
        private readonly struct DetailsArtBoost
        {
            public DetailsArtBoost(float scale, bool includesEvolutions, WeaponUpgradeBranch evolutionBranch)
                : this(new Vector2(scale, scale), includesEvolutions, evolutionBranch)
            {
            }

            public DetailsArtBoost(Vector2 scale, bool includesEvolutions, WeaponUpgradeBranch evolutionBranch)
            {
                Scale = scale;
                IncludesEvolutions = includesEvolutions;
                EvolutionBranch = evolutionBranch;
            }

            public Vector2 Scale { get; }
            public bool IncludesEvolutions { get; }
            public WeaponUpgradeBranch EvolutionBranch { get; }

            public bool Covers(int rank, WeaponUpgradeBranch branch)
            {
                if (rank == 1)
                {
                    return true;
                }

                return IncludesEvolutions
                    && (EvolutionBranch == WeaponUpgradeBranch.None || EvolutionBranch == branch);
            }
        }

        private struct EvolutionIconView
        {
            public int Rank;
            public WeaponUpgradeBranch Branch;
            public Image Icon;
            public Image Checkmark;
        }

        private struct ChevronIconView
        {
            public int Rank;
            public WeaponUpgradeBranch Branch;
            public Image Icon;
        }

        private sealed class WorkshopCardView
        {
            public WeaponUpgradePath Path;
            public Image Frame;
            public Image Icon;
            public Button CardButton;
            public Image Lock;
            public Image[] ProgressBars;
            public GameObject Progress;
            public RectTransform ProgressTrack;
            public RectTransform ProgressFill;
        }

        private enum WorkshopParameter
        {
            None = 0,
            Core,
            Aim,
            Loadout,
            EffectScale
        }

        private readonly struct WorkshopCardDefinition
        {
            public WorkshopCardDefinition(WeaponUpgradePath path, string iconResource, string titleKey,
                string descriptionKey, WorkshopParameter parameter, int requiredRank = 1, bool isSpecial = false)
            {
                Path = path;
                IconResource = iconResource;
                TitleKey = titleKey;
                DescriptionKey = descriptionKey;
                Parameter = parameter;
                RequiredRank = requiredRank;
                IsSpecial = isSpecial;
            }

            public WeaponUpgradePath Path { get; }
            public string IconResource { get; }
            public string TitleKey { get; }
            public string DescriptionKey { get; }
            public WorkshopParameter Parameter { get; }
            public int RequiredRank { get; }
            public bool IsSpecial { get; }
        }

        private static readonly WorkshopCardDefinition[] WorkshopCardDefinitions =
        {
            new(WeaponUpgradePath.Core, "UI/Menu/Architect/core", "architect.card.core",
                "architect.detail.coreDescription", WorkshopParameter.Core),
            new(WeaponUpgradePath.Aim, "UI/Menu/Architect/aim", "architect.card.aim",
                "architect.detail.aimDescription", WorkshopParameter.Aim),
            new(WeaponUpgradePath.Loadout, "UI/Menu/Architect/loadout", "architect.card.loadout",
                "architect.detail.loadoutDescription", WorkshopParameter.Loadout),
            new(WeaponUpgradePath.Radius, "UI/Menu/Architect/radius", "architect.card.radius",
                "architect.detail.effectScaleDescription", WorkshopParameter.EffectScale),
            new(WeaponUpgradePath.None, "UI/Menu/Architect/special_5", "architect.card.special",
                string.Empty, WorkshopParameter.None, 5, true),
        };

        private readonly struct BlueprintNodeLayout
        {
            public BlueprintNodeLayout(int number, Vector2 chevronPosition, Vector2 numberPosition)
            {
                Number = number;
                ChevronPosition = chevronPosition;
                NumberPosition = numberPosition;
            }

            public int Number { get; }
            public Vector2 ChevronPosition { get; }
            public Vector2 NumberPosition { get; }
        }

        public static void Open(Action onClosed)
        {
            if (FindAnyObjectByType<ArchitectScreenController>() != null)
            {
                return;
            }

            var root = new GameObject("Architect Screen");
            root.AddComponent<ArchitectScreenController>()._onClosed = onClosed;
        }

        private void Awake()
        {
            _whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f),
                new Vector2(0.5f, 0.5f), 1f);
            BuildWorkshopDecorationSprites();
            BuildItems();
            Build();
        }

        private void BuildItems()
        {
            foreach (var weapon in PrototypeWeaponLibrary.CreateAll())
            {
                if (weapon == null
                    || !AppServices.Inventory.IsWeaponUnlocked(weapon.WeaponId)
                    || !WeaponProgressionCatalog.TryGet(weapon.WeaponId, out var progression)
                    || !WeaponCatalogAvailability.IsVisibleInWorkshop(weapon.WeaponId, progression)
                    || WeaponPresentationText.IsDropOnly(weapon))
                {
                    continue;
                }

                _items.Add(weapon);
            }
        }

        private void Build()
        {
            var canvasObject = new GameObject("Architect Canvas");
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 125;

            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            var root = canvasObject.transform;
            _screenRoot = root;
            MenuScreenInputShield.Create(root, "Architect Input Shield");
            _resourceInfoPopup = ResourceInfoPopupController.Create(root, workshopStyle: true);
            CreateImage("Architect Blueprint", root, Vector2.zero, Vector2.one, Center, Vector2.zero,
                Vector2.zero, ProjectionArt + "projection_hangar", false, Color.white);

            BuildTopBar(root);
            _weaponsContent = CreateStretchedRect("Architect Weapons Content", root);
            BuildWorkshopLayout(_weaponsContent);
            RefreshWorkshopProjectionLayout();
            BuildWeaponCarousel(_weaponsContent);
            HideWeaponDetails();
        }

        private static RectTransform CreateStretchedRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private void BuildWorkshopLayout(Transform root)
        {
            BuildWorkshopSidePanels(root);

            for (var i = 0; i < WorkshopCardDefinitions.Length; i++)
            {
                var definition = WorkshopCardDefinitions[i];
                var cardIndex = i;
                var card = CreateTransparentButton($"Architect Upgrade Card {i}", root,
                    Center, Center, Center, new Vector2(153f, 153f), Vector2.zero, () => ShowWorkshopCard(cardIndex));
                var frame = CreateImage("Frame", card, Vector2.zero, Vector2.one, Center, Vector2.zero, Vector2.zero,
                    ProjectionArt + "module_socket", true, Color.white).GetComponent<Image>();
                var cardButton = card.GetComponent<Button>();
                cardButton.targetGraphic = frame;
                cardButton.transition = Selectable.Transition.ColorTint;
                var colors = CreateButtonColors();
                colors.disabledColor = Color.white;
                cardButton.colors = colors;
                var icon = CreateImage($"Architect Upgrade Icon {i}", card, new Vector2(.236f, .30f),
                    new Vector2(.764f, .825f), Center, Vector2.zero, Vector2.zero,
                    definition.IconResource, true, Color.white).GetComponent<Image>();
                var progress = CreateRect("Checkpoint Progress", card, new Vector2(.5f, .245f),
                    new Vector2(.5f, .245f), Center, new Vector2(98f, 28f), Vector2.zero);
                var track = CreatePanel("Checkpoint Track", progress, Center, Center, Center,
                    Vector2.zero, Vector2.zero, new Color(.64f, .52f, 1f, .64f));
                var fill = CreatePanel("Lit Track", progress, Center, Center, new Vector2(0f, .5f),
                    Vector2.zero, Vector2.zero, Color.white);
                track.sprite = fill.sprite = _workshopCheckpointTrack;
                track.raycastTarget = fill.raycastTarget = false;
                var bars = new Image[4];
                for (var barIndex = 0; barIndex < bars.Length; barIndex++)
                {
                    var bar = CreatePanel($"Architect Upgrade Progress {i} {barIndex}", progress,
                        Center, Center, Center, new Vector2(27f, 27f), Vector2.zero, Color.white);
                    bar.sprite = _workshopCheckpoint;
                    bar.raycastTarget = false;
                    bars[barIndex] = bar;
                }

                var lockImage = CreateImage($"Architect Upgrade Lock {i}", card,
                    new Vector2(.27f, .27f), new Vector2(.73f, .73f), Center, Vector2.zero, Vector2.zero,
                    "UI/Generated/Campaign/SectorView/planet-lock", true, Color.white).GetComponent<Image>();
                lockImage.raycastTarget = false;
                var lockOutline = lockImage.gameObject.AddComponent<Outline>();
                lockOutline.effectColor = new Color(.35f, .84f, 1f, .9f);
                lockOutline.effectDistance = new Vector2(2f, -2f);
                lockImage.gameObject.SetActive(false);

                _workshopCards.Add(new WorkshopCardView
                {
                    Path = definition.Path,
                    Frame = frame,
                    Icon = icon,
                    CardButton = cardButton,
                    Lock = lockImage,
                    ProgressBars = bars,
                    Progress = progress.gameObject,
                    ProgressTrack = track.rectTransform,
                    ProgressFill = fill.rectTransform
                });
            }
        }

        private static RectTransform WorkshopRegion(string name, Component parent, float left, float bottom,
            float right, float top) => CreateRect(name, parent, new Vector2(left, bottom), new Vector2(right, top),
                Center, Vector2.zero, Vector2.zero);

        private void ApplyWorkshopPanel(Image image)
        {
            image.sprite = GlassUiStyle.Sprite(SatinMenuStyle.LargePanel);
            image.type = Image.Type.Simple;
            image.preserveAspect = false;
            image.raycastTarget = false;
            image.color = Color.white;
            image.material = _workshopPearl;
        }

        private static void AddWorkshopDivider(RectTransform parent, float y, float right)
        {
            var line = SatinMenuStyle.Detail(parent, "Title Divider", new(.076f, y), new(right, y),
                new Color32(105, 177, 244, 196));
            line.rectTransform.sizeDelta = new Vector2(0f, 2f);
        }

        private RectTransform WorkshopPanel(Transform root, string name, float dividerEnd)
        {
            var panel = WorkshopRegion(name + " Panel", root, 0f, 0f, 1f, 1f);
            ApplyWorkshopPanel(WorkshopRegion(name + " Frame", panel, 0f, 0f, 1f, 1f).gameObject.AddComponent<Image>());
            AddWorkshopDivider(panel, .8f, dividerEnd);
            return panel;
        }

        private static (Image Icon, TMP_Text Label, TMP_Text Value) WorkshopStat(RectTransform root,
            Sprite icon, string label, int size = 26)
        {
            root.gameObject.AddComponent<StarAtlasPlaque>().raycastTarget = false;
            var stat = GlassUiStyle.BuildPearlStatContent(root, icon, label, size, 38);
            stat.Label.color = stat.Value.color = SatinMenuStyle.Ink;
            return stat;
        }

        private TMP_Text WorkshopLabel(string name, Component parent, float left, float bottom, float right,
            float top, int size, GameTextRole role, string value = "", TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var label = CreateText(name, parent, new Vector2(left, bottom), new Vector2(right, top), Center,
                Vector2.zero, Vector2.zero, size, alignment, value, role);
            ApplyWorkshopPearlText(label, role, size, alignment);
            label.enableAutoSizing = true;
            label.fontSizeMin = size * .65f;
            label.fontSizeMax = size;
            label.raycastTarget = false;
            return label;
        }

        private static void ApplyWorkshopPearlText(TMP_Text label, GameTextRole role, int size, TextAlignmentOptions alignment)
        {
            SciFiTextStyle.ApplyPearlCatalog(label, role, size, alignment);
            label.color = SatinMenuStyle.Ink;
            if (label.TryGetComponent<Shadow>(out var shadow))
                shadow.enabled = false;
        }

        private void BuildWorkshopSidePanels(Transform root)
        {
            var shader = Resources.Load<Shader>("UI/Generated/Bosses/SteelTable/map-glass");
            if (shader != null && shader.isSupported)
            {
                _workshopPearl = new Material(shader) { name = "Workshop Pearl" };
                _workshopPearl.SetFloat("_PearlOnly", 1f);
            }
            var leftPanel = _workshopLeftPanel = WorkshopPanel(root, "Architect Current Weapon", .924f);
            _workshopCurrentName = WorkshopLabel("Architect Current Weapon Name", leftPanel,
                .075f, .818f, .925f, .95f, 48, GameTextRole.Button);
            _workshopCurrentDescription = CreateWorkshopDescriptionScroll("Architect Current Weapon Description",
                leftPanel, new Vector2(.075f, .477f), new Vector2(.925f, .76f), 28, out _workshopCurrentDescriptionScroll);
            ApplyWorkshopPearlText(_workshopCurrentDescription, GameTextRole.Body, 28, TextAlignmentOptions.TopLeft);
            _workshopCurrentDescription.enableAutoSizing = false;
            _workshopCurrentStats = new TMP_Text[4];
            var stats = new[] { "Damage", "Accuracy", "Ammo", "Radius" };
            for (var i = 0; i < stats.Length; i++)
            {
                var column = i % 2;
                var left = .05f + column * .465f;
                var bottom = i < 2 ? .288f : .077f;
                var chip = WorkshopRegion("Architect Current " + stats[i], leftPanel, left, bottom, left + .435f, bottom + .166f);
                _workshopCurrentStats[i] = WorkshopStat(chip, GlassUiStyle.PearlStatIcon(i),
                    GameText.Localized("architect.detail.stat" + stats[i], string.Empty)).Value;
            }

            var rightPanel = _workshopRightPanel = WorkshopPanel(root, "Architect Next Upgrade", .67f);
            _workshopNextName = WorkshopLabel("Architect Next Upgrade Name", rightPanel,
                .075f, .818f, .69f, .95f, 48, GameTextRole.Button);
            _workshopNextLevel = WorkshopLabel("Architect Next Upgrade Level", rightPanel,
                .075f, .694f, .68f, .768f, 28, GameTextRole.Button);
            _workshopNextLevel.richText = true;
            _workshopNextIcon = CreateImage("Architect Selected Upgrade Icon", rightPanel, new Vector2(.695f, .73f),
                new Vector2(.93f, .965f), Center, Vector2.zero, Vector2.zero, string.Empty, true, Color.white).GetComponent<Image>();
            _workshopNextDescription = CreateWorkshopDescriptionScroll("Architect Next Upgrade Description",
                rightPanel, new Vector2(.075f, .477f), new Vector2(.925f, .672f), 27, out _workshopNextDescriptionScroll);
            ApplyWorkshopPearlText(_workshopNextDescription, GameTextRole.Body, 27, TextAlignmentOptions.TopLeft);
            _workshopNextDescription.enableAutoSizing = false;

            _workshopNextStatRow = WorkshopRegion("Upgrade Stat Section", rightPanel, .05f, .288f, .485f, .454f);
            (_workshopNextStatIcon, _workshopNextStatLabel, _workshopNextStatValue) =
                WorkshopStat(_workshopNextStatRow, null, string.Empty);
            _workshopNextStatIcon.name = "Architect Selected Upgrade Stat Icon";
            _workshopNextStatLabel.name = "Architect Selected Upgrade Stat Label";
            _workshopNextStatValue.name = "Architect Selected Upgrade Stat Value";
            _workshopNextStatValue.richText = true;

            _workshopNextChipRow = WorkshopRegion("Required Chips Section", rightPanel, .515f, .288f, .95f, .454f);
            var chips = WorkshopStat(_workshopNextChipRow, LoadSprite("UI/Common/chip_2"),
                GameText.Localized("architect.requiredChips", string.Empty), 23);
            chips.Icon.name = "Architect Required Chips Icon";
            chips.Label.name = "Architect Required Chips Label";
            _workshopNextChips = chips.Value;
            _workshopNextChips.name = "Architect Required Chips Value";
            _resourceInfoPopup.BindResourceIcon(chips.Icon, ResourceInfoKind.Chips);

            _workshopNextCostLabel = WorkshopLabel("Architect Upgrade Cost Label", rightPanel,
                .06f, .198f, .94f, .278f, 30, GameTextRole.Button,
                GameText.Localized("architect.upgradeButton", string.Empty), TextAlignmentOptions.Center);
            _workshopNextCoinPayment = CreateWorkshopPaymentButton(
                WorkshopRegion("Architect Upgrade Coins", rightPanel, .05f, .077f, .485f, .194f),
                false, () => ShowUpgradeConfirmation(false));
            _workshopNextCrystalPayment = CreateWorkshopPaymentButton(
                WorkshopRegion("Architect Upgrade Crystals", rightPanel, .515f, .077f, .95f, .194f),
                true, () => ShowUpgradeConfirmation(true));
            _workshopNextMaxLevelText = WorkshopLabel("Architect Upgrade Max Level", rightPanel,
                .07f, .065f, .93f, .204f, 24, GameTextRole.Body, alignment: TextAlignmentOptions.Center);
            _workshopNextMaxLevelText.textWrappingMode = TextWrappingModes.Normal;
            _workshopNextMaxLevelText.gameObject.SetActive(false);
        }

        private (Button Button, TMP_Text Price, Image Icon) CreateWorkshopPaymentButton(
            RectTransform rect, bool useCrystals, Action onClick, bool confirmation = false)
        {
            var plate = rect.gameObject.AddComponent<StarAtlasPlaque>();
            plate.Surface = useCrystals ? StarAtlasPlaque.Finish.Ice : StarAtlasPlaque.Finish.Amber;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            var colors = CreateButtonColors();
            colors.disabledColor = new Color(1f, 1f, 1f, .28f);
            button.colors = colors;
            button.onClick.AddListener(() => onClick());
            var icon = CreateImage(rect.name + " Icon", rect, new Vector2(confirmation ? .54f : .12f, .12f),
                new Vector2(confirmation ? .70f : .36f, .88f), Center, Vector2.zero, Vector2.zero,
                ShopResourceRoot + (useCrystals ? "vip_coin" : "coin"), true, Color.white).GetComponent<Image>();
            icon.raycastTarget = false;
            var price = WorkshopLabel(rect.name + " Price", rect, confirmation ? .7f : .37f, .07f, .91f, .93f,
                36, GameTextRole.Button, alignment: TextAlignmentOptions.Center);
            return (button, price, icon);
        }

        private static void SetPaymentState((Button Button, TMP_Text Price, Image Icon) payment,
            int amount, bool available)
        {
            payment.Price.text = amount.ToString();
            payment.Button.interactable = available;
            payment.Price.color = available ? SatinMenuStyle.Ink : new Color32(71, 88, 112, 255);
            payment.Icon.color = available ? Color.white : new Color(1f, 1f, 1f, .52f);
        }

        private void ShowWorkshopCard(int cardIndex)
        {
            if (_selectedWeaponIndex < 0 || _selectedWeaponIndex >= _items.Count
                || cardIndex < 0 || cardIndex >= WorkshopCardDefinitions.Length)
            {
                return;
            }

            var card = WorkshopCardDefinitions[cardIndex];
            var weapon = _items[_selectedWeaponIndex];
            if (!WeaponProgressionCatalog.TryGet(weapon.WeaponId, out var progression) || progression == null)
            {
                return;
            }

            var progress = AppServices.SaveService.Current.inventory.GetOrCreateWeaponProgress(weapon.WeaponId);
            var lockedReason = WorkshopCardLockReason(card, progression, progress);
            if (lockedReason != null)
            {
                _resourceInfoPopup.ShowMessage(
                    GameText.Localized(card.TitleKey, string.Empty),
                    lockedReason);
                return;
            }

            if (card.IsSpecial)
            {
                if (progression != null)
                {
                    var specialRank = ResolveWorkshopSpecialRank(progression, progress);
                    var options = progression.GetEvolutionOptions(specialRank);
                    if (options.Count > 1 && progress.rank >= specialRank
                        && !TryResolveWorkshopSpecialOption(progression, progress, specialRank, out _))
                    {
                        // The modal is a transient choice. Keep the previously selected
                        // card visible until the player actually chooses an evolution.
                        ShowEvolutionChoiceModal(weapon, specialRank, options);
                        return;
                    }
                }
            }

            _selectedWorkshopCardIndex = cardIndex;
            RefreshWorkshopCards();
            RefreshWorkshopSidePanels();
            RefreshWorkshopDescriptionScrolls();
        }

        private void RefreshWorkshopCards()
        {
            if (_workshopCards.Count == 0 || _selectedWeaponIndex < 0 || _selectedWeaponIndex >= _items.Count)
            {
                return;
            }

            var weapon = _items[_selectedWeaponIndex];
            if (!WeaponProgressionCatalog.TryGet(weapon.WeaponId, out var definition) || definition == null)
            {
                return;
            }

            var progress = AppServices.SaveService.Current.inventory.GetOrCreateWeaponProgress(weapon.WeaponId);
            EnsureSelectedWorkshopCardIsVisible(definition, progress);
            for (var i = 0; i < _workshopCards.Count; i++)
            {
                var view = _workshopCards[i];
                var cardDefinition = WorkshopCardDefinitions[i];
                view.Path = cardDefinition.Path;
                view.CardButton.gameObject.SetActive(true);
                var currentSpecialRank = cardDefinition.IsSpecial ? ResolveWorkshopSpecialRank(definition, progress) : 0;
                var isAvailable = WorkshopCardLockReason(cardDefinition, definition, progress) == null;
                var specialRank = cardDefinition.IsSpecial ? currentSpecialRank : 0;
                if (cardDefinition.IsSpecial && specialRank == 0)
                {
                    specialRank = definition.GetEvolutionOptions(10).Count > 0 ? 10 : 5;
                }
                var specialPurchaseLimit = cardDefinition.IsSpecial
                    ? definition.GetSpecialPurchaseLimit(specialRank)
                    : 0;
                var presentation = WorkshopCardPresentationStateResolver.Resolve(
                    cardDefinition.IsSpecial, isAvailable, specialPurchaseLimit);
                var isDisabled = !isAvailable;
                var selected = _selectedWorkshopCardIndex == i && !isDisabled;
                view.Frame.sprite = LoadSprite(ProjectionArt + (selected ? "module_socket_selected" : "module_socket"));
                view.Icon.color = isDisabled ? WorkshopDisabledContentColor : Color.white;
                view.Lock.gameObject.SetActive(isDisabled);
                var showsProgress = !isDisabled && presentation.ShowsProgressScale;
                view.Progress.SetActive(showsProgress);
                view.CardButton.interactable = true;
                view.CardButton.transition = isDisabled ? Selectable.Transition.None : Selectable.Transition.ColorTint;
                if (!showsProgress)
                    continue;

                var checkpoints = cardDefinition.IsSpecial
                    ? Mathf.Min(specialPurchaseLimit, view.ProgressBars.Length) : view.ProgressBars.Length;
                var purchasedSteps = cardDefinition.IsSpecial
                    ? definition.GetSpecialPurchaseCount(progress, specialRank)
                    : WeaponUpgradeChoiceResolver.Count(progress, cardDefinition.Path);
                var trackWidth = Mathf.Max(0, checkpoints - 1) * WorkshopCheckpointSpacing;
                view.ProgressTrack.sizeDelta = new Vector2(trackWidth, WorkshopCheckpointTrackHeight);
                view.ProgressFill.anchoredPosition = new Vector2(-trackWidth / 2f, 0f);
                view.ProgressFill.sizeDelta = new Vector2(
                    Mathf.Clamp(purchasedSteps - 1, 0, Mathf.Max(0, checkpoints - 1)) * WorkshopCheckpointSpacing,
                    WorkshopCheckpointTrackHeight);
                for (var barIndex = 0; barIndex < view.ProgressBars.Length; barIndex++)
                {
                    var dot = view.ProgressBars[barIndex];
                    dot.gameObject.SetActive(barIndex < checkpoints);
                    dot.rectTransform.anchoredPosition = new Vector2(barIndex * WorkshopCheckpointSpacing - trackWidth / 2f, 0f);
                    dot.sprite = barIndex < purchasedSteps ? _workshopLitCheckpoint : _workshopCheckpoint;
                }
            }
            PositionWorkshopCards();
        }

        internal static Vector2 WorkshopModuleAnchor(int index, int count)
        {
            var midpoint = (count - 1) * .5f;
            var step = Mathf.Min(29f, 62f / Mathf.Max(1f, midpoint));
            var angle = (index - midpoint) * step * Mathf.Deg2Rad;
            return new Vector2(.5f + .204f * Mathf.Sin(angle), .818f - .338f * (1f - Mathf.Cos(angle)));
        }

        private void PositionWorkshopCards()
        {
            var count = 0;
            foreach (var card in _workshopCards)
                if (card.CardButton.gameObject.activeSelf)
                    count++;
            var size = _weaponsContent.rect.size;
            var halfArcWidth = Mathf.Max(0f, .5f - _workshopLeftPanel.anchorMax.x);
            var diameter = Mathf.Min(size.y * .192f, size.x * halfArcWidth * (count > 5 ? .37f : .42f));
            var arcScale = Mathf.Clamp01((halfArcWidth - diameter * .45f / Mathf.Max(1f, size.x) - .009f) / .18f);
            var index = 0;
            foreach (var card in _workshopCards)
            {
                if (!card.CardButton.gameObject.activeSelf)
                    continue;
                var rect = (RectTransform)card.CardButton.transform;
                var anchor = WorkshopModuleAnchor(index++, count);
                anchor.x = Mathf.Lerp(.5f, anchor.x, arcScale);
                anchor.y = Mathf.Min(anchor.y, _projectionSafeArea.yMax - diameter * .5f / Mathf.Max(1f, size.y));
                rect.anchorMin = rect.anchorMax = anchor;
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = Vector2.one * diameter;
                card.Progress.transform.localScale = Vector3.one * (diameter / 175f);
            }
        }

        private void LateUpdate() => RefreshWorkshopProjectionLayout();

        private void RefreshWorkshopProjectionLayout()
        {
            if (_workshopLeftPanel == null || Screen.width <= 0 || Screen.height <= 0)
                return;
            var size = _weaponsContent.rect.size;
            var area = Screen.safeArea;
            var screen = new Vector2(Screen.width, Screen.height);
            var safe = area.width > 0f && area.height > 0f
                ? new Rect(area.min / screen, area.size / screen)
                : new Rect(0f, 0f, 1f, 1f);
            if (_projectionCanvasSize == size && _projectionSafeArea == safe)
                return;
            _projectionCanvasSize = size;
            _projectionSafeArea = safe;
            var headerHeight = (GlassMenuHeader.TopInset(size) + 12f) / Mathf.Max(1f, size.y);
            var bounds = WorkshopPanelBounds(safe, headerHeight);
            _workshopLeftPanel.anchorMin = bounds.min;
            _workshopLeftPanel.anchorMax = bounds.max;
            _workshopRightPanel.anchorMin = new Vector2(1f - bounds.xMax, bounds.yMin);
            _workshopRightPanel.anchorMax = new Vector2(1f - bounds.xMin, bounds.yMax);
            _projectionSpacing = Mathf.Max(.001f, Mathf.Min(ProjectionSpacing,
                (.5f - bounds.xMin) / 3.53f));
            PositionWorkshopCards();
            ApplyPage();
            RefreshWorkshopDescriptionScrolls();
        }

        internal static Rect WorkshopPanelBounds(Rect safe, float headerHeight)
        {
            // Mirror the larger inset around the fixed projector so either landscape direction has the same layout.
            var side = Mathf.Max(WorkshopSideMargin, Mathf.Max(safe.xMin, 1f - safe.xMax) + .012f);
            var width = Mathf.Min(.263f, Mathf.Max(0f, .312f - side));
            var bottom = Mathf.Max(.288f, safe.yMin + .205f);
            var top = Mathf.Min(.868f, safe.yMax - headerHeight);
            return new Rect(side, bottom, width, Mathf.Max(0f, top - bottom));
        }

        private static bool IsWorkshopCardVisible(WorkshopCardDefinition card,
            WeaponProgressionDefinition definition, SaveWeaponProgressData progress)
        {
            if (card.IsSpecial)
            {
                return definition.HasEvolutionOptions;
            }

            return WorkshopBaseStatCardStateResolver.Resolve(
                WeaponUpgradeChoiceResolver.Count(progress, card.Path),
                definition.GetBaseUpgradeLimit(card.Path)).IsSupported;
        }

        private static string WorkshopCardLockReason(WorkshopCardDefinition card,
            WeaponProgressionDefinition definition, SaveWeaponProgressData progress)
        {
            if (!IsWorkshopCardVisible(card, definition, progress))
                return GameText.Localized("architect.statUnavailable", string.Empty);

            if (card.IsSpecial)
            {
                var rank = ResolveWorkshopSpecialRank(definition, progress);
                return WorkshopSpecialCardStateResolver.Resolve(progress.rank, rank,
                    HasPurchasedWorkshopSpecial(definition, progress)).IsAvailable
                    ? null
                    : GameText.Localized("architect.currentLevel", string.Empty) + ": " + progress.rank
                        + "\n" + GameText.Localized("architect.nextLevel", string.Empty) + ": " + rank;
            }

            var target = progress.rank + 1;
            if (target > definition.MaxRank || definition.CountBaseUpgrades(progress, card.Path) >= definition.GetBaseUpgradeLimit(card.Path))
                return null;
            if (!definition.CanPurchaseBaseUpgrade(progress, card.Path))
                return GameText.Localized(WorkshopBaseStatDescriptionKeyResolver.Resolve(card.Path, definition.WeaponId), string.Empty);

            var level = WeaponUpgradeEconomy.GetFreeChoiceRequiredCommanderLevel(definition, target);
            return CommanderProgressionTable.GetLevel(AppServices.Economy.CommanderExperience) < level
                ? GameText.ResourceInsufficientLevel(level)
                : null;
        }

        private void EnsureSelectedWorkshopCardIsVisible(WeaponProgressionDefinition definition,
            SaveWeaponProgressData progress)
        {
            var selectedIndex = Mathf.Clamp(_selectedWorkshopCardIndex, 0, WorkshopCardDefinitions.Length - 1);
            if (IsWorkshopCardVisible(WorkshopCardDefinitions[selectedIndex], definition, progress))
            {
                _selectedWorkshopCardIndex = selectedIndex;
                return;
            }

            for (var i = 0; i < WorkshopCardDefinitions.Length; i++)
            {
                if (IsWorkshopCardVisible(WorkshopCardDefinitions[i], definition, progress))
                {
                    _selectedWorkshopCardIndex = i;
                    return;
                }
            }
        }

        private void RefreshWorkshopSidePanels()
        {
            if (_selectedWeaponIndex < 0 || _selectedWeaponIndex >= _items.Count)
            {
                return;
            }

            var weapon = _items[_selectedWeaponIndex];
            if (!WeaponProgressionCatalog.TryGet(weapon.WeaponId, out var definition) || definition == null)
            {
                return;
            }

            var progress = AppServices.SaveService.Current.inventory.GetOrCreateWeaponProgress(weapon.WeaponId);
            _workshopCurrentName.text = WeaponDisplayNames.Get(weapon.WeaponId);
            _workshopCurrentDescription.text = WeaponUpgradePresentation.GetCurrentDescription(weapon, definition, progress);
            RefreshCurrentWorkshopStats(weapon, definition, progress);

            var selectedIndex = Mathf.Clamp(_selectedWorkshopCardIndex, 0, WorkshopCardDefinitions.Length - 1);
            var selectedCard = WorkshopCardDefinitions[selectedIndex];
            _workshopNextStatRow.gameObject.SetActive(!selectedCard.IsSpecial);
            if (!selectedCard.IsSpecial)
                _workshopNextStatIcon.sprite = GlassUiStyle.PearlStatIcon((int)selectedCard.Parameter - 1);
            var baseCardState = !selectedCard.IsSpecial
                ? WorkshopBaseStatCardStateResolver.Resolve(
                    WeaponUpgradeChoiceResolver.Count(progress, selectedCard.Path),
                    definition.GetBaseUpgradeLimit(selectedCard.Path))
                : default;
            var isBasePathMaxed = !selectedCard.IsSpecial && baseCardState.IsAtMaximum;
            _workshopNextLevel.gameObject.SetActive(!selectedCard.IsSpecial);
            var nextWeaponRank = progress.rank < definition.MaxRank ? progress.rank + 1 : progress.rank;
            _workshopNextIcon.sprite = LoadSprite(selectedCard.IconResource);
            _workshopNextIcon.enabled = true;
            _workshopNextName.text = selectedCard.Parameter == WorkshopParameter.EffectScale
                ? GameText.Localized("architect.card.radius", string.Empty)
                : selectedCard.Parameter == WorkshopParameter.Loadout
                    ? GameText.Localized("architect.detail.loadoutTitle", string.Empty)
                : GameText.Localized(selectedCard.TitleKey, string.Empty);
            _workshopNextLevel.text = selectedCard.IsSpecial
                ? progress.rank < selectedCard.RequiredRank
                    ? ResolveWorkshopLevelText(progress.rank, selectedCard.RequiredRank)
                    : GameText.LevelLabel() + " " + progress.rank
                : ResolveWorkshopLevelText(baseCardState.CurrentLevel, baseCardState.NextLevel,
                    !baseCardState.IsAtMaximum);
            _workshopNextDescription.text = selectedCard.IsSpecial
                ? ResolveWorkshopSpecialDescription(definition, progress)
                : GameText.Localized(
                    WorkshopBaseStatDescriptionKeyResolver.Resolve(selectedCard.Path, weapon.WeaponId),
                    string.Empty);

            if (selectedCard.IsSpecial)
            {
                var specialRank = ResolveWorkshopSpecialRank(definition, progress);
                if (specialRank == 0)
                {
                    _workshopNextIcon.sprite = LoadSprite(selectedCard.IconResource);
                    _workshopNextIcon.enabled = _workshopNextIcon.sprite != null;
                    _workshopNextName.text = GameText.Localized("architect.card.special", string.Empty);
                    _workshopNextDescription.text = ResolveWorkshopSpecialDescription(definition, progress);
                    _workshopNextStatLabel.text = string.Empty;
                    _workshopNextStatValue.text = string.Empty;
                    SetWorkshopUpgradeCostVisible(false);
                    _workshopNextMaxLevelText.text = GameText.Localized("architect.maxLevelReached", string.Empty);
                    _workshopNextMaxLevelText.gameObject.SetActive(true);
                    return;
                }

                var options = definition.GetEvolutionOptions(specialRank);
                var hasSelectedOption = TryResolveWorkshopSpecialOption(definition, progress, specialRank, out var option);
                var hasPurchasedSpecial = WeaponEvolutionSelectionResolver.TryGetChoice(
                    definition, progress, specialRank, out _);
                var hasOptions = options.Count > 0;
                _workshopNextIcon.sprite = hasSelectedOption
                    ? LoadSprite(WeaponEvolutionIconResolver.ResolveEvolutionIconResource(weapon.IconId, specialRank, option.LegacyBranch))
                    : LoadSprite(selectedCard.IconResource);
                _workshopNextName.text = GameText.Localized("architect.card.special", string.Empty);
                _workshopNextDescription.text = hasSelectedOption
                    ? GameText.WeaponEvolutionDescription(option.Id, string.Empty)
                    : ResolveWorkshopSpecialDescription(definition, progress);
                _workshopNextStatLabel.text = string.Empty;
                _workshopNextStatValue.text = string.Empty;
                var specialCost = default(WeaponUpgradeCost);
                var specialHasCost = hasOptions && WeaponUpgradeEconomy.TryGetSpecialCost(
                    progress.rank + 1, specialRank, !hasPurchasedSpecial, out specialCost);
                RefreshWorkshopUpgradeCost(progress, specialCost, specialHasCost, progress.rank >= specialRank);
                return;
            }

            if (isBasePathMaxed)
            {
                var maximumValue = ResolveWorkshopParameterValue(weapon, definition, progress, selectedCard.Parameter);
                _workshopNextStatLabel.text = ResolveWorkshopParameterLabel(selectedCard.Parameter, weapon.WeaponId);
                _workshopNextStatValue.text = FormatWorkshopValue(maximumValue);
                SetWorkshopUpgradeCostVisible(false);
                _workshopNextMaxLevelText.text = GameText.Localized("architect.maxLevelReached", string.Empty);
                _workshopNextMaxLevelText.gameObject.SetActive(true);
                return;
            }

            if (selectedCard.Parameter != WorkshopParameter.None)
            {
                var fromValue = ResolveWorkshopParameterValue(weapon, definition, progress, selectedCard.Parameter);
                var toValue = ResolveWorkshopParameterValue(weapon, definition, progress, selectedCard.Parameter, 1);
                _workshopNextStatLabel.text = ResolveWorkshopParameterLabel(selectedCard.Parameter, weapon.WeaponId);
                _workshopNextStatValue.text = FormatWorkshopValue(fromValue)
                    + "  <color=#" + WorkshopUpgradeGreenHex + ">→ " + FormatWorkshopValue(toValue) + "</color>";
            }
            else
            {
                _workshopNextStatLabel.text = string.Empty;
                _workshopNextStatValue.text = string.Empty;
            }

            WeaponUpgradeCost cost = default;
            var hasCost = progress.rank < definition.MaxRank && nextWeaponRank > 1
                && WeaponUpgradeEconomy.TryGetCost(nextWeaponRank, selectedCard.Path, out cost);
            RefreshWorkshopUpgradeCost(progress, cost, hasCost, true);
        }

        private void RefreshWorkshopUpgradeCost(SaveWeaponProgressData progress, WeaponUpgradeCost cost,
            bool hasCost, bool canOpen)
        {
            SetWorkshopUpgradeCostVisible(hasCost);
            if (!hasCost)
            {
                return;
            }

            _workshopNextChips.text = GameText.WorkshopChipProgress(progress.blueprints, cost.Blueprints);
            _workshopNextChips.color = progress.blueprints >= cost.Blueprints
                ? new Color32(38, 106, 36, 255) : new Color32(155, 42, 36, 255);
            SetPaymentState(_workshopNextCoinPayment, cost.Credits,
                canOpen && CanPayWorkshopPrice(cost, progress.blueprints, false));
            SetPaymentState(_workshopNextCrystalPayment, cost.Crystals,
                canOpen && CanPayWorkshopPrice(cost, progress.blueprints, true));
        }

        private void SetWorkshopUpgradeCostVisible(bool visible)
        {
            _workshopNextChipRow.gameObject.SetActive(visible);
            _workshopNextCostLabel.gameObject.SetActive(visible);
            _workshopNextCoinPayment.Button.gameObject.SetActive(visible);
            _workshopNextCrystalPayment.Button.gameObject.SetActive(visible);
            _workshopNextMaxLevelText.gameObject.SetActive(false);
        }

        private static string ResolveWorkshopSpecialDescription(WeaponProgressionDefinition definition,
            SaveWeaponProgressData progress)
        {
            if (definition == null || progress == null)
            {
                return GameText.Localized("architect.card.special", string.Empty);
            }

            var branch = (WeaponUpgradeBranch)progress.branch;
            var description = WeaponUpgradePresentation.GetActiveEvolutionText(definition, progress.rank, branch);
            return string.IsNullOrWhiteSpace(description)
                ? GameText.Localized("architect.card.special", string.Empty)
                : description;
        }

        private static int ResolveWorkshopSpecialRank(WeaponProgressionDefinition definition, SaveWeaponProgressData progress)
        {
            if (definition.GetEvolutionOptions(5).Count > 0
                && definition.GetSpecialPurchaseCount(progress, 5) < definition.GetSpecialPurchaseLimit(5)) return 5;
            if (definition.GetEvolutionOptions(10).Count > 0
                && definition.GetSpecialPurchaseCount(progress, 10) < definition.GetSpecialPurchaseLimit(10)) return 10;
            return 0;
        }

        private static bool HasPurchasedWorkshopSpecial(WeaponProgressionDefinition definition,
            SaveWeaponProgressData progress)
        {
            return definition != null && progress != null
                && (definition.GetSpecialPurchaseCount(progress, 5) > 0
                    || definition.GetSpecialPurchaseCount(progress, 10) > 0);
        }

        private static bool CanOpenBaseUpgrade(WeaponProgressionDefinition definition, SaveWeaponProgressData progress,
            WeaponUpgradePath path, int targetRank)
        {
            var commanderLevel = CommanderProgressionTable.GetLevel(AppServices.Economy.CommanderExperience);
            return definition.CanPurchaseBaseUpgrade(progress, path)
                && targetRank <= 10
                && targetRank <= WeaponUpgradeEconomy.GetMaxRankForCommanderLevel(definition, commanderLevel)
                && commanderLevel >= WeaponUpgradeEconomy.GetFreeChoiceRequiredCommanderLevel(definition, targetRank);
        }

        private void RefreshCurrentWorkshopStats(WeaponDefinition weapon, WeaponProgressionDefinition definition,
            SaveWeaponProgressData progress)
        {
            for (var i = 0; i < _workshopCurrentStats.Length; i++)
                _workshopCurrentStats[i].text = FormatWorkshopValue(
                    ResolveWorkshopParameterValue(weapon, definition, progress, (WorkshopParameter)(i + 1)));
        }

        private static float ResolveWorkshopParameterValue(WeaponDefinition weapon,
            WeaponProgressionDefinition definition, SaveWeaponProgressData progress,
            WorkshopParameter parameter, int extraPurchases = 0)
        {
            switch (parameter)
            {
                case WorkshopParameter.Core:
                    return WeaponUpgradeChoiceResolver.ResolveValue(weapon, definition, progress,
                        WeaponUpgradePath.Core, extraPurchases);
                case WorkshopParameter.Aim:
                    return WeaponUpgradeChoiceResolver.ResolveValue(weapon, definition, progress,
                        WeaponUpgradePath.Aim, extraPurchases);
                case WorkshopParameter.Loadout:
                    return WeaponUpgradeChoiceResolver.ResolveValue(weapon, definition, progress,
                        WeaponUpgradePath.Loadout, extraPurchases);
                case WorkshopParameter.EffectScale:
                    return WeaponUpgradeChoiceResolver.ResolveValue(weapon, definition, progress,
                        WeaponUpgradePath.Radius, extraPurchases);
                default:
                    return 0f;
            }
        }

        private string ResolveWorkshopParameterLabel(WorkshopParameter parameter, string weaponId)
        {
            return parameter switch
            {
                WorkshopParameter.Core when weaponId == "weapon.grounder" =>
                    GameText.Localized("architect.detail.statDuration", string.Empty),
                WorkshopParameter.Core when weaponId == "weapon.heal" =>
                    GameText.Localized("architect.detail.statHealingPercent", string.Empty),
                WorkshopParameter.Core => GameText.Localized("architect.detail.statDamage", string.Empty),
                WorkshopParameter.Aim => GameText.Localized("architect.detail.statAccuracy", string.Empty),
                WorkshopParameter.Loadout => GameText.Localized("architect.detail.statAmmo", string.Empty),
                WorkshopParameter.EffectScale => GameText.Localized("architect.detail.statRadius", string.Empty),
                _ => string.Empty
            };
        }

        private string ResolveWorkshopLevelText(int currentRank, int selectedRank, bool showTarget = true)
        {
            if (!showTarget || currentRank == selectedRank)
            {
                return GameText.LevelLabel() + " " + currentRank;
            }

            return GameText.LevelLabel() + " " + currentRank
                + "  <color=#" + WorkshopUpgradeGreenHex + ">→ " + selectedRank + "</color>";
        }

        private static string FormatWorkshopValue(float value)
        {
            return value < 0f ? "∞" : Mathf.Abs(value - Mathf.Round(value)) < 0.01f
                ? Mathf.RoundToInt(value).ToString()
                : value.ToString("0.0");
        }

        /// <summary>
        /// Sits on the blueprint background above the rank-1 weapon node, between the
        /// tree and the title panel.
        /// </summary>
        private void BuildResetButton(Transform root)
        {
            var button = CreateImageButton("Architect Reset Upgrade", root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                ResetButtonSize, ResetButtonPosition, ShopResourceRoot + "btn_red", ResetSelectedWeaponUpgrade);
            button.GetComponent<Image>().preserveAspect = false;
            _detailsResetButton = button.GetComponent<Button>();
            CreateImage("Architect Reset Upgrade Icon", button, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), ResetButtonIconSize, new Vector2(48f, 0f), "UI/Common/reset_btn2", true, Color.white);
            var resetLabel = CreateText("Architect Reset Upgrade Label", button, new Vector2(0.34f, 0f),
                new Vector2(0.95f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, 30,
                TextAlignmentOptions.Center, GameText.ResetUpgrade(), GameTextRole.Button);
            resetLabel.rectTransform.offsetMin = new Vector2(resetLabel.rectTransform.offsetMin.x, 10f);
            resetLabel.rectTransform.offsetMax = new Vector2(-30f, resetLabel.rectTransform.offsetMax.y);
            _detailsResetButton.gameObject.SetActive(false);

            BuildBlueprintBalance(root);
        }

        /// <summary>
        /// Chip balance of the selected weapon, sitting immediately left of the reset
        /// button. Unlike the button it stays visible at rank 1, since the balance is
        /// what the player checks before deciding whether an upgrade is affordable.
        /// </summary>
        private void BuildBlueprintBalance(Transform root)
        {
            var group = CreateRect("Architect Blueprint Balance", root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f),
                BlueprintBalanceSize,
                new Vector2(ResetButtonPosition.x - ResetButtonSize.x * 0.5f - BlueprintBalanceGap,
                    ResetButtonPosition.y));

            var blueprintIcon = CreateImage("Architect Blueprint Balance Icon", group, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), BlueprintBalanceIconSize, Vector2.zero, "UI/Common/chip_2", true, Color.white);
            _resourceInfoPopup.BindResourceIcon(blueprintIcon.GetComponent<Image>(), ResourceInfoKind.Chips);

            _blueprintBalanceText = CreateText("Architect Blueprint Balance Value", group,
                new Vector2(0.36f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, 44, TextAlignmentOptions.MidlineLeft,
                string.Empty, GameTextRole.Numeric);
            // Clears the (now larger) chip icon so the number never sits on top of it.
            _blueprintBalanceText.rectTransform.offsetMin =
                new Vector2(20f, _blueprintBalanceText.rectTransform.offsetMin.y);
            _blueprintBalanceText.color = BlueprintBalanceColor;
        }

        private void RefreshResetButtonVisibility()
        {
            if (_selectedWeaponIndex < 0 || _selectedWeaponIndex >= _items.Count)
            {
                return;
            }

            var progress = AppServices.SaveService.Current.inventory.GetOrCreateWeaponProgress(_items[_selectedWeaponIndex].WeaponId);
            if (_detailsResetButton != null)
            {
                _detailsResetButton.gameObject.SetActive(progress.rank > 1);
            }

            if (_blueprintBalanceText != null)
            {
                _blueprintBalanceText.text = progress.blueprints.ToString();
            }
        }

        private void BuildTopBar(Transform root)
        {
            GlassMenuHeader.Create(root, "Architect", GameText.ConstructorBureau(), Close)
                .BindCommanderBalances("Architect Coins", "Architect Premium", _resourceInfoPopup, () => ShopScreenController.Open(null));
        }

        private void BuildBlueprintNodeLabels(Transform root)
        {
            var nodes = new[]
            {
                // X values line each chevron up with the cell painted on the workshop
                // background; the spacing is deliberately uneven because the artwork's is.
                new BlueprintNodeLayout(2, new Vector2(-615f, 5f), new Vector2(-615f, 61f)),
                new BlueprintNodeLayout(3, new Vector2(-455f, 5f), new Vector2(-455f, 61f)),
                new BlueprintNodeLayout(4, new Vector2(-307f, 5f), new Vector2(-307f, 61f)),
                new BlueprintNodeLayout(5, new Vector2(-45f, 145f), new Vector2(-45f, 172f)),
                new BlueprintNodeLayout(6, new Vector2(158f, 130f), new Vector2(158f, 180f)),
                new BlueprintNodeLayout(7, new Vector2(325f, 130f), new Vector2(325f, 180f)),
                new BlueprintNodeLayout(8, new Vector2(495f, 130f), new Vector2(495f, 180f)),
                new BlueprintNodeLayout(9, new Vector2(663f, 130f), new Vector2(663f, 180f)),
                new BlueprintNodeLayout(10, new Vector2(835f, 145f), new Vector2(835f, 172f)),
                new BlueprintNodeLayout(5, new Vector2(-45f, -100f), new Vector2(-45f, -69f)),
                new BlueprintNodeLayout(6, new Vector2(158f, -115f), new Vector2(158f, -69f)),
                new BlueprintNodeLayout(7, new Vector2(325f, -115f), new Vector2(325f, -69f)),
                new BlueprintNodeLayout(8, new Vector2(495f, -115f), new Vector2(495f, -69f)),
                new BlueprintNodeLayout(9, new Vector2(663f, -115f), new Vector2(663f, -69f)),
                new BlueprintNodeLayout(10, new Vector2(835f, -115f), new Vector2(835f, -69f))
            };
            for (var i = 0; i < nodes.Length; i++)
            {
                var node = nodes[i];
                Action clickAction = () => ShowWeaponDetails(
                    _selectedWeaponIndex,
                    node.ChevronPosition.x < 0f ? DetailsRightPosition : DetailsLeftPosition,
                    node.Number >= 5 && node.ChevronPosition.y > 0f
                        ? WeaponUpgradeBranch.A
                        : node.Number >= 5 && node.ChevronPosition.y < 0f
                            ? WeaponUpgradeBranch.B
                            : WeaponUpgradeBranch.None,
                    node.Number);

                var isEvolutionNode = node.Number == 5 || node.Number == 10;
                var branch = node.Number >= 5
                    ? node.ChevronPosition.y > 0f ? WeaponUpgradeBranch.A : WeaponUpgradeBranch.B
                    : WeaponUpgradeBranch.None;
                if (isEvolutionNode)
                {
                    var hitArea = CreateTransparentButton($"Architect Evolution Hit Area {node.Number} {node.ChevronPosition.y}", root,
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        EvolutionNodeHitAreaSize, node.ChevronPosition, clickAction);
                    // The rank-10 lower-branch cell sits slightly lower than its sibling,
                    // so its art needs nudging back up to stay centred in the frame.
                    var iconOffset = node.Number == 10 && node.ChevronPosition.y < 0f
                        ? new Vector2(0f, 10f)
                        : Vector2.zero;
                    var icon = CreateImage($"Architect Evolution Icon {node.Number} {node.ChevronPosition.y}", hitArea,
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        EvolutionIconSize, iconOffset, string.Empty, true, Color.white)
                        .GetComponent<Image>();
                    // Evolution nodes show the weapon art instead of a chevron, so an
                    // owned rank needs its own checkmark stacked under that art - kept
                    // smaller than the plain-rank one so both fit the node.
                    var checkmark = CreateImage($"Architect Evolution Checkmark {node.Number} {node.ChevronPosition.y}", hitArea,
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        EvolutionCheckmarkSize,
                        node.Number == 5 ? EvolutionCheckmarkPositionRank5 : EvolutionCheckmarkPositionRank10,
                        CheckmarkResource, true, Color.white)
                        .GetComponent<Image>();
                    checkmark.enabled = false;
                    _evolutionIcons.Add(new EvolutionIconView
                    {
                        Rank = node.Number,
                        Branch = branch,
                        Icon = icon,
                        Checkmark = checkmark
                    });
                    RegisterBranchObject(branch, hitArea.gameObject);
                }
                else
                {
                    var chevronBranch = node.Number >= 5 && node.ChevronPosition.y > 0f
                        ? WeaponUpgradeBranch.A
                        : node.Number >= 5 && node.ChevronPosition.y < 0f
                            ? WeaponUpgradeBranch.B
                            : WeaponUpgradeBranch.None;
                    var chevronIcon = CreateImageButton($"Architect Node Chevron {node.Number}", root,
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        BlueprintChevronSize, node.ChevronPosition, "UI/Common/chevron", clickAction)
                        .GetComponent<Image>();
                    _chevronIcons.Add(new ChevronIconView { Rank = node.Number, Branch = chevronBranch, Icon = chevronIcon });
                    RegisterBranchObject(chevronBranch, chevronIcon.gameObject);
                }

                if (isEvolutionNode)
                {
                    continue;
                }

                var label = CreateText($"Architect Node Number {node.Number}", root,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(150f, 48f), node.NumberPosition, 36,
                    TextAlignmentOptions.Center, node.Number.ToString(), GameTextRole.Caption);
                label.color = SciFiTextStyle.CyanText;
                RegisterBranchObject(branch, label.gameObject);
            }

            RefreshEvolutionIcons();
            RefreshChevronIcons();
            RefreshBranchVisibility();
        }

        private void BuildSelectedWeaponNode(Transform root)
        {
            var node = CreateRect("Architect Selected Weapon Node", root, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), SelectedWeaponNodeSize,
                SelectedWeaponNodePosition);
            _selectedWeaponNodeImage = node.gameObject.AddComponent<Image>();
            _selectedWeaponNodeImage.preserveAspect = true;
            _selectedWeaponNodeImage.raycastTarget = true;
            _selectedWeaponNodeImage.enabled = false;

            var button = node.gameObject.AddComponent<Button>();
            button.targetGraphic = _selectedWeaponNodeImage;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => ShowWeaponDetails(_selectedWeaponIndex,
                SelectedWeaponNodePosition.x < 0f));
        }

        private void BuildWeaponCarousel(Transform root)
        {
            var strip = WorkshopRegion("Architect Weapon Strip", root, 0f, 0f, 1f, .287f);
            AddCarouselInput(strip.gameObject);
            _carouselRing = CreateCarouselRing();
            for (var i = 0; i < _items.Count; i++)
            {
                var itemIndex = i;
                var slot = CreateTransparentButton($"Architect Weapon Slot {i}", strip, BottomCenter, BottomCenter,
                    BottomCenter, Vector2.zero, Vector2.zero, () => SelectCarouselSlot(itemIndex));
                AddCarouselInput(slot.gameObject);
                var ring = CreateImage("Weapon Pedestal Ring", slot, BottomCenter, BottomCenter, Center,
                    Vector2.zero, Vector2.zero, string.Empty, false, Color.white).GetComponent<Image>();
                ring.sprite = _carouselRing;
                var art = CreateImage($"Architect Weapon Art {i}", slot, BottomCenter, BottomCenter, BottomCenter,
                    Vector2.zero, Vector2.zero, string.Empty, true, Color.white).GetComponent<Image>();
                var label = CreateText($"Architect Weapon Name {i}", slot, BottomCenter, BottomCenter, Center,
                    Vector2.zero, Vector2.zero, 26, TextAlignmentOptions.Center, string.Empty, GameTextRole.Button);
                label.enableAutoSizing = true;
                label.fontSizeMin = 15f;
                label.fontSizeMax = 26f;
                label.overflowMode = TextOverflowModes.Ellipsis;
                label.raycastTarget = false;
                _slots.Add(new SlotView
                {
                    Root = slot, Ring = ring, Weapon = art.rectTransform, WeaponImage = art, Label = label,
                    Group = slot.gameObject.AddComponent<CanvasGroup>()
                });
            }

            SelectWeapon(0);
            Canvas.ForceUpdateCanvases();
            ApplyPage();
        }

        private static Sprite CreateCarouselRing()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var point = new Vector2((x + .5f) / size - .5f, (y + .5f) / size - .5f);
                var distance = Mathf.Abs(point.magnitude - .385f);
                var core = Mathf.Clamp01(1f - distance * 62f);
                var glow = Mathf.Clamp01(1f - distance * 16f) * .34f;
                pixels[y * size + x] = new Color(0.09f + core * .64f, .81f + core * .16f, 1f,
                    Mathf.Max(core, glow));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), Center, 100f, 0, SpriteMeshType.FullRect);
        }

        private void SelectWeapon(int index, bool preserveWorkshopCardSelection = false)
        {
            if (index < 0 || index >= _items.Count)
            {
                return;
            }

            var weapon = _items[index];
            // The tree's first node stands for the weapon's rank-1 state, so it keeps the
            // original art even after an evolution replaces the icon everywhere else.
            if (_selectedWeaponNodeImage != null)
            {
                _selectedWeaponNodeImage.sprite = LoadSprite(WeaponEvolutionIconResolver.ResolveCurrentIconResource(
                    weapon.IconId, 1, WeaponUpgradeBranch.None));
                _selectedWeaponNodeImage.enabled = _selectedWeaponNodeImage.sprite != null;
            }
            _selectedWeaponIndex = index;
            if (!preserveWorkshopCardSelection)
            {
                _selectedWorkshopCardIndex = 0;
            }
            _pendingEvolutionOptionId = null;
            _selectedWorkshopEvolutionOptionId = null;
            _pendingUpgradeRank = 0;
            RefreshCarouselSlots();
            RefreshEvolutionIcons();
            RefreshChevronIcons();
            RefreshBranchVisibility();
            RefreshResetButtonVisibility();
            RefreshWorkshopCards();
            RefreshWorkshopSidePanels();
            RefreshWorkshopDescriptionScrolls();
        }

        private void RegisterBranchObject(WeaponUpgradeBranch branch, GameObject target)
        {
            if (branch == WeaponUpgradeBranch.None || target == null)
            {
                return;
            }

            if (!_branchObjects.TryGetValue(branch, out var objects))
            {
                objects = new List<GameObject>();
                _branchObjects.Add(branch, objects);
            }

            objects.Add(target);
        }

        private void RefreshBranchVisibility()
        {
            var hasA = false;
            var hasB = false;
            if (_selectedWeaponIndex >= 0 && _selectedWeaponIndex < _items.Count
                && WeaponProgressionCatalog.TryGet(_items[_selectedWeaponIndex].WeaponId, out var progression)
                && progression != null)
            {
                hasA = progression.HasBranch(WeaponUpgradeBranch.A);
                hasB = progression.HasBranch(WeaponUpgradeBranch.B);
            }

            SetBranchObjectsActive(WeaponUpgradeBranch.A, hasA);
            SetBranchObjectsActive(WeaponUpgradeBranch.B, hasB);
        }

        private void SetBranchObjectsActive(WeaponUpgradeBranch branch, bool active)
        {
            if (!_branchObjects.TryGetValue(branch, out var objects))
            {
                return;
            }

            for (var i = 0; i < objects.Count; i++)
            {
                if (objects[i] != null)
                {
                    objects[i].SetActive(active);
                }
            }
        }

        private void RefreshEvolutionIcons()
        {
            var iconId = _selectedWeaponIndex >= 0 && _selectedWeaponIndex < _items.Count
                ? _items[_selectedWeaponIndex].IconId
                : string.Empty;
            SaveWeaponProgressData progress = null;
            if (_selectedWeaponIndex >= 0 && _selectedWeaponIndex < _items.Count)
            {
                progress = AppServices.SaveService.Current.inventory.GetOrCreateWeaponProgress(_items[_selectedWeaponIndex].WeaponId);
            }

            for (var i = 0; i < _evolutionIcons.Count; i++)
            {
                var view = _evolutionIcons[i];
                var resourceName = WeaponEvolutionIconResolver.ResolveEvolutionIconResource(iconId, view.Rank, view.Branch);
                view.Icon.sprite = string.IsNullOrWhiteSpace(resourceName) ? null : LoadSprite(resourceName);
                view.Icon.enabled = !string.IsNullOrWhiteSpace(resourceName);
                if (view.Checkmark != null)
                {
                    view.Checkmark.enabled = progress != null
                        && progress.rank >= view.Rank
                        && (WeaponUpgradeBranch)progress.branch == view.Branch;
                }
            }
        }

        /// <summary>
        /// Ranks already purchased on the selected weapon show a green checkmark
        /// instead of the plain chevron, so the tree reads as progress instead of
        /// a flat row of identical arrows.
        /// </summary>
        private void RefreshChevronIcons()
        {
            if (_chevronIcons.Count == 0)
            {
                return;
            }

            SaveWeaponProgressData progress = null;
            if (_selectedWeaponIndex >= 0 && _selectedWeaponIndex < _items.Count)
            {
                progress = AppServices.SaveService.Current.inventory.GetOrCreateWeaponProgress(_items[_selectedWeaponIndex].WeaponId);
            }

            for (var i = 0; i < _chevronIcons.Count; i++)
            {
                var view = _chevronIcons[i];
                var owned = progress != null
                    && progress.rank >= view.Rank
                    && (view.Branch == WeaponUpgradeBranch.None || (WeaponUpgradeBranch)progress.branch == view.Branch);
                view.Icon.sprite = LoadSprite(owned ? CheckmarkResource : ChevronResource);
            }
        }

        private void SelectCarouselSlot(int itemIndex)
        {
            if (_suppressNextCarouselClick)
            {
                _suppressNextCarouselClick = false;
                return;
            }

            AnimateCarouselTo(Mathf.RoundToInt(_carouselScroll + CarouselOffset(itemIndex)));
        }

        private void BuildDetailsOverlay(Transform root)
        {
            var overlay = CreatePanel("Architect Weapon Details Overlay", root, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, WorkshopDialogStyle.Scrim);
            _detailsOverlay = overlay.gameObject;
            var overlayClickHandler = _detailsOverlay.AddComponent<DetailsOverlayClickHandler>();
            overlayClickHandler.Initialize(this);

            _detailsCard = CreateImage("Architect Weapon Details Card", _detailsOverlay.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                DetailsCardSize, Vector2.zero, string.Empty, false, Color.white).GetComponent<RectTransform>();
            var cardImage = _detailsCard.GetComponent<Image>();
            GlassUiStyle.ApplyPearlSurface(cardImage, GlassUiStyle.PearlDetails);
            // Let the overlay decide whether the click was inside the dialog.
            cardImage.raycastTarget = false;

            _detailsNameText = CreateText("Architect Weapon Details Name", _detailsCard,
                new Vector2(0.16f, 0.72f), new Vector2(0.84f, 0.82f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, 50, TextAlignmentOptions.Center, string.Empty, GameTextRole.DisplayTitle);
            _detailsNameText.enableAutoSizing = true;
            _detailsNameText.fontSizeMin = 28f;
            _detailsNameText.fontSizeMax = 50f;
            _detailsNameText.textWrappingMode = TextWrappingModes.Normal;
            _detailsNameText.overflowMode = TextOverflowModes.Truncate;
            GlassUiStyle.ApplyPearlInk(_detailsNameText);

            _detailsDescriptionText = CreateWorkshopDescriptionScroll("Architect Weapon Details Description",
                _detailsCard, new Vector2(0.12f, 0.48f), new Vector2(0.88f, 0.61f), 26, out _detailsDescriptionScroll);
            _detailsDescriptionViewport = _detailsDescriptionScroll.viewport;
            _detailsDescriptionText.enableAutoSizing = false;
            _detailsDescriptionText.horizontalAlignment = HorizontalAlignmentOptions.Center;
            _detailsDescriptionText.textWrappingMode = TextWrappingModes.Normal;
            _detailsDescriptionText.overflowMode = TextOverflowModes.Truncate;
            GlassUiStyle.ApplyPearlInk(_detailsDescriptionText);

            _detailsArtImage = CreateImage("Architect Weapon Details Art", _detailsCard,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                DetailsArtMaxSize, DetailsArtCenterOffset, string.Empty, true, Color.white).GetComponent<Image>();
            _detailsArtImage.gameObject.SetActive(false);

            _detailsDamageText = CreateDetailsStatLine(_detailsCard, "Architect Details Damage", GameText.Damage(),
                new Vector2(0.26f, 0.39f), new Vector2(0.50f, 0.46f), out _detailsPrimaryStatLabel);
            _detailsPrimaryStatIcon = CreateImage("Architect Details Chip Icon", _detailsPrimaryStatLabel.transform.parent,
                new Vector2(0.25f, 0.5f), new Vector2(0.25f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(96f, 96f), Vector2.zero,
                "UI/Common/chip_2", true, Color.white).GetComponent<Image>();
            _detailsPrimaryStatIcon.gameObject.SetActive(false);
            _detailsUsesText = CreateDetailsStatLine(_detailsCard, "Architect Details Uses", GameText.UsesPerBattle(),
                new Vector2(0.53f, 0.39f), new Vector2(0.80f, 0.46f), out _detailsSecondaryStatLabel);

            var coinButton = CreateImageButton("Architect Buy Coins", _detailsCard,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                PurchaseButtonSize, new Vector2(-164f, 74f), WorkshopDialogStyle.ButtonResource, BuyDetailsWithCoins);
            _detailsCoinBuyButton = coinButton.GetComponent<Button>();
            var detailsCoinIcon = CreateImage("Architect Buy Coins Icon", coinButton, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), PurchaseIconSize, new Vector2(46f, 0f), ShopResourceRoot + "coin", true, Color.white);
            detailsCoinIcon.GetComponent<Image>().raycastTarget = false;
            _detailsCoinPriceText = CreateText("Architect Buy Coins Price", coinButton.transform,
                new Vector2(0.30f, 0.12f), new Vector2(0.90f, 0.88f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, 32, TextAlignmentOptions.Center, string.Empty, GameTextRole.CurrencyGold);
            _detailsCoinPriceText.fontStyle = FontStyles.Bold;

            var crystalButton = CreateImageButton("Architect Spend Blueprints", _detailsCard,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                PurchaseButtonSize, new Vector2(164f, 74f), WorkshopDialogStyle.ButtonResource, BuyDetailsWithBlueprints);
            _detailsCrystalBuyButton = crystalButton.GetComponent<Button>();
            var detailsCrystalIcon = CreateImage("Architect Spend Blueprints Icon", crystalButton, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), PurchaseIconSize, new Vector2(46f, 0f), ShopResourceRoot + "vip_coin", true, Color.white);
            detailsCrystalIcon.GetComponent<Image>().raycastTarget = false;
            _detailsCrystalPriceText = CreateText("Architect Buy Crystals Price", crystalButton.transform,
                new Vector2(0.30f, 0.12f), new Vector2(0.90f, 0.88f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, 32, TextAlignmentOptions.Center, string.Empty, GameTextRole.CurrencyCrystal);
            _detailsCrystalPriceText.fontStyle = FontStyles.Bold;

            var center = new Vector2(0.5f, 0.5f);
            _workshopPurchaseContent = CreateRect("Architect Purchase Confirmation", _detailsCard,
                Vector2.zero, Vector2.one, center, Vector2.zero, Vector2.zero);
            var body = _workshopPurchaseContent;
            WorkshopLabel("Architect Purchase Confirmation Title", body, .145f, .76f, .855f, .936f,
                42, GameTextRole.Button, GameText.Localized("shop.confirmPurchase", string.Empty), TextAlignmentOptions.Center);
            AddWorkshopDivider(body, .755f, .924f);
            _workshopPurchaseIcon = WorkshopRegion("Architect Confirmation Module", body, .19f, .43f, .34f, .69f)
                .gameObject.AddComponent<Image>();
            _workshopPurchaseIcon.preserveAspect = true;
            _workshopPurchaseIcon.raycastTarget = false;
            _workshopPurchaseName = WorkshopLabel("Architect Confirmation Weapon", body, .375f, .55f,
                .935f, .686f, 34, GameTextRole.Button);
            _workshopPurchaseItem = WorkshopLabel("Architect Purchase Confirmation Item", body, .375f, .424f,
                .935f, .55f, 30, GameTextRole.Body);
            _workshopPurchaseItem.richText = true;
            var confirm = WorkshopRegion("Architect Confirm Purchase", body, .222f, .158f, .778f, .373f);
            _workshopConfirmation = CreateWorkshopPaymentButton(confirm, false,
                ConfirmWorkshopPurchase, confirmation: true);
            var chip = WorkshopRegion("Architect Confirm Chips Icon", confirm, .085f, .15f, .24f, .85f)
                .gameObject.AddComponent<Image>();
            chip.sprite = LoadSprite("UI/Common/chip_2");
            chip.preserveAspect = true;
            chip.raycastTarget = false;
            _workshopPurchaseChips = WorkshopLabel("Architect Confirm Chips", confirm, .24f, .07f, .412f, .93f,
                36, GameTextRole.Button, alignment: TextAlignmentOptions.Center);
            var plus = WorkshopRegion("Cost Plus", confirm, .476f, .5f, .476f, .5f);
            plus.sizeDelta = Vector2.one * 18f;
            SatinMenuStyle.Detail(plus, "Horizontal", new(0f,.42f), new(1f,.58f), SatinMenuStyle.Ink);
            SatinMenuStyle.Detail(plus, "Vertical", new(.42f,0f), new(.58f,1f), SatinMenuStyle.Ink);
            _workshopPurchaseContent.gameObject.SetActive(false);

            _detailsOwnedCheckmark = CreateImage("Architect Details Owned Checkmark", _detailsCard,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(90f, 90f), new Vector2(0f, 200f), CheckmarkResource, true, Color.white)
                .GetComponent<Image>();
            _detailsOwnedCheckmark.gameObject.SetActive(false);

            CompactDialogStyle.AddClose(_detailsCard, "Architect Weapon Details Close", HideWeaponDetails, topInset: 8f);

            _detailsOverlay.SetActive(false);
        }

        private TMP_Text CreateDetailsStatLine(Component parent, string name, string label,
            Vector2 anchorMin, Vector2 anchorMax, out TMP_Text labelText)
        {
            var line = CreateImage(name, parent, anchorMin, anchorMax, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, CatalogArt + "stat-chip", false, Color.white).GetComponent<Image>();
            line.raycastTarget = false;
            labelText = CreateText($"{name} Label", line.transform, new Vector2(0.06f, 0f), new Vector2(0.48f, 1f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, 28, TextAlignmentOptions.MidlineLeft,
                label, GameTextRole.Body);
            GlassUiStyle.ApplyPearlInk(labelText);
            var value = CreateText($"{name} Value", line.transform, new Vector2(0.48f, 0f), new Vector2(0.90f, 1f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, 31, TextAlignmentOptions.MidlineLeft,
                string.Empty, GameTextRole.Numeric);
            GlassUiStyle.ApplyPearlInk(value);
            return value;
        }

        private void ShowWeaponDetails(int index, bool showOnRight)
        {
            _pendingPath = WeaponUpgradePath.Core;
            ShowWeaponDetails(index, showOnRight ? DetailsRightPosition : DetailsLeftPosition,
                WeaponUpgradeBranch.None, 1);
        }

        private void ShowWeaponDetails(int index, Vector2 cardPosition)
        {
            var weaponId = index >= 0 && index < _items.Count ? _items[index].WeaponId : string.Empty;
            var progress = AppServices.SaveService.Current.inventory.GetOrCreateWeaponProgress(weaponId);
            ShowWeaponDetails(index, cardPosition, _pendingBranch, Mathf.Min(10, progress.rank + 1));
        }

        private void ShowWeaponDetails(int index, Vector2 cardPosition, WeaponUpgradeBranch branch, int displayRank)
        {
            EnsureDetailsOverlay();
            if (_detailsOverlay == null || index < 0 || index >= _items.Count)
            {
                return;
            }

            var weapon = _items[index];
            if (!WeaponProgressionCatalog.TryGet(weapon.WeaponId, out var definition))
            {
                return;
            }

            var progress = AppServices.SaveService.Current.inventory.GetOrCreateWeaponProgress(weapon.WeaponId);
            displayRank = Mathf.Clamp(displayRank, 1, 10);
            if (displayRank < 5)
            {
                branch = WeaponUpgradeBranch.None;
            }

            var isEvolution = displayRank == 5 || displayRank == 10;
            var isBaseConfiguration = displayRank == 1;
            _pendingBranch = branch;
            _pendingPath = ResolveLegacyUpgradePath(definition, displayRank, branch);
            _pendingEvolutionOptionId = null;
            _pendingUpgradeRank = isBaseConfiguration ? 0 : displayRank;
            _selectedWeaponIndex = index;
            _detailsOverlay.transform.SetAsLastSibling();
            ApplyDetailsLayout(isEvolution || isBaseConfiguration);
            _detailsCard.anchoredPosition = cardPosition;
            _workshopPurchaseContent.gameObject.SetActive(false);
            _detailsNameText.gameObject.SetActive(true);
            _detailsDescriptionViewport.gameObject.SetActive(true);
            // Rank 1 documents the weapon as it shipped, so it shows the base art the
            // same way ranks 5/10 show their evolution art.
            var artResource = isEvolution
                ? WeaponEvolutionIconResolver.ResolveEvolutionIconResource(weapon.IconId, displayRank, branch)
                : isBaseConfiguration
                    ? WeaponEvolutionIconResolver.ResolveCurrentIconResource(weapon.IconId, 1, WeaponUpgradeBranch.None)
                    : string.Empty;
            _detailsArtImage.gameObject.SetActive(!string.IsNullOrWhiteSpace(artResource));
            if (!string.IsNullOrWhiteSpace(artResource))
            {
                _detailsArtImage.sprite = LoadSprite(artResource);
                ApplyDetailsArtFit(_detailsArtImage,
                    ResolveDetailsArtScale(weapon.WeaponId, displayRank, branch));
                WeaponIconVisualTuning.ApplyDetailArtRotation(_detailsArtImage.rectTransform, weapon.WeaponId);
            }
            _detailsNameText.text = WeaponUpgradePresentation.GetWeaponName(
                definition,
                displayRank,
                branch,
                WeaponDisplayNames.Get(weapon.WeaponId));
            ApplyDetailsNameFit();

            var isOwned = isBaseConfiguration
                || (displayRank <= progress.rank
                    && (displayRank < 5 || (WeaponUpgradeBranch)progress.branch == branch));
            var isCurrentRank = isBaseConfiguration || (isOwned && displayRank == progress.rank);
            var isPastRank = isOwned && !isCurrentRank;
            // Every rank (not just the 5/10 evolutions) gets a description of what
            // improves, so incremental nodes read as more than a bare percentage.
            _detailsDescriptionText.gameObject.SetActive(true);
            WeaponUpgradeCost cost = default;
            var hasCost = !isBaseConfiguration && WeaponUpgradeEconomy.TryGetCost(displayRank, out cost);
            var requiredCommanderLevel = isBaseConfiguration
                ? definition.RequiredCommanderLevel
                : WeaponUpgradeEconomy.GetRequiredCommanderLevel(definition, displayRank);
            var primaryRowRoot = _detailsDamageText.transform.parent.gameObject;
            var secondaryRowRoot = _detailsUsesText.transform.parent.gameObject;
            if (isCurrentRank)
            {
                // Rank 1 is a historical record of the weapon's original state, so its
                // stats stay at the base values no matter how far the player has upgraded;
                // every other "current rank" card reflects what is actually fielded now.
                var statRank = isBaseConfiguration ? 1 : progress.rank;
                var currentBranch = isBaseConfiguration
                    ? WeaponUpgradeBranch.None
                    : (WeaponUpgradeBranch)progress.branch;
                _detailsDescriptionText.text = isBaseConfiguration
                    ? WeaponPresentationText.Describe(weapon)
                    : WeaponUpgradePresentation.GetCurrentDescription(weapon, definition, progress);
                _detailsPrimaryStatIcon.gameObject.SetActive(false);
                _detailsPrimaryStatLabel.gameObject.SetActive(true);
                primaryRowRoot.SetActive(true);
                _detailsPrimaryStatLabel.text = GameText.Damage();
                _detailsDamageText.text = WeaponUpgradePresentation
                    .ResolveCurrentDamage(weapon, definition, statRank, currentBranch)
                    .ToString();
                _detailsDamageText.color = SciFiTextStyle.PearlGoldText;
                secondaryRowRoot.SetActive(true);
                _detailsSecondaryStatLabel.text = GameText.UsesPerBattle();
                _detailsUsesText.text = weapon.HasLimitedAmmo ? weapon.AmmoCount.ToString() : "\u221E";
                _detailsUsesText.color = SciFiTextStyle.PearlGoldText;
            }
            else if (isPastRank)
            {
                // Already surpassed rank: only the historical modifier text and the
                // checkmark matter here, so hide both stat rows entirely.
                _detailsDescriptionText.text = WeaponUpgradePresentation.GetDescription(definition, displayRank, branch);
                primaryRowRoot.SetActive(false);
                secondaryRowRoot.SetActive(false);
            }
            else
            {
                _detailsDescriptionText.text = WeaponUpgradePresentation.GetDescription(definition, displayRank, branch);
                _detailsPrimaryStatLabel.gameObject.SetActive(false);
                _detailsPrimaryStatIcon.gameObject.SetActive(true);
                primaryRowRoot.SetActive(true);
                var ownedBlueprints = progress.blueprints;
                var requiredBlueprints = hasCost ? cost.Blueprints : 0;
                _detailsDamageText.text = $"{ownedBlueprints}/{requiredBlueprints}";
                _detailsDamageText.color = ownedBlueprints >= requiredBlueprints
                    ? SciFiTextStyle.PearlGoldText
                    : SciFiTextStyle.PearlWarningText;
                secondaryRowRoot.SetActive(true);
                _detailsSecondaryStatLabel.text = GameText.LevelLabel();
                _detailsUsesText.text = requiredCommanderLevel.ToString();
                _detailsUsesText.color = CommanderProgressionTable.GetLevel(AppServices.Economy.CommanderExperience) >= requiredCommanderLevel
                    ? SciFiTextStyle.PearlGoldText
                    : SciFiTextStyle.PearlWarningText;
            }

            var targetRank = progress.rank + 1;
            var hasBranch = displayRank < 5 || branch != WeaponUpgradeBranch.None;
            var isNextUpgrade = targetRank == displayRank;
            _detailsCoinPriceText.text = hasCost ? cost.Credits.ToString() : "-";
            _detailsCrystalPriceText.text = hasCost ? cost.Blueprints.ToString() : "-";
            var branchLocked = displayRank >= 5
                && progress.branch != 0
                && (WeaponUpgradeBranch)progress.branch != branch;
            var hasRequiredLevel = CommanderProgressionTable.GetLevel(AppServices.Economy.CommanderExperience) >= requiredCommanderLevel;
            var hasRequiredCredits = AppServices.Economy.CanSpend(cost.Credits);
            var hasRequiredBlueprints = AppServices.Economy.AdminModeEnabled || progress.blueprints >= cost.Blueprints;
            _detailsCoinPriceText.color = hasRequiredCredits ? SciFiTextStyle.GoldText : SciFiTextStyle.WarningText;
            _detailsCrystalPriceText.color = hasRequiredBlueprints ? SciFiTextStyle.GoldText : SciFiTextStyle.WarningText;
            var canUpgrade = hasCost
                && isNextUpgrade
                && hasBranch
                && !branchLocked
                && hasRequiredLevel
                && hasRequiredCredits
                && hasRequiredBlueprints;

            _detailsCoinBuyButton.gameObject.SetActive(!isOwned);
            _detailsCrystalBuyButton.gameObject.SetActive(!isOwned);
            _detailsOwnedCheckmark.gameObject.SetActive(isOwned);
            _detailsCoinBuyButton.interactable = !isOwned;
            _detailsCrystalBuyButton.interactable = !isOwned;
            _detailsOverlay.SetActive(true);
            RefreshWorkshopDescriptionScroll(_detailsDescriptionScroll, _detailsDescriptionText, true);
        }

        private void ResetSelectedWeaponUpgrade()
        {
            if (_selectedWeaponIndex < 0 || _selectedWeaponIndex >= _items.Count)
            {
                return;
            }

            var weapon = _items[_selectedWeaponIndex];
            if (!AppServices.WeaponUpgrades.TryReset(weapon.WeaponId))
            {
                return;
            }

            AppServices.SaveService.Save(AppServices.SaveService.Current);
            SelectWeapon(_selectedWeaponIndex);
            HideWeaponDetails();
        }

        private void ShowUpgradeConfirmation(bool useCrystals)
        {
            if ((_detailsOverlay != null && _detailsOverlay.activeSelf)
                || _selectedWeaponIndex < 0 || _selectedWeaponIndex >= _items.Count
                || _selectedWorkshopCardIndex < 0 || _selectedWorkshopCardIndex >= WorkshopCardDefinitions.Length)
            {
                return;
            }

            var weapon = _items[_selectedWeaponIndex];
            if (!WeaponProgressionCatalog.TryGet(weapon.WeaponId, out var definition) || definition == null)
            {
                return;
            }

            var progress = AppServices.SaveService.Current.inventory.GetOrCreateWeaponProgress(weapon.WeaponId);
            var selectedCard = WorkshopCardDefinitions[_selectedWorkshopCardIndex];
            if (selectedCard.IsSpecial)
            {
                var rank = ResolveWorkshopSpecialRank(definition, progress);
                if (rank == 0 || progress.rank < rank)
                {
                    return;
                }
                if (TryResolveWorkshopSpecialOption(definition, progress, rank, out var selectedOption))
                {
                    ShowEvolutionPurchaseConfirmation(weapon, definition, progress, rank, selectedOption, useCrystals);
                    return;
                }
                var options = definition.GetEvolutionOptions(rank);
                if (options.Count > 1)
                {
                    ShowEvolutionChoiceModal(weapon, rank, options);
                }
                return;
            }
            var targetRank = progress.rank + 1;
            if (!CanOpenBaseUpgrade(definition, progress, selectedCard.Path, targetRank)
                || !WeaponUpgradeEconomy.TryGetCost(targetRank, selectedCard.Path, out var cost))
            {
                ShowUpgradeRequirements(_selectedWorkshopCardIndex, definition, progress);
                return;
            }

            _pendingBranch = (WeaponUpgradeBranch)progress.branch;
            _pendingPath = selectedCard.Path;
            _pendingEvolutionOptionId = null;
            _pendingUpgradeRank = targetRank;
            ShowWorkshopPurchaseConfirmation(weapon, targetRank, cost, useCrystals);
        }

        private void ShowWorkshopPurchaseConfirmation(WeaponDefinition weapon, int targetRank, WeaponUpgradeCost cost,
            bool useCrystals)
        {
            EnsureDetailsOverlay();
            if (_detailsOverlay == null)
            {
                return;
            }

            _workshopPurchase = (weapon.WeaponId, targetRank, cost, useCrystals);
            _workshopPurchaseName.text = WeaponDisplayNames.Get(weapon.WeaponId);
            _workshopPurchaseIcon.sprite = _workshopNextIcon.sprite;
            _workshopPurchaseItem.text = !string.IsNullOrEmpty(_workshopNextStatValue.text)
                ? _workshopNextStatLabel.text + "  " + _workshopNextStatValue.text
                : _workshopNextName.text;
            var payment = useCrystals ? _workshopNextCrystalPayment : _workshopNextCoinPayment;
            ((StarAtlasPlaque)_workshopConfirmation.Button.targetGraphic).Surface =
                ((StarAtlasPlaque)payment.Button.targetGraphic).Surface;
            _workshopConfirmation.Icon.sprite = payment.Icon.sprite;
            _workshopConfirmation.Price.text = (useCrystals ? cost.Crystals : cost.Credits).ToString();
            _workshopPurchaseChips.text = cost.Blueprints.ToString();

            _detailsOverlay.transform.SetAsLastSibling();
            _detailsOverlay.GetComponent<Image>().color = new Color32(4, 22, 49, 166);
            _detailsCard.sizeDelta = new Vector2(766f, 424f);
            _detailsCard.anchoredPosition = Vector2.zero;
            ApplyWorkshopPanel(_detailsCard.GetComponent<Image>());
            _detailsNameText.gameObject.SetActive(false);
            _detailsDescriptionViewport.gameObject.SetActive(false);
            _detailsArtImage.gameObject.SetActive(false);
            _detailsDamageText.transform.parent.gameObject.SetActive(false);
            _detailsUsesText.transform.parent.gameObject.SetActive(false);
            _detailsOwnedCheckmark.gameObject.SetActive(false);
            _detailsCoinBuyButton.gameObject.SetActive(false);
            _detailsCrystalBuyButton.gameObject.SetActive(false);
            _workshopPurchaseContent.gameObject.SetActive(true);
            _detailsOverlay.SetActive(true);
        }

        private void ShowUpgradeRequirements(int cardIndex, WeaponProgressionDefinition definition,
            SaveWeaponProgressData progress)
        {
            if (definition == null || progress == null || cardIndex < 0 || cardIndex >= WorkshopCardDefinitions.Length)
            {
                _resourceInfoPopup.ShowMessage(GameText.ResourceRequirementsTitle(), GameText.ResourceUnavailable());
                return;
            }

            var card = WorkshopCardDefinitions[cardIndex];
            if (card.IsSpecial)
            {
                return;
            }
            var targetRank = progress.rank + 1;
            if (targetRank > definition.MaxRank || !WeaponUpgradeEconomy.TryGetCost(targetRank, card.Path, out var cost))
            {
                _resourceInfoPopup.ShowMessage(GameText.ResourceRequirementsTitle(), GameText.ResourceUnavailable());
                return;
            }

            var messages = new List<string>();
            var requiredLevel = WeaponUpgradeEconomy.GetFreeChoiceRequiredCommanderLevel(definition, targetRank);
            if (CommanderProgressionTable.GetLevel(AppServices.Economy.CommanderExperience) < requiredLevel)
            {
                messages.Add(GameText.ResourceInsufficientLevel(requiredLevel));
            }

            var canSpendCoins = AppServices.Economy.CanSpend(cost.Credits)
                && (AppServices.Economy.AdminModeEnabled || progress.blueprints >= cost.Blueprints);
            var canSpendCrystals = AppServices.Economy.AdminModeEnabled
                || (AppServices.Economy.CanSpendPremium(cost.Crystals) && progress.blueprints >= cost.Blueprints);
            if (!canSpendCoins && !canSpendCrystals)
            {
                if (!AppServices.Economy.CanSpend(cost.Credits)
                    && !AppServices.Economy.CanSpendPremium(cost.Crystals))
                {
                    messages.Add(GameText.ResourceInsufficientBalance());
                }

                if (!AppServices.Economy.AdminModeEnabled && progress.blueprints < cost.Blueprints)
                {
                    messages.Add(GameText.ResourceInsufficientChips());
                }
            }

            if (messages.Count == 0)
            {
                messages.Add(GameText.ResourceUnavailable());
            }

            _resourceInfoPopup.ShowMessage(GameText.ResourceRequirementsTitle(), string.Join("\n\n", messages),
                messages.Exists(message => message == GameText.ResourceInsufficientChips())
                    ? ResourceInfoKind.Chips
                    : ResourceInfoKind.Coins);
        }

        private void ShowEvolutionChoiceModal(WeaponDefinition weapon, int rank,
            IReadOnlyList<WeaponEvolutionOptionDefinition> options)
        {
            EnsureDetailsOverlay();
            if (_evolutionChoiceRoot != null) Destroy(_evolutionChoiceRoot);
            _detailsOverlay.transform.SetAsLastSibling();
            _detailsCard.sizeDelta = new Vector2(1320f, 760f);
            _detailsCard.anchoredPosition = Vector2.zero;
            _detailsNameText.gameObject.SetActive(false);
            _detailsDescriptionViewport.gameObject.SetActive(false);
            _detailsArtImage.gameObject.SetActive(false);
            _detailsDamageText.transform.parent.gameObject.SetActive(false);
            _detailsUsesText.transform.parent.gameObject.SetActive(false);
            _detailsCoinBuyButton.gameObject.SetActive(false);
            _detailsCrystalBuyButton.gameObject.SetActive(false);
            _detailsOwnedCheckmark.gameObject.SetActive(false);
            _workshopPurchaseContent.gameObject.SetActive(false);

            _evolutionChoiceRoot = new GameObject("Architect Evolution Choice Cards", typeof(RectTransform));
            _evolutionChoiceRoot.transform.SetParent(_detailsCard, false);
            var root = _evolutionChoiceRoot.GetComponent<RectTransform>();
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = Vector2.zero; root.offsetMax = Vector2.zero;
            var modalTitle = CreateText("Architect Evolution Choice Modal Title", root,
                new Vector2(.15f, .855f), new Vector2(.85f, .93f), new Vector2(.5f, .5f), Vector2.zero,
                Vector2.zero, 32, TextAlignmentOptions.Center,
                GameText.Localized("architect.chooseOneProperty", string.Empty), GameTextRole.DisplayTitle);
            modalTitle.enableAutoSizing = true;
            modalTitle.fontSizeMin = 24f;
            modalTitle.fontSizeMax = 32f;
            _detailsOverlay.SetActive(true);
            var width = Mathf.Min(500f, 1080f / Mathf.Max(1, options.Count));
            for (var index = 0; index < options.Count; index++)
            {
                var option = options[index];
                var x = (index - (options.Count - 1) * 0.5f) * (width + 60f);
                var card = CreateImageButton($"Architect Evolution Choice {rank} {index}", root,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(width, 480f), new Vector2(x, -15f), string.Empty,
                    () => SelectWorkshopEvolutionOption(option));
                var optionImage = card.GetComponent<Image>();
                GlassUiStyle.ApplyPearlSurface(optionImage, GlassUiStyle.PearlCard);
                var art = CreateImage($"Architect Evolution Choice Art {rank} {index}", card,
                    new Vector2(.5f,.5f), new Vector2(.5f,.5f), new Vector2(.5f,.5f), new Vector2(width * 0.76f,195f), new Vector2(0f,104f),
                    WeaponEvolutionIconResolver.ResolveEvolutionIconResource(weapon.IconId, rank, option.LegacyBranch), true, Color.white);
                var description = CreateWorkshopDescriptionScroll($"Architect Evolution Choice Description {rank} {index}",
                    card, new Vector2(.10f,.14f), new Vector2(.90f,.49f), 20, out var scroll);
                description.text = GameText.WeaponEvolutionDescription(option.Id, string.Empty);
                description.horizontalAlignment = HorizontalAlignmentOptions.Center;
                description.enableAutoSizing = false;
                GlassUiStyle.ApplyPearlInk(description);
                RefreshWorkshopDescriptionScroll(scroll, description, true);
            }
        }

        private void ShowEvolutionPurchaseConfirmation(WeaponDefinition weapon, WeaponProgressionDefinition definition,
            SaveWeaponProgressData progress, int rank, WeaponEvolutionOptionDefinition option, bool useCrystals)
        {
            var targetRank = progress.rank + 1;
            var isInitialChoice = !WeaponEvolutionSelectionResolver.TryGetChoice(definition, progress, rank, out _);
            if (!WeaponUpgradeEconomy.TryGetSpecialCost(targetRank, rank, isInitialChoice, out var cost))
            {
                return;
            }

            _pendingEvolutionOptionId = option.Id;
            _pendingUpgradeRank = rank;
            _pendingPath = WeaponUpgradePath.None;
            ShowWorkshopPurchaseConfirmation(weapon, targetRank, cost, useCrystals);
        }

        private bool TryResolveWorkshopSpecialOption(WeaponProgressionDefinition definition,
            SaveWeaponProgressData progress, int rank, out WeaponEvolutionOptionDefinition option)
        {
            if (!string.IsNullOrWhiteSpace(_selectedWorkshopEvolutionOptionId)
                && definition != null
                && definition.TryGetEvolutionOption(rank, _selectedWorkshopEvolutionOptionId, out option))
            {
                return true;
            }

            if (WeaponEvolutionSelectionResolver.TryGetChoice(definition, progress, rank, out option))
            {
                return true;
            }

            var options = definition?.GetEvolutionOptions(rank);
            if (options != null && options.Count == 1)
            {
                option = options[0];
                return true;
            }

            option = default;
            return false;
        }

        private void SelectWorkshopEvolutionOption(WeaponEvolutionOptionDefinition option)
        {
            if (_evolutionChoiceRoot != null)
            {
                Destroy(_evolutionChoiceRoot);
                _evolutionChoiceRoot = null;
            }

            _selectedWorkshopEvolutionOptionId = option.Id;
            _selectedWorkshopCardIndex = WorkshopCardDefinitions.Length - 1;
            _detailsOverlay.SetActive(false);
            RefreshWorkshopCards();
            RefreshWorkshopSidePanels();
            RefreshWorkshopDescriptionScrolls();
        }

        private void RefreshWorkshopDescriptionScrolls()
        {
            RefreshWorkshopDescriptionScroll(_workshopCurrentDescriptionScroll, _workshopCurrentDescription, false, 28);
            RefreshWorkshopDescriptionScroll(_workshopNextDescriptionScroll, _workshopNextDescription, false, 27);
        }

        private static void RefreshWorkshopDescriptionScroll(ScrollRect scroll, TMP_Text description,
            bool centerShortText, int cardSize = 0)
        {
            if (scroll == null || description == null || scroll.content == null || scroll.viewport == null)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();
            var viewport = scroll.viewport.rect;
            if (cardSize > 0) description.fontSize = cardSize;
            var preferredHeight = description.GetPreferredValues(description.text, viewport.width, 0f).y;
            // Keep ordinary descriptions at their full size. Longer localizations can still scroll.
            while (cardSize > 23 && preferredHeight > viewport.height)
            {
                description.fontSize = --cardSize;
                preferredHeight = description.GetPreferredValues(description.text, viewport.width, 0f).y;
            }
            description.verticalAlignment = centerShortText && preferredHeight <= scroll.viewport.rect.height
                ? VerticalAlignmentOptions.Middle : VerticalAlignmentOptions.Top;
            scroll.content.sizeDelta = new Vector2(0f, Mathf.Max(scroll.viewport.rect.height, preferredHeight));
            scroll.verticalNormalizedPosition = 1f;
        }

        private static WeaponUpgradePath ResolveLegacyUpgradePath(
            WeaponProgressionDefinition definition,
            int rank,
            WeaponUpgradeBranch branch)
        {
            if (definition == null || !definition.TryGetNode(rank, branch, out var node))
            {
                return WeaponUpgradePath.Core;
            }

            return node.Stat switch
            {
                WeaponUpgradeStat.Accuracy => WeaponUpgradePath.Aim,
                WeaponUpgradeStat.Range => WeaponUpgradePath.Aim,
                WeaponUpgradeStat.Ammo => WeaponUpgradePath.Loadout,
                WeaponUpgradeStat.ProjectileCount => WeaponUpgradePath.Loadout,
                WeaponUpgradeStat.ImpactRadius => WeaponUpgradePath.Radius,
                _ => WeaponUpgradePath.Core
            };
        }

        /// <summary>
        /// Ranks that carry artwork - the 5/10 evolutions and the rank-1 base
        /// configuration - get a taller card with a big weapon image slotted between the
        /// name and the description; plain upgrade ranks keep the compact layout.
        /// </summary>
        private void ApplyDetailsLayout(bool showsArt)
        {
            _detailsCard.sizeDelta = showsArt ? DetailsCardSizeEvolution : DetailsCardSize;

            var nameRect = _detailsNameText.rectTransform;
            var descriptionRect = _detailsDescriptionViewport;
            var damageRowRect = (RectTransform)_detailsDamageText.transform.parent;
            var usesRowRect = (RectTransform)_detailsUsesText.transform.parent;

            nameRect.anchorMin = new Vector2(0.14f, nameRect.anchorMin.y);
            nameRect.anchorMax = new Vector2(0.86f, nameRect.anchorMax.y);

            if (showsArt)
            {
                nameRect.anchorMin = new Vector2(nameRect.anchorMin.x, 0.72f);
                nameRect.anchorMax = new Vector2(nameRect.anchorMax.x, 0.83f);
                descriptionRect.anchorMin = new Vector2(descriptionRect.anchorMin.x, 0.37f);
                descriptionRect.anchorMax = new Vector2(descriptionRect.anchorMax.x, 0.475f);
                damageRowRect.anchorMin = new Vector2(damageRowRect.anchorMin.x, 0.30f);
                damageRowRect.anchorMax = new Vector2(damageRowRect.anchorMax.x, 0.355f);
                usesRowRect.anchorMin = new Vector2(usesRowRect.anchorMin.x, 0.30f);
                usesRowRect.anchorMax = new Vector2(usesRowRect.anchorMax.x, 0.355f);
            }
            else
            {
                nameRect.anchorMin = new Vector2(nameRect.anchorMin.x, 0.72f);
                nameRect.anchorMax = new Vector2(nameRect.anchorMax.x, 0.82f);
                descriptionRect.anchorMin = new Vector2(descriptionRect.anchorMin.x, 0.40f);
                descriptionRect.anchorMax = new Vector2(descriptionRect.anchorMax.x, 0.69f);
                damageRowRect.anchorMin = new Vector2(damageRowRect.anchorMin.x, 0.39f);
                damageRowRect.anchorMax = new Vector2(damageRowRect.anchorMax.x, 0.46f);
                usesRowRect.anchorMin = new Vector2(usesRowRect.anchorMin.x, 0.39f);
                usesRowRect.anchorMax = new Vector2(usesRowRect.anchorMax.x, 0.46f);
            }

        }

        /// <summary>
        /// Keeps a weapon name on a single line whenever it can fit the name column at
        /// the smallest allowed font size, and only permits a wrap when it genuinely
        /// cannot - two-word names used to break onto a second line while there was
        /// still horizontal room. Auto-sizing then picks the largest size that fits.
        /// </summary>
        private void ApplyDetailsNameFit()
        {
            var text = _detailsNameText;
            var available = text.rectTransform.rect.width;
            if (available <= 0f)
            {
                text.textWrappingMode = TextWrappingModes.Normal;
                return;
            }

            text.enableAutoSizing = false;
            text.fontSize = text.fontSizeMin;
            var narrowestWidth = text.GetPreferredValues(text.text, 0f, 0f).x;
            text.textWrappingMode = narrowestWidth <= available
                ? TextWrappingModes.NoWrap
                : TextWrappingModes.Normal;
            text.enableAutoSizing = true;
        }

        /// <summary>
        /// Sizes the evolution art image to fit inside <see cref="DetailsArtMaxSize"/>
        /// while preserving the source sprite's aspect ratio - computed explicitly here
        /// (rather than relied upon via a stretch anchor + Image.preserveAspect) so wide
        /// or tall source art can never push the image past the card's edges.
        /// </summary>
        private static Vector2 ResolveDetailsArtScale(string weaponId, int rank, WeaponUpgradeBranch branch)
        {
            return DetailsArtBoosts.TryGetValue(weaponId, out var boost) && boost.Covers(rank, branch)
                ? boost.Scale
                : Vector2.one;
        }

        private static void ApplyDetailsArtFit(Image artImage, Vector2 scale)
        {
            var sprite = artImage.sprite;
            if (sprite == null || sprite.rect.height <= 0f)
            {
                return;
            }

            var aspect = sprite.rect.width / sprite.rect.height;
            var boxAspect = DetailsArtMaxSize.x / DetailsArtMaxSize.y;
            var fittedSize = aspect >= boxAspect
                ? new Vector2(DetailsArtMaxSize.x, DetailsArtMaxSize.x / aspect)
                : new Vector2(DetailsArtMaxSize.y * aspect, DetailsArtMaxSize.y);
            artImage.rectTransform.sizeDelta = Vector2.Scale(fittedSize, scale);
        }

        private void EnsureDetailsOverlay()
        {
            if (_detailsOverlay == null && _screenRoot != null)
            {
                BuildDetailsOverlay(_screenRoot);
            }
        }

        private void HideWeaponDetails()
        {
            _workshopPurchase = default;
            _pendingEvolutionOptionId = null;
            if (_evolutionChoiceRoot != null)
            {
                Destroy(_evolutionChoiceRoot);
                _evolutionChoiceRoot = null;
            }
            if (_detailsOverlay != null)
            {
                if (_workshopPurchaseContent.gameObject.activeSelf)
                {
                    _detailsOverlay.GetComponent<Image>().color = WorkshopDialogStyle.Scrim;
                    var frame = _detailsCard.GetComponent<Image>();
                    frame.material = null;
                    GlassUiStyle.ApplyPearlSurface(frame, GlassUiStyle.PearlDetails);
                }
                _detailsOverlay.SetActive(false);
            }
        }

        private void ConfirmWorkshopPurchase()
        {
            if (!_workshopConfirmation.Button.isActiveAndEnabled
                || _selectedWeaponIndex < 0 || _selectedWeaponIndex >= _items.Count)
            {
                return;
            }

            var weapon = _items[_selectedWeaponIndex];
            var progress = AppServices.SaveService.Current.inventory.GetOrCreateWeaponProgress(weapon.WeaponId);
            var (weaponId, targetRank, cost, useCrystals) = _workshopPurchase;
            if (weapon.WeaponId != weaponId || progress.rank + 1 != targetRank)
            {
                HideWeaponDetails();
                _resourceInfoPopup.ShowMessage(GameText.ResourceRequirementsTitle(), GameText.ResourceUnavailable());
                return;
            }

            if (!CanPayWorkshopPrice(cost, progress.blueprints, useCrystals))
            {
                ShowWorkshopPaymentRequirements(cost, progress.blueprints, useCrystals);
                return;
            }

            if (useCrystals)
            {
                BuyDetailsWithBlueprints();
            }
            else
            {
                BuyDetailsWithCoins();
            }
        }

        private static bool CanPayWorkshopPrice(WeaponUpgradeCost cost, int ownedChips, bool useCrystals)
        {
            return AppServices.Economy.AdminModeEnabled
                || (ownedChips >= cost.Blueprints && (useCrystals
                    ? AppServices.Economy.CanSpendPremium(cost.Crystals)
                    : AppServices.Economy.CanSpend(cost.Credits)));
        }

        private void BuyDetailsWithCoins()
        {
            if (_selectedWeaponIndex < 0 || _selectedWeaponIndex >= _items.Count)
            {
                return;
            }

            var weapon = _items[_selectedWeaponIndex];
            var progress = AppServices.SaveService.Current.inventory.GetOrCreateWeaponProgress(weapon.WeaponId);
            if (!string.IsNullOrWhiteSpace(_pendingEvolutionOptionId))
            {
                var evolution = AppServices.WeaponUpgrades.TryPurchaseEvolution(weapon.WeaponId,
                    _pendingUpgradeRank, _pendingEvolutionOptionId, false);
                if (!evolution.Applied) { return; }
                _pendingEvolutionOptionId = null;
                AppServices.RefreshHistoricalPower();
                AppServices.SaveService.Save(AppServices.SaveService.Current);
                SelectWeapon(_selectedWeaponIndex);
                HideWeaponDetails();
                return;
            }
            if (_pendingUpgradeRank <= 1 || _pendingUpgradeRank != progress.rank + 1)
            {
                _resourceInfoPopup.ShowMessage(GameText.ResourceRequirementsTitle(), GameText.ResourceUnavailable());
                return;
            }

            if (!WeaponUpgradeEconomy.TryGetCost(_pendingUpgradeRank, _pendingPath, out var cost)
                || !AppServices.Economy.CanSpend(cost.Credits)
                || (!AppServices.Economy.AdminModeEnabled && progress.blueprints < cost.Blueprints))
            {
                ShowPendingUpgradeRequirements(false);
                return;
            }

            var upgrade = AppServices.WeaponUpgrades.TryUpgrade(weapon.WeaponId, _pendingPath, false);
            if (!upgrade.Applied)
            {
                return;
            }

            AppServices.RefreshHistoricalPower();
            AppServices.SaveService.Save(AppServices.SaveService.Current);
            _pendingUpgradeRank = 0;
            SelectWeapon(_selectedWeaponIndex, true);
            HideWeaponDetails();
        }

        private void BuyDetailsWithBlueprints()
        {
            if (_selectedWeaponIndex < 0 || _selectedWeaponIndex >= _items.Count)
            {
                return;
            }

            var weapon = _items[_selectedWeaponIndex];
            var progress = AppServices.SaveService.Current.inventory.GetOrCreateWeaponProgress(weapon.WeaponId);
            if (!string.IsNullOrWhiteSpace(_pendingEvolutionOptionId))
            {
                var evolution = AppServices.WeaponUpgrades.TryPurchaseEvolution(weapon.WeaponId,
                    _pendingUpgradeRank, _pendingEvolutionOptionId, true);
                if (!evolution.Applied) { return; }
                _pendingEvolutionOptionId = null;
                AppServices.RefreshHistoricalPower();
                AppServices.SaveService.Save(AppServices.SaveService.Current);
                SelectWeapon(_selectedWeaponIndex);
                HideWeaponDetails();
                return;
            }
            if (_pendingUpgradeRank <= 1 || _pendingUpgradeRank != progress.rank + 1)
            {
                _resourceInfoPopup.ShowMessage(GameText.ResourceRequirementsTitle(), GameText.ResourceUnavailable());
                return;
            }

            if (!WeaponUpgradeEconomy.TryGetCost(_pendingUpgradeRank, _pendingPath, out var cost)
                || (!AppServices.Economy.AdminModeEnabled && (!AppServices.Economy.CanSpendPremium(cost.Crystals) || progress.blueprints < cost.Blueprints)))
            {
                ShowPendingUpgradeRequirements(true);
                return;
            }

            var upgrade = AppServices.WeaponUpgrades.TryUpgrade(weapon.WeaponId, _pendingPath, true);
            if (!upgrade.Applied)
            {
                return;
            }

            AppServices.RefreshHistoricalPower();
            AppServices.SaveService.Save(AppServices.SaveService.Current);
            _pendingUpgradeRank = 0;
            SelectWeapon(_selectedWeaponIndex, true);
            HideWeaponDetails();
        }

        private void ShowPendingUpgradeRequirements(bool useCrystals)
        {
            if (!WeaponUpgradeEconomy.TryGetCost(_pendingUpgradeRank, _pendingPath, out var cost))
            {
                _resourceInfoPopup.ShowMessage(GameText.ResourceRequirementsTitle(), GameText.ResourceUnavailable());
                return;
            }

            var progress = AppServices.SaveService.Current.inventory.GetOrCreateWeaponProgress(_items[_selectedWeaponIndex].WeaponId);
            ShowWorkshopPaymentRequirements(cost, progress.blueprints, useCrystals);
        }

        private void ShowWorkshopPaymentRequirements(WeaponUpgradeCost cost, int ownedChips, bool useCrystals)
        {
            var message = GameText.ResourceInsufficientBalance();
            if (!AppServices.Economy.AdminModeEnabled && ownedChips < cost.Blueprints)
            {
                var canPayCurrency = useCrystals
                    ? AppServices.Economy.CanSpendPremium(cost.Crystals)
                    : AppServices.Economy.CanSpend(cost.Credits);
                message = canPayCurrency ? GameText.ResourceInsufficientChips()
                    : message + "\n\n" + GameText.ResourceInsufficientChips();
            }

            _resourceInfoPopup.ShowMessage(GameText.ResourceRequirementsTitle(), message,
                useCrystals ? ResourceInfoKind.Crystals : ResourceInfoKind.Coins);
        }

        private Image CreatePanel(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 sizeDelta, Vector2 anchoredPosition, Color color)
        {
            var rect = CreateRect(name, parent, anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = _whiteSprite;
            image.color = color;
            image.raycastTarget = true;
            return image;
        }

        private void ChangePage(int direction)
        {
            if (_slots.Count > 1)
                AnimateCarouselTo(Mathf.RoundToInt(_carouselScroll) + direction);
        }

        private void AnimateCarouselTo(int index)
        {
            if (_carouselSnapRoutine != null)
                StopCoroutine(_carouselSnapRoutine);
            _carouselSnapRoutine = StartCoroutine(SnapCarousel(index));
        }

        private IEnumerator SnapCarousel(int index)
        {
            var start = _carouselScroll;
            var target = _slots.Count > 1 ? index : 0;
            var elapsed = 0f;
            const float duration = 0.28f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                var t = Mathf.Clamp01(elapsed / duration);
                _carouselScroll = Mathf.Lerp(start, target, 1f - (1f - t) * (1f - t) * (1f - t));
                ApplyPage();
                yield return null;
            }
            var selected = WrapCarouselIndex(target);
            _carouselScroll = selected;
            SelectWeapon(selected);
            ApplyPage();
            _carouselSnapRoutine = null;
        }

        private int WrapCarouselIndex(int index)
        {
            var count = Mathf.Max(1, _slots.Count);
            return (index % count + count) % count;
        }

        private float CarouselOffset(int index)
        {
            var distance = index - _carouselScroll;
            var count = Mathf.Max(1, _slots.Count);
            return distance - count * Mathf.Floor(distance / count + .5f);
        }

        private void ApplyPage()
        {
            var canvas = _weaponsContent.rect.size;
            var spacing = canvas.x * _projectionSpacing;
            var labelHeight = Mathf.Max(.073f, _projectionSafeArea.yMin + .032f);
            var weaponBase = Mathf.Max(.128f, labelHeight + .052f);
            var projectionHalfWidth = Mathf.Min(.5f - _projectionSafeArea.xMin, _projectionSafeArea.xMax - .5f) * canvas.x;
            var centerIndex = WrapCarouselIndex(Mathf.RoundToInt(_carouselScroll));
            for (var i = 0; i < _slots.Count; i++)
            {
                var slot = _slots[i];
                var offset = CarouselOffset(i);
                var distance = Mathf.Abs(offset);
                var visible = distance < CarouselFadeEdge;
                slot.Root.gameObject.SetActive(visible);
                if (!visible)
                    continue;

                var focus = 1f - Mathf.SmoothStep(0f, 1f, distance);
                slot.Root.anchoredPosition = new Vector2(offset * spacing, 0f);
                slot.Root.sizeDelta = new Vector2(spacing, canvas.y * .27f);
                slot.Group.alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, CarouselFadeEdge, distance));
                var edgeClearance = projectionHalfWidth - Mathf.Abs(offset * spacing) - spacing * .475f;
                slot.Group.alpha *= Mathf.Clamp01(edgeClearance / Mathf.Max(1f, spacing * .15f));
                slot.Group.blocksRaycasts = slot.Group.alpha > .25f;
                slot.Ring.rectTransform.anchoredPosition = new Vector2(0f, canvas.y * (labelHeight + .041f));
                slot.Ring.rectTransform.sizeDelta = new Vector2(spacing * .69f, canvas.y * .041f);
                slot.Ring.color = new Color(1f, 1f, 1f, 1f - focus);
                var nearbySize = Mathf.Lerp(.103f, .074f, Mathf.InverseLerp(1f, 3f, distance));
                var width = canvas.x * Mathf.Lerp(nearbySize, .269f, focus);
                var height = canvas.y * Mathf.Lerp(nearbySize * 1.47f, .293f, focus);
                var art = slot.WeaponImage.sprite.rect.size;
                slot.Weapon.sizeDelta = art * Mathf.Min(width / art.x, height / art.y);
                slot.Weapon.anchoredPosition = new Vector2(0f, canvas.y * Mathf.Lerp(weaponBase, .306f, focus));
                slot.Label.rectTransform.anchoredPosition = new Vector2(0f, canvas.y * labelHeight);
                slot.Label.rectTransform.sizeDelta = new Vector2(spacing * .95f, canvas.y * .047f);
                slot.Label.enabled = i != centerIndex;
            }

            for (var distance = Mathf.Min(4, _slots.Count / 2); distance > 0; distance--)
            {
                _slots[WrapCarouselIndex(centerIndex - distance)].Root.SetAsLastSibling();
                if (distance * 2 < _slots.Count)
                    _slots[WrapCarouselIndex(centerIndex + distance)].Root.SetAsLastSibling();
            }
            if (_slots.Count > 0)
                _slots[centerIndex].Root.SetAsLastSibling();
        }

        private void RefreshCarouselSlots()
        {
            for (var i = 0; i < _slots.Count; i++)
            {
                var slot = _slots[i];
                var weapon = _items[i];
                var progress = AppServices.SaveService.Current.inventory.GetOrCreateWeaponProgress(weapon.WeaponId);
                var resource = WeaponProgressionCatalog.TryGet(weapon.WeaponId, out var progression)
                    ? WeaponEvolutionIconResolver.ResolveCurrentIconResource(weapon.IconId, progression, progress)
                    : WeaponEvolutionIconResolver.ResolveCurrentIconResource(
                        weapon.IconId, progress.rank, (WeaponUpgradeBranch)progress.branch);
                var key = "Catalog/" + resource;
                if (!_sprites.TryGetValue(key, out var cropped))
                {
                    var original = LoadSprite(resource);
                    cropped = GlassUiStyle.CropCatalogWeaponSprite(original);
                    if (cropped != original)
                        _sprites.Add(key, cropped);
                }
                slot.WeaponImage.sprite = cropped;
                slot.Label.text = WeaponDisplayNames.Get(weapon.WeaponId);
            }
        }

        private void AddCarouselInput(GameObject target)
        {
            var graphic = target.GetComponent<Graphic>();
            if (graphic == null)
            {
                var hitArea = target.AddComponent<Image>();
                hitArea.sprite = _whiteSprite;
                hitArea.color = new Color(1f, 1f, 1f, 0f);
                hitArea.raycastTarget = true;
            }
            else
            {
                graphic.raycastTarget = true;
            }

            var trigger = target.GetComponent<EventTrigger>() ?? target.AddComponent<EventTrigger>();
            trigger.triggers ??= new List<EventTrigger.Entry>();
            AddEvent(trigger, EventTriggerType.PointerDown, data =>
            {
                if (data is PointerEventData pointer)
                {
                    if (_carouselSnapRoutine != null)
                    {
                        StopCoroutine(_carouselSnapRoutine);
                        _carouselSnapRoutine = null;
                    }
                    _carouselDragStart = pointer.position;
                    _carouselDragStartScroll = _carouselScroll;
                    _carouselDragLastPosition = pointer.position.x;
                    _carouselDragLastTime = Time.unscaledTime;
                    _carouselDragVelocity = 0f;
                    _carouselDragMoved = false;
                    _suppressNextCarouselClick = false;
                }
            });
            AddEvent(trigger, EventTriggerType.Drag, data =>
            {
                if (data is not PointerEventData pointer)
                {
                    return;
                }

                var delta = pointer.position - _carouselDragStart;
                if (Mathf.Abs(delta.x) < 8f || Mathf.Abs(delta.x) < Mathf.Abs(delta.y))
                {
                    return;
                }

                _carouselDragMoved = true;
                var canvasUnitsPerPixel = _weaponsContent.rect.width / Mathf.Max(1f, Screen.width);
                var now = Time.unscaledTime;
                var elapsed = Mathf.Max(0.012f, now - _carouselDragLastTime);
                _carouselDragVelocity = Mathf.Clamp((_carouselDragLastPosition - pointer.position.x)
                    * canvasUnitsPerPixel / elapsed, -2600f, 2600f);
                _carouselDragLastPosition = pointer.position.x;
                _carouselDragLastTime = now;
                if (_slots.Count > 1)
                    _carouselScroll = _carouselDragStartScroll - delta.x / (Screen.width * _projectionSpacing);
                ApplyPage();
            });
            AddEvent(trigger, EventTriggerType.EndDrag, data =>
            {
                if (data is not PointerEventData pointer)
                {
                    return;
                }

                if (!_carouselDragMoved)
                {
                    return;
                }

                _suppressNextCarouselClick = true;
                var fling = Time.unscaledTime - _carouselDragLastTime < 0.11f
                    ? _carouselDragVelocity * .065f / Mathf.Max(1f, _weaponsContent.rect.width * _projectionSpacing) : 0f;
                var target = Mathf.RoundToInt(_carouselScroll + fling);
                _carouselDragMoved = false;
                AnimateCarouselTo(target);
            });
            AddEvent(trigger, EventTriggerType.Scroll, data =>
            {
                if (data is PointerEventData pointer && Mathf.Abs(pointer.scrollDelta.y) > 0.01f)
                {
                    ChangePage(pointer.scrollDelta.y < 0f ? 1 : -1);
                }
            });
        }

        private static void AddEvent(EventTrigger trigger, EventTriggerType type, Action<BaseEventData> callback)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(data => callback?.Invoke(data));
            trigger.triggers.Add(entry);
        }

        private void Close()
        {
            var callback = _onClosed;
            _onClosed = null;
            Destroy(gameObject);
            callback?.Invoke();
        }

        private RectTransform CreateImage(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 sizeDelta, Vector2 anchoredPosition, string resourceName, bool preserveAspect,
            Color tint)
        {
            var rect = CreateRect(name, parent, anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = LoadSprite(resourceName);
            image.color = tint;
            image.preserveAspect = preserveAspect;
            image.raycastTarget = false;
            return rect;
        }

        private RectTransform CreateImageButton(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 sizeDelta, Vector2 anchoredPosition, string resourceName, Action onClick)
        {
            var rect = CreateImage(name, parent, anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition,
                resourceName, true, Color.white);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = CreateButtonColors();
            button.onClick.AddListener(() => onClick?.Invoke());
            return rect;
        }

        private RectTransform CreateTransparentButton(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 sizeDelta, Vector2 anchoredPosition, Action onClick)
        {
            var rect = CreateRect(name, parent, anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = _whiteSprite;
            image.color = Color.clear;
            image.raycastTarget = true;

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => onClick?.Invoke());
            return rect;
        }

        private TMP_Text CreateText(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 sizeDelta, Vector2 anchoredPosition, int fontSize,
            TextAlignmentOptions alignment, string value, GameTextRole role)
        {
            var rect = CreateRect(name, parent, anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            SciFiTextStyle.Apply(text, role, fontSize, alignment);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Truncate;
            text.text = value;

            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = TextShadowColor;
            shadow.effectDistance = new Vector2(0f, -3f);
            return text;
        }

        private TMP_Text CreateWorkshopDescriptionScroll(string name, Component parent, Vector2 anchorMin,
            Vector2 anchorMax, int fontSize, out ScrollRect scroll, Vector2 anchoredPosition = default)
        {
            var viewport = CreateRect(name + " Viewport", parent, anchorMin, anchorMax,
                new Vector2(0.5f, 0.5f), Vector2.zero, anchoredPosition);
            var viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.sprite = _whiteSprite;
            viewportImage.color = new Color(1f, 1f, 1f, 0f);
            viewportImage.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();

            var content = CreateRect(name + " Content", viewport, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, 1f), Vector2.zero);
            var text = CreateText(name, content, Vector2.zero, Vector2.one, new Vector2(0.5f, 1f),
                Vector2.zero, Vector2.zero, fontSize, TextAlignmentOptions.TopLeft, string.Empty, GameTextRole.Body);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.raycastTarget = false;

            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            return text;
        }

        private void BuildWorkshopDecorationSprites()
        {
            _workshopCheckpointTrack = PaintWorkshopSprite(128, 24, point =>
            {
                var distance = Mathf.Abs(point.y - 0.5f);
                var beam = WorkshopLightFalloff(distance, 0.045f, 0.17f);
                var halo = WorkshopLightFalloff(distance, 0.05f, 0.50f) * 0.44f;
                var tint = Color.Lerp(new Color(0.13f, 0.86f, 1f), new Color(0.48f, 0.56f, 1f), point.x);
                var color = Color.Lerp(tint, new Color(0.83f, 0.99f, 1f), beam * 0.85f);
                color.a = Mathf.Clamp01(beam + halo);
                return color;
            });
            _workshopCheckpoint = PaintWorkshopSprite(64, 64, point => PaintCheckpoint(point, false));
            _workshopLitCheckpoint = PaintWorkshopSprite(64, 64, point => PaintCheckpoint(point, true));
        }

        private static Color PaintCheckpoint(Vector2 point, bool lit)
        {
            var radius = (point - new Vector2(0.5f, 0.5f)).magnitude;
            var rim = WorkshopLightFalloff(Mathf.Abs(radius - 0.20f), 0.013f, 0.053f);
            var core = WorkshopLightFalloff(radius, 0.17f, 0.21f);
            var halo = WorkshopLightFalloff(radius, 0.19f, 0.49f) * (lit ? 0.90f : 0.25f);
            var light = Mathf.InverseLerp(0.30f, 0.70f, point.y);
            var inner = lit
                ? Color.Lerp(new Color(0.06f, 0.36f, 0.96f), new Color(0.20f, 0.96f, 1f), light)
                : Color.Lerp(new Color(0.025f, 0.09f, 0.26f), new Color(0.12f, 0.26f, 0.47f), light);
            var edge = lit ? new Color(0.86f, 1f, 1f) : new Color(0.39f, 0.68f, 0.99f);
            var glow = lit ? new Color(0.06f, 0.81f, 1f) : new Color(0.30f, 0.45f, 1f);
            var color = Color.Lerp(glow, Color.Lerp(inner, edge, rim), Mathf.Max(core, rim));
            color.a = Mathf.Clamp01(core + rim + halo);
            return color;
        }

        private static float WorkshopLightFalloff(float distance, float solidUntil, float fadesAt)
        {
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(solidUntil, fadesAt, distance));
        }

        private static Sprite PaintWorkshopSprite(int width, int height, Func<Vector2, Color> paint)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                    pixels[y * width + x] = paint(new Vector2((x + 0.5f) / width, (y + 0.5f) / height));
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect);
        }

        private void OnDestroy()
        {
            if (_workshopPearl != null)
                Destroy(_workshopPearl);
            foreach (var sprite in new[] { _workshopCheckpointTrack, _workshopCheckpoint, _workshopLitCheckpoint, _carouselRing })
            {
                if (sprite == null)
                    continue;
                Destroy(sprite.texture);
                Destroy(sprite);
            }

            foreach (var sprite in _sprites.Values)
                Destroy(sprite);
            Destroy(_whiteSprite);
        }

        private Sprite LoadSprite(string resourceName)
        {
            if (_sprites.TryGetValue(resourceName, out var cached))
            {
                return cached;
            }

            var texture = Resources.Load<Texture2D>(resourceName);
            if (texture == null)
            {
                return _whiteSprite;
            }

            var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 100f);
            _sprites[resourceName] = sprite;
            return sprite;
        }

        private static ColorBlock CreateButtonColors()
        {
            return new ColorBlock
            {
                normalColor = Color.white,
                highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f),
                pressedColor = new Color(0.88f, 0.92f, 0.95f, 1f),
                selectedColor = Color.white,
                disabledColor = new Color(0.58f, 0.62f, 0.66f, 0.65f),
                colorMultiplier = 1f,
                fadeDuration = 0.08f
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

        private sealed class DetailsOverlayClickHandler : MonoBehaviour, IPointerClickHandler
        {
            private ArchitectScreenController _owner;

            public void Initialize(ArchitectScreenController owner)
            {
                _owner = owner;
            }

            public void OnPointerClick(PointerEventData eventData)
            {
                if (_owner == null || _owner._detailsCard == null)
                {
                    return;
                }

                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                        _owner._detailsCard, eventData.position, eventData.pressEventCamera, out var localPoint))
                {
                    _owner.HideWeaponDetails();
                    return;
                }

                var cardRect = _owner._detailsCard.rect;
                if (!cardRect.Contains(localPoint))
                {
                    _owner.HideWeaponDetails();
                }
            }
        }
    }
}
