# SpireSight

An in-game overlay mod for Slay the Spire 2. No account, no ads, no companion app.

- **Card rewards and shop:** a badge over each card/relic with community tier, score, win rate
  (and difference from the average run), and pick rate.
- **Shop:** hover an item to see gold left after buying it.
- **Combat:** total incoming damage this turn, after block, with a lethal warning.
- **Your own tier lists:** any `*.csv` in `tierlists/` is shown under the stats line.

The mod only draws on screen. It does not change gameplay.

## Data

Community stats come from the [Spire Codex public API](https://spire-codex.com/developers)
(`/api/runs/metrics/cards` and `/relics`). The mod downloads a table per character once a day,
caches it in `cache/`, and works offline from the cache. `stats_bracket` in `spiresight.conf`
picks which runs count (`all`, `a10`, `wr50`, ...). Set `stats_enabled = false` to make no
network requests at all.

## Build

    ./build.sh        # needs Docker; output in dist/SpireSight

Compiles against signature-only reference assemblies from NuGet (`FuYnAloft.Sts2.References`);
set `Sts2RefsVersion` in the csproj to the build closest to the installed game.

## Install (Windows)

1. Download `SpireSight-<version>.zip` from the
   [latest release](https://github.com/AaronAutomated/spiresight/releases/latest) and unzip it.
2. Open the game folder: in Steam, right-click **Slay the Spire 2** → **Manage** → **Browse local files**.
3. If there is no `mods` folder there, create one. Copy the whole `SpireSight` folder into it, so you end
   up with `Slay the Spire 2\mods\SpireSight\SpireSight.dll`.
4. **Before the first modded launch, read [Keeping your progress](#keeping-your-progress) below.**
5. Start the game. It asks once whether to allow mods: say yes.

To check it is working without starting a run, set `preview = true` in `mods\SpireSight\spiresight.conf`:
sample badges appear mid-screen. Set it back to `false` afterwards.

Settings and tier lists are re-read while the game runs. Never put `.json` files in the mod folder other
than `SpireSight.json`: the game treats every `.json` under `mods\` as a mod manifest.

**Update:** replace `SpireSight.dll` and `SpireSight.json` with the new ones. Keep your own
`spiresight.conf` and `tierlists\` if you changed them.
**Uninstall:** delete `mods\SpireSight`. The game goes back to your normal save profile.

## Keeping your progress

With any mod loaded, the game uses a **separate save profile** for modded play:

    %APPDATA%\SlayTheSpire2\steam\<your Steam ID>\modded\profile1

(`<your Steam ID>` is the long number folder; your normal saves sit next to `modded`, in `profile1`.)
The game is meant to copy your normal saves into it the first time, but **Steam Cloud can delete files in
the modded profile at launch**, so your unlocks and history seem to vanish in modded play.
What worked:

1. Close the game. **Back up** the whole `%APPDATA%\SlayTheSpire2` folder (copy it somewhere safe).
2. In Steam, right-click the game → **Properties** → **General** → turn **Steam Cloud** off.
3. **Exit Steam completely** (Steam menu → Exit, not just closing the window) and start it again.
4. Copy the `saves` folder from `...\<your Steam ID>\profile1\` into `...\<your Steam ID>\modded\profile1\`,
   replacing what is there. (Use the matching folder if you play in a profile other than 1.)
5. Start the game with the mod. Your progress should be there.

Good to know:

- **Keep Steam Cloud off while you play modded.** If you turn it back on (for example to sync with
  another device you play on unmodded), treat modded progress as its own separate track and back it up
  first.
- Game settings such as Fast Mode are stored per profile and do not carry over: set them again in the
  modded profile.
- Never copy or edit save files while the game is running.

## Status

Early version, built against the v0.111 reference assemblies. A game update can move the reward,
shop and combat screens the overlay hooks into; if badges stop appearing, rebuild against the
matching `Sts2RefsVersion`.

## License

[MIT](LICENSE), © 2026 Onyx Automation.

## Credits

- **[Spire Codex](https://spire-codex.com)** ([source](https://github.com/ptrlrd/spire-codex)):
  an open-source, community-run Slay the Spire 2 database. All community statistics shown by
  this mod are pulled from its free public API, within its published rate limits. If you find
  the stats useful, support that project.
- **[FuYnAloft.Sts2.References](https://www.nuget.org/packages/FuYnAloft.Sts2.References)**:
  signature-only reference assemblies used at compile time. Nothing from them is shipped.
- **[GodotSharp](https://www.nuget.org/packages/GodotSharp)** (MIT): the Godot engine's C#
  bindings, also compile-time only.

SpireSight is an unofficial fan project. It is not affiliated with, endorsed by or sponsored by
Mega Crit. Slay the Spire 2 and its content are © Mega Crit. The mod contains no game code or
assets.
