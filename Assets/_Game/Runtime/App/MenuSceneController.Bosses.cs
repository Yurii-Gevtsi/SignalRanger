using System;
using Game.Core;
using Game.Core.Localization;
using Game.Gameplay.Battle.Units;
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
            public readonly string DescriptionKey;
            public readonly string PlanetKey;
            public readonly string PreviewRig;
            public readonly string HealthArchetype;

            public LobbyBoss(string sphere, string nameKey, Action prepareBattle = null,
                string descriptionKey = null, string sphereArt = null, string planetKey = null,
                string previewRig = null, string healthArchetype = null)
            {
                Id = sphere;
                PlanetKey = planetKey;
                PreviewRig = previewRig;
                HealthArchetype = healthArchetype;
                Sphere = BossTableArt + "spheres/" + (sphereArt ?? sphere);
                NameKey = nameKey;
                PrepareBattle = prepareBattle;
                LaunchName = prepareBattle == null ? "Boss Battle Unavailable"
                    : $"Start {char.ToUpperInvariant(sphere[0])}{sphere.Substring(1)} Battle";
                DescriptionKey = descriptionKey;
            }
        }

        private static LobbyBoss DroidBoss(string id, int model)
        {
            var nameKey = "bossLobby." + id;
            var suffix = model.ToString("00");
            var rig = model == 5 ? "UI/Generated/Droids/droid_05_preview" :
                "Visuals/Characters/DroidRig" + (model == 1 ? string.Empty : suffix);
            return new LobbyBoss(id, nameKey, () => AppServices.Session.SelectDroidBoss(rig, nameKey, id));
        }

        private static readonly LobbyBoss[] BossRoster =
        {
            new("hunter", "bossLobby.hunter", () => AppServices.Session.SelectHunterBoss(), "bossLobby.hunterDescription", planetKey: "dozor", previewRig: "hunter", healthArchetype: "archetype.hunter"),
            new("salvager", "bossLobby.salvage", () => AppServices.Session.SelectSalvageBoss(), "bossLobby.salvageDescription", planetKey: "ostovia", healthArchetype: "archetype.salvage"),
            new("miner", "bossLobby.miner", () => AppServices.Session.SelectQuarryMinerBoss(), "bossLobby.minerDescription", sphereArt: "quarry_miner", planetKey: "malachite-vein", previewRig: "quarry_miner", healthArchetype: "archetype.bulwark"),
            DroidBoss("echo", 2), DroidBoss("relay", 3),
            new("tugs", "bossLobby.tugs"), new("twins", "bossLobby.twins"), DroidBoss("guard", 4),
            DroidBoss("barrage", 5), new("core", "bossLobby.core")
        };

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
        private readonly Outline[] _bossSelection = new Outline[BossSlotsPerPage];
        private TMP_Text _bossTitle;
        private TMP_Text _bossDescription;
        private TMP_Text _bossPlanetName;
        private RectTransform _bossHealthRow;
        private TMP_Text _bossHealth;
        private Image _bossTerritory;
        private RectTransform _bossStage;
        private RectTransform _bossActor;
        private Button _startBossBattle;
        private static int BossPageCount => (BossRoster.Length + BossSlotsPerPage - 1) / BossSlotsPerPage;

        private void BuildBossModeContent(Transform parent)
        {
            var sector = CreateRect("Boss Sector", parent, CenterAnchor, CenterAnchor, CenterAnchor,
                ArenaPageSize, Vector2.zero);
            var scenery = ArenaPicture(sector, "Bosses Map", "UI/Generated/Campaign/campaign_sector_02_background",
                0, -78, ArenaPageSize.x, ArenaPageSize.y + 78);
            _bossTerritory = scenery.GetComponent<Image>();
            _bossStage = ArenaBox(sector, "Boss Stage", 0, 0, 1210, 752);

            int page = _selectedBoss / BossSlotsPerPage;
            int first = page * BossSlotsPerPage;
            int count = Mathf.Min(BossSlotsPerPage, BossRoster.Length - first);
            for (int slot = 0; slot < count; slot++)
            {
                int index = first + slot;
                var choice = ArenaButton(sector, $"Boss Slot {slot + 1}", string.Empty, 59 + slot * 223, 493, 203, 169,
                    () => SelectBoss(index), art: BossRoster[index].Sphere);
                choice.GetComponent<Image>().preserveAspect = true;
                var outline = choice.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(.54f, .94f, 1f, .9f);
                outline.effectDistance = new Vector2(3f, -3f);
                _bossSelection[slot] = outline;
            }

            var details = ArenaPicture(sector, "Boss Details Panel", SectorViewArt + "sector-details-panel", 1210, 8, 602, 708);
            _bossTitle = ArenaText(details, "Boss Name", string.Empty, 33, 34, 536, 70, 50, true, TextAlignmentOptions.Center);
            _bossPlanetName = ArenaText(details, "Boss Planet Name", string.Empty, 33, 112, 536, 45, 32, false, TextAlignmentOptions.Center);
            _bossDescription = CreateLobbyLabel(details, "Boss Description", string.Empty, new Vector2(0, 98),
                new Vector2(500, 148), 31, GameTextRole.Body, TextAlignmentOptions.Center);
            _bossDescription.enableAutoSizing = true;
            _bossDescription.fontSizeMin = 22;
            _bossDescription.fontSizeMax = 31;
            ArenaRule(details, 42, 333, 518);
            _bossHealthRow = ArenaBox(details, "Boss Characteristics", 53, 357, 495, 49);
            ArenaText(_bossHealthRow, "Health Label", T("portalInventory.health"), 0, 0, 360, 49, 31);
            _bossHealth = ArenaText(_bossHealthRow, "Boss Health", string.Empty, 365, 0, 130, 49, 31,
                true, TextAlignmentOptions.MidlineRight);
            _startBossBattle = ArenaButton(details, "Start Boss Battle", T("bossLobby.startBattle"), 40, 566, 522, 104,
                StartSelectedBossBattle).GetComponent<Button>();
            _startBossBattle.transform.Find("Title").name = "Boss Launch Label";

            AddBossPageArrow(sector, -1, 467);
            AddBossPageArrow(sector, 1, 655);
            ArenaText(sector, "Boss Pagination", $"{page + 1}/{BossPageCount}", 535, 667, 110, 58,
                32, false, TextAlignmentOptions.Center);
            SelectBoss(_selectedBoss);
        }

        private void AddBossPageArrow(RectTransform sector, int step, float x)
        {
            var button = ArenaButton(sector, step < 0 ? "Boss Page Left" : "Boss Page Right", string.Empty,
                x, 667, 62, 62, () => TurnBossPage(step), art: GlassUiStyle.RoundButton);
            var arrow = CreateLobbyImage(button, "Arrow", GlassUiStyle.BackIcon, Vector2.zero, new Vector2(32, 32), true);
            if (step > 0) arrow.localEulerAngles = new Vector3(0, 180, 0);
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
            for (int i = 0; i < _bossSelection.Length; i++)
                if (_bossSelection[i] != null) _bossSelection[i].enabled = i == index % BossSlotsPerPage;

            _bossTitle.text = T(boss.NameKey);
            _bossPlanetName.text = boss.PlanetKey == null ? string.Empty : T("campaign.planet." + boss.PlanetKey);
            _bossDescription.text = boss.DescriptionKey == null ? string.Empty : T(boss.DescriptionKey);
            var archetype = default(CharacterArchetype);
            bool showHealth = boss.HealthArchetype != null &&
                PrototypeArchetypeLibrary.TryGetById(boss.HealthArchetype, out archetype);
            _bossHealthRow.gameObject.SetActive(showHealth);
            _bossHealth.text = showHealth ? archetype.MaxHealth.ToString() : string.Empty;

            if (_bossActor != null)
            {
                _bossActor.gameObject.SetActive(false);
                Destroy(_bossActor.gameObject);
            }

            var territory = boss.HealthArchetype == null ? null : LoadSprite(BossTerritoryArt + boss.Id);
            _bossTerritory.sprite = territory != null ? territory : LoadSprite("UI/Generated/Campaign/campaign_sector_02_background");
            if (boss.PreviewRig != null)
            {
                _bossActor = ArenaBox(_bossStage, "Boss Fighter", 646, 469, 0, 0);
                var preview = _bossActor.gameObject.AddComponent<PortalFighterPreview>();
                preview.SizeScale = 1.05f;
                preview.BuildRig(_bossStage, () => RoundFighterRig.Create(_bossActor, boss.PreviewRig, 385f));
            }
            else if (territory != null)
            {
                _bossActor = ArenaPicture(_bossStage, "Boss Fighter", "Visuals/Characters/Salvage/Walk/salvage_walk_00",
                    375, 237, 528, 226, true);
                _bossActor.gameObject.AddComponent<BossPortraitIdle>();
            }
            else
            {
                _bossActor = ArenaPicture(_bossStage, "Boss Sphere Preview", boss.Sphere, 378, 99, 480, 360, true);
            }

            _startBossBattle.name = boss.LaunchName;
            _startBossBattle.interactable = boss.PrepareBattle != null;
        }

        private void StartSelectedBossBattle()
        {
            var prepare = BossRoster[_selectedBoss].PrepareBattle;
            if (!_startBossBattle.interactable || prepare == null) return;
            _startBossBattle.interactable = false;
            prepare();
            AppServices.SceneLoader.Load(GameSceneNames.Battle);
        }
    }
}
