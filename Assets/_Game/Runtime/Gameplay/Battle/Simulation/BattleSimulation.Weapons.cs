using System;
using System.Collections.Generic;
using Game.Data.Progression;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Motion;
using Game.Gameplay.Battle.Projectiles;
using Game.Gameplay.Battle.Terrain;
using Game.Gameplay.Battle.Units;
using Game.Gameplay.Battle.Weapons;
using UnityEngine;

namespace Game.Gameplay.Battle.Simulation
{
    public sealed partial class BattleSimulation
    {
        /// <summary>
        /// Whether a player's arsenal item can be selected and used in the current
        /// turn. The HUD uses the same rule as TryFire so unavailable weapons stay
        /// visible without looking selectable.
        /// </summary>
        public bool CanUsePlayerWeapon(WeaponDefinition weapon)
        {
            if (weapon == null
                || !IsBattleMechanicAvailable(weapon)
                || weapon.HasLimitedAmmo && _playerInventory.GetRemainingAmmo(weapon) <= 0)
            {
                return false;
            }

            // The EMP aim jam leaves only weapons that need no aiming (mine, sword, devices).
            if (_state.Turn.ActiveTeam == BattleTeamId.Player && !CanActiveUnitUseWeapon(weapon))
            {
                return false;
            }

            // The turn transfer needs a living ally to receive the turn.
            if (weapon.WeaponId == TurnTransferWeaponId && !HasLivingAllyOfActiveUnit())
            {
                return false;
            }

            // A multi-shot cassette blaster owns the rest of the turn once its
            // first round has been fired. Other weapons remain selectable after
            // any number of mine placements.
            return !CanContinueRepeatedShot || weapon.WeaponId == _repeatedShotWeapon.WeaponId;
        }

        public static bool IsBattleMechanicAvailable(WeaponDefinition weapon)
        {
            if (weapon == null)
            {
                return false;
            }

            return weapon.WeaponId switch
            {
                _ => true
            };
        }

        public static bool RequiresAim(WeaponDefinition weapon)
        {
            if (weapon == null || weapon.Role == WeaponRole.DefensiveTool)
            {
                return false;
            }

            return weapon.WeaponId != PlasmaSwordWeaponId
                && weapon.WeaponId != MineWeaponId
                && weapon.WeaponId != SpiderMineWeaponId
                && weapon.WeaponId != C4WeaponId
                && weapon.WeaponId != RepairJammerWeaponId
                && !IsMarkedStrikeWeapon(weapon)
                && weapon.WeaponId != BoostWeaponId
                && weapon.WeaponId != BomberWeaponId
                && weapon.WeaponId != SelfDestructWeaponId
                && weapon.WeaponId != CarrierWeaponId
                && weapon.WeaponId != VirusWeaponId
                && weapon.WeaponId != SkyHookWeaponId
                && weapon.WeaponId != FpvWeaponId;
        }

        /// <summary>The orbital rocket and the nuclear charge share one scenario: mark, confirm, strike after the enemy turn.</summary>
        public static bool IsMarkedStrikeWeapon(WeaponDefinition weapon)
        {
            return weapon?.WeaponId == OrbitalRocketWeaponId || weapon?.WeaponId == NuclearChargeWeaponId;
        }

        /// <summary>
        /// Arms the player-selected orbital rocket at an arena point. Marking is
        /// intentionally free: ammo and the action are committed only by the
        /// subsequent fire-button confirmation.
        /// </summary>
        public bool TrySetOrbitalTarget(Vector2 target) => _state.Turn.ActiveTeam == BattleTeamId.Player && TryMarkActiveOrbitalTarget(target);

        internal bool TryMarkActiveOrbitalTarget(Vector2 target)
        {
            if (Result.IsFinished || HasProjectilesInFlight || HasActiveMotion || HasActiveWeaponEffect
                || HasPendingGroundAction || _state.Turn.ActionSpent
                || !IsMarkedStrikeWeapon(ActiveInventory.Selected) || !ActiveInventory.CanFireSelected
                || !CanActiveUnitUseWeapon(ActiveInventory.Selected))
            {
                return false;
            }

            _orbitalTargetMarker = target;
            return true;
        }

        /// <summary>Discards an unconfirmed orbital marker when the player changes intent.</summary>
        public void ClearOrbitalTarget()
        {
            _orbitalTargetMarker = null;
        }

        /// <summary>
        /// Whether player movement input may stay active. Unlike
        /// <see cref="CanUseMovement"/>, this remains true while the unit is in
        /// player-controlled motion so a held movement button is not released mid-jump or
        /// while dropping from a ledge.
        /// </summary>
        /// <summary>
        /// False while the active unit is EMP-stunned (cannot fire this turn). The bot
        /// consults this before planning a shot so it falls back to
        /// <see cref="AdvanceTurnDueToNoUsableWeapon"/> instead of repeatedly attempting
        /// a <see cref="TryFire"/> that would just be blocked.
        /// </summary>
        public bool CanActiveUnitFire()
        {
            return !IsActiveUnitEmpStunned();
        }

