# Night-shift tasks

Three duties so far: the radio, the wood stove and the generator. All report to the same insanity interface (see
below).

## Radio

The ham radio on the east desk rings. The player lifts the microphone, hears a call giving a compass direction, searches
from the cab or catwalk, and records what they saw in the logbook, or reports the call as false (The Echo).

| Call | Player does | Result |
|---|---|---|
| Any | Never answers the ring | Missed |
| Real | Sees the target, logs the correct observation | Succeeded |
| Real | Logs the wrong observation, or reports it as false | Failed |
| Fake | Reports it as false without looking | Succeeded |
| Fake | Looks at the Echo | Failed at once |
| Any answered | Search time runs out | Missed |

### Radio controls

| | Desktop | Quest |
|---|---|---|
| Answer / hang up | **E** on the radio (walking away also hangs up) | Grab the microphone / let go |
| Logbook buttons | **E** | Poke with a finger or controller |
| Send the next call now (testing) | **R** | **X** |

Observation buttons do nothing until the target has been seen.

## Wood stove

The stove in the NE corner burns down. Carry logs from the firewood pile and put them in through the door. As the fire
dies, condensation creeps over every pane of cab glass until nothing outside can be seen, and insanity rises while the
windows are badly fogged. The cab windows don't open (only the door does), and the catwalk view is never fogged.

| Value | Default | Where |
|---|---|---|
| Full stove burns for | 480 s (8 min) | `WoodStove.burnSeconds` |
| One log adds | 0.25 (2 min) | `WoodStove.fuelPerLog` |
| Fuel at the start of the night | 0.5 | `WoodStove.fuel` |
| Windows start fogging below fire level | 0.25 | `CabFog.fogBelowFire` |
| Fog rises / clears | 1/240 per s (4 min to opaque) / 1/60 per s | `CabFog.risePerSecond` / `clearPerSecond` |
| Insanity from fog | from opacity 0.5, up to 0.5 per s at full fog | `CabFog.insanityFrom` / `insanityPerSecond` |
| Sightings through cab glass stop counting | opacity 0.85 | `CabFog.blockViewFrom` |
| Insanity when the fire goes out | +10 (a failed `Stove` result) | `WoodStove.onFireOut` |

So a stove left alone from full goes out after 8 minutes. The windows start fogging 2 minutes before that, are half
fogged as it dies, and are opaque about 2 minutes later. Relighting clears them within a minute.

### Stove controls

| | Desktop | Quest |
|---|---|---|
| Take a log | **E** on the firewood pile | Grab the loose log on top of the pile |
| Open / shut the stove door | **E** on the stove | Point and pull the trigger at the stove |
| Put the log in | **E** on the stove, door open | Push or drop the log into the open firebox |
| Drop the log | **G** | Let go (a dropped log vanishes after a few seconds) |

A full stove refuses the log. The pile never runs out (`FirewoodPile.stock = -1`, with `Restock()` ready for later).

## Generator

A petrol generator in the SE corner of the catwalk powers the cab's electric lights (the work lamp on the desk, the
ceiling light, the floodlight on the railing) and the radio. In the cold it ices up while it runs. Knock the ice off
with the mallet that hangs inside the door; let it freeze solid and it stalls: the lights go out, the radio goes dead
(calls still come in and end Missed), and insanity creeps up in the dark. Knock the ice off and pull the starter cord
until it catches. Only the stove glow, the moon and the flashlight (**F**) are left in a blackout.

| Value | Default | Where |
|---|---|---|
| Clear to frozen solid while running | 300 s (5 min) | `Generator.freezeSeconds` |
| Sputters (lights flicker, engine misses) | from 0.75 ice (about 3¾ min) | `Generator.sputterFrom` |
| Ice layers | 8; a new layer shows every 37.5 s of running | `GeneratorIce` |
| One mallet hit | knocks off the outermost visible layer (0.125) | `IceMallet.iceLayersPerHit` |
| Restart possible | at 0.25 ice or less (two layers); above that it coughs | `Generator.restartBelowIce` |
| Pulls to start | 1 to 3 (random), one more if dead over 60 s | `minPulls` / `maxPulls` / `coldAfterSeconds` |
| Stalling | +10 (a failed `Generator` result) | `Generator.onStall` |
| Blackout | +0.3 a second after 5 s of darkness | `Blackout.insanityPerSecond` / `graceSeconds` |

