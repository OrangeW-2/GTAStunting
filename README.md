# GTAStunting Mod

A mod for GTA V designed for stunting.

## Features

### Teleporter
- Save & Load positions with full vehicle repair, wash, and fire extinguish
- **Speed Teleport**: 
    1. Standard teleport without velocity/momentum
    2. Preserve velocity/momentum on load (drivetrain-aware — handles glides and wheelies correctly)
- **Camera Restore**: Camera heading and pitch are saved and restored with each teleport
- **Second Vehicle System**: Save a secondary vehicle position for setups (e.g., positioning a ramp buggy)
- **Ghost Driver**: Record & replay a second vehicle's path for bump stunts (e.g., driving off a moving vehicle)
- **Auto Action Replay**: Automatically restarts GTA's Action Replay on teleport (configurable)

### Speed Tracking & Analysis
<img src="https://i.imgur.com/fP9z9DG.png" width="500"/>

- 3 modes:
    1. Ghost lines
    2. Real-time speed graph overlay (km/h)
    3. Ghost lines + Graph overlay
- Record up to 3 ghost attempts for comparison
- **Per-Frame Recording**: Captures data every game frame (~60Hz) for maximum precision
- **3D Ghost Trails**: Visualize saved attempt paths in-world with spatial decimation (minimum 5m segment length for smooth, gap-free rendering)
- **Input Markers**: Colored squares show wheelie/stoppie inputs (cyan = wheelie, red = stoppie)
- Export/Import ghost data to CSV for sharing or re-loading for later use

### Attempt Scrobbler
- **Timeline Scrubbing**: Scroll through recorded attempt data with arrow keys
- **Physics Frozen**: Vehicle/ped stays frozen while scrubbing — no ground snapping or gravity drift
- **Checkpoint System**: Save a position in the timeline to return to later
- **Momentum Restoration**: Resume with full velocity, rotation, and angular velocity restored
- **Camera Restore**: Camera state saved and restored with checkpoints
- Checkpoints persist to file between game sessions

### Vehicle Tools
- **Vehicle Spawner**: Quick-spawn any vehicle, fully upgraded - use https://wiki.rage.mp/wiki/Vehicles 
- **Vehicle Config Save/Load**: Save colors, mods, extras, and transparency to XML files - export with F10, import with F11
- **Taxi Boost**: Vice City-style taxiboost for supported vehicles (Taxi, Dynasty, Eudora, Broadway) — disabled by default

### Utility Features
- **Jetpack Mode**: Noclip-style movement for positioning
- **World Marker**: Drop a visible-through-terrain X marker at your position (P key)
- **3-State Invulnerability**: Off → Player Only → Player + Vehicle (L key)
- Toggle Unnoticeability
- Toggle Ghost Town (no peds/traffic)
- Freeze Time & Weather, Cycle Weather
- **Custom Notifications**: Stacking on-screen notifications (top-right, auto-expire)

## Default Controls

| Key | Action |
|-----|--------|
| **Y** | Save Position |
| **E** | Load Position |
| **]** | Save Position (with speed) |
| **[** | Load Position (with speed) |
| **N** | Save Second Vehicle |
| **M** | Save Second Vehicle Position |
| **T** | Toggle Ghost Recording |
| **J** | Spawn Vehicle |
| **G** | Toggle Speed Graph |
| **B** | Toggle Jetpack |
| **P** | Toggle World Marker |
| **K** | Toggle Unnoticeability |
| **L** | Cycle Invulnerability (Off/Player/Player+Vehicle) |
| **I** | Toggle Time Freeze |
| **O** | Toggle Ghost Town |
| **U** | Cycle Weather |
| **F5** | Export Ghost Data to CSV |
| **F8** | Save Last Attempt as Ghost |
| **F9** | Import Ghosts from CSV |
| **F10** | Save Vehicle Config |
| **F11** | Load Vehicle Config |
| **,** | Save Scrobble Checkpoint |
| **.** | Load Scrobble Checkpoint |
| **/** | Toggle Scrobble Mode |

All controls are configurable via `GTAStunting.ini`.

### Controller Modifier Support for Teleports
There is also controller modifier support for save/load actions. Defaulted to no modifier, but can be configured in the ini.
Supported modifiers are:
```
D-Pad:
ScriptPadUp (Up)
ScriptPadDown (Down)
ScriptPadLeft (Left)
ScriptPadRight (Right)

Face Buttons:
VehicleExit (Y / Triangle)
VehicleDuck (A / Cross)
VehicleHandbrake (RB / R1)
VehicleHorn (LS / L3 - Left Stick Click)
LookBehind (RS / R3 - Right Stick Click)
```

### Feature Toggles
Individual features can be enabled/disabled in the `[Features]` section of `GTAStunting.ini`:
```ini
[Features]
TaxiBoost=false
LinearSteering=false
GhostPlayback=false
SpeedGraph=true
SpeedTracker=true
AttemptScrobbler=true
Jetpack=true
Teleporter=true
VehicleSpawner=true
VehiclePersistence=true
```

## Installation

1. Install [ScriptHookV](http://www.dev-c.com/gtav/scripthookv/)
2. Install [ScriptHookVDotNet **NIGHTLY**](https://github.com/scripthookvdotnet/scripthookvdotnet-nightly/releases)
3. Copy `GTAStunting.dll` and `GTAStunting.ini` to your `scripts` folder

## Configuration

Edit `GTAStunting.ini` to customize controls, feature toggles, and defaults. The INI is auto-generated with default values on first run if it doesn't exist.

## Data Files

- **Vehicle Configs**: `scripts/VehicleConfigs/*.xml`
- **Speed Data Exports**: `scripts/stunt_ghosts_*.csv`
    - Supports user defined .csv files, so can be named anything.
- **Scrobble Checkpoint**: `scripts/scrobble_checkpoint.csv`

## Source Code

The source is provided for customization. Built with:
- ScriptHookVDotNet 3.x
- .NET Framework 4.8

Feel free to modify features, change keybinds, or add functionality to suit your stunting workflow.

## Credits
- **Darkstar** for the initial development of this mod.
- **JeriChopper, Shadow** for testing.
- **You** for stunting in 2026.
- **Dannye**: Dannye's Ultimate Stunter's SCM for VC/SA is the inspiration for this mod.

## TODO

- demonstration video
- ghost vehicle runup doesn't use old ghost_recording.csv on game launch (should respawn old vehicle and start it on the path, currently doesn't spawn)
- add all the GTA:O vehicle customisations

## License

MIT License - Use freely, modify as needed.
