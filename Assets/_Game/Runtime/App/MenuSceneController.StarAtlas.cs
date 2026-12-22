using System;
using Game.Core.Localization;
using Finish = Game.App.StarAtlasPlaque.Finish;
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
        private static readonly Vector2 AtlasSize = new(1846, 852);
        private const string AtlasLock = SectorViewArt + "planet-lock";
        private static readonly Rect[] SectorAreas = {
            new(402, 98, 521, 313), new(923, 98, 520, 313),
            new(923, 411, 520, 341), new(402, 411, 521, 341)
        };
        private static readonly Vector2[] SectorBadges = {
            new(668, 358), new(1175, 358), new(1170, 654), new(671, 654)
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
            backdrop.color = new Color(.52f, .68f, .84f);
            FitAtlasToSafeArea();
            BuildAtlasDestinations();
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
            if (_arenaStandings != null)
            {
                _arenaStandings.localScale = Vector3.one * Mathf.Min(room.x / ArenaPageSize.x, room.y / (RankingSize.y + 80));
                _arenaStandings.anchoredPosition = (area.center - new Vector2(Screen.width, Screen.height) * .5f) * canvasPerPixel;
            }
            const float topSky = 92f;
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
                if (_selectedCampaignMode is CampaignModeTab.Arena or CampaignModeTab.Bosses or CampaignModeTab.Raid)
                {
                    float arenaScale = Mathf.Min(room.x / ArenaPageSize.x, (room.y - headerHeight) / ArenaPageSize.y);
                    _campaignCardFrame.localScale = Vector3.one * Mathf.Max(.01f, arenaScale);
                    _campaignCardFrame.anchoredPosition = (area.center - new Vector2(Screen.width, Screen.height) * .5f) * canvasPerPixel
                        + Vector2.down * (headerHeight * .5f);
                    return;
                }
                float cardScale = Mathf.Clamp01(Mathf.Min((room.x - 92f) / CampaignCardSize.x,
                    (room.y - headerHeight - 58f) / CampaignCardSize.y));
                // Reserve the constellation's horizontal span as well as the full mission panel.
                if (_selectedCampaignMode == CampaignModeTab.Map)
                    cardScale = Mathf.Min(cardScale, room.x / (CampaignDetailsWidth + 1640f));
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
            var art = AtlasArtwork("Atlas Region Art", _atlasPageContents, panorama, new Rect(397, 87, 1052, 669));
            art.preserveAspect = false;
            var grade = Resources.Load<Material>(AtlasArt + panorama + "_grade");
            if (grade != null)
                art.material = grade;
            var routeRect = CreateRect("Atlas Route", _atlasPageContents, Vector2.zero, Vector2.one, CenterAnchor, Vector2.zero, Vector2.zero);
            var route = routeRect.gameObject.AddComponent<StarAtlasRoute>();
            route.VisibleSectors = count;
            route.raycastTarget = false;
            int current = IsCampaignSectorComplete(0) && CampaignPlanetCatalog.Sectors.Length > 1 ? 1 : 0;
            for (int slot = 0; slot < count; slot++)
            {
                int index = first + slot;
                var region = AtlasHit("Atlas Sector " + (index + 1), SectorAreas[slot], () => OpenAtlasSector(index), _atlasPageContents);
                var point = SectorBadges[slot];
                bool active = index == current;
                bool available = sectors[index].Planets.Length > 0;
                float width = available ? 342 : 364;
                var finish = active ? Finish.Amber : Finish.Pearl;
                var plaque = AtlasPlaqueAt("Atlas Sector Badge", _atlasPageContents, point.x, point.y, width, 60, finish);
                var medallion = AtlasDisc(plaque, "Sector Medallion", 75, 31 - width * .5f, finish);
                AtlasLabel("Atlas Sector Number", medallion, (index + 1).ToString("00"), 32, new Vector2(57, 48));
                var button = region.GetComponent<Button>();
                button.targetGraphic = plaque.GetComponent<Graphic>();
                button.interactable = available;
                if (!available)
                {
                    button.transition = Selectable.Transition.None;
                    button.targetGraphic.CrossFadeColor(Color.white, 0f, true, true);
                    AtlasIcon("Atlas Sector Lock", plaque, AtlasLock, 34, new Vector2(width * .5f - 29, 0));
                }
                AtlasLabel("Atlas Sector Name " + (index + 1), plaque, T(sectors[index].LocalizationKey),
                    29, new Vector2(width - (available ? 91 : 129), 49), Vector2.right * (available ? 29 : 12));
                if (active)
                    AtlasArtwork("Atlas Ship", _atlasPageContents, "atlas_ship",
                        new Rect(point.x + (slot == 0 ? 30 : -185), point.y - 110, 202, 85));
            }
            var pagination = AtlasPlaqueAt("Atlas Pagination", _atlasPageContents, 923, 793, 348, 66);
            string range = count == 0 ? "0" : $"{first + 1:00}–{first + count:00}";
            AtlasLabel("Atlas Sector Range", pagination, range, 34, new Vector2(181, 54));
            AtlasPageArrow(-1, first > 0);
            AtlasPageArrow(1, first + count < sectors.Length);
        }

        private void AtlasPageArrow(int direction, bool available)
        {
            bool next = direction > 0;
            var button = AtlasHit(next ? "Atlas Next Page" : "Atlas Previous Page",
                new Rect(next ? 1021 : 748, 759, 77, 68), () =>
                {
                    _atlasPage += direction;
                    BuildAtlasPage();
                }, _atlasPageContents);
            var baseImage = AtlasDisc(button, "Arrow Base", 55, 0, available ? Finish.Ice : Finish.Muted);
            var arrow = CreateImage("Arrow", button, new Vector2(.29f,.23f), new Vector2(.71f,.77f),
                CenterAnchor, Vector2.zero, Vector2.zero, GlassUiStyle.PearlCatalogArt + "straight", true,
                new Color(1f, 1f, 1f, available ? 1f : .4f));
            if (!next) arrow.localRotation = Quaternion.Euler(0, 180, 0);
            var control = button.GetComponent<Button>();
            control.targetGraphic = baseImage.GetComponent<Graphic>();
            control.interactable = available;
        }

        private void OpenAtlasSector(int index)
        {
            if (_selectedCampaignClusterIndex != index) _selectedPlanetIndex = 0;
            _selectedCampaignClusterIndex = index;
            ShowCampaignCard(false, CampaignModeTab.Map);
        }

        private void AtlasPodiumPlace(int number, float x, float y)
        {
            var rank = AtlasLabel("Atlas Podium " + number, _atlasRight, number.ToString(),
                14, new Vector2(26, 21), AtlasPosition(x, y));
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
            button.onClick.AddListener(() => { if (button.IsInteractable()) onClick(); });
            return rect;
        }

        private static RectTransform AtlasPlaqueAt(string name, RectTransform frame, float x, float y, float w, float h, Finish finish = Finish.Pearl)
        {
            var rect = CreateRect(name, frame, CenterAnchor, CenterAnchor, CenterAnchor, new Vector2(w,h), AtlasPosition(x,y));
            var panel = rect.gameObject.AddComponent<StarAtlasPlaque>();
            panel.raycastTarget = false;
            panel.Surface = finish;
            return rect;
        }

        private static RectTransform AtlasDisc(RectTransform parent, string name, float diameter, float x, Finish finish)
        {
            var rect = CreateRect(name, parent, CenterAnchor, CenterAnchor, CenterAnchor,
                Vector2.one * diameter, new Vector2(x, 0));
            var disc = rect.gameObject.AddComponent<StarAtlasPlaque>();
            disc.Surface = finish;
            disc.raycastTarget = false;
            return rect;
        }

        private Image AtlasIcon(string name, RectTransform parent, string resource, float size, Vector2 position = default)
        {
            var icon = CreateImage(name, parent, CenterAnchor, CenterAnchor, CenterAnchor, Vector2.one * size,
                position, resource, true, null).GetComponent<Image>();
            icon.raycastTarget = false;
            return icon;
        }

        private TMP_Text AtlasLabel(string name, RectTransform parent, string caption, int fontSize, Vector2 size,
            Vector2 position = default)
        {
            var label = CreateLabel(name, parent, CenterAnchor, CenterAnchor, fontSize, TextAlignmentOptions.Center,
                caption, GameTextRole.Button);
            label.rectTransform.sizeDelta = size;
            label.rectTransform.anchoredPosition = position;
            SatinMenuStyle.ApplyInk(label);
            label.fontStyle |= FontStyles.Bold;
            label.characterSpacing = -2f;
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
