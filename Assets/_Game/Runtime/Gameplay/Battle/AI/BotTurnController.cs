using System.Collections.Generic;
using Game.Gameplay.Battle.AI.Ballistics;
using Game.Gameplay.Battle.AI.Movement;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Units;
using Game.Gameplay.Battle.Weapons;
using UnityEngine;

namespace Game.Gameplay.Battle.AI
{
    /// <summary>What the opponent bot is visibly doing, for HUD status text.</summary>
    public enum BotActivity
    {
        Idle,
        Repositioning,
        Aiming,
        Firing
    }

    /// <summary>
    /// Drives the opponent's turn as a small state machine: pick a position,
    /// walk there through the same movement commands the player uses, pause so
    /// the intent reads, then fire through <c>BattleSimulation.TryFire</c>. No
    /// scene, no input — the scene controller only ticks this and reflects
    /// <see cref="Activity"/>. Every step is bounded by a watchdog so a turn can
    /// never hang. Jumps arrive in Stage 4.
    /// </summary>
    public sealed class BotTurnController
    {
        private enum Phase
        {
            Idle,
            Feeding,
            Repositioning,
            RepositionJump,
            WaitStable,
            Aiming,
            Firing,
            Done
        }

        private const float MoveEpsilon = 0.15f;
        private const float StallTimeout = 0.35f;
        private int _feedingDirection;
        private int _feedingAttemptTurn = -1;
        private const float TurnHardCapSeconds = 12f;

        private readonly BattleSimulation _simulation;
        private readonly IBotShotPlanner _planner;
        private readonly BotPositionPlanner _positionPlanner;
        private readonly BotProfile _profile;
        private readonly IBotRandom _random;
        private readonly float _unitCollisionHalfWidth;
        private readonly CharacterArchetype _playerArchetype;
        private readonly CharacterArchetype _opponentArchetype;
        private readonly AimSettings _baseAimSettings;
        private readonly List<TrajectoryUnitBody> _bodies = new();

        private Phase _phase = Phase.Idle;
        private float _doneTimer;
        private const float DoneSettleSeconds = 0.6f;
        private float _aimTimer;
        private float _moveTimer;
        private float _stallTimer;
        private float _turnTimer;
        private float _lastMoveX;
        private float _targetX;
        private int _jumpDirection;
        private BotShotPlan? _plan;
        private float _controlTime;
        private bool _usedMobility;
        private bool _retreatChosen;
        private bool _secondNode;
        private bool _releasedCargo;
        private int _transferTurn = -1;
        private int _plannedTurn = -1;
        private Vector2 _scatteredTarget;
        private WeaponDefinition _weapon;
        private AimSettings _aimSettings;

        public BotTurnController(
            BattleSimulation simulation,
            IBotShotPlanner planner,
            BotPositionPlanner positionPlanner,
            BotProfile profile,
            IBotRandom random,
            float unitCollisionHalfWidth,
            CharacterArchetype playerArchetype,
            CharacterArchetype opponentArchetype,
            AimSettings baseAimSettings)
        {
            _simulation = simulation;
            _planner = new BotWeaponTactics(simulation, profile, planner);
            _positionPlanner = positionPlanner;
            _profile = profile;
            _random = random;
            _unitCollisionHalfWidth = unitCollisionHalfWidth;
            _playerArchetype = playerArchetype;
            _opponentArchetype = opponentArchetype;
            _baseAimSettings = baseAimSettings;
        }

        public BotActivity Activity { get; private set; } = BotActivity.Idle;
        public AimState? PlannedAim => _plan?.Aim;

        // --- Telemetry (for a debug overlay / balance tuning) -----------------
        public BotMoveKind LastMoveKind { get; private set; }
        public float LastPlanScore { get; private set; }
        public int LastPositionsConsidered { get; private set; }
        public double LastPlanningMilliseconds { get; private set; }

