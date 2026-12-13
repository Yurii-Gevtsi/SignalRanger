using System;
using Game.Core.Localization;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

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
        private RectTransform _arenaPage;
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
            _arenaPage = CreateRect("Arena Sector", parent, CenterAnchor, CenterAnchor, CenterAnchor, ArenaPageSize, Vector2.zero);
            ArenaPicture(_arenaPage, "Arena Preview Art", ArenaArt + "sector_table", 0, -79, 1846, 852);
            ArenaBenefit(85, "sector_duel", "arenaSector.duel", 243);
            ArenaBenefit(435, "arena_rating_graph", "arenaLobby.ratingTitle", 183);
            ArenaBenefit(741, "arena_token", "portalLobby.tokens", 168);

            var panel = ArenaPicture(_arenaPage, "Arena Action Panel", SectorViewArt + "sector-details-panel", 1207, 6, 603, 708);
            ArenaPicture(panel, "Calendar", ArenaArt + "arena_calendar", 38, 24, 84, 72, true);
            var culture = System.Globalization.CultureInfo.GetCultureInfo(AppServices.Localization.LanguageCode);
            ArenaText(panel, "Arena Season", string.Format(T("arenaSector.season"), _arenaSeason.season.ToString("00")),
                147, 16, 405, 43, 36, true);
            var starts = _arenaSeason.StartDate;
            var ends = _arenaSeason.EndDate;
            ArenaText(panel, "Season Dates", starts.ToString("d", culture) + " – " + ends.ToString("d", culture),
                147, 62, 410, 34, 26);
            var days = Math.Max(0, (ends - DateTime.UtcNow.Date).Days);
            ArenaText(panel, "Season Remaining", string.Format(T("arenaSector.remaining"), days), 147, 99, 400, 31, 25);
            var leaders = ArenaPicture(panel, "Arena Leaders", ArenaArt + "sector_leaders", 20, 139, 564, 402);
            ArenaText(leaders, "Title", T("arenaSector.leaders"), 32, 12, 480, 46, 34, true);
            for (int i = 0; i < Mathf.Min(3, _arenaSeason.players.Length); i++)
            {
                float y = 66 + 76 * i;
                ArenaRule(leaders, 35, y - 3, 494);
                ArenaMedal(leaders, i + 1, 35, y + 5, 75, 60);
                var player = _arenaSeason.players[i];
                ArenaText(leaders, "Player", ArenaName(i), 138, y, 235, 70, 33);
                ArenaText(leaders, "Points", player.points.ToString(), 380, y, 145, 70, 32, true, TextAlignmentOptions.MidlineRight);
            }
            var open = ArenaButton(leaders, "Arena Standings Open", T("arenaSector.rankingRewards"), 16, 306, 530, 84,
                () => { ArenaDetailsRequested?.Invoke(ArenaLobbySection.Rating); ShowArenaStandings(); }, icon: ArenaArt + "arena_rewards");
            ArenaPicture(open, "Chevron", ArenaArt + "arena_chevron", 477, 26, 22, 33, true);
            ArenaButton(panel, "Find Arena Match", T("bossLobby.startBattle"), 30, 555, 540, 125, OpenDuel,
                art: SectorViewArt + "start-plate");
        }

        private string ArenaName(int index) => index + 1 == _arenaSeason.localPlace
            ? ResolvePlayerName(AppServices.SaveService.Current) : _arenaSeason.players[index].name;

        private void ArenaBenefit(float x, string icon, string key, float textWidth)
        {
            ArenaPicture(_arenaPage, key + " Icon", ArenaArt + icon, x, 640, 69, 66, true);
            ArenaText(_arenaPage, key, T(key), x + 78, 641, textWidth, 64, 33, true);
        }

        private RectTransform ArenaBox(Transform parent, string name, float x, float y, float w, float h)
            => CreateRect(name, parent, ArenaTopLeft, ArenaTopLeft, ArenaTopLeft, new Vector2(w, h), new Vector2(x, -y));

        private RectTransform ArenaPicture(Transform parent, string name, string art, float x, float y, float w, float h, bool aspect = false)
            => CreateImage(name, parent, ArenaTopLeft, ArenaTopLeft, ArenaTopLeft, new Vector2(w,h), new Vector2(x,-y), art, aspect, null);

        private TMP_Text ArenaText(Transform parent, string name, string value, float x, float y, float w, float h,
            int size, bool gold = false, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var rect = ArenaBox(parent, name, x, y, w, h);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            SciFiTextStyle.Apply(label, GameTextRole.Button, size, alignment);
            label.color = gold ? SciFiTextStyle.GoldText : Color.white;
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
            Action action, string icon = null, string art = GlassUiStyle.Button)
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
                icon == null ? 37 : 30, true, TextAlignmentOptions.Center);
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
