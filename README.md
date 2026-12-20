# More eccentric Missiles

This mod currently adds 3 additional missile types for the Eccentric tech defense grid mod. All of them are crafted at the fabrication bench (or the Eccentric nanoassembler) once you have researched the defense grid artillery, and fired from your vertical missile launchers like any other PGM.

## M71 PGM (Smoke)

This missile creates a large smoke screen at the destination. Good to approach or cover from static defences

- Cost: 50 steel, 35 chemfuel, 2 components
- Requires: Smokepop belt research

## M72 PGM (Illuminator) req. Eccentric Extras: Flare

This missile drops a chemlight every few tiles along its flight path, so a long shot leaves a trail of light from your base to the target. Good if you want a light trail to a destination like a Noctolith.

At the target it bursts in the air with a harmless shockwave (it hurts nothing and leaves roofs intact) and showers the site with the chemlights it has left: one lands right below, a ring of them close around it, and the rest are thrown far, a few scattered and the others on a wide ring about 30 tiles out. It carries 30 chemlights in all. Up to 25 can be dropped on the way, and those are missing from the burst, the farthest ones first; at least 5 are always kept for the burst. So a short shot lights a big area, and a long shot leaves a trail and a small lit spot.

- The chemlight colour can be changed in the mod settings: red, orange (default), yellow, green, blue, purple, or darklight with Ideology. Rainbow mode gives each chemlight the next colour from red to purple; the burst carries on where the trail stopped, from the middle outwards
- Cost: 50 steel, 70 chemfuel, 2 components
- Requires: Eccentric Extras - Flares to be active

## M73 PGM (Heal)

This missile bursts into a cloud of light blue heal-goop at the destination, tending all wounds of every organic pawn caught in it (kind of like a Coagulate). This missile needs Glitter meds to create and people absolutely hate to be tended to by Missile, due to the deployment speed of the Mechanite solution. And its Sticky, very sticky.

- Tends all wounds of every organic pawn in the blast.
- A direct hit still deals a low amount of damage, which the goop then tends as well
- It dives into its target, so like the other PGMs it breaks a thin roof, which can badly hurt or kill whoever is below. Mountain roof stops it
- Patients get "heal-goop numbing" (-20% pain) for 6 hours, and a negative moodlet for being tended by Missile M.D.
- Can target pawns or locations, and tracks moving targets like the M48 PGM (HEAT)
- Healing from the "explosion" is not considered an attack, so it can be used on visitors and allies without goodwill loss (a direct hit still counts as one)
- Cost: 50 steel, 20 silver, 35 chemfuel, 4 glitterworld medicine
- Requires: Medicine production research

# Requirements

- [Eccentric Tech - Defense Grid](https://steamcommunity.com/sharedfiles/filedetails/?id=3066838686) (and its own requirements)
- Optional: [Eccentric Extras - Flares](https://steamcommunity.com/sharedfiles/filedetails/?id=2552628275) for the M72

# Building

The M73 needs a small C# assembly. Build it with the .NET SDK:

```
dotnet build Source -c Release
```

This writes `1.6/Assemblies/MoreEccentricMissiles.dll`. RimWorld 1.7 loads the same 1.6 content and assembly (see `LoadFolders.xml`). The Workshop path in `Source/MoreEccentricMissiles.csproj` defaults to a Linux Steam library; override it with `-p:WorkshopDir=<.../workshop/content/294100>`.

# Tests

`Tests/` holds in-game tests for RimWorld 1.7, written for [DevTools](https://github.com/SmashPhil/DevTools). They build to `Tests/bin`, so they are never shipped and never load in normal play. They cover the def wiring of all three missiles, the heal-goop damage worker (what gets tended, numbing, thoughts, mechanoids, animals, dead pawns, buildings) and the missiles on the map (M73 impact + goop, blast radius, shields, a real staged flight, M71 smoke, M72 air burst, its chemlight trail and colour setting).

```
dotnet build -c Release Tests/MoreEccentricMissiles.Tests.csproj
```

The project expects `DevTools.dll` at `~/claude/rimworld/tools/devtools/1.7/Assemblies/` (override with `-p:DevToolsDll=...`) and the Defense Grid assemblies in the Workshop folder (`-p:WorkshopDir=...`). Load the test DLL together with `DevTools.dll` in a test-only mod and start the game with `--pid <that mod> --test --exit`; results go to `Test.log`. The M72 tests only run when Eccentric Extras - Flares is active.

# Acknowledgements

- A big thank you to Aelanna, the author of the original Eccentric Tech series, without whom none of this would exist
- Missiles were created and kindly provided by Aelanna
- Implementation was greatly helped by Aelanna as she taught me the way of the missile