        public void Tick(float deltaTime)
        {
            var state = _simulation.State;
            if (_simulation.Result.IsFinished || state.Turn.ActiveTeam != BattleTeamId.Opponent)
            {
                ResetToIdle();
                return;
            }

            if (DriveCommittedAction(deltaTime)) return;

            // Wait for shots and knockback (and mid-move falls) to settle.
            if (_simulation.HasProjectilesInFlight || _simulation.HasActiveMotion)
            {
                return;
            }

            // A new opponent turn restarts the plan even though Tick is only
            // called during the opponent's turn, never in between.
            if (_phase != Phase.Idle && state.Turn.TurnNumber != _plannedTurn)
            {
                _phase = Phase.Idle;
            }

            if (_phase != Phase.Idle && _phase != Phase.Done)
            {
                _turnTimer += deltaTime;
                if (_turnTimer > TurnHardCapSeconds)
                {
                    ForceFire();
                    return;
                }
            }

            switch (_phase)
            {
                case Phase.Feeding:
                    if (_simulation.TryEatLarva(_feedingDirection))
                    {
                        ResetToIdle();
                        break;
                    }
                    _moveTimer += deltaTime;
                    if (!_simulation.SalvageLarva.HasValue || _moveTimer > _profile.MaxWalkBudgetSeconds
                        || _simulation.Walk(_feedingDirection, 0f) != BattleWalkOutcome.Moved)
                    {
                        _simulation.Walk(0, 0f);
                        BeginTurn(state);
                    }
                    break;
                case Phase.Idle:
                    BeginTurn(state);
                    break;
                case Phase.Repositioning:
                    StepReposition(deltaTime);
                    break;
                case Phase.RepositionJump:
                    _simulation.TryStartJump(_jumpDirection);
                    _phase = Phase.WaitStable;
                    break;
                case Phase.WaitStable:
                    _plan = PlanShotFromCurrent();
                    _aimTimer = _profile.ThinkPauseSeconds + _profile.AimPauseSeconds;
                    _phase = Phase.Aiming;
                    Activity = BotActivity.Aiming;
                    break;
                case Phase.Aiming:
                    _aimTimer -= deltaTime;
                    if (_aimTimer <= 0f)
                    {
                        _phase = Phase.Firing;
                    }

                    break;
                case Phase.Firing:
                    Execute();
                    _phase = Phase.Done;
                    _doneTimer = 0f;
                    break;
                case Phase.Done:
                    // A placement that does not end the turn (a mine, a guardian, a barrier) leaves the turn open:
                    // once everything has settled the bot ends it itself instead of waiting forever.
                    _doneTimer += deltaTime;
                    if (_doneTimer >= DoneSettleSeconds && !_simulation.HasPendingGroundAction && !_simulation.HasActiveWeaponEffect
                        && state.Turn.TurnNumber == _plannedTurn)
                    {
                        _simulation.AdvanceTurnDueToNoUsableWeapon();
                    }

                    break;
            }
        }

        private void BeginTurn(BattleState state)
        {
            _plannedTurn = state.Turn.TurnNumber;
            _simulation.BotCanRetreat = _profile.JumpEnabled;
            _usedMobility = false;
            _releasedCargo = false;
            _secondNode = false;
            _retreatChosen = false;
            _controlTime = 0f;
            _turnTimer = 0f;
            _plan = null;

            var unit = ActiveOpponentUnit();
            if (_feedingAttemptTurn != _plannedTurn && _simulation.TryPlanLarvaWalk(_profile.MaxWalkBudgetSeconds, out _feedingDirection))
            {
                _feedingAttemptTurn = _plannedTurn;
                _moveTimer = 0;
                _phase = Phase.Feeding;
                Activity = BotActivity.Repositioning;
                return;
            }
            if (unit == null || !_simulation.CanActiveUnitFire())
            {
                _phase = Phase.Firing; // Execute yields the turn.
                return;
            }

            var inventory = _simulation.ActiveInventory;
            if (inventory == null || !inventory.TrySelectNextUsable() || inventory.Selected == null)
            {
                _phase = Phase.Firing;
                return;
            }

            var target = SelectTarget(unit);
            if (target == null)
            {
                _phase = Phase.Firing;
                return;
            }

            _weapon = inventory.Selected;
            _aimSettings = _weapon.CreateAimSettings(_baseAimSettings);
            _scatteredTarget = TargetScatter.Apply(target.Position, unit.Position, _profile, _random);
            unit.SetFacing(target.Position.x >= unit.Position.x ? 1 : -1);

            _plan = PlanBestWeapon(unit.Position, BuildBodies(unit, target));
            if (_simulation.TryEscapeWeather(Mathf.Max(1.5f, _profile.MaxWalkBudgetSeconds), out var safeX))
            {
                LastMoveKind = BotMoveKind.Walk;
                _targetX = safeX;
                _moveTimer = _stallTimer = 0;
                _lastMoveX = unit.Position.x;
                _phase = Phase.Repositioning;
                Activity = BotActivity.Repositioning;
                return;
            }
            if (_profile.MovementEnabled && _simulation.CanUseMovement() && _positionPlanner != null && _plan?.Destination == null
                && (!_plan.HasValue || BotWeaponTactics.UsesProjectilePositionSearch(_weapon)))
            {
                var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                var decision = _positionPlanner.SelectPosition(
                    unit.Position, _scatteredTarget, target.Position, _weapon, _aimSettings, BuildBodies(unit, target),
                    unit.FacingDirectionX);
                stopwatch.Stop();
                LastPlanningMilliseconds = stopwatch.Elapsed.TotalMilliseconds;
                LastPositionsConsidered = _positionPlanner.LastCandidateCount;
                LastMoveKind = decision.Kind;
                switch (decision.Kind)
                {
                    case BotMoveKind.Walk:
                        _targetX = decision.Position.x;
                        _moveTimer = 0f;
                        _stallTimer = 0f;
                        _lastMoveX = unit.Position.x;
                        _phase = Phase.Repositioning;
                        Activity = BotActivity.Repositioning;
                        return;
                    case BotMoveKind.Jump:
                        _jumpDirection = decision.JumpDirection;
                        _phase = Phase.RepositionJump;
                        Activity = BotActivity.Repositioning;
                        return;
                }
            }

            LastMoveKind = BotMoveKind.Stay;
            _plan ??= PlanShotFromCurrent();
            _aimTimer = _profile.ThinkPauseSeconds + _profile.AimPauseSeconds;
            _phase = Phase.Aiming;
            Activity = BotActivity.Aiming;
        }

