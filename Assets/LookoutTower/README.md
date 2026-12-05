# Fire Lookout Tower (environment)

The ~100 ft timber fire lookout and night-time forest clearing from our **Escape Room** project, brought over as the
starting environment for *Something Is Calling*. Built for Unity 6 URP and sized for Quest 3 (the tower is ~18k
triangles, the cab furniture ~5k).

Only the environment came over. The escape-room puzzles (hatch keypad, Morse lamp, breath-fog window, fire-finder
sighting and its ranger's lamp, compass, hint notes), the 10-minute escape timer and the win screen were removed,
along with the Keypad asset pack they used. The trapdoor in the cab floor is now **unlocked**.

The generator that built all of this (`Tools ▸ Lookout Tower ▸ Build Everything` plus the Blender scripts in
`LookoutTowerSource/`) stays in the Escape Room repo. Don't copy it here: re-running it would rebuild the puzzles.
Edit the prefabs and scene directly instead.

## What's here

| Path | What it is |
|---|---|
| `Scenes/LookoutTower_ForestClearing.unity` | Night scene: 200 m terrain, ~380 trees, deadfall, path to the tower, moonlight, fog, night sky with drifting clouds, snow, post-processing, ambience, a desktop player. First scene in Build Settings. |
| `Prefabs/LookoutTower.prefab` | The tower: frame, stairs, cab, roof, openable door/windows/trapdoor, colliders, cab props, reflection probe, `Markers/CabSpawn` and `Markers/CabCentre` |
| `Prefabs/Props/Prop_*.prefab` | Fire finder, cot, wood stove, desk, chair, radio and its table, logbook, binoculars, lantern (flickering light), map board, cupboard, firewood |
| `Prefabs/Nature/` | 5 pine variants (3 LODs each), 4 conifers from the Conifers [BOTD] pack in `Assets/Forst`, a dead snag, 4 rocks, a stump, a fallen log |
| `Materials/`, `Textures/`, `Models/`, `Shaders/` | URP Lit materials with generated PBR textures (UVs in metres), the FBX sources, the `NightSkyClouds` sky shader |
| `Audio/` | CC0 recordings from BigSoundBank (credits in `Audio/CREDITS.md`). Wind, owl, creaks, doors, windows, the fire finder's ratchet and the radio static are still used. The clock tick, heartbeat, alarm clock and paper rustle belonged to the timer and notes; they're unused now and kept for the horror game. |
| `Settings/` | Terrain data and layers, lighting settings, the post-processing profile |

## Walk around (desktop)

Open the scene and press Play. The player starts in the cab (`Markers/CabSpawn`).

- **WASD** walk, **mouse** look, **Shift** sprint, **C** crouch (you also duck automatically under anything low)
- **E** open/close doors, the trapdoor and windows, or turn the fire finder sight
- **F** flashlight, **Esc** frees the cursor
- **T** jumps between where you started and the cab (`allowCabTeleport` on `DesktopExplorer`)

Route down: through the trapdoor in the cab floor, the steep ship's ladder, then twenty switchback flights to the
open south face of the tower.

**VR:** this Mac's active OpenXR runtime is the Meta XR Simulator, and XR starts on Play, so the Game view shows the
XR mirror while the simulator window shows the headset view. There's no XR rig in the scene yet: `PlayerModeSwitch`
(VR rig when an XR runtime is running, desktop player otherwise) and `XRInteractBridge` (controller trigger uses
the same `IInteractable`s as **E**) are ready for when one is added.

## Scripts (`Scripts/Runtime`, namespace `LookoutTower`)

- `HingedOpenable`: every door, window and the trapdoor (`Openables/` in the prefab). `openAngle`, `speed`,
  `locked`, `startOpen`; `Lock()`, `Unlock()`, `Open()`; `onOpened` / `onClosed` / `onLockedAttempt` events. A swing
  pauses instead of pushing through a player in the way.
  ```csharp
  trapdoor.Lock();                                   // e.g. keep the player in the cab for the night
  trapdoor.onLockedAttempt.AddListener(() => radio.Play());
  trapdoor.Unlock(); trapdoor.Open();
  ```
- `IInteractable` (`Prompt`, `Interact()`): anything implementing it works with **E** on the desktop and the VR
  trigger through `XRInteractBridge`.
- `TurnOnInteract`: the fire finder sight turns 15° per press (`CurrentAngle`, `onTurned`).
- `LanternFlicker`: `sputter` (0–1) makes the lantern gutter, which is good for scares.
- `ViewFader`: fade-to-black helper (uses `Materials/M_ScreenFade` as its template).
- `AmbienceDirector`: gusting wind, timber creaks in strong gusts, a distant owl every 25–60 s.
- `SoundCue` / `SfxVoice` / `ProximitySound`: trimmed one-shot sounds, and a sound that plays when you walk up to something.
- `SnowFollow`: the snowfall rides above the main camera. `intensity` scales it, and `SetSnowing(false)` stops it.
  `Cab Snow Blocker` keeps flakes out of the cab.
- `DesktopExplorer`, `PlayerModeSwitch`, `XRInteractBridge`: players (see above).

## The tower, in numbers

- Cab floor / catwalk at **30.5 m (100 ft)**. Cab is **7.3 × 7.3 m** outside, 2.75 m ceiling, 1 m wide catwalk, five
  window bays per wall. Legs taper from 9.6 m apart at the ground to 6.4 m at the top.
- Stairs: twenty 36° switchback flights (8 risers each) with landings every 1.4 m, then a 63° ship's-ladder flight
  through a 0.82 × 1.6 m hatch.
- Furniture hugs the walls (desk east, radio table west, stove NE, cot NW, cupboard SE, map board south), so the middle
  of the cab is open. The radio table (`Prop_RadioTable`, mesh `Models/RadioTable.asset`) is the desk's height, so the
  radio sits at the same 0.76 m.
- Coordinates: tower origin is the ground at the centre of the tower; +Z is north; the door faces south.

## Sky and snow

- `M_SkyNight` uses `LookoutTower/NightSkyClouds`: a star panorama with a drifting cloud layer. Tune it on the
  material: `_CloudCoverage`, `_CloudSoftness`, `_CloudColor`, `_CloudOpacity`, `_CloudScale`, `_CloudSpeed`, `_HorizonFade`.
- Fog is exp² at 0.032. The skybox exposure (0.78) makes the sky below the horizon render exactly the fog colour, so
  change fog colour, sky texture and exposure together.
- The night was darkened for the horror game: fog colour, the trilight ambient, reflection intensity and sky exposure
  are all 0.65× the Escape Room's values (scale them together to re-tune), and the moonlight is 0.75 (was 1.15).
  The lantern and flashlight are unchanged, so they're now the main light in the cab.
- Snow on Quest: about 260 flakes/s, at most 4500 alive, unlit, no shadows or soft particles.

## Quest 3 notes

- Use the **Mobile** quality level for Quest builds. Additional-light shadows are off in the Mobile URP asset, so the
  lantern and flashlight don't cast shadows there.
- For best performance, bake lighting (Window ▸ Rendering ▸ Lighting ▸ Generate). The scene is set up for Subtractive
  mixed lighting; the tower and terrain are lightmap-static, and trees and props use light probes.
- Post-processing on Quest runs through the **On-Tile Post Processing** renderer feature on `Mobile_Renderer`: the
  vignette (0.45), colour adjustments and ACES tonemapping apply, but not bloom. Leave the renderer's own Post Process
  Data empty: if it is set, the feature logs an error and turns itself off. The desktop (PC) renderer uses URP's
  regular post-processing, bloom included. An XR rig's camera needs Post Processing ticked to get any of it.

## Troubleshooting

- **Falling through the ground in Play mode:** the terrain collider needs Unity's built-in *Terrain Physics* module
  (`com.unity.modules.terrainphysics`, already in `Packages/manifest.json`).
- **Can't fit past moved furniture:** prop colliders are boxes round each piece (a capsule for the fire finder), so
  leave a ~0.7 m gap for the player.
