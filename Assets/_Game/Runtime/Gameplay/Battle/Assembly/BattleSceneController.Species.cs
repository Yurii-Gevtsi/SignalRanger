using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Runtime;
using UnityEngine;

namespace Game.Gameplay.Battle.Assembly
{
    public sealed partial class BattleSceneController
    {
        private SpeciesSignals _signals;
        private SpeciesSignals Signals
        {
            get
            {
                if (_signals) return _signals;
                _signals = new GameObject("Species signals").AddComponent<SpeciesSignals>();
                _signals.Initialize(_aimLine.sharedMaterial);
                return _signals;
            }
        }

        private void OnRobotDischarged(BattleUnitState robot, BattleUnitState target)
        {
            foreach (var presenter in _unitPresenters)
                if (presenter.State == robot) presenter.View.PlayDamageExpression();
            Signals.Pulse(robot, target);
        }

        private void UpdateSpeciesVisuals()
        {
            if (_simulation.Embers.Count > 0 && !_surfaceFireVisual) EnsureSurfaceFireVisual();
            foreach (var presenter in _unitPresenters)
            {
                var unit = presenter.State;
                if (unit.IsDefeated) continue;
                if (unit.Species == "alien")
                {
                    var h = ArchetypeFor(unit.TeamId).BodyHeight;
                    presenter.View.SetRegenerationGlow(unit.SpeciesFlash);
                    bool grip = _simulation.IsClimbing && unit.UnitId == _battleState.Turn.ActiveUnitId;
                    float left = _simulation.ClimbRemaining;
                    if (grip) Signals.DrawGrip(unit.Position, h, unit.FacingDirectionX, left);
                    if (unit.FallingFromWall)
                        Signals.DrawFall(unit.Position - Vector2.right * (unit.FacingDirectionX * h * Game.Core.RoundFighterRig.WallClearance),
                            h, unit.FacingDirectionX);
                }
                if (unit.Species == "robot" && unit.SpeciesFlash > 0 && presenter.View.Fighter)
                    Signals.QueueImpulse(presenter.View.Fighter, unit.SpeciesFlash);
            }
        }
    }
}