        public BattleFireResult TryFire(AimState aim)
        {
            if (_copter != null && _copter.OwnerUnitId == _state.Turn.ActiveUnitId)
            {
                return _copter.IsCarrier ? PressCarrier() : DropBomberBomb();
            }

            if (_turnTransfer != null && _turnTransfer.OwnerUnitId == _state.Turn.ActiveUnitId)
            {
                return ConfirmTurnTransfer();
            }

            if (_boost != null && _boost.OwnerUnitId == _state.Turn.ActiveUnitId)
            {
                // A second press cuts the fuel; the droid falls unless it is supported.
                var boostWeapon = _boost.Weapon;
                EndBoost();
                return new BattleFireResult(BattleFireOutcome.Fired, _state.Turn.ActiveTeam, boostWeapon);
            }

            if (_ropeTraversal != null && _ropeTraversal.IsAttached
                && _ropeTraversal.OwnerUnitId == _state.Turn.ActiveUnitId)
            {
                _ropeTraversal.Detach(GetMotor(_ropeTraversal.OwnerUnitId));
                _ropeTraversal = null;
                UnitsMoved?.Invoke();
                return new BattleFireResult(BattleFireOutcome.Fired, _state.Turn.ActiveTeam, _weaponsById[RopeWeaponId]);
            }

            if (TryTriggerTeleportSphereEarly(out var earlyTeleportResult))
            {
                return earlyTeleportResult;
            }

            var canQueuePlacementWhileProjectileIsInFlight = _state.Turn.ActiveTeam == BattleTeamId.Player
                && ((_playerInventory.Selected?.WeaponId == MineWeaponId
                        && _minesDeployedThisTurn > 0
                        && CanContinueMineDeploymentThisTurn())
                    || (_playerInventory.Selected?.WeaponId == LaserFenceWeaponId
                        && _laserFenceNodesDeployedThisTurn > 0
                        && CanContinueLaserFenceDeploymentThisTurn())
                    || CanContinueHoppingGrenade());
            if (Result.IsFinished || HasActiveMotion || HasActiveWeaponEffect
                || HasProjectilesInFlight && !canQueuePlacementWhileProjectileIsInFlight
                || HasPendingGroundAction || _state.Turn.ActionSpent)
            {
                return new BattleFireResult(BattleFireOutcome.Blocked, BattleTeamId.None, null);
            }

            var activeUnitId = _state.Turn.ActiveUnitId;
            if (string.IsNullOrEmpty(activeUnitId))
            {
                return new BattleFireResult(BattleFireOutcome.NoActiveUnit, BattleTeamId.None, null);
            }

            var unit = _state.GetUnit(activeUnitId);

            if (IsActiveUnitEmpStunned())
            {
                return new BattleFireResult(BattleFireOutcome.Blocked, unit.TeamId, null);
            }

            if (unit.TeamId == BattleTeamId.Player && !_playerMovement.HasTimeRemaining)
            {
                EndPlayerTurnFromTimer();
                return new BattleFireResult(BattleFireOutcome.TurnTimerExpired, unit.TeamId, null);
            }

            var activeInventory = GetInventoryFor(unit.TeamId);
            var weapon = activeInventory.Selected;
            if (weapon == null)
            {
                return new BattleFireResult(BattleFireOutcome.NoWeaponSelected, unit.TeamId, null);
            }

            if (!IsBattleMechanicAvailable(weapon))
            {
                return new BattleFireResult(BattleFireOutcome.Blocked, unit.TeamId, weapon);
            }

            if (!CanActiveUnitUseWeapon(weapon))
            {
                return new BattleFireResult(BattleFireOutcome.Blocked, unit.TeamId, weapon);
            }

            if (IsMarkedStrikeWeapon(weapon))
            {
                return ConfirmOrbitalStrike(unit, activeInventory, weapon);
            }

            if (!aim.HasInput && RequiresAim(weapon))
            {
                return new BattleFireResult(BattleFireOutcome.AimRequired, unit.TeamId, weapon);
            }

            var effectiveAim = weapon.WeaponId == SkyHookWeaponId
                ? CreateSkyHookAim(unit)
                : aim.HasInput ? aim : CreateImmediateActionAim(unit);

            if (weapon.WeaponId == HoppingGrenadeWeaponId
                && TryHopRestingGrenade(unit, weapon, effectiveAim, out var hopResult))
            {
                return hopResult;
            }

            if (weapon.WeaponId == BoostWeaponId)
            {
                return StartBoost(unit, activeInventory, weapon);
            }

            if (weapon.WeaponId == TurnTransferWeaponId)
            {
                return BeginTurnTransfer(unit, activeInventory, weapon);
            }

            if (weapon.WeaponId == RopeWeaponId)
            {
                _ropeTraversal = CreateRopeTraversal(unit, weapon, effectiveAim);
                ShotFired?.Invoke(unit.TeamId, weapon, false);
                UnitsMoved?.Invoke();
                return new BattleFireResult(BattleFireOutcome.Fired, unit.TeamId, weapon);
            }

            if (weapon.WeaponId == ElectricHarpoonWeaponId)
            {
                return StartElectricHarpoon(unit, activeInventory, weapon, effectiveAim);
            }

            if (weapon.WeaponId == BlasterWeaponId)
            {
                return UseBlasterShot(unit, activeInventory, weapon, effectiveAim);
            }

            if (weapon.WeaponId == MineWeaponId)
            {
                return DeployMine(unit, activeInventory, weapon);
            }

            if (weapon.WeaponId == GuardianDroneWeaponId)
            {
                return DeployGuardianDrone(unit, activeInventory, weapon);
            }

            if (weapon.WeaponId == GrounderWeaponId)
            {
                return DeployGrounder(unit, activeInventory, weapon);
            }

            if (weapon.WeaponId == ForceFieldWeaponId)
            {
                return DeployForceField(unit, activeInventory, weapon);
            }

            if (weapon.WeaponId == SpiderMineWeaponId)
            {
                return DeploySpiderMine(unit, activeInventory, weapon);
            }

            if (weapon.WeaponId == LaserFenceWeaponId)
            {
                return DeployLaserFenceNode(unit, activeInventory, weapon, effectiveAim);
            }

            if (weapon.WeaponId == C4WeaponId)
            {
                return DeployC4(unit, activeInventory, weapon);
            }

            if (weapon.WeaponId == BomberWeaponId || weapon.WeaponId == CarrierWeaponId)
            {
                return LaunchBomber(unit, activeInventory, weapon);
            }

            if (weapon.WeaponId == SelfDestructWeaponId)
            {
                return ArmSelfDestruct(unit, activeInventory, weapon);
            }

            if (IsControlledDroneWeapon(weapon))
            {
                return LaunchControlledDrone(unit, activeInventory, weapon);
            }

            if (weapon.WeaponId == BurWeaponId)
            {
                return StartDrillLaser(unit, activeInventory, weapon, effectiveAim);
            }

            if (weapon.WeaponId == FireGunWeaponId)
            {
                return StartFireStream(unit, activeInventory, weapon, effectiveAim);
            }

            if (IsAttachmentDevice(weapon))
            {
                return LaunchAttachmentDevice(unit, activeInventory, weapon);
            }

            if (weapon.Role == WeaponRole.ShortRangeBurst)
            {
                return UseCloseRangeBurst(unit, activeInventory, weapon, effectiveAim);
            }

            if (IsInstantUtility(weapon.Role))
            {
                if (weapon.WeaponId == TitaniumBarrierRules.WeaponId)
                    return PlaceTitaniumBarrier(unit, activeInventory, weapon, effectiveAim);
                return UseInstantUtility(unit, activeInventory, weapon, effectiveAim);
            }

            var projectilesBeforeFire = _projectiles.Count;
            // The pulled power stays inside the weapon's own range, whatever the input.
            var launchSpeed = Mathf.Approximately(weapon.MinPower, weapon.MaxPower)
                ? weapon.MinPower
                : Mathf.Clamp(effectiveAim.Power, weapon.MinPower, weapon.MaxPower);
            var context = new WeaponFireContext(
                weapon,
                unit.UnitId,
                effectiveAim.Origin,
                effectiveAim.Direction,
                launchSpeed,
                this,
                ResolveEvolutionFor(unit.TeamId, weapon),
                ResolveModifiersFor(unit.TeamId, weapon));
            var fireResult = _weaponExecutor.TryFireSelected(activeInventory, context);
            if (fireResult != WeaponFireResult.Fired)
            {
                var outcome = fireResult == WeaponFireResult.OutOfAmmo ? BattleFireOutcome.OutOfAmmo : BattleFireOutcome.NoWeaponSelected;
                return new BattleFireResult(outcome, unit.TeamId, weapon);
            }

            _activeShotWeapon = weapon;
            var isHoppingGrenade = weapon.WeaponId == HoppingGrenadeWeaponId;
            _activeShotEndsTurn = weapon.WeaponId == TitaniumDiscWeaponId
                ? SpendRepeatedShot(unit, activeInventory, weapon) : !isHoppingGrenade && weapon.WeaponId != TeleportWeaponId;
            if (_activeShotEndsTurn)
            {
                _turnService.SpendAction(_state);
            }
            if (isHoppingGrenade && _projectiles.Count > projectilesBeforeFire)
            {
                _hoppingGrenadeProjectileId = _projectiles[_projectiles.Count - 1].Id;
            }
            _teleportSphereProjectileId = -1;
            if (weapon.WeaponId == TeleportWeaponId
                && ResolveEvolutionFor(unit.TeamId, weapon).TeleportEarlyTrigger
                && _projectiles.Count > projectilesBeforeFire)
            {
                _teleportSphereProjectileId = _projectiles[_projectiles.Count - 1].Id;
            }
            ShotFired?.Invoke(unit.TeamId, weapon, _activeShotEndsTurn);
            return new BattleFireResult(BattleFireOutcome.Fired, unit.TeamId, weapon);
        }