        private void StepReposition(float deltaTime)
        {
            var unit = ActiveOpponentUnit();
            if (unit == null)
            {
                _simulation.Walk(0, 0f);
                _phase = Phase.Firing;
                return;
            }

            _moveTimer += deltaTime;

            // Stall detector: barely moving for a while means blocked — stop.
            if (Mathf.Abs(unit.Position.x - _lastMoveX) < 0.01f)
            {
                _stallTimer += deltaTime;
            }
            else
            {
                _stallTimer = 0f;
                _lastMoveX = unit.Position.x;
            }

            var arrived = Mathf.Abs(_targetX - unit.Position.x) <= MoveEpsilon;
            var budget = _simulation.Front?.Warning == true || _simulation.Rain != null || _simulation.Meteors?.Warning == true
                ? Mathf.Max(1.5f,_profile.MaxWalkBudgetSeconds) : _profile.MaxWalkBudgetSeconds;
            var exhausted = _moveTimer > budget + 1f || _stallTimer > StallTimeout;
            if (arrived || exhausted)
            {
                _simulation.Walk(0, 0f);
                _phase = Phase.WaitStable;
                return;
            }

            var direction = _targetX > unit.Position.x ? 1 : -1;
            if (_simulation.Walk(direction, 0f) == BattleWalkOutcome.NotAllowed)
            {
                _simulation.Walk(0, 0f);
                _phase = Phase.WaitStable;
            }
        }

        private void ForceFire()
        {
            _simulation.Walk(0, 0f);
            _plan ??= PlanShotFromCurrent();
            Execute();
            _phase = Phase.Done;
            _doneTimer = 0f;
        }

        private void Execute()
        {
            if (_plan.HasValue)
            {
                var plan = _plan.Value;
                var shooter = ActiveOpponentUnit();
                var enemy = shooter == null ? null : SelectTarget(shooter);
                if (enemy != null) shooter.SetFacing(enemy.Position.x >= shooter.Position.x ? 1 : -1);
                if (BattleSimulation.IsMarkedStrikeWeapon(_weapon))
                {
                    var actor = ActiveOpponentUnit();
                    var target = actor == null ? null : SelectTarget(actor);
                    if (target == null || !_simulation.TryMarkActiveOrbitalTarget(target.Position)) return;
                }
                if (_weapon.WeaponId == "weapon.turn-transfer") _transferTurn = _plannedTurn;
                Activity = BotActivity.Firing;
                _simulation.TryFire(plan.Aim);
                return;
            }

            _simulation.AdvanceTurnDueToNoUsableWeapon();
        }

        private BotShotPlan? PlanShotFromCurrent()
        {
            var unit = ActiveOpponentUnit();
            if (unit == null || _weapon == null || !_simulation.CanActiveUnitFire())
            {
                return null;
            }

            var target = SelectTarget(unit);
            if (target == null)
            {
                return null;
            }

            var bodies = BuildBodies(unit, target);
            var plan = PlanBestWeapon(unit.Position, bodies);
            if (plan != null)
            {
                LastPlanScore = plan.Value.Score;
                return plan;
            }

            return null;
        }

