using System.Collections.Generic;
using EccentricProjectiles;
using RimWorld;
using UnityEngine;
using Verse;

namespace MoreEccentricMissiles
{
    /// <summary>
    /// How a <see cref="Projectile_FlareDropMissile"/> drops lights along its flight path.
    /// </summary>
    public class ProjectileExtension_FlareDrop : DefModExtension
    {
        /// <summary>A <see cref="Projectile_FallingLight"/> def, dropped from the missile.</summary>
        public ThingDef dropProjectile;

        /// <summary>Ground distance between two drops, in cells.</summary>
        public float dropInterval = 8f;

        /// <summary>No drops closer than this to the target (the burst there lights that part).</summary>
        public float stopDistance = 12f;

        /// <summary>At most this many lights dropped in flight. The rest up to <see cref="burstMaxLights"/> is reserved for the burst.</summary>
        public int maxDrops = 25;

        /// <summary>How far a dropped light drifts along the flight direction while it falls, in cells.</summary>
        public float driftDistance = 1.5f;

        /// <summary>True if <paramref name="def"/> spawns as a <see cref="Projectile_FallingLight"/>, i.e. can be dropped.</summary>
        public static bool IsDroppable(ThingDef def) =>
            def?.thingClass != null && typeof(Projectile_FallingLight).IsAssignableFrom(def.thingClass);

        /// <summary>
        /// A <see cref="Projectile_FallingLight"/> def: at the target the missile bursts in the air and drops these around
        /// it. Empty = no burst.
        /// </summary>
        public ThingDef burstProjectile;

        /// <summary>All lights the missile carries. The burst throws the ones it did not drop on its way.</summary>
        public int burstMaxLights = 30;

        /// <summary>Near ring: lights close around the target, lighting the main area.</summary>
        public int burstNearCount = 6;

        /// <summary>Radius of the near ring in cells.</summary>
        public float burstNearRadius = 5f;

        /// <summary>Far ring: lights thrown out to <see cref="burstFarRadius"/>.</summary>
        public int burstFarCount = 15;

        /// <summary>Radius of the far ring in cells.</summary>
        public float burstFarRadius = 30f;

        /// <summary>Lights scattered at random between the near ring and the far ring.</summary>
        public int burstScatterCount = 8;

        /// <summary>How far a ring light may stray from its ring's radius, as a fraction of the radius.</summary>
        public float burstRadialJitter = 0.15f;

        /// <summary>How far a ring light may stray from its even slot, as a fraction of the slot's width.</summary>
        public float burstAngularJitter = 0.4f;

        /// <summary>Height above the target the lights are thrown from, in cells.</summary>
        public float burstHeight = 6f;

        /// <summary>A burst light takes at least this long to fall, so the one that lands right below does not just appear.</summary>
        public int burstMinFallTicks = 25;

        /// <summary>
        /// Where the burst's lights land, relative to the burst centre, as compass angle and distance in cells, closest first:
        /// one light right below, <see cref="burstNearCount"/> on the near ring, <see cref="burstScatterCount"/> scattered in
        /// between and <see cref="burstFarCount"/> on the far ring (both rings jittered in angle and radius). At most
        /// <paramref name="budget"/> lights are returned; the farthest are the ones left out.
        /// </summary>
        public List<(float angle, float distance)> BurstOffsets(int budget)
        {
            var offsets = new List<(float angle, float distance)> { (0f, 0f) };
            AddRing(offsets, burstNearCount, burstNearRadius);
            AddRing(offsets, burstFarCount, burstFarRadius);
            // Square root: even over the area instead of bunched at the centre; off both rings.
            float inner = burstNearRadius * 1.6f;
            float outer = burstFarRadius * (1f - burstRadialJitter);
            for (int i = 0; i < burstScatterCount; i++)
            {
                float r = Mathf.Sqrt(Rand.Range(inner * inner, outer * outer));
                offsets.Add((Rand.Range(0f, 360f), r));
            }
            offsets.Sort((x, y) => x.distance.CompareTo(y.distance));
            int keep = Mathf.Clamp(Mathf.Min(budget, burstMaxLights), 0, offsets.Count);
            offsets.RemoveRange(keep, offsets.Count - keep);
            return offsets;
        }