        private BattleFireResult ConfirmOrbitalStrike(
            BattleUnitState unit,
            WeaponInventoryRuntime inventory,
            WeaponDefinition weapon)
        {
            if (!_orbitalTargetMarker.HasValue)
            {
                return new BattleFireResult(BattleFireOutcome.AimRequired, unit.TeamId, weapon);
            }

            if (!inventory.TryConsumeSelectedAmmo())
            {
                return new BattleFireResult(BattleFireOutcome.OutOfAmmo, unit.TeamId, weapon);
            }

            _pendingOrbitalStrike = new PendingOrbitalStrike(unit.TeamId, unit.UnitId, weapon, _orbitalTargetMarker.Value);
            _orbitalTargetMarker = null;
            _activeShotWeapon = weapon;
            _activeShotEndsTurn = false;
            _turnService.SpendAction(_state);
            ShotFired?.Invoke(unit.TeamId, weapon, true);
            AdvanceTurnNow(TurnAdvanceReason.InstantActionCompleted);
            return new BattleFireResult(BattleFireOutcome.UtilityUsed, unit.TeamId, weapon);
        }

        /// <summary>
        /// Rank 5/10 branch mechanics for whichever side is firing. Both sides are
        /// looked up the same way: a raid or duel opponent is developed exactly as
        /// far as its own <see cref="BattleWeaponProgression"/> says.
        /// </summary>
        private WeaponEvolutionProfile ResolveEvolutionFor(BattleTeamId teamId, WeaponDefinition weapon)
        {
            return weapon == null
                ? WeaponEvolutionProfile.Base
                : ProgressionFor(teamId).ResolveEvolution(weapon.WeaponId);
        }

        /// <summary>
        /// Flat % Damage/ImpactRadius bonuses from ranks 2-4 and 6-9, resolved per
        /// side exactly like <see cref="ResolveEvolutionFor"/>.
        /// </summary>
        private WeaponUpgradeModifiers ResolveModifiersFor(BattleTeamId teamId, WeaponDefinition weapon)
        {
            return weapon == null
                ? default
                : ProgressionFor(teamId).ResolveModifiers(weapon.WeaponId);
        }

        private int ResolveRankFor(BattleTeamId teamId, WeaponDefinition weapon)
        {
            return weapon == null
                ? 1
                : Mathf.Max(1, (teamId == BattleTeamId.Player ? _playerProgression : _opponentProgression)
                    .ResolveRank(weapon.WeaponId));
        }

        private BattleWeaponProgression ProgressionFor(BattleTeamId teamId)
        {
            return teamId == BattleTeamId.Player ? _playerProgression : _opponentProgression;
        }

        private static AimState CreateImmediateActionAim(BattleUnitState unit)
        {
            var direction = unit.FacingDirectionX >= 0 ? Vector2.right : Vector2.left;
            return new AimState(unit.Position + Vector2.up * 0.12f, direction, 0f, true);
        }

        private void LaunchPendingOrbitalStrikeIfDue()
        {
            if (Result.IsFinished)
            {
                // The battle ended first: nothing may fall on the result screen.
                _pendingOrbitalStrike = null;
                return;
            }

            if (_pendingOrbitalStrike == null
                || _state.Turn.ActiveTeam != _pendingOrbitalStrike.OwnerTeam)
            {
                return;
            }

            var strike = _pendingOrbitalStrike;
            _pendingOrbitalStrike = null;
            var target = strike.Target;
            var terrainTop = _terrain != null
                ? _terrain.Grid.WorldMaxY - 0.25f
                : target.y + OrbitalRocketMinimumSpawnHeight;
            var spawnY = Mathf.Max(target.y + OrbitalRocketMinimumSpawnHeight, terrainTop);
            var definition = strike.Weapon.CreateProjectileDefinition(
                strike.Weapon.Damage,
                knockbackMultiplier: 1f,
                terrainBounceLimit: 0,
                timeoutSecondsOverride: Mathf.Max(2f, strike.Weapon.TimeoutSeconds));
            var projectile = new SimProjectile(
                ++_nextProjectileId,
                definition,
                strike.OwnerUnitId,
                new Vector2(target.x, spawnY),
                Vector2.down * OrbitalRocketFallSpeed,
                definition.TimeoutSeconds,
                suppressTurnAdvanceOnImpact: true);
            _projectiles.Add(projectile);
            ProjectileSpawned?.Invoke(projectile);
        }

        private static bool IsInstantUtility(WeaponRole role)
        {
            return role == WeaponRole.CoverTool || role == WeaponRole.DefensiveTool;
        }

        private BattleFireResult UseBlasterShot(BattleUnitState unit, WeaponInventoryRuntime inventory, WeaponDefinition weapon, AimState aim)
        {
            if (!inventory.TryConsumeSelectedAmmo())
            {
                return new BattleFireResult(BattleFireOutcome.OutOfAmmo, unit.TeamId, weapon);
            }

            var direction = aim.Direction.sqrMagnitude > 0.01f ? aim.Direction.normalized : Vector2.right;
            var evolution = ResolveEvolutionFor(unit.TeamId, weapon);
            var request = new ProjectileSpawnRequest(
                weapon.CreateProjectileDefinition(weapon.Damage, 1f, evolution.TerrainBounceLimit),
                unit.UnitId,
                aim.Origin + direction * 0.45f,
                direction * aim.Power,
                weapon.ProjectileRadius * 2f,
                ProjectileWeaponEffect.GetProjectileColor(weapon.Role));

            _activeShotWeapon = weapon;
            _activeShotEndsTurn = SpendRepeatedShot(unit, inventory, weapon);
            if (_activeShotEndsTurn)
            {
                _turnService.SpendAction(_state);
            }

            Spawn(request);
            ShotFired?.Invoke(unit.TeamId, weapon, true);
            return new BattleFireResult(BattleFireOutcome.Fired, unit.TeamId, weapon);
        }

        private bool SpendRepeatedShot(BattleUnitState unit, WeaponInventoryRuntime inventory, WeaponDefinition weapon)
        {
            _repeatedShotWeapon = weapon;
            _repeatedShotsThisTurn++;
            return _repeatedShotsThisTurn >= GetRepeatedShotsPerTurn(weapon, unit.TeamId)
                || !inventory.CanFireSelected || unit.TeamId == BattleTeamId.Opponent;
        }

        public int GetVisibleBlasterCharges(WeaponDefinition weapon, BattleTeamId team)
        {
            var fired = _state.Turn.ActiveTeam == team && _repeatedShotWeapon?.WeaponId == BlasterWeaponId
                ? _repeatedShotsThisTurn : 0;
            var inventory = GetInventoryFor(team);
            var inSequence = Mathf.Max(0, GetRepeatedShotsPerTurn(weapon, team) - fired);
            if (inventory == null || inventory.UnlimitedStock || !weapon.HasLimitedAmmo) return inSequence;
            return Mathf.Min(inSequence, inventory.GetRemainingAmmo(weapon));
        }

        private int GetRepeatedShotsPerTurn(WeaponDefinition weapon, BattleTeamId teamId) =>
            weapon.WeaponId == TitaniumDiscWeaponId ? ShurikenThrowsPerTurn
                : Mathf.Max(BaseBlasterShotsPerTurn, ResolveEvolutionFor(teamId, weapon).BlasterBurstShotCount);

