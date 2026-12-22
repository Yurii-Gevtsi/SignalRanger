using UnityEngine;

namespace Game.Gameplay.Battle.Domain
{
    public sealed class BattleUnitState
    {
        public BattleUnitState(string unitId, BattleTeamId teamId, Vector2 position, int maxHealth,
            int facingDirectionX = 1, string species = null, int? healthOverride = null)
        {
            UnitId = unitId;
            TeamId = teamId;
            Position = position;
            Species = species;
            BaseHealth = Mathf.Max(1, species == "golem" ? Mathf.RoundToInt(maxHealth * 1.15f) : maxHealth);
            MaxHealth = Mathf.Max(1, healthOverride ?? BaseHealth);
            Health = MaxHealth;
            FacingDirectionX = facingDirectionX >= 0 ? 1 : -1;
        }

        public string Species { get; }
        public int BaseHealth { get; }
        public bool FallingFromWall { get; internal set; }
        public float SpeciesFlash { get; internal set; }
        public string UnitId { get; }
        public BattleTeamId TeamId { get; }
        public Vector2 Position { get; private set; }
        public int MaxHealth { get; }
        public int Health { get; private set; }
        public int FacingDirectionX { get; private set; }
        public bool RangeRecoveryEnabled { get; private set; }
        public Vector2 RecoveryPosition { get; private set; }

        public void EnableRangeRecovery()
        {
            RangeRecoveryEnabled = true;
            RecoveryPosition = Position;
        }

        public bool IsDefeated => Health <= 0;

        public void MoveTo(Vector2 position)
        {
            Position = position;
        }

        public void SetFacing(int facingDirectionX)
        {
            FacingDirectionX = facingDirectionX >= 0 ? 1 : -1;
        }

        public DamageEvent ApplyDamage(int amount, string sourceId)
        {
            var clampedAmount = Mathf.Max(0, amount);
            if (RangeRecoveryEnabled && Health == 1 && clampedAmount > 0) RestoreHealth(MaxHealth);
            var healthBefore = Health;
            Health = Mathf.Max(RangeRecoveryEnabled ? 1 : 0, Health - clampedAmount);

            return new DamageEvent(
                UnitId,
                TeamId,
                sourceId,
                clampedAmount,
                healthBefore,
                Health);
        }

        public int RestoreHealth(int amount)
        {
            if (amount <= 0 || IsDefeated)
            {
                return 0;
            }

            var healthBefore = Health;
            Health = Mathf.Min(MaxHealth, Health + amount);
            return Health - healthBefore;
        }
    }
}
