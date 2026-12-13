using System;
using Game.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    public sealed partial class MenuSceneController
    {
        private GameObject _crewGearPage;

        private void ShowCrewGearPage(Action onClose, string titleKey = "portalMenu.equipment", string species = null)
        {
            if (_crewGearPage != null || _canvasObject == null)
                return;

            _portalInventoryFilter = -1;
            var page = CreateRect("Crew Gear Page", _canvasObject.transform, Vector2.zero, Vector2.one,
                CenterAnchor, Vector2.zero, Vector2.zero);
            _crewGearPage = page.gameObject;
            var blocker = page.gameObject.AddComponent<Image>();
            blocker.color = BackgroundColor;
            blocker.raycastTarget = true;
            PortalImage("Crew Gear Background", page, 0f, 0f, 1f, 1f, "UI/Generated/crew_fitting_room");

            var inventory = AppServices.SaveService.Current.inventory;
            species ??= inventory.crew.active[0];
            var wardrobe = inventory.portalGear;
            var feet = new Vector2(PortalInventoryHeroCenter, 0.272f);
            var fighter = CreateRect("Crew Gear Fighter Preview", page, feet, feet, CenterAnchor, Vector2.zero, Vector2.zero);
            var preview = fighter.gameObject.AddComponent<PortalFighterPreview>();
            preview.Species = species;
            preview.SizeScale = PortalInventoryHeroScale;
            preview.Build(page, wardrobe.LoadoutFor(species));

            var headerLayer = CreateRect("Crew Gear Header Layer", page, Vector2.zero, Vector2.one,
                CenterAnchor, Vector2.zero, Vector2.zero);
            BuildCrewGearHeader(headerLayer, onClose, titleKey);
            GameObject content = null;
            Action render = null;
            render = () =>
            {
                if (content) { content.SetActive(false); Destroy(content); }
                var root = CreateRect("Crew Gear Content", page, Vector2.zero, Vector2.one, CenterAnchor,
                    Vector2.zero, Vector2.zero);
                content = root.gameObject;
                PortalImage("Portal Inventory Items", root, PortalCollectionLeft, PortalBodyBottom, .405f, .89f,
                    GlassUiStyle.Dialog);
                var panel = CreateRect("Portal Item List", root, new Vector2(PortalCollectionLeft, PortalBodyBottom),
                    new Vector2(.405f, .89f), CenterAnchor, Vector2.zero, Vector2.zero);
                BuildPortalInventory(root, panel, wardrobe, preview, page, render, shipHeader: true);
                headerLayer.SetAsLastSibling();
            };
            render();
        }

        private void BuildCrewGearHeader(RectTransform page, Action onClose, string titleKey)
        {
            var popup = ResourceInfoPopupController.Create(page, workshopStyle: true);
            GlassMenuHeader.Create(page, "Crew Gear", T(titleKey), () => CloseCrewGearPage(onClose))
                .BindCommanderBalances("Crew Gear Coins", "Crew Gear Premium", popup, OpenShop);
            popup.transform.SetAsLastSibling();
        }

        private void CloseCrewGearPage(Action onClose)
        {
            if (_crewGearPage != null)
            {
                _crewGearPage.SetActive(false);
                Destroy(_crewGearPage);
                _crewGearPage = null;
            }
            onClose?.Invoke();
        }
    }
}