        private BattleFireResult StartDrillLaser(BattleUnitState unit, WeaponInventoryRuntime inventory, WeaponDefinition weapon, AimState aim)
        {
            if (!inventory.TryConsumeSelectedAmmo())
            {
                return new BattleFireResult(BattleFireOutcome.OutOfAmmo, unit.TeamId, weapon);
            }

            var direction = aim.Direction.sqrMagnitude > 0.01f ? aim.Direction.normalized : Vector2.right;
            var rangeUpgrades = ProgressionFor(unit.TeamId).ResolveUpgradeCount(
                weapon.WeaponId, WeaponUpgradePath.Radius);
            var drillRange = WeaponUpgradeChoiceResolver.ResolveDrillLaserRange(rangeUpgrades);
            // A beam is cut at the boundary of a hostile force field.
            drillRange = ClipBeamAtHostileForceFields(unit.TeamId, aim.Origin, direction, drillRange);
            _activeShotWeapon = weapon;
            _activeShotEndsTurn = true;
            _turnService.SpendAction(_state);
            _activeTimedEffects.Add(ActiveTimedEffect.Drill(
                unit.UnitId,
                unit.TeamId,
                weapon,
                aim.Origin,
                direction,
                drillRange,
                TerrainMaterial.Titanium));
            LinearWeaponEffectStarted?.Invoke(new LinearWeaponEffectEvent(
                weapon,
                unit.TeamId,
                aim.Origin,
                direction,
                drillRange,
                DrillVisualGrowthSeconds,
                DrillDurationSeconds));
            ShotFired?.Invoke(unit.TeamId, weapon, true);
            return new BattleFireResult(BattleFireOutcome.Fired, unit.TeamId, weapon, aim.Origin + direction * drillRange);
        }

        private BattleFireResult StartFireStream(BattleUnitState unit, WeaponInventoryRuntime inventory, WeaponDefinition weapon, AimState aim)
        {
            if (!inventory.TryConsumeSelectedAmmo())
            {
                return new BattleFireResult(BattleFireOutcome.OutOfAmmo, unit.TeamId, weapon);
            }

            var direction = aim.Direction.sqrMagnitude > 0.01f ? aim.Direction.normalized : Vector2.right;
            _activeShotWeapon = weapon;
            _activeShotEndsTurn = true;
            _turnService.SpendAction(_state);
            var evolution = ResolveEvolutionFor(unit.TeamId, weapon);
            var streamDuration = FireStreamDurationSeconds * evolution.FireGunStreamDurationMultiplier;
            var stream = ActiveTimedEffect.FireStream(unit.UnitId, unit.TeamId, weapon, aim.Origin, direction, streamDuration);
            stream.StreamId = ++_nextProjectileId;
            // The whole stream is one attack: Core steps scale its single damage budget.
            stream.TotalDamage = Mathf.RoundToInt(weapon.Damage * ResolveModifiersFor(unit.TeamId, weapon).DamageMultiplier);
            _activeTimedEffects.Add(stream);
            ShotFired?.Invoke(unit.TeamId, weapon, true);
            return new BattleFireResult(BattleFireOutcome.Fired, unit.TeamId, weapon, aim.Origin + direction * FireStreamRange);
        }

        private BattleFireResult UseCloseRangeBurst(BattleUnitState unit, WeaponInventoryRuntime inventory, WeaponDefinition weapon, AimState aim)
        {
            if (!inventory.TryConsumeSelectedAmmo())
            {
                return new BattleFireResult(BattleFireOutcome.OutOfAmmo, unit.TeamId, weapon);
            }

            _activeShotWeapon = weapon;
            _turnService.SpendAction(_state);

            var origin = aim.Origin;
            var direction = aim.Direction.sqrMagnitude > 0.01f ? aim.Direction.normalized : Vector2.right;
            if (weapon.WeaponId == PlasmaSwordWeaponId)
            {
                SwordSwingStarted?.Invoke(new SwordSwingEvent(weapon, unit.TeamId, origin, direction));
                var swordRange = Mathf.Max(1.75f, weapon.ImpactRadius * 1.75f);
                BattleUnitState nearestTarget = null;
                var nearestDistance = float.PositiveInfinity;
                foreach (var team in _state.Teams)
                {
                    if (team.TeamId == unit.TeamId)
                    {
                        continue;
                    }

                    foreach (var target in team.Units)
                    {
                        if (target == null || target.IsDefeated)
                        {
                            continue;
                        }

                        var toTarget = target.Position - origin;
                        var distance = toTarget.magnitude;
                        if (distance > swordRange || distance >= nearestDistance
                            || Vector2.Dot(direction, toTarget.normalized) < 0.25f)
                        {
                            continue;
                        }

                        nearestTarget = target;
                        nearestDistance = distance;
                    }
                }

                if (nearestTarget != null)
                {
                    ApplyExplosionKnockback(nearestTarget.Position - direction * 0.15f,
                        direction, weapon, false, ignoredTeam: unit.TeamId,
                        onlyTarget: nearestTarget,
                        radiusOverride: PrototypeWeaponLibrary.SharedExplosionRadius);
                    var modifiers = ResolveModifiersFor(unit.TeamId, weapon);
                    ApplyDamage(nearestTarget,
                        Mathf.RoundToInt(weapon.Damage * modifiers.DamageMultiplier),
                        weapon.WeaponId, unit.TeamId);
                }

                ShotFired?.Invoke(unit.TeamId, weapon, true);
                CompleteInstantAction();
                return new BattleFireResult(BattleFireOutcome.BurstFired, unit.TeamId, weapon,
                    nearestTarget?.Position ?? origin + direction * swordRange,
                    nearestTarget == null ? 0 : 1);
            }
            var range = Mathf.Max(1.2f, weapon.ImpactRadius * 1.75f);
            var hitCount = 0;

            foreach (var team in _state.Teams)
            {
                foreach (var target in team.Units)
                {
                    if (target == null || target.IsDefeated)
                    {
                        continue;
                    }

                    var toUnit = target.Position - origin;
                    if (toUnit.magnitude > range || Vector2.Dot(direction, toUnit.normalized) < 0.25f)
                    {
                        continue;
                    }

                    ApplyDamage(target, weapon.Damage, weapon.WeaponId, unit.TeamId);
                    hitCount++;
                }
            }

            var burstPoint = origin + direction * Mathf.Min(range, 0.95f);
            var terrainChanged = ApplyTerrainDestruction(burstPoint, weapon, unit.TeamId) > 0f;
            ApplyExplosionKnockback(burstPoint, direction * 8f, weapon, terrainChanged);
            ShotFired?.Invoke(unit.TeamId, weapon, true);
            CompleteInstantAction();
            return new BattleFireResult(BattleFireOutcome.BurstFired, unit.TeamId, weapon, burstPoint, hitCount);
        }

