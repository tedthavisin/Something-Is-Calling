# Radio task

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

## Controls

| | Desktop | Quest |
|---|---|---|
| Answer / hang up | **E** on the radio (walking away also hangs up) | Grab the microphone / let go |
| Logbook buttons | **E** | Poke with a finger or controller |
| Send the next call now (testing) | **R** | **X** |

Observation buttons do nothing until the target has been seen.

## For the insanity and Echo systems

Every call reports exactly one `TaskResult` (`TaskId`, `Outcome`, `Reason`, `InsanityDelta`):

```csharp
void OnEnable()  => TaskEvents.Reported += OnTask;
void OnDisable() => TaskEvents.Reported -= OnTask;
```

`InsanityDebugLog` on the `RadioTask` object is a placeholder listener; remove it once the real meter exists.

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
- **Set Up VR**: makes the microphone an XR Interaction Toolkit grab and the logbook buttons pokeable, for the scene's
  `Player (VR Rig)`. Run it again after **Set Up Radio Task**, which rebuilds the buttons.

The radio model comes from `SourceArt/build_radio.py` (Blender), exported to `Models/RadioParts.fbx`.
