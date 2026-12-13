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

        private void BuildBottomActions(Transform root)
        {
            var glass = CreateSlicedImage("Home Navigation", root, new Vector2(.014f, .035f), new Vector2(.986f, .166f),
                CenterAnchor, Vector2.zero, Vector2.zero, SatinMenuStyle.Art + "navigation-base", new Vector4(54f, 0f, 54f, 0f));
            foreach (var separator in new[] { .153f, .28f, .731f, .857f })
                SatinMenuStyle.Detail(glass, "Navigation Divider", new Vector2(separator - .00045f, .19f),
                    new Vector2(separator + .00045f, .81f), SatinMenuStyle.Divider);
            foreach (var indicator in new[] { .395f, .605f })
            {
                var light = SatinMenuStyle.Detail(glass, "Navigation Indicator", new Vector2(indicator - .011f, .87f),
                    new Vector2(indicator + .011f, .913f), SatinMenuStyle.Indicator);
                light.sprite = LoadSprite(SatinMenuStyle.Art + "indicator");
            }
            AddHomeTab(glass, "Arsenal Button", "icon_arsenal", "ui.arsenal", .018f, .151f, OpenLoadout);
            AddHomeTab(glass, "Architect Button", "dock_icon_workshop", "loadout.constructor", .155f, .278f,
                () => ArchitectScreenController.Open(null));
            AddHomeTab(glass, "Inventory Button", "dock_icon_inventory", "portalMenu.inventory", .281f, .400f,
                () => ShowCrewGearPage(null, "portalMenu.inventory"));
            AddHomeTab(glass, "Crew Button", "icon_crew", "crew.title", .607f, .729f, () => OpenCrewLounge());
            AddHomeTab(glass, "Rewards Button", "dock_icon_rewards", "ui.rewards", .733f, .855f, OpenRewards);
            var badge = CreateImage("Home Reward Available", glass.Find("Rewards Button"), new Vector2(.80f, .79f),
                new Vector2(.80f, .79f), CenterAnchor, new Vector2(38f, 38f), Vector2.zero,
                "UI/Menu/Rewards/Icons/check", true, new Color32(37, 131, 79, 255));
            badge.GetComponent<Image>().raycastTarget = false;
            _homeRewardIndicator = badge.gameObject;
            RefreshHomeRewardIndicator();
            AddHomeTab(glass, "Shop Button", "icon_shop", "portalMenu.shop", .859f, .979f, OpenShop);

            var play = CreateRect("Play Button", glass, new Vector2(.407f, .14f), new Vector2(.591f, .90f),
                CenterAnchor, Vector2.zero, Vector2.zero);
            BindHomeAction(play, OpenCampaign);
            CreateImage("Map Button Base", play, Vector2.zero, Vector2.one, CenterAnchor, Vector2.zero,
                Vector2.zero, SatinMenuStyle.PrimaryButton, false, null);
            CreateImage("Map Icon", play, new Vector2(.19f, .26f), new Vector2(.32f, .74f), CenterAnchor,
                Vector2.zero, Vector2.zero, SatinMenuStyle.Art + "map-icon", true, Color.white);
            var playLabel = CreateLabel("Play Label", play, new Vector2(.35f, .02f), new Vector2(.86f, .98f),
                47, TextAlignmentOptions.Center, GameText.ModeMap(), GameTextRole.Button);
            playLabel.GetComponent<Shadow>().enabled = false;
            playLabel.color = Color.white;
        }

        private void AddHomeTab(RectTransform glass, string name, string iconResource, string label, float left, float right,
            Action onClick)
        {
            var cell = CreateRect(name, glass, new Vector2(left, .13f), new Vector2(right, .94f),
                CenterAnchor, Vector2.zero, Vector2.zero);
            BindHomeAction(cell, onClick);
            CreateImage("Icon", cell, new Vector2(.26f, .45f), new Vector2(.74f, .90f),
                CenterAnchor, Vector2.zero, Vector2.zero, HomeArt + iconResource, true, SatinMenuStyle.Ink);
            var caption = CreateLabel("Label", cell, new Vector2(.035f, .02f), new Vector2(.965f, .41f),
                30, TextAlignmentOptions.Center, T(label));
            caption.enableAutoSizing = true;
            caption.GetComponent<Shadow>().enabled = false;
            caption.color = SatinMenuStyle.Ink;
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