        private BattleFireResult UseInstantUtility(BattleUnitState unit, WeaponInventoryRuntime inventory, WeaponDefinition weapon, AimState aim)
        {
            if (!inventory.TryConsumeSelectedAmmo())
            {
                return new BattleFireResult(BattleFireOutcome.OutOfAmmo, unit.TeamId, weapon);
            }

            _activeShotWeapon = weapon;

            if (weapon.Role == WeaponRole.CoverTool)
            {
                _turnService.SpendAction(_state);
                DeployCover(GetCoverPlacementPoint(aim, weapon), weapon, aim.Direction);
            }
            else if (weapon.Role == WeaponRole.DefensiveTool)
            {
                RestoreFriendlyHealth(unit.Position, unit.UnitId, weapon);
                ShotFired?.Invoke(unit.TeamId, weapon, false);
                // Healing is a completed action too: it enters the universal
                // movement-only retreat window instead of leaving a free turn.
                CompleteInstantAction();
                return new BattleFireResult(BattleFireOutcome.UtilityUsed, unit.TeamId, weapon);
            }

            ShotFired?.Invoke(unit.TeamId, weapon, false);
            CompleteInstantAction();
            return new BattleFireResult(BattleFireOutcome.UtilityUsed, unit.TeamId, weapon);
        }

        private static Vector2 GetCoverPlacementPoint(AimState aim, WeaponDefinition weapon)
        {
            var aimSettings = weapon.CreateAimSettings(AimSettings.Default);
            var power01 = Mathf.InverseLerp(aimSettings.MinPower, aimSettings.MaxPower, aim.Power);
            var placementDistance = Mathf.Lerp(1.25f, 3.1f, power01);
            return aim.Origin + aim.Direction.normalized * placementDistance;
        }

        private void CompleteInstantAction()
        {
            UnitsMoved?.Invoke();
            Result = BattleResultEvaluator.Evaluate(_state);
            if (Result.IsFinished)
            {
                BattleFinished?.Invoke(Result, BattleFinishReason.InstantActionCompleted);
                return;
            }

            AdvanceTurnOrStartRetreat(TurnAdvanceReason.InstantActionCompleted);
        }

        private void StepTimedWeaponEffects(float deltaTime)
        {
            if (Result.IsFinished)
            {
                return;
            }

            for (var i = _activeTimedEffects.Count - 1; i >= 0; i--)
            {
                var effect = _activeTimedEffects[i];
                effect.Elapsed += deltaTime;

                if (effect.Kind == ActiveTimedEffectKind.Drill)
                {
                    effect.TerrainTickAccumulator += deltaTime;
                    while (effect.TerrainTickAccumulator >= DrillTerrainTickSeconds)
                    {
                        effect.TerrainTickAccumulator -= DrillTerrainTickSeconds;
                        // Track the beam visual exactly (same 0.25->max growth
                        // curve), so destruction never outruns what is drawn.
                        var terrainRange01 = Mathf.Clamp01(effect.Elapsed / DrillVisualGrowthSeconds);
                        var terrainRange = Mathf.Lerp(0.25f, effect.DrillRange, terrainRange01);
                        ApplyLinearTerrain(effect, terrainRange, 0.6f);
                    }

                    effect.TickAccumulator += deltaTime;
                    while (effect.TickAccumulator >= DrillTickSeconds)
                    {
                        effect.TickAccumulator -= DrillTickSeconds;
                        var range01 = Mathf.Clamp01(effect.Elapsed / DrillVisualGrowthSeconds);
                        var range = Mathf.Lerp(0.25f, effect.DrillRange, range01);
                        ApplyLinearDamageAndTerrain(effect, range, Mathf.Max(1, Mathf.CeilToInt(effect.Weapon.Damage / 3f)), 0f, false);
                    }

                    if (effect.Elapsed < DrillDurationSeconds)
                    {
                        continue;
                    }

                    _activeTimedEffects.RemoveAt(i);
                    CompleteInstantAction();
                    continue;
                }

                if (effect.Kind == ActiveTimedEffectKind.FireStream)
                {
                    var shotCount = Mathf.Max(1, Mathf.RoundToInt(effect.StreamDurationSeconds / FireStreamSpawnIntervalSeconds));
                    var due = Mathf.Min(shotCount, 1 + Mathf.FloorToInt(effect.Elapsed / FireStreamSpawnIntervalSeconds));
                    while (effect.SpawnedBlobs < due)
                    {
                        SpawnFireBlob(effect);
                    }

                    if (effect.Elapsed < effect.StreamDurationSeconds)
                    {
                        continue;
                    }

                    _activeTimedEffects.RemoveAt(i);
                    CompleteInstantAction();
                }
            }
        }

        public int ActiveFireBlobCount => _activeFirePuddles.Count;
        internal event Action<Vector2, float, int> FireCutSurface;
        internal float SurfaceFireTime => _fireSurfaceTime;

        internal bool IsDischarging(WeaponDefinition weapon, string owner)
        {
            if (weapon == null || _activeShotWeapon != weapon) return false;
            if (_electricHarpoonTraversal?.OwnerUnitId == owner && weapon.WeaponId == ElectricHarpoonWeaponId) return true;
            foreach (var effect in _activeTimedEffects)
                if (effect.OwnerUnitId == owner && effect.Weapon == weapon) return true;
            foreach (var round in _projectiles)
                if (round.OwnerUnitId == owner && ResolveWeaponFromProjectileId(round.Definition.ProjectileId)?.WeaponId == weapon.WeaponId) return true;
            return false;
        }

        internal bool IsPlayerEmittingFireStream => _activeTimedEffects.Exists(effect =>
            effect.Kind == ActiveTimedEffectKind.FireStream && effect.TeamId == BattleTeamId.Player);

        public FireBlobPose GetFireBlobPose(int index)
        {
            var drop = _activeFirePuddles[index];
            var shot = drop.Spawn;
            var t = shot.TravelSeconds - drop.DelayRemaining;
            var velocity = shot.InitialVelocity + shot.Gravity * t;
            var point = drop.Point;
            if (drop.DelayRemaining > 0f)
            {
                // Match the semi-implicit flight trace and its clipped final collision step.
                const float step = 1f / 60f;
                var last = Mathf.Max(0f, shot.TravelSeconds - step);
                var sample = Mathf.Min(t, last);
                point = shot.Origin + (shot.InitialVelocity + 0.5f * shot.Gravity * (sample + step)) * sample;
                if (t > last) point = Vector2.Lerp(point, shot.ImpactPoint, (t - last) / step);
            }
            else if (drop.FallSpeed > 0f)
                velocity = Vector2.down * drop.FallSpeed;
            var heat = Mathf.Clamp01((drop.LifetimeSeconds - drop.Elapsed) / 0.45f);
            var reach = drop.Weapon.WeaponId == IncendiaryGrenadeWeaponId
                ? IncendiaryScorchRadius : StreamScorchRadius + StreamLobeOffset;
            return new FireBlobPose(drop.Id, drop.StreamId, shot.Origin, drop.IsMuzzlePulse, drop.LaunchDelay > 0f, drop.DelayRemaining > 0f,
                point, velocity, shot.InitialVelocity.x < 0f, reach, drop.ContactBlend,
                drop.WetStart?.x ?? point.x, heat, t + drop.Elapsed, drop.IgnitionTurn);
        }