So the generator needs a visit every 3 to 4 minutes. From frozen solid it takes six blows and a pull or three.

### Generator controls

| | Desktop | Quest |
|---|---|---|
| Take / hang up the mallet | **E** on the hook inside the door (**G** also hangs it up) | Grab it / let go near the hook |
| Knock ice off | **E** on the generator while carrying the mallet | Hit the generator with the mallet's head (bring it away again for the next hit) |
| Pull the starter cord | **E** on the stalled generator, once per pull | Grab the T-handle and yank it out at least 35 cm |

The player carries one thing at a time on the desktop: a log or the mallet (`HeldItem.DesktopHeld`). A mallet dropped
in VR returns to its hook after 5 seconds, or at once if it falls off the catwalk.

The engine sound is made in code (`EngineHum`) because there's no engine recording yet; the ice knocks and the pull
use trimmed door and ratchet sounds as stand-ins. `Power` (`Power.On`, `Power.Changed`) is what the lights
(`PoweredLight`) and `RadioController.Powered` listen to.

## For the insanity and Echo systems

Every radio call, every time the fire goes out and every time the generator stalls reports one `TaskResult`
(`TaskId`, `Outcome`, `Reason`, `InsanityDelta`). Ongoing conditions (fogged windows, a blackout) add insanity
gradually instead:

```csharp
void OnEnable()
{
    TaskEvents.Reported += OnTask;                // (TaskResult result)
    TaskEvents.InsanityAdded += OnGradual;        // (string source, float amount)
}
```

`TaskInsanityFeed` on the `RadioTask` object passes both into the `InsanityMeter` (0 to 100) on the scene's
`InsanityHUD` (`Assets/UI/Insanity`), and logs them to the Console while `logToConsole` is on. The amounts are on the
meter's scale: a radio call is -5 / +15 / +10 (succeeded / failed / missed, set per call), the fire going out +10, the
generator stalling +10, fully fogged windows +0.5 a second (+30 a minute) and a blackout +0.3 a second.

## Adding a call (voice lines)

1. **Assets ▸ Create ▸ Something Is Calling ▸ Radio Call** (see the examples in `Calls/`).
2. Set `id`, the `voice` clip, `bearing`, `targetId` and `correctObservation`. While `voice` is empty the `caption` is shown
   above the radio. A fake call (`isEcho`) must be recognisable from the audio alone.
3. Add it to the list on `RadioTask ▸ Radio Call Scheduler`.

Targets in the scene: `smoke_ne`, `figure_w`, `echo_s`, `flare_se`, `campfire_nw`. They are placeholder shapes. Some can
only be seen after stepping out onto the catwalk, because the deck hides them from inside the cab.

## Setup tools (Tools ▸ Something Is Calling)

- **Set Up Radio Task**: updates `Prop_Radio`, splits the desk chair's collider, creates missing calls and materials, and
  rebuilds the scene's `RadioTask` object. Edits made inside `RadioTask` (including the scheduler's list) are replaced.
- **Set Up Stove Task**: updates `Prop_WoodStove` (door, embers, light, firebox) and `Prop_Firewood`, makes the
  `FirewoodLog` prefab, locks the cab windows shut and puts a fog overlay on every pane of cab glass (meshes in
  `Generated/WindowFog`), and rebuilds the scene's `StoveTask` object (`CabFog`).
- **Set Up Generator Task**: builds `Prefabs/Prop_Generator` (ice, starter cord, engine, power cable) and stands it in
  the catwalk's SE corner, hangs the mallet hook inside the door, turns the desk lantern into an electric work lamp,
  adds the ceiling light and the railing floodlight, puts the radio's dials on the power, and rebuilds the scene's
  `GeneratorTask` object (`Blackout`).
- **Set Up VR**: makes the microphone, the firewood log, the mallet and the starter handle XR Interaction Toolkit grabs
  and the logbook buttons pokeable, for the scene's `Player (VR Rig)`. Run it last, and again after **Set Up Radio
  Task**, which rebuilds the buttons.

Run them in this order: Radio, Stove, Generator, VR.

The models come from `SourceArt/build_radio.py`, `build_stove.py` and `build_generator.py` (Blender), exported to
`Models/RadioParts.fbx`, `StoveParts.fbx` and `GeneratorParts.fbx`.