        /// <summary>
        /// Hard-difficulty weapon choice: plan a shot with every usable weapon
        /// from the given origin and keep the one with the best expected value
        /// (hit likelihood x damage), leaving that weapon selected so the fired
        /// shot matches the plan.
        /// </summary>
        private BotShotPlan? PlanBestWeapon(Vector2 origin, IReadOnlyList<TrajectoryUnitBody> bodies)
        {
            var inventory = _simulation.ActiveInventory;
            if (inventory == null || inventory.Count == 0)
            {
                return _planner.PlanShot(new BotShotContext(origin, _scatteredTarget, _weapon, _aimSettings, bodies));
            }

            var bestIndex = inventory.SelectedIndex;
            BotShotPlan? bestPlan = null;
            var bestValue = float.NegativeInfinity;

            for (var i = 0; i < inventory.Count; i++)
            {
                inventory.Select(i);
                if (!inventory.CanFireSelected || !BattleSimulation.IsBattleMechanicAvailable(inventory.Selected)
                    || !_simulation.CanActiveUnitUseWeapon(inventory.Selected))
                {
                    continue;
                }

                var weapon = inventory.Selected;
                if (_usedMobility && weapon.Role == WeaponRole.MovementTool
                    || _transferTurn == _plannedTurn && weapon.WeaponId == "weapon.turn-transfer") continue;
                var aimSettings = weapon.CreateAimSettings(_baseAimSettings);
                var plan = _planner.PlanShot(new BotShotContext(origin, _scatteredTarget, weapon, aimSettings, bodies));
                if (plan == null)
                {
                    continue;
                }

                var expectedValue = plan.Value.Score;
                if (bestPlan == null || expectedValue > bestValue)
                {
                    bestValue = expectedValue;
                    bestPlan = plan;
                    bestIndex = i;
                }
            }

            inventory.Select(bestIndex);
            if (bestPlan != null)
            {
                _weapon = inventory.Selected;
                _aimSettings = _weapon.CreateAimSettings(_baseAimSettings);
            }

            if (bestPlan.HasValue) LastPlanScore = bestPlan.Value.Score;
            return bestPlan;
        }

        private bool DriveCommittedAction(float dt)
        {
            if (_phase != Phase.Done || !_plan.HasValue || _simulation.State.Turn.TurnNumber != _plannedTurn)
                return false;
            var actor = ActiveOpponentUnit();
            var target = actor == null ? null : SelectTarget(actor);
            if (target == null) return false;
            var plan = _plan.Value;
            _controlTime += dt;
            var destination = plan.Destination ?? target.Position;
            if (_simulation.HasTurnTransferSelection)
            {
                _simulation.TryFire(plan.Aim);
                _phase = Phase.Idle;
                return true;
            }
            if (_simulation.HasPlayerCopter)
            {
                var copter = _simulation.Projectiles[0];
                if (!_simulation.HasPlayerBomberCopter && !_simulation.CopterHasCargo
                    && !_releasedCargo && _simulation.TryFindCarrierPayload(copter.Position, out var payload))
                {
                    destination = payload;
                }
                else
                {
                    destination = _simulation.HasPlayerBomberCopter
                        ? _simulation.BombReleasePoint(target.Position)
                        : target.Position + Vector2.up * 2f;
                }
                var heading = destination - copter.Position;
                if (_simulation.Terrain.Grid.Raycast(copter.Position, copter.Position + heading.normalized * 0.65f, out _))
                    heading = Vector2.up;
                _simulation.SetControlledProjectileInput(heading);
                if (_controlTime >= 0.4f && Vector2.Distance(copter.Position, destination) < 0.55f)
                {
                    var hadCargo = _simulation.CopterHasCargo;
                    if (_simulation.HasPlayerBomberCopter || !_releasedCargo) _simulation.TryFire(plan.Aim);
                    _releasedCargo |= hadCargo && !_simulation.CopterHasCargo;
                    _controlTime = 0f;
                }
                return true;
            }
            if (_simulation.HasPlayerBoost)
            {
                var dx = destination.x - actor.Position.x;
                var horizontal = Mathf.Abs(dx) > 0.15f ? (dx > 0f ? 1 : -1) : 0;
                var needsLift = _simulation.NeedsFlightClearance(horizontal) || actor.Position.y < destination.y;
                _simulation.SetBoostInput(horizontal, needsLift ? 1 : 0);
                if (Mathf.Abs(dx) < 0.45f || _controlTime > 2.4f)
                {
                    _simulation.TryFire(plan.Aim);
                    _usedMobility = true;
                    _phase = Phase.WaitStable;
                }
                return true;
            }
            if (_simulation.HasActiveControlledProjectile && _simulation.Projectiles.Count > 0)
            {
                _simulation.SetControlledProjectileInput(target.Position - _simulation.Projectiles[0].Position);
                return true;
            }
            if (plan.WeaponId == "weapon.hopping-grenade" && _simulation.CanContinueHoppingGrenade())
            {
                foreach (var projectile in _simulation.Projectiles)
                    if (projectile.IsRestingFuse && Vector2.Distance(projectile.Position, target.Position) > _weapon.ImpactRadius)
                    {
                        _simulation.TryFire(new AimState(projectile.Position, (target.Position - projectile.Position).normalized, _weapon.MinPower, true));
                        break;
                    }
                return true;
            }
            if (_simulation.IsActiveSkyHookArming && _profile.MovementEnabled)
            {
                if (!_retreatChosen && _positionPlanner != null)
                {
                    _targetX = _positionPlanner.ChooseCover(actor.Position, target.Position, _simulation);
                    _retreatChosen = true;
                }
                var dx = _targetX - actor.Position.x;
                _simulation.Walk(Mathf.Abs(dx) > MoveEpsilon ? (dx > 0f ? 1 : -1) : 0, 0f);
                return true;
            }
            if (plan.WeaponId == "weapon.laser-fence" && !_simulation.HasProjectilesInFlight
                && _simulation.CanContinueLaserFenceDeploymentThisTurn()
                && _controlTime > 0.45f && !_secondNode)
            {
                _secondNode = true;
                if (_simulation.TryPlanFenceNode(actor.Position, target.Position, _weapon, true, out var second))
                    _simulation.TryFire(second);
                return true;
            }
            if (plan.Destination.HasValue && plan.WeaponId is "weapon.c4" or "weapon.mine" or "weapon.spider-mine")
            {
                var dx = destination.x - actor.Position.x;
                if (Mathf.Abs(dx) > MoveEpsilon && _controlTime < 3f)
                {
                    Activity = BotActivity.Repositioning;
                    _simulation.Walk(dx > 0 ? 1 : -1, 0f);
                    return true;
                }
                _simulation.Walk(0, 0f);
                if (_simulation.HasPendingGroundAction) return true;
            }
            if (_simulation.IsPlayerRetreatActive)
            {
                if (_profile.JumpEnabled && _positionPlanner != null && !_retreatChosen)
                {
                    _retreatChosen = true;
                    _targetX = _positionPlanner.ChooseCover(actor.Position, target.Position, _simulation);
                }
                if (_retreatChosen)
                {
                    var dx = _targetX - actor.Position.x;
                    _simulation.Walk(Mathf.Abs(dx) > MoveEpsilon ? (dx > 0f ? 1 : -1) : 0, 0f);
                }
                return true;
            }
            return false;
        }

