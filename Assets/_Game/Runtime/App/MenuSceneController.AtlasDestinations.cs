using System;
using System.Globalization;
using Game.Core.Localization;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Finish = Game.App.StarAtlasPlaque.Finish;

namespace Game.App
{
    public sealed partial class MenuSceneController
    {
        private const string AtlasIceEvent = "ice_signal";
        private TMP_Text _atlasTime;
        private GameObject _dockWindow;
        private long _atlasSecond;
        private AtlasEventWindow _portalWindow;
        private bool _portalOpen;
        private bool _iceEvent;
        private (bool raid, int arena, int bosses) _atlasLocks;

        private static DateTime AtlasNow => AppServices.ServerTime?.UtcNow ?? DateTime.UtcNow;

        private (bool raid, int arena, int bosses) AtlasLocks()
        {
            if (AppServices.IsAdminModeEnabled) return default;
            int level = MenuPlayerLevelPanel.CurrentLevel;
            int Required(string key, int fallback)
            {
                int threshold = AppServices.RemoteConfig?.GetInt(key, fallback) ?? fallback;
                if (threshold < 1 || threshold > Game.Data.Progression.CommanderProgressionTable.MaxLevel)
                    threshold = fallback;
                return level < threshold ? threshold : 0;
            }
            int firstBoss = BossRoster[0].RequiredLevel;
            return (!IsCampaignSectorComplete(0), Required("arena_unlock_level", 5), level < firstBoss ? firstBoss : 0);
        }

        private static bool IceSignalActive(DateTime now)
        {
            var config = AppServices.RemoteConfig;
            return config?.GetString("seasonal_event_id", "") == AtlasIceEvent &&
                AtlasEventWindow.TryRead(config, "seasonal_event", out var window) && window.Contains(now);
        }

        private void BuildAtlasDestinations()
        {
            var now = AtlasNow;
            _atlasSecond = now.Ticks / TimeSpan.TicksPerSecond;
            _atlasLocks = AtlasLocks();
            _iceEvent = IceSignalActive(now);
            _portalWindow = PortalWindow(now);
            _portalOpen = _portalWindow.Contains(now);
            var muted = Resources.Load<Material>(AtlasArt + "atlas_muted");

            var raid = AtlasArtwork("Atlas Raid Art", _atlasLeft, "atlas_raid", new Rect(74, 113, 316, 289));
            if (_atlasLocks.raid) raid.material = muted;
            AtlasDestination(CampaignModeTab.Raid, GameText.RaidTitle(), new Rect(66,107,332,340),
                _atlasLocks.raid ? PortalText("starAtlas.raidRequired", new LocalizationArgument("sector", "01")) : null);

            var boss = BossRoster[CurrentAtlasBossIndex()];
            var sphere = CreateImage("Atlas Boss Sphere", _atlasLeft, CenterAnchor, CenterAnchor, CenterAnchor,
                new Vector2(269,225), AtlasPosition(232,559), boss.Sphere, true, null).GetComponent<Image>();
            sphere.raycastTarget = false;
            if (_atlasLocks.bosses > 0) sphere.material = muted;
            AtlasDestination(CampaignModeTab.Bosses, GameText.ModeBosses(), new Rect(67,453,330,299),
                LevelHint(_atlasLocks.bosses));

            var arena = AtlasArtwork("Atlas Arena Art", _atlasRight, "atlas_arena", new Rect(1473,87,288,201));
            if (_atlasLocks.arena > 0) arena.material = muted;
            else
            {
                AtlasPodiumPlace(2, 1571, 237);
                AtlasPodiumPlace(1, 1617, 233);
                AtlasPodiumPlace(3, 1663, 240);
            }
            AtlasDestination(CampaignModeTab.Arena, GameText.ModeArena(), new Rect(1455,101,324,239),
                LevelHint(_atlasLocks.arena));

            var dock = AtlasArtwork("Atlas Dock Art", _atlasRight, _iceEvent ? "atlas_dock_ice" : "atlas_dock",
                new Rect(1488,341,258,113));
            if (!_iceEvent) dock.color = new Color(.89f,.92f,1f);
            var dockButton = AtlasHit("Atlas Seasonal Dock", new Rect(1455,341,324,165), ShowDockWindow, _atlasRight);
            var dockPlate = AtlasPlaqueAt("Atlas Dock Plaque", _atlasRight, 1617,475,310,62, _iceEvent ? Finish.Ice : Finish.Pearl);
            dockButton.GetComponent<Button>().targetGraphic = dockPlate.GetComponent<Graphic>();
            AtlasDetails(dockPlate, "Atlas Seasonal Dock Label", T("starAtlas.seasonalDock"),
                T(_iceEvent ? "starAtlas.iceSignal" : "starAtlas.dockWaiting"),
                _iceEvent ? GlassUiStyle.PearlCatalogArt + "straight" : "UI/Battle/Pearl/hourglass", true);

            AtlasArtwork("Atlas Portal Art", _atlasRight, _portalOpen ? "atlas_portal" : "atlas_portal_closed",
                new Rect(1476,505,282,182));
            var portal = AtlasHit("Campaign Mode Tab Portal", new Rect(1444,507,346,264),
                () => ShowCampaignCard(false, CampaignModeTab.Portal), _atlasRight);
            var gate = AtlasPlaqueAt("Atlas Portal Plaque", _atlasRight, 1617,726,342,86, _portalOpen ? Finish.Ice : Finish.Pearl);
            portal.GetComponent<Button>().targetGraphic = gate.GetComponent<Graphic>();
            _atlasTime = AtlasDetails(gate, "Campaign Mode Tab Portal Label", T("mode.portal"), "",
                "UI/Generated/Arena/" + (_portalOpen ? "arena_clock" : "arena_calendar"), false, "Atlas Portal Schedule");
            UpdatePortalCaption(now);
        }