        private void StepFirePuddles(float deltaTime)
        {
            if (Result.IsFinished)
            {
                return;
            }

            if (_activeFirePuddles.Count == 0 && _streamHits.Count > 0
                && !_activeTimedEffects.Exists(effect => effect.Kind == ActiveTimedEffectKind.FireStream))
            {
                _streamHits.Clear();
            }

            if (_activeFirePuddles.Count == 0)
            {
                _recentFireScorches.Clear();
                _fireSurfaceTime = 0f;
                return;
            }
            _fireSurfaceTime += deltaTime;
            for (var i = _recentFireScorches.Count - 1; i >= 0; i--)
                if (_fireSurfaceTime - _recentFireScorches[i].time >= FirePuddleTickSeconds)
                    _recentFireScorches.RemoveAt(i);

            var terrainChanged = false;
            for (var i = _activeFirePuddles.Count - 1; i >= 0; i--)
            {
                var puddle = _activeFirePuddles[i];
                if (puddle.LaunchDelay > 0f)
                {
                    puddle.LaunchDelay -= deltaTime;
                    if (puddle.LaunchDelay > 0f) continue;
                    FireBlobSpawned?.Invoke(puddle.Spawn);
                }
                var wasFlying = puddle.DelayRemaining > 0f;
                puddle.DelayRemaining = Mathf.Max(0f, puddle.DelayRemaining - deltaTime);
                if (puddle.DelayRemaining > 0f)
                {
                    continue;
                }

                if (wasFlying && puddle.IsMuzzlePulse && puddle.Point.y > _settings.FallDeathY)
                    ScatterContactFlames(puddle);
                puddle.Elapsed += deltaTime;
                puddle.TickAccumulator += deltaTime;
                puddle.DamageTickAccumulator += deltaTime;
                var startPoint = puddle.Point;
                while (puddle.TickAccumulator >= FireFlowTickSeconds)
                {
                    puddle.TickAccumulator -= FireFlowTickSeconds;
                    var contact = AdvanceSurfaceFire(puddle);
                    if (contact.HasValue && puddle.Elapsed >= puddle.NextScorch)
                    {
                        terrainChanged |= ScorchFireSurface(puddle, contact.Value);
                        // Settled paste also coats the path behind its leading edge.
                        // Retain a trailing contact on its own layer when the front flows away.
                        if (puddle.WetStart.HasValue && Mathf.Abs(contact.Value.x - puddle.WetStart.Value.x) > 0.24f)
                        {
                            var tail = puddle.WetStart.Value;
                            if (_terrain.Grid.TryFindSurfaceBelow(tail.x, tail.y + 0.10f, 0.62f, out tail.y))
                            {
                                puddle.WetStart = tail;
                                terrainChanged |= ScorchFireSurface(puddle, tail);
                            }
                        }
                        puddle.NextScorch = puddle.Elapsed + FirePuddleTickSeconds;
                    }
                }

                var touching = puddle.SurfaceAge > 0f && puddle.FallSpeed < 2f;
                puddle.ContactBlend = Mathf.MoveTowards(puddle.ContactBlend, touching ? 1f : 0f, deltaTime * 5.5f);
                while (puddle.DamageTickAccumulator >= FirePuddleDamageTickSeconds)
                {
                    puddle.DamageTickAccumulator -= FirePuddleDamageTickSeconds;
                    var tickDamage = GetFirePuddleDamagePerTick(puddle);
                    var groundedStream = touching && puddle.StreamId != 0;
                    if (tickDamage > 0 || groundedStream)
                    {
                        ApplyPointDamage(
                            puddle.Point,
                            puddle.Weapon,
                            puddle.OwnerUnitId,
                            FirePuddleDamageRadius,
                            tickDamage,
                            applyLavaOverlay: true,
                            attackId: puddle.StreamId,
                            groundedStream: groundedStream);
                    }

                    UnitsMoved?.Invoke();
                }

                if (puddle.Point.y < _settings.FallDeathY)
                {
                    // Nothing left underneath anywhere - the fire drains out of
                    // the world instead of hovering.
                    _activeFirePuddles.RemoveAt(i);
                    FirePuddleExtinguished?.Invoke(puddle.Id);
                    continue;
                }

                if (puddle.Point != startPoint)
                {
                    FirePuddleMoved?.Invoke(puddle.Id, puddle.Point);
                }

                if (puddle.Elapsed >= puddle.LifetimeSeconds)
                {
                    _activeFirePuddles.RemoveAt(i);
                    FirePuddleExtinguished?.Invoke(puddle.Id);
                }
            }
            if (terrainChanged) WakeUnitsWithoutSupport();
        }

        private Vector2? AdvanceSurfaceFire(ActiveFirePuddle puddle)
        {
            if (_terrain == null) return null;
            var grid = _terrain.Grid;
            var point = puddle.Point;
            const float clearance = 0.06f;
            puddle.FallSpeed += Mathf.Abs(ProjectileGravity.y) * FireFlowTickSeconds;
            var fall = puddle.FallSpeed * FireFlowTickSeconds;
            if (!grid.TryFindSurfaceBelow(point.x, point.y + clearance, fall + clearance * 2f, out var floor))
            {
                if (puddle.SurfaceAge < FireSpreadSeconds) puddle.WetStart = null;
                puddle.Point = point + Vector2.down * fall;
                return null;
            }
            puddle.FallSpeed = 0f;
            var surface = new Vector2(point.x, floor);
            puddle.WetStart ??= surface;
            // Compare the two connected exits. A solid riser blocks the flow; an open lip lets it spill.
            puddle.SurfaceAge += FireFlowTickSeconds;
            if (puddle.SurfaceAge < FireSpreadSeconds)
            {
                var right = SurfaceHeightBeside(surface, FireSurfaceStep);
                var left = SurfaceHeightBeside(surface, -FireSurfaceStep);
                var downhillStep = Mathf.Max(Mathf.Abs(puddle.FlowStep), FireSurfaceStep * 0.72f);
                if (right < left - grid.CellSize.y) puddle.FlowStep = downhillStep;
                else if (left < right - grid.CellSize.y) puddle.FlowStep = -downhillStep;
                const float flowStepsPerSecond = 6.7f;
                var dx = puddle.FlowStep * FireFlowTickSeconds * flowStepsPerSecond
                    * (1f - Mathf.SmoothStep(0f, 1f, puddle.SurfaceAge / FireSpreadSeconds));
                var nextFloor = SurfaceHeightBeside(surface, dx);
                if (!float.IsPositiveInfinity(nextFloor))
                {
                    surface.x += dx;
                    if (!float.IsNegativeInfinity(nextFloor)) surface.y = nextFloor;
                }
                puddle.Point = surface + Vector2.up * clearance;
                return puddle.SurfaceAge >= 0.44f ? (Vector2?)surface : null;
            }
            puddle.Point = surface + Vector2.up * clearance;
            return surface;
        }

        private bool ScorchFireSurface(ActiveFirePuddle puddle, Vector2 surface)
        {
            var grid = _terrain.Grid;
            var incendiary = puddle.Weapon.WeaponId == IncendiaryGrenadeWeaponId;
            var radius = incendiary ? IncendiaryScorchRadius : StreamScorchRadius;
            Front?.Melt(surface, radius);
            if (Rain?.Toxic == true) Rain.Extinguish(surface, radius);
            var depth = incendiary ? IncendiaryScorchDepth : StreamScorchDepth;
            var spacing = incendiary ? radius * 0.8f : 0.33f;
            foreach (var previous in _recentFireScorches)
                if (Mathf.Abs(previous.point.x - surface.x) < spacing
                    && Mathf.Abs(previous.point.y - surface.y) < depth * 2f)
                    return false;

            // The lower cap of the circle cuts a wide shallow slice. In a low tunnel
            // limit its height to the available clearance so the roof stays intact.
            var probe = surface + Vector2.up * grid.CellSize.y;
            if (grid.Raycast(probe, surface + Vector2.up * (2f * radius), out var roof))
                radius = Mathf.Clamp((roof.y - surface.y) * 0.5f, grid.CellSize.y, radius);
            var center = surface + Vector2.up * Mathf.Max(0f, radius - depth);
            var team = ResolveTeamForOwner(puddle.OwnerUnitId);
            // The stream flattens into two overlapping lobes at the same height.
            // A shared cooldown prevents neighboring drops from digging twice as fast.
            var shift = incendiary ? Vector2.zero : Vector2.right * StreamLobeOffset;
            var changed = CutFireLobe(center - shift, radius, team, puddle.IgnitionTurn);
            if (!incendiary) changed |= CutFireLobe(center + shift, radius, team, puddle.IgnitionTurn);
            if (!changed) return false;
            _recentFireScorches.Add((surface, _fireSurfaceTime));
            return true;
        }

