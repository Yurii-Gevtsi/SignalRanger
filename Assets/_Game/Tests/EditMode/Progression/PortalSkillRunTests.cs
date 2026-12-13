using System;
using System.Collections.Generic;
using System.Linq;
using Game.Data.Progression;
using Game.Data.Save;
using NUnit.Framework;
using static Game.Data.Progression.PortalSkill;

namespace Game.Tests.EditMode.Progression
{
    public sealed class PortalSkillRunTests
    {
        private static readonly PortalSkill[] All = Enumerable.Range(1, 100).Select(i => (PortalSkill)i).ToArray();

        [TestCaseSource(nameof(All))]
        public void CatalogAndCombat_EveryCardChangesAnObservableOutcome(PortalSkill skill)
        {
            Assert.That(skill.Illustration(), Is.Not.Null);
            Assert.That(skill.Illustration().name, Is.EqualTo(skill.Code()));
            Assert.That(skill.Rarity(), Is.InRange(0, PortalSkillCatalog.Tiers - 1));
            var baseline = Exercise(None, skill);
            var active = Exercise(skill, skill);
            Assert.That(active, Is.Not.EqualTo(baseline), skill + " produced no gameplay difference");
        }

        // Use the same rolls for each action in both runs. Check observable consequences, never
        // the held collection, selection title, or the fact that a different card was equipped.
        private static List<int> Exercise(PortalSkill candidate, PortalSkill scenario)
        {
            var trace = new List<int>();
            var random = new Random(27);
            float roll = .99f;
            var enemies = Enumerable.Range(0, 7).Select(i => new SkillOpponent(i % 2 == 1, i < 2 ? 0 : 2)).ToArray();
            var run = new DungeonSkillRun(new PortalStats(230, scenario == ExposedSight ? 0 : 12, 12, 10, 8),
                16, enemies, () => roll < 0 ? (float)random.NextDouble() : roll);
            run.Tokens += value => trace.Add(5000 + value);
            run.Damaged += (enemy, damage, kind) => trace.Add(10000 + Array.IndexOf(enemies, enemy) * 1000 + (int)kind * 100 + damage);
            run.Defeated += enemy => trace.Add(20000 + Array.IndexOf(enemies, enemy));
            // Prerequisites of the observed interaction are identical in the two runs.
            if (scenario == PiercingDrone) run.Learn(ContactShot);
            if (scenario == Ricochet) run.Learn(ReturnArc);
            if (scenario == FullCircuit || scenario == Overflow) run.Learn(SalvageLife);
            if (scenario == DualSeal) run.Learn(RunningRegen);
            var shooter = enemies[1];
            run.Incoming(shooter, 45, true, false);
            if (scenario == RedZone || scenario == EmergencyDodge) run.Incoming(shooter, 260, true, false);
            if (scenario == Overflow)
            {
                run.Learn(EmergencyCapsule);
                run.Incoming(shooter, 1, true, false);
            }
            if (candidate != None) run.Learn(candidate);
            if (scenario == FullCircuit)
            {
                run.Learn(EmergencyCapsule);
                Assert.That(run.HP, Is.EqualTo(run.MaxHP));
                Assert.That(run.Plate, Is.EqualTo(candidate == FullCircuit ? 5 : 0));
                trace.Add(run.Plate);
                return trace;
            }
            // Camp-exit power bonuses are read from the strongest regular strike after a fixed camp pick.
            if (scenario is PeakCharge or BoostPermit or CampCalibration)
            {
                if (scenario is BoostPermit or CampCalibration)
                {
                    run.Learn(RepairCassette);
                    roll = 0;
                    run.EnterCamp();
                    Assert.That(run.Choose(DischargeFloor));
                    Assert.That(run.LeaveCamp());
                }
                run.BeginEncounter(enemies[0]);
                roll = .99f;
                Assert.That(run.Strike(enemies[0]), Is.EqualTo(candidate == None ? 14 : scenario == CampCalibration ? 16 : 17));
                return trace;
            }
            if (scenario == DualSeal) run.Learn(EmergencyCapsule);
            if (scenario == Overflow)
            {
                run.Learn(FirstBlood);
                run.BeginEncounter(enemies[0]);
                run.Strike(enemies[0]);
                run.LeaveEncounter();
            }
            if (scenario is AblativeTile or PlasmaDiffuser)
                run.Incoming(shooter, 12, true, false);
            void Snapshot()
            {
                trace.AddRange(new[]{run.HP,run.MaxHP,run.Plate,run.Armor,run.Level,
                    (int)(10000*run.AttackSpeed),(int)(10000*run.EnemySpeed(shooter))});
                foreach (var enemy in enemies)
                    trace.Add(enemy.Health + (run.Stunned(enemy) ? 500 : 0) + (enemy.Marked ? 1000 : 0));
            }
            void Camp()
            {
                roll = -1;
                run.EnterCamp();
                Snapshot();
                // Offer IDs normally exclude the tested card. Only inspect draw content for a
                // rarity guarantee; all other cards must demonstrate an effect in play.
                if (scenario == RareSignal) trace.Add(run.Offers[0].DropGroup());
                trace.Add(run.Redraw() ? 1 : 0);
                run.Choose(run.Offers[0]);
                trace.Add(run.CanLeaveCamp ? 1 : 0);
                if (!run.CanLeaveCamp) run.Choose(run.Offers[1]);
                int before = run.SelectionCount;
                run.LeaveCamp();
                trace.Add(run.SelectionCount - before);
                roll = .99f;
            }
            if (scenario is CommonMounts or RareIsotope)
                foreach (var rarity in new[] { 0, 1 }) run.Learn(All.First(s => s != scenario && s.DropGroup() == rarity));
            if (scenario is >= FieldLibrary and <= MedicalScan || scenario == FineCoating || scenario == FieldJig)
                Camp();
            Snapshot();
            foreach (var e in enemies) e.Visible = true;
            roll = .1f;
            run.Tick(.1f, true);
            Snapshot();
            run.Tick(3.1f, true);
            Snapshot();
            foreach (var enemy in enemies)
            {
                if (enemy.Health == 0) continue;
                roll = .09f;
                run.BeginEncounter(enemy);
                Snapshot();
                run.Tick(.3f, false);
                Snapshot();
                if (enemy == enemies[0])
                {
                    // Probe avoidance, returns, a pending counter, critical pairs and repair
                    // both while damaged and just after refilling the plate.
                    foreach (float probe in new[] { .02f, .02f, .09f, .16f, .12f, .22f, .6f, .6f })
                    {
                        roll = probe;
                        run.Incoming(shooter, 6, true, true);
                        run.Incoming(enemy, 5, false, false);
                        Snapshot();
                    }
                    if (scenario is ShardArmor or ReserveUnderArmor or WeldingPulse or CriticalMend or LoadCounter)
                    {
                        run.Learn(RepairCassette);
                        for (int j = 0; j < 4; j++) run.Incoming(enemy, 7, false, false);
                    }
                    roll = .1f;
                    run.RedirectEnemyShot(shooter);
                }
                run.Tick(2.1f, false);
                Snapshot();
                for (int i = 0; i < 16 && enemy.Health > 0; i++)
                {
                    roll = new[] { .12f, .02f, .07f, .07f, .2f, .99f, .09f, .6f }[i % 8];
                    run.Strike(enemy);
                    if (enemy.Health == 0 && scenario == ClearBarrier)
                    {
                        roll = .99f;
                        run.Incoming(shooter, 9, true, false);
                    }
                    Snapshot();
                }
                run.LeaveEncounter();
                Snapshot();
            }
            return trace;
        }

