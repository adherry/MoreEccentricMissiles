using System.Linq;
using DevTools.Testing;
using RimWorld;
using Verse;

namespace MoreEccentricMissiles.Tests
{
    /// <summary>
    /// DamageWorker_HealGoop on single victims, called the way an explosion cell does (Thing.TakeDamage).
    /// Synchronous: the game doesn't tick, so nothing heals, wanders or wears off in between.
    /// </summary>
    [TestFixture(TestType.Playing)]
    [ErrorsAllowed("Resolution too small")]
    [WarningsAllowed("Resolution too small")]
    public class HealGoopDamageTests
    {
        private TestWorld world;

        [SetUp]
        public void SetUp() => world = new TestWorld();

        [TearDown]
        public void TearDown() => world?.Dispose();

        private Pawn Colonist() => world.Colonist(world.Area(3).CenterCell);

        [Test]
        public void TendsEveryInjury()
        {
            Pawn pawn = Colonist();
            Hediff_Injury leg = TestWorld.Injure(pawn, HediffDefOf.Cut, "Leg");
            Hediff_Injury arm = TestWorld.Injure(pawn, HediffDefOf.Bite, "Arm");
            Hediff_Injury torso = TestWorld.Injure(pawn, HediffDef.Named("Burn"), "Torso", 2f);

            TestWorld.Goop(pawn);

            foreach (Hediff_Injury injury in new[] { leg, arm, torso })
            {
                Expect.IsTrue(TestWorld.IsTended(injury), $"{injury.def.defName} on {injury.Part.Label} should be tended");
            }
        }

        [Test]
        // tendQualityRange is 0.4~0.8; vanilla HediffComp_TendDuration.CompTended adds +-0.25 noise (as for any doctor)
        // and caps at maxQuality (0.8), so the tend quality ends up within 0.15~0.8.
        public void TendQualityIsWithinTheConfiguredRange()
        {
            Pawn pawn = Colonist();
            var injuries = Enumerable.Range(0, 12).Select(_ => TestWorld.Injure(pawn, HediffDefOf.Cut, "Torso", 1f)).ToList();

            TestWorld.Goop(pawn);

            foreach (Hediff_Injury injury in injuries)
            {
                float quality = TestWorld.TendQuality(injury);
                Expect.InRange(quality, 0.15f - 0.0001f, 0.8f + 0.0001f,
                    "tend quality (0.4~0.8 +- vanilla's 0.25 noise, capped at 0.8)");
            }
        }

        [Test]
        public void TendsAFreshlyMissingPart()
        {
            Pawn pawn = Colonist();
            Hediff_MissingPart finger = TestWorld.CutOff(pawn);
            Expect.IsTrue(finger.TendableNow(), "precondition: a fresh missing finger should be tendable");

            TestWorld.Goop(pawn);

            Expect.IsTrue(TestWorld.IsTended(finger), "the fresh stump should be tended");
            Expect.IsFalse(pawn.health.hediffSet.BleedRateTotal > 0f, "the pawn should no longer bleed");
        }

        [Test]
        public void LeavesDiseasesAlone()
        {
            Pawn pawn = Colonist();
            Hediff flu = pawn.health.AddHediff(HediffDef.Named("Flu"));
            Expect.IsTrue(flu.TendableNow(), "precondition: flu should be tendable");

            TestWorld.Goop(pawn);

            Expect.IsFalse(TestWorld.IsTended(flu), "heal-goop should only tend injuries and missing parts, not the flu");
        }

        [Test]
        public void LeavesScarsAlone()
        {
            Pawn pawn = Colonist();
            Hediff_Injury scar = TestWorld.Injure(pawn, HediffDefOf.Cut, "Leg", 1f);
            scar.TryGetComp<HediffComp_GetsPermanent>().IsPermanent = true;

            TestWorld.Goop(pawn);

            Expect.IsFalse(TestWorld.IsTended(scar), "a permanent scar is not tendable and should stay untended");
        }

        [Test]
        public void DealsNoDamage()
        {
            Pawn pawn = Colonist();
            TestWorld.Injure(pawn, HediffDefOf.Cut, "Leg");
            float severity = TestWorld.Injuries(pawn).Sum(h => h.Severity);
            float health = pawn.health.summaryHealth.SummaryHealthPercent;

            for (int i = 0; i < 5; i++)
            {
                TestWorld.Goop(pawn);
            }

            Expect.AreEqual(1, TestWorld.Injuries(pawn).Count, "heal-goop should add no injuries");
            Expect.AreApproximatelyEqual(severity, TestWorld.Injuries(pawn).Sum(h => h.Severity), "injury severity should not change");
            Expect.IsTrue(pawn.health.summaryHealth.SummaryHealthPercent >= health, "summary health should not drop");
            Expect.IsFalse(pawn.Downed, "the pawn should stay up");
            Expect.IsFalse(MEM.HealGoop.ExternalViolenceFor(pawn), "heal-goop should not count as violence against the pawn");
        }

        [Test]
        public void AddsNumbingAndDisgust()
        {
            Pawn pawn = Colonist();

            TestWorld.Goop(pawn);

            Hediff numbing = pawn.health.hediffSet.GetFirstHediffOfDef(MEM.Numbing);
            Expect.IsNotNull(numbing, "heal-goop should add the numbing hediff");
            Expect.AreApproximatelyEqual(0.8f, numbing.PainFactor, "numbing pain factor");
            Expect.IsTrue(TestWorld.HasMemory(pawn, MEM.Disgust), "heal-goop should give the disgust thought");
        }