        private bool CutFireLobe(Vector2 center, float radius, BattleTeamId team, int ignitionTurn)
        {
            if (!ApplyTerrainCrater(center, radius, team)) return false;
            FireCutSurface?.Invoke(center, radius, ignitionTurn);
            return true;
        }

        private float SurfaceHeightBeside(Vector2 surface, float step)
        {
            var grid = _terrain.Grid;
            var start = surface + Vector2.up * (grid.CellSize.y * 1.5f);
            if (grid.Raycast(start, start + Vector2.right * step, out _)) return float.PositiveInfinity;
            return grid.TryFindSurfaceBelow(start.x + step, start.y, FireSurfaceStep * 2f, out var floor)
                ? floor : float.NegativeInfinity;
        }

        private static int GetFirePuddleDamagePerTick(ActiveFirePuddle puddle)
        {
            return puddle.ConsumeDamageForTick();
        }

        private void SpawnIncendiaryPuddles(ProjectileImpact impact, WeaponDefinition weapon, float shotWind)
        {
            var ownerTeam = ResolveTeamForOwner(impact.OwnerUnitId);
            // The blast and its burn status own all unit damage. These drops erode terrain only.
            var gravity = BattleWind.FlightAcceleration(ProjectileGravity, IncendiaryDropGravityScale, shotWind);
            var origin = impact.Point + Vector2.up * 0.06f;
            for (var index = 0; index < IncendiaryPuddleCount; index++)
            {
                var side = index % 2 == 0 ? -1 : 1;
                // Distribute pairs around the blast. Low arcs pool near the center,
                // while the upward half clears the lip and lands on neighboring ledges.
                var angle = (-80f + (index / 2) * 20f) * Mathf.Deg2Rad;
                var speed = Mathf.Sqrt(1.35f * impact.ImpactRadius * Mathf.Abs(gravity.y));
                const float horizontalSpread = 0.85f;
                var initialVelocity = new Vector2(side * Mathf.Cos(angle) * horizontalSpread, Mathf.Sin(angle)) * speed;
                initialVelocity.y += speed * 0.16f;
                TraceFireBlobTrajectory(impact.OwnerUnitId, origin, initialVelocity, gravity, false,
                    out var endpoint, out var travelSeconds);
                var puddleId = ++_nextProjectileId;
                var spawn = new FireBlobEvent(
                    puddleId,
                    weapon,
                    ownerTeam,
                    origin,
                    initialVelocity,
                    gravity,
                    endpoint,
                    travelSeconds,
                    IncendiaryPuddleLifetimeSeconds);
                AddFireBlob(spawn, impact.OwnerUnitId, side * FireSurfaceStep * Mathf.Cos(angle), launchDelay: (index / 6) * 0.045f);
            }
        }

        private void ScatterContactFlames(ActiveFirePuddle pulse)
        {
            // The pulse stays at its contact. Three shorter arcs seed neighboring surfaces.
            var origin = pulse.Point + Vector2.up * 0.04f;
            var gravity = BattleWind.FlightAcceleration(ProjectileGravity, IncendiaryDropGravityScale, _state.Wind?.Acceleration ?? 0f);
            for (var i = 0; i < 3; i++)
            {
                var seed = Mathf.Repeat((pulse.Id + i) * 0.618034f, 1f);
                var vx = (i - 1) * 2.1f + (seed - 0.5f) * 1.2f;
                var velocity = new Vector2(vx, Mathf.Lerp(1.7f, 3.2f, seed));
                TraceFireBlobTrajectory(pulse.OwnerUnitId, origin, velocity, gravity, false, out var end, out var flight);
                var spawn = new FireBlobEvent(++_nextProjectileId, pulse.Weapon, pulse.Spawn.Team, origin,
                    velocity, gravity, end, flight, pulse.LifetimeSeconds);
                AddFireBlob(spawn, pulse.OwnerUnitId, Mathf.Sign(vx) * FireSurfaceStep, streamId: pulse.StreamId,
                    ignitionTurn: pulse.IgnitionTurn);
            }
        }

        private void SpawnFireBlob(ActiveTimedEffect effect)
        {
            var puddleId = ++_nextProjectileId;
            // Reference flame thrower ramps projectile power over the burst and
            // wobbles the angle slightly, so the fire lays down a strip instead
            // of pooling in a single point. Deterministic per blob index.
            var blobIndex = effect.SpawnedBlobs++;
            var totalBlobs = Mathf.Max(2, Mathf.RoundToInt(effect.StreamDurationSeconds / FireStreamSpawnIntervalSeconds));
            var ramp01 = Mathf.Clamp01(blobIndex / (float)(totalBlobs - 1));
            var speed = FireBlobSpeed * Mathf.Lerp(0.65f, 1.35f, ramp01);
            var jitterRadians = ((blobIndex % 3) - 1) * 2.5f * Mathf.Deg2Rad;
            var cos = Mathf.Cos(jitterRadians);
            var sin = Mathf.Sin(jitterRadians);
            var direction = new Vector2(
                effect.Direction.x * cos - effect.Direction.y * sin,
                effect.Direction.x * sin + effect.Direction.y * cos);
            var initialVelocity = direction * speed;
            var gravity = BattleWind.FlightAcceleration(ProjectileGravity, FireBlobGravityScale, _state.Wind?.Acceleration ?? 0f);
            TraceFireBlobTrajectory(
                effect.OwnerUnitId,
                effect.Origin,
                initialVelocity,
                gravity,
                true,
                out var endpoint,
                out var travelSeconds);
            var evolution = ResolveEvolutionFor(effect.TeamId, effect.Weapon);
            var puddleLifetime = FirePuddleLifetimeSeconds * evolution.FireGunBurnDurationMultiplier;
            var spawn = new FireBlobEvent(
                puddleId,
                effect.Weapon,
                effect.TeamId,
                effect.Origin,
                initialVelocity,
                gravity,
                endpoint,
                travelSeconds,
                puddleLifetime);
            var damageBudget = (blobIndex + 1) * effect.TotalDamage / totalBlobs
                - blobIndex * effect.TotalDamage / totalBlobs;
            AddFireBlob(spawn, effect.OwnerUnitId,
                Mathf.Lerp(-1f, 1f, (blobIndex * 5 % 11) / 10f) * Mathf.Sign(effect.Direction.x) * FireSurfaceStep,
                damageBudget,
                effect.StreamId, muzzlePulse: true);
        }

