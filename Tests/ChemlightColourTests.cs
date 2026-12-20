using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DevTools.Testing;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace MoreEccentricMissiles.Tests
{
    /// <summary>The M72's chemlight colour setting: the colour defs, the sequence a missile takes at launch, trail and burst.</summary>
    [TestFixture(TestType.Playing)]
    [ErrorsAllowed("Resolution too small")]
    [WarningsAllowed("Resolution too small")]
    public class ChemlightColourTests
    {
        private const int FlightTimeout = 2500;
        private const int FallTimeout = 300;
        private const string LandedPrefix = "EccentricGlowingChemlight";

        private static readonly string[] RainbowOrder = { "Red", "Orange", "Yellow", "Green", "Blue", "Purple" };

        private TestWorld world;

        private static MissileSettings Settings => MoreEccentricMissilesMod.Settings;

        [SetUp]
        public void SetUp() => world = new TestWorld();

        [TearDown]
        public void TearDown()
        {
            // The burst throws up to 30 cells, beyond the areas TestWorld cleans.
            foreach (Thing light in Find.CurrentMap.listerThings.AllThings
                .Where(t => t is Projectile_FallingLight || t.def.defName.StartsWith(LandedPrefix)).ToList())
            {
                light.Destroy(DestroyMode.Vanish);
            }
            world?.Dispose();
        }

        private static string ColourName(ThingDef landed) => landed.defName.Substring(LandedPrefix.Length);

        private static List<string> Names(IEnumerable<ChemlightColourDef> colours) => colours.Select(c => ColourName(c.landedThing)).ToList();

        [Test]
        public void NewSettingsAreOrangeWithoutRainbow()
        {
            var fresh = new MissileSettings();
            Expect.IsFalse(fresh.rainbow, "rainbow mode should be off by default");
            Expect.AreEqual("ETDG_Custom_ChemlightColour_Orange", fresh.colour, "orange should be the default colour");
        }

        [Test]
        [LoadIfModsInactive(MEM.Flares2)]
        public void NoSettingsWithoutFlares2()
        {
            Expect.IsEmpty(ChemlightColourDef.All, "there should be no chemlight colours without Flares2");
            Expect.IsEmpty(Settings.ColourSequence(), "there should be no colour sequence without Flares2");
            Expect.IsTrue(LoadedModManager.GetMod<MoreEccentricMissilesMod>().SettingsCategory().NullOrEmpty(),
                "the mod should not show up in the mod settings without Flares2");
        }

        [Test]
        [LoadIfModsActive(MEM.Flares2)]
        public void EveryFlares2ChemlightIsSelectable()
        {
            Expect.IsFalse(LoadedModManager.GetMod<MoreEccentricMissilesMod>().SettingsCategory().NullOrEmpty(),
                "the mod should show up in the mod settings");
            List<string> offered = Names(ChemlightColourDef.All).OrderBy(n => n).ToList();
            List<string> existing = DefDatabase<ThingDef>.AllDefs.Where(d => d.defName.StartsWith(LandedPrefix))
                .Select(ColourName).OrderBy(n => n).ToList();
            Expect.AreEqual(string.Join(",", existing), string.Join(",", offered), "every Flares2 chemlight colour should be offered");
            Expect.AreEqual(string.Join(",", RainbowOrder), string.Join(",", Names(ChemlightColourDef.Rainbow)), "rainbow order");
        }

        [Test]
        [LoadIfModsActive(MEM.Flares2)]
        public void SequenceFollowsTheSettings()
        {
            Expect.AreEqual("Orange", string.Join(",", Names(Settings.ColourSequence())), "default");
            Settings.colour = "ETDG_Custom_ChemlightColour_Blue";
            Expect.AreEqual("Blue", string.Join(",", Names(Settings.ColourSequence())), "chosen colour");
            Settings.colour = "ETDG_Custom_ChemlightColour_Gone";
            Expect.AreEqual("Orange", string.Join(",", Names(Settings.ColourSequence())), "a colour that is not loaded should fall back to orange");
            Settings.rainbow = true;
            Expect.AreEqual(string.Join(",", RainbowOrder), string.Join(",", Names(Settings.ColourSequence())), "rainbow");
        }

        [Test]
        [LoadIfModsActive(MEM.Flares2)]
        public IEnumerator ChosenColourIsUsedForTrailAndBurst()
        {
            Settings.colour = "ETDG_Custom_ChemlightColour_Blue";
            var created = new List<Projectile_FallingLight>();
            Projectile_FlareDropMissile missile = LaunchLong();
            Settings.colour = "ETDG_Custom_ChemlightColour_Red";

            yield return new WaitUntilTimeout(() => Collect(created, missile), FlightTimeout);

            Expect.GreaterThan(missile.Drops, 0, "the flight should drop trail lights");
            Expect.GreaterThan(missile.BurstLights, 0, "the missile should burst");
            Expect.All(created, l => ColourName(l.LandedThing) == "Blue", "every light should have the colour set at launch, not the one set later");
            // Cast: the 1.6 build's own override names a Unity assembly this project does not reference.
            Expect.All(created, l => ((Projectile)l).DrawMat == l.LandedThing.graphic.MatSingle, "a falling light should look like the chemlight it turns into");

            yield return new WaitUntilTimeout(() => created.All(l => l.Destroyed), FallTimeout);

            List<Thing> landed = Landed();
            Expect.IsNotEmpty(landed, "the lights should land");
            Expect.All(landed, t => ColourName(t.def) == "Blue", "every light should land in the chosen colour");
        }

        [Test]
        [LoadIfModsActive(MEM.Flares2)]
        public IEnumerator RainbowRunsInOrderThroughTrailAndBurst()
        {
            Settings.rainbow = true;
            var created = new List<Projectile_FallingLight>();
            Projectile_FlareDropMissile missile = LaunchLong();

            yield return new WaitUntilTimeout(() => Collect(created, missile), FlightTimeout);

            Expect.GreaterThan(missile.Drops, 0, "the flight should drop trail lights");
            Expect.GreaterThan(missile.BurstLights, 0, "the missile should burst");
            Expect.AreEqual(missile.Drops + missile.BurstLights, created.Count, "the test should have seen every light");
            // Things get rising ids, so this is the order the lights were created in.
            List<string> actual = created.OrderBy(l => l.thingIDNumber).Select(l => ColourName(l.LandedThing)).ToList();
            List<string> expected = Enumerable.Range(0, actual.Count).Select(i => RainbowOrder[i % RainbowOrder.Length]).ToList();
            Expect.AreEqual(string.Join(",", expected), string.Join(",", actual), "the colours should run in order, the burst carrying on from the trail");
        }

        [Test]
        [LoadIfModsActive(MEM.Flares2)]
        public void ColoursSurviveSaveAndLoad()
        {
            Settings.rainbow = true;
            Projectile_FlareDropMissile missile = LaunchLong();
            Settings.rainbow = false;
            Expect.AreEqual(string.Join(",", RainbowOrder), string.Join(",", Names(Colours(SaveAndLoad(missile)))), "a loaded missile should keep its colours");

            var light = (Projectile_FallingLight)ThingMaker.MakeThing(MEM.M72Chemlight);
            Expect.AreEqual("Orange", ColourName(light.LandedThing), "a light without a colour should use its def's");
            light.LandedThing = DefDatabase<ThingDef>.GetNamed(LandedPrefix + "Green");
            Expect.AreEqual("Green", ColourName(SaveAndLoad(light).LandedThing), "a loaded falling light should keep its colour");
        }

        [Test]
        [LoadIfModsActive(MEM.Flares2)]
        public void SettingsPageDraws()
        {
            // Directly: the test runner never draws windows. LogWatcher fails the test on a logged error.
            Mod mod = LoadedModManager.GetMod<MoreEccentricMissilesMod>();
            Event before = Event.current;
            try
            {
                Event.current = new Event { type = EventType.Repaint };
                mod.DoSettingsWindowContents(new Rect(0f, 0f, 864f, 584f));
            }
            finally
            {
                Event.current = before;
            }
        }

        private static List<ChemlightColourDef> Colours(Projectile_FlareDropMissile missile) =>
            (List<ChemlightColourDef>)AccessTools.Field(typeof(Projectile_FlareDropMissile), "colours").GetValue(missile);

        private static T SaveAndLoad<T>(T thing) where T : Thing
        {
            string path = Path.Combine(GenFilePaths.TempFolderPath, "MoreEccentricMissilesTest.xml");
            try
            {
                Scribe.saver.InitSaving(path, "test");
                Scribe_Deep.Look(ref thing, "thing");
                Scribe.saver.FinalizeSaving();
                T loaded = null;
                Scribe.loader.InitLoading(path);
                Scribe_Deep.Look(ref loaded, "thing");
                Scribe.loader.FinalizeLoading();
                return loaded;
            }
            finally
            {
                File.Delete(path);
            }
        }

        private Projectile_FlareDropMissile LaunchLong()
        {
            CellRect strip = world.Strip(46);
            return (Projectile_FlareDropMissile)world.Launch(DefDatabase<ThingDef>.GetNamed(MEM.M72ProjectileName),
                new IntVec3(strip.minX, 0, strip.CenterCell.z), new IntVec3(strip.maxX, 0, strip.CenterCell.z));
        }

        /// <summary>Adds lights that are new on the map to <paramref name="created"/>. True once the missile has burst.</summary>
        private bool Collect(List<Projectile_FallingLight> created, Thing missile)
        {
            created.AddRange(world.Map.listerThings.AllThings.OfType<Projectile_FallingLight>().Except(created).ToList());
            return missile.Destroyed;
        }

        private List<Thing> Landed() => world.Map.listerThings.AllThings.Where(t => t.def.defName.StartsWith(LandedPrefix)).ToList();
    }
}