        [Test]
        public void AddsNumbingAndDisgustWithoutWounds()
        {
            Pawn pawn = Colonist();
            Expect.IsEmpty(TestWorld.Injuries(pawn), "precondition: no injuries");

            TestWorld.Goop(pawn);

            Expect.IsNotNull(pawn.health.hediffSet.GetFirstHediffOfDef(MEM.Numbing), "unhurt pawns in the cloud still get goop on them");
            Expect.IsTrue(TestWorld.HasMemory(pawn, MEM.Disgust), "unhurt pawns still hate the goop");
        }

        [Test]
        public void SecondHitRefreshesNumbingInsteadOfStacking()
        {
            Pawn pawn = Colonist();
            TestWorld.Goop(pawn);
            Hediff numbing = pawn.health.hediffSet.GetFirstHediffOfDef(MEM.Numbing);
            var disappears = numbing.TryGetComp<HediffComp_Disappears>();
            Expect.IsNotNull(disappears, "numbing should have HediffComp_Disappears");
            disappears.ticksToDisappear = 100;

            TestWorld.Goop(pawn);

            Expect.AreEqual(1, pawn.health.hediffSet.hediffs.Count(h => h.def == MEM.Numbing), "numbing should not stack");
            Expect.AreEqual(15000, disappears.ticksToDisappear, "a second hit should restart the 6 hours");
            Expect.AreEqual(1, TestWorld.MemoryCount(pawn, MEM.Disgust), "disgust should not stack");
        }

        [Test]
        public void ReplacesTheStickyFollowUpWithDisgust()
        {
            Pawn pawn = Colonist();
            pawn.needs.mood.thoughts.memories.TryGainMemory(MEM.Sticky);
            Expect.IsTrue(TestWorld.HasMemory(pawn, MEM.Sticky), "precondition: pawn feels sticky");

            TestWorld.Goop(pawn);

            Expect.IsFalse(TestWorld.HasMemory(pawn, MEM.Sticky), "a new goop hit should remove 'I still feel sticky'");
            Expect.IsTrue(TestWorld.HasMemory(pawn, MEM.Disgust), "and give the disgust thought again");
        }

        [Test]
        public void TendsAnimalsWithoutMood()
        {
            Pawn animal = world.Animal(world.Area(3).CenterCell);
            Hediff_Injury bite = TestWorld.Injure(animal, HediffDefOf.Bite, "Leg");
            Expect.IsNull(animal.needs.mood, "precondition: animals have no mood");

            TestWorld.Goop(animal);

            Expect.IsTrue(TestWorld.IsTended(bite), "the animal's bite should be tended");
            Expect.IsNotNull(animal.health.hediffSet.GetFirstHediffOfDef(MEM.Numbing), "the animal should be numbed too");
        }

        [Test]
        public void IgnoresMechanoids()
        {
            Pawn mech = world.Mech(world.Area(3).CenterCell);
            Hediff_Injury cut = TestWorld.Injure(mech, HediffDefOf.Cut, null, 2f);

            TestWorld.Goop(mech);

            Expect.IsFalse(TestWorld.IsTended(cut), "mechanoid damage should not be tended");
            Expect.IsNull(mech.health.hediffSet.GetFirstHediffOfDef(MEM.Numbing), "mechanoids should not get the numbing hediff");
            Expect.AreApproximatelyEqual(2f, cut.Severity, "mechanoid damage should not change");
        }

        [Test]
        [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
        public void IgnoresDrones()
        {
            Pawn drone = world.Mech(world.Area(3).CenterCell, "Drone_Hunter");
            Expect.IsFalse(drone.RaceProps.IsMechanoid, "precondition: a drone is not a mechanoid");

            TestWorld.Goop(drone);

            Expect.IsNull(drone.health.hediffSet.GetFirstHediffOfDef(MEM.Numbing), "drones should not get the numbing hediff");
        }

        [Test]
        public void IgnoresDeadPawns()
        {
            Pawn pawn = Colonist();
            pawn.Kill(null);
            Expect.IsTrue(pawn.Dead, "precondition: pawn is dead");

            DamageWorker.DamageResult result = null;
            Expect.DoesNotThrow(() => result = MEM.HealGoop.Worker.Apply(new DamageInfo(MEM.HealGoop, 1f), pawn),
                "heal-goop on a dead pawn should not throw");
            Expect.IsNull(pawn.health.hediffSet.GetFirstHediffOfDef(MEM.Numbing), "dead pawns should not get the numbing hediff");
            Expect.AreApproximatelyEqual(0f, result.totalDamageDealt, "no damage dealt");
        }

        [Test]
        public void IgnoresBuildings()
        {
            IntVec3 cell = world.Area(3).CenterCell;
            Thing wall = world.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.WoodLog), cell);
            wall.HitPoints = wall.MaxHitPoints - 10;

            TestWorld.Goop(wall);

            Expect.AreEqual(wall.MaxHitPoints - 10, wall.HitPoints, "heal-goop should neither damage nor repair buildings");
            Expect.IsFalse(wall.Destroyed, "the wall should still stand");
        }
    }
}
