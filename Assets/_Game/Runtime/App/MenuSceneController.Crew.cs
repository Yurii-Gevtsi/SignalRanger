using System;
using System.Collections.Generic;
using System.IO;
using Game.Core;
using Game.Core.Localization;
using Game.Data.Progression;
using Game.Data.Save;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Units;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    public sealed partial class MenuSceneController
    {
        private const string CrewArt = "UI/Generated/Crew/";
        private const string CrewPanel = GlassUiStyle.Button;
        private const string CrewTabInactive = GlassUiStyle.Section;
        private const string CrewTabActive = GlassUiStyle.Button;
        private static readonly Vector2 CrewDialogSize = new(1300f, 600f);
        // Seated art keeps about 5% transparent margin under the body; the seat anchor marks the cushion.
        private const float CrewSeatPivot = .05f;

        private static readonly (string Id, Vector2 Seat, float Width, int Level, int Cost)[] CrewFighters =
        {
            ("raccoon", new Vector2(.500f, .676f), 262f, 1, 0),
            ("golem", new Vector2(.665f, .676f), 254f, 3, 120),
            ("alien", new Vector2(.335f, .676f), 240f, 3, 120),
            ("robot", new Vector2(.180f, .792f), 256f, 6, 180),
            ("dragon", new Vector2(.820f, .792f), 264f, 9, 240)
        };

        private GameObject _crewLounge;
        private RectTransform _crewSeats;
        private RectTransform _crewProfile;
        private bool _crewRecruitmentOpen;
        private string _crewProfileId;
        private int _crewSlotCount;

        /// <summary>Contexts with a three-fighter format can pass their battle size.</summary>
        public void OpenCrewLounge(int slotCount = 2)
        {
            if (_crewLounge != null || _canvasObject == null)
                return;

            _crewSlotCount = Mathf.Clamp(slotCount, 1, SaveCrewRoster.MaxBattleSlots);
            var root = CreateImage("Crew Lounge", _canvasObject.transform, Vector2.zero, Vector2.one, CenterAnchor,
                Vector2.zero, Vector2.zero, CrewArt + "crew_lounge", false, null);
            _crewLounge = root.gameObject;
            root.GetComponent<Image>().raycastTarget = true;
            _crewSeats = CreateRect("Crew Seats", root, Vector2.zero, Vector2.one, CenterAnchor, Vector2.zero, Vector2.zero);

            var popup = ResourceInfoPopupController.Create(root, workshopStyle: true);
            GlassMenuHeader.Create(root, "Crew", T(_crewSlotCount > 2 ? "crew.title" : "crew.hiringHall"), CloseCrewLounge)
                .BindCommanderBalances("Crew Coins", "Crew Premium", popup, OpenShop);
            RebuildCrewSeats();
            popup.transform.SetAsLastSibling();
        }

        private void CloseCrewLounge()
        {
            CloseCrewProfile();
            _crewLounge.SetActive(false);
            Destroy(_crewLounge);
            _crewLounge = null;
            _crewSeats = null;
        }

        private void RebuildCrewSeats()
        {
            if (!_crewSeats) return;
            for (var i = _crewSeats.childCount - 1; i >= 0; i--)
            {
                var old = _crewSeats.GetChild(i).gameObject;
                old.SetActive(false);
                Destroy(old);
            }

            var roster = AppServices.SaveService.Current.inventory.crew;
            foreach (var fighter in CrewFighters)
            {
                if (_crewSlotCount > 2 ? !roster.hired.Contains(fighter.Id) : roster.hired.Contains(fighter.Id))
                    continue;

                var anchor = new Vector2(fighter.Seat.x, 1f - fighter.Seat.y);
                var seat = CreateImageButton("Crew Seat " + fighter.Id, _crewSeats, anchor, anchor, new Vector2(.5f, CrewSeatPivot),
                    new Vector2(fighter.Width, fighter.Width * .9f), Vector2.zero,
                    CrewArt + fighter.Id + "_seated", () => ShowCrewProfile(fighter.Id));
                var plate = CreateImage("Crew Nameplate " + fighter.Id, seat, new Vector2(.5f, 1f), new Vector2(.5f, 1f),
                    CenterAnchor, new Vector2(260f, 59f), new Vector2(0f, 10f), CrewPanel, false, null);
                var slot = Array.IndexOf(roster.active, fighter.Id, 0, _crewSlotCount);
                var label = T("species." + fighter.Id);
                if (slot >= 0)
                    label = (slot + 1) + "  " + label;
                CrewLabel(plate, "Crew Name " + fighter.Id, label, Vector2.zero, new Vector2(230f, 34f), 25, GameTextRole.Button);
                if (!roster.hired.Contains(fighter.Id))
                {
                    var price = CreateImage("Recruit Cost " + fighter.Id, plate, new Vector2(.5f, 0f),
                        new Vector2(.5f, 0f), CenterAnchor, new Vector2(112f, 36f), new Vector2(0f, -11f),
                        GlassUiStyle.Section, false, null);
                    CreateImage("Coin", price, new Vector2(.08f, .14f), new Vector2(.34f, .86f),
                        CenterAnchor, Vector2.zero, Vector2.zero, "UI/Shop/coin", true, null);
                    CrewLabel(price, "Amount", fighter.Cost.ToString(), new Vector2(13f, 0f),
                        new Vector2(73f, 32f), 22, GameTextRole.Numeric);
                }
            }

            if (_crewSlotCount <= 2 && roster.hired.Count >= CrewFighters.Length)
                CrewLabel(_crewSeats, "Hiring Complete", T("crew.allHired"), new Vector2(0f, -343f),
                    new Vector2(860f, 72f), 32, GameTextRole.Button);

            if (roster.hired.Count < CrewFighters.Length)
            {
                var recruit = (RectTransform)CrewButton(_crewSeats, "Crew Recruit", T("crew.candidates"), Vector2.zero,
                    new Vector2(316f, 110f), GlassUiStyle.Button, ShowCrewRecruitment).transform;
                recruit.anchorMin = recruit.anchorMax = new Vector2(.5f, 0f);
                recruit.anchoredPosition = new Vector2(0f, 78f);
            }
        }

        private void ShowBridgeCrewProfile(string id)
        {
            _crewSlotCount = 2;
            ShowCrewProfile(id);
        }

        private RectTransform OpenCrewDialog(string name)
        {
            CloseCrewProfile();
            _crewProfile = CreateRect(name, _crewLounge ? _crewLounge.transform : _canvasObject.transform, Vector2.zero, Vector2.one, CenterAnchor,
                Vector2.zero, Vector2.zero);
            var shade = _crewProfile.gameObject.AddComponent<Image>();
            shade.sprite = _whiteSprite;
            shade.color = GlassUiStyle.Scrim;
            shade.raycastTarget = true;
            var panel = CreateImage("Crew Dialog Panel", _crewProfile, CenterAnchor, CenterAnchor, CenterAnchor,
                CrewDialogSize, Vector2.zero, GlassUiStyle.Dialog, false, null);
            panel.GetComponent<Image>().raycastTarget = true;
            var corner = Vector2.one;
            var close = CreateImageButton("Crew Profile Close", panel, corner, corner, CenterAnchor,
                Vector2.zero, Vector2.zero, GlassUiStyle.RoundButton, CloseCrewProfile);
            var closeLabel = CreateLabel("Close Glyph", close, Vector2.zero, Vector2.one, 57,
                TextAlignmentOptions.Center, GameText.CloseGlyph(), GameTextRole.Button);
            GlassUiStyle.ApplyClose(close.GetComponent<Image>(), closeLabel, 105f);
            return panel;
        }

        private void CloseCrewProfile()
        {
            if (_crewProfile != null)
            {
                _crewProfile.gameObject.SetActive(false);
                Destroy(_crewProfile.gameObject);
            }
            _crewProfile = null;
            _crewProfileId = null;
            _crewRecruitmentOpen = false;
        }

        private void ShowCrewRecruitment()
        {
            var panel = OpenCrewDialog("Crew Candidates");
            _crewRecruitmentOpen = true;
            CrewLabel(panel, "Crew Candidates Title", T("crew.candidates"), new Vector2(0f, 214f),
                new Vector2(900f, 56f), 40, GameTextRole.DisplayTitle);
            var roster = AppServices.SaveService.Current.inventory.crew;
            var candidates = Array.FindAll(CrewFighters, fighter => !roster.hired.Contains(fighter.Id));
            for (var index = 0; index < candidates.Length; index++)
            {
                var fighter = candidates[index];
                var position = new Vector2((index - (candidates.Length - 1) * .5f) * 280f, -36f);
                var card = CreateImageButton("Crew Candidate " + fighter.Id, panel, CenterAnchor, CenterAnchor, CenterAnchor,
                    new Vector2(262f, 330f), position, GlassUiStyle.PearlCard, () => ShowCrewProfile(fighter.Id));
                card.GetComponent<Image>().preserveAspect = false;
                CreateLobbyImage(card, "Candidate Portrait", RoundFighterRig.Art + fighter.Id + "/portrait",
                    new Vector2(0f, 34f), new Vector2(184f, 172f), true);
                GlassUiStyle.ApplyPearlInk(CrewLabel(card, "Candidate Name", T("species." + fighter.Id), new Vector2(0f, -88f),
                    new Vector2(214f, 56f), 25, GameTextRole.Button));
                GlassUiStyle.ApplyPearlInk(CrewLabel(card, "Candidate Requirement", CrewText("crew.requirements",
                        new LocalizationArgument("level", fighter.Level), new LocalizationArgument("price", fighter.Cost)),
                    new Vector2(0f, -134f), new Vector2(214f, 32f), 19, GameTextRole.Caption));
            }
        }

        private void ShowCrewProfile(string id, int selectedSlot = -1, string errorKey = null)
        {
            var fighter = Array.Find(CrewFighters, candidate => candidate.Id == id);
            var panel = OpenCrewDialog("Crew Profile");
            _crewProfileId = id;
            var roster = AppServices.SaveService.Current.inventory.crew;
            var isHired = roster.hired.Contains(id);
            var currentSlot = Array.IndexOf(roster.active, id, 0, _crewSlotCount);
            if (selectedSlot < 0)
            {
                var openSlot = Array.FindIndex(roster.active, 0, _crewSlotCount, string.IsNullOrEmpty);
                selectedSlot = currentSlot >= 0 ? currentSlot : Mathf.Max(0, openSlot);
            }

            GlassUiStyle.AddSection("Crew Identity Section", panel,
                new Vector2(.044f, .145f), new Vector2(.30f, .865f), GlassUiStyle.PearlDetails);
            GlassUiStyle.AddSection("Crew Biography Section", panel,
                new Vector2(.302f, .613f), new Vector2(.72f, .887f), GlassUiStyle.PearlDescription);
            GlassUiStyle.AddSection("Crew Abilities Section", panel,
                new Vector2(.302f, .10f), new Vector2(.72f, .61f), GlassUiStyle.PearlDescription);
            GlassUiStyle.AddSection("Crew Actions Section", panel,
                new Vector2(.724f, .08f), new Vector2(.973f, .89f), GlassUiStyle.PearlDetails);
            CreateLobbyImage(panel, "Crew Profile Portrait", RoundFighterRig.Art + id + "/portrait",
                new Vector2(-418f, 81f), new Vector2(229f, 209f), true);
            GlassUiStyle.ApplyPearlInk(CrewLabel(panel, "Crew Profile Name", T("species." + id), new Vector2(-418f, -58f),
                new Vector2(286f, 48f), 32, GameTextRole.DisplayTitle));
            var health = new BattleUnitState(id, BattleTeamId.Player, Vector2.zero,
                PrototypeArchetypeLibrary.PlayerArchetype.MaxHealth, species: id).MaxHealth;
            GlassUiStyle.ApplyPearlInk(CrewLabel(panel, "Crew Health", T("crew.health") + "  " + health, new Vector2(-418f, -118f),
                new Vector2(360f, 42f), 29, GameTextRole.Numeric));

            // Middle column: what the fighter does in battle.
            GlassUiStyle.ApplyPearlInk(CrewLabel(panel, "Crew Biography", T("crew.bio." + id), new Vector2(12f, 139f),
                new Vector2(440f, 70f), 26, GameTextRole.Body, TextAlignmentOptions.TopLeft));
            GlassUiStyle.ApplyPearlInk(CrewLabel(panel, "Crew Abilities", T("crew.abilities." + id), new Vector2(12f, -83f),
                new Vector2(440f, 182f), 25, GameTextRole.Body, TextAlignmentOptions.TopLeft));

            // Right column: actions.
            const float actionX = 448f;
            if (!isHired)
            {
                var level = CommanderProgressionTable.GetLevel(AppServices.Economy.CommanderExperience);
                var requirement = CrewText("crew.requirements", new LocalizationArgument("level", fighter.Level),
                    new LocalizationArgument("price", fighter.Cost));
                var requirements = CrewLabel(panel, "Crew Requirements", requirement, new Vector2(actionX, 120f),
                    new Vector2(300f, 80f), 27, GameTextRole.Body);
                GlassUiStyle.ApplyPearlInk(requirements);
                if (level < fighter.Level)
                    requirements.color = SciFiTextStyle.PearlGoldText;
                var hire = CrewButton(panel, "Crew Hire", T("crew.recruit"), new Vector2(actionX, -40f),
                    new Vector2(300f, 122f), GlassUiStyle.Button, () => HireCrewFighter(id));
                hire.interactable = level >= fighter.Level && AppServices.Economy.CanSpend(fighter.Cost);
                if (errorKey == null && level >= fighter.Level && !hire.interactable)
                    errorKey = "crew.funds";
            }
            else
            {
                GlassUiStyle.ApplyPearlInk(CrewLabel(panel, "Crew Battle Slots", T("crew.slots"), new Vector2(actionX, 170f),
                    new Vector2(300f, 40f), 28, GameTextRole.Button));
                var first = -(_crewSlotCount - 1) * .5f * 96f;
                for (var index = 0; index < _crewSlotCount; index++)
                {
                    var slot = index;
                    var tab = CrewButton(panel, "Crew Slot " + (index + 1), (index + 1).ToString(),
                        new Vector2(actionX + first + index * 96f, 114f), new Vector2(84f, 56f),
                        index == selectedSlot ? CrewTabActive : CrewTabInactive, () => ShowCrewProfile(id, slot));
                    tab.interactable = currentSlot != 0 || index == 0 || !string.IsNullOrEmpty(roster.active[index]);
                }
                var state = currentSlot < 0 ? T("crew.reserve") :
                    CrewText("crew.activeSlot", new LocalizationArgument("slot", currentSlot + 1));
                GlassUiStyle.ApplyPearlInk(CrewLabel(panel, "Crew Assignment", state, new Vector2(actionX, 62f),
                    new Vector2(300f, 40f), 24, GameTextRole.Body));
                var activate = CrewButton(panel, "Crew Activate", T("crew.activate"), new Vector2(actionX, -10f),
                    new Vector2(300f, 92f), GlassUiStyle.Button, () => ActivateCrewFighter(id, selectedSlot));
                activate.interactable = selectedSlot != currentSlot;
                CrewButton(panel, "Crew Equipment", T("portalMenu.equipment"), new Vector2(actionX, -110f),
                    new Vector2(300f, 92f), GlassUiStyle.Button, () => OpenCrewEquipment(id));
            }
            if (errorKey != null)
                GlassUiStyle.ApplyPearlInk(CrewLabel(panel, "Crew Profile Status", T(errorKey), new Vector2(actionX, -176f),
                    new Vector2(320f, 34f), 21, GameTextRole.Caption));
        }

        private void ActivateCrewFighter(string id, int slot)
        {
            var save = AppServices.SaveService;
            var previous = (string[])save.Current.inventory.crew.active.Clone();
            var roster = save.Current.inventory.crew;
            if (!roster.TryAssign(id, slot))
                return;

            var inventory = save.Current.inventory;
            inventory.selectedSpecies = roster.active[0];
            var ok = TrySaveCrew(save, () =>
            {
                roster.active = previous;
                inventory.selectedSpecies = previous[0];
            });
            if (ok)
            {
                GameSessionContext.SelectDroid(inventory.selectedSpecies);
                RebuildCrewSeats();
            }
            ShowCrewProfile(id, slot, ok ? null : "crew.saveError");
        }

        private void HireCrewFighter(string id)
        {
            var fighter = Array.Find(CrewFighters, candidate => candidate.Id == id);
            var save = AppServices.SaveService;
            var data = save.Current;
            var roster = data.inventory.crew;
            if (roster.hired.Contains(id) ||
                CommanderProgressionTable.GetLevel(AppServices.Economy.CommanderExperience) < fighter.Level)
                return;

            var balance = data.economy.softCurrency;
            var previousLedger = new List<SaveLedgerEntry>(data.ledger.entries);
            var spend = AppServices.Economy.TrySpend(fighter.Cost, "crew.hire", id, "crew.hire." + id);
            if (!spend.Success)
            {
                ShowCrewProfile(id, errorKey: "crew.funds");
                return;
            }
            long previousBasePeak = data.profile.historicalPower;
            long previousPeak = data.profile.peakCrewCombatPower;
            roster.hired.Add(id);
            new Game.Economy.HistoricalPowerService(data).Refresh();
            var ok = TrySaveCrew(save, () =>
            {
                roster.hired.Remove(id);
                data.profile.peakCrewCombatPower = previousPeak;
                data.profile.historicalPower = previousBasePeak;
                data.ledger.entries = previousLedger;
                data.economy.softCurrency = balance;
                foreach (var value in _canvasObject.GetComponentsInChildren<CurrencyBalanceText>())
                    value.RefreshValue();
            });
            if (ok)
            {
                RefreshBridgeCrew();
                RebuildCrewSeats();
            }
            ShowCrewProfile(id, errorKey: ok ? null : "crew.saveError");
        }

        private static bool TrySaveCrew(ISaveService save, Action rollback)
        {
            try
            {
                save.Save(save.Current);
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                rollback();
                Debug.LogWarning(error.Message);
                return false;
            }
        }

        private void OpenCrewEquipment(string id)
        {
            if (!AppServices.SaveService.Current.inventory.crew.hired.Contains(id))
                return;

            CloseCrewProfile();
            if (_crewLounge) _crewLounge.SetActive(false);
            ShowCrewGearPage(() =>
            {
                if (_crewLounge) _crewLounge.SetActive(true);
                ShowCrewProfile(id);
            }, species: id);
        }

        private Button CrewButton(RectTransform parent, string name, string label, Vector2 position, Vector2 size,
            string sprite, Action action)
        {
            var button = CreateImageButton(name, parent, CenterAnchor, CenterAnchor, CenterAnchor, size, position, sprite, action);
            button.GetComponent<Image>().preserveAspect = false;
            CrewLabel(button, name + " Label", label, Vector2.zero, new Vector2(size.x * .84f, size.y * .47f), 28,
                GameTextRole.Button);
            return button.GetComponent<Button>();
        }

        private TMP_Text CrewLabel(RectTransform parent, string name, string value, Vector2 position, Vector2 size,
            int fontSize, GameTextRole role, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var text = CreateLobbyLabel(parent, name, value, position, size, fontSize, role, alignment);
            text.enableAutoSizing = true;
            text.fontSizeMax = fontSize;
            text.raycastTarget = false;
            return text;
        }

        private static string CrewText(string key, params LocalizationArgument[] arguments) =>
            GameText.Localized(key, string.Empty, arguments);
    }
}
