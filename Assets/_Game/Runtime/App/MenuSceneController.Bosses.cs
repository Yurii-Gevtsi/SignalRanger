using System;
using Game.Core;
using Game.Data.Progression;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    public sealed partial class MenuSceneController
    {
        private const string BossArt = "UI/Generated/Bosses/";
        private const string BossTableArt = BossArt + "SteelTable/";
        private const int BossSlotsPerPage = 5;
        private const string BossTerritoryArt = BossArt + "Territories/";

        private sealed class LobbyBoss
        {
            public readonly string Sphere;
            public readonly string Id;
            public readonly string NameKey;
            public readonly Action PrepareBattle;
            public readonly string LaunchName;
            public readonly string TextPrefix;
            public readonly string PreviewRig;
            public readonly bool HasTerritory;
            private readonly int _minimum;
            private readonly string _levelKey;
            public int RequiredLevel
            {
                get
                {
                    var level = AppServices.RemoteConfig?.GetInt(_levelKey, _minimum) ?? _minimum;
                    return level > 0 && level <= CommanderProgressionTable.MaxLevel ? level : _minimum;
                }
            }

            public LobbyBoss(string sphere, int minimum, Action prepareBattle = null,
                string sphereArt = null, string previewRig = null, bool territory = false)
            {
                Id = sphere;
                _minimum = minimum;
                _levelKey = sphere == "hunter" ? "bosses_unlock_level" : $"boss_{sphere}_unlock_level";
                PreviewRig = previewRig;
                HasTerritory = territory;
                Sphere = BossTableArt + "spheres/" + (sphereArt ?? sphere);
                NameKey = "bossLobby." + (sphere == "salvager" ? "salvage" : sphere);
                TextPrefix = !territory && prepareBattle != null ? "bossLobby.droid" : NameKey;
                PrepareBattle = prepareBattle;
                LaunchName = prepareBattle == null ? "Boss Battle Unavailable"
                    : $"Start {char.ToUpperInvariant(sphere[0])}{sphere.Substring(1)} Battle";
            }
        }

        private static LobbyBoss DroidBoss(string id, int model, int minimum)
        {
            var nameKey = "bossLobby." + id;
            var suffix = model.ToString("00");
            var rig = model == 5 ? "UI/Generated/Droids/droid_05_preview" :
                "Visuals/Characters/DroidRig" + (model == 1 ? string.Empty : suffix);
            return new LobbyBoss(id, minimum, () => AppServices.Session.SelectDroidBoss(rig, nameKey, id));
        }

        private static readonly LobbyBoss[] BossRoster =
        {
            new("hunter", 6, () => AppServices.Session.SelectHunterBoss(), previewRig: "hunter", territory: true),
            new("salvager", 8, () => AppServices.Session.SelectSalvageBoss(), territory: true),
            new("miner", 12, () => AppServices.Session.SelectQuarryMinerBoss(), sphereArt: "quarry_miner",
                previewRig: "quarry_miner", territory: true),
            DroidBoss("echo", 2, 15), DroidBoss("relay", 3, 20),
            new("tugs", 22), new("twins", 25), DroidBoss("guard", 4, 30),
            DroidBoss("barrage", 5, 36), new("core", 42)
        };

        private readonly struct BossAccess
        {
            public readonly int Level;
            public readonly string Previous;
            public readonly bool LevelMet, PreviousMet, Ready, Defeated;
            public bool CanLaunch => Ready && (AppServices.IsAdminModeEnabled || LevelMet && PreviousMet);

            public BossAccess(int index)
            {
                var boss = BossRoster[index];
                var cleared = AppServices.SaveService.Current.campaign.defeatedBossIds;
                Ready = boss.PrepareBattle != null;
                Level = boss.RequiredLevel;
                LevelMet = MenuPlayerLevelPanel.CurrentLevel >= Level;
                Defeated = cleared.Contains(boss.Id);
                // The next playable encounter cannot require an unreleased fight.
                int prior = index - 1;
                while (prior >= 0 && BossRoster[prior].PrepareBattle == null) prior--;
                Previous = prior >= 0 ? BossRoster[prior].Id : null;
                PreviousMet = Previous == null || cleared.Contains(Previous);
            }
        }

        private int _selectedBoss;
        private static int CurrentAtlasBossIndex()
        {
            var defeated = AppServices.SaveService.Current.campaign.defeatedBossIds;
            int lastPlayable = 0;
            for (int i = 0; i < BossRoster.Length; i++)
            {
                if (BossRoster[i].PrepareBattle == null) continue;
                lastPlayable = i;
                if (!defeated.Contains(BossRoster[i].Id)) return i;
            }
            return lastPlayable;
        }
        private RectTransform _bossPanel;
        private RectTransform _bossSelection;
        private readonly Image[] _bossChoices = new Image[BossSlotsPerPage];
        private Image _bossTerritory;
        private RectTransform _bossStage;
        private RectTransform _bossActor;
        private Button _startBossBattle;
        private static int BossPageCount => (BossRoster.Length + BossSlotsPerPage - 1) / BossSlotsPerPage;

        private void BuildBossModeContent(Transform parent)
        {
            var sector = CreateRect("Boss Sector", parent, CenterAnchor, CenterAnchor, CenterAnchor,
                ArenaPageSize, Vector2.zero);
            if (_bossTerritory == null || _bossTerritory.transform.parent != _campaignCardOverlay.transform)
            {
                var scenery = CreateImage("Bosses Map", _campaignCardOverlay.transform,
                    Vector2.zero, Vector2.one, CenterAnchor, Vector2.zero, Vector2.zero,
                    "UI/Generated/Campaign/campaign_sector_02_background", false, null);
                scenery.SetAsFirstSibling();
                scenery.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                _bossTerritory = scenery.GetComponent<Image>();
            }
            _bossStage = ArenaBox(sector, "Boss Stage", 0, 0, 1210, 752);

            int page = _selectedBoss / BossSlotsPerPage;
            int first = page * BossSlotsPerPage;
            int count = Mathf.Min(BossSlotsPerPage, BossRoster.Length - first);
            for (int slot = 0; slot < count; slot++)
            {
                int index = first + slot;
                var choice = ArenaButton(sector, $"Boss Slot {slot + 1}", string.Empty, 59 + slot * 223, 493, 203, 169,
                    () => SelectBoss(index), art: BossRoster[index].Sphere);
                _bossChoices[slot] = choice.GetComponent<Image>();
                _bossChoices[slot].preserveAspect = true;
                var badge = AtlasDisc(choice, "Boss Status", 52f, 0f, StarAtlasPlaque.Finish.Navy);
                badge.anchoredPosition = new Vector2(72,-50);
                AtlasIcon("Status Icon", badge, AtlasLock, 36);
            }
            _bossSelection = ArenaBox(sector, "Boss Selection", 0, 455, 216, 219);
            _bossSelection.gameObject.AddComponent<BossSelectionMark>().raycastTarget = false;
            _bossPanel = ArenaPicture(sector, "Boss Details Panel", SatinMenuStyle.LargePanel, 1196, 19, 604, 682);
            BossMapGlass.Bind(_bossPanel.GetComponent<Image>(), _bossTerritory);

            var pager = ArenaBox(sector, "Boss Pager", 476, 674, 236, 50);
            var plate = pager.gameObject.AddComponent<StarAtlasPlaque>();
            plate.Surface = StarAtlasPlaque.Finish.Navy;
            plate.raycastTarget = false;
            AddBossPageArrow(sector, -1, 467);
            AddBossPageArrow(sector, 1, 655);
            ArenaText(sector, "Boss Pagination", $"{page + 1}/{BossPageCount}", 535, 667, 110, 58,
                32, false, TextAlignmentOptions.Center);
            SelectBoss(_selectedBoss);
        }

        private void AddBossPageArrow(RectTransform sector, int step, float x)
        {
            var button = ArenaButton(sector, step < 0 ? "Boss Page Left" : "Boss Page Right", string.Empty,
                x, 667, 62, 62, () => TurnBossPage(step), art: GlassUiStyle.PearlCatalogArt + "pearl-button");
            var arrow = CreateLobbyImage(button, "Arrow", GlassUiStyle.PearlCatalogArt + "straight",
                Vector2.zero, new Vector2(39, 39), true);
            if (step < 0) arrow.localEulerAngles = new Vector3(0, 180, 0);
        }

        private void TurnBossPage(int step)
        {
            int next = (_selectedBoss / BossSlotsPerPage + step + BossPageCount) % BossPageCount;
            _selectedBoss = next * BossSlotsPerPage;
            SelectCampaignMode(CampaignModeTab.Bosses);
        }

        private void SelectBoss(int index)
        {
            _selectedBoss = index;
            var boss = BossRoster[index];
            RefreshBossBadges();
            _bossSelection.anchoredPosition = new Vector2(52 + index % BossSlotsPerPage * 223, -455);
            BuildBossDetails(index, new BossAccess(index));

            if (_bossActor != null)
            {
                _bossActor.gameObject.SetActive(false);
                Destroy(_bossActor.gameObject);
            }

            var territory = boss.HasTerritory ? LoadSprite(BossTerritoryArt + boss.Id) : null;
            _bossTerritory.sprite = territory != null ? territory : LoadSprite("UI/Generated/Campaign/campaign_sector_02_background");
            var terrainSize = _bossTerritory.sprite.rect.size;
            _bossTerritory.GetComponent<AspectRatioFitter>().aspectRatio = terrainSize.x / terrainSize.y;
            if (boss.PreviewRig != null)
            {
                _bossActor = ArenaBox(_bossStage, "Boss Fighter", 646, 456, 0, 0);
                var preview = _bossActor.gameObject.AddComponent<PortalFighterPreview>();
                preview.SizeScale = 1.28f;
                preview.BuildRig(_bossStage, () => RoundFighterRig.Create(_bossActor, boss.PreviewRig, 385f));
            }
            else if (territory != null)
            {
                _bossActor = ArenaPicture(_bossStage, "Boss Fighter", "Visuals/Characters/Salvage/Walk/salvage_walk_00",
                    238, 153, 805, 337, true);
                _bossActor.gameObject.AddComponent<BossPortraitIdle>();
            }
            else
            {
                _bossActor = ArenaPicture(_bossStage, "Boss Sphere Preview", boss.Sphere, 332, 26, 567, 424, true);
            }
        }

        private void RefreshBossBadges()
        {
            int first = _selectedBoss / BossSlotsPerPage * BossSlotsPerPage;
            for (int slot = 0; slot < BossSlotsPerPage && first + slot < BossRoster.Length; slot++)
            {
                var access = new BossAccess(first + slot);
                var choice = _bossChoices[slot];
                var badge = choice.transform.Find("Boss Status");
                choice.color = access.CanLaunch ? Color.white : new Color(.75f,.80f,.90f);
                badge.gameObject.SetActive(!access.CanLaunch || access.Defeated);
                badge.Find("Status Icon").GetComponent<Image>().sprite = LoadSprite(access.CanLaunch
                    ? BossCheck : access.Ready ? AtlasLock : "UI/Battle/Pearl/hourglass");
            }
        }

        private void StartSelectedBossBattle()
        {
            var prepare = BossRoster[_selectedBoss].PrepareBattle;
            if (_startBossBattle == null || !_startBossBattle.IsInteractable() || prepare == null) return;
            var access = new BossAccess(_selectedBoss);
            if (!access.CanLaunch)
            {
                RefreshBossBadges();
                BuildBossDetails(_selectedBoss, access);
                return;
            }
            _startBossBattle.interactable = false;
            prepare();
            AppServices.SceneLoader.Load(GameSceneNames.Battle);
        }
    }
}
