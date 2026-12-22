using System.Collections.Generic;
using Game.Core.Localization;
using Game.Data.Save;
using Game.Gameplay.Battle.Weapons;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    public sealed partial class ShopScreenController
    {
        private static readonly Vector2 DeckArtSize = new(1846f, 852f);
        private RectTransform _deckArt;
        private RectTransform _deckSafeBounds;
        private RectTransform _deckDoorFrame;
        private Rect _deckSafeViewport;
        private Vector2 _deckLayoutSize;
        private readonly List<RectTransform> _deckDoorDetails = new(6);
        private GlassMenuHeader _deckHeader;
        private TMP_Text _arenaBalance;
        private TMP_Text _matterBalance;
        private readonly TMP_Text[] _doorTitles = new TMP_Text[3];

        private void BuildTradingDeck()
        {
            _deck = Area("Trading Deck", _screen, 0f, 0f, 1f, 1f);
            var backdrop = _deck.gameObject.AddComponent<Image>();
            backdrop.color = new Color32(12, 25, 48, 255);
            backdrop.raycastTarget = false;
            _deckArt = Picture("Trading Deck Background", _deck, Center, Center,
                LoadSprite("UI/Generated/Shop/trading_deck", false), false).rectTransform;
            _deckSafeBounds = Area("Trading Deck Safe Area", _deck, 0f, 0f, 1f, 1f);
            _deckSafeBounds.gameObject.AddComponent<RectMask2D>();
            _deckDoorFrame = CreateRect("Trading Deck Door Frame", _deckSafeBounds, Center, Center,
                Center, Vector2.zero, Vector2.zero);

            BuildDoor(Store.Arena, _deckDoorFrame, new Rect(213, 252, 249, 56), new Rect(277, 143, 122, 102),
                new Vector2[] { new(270, 139), new(401, 139), new(414, 198), new(536, 239), new(562, 329),
                    new(562, 545), new(516, 599), new(178, 622), new(110, 548), new(110, 335), new(170, 232), new(256, 194) },
                CurrencyIcon(Currency.Trophies));
            BuildDoor(Store.Core, _deckDoorFrame, new Rect(800, 252, 248, 56), new Rect(877, 145, 94, 100),
                new Vector2[] { new(873, 142), new(975, 142), new(981, 197), new(1051, 227), new(1139, 332),
                    new(1139, 537), new(1093, 584), new(747, 584), new(700, 541), new(700, 337), new(786, 227), new(865, 197) },
                CropSprite("coin", new Rect(.14f, .13f, .72f, .76f)));
            BuildDoor(Store.Dungeon, _deckDoorFrame, new Rect(1390, 252, 256, 56), new Rect(1469, 147, 97, 98),
                new Vector2[] { new(1465, 143), new(1570, 143), new(1576, 196), new(1640, 227), new(1739, 333),
                    new(1739, 548), new(1675, 625), new(1351, 600), new(1284, 543), new(1284, 333), new(1372, 225), new(1460, 197) },
                CurrencyIcon(Currency.DarkMatter));

            UpdateDeckSafeArea();
        }

        private void BuildShopHeader()
        {
            var popup = ResourceInfoPopupController.Create(_screen);
            _deckHeader = GlassMenuHeader.Create(_screen, "Shop Deck", GameText.ShopTitle(), CloseShopHeader,
                wideNavigation: true);
            _deckHeader.AddBalance("Shop Deck Coins", 3, CurrencyIcon(Currency.Coins), string.Empty, GameTextRole.CurrencyGold,
                () => OpenCoreShop(ResourceInfoKind.Coins),
                icon => popup.BindResourceIcon(icon, ResourceInfoKind.Coins), premium: false);
            _deckHeader.AddBalance("Shop Deck Crystals", 2, CurrencyIcon(Currency.Crystals), string.Empty, GameTextRole.CurrencyCrystal,
                () => OpenCoreShop(ResourceInfoKind.Crystals),
                icon => popup.BindResourceIcon(icon, ResourceInfoKind.Crystals), premium: true);
            _arenaBalance = _deckHeader.AddBalance("Shop Arena Tokens", 1, CurrencyIcon(Currency.Glory),
                string.Empty, GameTextRole.CurrencyGold, () => OpenCatalog(Store.Arena),
                icon => popup.BindMessage(icon, () => Text("shop.arenaTokens"), () => AppServices.DisplayCurrency(Balance(Currency.Glory)).ToString()));
            _matterBalance = _deckHeader.AddBalance("Shop Dark Matter", 0, CurrencyIcon(Currency.DarkMatter),
                string.Empty, GameTextRole.CurrencyCrystal, () => OpenCatalog(Store.Dungeon),
                icon => popup.BindMessage(icon, () => Text(PortalWalletDisplay.MatterLabel), () => AppServices.DisplayCurrency(Balance(Currency.DarkMatter)).ToString()));
            RefreshWallet();
        }

        private void OpenCoreShop(ResourceInfoKind kind)
        {
            if (_catalog != null && _catalog.gameObject.activeSelf && _store == Store.Core)
            {
                _resourceInfoPopup.Show(kind, null);
                return;
            }
            OpenCatalog(Store.Core);
        }

        private void CloseShopHeader()
        {
            if (_catalog != null && _catalog.gameObject.activeSelf)
                BackFromCatalog();
            else
                Close();
        }

        private void BuildDoor(Store store, RectTransform art, Rect sign, Rect emblem, Vector2[] outline, Sprite icon)
        {
            // Coordinates are authored on the illustration and share its aspect-ratio transform.
            var hit = Area("Shop Door " + store, art, 0f, 0f, 1f, 1f);
            var image = hit.gameObject.AddComponent<Image>();
            image.color = Color.clear;
            BindButton(image, () => OpenCatalog(store), tint: false);

            var label = Label("Door Title", hit, sign.xMin / DeckArtSize.x, 1f - sign.yMax / DeckArtSize.y,
                sign.xMax / DeckArtSize.x, 1f - sign.yMin / DeckArtSize.y, 36, Text(StoreKey(store)), GameTextRole.Button);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            _doorTitles[(int)store] = label;
            _deckDoorDetails.Add(label.rectTransform);
            var emblemRect = Area("Door Emblem", hit, emblem.xMin / DeckArtSize.x, 1f - emblem.yMax / DeckArtSize.y,
                emblem.xMax / DeckArtSize.x, 1f - emblem.yMin / DeckArtSize.y);
            if (store == Store.Dungeon)
            {
                // Match the frame around the other storefront emblems.
                Picture(emblemRect, GlassUiStyle.RoundButton);
                emblemRect.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                Picture("Emblem Art", emblemRect, Vector2.zero, Vector2.one, icon);
            }
            else
                Picture(emblemRect, icon, true);
            _deckDoorDetails.Add(emblemRect);
            hit.gameObject.AddComponent<ShopDoorHitArea>().SetOutline(outline, DeckArtSize, label.rectTransform, emblemRect);
        }

        private void UpdateDeckSafeArea()
        {
            var size = new Vector2(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
            var safe = Screen.safeArea;
            if (safe.width <= 0f || safe.height <= 0f)
                safe = new Rect(Vector2.zero, size);
            LayoutTradingDeck(new Rect(safe.position / size, safe.size / size));
        }

        private void LayoutTradingDeck(Rect safeViewport)
        {
            var deckSize = _deck.rect.size;
            if (_deckLayoutSize == deckSize && _deckSafeViewport == safeViewport)
                return;

            _deckLayoutSize = deckSize;
            _deckSafeViewport = safeViewport;
            _deckSafeBounds.anchorMin = safeViewport.min;
            _deckSafeBounds.anchorMax = safeViewport.max;

            float coverScale = Mathf.Max(deckSize.x / DeckArtSize.x, deckSize.y / DeckArtSize.y);
            _deckArt.sizeDelta = DeckArtSize * coverScale;
            // Keep the doorway artwork and hit polygons aligned while clipping input to the safe area.
            _deckDoorFrame.sizeDelta = _deckArt.sizeDelta;
            _deckDoorFrame.anchoredPosition = Vector2.Scale(Center - safeViewport.center, deckSize);

            var safe = _deckSafeBounds.rect;
            foreach (var detail in _deckDoorDetails)
            {
                detail.anchoredPosition = Vector2.zero;
                var min = (Vector2)_deckSafeBounds.InverseTransformPoint(detail.TransformPoint(detail.rect.min));
                var max = (Vector2)_deckSafeBounds.InverseTransformPoint(detail.TransformPoint(detail.rect.max));
                detail.anchoredPosition = new Vector2(
                    FitDeckDetail(safe.xMin - min.x, safe.xMax - max.x),
                    FitDeckDetail(safe.yMin - min.y, safe.yMax - max.y));
            }
        }

        private static float FitDeckDetail(float minOffset, float maxOffset) => minOffset <= maxOffset
            ? Mathf.Clamp(0f, minOffset, maxOffset)
            : (minOffset + maxOffset) * .5f;

        private void RefreshShopLanguage()
        {
            if (_deckHeader != null)
            {
                _deckHeader.Title.text = GameText.ShopTitle();
                if (_catalog != null && _catalog.gameObject.activeSelf)
                    _deckHeader.SetShopSection(Text(StoreKey(_store)));
                for (int index = 0; index < _doorTitles.Length; index++)
                    if (_doorTitles[index] != null)
                        _doorTitles[index].text = Text(StoreKey((Store)index));
            }
            if (_catalog == null)
                return;
            _tabs[0].GetComponentInChildren<TMP_Text>().text = Text("shop.weapons");
            _tabs[1].GetComponentInChildren<TMP_Text>().text = Text("shop.artifacts");
            _watchAdLabel.text = Text("shop.watchVideo");
            _backToCatalogLabel.text = Text("shop.backToCatalog");
            for (int index = 0; index < _weaponFilters.Length; index++)
                _weaponFilters[index].GetComponentInChildren<TMP_Text>().text = Text(WeaponFilterKeys[index]);
            foreach (var label in _catalog.GetComponentsInChildren<TMP_Text>(true))
                if (label.name == "Buy Label")
                    label.text = Text("shop.buy");
            _empty.text = Text("portalInventory.empty");
            foreach (var offer in _offers)
                offer.Name = offer.Weapon != null
                    ? WeaponDisplayNames.Get(offer.Weapon.WeaponId)
                    : Text(PortalGearCatalog.NameKey(offer.Gear.id, offer.Slot));
            if (_catalog.gameObject.activeInHierarchy)
            {
                HidePurchaseConfirmation();
                if (_selected != null)
                    ShowDetails(_selected);
                foreach (var card in _cards)
                    RenderCard(card.Offer, card.Status);
            }
        }
    }
}