        private BattleUnitState ActiveOpponentUnit()
        {
            var activeUnitId = _simulation.State.Turn.ActiveUnitId;
            if (string.IsNullOrEmpty(activeUnitId))
            {
                return null;
            }

            var unit = _simulation.State.GetUnit(activeUnitId);
            return unit != null && !unit.IsDefeated && unit.TeamId == BattleTeamId.Opponent ? unit : null;
        }

        private BattleUnitState SelectTarget(BattleUnitState from)
        {
            BattleUnitState best = null;
            var bestDistanceSq = float.PositiveInfinity;
            foreach (var candidate in _simulation.State.GetLivingUnits(BattleTeamId.Player))
            {
                var distanceSq = (candidate.Position - from.Position).sqrMagnitude;
                if (distanceSq < bestDistanceSq)
                {
                    bestDistanceSq = distanceSq;
                    best = candidate;
                }
            }

            return best;
        }

        private IReadOnlyList<TrajectoryUnitBody> BuildBodies(BattleUnitState owner, BattleUnitState target)
        {
            _bodies.Clear();
            foreach (var team in _simulation.State.Teams)
            {
                var archetype = ArchetypeFor(team.TeamId);
                var halfHeight = archetype.BodyHeight * 0.5f;
                foreach (var unit in team.Units)
                {
                    if (unit == null || unit.IsDefeated || unit.UnitId == owner.UnitId)
                    {
                        continue;
                    }

                    _bodies.Add(new TrajectoryUnitBody(
                        unit.Position,
                        _unitCollisionHalfWidth * archetype.BodyWidthScale,
                        halfHeight,
                        isAlly: unit.TeamId == owner.TeamId,
                        isTarget: target != null && unit.UnitId == target.UnitId));
                }
            }

            return _bodies;
        }

        private CharacterArchetype ArchetypeFor(BattleTeamId teamId)
        {
            return teamId == BattleTeamId.Player ? _playerArchetype : _opponentArchetype;
        }

        private void ResetToIdle()
        {
            if (_phase != Phase.Idle)
            {
                _simulation.Walk(0, 0f);
            }

            _phase = Phase.Idle;
            Activity = BotActivity.Idle;
        }
    }
}
