using System.Collections.Generic;
using Game.Gameplay.Battle.Domain;
using UnityEngine;

namespace Game.Gameplay.Battle.Simulation
{
    public sealed partial class BattleSimulation
    {
        private readonly List<Vector2> _reserveArenaMineSites = new();

        public void ConfigureArenaMines(BattleUnitState owner, IEnumerable<Vector2> initialSites,
            IEnumerable<Vector2> reserveSites)
        {
            foreach (var site in initialSites)
            {
                if (TryResolveArenaMineSite(site, out var position))
                    PlaceArenaMine(owner, position);
            }
            _reserveArenaMineSites.AddRange(reserveSites);
        }

        public bool TryDeployReserveArenaMine()
        {
            if (_reserveArenaMineSites.Count == 0 || _state.Turn.ActiveTeam != BattleTeamId.Opponent
                || _state.Turn.ActionSpent || !CanUseMovement())
                return false;

            var owner = GetActiveUnitOrNull();
            var target = _state.GetTeam(BattleTeamId.Player).Units[0];
            if (owner == null || target.IsDefeated)
                return false;

            for (var i = 0; i < _reserveArenaMineSites.Count; i++)
            {
                if (!TryResolveArenaMineSite(_reserveArenaMineSites[i], out var position))
                    continue;

                // The next approach can be mined, with room for the player to react.
                var distance = Vector2.Distance(target.Position, position);
                if (distance < 2.6f || distance > 5f ||
                    _activeMines.Exists(mine => Vector2.Distance(mine.Position, position) < 0.8f))
                    continue;

                if (!PlaceArenaMine(owner, position))
                    return false;
                _reserveArenaMineSites.RemoveAt(i);
                EndActiveTurn();
                return true;
            }

            return false;
        }

        private bool TryResolveArenaMineSite(Vector2 site, out Vector2 position)
        {
            position = default;
            var grid = _terrain?.Grid;
            if (grid == null || grid.IsSolidWorld(site) || !grid.TryFindSurfaceBelow(site.x, site.y, 1.1f, out var surface))
                return false;

            position = new Vector2(site.x, surface + 0.06f);
            return true;
        }

        private bool PlaceArenaMine(BattleUnitState owner, Vector2 position)
        {
            if (!_weaponsById.TryGetValue(MineWeaponId, out var weapon))
                return false;

            var mine = new ActiveMine(++_nextProjectileId, owner.UnitId, owner.TeamId, weapon, position,
                triggersEnemiesOnly: true, alliesImmuneToExplosion: false, isArenaMine: true);
            _activeMines.Add(mine);
            MineDeployed?.Invoke(new MineDeployedEvent(mine.Id, position, weapon, owner.TeamId));
            return true;
        }

        private void TriggerArenaMinesInBlast(Vector2 point, float radius)
        {
            foreach (var mine in _activeMines)
            {
                if (!mine.IsArenaMine || mine.IsCarried || (mine.Position - point).sqrMagnitude > radius * radius)
                    continue;

                if (!mine.Triggered)
                    MineTriggered?.Invoke(mine.Id);
                // The world step removes the triggering mine before resolving its blast.
                // Delaying resolution until that step also keeps nearby chain reactions safe.
                mine.Triggered = true;
                mine.ArmTimeRemaining = 0f;
                mine.TriggerTimeRemaining = 0f;
            }
        }
    }
}
