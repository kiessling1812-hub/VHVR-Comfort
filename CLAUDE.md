# CLAUDE.md - VHVR Comfort

Comfort fixes for playing Valheim in VR with the VHVR mod, in one BepInEx 5 plugin (C#, net462).
This repo is **public** (MIT) and on Thunderstore: no secrets or private details in any file, this one included.
What each feature and setting does: README.md.

## How we work
- Reply to the user in Russian. Code, comments, commit messages and mod texts in English.
- The user decides behaviour and tests in VR; Claude writes the C#. Commit and push only when the user says it works.
- New ideas and experiments start in the separate local sandbox `Valheim_Mods`, not here.

## Current state (2027-01-01)
- **0.3.0 is released**: on Thunderstore since 2026-12-31, install through r2modman tested by the user.
- Tested on: Steam Frame, VHVR 0.12.0 on the OpenXR runtime, Valheim 1.0.32, BepInExPack 5.4.2360.

## Open items
- When `ValheimVR-ValheimVR` 0.12.0 or newer appears on Thunderstore (it had only 0.11.0 on 2026-12-31): add it
  to `dependencies` in `manifest.json`, drop the manual VHVR step from the README and release a new version.

## Code
Everything is in `VhvrComfort.cs`. Each feature has its own `Enabled` switch and config section:

| Feature | Class |
|---|---|
| Steady pointer | `PointerPatch` |
| Steady bow | `BowPatch` |
| Bigger radial menus | `QuickMenuPatch` |
| Firm right stick | `StickPatch` |
| Map zoom fix | `NoCrouchWhileZoomPatch` |
| VR inventory layout | `InventoryPatch`; split dialog: `SplitHelper`, `SplitStickBlockPatch` |

`VrInput` reads the analog trigger and the sticks.

Keep these promises from the README:
- A feature that is off leaves VHVR and the game as they were.
- If a VHVR update breaks what a feature hooks into, only that feature turns itself off, with a warning in the log.
- Config changes apply while the game runs.

## Build and test
- `dotnet build -c Release` (.NET SDK 8). Paths to Valheim and BepInEx: `VhvrComfort.csproj`.
- Test in the r2modman profile **Test** first, with the game closed. Only one copy of the mod per profile:
  remove a hand-copied DLL before installing from Thunderstore, and the other way round.

## Release
1. New version in `manifest.json` (`version_number`) and in `[BepInPlugin]` in `VhvrComfort.cs`; entry in
   `CHANGELOG.md`. Thunderstore refuses a version number it already has.
2. Build, then make `dist/VHVR_Comfort-<version>.zip` (git-ignored) with `manifest.json`, `icon.png`, `README.md`,
   `CHANGELOG.md` and `plugins/VhvrComfort.dll`.
3. The user uploads it. Categories: Mods, Client-side, AI-generated (the user chose to keep the AI tag).

Icons are drawn by `tools/make_icons.py`.
