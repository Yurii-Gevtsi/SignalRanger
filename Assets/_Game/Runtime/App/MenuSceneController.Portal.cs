using System;
using System.Globalization;
using Game.Core;
using Game.Core.Localization;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    public sealed partial class MenuSceneController
    {
        private const string PortalArt = "UI/Generated/Portal/";
        private const string PortalStartKey = "portal_event_start_utc";
        private const string PortalEndKey = "portal_event_end_utc";
        private const string PortalMissingValue = "\u2014";
        // Temporary project-wide availability while the game is in development.
        private static readonly bool PortalAlwaysOpenDuringDevelopment = true;
        private GameObject _portalPage;
        private static bool _returnToPortal;

        internal static void ReturnFromDungeon()
        {
            _returnToPortal = true;
            AppServices.SceneLoader.Load(GameSceneNames.Menu);
        }

        private bool RestorePortalAfterDungeon()
        {
            if (!_returnToPortal)
                return false;

            _returnToPortal = false;
            ShowCampaignCard(restoreLastPlayedPlanet: false, initialMode: CampaignModeTab.Portal);
            if (IsPortalOpen())
                ShowPortalPage();
            return true;
        }

        private static bool IsPortalOpen()
        {
            var now = AppServices.ServerTime?.UtcNow ?? DateTime.UtcNow;
            return TryReadPortalEventWindow(now, out var starts, out var ends)
                ? starts <= now && now < ends
                : PortalAlwaysOpenDuringDevelopment;
        }

        private void StartDungeonRun()
        {
            if (!IsPortalOpen())
            {
                ClosePortalPage();
                return;
            }

            var inventory = AppServices.SaveService.Current.inventory;
            var species = RoundFighterRig.PlayableId(inventory.selectedSpecies);
            Dungeon.DungeonRunController.PrepareLoadout(species, inventory.portalGear.LoadoutFor(species));
            AppServices.SceneLoader.Load(GameSceneNames.Dungeon);
        }

        private void BuildPortalModeContent(Transform parent)
        {
            var now = AppServices.ServerTime?.UtcNow ?? DateTime.UtcNow;
            bool scheduled = TryReadPortalEventWindow(now, out var starts, out var ends);
            bool open = scheduled ? starts <= now && now < ends : PortalAlwaysOpenDuringDevelopment;
            const float width = 485f;
            const float height = 575f;
            var card = CreateLobbyImage(parent, "Portal Gate", PortalArt + (open ? "atlas_card_open" : "atlas_card_closed"),
                Vector2.zero, new Vector2(width, height));
            ArenaPicture(card, "Portal Card Frame", "UI/Generated/Portal/atlas_card_frame", 0, 0, width, height);

            var status = ArenaText(card, "Portal Active Status", PortalText(open ? "portalLobby.openShort" : "portalLobby.closedShort"),
                25, 367, width - 50, 56, 44, true, TextAlignmentOptions.Center);
            status.overflowMode = TextOverflowModes.Truncate;

            var culture = CultureInfo.GetCultureInfo(AppServices.Localization.LanguageCode);
            string schedule = open && scheduled
                ? PortalText("portalLobby.closesAt", new LocalizationArgument("date", ends.ToLocalTime().ToString("g", culture)))
                : !open && scheduled && now < starts
                    ? PortalText("portalLobby.opensAt", new LocalizationArgument("date", starts.ToLocalTime().ToString("g", culture)))
                    : PortalText("portalLobby.scheduleUnknown");
            ArenaText(card, "Portal Schedule", schedule, 22, 424, width - 44, 42, 28, false, TextAlignmentOptions.Center);
            if (open)
            {
                ArenaButton(card, "Enter Portal", PortalText("portalLobby.enterShort"), 42, 483, width - 84, 65, () =>
                {
                    if (IsPortalOpen()) ShowPortalPage();
                    else SelectCampaignMode(CampaignModeTab.Portal);
                });
            }

            var close = ArenaButton(card, "Close Campaign Card", string.Empty, width - 69, 12, 55, 55,
                ReturnToStarAtlas, art: GlassUiStyle.RoundButton);
            var cross = ArenaText(close, "Close Icon", "\u00d7", 0, 0, 55, 55, 42, false, TextAlignmentOptions.Center);
            cross.fontStyle = FontStyles.Bold;
        }

        private void ShowPortalPage()
        {
            if (_portalPage != null || _campaignCardOverlay == null || _canvasObject == null)
            {
                return;
            }

            var page = CreateRect("Portal Page", _canvasObject.transform, Vector2.zero, Vector2.one,
                CenterAnchor, Vector2.zero, Vector2.zero);
            _portalPage = page.gameObject;
            var blocker = page.gameObject.AddComponent<Image>();
            blocker.color = BackgroundColor;
            blocker.raycastTarget = true;
            PortalImage("Portal Menu Background", page, 0f, 0f, 1f, 1f, PortalHallBackground);

            var header = GlassMenuHeader.Create(page, "Portal", PortalText("mode.portal"), ClosePortalPage);
            BuildPortalPageContents(page, header);
            header.transform.SetAsLastSibling();
            _campaignCardOverlay.SetActive(false);
        }

        private void ClosePortalPage()
        {
            if (_portalPage != null)
            {
                _portalPage.SetActive(false);
                Destroy(_portalPage);
                _portalPage = null;
            }

            _portalMenuTab = PortalMenuTab.Inventory;
            if (_campaignCardOverlay != null)
            {
                _campaignCardOverlay.SetActive(true);
                SelectCampaignMode(CampaignModeTab.Portal);
            }
        }

        private static bool TryReadPortalEventWindow(DateTime now, out DateTime starts, out DateTime ends)
        {
#if UNITY_EDITOR
            if (TryReadPortalPlaytestWindow(now, out starts, out ends))
                return true;
#endif
            var config = AppServices.RemoteConfig;
            const DateTimeStyles utc = DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;
            var hasStart = DateTime.TryParse(config?.GetString(PortalStartKey, string.Empty), CultureInfo.InvariantCulture, utc, out starts);
            var hasEnd = DateTime.TryParse(config?.GetString(PortalEndKey, string.Empty), CultureInfo.InvariantCulture, utc, out ends);
            return hasStart && hasEnd && starts < ends;
        }

#if UNITY_EDITOR
        private static bool TryReadPortalPlaytestWindow(DateTime now, out DateTime starts, out DateTime ends)
        {
            starts = ends = default;
            var path = System.IO.Path.Combine(Application.dataPath, "..", "Library", "PortalPlaytestUntil.utc");
            if (!System.IO.File.Exists(path))
                return false;

            try
            {
                const DateTimeStyles utc = DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;
                if (!DateTime.TryParseExact(System.IO.File.ReadAllText(path).Trim(), "O",
                    CultureInfo.InvariantCulture, utc, out ends) || ends <= now || ends > now.AddDays(1))
                    return false;

                starts = ends.AddDays(-1);
                return true;
            }
            catch (System.IO.IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }
#endif

        private static string PortalText(string key, params LocalizationArgument[] arguments) =>
            GameText.Localized(key, string.Empty, arguments);
    }
}
