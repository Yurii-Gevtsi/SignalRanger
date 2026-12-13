using System;
using System.Collections.Generic;
using System.Linq;
using Game.Data.Save;
using UnityEngine;
using static Game.Data.Progression.PortalSkill;

namespace Game.Data.Progression
{
    public sealed class SkillOpponent
    {
        public readonly bool Ranged;
        public readonly int Tier;
        public int Health { get; internal set; }
        public bool Visible, Acted;
        public bool Marked { get; internal set; }
        internal bool Seen, Contacted, MeleeReceived;
        internal float StunnedUntil, ImmuneUntil;
        public SkillOpponent(bool ranged, int tier) { Ranged = ranged; Tier = tier; Reset(); }
        public void Reset()
        {
            Health = 18 + Tier * 14 + (Ranged ? 0 : 3);
            Marked = Visible = Acted = Seen = Contacted = MeleeReceived = false;
            StunnedUntil = ImmuneUntil = 0;
        }
    }

    public enum SkillHit { Strike, Critical, Drone, Reflection, Shock, Shards }

    // Owned by one dungeon run. Menu inspection never creates or mutates this state.
    public sealed partial class DungeonSkillRun
    {
        private readonly HashSet<PortalSkill> _held = new();
        private readonly List<PortalSkill> _offers = new();
        private readonly IReadOnlyList<SkillOpponent> _enemies;
        private readonly Func<float> _random;
        private readonly PortalStats _gear;
        private SkillOpponent _target;
        private int _kills, _bonusTokens, _campPicks, _rareOffers, _powerGrowth, _armorGrowth;
        private int _baseGrowth, _healAt, _repairAt, _sureShots, _maxBonus;
        private bool _campOpen, _rerolled, _doubleUsed;
        public int HP { get; private set; }
        public int MaxHP => _gear.hp + _maxBonus;
        public int Armor => _gear.armor + _armorGrowth;
        public int Plate { get; private set; }
        public int PlateCapacity { get; }
        public int Level => 1 + _kills / 2;
        public int Kills => _kills;
        public int SelectionCount => _held.Count;
        public PortalSkill LastSelected { get; private set; }
        // Card granted automatically by the last camp exit; None when nothing was granted.
        public PortalSkill LastGift { get; private set; }
        public bool CanLeaveCamp => _campOpen && _campPicks <= 0;
        public bool CanReroll => _campOpen && _campPicks > 0 && Has(BackupAlgorithm) && !_rerolled;
        public IReadOnlyList<PortalSkill> Offers => _offers;
        public event Action<int> Tokens;
        public event Action<SkillOpponent, int, SkillHit> Damaged;
        public event Action<SkillOpponent> Defeated;
        public bool Has(PortalSkill skill) => _held.Contains(skill);
        private bool Roll(float chance) => chance > 0 && _random() < chance;
        private static int Scale(float value) => Mathf.RoundToInt(value);
        private int DamageBase => _gear.damage + _baseGrowth;
        private bool Low => HP * 4 < MaxHP;
        private SkillOpponent Nearest(SkillOpponent except = null) =>
            _enemies.FirstOrDefault(e => e != except && e.Health > 0);
        private SkillOpponent Following(SkillOpponent first)
        {
            bool passed = false;
            foreach (var e in _enemies)
            {
                if (passed && e.Health > 0) return e;
                if (e == first) passed = true;
            }
            return null;
        }
        public DungeonSkillRun(PortalStats gear, int plateCapacity, IReadOnlyList<SkillOpponent> enemies, Func<float> random)
        {
            _gear = gear; _enemies = enemies; _random = random;
            HP = gear.hp;
            Plate = PlateCapacity = plateCapacity;
        }

        private bool Eligible(PortalSkill skill)
        {
            if (Has(skill)) return false;
            int remaining = _enemies.Count(e => e.Health > 0);
            bool healing = Has(RunningRegen) || Has(SalvageLife) || Has(Biofeedback) || Has(FirstBlood)
                || Has(DoubleDodge) || Has(DualResonance) || Has(ReserveUnderArmor) || Has(BioExchange) || Has(MedicalScan);
            bool melee = _enemies.Any(e => e.Health > 0 && !e.Ranged);
            return skill switch
            {
                CriticalMend or EvasiveRepair or ShardArmor or ReserveUnderArmor or RepairCassette or
                RunningDynamo or ScrapMagnet or WeldingPulse or
                FineCoating or FieldJig or BoostPermit => PlateCapacity > 0,
                LoadCounter => melee && PlateCapacity > 0,
                DualSeal or FullCircuit => healing && PlateCapacity > 0,
                Overflow => healing,
                Sidestep or Riposte or PhaseDecoy or MeleeRebound or HoldMelee or MeleeDamper => melee,
                LightReflection => _enemies.Any(e => e.Health > 0 && !e.Ranged && Scale((5 + e.Tier * 2) * 32f / (32 + Armor)) <= 5),
                DeflectorRib => melee && Armor > 0,
                ReserveShell => PlateCapacity > 0 && remaining >= 2,
                DelayedRegen => remaining >= 3,
                PiercingDrone => remaining >= 2 && (Has(TimedDrone) || Has(EvasiveVolley) || Has(ContactShot) || Has(SignalCrit)),
                Ricochet => remaining >= 2 && (Has(ReturnArc) || Has(TangentRun)),
                KillPierce or CriticalBurst or TwinMark or DisruptionWave or LastSignal or
                BeaconSwap or SalvageDischarge => remaining >= 2,
                RareSignal or CommonMounts or RareIsotope or BackupAlgorithm or DoubleDownload => remaining >= 2,
                MagneticDeflection or MedicalScan or ArmorResonance => Armor > 0,
                InertialRam => Armor >= 5,
                ExposedSight => Armor == 0,
                _ => true
            };
        }
        private List<PortalSkill> Pool(IReadOnlyCollection<PortalSkill> exclude = null) =>
            Enumerable.Range(1, PortalSkillCatalog.Count).Select(i => (PortalSkill)i)
                .Where(s => Eligible(s) && (exclude == null || !exclude.Contains(s))).ToList();

