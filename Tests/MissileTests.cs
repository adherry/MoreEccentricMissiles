using System.Collections;
using System.Linq;
using DevTools.Testing;
using RimWorld;
using Verse;

namespace MoreEccentricMissiles.Tests
{
    /// <summary>
    /// The missiles on the map: Projectile_HealGoopMissile's impact damage + heal-goop explosion (direct Impact call and a
    /// real staged flight), and the M71 / M72 explosions. These tick the game.
    /// </summary>
    [TestFixture(TestType.Playing)]
    [ErrorsAllowed("Resolution too small")]
    [WarningsAllowed("Resolution too small")]
    public class MissileTests
    {
        private const int ExplosionTimeout = 300;
        private const int FlightTimeout = 2500;

        private TestWorld world;

        [SetUp]
        public void SetUp() => world = new TestWorld();

        [TearDown]
        public void TearDown() => world?.Dispose();

        private static IntVec3 Offset(IntVec3 cell, int dx, int dz = 0) => new IntVec3(cell.x + dx, 0, cell.z + dz);

        private IEnumerator WaitForExplosion()
        {
            yield return new WaitTicks(2);
            yield return new WaitUntilTimeout(() => !world.AnyExplosionRunning, ExplosionTimeout);
        }

        [Test]
        public IEnumerator ImpactWoundIsTendedByTheGoop()
        {
            CellRect area = world.Area(11);
            IntVec3 target = area.CenterCell;
            Pawn victim = world.Colonist(target);
            Projectile missile = world.Launch(MEM.M73Projectile, Offset(target, -5), victim, spawnAt: target);

            TestWorld.Impact(missile, victim, blockedByShield: false);
            int injuriesRightAfterImpact = TestWorld.Injuries(victim).Count;
            Expect.GreaterThan(injuriesRightAfterImpact, 0, "the direct hit should wound the pawn in the impact cell (5 blunt)");
            Expect.IsTrue(missile.Destroyed, "the missile should explode on impact");

            yield return WaitForExplosion();

            Expect.All(TestWorld.Injuries(victim), h => !h.TendableNow(), "the impact wound should be tended by the goop that follows");
            Expect.Any(TestWorld.Injuries(victim), TestWorld.IsTended, "the impact wound should be tended");
            Expect.IsNotNull(victim.health.hediffSet.GetFirstHediffOfDef(MEM.Numbing), "the victim should be numbed");
            Expect.IsTrue(TestWorld.HasMemory(victim, MEM.Disgust), "the victim should be disgusted");
            Expect.IsFalse(victim.Dead || victim.Downed, "a heal missile should not take anyone down");
        }

        [Test]
        public IEnumerator ShieldBlockedImpactOnlyGoops()
        {
            CellRect area = world.Area(11);
            IntVec3 target = area.CenterCell;
            Pawn victim = world.Colonist(target);
            Projectile missile = world.Launch(MEM.M73Projectile, Offset(target, -5), victim, spawnAt: target);

            TestWorld.Impact(missile, victim, blockedByShield: true);
            Expect.IsEmpty(TestWorld.Injuries(victim), "a shield-blocked missile should not deal its impact damage");

            yield return WaitForExplosion();

            Expect.IsEmpty(TestWorld.Injuries(victim), "the goop should not wound either");
            Expect.IsNotNull(victim.health.hediffSet.GetFirstHediffOfDef(MEM.Numbing), "the goop explosion should still happen");
        }

