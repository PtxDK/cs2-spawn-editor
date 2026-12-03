# CS2 Spawn Editor

[CS2 Spawn Editor](https://github.com/PtxDK/cs2-spawn-editor) is a CounterStrikeSharp extension for **CS2-SimpleAdmin**. Open Admin → Map tools → Spawn markers, or run `!spawnmarkers`. Requires `@css/root` and the installed SimpleAdmin API.

Place CT/T markers at your feet using your current view yaw, remove the nearest marker within 256 units, undo edits, and show/hide non-solid markers. Each add/remove/undo writes both `plugins/Deathmatch/spawns/<map>.json` and a matching draft in `plugins/SpawnMarkers/drafts`. The Deathmatch file is re-read before edits and is authoritative when present. Map changes load the new map's draft without automatically displaying props during startup. This plugin never sets movement modes, velocity, menu-freeze settings, bot counts, or map limits.

Chat commands (admin permission `@css/root`):

| Command | Action |
|---|---|
| `!addctspawn` | Add a CT point at your current feet position and view yaw. |
| `!addtspawn` | Add a T point at your current feet position and view yaw. |
| `!removespawn` | Remove the nearest point within 256 units. |
| `!addspawn` | Read the saved file and add to the team with fewer points; choose CT on a tie. |

The menu uses the same edit path as chat commands. `!addspawn` counts the current file, not a per-player alternation counter. External file changes invalidate stale undo history.

Every edit saves both files, including partial layouts. Before the first overwrite in a session, an existing Deathmatch file is backed up under `plugins/SpawnMarkers/backups`. Writes use temporary files and atomic replacement. With at least two CT and two T points, the optional Deathmatch integration updates the active list and engine join-spawn entities immediately, then notifies PopulationSpawns. Complete layouts need no map restart. Incomplete layouts retain the last active list; **avoid map reloads until at least two points per team have been placed**, because the saved partial file is not a complete playable layout.

Without the optional Deathmatch API, both files are saved but immediate runtime activation is unavailable. The editor uses a draft only when no Deathmatch file exists.

Build with .NET 10 SDK against the DLLs installed on the target server:

```sh
dotnet build -c Release -p:CounterStrikeSharpApiPath=/path/CounterStrikeSharp.API.dll -p:SimpleAdminApiPath=/path/CS2-SimpleAdminApi.dll
```

Package the plugin DLL/dependency metadata under `addons/counterstrikesharp/plugins/SpawnMarkers/`. Do not redistribute framework APIs, credentials, drafts, or server configuration in a release.

Version 0.1.0 was compiled against the live server's APIs, loaded successfully, and tested in-game by the server operator: CT/T placement, nearest removal, and undo worked. The first release packages that tested binary. GitHub Actions also builds packages against CounterStrikeSharp 1.0.381 and SimpleAdmin 1.9.1. Releases are published only after operator testing; CI artifacts alone are not automatically promoted.
