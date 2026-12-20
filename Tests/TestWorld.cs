using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MoreEccentricMissiles.Tests
{
    /// <summary>Defs of the mod, looked up by name so a renamed def fails the tests instead of the build.</summary>
    public static class MEM
    {
        public static DamageDef HealGoop => DefDatabase<DamageDef>.GetNamed("ETDG_Custom_HealGoop");
        public static HediffDef Numbing => DefDatabase<HediffDef>.GetNamed("ETDG_Custom_HealGoopNumbing");
        public static ThoughtDef Disgust => DefDatabase<ThoughtDef>.GetNamed("ETDG_Custom_HealGoopDisgust");
        public static ThoughtDef Sticky => DefDatabase<ThoughtDef>.GetNamed("ETDG_Custom_HealGoopSticky");
        public static ThingDef GoopFilth => DefDatabase<ThingDef>.GetNamed("ETDG_Custom_Filth_HealGoop");
        public static ThingDef M71Ordnance => DefDatabase<ThingDef>.GetNamed("ETDG_Custom_Ordnance_M71PGM");
        public static ThingDef M71Projectile => DefDatabase<ThingDef>.GetNamed("ETDG_Custom_Projectile_M71PGM");
        public static ThingDef M73Ordnance => DefDatabase<ThingDef>.GetNamed("ETDG_Custom_Ordnance_M73PGM_Heal");
        public static ThingDef M73Projectile => DefDatabase<ThingDef>.GetNamed("ETDG_Custom_Projectile_M73PGM_Heal");

        public static ThingDef M72Chemlight => DefDatabase<ThingDef>.GetNamed(M72ChemlightName);

        public const string M72OrdnanceName = "ETDG_Custom_Ordnance_M72PGM_Flare";
        public const string M72ProjectileName = "ETDG_Custom_Projectile_M72PGM_Flare";
        public const string M72ChemlightName = "ETDG_Custom_Projectile_M72_Chemlight";
        public const string LandedChemlightName = "EccentricGlowingChemlightOrange";
        public const string Flares2 = "Aelanna.EccentricTech.Flares2";
    }

    /// <summary>
    /// Builds the scene for one test on DevTools' shared map and undoes it in <see cref="Dispose"/>:
    /// spawned things and pawns, filth and gas in the used areas. Areas are open, unroofed and clear
    /// (missiles fly overhead, a roof would stop them).
    /// </summary>
    public class TestWorld : IDisposable
    {
        public readonly Map Map = Find.CurrentMap;

        private readonly bool oldRainbow = MoreEccentricMissilesMod.Settings.rainbow;
        private readonly string oldColour = MoreEccentricMissilesMod.Settings.colour;

        /// <summary>Starts every test with the default M72 colour; <see cref="Dispose"/> restores the settings.</summary>
        public TestWorld()
        {
            MoreEccentricMissilesMod.Settings.rainbow = false;
            MoreEccentricMissilesMod.Settings.colour = MissileSettings.DefaultColour;
        }

        private readonly List<Thing> spawned = new List<Thing>();
        private readonly List<CellRect> usedRects = new List<CellRect>();
        private readonly List<IntVec3> roofedCells = new List<IntVec3>();

        // ---- Scene ----

        /// <summary>A free, unroofed, standable square of <paramref name="size"/> x <paramref name="size"/> cells, cleared of plants, filth and items.</summary>
        public CellRect Area(int size = 11) => Clear(FindFreeRect(size, size));

        /// <summary>A free strip of <paramref name="length"/> (along x) x <paramref name="width"/> cells, like <see cref="Area"/>: room for a long flight.</summary>
        public CellRect Strip(int length, int width = 5) => Clear(FindFreeRect(length, width));

        /// <summary>Puts a roof (default: constructed) on <paramref name="cell"/>; <see cref="Dispose"/> removes it again.</summary>
        public void Roof(IntVec3 cell, RoofDef roof = null)
        {
            Map.roofGrid.SetRoof(cell, roof ?? RoofDefOf.RoofConstructed);
            roofedCells.Add(cell);
        }

        private CellRect Clear(CellRect rect)
        {
            usedRects.Add(rect);
            foreach (IntVec3 cell in rect)
            {
                foreach (Thing thing in cell.GetThingList(Map).ToList())
                {
                    if (thing is Plant || thing is Filth || thing.def.category == ThingCategory.Item)
                    {
                        thing.Destroy(DestroyMode.Vanish);
                    }
                }
            }
            return rect;
        }

        /// <summary>
        /// A naked adult colonist with no hediffs, drafted so it stays on its cell while the game ticks.
        /// </summary>
        public Pawn Colonist(IntVec3 cell)
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, allowAddictions: false,
                developmentalStages: DevelopmentalStage.Adult));
            pawn.apparel?.DestroyAll();
            pawn.equipment?.DestroyAllEquipment();
            pawn.health.RemoveAllHediffs();
            Spawn(pawn, cell);
            if (pawn.drafter != null)
            {
                pawn.drafter.Drafted = true;
            }
            return pawn;
        }

        /// <summary>A player animal (no mood need) with no hediffs.</summary>
        public Pawn Animal(IntVec3 cell, string kindDefName = "Muffalo")
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named(kindDefName), Faction.OfPlayer,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false));
            pawn.health.RemoveAllHediffs();
            Spawn(pawn, cell);
            return pawn;
        }

        /// <summary>A factionless mechanoid. Only for tests that don't tick (it would act on its own).</summary>
        public Pawn Mech(IntVec3 cell, string kindDefName = "Mech_Scyther")
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named(kindDefName), null,
                forceGenerateNewPawn: true));
            pawn.health.RemoveAllHediffs();
            Spawn(pawn, cell);
            return pawn;
        }

        public Thing Spawn(Thing thing, IntVec3 cell, Rot4? rot = null)
        {
            if (thing.def.CanHaveFaction && thing.Faction == null && !(thing is Pawn))
            {
                thing.SetFactionDirect(Faction.OfPlayer);
            }
            Thing result = GenSpawn.Spawn(thing, cell, Map, rot ?? Rot4.North);
            spawned.Add(result);
            return result;
        }

        /// <summary>
        /// Spawns <paramref name="projectileDef"/> at <paramref name="spawnAt"/> (default: <paramref name="from"/>) and launches
        /// it from <paramref name="from"/> at <paramref name="target"/> like a Defense Grid launcher does (intended target = the target).
        /// Spawning it on the target cell lets a test call <see cref="Impact"/> right away.
        /// </summary>
        public Projectile Launch(ThingDef projectileDef, IntVec3 from, LocalTargetInfo target, IntVec3? spawnAt = null)
        {
            var projectile = (Projectile)GenSpawn.Spawn(projectileDef, spawnAt ?? from, Map);
            spawned.Add(projectile);
            projectile.Launch(null, from.ToVector3Shifted(), target, target, ProjectileHitFlags.IntendedTarget);
            return projectile;
        }

        // ---- Hediffs ----

        /// <summary>The first not-missing part of <paramref name="partDefName"/>; null: the body's core part (torso, thorax).</summary>
        public static BodyPartRecord Part(Pawn pawn, string partDefName)
        {
            if (partDefName == null)
            {
                return pawn.RaceProps.body.corePart;
            }
            BodyPartRecord part = pawn.health.hediffSet.GetNotMissingParts().FirstOrDefault(p => p.def.defName == partDefName);
            if (part == null)
            {
                throw new InvalidOperationException($"{pawn} has no {partDefName}");
            }
            return part;
        }

        /// <summary>An untended injury (default: a cut of severity 3 on a leg).</summary>
        public static Hediff_Injury Injure(Pawn pawn, HediffDef injury = null, string partDefName = "Leg", float severity = 3f)
        {
            var hediff = (Hediff_Injury)HediffMaker.MakeHediff(injury ?? HediffDefOf.Cut, pawn, Part(pawn, partDefName));
            hediff.Severity = severity;
            pawn.health.AddHediff(hediff);
            return hediff;
        }

        /// <summary>A freshly cut-off finger: a fresh missing part, which bleeds and can be tended.</summary>
        public static Hediff_MissingPart CutOff(Pawn pawn, string partDefName = "Finger")
        {
            BodyPartRecord part = Part(pawn, partDefName);
            var missing = (Hediff_MissingPart)HediffMaker.MakeHediff(HediffDefOf.MissingBodyPart, pawn, part);
            missing.lastInjury = HediffDefOf.Cut;
            missing.IsFresh = true;
            pawn.health.AddHediff(missing, part);
            return pawn.health.hediffSet.hediffs.OfType<Hediff_MissingPart>().First(h => h.Part == part);
        }

        public static bool IsTended(Hediff hediff) => hediff.IsTended();

        public static float TendQuality(Hediff hediff) => hediff.TryGetComp<HediffComp_TendDuration>()?.tendQuality ?? -1f;

        public static List<Hediff_Injury> Injuries(Pawn pawn) => pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList();

        public static bool HasMemory(Pawn pawn, ThoughtDef def) => pawn.needs?.mood?.thoughts?.memories?.GetFirstMemoryOfDef(def) != null;

        public static int MemoryCount(Pawn pawn, ThoughtDef def) =>
            pawn.needs?.mood?.thoughts?.memories?.Memories.Count(m => m.def == def) ?? 0;

        /// <summary>Hits <paramref name="victim"/> with one heal-goop "damage" the way an explosion cell does.</summary>
        public static void Goop(Thing victim)
        {
            victim.TakeDamage(new DamageInfo(MEM.HealGoop, 1f));
        }

        /// <summary>Calls the projectile's protected Impact (no flight): what happens when it lands on its target.</summary>
        public static void Impact(Projectile projectile, Thing hitThing, bool blockedByShield)
        {
            AccessTools.Method(typeof(Projectile), "Impact").Invoke(projectile, new object[] { hitThing, blockedByShield });
        }

        public bool AnyExplosionRunning => Map.listerThings.ThingsOfDef(ThingDefOf.Explosion).Count > 0;

        // ---- Cleanup ----

        public void Dispose()
        {
            MoreEccentricMissilesMod.Settings.rainbow = oldRainbow;
            MoreEccentricMissilesMod.Settings.colour = oldColour;
            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                Thing thing = spawned[i];
                if (thing is Pawn pawn && pawn.Dead && pawn.Corpse != null && !pawn.Corpse.Destroyed)
                {
                    pawn.Corpse.Destroy(DestroyMode.Vanish);
                }
                if (!thing.Destroyed)
                {
                    thing.Destroy(DestroyMode.Vanish);
                }
            }
            spawned.Clear();
            foreach (Thing explosion in Map.listerThings.ThingsOfDef(ThingDefOf.Explosion).ToList())
            {
                explosion.Destroy(DestroyMode.Vanish);
            }
            foreach (CellRect rect in usedRects)
            {
                foreach (IntVec3 cell in rect.ExpandedBy(3).ClipInsideMap(Map))
                {
                    foreach (Thing thing in cell.GetThingList(Map).ToList())
                    {
                        if (thing is Filth || thing is Projectile || thing.def.category == ThingCategory.Mote
                            || thing.def.defName.Contains("Flare") || thing.def.defName.Contains("Chemlight"))
                        {
                            thing.Destroy(DestroyMode.Vanish);
                        }
                    }
                }
            }
            Map.gasGrid.Debug_ClearAll();
            usedRects.Clear();
            foreach (IntVec3 cell in roofedCells)
            {
                Map.roofGrid.SetRoof(cell, null);
            }
            roofedCells.Clear();
        }

        private CellRect FindFreeRect(int sizeX, int sizeZ)
        {
            foreach (IntVec3 corner in Map.AllCells.InRandomOrder())
            {
                var rect = new CellRect(corner.x, corner.z, sizeX, sizeZ);
                if (!rect.ExpandedBy(4).InBounds(Map) || usedRects.Any(r => r.ExpandedBy(4).Overlaps(rect)))
                {
                    continue;
                }
                bool free = true;
                foreach (IntVec3 cell in rect.ExpandedBy(2))
                {
                    if (!cell.Standable(Map) || cell.Fogged(Map) || cell.Roofed(Map) || cell.GetEdifice(Map) != null
                        || cell.GetFirstPawn(Map) != null || cell.GetTerrain(Map).IsWater)
                    {
                        free = false;
                        break;
                    }
                }
                if (free)
                {
                    return rect;
                }
            }
            throw new InvalidOperationException($"no free unroofed {sizeX}x{sizeZ} area on the test map");
        }
    }
}