        [Test]
        public IEnumerator GoopReachesOnlyTheBlastRadius()
        {
            CellRect area = world.Area(11);
            IntVec3 target = area.CenterCell;
            Pawn neighbour = world.Colonist(Offset(target, 1, 1));
            Pawn outside = world.Colonist(Offset(target, 4));
            Hediff_Injury neighbourCut = TestWorld.Injure(neighbour);
            Hediff_Injury outsideCut = TestWorld.Injure(outside);
            Projectile missile = world.Launch(MEM.M73Projectile, Offset(target, -5), target, spawnAt: target);

            TestWorld.Impact(missile, null, blockedByShield: false);
            Expect.AreEqual(1, TestWorld.Injuries(neighbour).Count, "the impact damage should only hit the impact cell");

            yield return WaitForExplosion();

            Expect.IsTrue(TestWorld.IsTended(neighbourCut), "a pawn 1 cell away (within 1.9) should be tended");
            Expect.IsNotNull(neighbour.health.hediffSet.GetFirstHediffOfDef(MEM.Numbing), "a pawn 1 cell away should be numbed");
            Expect.IsFalse(TestWorld.IsTended(outsideCut), "a pawn 4 cells away should not be tended");
            Expect.IsNull(outside.health.hediffSet.GetFirstHediffOfDef(MEM.Numbing), "a pawn 4 cells away should not be numbed");
            Expect.IsFalse(TestWorld.HasMemory(outside, MEM.Disgust), "a pawn 4 cells away should not be disgusted");
            Expect.IsTrue(area.Cells.Any(c => c.GetFirstThing(world.Map, MEM.GoopFilth) != null), "the explosion should leave heal-goop filth");
        }

        [Test]
        public IEnumerator M73FlightHitsAndTendsItsTarget()
        {
            CellRect area = world.Area(15);
            IntVec3 target = area.CenterCell;
            Pawn victim = world.Colonist(target);
            Hediff_Injury oldCut = TestWorld.Injure(victim);
            Projectile missile = world.Launch(MEM.M73Projectile, area.Corners.First(), victim);
            Expect.IsTrue(missile is Projectile_HealGoopMissile, "the M73 projectile should spawn as Projectile_HealGoopMissile");

            yield return new WaitUntilTimeout(() => missile.Destroyed, FlightTimeout);
            yield return WaitForExplosion();

            Expect.GreaterThan(TestWorld.Injuries(victim).Count, 1, "the missile should land on the target and wound it");
            Expect.All(TestWorld.Injuries(victim), h => !h.TendableNow(), "every wound should be tended after the explosion");
            Expect.IsTrue(TestWorld.IsTended(oldCut), "the older cut should be tended too");
            Expect.IsNotNull(victim.health.hediffSet.GetFirstHediffOfDef(MEM.Numbing), "the target should be numbed");
        }

        [Test]
        public IEnumerator M71FlightLeavesBlindSmoke()
        {
            CellRect area = world.Area(15);
            IntVec3 target = area.CenterCell;
            Projectile missile = world.Launch(MEM.M71Projectile, area.Corners.First(), target);

            yield return new WaitUntilTimeout(() => missile.Destroyed, FlightTimeout);
            yield return WaitForExplosion();

            Expect.GreaterThan((int)world.Map.gasGrid.DensityAt(target, GasType.BlindSmoke), 0, "the M71 should fill its target with blind smoke");
            Expect.GreaterThan((int)world.Map.gasGrid.DensityAt(Offset(target, 5), GasType.BlindSmoke), 0, "the smoke should spread over its radius");
        }

        [Test]
        [LoadIfModsActive(MEM.Flares2)]
        public IEnumerator M72FlightLightsAFlare()
        {
            CellRect area = world.Area(15);
            IntVec3 target = area.CenterCell;
            ThingDef projectile = DefDatabase<ThingDef>.GetNamed(MEM.M72ProjectileName);
            ThingDef flare = projectile.projectile.preExplosionSpawnThingDef;
            int flaresBefore = world.Map.listerThings.ThingsOfDef(flare).Count;
            Projectile missile = world.Launch(projectile, area.Corners.First(), target);

            yield return new WaitUntilTimeout(() => missile.Destroyed, FlightTimeout);
            yield return new WaitTicks(2);

            Expect.GreaterThan(world.Map.listerThings.ThingsOfDef(flare).Count, flaresBefore, "the M72 should spawn a sky flare");
        }
    }
}
