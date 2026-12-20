using System.Collections.Generic;
using System.Linq;
using DevTools.Testing;
using EccentricDefenseGrid;
using EccentricProjectiles;
using RimWorld;
using Verse;

namespace MoreEccentricMissiles.Tests
{
    /// <summary>The XML wiring of the three missiles: ordnance → projectile → damage → hediff/thoughts.</summary>
    [TestFixture(TestType.Playing)]
    [ErrorsAllowed("Resolution too small")]
    [WarningsAllowed("Resolution too small")]
    public class DefTests
    {
        [Test]
        public void M73OrdnanceLaunchesTheHealGoopMissile()
        {
            var ordnance = MEM.M73Ordnance as OrdnanceDef;
            Expect.IsNotNull(ordnance, "M73 ordnance should be an EccentricDefenseGrid.OrdnanceDef");
            Expect.ReferencesAreEqual(MEM.M73Projectile, ordnance.ordnance.projectile, "M73 ordnance should fire the M73 projectile");
            Expect.IsTrue(ordnance.ordnance.activeTracking, "M73 should track its target");
            Expect.IsTrue(ordnance.ordnance.targetParams.canTargetPawns, "M73 should be able to target pawns");
            Expect.IsFalse(ordnance.ordnance.targetParams.canTargetBuildings, "M73 should not target buildings");
            Expect.AreApproximatelyEqual(1.9f, ordnance.ordnance.effectRadius, "M73 effect radius shown in the UI");
        }

        [Test]
        public void M73ProjectileUsesTheModClassAndImpactDamage()
        {
            ThingDef projectile = MEM.M73Projectile;
            Expect.AreEqual(typeof(Projectile_HealGoopMissile), projectile.thingClass, "M73 projectile thingClass");
            Expect.ReferencesAreEqual(MEM.HealGoop, projectile.projectile.damageDef, "M73 explosion should deal heal-goop");
            Expect.AreApproximatelyEqual(1.9f, projectile.projectile.explosionRadius, "M73 explosion radius");
            Expect.ReferencesAreEqual(MEM.GoopFilth, projectile.projectile.postExplosionSpawnThingDef, "M73 should leave heal-goop filth");

            var impact = projectile.GetModExtension<ProjectileExtension_ImpactDamage>();
            Expect.IsNotNull(impact, "M73 should have ProjectileExtension_ImpactDamage");
            Expect.ReferencesAreEqual(DamageDefOf.Blunt, impact.damageDef, "M73 impact damage type");
            Expect.AreEqual(5, impact.amount, "M73 impact damage amount");

            var effects = projectile.GetModExtension<ModExtension_ProjectileEffects>();
            Expect.IsNotNull(effects, "M73 should keep the Eccentric staged flight effects");
            Expect.IsTrue(effects.activeTracking, "M73 projectile should track its target in flight");
        }

        [Test]
        public void M73OrdnanceCookOffSpreadsHealGoop()
        {
            var explosive = MEM.M73Ordnance.GetCompProperties<CompProperties_Explosive>();
            Expect.IsNotNull(explosive, "M73 ordnance should be explosive");
            Expect.ReferencesAreEqual(MEM.HealGoop, explosive.explosiveDamageType, "a burning M73 should burst into heal-goop");
            Expect.ReferencesAreEqual(DamageDefOf.Flame, explosive.requiredDamageTypeToExplode, "only fire should set off a stored M73");
        }

        [Test]
        public void HealGoopDamageDefIsHarmless()
        {
            DamageDef goop = MEM.HealGoop;
            Expect.AreEqual(typeof(DamageWorker_HealGoop), goop.workerClass, "heal-goop workerClass");
            Expect.IsFalse(goop.harmsHealth, "heal-goop should not harm health");
            Expect.IsFalse(goop.makesBlood, "heal-goop should not make blood");
            Expect.IsFalse(goop.canInterruptJobs, "heal-goop should not interrupt jobs");
            Expect.IsTrue(goop.consideredHelpful, "heal-goop should count as helpful");
        }

        [Test]
        public void HealGoopExtensionPointsAtTheModDefs()
        {
            var props = MEM.HealGoop.GetModExtension<DamageExtension_HealGoop>();
            Expect.IsNotNull(props, "heal-goop should carry DamageExtension_HealGoop");
            Expect.AreApproximatelyEqual(0.4f, props.tendQualityRange.min, "min tend quality");
            Expect.AreApproximatelyEqual(0.8f, props.tendQualityRange.max, "max tend quality");
            Expect.ReferencesAreEqual(MEM.Numbing, props.hediff, "heal-goop hediff");
            Expect.ReferencesAreEqual(MEM.Disgust, props.thought, "heal-goop thought");
            Expect.IsTrue(props.removeThoughts != null && props.removeThoughts.Contains(MEM.Sticky),
                "heal-goop should remove the sticky follow-up thought before giving the disgust thought");
        }

