using System;
using System.Collections.Generic;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Terrain;
using UnityEngine;

namespace Game.Gameplay.Battle.Simulation
{
    internal enum GroundElement { Frost, Poison }

    internal readonly struct ElementalGroundImpact
    {
        public ElementalGroundImpact(int fieldId, GroundElement element, Vector2 point, Vector2 floor, float radius)
        {
            FieldId = fieldId;
            Element = element;
            Point = point;
            Floor = floor;
            Radius = radius;
        }

        public int FieldId { get; }
        public GroundElement Element { get; }
        public Vector2 Point { get; }
        public Vector2 Floor { get; }
        public float Radius { get; }
    }

    public sealed partial class BattleSimulation
    {
        private readonly List<ElementalGroundField> _elementalGroundFields = new();
        private int _nextElementalGroundField;
        internal event Action<ElementalGroundImpact> ElementalGroundImpacted;

        internal bool IsElementalGroundFieldActive(int fieldId)
        {
            if (fieldId == 0 || Result.IsFinished) return false;
            foreach (var field in _elementalGroundFields)
                if (field.Impact.FieldId == fieldId && _turnSequence <= field.Turn + 1) return true;
            return false;
        }

        private void PlaceElementalGround(GroundElement element, Vector2 point, float radius, BattleTeamId source,
            int damage, IReadOnlyList<DamageEvent> directHits)
        {
            var floor = point;
            var id = 0;
            if (_terrain != null && _terrain.Grid.TryFindSurfaceBelow(point.x, point.y + 0.15f, radius + 0.35f, out var y))
            {
                floor.y = y;
                id = ++_nextElementalGroundField;
            }
            var impact = new ElementalGroundImpact(id, element, point, floor, radius);
            if (id != 0)
            {
                var field = new ElementalGroundField(impact, source, damage, _turnSequence);
                foreach (var hit in directHits)
                    field.Exposed.Add(hit.TargetUnitId);
                _elementalGroundFields.Add(field);
            }
            ElementalGroundImpacted?.Invoke(impact);
        }

        // Rendering and ground contact sample the same connected terrain footprint.
        internal static bool TrySampleElementalFloor(TerrainGrid grid, Vector2 center, float radius, float x, out float y)
        {
            y = center.y;
            if (Mathf.Abs(x - center.x) > radius
                || !grid.TryFindSurfaceBelow(x, center.y + 0.55f, 1.10f, out y)) return false;
            var raisedCenter = center + Vector2.up * 0.14f;
            return !grid.Raycast(raisedCenter, new Vector2(x, y + 0.14f), out _);
        }

        private void StepElementalGround()
        {
            for (var index = _elementalGroundFields.Count - 1; index >= 0; index--)
            {
                var field = _elementalGroundFields[index];
                if (_turnSequence > field.Turn + 1 || Result.IsFinished)
                {
                    _elementalGroundFields.RemoveAt(index);
                    continue;
                }
                if (_turnSequence == field.Turn || field.Impact.Element != GroundElement.Poison) continue;
                foreach (var team in _state.Teams)
                foreach (var unit in team.Units)
                {
                    if (unit == null || unit.IsDefeated || field.Exposed.Contains(unit.UnitId)) continue;
                    var motor = GetMotor(unit.UnitId);
                    if (motor?.IsStable != true || !motor.IsGrounded(motor.Position)
                        || !TrySampleElementalFloor(_terrain.Grid, field.Impact.Floor, field.Impact.Radius,
                            motor.Position.x, out var ground)
                        || Mathf.Abs(motor.BodyBounds.yMin - ground) > 0.16f)
                        continue;
                    ApplyPoison(unit, field.Source, field.Damage, default);
                    field.Exposed.Add(unit.UnitId);
                }
            }
        }

        private sealed class ElementalGroundField
        {
            public ElementalGroundField(ElementalGroundImpact impact, BattleTeamId source, int damage, int turn)
            {
                Impact = impact;
                Source = source;
                Damage = damage;
                Turn = turn;
            }

            public readonly ElementalGroundImpact Impact;
            public readonly BattleTeamId Source;
            public readonly int Damage, Turn;
            public readonly HashSet<string> Exposed = new(StringComparer.Ordinal);
        }
    }
}
