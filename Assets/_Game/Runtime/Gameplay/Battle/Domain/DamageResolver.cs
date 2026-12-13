using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay.Battle.Domain
{
    public static class DamageResolver
    {
        public static IReadOnlyList<DamageEvent> ResolveRadialDamage(
            IEnumerable<BattleUnitState> units,
            Vector2 impactPoint,
            string sourceUnitId,
            string sourceId,
            RadialDamageSettings settings,
            Func<BattleUnitState, int, int> damageModifier = null)
        {
            var events = new List<DamageEvent>();

            foreach (var unit in units)
            {
                if (unit == null || unit.IsDefeated)
                {
                    continue;
                }

                var distance = Vector2.Distance(impactPoint, unit.Position);
                if (distance > settings.Radius)
                {
                    continue;
                }

                var falloff = Mathf.InverseLerp(settings.Radius, 0f, distance);
                var damage = Mathf.CeilToInt(settings.MaxDamage * falloff);

                if (unit.UnitId == sourceUnitId)
                {
                    damage = Mathf.CeilToInt(damage * settings.SelfDamageMultiplier);
                }

                if (damage <= 0)
                {
                    continue;
                }

                if (unit.Species == "raccoon" && distance >= settings.Radius * (2f / 3f))
                    damage = Mathf.CeilToInt(damage * .5f);
                if (unit.Species == "golem")
                    damage = Mathf.RoundToInt(damage * .92f);
                if (damageModifier != null)
                {
                    damage = Mathf.Max(0, damageModifier(unit, damage));
                }

                if (damage <= 0)
                {
                    continue;
                }

                events.Add(unit.ApplyDamage(damage, sourceId));
            }

            return events;
        }
    }
}
