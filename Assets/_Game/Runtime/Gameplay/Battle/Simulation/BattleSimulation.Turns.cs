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
        /// Ends the active turn without an action, the same way the turn timer does.
        /// Used when a combatant gives their turn up explicitly - a remote player
        /// passing, or a battle being resynchronised past a turn nobody completed.
        /// </summary>
        public void EndActiveTurn()
        {
            if (_stationaryTarget || Result.IsFinished || ResolvingEnvironment || GetActiveUnitOrNull() == null)
            {
                return;
            }

            EndPlayerTurnFromTimer();
        }

        public bool CanDisableRelay => !Result.IsFinished && _state.Turn.ActiveTeam == BattleTeamId.Player
            && !IsAttackCommitted && !HasActiveMotion && !HasProjectilesInFlight && !HasActiveWeaponEffect
            && !HasPendingGroundAction && !CanContinueRepeatedShot && !HasPlayerCopter && _boost == null
            && _turnTransfer == null && _playerMovement.HasTimeRemaining && CanActiveUnitFire()
            && _state.Raid?.NearRelay == true;

        public bool TryDisableRelay()
        {
            if (!CanDisableRelay) return false;
            _state.Raid.DisableRelay();
            _turnService.SpendAction(_state);
            AdvanceTurnOrStartRetreat(TurnAdvanceReason.InstantActionCompleted);
            return true;
        }

        private void OnRaidDetonation(Vector2 p, bool pod)
        {
            if (!pod) return;
            ApplyTerrainCrater(p,1.15f,BattleTeamId.Player);
            foreach (var team in _state.Teams)
            foreach (var unit in team.Units)
            {
                var delta = unit.Position - p;
                float force = 1f - delta.magnitude / 2.1f;
                if (unit.IsDefeated || force <= 0) continue;
                ApplyDamage(unit,Mathf.CeilToInt(35 * force),"raid.pod",BattleTeamId.Player);
                GetMotor(unit.UnitId)?.AddImpulse((delta.normalized + Vector2.up * .8f) * (force * 6));
            }
            WakeUnitsWithoutSupport();
        }

        public void AdvanceTurnDueToNoUsableWeapon()
        {
            if (_stationaryTarget || ResolvingEnvironment) return;
            ProcessPoisonForEndingActiveTurn();
            ProcessElementalForEndingActiveTurn(_chillEffects);
            ProcessElementalForEndingActiveTurn(_fireEffects);
            ProcessElementalForEndingActiveTurn(_electricEffects);
            ProcessRepairJammerForEndingActiveTurn();
            ProcessVirusForEndingActiveTurn();
            ProcessSelfDestructForEndingActiveTurn();
            ConsumeDisorientationForActiveTurn();
            ConsumeFreezeForActiveTurn();
            ConsumeAimJamForActiveTurn();
            ConsumeEmpStunForActiveTurn();
            ExpireGroundersForEndingTurn();
            FinishSpeciesTurn();
            if (Result.IsFinished) return;
            AdvanceTeam(TurnAdvanceReason.OpponentSkippedNoUsableWeapon);
        }

        /// <summary>
        /// Ends the acting team's turn. The player gets the movement-only
        /// retreat window first (bounded by the turn timer); the bot hands the
        /// turn over immediately.
        /// </summary>
        private void AdvanceTurnOrStartRetreat(TurnAdvanceReason reason)
        {
            if (_shockPending) return;
            if (_weaponAuditRange && _state.Turn.ActiveTeam == BattleTeamId.Player)
            {
                // Resolve the physical action normally, then rearm its owner in the same turn.
                // Marked strikes and explicit passes still use the regular turn boundary.
                RearmActiveTurn();
                return;
            }
            if (_state.Turn.ActiveTeam == BattleTeamId.Player || _humanOpponent || BotCanRetreat)
            {
                var retreat = _humanOpponent || _state.Turn.ActiveTeam == BattleTeamId.Opponent
                    ? RetreatSeconds
                    : Mathf.Min(RetreatSeconds, _playerMovement.RemainingTurnSeconds);
                if (retreat > 0.01f)
                {
                    // Instant utilities (C4, heal) reach here without a spent
                    // action; spending it here keeps TryFire blocked while
                    // movement stays allowed via IsPlayerRetreatActive.
                    _turnService.SpendAction(_state);
                    _retreatRemaining = retreat;
                    _pendingRetreatReason = reason;
                    UnitsMoved?.Invoke();
                    return;
                }
            }

            AdvanceTurnNow(reason);
        }

        private void AdvanceTurnNow(TurnAdvanceReason reason)
        {
            if (ResolvingEnvironment) return;
            if (_stationaryTarget)
            {
                if (_shockPending) FinishSpeciesTurn();
                RearmActiveTurn();
                LaunchPendingOrbitalStrikeIfDue();
                return;
            }

            ProcessPoisonForEndingActiveTurn();
            ProcessElementalForEndingActiveTurn(_chillEffects);
            ProcessElementalForEndingActiveTurn(_fireEffects);
            ProcessElementalForEndingActiveTurn(_electricEffects);
            ProcessRepairJammerForEndingActiveTurn();
            ProcessVirusForEndingActiveTurn();
            ProcessSelfDestructForEndingActiveTurn();
            ConsumeDisorientationForActiveTurn();
            ConsumeFreezeForActiveTurn();
            ConsumeAimJamForActiveTurn();
            ConsumeEmpStunForActiveTurn();
            ExpireGroundersForEndingTurn();
            FinishSpeciesTurn();
            if (Result.IsFinished) return;
            AdvanceTeam(reason);
        }

        private void BeginNextTeam(TurnAdvanceReason reason)
        {
            _turnService.AdvanceTurn(_state);
            _turnSequence++;
            ResetMotionForNewTurn();
            ProcessRepairEffectsForActiveTurn();
            ProcessBurnForActiveTurn();
            ProcessEmpWeakenForActiveTurn();
            PublishNewTurn(reason);
        }

        private void RearmActiveTurn()
        {
            var turn = _state.Turn;
            _state.SetTurn(new TurnState(turn.ActiveTeam, turn.ActiveUnitId, turn.TurnNumber, false));
            ResetMotionForNewTurn();
            UnitsMoved?.Invoke();
        }

        private void StepRetreat(float deltaTime)
        {
            if (_retreatRemaining <= 0f || Result.IsFinished)
            {
                return;
            }

            _retreatRemaining -= deltaTime;
            if (_retreatRemaining <= 0f)
            {
                _retreatRemaining = -1f;
                AdvanceTurnNow(_pendingRetreatReason);
            }
        }

        private void ReleaseTurnControls()
        {
            _turnTransfer = null;
            EndBoost();
            if (_ropeTraversal != null)
            {
                _ropeTraversal.Detach(GetMotor(_ropeTraversal.OwnerUnitId));
                _ropeTraversal = null;
            }
            _walkIntentDirection = 0;
            _retreatRemaining = -1f;
        }

        private void ResetMotionForNewTurn()
        {
            ReleaseTurnControls();
            _controlledProjectileInput = Vector2.zero;
            if (_projectiles.Count == 0)
            {
                _controlledProjectileId = -1;
            }
            _repeatedShotsThisTurn = 0;
            _repeatedShotWeapon = null;
            _minesDeployedThisTurn = 0;
            _laserFenceNodesDeployedThisTurn = 0;
            _activeShotEndsTurn = true;
            foreach (var motor in _motors.Values)
            {
                motor.ResetWalk();
            }

            _playerMovement.Reset(_settings.PlayerTurnDurationSeconds);
        }

        /// <summary>
        /// First press of the turn transfer: the choice opens on the nearest living ally on the side the droid faces
        /// (or the nearest one). Without an ally nothing happens and nothing is spent.
        /// </summary>
        private BattleFireResult BeginTurnTransfer(BattleUnitState unit, WeaponInventoryRuntime inventory, WeaponDefinition weapon)
        {
            if (!inventory.CanFireSelected)
            {
                return new BattleFireResult(BattleFireOutcome.OutOfAmmo, unit.TeamId, weapon);
            }

            BattleUnitState best = null;
            var bestScore = float.PositiveInfinity;
            foreach (var ally in _state.GetTeam(unit.TeamId).Units)
            {
                if (ally == null || ally.IsDefeated || ally.UnitId == unit.UnitId)
                {
                    continue;
                }

                var dx = ally.Position.x - unit.Position.x;
                var onFacingSide = Mathf.Sign(dx) == Mathf.Sign(unit.FacingDirectionX == 0 ? 1 : unit.FacingDirectionX);
                var score = Mathf.Abs(dx) + (onFacingSide ? 0f : 1000f);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = ally;
                }
            }

            if (best == null)
            {
                return new BattleFireResult(BattleFireOutcome.Blocked, unit.TeamId, weapon);
            }

            _turnTransfer = new TurnTransferSelection(unit.UnitId, weapon, best.UnitId);
            UnitsMoved?.Invoke();
            return new BattleFireResult(BattleFireOutcome.UtilityUsed, unit.TeamId, weapon, best.Position);
        }

        private bool HasLivingAllyOfActiveUnit()
        {
            foreach (var ally in _state.GetTeam(_state.Turn.ActiveTeam).Units)
            {
                if (ally != null && !ally.IsDefeated && ally.UnitId != _state.Turn.ActiveUnitId)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Left/right browses the allies one by one in that direction from the current choice.</summary>
        public bool SelectTurnTransferTarget(int direction)
        {
            if (!HasTurnTransferSelection || direction == 0)
            {
                return false;
            }

            var current = FindUnit(_turnTransfer.TargetUnitId);
            var owner = FindUnit(_turnTransfer.OwnerUnitId);
            var originX = current?.Position.x ?? owner?.Position.x ?? 0f;
            BattleUnitState best = null;
            var bestDistance = float.PositiveInfinity;
            foreach (var ally in _state.GetTeam(owner?.TeamId ?? _state.Turn.ActiveTeam).Units)
            {
                if (ally == null || ally.IsDefeated || ally.UnitId == _turnTransfer.OwnerUnitId
                    || ally.UnitId == _turnTransfer.TargetUnitId)
                {
                    continue;
                }

                var dx = ally.Position.x - originX;
                if (Mathf.Sign(dx) != Mathf.Sign(direction) || Mathf.Abs(dx) >= bestDistance)
                {
                    continue;
                }

                bestDistance = Mathf.Abs(dx);
                best = ally;
            }

            if (best == null)
            {
                return false;
            }

            _turnTransfer.TargetUnitId = best.UnitId;
            UnitsMoved?.Invoke();
            return true;
        }

        /// <summary>Changing the weapon closes an unconfirmed choice; nothing was spent.</summary>
        public void CancelTurnTransfer()
        {
            _turnTransfer = null;
        }

        /// <summary>
        /// Second press: the charge is spent and the chosen ally continues the same turn with the time that is left.
        /// The turn does not end, no status ticks and the action is still available.
        /// </summary>
        private BattleFireResult ConfirmTurnTransfer()
        {
            var selection = _turnTransfer;
            _turnTransfer = null;
            var owner = FindUnit(selection.OwnerUnitId);
            var target = FindUnit(selection.TargetUnitId);
            var inventory = owner != null ? GetInventoryFor(owner.TeamId) : null;
            if (owner == null || target == null || target.IsDefeated || inventory == null
                || inventory.Selected?.WeaponId != TurnTransferWeaponId || !inventory.TryConsumeSelectedAmmo())
            {
                return new BattleFireResult(BattleFireOutcome.Blocked, _state.Turn.ActiveTeam, selection.Weapon);
            }

            _walkIntentDirection = 0;
            if (!_turnService.TransferTurn(_state, target.UnitId))
            {
                return new BattleFireResult(BattleFireOutcome.Blocked, _state.Turn.ActiveTeam, selection.Weapon);
            }

            SeedRobotContacts();
            ShotFired?.Invoke(owner.TeamId, selection.Weapon, false);
            TurnTransferred?.Invoke(owner.UnitId, target.UnitId);
            UnitsMoved?.Invoke();
            return new BattleFireResult(BattleFireOutcome.UtilityUsed, owner.TeamId, selection.Weapon, target.Position);
        }

        private sealed class TurnTransferSelection
        {
            public TurnTransferSelection(string ownerUnitId, WeaponDefinition weapon, string targetUnitId)
            {
                OwnerUnitId = ownerUnitId;
                Weapon = weapon;
                TargetUnitId = targetUnitId;
            }

            public string OwnerUnitId { get; }
            public WeaponDefinition Weapon { get; }
            public string TargetUnitId { get; set; }
        }

        private void EndPlayerTurnFromTimer()
        {
            _walkIntentDirection = 0;
            _orbitalTargetMarker = null;
            ProcessPoisonForEndingActiveTurn();
            ProcessElementalForEndingActiveTurn(_chillEffects);
            ProcessElementalForEndingActiveTurn(_fireEffects);
            ProcessElementalForEndingActiveTurn(_electricEffects);
            ProcessRepairJammerForEndingActiveTurn();
            ProcessVirusForEndingActiveTurn();
            ProcessSelfDestructForEndingActiveTurn();
            ConsumeDisorientationForActiveTurn();
            ConsumeFreezeForActiveTurn();
            ConsumeAimJamForActiveTurn();
            ConsumeEmpStunForActiveTurn();
            ExpireGroundersForEndingTurn();
            FinishSpeciesTurn();
            if (Result.IsFinished) return;
            AdvanceTeam(TurnAdvanceReason.PlayerTimerExpired);
        }

        private void AdvanceTeam(TurnAdvanceReason reason)
        {
            if (_state.Raid != null)
            {
                _state.Raid.EndTeamTurn();
                Result = BattleResultEvaluator.Evaluate(_state);
                if (Result.IsFinished)
                {
                    BattleFinished?.Invoke(Result, BattleFinishReason.InstantActionCompleted);
                    return;
                }
            }
            if (Front != null && !AdvanceFrost()) return;
            if (Rain != null && !AdvanceRain(GetActiveUnitOrNull())) return;
            if (Meteors != null && AdvanceMeteors(reason)) return;
            if (WaitForGravityLanding(reason)) return;
            BeginNextTeam(reason);
        }

        private void PublishNewTurn(TurnAdvanceReason reason)
        {
            ResetSpeciesTurn();
            AdvanceSalvageLarva();
            LaunchPendingOrbitalStrikeIfDue();
            RefreshHunterCage();
            TurnAdvanced?.Invoke(_state.Turn.ActiveTeam, reason);
            UnitsMoved?.Invoke();
        }

        public void AdvancePlayerTurnClock(float elapsedSeconds)
        {
            if (_weaponAuditRange || _state.Turn.ActiveTeam != BattleTeamId.Player || Result.IsFinished || ResolvingEnvironment)
            {
                return;
            }

            _playerMovement.Tick(elapsedSeconds);
            // The deadline blocks new actions. An already launched shot or fuse
            // still resolves for the player who started it.
            if (!_playerMovement.HasTimeRemaining && !_state.Turn.ActionSpent
                && !HasProjectilesInFlight && !HasPendingGroundAction && !HasActiveWeaponEffect)
            {
                EndPlayerTurnFromTimer();
            }
        }

        public bool Forfeit(BattleTeamId leavingTeam)
        {
            if (Result.IsFinished || leavingTeam is not (BattleTeamId.Player or BattleTeamId.Opponent))
            {
                return false;
            }

            var winner = leavingTeam == BattleTeamId.Player ? BattleTeamId.Opponent : BattleTeamId.Player;
            Result = BattleResult.Win(winner);
            BattleFinished?.Invoke(Result, BattleFinishReason.Forfeit);
            return true;
        }
    }
}
