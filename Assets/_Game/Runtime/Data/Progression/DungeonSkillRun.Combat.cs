using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Game.Data.Progression.PortalSkill;

namespace Game.Data.Progression
{
    public sealed partial class DungeonSkillRun
    {
        private float _time, _runningTime, _fightTime, _barrierUntil;
        private int _strikes, _chain, _targetSwings, _crits, _pairedCrits, _dodges;
        private int _hitsTaken, _meleeHits, _runningShots, _nextDronePulse;
        private bool _missed, _previousCrit, _previousDodge, _counter, _decoy, _reserveSpent;
        private bool _called, _markedPair, _usedSilence, _usedHold, _equalSpent, _equalFight;
        private readonly Dictionary<SkillOpponent, int> _secondaryDamage = new();
        private bool _inDeathBurst;
        public float AttackSpeed => (Has(FastCycle) ? 1f / .92f : 1f) * (Low && Has(RedZone) ? 1.15f : 1f);
        public bool Stunned(SkillOpponent e) => e.StunnedUntil > _time;
        public float EnemySpeed(SkillOpponent e) => e.Ranged && _target != null && !_target.Ranged &&
            _target.Health > 0 && Has(Jammer) ? .75f : 1f;

        private void Stun(SkillOpponent e, float seconds)
        {
            if (e == null || e.Health <= 0 || e.ImmuneUntil > _time) return;
            float duration = e.Tier == 2 ? Mathf.Min(.6f, seconds) : seconds;
            e.StunnedUntil = Mathf.Max(e.StunnedUntil, _time + duration);
            if (e.Tier == 2) e.ImmuneUntil = e.StunnedUntil + 2;
        }
        public void Spot(SkillOpponent e)
        {
            if (e.Health <= 0 || !e.Visible || e.Seen) return;
            e.Seen = true;
            if (Has(BlindingScan) && Roll(.25f)) Stun(e, .8f);
        }
        public void BeginEncounter(SkillOpponent e)
        {
            _secondaryDamage.Clear();
            _target = e;
            _targetSwings = _chain = _nextDronePulse = 0;
            _fightTime = _runningTime = 0;
            _reserveSpent = false;
            _equalFight = Has(EqualVolley) && !_equalSpent;
            _equalSpent |= _equalFight;
            if (e.Health <= 0) return;
            if (Has(ProximityMark) && Roll(.35f)) e.Marked = true;
            if (Has(StopSignal)) { e.Marked = true; Stun(e, .6f); }
            if (Has(ContactShot)) Drone(e);
        }
        public void LeaveEncounter() { _target = null; _equalFight = false; _runningTime = 0; }
        public void Tick(float seconds, bool running)
        {
            _secondaryDamage.Clear();
            _time += seconds;
            SkillOpponent firstVisible = null;
            bool gunners = false, melee = false;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var enemy = _enemies[i];
                if (enemy.Health <= 0 || !enemy.Visible) continue;
                firstVisible ??= enemy;
                gunners |= enemy.Ranged;
                melee |= !enemy.Ranged;
                Spot(enemy);
            }
            if (!_markedPair && Has(TwinMark) && firstVisible != null)
            {
                foreach (var e in _enemies.Where(e => e.Health > 0).Take(2)) e.Marked = true;
                _markedPair = true;
            }
            if (!_usedSilence && Has(RadioSilence) && gunners)
            {
                foreach (var e in _enemies.Where(e => e.Visible && e.Ranged)) Stun(e, 1.5f);
                _usedSilence = true;
            }
            if (!_usedHold && Has(HoldMelee) && melee)
            {
                foreach (var e in _enemies.Where(e => e.Visible && !e.Ranged)) Stun(e, 1);
                _usedHold = true;
            }
            if (!_called && Has(CallSupport) && firstVisible != null)
            {
                _called = true;
                for (int i = 0; i < 3 && firstVisible.Health > 0; i++) Drone(firstVisible);
            }
            if (running)
            {
                _runningTime += seconds;
                while (_runningTime >= 3)
                {
                    _runningTime -= 3;
                    if (Has(RunningRegen)) Heal(2);
                    if (Has(RunningDynamo)) Repair(2);
                }
            }
            else _runningTime = 0;
            if (_target == null || _target.Health <= 0) return;
            _fightTime += seconds;
            while (Has(TimedDrone) && _nextDronePulse < 3 && _fightTime >= 2 + 3 * _nextDronePulse)
            {
                _nextDronePulse++;
                Drone(_target);
            }
        }
        private void Repair(int amount)
        {
            int gain = Mathf.Clamp(amount, 0, PlateCapacity - Plate);
            Plate += gain;
            if (gain > 0 && Has(WeldingPulse)) Deal(Nearest(), 2, SkillHit.Shock);
        }
        private void Heal(int amount)
        {
            if (HP <= 0 || amount <= 0) return;
            int gain = Mathf.Min(MaxHP - HP, amount);
            HP += gain;
            if (Has(DualSeal) && gain > 0) Repair(Scale(gain * .25f));
            if (Has(FullCircuit) && gain > 0 && HP == MaxHP) Repair(5);
            if (Has(Overflow) && amount > gain) Deal(Nearest(), Scale((amount - gain) * .5f), SkillHit.Shock);
        }
        private int Deal(SkillOpponent enemy, int damage, SkillHit kind, bool primary = false)
        {
            if (enemy == null || damage <= 0 || enemy.Health <= 0) return 0;
            if (!primary)
            {
                _secondaryDamage.TryGetValue(enemy, out int spent);
                damage = Math.Min(damage, Scale(DamageBase * .75f) - spent);
                if (damage <= 0) return 0;
                _secondaryDamage[enemy] = spent + damage;
            }
            int applied = Math.Min(enemy.Health, damage);
            bool firstHit = !enemy.Acted && !enemy.Contacted;
            enemy.Contacted = true;
            enemy.Health -= applied;
            Damaged?.Invoke(enemy, applied, kind);
            if (enemy.Health == 0) OnKill(enemy);
            if (firstHit && Has(FirstBlood)) Heal(4);
            return applied;
        }
        private void OnKill(SkillOpponent enemy)
        {
            _kills++;
            Defeated?.Invoke(enemy);
            if (Has(LootSorter) && Roll(.25f)) Award(4);
            if (Has(ClearBarrier)) _barrierUntil = _time + 1;
            if (_kills % 2 == 0)
            {
                if (Has(ReserveGrowth)) GrowHP(4);
                if (Has(HullGrowth)) _armorGrowth++;
                if (Has(Firmware)) _baseGrowth++;
                if (Has(LevelPulse)) foreach (var other in _enemies.Where(e => e.Visible)) Stun(other, 1);
            }
            if (Has(SalvageLife)) Heal(3);
            if (Has(BioExchange)) Heal(2);
            if (_healAt == _kills) Heal(MaxHP - HP);
            if (Has(ScrapMagnet)) Repair(3);
            if (_repairAt == _kills) Repair(PlateCapacity);
            if (_inDeathBurst) return;
            _inDeathBurst = true;
            var behind = Following(enemy);
            if (Has(DisruptionWave)) Stun(behind, .8f);
            if (enemy.Marked) Deal(Nearest(enemy), SupportDamage, SkillHit.Shock);
            if (Has(LastSignal) && enemy.Ranged) Deal(behind, SupportDamage, SkillHit.Drone);
            if (Has(SalvageDischarge)) Deal(Nearest(enemy), 3, SkillHit.Shock);
            _inDeathBurst = false;
        }
        private int SupportDamage => Mathf.Max(1, Scale(DamageBase * .25f));
        private void Drone(SkillOpponent e)
        {
            if (e == null || e.Health <= 0) return;
            var next = Following(e);
            Deal(e, SupportDamage, SkillHit.Drone);
            if (Has(PiercingDrone)) Deal(next, Mathf.Max(1, Scale(SupportDamage * .5f)), SkillHit.Drone);
        }
        private void Reflect(SkillOpponent enemy, int damage)
        {
            Deal(enemy, damage, SkillHit.Reflection);
            if (Has(Ricochet) && Roll(.30f)) Deal(Nearest(enemy), damage, SkillHit.Reflection);
        }
        public bool RedirectEnemyShot(SkillOpponent shooter)
        {
            _secondaryDamage.Clear();
            var ally = Nearest(shooter);
            if (ally == null || !Has(BeaconSwap) || !Roll(.15f)) return false;
            Deal(ally, 3 + shooter.Tier * 2, SkillHit.Reflection);
            return true;
        }
        public int Strike(SkillOpponent e)
        {
            _secondaryDamage.Clear();
            if (e == null || e.Health <= 0 || HP <= 0) return 0;
            bool first = _targetSwings++ == 0;
            _strikes++;
            bool guaranteed = _counter || _sureShots > 0;
            if (!guaranteed && Roll(.05f))
            {
                _missed = true; _previousCrit = false; _pairedCrits = 0;
                return 0;
            }
            float chance = _gear.crit + (Has(CyberSight) ? 5 : 0) + (Has(FirstScan) && first ? 20 : 0)
                + (Has(WeakLock) && _previousCrit ? 15 : 0) + (Has(CounterSniper) && e.Ranged ? 12 : 0)
                + (Has(ExposedSight) && Armor == 0 ? 12 : 0) + (Has(BattleStance) && _fightTime <= 2 && !e.Ranged ? 8 : 0);
            bool crit = guaranteed || Roll(Mathf.Min(45, chance) / 100f);
            _counter = false;
            if (_sureShots > 0) _sureShots--;
            int max = DamageBase + 2 + _powerGrowth + (Has(PeakCharge) ? 3 : 0);
            int min = Mathf.Min(max, DamageBase - 2 + (Has(DischargeFloor) ? 2 : 0));
            int normal = _equalFight ? max : min + Mathf.Min(max - min, (int)(_random() * (max - min + 1)));
            if (Has(HitChain)) normal += _chain;
            _chain++;
            if (Has(InertialRam)) normal += Armor / 5;
            float multiplier = 1;
            if (first && Has(RushStrike)) multiplier *= 1.25f;
            if (Has(FifthBeat) && _strikes % 5 == 0) multiplier *= 1.4f;
            if (_missed && Has(MissCorrection)) multiplier *= 1.3f;
            if (Low && Has(RedZone)) multiplier *= 1.15f;
            _missed = false;
            if (crit) multiplier *= Has(CoreFracture) ? 1.75f : 1.5f;
            int damage = Mathf.Max(1, Scale(normal * multiplier));
            if (crit && Has(ArmorResonance)) damage += Armor / 2;
            var next = Following(e);
            int applied = Deal(e, damage, crit ? SkillHit.Critical : SkillHit.Strike, primary: true);
            if (Has(KillPierce) && e.Health == 0) Deal(next, Scale(damage * .5f), SkillHit.Shock);
            _previousCrit = crit;
            if (!crit) { _pairedCrits = 0; return applied; }
            _crits++; _pairedCrits++;
            if (Has(CriticalMend)) Repair(2);
            if (Has(DriveJam)) Stun(e, .5f);
            if (Has(ThirdHarmonic) && _crits % 3 == 0) Deal(e, Scale(normal * .5f), SkillHit.Shock);
            if (Has(CriticalBurst) && Roll(.25f)) Deal(next, Scale(damage * .30f), SkillHit.Shock);
            if (Has(Biofeedback)) Heal(Scale(applied * .10f));
            if (Has(DualResonance) && _pairedCrits % 2 == 0) Heal(Scale(MaxHP * .08f));
            if (Has(SignalCrit)) Drone(e);
            return applied;
        }
        public int Incoming(SkillOpponent source, int raw, bool ranged, bool running)
        {
            _secondaryDamage.Clear();
            if (HP <= 0 || _time < _barrierUntil || source == null) return 0;
            if (ranged && running && ++_runningShots % 3 == 0 && Has(TangentRun)) { Reflect(source, raw); return 0; }
            if (!ranged && _decoy) { _decoy = false; Stun(source, .6f); return 0; }
            float avoid = _gear.dodge + (ranged && Has(ShotDodge) || !ranged && Has(Sidestep) ? 5 : 0)
                + (Low && Has(EmergencyDodge) ? 18 : 0) + (_previousDodge && Has(Slipstream) ? 12 : 0)
                + (!ranged && _target != null && _fightTime <= 2 && Has(BattleStance) ? 8 : 0);
            if (Roll(Mathf.Min(32, avoid) / 100f))
            {
                _previousDodge = true;
                if (++_dodges % 2 == 0 && Has(DoubleDodge)) Heal(6);
                if (Has(CounterWindow)) _counter = true;
                if (Has(PhaseDecoy)) _decoy = true;
                if (ranged && Has(EvasiveRepair)) Repair(3);
                if (ranged && Has(ReturnArc)) Reflect(source, Mathf.Max(1, Scale(raw * .5f)));
                if (!ranged && Has(Riposte)) Deal(source, Scale(DamageBase * .6f), SkillHit.Strike);
                if (Has(EvasiveVolley)) Drone(source);
                return 0;
            }
            _previousDodge = false; _dodges = 0;
            if (++_hitsTaken % 4 == 0 && Has(FourthShutter)) return 0;
            if (Armor > 0 && (ranged ? Has(MagneticDeflection) : Has(DeflectorRib)) && Roll(.15f))
                return 0;
            float mitigation = 32f / (32 + Armor);
            if (Has(CompositeShell)) mitigation *= .92f;
            if (ranged && Has(AblativeTile)) mitigation *= .85f;
            if (ranged ? Has(PlasmaDiffuser) : Has(MeleeDamper)) mitigation *= .9f;
            int hit = Mathf.Max(1, Scale(raw * mitigation));
            if (!ranged && Has(LightReflection) && hit <= 5) { Deal(source, hit, SkillHit.Reflection); return 0; }
            int absorbed = Math.Min(Plate, hit);
            Plate -= absorbed;
            int loss = Math.Min(HP, hit - absorbed);
            HP -= loss;
            if (!ranged && !source.MeleeReceived && Has(MeleeRebound)) Deal(source, Mathf.Max(1, Scale(hit * .5f)), SkillHit.Reflection);
            if (!ranged) source.MeleeReceived = true;
            if (absorbed > 0 && Has(ShardArmor)) Deal(source, 3, SkillHit.Shards);
            if (absorbed > 0 && Plate == 0 && !_reserveSpent && Has(ReserveUnderArmor)) { _reserveSpent = true; Heal(8); }
            if (!ranged && ++_meleeHits % 4 == 0 && Has(LoadCounter)) Repair(5);
            return hit;
        }
    }
}
