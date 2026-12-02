# Spawn Markers

CounterStrikeSharp extension for **CS2-SimpleAdmin**. Open Admin → Map tools → Spawn markers, or run `!spawnmarkers`. Requires `@css/root` and the installed SimpleAdmin API.

Place CT/T markers at your feet using your current view yaw, remove the nearest marker within 256 units, undo edits, and show/hide non-solid markers. Each edit automatically saves a per-map draft in `plugins/SpawnMarkers/drafts`. Map changes load the new map's draft without automatically displaying props during startup. This plugin never sets movement modes, velocity, menu-freeze settings, bot counts, or map limits.

Chat commands (admin permission `@css/root`):

| Command | Action |
|---|---|
| `!addctspawn` | Add a CT point at your current feet position and view yaw. |
| `!addtspawn` | Add a T point at your current feet position and view yaw. |
| `!removespawn` | Remove the nearest point within 256 units. |
| `!addspawn` | Alternate CT, T, CT, T for the calling admin. |

Alternation resets to CT on each map load. Explicit CT/T commands do not change the alternating sequence. Rejected additions (dead player or a point already within 16 units) do not advance it. The same operations are available through the admin menu; edits remain drafts until explicitly saved as a Deathmatch spawn file.

“Save Deathmatch spawn file” requires at least two CT and two T points, backs up an existing layout, and writes compatible `plugins/Deathmatch/spawns/<map>.json`. A controlled map reload activates it. Fetch the saved layout into your infrastructure repository before Ansible redeployment. The draft stays editable even with fewer points.

Build with .NET 10 SDK against the DLLs installed on the target server:

```sh
dotnet build -c Release -p:CounterStrikeSharpApiPath=/path/CounterStrikeSharp.API.dll -p:SimpleAdminApiPath=/path/CS2-SimpleAdminApi.dll
```

Package the plugin DLL/dependency metadata under `addons/counterstrikesharp/plugins/SpawnMarkers/`. Do not redistribute framework APIs, credentials, drafts, or server configuration in a release.

Version 0.1.0 was compiled against the live server's APIs, loaded successfully, and tested in-game by the server operator: CT/T placement, nearest removal, and undo worked. The first release packages that tested binary. GitHub Actions also builds packages against CounterStrikeSharp 1.0.381 and SimpleAdmin 1.9.1. Releases are published only after operator testing; CI artifacts alone are not automatically promoted.
