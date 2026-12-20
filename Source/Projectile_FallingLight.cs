using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Verse;

namespace MoreEccentricMissiles
{
    /// <summary>
    /// What a <see cref="Projectile_FallingLight"/> turns into when it lands, and how fast it spins while falling.
    /// </summary>
    public class ProjectileExtension_FallingLight : DefModExtension
    {
        /// <summary>Spawned on the landing cell, e.g. Flares2's activated chemlight.</summary>
        public ThingDef landedThing;

        /// <summary>Spin while falling, in degrees per tick.</summary>
        public FloatRange spinRate = new FloatRange(-6f, 6f);

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
            {
                yield return error;
            }
            if (landedThing == null)
            {
                yield return "landedThing is not set";
            }
        }
    }

    /// <summary>
    /// A light dropped from a flying missile (see <see cref="Projectile_FlareDropMissile"/>): it starts at the missile's
    /// drawn height, falls with growing speed while it drifts a little along the flight path, and spawns
    /// <see cref="ProjectileExtension_FallingLight.landedThing"/> where it lands. It never hits anything and never
    /// breaks roofs; on a roofed or impassable cell, or when a shield stops it, it just disappears.
    /// </summary>
    [StaticConstructorOnStartup]
    public class Projectile_FallingLight : Projectile
    {
        private static readonly Material ShadowMaterial =
            MaterialPool.MatFrom("Things/Skyfaller/SkyfallerShadowCircle", ShaderDatabase.Transparent);

        private ProjectileExtension_FallingLight props;

        private float startHeight;

        private float startAngle;

        private float spinRate;

        private int fallTicks;

        private ThingDef landedThing;

        /// <summary>
        /// What this light turns into when it lands, also the texture it falls with. Default: the def's
        /// <see cref="ProjectileExtension_FallingLight.landedThing"/>.
        /// </summary>
        public ThingDef LandedThing
        {
            get => landedThing ?? Props?.landedThing;
            set => landedThing = value;
        }

        public override Material DrawMat => landedThing?.graphic?.MatSingle ?? base.DrawMat;

        /// <summary>The drawn height above the ground right now: <see cref="StartHeight"/> at the drop, 0 on landing.</summary>
        public float CurrentHeight
        {
            get
            {
                float fallen = FallenFraction;
                return startHeight * (1f - fallen * fallen);
            }
        }

        public float StartHeight => startHeight;

        private ProjectileExtension_FallingLight Props => props ?? (props = def.GetModExtension<ProjectileExtension_FallingLight>());

        /// <summary>How far through the fall the light is, 0 to 1. Not the vanilla fraction, which assumes the def's speed sets the fall time.</summary>
        private float FallenFraction => fallTicks > 0 ? Mathf.Clamp01(1f - ticksToImpact / (float)fallTicks) : DistanceCoveredFraction;

        public override Vector3 ExactPosition =>
            (origin + (destination - origin) * FallenFraction).Yto0() + Vector3.up * def.Altitude;

        private float CurrentAngle => startAngle + spinRate * ((fallTicks > 0 ? fallTicks : StartingTicksToImpact) - ticksToImpact);

        /// <summary>
        /// Drops the light from <paramref name="from"/> (a ground position) at <paramref name="height"/>; it lands on
        /// <paramref name="to"/>. The fall takes as long as the drift from <paramref name="from"/> to <paramref name="to"/>
        /// at the def's speed, but at least <paramref name="minTicks"/>.
        /// </summary>
        public void Drop(Thing launcher, Vector3 from, Vector3 to, float height, int minTicks = 1)
        {
            from = from.Yto0();
            to = to.Yto0();
            Launch(launcher, from, to.ToIntVec3(), to.ToIntVec3(), ProjectileHitFlags.None);
            // Launch aims at the cell centre with a random offset; land exactly where the drift ends instead.
            destination = to;
            ticksToImpact = Mathf.Max(Mathf.Max(1, minTicks), Mathf.CeilToInt(StartingTicksToImpact));
            fallTicks = ticksToImpact;
            lifetime = ticksToImpact;
            startHeight = Mathf.Max(0f, height);
            startAngle = Rand.Range(0f, 360f);
            spinRate = Props?.spinRate.RandomInRange ?? 0f;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref startHeight, "startHeight");
            Scribe_Values.Look(ref startAngle, "startAngle");
            Scribe_Values.Look(ref spinRate, "spinRate");
            Scribe_Values.Look(ref fallTicks, "fallTicks");
            Scribe_Defs.Look(ref landedThing, "landedThing");
        }

        protected override void ImpactSomething()
        {
            // Vanilla would collapse thin roofs and hit things on the cell; a falling chemlight does neither.
            Impact(null);
        }

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = Map;
            IntVec3 cell = Position;
            Vector3 offset = (DrawPos - cell.ToVector3Shifted()).Yto0();
            float angle = CurrentAngle;
            ThingDef landed = LandedThing;
            Destroy();
            if (blockedByShield || map == null || landed == null || !cell.InBounds(map) || cell.Roofed(map)
                || cell.Impassable(map))
            {
                return;
            }
            Thing light = ThingMaker.MakeThing(landed);
            IlluminatorPose.Set(light, angle, offset);
            GenSpawn.Spawn(light, cell, map);
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            float height = CurrentHeight;
            if (def.projectile.shadowSize > 0f)
            {
                DrawShadow(drawLoc, height);
            }
            Vector3 pos = drawLoc;
            pos.z += height;
            Graphics.DrawMesh(MeshPool.GridPlane(def.graphicData.drawSize), pos, Quaternion.AngleAxis(CurrentAngle, Vector3.up), DrawMat, 0);
            Comps_PostDraw();
        }

        private void DrawShadow(Vector3 drawLoc, float height)
        {
            // Small and faint high up, full size on landing.
            float size = def.projectile.shadowSize * Mathf.Lerp(1f, 0.4f, startHeight > 0f ? height / startHeight : 0f);
            Matrix4x4 matrix = Matrix4x4.TRS(drawLoc + new Vector3(0f, -0.01f, 0f), Quaternion.identity, new Vector3(size, 1f, size));
            Graphics.DrawMesh(MeshPool.plane10, matrix, ShadowMaterial, 0);
        }
    }

    /// <summary>
    /// Sets the landing angle and sub-cell offset on a Flares2 <c>EccentricFlares.Illuminator</c> (its public
    /// <c>DrawAngle</c> / <c>DrawOffset</c>), the way Flares2's own thrown chemlights do. By reflection, so this assembly
    /// does not depend on Flares2; things without those properties are left alone.
    /// </summary>
    internal static class IlluminatorPose
    {
        private static readonly Dictionary<Type, (PropertyInfo angle, PropertyInfo offset)> Cache =
            new Dictionary<Type, (PropertyInfo, PropertyInfo)>();

        public static void Set(Thing thing, float angle, Vector3 offset)
        {
            Type type = thing.GetType();
            if (!Cache.TryGetValue(type, out (PropertyInfo angle, PropertyInfo offset) props))
            {
                props = (Writable(type, "DrawAngle", typeof(float)), Writable(type, "DrawOffset", typeof(Vector3)));
                Cache[type] = props;
            }
            props.angle?.SetValue(thing, angle);
            props.offset?.SetValue(thing, offset);
        }

        private static PropertyInfo Writable(Type type, string name, Type propertyType)
        {
            PropertyInfo property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            return property != null && property.CanWrite && property.PropertyType == propertyType ? property : null;
        }
    }
}
