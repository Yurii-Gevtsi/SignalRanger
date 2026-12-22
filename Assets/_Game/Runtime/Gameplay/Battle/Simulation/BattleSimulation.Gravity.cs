using Game.Gameplay.Battle.Domain;

namespace Game.Gameplay.Battle.Simulation
{
    public sealed partial class BattleSimulation
    {
        private TurnAdvanceReason? _pendingGravityTurn;
        internal bool ResolvingEnvironment => _pendingGravityTurn.HasValue || Meteors?.Resolving == true;

        private bool WaitForGravityLanding(TurnAdvanceReason reason)
        {
            if (!_state.Gravity.Active || _state.Turn.TurnNumber % 2 != 0 ||
                _state.Gravity.NextLevel == _state.Gravity.Level) return false;

            // Let go of controls before checking the ground, even when the timer ended on a rope.
            ReleaseTurnControls();
            if (!HasActiveMotion && !HasProjectilesInFlight && !HasPendingGroundAction && !HasActiveWeaponEffect)
                return false;
            _pendingGravityTurn = reason;
            return true;
        }

        private void FinishGravityLanding()
        {
            if (_pendingGravityTurn is not { } reason || HasActiveMotion || HasProjectilesInFlight ||
                HasPendingGroundAction || HasUnsettledWeapon) return;
            _pendingGravityTurn = null;
            _state.Raid?.SettlePods();
            _state.Raid?.Observe(true);
            ResolveBattleAfterMotion();
            if (!Result.IsFinished) BeginNextTeam(reason);
        }

        public void EnableGravity(uint seed, bool steady = false)
        {
            if (_state.Wind != null || Front != null || Rain != null || Meteors != null || _state.Gravity.Active) return;
            _state.Gravity.Start(seed, steady, _state.Turn.TurnNumber);
        }

        internal void StepRangeGravity()
        {
            if (!_stationaryTarget || Result.IsFinished || HasActiveMotion || HasProjectilesInFlight ||
                HasPendingGroundAction || HasActiveWeaponEffect || _ropeTraversal != null || HasPlayerCopter ||
                _boost != null || Front != null && !Front.Warning && Front.Age < 4) return;
            Front = null;
            Rain = null;
            Meteors = null;
            var gravity = _state.Gravity;
            // On the range expose each distinct state once per loop.
            uint phase = !gravity.Active || gravity.Level > 0 ? 0u : gravity.Level < 0 ? 1u : 2u;
            gravity.Start(phase, true, _state.Turn.TurnNumber);
            UnitsMoved?.Invoke();
        }
    }
}