        [Test]
        public void DoublePickAndRedrawAreBoundedAndExpireWithTheRun()
        {
            var random = new Random(31);
            var enemies = new[] { new SkillOpponent(false, 0), new SkillOpponent(true, 1) };
            DungeonSkillRun Fresh() => new(new PortalStats(96, 0, 15, 5, 2), 0, enemies, () => (float)random.NextDouble());
            var run = Fresh();
            run.Learn(DoubleDownload);
            run.Learn(BackupAlgorithm);
            run.EnterCamp();
            var original = run.Offers.ToArray();
            run.EnterCamp();
            CollectionAssert.AreEqual(original, run.Offers);
            Assert.That(run.Redraw(), Is.True);
            Assert.That(run.Offers.Intersect(original), Is.Empty);
            Assert.That(run.Offers.Distinct().Count(), Is.EqualTo(3));
            Assert.That(run.Redraw(), Is.False);
            Assert.That(run.LeaveCamp(), Is.False);
            Assert.That(run.Choose(run.Offers[0]), Is.True);
            Assert.That(run.Choose(run.Offers[0]), Is.False);
            Assert.That(run.LeaveCamp(), Is.False);
            Assert.That(run.Choose(run.Offers[1]), Is.True);
            Assert.That(run.LeaveCamp(), Is.True);
            Assert.That(run.LeaveCamp(), Is.False);
            Assert.That(Fresh().SelectionCount, Is.Zero);
        }