        private static string LevelHint(int level) => level > 0
            ? PortalText("starAtlas.levelRequired", new LocalizationArgument("level", level.ToString()))
            : null;

        private void AtlasDestination(CampaignModeTab mode, string title, Rect area, string hint)
        {
            var wing = area.center.x < AtlasSize.x * .5f ? _atlasLeft : _atlasRight;
            var button = AtlasHit("Campaign Mode Tab " + mode, area, () =>
            {
                if (mode == CampaignModeTab.Bosses) _selectedBoss = CurrentAtlasBossIndex();
                ShowCampaignCard(false, mode);
            }, wing).GetComponent<Button>();
            bool locked = hint != null;
            var y = area.yMax - (locked ? 39 : 35);
            var plate = AtlasPlaqueAt("Atlas " + mode + " Plaque", wing, area.center.x, y,
                locked ? 288 : 208, locked ? 78 : 48, locked ? Finish.Muted : Finish.Pearl);
            button.targetGraphic = plate.GetComponent<Graphic>();
            button.transition = locked ? Selectable.Transition.None : Selectable.Transition.ColorTint;
            button.interactable = !locked;
            var name = "Campaign Mode Tab " + mode + " Label";
            if (locked)
                AtlasDetails(plate, name, title, hint, AtlasLock);
            else
                AtlasLabel(name, plate, title, 29, new Vector2(180,42));
        }

        private TMP_Text AtlasDetails(RectTransform plate, string name, string title, string hint,
            string icon, bool compact = false, string hintName = "Atlas Condition")
        {
            float diameter = compact ? 46 : 55;
            float width = plate.sizeDelta.x;
            var circle = AtlasDisc(plate, "Atlas Status", diameter, (diameter-width)*.5f+10, Finish.Navy);
            AtlasIcon("Status Icon", circle, icon, diameter * .74f);
            float x = diameter*.5f + 2;
            float w = width - diameter - 34;
            AtlasLabel(name, plate, title, compact ? 25 : 29, new Vector2(w,32), new Vector2(x,compact ? 11 : 14));
            var line = AtlasLabel(hintName, plate, hint, compact ? 20 : 22, new Vector2(w,26), new Vector2(x,compact ? -13 : -15));
            line.fontSizeMin = 12;
            return line;
        }

        private void UpdatePortalCaption(DateTime now)
        {
            if (_portalOpen)
            {
                var remaining = TimeSpan.FromSeconds(Math.Ceiling((_portalWindow.EndUtc - now).TotalSeconds));
                string duration = FormattableString.Invariant($"{(int)remaining.TotalHours:00}:{remaining.Minutes:00}:{remaining.Seconds:00}");
                _atlasTime.text = PortalText("starAtlas.closesIn", new LocalizationArgument("duration", duration));
                return;
            }
            var culture = CultureInfo.GetCultureInfo(AppServices.Localization.LanguageCode);
            string date = _portalWindow.StartUtc.ToLocalTime().ToString("dd.MM HH:mm", culture);
            _atlasTime.text = PortalText("portalLobby.opensAt", new LocalizationArgument("date", date));
        }

