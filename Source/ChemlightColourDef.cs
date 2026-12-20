using System.Collections.Generic;
using System.Linq;
using Verse;

namespace MoreEccentricMissiles
{
    /// <summary>A chemlight colour the M72 can be set to (see <see cref="MissileSettings"/>).</summary>
    public class ChemlightColourDef : Def
    {
        /// <summary>The glowing chemlight that is left on the ground; a falling one is drawn with its texture.</summary>
        public ThingDef landedThing;

        /// <summary>Position in the settings and in the rainbow, lowest first.</summary>
        public int order;

        /// <summary>Part of the rainbow mode.</summary>
        public bool inRainbow = true;

        /// <summary>Every loaded colour in order. Empty without Flares2.</summary>
        public static List<ChemlightColourDef> All =>
            DefDatabase<ChemlightColourDef>.AllDefsListForReading.OrderBy(c => c.order).ToList();

        public static List<ChemlightColourDef> Rainbow => All.Where(c => c.inRainbow).ToList();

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
}