        [Test]
        public void SureShotsExpiresAfterTwoHitsAndTheNextEncounterConsumesEqualVolley()
        {
            var enemy = new SkillOpponent(false, 12);
            var run = new DungeonSkillRun(new PortalStats(96, 0, 10, 0, 0), 0, new[] { enemy }, () => .51f);
            run.Learn(SureShots);
            run.Learn(EqualVolley);
            run.BeginEncounter(enemy);
            Assert.That(run.Strike(enemy), Is.EqualTo(18));
            Assert.That(run.Strike(enemy), Is.EqualTo(18));
            Assert.That(run.Strike(enemy), Is.EqualTo(12));
            run.LeaveEncounter();
            run.BeginEncounter(enemy);
            Assert.That(run.Strike(enemy), Is.EqualTo(10));
        }

        [Test]
        public void FiveRarityTiersKeepTheDropGroupOdds()
        {
            var counts = new int[PortalSkillCatalog.Tiers];
            foreach (var skill in All) counts[skill.Rarity()]++;
            Assert.That(counts, Has.All.GreaterThan(0), "Every rarity frame has cards.");
            Assert.That(PortalSkillCatalog.GroupOf(0), Is.EqualTo(0));
            Assert.That(new[] { PortalSkillCatalog.GroupOf(1), PortalSkillCatalog.GroupOf(2) }, Has.All.EqualTo(1));
            Assert.That(new[] { PortalSkillCatalog.GroupOf(3), PortalSkillCatalog.GroupOf(4) }, Has.All.EqualTo(2));

            var rng = new Random(7);
            var groups = new int[3];
            var tiers = new int[PortalSkillCatalog.Tiers];
            const int runs = 6000;
            for (int i = 0; i < runs; i++)
            {
                var enemies = new[] { new SkillOpponent(false, 1), new SkillOpponent(true, 1), new SkillOpponent(false, 2) };
                var run = new DungeonSkillRun(new PortalStats(96, 3, 15, 5, 2), 12, enemies, () => (float)rng.NextDouble());
                run.EnterCamp();
                groups[run.Offers[0].DropGroup()]++;
                tiers[run.Offers[0].Rarity()]++;
            }
            Assert.That(groups[0] / (float)runs, Is.EqualTo(.70f).Within(.03f));
            Assert.That(groups[1] / (float)runs, Is.EqualTo(.25f).Within(.03f));
            Assert.That(groups[2] / (float)runs, Is.EqualTo(.05f).Within(.015f));
            Assert.That(tiers, Has.All.GreaterThan(0), "Every rarity can be offered.");
        }

        [Test]
        public void FieldLibraryGiftIsReportedForTheCampExit()
        {
            var enemies = new[] { new SkillOpponent(false, 1), new SkillOpponent(true, 1), new SkillOpponent(false, 2) };
            var rng = new Random(3);
            var plain = new DungeonSkillRun(new PortalStats(96, 0, 15, 5, 2), 0, enemies, () => (float)rng.NextDouble());
            plain.EnterCamp();
            plain.Choose(plain.Offers[0]);
            Assert.That(plain.LeaveCamp());
            Assert.That(plain.LastGift, Is.EqualTo(None));

            var run = new DungeonSkillRun(new PortalStats(96, 0, 15, 5, 2), 0, enemies, () => (float)rng.NextDouble());
            run.Learn(FieldLibrary);
            run.EnterCamp();
            run.Choose(run.Offers[0]);
            int before = run.SelectionCount;
            Assert.That(run.LeaveCamp());
            Assert.That(run.LastGift, Is.Not.EqualTo(None));
            Assert.That(run.Has(run.LastGift));
            Assert.That(run.LastGift.DropGroup(), Is.EqualTo(0));
            Assert.That(run.SelectionCount, Is.EqualTo(before + 1));
        }

