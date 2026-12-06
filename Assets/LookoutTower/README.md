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
| `Prefabs/LookoutTower.prefab` | The tower: frame, stairs, cab, roof, openable door and trapdoor, cab windows (shut for good: the stove task fogs them), colliders, cab props, reflection probe, `Markers/CabSpawn` and `Markers/CabCentre` |
| `Prefabs/Props/Prop_*.prefab` | Fire finder, cot, wood stove, desk, chair, radio and its table, logbook, binoculars, lantern (now an electric work lamp on the generator, see `Assets/Game`), map board, cupboard, firewood |
| `Prefabs/Nature/` | 5 pine variants (3 LODs each), 4 conifers from the Conifers [BOTD] pack in `Assets/Forst`, a dead snag, 4 rocks, a stump, a fallen log |
| `Materials/`, `Textures/`, `Models/`, `Shaders/` | URP Lit materials with generated PBR textures (UVs in metres), the FBX sources, the `NightSkyClouds` sky shader |
| `Audio/` | CC0 recordings from BigSoundBank (credits in `Audio/CREDITS.md`). Wind, owl, creaks, doors, windows, the fire finder's ratchet and the radio static are still used. The clock tick, heartbeat, alarm clock and paper rustle belonged to the timer and notes; they're unused now and kept for the horror game. |
| `Settings/` | Terrain data and layers, lighting settings, the post-processing profile |

The radio task built on top of this lives in [`Assets/Game`](../Game/README.md). It uses the scene's VR rig for grabbing and poking.

## Walk around (desktop)

Open the scene and press Play. The player starts in the cab (`Markers/CabSpawn`).

- **WASD** walk, **mouse** look, **Shift** sprint, **C** crouch (you also duck automatically under anything low)
- **E** open/close the door and the trapdoor, turn the fire finder sight, or pick things up (the flashlight on its
  charger by the radio, or wherever it was dropped). **E** on the charger while carrying the flashlight puts it back.
- **F** uses what you're carrying (switches the flashlight on and off), **G** drops it
- **Esc** frees the cursor
- **T** jumps between where you started and the cab (`allowCabTeleport` on `DesktopExplorer`)

Route down: through the trapdoor in the cab floor, the steep ship's ladder, then twenty switchback flights to the
open south face of the tower.

## VR

`Player Mode` (`PlayerModeSwitch`) turns on `Player (VR Rig)` (the XR Interaction Toolkit starter rig) when an XR runtime
is running, and the desktop player otherwise. This Mac's active OpenXR runtime is the Meta XR Simulator, and XR starts
on Play, so Play in the Editor gives the VR rig. Tick `desktopInEditor` on `Player Mode` to use the desktop player
(WASD) in the Editor anyway.

- **Height:** every player's eyes start 1.65 m above the floor (the desktop player's eye height), however tall they
  are and whether they stand or sit (`VREyeHeight` on the rig). After that, real crouching crouches. If the height is
  off (e.g. the headset was on a desk when the game started), recenter (hold the Meta button) and it measures again.
  The desktop player's crouch and automatic ducking don't apply in VR.
- **Controls:** left stick moves, right stick turns. Grip picks things up (the flashlight, also from a distance with
  the ray), the trigger uses what you're holding (flashlight on/off), and letting go drops or throws it. Put the
  flashlight back in its charger to dock it. With empty hands, the trigger opens doors and windows (`XRInteractBridge`,
  the same `IInteractable`s as **E**). **Y**/**B** jumps between the ground and the cab.
- **HUD:** screen-space overlay UI doesn't show in a headset, so with the VR rig `InsanityBar` moves the insanity bar
  onto the **back of the left wrist**, like a watch (a small world-space canvas on `Left Controller`, about 10 cm
  wide). It's hidden until you turn your wrist toward your face and look at it, then fades in, so nothing sits in your
  view the rest of the time. It's drawn over the scene so your hand or a wall can't hide it. Tune it on the HUD's
  `InsanityBar`: `wristOffset` (where on the arm, in the controller's space), `wristMetresPerPixel` (size),
  `wristFacingAngle` / `wristGazeAngle` (how squarely you have to look), `wristFadeTime`, `vrDrawOnTop`. Set
  `vrPlacement` to `ViewCorner` to keep it always visible in the lower-left of the view instead (`vrOffset`,
  `vrMetresPerPixel`); that's also the fallback when the rig has no left controller. The desktop player keeps the
  overlay in the lower-left corner, also with `desktopInEditor` ticked.

## Scripts (`Scripts/Runtime`, namespace `LookoutTower`)

- `HingedOpenable`: the door, the trapdoor and the stove door (`Openables/` in the prefab). `openAngle`, `speed`,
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
- `LanternFlicker`: `sputter` (0–1) makes a light gutter. The electric lights use it to flicker while the generator
  sputters.
- `ViewFader`: fade-to-black helper (uses `Materials/M_ScreenFade` as its template).
- `AmbienceDirector`: gusting wind, timber creaks in strong gusts, a distant owl every 25–60 s.
- `SoundCue` / `SfxVoice` / `ProximitySound`: trimmed one-shot sounds, and a sound that plays when you walk up to something.
- `SnowFollow`: the snowfall rides above the main camera. `intensity` scales it, and `SetSnowing(false)` stops it.
  `Cab Snow Blocker` keeps flakes out of the cab.
- `DesktopExplorer`, `PlayerModeSwitch`, `XRInteractBridge`, `VREyeHeight`: players (see above).
- `Pickup`: anything the player can carry and drop anywhere (a physics object). E/F/G on the desktop; add an
  `XRGrabInteractable` for VR (grip/trigger). `IsHeld`, `onPickedUp`, `onDropped`, `onUse`.
  ```csharp
  pickup.onUse.AddListener(() => Debug.Log("used"));   // F on the desktop, the trigger in VR
  ```

## The tower, in numbers

- Cab floor / catwalk at **30.5 m (100 ft)**. Cab is **7.3 × 7.3 m** outside, 2.75 m ceiling, 1 m wide catwalk, five
  window bays per wall. Legs taper from 9.6 m apart at the ground to 6.4 m at the top.
- Stairs: twenty 36° switchback flights (8 risers each) with landings every 1.4 m, then a 63° ship's-ladder flight
  through a 0.82 × 1.6 m hatch.
- Furniture hugs the walls (desk east, radio table west, stove NE, cot NW, cupboard SE, map board south), so the middle
  of the cab is open. The radio table (`Prop_RadioTable`, mesh `Models/RadioTable.asset`) is the desk's height, so the
  radio sits at the same 0.76 m. The night clock placeholder (`Assets/NightClock`, a scene object, not part of this
  prefab) sits at the table's south end, beside the radio; its digits glow and a small red light lights the table.
  The flashlight and its wall charger (`Assets/Flashlight`, scene objects) are just north of the table, below the
  window, with a cord to a wall socket. The flashlight (`Flashlight` + `Pickup`, its own spot light) starts docked in
  the charger's XR socket. The charger's LED is green while it's docked, and docking switches it off.
  `FlashlightCharger` (`IsDocked`, `onDocked` / `onTaken`) and `Flashlight` (`IsOn`, `onSwitched`) are where the
  battery hooks in.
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
  lantern and flashlight don't cast shadows there. The Mobile asset renders without HDR, so emissive things (the clock,
  the flashlight lens) can't go brighter than full colour there; the clock's glow halo and light make up for it.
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