        [Test]
        public void NumbingHediffDullsPainForSixHours()
        {
            HediffDef numbing = MEM.Numbing;
            Expect.IsFalse(numbing.isBad, "numbing should not be a bad hediff");
            Expect.AreApproximatelyEqual(0.8f, numbing.stages[0].painFactor, "numbing pain factor");
            var disappears = numbing.CompProps<HediffCompProperties_Disappears>();
            Expect.IsNotNull(disappears, "numbing should disappear on its own");
            Expect.AreEqual(15000, disappears.disappearsAfterTicks.min, "numbing should last 15000 ticks (min)");
            Expect.AreEqual(15000, disappears.disappearsAfterTicks.max, "numbing should last 15000 ticks (max)");
        }

        [Test]
        public void ThoughtChainDisgustThenSticky()
        {
            Expect.ReferencesAreEqual(MEM.Sticky, MEM.Disgust.nextThought, "disgust should turn into sticky");
            Expect.AreApproximatelyEqual(-10f, MEM.Disgust.stages[0].baseMoodEffect, "disgust mood");
            Expect.AreApproximatelyEqual(-5f, MEM.Sticky.stages[0].baseMoodEffect, "sticky mood");
            Expect.AreApproximatelyEqual(1f, MEM.Disgust.durationDays, "disgust duration");
            Expect.AreApproximatelyEqual(1f, MEM.Sticky.durationDays, "sticky duration");
            Expect.AreEqual(1, MEM.Disgust.stackLimit, "disgust should not stack");
            Expect.IsNull(MEM.Sticky.nextThought, "sticky should be the end of the chain");
        }

        [Test]
        public void M71OrdnanceLaunchesTheSmokeMissile()
        {
            var ordnance = MEM.M71Ordnance as OrdnanceDef;
            Expect.IsNotNull(ordnance, "M71 ordnance should be an OrdnanceDef");
            Expect.ReferencesAreEqual(MEM.M71Projectile, ordnance.ordnance.projectile, "M71 ordnance should fire the M71 projectile");
            Expect.ReferencesAreEqual(DamageDefOf.Smoke, MEM.M71Projectile.projectile.damageDef, "M71 damage type");
            Expect.AreEqual(GasType.BlindSmoke, MEM.M71Projectile.projectile.postExplosionGasType, "M71 should leave blind smoke");
            Expect.AreApproximatelyEqual(10f, MEM.M71Projectile.projectile.explosionRadius, "M71 smoke radius");
        }

        [TestCase("ETDG_Custom_Ordnance_M71PGM")]
        [TestCase("ETDG_Custom_Ordnance_M73PGM_Heal")]
        public void OrdnanceIsCraftable(string ordnanceDefName)
        {
            ThingDef ordnance = DefDatabase<ThingDef>.GetNamed(ordnanceDefName);
            RecipeDef recipe = DefDatabase<RecipeDef>.AllDefs.FirstOrDefault(r => r.ProducedThingDef == ordnance);
            Expect.IsNotNull(recipe, $"{ordnanceDefName} should have a generated recipe");
            Expect.IsTrue(recipe.AllRecipeUsers.Any(), $"{ordnanceDefName} recipe should have a workbench");
            Expect.IsTrue(recipe.researchPrerequisite != null || (recipe.researchPrerequisites?.Count ?? 0) > 0,
                $"{ordnanceDefName} recipe should need research");
        }

        [Test]
        public void M73RecipeNeedsMedicineProduction()
        {
            RecipeDef recipe = DefDatabase<RecipeDef>.AllDefs.First(r => r.ProducedThingDef == MEM.M73Ordnance);
            ResearchProjectDef medicine = DefDatabase<ResearchProjectDef>.GetNamed("MedicineProduction");
            bool needs = recipe.researchPrerequisite == medicine
                || (recipe.researchPrerequisites != null && recipe.researchPrerequisites.Contains(medicine));
            Expect.IsTrue(needs, "M73 should need MedicineProduction");
            Expect.IsTrue(MEM.M73Ordnance.costList.Any(c => c.thingDef == ThingDefOf.MedicineUltratech && c.count == 4),
                "M73 should cost 4 glitterworld medicine");
        }

