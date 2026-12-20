using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DevTools.Testing;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MoreEccentricMissiles.Tests
{
    /// <summary>
    /// The missiles on the map: Projectile_HealGoopMissile's impact damage + heal-goop explosion (direct Impact call and a
    /// real staged flight), the M71 / M72 explosions,
    /// and the M72's chemlight trail (Projectile_FlareDropMissile, Projectile_FallingLight). These tick the game.
    /// </summary>
    [TestFixture(TestType.Playing)]
    [ErrorsAllowed("Resolution too small")]
    [WarningsAllowed("Resolution too small")]
    public class MissileTests
    {
        private const int ExplosionTimeout = 300;
        private const int FlightTimeout = 2500;
        private const int FallTimeout = 300;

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
        public IEnumerator M72FlightBurstsWithoutHarm()
        {
            CellRect area = world.Area(11);
            IntVec3 target = area.CenterCell;
            ThingDef projectile = DefDatabase<ThingDef>.GetNamed(MEM.M72ProjectileName);
            ThingDef landedDef = DefDatabase<ThingDef>.GetNamed(MEM.LandedChemlightName);
            Pawn colonist = world.Colonist(Offset(target, 1));
            Expect.IsNull(projectile.projectile.preExplosionSpawnThingDef, "the M72 has no flare");
            Projectile missile = world.Launch(projectile, Offset(target, -8), target);

            yield return new WaitUntilTimeout(() => missile.Destroyed, FlightTimeout);
            yield return new WaitUntilTimeout(() => !world.AnyExplosionRunning, ExplosionTimeout);
            ThingDef burst = projectile.GetModExtension<ProjectileExtension_FlareDrop>().burstProjectile;
            yield return new WaitUntilTimeout(() => world.Map.listerThings.ThingsOfDef(burst).Count == 0, FallTimeout);

            try
            {
                // Only wounds: the pawn is naked and the map ticks, so unrelated hediffs can appear.
                Expect.IsEmpty(TestWorld.Injuries(colonist), "the shockwave should not hurt a pawn standing next to it, has "
                    + string.Join(", ", colonist.health.hediffSet.hediffs.Select(h => h.def.defName)));
                Expect.IsFalse(colonist.Dead || colonist.Downed, "the pawn should be fine");
            }
            finally
            {
                foreach (Thing light in world.Map.listerThings.ThingsOfDef(landedDef).Where(t => t.Position.DistanceTo(target) < 45f).ToList())
                {
                    light.Destroy(DestroyMode.Vanish);
                }
            }
        }

        [Test]
        [LoadIfModsActive(MEM.Flares2)]
        public IEnumerator M72FlightDropsAChemlightTrail()
        {
            // 46 cells: drops at 8, 16, 24 and 32 cells of flight, the 5th would be within 12 cells of the target.
            CellRect strip = world.Strip(46);
            IntVec3 from = new IntVec3(strip.minX, 0, strip.CenterCell.z);
            IntVec3 target = new IntVec3(strip.maxX, 0, strip.CenterCell.z);
            ThingDef projectile = DefDatabase<ThingDef>.GetNamed(MEM.M72ProjectileName);
            ProjectileExtension_FlareDrop drop = projectile.GetModExtension<ProjectileExtension_FlareDrop>();
            ThingDef landedDef = DefDatabase<ThingDef>.GetNamed(MEM.LandedChemlightName);
            // The burst at the target would put lights on the strip too; this test is about the trail.
            ThingDef burst = drop.burstProjectile;
            drop.burstProjectile = null;
            Projectile_FlareDropMissile missile;
            try
            {
                missile = world.Launch(projectile, from, target) as Projectile_FlareDropMissile;
                Expect.IsNotNull(missile, "the M72 projectile should spawn as Projectile_FlareDropMissile");
                yield return new WaitUntilTimeout(() => missile.Destroyed, FlightTimeout);
            }
            finally
            {
                drop.burstProjectile = burst;
            }
            yield return new WaitUntilTimeout(() => world.Map.listerThings.ThingsOfDef(drop.dropProjectile).Count == 0, FallTimeout);

            List<Thing> lights = strip.ExpandedBy(3).ClipInsideMap(world.Map).Cells
                .SelectMany(c => c.GetThingList(world.Map)).Where(t => t.def == landedDef).ToList();
            Expect.InRange(missile.Drops, 3, 5, "a 46-cell flight should drop 3 to 5 chemlights (every 8 cells)");
            Expect.AreEqual(missile.Drops, lights.Count, "every dropped chemlight should land and glow");
            Expect.All(lights, l => l.Position.DistanceTo(target) >= drop.stopDistance - drop.driftDistance - 1.5f,
                "no chemlight should land in the part the sky flare lights");
            Expect.All(lights, l => l.Position.DistanceTo(from) >= drop.dropInterval - 1.5f,
                "the first chemlight should drop one interval away from the launcher");
            List<int> xs = lights.Select(l => l.Position.x).OrderBy(x => x).ToList();
            for (int i = 1; i < xs.Count; i++)
            {
                Expect.GreaterThanOrEqualTo(xs[i] - xs[i - 1], (int)drop.dropInterval - 2, "chemlights should be spread along the path");
            }
        }

        [Test]
        [LoadIfModsActive(MEM.Flares2)]
        public IEnumerator M72BurstLightsTheTargetThenThrowsFar()
        {
            CellRect area = world.Area(11);
            IntVec3 target = area.CenterCell;
            ThingDef projectile = DefDatabase<ThingDef>.GetNamed(MEM.M72ProjectileName);
            ProjectileExtension_FlareDrop drop = projectile.GetModExtension<ProjectileExtension_FlareDrop>();
            ThingDef landedDef = DefDatabase<ThingDef>.GetNamed(MEM.LandedChemlightName);
            // Short flight: too short for any trail light (none within the last stopDistance cells), so the burst has all 30.
            IntVec3 from = Offset(target, -(int)drop.stopDistance + 2);
            var missile = world.Launch(projectile, from, target) as Projectile_FlareDropMissile;
            Expect.IsNotNull(missile, "the M72 projectile should spawn as Projectile_FlareDropMissile");
            Expect.AreEqual(0, missile.BurstLights, "nothing is thrown before the missile arrives");

            yield return new WaitUntilTimeout(() => missile.Destroyed, FlightTimeout);
            Expect.AreEqual(0, missile.Drops, "the short flight should drop no trail light");
            // Cells that are roofed, impassable or off the map get no light, so on a real map a few can be missing.
            Expect.InRange(missile.BurstLights, 8, drop.burstMaxLights,
                $"the burst should throw its lights (threw {missile.BurstLights}, map {world.Map.Size})");
            yield return new WaitUntilTimeout(() => world.Map.listerThings.ThingsOfDef(drop.burstProjectile).Count == 0, FallTimeout);

            List<Thing> lights = world.Map.listerThings.ThingsOfDef(landedDef).Where(t => t.Position.DistanceTo(target) < drop.burstFarRadius * 1.3f).ToList();
            try
            {
                Expect.GreaterThanOrEqualTo(lights.Count, missile.BurstLights / 2, "most thrown chemlights should land and glow (covered cells swallow some)");
                float nearMax = drop.burstNearRadius * (1f + drop.burstRadialJitter) + 1.5f;
                Expect.IsTrue(lights.Any(l => l.Position.DistanceTo(target) <= 1.5f), "one chemlight should land right below the burst");
                Expect.GreaterThanOrEqualTo(lights.Count(l => l.Position.DistanceTo(target) <= nearMax), 4, "the target should be lit by a ring of chemlights");
                Expect.GreaterThanOrEqualTo(lights.Count(l => l.Position.DistanceTo(target) > drop.burstFarRadius * 0.6f), 5, "some chemlights should be thrown far");
                Expect.All(lights, l => l.Position.DistanceTo(target) <= drop.burstFarRadius * (1f + drop.burstRadialJitter) + 1.5f, "no chemlight should land beyond the far ring");
            }
            finally
            {
                foreach (Thing light in lights)
                {
                    light.Destroy(DestroyMode.Vanish);
                }
            }
        }

        [Test]
        [LoadIfModsActive(MEM.Flares2)]
        public IEnumerator M72BurstShrinksByEveryLightDroppedOnTheWay()
        {
            CellRect strip = world.Strip(46);
            IntVec3 from = new IntVec3(strip.minX, 0, strip.CenterCell.z);
            IntVec3 target = new IntVec3(strip.maxX, 0, strip.CenterCell.z);
            ThingDef projectile = DefDatabase<ThingDef>.GetNamed(MEM.M72ProjectileName);
            ProjectileExtension_FlareDrop drop = projectile.GetModExtension<ProjectileExtension_FlareDrop>();
            ThingDef landedDef = DefDatabase<ThingDef>.GetNamed(MEM.LandedChemlightName);
            var missile = world.Launch(projectile, from, target) as Projectile_FlareDropMissile;

            yield return new WaitUntilTimeout(() => missile.Destroyed, FlightTimeout);
            yield return new WaitUntilTimeout(() => world.Map.listerThings.ThingsOfDef(drop.burstProjectile).Count == 0
                && world.Map.listerThings.ThingsOfDef(drop.dropProjectile).Count == 0, FallTimeout);
            try
            {
                Expect.GreaterThanOrEqualTo(missile.Drops, 3, "the long flight should drop trail lights");
                Expect.LessThanOrEqualTo(missile.BurstLights, drop.burstMaxLights - missile.Drops, "every light dropped on the way should be missing from the burst");
                Expect.GreaterThanOrEqualTo(missile.BurstLights, (drop.burstMaxLights - missile.Drops) / 2, "the burst should still use the rest of the budget");
            }
            finally
            {
                foreach (Thing light in world.Map.listerThings.ThingsOfDef(landedDef).Where(t => t.Position.DistanceTo(target) < 45f || t.Position.DistanceTo(from) < 30f).ToList())
                {
                    light.Destroy(DestroyMode.Vanish);
                }
            }
        }

        [Test]
        [LoadIfModsActive(MEM.Flares2)]
        public IEnumerator M72BurstsAboveAConstructedRoof() => M72BurstsAbove(RoofDefOf.RoofConstructed);

        [Test]
        [LoadIfModsActive(MEM.Flares2)]
        public IEnumerator M72BurstsAboveAMountainRoof() => M72BurstsAbove(RoofDefOf.RoofRockThick);

        private IEnumerator M72BurstsAbove(RoofDef roof)
        {
            CellRect area = world.Area(11);
            IntVec3 target = area.CenterCell;
            ThingDef projectile = DefDatabase<ThingDef>.GetNamed(MEM.M72ProjectileName);
            Pawn colonist = world.Colonist(target);
            world.Roof(target, roof);
            var missile = world.Launch(projectile, Offset(target, -8), target) as Projectile_FlareDropMissile;

            yield return new WaitUntilTimeout(() => missile.Destroyed, FlightTimeout);
            yield return WaitForExplosion();
            yield return WaitForLights(projectile);
            try
            {
                Expect.ReferencesAreEqual(roof, target.GetRoof(world.Map), "the burst in the air should leave the roof intact");
                Expect.IsFalse(colonist.Dead, "the pawn under the roof should live");
                Expect.IsEmpty(TestWorld.Injuries(colonist), "the pawn under the roof should not be hurt");
                Expect.GreaterThan(missile.BurstLights, 0, "the missile should still burst and throw its lights");
            }
            finally
            {
                ClearLights(target);
            }
        }

        [Test]
        public IEnumerator M73BreaksAConstructedRoof()
        {
            CellRect area = world.Area(11);
            IntVec3 target = area.CenterCell;
            world.Roof(target);
            Projectile missile = world.Launch(MEM.M73Projectile, Offset(target, -8), target);

            yield return new WaitUntilTimeout(() => missile.Destroyed, FlightTimeout);
            yield return WaitForExplosion();

            Expect.IsFalse(target.Roofed(world.Map), "the M73 dives into its target, so it should break the roof like other PGMs");
            Expect.IsNotNull(target.GetFirstThing(world.Map, MEM.GoopFilth), "the goop should still burst below");
        }

        [Test]
        [LoadIfModsActive(MEM.Flares2)]
        public IEnumerator M72KeepsLightsForTheBurstOnAVeryLongFlight()
        {
            CellRect strip = world.Strip(46);
            IntVec3 from = new IntVec3(strip.minX, 0, strip.CenterCell.z);
            IntVec3 target = new IntVec3(strip.maxX, 0, strip.CenterCell.z);
            ThingDef projectile = DefDatabase<ThingDef>.GetNamed(MEM.M72ProjectileName);
            ProjectileExtension_FlareDrop drop = projectile.GetModExtension<ProjectileExtension_FlareDrop>();
            // The test map has no room for 200+ cells; dropping far more often uses up the trail lights just the same.
            float interval = drop.dropInterval;
            drop.dropInterval = 0.5f;
            Projectile_FlareDropMissile missile;
            try
            {
                missile = world.Launch(projectile, from, target) as Projectile_FlareDropMissile;
                yield return new WaitUntilTimeout(() => missile.Destroyed, FlightTimeout);
            }
            finally
            {
                drop.dropInterval = interval;
            }
            yield return WaitForLights(projectile);
            try
            {
                Expect.AreEqual(drop.maxDrops, missile.Drops, "the trail should use up all its lights");
                Expect.InRange(missile.BurstLights, 1, drop.burstMaxLights - drop.maxDrops, "the reserved lights should be left for the burst");
            }
            finally
            {
                ClearLights(target);
                ClearLights(from);
            }
        }

        private IEnumerator WaitForLights(ThingDef missileDef)
        {
            ProjectileExtension_FlareDrop drop = missileDef.GetModExtension<ProjectileExtension_FlareDrop>();
            yield return new WaitUntilTimeout(() => world.Map.listerThings.ThingsOfDef(drop.burstProjectile).Count == 0
                && world.Map.listerThings.ThingsOfDef(drop.dropProjectile).Count == 0, FallTimeout);
        }

        private void ClearLights(IntVec3 centre)
        {
            ThingDef landed = DefDatabase<ThingDef>.GetNamed(MEM.LandedChemlightName);
            foreach (Thing light in world.Map.listerThings.ThingsOfDef(landed).Where(t => t.Position.DistanceTo(centre) < 45f).ToList())
            {
                light.Destroy(DestroyMode.Vanish);
            }
        }

        [Test]
        [LoadIfModsActive(MEM.Flares2)]
        public IEnumerator DroppedChemlightFallsAndLands()
        {
            CellRect area = world.Area(11);
            Vector3 start = area.CenterCell.ToVector3Shifted();
            Vector3 end = start + new Vector3(1.5f, 0f, 0f);
            Projectile_FallingLight light = DropChemlight(area.CenterCell, start, end, 6f);
            Expect.AreApproximatelyEqual(6f, light.CurrentHeight, "the chemlight should start at the missile's height");

            yield return new WaitTicks(25);
            float midHeight = light.CurrentHeight;
            Expect.IsFalse(light.Destroyed, "the chemlight should still be falling after 25 ticks");
            Expect.LessThan(midHeight, 6f, "the chemlight should be falling");
            Expect.GreaterThan(midHeight, 0f, "the chemlight should not have landed yet");

            yield return new WaitUntilTimeout(() => light.Destroyed, FallTimeout);

            IntVec3 landing = end.ToIntVec3();
            Expect.IsNotNull(landing.GetFirstThing(world.Map, DefDatabase<ThingDef>.GetNamed(MEM.LandedChemlightName)),
                "the chemlight should glow where it lands");
        }

        [Test]
        [LoadIfModsActive(MEM.Flares2)]
        public IEnumerator DroppedChemlightOnARoofGoesOut()
        {
            CellRect area = world.Area(11);
            Vector3 start = area.CenterCell.ToVector3Shifted();
            Vector3 end = start + new Vector3(1.5f, 0f, 0f);
            IntVec3 landing = end.ToIntVec3();
            world.Roof(landing);
            Projectile_FallingLight light = DropChemlight(area.CenterCell, start, end, 6f);

            yield return new WaitUntilTimeout(() => light.Destroyed, FallTimeout);

            Expect.IsNull(landing.GetFirstThing(world.Map, DefDatabase<ThingDef>.GetNamed(MEM.LandedChemlightName)),
                "a chemlight landing on a roof should not light up under it");
            Expect.IsTrue(landing.Roofed(world.Map), "a falling chemlight should not break the roof");
        }

        private Projectile_FallingLight DropChemlight(IntVec3 cell, Vector3 start, Vector3 end, float height)
        {
            var light = (Projectile_FallingLight)world.Spawn(ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed(MEM.M72ChemlightName)), cell);
            // By reflection: the mod DLL is a 1.6 build, its Vector3 comes from another assembly at compile time
            // (the game maps both to the same type at runtime).
            AccessTools.Method(typeof(Projectile_FallingLight), nameof(Projectile_FallingLight.Drop))
                .Invoke(light, new object[] { null, start, end, height, 1 });
            return light;
        }
    }
}
