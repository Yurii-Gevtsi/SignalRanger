using System;
using System.Collections.Generic;
using Game.Core.Localization;
using Game.Data.Save;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    public sealed partial class MenuSceneController
    {
        private const string HomeArt = "UI/Generated/MainMenu/";
        private const string GlassArt = "UI/Generated/Workshop/";

        [Serializable]
        private sealed class BridgeLayout
        {
            public int width, height;
            public string background;
            public BridgeLayer[] fixtures;
            public BridgeStation[] crew;
        }

        [Serializable]
        private sealed class BridgeLayer
        {
            public string file;
            public int x, y, w, h;
        }

        [Serializable]
        private sealed class BridgeStation
        {
            public string id;
            public BridgeLayer[] layers, vacantLayers;
        }

        private readonly List<(string Id, GameObject Occupied, GameObject Vacant)> _bridgeStations = new();
        private RectTransform _homeControls;
        private Rect _lastHomeSafeArea;
        private GameObject _homeRewardIndicator;

        private void RefreshHomeRewardIndicator()
        {
            var progress = AppServices.ActivityProgress;
            if (_homeRewardIndicator && progress != null)
                _homeRewardIndicator.SetActive(
                    RewardsScreenController.HasClaimableQuest(Game.Progression.ActivityPeriod.Daily, progress) ||
                    RewardsScreenController.HasClaimableQuest(Game.Progression.ActivityPeriod.Weekly, progress));
        }

        private void BuildBridge(Transform root)
        {
            _bridgeStations.Clear();
            var asset = Resources.Load<TextAsset>(HomeArt + "bridge_layout");
            var layout = JsonUtility.FromJson<BridgeLayout>(asset.text);
            var bridge = CreateImage("Main Background", root, Vector2.zero, Vector2.one, CenterAnchor,
                Vector2.zero, Vector2.zero, HomeArt + layout.background, false, null);

            // All art shares the reference frame. Wider screens crop only the top and
            // bottom instead of moving each character relative to their workstation.
            var aspect = bridge.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            aspect.aspectRatio = (float)layout.width / layout.height;
            if (layout.background == "bridge_satin")
                bridge.gameObject.AddComponent<HomeBridgeOrbit>().Bind(bridge, LoadSprite);
            var director = bridge.gameObject.AddComponent<BridgeCrewDirector>();
            var referenceSize = new Vector2(layout.width, layout.height);

            void AddLayers(Transform parent, BridgeLayer[] layers)
            {
                foreach (var layer in layers)
                {
                    var min = new Vector2((float)layer.x / layout.width, 1f - (float)(layer.y + layer.h) / layout.height);
                    var max = new Vector2((float)(layer.x + layer.w) / layout.width, 1f - (float)layer.y / layout.height);
                    CreateImage(layer.file, parent, min, max, CenterAnchor, Vector2.zero, Vector2.zero,
                        HomeArt + layer.file, false, null);
                }
            }

            AddLayers(bridge, layout.fixtures);
            foreach (var station in layout.crew)
            {
                var occupied = CreateRect("Bridge Station " + station.id + " Occupied", bridge,
                    Vector2.zero, Vector2.one, CenterAnchor, Vector2.zero, Vector2.zero);
                var vacant = CreateRect("Bridge Station " + station.id + " Vacant", bridge,
                    Vector2.zero, Vector2.one, CenterAnchor, Vector2.zero, Vector2.zero);
                AddLayers(occupied, station.layers);
                if (station.id == "alien")
                    occupied.gameObject.AddComponent<BridgeHologramGesture>()
                        .Bind(referenceSize, LoadSprite, director);
                else
                    occupied.gameObject.AddComponent<BridgeCrewActivity>()
                        .Bind(station.id, referenceSize, LoadSprite, director);
                {
                    var figure = occupied.Find(station.id == "alien" ? "Hologram Station/Alien Walking Rig"
                        : "Bridge Activity " + station.id + "/Bridge Figure " + station.id);
                    if (figure)
                    {
                        var target = CreateRect("Inspect " + station.id, figure, CenterAnchor, CenterAnchor,
                            CenterAnchor, new Vector2(142f, 134f), new Vector2(0f, 64f));
                        BindHomeAction(target, () => ShowBridgeCrewProfile(station.id));
                    }
                }
                AddLayers(vacant, station.vacantLayers);
                _bridgeStations.Add((station.id, occupied.gameObject, vacant.gameObject));
            }
            RefreshBridgeCrew();

            var pilot = CreateRect("Command Station", bridge, Vector2.zero, Vector2.one, CenterAnchor,
                Vector2.zero, Vector2.zero);
            pilot.gameObject.AddComponent<BridgeCrewActivity>().Bind("raccoon", referenceSize, LoadSprite, director);
            // Keep the entire command chair tappable while the pilot moves behind the glass.
            var captain = CreateRect("Menu Character", bridge, new Vector2(.359f, .25f), new Vector2(.569f, .515f),
                CenterAnchor, Vector2.zero, Vector2.zero);
            BindHomeAction(captain, () => ShowBridgeCrewProfile("raccoon"));
        }

        private void RefreshBridgeCrew()
        {
            var hired = AppServices.SaveService.Current.inventory.crew.hired;
            foreach (var station in _bridgeStations)
            {
                var occupied = hired.Contains(station.Id);
                station.Occupied.SetActive(occupied);
                station.Vacant.SetActive(!occupied);
            }
        }

        private void BuildHomeHeader(Transform root, SaveData save)
        {
            _resourceInfoPopup = ResourceInfoPopupController.Create(root, workshopStyle: true);
            GlassMenuHeader.Create(root, "Profile", ResolvePlayerName(save), null, onTitle: OpenNameChange)
                .BindCommanderBalances("Coins", "Premium", _resourceInfoPopup, OpenShop);
        }

        private void LateUpdate()
        {
            ApplyHomeSafeArea();
        }

        private void ApplyHomeSafeArea()
        {
            var area = Screen.safeArea;
            if (_homeControls == null || area == _lastHomeSafeArea || Screen.width == 0 || Screen.height == 0)
                return;

            var screen = new Vector2(Screen.width, Screen.height);
            _homeControls.anchorMin = area.min / screen;
            _homeControls.anchorMax = area.max / screen;
            _lastHomeSafeArea = area;
        }

        private const string DockArt = HomeArt + "Dock/";

        private void BuildBottomActions(Transform root)
        {
            var dock = CreateSlicedImage("Home Navigation", root, new Vector2(.015f, .028f), new Vector2(.985f, .163f),
                CenterAnchor, Vector2.zero, Vector2.zero, DockArt + "panel", new Vector4(118f, 0f, 118f, 0f));

            const float mapLeft = .355f;
            const float mapRight = .56f;
            AddDockSide(dock, .014f, mapLeft, false,
                ("Architect Button", "workshop", GameText.ConstructorBureau(), () => ArchitectScreenController.Open(null)),
                ("Inventory Button", "inventory", T("portalMenu.inventory"), () => ShowCrewGearPage(null, "portalMenu.inventory")));
            AddDockSide(dock, mapRight, .986f, true,
                ("Crew Button", "crew", T("crew.title"), () => OpenCrewLounge()),
                ("Rewards Button", "missions", GameText.RewardsTitle(), OpenRewards),
                ("Shop Button", "shop", GameText.ShopTitle(), OpenShop));

            var badge = CreateImage("Home Reward Available", dock.Find("Rewards Button"), new Vector2(.64f, .84f),
                new Vector2(.64f, .84f), CenterAnchor, new Vector2(36f, 36f), Vector2.zero,
                DockArt + "reward-ready", true, null);
            _homeRewardIndicator = badge.gameObject;
            RefreshHomeRewardIndicator();

            var map = CreateRect("Play Button", dock, new Vector2(mapLeft, .07f), new Vector2(mapRight, .93f),
                CenterAnchor, Vector2.zero, Vector2.zero);
            BindHomeAction(map, OpenCampaign);
            CreateImage("Map Button Base", map, Vector2.zero, Vector2.one, CenterAnchor, Vector2.zero,
                Vector2.zero, DockArt + "atlas", false, new Color32(225, 242, 255, 255));
            AddDockLabel(map, "Play Label", GameText.ModeMap(), new Vector2(.265f, .29f),
                new Vector2(.735f, .84f), 44).color = Color.white;
        }

        private static TMP_Text AddDockLabel(RectTransform parent, string name, string caption,
            Vector2 min, Vector2 max, int size)
        {
            var rect = CreateRect(name, parent, min, max, CenterAnchor, Vector2.zero, Vector2.zero);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            SciFiTextStyle.ApplyPearlCatalog(label, GameTextRole.Button, size, TextAlignmentOptions.Center);
            label.text = caption;
            return label;
        }

        private void AddDockSide(RectTransform dock, float left, float right, bool mirrored,
            params (string Name, string Icon, string Caption, Action Open)[] entries)
        {
            var step = (right - left) / entries.Length;
            for (var i = 0; i < entries.Length; i++)
            {
                var (name, icon, caption, open) = entries[i];
                var start = left + i * step;
                var cell = CreateRect(name, dock, new Vector2(start, .07f), new Vector2(start + step, .93f),
                    CenterAnchor, Vector2.zero, Vector2.zero);
                BindHomeAction(cell, open);
                CreateImage("Icon", cell, new Vector2(.25f, .36f), new Vector2(.75f, .99f), CenterAnchor,
                    Vector2.zero, Vector2.zero, DockArt + icon, true, null);
                AddDockLabel(cell, "Caption", caption, new Vector2(.08f, .04f), new Vector2(.92f, .42f), 34);

                if (i > 0)
                    AddDockDivider(dock, start, mirrored);
            }

            AddDockDivider(dock, mirrored ? left + .008f : right - .008f, mirrored);
        }

        private void AddDockDivider(RectTransform dock, float position, bool mirrored)
        {
            var divider = CreateImage("Navigation Divider", dock, new Vector2(position - .014f, .06f),
                new Vector2(position + .014f, .94f), CenterAnchor, Vector2.zero, Vector2.zero,
                DockArt + "divider", true, null);
            if (mirrored)
                divider.localScale = new Vector3(-1f, 1f, 1f);
        }

        private static void BindHomeAction(RectTransform bounds, Action action)
        {
            // The artwork and labels are laid out separately from the tap target.
            var target = bounds.gameObject.AddComponent<Image>();
            target.color = Color.clear;
            target.raycastTarget = true;
            var button = bounds.gameObject.AddComponent<Button>();
            button.targetGraphic = target;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => action());
        }
    }
}