        private void AddRing(List<(float angle, float distance)> offsets, int count, float radius)
        {
            float startAngle = Rand.Range(0f, 360f);
            float slot = 360f / Mathf.Max(1, count);
            for (int i = 0; i < count; i++)
            {
                float angle = startAngle + (i + Rand.Range(-burstAngularJitter, burstAngularJitter)) * slot;
                offsets.Add((angle, radius * (1f + Rand.Range(-burstRadialJitter, burstRadialJitter))));
            }
        }

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
            {
                yield return error;
            }
            if (burstProjectile != null && !IsDroppable(burstProjectile))
            {
                yield return $"burstProjectile {burstProjectile.defName} has thingClass {burstProjectile.thingClass}, needs {typeof(Projectile_FallingLight).FullName}";
            }
            if (burstNearCount < 0 || burstFarCount < 0 || burstScatterCount < 0)
            {
                yield return "burstNearCount, burstFarCount and burstScatterCount must be >= 0";
            }
            if (burstNearRadius >= burstFarRadius)
            {
                yield return $"burstNearRadius ({burstNearRadius}) must be smaller than burstFarRadius ({burstFarRadius})";
            }
            if (dropProjectile == null)
            {
                yield return "dropProjectile is not set";
            }
            else if (!IsDroppable(dropProjectile))
            {
                yield return $"dropProjectile {dropProjectile.defName} has thingClass {dropProjectile.thingClass}, needs {typeof(Projectile_FallingLight).FullName}";
            }
            if (dropInterval <= 0f)
            {
                yield return $"dropInterval must be > 0 (is {dropInterval})";
            }
            if (maxDrops < 0)
            {
                yield return $"maxDrops must be >= 0 (is {maxDrops})";
            }
            if (burstProjectile != null && maxDrops >= burstMaxLights)
            {
                yield return $"maxDrops ({maxDrops}) must be smaller than burstMaxLights ({burstMaxLights}), or a long flight leaves nothing for the burst";
            }
        }
    }

    /// <summary>
    /// Eccentric staged missile that drops lights (see <see cref="ProjectileExtension_FlareDrop"/>) every few cells
    /// while it flies and bursts into more at the target, from the ground point under it and from its current drawn height. Nothing is dropped while the
    /// missile is still being ejected from the launcher, nor over roofed or impassable cells (those still count towards
    /// the spacing, so the trail stays even).
    /// </summary>
    public class Projectile_FlareDropMissile : Projectile_ExplosiveStagedWithEffects
    {
        private ProjectileExtension_FlareDrop dropProps;

        private Vector3 lastDropPosition;

        private int drops;

        private int burstLights;

        /// <summary>Fixed at launch, so changing the setting does not recolour a missile in flight. Empty = the drop defs' own colour.</summary>
        private List<ChemlightColourDef> colours = new List<ChemlightColourDef>();

        /// <summary>Lights thrown by the burst at the target (0 before the missile arrives).</summary>
        public int BurstLights => burstLights;

        /// <summary>Lights dropped so far.</summary>
        public int Drops => drops;

        private ProjectileExtension_FlareDrop DropProps =>
            dropProps ?? (dropProps = def.GetModExtension<ProjectileExtension_FlareDrop>());

        public override void Launch(Thing launcher, Vector3 origin, LocalTargetInfo usedTarget, LocalTargetInfo intendedTarget,
            ProjectileHitFlags hitFlags, bool preventFriendlyFire = false, Thing equipment = null, ThingDef targetCoverDef = null)
        {
            base.Launch(launcher, origin, usedTarget, intendedTarget, hitFlags, preventFriendlyFire, equipment, targetCoverDef);
            lastDropPosition = this.origin.Yto0();
            drops = 0;
            colours = MoreEccentricMissilesMod.Settings.ColourSequence();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref lastDropPosition, "lastDropPosition");
            Scribe_Values.Look(ref drops, "drops");
            Scribe_Collections.Look(ref colours, "colours", LookMode.Def);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                // Null in saves from before the colours, null entries for colours that are gone (Ideology removed).
                colours = colours ?? new List<ChemlightColourDef>();
                colours.RemoveAll(c => c == null);
            }
        }

        protected override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (Spawned && !Destroyed)
            {
                TryDropLight();
            }
        }

        protected override void ImpactSomething()
        {
            // It bursts in the air, above any roof. Vanilla would collapse a thin roof onto whoever is below, and swallow the
            // missile without a burst under a thick one.
            Impact(null);
        }

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = Map;
            Vector3 centre = destination.Yto0();
            ProjectileExtension_FlareDrop props = DropProps;
            Thing launcherThing = launcher;
            base.Impact(hitThing, blockedByShield);
            if (!blockedByShield && map != null && props?.burstProjectile != null)
            {
                AirBurstEffects(map, centre, props.burstHeight);
                Burst(props, map, centre, launcherThing);
            }
        }

        /// <summary>
        /// The visible bang, at the height the lights are thrown from: a bright flash, a distortion shockwave, a few glowing puffs,
        /// sparks and smoke. Purely visual.
        /// </summary>
        private static void AirBurstEffects(Map map, Vector3 centre, float height)
        {
            Vector3 air = centre + new Vector3(0f, 0f, height);
            FleckMaker.Static(air, map, FleckDefOf.ExplosionFlash, 16f);
            StaticFleck(air, map, "PlainFlash", 9f);
            StaticFleck(air, map, "ShockwaveFast", 1f);
            for (int i = 0; i < 4; i++)
            {
                FleckMaker.ThrowFireGlow(air + Gen.RandomHorizontalVector(1.2f), map, 2.5f);
            }
            for (int i = 0; i < 24; i++)
            {
                FleckMaker.ThrowMicroSparks(air + Gen.RandomHorizontalVector(1.5f), map);
            }
            for (int i = 0; i < 6; i++)
            {
                FleckMaker.ThrowSmoke(air + Gen.RandomHorizontalVector(2f), map, 2.2f);
            }
        }

        private static void StaticFleck(Vector3 position, Map map, string defName, float scale)
        {
            FleckDef fleck = DefDatabase<FleckDef>.GetNamedSilentFail(defName);
            if (fleck != null)
            {
                FleckMaker.Static(position, map, fleck, scale);
            }
        }

        /// <summary>
        /// Gives <paramref name="light"/> the next colour. One sequence for the whole flight: the burst carries on where the
        /// trail stopped. Lights that were never made (roofed cells etc.) use up no colour.
        /// </summary>
        private void PaintNext(Projectile_FallingLight light)
        {
            if (colours.Count > 0)
            {
                light.LandedThing = colours[(drops + burstLights) % colours.Count].landedThing;
            }
        }

        private void Burst(ProjectileExtension_FlareDrop props, Map map, Vector3 centre, Thing thrower)
        {
            foreach ((float angle, float distance) in props.BurstOffsets(props.burstMaxLights - drops))
            {
                Vector3 landing = centre + Vector3Utility.FromAngleFlat(angle) * distance;
                IntVec3 cell = landing.ToIntVec3();
                if (!cell.InBounds(map) || cell.Roofed(map) || cell.Impassable(map))
                {
                    continue;
                }
                var light = (Projectile_FallingLight)GenSpawn.Spawn(props.burstProjectile, centre.ToIntVec3(), map);
                PaintNext(light);
                light.Drop(thrower, centre, landing, props.burstHeight, props.burstMinFallTicks);
                burstLights++;
            }
        }

        private void TryDropLight()
        {
            ProjectileExtension_FlareDrop props = DropProps;
            if (!ProjectileExtension_FlareDrop.IsDroppable(props?.dropProjectile) || drops >= props.maxDrops || staging?.stageConfig == null
                || staging.stageConfig.type == ProjectileStageType.Launch)
            {
                return;
            }
            Vector3 here = effects.currentExactPosition.Yto0();
            if ((destination.Yto0() - here).MagnitudeHorizontal() < props.stopDistance
                || (here - lastDropPosition).MagnitudeHorizontal() < props.dropInterval)
            {
                return;
            }
            lastDropPosition = here;

            Map map = Map;
            Vector3 landing = here + (destination - origin).Yto0().normalized * props.driftDistance;
            IntVec3 dropCell = here.ToIntVec3();
            IntVec3 landingCell = landing.ToIntVec3();
            if (!dropCell.InBounds(map) || !landingCell.InBounds(map) || landingCell.Roofed(map) || landingCell.Impassable(map))
            {
                return;
            }
            var light = (Projectile_FallingLight)GenSpawn.Spawn(props.dropProjectile, dropCell, map);
            PaintNext(light);
            light.Drop(launcher, here, landing, effects.currentVisualHeight);
            drops++;
        }
    }
}
