# More Eccentric Missiles (RimWorld mod)

Own mod of the user. packageId `adherry.very.eccentric.missiles`, RimWorld **1.6 and 1.7**, depends on Eccentric Tech -
Defense Grid (`Aelanna.EccentricTech.DefenseGrid`, workshop 3066838686); Eccentric Extras - Flares
(`Aelanna.EccentricTech.Flares2`, workshop 2552628275) is optional (M72 only). Public.

Repo: `origin` = GitHub `adherry/MoreEccentricMissiles`, `gitea` = LAN mirror `sven/MoreEccentricMissiles` (push every
branch to both; PRs on `origin` with `gh pr create`). `~/claude/rimworld/MoreEccentricMissiles` is the only clone.
While a test is open it is symlinked into the game's Mods folder
(`ln -sfn ~/claude/rimworld/MoreEccentricMissiles ~/Nextcloud/RimworldMods/MoreEccentricMissiles`; `<GameRoot>/Mods`
symlinks to `~/Nextcloud/RimworldMods`), so the game loads this working tree as-is. Remove the link
(`rm ~/Nextcloud/RimworldMods/MoreEccentricMissiles`) once no test is open (memory `mod-dev-layout`).

**Tooling and workspace rules for all RimWorld modding live in `~/claude/rimworld/`**: read
`~/claude/rimworld/CLAUDE.md` (layout, tools, mod repo rules), and use its `tools/` (`rwtest`, `devtools`,
`harmony-analyze`, `log-errors`, `md2bbcode`, ...), skills/commands in `~/claude/rimworld/.claude/`, and shared
memories in `~/claude/rimworld/memory/` (index `MEMORY.md`).

## Layout

- `About/`: `About.xml` (supports 1.6 + 1.7), `ModIcon.png`, `Preview.png`, `PublishedFileId.txt`.
- `Previews/`: the 2nd and 3rd Workshop preview images (`Preview2/3.png`, upload by hand; `About/Preview.png` is the 1st). All 1280x720, under 1 MB.
- `LoadFolders.xml`: 1.6 and 1.7 both load `/` + `1.6` (1.6 assemblies run unchanged on 1.7), plus `Mods/Flares2`
  only if Flares2 is active.
- `1.6/Defs/ThingDefs_Misc/`: `Ordnance.xml` (M71 smoke, M72 flare, M73 heal items), `Projectiles.xml`.
- `1.6/Defs/Misc/HealGoop.xml`: heal-goop DamageDef, HediffDef (numbing), ThoughtDefs, filth.
- `Source/`: net472 project for the M73 (`DamageWorker_HealGoop`, `Projectile_HealGoopMissile`) and the M72
  chemlight trail (`Projectile_FlareDropMissile` drops `Projectile_FallingLight`s in flight; no reference to
  Flares2's DLL, its defs are looked up by name), `MissileSettings` (mod settings: M72 chemlight colour or rainbow;
  the colours are `ChemlightColourDef`s in `1.6/Defs/Misc/ChemlightColours.xml`), output `1.6/Assemblies/MoreEccentricMissiles.dll` (**committed**;
  rebuild after every code change). Build: `dotnet build -c Release Source`. RimWorld refs come from
  `Krafs.Rimworld.Ref 1.6.4871` (the local game may be 1.7); the Workshop path defaults to the Linux Steam library
  (`-p:WorkshopDir=...` to override).
- `Languages/German (Deutsch)/DefInjected/`: German translation. Keep it in sync when English labels/descriptions change.
  Settings strings are Keyed (`Languages/*/Keyed/Settings.xml`, English too). M72 strings live in `Mods/Flares2/Languages/...` (that def only exists with Flares2).
- `Textures/Eccentric/Things/`: item and projectile textures.
- `README.md` (GitHub) and `steam-workshop.md` (Workshop description): keep both in sync when features or stats change.
  Never edit `steam-workshop.txt` by hand; regenerate the BBCode with
  `python3 ~/claude/rimworld/tools/md2bbcode/md2bbcode.py steam-workshop.md steam-workshop.txt`.
- `.rimsearcher/`: RimSearcher def snapshot + notes (`README.md`; DB is gitignored). The decompiler MCP aliases for the
  Eccentric Tech assemblies are listed there.

## Tests

`Tests/`: DevTools in-game tests, RimWorld 1.7 only (net10, output `Tests/bin`, gitignored, never shipped). Memories
`devtools-test-setup`, `devtools-test-writing`, `devtools-test-policy` (add tests for every touched feature).

```
~/claude/rimworld/tools/devtools/build.sh          # once, builds DevTools.dll
dotnet build -c Release Source                     # mod DLL first, the tests reference it
dotnet build -c Release Tests/MoreEccentricMissiles.Tests.csproj
python3 ~/claude/rimworld/tools/rwtest/rwtest.py adherry.very.eccentric.missiles --devtools \
    --with Aelanna.EccentricTech.Flares2          # --with only needed for the M72 tests
```

rwtest loads the mod through the Mods-folder link, so create the link and check out the tested branch first (RimWorld
closed, Steam running). A rebuild changes the committed DLL's bytes; `git checkout` it afterwards if the code is unchanged. Results go to `Test.log`.
