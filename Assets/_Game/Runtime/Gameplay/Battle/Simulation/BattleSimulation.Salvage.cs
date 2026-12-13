using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Motion;
using UnityEngine;

namespace Game.Gameplay.Battle.Simulation
{
    public sealed partial class BattleSimulation
    {
        // Contact points in the dock master's coordinate system, converted to world units.
        private static readonly Vector2 UpperLarvaDeck = new(-4.0625f, 0.02f);
        private static readonly Vector2 LowerLarvaDeck = new(-4.796875f, -4.70f);
        private const float LarvaHalfHeight = 0.22f;
        private int _salvagePlayerTurn;
        public Vector2? SalvageLarva { get; private set; }
        public event System.Action<Vector2, Vector2> LarvaEaten;

        public void EnableSalvageLarvae() => _salvagePlayerTurn = 1;

        private void AdvanceSalvageLarva()
        {
            if (_salvagePlayerTurn == 0 || _state.Turn.ActiveTeam != BattleTeamId.Player) return;
            SalvageLarva = null;
            _salvagePlayerTurn++;
            if (_salvagePlayerTurn != 2 && _salvagePlayerTurn != 4 && _salvagePlayerTurn != 6) return;
            var lower = _salvagePlayerTurn == 4;
            SalvageLarva = FindSupportedLarva(lower ? LowerLarvaDeck : UpperLarvaDeck)
                ?? FindSupportedLarva(lower ? UpperLarvaDeck : LowerLarvaDeck);
        }

        private Vector2? FindSupportedLarva(Vector2 anchor)
        {
            return _terrain.Grid.TryFindSurfaceBelow(anchor.x, anchor.y + 0.3f, 0.65f, out var y)
                ? new Vector2(anchor.x, y + LarvaHalfHeight) : null;
        }

        private void StepSalvageLarva()
        {
            if (SalvageLarva is not { } point) return;
            if (!_terrain.Grid.IsSolidWorld(point - Vector2.up * (LarvaHalfHeight + _terrain.Grid.CellSize.y * 0.55f)))
            {
                SalvageLarva = null;
                return;
            }
            var actor = GetActiveUnitOrNull();
            if (actor == null || actor.IsDefeated || actor.TeamId != BattleTeamId.Player) return;
            var motor = GetMotor(actor.UnitId);
            if (motor != null && Mathf.Abs(actor.Position.x - point.x) <= motor.Profile.HalfWidth + 0.36f
                && Mathf.Abs(actor.Position.y - point.y) <= motor.Profile.HalfHeight + 0.15f)
                ConsumeSalvageLarva(actor, 0.1f);
        }

        private void ConsumeSalvageLarva(BattleUnitState unit, float healthFraction)
        {
            SalvageLarva = null;
            if (IsUnitRepairJammed(unit.UnitId)) return;
            var restored = unit.RestoreHealth(Mathf.CeilToInt(unit.MaxHealth * healthFraction));
            if (restored > 0) HealthRestored?.Invoke(new HealthRestoredEvent(unit.Position, restored, unit.TeamId));
        }

        private static bool HeadTouchesLarva(Vector2 body, int facing, Vector2 point)
        {
            var nose = body + new Vector2(1.24f * facing, -0.2f);
            return Mathf.Abs(nose.x - point.x) <= 0.46f && Mathf.Abs(nose.y - point.y) <= 0.46f;
        }

        internal bool TryPlanLarvaWalk(float seconds, out int direction)
        {
            direction = 0;
            if (SalvageLarva is not { } point || !CanUseMovement()) return false;
            var actor = GetActiveUnitOrNull();
            if (actor == null || actor.TeamId != BattleTeamId.Opponent || actor.Health >= actor.MaxHealth
                || IsUnitRepairJammed(actor.UnitId)) return false;
            var motor = GetMotor(actor.UnitId);
            if (motor == null || !motor.IsStable) return false;
            direction = point.x >= actor.Position.x ? 1 : -1;
            var probe = new UnitMotor(_terrain.Grid, motor.Profile, actor.Position, _settings.FallDeathY);
            var dt = _settings.SimulationTickSeconds;
            for (var i = 0; i <= Mathf.FloorToInt(seconds / dt); i++)
            {
                if (HeadTouchesLarva(probe.Position, direction, point)) return true;
                if (probe.Walk(direction, dt * ResolveManualMovementFactor(actor.UnitId)) != WalkOutcome.Moved
                    || !probe.IsStable || IsHazardousForWalker(probe.Position)) break;
            }
            return false;
        }

        internal bool TryEatLarva(int facing)
        {
            var actor = GetActiveUnitOrNull();
            if (SalvageLarva is not { } point || actor == null || actor.TeamId != BattleTeamId.Opponent
                || actor.Health >= actor.MaxHealth || IsUnitRepairJammed(actor.UnitId)
                || !HeadTouchesLarva(actor.Position, facing, point)) return false;
            actor.SetFacing(facing);
            Walk(0, 0f);
            ConsumeSalvageLarva(actor, 0.15f);
            LarvaEaten?.Invoke(point, actor.Position);
            AdvanceTurnNow(TurnAdvanceReason.InstantActionCompleted);
            return true;
        }

        private bool HitSalvageLarva(Vector2 point, float radius)
        {
            if (SalvageLarva is not { } larva || Vector2.Distance(larva, point) > radius + LarvaHalfHeight) return false;
            SalvageLarva = null;
            return true;
        }
    }
}
