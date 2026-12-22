using System;
using System.Collections.Generic;
using Game.Core;
using Game.Core.Modes;
using Game.Core.Localization;
using Game.Data.Progression;
using Game.Data.Save;
using Game.Progression.Missions;
using Game.Progression.Modes;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Finish = Game.App.StarAtlasPlaque.Finish;

namespace Game.App
{
    public sealed partial class MenuSceneController : MonoBehaviour
    {
        internal const string SectorViewArt = "UI/Generated/Campaign/SectorView/";
        private bool UsesPioneerPanel => _selectedCampaignClusterIndex == 0;
        private GlassMenuHeader _campaignHeader;
        private Image _campaignSectorSky;
        private Material _campaignPearl;
        private Material _pioneerSky;
        private const string UiResourceRoot = "UI/Menu/";
        private static readonly Color BackgroundColor = new(0.02f, 0.025f, 0.03f);
        private static readonly Color TextShadowColor = new(0.02f, 0.03f, 0.05f, 0.88f);
        // Layout uses the Canvas reference resolution (1920 x 1080).
        private static readonly Vector2 CampaignCardSize = new(1850f, 910f);
        private static readonly Vector2 CampaignModeContentSize = new(1770f, 900f);
        private static readonly Vector2 CampaignModeLeftSize = new(1200f, 640f);
        private static readonly Vector2 CampaignModeLeftPosition = new(-320f, -8f);
        private static readonly Vector2 CampaignModeRightSize = new(520f, 650f);
        private static readonly Vector2 CampaignModeRightPosition = new(600f, -8f);
        private static readonly Vector2 CampaignStartButtonSize = new(490f, 100f);
        private const float CampaignDetailsWidth = 686f;
        private static readonly Vector4 CampaignCardSliceBorder = new(220f, 220f, 220f, 220f);

        private enum CampaignModeTab
        {
            Map,
            Raid,
            Arena,
            Bosses,
            Portal
        }

        private readonly Dictionary<string, Sprite> _sprites = new();

        private Sprite _whiteSprite;
        private GameObject _canvasObject;
        private GameObject _campaignCardOverlay;
        private RectTransform _campaignCardFrame;
        private ResourceInfoPopupController _resourceInfoPopup;
        private RectTransform _campaignModeContent;
        private CampaignModeTab _selectedCampaignMode;
        private RaidDifficulty _selectedRaidDifficulty = RaidDifficulty.Normal;
        private int _selectedPlanetIndex;
        private int _selectedCampaignClusterIndex;
        private string _selectedCampaignMissionId = string.Empty;
        private RectTransform _campaignMapDetails;
        private RectTransform _campaignPlanetPanel;
        private readonly List<RectTransform> _campaignPlanetButtons = new();
        private Image _campaignPlanetHalo;
        private float _planetPulseStart;
        private bool _showLaunchPrompts;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateForMenuScene()
        {
            if (SceneManager.GetActiveScene().name == GameSceneNames.Menu)
                OpenFromScene();
        }

        internal static void OpenFromScene()
        {
            AppServices.Initialize();
            if (!AppServices.SaveService.Current.settings.hasSelectedLanguage)
            {
                SettingsScreenController.OpenLanguagePicker(() => EnsureCreated(showLaunchPrompts: false));
                return;
            }

            EnsureCreated();
        }

        public static void EnsureCreated() => EnsureCreated(showLaunchPrompts: true);

        private static void EnsureCreated(bool showLaunchPrompts)
        {
            ClearStaleShopScreen();
            if (FindAnyObjectByType<MenuSceneController>() != null)
            {
                return;
            }

            var root = new GameObject("Menu Scene Controller");
            root.AddComponent<MenuSceneController>()._showLaunchPrompts = showLaunchPrompts;
        }

        private static void ClearStaleShopScreen()
        {
            var staleScreens = FindObjectsByType<ShopScreenController>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (var i = 0; i < staleScreens.Length; i++)
            {
                if (staleScreens[i] != null)
                {
                    Destroy(staleScreens[i].gameObject);
                }
            }
        }

        private void Awake()
        {
            AppServices.Initialize();
            _whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);

            BuildCamera();
            EnsureEventSystem();
            if (AppServices.Localization != null)
            {
                AppServices.Localization.LanguageChanged += RefreshForLanguage;
            }
            BuildMenu();
            Canvas.preWillRenderCanvases += FitAtlasToSafeArea;
        }

        private void OnDestroy()
        {
            Canvas.preWillRenderCanvases -= FitAtlasToSafeArea;
            if (_campaignPearl != null) Destroy(_campaignPearl);
            if (_pioneerSky != null) Destroy(_pioneerSky);
            if (AppServices.Localization != null)
            {
                AppServices.Localization.LanguageChanged -= RefreshForLanguage;
            }
        }

        private void Start()
        {
            if (RestorePortalAfterDungeon())
                return;

            // Arriving from a finished story battle: go straight back to the campaign
            // map with that mission's planet open. Runs here rather than in Awake so
            // the bootstrapper has already banked the mission completion and the card
            // shows the freshly cleared mission as done.
            var focusMissionId = GameSessionContext.ConsumePendingCampaignMissionView();
            if (!string.IsNullOrWhiteSpace(focusMissionId))
            {
                OpenCampaignCardForMission(focusMissionId);
                return;
            }

            if (GameSessionContext.TryConsumePendingBattleModeView(out var battleMode))
            {
                if (battleMode == BattleMode.Bosses) _selectedBoss = CurrentAtlasBossIndex();
                ShowCampaignCard(
                    restoreLastPlayedPlanet: false,
                    initialMode: ResolveCampaignModeTab(battleMode));
                return;
            }

            if (!_showLaunchPrompts)
                return;

            if (AppServices.TryConsumeDailyLoginTerminal())
            {
                DailyLoginTerminalController.Open(ShowFestiveRewardOrLoadoutReview);
                return;
            }

            ShowFestiveRewardOrLoadoutReview();
        }

        private static void ShowFestiveRewardOrLoadoutReview()
        {
            if (!FestiveRewardPopupController.TryOpen(ShowPendingLoadoutReview))
                ShowPendingLoadoutReview();
        }