        private void AddFireBlob(FireBlobEvent spawn, string owner, float flowStep, int damage = 0, int streamId = 0,
            bool muzzlePulse = false, float launchDelay = 0f, int? ignitionTurn = null)
        {
            _activeFirePuddles.Add(new ActiveFirePuddle(spawn, owner, flowStep, damage, streamId, ignitionTurn ?? _state.Turn.TurnNumber)
                { IsMuzzlePulse = muzzlePulse, LaunchDelay = launchDelay });
            if (launchDelay <= 0f) FireBlobSpawned?.Invoke(spawn);
        }

        private void TraceFireBlobTrajectory(
            string ownerUnitId,
            Vector2 origin,
            Vector2 initialVelocity,
            Vector2 gravity,
            bool hitsUnits,
            out Vector2 impactPoint,
            out float travelSeconds)
        {
            const float traceStepSeconds = 1f / 60f;
            var position = origin;
            var velocity = initialVelocity;
            travelSeconds = 0f;

            while (travelSeconds < FireBlobMaxTravelSeconds)
            {
                velocity += gravity * traceStepSeconds;
                var next = position + velocity * traceStepSeconds;
                travelSeconds += traceStepSeconds;

                if (_terrain != null && _terrain.Grid.Raycast(position, next, out impactPoint))
                {
                    impactPoint = Vector2.MoveTowards(impactPoint, position, _terrain.Grid.CellSize.magnitude);
                    return;
                }

                if (hitsUnits && TryHitUnit(next, 0.08f, ownerUnitId, out impactPoint))
                {
                    return;
                }

                position = next;
                if (position.y < _settings.FallDeathY)
                {
                    break;
                }
            }

            impactPoint = position;
        }

        private sealed class StreamHit
        {
            public bool Boosted { get; set; }
            public int BaseDamage { get; set; }
            public int Total { get; set; }
        }

        private sealed class PendingOrbitalStrike
        {
            public PendingOrbitalStrike(BattleTeamId ownerTeam, string ownerUnitId, WeaponDefinition weapon, Vector2 target)
            {
                OwnerTeam = ownerTeam;
                OwnerUnitId = ownerUnitId;
                Weapon = weapon;
                Target = target;
            }

            public BattleTeamId OwnerTeam { get; }
            public string OwnerUnitId { get; }
            public WeaponDefinition Weapon { get; }
            public Vector2 Target { get; }
        }

        private enum ActiveTimedEffectKind
        {
            Drill,
            FireStream
        }

        private sealed class ActiveTimedEffect
        {
            private ActiveTimedEffect(
                ActiveTimedEffectKind kind,
                string ownerUnitId,
                BattleTeamId teamId,
                WeaponDefinition weapon,
                Vector2 origin,
                Vector2 direction,
                Vector2 targetPoint,
                float drillRange = 0f,
                TerrainMaterial drillPenetration = TerrainMaterial.Soil)
            {
                Kind = kind;
                OwnerUnitId = ownerUnitId;
                TeamId = teamId;
                Weapon = weapon;
                Origin = origin;
                Direction = direction.sqrMagnitude > 0.01f ? direction.normalized : Vector2.right;
                TargetPoint = targetPoint;
                DrillRange = Mathf.Max(0.25f, drillRange);
                DrillPenetration = drillPenetration;
            }

            public ActiveTimedEffectKind Kind { get; }
            public string OwnerUnitId { get; }
            public BattleTeamId TeamId { get; }
            public WeaponDefinition Weapon { get; }
            public Vector2 Origin { get; }
            public Vector2 Direction { get; }
            public Vector2 TargetPoint { get; }
            public float DrillRange { get; }
            public TerrainMaterial DrillPenetration { get; }
            public float Elapsed { get; set; }
            public float TickAccumulator { get; set; }
            public float TerrainTickAccumulator { get; set; }
            public int SpawnedBlobs { get; set; }
            public float StreamDurationSeconds { get; set; } = FireStreamDurationSeconds;

            public static ActiveTimedEffect Drill(
                string ownerUnitId,
                BattleTeamId teamId,
                WeaponDefinition weapon,
                Vector2 origin,
                Vector2 direction,
                float drillRange,
                TerrainMaterial drillPenetration)
            {
                return new ActiveTimedEffect(
                    ActiveTimedEffectKind.Drill,
                    ownerUnitId,
                    teamId,
                    weapon,
                    origin,
                    direction,
                    Vector2.zero,
                    drillRange,
                    drillPenetration);
            }

            public int StreamId { get; set; }
            public int TotalDamage { get; set; }

            public static ActiveTimedEffect FireStream(
                string ownerUnitId,
                BattleTeamId teamId,
                WeaponDefinition weapon,
                Vector2 origin,
                Vector2 direction,
                float streamDurationSeconds = FireStreamDurationSeconds)
            {
                return new ActiveTimedEffect(ActiveTimedEffectKind.FireStream, ownerUnitId, teamId, weapon, origin, direction, Vector2.zero)
                {
                    StreamDurationSeconds = streamDurationSeconds > 0f ? streamDurationSeconds : FireStreamDurationSeconds
                };
            }

        }

        private sealed class ActiveFirePuddle
        {
            public ActiveFirePuddle(
                FireBlobEvent spawn,
                string ownerUnitId,
                float flowStep,
                int damageBudget,
                int streamId,
                int ignitionTurn)
            {
                StreamId = streamId;
                IgnitionTurn = ignitionTurn;
                Spawn = spawn;
                OwnerUnitId = ownerUnitId;
                Point = spawn.ImpactPoint;
                FlowStep = flowStep;
                DelayRemaining = spawn.TravelSeconds;
                DamageBudget = Mathf.Max(0, damageBudget);
            }

            public int StreamId { get; }
            public int IgnitionTurn { get; }
            public FireBlobEvent Spawn { get; }
            public int Id => Spawn.PuddleId;
            public string OwnerUnitId { get; }
            public WeaponDefinition Weapon => Spawn.Weapon;
            public Vector2 Point { get; set; }
            public float FlowStep { get; set; }
            public Vector2? WetStart { get; set; }
            public float FallSpeed { get; set; }
            public float SurfaceAge { get; set; }
            public bool IsMuzzlePulse { get; set; }
            public float LaunchDelay { get; set; }
            public float NextScorch { get; set; }
            public float DelayRemaining { get; set; }
            public float LifetimeSeconds => Spawn.LifetimeSeconds;
            public float ContactBlend { get; set; }
            public float Elapsed { get; set; }
            public float TickAccumulator { get; set; }
            public float DamageTickAccumulator { get; set; }
            public int DamageBudget { get; }
            public int DamageTicksProcessed { get; private set; }
            public int DamageApplied { get; private set; }

            public int ConsumeDamageForTick()
            {
                var totalTicks = Mathf.Max(1, Mathf.CeilToInt(LifetimeSeconds / FirePuddleDamageTickSeconds));
                DamageTicksProcessed = Mathf.Min(totalTicks, DamageTicksProcessed + 1);
                var cumulativeBudget = Mathf.CeilToInt(
                    DamageBudget * DamageTicksProcessed / (float)totalTicks);
                var targetDamage = DamageTicksProcessed >= totalTicks
                    ? DamageBudget
                    : cumulativeBudget;
                var tickDamage = Mathf.Max(0, targetDamage - DamageApplied);
                DamageApplied += tickDamage;
                return tickDamage;
            }
        }
    }
}