        [Test]
        [LoadIfModsInactive(MEM.Flares2)]
        public void M72FlareAbsentWithoutFlares2()
        {
            Expect.IsNull(DefDatabase<ThingDef>.GetNamedSilentFail(MEM.M72OrdnanceName), "M72 ordnance should not load without Flares2");
            Expect.IsNull(DefDatabase<ThingDef>.GetNamedSilentFail(MEM.M72ProjectileName), "M72 projectile should not load without Flares2");
            Expect.IsNull(DefDatabase<ThingDef>.GetNamedSilentFail(MEM.M72ChemlightName), "M72 chemlight should not load without Flares2");
        }

        [Test]
        [LoadIfModsActive(MEM.Flares2)]
        public void M72FlareLoadsWithFlares2()
        {
            var ordnance = DefDatabase<ThingDef>.GetNamedSilentFail(MEM.M72OrdnanceName) as OrdnanceDef;
            ThingDef projectile = DefDatabase<ThingDef>.GetNamedSilentFail(MEM.M72ProjectileName);
            Expect.IsNotNull(ordnance, "M72 ordnance should load with Flares2");
            Expect.IsNotNull(projectile, "M72 projectile should load with Flares2");
            Expect.ReferencesAreEqual(projectile, ordnance.ordnance.projectile, "M72 ordnance should fire the M72 projectile");
            Expect.IsNull(projectile.projectile.preExplosionSpawnThingDef, "M72 should not spawn a sky flare any more");
            DamageDef pop = projectile.projectile.damageDef;
            Expect.AreEqual("ETDG_Custom_AirBurst", pop.defName, "M72 should explode with the air burst");
            Expect.IsFalse(pop.harmsHealth, "the air burst should not harm anyone");
            Expect.AreEqual(0, pop.defaultDamage, "the air burst should do no damage");
            Expect.GreaterThan(projectile.projectile.explosionRadius, 0f, "the air burst should have a shockwave");
        }

        [Test]
        [LoadIfModsActive(MEM.Flares2)]
        public void M72DropsOrangeChemlights()
        {
            ThingDef ordnance = DefDatabase<ThingDef>.GetNamed(MEM.M72OrdnanceName);
            ThingDef projectile = DefDatabase<ThingDef>.GetNamed(MEM.M72ProjectileName);
            Expect.ReferencesAreEqual(typeof(Projectile_FlareDropMissile), projectile.thingClass, "M72 projectile class");
            var drop = projectile.GetModExtension<ProjectileExtension_FlareDrop>();
            Expect.IsNotNull(drop, "M72 should have a flare drop extension");
            Expect.AreEqual(MEM.M72ChemlightName, drop.dropProjectile?.defName, "M72 should drop the M72 chemlight");
            Expect.GreaterThan(drop.dropInterval, 0f, "drop interval");
            Expect.GreaterThan(drop.maxDrops, 0, "max drops");

            ThingDef chemlight = drop.dropProjectile;
            Expect.ReferencesAreEqual(typeof(Projectile_FallingLight), chemlight.thingClass, "M72 chemlight class");
            Expect.IsTrue(chemlight.projectile.flyOverhead, "the chemlight falls from above, it should not hit things on the way");
            var falling = chemlight.GetModExtension<ProjectileExtension_FallingLight>();
            Expect.AreEqual("EccentricGlowingChemlightOrange", falling?.landedThing?.defName, "the chemlight should land as an orange Flares2 chemlight");

            Expect.IsTrue(ordnance.costList.Any(c => c.thingDef == ThingDefOf.Chemfuel && c.count == 70), "M72 should cost 70 chemfuel");
            Expect.IsEmpty(drop.ConfigErrors().ToList(), "the M72 flare drop settings should have no config errors");
            Expect.IsEmpty(falling.ConfigErrors().ToList(), "the M72 chemlight settings should have no config errors");
        }

