using System;
using Game.Core.Localization;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    public sealed partial class MenuSceneController
    {
        private const int AtlasSlotsPerPage = 4;
        private const string AtlasArt = "UI/Generated/Campaign/";
        private static readonly Vector2 AtlasSize = new(1672, 941);
        private static readonly Color AtlasText = new(1f, .94f, .79f);
        // Top-left coordinates on the approved panoramic painting. Slots follow the route clockwise.
        private static readonly Rect[] SectorAreas = {
            new(365, 93, 477, 340), new(842, 93, 461, 340),
            new(842, 433, 461, 369), new(365, 433, 477, 369)
        };
        private static readonly Vector2[] SectorBadges = {
            new(521, 284), new(938, 284), new(938, 652), new(521, 652)
        };
        private RectTransform _atlasRoot;
        private CanvasGroup _atlasInput;
        private GameObject _atlasHeader;
        private RectTransform _atlasFrame;
        private RectTransform _atlasLeft;
        private RectTransform _atlasRight;
        private RectTransform _atlasPageContents;
        private int _atlasPage;

        private void ShowStarAtlas()
        {
            if (_canvasObject == null || _atlasRoot != null || _campaignCardOverlay != null) return;
            _atlasRoot = CreateRect("Star Atlas", _canvasObject.transform, Vector2.zero, Vector2.one,
                CenterAnchor, Vector2.zero, Vector2.zero);
            _atlasInput = _atlasRoot.gameObject.AddComponent<CanvasGroup>();
            var backdrop = _atlasRoot.gameObject.AddComponent<Image>();
            backdrop.sprite = LoadSprite(AtlasArt + "atlas-background");
            _atlasFrame = CreateRect("Atlas Panorama", _atlasRoot, CenterAnchor, CenterAnchor, CenterAnchor,
                AtlasSize, Vector2.zero);
            _atlasLeft = CreateRect("Atlas Left Wing", _atlasFrame, Vector2.zero, Vector2.one, CenterAnchor, Vector2.zero, Vector2.zero);
            _atlasRight = CreateRect("Atlas Right Wing", _atlasFrame, Vector2.zero, Vector2.one, CenterAnchor, Vector2.zero, Vector2.zero);
            AtlasArtwork("Atlas Raid Art", _atlasLeft, "atlas_raid", new Rect(0, 80, 380, 378));
            AtlasArtwork("Atlas Arena Art", _atlasRight, "atlas_arena", new Rect(1280, 14, 385, 310));
            AtlasArtwork("Atlas Dock Art", _atlasRight, "atlas_dock", new Rect(1320, 318, 336, 194));
            AtlasArtwork("Atlas Portal Art", _atlasRight, "atlas_portal", new Rect(1280, 530, 392, 282));
            FitAtlasToSafeArea();

            AtlasDestination(CampaignModeTab.Raid, GameText.RaidTitle(), new Rect(8, 94, 342, 363), 185, 431);
            AtlasDestination(CampaignModeTab.Arena, GameText.ModeArena(), new Rect(1304, 69, 353, 259), 1474, 306);
            // These three numbers denote podium places in the painting, independently of the campaign.
            AtlasPodiumPlace(2, 1401, 217);
            AtlasPodiumPlace(1, 1464, 211);
            AtlasPodiumPlace(3, 1526, 221);

            var boss = BossRoster[CurrentAtlasBossIndex()];
            CreateImage("Atlas Boss Sphere", _atlasLeft, CenterAnchor, CenterAnchor, CenterAnchor,
                new Vector2(322, 298), AtlasPosition(184, 629), boss.Sphere, true, null);
            AtlasDestination(CampaignModeTab.Bosses, GameText.ModeBosses(), new Rect(15, 479, 329, 353), 182, 800);
            var dock = AtlasPlaqueAt("Atlas Seasonal Dock", _atlasRight, 1473, 508, 302, 49);
            AtlasLabel("Atlas Seasonal Dock Label", dock, T("starAtlas.seasonalDock"), 27, new Vector2(269, 40));
            AtlasDestination(CampaignModeTab.Portal, T("mode.portal"), new Rect(1315, 548, 346, 288), 1478, 810);
            BuildAtlasPage();
            var popup = ResourceInfoPopupController.Create(_atlasRoot);
            var header = GlassMenuHeader.Create(_atlasRoot, "Atlas", T("starAtlas.title"), HideStarAtlas);
            _atlasHeader = header.gameObject;
            header.BindCommanderBalances("Atlas Coins", "Atlas Premium", popup, OpenShop);
            popup.transform.SetAsLastSibling();
        }

        private Image AtlasArtwork(string name, RectTransform parent, string resource, Rect placement)
        {
            var art = AtlasRect(name, placement, parent).gameObject.AddComponent<Image>();
            art.sprite = LoadSprite(AtlasArt + resource);
            art.preserveAspect = true;
            art.raycastTarget = false;
            return art;
        }

        private void FitAtlasToSafeArea()
        {
            if (_atlasFrame == null || Screen.width <= 0 || Screen.height <= 0) return;
            var area = Screen.safeArea;
            if (area.width <= 0 || area.height <= 0) area = new Rect(0, 0, Screen.width, Screen.height);
            var canvasPerPixel = _atlasRoot.rect.size / new Vector2(Screen.width, Screen.height);
            var room = area.size * canvasPerPixel;
            // The first interactive landmark starts at y=69. The sky above it can sit behind the header.
            const float topSky = 60f;
            float headerHeight = GlassMenuHeader.TopInset(_atlasRoot.rect.size);
            float scale = Mathf.Min(room.x / AtlasSize.x, (room.y - headerHeight) / (AtlasSize.y - topSky));
            if (scale <= 0) return;
            float sideSpace = Mathf.Max(0, (room.x / scale - AtlasSize.x) * .5f);
            // Centre each group in the space between the sectors and its safe-area edge.
            _atlasLeft.anchoredPosition = Vector2.left * (sideSpace * .5f);
            _atlasRight.anchoredPosition = Vector2.right * (sideSpace * .5f);
            _atlasFrame.localScale = new Vector3(scale, scale, 1);
            _atlasFrame.anchoredPosition = (area.center - new Vector2(Screen.width, Screen.height) * .5f) * canvasPerPixel
                + Vector2.down * ((headerHeight - topSky * scale) * .5f);
            if (_campaignCardFrame != null)
            {
                if (_selectedCampaignMode == CampaignModeTab.Arena || _selectedCampaignMode == CampaignModeTab.Bosses)
                {
                    float arenaScale = Mathf.Min(room.x / ArenaPageSize.x, (room.y - headerHeight) / ArenaPageSize.y);
                    _campaignCardFrame.localScale = Vector3.one * Mathf.Max(.01f, arenaScale);
                    _campaignCardFrame.anchoredPosition = (area.center - new Vector2(Screen.width, Screen.height) * .5f) * canvasPerPixel
                        + Vector2.down * (headerHeight * .5f);
                    return;
                }
                float cardScale = Mathf.Clamp01(Mathf.Min((room.x - 92f) / CampaignCardSize.x,
                    (room.y - headerHeight - 58f) / CampaignCardSize.y));
                _campaignCardFrame.localScale = new Vector3(cardScale, cardScale, 1f);
                _campaignCardFrame.anchoredPosition = (area.center - new Vector2(Screen.width, Screen.height) * .5f) * canvasPerPixel
                    + Vector2.down * (headerHeight * .5f);
                if (_campaignMapDetails != null && _campaignHeader.SettingsControl != null)
                {
                    var settings = _campaignHeader.SettingsControl;
                    var rightEdge = settings.TransformPoint(new Vector3(settings.rect.xMax, 0f));
                    var localRight = _campaignModeContent.InverseTransformPoint(rightEdge).x;
                    _campaignMapDetails.anchoredPosition = new Vector2(localRight - _campaignMapDetails.rect.xMax, 0f);
                    if (cardScale > 0f)
                        FitSectorPlanets(room.x / cardScale, (room.y - headerHeight) / cardScale);
                }
            }
        }

        private void BuildAtlasPage()
        {
            if (_atlasPageContents != null)
            {
                _atlasPageContents.gameObject.SetActive(false);
                Destroy(_atlasPageContents.gameObject);
            }
            _atlasPageContents = CreateRect("Atlas Sectors", _atlasFrame, Vector2.zero, Vector2.one,
                CenterAnchor, Vector2.zero, Vector2.zero);
            var sectors = CampaignPlanetCatalog.AtlasSectors;
            _atlasPage = Mathf.Clamp(_atlasPage, 0, Mathf.Max(0, (sectors.Length - 1) / AtlasSlotsPerPage));
            int first = _atlasPage * AtlasSlotsPerPage;
            int count = Mathf.Min(AtlasSlotsPerPage, sectors.Length - first);
            string panorama = FormattableString.Invariant($"atlas_sectors_{first + 1:00}_{first + AtlasSlotsPerPage:00}");
            var art = AtlasArtwork("Atlas Region Art", _atlasPageContents, panorama, new Rect(325, 60, 1010, 766));
            var grade = Resources.Load<Material>(AtlasArt + panorama + "_grade");
            if (grade != null)
                art.material = grade;
            var routeRect = CreateRect("Atlas Route", _atlasPageContents, Vector2.zero, Vector2.one, CenterAnchor, Vector2.zero, Vector2.zero);
            var route = routeRect.gameObject.AddComponent<StarAtlasRoute>();
            route.VisibleSectors = count;
            route.raycastTarget = false;
            for (int slot = 0; slot < count; slot++)
            {
                int index = first + slot;
                var region = AtlasHit("Atlas Sector " + (index + 1), SectorAreas[slot], () => OpenAtlasSector(index), _atlasPageContents);
                var point = SectorBadges[slot];
                const float numberOffset = 132f;
                var plaque = AtlasPlaqueAt("Atlas Sector Badge", _atlasPageContents, point.x + numberOffset, point.y, 332, 58);
                var numberPosition = Vector2.left * numberOffset;
                AtlasLabel("Atlas Sector Number", plaque, (index + 1).ToString("00"), 32, new Vector2(51, 48), numberPosition);
                var button = region.GetComponent<Button>();
                button.targetGraphic = plaque.GetComponent<Graphic>();
                button.interactable = sectors[index].Planets.Length > 0;
                if (!button.interactable)
                {
                    // The lock conveys availability. Keep the number's backing opaque on bright clouds.
                    button.transition = Selectable.Transition.None;
                    button.targetGraphic.CrossFadeColor(Color.white, 0f, true, true);
                    CreateImage("Atlas Sector Lock", plaque, CenterAnchor, CenterAnchor, CenterAnchor,
                        new Vector2(28, 30), numberPosition + Vector2.down * 42f, "UI/Shop/lock", true, null)
                        .GetComponent<Image>().raycastTarget = false;
                }
                var label = AtlasLabel("Atlas Sector Name " + (index + 1), plaque, T(sectors[index].LocalizationKey),
                    34, new Vector2(248, 48), Vector2.right * 26f);
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Ellipsis;
            }
            var pagination = AtlasPlaqueAt("Atlas Pagination", _atlasPageContents, 835, 863, 330, 63);
            string range = count == 0 ? "0" : $"{first + 1:00}–{first + count:00}";
            AtlasLabel("Atlas Sector Range", pagination, range, 34, new Vector2(181, 54));
            AtlasPageArrow(-1, first > 0);
            AtlasPageArrow(1, first + count < sectors.Length);
        }

        private void AtlasPageArrow(int direction, bool available)
        {
            bool next = direction > 0;
            var button = AtlasHit(next ? "Atlas Next Page" : "Atlas Previous Page",
                new Rect(next ? 922 : 670, 831, 77, 64), () =>
                {
                    _atlasPage += direction;
                    BuildAtlasPage();
                }, _atlasPageContents);
            var baseImage = CreateImage("Arrow Base", button, new Vector2(.16f,.07f), new Vector2(.84f,.93f),
                CenterAnchor, Vector2.zero, Vector2.zero, GlassUiStyle.PearlCatalogArt + "pearl-button", true, null);
            var arrow = CreateImage("Arrow", button, new Vector2(.29f,.23f), new Vector2(.71f,.77f),
                CenterAnchor, Vector2.zero, Vector2.zero, GlassUiStyle.PearlCatalogArt + "straight", true,
                new Color(1f, 1f, 1f, available ? 1f : .4f));
            if (!next) arrow.localRotation = Quaternion.Euler(0, 180, 0);
            var control = button.GetComponent<Button>();
            control.targetGraphic = baseImage.GetComponent<Image>();
            control.interactable = available;
        }

        private void OpenAtlasSector(int index)
        {
            if (_selectedCampaignClusterIndex != index) _selectedPlanetIndex = 0;
            _selectedCampaignClusterIndex = index;
            ShowCampaignCard(false, CampaignModeTab.Map);
        }

        private void AtlasDestination(CampaignModeTab mode, string title, Rect area, float labelX, float labelY)
        {
            var wing = area.center.x < AtlasSize.x * .5f ? _atlasLeft : _atlasRight;
            var button = AtlasHit("Campaign Mode Tab " + mode, area, () =>
            {
                if (mode == CampaignModeTab.Bosses) _selectedBoss = CurrentAtlasBossIndex();
                ShowCampaignCard(false, mode);
            }, wing);
            var plaque = AtlasPlaqueAt("Atlas " + mode + " Plaque", wing, labelX, labelY, 242, 51);
            button.GetComponent<Button>().targetGraphic = plaque.GetComponent<Graphic>();
            AtlasLabel("Campaign Mode Tab " + mode + " Label", plaque, title, 31, new Vector2(207, 44));
        }

        private void AtlasPodiumPlace(int number, float x, float y)
        {
            var rank = AtlasLabel("Atlas Podium " + number, _atlasRight, number.ToString(),
                17, new Vector2(31, 25), AtlasPosition(x, y));
            rank.color = new Color(.12f,.07f,.03f);
        }

        private static Vector2 AtlasPosition(float x, float y) => new(x - AtlasSize.x * .5f, AtlasSize.y * .5f - y);

        private RectTransform AtlasRect(string name, Rect area, RectTransform parent) => CreateRect(name, parent, CenterAnchor,
            CenterAnchor, CenterAnchor, area.size, AtlasPosition(area.center.x, area.center.y));

        private RectTransform AtlasHit(string name, Rect area, Action onClick, RectTransform parent = null)
        {
            var rect = AtlasRect(name, area, parent != null ? parent : _atlasFrame);
            var target = rect.gameObject.AddComponent<Image>();
            target.color = Color.clear;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = target;
            button.onClick.AddListener(() => onClick());
            return rect;
        }

        private static RectTransform AtlasPlaqueAt(string name, RectTransform frame, float x, float y, float w, float h)
        {
            var rect = CreateRect(name, frame, CenterAnchor, CenterAnchor, CenterAnchor, new Vector2(w,h), AtlasPosition(x,y));
            rect.gameObject.AddComponent<StarAtlasPlaque>().raycastTarget = false;
            return rect;
        }

        private TMP_Text AtlasLabel(string name, RectTransform parent, string caption, int fontSize, Vector2 size,
            Vector2 position = default)
        {
            var label = CreateLabel(name, parent, CenterAnchor, CenterAnchor, fontSize, TextAlignmentOptions.Center,
                caption, GameTextRole.Button);
            label.rectTransform.sizeDelta = size;
            label.rectTransform.anchoredPosition = position;
            label.color = AtlasText;
            label.enableAutoSizing = true;
            label.fontSizeMin = Mathf.Min(15, fontSize);
            label.fontSizeMax = fontSize;
            label.raycastTarget = false;
            return label;
        }

        private void ReturnToStarAtlas()
        {
            HideCampaignCard();
            if (_selectedCampaignMode == CampaignModeTab.Map)
            {
                int page = _selectedCampaignClusterIndex / AtlasSlotsPerPage;
                if (_atlasPage != page)
                {
                    _atlasPage = page;
                    BuildAtlasPage();
                }
            }
        }

        private void HideStarAtlas()
        {
            if (_atlasRoot == null) return;
            _atlasRoot.gameObject.SetActive(false);
            Destroy(_atlasRoot.gameObject);
            _atlasRoot = null;
            _atlasInput = null;
            _atlasHeader = null;
            _atlasFrame = null;
            _atlasPageContents = null;
        }
    }
}
