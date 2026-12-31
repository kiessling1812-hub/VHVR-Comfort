# VHVR Comfort

> **Requires VHVR 0.12.0 or newer**, which at the time of writing is only on
> [VHVR's GitHub releases](https://github.com/brandonmousseau/vhvr-mod/releases), not yet on Thunderstore.
> Install it by hand first, see [Installation](#installation).

Small comfort fixes for playing Valheim in VR with [VHVR](https://github.com/brandonmousseau/vhvr-mod).
Steadier laser pointer and bow, bigger radial menus, no accidental crouching, and an inventory that fits the VR panel.

Every feature has its own switch. Turn off what you don't want; a feature that is off leaves VHVR and the game as they were.

## Features

1. **Steady pointer.** Hands shake a little, and on the UI panel every millimetre shows.
   - The laser cursor holds still while your hand is nearly still, and follows quick moves without lag.
   - **A click lands where you aimed.** Pulling the trigger tilts the controller, so the cursor drifts before the
     click registers. The click goes back to where the cursor was the moment the trigger *started* to move,
     however slowly you pull.
   - **The click is not lost on release.** From press to release the cursor stays on the pressed item, so the release
     lands there too and the game counts the click. A deliberate larger move (dragging an item) is followed as usual.
2. **Steady bow.** The bow's aim stops following the shaking of your hands, for long shots. By default only while you
   hold the grip of the bow hand, so you choose when; or always while drawing.
3. **Bigger radial menus.** The weapon and quick action circles and their icons are bigger and easier to hit.
4. **Firm right stick.** VHVR crouches (stick down) and toggles run (stick up) as soon as the stick leaves a small
   dead zone, so turning often crouches by accident. Here both need a firm, nearly straight push.
5. **Map zoom fix.** Zooming the map with grip + right stick down no longer crouches the character.
6. **VR inventory layout.** On VHVR's UI panel the inventory sits at the very edges of the view, partly cut off.
   The window is resized and its two halves are brought closer together. The split-stack dialog is kept on screen,
   and a stick sets the amount to split (the character stays where it is meanwhile).

## Installation

1. **VHVR 0.12.0 or newer, by hand.** Download `vhvr.zip` from
   [VHVR's GitHub releases](https://github.com/brandonmousseau/vhvr-mod/releases) and unpack it as its instructions
   say, **into the place you start the game from**:
   - playing through r2modman / Thunderstore Mod Manager: into your profile folder
     (in r2modman: Settings → Browse profile folder);
   - playing without a mod manager: into the Valheim game folder.
2. **This mod:** install it with r2modman / Thunderstore Mod Manager. Manually: put `VhvrComfort.dll` into
   `BepInEx/plugins`.

The order does not matter. On an older VHVR (0.11 and before) some features switch themselves off, see Compatibility.
Once VHVR 0.12 is on Thunderstore, a new version of this mod will list it as a dependency and step 1 goes away.

## Settings

The config file `BepInEx/config/volz.vhvr.comfort.cfg` appears after the first start of the game with the mod.
Edit it in r2modman (Config editor) or any text editor. **Changes apply while the game runs**, no restart needed.

### 1. Steady pointer

| Setting | Default | What it does |
|---|---|---|
| `Enabled` | true | The whole feature on or off. |
| `MinCutoff` | 1.0 | Steadiness while the hand is nearly still. Lower = steadier, higher = more direct. 0 = no smoothing. Try 0.5–2. |
| `SpeedResponse` | 0.01 | How fast smoothing fades as the hand moves faster. Higher = less lag on quick moves, but more shake. |
| `TriggerStart` | 0.05 | How far the trigger must move (0 = released, 1 = fully pulled) to count as the start of a click; the click lands where the cursor was at that moment. 0 = off. |
| `ClickHoldPixels` | 60 | From press to release the cursor stays on the pressed item unless the hand moves further than this (UI pixels). VHVR has its own hold of 16 pixels; this widens it. 0 = VHVR's own only. |
| `JumpPixels` | 250 | A cursor move larger than this (UI pixels) in one step is taken at once. Lower it if moving across the menu feels sluggish. |

### 2. Steady bow

| Setting | Default | What it does |
|---|---|---|
| `Enabled` | true | The whole feature on or off. |
| `Activation` | Grip | `Grip`: smoothed only while the grip of the bow hand is held (without its trigger). `Always`: whenever you draw. Grip + trigger on the bow hand stays VHVR's own "aim with the bow hand only". |
| `SmoothingTime` | 0.15 | Seconds the aim lags behind the hands. Higher = steadier, but slower to swing onto a new target. |

### 3. Bigger radial menus

| Setting | Default | What it does |
|---|---|---|
| `Enabled` | true | On or off. |
| `Scale` | 1.3 | Size of the radial menus; 1 = VHVR's own size. Missing items: raise it. Reaching too far: lower it. |

### 4. Firm right stick

| Setting | Default | What it does |
|---|---|---|
| `Enabled` | true | The whole feature on or off. |
| `Crouch` | true | Firm push needed for crouch (stick down). |
| `Run` | true | Firm push needed for run (stick up). |
| `Threshold` | 0.8 | How far the stick must be pushed: 0 = centre, 1 = all the way (VHVR's own is 0.25). Still crouching by accident: raise it. Hard to crouch: lower it. |
| `MaxAngle` | 30 | Degrees the push may lean sideways from straight down (or up) and still count. |

### 5. Map zoom fix

| Setting | Default | What it does |
|---|---|---|
| `Enabled` | true | On or off. |

### 6. VR inventory layout

| Setting | Default | What it does |
|---|---|---|
| `Enabled` | true | Layout and split dialog changes on or off. Off = the game's own layout. |
| `Scale` | 1.12 | Size of the inventory window; 1 = as in the game. |
| `ShiftX` | -130 | Moves the whole window right by this many UI pixels; negative = left. |
| `ShiftDown` | 100 | Moves the whole window down; negative = up. |
| `Gather` | 560 | Moves the left half (inventory) and the right half (crafting, skills...) this many UI pixels towards each other. 0 = game layout. |
| `SplitStick` | true | In the split-stack dialog a stick sets the amount: left/right = 1 less/more, down/up = `BigStep` less/more, hold to repeat. |
| `BigStep` | 10 | Items per stick push up or down. |

#### Fitting the inventory to your setup

The defaults were made with VHVR's `UIPanelSize` 4.5 and a 16:9 panel. Valheim scales its UI to a 1920×1080 base,
so the panel *resolution* barely matters; what changes the fit is VHVR's panel size, the game's GUI scale and a
panel that is not 16:9. To tune:
1. Open the inventory in game and look which part is cut off.
2. Cut off at both sides: raise `Gather` or lower `Scale`. One side only: move it with `ShiftX`.
   Cut off at the top or bottom: `ShiftDown`.
3. Change one value in steps of 20–50 (or 0.05 for `Scale`), save, close and reopen the inventory.

## Compatibility

Tested on: Steam Frame, VHVR 0.12.0 on the OpenXR runtime, Valheim 1.0.32 with BepInExPack 5.4.2360.

- **Headsets:** any that VHVR supports; nothing here depends on the headset.
- **Controllers:** pointer, bow, menus, map zoom fix and inventory layout work through VHVR on any controller it
  supports. The stick features (firm right stick, split amount) read the controller's stick: fine on Oculus/Meta
  Touch, Valve Index and Windows MR. On HTC Vive wands (touchpad) crouch needs a press near the pad's edge, and a thumb
  resting on the pad may change the split amount: turn off `SplitStick` there.
- **VHVR runtime:** made and tested on the OpenXR runtime. On the SteamVR runtime the analog trigger and the sticks may
  not be readable; then the click goes back a fixed 0.1 s instead, the firm right stick falls back to VHVR's own
  behaviour and the split stick does nothing. Nothing breaks.
- If a VHVR update changes what a feature hooks into, that feature turns itself off with a warning in the
  BepInEx log; the others keep working.

## Credits

Written with AI assistance (Claude), designed and tested in VR by the author.

## Building

.NET SDK 8: `dotnet build -c Release`. References come from the local Valheim install and BepInEx; the paths are in
`VhvrComfort.csproj` and can be overridden with `-p:ValheimManaged=... -p:BepInExCore=...`.
