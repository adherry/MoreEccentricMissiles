using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace MoreEccentricMissiles
{
    public class MissileSettings : ModSettings
    {
        public const string DefaultColour = "ETDG_Custom_ChemlightColour_Orange";

        /// <summary>The M72 cycles through the rainbow instead of using <see cref="colour"/>.</summary>
        public bool rainbow;

        /// <summary>defName of the chosen colour. A name, because settings load before defs.</summary>
        public string colour = DefaultColour;

        /// <summary>The chosen colour, or the default one if its def is not loaded (darklight without Ideology).</summary>
        public ChemlightColourDef Colour => DefDatabase<ChemlightColourDef>.GetNamedSilentFail(colour)
            ?? DefDatabase<ChemlightColourDef>.GetNamedSilentFail(DefaultColour);

        /// <summary>The colours a missile launched now repeats, in order.</summary>
        public List<ChemlightColourDef> ColourSequence()
        {
            if (rainbow)
            {
                return ChemlightColourDef.Rainbow;
            }
            ChemlightColourDef chosen = Colour;
            return chosen == null ? new List<ChemlightColourDef>() : new List<ChemlightColourDef> { chosen };
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref rainbow, "chemlightRainbow", false);
            Scribe_Values.Look(ref colour, "chemlightColour", DefaultColour);
        }
    }

    public class MoreEccentricMissilesMod : Mod
    {
        private const float RowHeight = 32f;

        public static MissileSettings Settings { get; private set; }

        public MoreEccentricMissilesMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<MissileSettings>();
        }

        /// <summary>No entry in the mod settings without Flares2: there is nothing to set then.</summary>
        public override string SettingsCategory() =>
            DefDatabase<ChemlightColourDef>.DefCount > 0 ? Content.Name : string.Empty;

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var listing = new Listing_Standard { ColumnWidth = Mathf.Min(inRect.width, 420f) };
            listing.Begin(inRect);
            listing.Label("MoreEccentricMissiles.ChemlightColour".Translate());
            listing.Gap(6f);
            foreach (ChemlightColourDef option in ChemlightColourDef.All)
            {
                string label = option.LabelCap;
                if (option.defName == MissileSettings.DefaultColour)
                {
                    label = "MoreEccentricMissiles.DefaultOption".Translate(label);
                }
                if (OptionRow(listing, label, new[] { option }, !Settings.rainbow && Settings.Colour == option))
                {
                    Settings.rainbow = false;
                    Settings.colour = option.defName;
                }
            }
            if (OptionRow(listing, "MoreEccentricMissiles.Rainbow".Translate(), ChemlightColourDef.Rainbow, Settings.rainbow,
                "MoreEccentricMissiles.RainbowTip".Translate()))
            {
                Settings.rainbow = true;
            }
            listing.Gap(6f);
            listing.Label("MoreEccentricMissiles.ChemlightColourNote".Translate());
            listing.End();
        }

        /// <summary>A radio button row with a picture of every chemlight in <paramref name="colours"/>. True when clicked.</summary>
        private static bool OptionRow(Listing_Standard listing, string label, IReadOnlyCollection<ChemlightColourDef> colours,
            bool chosen, string tooltip = null)
        {
            Rect row = listing.GetRect(RowHeight);
            Widgets.DrawHighlightIfMouseover(row);
            if (tooltip != null)
            {
                TooltipHandler.TipRegion(row, tooltip);
            }
            float x = row.xMax - Widgets.RadioButtonSize - 12f - colours.Count * RowHeight;
            foreach (Texture icon in colours.Select(c => c.landedThing.graphic.MatSingle.mainTexture))
            {
                GUI.DrawTexture(new Rect(x, row.y, RowHeight, RowHeight).ContractedBy(2f), icon);
                x += RowHeight;
            }
            return Widgets.RadioButtonLabeled(row, label, chosen);
        }
    }
}