        [Test]
        public void CampOffersRespectShieldAndDronePrerequisitesAndGuaranteeRareTwice()
        {
            var rng = new Random(14);
            var enemies = new[] { new SkillOpponent(false, 1), new SkillOpponent(true, 1) };
            for (int i = 0; i < 150; i++)
            {
                var run = new DungeonSkillRun(new PortalStats(96, 0, 15, 5, 2), 0, enemies, () => (float)rng.NextDouble());
                run.Learn(RareSignal);
                for (int camp = 0; camp < 2; camp++)
                {
                    run.EnterCamp();
                    Assert.That(run.Offers.Any(s => s.DropGroup() == 1));
                    CollectionAssert.DoesNotContain(run.Offers, RepairCassette);
                    CollectionAssert.DoesNotContain(run.Offers, FieldJig);
                    if (camp == 0) CollectionAssert.DoesNotContain(run.Offers, PiercingDrone);
                    Assert.That(run.Choose(run.Offers[0]));
                    if (!run.CanLeaveCamp) Assert.That(run.Choose(run.Offers[1]));
                    Assert.That(run.LeaveCamp());
                }
            }
        }

        [Test]
        public void ARunningHealRequiresThreeContinuousSecondsAndRunRewardsAreCapped()
        {
            var enemies = Enumerable.Range(0, 8).Select(i => new SkillOpponent(false, 0)).ToArray();
            float roll = .2f;
            var run = new DungeonSkillRun(new PortalStats(96, 0, 40, 0, 0), 0, enemies, () => roll);
            run.Incoming(enemies[0], 20, false, false);
            run.Learn(RunningRegen);
            run.Tick(2.5f, true);
            run.EnterCamp();
            Assert.That(run.Choose(run.Offers[0]));
            Assert.That(run.LeaveCamp());
            run.Tick(1, true);
            Assert.That(run.HP, Is.EqualTo(76));
            run.Tick(2, true);
            Assert.That(run.HP, Is.EqualTo(78));
            int reward = 0;
            run.Tokens += x => reward += x;
            run.Learn(FoundCache);
            run.Learn(LootSorter);
            foreach (var e in enemies) { run.BeginEncounter(e); run.Strike(e); }
            Assert.That(reward, Is.EqualTo(24));
            Assert.That(run.Kills, Is.EqualTo(8));
        }

        [Test]
        public void InstantEffectsAndTimersUseTheDocumentedAmounts()
        {
            var e = new SkillOpponent(true, 1);
            var run = new DungeonSkillRun(new PortalStats(96, 0, 16, 0, 0), 12, new[] { e }, () => .99f);
            run.Incoming(e, 22, true, true);
            Assert.That(run.HP, Is.EqualTo(86));
            run.Learn(LifeReserve);
            Assert.That((run.HP, run.MaxHP), Is.EqualTo((98, 108)));
            run.Learn(RunningRegen);
            run.Tick(2.9f, true);
            Assert.That(run.HP, Is.EqualTo(98));
            run.Tick(.11f, true);
            Assert.That(run.HP, Is.EqualTo(100));
            run.Learn(RepairCassette);
            Assert.That(run.Plate, Is.EqualTo(12));
            int earned = 0;
            run.Tokens += x => earned += x;
            run.Learn(FoundCache);
            run.Learn(FoundCache);
            Assert.That(earned, Is.EqualTo(12));
            run.Learn(CallSupport);
            run.Tick(1, false);
            Assert.That(e.Health, Is.EqualTo(32));
            e.Visible = true;
            run.Tick(.1f, false);
            run.Tick(.1f, false);
            Assert.That(e.Health, Is.EqualTo(20));
        }
    }
}
