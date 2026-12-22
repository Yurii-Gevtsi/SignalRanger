using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Core.Localization;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Finish = Game.App.StarAtlasPlaque.Finish;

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
        private const float StandingsViewport = 504;
        private const float PlayerHeight = 63;
        private const float TierHeight = 63;
        private static readonly Vector2 RankingSize = new(1108, 758);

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

        private void ShowArenaStandings(bool jumpToPlayer = false)
        {
            if (_arenaStandings != null) return;
            _arenaStandings = CreateRect("Arena Standings", _campaignCardOverlay.transform, CenterAnchor,
                CenterAnchor, CenterAnchor, RankingSize, Vector2.zero);
            FitAtlasToSafeArea();
            var scrim = ArenaBox(_arenaStandings, "Dismiss Standings", -5000, -5000, 10000, 10000);
            var shade = scrim.gameObject.AddComponent<Image>();
            shade.color = new Color(.01f, .045f, .14f, .91f);
            BindStandingsAction(shade, CloseArenaStandings);

            var panel = ArenaPicture(_arenaStandings, "Arena Ranking Panel", SatinMenuStyle.LargePanel, 0, 0,
                RankingSize.x, RankingSize.y);
            ApplyCampaignPearl(panel);
            panel.GetComponent<Image>().raycastTarget = true;
            ArenaPicture(panel, "Standings Crest", ArenaArt + "arena_cup", 45, 18, 81, 60, true);
            ArenaInk(panel, "Standings Title", T("arenaSector.rankingRewards"), 145, 10, 620, 70, 41);
            ArenaInk(panel, "Standings Season", ArenaSeasonTitle(), 772, 13, 234, 65, 28, TextAlignmentOptions.MidlineRight);
            CompactDialogStyle.AddClose(panel, "Close Standings", CloseArenaStandings, size: 62f, topInset: 16f);

            ArenaInset(panel, "Standings Table", 22, 91, 1064, 565);
            ArenaInk(panel, "Place Heading", T("arenaSector.place"), 35, 93, 176, 53, 26, TextAlignmentOptions.Center);
            ArenaInk(panel, "Player Heading", T("profile.player"), 258, 93, 305, 53, 26);
            ArenaInk(panel, "Points Heading", T("arenaSector.points"), 544, 93, 168, 53, 26, TextAlignmentOptions.MidlineRight);
            ArenaInk(panel, "Reward Heading", T("chipReward.title"), 770, 93, 252, 53, 26, TextAlignmentOptions.Center);
            ArenaRule(panel, 34, 146, StandingsWidth);

            var viewport = ArenaBox(panel, "Standings Viewport", 34, 148, StandingsWidth, StandingsViewport);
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
                Append(place, place <= 3 ? 84 : PlayerHeight);
            }
            var content = ArenaBox(viewport, "Standings Content", 0, 0, StandingsWidth, extent);
            scroll.content = content;
            var track = ArenaBox(panel, "Arena Scrollbar", 1075, 150, 7, StandingsViewport - 18);
            var rail = track.gameObject.AddComponent<Image>();
            rail.sprite = SatinMenuStyle.Pill;
            rail.color = new Color32(170, 197, 227, 120);
            var handle = CreateRect("Handle", track, Vector2.zero, Vector2.one, CenterAnchor, Vector2.zero, Vector2.zero);
            var thumb = handle.gameObject.AddComponent<Image>();
            thumb.color = new Color32(68, 159, 211, 220);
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

            void JumpToPlayer()
            {
                scroll.StopMovement();
                float target = lines[mine].Top - (StandingsViewport + TierHeight - lines[mine].Height) * .5f;
                scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01(target / Mathf.Max(1, extent - StandingsViewport));
                Render();
            }

            var footer = CampaignCapsule("Arena My Place", panel, -320, 1060, 74, Finish.Amber, true, JumpToPlayer);
            ArenaRankLabels(footer, true);
            var arrow = AtlasIcon("Jump", footer, ArenaArt + "arena_chevron", 28, new Vector2(470, 0));
            arrow.color = SatinMenuStyle.Ink;
            arrow.rectTransform.localEulerAngles = Vector3.back * 90;
            if (jumpToPlayer) JumpToPlayer();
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
            ArenaRule(root, 1, 0, StandingsWidth - 2);
            Image Icon(string name, float x, float w)
            {
                var image = ArenaBox(root, name, x, 0, w, 54).gameObject.AddComponent<Image>();
                image.raycastTarget = false;
                image.preserveAspect = true;
                return image;
            }
            var card = new StandingCard
            {
                Root = root, Surface = surface, Medal = Icon("Place Medal", 49, 78), Prize = Icon("Tier Prize", 769, 188),
                Coins = Icon("Coins", 800, 34), Crystals = Icon("Crystals", 917, 34),
                Place = ArenaInk(root, "Place", "", 21, 0, 135, 60, 31, TextAlignmentOptions.Center),
                Name = ArenaInk(root, "Player", "", 224, 0, 309, 60, 31),
                Points = ArenaInk(root, "Points", "", 510, 0, 168, 60, 31, TextAlignmentOptions.MidlineRight),
                CoinCount = ArenaInk(root, "Coins Amount", "", 843, 0, 71, 60, 28),
                CrystalCount = ArenaInk(root, "Crystals Amount", "", 962, 0, 71, 60, 28)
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
            float height = line.Height;
            card.Root.sizeDelta = new Vector2(StandingsWidth, height);
            card.Surface.enabled = heading || own;
            card.Surface.sprite = own ? SatinMenuStyle.Pill : null;
            card.Surface.type = own ? Image.Type.Sliced : Image.Type.Simple;
            card.Surface.color = heading ? new Color32(181, 233, 253, 255) : new Color32(255, 226, 163, 255);
            void FitText(TMP_Text label)
            {
                label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                label.fontSizeMax = podium ? 34 : 30;
            }
            FitText(card.Place);
            FitText(card.Name);
            FitText(card.Points);
            FitText(card.CoinCount);
            FitText(card.CrystalCount);
            void CenterIcon(Image icon, float size)
            {
                icon.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size);
                icon.rectTransform.anchoredPosition = new Vector2(icon.rectTransform.anchoredPosition.x, (size - height) * .5f);
            }
            CenterIcon(card.Prize, podium ? 71 : 52);
            CenterIcon(card.Medal, 56);
            CenterIcon(card.Coins, 34);
            CenterIcon(card.Crystals, 34);
            card.Medal.enabled = podium;
            if (podium) card.Medal.sprite = LoadSprite(ArenaArt + "sector_medal_" + line.Place);
            card.Place.text = heading || podium ? "" : line.Place.ToString();
            bool bundle = heading && !string.IsNullOrEmpty(tier.art);
            card.Name.rectTransform.anchoredPosition = new Vector2(heading ? 45 : 224, 0);
            card.Name.rectTransform.sizeDelta = new Vector2(heading ? 468 : 300, height);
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
            _arenaStandings.gameObject.SetActive(false);
            Destroy(_arenaStandings.gameObject);
            _arenaStandings = null;
            _arenaScroll = null;
        }
    }
}