        private void RefreshAtlas()
        {
            var now = AtlasNow;
            long second = now.Ticks / TimeSpan.TicksPerSecond;
            if (second == _atlasSecond) return;
            _atlasSecond = second;
            var window = PortalWindow(now);
            bool gateChanged = window.Contains(now) != _portalOpen || window.StartUtc != _portalWindow.StartUtc ||
                               window.EndUtc != _portalWindow.EndUtc;
            bool dockChanged = IceSignalActive(now) != _iceEvent;
            var locks = AtlasLocks();
            if (!gateChanged && !dockChanged && locks == _atlasLocks)
            {
                if (_portalOpen) UpdatePortalCaption(now);
                return;
            }

            if (dockChanged) CloseDockWindow();
            ClearWing(_atlasLeft);
            ClearWing(_atlasRight);
            if (_atlasLocks.raid != locks.raid) BuildAtlasPage();
            BuildAtlasDestinations();
            if (gateChanged && _campaignCardOverlay != null && _selectedCampaignMode == CampaignModeTab.Portal &&
                _portalPage == null)
                SelectCampaignMode(CampaignModeTab.Portal);
        }

        private static void ClearWing(Transform wing)
        {
            foreach (Transform child in wing)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        private void CloseDockWindow()
        {
            if (_dockWindow == null) return;
            _dockWindow.SetActive(false);
            Destroy(_dockWindow);
            _dockWindow = null;
        }

        private void ShowDockWindow()
        {
            if (_dockWindow != null && _dockWindow.activeInHierarchy) return;
            bool active = IceSignalActive(AtlasNow);
            var overlay = CreateRect("Seasonal Dock Overlay", _atlasRoot, Vector2.zero, Vector2.one,
                CenterAnchor, Vector2.zero, Vector2.zero);
            _dockWindow = overlay.gameObject;
            overlay.gameObject.AddComponent<Image>().color = new Color(.01f,.05f,.15f,.71f);
            var panel = CreateRect(active ? "Ice Signal Window" : "Dock Notice", overlay,
                CenterAnchor, CenterAnchor, CenterAnchor, active ? new Vector2(810,494) : new Vector2(644,331), Vector2.zero);
            panel.localScale = _atlasFrame.localScale;
            var background = panel.gameObject.AddComponent<Image>();
            background.sprite = GlassUiStyle.Sprite(SatinMenuStyle.LargePanel);
            background.type = Image.Type.Sliced;
            background.color = active ? new Color(.07f,.23f,.40f) : Color.white;
            if (active)
            {
                var skin = CreateImage("Event Landmark", panel, CenterAnchor, CenterAnchor, CenterAnchor,
                    new Vector2(397,204), new Vector2(0,115), AtlasArt+"atlas_dock_ice", true, null);
                skin.GetComponent<Image>().raycastTarget = false;
            }
            else
            {
                var emblem = AtlasDisc(panel, "Dock Medallion", 88, 0, Finish.Navy);
                emblem.anchoredPosition = new Vector2(0,161);
                AtlasIcon("Dock Icon", emblem, AtlasArt+"atlas_dock", 77);
            }
            var title = AtlasLabel("Dock Title", panel, T(active ? "starAtlas.iceSignal" : "starAtlas.seasonalDock"),
                40, new Vector2(568,60), new Vector2(0,active ? -24 : 77));
            var body = AtlasLabel("Dock Message", panel, T(active ? "starAtlas.seasonalDock" : "starAtlas.dockInfo"),
                28, new Vector2(554,102), new Vector2(0,active ? -87 : -1));
            body.textWrappingMode = TextWrappingModes.Normal;
            body.fontStyle = FontStyles.Normal;
            if (active) title.color = body.color = Color.white;
            var close = CreateRect("Close Seasonal Dock", panel, CenterAnchor, CenterAnchor, CenterAnchor,
                new Vector2(264,69), new Vector2(0,active ? -172 : -94));
            var plate = close.gameObject.AddComponent<StarAtlasPlaque>();
            plate.Surface = Finish.Ice;
            var button = close.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            button.onClick.AddListener(CloseDockWindow);
            AtlasLabel("Dock Close Label", close, T(active ? "ui.back" : "portalInventory.close"), 29, new Vector2(218,54));
        }
    }
}
