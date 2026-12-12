using System.Collections.Generic;
using EccentricProjectiles;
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

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
            {
                yield return error;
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
