using System;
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
        private const string ArenaArt = "UI/Generated/Arena/";
        private static readonly Vector2 LobbyInfoRowSize = new(556f, 104f);
        private static readonly Vector2 CenterAnchor = new(0.5f, 0.5f);

        public enum ArenaLobbySection
        {
            Rewards,
            Rating,
            Season
        }

        public event Action<ArenaLobbySection> ArenaDetailsRequested;

        private static readonly Vector2 ArenaPageSize = new(1846f, 752f);
        private static readonly Vector2 ArenaTopLeft = new(0, 1);
        private RectTransform _arenaStandings;
        private ScrollRect _arenaScroll;
        private ArenaSeasonSnapshot _arenaSeason;

        private void BindArenaBalances(GlassMenuHeader header, ResourceInfoPopupController popup)
        {
            header.BindCommanderBalances("Campaign Coins", "Campaign Premium", popup, OpenShop,
                arenaName: "Arena Tokens", matterName: "Arena Dark Matter");
        }

        private void BuildArenaModeContent(Transform parent)
        {
            _arenaSeason = JsonUtility.FromJson<ArenaSeasonSnapshot>(Resources.Load<TextAsset>(ArenaArt + "sector-season").text);
            var page = CreateRect("Arena Sector", parent, CenterAnchor, CenterAnchor, CenterAnchor, ArenaPageSize, Vector2.zero);
            // Keep the display and its captions in the same safe-area space as the season card.
            ArenaPicture(page, "Arena Preview Art", ArenaArt + "sector_table", 3, -14, 1200, 632, true);
            var strip = ArenaInset(page, "Arena Benefits", 75, 607, 1040, 86, Finish.Inset);
            ArenaBenefit(strip, 62, "sector_duel", "arenaSector.duel", 250);
            ArenaBenefit(strip, 447, "arena_rating_graph", "arenaLobby.ratingTitle", 182);
            ArenaBenefit(strip, 750, "arena_token", "portalLobby.tokens", 180);
            foreach (int x in new[] { 398, 705 })
            {
                var divider = ArenaBox(strip, "Separator", x, 24, 2, 38).gameObject.AddComponent<Image>();
                divider.color = SatinMenuStyle.Indicator;
                divider.raycastTarget = false;
            }

            var panel = ArenaPicture(page, "Arena Action Panel", SatinMenuStyle.LargePanel, 1198, 15, 614, 692);
            ApplyCampaignPearl(panel);
            ArenaPicture(panel, "Calendar", ArenaArt + "arena_calendar", 53, 25, 94, 84, true);
            var culture = System.Globalization.CultureInfo.GetCultureInfo(AppServices.Localization.LanguageCode);
            ArenaInk(panel, "Arena Season", ArenaSeasonTitle(), 177, 11, 405, 62, 51);
            ArenaInk(panel, "Season Dates", _arenaSeason.StartDate.ToString("d", culture) + " – " +
                _arenaSeason.EndDate.ToString("d", culture), 177, 71, 410, 42, 29);
            var leaders = ArenaInset(panel, "Arena Leaders", 18, 127, 578, 310);
            ArenaInk(leaders, "Title", T("arenaSector.leaders"), 34, 4, 515, 51, 40);
            for (int i = 0; i < Mathf.Min(3, _arenaSeason.players.Length); i++)
            {
                float y = 55 + 62 * i;
                if (i > 0) ArenaRule(leaders, 32, y, 514);
                ArenaMedal(leaders, i + 1, 33, y + 6, 68, 50);
                ArenaInk(leaders, "Player", ArenaName(i), 135, y, 261, 62, 36);
                ArenaInk(leaders, "Points", _arenaSeason.players[i].points.ToString(), 401, y, 143, 62, 36,
                    TextAlignmentOptions.MidlineRight);
            }
            if (_arenaSeason.localPlace > 0 && _arenaSeason.localPlace <= _arenaSeason.players.Length)
            {
                var summary = CampaignCapsule("Arena Personal Rank", leaders, -123, 574, 61, Finish.Amber,
                    true, () => OpenArenaRating(true));
                ArenaRankLabels(summary, false);
            }

            var open = CampaignCapsule("Arena Standings Open", panel, -135, 560, 74, Finish.Pearl,
                true, () => OpenArenaRating(false));
            AtlasIcon("Icon", open, ArenaArt + "arena_rewards", 76, new Vector2(-217, 0));
            AtlasLabel("Title", open, T("arenaSector.rankingRewards"), 32, new Vector2(374, 60), new Vector2(20, 0));
            AtlasIcon("Chevron", open, ArenaArt + "arena_chevron", 34, new Vector2(241, 0)).color = SatinMenuStyle.Ink;

            var start = CampaignCapsule("Find Arena Match", panel, -259, 566, 114, Finish.Ice, true, OpenDuel);
            CampaignLabel("Title", start, T("bossLobby.startBattle"), 51, new Vector2(377, 88), new Vector2(46, 0));
            AtlasIcon("Play", start, SectorViewArt + "play-mark", 51, new Vector2(-155, 0)).color = SatinMenuStyle.Ink;
        }

        private string ArenaSeasonTitle() => string.Format(T("arenaSector.season"), _arenaSeason.season.ToString("00"));

        private RectTransform ArenaInset(Transform parent, string name, float x, float y, float w, float h,
            Finish finish = Finish.PearlInset)
        {
            var rect = ArenaBox(parent, name, x, y, w, h);
            var surface = rect.gameObject.AddComponent<StarAtlasPlaque>();
            surface.Surface = finish;
            surface.raycastTarget = false;
            return rect;
        }

        private void OpenArenaRating(bool jumpToPlayer)
        {
            ArenaDetailsRequested?.Invoke(ArenaLobbySection.Rating);
            ShowArenaStandings(jumpToPlayer);
        }

        private void ArenaRankLabels(RectTransform row, bool expanded)
        {
            int place = _arenaSeason.localPlace;
            AtlasLabel("Title", row, T("arenaSector.myPlace"), expanded ? 34 : 30,
                new Vector2(expanded ? 280 : 207, 55), new Vector2(expanded ? -366 : -159, 0));
            AtlasLabel("My Place", row, place.ToString(), expanded ? 37 : 33,
                new Vector2(98, 55), new Vector2(expanded ? -159 : -1, 0));
            if (expanded) AtlasLabel("My Name", row, T("arenaSector.you"), 32, new Vector2(185, 55), new Vector2(30, 0));
            AtlasLabel("My Points", row, T("arenaSector.points") + " " + _arenaSeason.players[place - 1].points,
                expanded ? 34 : 30, new Vector2(expanded ? 298 : 192, 55), new Vector2(expanded ? 287 : 174, 0));
        }

        private TMP_Text ArenaInk(Transform parent, string name, string value, float x, float y, float w, float h,
            int size, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var label = ArenaText(parent, name, value, x, y, w, h, size, alignment: alignment, pearl: true);
            label.fontStyle |= FontStyles.Bold;
            label.characterSpacing = -2;
            label.fontSizeMin = 15;
            return label;
        }

        private string ArenaName(int index) => index + 1 == _arenaSeason.localPlace
            ? ResolvePlayerName(AppServices.SaveService.Current) : _arenaSeason.players[index].name;

        private void ArenaBenefit(RectTransform strip, float x, string icon, string key, float textWidth)
        {
            ArenaPicture(strip, key + " Icon", ArenaArt + icon, x, 12, 65, 62, true);
            ArenaInk(strip, key, T(key), x + 79, 0, textWidth, 86, 31).color = Color.white;
        }

        private RectTransform ArenaBox(Transform parent, string name, float x, float y, float w, float h)
            => CreateRect(name, parent, ArenaTopLeft, ArenaTopLeft, ArenaTopLeft, new Vector2(w, h), new Vector2(x, -y));

        private RectTransform ArenaPicture(Transform parent, string name, string art, float x, float y, float w, float h, bool aspect = false)
            => CreateImage(name, parent, ArenaTopLeft, ArenaTopLeft, ArenaTopLeft, new Vector2(w,h), new Vector2(x,-y), art, aspect, null);

        private TMP_Text ArenaText(Transform parent, string name, string value, float x, float y, float w, float h,
            int size, bool gold = false, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, bool pearl = false)
        {
            var rect = ArenaBox(parent, name, x, y, w, h);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            SciFiTextStyle.Apply(label, GameTextRole.Button, size, alignment);
            label.color = pearl ? SatinMenuStyle.Ink : gold ? SciFiTextStyle.GoldText : Color.white;
            label.enableAutoSizing = true;
            label.fontSizeMin = Mathf.Max(14, size * .68f);
            label.fontSizeMax = size;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.richText = false;
            label.text = value;
            label.raycastTarget = false;
            return label;
        }

        private RectTransform ArenaButton(Transform parent, string name, string caption, float x, float y, float w, float h,
            Action action, string icon = null, string art = GlassUiStyle.Button, bool pearl = false)
        {
            var rect = ArenaPicture(parent, name, art, x, y, w, h);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => action());
            if (icon != null) ArenaPicture(rect, "Icon", icon, 23, 8, 80, h - 16, true);
            float inset = icon == null ? 18 : 92;
            ArenaText(rect, "Title", caption, inset, 0, w - inset - (icon == null ? 18 : 44), h,
                icon == null ? 37 : 30, true, TextAlignmentOptions.Center, pearl);
            return rect;
        }

        private void ArenaMedal(Transform parent, int place, float x, float y, float w, float h)
            => ArenaPicture(parent, "Medal " + place, ArenaArt + "sector_medal_" + place, x, y, w, h, true);

        private void ArenaRule(Transform parent, float x, float y, float width)
        {
            var line = ArenaBox(parent, "Divider", x, y, width, 2).gameObject.AddComponent<Image>();
            line.color = new Color(.35f, .75f, .97f, .36f);
            line.raycastTarget = false;
        }

        private RectTransform CreateLobbyInfoRow(Transform parent, string name, string icon, float y,
            string title, string value)
        {
            var card = CreateLobbyImage(parent, name, GlassUiStyle.Button, new Vector2(0f, y), LobbyInfoRowSize);
            CreateLobbyImage(card, "Icon", icon, new Vector2(-199f, 0f), new Vector2(80f, 61f), keepAspect: true);
            CreateLobbyLabel(card, "Title", title, new Vector2(42f, 16f), new Vector2(330f, 31f), 27,
                GameTextRole.Button, gold: true).enableAutoSizing = true;
            CreateLobbyLabel(card, "Value", value, new Vector2(42f, -16f), new Vector2(330f, 31f), 22,
                GameTextRole.Body).enableAutoSizing = true;
            return card;
        }

        private void CreateLobbyIllustration(Transform parent, string name, string resource, Vector2 position, Vector2 size)
        {
            var bounds = CreateRect(name, parent, CenterAnchor, CenterAnchor, CenterAnchor, size, position);
            var edge = bounds.gameObject.AddComponent<RectMask2D>();
            edge.softness = new Vector2Int(18, 18);
            CreateImage(name + " Art", bounds, Vector2.zero, Vector2.one, CenterAnchor,
                new Vector2(size.x * .07f, size.y * .11f), Vector2.zero, resource, false, Color.white);
        }

        private RectTransform CreateLobbyImage(Transform parent, string name, string resource, Vector2 position,
            Vector2 size, bool keepAspect = false)
        {
            return CreateImage(name, parent, CenterAnchor, CenterAnchor, CenterAnchor, size, position,
                resource, keepAspect, Color.white);
        }

        private TMP_Text CreateLobbyLabel(Transform parent, string name, string label, Vector2 position,
            Vector2 size, int fontSize, GameTextRole role, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft,
            bool gold = false)
        {
            var text = CreateLabel(name, parent, CenterAnchor, CenterAnchor, fontSize, alignment, label, role);
            text.rectTransform.anchoredPosition = position;
            text.rectTransform.sizeDelta = size;
            text.textWrappingMode = role == GameTextRole.Body ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            if (gold)
            {
                text.color = SciFiTextStyle.GoldText;
            }
            return text;
        }
    }
}
