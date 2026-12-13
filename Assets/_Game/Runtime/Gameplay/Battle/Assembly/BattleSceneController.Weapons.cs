using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.Core;
using Game.Core.Modes;
using Game.Core.Battle;
using Game.Data.Progression;
using Game.Data.Save;
using Game.Core.Localization;
using Game.Gameplay.Battle.Arenas;
using Game.Gameplay.Battle.AI;
using Game.Gameplay.Battle.AI.Ballistics;
using Game.Gameplay.Battle.AI.Movement;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Feedback;
using Game.Gameplay.Battle.Motion;
using Game.Gameplay.Battle.Net;
using Game.Gameplay.Battle.Projectiles;
using Game.Gameplay.Battle.Results;
using Game.Gameplay.Battle.Runtime;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Terrain;
using Game.Gameplay.Battle.Units;
using Game.Gameplay.Battle.Visuals;
using Game.Gameplay.Battle.Weapons;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Game.Gameplay.Battle.Assembly
{
    public sealed partial class BattleSceneController
    {
        private static WeaponDefinition[] CreateMissionWeapons(IEnumerable<WeaponDefinition> allWeapons)
        {
            if (EditorDuelScenario.IsActive)
            {
                return allWeapons.Where(weapon => weapon != null
                    && GameSessionContext.SelectedLoadoutWeaponIds.Contains(weapon.WeaponId)).ToArray();
            }

            return allWeapons
                .Where(IsBattleArsenalWeapon)
                .ToArray();
        }

        /// <summary>
        /// Apply battle ammo bonuses from the progression owned by each side.
        /// </summary>
        private static void ApplyProgressionAmmo(WeaponInventoryRuntime inventory, BattleWeaponProgression progression)
        {
            if (inventory == null || progression == null || progression.IsEmpty)
            {
                return;
            }

            foreach (var weapon in inventory.Weapons)
            {
                if (weapon == null)
                {
                    continue;
                }

                if (weapon.WeaponId == "weapon.blaster-caset")
                {
                    inventory.SetRemainingAmmo(weapon, progression.ResolveEvolution(weapon.WeaponId).BlasterBurstShotCount);
                }
                else if (weapon.WeaponId == "weapon.mine")
                {
                    inventory.SetRemainingAmmo(weapon, 4);
                }
                else
                {
                    var loadoutAmmo = ResolveLoadoutBattleAmmo(weapon, progression);
                    if (loadoutAmmo > 0)
                    {
                        inventory.SetRemainingAmmo(weapon, loadoutAmmo);
                    }
                }
            }
        }

        /// <summary>
        /// Battle stock of a limited weapon: its base stock plus one per paid Loadout purchase, within the
        /// catalog limit of that weapon. Returns 0 when the stock is fixed or unlimited.
        /// </summary>
        public static int ResolveLoadoutBattleAmmo(WeaponDefinition weapon, BattleWeaponProgression progression)
        {
            if (weapon == null || progression == null || !weapon.HasLimitedAmmo
                || !WeaponProgressionCatalog.TryGet(weapon.WeaponId, out var definition)
                || definition.LoadoutUpgradeLimit <= 0)
            {
                return 0;
            }

            var loadoutPurchases = Mathf.Clamp(progression.ResolveUpgradeCount(
                weapon.WeaponId, WeaponUpgradePath.Loadout), 0, definition.LoadoutUpgradeLimit);
            return weapon.AmmoCount + loadoutPurchases;
        }

        private static bool IsBattleArsenalWeapon(WeaponDefinition weapon)
        {
            return weapon != null
                && !WeaponPresentationText.IsDropOnly(weapon)
                && WeaponProgressionBridge.IsWeaponUnlocked(weapon.WeaponId);
        }

        private static WeaponDefinition[] CreateOpponentWeapons(IEnumerable<WeaponDefinition> allWeapons)
        {
            if (GameSessionContext.SelectedBattleMode is BattleMode.Story or BattleMode.Training or BattleMode.Raid)
                return CreateMissionWeapons(allWeapons);

            var byId = allWeapons
                .Where(weapon => weapon != null)
                .ToDictionary(weapon => weapon.WeaponId);

            var selectedIds = GameSessionContext.SelectedOpponentWeaponIds != null && GameSessionContext.SelectedOpponentWeaponIds.Length > 0
                ? GameSessionContext.SelectedOpponentWeaponIds
                : new[] { "weapon.impulse", "weapon.blaster-caset" };

            return selectedIds
                .Where(byId.ContainsKey)
                .Select(id => byId[id])
                .ToArray();
        }

        private void SelectWeapon(int weaponIndex)
        {
            EmitDuelCommand(BattleCommandKind.SelectWeapon, weaponIndex);
            if (_inventory == null || !_inventory.HasWeapons)
            {
                return;
            }

            ClearOrbitalTargetMarker();
            _simulation?.CancelTurnTransfer();
            _inventory.Select(weaponIndex);
            var weapon = _inventory.Selected;
            _aimSettings = weapon.CreateAimSettings(_baseAimSettings);
            ResetAimState();
            _barrierPlacementInitialized = false;
            _barrierPlacementScale = 1f;
            _hasPreviousPinchDistance = false;
            _playerWeaponSelected = true;
            RefreshPlayerWeaponVisual();
            _status = _currentArena != null
                ? GameText.WeaponSelected(DescribeWeapon(weapon))
                : GameText.WeaponSelectedGeneric();
        }

        private void OnHudWeaponSelected(int weaponIndex)
        {
            if (!CanUseLocalTurnControls()
                || HasProjectilesInFlight
                || HasActiveMotion
                || HasActiveWeaponEffect
                || HasPendingGroundAction
                || _simulation.IsAttackCommitted)
            {
                return;
            }

            var weapon = weaponIndex >= 0 && weaponIndex < _inventory.Count ? _inventory.Weapons[weaponIndex] : null;
            if (weapon == null || (_firstBattleGuide?.IsActive == true
                && (!_firstBattleGuide.AllowsArsenal || !SupportsTrainingShot(weapon) || !_simulation.CanUsePlayerWeapon(weapon))))
            {
                return;
            }

            SelectWeapon(weaponIndex);
            _firstBattleGuide?.ObserveWeaponSelected();
            _cameraPanActive = false;
        }

        private static bool SupportsTrainingShot(WeaponDefinition weapon) =>
            weapon.Role is (WeaponRole.DirectProjectile or WeaponRole.ArcingExplosive or WeaponRole.ShortRangeBurst)
            && BattleSimulation.RequiresAim(weapon);

        private void OnHudArsenalVisibilityChanged(bool visible)
        {
            _arsenalMenuOpen = visible;
            if (visible)
            {
                ClearWalkInput();
                _cameraPanActive = false;
            }
        }

        private void ResetSelectedWeapon()
        {
            if (!CanUseLocalTurnControls()
                || !_playerWeaponSelected
                || HasProjectilesInFlight
                || HasActiveMotion
                || HasActiveWeaponEffect
                || (_firstBattleGuide != null && _firstBattleGuide.IsActive))
            {
                return;
            }

            _playerWeaponSelected = false;
            ResetAimState();
            _status = GameText.WeaponReset();
        }

        private void Fire()
        {
            if (!CanUseLocalTurnControls() || _arsenalMenuOpen)
            {
                return;
            }

            if (!_playerWeaponSelected)
            {
                _status = GameText.NoWeaponSelected();
                return;
            }

            if (_firstBattleGuide != null && _firstBattleGuide.IsActive && !_firstBattleGuide.AllowsFire)
            {
                return;
            }

            FireWithAim(_aimState);
        }

        /// <summary>
        /// Fires with an explicit aim, whatever produced it - the local player's
        /// drag, the bot, or a command that arrived over the wire. The checks in
        /// <see cref="Fire"/> guard the local input path only; a remote command has
        /// already been through its own authority checks and must not be refused
        /// because of this client's UI state.
        /// </summary>
        private void FireWithAim(AimState aim)
        {
            if (!IsBattleReady())
            {
                return;
            }

            EmitDuelCommand(BattleCommandKind.Fire, 0, aim.Origin, aim.Direction, aim.Power);

            var result = _simulation.TryFire(aim);
            if (BattleSimulation.IsMarkedStrikeWeapon(result.Weapon)
                && result.Outcome == BattleFireOutcome.UtilityUsed)
            {
                ClearOrbitalTargetMarker();
            }

            // Opening the turn transfer choice shows the whole arena so every ally can be seen.
            if (_simulation.HasTurnTransferSelection && _camera != null && _maximumCameraSize > 0f)
            {
                _camera.orthographicSize = _maximumCameraSize;
                ClampCameraToArena();
            }

            switch (result.Outcome)
            {
                case BattleFireOutcome.NoActiveUnit:
                    HideTrajectoryPreview();
                    break;
                case BattleFireOutcome.AimRequired:
                    _status = GameText.AimRequired();
                    break;
                case BattleFireOutcome.OutOfAmmo:
                    _status = GameText.AmmoDepleted(DescribeWeapon(result.Weapon));
                    break;
                case BattleFireOutcome.NoWeaponSelected:
                    _status = GameText.NoWeaponSelected();
                    break;
                case BattleFireOutcome.Fired:
                    if (result.Team == BattleTeamId.Player)
                    {
                        ReportTutorial(BattleTutorialBridge.ShotFired);
                    }

                    break;
                case BattleFireOutcome.BurstFired:
                    SpawnImpactFlash(result.EffectPoint, new Color(1f, 0.62f, 0.24f, 0.85f), 0.95f);
                    if (result.HitCount > 0)
                    {
                        EmitFeedback(BattleFeedbackEventType.DamageResolved);
                    }

                    break;
            }
        }

        private BattleWeaponProgression ProgressionForTeam(BattleTeamId team)
        {
            return team == BattleTeamId.Player ? _playerProgression : _opponentProgression;
        }

        /// <summary>
        /// Evolved art for <paramref name="baseIconId"/> at the rank/branch
        /// <paramref name="progression"/> holds, or the base icon when the weapon has
        /// not evolved or has no evolved art authored.
        /// </summary>
        private static string ResolveEvolvedIconId(
            string baseIconId,
            WeaponDefinition weapon,
            BattleWeaponProgression progression)
        {
            if (weapon == null || progression == null || string.IsNullOrEmpty(baseIconId))
            {
                return baseIconId;
            }

            return progression.ResolveCurrentIconId(weapon, baseIconId);
        }

        private void ClearSelectedWeaponIfDepleted(WeaponDefinition weapon)
        {
            if (weapon == null
                || !weapon.HasLimitedAmmo
                || _inventory?.Selected?.WeaponId != weapon.WeaponId
                || _inventory.GetSelectedRemainingAmmo() > 0
                // The copter's one charge is spent on launch, but its fire button drops the bombs.
                || (weapon.WeaponId is "weapon.bomber" or "weapon.ufo-carrier" && _simulation.HasPlayerCopter))
            {
                return;
            }

            _playerWeaponSelected = false;
            ResetAimState();
            RefreshPlayerWeaponVisual();
        }

        /// <summary>
        /// The player's shot of this turn is spent (only the retreat is left): the held skin and the aim stay hidden
        /// until the turn passes. The blaster burst, the teleport's early trigger and a flying copter still need
        /// their weapon for the follow-up press.
        /// </summary>
        private bool IsPlayerTurnShotSpent()
        {
            return _simulation != null
                && _battleState != null
                && _battleState.Turn.ActiveTeam == BattleTeamId.Player
                && _battleState.Turn.ActionSpent
                && !_simulation.CanContinueRepeatedShot
                && !_simulation.CanTriggerTeleportEarly()
                && !_simulation.HasPlayerCopter;
        }

        private static bool HidesHeldWeaponDuringFlight(WeaponDefinition weapon)
        {
            return weapon?.WeaponId == "weapon.guardian-drone"
                || weapon?.WeaponId == "weapon.bur-rocket"
                || weapon?.WeaponId == "weapon.titanium-disc"
                || weapon?.WeaponId == "weapon.granata"
                || weapon?.WeaponId == "weapon.teleport"
                || weapon?.WeaponId == "weapon.swap-jump"
                || weapon?.WeaponId == "weapon.mine"
                || weapon?.WeaponId == "weapon.missle"
                || weapon?.WeaponId == "weapon.sticky-grenade"
                || weapon?.WeaponId == "weapon.hopping-grenade"
                || weapon?.WeaponId == "weapon.cryo-grenade"
                || weapon?.WeaponId == "weapon.incendiary-grenade"
                || weapon?.WeaponId == "weapon.laser-fence"
                || weapon?.WeaponId == "weapon.repair-jammer"
                || weapon?.WeaponId == "weapon.virus"
                || weapon?.WeaponId == "weapon.sky-hook"
                || weapon?.WeaponId == "weapon.spider-mine"
                || weapon?.WeaponId == "weapon.fpv-drone"
                || weapon?.WeaponId == "weapon.bomber"
                || weapon?.WeaponId == "weapon.ufo-carrier";
        }

        private static bool ReturnsHeldWeaponAfterFlight(WeaponDefinition weapon)
        {
            // A spent instance remains hidden, but an arsenal slot with ammo
            // left immediately shows its next physical item after landing.
            return HidesHeldWeaponDuringFlight(weapon);
        }

        void IBattleCommandTarget.SelectWeapon(int weaponIndex)
        {
            if (_editorDuelRole.HasValue)
            {
                _simulation.ActiveInventory.Select(weaponIndex);
                return;
            }

            SelectWeapon(weaponIndex);
        }

        void IBattleCommandTarget.Fire(Vector2 origin, Vector2 direction, float power)
        {
            FireWithAim(new AimState(origin, direction, power, true));
        }

        private void RefreshPlayerWeaponVisual()
        {
            var presenter = GetPresenter(BattleTeamId.Player);
            if (presenter == null)
            {
                return;
            }

            // Input can be spent while the distinct round or beam is still leaving the held weapon.
            if (KeepsFiringPose(presenter, _inventory?.Selected)) return;
            presenter.View.SetWeaponMountAimLocked(_playerWeaponSelected && _aimState.HasInput);
            if (!_playerWeaponSelected || _inventory?.Selected == null || _hideHeldWeaponForReusableThrow
                || BattleSimulation.IsMarkedStrikeWeapon(_inventory.Selected)
                || IsPlayerTurnShotSpent())
            {
                presenter.ClearEquippedWeapon();
                return;
            }

            var weapon = _inventory.Selected;
            if (weapon.WeaponId is "weapon.titanium-barrier" or "weapon.turn-transfer")
            {
                presenter.ClearEquippedWeapon();
                return;
            }
            var heldIconId = ResolveHudIconId(weapon);
            EquipBattleWeapon(presenter, weapon, heldIconId);
            var direction = _aimState.HasInput
                ? _aimState.Direction
                : RestingWeaponDirection(weapon.WeaponId, presenter.State.FacingDirectionX);
            presenter.SetWeaponAim(direction);
        }

        private bool KeepsFiringPose(BattleUnitPresenter shooter, WeaponDefinition weapon) =>
            shooter != null && weapon != null && !HidesHeldWeaponDuringFlight(weapon)
            && !BattleSimulation.IsMarkedStrikeWeapon(weapon)
            && _simulation != null && _simulation.IsDischarging(weapon, shooter.State.UnitId);

        private void EquipBattleWeapon(BattleUnitPresenter presenter, WeaponDefinition weapon, string heldIconId)
        {
            var presentation = ResolveHeldWeaponPresentation(weapon.WeaponId);
            var muzzle = ResolveArtReleasePoint(weapon.WeaponId);
            presenter.View.SetOneHandedWeapon(weapon.WeaponId is "weapon.granata" or "weapon.sticky-grenade"
                or "weapon.hopping-grenade" or "weapon.cryo-grenade" or "weapon.incendiary-grenade"
                or "weapon.c4" or "weapon.heal" or "weapon.mine" or "weapon.teleport" or "weapon.swap-jump"
                or "weapon.titanium-disc" or "weapon.laser-fence" or "weapon.repair-jammer" or "weapon.virus"
                or "weapon.grounder" or "weapon.force-field" or "weapon.guardian-drone"
                or "weapon.spider-mine" or "weapon.sky-hook");
            heldIconId = weapon.WeaponId switch
            {
                "weapon.fire-gun" => "fire_gun_held",
                "weapon.rope" when _simulation.HasPlayerRopeTraversal => "rope_launcher",
                _ => heldIconId
            };
            if (weapon.WeaponId is "weapon.boost" or "weapon.self-destruct" && presenter.View.HasRoundFighter)
            {
                presenter.ClearEquippedWeapon();
                return;
            }
            var dischargedHarpoon = weapon.WeaponId == "weapon.electric-harpoon" && _simulation.HasPlayerElectricHarpoon;
            if (dischargedHarpoon)
                muzzle = heldIconId == "electric_harpoon_5A" ? new Vector2(.51f, .28f) : new Vector2(0f, .16f);
            if (presenter.View.HasTracks)
                presenter.View.SetWeaponArtAlignment(presentation.AimAngleOffset, muzzle);
            else
            {
                var scale = presentation.Scale;
                // The boss holds his arsenal below the mask without letting its silhouette dominate his body.
                if (GameSessionContext.IsHunterEncounter && presenter.State.TeamId == BattleTeamId.Opponent)
                    scale *= .8f;
                presenter.SetWeaponPresentation(scale, presentation.Position, presentation.AimAngleOffset, muzzle);
            }
            presenter.SetEquippedWeapon(
                dischargedHarpoon ? LoadHarpoonPart(heldIconId, head: false) : LoadWeaponIconSprite(heldIconId),
                WeaponIconFacesRight(weapon.IconId), weapon.WeaponId == "weapon.plasma-sword");
            if (weapon.WeaponId == "weapon.blaster-caset")
                presenter.View.SetWeaponChargeLights(_circleSprite, _simulation.GetVisibleBlasterCharges(weapon, presenter.State.TeamId));
        }

        // Guns release a separate round at their barrel opening. A thrown body leaves from its held pivot.
        // Coordinates are relative to the sprite half-extents.
        private static Vector2 ResolveArtReleasePoint(string weaponId) => weaponId switch
        {
            "weapon.bur-rocket" or "weapon.missle" or "weapon.granata" or "weapon.hopping-grenade"
                or "weapon.teleport" or "weapon.swap-jump" or "weapon.titanium-disc" or "weapon.laser-fence"
                or "weapon.sticky-grenade" or "weapon.cryo-grenade" or "weapon.incendiary-grenade"
                or "weapon.c4" or "weapon.mine" or "weapon.heal" or "weapon.virus" or "weapon.repair-jammer" => Vector2.zero,
            "weapon.bur" => new Vector2(0.8948f, -0.1385f),
            "weapon.impulse" => new Vector2(.53f, .24f),
            "weapon.blaster-caset" => new Vector2(0.8529f, 0.343f),
            "weapon.ion-shotgun" => new Vector2(0.5465f, 0.3208f),
            "weapon.rope" => new Vector2(.90f, -.02f),
            "weapon.fire-gun" => new Vector2(0.75f, 0.2165f),
            "weapon.mortira" => new Vector2(.81f, .03f),
            "weapon.rail-rifle" => new Vector2(.96f, -.02f),
            "weapon.freeze" => new Vector2(.86f, .20f),
            "weapon.emp" => new Vector2(.31f, .12f),
            "weapon.toxic" => new Vector2(.71f, .19f),
            "weapon.electric-harpoon" => new Vector2(.47f, .37f),
            _ => Vector2.right
        };

        /// <summary>
        /// Barrel direction while no aim is committed: heavy tube weapons rest
        /// slightly tilted toward the ground; everything else sits horizontal.
        /// </summary>
        private static Vector2 RestingWeaponDirection(string weaponId, int facingDirectionX)
        {
            var facing = facingDirectionX >= 0 ? 1f : -1f;
            if (!HasRestingTilt(weaponId))
            {
                return Vector2.right * facing;
            }

            var radians = RestingWeaponTiltDegrees * Mathf.Deg2Rad;
            return new Vector2(facing * Mathf.Cos(radians), -Mathf.Sin(radians));
        }

        private static bool HasRestingTilt(string weaponId)
        {
            return weaponId == "weapon.bur"
                || weaponId == "weapon.mortira"
                || weaponId == "weapon.toxic"
                || weaponId == "weapon.freeze";
        }

        private static (Vector2 Scale, Vector2 Position, float AimAngleOffset) ResolveHeldWeaponPresentation(string weaponId)
        {
            return weaponId switch
            {
                "weapon.rope" => (Vector2.one, new Vector2(-0.68f, 0.42f), 13f),
                "weapon.electric-harpoon" => (Vector2.one, BattleUnitView.DefaultWeaponCradlePosition, -17f),
                "weapon.ion-shotgun" => (Vector2.one, new Vector2(-0.55f, 0.40f), 0f),
                "weapon.impulse" => (Vector2.one, BattleUnitView.DefaultWeaponCradlePosition, 0f),
                "weapon.blaster-caset" => (Vector2.one, new Vector2(-0.56f, 0.34f), 0f),
                // Positive offsets counter the art's built-in downward barrel
                // tilt so the barrel axis matches the aim/trajectory exactly.
                "weapon.bur" => (Vector2.one * 1.03f, new Vector2(-0.54f, 0.42f), 0f),
                "weapon.mortira" => (Vector2.one * 1.12f, new Vector2(-0.55f, 0.40f), 7f),
                "weapon.granata" => (Vector2.one * 0.76f, new Vector2(-0.50f, 0.29f), 0f),
                "weapon.sticky-grenade" => (Vector2.one * 0.70f, new Vector2(-0.50f, 0.29f), 0f),
                "weapon.hopping-grenade" => (Vector2.one * 0.70f, new Vector2(-0.50f, 0.29f), 0f),
                "weapon.cryo-grenade" => (Vector2.one * 0.70f, new Vector2(-0.50f, 0.29f), 0f),
                "weapon.incendiary-grenade" => (Vector2.one * 0.70f, new Vector2(-0.50f, 0.29f), 0f),
                "weapon.teleport" => (Vector2.one * 0.82f, new Vector2(-0.60f, 0.40f), 0f),
                "weapon.mine" => (Vector2.one * 0.82f, new Vector2(-0.58f, 0.36f), 0f),
                "weapon.toxic" => (Vector2.one, new Vector2(-0.68f, 0.42f), 11f),
                "weapon.emp" => (Vector2.one, new Vector2(-0.55f, 0.42f), 0f),
                "weapon.freeze" => (Vector2.one, new Vector2(-0.55f, 0.42f), 10f),
                "weapon.fire-gun" => (Vector2.one * 1.5f, new Vector2(-0.36f, 0.56f), 0f),
                "weapon.missle" => (Vector2.one * 1.5f, new Vector2(-0.54f, 0.30f), 0f),
                // Raised and moved forward so the hand grips the hilt rather than the middle of the blade.
                "weapon.plasma-sword" => (Vector2.one * 2f, new Vector2(-0.36f, 0.68f), 0f),
                "weapon.rail-rifle" => (new Vector2(1f, 1.5f), new Vector2(-0.62f, 0.39f), 0f),
                "weapon.heal" => (Vector2.one, new Vector2(-0.54f, 0.38f), 0f),
                "weapon.fpv-drone" => (Vector2.one, new Vector2(-0.28f, 1.08f), 0f),
                _ => (Vector2.one, new Vector2(-0.68f, 0.42f), 0f)
            };
        }

        private static bool WeaponIconFacesRight(string iconId)
        {
            // The drill ("bur") art has its bit on the right - mirroring it made
            // the barrel point backwards against the aim line.
            return iconId != "bazooka_simple"
                && iconId != "bazooka"
                && iconId != "drobovik";
        }
    }
}
