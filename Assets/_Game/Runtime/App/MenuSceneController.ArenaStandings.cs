using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Core.Localization;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    // Local display data for the static sector. Viewing a tier never grants its reward.
    [Serializable]
    internal sealed class ArenaSeasonSnapshot
    {
        [Serializable] public sealed class Player { public string name; public int points; }
        [Serializable] public sealed class Tier { public int first, last, coins, crystals; public string art; }
        public int season, localPlace;
        public string opens, closes;
        public Player[] players;
        public Tier[] tiers;
        public DateTime StartDate => DateTime.ParseExact(opens, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        public DateTime EndDate => DateTime.ParseExact(closes, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    public sealed partial class MenuSceneController
    {
        // Dimensions in the approved 1846 × 852 layout.
        private const float StandingsWidth = 1040;
        private const float StandingsViewport = 492;
        private const float PlayerHeight = 64;
        private const float TierHeight = 87;
        private const float RowGap = 6;

        private sealed class StandingCard
        {
            public RectTransform Root;
            public Image Surface, Medal, Prize, Coins, Crystals;
            public TMP_Text Place, Name, Points, CoinCount, CrystalCount;
            public int Index = -1;
        }

        private readonly struct StandingLine
        {
            public readonly int Place, Tier;
            public readonly float Top, Height;
            public bool IsBanner => Place == 0;
            public StandingLine(int place, int tier, float top, float height)
            {
                Place = place;
                Tier = tier;
                Top = top;
                Height = height;
            }
        }

        private void ShowArenaStandings()
        {
            if (_arenaStandings != null) return;
            _arenaStandings = ArenaBox(_arenaPage, "Arena Standings", 0, 0, ArenaPageSize.x, ArenaPageSize.y);
            if (!_campaignHeader.TryGetComponent<CanvasGroup>(out var headerInput))
                headerInput = _campaignHeader.gameObject.AddComponent<CanvasGroup>();
            headerInput.interactable = headerInput.blocksRaycasts = false;

            var scrim = ArenaBox(_arenaStandings, "Dismiss Standings", -5000, -5000, 10000, 10000);
            var shade = scrim.gameObject.AddComponent<Image>();
            shade.color = new Color(.01f,.025f,.06f,.22f);
            BindStandingsAction(shade, CloseArenaStandings);

            var panel = ArenaPicture(_arenaStandings, "Arena Ranking Panel", ArenaArt + "silver-standings-panel", 60, 20, 1109, 717);
            panel.GetComponent<Image>().raycastTarget = true;
            ArenaPicture(panel, "Standings Crest", ArenaArt + "arena_cup", 87, 12, 85, 62, true);
            ArenaText(panel, "Standings Title", T("arenaSector.rankingRewards"), 194, 8, 744, 65, 41, pearl: true);
            CompactDialogStyle.AddClose(panel, "Close Standings", CloseArenaStandings, size: 64f, topInset: 11f);
            ArenaText(panel, "Place Heading", T("arenaSector.place"), 26, 74, 177, 47, 26,
                alignment: TextAlignmentOptions.Center, pearl: true);
            ArenaText(panel, "Player Heading", T("profile.player"), 268, 74, 252, 47, 26, pearl: true);
            ArenaText(panel, "Points Heading", T("arenaSector.points"), 555, 74, 155, 47, 26,
                alignment: TextAlignmentOptions.Center, pearl: true);
            ArenaText(panel, "Reward Heading", T("chipReward.title"), 758, 74, 252, 47, 26,
                alignment: TextAlignmentOptions.Center, pearl: true);
            ArenaRule(panel, 30, 120, 1034);

            var viewport = ArenaBox(panel, "Standings Viewport", 26, 129, StandingsWidth, StandingsViewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            _arenaScroll = scroll;
            scroll.horizontal = false;
            scroll.scrollSensitivity = 52;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.viewport = viewport;

            var lines = new List<StandingLine>(_arenaSeason.players.Length + _arenaSeason.tiers.Length);
            float extent = 0;
            int mine = -1, tierIndex = 0;
            void Append(int place, float height)
            {
                lines.Add(new StandingLine(place, tierIndex, extent, height));
                extent += height;
            }
            for (int place = 1; place <= _arenaSeason.players.Length; place++)
            {
                while (tierIndex + 1 < _arenaSeason.tiers.Length && place > _arenaSeason.tiers[tierIndex].last)
                    tierIndex++;
                var tier = _arenaSeason.tiers[tierIndex];
                if (place == tier.first && tier.last > tier.first) Append(0, TierHeight);
                if (place == _arenaSeason.localPlace) mine = lines.Count;
                Append(place, place == 1 ? 101 : place <= 3 ? 87 : PlayerHeight);
            }
            // At the end of a long tier, align the first visible player below the pinned band.
            if (lines.Count > 0 && _arenaSeason.tiers[tierIndex].last - _arenaSeason.tiers[tierIndex].first >= Mathf.CeilToInt(StandingsViewport / PlayerHeight))
                extent += (StandingsViewport - TierHeight) % PlayerHeight;
            var content = ArenaBox(viewport, "Standings Content", 0, 0, StandingsWidth, extent);
            scroll.content = content;
            var track = ArenaBox(panel, "Arena Scrollbar", 1080, 117, 13, 496);
            var rail = track.gameObject.AddComponent<Image>();
            rail.sprite = SatinMenuStyle.Pill;
            rail.color = new Color(.54f,.59f,.74f);
            var handle = CreateRect("Handle", track, Vector2.zero, Vector2.one, CenterAnchor, Vector2.zero, Vector2.zero);
            var thumb = handle.gameObject.AddComponent<Image>();
            thumb.color = new Color(.2f,.86f,1f);
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle;
            bar.targetGraphic = thumb;
            bar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = bar;

            var pool = new StandingCard[Mathf.CeilToInt(StandingsViewport / PlayerHeight) + 1];
            for (int i = 0; i < pool.Length; i++) pool[i] = CreateStandingCard(content);
            var pinned = CreateStandingCard(viewport);
            pinned.Root.name = "Pinned Reward Tier";
            void Render()
            {
                if (lines.Count == 0) { pinned.Root.gameObject.SetActive(false); return; }
                float offset = Mathf.Max(0,content.anchoredPosition.y);
                int first = FirstStandingAt(lines, offset);
                for (int i = 0; i < pool.Length; i++)
                {
                    int index = first + i;
                    var card = pool[i];
                    if (card.Index == index) continue;
                    card.Index = index;
                    card.Root.gameObject.SetActive(index < lines.Count);
                    if (index >= lines.Count) continue;
                    var line = lines[index];
                    card.Root.anchoredPosition = Vector2.down * line.Top;
                    BindStandingCard(card, line);
                }
                var current = lines[first];
                var tier = _arenaSeason.tiers[current.Tier];
                bool pin = tier.last > tier.first && (!current.IsBanner || offset > current.Top);
                pinned.Root.gameObject.SetActive(pin);
                if (!pin) return;
                if (pinned.Index != current.Tier)
                {
                    pinned.Index = current.Tier;
                    BindStandingCard(pinned, new StandingLine(0, current.Tier, 0, TierHeight));
                }
                // The next reward band pushes the pinned one off the top edge.
                float push = 0;
                for (int i = first + 1; i < lines.Count && lines[i].Top < offset + TierHeight; i++)
                    if (lines[i].IsBanner) push = offset + TierHeight - lines[i].Top;
                pinned.Root.anchoredPosition = Vector2.up * push;
            }
            Render();
            scroll.onValueChanged.AddListener(_ => Render());
            if (mine < 0) return;

            var footer = ArenaPicture(panel, "Arena My Place", GlassUiStyle.PearlCatalogArt + "tab-selected", 21, 626, 1062, 76);
            var footerImage = footer.GetComponent<Image>();
            footerImage.sprite = GlassUiStyle.Sprite(GlassUiStyle.PearlCatalogArt + "tab-selected", GlassUiStyle.PearlTabBorder);
            footerImage.type = Image.Type.Sliced;
            BindStandingsAction(footer.GetComponent<Image>(), () =>
            {
                scroll.StopMovement();
                float target = lines[mine].Top - (StandingsViewport + TierHeight - lines[mine].Height) * .5f;
                scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01(target / Mathf.Max(1, extent - StandingsViewport));
                Render();
            });
            ArenaText(footer, "Title", T("arenaSector.myPlace"), 24, 0, 238, 75, 31, alignment: TextAlignmentOptions.Center, pearl: true);
            ArenaText(footer, "My Place", _arenaSeason.localPlace.ToString(), 281, 0, 158, 75, 33, alignment: TextAlignmentOptions.Center, pearl: true);
            ArenaText(footer, "My Name", T("arenaSector.you"), 452, 0, 235, 75, 30, alignment: TextAlignmentOptions.Center, pearl: true);
            ArenaText(footer, "My Points", T("arenaSector.points") + "  " + _arenaSeason.players[_arenaSeason.localPlace-1].points,
                701, 0, 271, 75, 31, alignment: TextAlignmentOptions.Center, pearl: true);
        }

        private static void BindStandingsAction(Image target, UnityEngine.Events.UnityAction action)
        {
            target.raycastTarget = true;
            var button = target.gameObject.AddComponent<Button>();
            button.targetGraphic = target;
            button.onClick.AddListener(action);
        }

        private static int FirstStandingAt(List<StandingLine> lines, float offset)
        {
            int low = 0, high = lines.Count - 1;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (lines[middle].Top <= offset) low = middle;
                else high = middle - 1;
            }
            return low;
        }

        private StandingCard CreateStandingCard(Transform parent)
        {
            var root = ArenaBox(parent, "Standing Row", 0, 0, StandingsWidth, PlayerHeight);
            var surface = root.gameObject.AddComponent<Image>();
            surface.raycastTarget = false;
            surface.sprite = SatinMenuStyle.Pill;
            surface.type = Image.Type.Sliced;
            Image Icon(string name, float x, float w)
            {
                var image = ArenaBox(root, name, x, 0, w, 54).gameObject.AddComponent<Image>();
                image.raycastTarget = false;
                image.preserveAspect = true;
                return image;
            }
            var card = new StandingCard
            {
                Root = root, Surface = surface, Medal = Icon("Place Medal", 37, 102), Prize = Icon("Tier Prize", 739, 246),
                Coins = Icon("Coins", 661, 64), Crystals = Icon("Crystals", 854, 64),
                Place = ArenaText(root, "Place", "", 23, 0, 135, 60, 33, alignment: TextAlignmentOptions.Center, pearl: true),
                Name = ArenaText(root, "Player", "", 242, 0, 309, 60, 32, pearl: true),
                Points = ArenaText(root, "Points", "", 529, 0, 168, 60, 33, alignment: TextAlignmentOptions.Center, pearl: true),
                CoinCount = ArenaText(root, "Coins Amount", "", 741, 0, 109, 60, 32, pearl: true),
                CrystalCount = ArenaText(root, "Crystals Amount", "", 927, 0, 100, 60, 32, pearl: true)
            };
            card.Coins.sprite = LoadSprite("UI/Shop/coin");
            card.Crystals.sprite = LoadSprite("UI/Shop/vip_coin");
            return card;
        }

        private void BindStandingCard(StandingCard card, StandingLine line)
        {
            bool heading = line.IsBanner, podium = line.Place >= 1 && line.Place <= 3;
            bool own = !heading && line.Place == _arenaSeason.localPlace;
            var tier = _arenaSeason.tiers[line.Tier];
            float height = line.Height - RowGap;
            card.Root.sizeDelta = new Vector2(StandingsWidth, height);
            card.Surface.color = heading ? new Color32(165, 233, 212, 255)
                : own || line.Place == 1 ? new Color32(255, 226, 163, 255) : Color.white;
            foreach (RectTransform child in card.Root)
                child.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            card.Medal.enabled = podium;
            if (podium) card.Medal.sprite = LoadSprite(ArenaArt + "sector_medal_" + line.Place);
            card.Place.text = heading || podium ? "" : line.Place.ToString();
            bool bundle = heading && !string.IsNullOrEmpty(tier.art);
            card.Name.rectTransform.anchoredPosition = new Vector2(heading ? (bundle ? 250 : 89) : 242, 0);
            card.Name.rectTransform.sizeDelta = new Vector2(heading ? 468 : 300, height);
            card.Name.alignment = bundle ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
            card.Name.text = heading ? string.Format(T("arenaSector.range"), tier.first, tier.last) :
                own ? T("arenaSector.you") : ArenaName(line.Place - 1);
            card.Points.text = heading ? "" : _arenaSeason.players[line.Place - 1].points.ToString();
            card.Prize.enabled = (podium || bundle) && !string.IsNullOrEmpty(tier.art);
            if (card.Prize.enabled) card.Prize.sprite = LoadSprite(ArenaArt + tier.art);
            card.Coins.enabled = heading && tier.coins > 0;
            card.Crystals.enabled = heading && tier.crystals > 0;
            card.CoinCount.text = card.Coins.enabled ? tier.coins.ToString() : "";
            card.CrystalCount.text = card.Crystals.enabled ? tier.crystals.ToString() : "";
        }

        private void CloseArenaStandings()
        {
            if (_arenaStandings == null) return;
            var input = _campaignHeader.GetComponent<CanvasGroup>();
            input.interactable = input.blocksRaycasts = true;
            _arenaStandings.gameObject.SetActive(false);
            Destroy(_arenaStandings.gameObject);
            _arenaStandings = null;
            _arenaScroll = null;
        }
    }
}
