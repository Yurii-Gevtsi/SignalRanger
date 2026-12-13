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
            var dock = CreateSlicedImage("Home Navigation", root, new Vector2(.025f, .023f), new Vector2(.975f, .13f),
                CenterAnchor, Vector2.zero, Vector2.zero, DockArt + "panel", new Vector4(118f, 0f, 118f, 0f));

            const float mapLeft = .415f;
            const float mapRight = .585f;
            AddDockSide(dock, .014f, mapLeft, false,
                ("Architect Button", "workshop", () => ArchitectScreenController.Open(null)),
                ("Inventory Button", "inventory", () => ShowCrewGearPage(null, "portalMenu.inventory")));
            AddDockSide(dock, mapRight, .986f, true,
                ("Rewards Button", "missions", OpenRewards),
                ("Shop Button", "shop", OpenShop));

            var badge = CreateImage("Home Reward Available", dock.Find("Rewards Button"), new Vector2(.65f, .78f),
                new Vector2(.65f, .78f), CenterAnchor, new Vector2(28f, 28f), Vector2.zero,
                "UI/Menu/Rewards/Icons/check", true, new Color32(37, 131, 79, 255));
            _homeRewardIndicator = badge.gameObject;
            RefreshHomeRewardIndicator();

            var map = CreateRect("Play Button", dock, new Vector2(mapLeft, .07f), new Vector2(mapRight, .93f),
                CenterAnchor, Vector2.zero, Vector2.zero);
            BindHomeAction(map, OpenCampaign);
            CreateImage("Map Button Base", map, Vector2.zero, Vector2.one, CenterAnchor, Vector2.zero,
                Vector2.zero, DockArt + "atlas", false, null);
            var mapLabel = CreateLabel("Play Label", map, new Vector2(.47f, .15f), new Vector2(.91f, .85f),
                32, TextAlignmentOptions.Center, GameText.ModeMap(), GameTextRole.Button);
            mapLabel.enableAutoSizing = true;
            mapLabel.raycastTarget = false;
            mapLabel.GetComponent<Shadow>().enabled = false;
            mapLabel.color = Color.white;

            var crewAnchor = new Vector2(.947f, .202f);
            var crew = CreateImageButton("Crew Button", root, crewAnchor, crewAnchor, CenterAnchor,
                new Vector2(112f, 44f), Vector2.zero, SatinMenuStyle.PrimaryButton, () => OpenCrewLounge());
            crew.GetComponent<Image>().preserveAspect = false;
            CreateImage("Crew Icon", crew, new Vector2(.20f, .18f), new Vector2(.80f, .82f), CenterAnchor,
                Vector2.zero, Vector2.zero, HomeArt + "icon_crew", true, Color.white);
        }

        private void AddDockSide(RectTransform dock, float left, float right, bool mirrored,
            params (string Name, string Icon, Action Open)[] entries)
        {
            var step = (right - left) / entries.Length;
            for (var i = 0; i < entries.Length; i++)
            {
                var (name, icon, open) = entries[i];
                var start = left + i * step;
                var cell = CreateRect(name, dock, new Vector2(start, .07f), new Vector2(start + step, .93f),
                    CenterAnchor, Vector2.zero, Vector2.zero);
                BindHomeAction(cell, open);
                CreateImage("Icon", cell, new Vector2(.22f, .19f), new Vector2(.78f, .81f), CenterAnchor,
                    Vector2.zero, Vector2.zero, DockArt + icon, true, null);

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
