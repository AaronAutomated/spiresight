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

Copy `dist/SpireSight` into `<Steam>\steamapps\common\Slay the Spire 2\mods\` and start the game.
The game asks once to allow mods. With any mod loaded it uses a separate `modded` save profile
(copied from your normal saves the first time).

Settings and tier lists are re-read while the game runs. Never put `.json` files in the mod
folder other than `SpireSight.json`: the game treats every `.json` under `mods/` as a manifest.

## Status

Early version, built against the v0.111 reference assemblies. A game update can move the reward,
shop and combat screens the overlay hooks into; if badges stop appearing, rebuild against the
matching `Sts2RefsVersion`.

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
