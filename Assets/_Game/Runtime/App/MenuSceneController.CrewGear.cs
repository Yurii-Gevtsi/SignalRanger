using System;
using Game.Data.Save;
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
            PortalImage("Crew Gear Background", page, 0f, 0f, 1f, 1f, "UI/Generated/crew_inventory_room");

            var inventory = AppServices.SaveService.Current.inventory;
            var hired = inventory.crew.hired.ToArray();
            int selected = Array.IndexOf(hired, species ?? inventory.crew.active[0]);
            if (selected < 0) selected = Array.IndexOf(hired, SaveCrewRoster.Starter);
            var wardrobe = inventory.portalGear;
            var feet = new Vector2(CrewGearHeroCenter, .285f);
            var fighter = CreateRect("Crew Gear Fighter Preview", page, feet, feet, CenterAnchor, Vector2.zero, Vector2.zero);
            var preview = fighter.gameObject.AddComponent<PortalFighterPreview>();
            preview.Species = hired[selected];
            preview.SizeScale = .91f;
            preview.Build(page, wardrobe.LoadoutFor(preview.Species));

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
                var panel = PortalImage("Portal Inventory Items", root, .018f, .095f, .385f, .87f,
                    GlassUiStyle.PearlDetails);
                GlassUiStyle.ApplyPearlInk(PortalLabel("Portal Inventory Title", panel, .06f, .903f, .94f, .985f,
                    38, PortalText("portalMenu.equipment"), GameTextRole.DisplayTitle));
                BuildPortalInventory(root, panel, wardrobe, preview, page, render, shipHeader: true);
                headerLayer.SetAsLastSibling();
            };
            void SwitchFighter(int direction)
            {
                selected = (selected + direction + hired.Length) % hired.Length;
                preview.Species = hired[selected];
                preview.Build(page, wardrobe.LoadoutFor(preview.Species));
                preview.FadeIn();
                render();
            }

            var selector = CreateRect("Crew Gear Selector", page, Vector2.zero, Vector2.one, CenterAnchor,
                Vector2.zero, Vector2.zero);
            for (var direction = -1; direction <= 1; direction += 2)
            {
                var step = direction;
                var anchor = new Vector2(CrewGearHeroCenter + step * .046f, .103f);
                var arrow = CreateImageButton(step < 0 ? "Crew Gear Previous" : "Crew Gear Next", selector,
                    anchor, anchor, CenterAnchor, Vector2.one * 76f, Vector2.zero,
                    GlassUiStyle.PearlCatalogArt + "pearl-button", () => SwitchFighter(step));
                arrow.GetComponent<Button>().interactable = hired.Length > 1;
                var glyph = PortalImage("Arrow", arrow, .26f, .26f, .74f, .74f, CrewGearChevron, true);
                glyph.localRotation = Quaternion.Euler(0f, 0f, step < 0 ? 180f : 0f);
            }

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