        [Test]
        [LoadIfModsActive(MEM.Flares2)]
        public void M72BurstIsWired()
        {
            ThingDef projectile = DefDatabase<ThingDef>.GetNamed(MEM.M72ProjectileName);
            var drop = projectile.GetModExtension<ProjectileExtension_FlareDrop>();
            ThingDef burst = drop.burstProjectile;
            Expect.IsNotNull(burst, "M72 should have a burst projectile");
            Expect.IsTrue(ProjectileExtension_FlareDrop.IsDroppable(burst), "the burst projectile should be a falling light");
            Expect.AreEqual("EccentricGlowingChemlightOrange", burst.GetModExtension<ProjectileExtension_FallingLight>()?.landedThing?.defName,
                "burst lights should land as orange chemlights, like the trail");
            Expect.GreaterThan(burst.projectile.speed, MEM.M72Chemlight.projectile.speed, "the burst throws farther, so it should fall faster than the trail light");
            Expect.IsEmpty(drop.ConfigErrors().ToList(), "the M72 flare drop settings should have no config errors");
            Expect.AreEqual(30, drop.burstMaxLights, "the M72 should carry 30 chemlights in all");
            Expect.AreEqual(25, drop.maxDrops, "the M72 should drop at most 25 in flight and keep 5 for the burst");
            Expect.AreEqual(30, 1 + drop.burstNearCount + drop.burstScatterCount + drop.burstFarCount, "the layout should add up to the maximum");
        }

        [Test]
        public void BurstOffsetsAreOneBelowANearRingScatterAndAFarRing()
        {
            var drop = new ProjectileExtension_FlareDrop();
            for (int run = 0; run < 20; run++)
            {
                var offsets = drop.BurstOffsets(30);
                Expect.AreEqual(30, offsets.Count, "one below, near ring, scatter and far ring");
                Expect.AreApproximatelyEqual(0f, offsets[0].distance, "the closest light lands right below the burst");
                for (int i = 1; i < offsets.Count; i++)
                {
                    Expect.GreaterThanOrEqualTo(offsets[i].distance, offsets[i - 1].distance, "lights should come closest first");
                }
                float nearMax = drop.burstNearRadius * (1f + drop.burstRadialJitter) + 0.01f;
                Expect.All(offsets.Skip(1).Take(drop.burstNearCount), o => o.distance <= nearMax, "the next lights should be the near ring");
                float farMin = drop.burstFarRadius * (1f - drop.burstRadialJitter) - 0.01f;
                var far = offsets.Skip(30 - drop.burstFarCount).Select(o => o.distance).ToList();
                Expect.GreaterThanOrEqualTo(far.Min(), farMin, "the farthest lights should be the far ring");
                Expect.GreaterThan(far.Max() - far.Min(), 1f, "the far ring should not be a perfect circle");
            }
        }

        [Test]
        public void BurstBudgetDropsTheFarthestLightsFirst()
        {
            var drop = new ProjectileExtension_FlareDrop();
            Expect.AreEqual(0, drop.BurstOffsets(0).Count, "no budget, no lights");
            Expect.AreEqual(0, drop.BurstOffsets(-4).Count, "a negative budget is no budget");
            var one = drop.BurstOffsets(1);
            Expect.AreEqual(1, one.Count, "budget 1");
            Expect.AreApproximatelyEqual(0f, one[0].distance, "the last light left is the one right below");
            Expect.AreEqual(30, drop.BurstOffsets(99).Count, "never more than the maximum");
            for (int budget = 1; budget <= 30; budget += 4)
            {
                var offsets = drop.BurstOffsets(budget);
                Expect.AreEqual(budget, offsets.Count, "the budget is the number of lights");
                if (budget <= 1 + drop.burstNearCount)
                {
                    Expect.All(offsets, o => o.distance <= drop.burstNearRadius * (1f + drop.burstRadialJitter) + 0.01f,
                        "with a small budget only the lights near the target are left");
                }
            }
        }

        [Test]
        public void FlareDropRejectsAProjectileThatCannotFall()
        {
            var wrongClass = new ProjectileExtension_FlareDrop { dropProjectile = MEM.M71Projectile };
            Expect.IsNotEmpty(wrongClass.ConfigErrors().ToList(), "a dropProjectile that is no Projectile_FallingLight should be a config error");
            Expect.IsFalse(ProjectileExtension_FlareDrop.IsDroppable(MEM.M71Projectile), "the missile should refuse to drop a non-falling projectile");
            Expect.IsNotEmpty(new ProjectileExtension_FlareDrop().ConfigErrors().ToList(), "a missing dropProjectile should be a config error");
            var noReserve = new ProjectileExtension_FlareDrop { dropProjectile = MEM.M71Projectile, burstProjectile = MEM.M71Projectile, maxDrops = 30 };
            Expect.IsTrue(noReserve.ConfigErrors().Any(e => e.StartsWith("maxDrops")), "a trail that can use up every light should be a config error");
            Expect.IsNotEmpty(new ProjectileExtension_FallingLight().ConfigErrors().ToList(), "a missing landedThing should be a config error");
        }
    }
}