        private static void ShowPendingLoadoutReview()
        {
            if (AppServices.TryConsumePendingLoadoutReview())
            {
                WeaponsScreenController.Open(null);
            }
        }

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null)
            {
                return;
            }

            var eventSystem = new GameObject("Menu EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<InputSystemUIInputModule>();
        }

        private static void BuildCamera()
        {
            var cameraObject = new GameObject("Menu Camera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = BackgroundColor;
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            cameraObject.tag = "MainCamera";
        }

        private void BuildMenu()
        {
            var saveData = AppServices.SaveService.Current;

            var canvasObject = new GameObject("Menu Canvas");
            _canvasObject = canvasObject;
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            var root = canvasObject.transform;
            BuildBridge(root);
            var chrome = CreateRect("Main Menu Controls", root, Vector2.zero, Vector2.one,
                CenterAnchor, Vector2.zero, Vector2.zero);
            _homeControls = chrome;
            _lastHomeSafeArea = default;
            ApplyHomeSafeArea();
            BuildBottomActions(chrome);
            BuildHomeHeader(root, saveData);
            _resourceInfoPopup.transform.SetAsLastSibling();
        }

        private void RefreshForLanguage()
        {
            var currentMode = _selectedCampaignMode;
            var restorePortalPage = _portalPage != null;
            var restoreInventory = _crewGearPage != null && _crewLounge == null;
            var restoreCrew = _crewLounge != null && _crewLounge.activeSelf;
            var crewSlots = _crewSlotCount;
            var crewFighter = _crewProfileId;
            var crewRecruitment = _crewRecruitmentOpen;
            var restoreLobby = _campaignCardOverlay != null;
            bool restoreArenaStandings = restoreLobby && currentMode == CampaignModeTab.Arena && _arenaStandings != null;
            float standingsPosition = restoreArenaStandings ? _arenaScroll.verticalNormalizedPosition : 1f;
            _arenaStandings = null;
            _arenaScroll = null;
            var restoreAtlas = _atlasRoot != null;
            if (_canvasObject != null)
            {
                _canvasObject.SetActive(false);
                Destroy(_canvasObject);
            }

            _campaignCardOverlay = null;
            _campaignHeader = null;
            _campaignPlanetHalo = null;
            _campaignMapDetails = null;
            _campaignCardFrame = null;
            _atlasRoot = null;
            _atlasFrame = null;
            _atlasPageContents = null;
            _dockWindow = null;
            _portalPage = null;
            _crewLounge = null;
            _crewSeats = null;
            _crewProfile = null;
            _crewGearPage = null;
            BuildMenu();
            if (restoreAtlas)
                ShowStarAtlas();
            if (restoreInventory)
                ShowCrewGearPage(null, "portalMenu.inventory");
            if (restoreLobby)
            {
                ShowCampaignCard(restoreLastPlayedPlanet: false, initialMode: currentMode);
                if (restoreArenaStandings)
                {
                    ShowArenaStandings();
                    _arenaScroll.verticalNormalizedPosition = standingsPosition;
                }
            }

            if (restorePortalPage)
            {
                ShowPortalPage();
            }

            if (!restoreCrew && !restoreInventory && !string.IsNullOrEmpty(crewFighter))
                ShowBridgeCrewProfile(crewFighter);
            if (restoreCrew)
            {
                OpenCrewLounge(crewSlots);
                if (!string.IsNullOrEmpty(crewFighter))
                    ShowCrewProfile(crewFighter);
                else if (crewRecruitment)
                    ShowCrewRecruitment();
            }
        }

        private void StartBattle()
        {
            AppServices.Session.SelectNextMission();
            AppServices.SceneLoader.Load(GameSceneNames.Battle);
        }

        private void OpenCampaign()
        {
            RestoreLastPlayedCampaignPlanet();
            _atlasPage = _selectedCampaignClusterIndex / AtlasSlotsPerPage;
            ShowStarAtlas();
        }

        public static void OpenBattleModeSelection()
        {
            var controller = FindAnyObjectByType<MenuSceneController>();
            controller?.OpenCampaign();
        }

        private void OpenCampaignCardForMission(string missionId)
        {
            if (AppServices.Missions != null)
            {
                for (var missionIndex = 0; missionIndex < AppServices.Missions.Length; missionIndex++)
                {
                    var mission = AppServices.Missions[missionIndex];
                    if (mission == null || !string.Equals(mission.MissionId, missionId, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    for (var sectorIndex = 0; sectorIndex < CampaignPlanetCatalog.Sectors.Length; sectorIndex++)
                    {
                        var planets = CampaignPlanetCatalog.Sectors[sectorIndex].Planets;
                        for (var planetIndex = 0; planetIndex < planets.Length; planetIndex++)
                        {
                            if (!string.Equals(planets[planetIndex].ChapterId, mission.ChapterId, StringComparison.Ordinal))
                            {
                                continue;
                            }

                            _selectedCampaignClusterIndex = sectorIndex;
                            _selectedPlanetIndex = planetIndex;
                            _selectedCampaignMissionId = string.Empty;
                            ShowCampaignCard(restoreLastPlayedPlanet: false);
                            return;
                        }
                    }

                    break;
                }
            }

            ShowCampaignCard(restoreLastPlayedPlanet: false);
        }

        private void ShowCampaignCard(
            bool restoreLastPlayedPlanet = true,
            CampaignModeTab initialMode = CampaignModeTab.Map)
        {
            if (_campaignCardOverlay != null || _canvasObject == null)
            {
                return;
            }

            if (restoreLastPlayedPlanet)
            {
                RestoreLastPlayedCampaignPlanet();
            }

            if (_atlasRoot == null)
            {
                _atlasPage = _selectedCampaignClusterIndex / AtlasSlotsPerPage;
                ShowStarAtlas();
            }

            _atlasInput.interactable = false;
            _atlasInput.blocksRaycasts = false;
            bool portal = initialMode == CampaignModeTab.Portal;
            _atlasHeader.SetActive(portal);
            var overlay = CreateRect("Campaign Card Overlay", _canvasObject.transform, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _campaignCardOverlay = overlay.gameObject;
            var blocker = overlay.gameObject.AddComponent<Image>();
            blocker.sprite = _whiteSprite;
            var scrim = GlassUiStyle.Scrim;
            scrim.a = portal ? .30f : .48f;
            blocker.color = scrim;
            blocker.raycastTarget = true;
            if (initialMode == CampaignModeTab.Map)
            {
                var sky = CreateImage("Campaign Sector Background", overlay, Vector2.zero, Vector2.one, CenterAnchor,
                    Vector2.zero, Vector2.zero, SectorViewArt + "pioneer-sky", false, null);
                sky.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                _campaignSectorSky = sky.GetComponent<Image>();
            }

            var card = CreateRect("Campaign Card", overlay, CenterAnchor, CenterAnchor, CenterAnchor,
                CampaignCardSize, Vector2.zero);
            _campaignCardFrame = card;
            var frame = CreateImage("Campaign Card Frame", card, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, GlassUiStyle.Dialog, false, null);
            frame.GetComponent<Image>().raycastTarget = true;
            bool arena = initialMode == CampaignModeTab.Arena;
            if (arena)
            {
                blocker.color = BackgroundColor;
                var wall = CreateRect("Arena Bulkhead", overlay, Vector2.zero, Vector2.one, CenterAnchor,
                    Vector2.zero, Vector2.zero);
                wall.gameObject.AddComponent<ArenaBulkhead>().raycastTarget = false;
                wall.SetAsFirstSibling();
            }
            bool bossSector = initialMode == CampaignModeTab.Bosses;
            if (bossSector) blocker.color = BackgroundColor;
            bool raid = initialMode == CampaignModeTab.Raid;
            frame.gameObject.SetActive(initialMode != CampaignModeTab.Map && !arena && !bossSector && !portal && !raid);
            _campaignModeContent = CreateRect("Campaign Mode Content", card, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), CampaignModeContentSize, Vector2.zero);
            if (portal)
            {
                SelectCampaignMode(initialMode);
                FitAtlasToSafeArea();
                return;
            }
            var popup = ResourceInfoPopupController.Create(overlay, workshopStyle: true);
            string title = initialMode switch
            {
                CampaignModeTab.Raid => GameText.RaidTitle(),
                CampaignModeTab.Arena => GameText.ModeArena(),
                CampaignModeTab.Bosses => GameText.ModeBosses(),
                CampaignModeTab.Portal => PortalText("mode.portal"),
                _ => GameText.CampaignMapTitle()
            };
            _campaignHeader = initialMode == CampaignModeTab.Map || arena || bossSector || raid
                ? GlassMenuHeader.Create(overlay, "Campaign", null, null)
                : GlassMenuHeader.Create(overlay, "Campaign", title, ReturnToStarAtlas, backName: "Close Campaign Card");
            if (initialMode == CampaignModeTab.Map)
                _campaignHeader.AddBreadcrumb("Campaign", "Close Campaign Card", ReturnToStarAtlas,
                    T(CampaignPlanetCatalog.Sectors[_selectedCampaignClusterIndex].LocalizationKey));
            if (arena || bossSector || raid)
            {
                _campaignHeader.AddBreadcrumb("Campaign", "Close Campaign Card", ReturnToStarAtlas, title);
                BindArenaBalances(_campaignHeader, popup);
            }
            else _campaignHeader.BindCommanderBalances("Campaign Coins", "Campaign Premium", popup, OpenShop);
            popup.transform.SetAsLastSibling();
            SelectCampaignMode(initialMode);
            FitAtlasToSafeArea();
        }

        private static CampaignModeTab ResolveCampaignModeTab(BattleMode mode)
        {
            return mode switch
            {
                BattleMode.Raid => CampaignModeTab.Raid,
                BattleMode.Pvp => CampaignModeTab.Arena,
                BattleMode.Bosses => CampaignModeTab.Bosses,
                _ => CampaignModeTab.Map
            };
        }

        private void SelectCampaignMode(CampaignModeTab mode)
        {
            if (mode == CampaignModeTab.Map)
            {
                _selectedCampaignMissionId = string.Empty;
            }

            _selectedCampaignMode = mode;
            if (_bossTerritory != null)
                _bossTerritory.gameObject.SetActive(mode == CampaignModeTab.Bosses);
            if (_campaignModeContent == null)
            {
                return;
            }

            for (var i = _campaignModeContent.childCount - 1; i >= 0; i--)
            {
                var previousContent = _campaignModeContent.GetChild(i).gameObject;
                previousContent.SetActive(false);
                Destroy(previousContent);
            }

            switch (mode)
            {
                case CampaignModeTab.Map:
                    BuildMapModeContent(_campaignModeContent);
                    break;
                case CampaignModeTab.Raid:
                    BuildRaidModeContent(_campaignModeContent);
                    break;
                case CampaignModeTab.Arena:
                    BuildArenaModeContent(_campaignModeContent);
                    break;
                case CampaignModeTab.Bosses:
                    BuildBossModeContent(_campaignModeContent);
                    break;
                case CampaignModeTab.Portal:
                    BuildPortalModeContent(_campaignModeContent);
                    break;
            }
        }

        private void BuildMapModeContent(Transform parent)
        {
            var sector = CampaignPlanetCatalog.Sectors[_selectedCampaignClusterIndex];
            _campaignHeader.SetBreadcrumbSection(T(sector.LocalizationKey));
            var sky = UsesPioneerPanel
                ? SectorViewArt + "pioneer-sky" : "UI/Generated/Campaign/" + sector.BackgroundResource;
            var art = LoadSprite(sky);
            _campaignSectorSky.sprite = art;
            if (UsesPioneerPanel && _pioneerSky == null)
            {
                var shader = Resources.Load<Shader>("UI/Generated/Campaign/PioneerSky");
                if (shader != null && shader.isSupported)
                {
                    _pioneerSky = new Material(shader);
                    _pioneerSky.SetTexture("_Sky", LoadSprite("UI/Generated/Campaign/atlas-background").texture);
                }
            }
            _campaignSectorSky.material = UsesPioneerPanel ? _pioneerSky : null;
            _campaignSectorSky.GetComponent<AspectRatioFitter>().aspectRatio = art.rect.width / art.rect.height;
            _campaignPlanetPanel = CreateRect("Campaign Planet Panel", parent, CenterAnchor, CenterAnchor, CenterAnchor,
                Vector2.zero, Vector2.zero);
            _campaignMapDetails = CreateImage("Campaign Map Details", parent, CenterAnchor, CenterAnchor,
                CenterAnchor, new Vector2(CampaignDetailsWidth, 819f), Vector2.zero, SatinMenuStyle.LargePanel, false, null);
            ApplyCampaignPearl(_campaignMapDetails);
            BuildCampaignMapDetails(_campaignMapDetails, sector.Planets);
            FitAtlasToSafeArea();
        }

        private void ApplyCampaignPearl(RectTransform panel)
        {
            if (_campaignPearl == null)
            {
                var shader = Resources.Load<Shader>("UI/Generated/Bosses/SteelTable/map-glass");
                if (shader != null && shader.isSupported)
                {
                    _campaignPearl = new Material(shader);
                    _campaignPearl.SetFloat("_PearlOnly", 1f);
                }
            }
            panel.GetComponent<Image>().material = _campaignPearl;
        }

        private void FitSectorPlanets(float safeWidth, float contentHeight)
        {
            var left = _campaignPlanetPanel;
            if (_selectedCampaignMode != CampaignModeTab.Map || left == null) return;
            var bounds = Rect.MinMaxRect(-safeWidth * .5f + 30f, -contentHeight * .5f + 22f,
                _campaignMapDetails.anchoredPosition.x + _campaignMapDetails.rect.xMin - 28f, contentHeight * .5f - 22f);
            left.anchoredPosition = bounds.center;
            if ((left.sizeDelta - bounds.size).sqrMagnitude < 1f) return;
            left.sizeDelta = bounds.size;
            foreach (Transform child in left)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            var sector = CampaignPlanetCatalog.Sectors[_selectedCampaignClusterIndex];
            var planets = sector.Planets;
            var isSectorUnlocked = IsCampaignSectorUnlocked(_selectedCampaignClusterIndex);
            var topCount = (planets.Length + 1) / 2;
            var spacing = Mathf.Min(560f, 1110f / Mathf.Max(1, topCount));
            var diameter = Mathf.Min(233f, spacing * .86f);
            var constellation = sector.Constellation.Length > 0;
            var positions = new Vector2[planets.Length];
            if (constellation)
            {
                var template = sector.Constellation;
                var min = template[0];
                var max = min;
                diameter = 316f;
                for (var i = 0; i < positions.Length; i++)
                {
                    min = Vector2.Min(min, template[i]);
                    max = Vector2.Max(max, template[i]);
                    for (var j = 0; j < i; j++)
                        diameter = Mathf.Min(diameter, Vector2.Distance(template[i], template[j]) - 12f);
                }
                var rim = diameter * .60f;
                var bottom = diameter * .46f + 82f;
                var span = max - min;
                var spread = new Vector2(
                    Mathf.Clamp((bounds.width - 2f * rim) / Mathf.Max(1f, span.x), 0f, 1.38f),
                    Mathf.Clamp((bounds.height - rim - bottom) / Mathf.Max(1f, span.y), 0f, 1.38f));
                for (var i = 0; i < positions.Length; i++)
                    positions[i] = Vector2.Scale(template[i] - (min + max) * .5f, spread) + Vector2.up * ((bottom - rim) * .5f);
            }
            var unlocked = new bool[planets.Length];
            var cleared = new bool[planets.Length];
            _campaignPlanetButtons.Clear();
            _campaignPlanetHalo = null;
            for (var i = 0; i < planets.Length; i++)
            {
                if (!constellation)
                {
                    var firstRow = i < topCount;
                    var rowCount = firstRow ? topCount : planets.Length - topCount;
                    var column = firstRow ? i : planets.Length - 1 - i;
                    positions[i] = new Vector2((column - (rowCount - 1) * .5f) * spacing, firstRow ? 170f : -158f);
                }
                unlocked[i] = isSectorUnlocked && IsPlanetReachable(i);
                cleared[i] = IsCampaignPlanetComplete(planets[i].ChapterId);
            }

            var route = CreateRect("Campaign Planet Route", left, CenterAnchor, CenterAnchor, CenterAnchor,
                bounds.size, Vector2.zero);
            var surfaceOffset = Vector2.down * (diameter * .46f);
            for (var i = 1; i < planets.Length; i++)
            {
                var color = SectorRouteColor(cleared[i - 1] && cleared[i], unlocked[i]);
                if (constellation)
                    DrawConstellationLeg(route, positions, i, diameter, color);
                else
                    BuildSectorRouteLeg(route, positions[i - 1] + surfaceOffset, positions[i] + surfaceOffset, color);
            }
            for (var i = 0; i < planets.Length; i++)
                BuildSectorPlanet(left, planets[i], i, positions[i], diameter, unlocked[i], cleared[i], surfaceOffset.y,
                    constellation ? 310f : spacing, constellation ? route : null);
        }

        private void BuildSectorPlanet(Transform parent, CampaignPlanetCatalog.Planet planet, int index,
            Vector2 position, float diameter, bool reachable, bool cleared, float routeY, float spacing, RectTransform constellationRoute)
        {
            var number = index + 1;
            var button = CreateImageButton($"Campaign Planet {number}", parent, CenterAnchor, CenterAnchor,
                CenterAnchor, Vector2.one * diameter, position, $"UI/Generated/Campaign/{planet.MapResource}",
                () => SelectCampaignPlanet(index));
            var selectable = button.GetComponent<Button>();
            selectable.interactable = reachable;
            selectable.transition = Selectable.Transition.None;
            var hitArea = button.GetComponent<Image>();
            hitArea.color = Color.clear;
            var picture = CreateRect("Planet Skin", button, Vector2.zero, Vector2.one, CenterAnchor,
                Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            picture.sprite = hitArea.sprite;
            picture.preserveAspect = true;
            picture.raycastTarget = false;
            picture.color = !reachable ? new Color(.65f, .68f, .74f) : cleared ? new Color(.82f, .87f, .84f) : Color.white;
            _campaignPlanetButtons.Add(button);

            // The mask has 1/16 of the source size in padding on each side.
            var halo = CreateRect("Planet Selection Halo", button, CenterAnchor, CenterAnchor, CenterAnchor,
                Vector2.one * diameter * 1.125f, Vector2.zero).gameObject.AddComponent<Image>();
            halo.preserveAspect = true;
            halo.raycastTarget = false;
            halo.transform.SetAsFirstSibling();
            var orbitSize = new Vector2(diameter * 1.13f, diameter * .46f);
            var orbitPosition = Vector2.down * (diameter * .19f);
            var far = CreateRect("Far Orbit", button, CenterAnchor, CenterAnchor, CenterAnchor,
                orbitSize, orbitPosition).gameObject.AddComponent<CampaignOrbit>();
            far.raycastTarget = false;
            far.transform.SetAsFirstSibling();
            var near = CreateRect("Near Orbit", button, CenterAnchor, CenterAnchor, CenterAnchor,
                orbitSize, orbitPosition).gameObject.AddComponent<CampaignOrbit>();
            near.NearSide = true;
            near.raycastTarget = false;
            var pointer = AtlasIcon("Planet Pointer", button, SectorViewArt + "play-mark", 40,
                Vector2.up * (diameter * .545f));
            pointer.color = new Color32(255,186,45,255);
            pointer.rectTransform.localEulerAngles = Vector3.back * 90;
            if (!reachable || cleared)
            {
                var status = CreateLobbyImage(button, $"Campaign Planet {number} {(reachable ? "Liberated" : "Lock")}",
                    SectorViewArt + (reachable ? "liberated-hologram" : "planet-lock"),
                    reachable ? new Vector2(diameter * .34f, diameter * .31f) : Vector2.zero,
                    Vector2.one * diameter * .35f, keepAspect: true);
                status.GetComponent<Image>().raycastTarget = false;
            }

            var routeColor = SectorRouteColor(cleared, reachable);
            if (constellationRoute == null)
                DrawSectorRouteDot(parent, "Campaign Planet Node", position + Vector2.up * routeY, 28f, routeColor);
            var labelWidth = Mathf.Min(diameter * .94f, spacing - 8f);
            var captionPosition = position + Vector2.up * (routeY - 38f);
            if (constellationRoute != null)
                captionPosition = ClearRouteCaption(captionPosition, labelWidth, constellationRoute);
            var label = CreateRect($"Planet {number} Caption", button, CenterAnchor, CenterAnchor, CenterAnchor,
                new Vector2(labelWidth, 57f), captionPosition - position);
            var plaque = label.gameObject.AddComponent<StarAtlasPlaque>();
            plaque.raycastTarget = true;
            CampaignLabel($"Planet {number} Label", label, T(planet.LocalizationKey), 33,
                new Vector2(labelWidth - 76f, 45f), new Vector2(25f,0f));
            var badge = AtlasDisc(label, "Planet Number Plate", 46f, 31f - labelWidth * .5f, Finish.Navy);
            AtlasLabel("Planet Number", badge, number.ToString("00"), 26, new Vector2(42,36)).color = Color.white;
            ApplyCampaignPlanetSelection(button, index == _selectedPlanetIndex);
        }

        private static Color SectorRouteColor(bool cleared, bool reachable) => cleared
            ? new Color(.38f, 1f, .73f) : reachable ? new Color(1f, .84f, .48f) : new Color(.57f, .66f, .82f);

        private static Vector2 ClearRouteCaption(Vector2 center, float width, RectTransform route)
        {
            // Keep the caption near its planet, allowing for the translated name and the number plate.
            var halfWidth = width * .5f + 14f;
            var limit = route.rect.width * .5f - width * .5f;
            for (var distance = 0; distance <= 180; distance += 9)
            {
                for (var side = -1; side <= 1; side += 2)
                {
                    var x = center.x + side * distance;
                    if (Mathf.Abs(x) > limit)
                        continue;
                    var clear = true;
                    foreach (RectTransform mark in route)
                    {
                        var delta = mark.anchoredPosition - new Vector2(x, center.y);
                        if (Mathf.Abs(delta.x) < halfWidth && Mathf.Abs(delta.y) < 29f)
                        {
                            clear = false;
                            break;
                        }
                    }
                    if (clear)
                        return new Vector2(x, center.y);
                }
            }
            return center;
        }

        private void DrawSectorRouteDot(Transform parent, string name, Vector2 position, float size, Color color)
        {
            var dot = CreateLobbyImage(parent, name, SectorViewArt + "route-node", position, Vector2.one * size);
            dot.GetComponent<Image>().color = color;
            dot.GetComponent<Image>().raycastTarget = false;
        }

        private void DrawConstellationLeg(Transform parent, Vector2[] points, int endIndex, float diameter, Color color)
        {
            var start = points[endIndex - 1];
            var end = points[endIndex];
            var previous = points[Mathf.Max(0, endIndex - 2)];
            var next = points[Mathf.Min(points.Length - 1, endIndex + 1)];
            var length = Vector2.Distance(start, end);
            var handle = length * .29f;
            var a = start + (end - previous).normalized * handle;
            var b = end - (next - start).normalized * handle;
            var centerGap = diameter * .40f;
            var count = 2 * Mathf.CeilToInt(length / 44f) + 1;
            for (var i = 0; i < count; i++)
            {
                var t = (i + .5f) / count;
                var u = 1f - t;
                var at = u * u * u * start + 3f * u * u * t * a + 3f * u * t * t * b + t * t * t * end;
                if (Vector2.Distance(at, start) < centerGap || Vector2.Distance(at, end) < centerGap)
                    continue;
                var tangent = u * u * (a - start) + 2f * u * t * (b - a) + t * t * (end - b);
                var arrow = i == count / 2;
                var mark = CreateLobbyImage(parent, arrow ? "Campaign Planet Connector Arrow" : "Campaign Planet Connector",
                    SectorViewArt + (arrow ? "route-arrow" : "route-dash"), at,
                    arrow ? new Vector2(23f, 29f) : new Vector2(18f, 8.5f));
                mark.localEulerAngles = Vector3.forward * (Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg);
                var image = mark.GetComponent<Image>();
                image.color = color;
                image.raycastTarget = false;
            }
        }

        private void BuildSectorRouteLeg(Transform parent, Vector2 start, Vector2 end, Color color)
        {
            if (Mathf.Approximately(start.y, end.y))
            {
                DrawSectorRouteSegment(parent, start, end, color, true);
                return;
            }
            var turnX = Mathf.Max(start.x, end.x) + 158f;
            const float corner = 34f;
            var upper = new Vector2(turnX - corner, start.y);
            var shoulder = new Vector2(turnX, start.y - corner);
            var knee = new Vector2(turnX, end.y + corner);
            var lower = new Vector2(turnX - corner, end.y);
            DrawSectorRouteSegment(parent, start, upper, color, false);
            DrawSectorRouteSegment(parent, upper, shoulder, color, false);
            DrawSectorRouteSegment(parent, shoulder, knee, color, true);
            DrawSectorRouteSegment(parent, knee, lower, color, false);
            DrawSectorRouteSegment(parent, lower, end, color, false);
        }

        private void DrawSectorRouteSegment(Transform parent, Vector2 start, Vector2 end, Color color, bool arrow)
        {
            var direction = end - start;
            var rotation = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            var dashCount = Mathf.Max(1, Mathf.RoundToInt(direction.magnitude / 26f));
            for (var i = 0; i < dashCount; i++)
            {
                var t = (i + .5f) / dashCount;
                if (arrow && Mathf.Abs(t - .5f) * direction.magnitude < 23f)
                    continue;
                var dash = CreateLobbyImage(parent, "Campaign Planet Connector", SectorViewArt + "route-dash",
                    Vector2.Lerp(start, end, t), new Vector2(20f, 10f));
                dash.localEulerAngles = Vector3.forward * rotation;
                dash.GetComponent<Image>().color = color;
                dash.GetComponent<Image>().raycastTarget = false;
            }
            if (!arrow)
                return;
            var arrowRect = CreateLobbyImage(parent, "Campaign Planet Connector Arrow", SectorViewArt + "route-arrow",
                (start + end) * .5f, new Vector2(24f, 32f));
            arrowRect.localEulerAngles = Vector3.forward * rotation;
            arrowRect.GetComponent<Image>().color = color;
            arrowRect.GetComponent<Image>().raycastTarget = false;
        }

        private TMP_Text CampaignLabel(string name, RectTransform parent, string text, int size, Vector2 bounds,
            Vector2 position)
        {
            var label = AtlasLabel(name, parent, text, size, bounds, position);
            SciFiTextStyle.ApplyPearlCatalog(label, GameTextRole.Button, size, TextAlignmentOptions.Center);
            label.enableAutoSizing = true;
            label.fontSizeMin = 16;
            label.fontSizeMax = size;
            return label;
        }

        private void BuildCampaignMapDetails(Transform parent, CampaignPlanetCatalog.Planet[] planets)
        {
            for (var i = parent.childCount - 1; i >= 0; i--)
            {
                var old = parent.GetChild(i).gameObject;
                old.SetActive(false);
                Destroy(old);
            }

            var selected = planets[Mathf.Clamp(_selectedPlanetIndex, 0, planets.Length - 1)];
            var details = (RectTransform)parent;
            var emblem = AtlasIcon("Campaign Planet Title Emblem", details, SectorViewArt + "planet-emblem",
                100, new Vector2(-141, 344));
            emblem.color = SatinMenuStyle.Ink;
            CampaignLabel("Campaign Planet Title", details, T(selected.LocalizationKey), 68,
                new Vector2(376, 92), new Vector2(109, 344)).alignment = TextAlignmentOptions.MidlineLeft;
            var well = CreateRect("Campaign Mission Panel", details, CenterAnchor, CenterAnchor, CenterAnchor,
                new Vector2(646, 479), new Vector2(0, 36));
            var inset = well.gameObject.AddComponent<StarAtlasPlaque>();
            inset.Surface = Finish.Inset;
            inset.raycastTarget = false;
            var isSectorLocked = !IsCampaignSectorUnlocked(_selectedCampaignClusterIndex);
            var isReachable = !isSectorLocked && IsPlanetReachable(_selectedPlanetIndex);
            if (!isReachable || string.IsNullOrWhiteSpace(selected.ChapterId))
            {
                BuildCampaignPlanetLockMessage(parent);
                return;
            }

            var chapterMissions = new List<MissionDefinition>(4);
            if (AppServices.Missions != null)
            {
                foreach (var mission in AppServices.Missions)
                {
                    if (mission == null || !string.Equals(mission.ChapterId, selected.ChapterId, System.StringComparison.Ordinal))
                    {
                        continue;
                    }

                    chapterMissions.Add(mission);
                    if (chapterMissions.Count == 4)
                    {
                        break;
                    }
                }
            }

            if (chapterMissions.Count == 0)
            {
                BuildCampaignPlanetLockMessage(parent);
                return;
            }

            var hasIncompleteMission = EnsureSelectedCampaignMission(selected.ChapterId);
            var rowSpacing = Mathf.Min(154f, 459f / chapterMissions.Count);
            for (int i = 0; i < chapterMissions.Count; i++)
            {
                var mission = chapterMissions[i];
                float y = ((chapterMissions.Count - 1) * .5f - i) * rowSpacing;
                bool complete = IsCampaignMissionCompleted(mission.MissionId);
                bool available = !complete && IsCampaignMissionAvailable(selected.ChapterId, mission.MissionId);
                bool selectedRow = available && mission.MissionId == _selectedCampaignMissionId;
                BuildCampaignMissionCard(well, mission, i + 1, y, rowSpacing * .76f, complete, available, selectedRow);
            }
            for (int i = 1; i < chapterMissions.Count; i++)
            {
                var arrow = AtlasIcon("Difficulty Progress Arrow " + i, well, SectorViewArt + "route-arrow",
                    rowSpacing * .24f, new Vector2(-207, (chapterMissions.Count * .5f - i) * rowSpacing));
                arrow.rectTransform.localEulerAngles = Vector3.back * 90;
                arrow.color = IsCampaignMissionCompleted(chapterMissions[i-1].MissionId)
                    ? new Color32(68, 255, 208, 255) : new Color32(118, 185, 247, 255);
            }

            if (hasIncompleteMission && IsSelectedCampaignMissionAvailable(selected.ChapterId))
            {
                var start = CampaignCapsule("Open Selected Mission", details, -290, 598, 122, Finish.Ice,
                    true, StartSelectedCampaignMission);
                CampaignLabel("Open Selected Mission Label", start, GameText.EnterBattle(), 60,
                    new Vector2(400, 88), new Vector2(45,0));
                var play = AtlasIcon("Campaign Start Play Symbol", start, SectorViewArt + "play-mark",
                    54, new Vector2(-151, 0));
                play.color = SatinMenuStyle.Ink;
            }
            else if (!hasIncompleteMission)
            {
                AtlasIcon("Planet Liberation Seal", details, SectorViewArt + "liberated-hologram", 123, new Vector2(0,-290));
            }
        }

        private void BuildCampaignPlanetLockMessage(Transform parent)
        {
            var details = (RectTransform)parent;
            AtlasIcon("Campaign Locked", details, SectorViewArt + "planet-lock", 128, new Vector2(0, 105));
            var message = AtlasLabel("Campaign Planet Lock Message", details, GameText.CampaignPreviousPlanetLockedFromSigma(),
                35, new Vector2(528, 142), new Vector2(0, -50));
            message.textWrappingMode = TextWrappingModes.Normal;
            message.color = Color.white;
        }

        private static RectTransform CampaignCapsule(string name, RectTransform parent, float y,
            float width, float height, Finish finish, bool available, Action action)
        {
            var rect = CreateRect(name, parent, CenterAnchor, CenterAnchor, CenterAnchor,
                new Vector2(width, height), new Vector2(0, y));
            var plate = rect.gameObject.AddComponent<StarAtlasPlaque>();
            plate.Surface = finish;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            var colors = CreateButtonColors();
            colors.disabledColor = Color.white;
            button.colors = colors;
            button.interactable = available;
            button.onClick.AddListener(() => { if (button.IsInteractable()) action(); });
            return rect;
        }

        private void BuildCampaignMissionCard(RectTransform parent, MissionDefinition mission, int number, float y,
            float height, bool completed, bool available, bool selected)
        {
            var finish = completed ? Finish.Completed : selected ? Finish.Amber : Finish.Pending;
            var card = CampaignCapsule($"Campaign Mission Card {number}", parent, y, selected ? 610 : 598,
                height, finish, available, () => SelectCampaignMission(mission.MissionId));
            string icon = mission.Difficulty switch { 0 => "raid_scout", 2 => "raid_heavy", _ => "raid_assault" };
            var portrait = CreateLobbyImage(card, "Difficulty Droid", RaidArt + icon, new Vector2(-205, 5),
                new Vector2(186, height + 13), keepAspect: true);
            portrait.GetComponent<Image>().raycastTarget = false;
            var title = CampaignLabel("Mission Difficulty", card, GameText.MissionDifficulty(mission.Difficulty),
                47, new Vector2(323, height - 14), new Vector2(56,0));
            title.alignment = TextAlignmentOptions.MidlineLeft;
            title.color = selected ? SatinMenuStyle.Ink : Color.white;
            if (completed)
                AtlasIcon($"Campaign Mission {number} Completed", card, SectorViewArt + "liberated-hologram",
                    65, new Vector2(239, 0));
            if (selected)
                AtlasIcon("Selected Mission Marker", card, SectorViewArt + "play-mark", 48, new Vector2(243, 0))
                    .color = new Color32(236, 129, 6, 255);
        }

        private bool IsPlanetReachable(int planetIndex)
        {
            var sector = CampaignPlanetCatalog.Sectors[Mathf.Clamp(_selectedCampaignClusterIndex, 0, CampaignPlanetCatalog.Sectors.Length - 1)];
            if (planetIndex < 0 || planetIndex >= sector.Planets.Length)
            {
                return false;
            }

            var planet = sector.Planets[planetIndex];
            // Admin mode unlocks every implemented map for QA, but cannot
            // bypass content that does not own an arena yet.
            if (string.IsNullOrWhiteSpace(planet.ChapterId) || string.IsNullOrWhiteSpace(planet.ArenaId))
            {
                return false;
            }

            if (AppServices.IsAdminModeEnabled)
            {
                return true;
            }

            if (planetIndex <= 0)
            {
                return true;
            }

            var previous = sector.Planets[planetIndex - 1];
            if (string.IsNullOrWhiteSpace(previous.ChapterId) || AppServices.Missions == null)
            {
                return false;
            }

            return HasCompletedMissionForChapter(previous.ChapterId)
                || HasUnlockedMissionForChapter(sector.Planets[planetIndex].ChapterId);
        }

        private static bool HasCompletedMissionForChapter(string chapterId)
        {
            for (var i = 0; i < AppServices.Missions.Length; i++)
            {
                var mission = AppServices.Missions[i];
                if (mission != null && string.Equals(mission.ChapterId, chapterId, StringComparison.Ordinal)
                    && IsCampaignMissionCompleted(mission.MissionId))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasUnlockedMissionForChapter(string chapterId)
        {
            var highestUnlockedMissionIndex = AppServices.SaveService?.Current?.campaign?.highestUnlockedMissionIndex ?? -1;
            for (var i = 0; i < AppServices.Missions.Length; i++)
            {
                var mission = AppServices.Missions[i];
                if (mission != null && string.Equals(mission.ChapterId, chapterId, StringComparison.Ordinal))
                {
                    return highestUnlockedMissionIndex >= i;
                }
            }

            return false;
        }

        private bool IsCampaignSectorUnlocked(int sectorIndex)
        {
            if (AppServices.IsAdminModeEnabled)
            {
                return true;
            }

            if (sectorIndex <= 0)
            {
                return true;
            }

            return IsCampaignSectorComplete(sectorIndex - 1);
        }

        private bool IsCampaignClusterComplete()
        {
            return IsCampaignSectorComplete(0);
        }

        private bool IsCampaignSectorComplete(int sectorIndex)
        {
            var planets = CampaignPlanetCatalog.Sectors[Mathf.Clamp(sectorIndex, 0, CampaignPlanetCatalog.Sectors.Length - 1)].Planets;
            var hasChapter = false;
            foreach (var planet in planets)
            {
                if (string.IsNullOrEmpty(planet.ChapterId))
                    continue;
                hasChapter = true;
                if (!IsCampaignPlanetComplete(planet.ChapterId))
                    return false;
            }
            return hasChapter;
        }

        private static bool IsCampaignPlanetComplete(string chapterId)
        {
            if (string.IsNullOrWhiteSpace(chapterId) || AppServices.Missions == null)
                return false;

            var hasMission = false;
            foreach (var mission in AppServices.Missions)
            {
                if (mission == null || !string.Equals(mission.ChapterId, chapterId, StringComparison.Ordinal))
                    continue;
                hasMission = true;
                if (!IsCampaignMissionCompleted(mission.MissionId))
                    return false;
            }
            return hasMission;
        }

        private static bool IsCampaignMissionCompleted(string missionId)
        {
            var completed = AppServices.SaveService?.Current?.campaign?.completedMissionIds;
            return completed != null && completed.Contains(missionId);
        }

        private RectTransform CreateModePanel(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var panel = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), size, position);
            var image = panel.gameObject.AddComponent<Image>();
            image.sprite = _whiteSprite;
            image.color = new Color(1f, 1f, 1f, 0f);
            image.raycastTarget = false;
            AddModeSectionBorder(panel.gameObject);
            return panel;
        }

        private RectTransform CreateModeImage(Transform parent, string name, string resource, Vector2 position, Vector2 size)
        {
            var image = CreateImage(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), size, position, resource, false, Color.white);
            image.GetComponent<Image>().raycastTarget = false;
            AddModeSectionBorder(image.gameObject);
            return image;
        }

        private static void AddModeSectionBorder(GameObject target)
        {
            const float thickness = 2f;
            var color = new Color(0.31f, 0.85f, 1f, 0.92f);
            var sprite = target.GetComponent<Image>()?.sprite;
            var parent = target.transform;

            CreateModeBorderLine("Border Top", parent, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, thickness), Vector2.zero, sprite, color);
            CreateModeBorderLine("Border Bottom", parent, Vector2.zero, new Vector2(1f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, thickness), Vector2.zero, sprite, color);
            CreateModeBorderLine("Border Left", parent, Vector2.zero, new Vector2(0f, 1f),
                new Vector2(0f, 0.5f), new Vector2(thickness, 0f), Vector2.zero, sprite, color);
            CreateModeBorderLine("Border Right", parent, new Vector2(1f, 0f), Vector2.one,
                new Vector2(1f, 0.5f), new Vector2(thickness, 0f), Vector2.zero, sprite, color);
        }

        private static void CreateModeBorderLine(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 size, Vector2 position, Sprite sprite, Color color)
        {
            var line = CreateRect(name, parent, anchorMin, anchorMax, pivot, size, position);
            var image = line.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
        }

        private TMP_Text CreateModeText(Transform parent, string name, string value, Vector2 position, int fontSize,
            TextAlignmentOptions alignment, Color color, float width = 560f)
        {
            var text = CreateLabel(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), fontSize, alignment, value);
            text.fontSize = fontSize + 8;
            text.rectTransform.sizeDelta = new Vector2(width, 78f);
            text.rectTransform.anchoredPosition = position;
            text.color = color;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private RectTransform CreateModeButton(Transform parent, string name, string label, Vector2 position, Action onClick, bool green = false)
        {
            var button = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), green ? CampaignStartButtonSize : new Vector2(310f, 88f), position);
            var image = button.gameObject.AddComponent<Image>();
            image.sprite = LoadSprite(GlassUiStyle.Button);
            image.color = green ? Color.white : GlassUiStyle.Secondary;
            image.raycastTarget = true;
            var selectable = button.gameObject.AddComponent<Button>();
            selectable.targetGraphic = image;
            selectable.onClick.AddListener(() => onClick?.Invoke());
            var text = CreateLabel($"{name} Label", button, Vector2.zero, Vector2.one, 25, TextAlignmentOptions.Center, label);
            text.fontSize = green ? 34 : 27;
            if (green)
            {
                text.fontWeight = FontWeight.Bold;
            }
            text.color = Color.white;
            text.raycastTarget = false;
            return button;
        }

        private void StartSelectedCampaignMission()
        {
            if (AppServices.Session == null)
            {
                return;
            }

            var sector = CampaignPlanetCatalog.Sectors[Mathf.Clamp(_selectedCampaignClusterIndex, 0, CampaignPlanetCatalog.Sectors.Length - 1)];
            var selectedPlanet = sector.Planets[Mathf.Clamp(_selectedPlanetIndex, 0, sector.Planets.Length - 1)];
            if (string.IsNullOrWhiteSpace(_selectedCampaignMissionId)
                || !IsPlanetReachable(_selectedPlanetIndex)
                || string.IsNullOrWhiteSpace(selectedPlanet.ArenaId))
            {
                return;
            }

            var missionIndex = -1;
            if (AppServices.Missions != null)
            {
                for (var i = 0; i < AppServices.Missions.Length; i++)
                {
                    var mission = AppServices.Missions[i];
                    if (mission != null && string.Equals(mission.MissionId, _selectedCampaignMissionId, StringComparison.Ordinal)
                        && string.Equals(mission.ChapterId, selectedPlanet.ChapterId, StringComparison.Ordinal)
                        && !IsCampaignMissionCompleted(mission.MissionId)
                        && IsCampaignMissionAvailable(selectedPlanet.ChapterId, mission.MissionId))
                    {
                        missionIndex = i;
                        break;
                    }
                }
            }

            if (missionIndex < 0)
            {
                return;
            }

            RememberLastPlayedCampaignPlanet(selectedPlanet.ChapterId);
            AppServices.Session.SelectMission(missionIndex);
            if (!string.IsNullOrWhiteSpace(selectedPlanet.ArenaId))
            {
                GameSessionContext.SelectArena(
                    AppServices.Content?.ResolveArenaIndexById(selectedPlanet.ArenaId) ?? 0,
                    selectedPlanet.ArenaId);
            }
            HideCampaignCard();
            AppServices.SceneLoader.Load(GameSceneNames.Battle);
        }

        private void RestoreLastPlayedCampaignPlanet()
        {
            var chapterId = AppServices.SaveService?.Current?.campaign?.lastPlayedPlanetChapterId;
            if (string.IsNullOrWhiteSpace(chapterId))
            {
                return;
            }

            for (var sectorIndex = 0; sectorIndex < CampaignPlanetCatalog.Sectors.Length; sectorIndex++)
            {
                var planets = CampaignPlanetCatalog.Sectors[sectorIndex].Planets;
                for (var planetIndex = 0; planetIndex < planets.Length; planetIndex++)
                {
                    if (!string.Equals(planets[planetIndex].ChapterId, chapterId, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    _selectedCampaignClusterIndex = sectorIndex;
                    _selectedPlanetIndex = planetIndex;
                    _selectedCampaignMissionId = string.Empty;
                    return;
                }
            }
        }

        private static void RememberLastPlayedCampaignPlanet(string chapterId)
        {
            var saveService = AppServices.SaveService;
            var saveData = saveService?.Current;
            if (saveData?.campaign == null || string.IsNullOrWhiteSpace(chapterId)
                || string.Equals(saveData.campaign.lastPlayedPlanetChapterId, chapterId, StringComparison.Ordinal))
            {
                return;
            }

            saveData.campaign.lastPlayedPlanetChapterId = chapterId;
            saveService.Save(saveData);
        }

        private bool EnsureSelectedCampaignMission(string chapterId)
        {
            if (AppServices.Missions == null || string.IsNullOrWhiteSpace(chapterId))
            {
                _selectedCampaignMissionId = string.Empty;
                return false;
            }

            var hasSelectedMissionOnPlanet = false;
            var firstIncompleteMissionId = string.Empty;
            for (var i = 0; i < AppServices.Missions.Length; i++)
            {
                var mission = AppServices.Missions[i];
                if (mission == null || !string.Equals(mission.ChapterId, chapterId, StringComparison.Ordinal))
                {
                    continue;
                }

                if (string.Equals(mission.MissionId, _selectedCampaignMissionId, StringComparison.Ordinal))
                {
                    hasSelectedMissionOnPlanet = true;
                }

                if (string.IsNullOrWhiteSpace(firstIncompleteMissionId) && !IsCampaignMissionCompleted(mission.MissionId))
                {
                    firstIncompleteMissionId = mission.MissionId;
                }
            }

            if (!hasSelectedMissionOnPlanet)
            {
                _selectedCampaignMissionId = firstIncompleteMissionId;
            }

            return !string.IsNullOrWhiteSpace(firstIncompleteMissionId);
        }

        private bool IsSelectedCampaignMissionAvailable(string chapterId)
        {
            if (AppServices.Missions == null || string.IsNullOrWhiteSpace(_selectedCampaignMissionId))
            {
                return false;
            }

            for (var i = 0; i < AppServices.Missions.Length; i++)
            {
                var mission = AppServices.Missions[i];
                if (mission != null && string.Equals(mission.MissionId, _selectedCampaignMissionId, StringComparison.Ordinal)
                    && string.Equals(mission.ChapterId, chapterId, StringComparison.Ordinal))
                {
                    return !IsCampaignMissionCompleted(mission.MissionId)
                        && IsCampaignMissionAvailable(chapterId, mission.MissionId);
                }
            }

            return false;
        }

        private bool IsCampaignMissionAvailable(string chapterId, string missionId)
        {
            if (AppServices.Missions == null || string.IsNullOrWhiteSpace(chapterId)
                || string.IsNullOrWhiteSpace(missionId))
            {
                return false;
            }

            if (AppServices.IsAdminModeEnabled)
            {
                return true;
            }

            // The same ordered chapter gates both the card and the final launch check.
            foreach (var mission in AppServices.Missions)
            {
                if (mission == null || !string.Equals(mission.ChapterId, chapterId, StringComparison.Ordinal))
                    continue;
                if (string.Equals(mission.MissionId, missionId, StringComparison.Ordinal))
                    return true;
                if (!IsCampaignMissionCompleted(mission.MissionId))
                    return false;
            }
            return false;
        }

        private void SelectCampaignPlanet(int index)
        {
            var planets = CampaignPlanetCatalog.Sectors[Mathf.Clamp(_selectedCampaignClusterIndex, 0, CampaignPlanetCatalog.Sectors.Length - 1)].Planets;
            _selectedPlanetIndex = Mathf.Clamp(index, 0, planets.Length - 1);
            _selectedCampaignMissionId = string.Empty;
            _campaignPlanetHalo = null;
            for (var planetIndex = 0; planetIndex < _campaignPlanetButtons.Count; planetIndex++)
            {
                ApplyCampaignPlanetSelection(_campaignPlanetButtons[planetIndex], planetIndex == _selectedPlanetIndex);
            }
            if (_campaignMapDetails != null)
            {
                BuildCampaignMapDetails(_campaignMapDetails, planets);
            }
        }

        private void ApplyCampaignPlanetSelection(RectTransform planetButton, bool selected)
        {
            if (planetButton == null)
            {
                return;
            }

            var halo = planetButton.Find("Planet Selection Halo").GetComponent<Image>();
            var showHalo = selected && planetButton.GetComponent<Button>().interactable;
            halo.gameObject.SetActive(showHalo);
            planetButton.Find("Near Orbit").gameObject.SetActive(showHalo);
            planetButton.Find("Far Orbit").gameObject.SetActive(showHalo);
            planetButton.Find("Planet Pointer").gameObject.SetActive(showHalo);
            var caption = planetButton.GetComponentInChildren<StarAtlasPlaque>();
            caption.Surface = showHalo ? Finish.Amber :
                planetButton.GetComponent<Button>().interactable ? Finish.Pearl : Finish.Muted;
            if (showHalo)
            {
                _campaignPlanetHalo = halo;
                if (halo.sprite == null)
                {
                    var planet = CampaignPlanetCatalog.Sectors[_selectedCampaignClusterIndex].Planets[_selectedPlanetIndex];
                    halo.sprite = LoadSprite("UI/Generated/Campaign/" + planet.MapResource.Replace("atlas_planet_", "selection_glow_"));
                    halo.material = Resources.Load<Material>("UI/Generated/Campaign/PlanetContourPulse");
                }
                _planetPulseStart = Time.unscaledTime;
                UpdatePlanetPulse();
            }
        }

        private void Update()
        {
            if (_atlasRoot != null) RefreshAtlas();
            if (_campaignPlanetHalo == null || !_campaignPlanetHalo.isActiveAndEnabled)
            {
                return;
            }

            UpdatePlanetPulse();
        }

        private void UpdatePlanetPulse()
        {
            var pulse = .5f + .5f * Mathf.Cos((Time.unscaledTime - _planetPulseStart) * 3.2f);
            _campaignPlanetHalo.color = Color.Lerp(new Color(.7f, .32f, .06f, .55f), new Color(1f,.62f,.12f,1f), pulse);
        }

        private void SelectCampaignMission(string missionId)
        {
            if (string.IsNullOrWhiteSpace(missionId) || string.Equals(_selectedCampaignMissionId, missionId, StringComparison.Ordinal))
            {
                return;
            }

            _selectedCampaignMissionId = missionId;
            if (_campaignMapDetails != null)
            {
                var planets = CampaignPlanetCatalog.Sectors[Mathf.Clamp(_selectedCampaignClusterIndex, 0, CampaignPlanetCatalog.Sectors.Length - 1)].Planets;
                BuildCampaignMapDetails(_campaignMapDetails, planets);
            }
        }

        private void StartSelectedRaid()
        {
            var session = AppServices.Session;
            if (session == null)
            {
                return;
            }

            var setup = _selectedRaidDifficulty == RaidDifficulty.Test && _testMission >= 0 && _raidTestPanel
                ? session.PrepareRaidExercise(_testMaps[_testMap].ArenaId, RaidBriefing.Missions[_testMission],
                    _testEffect, _testTier)
                : session.PrepareRaid(_selectedRaidDifficulty);
            if (!session.SelectRaid(setup))
            {
                return;
            }

            HideCampaignCard();
            AppServices.SceneLoader.Load(GameSceneNames.Battle);
        }

        private void HideCampaignCard()
        {
            if (_campaignCardOverlay == null)
            {
                return;
            }

            _campaignCardOverlay.SetActive(false);
            _arenaStandings = null;
            _arenaScroll = null;
            Destroy(_campaignCardOverlay);
            _campaignCardOverlay = null;
            _campaignHeader = null;
            _campaignSectorSky = null;
            _campaignPlanetHalo = null;
            _campaignMapDetails = null;
            _campaignCardFrame = null;
            if (_atlasInput != null)
            {
                _atlasInput.interactable = true;
                _atlasInput.blocksRaycasts = true;
                _atlasHeader.SetActive(true);
            }
        }

        private void OpenCampaignMap()
        {
            ShowCampaignCard();
        }

        private void OpenRaid()
        {
            HideCampaignCard();
            RaidScreenController.Open();
        }

        private void OpenDuel()
        {
            HideCampaignCard();
            DuelScreenController.Open(() =>
                ShowCampaignCard(restoreLastPlayedPlanet: false, initialMode: CampaignModeTab.Arena));
        }

        private void OpenNameChange()
        {
            PlayerNameScreenController.Open(RefreshAfterNameChange);
        }

        private void RefreshAfterNameChange()
        {
            if (_canvasObject == null)
            {
                return;
            }

            Destroy(_canvasObject);
            _campaignCardOverlay = null;
            BuildMenu();
        }

        private void OpenShop()
        {
            ShopScreenController.Open(null);
        }

        private void OpenRewards()
        {
            RewardsScreenController.Open(RefreshHomeRewardIndicator);
        }

        private RectTransform CreateImage(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 sizeDelta, Vector2 anchoredPosition, string resourceName, bool preserveAspect,
            Color? tint)
        {
            var rect = CreateRect(name, parent, anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition);
            var image = rect.gameObject.AddComponent<Image>();
            if (!GlassUiStyle.ApplyPearlSurface(image, resourceName))
                image.sprite = LoadSprite(resourceName);
            if (resourceName == GlassUiStyle.Dialog)
                GlassUiStyle.ApplyFrame(image);
            image.color = tint ?? Color.white;
            image.preserveAspect = image.type != Image.Type.Sliced && preserveAspect;
            image.raycastTarget = false;
            return rect;
        }

        private RectTransform CreateSlicedImage(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 sizeDelta, Vector2 anchoredPosition, string resourceName, Vector4 border)
        {
            var rect = CreateRect(name, parent, anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = LoadSlicedSprite(resourceName, border);
            image.type = Image.Type.Sliced;
            image.fillCenter = true;
            image.color = Color.white;
            image.raycastTarget = false;
            return rect;
        }

        private RectTransform CreateImageButton(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 sizeDelta, Vector2 anchoredPosition, string resourceName, Action onClick)
        {
            var rect = CreateImage(name, parent, anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition, resourceName, true, null);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = CreateButtonColors();
            button.onClick.AddListener(() => onClick?.Invoke());
            return rect;
        }

        private TMP_Text CreateLabel(string name, Component parent, Vector2 anchorMin, Vector2 anchorMax,
            int fontSize, TextAlignmentOptions alignment, string value, GameTextRole? roleOverride = null)
        {
            var rect = CreateRect(name, parent, anchorMin, anchorMax, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            var role = roleOverride ?? (fontSize >= 50 ? GameTextRole.DisplayTitle : GameTextRole.Button);
            SciFiTextStyle.Apply(text, role, fontSize, alignment);
            text.fontSizeMin = Mathf.Max(16, fontSize - 14);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Truncate;
            text.text = value;

            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = TextShadowColor;
            shadow.effectDistance = new Vector2(0f, -3f);
            return text;
        }

        private Sprite LoadSprite(string resourceName)
        {
            if (resourceName.StartsWith(GlassUiStyle.Art, StringComparison.Ordinal))
                return GlassUiStyle.Sprite(resourceName);
            if (_sprites.TryGetValue(resourceName, out var cached))
            {
                return cached;
            }

            var resourcePath = resourceName.Contains("/")
                ? resourceName
                : UiResourceRoot + resourceName;
            var importedSprite = Resources.Load<Sprite>(resourcePath);
            if (importedSprite != null)
            {
                _sprites[resourceName] = importedSprite;
                return importedSprite;
            }

            var texture = Resources.Load<Texture2D>(resourcePath);
            if (texture == null)
            {
                return _whiteSprite;
            }

            var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 100f);
            _sprites[resourceName] = sprite;
            return sprite;
        }

        private Sprite LoadSlicedSprite(string resourceName, Vector4 border)
        {
            var cacheKey = $"{resourceName}#sliced:{border.x}:{border.y}:{border.z}:{border.w}";
            if (_sprites.TryGetValue(cacheKey, out var cached))
            {
                return cached;
            }

            var resourcePath = resourceName.Contains("/")
                ? resourceName
                : UiResourceRoot + resourceName;
            var texture = Resources.Load<Texture2D>(resourcePath);
            if (texture == null)
            {
                return _whiteSprite;
            }

            var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, border);
            _sprites[cacheKey] = sprite;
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

        private static string T(string key) => AppServices.Localization?.Translate(key) ?? $"[{key}]";

        private static string ResolvePlayerName(SaveData saveData)
        {
            var name = saveData?.profile?.playerName;
            return string.IsNullOrWhiteSpace(name) || name == "Гравець" ? T("profile.player") : name;
        }
    }
}