        // Tier weights keep the drop-group totals at 70/25/5 (common / rare+unique / epic+legendary).
        private static readonly int[] TierWeights = { 140, 32, 18, 7, 3 };
        private PortalSkill Draw(List<PortalSkill> pool, int requiredGroup = -1)
        {
            if (pool.Count == 0) return None;
            var weights = new int[PortalSkillCatalog.Tiers];
            int sum = 0;
            for (int tier = 0; tier < weights.Length; tier++)
            {
                bool allowed = requiredGroup < 0 || PortalSkillCatalog.GroupOf(tier) == requiredGroup;
                weights[tier] = allowed && pool.Any(s => s.Rarity() == tier) ? TierWeights[tier] : 0;
                sum += weights[tier];
            }
            if (sum == 0) return None;
            float roll = Mathf.Min(.999999f, _random()) * sum;
            int rarity = 0;
            while (rarity < weights.Length - 1 && (weights[rarity] == 0 || roll >= weights[rarity])) roll -= weights[rarity++];
            var possible = pool.Where(s => s.Rarity() == rarity).ToList();
            if (possible.Count == 0) return None;
            var card = possible[Mathf.Clamp((int)(_random() * possible.Count), 0, possible.Count - 1)];
            pool.Remove(card);
            return card;
        }
        private void FillOffers(IReadOnlyCollection<PortalSkill> exclude = null)
        {
            var pool = Pool(exclude);
            _offers.Clear();
            if (_rareThisCamp)
            {
                var rare = Draw(pool, 1);
                if (rare != None) _offers.Add(rare);
            }
            while (_offers.Count < 3 && pool.Count > 0) _offers.Add(Draw(pool));
        }
        private bool _rareThisCamp;
        public void EnterCamp()
        {
            if (_campOpen) return;
            _runningTime = 0;
            _campOpen = true; _rerolled = false;
            _campPicks = Has(DoubleDownload) && !_doubleUsed ? 2 : 1;
            if (_campPicks == 2) _doubleUsed = true;
            _rareThisCamp = _rareOffers > 0;
            if (_rareThisCamp) _rareOffers--;
            FillOffers();
        }
        public bool Redraw()
        {
            if (!CanReroll) return false;
            var previous = _offers.ToArray();
            _rerolled = true;
            FillOffers(previous);
            return true;
        }
        public bool Choose(PortalSkill skill)
        {
            if (!_campOpen || _campPicks <= 0 || !_offers.Contains(skill) || !Learn(skill)) return false;
            _campPicks--;
            return true;
        }
        public bool LeaveCamp()
        {
            if (!CanLeaveCamp) return false;
            _secondaryDamage.Clear();
            LastGift = None;
            if (Has(FieldLibrary))
            {
                var gift = Draw(Pool(), 0);
                if (gift != None && Learn(gift)) LastGift = gift;
            }
            if (Has(CampCalibration)) _powerGrowth += 2;
            if (Has(MedicalScan)) Heal(Math.Min(15, Armor));
            if (Has(BoostPermit) && Plate * 2 > PlateCapacity) _powerGrowth += 3;
            Repair(Has(FieldJig) ? PlateCapacity : Has(FineCoating) ? 6 : 4);
            _campOpen = false;
            return true;
        }
        // Shared acquisition path for a regular choice and camp-granted cards.
        public bool Learn(PortalSkill skill)
        {
            if (skill <= None || (int)skill > PortalSkillCatalog.Count || !_held.Add(skill)) return false;
            _secondaryDamage.Clear();
            LastSelected = skill;
            if (skill != CommonMounts && Has(CommonMounts) && skill.DropGroup() == 0) _armorGrowth++;
            if (skill != RareIsotope && Has(RareIsotope) && skill.DropGroup() > 0) GrowHP(5);
            switch (skill)
            {
                case FifthBeat: _strikes = 0; break;
                case ThirdHarmonic: _crits = 0; break;
                case DualResonance: _pairedCrits = 0; break;
                case DoubleDodge: _dodges = 0; break;
                case FourthShutter: _hitsTaken = 0; break;
                case LoadCounter: _meleeHits = 0; break;
                case TangentRun: _runningShots = 0; break;
                case LifeReserve: GrowHP(12); break;
                case EmergencyCapsule: Heal(MaxHP - HP); break;
                case RepairCassette: Repair(PlateCapacity); break;
                case DelayedRegen: _healAt = _kills + 3; break;
                case ReserveShell: _repairAt = _kills + 2; break;
                case SureShots: _sureShots = 2; break;
                case RareSignal: _rareOffers = 2; break;
                case FoundCache: Award(12); break;
            }
            return true;
        }
        private void GrowHP(int amount)
        {
            _maxBonus += amount;
            if (HP > 0) HP += amount;
        }
        private void Award(int amount)
        {
            amount = Math.Min(amount, 24 - _bonusTokens);
            if (amount <= 0) return;
            _bonusTokens += amount;
            Tokens?.Invoke(amount);
        }
    }
}
