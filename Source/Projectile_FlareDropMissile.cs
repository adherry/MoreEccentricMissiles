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

        /// <summary>No drops closer than this to the target (the missile's own flare lights that part).</summary>
        public float stopDistance = 12f;

        /// <summary>At most this many lights per missile.</summary>
        public int maxDrops = 30;

        /// <summary>How far a dropped light drifts along the flight direction while it falls, in cells.</summary>
        public float driftDistance = 1.5f;

        /// <summary>True if <paramref name="def"/> spawns as a <see cref="Projectile_FallingLight"/>, i.e. can be dropped.</summary>
        public static bool IsDroppable(ThingDef def) =>
            def?.thingClass != null && typeof(Projectile_FallingLight).IsAssignableFrom(def.thingClass);

        /// <summary>
        /// A <see cref="Projectile_FallingLight"/> def: at the target the missile bursts in the air and scatters these
        /// around it. Empty = no burst.
        /// </summary>
        public ThingDef burstProjectile;

        /// <summary>The burst ring's radius is this times the glow radius of the missile's flare.</summary>
        public float burstRadiusFactor = 1.5f;

        /// <summary>Burst ring radius in cells when the missile has no flare with a glower to measure.</summary>
        public float burstFallbackRadius = 30f;

        /// <summary>Lights placed around the ring, evenly spaced before the jitter.</summary>
        public int burstRingCount = 16;

        /// <summary>Lights placed at random inside the ring.</summary>
        public int burstInnerCount = 6;

        /// <summary>How far a ring light may stray from the ring radius, as a fraction of the radius.</summary>
        public float burstRadialJitter = 0.15f;

        /// <summary>How far a ring light may stray from its even slot, as a fraction of the slot's width.</summary>
        public float burstAngularJitter = 0.4f;

        /// <summary>Height above the target the lights are thrown from, in cells.</summary>
        public float burstHeight = 6f;

        /// <summary>
        /// Where the burst's lights land, relative to the burst centre, as compass angle and distance in cells: <see cref="burstRingCount"/> lights near the ring of
        /// <paramref name="radius"/> (jittered in angle and radius) plus <see cref="burstInnerCount"/> spread over the disc inside it.
        /// </summary>
        public List<(float angle, float distance)> BurstOffsets(float radius)
        {
            var offsets = new List<(float angle, float distance)>();
            float startAngle = Rand.Range(0f, 360f);
            float slot = 360f / Mathf.Max(1, burstRingCount);
            for (int i = 0; i < burstRingCount; i++)
            {
                float angle = startAngle + (i + Rand.Range(-burstAngularJitter, burstAngularJitter)) * slot;
                float r = radius * (1f + Rand.Range(-burstRadialJitter, burstRadialJitter));
                offsets.Add((angle, r));
            }
            for (int i = 0; i < burstInnerCount; i++)
            {
                // Square root: even over the disc's area instead of bunched at the centre; kept off the very rim.
                float r = radius * 0.85f * Mathf.Sqrt(Rand.Value);
                offsets.Add((Rand.Range(0f, 360f), r));
            }
            return offsets;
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
            if (burstRingCount < 0 || burstInnerCount < 0)
            {
                yield return "burstRingCount and burstInnerCount must be >= 0";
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
        }
    }

    /// <summary>
    /// Eccentric staged missile that drops lights (see <see cref="ProjectileExtension_FlareDrop"/>) every few cells
    /// while it flies, from the ground point under it and from its current drawn height. Nothing is dropped while the
    /// missile is still being ejected from the launcher, nor over roofed or impassable cells (those still count towards
    /// the spacing, so the trail stays even).
    /// </summary>
    public class Projectile_FlareDropMissile : Projectile_ExplosiveStagedWithEffects
    {
        private ProjectileExtension_FlareDrop dropProps;

        private Vector3 lastDropPosition;

        private int drops;

        private int burstLights;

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
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref lastDropPosition, "lastDropPosition");
            Scribe_Values.Look(ref drops, "drops");
        }

        protected override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (Spawned && !Destroyed)
            {
                TryDropLight();
            }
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
                Burst(props, map, centre, launcherThing);
            }
        }

        /// <summary>Radius of the burst ring: the flare's glow radius times the factor, or the fallback.</summary>
        public static float BurstRadius(ProjectileExtension_FlareDrop props, ThingDef flare)
        {
            float glow = flare?.GetCompProperties<CompProperties_Glower>()?.glowRadius ?? 0f;
            return glow > 0f ? glow * props.burstRadiusFactor : props.burstFallbackRadius;
        }

        private void Burst(ProjectileExtension_FlareDrop props, Map map, Vector3 centre, Thing thrower)
        {
            float radius = BurstRadius(props, def.projectile.preExplosionSpawnThingDef);
            foreach ((float angle, float distance) in props.BurstOffsets(radius))
            {
                Vector3 landing = centre + Vector3Utility.FromAngleFlat(angle) * distance;
                IntVec3 cell = landing.ToIntVec3();
                if (!cell.InBounds(map) || cell.Roofed(map) || cell.Impassable(map))
                {
                    continue;
                }
                var light = (Projectile_FallingLight)GenSpawn.Spawn(props.burstProjectile, centre.ToIntVec3(), map);
                light.Drop(thrower, centre, landing, props.burstHeight);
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
            light.Drop(launcher, here, landing, effects.currentVisualHeight);
            drops++;
        }
    }
}
