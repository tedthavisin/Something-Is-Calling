# Night-shift tasks

The night follows `Assets/RadioCalls/RadioScript_v2.md`: Ruth's briefing (the stove, the generator, the flashlight and
reports), then a report from her every hour from 12 AM to 4 AM, other calls in between, and dawn at 6 AM (10 real
minutes in all). On the radio it's Ruth all night, apart from one warning from Walt and the player's own replies. The
Echo fakes Ruth's voice from 2:40, mostly as fake reports, and at 5:15 talks to the player in his own voice. The thing
on the stairs comes from 2 AM. The player's duties: the radio and its reports, the wood stove, the generator, the
trapdoor bolt and the flashlight. All of them report to the
same insanity interface (see below). The night ends at dawn, or earlier if the player breaks down or is caught (see
**How the night ends**).

## Radio

Calls play from the radio's speaker, with a caption above it. After a call that expects an answer, up to three replies
appear on the panel above the radio for 20 seconds. To say one, lift the microphone and pick it: the player says it
in their own voice. Picking nothing is staying silent.

One voice at a time (`VoiceChannel`): a call waits for the player to finish a thought or a whisper to fade, the player
only thinks aloud when the radio is quiet (a thought that waits more than a minute goes unsaid), and a whisper never
starts over the radio or a thought.

| Call | Player does | Result (insanity) |
|---|---|---|
| Real, expects an answer | Answers | Succeeded (-3) |
| Real, expects an answer | Stays silent, or the radio is dead | Missed (+8, growing with every miss, below), then Ruth's missed-call line (M01, then M02) |
| Fake or hallucination | Answers | Failed (+12), and the Echo plays the reply back, cut up |
| Fake or hallucination | Lets it play out | Succeeded (-2) |

**Misses get worse.** Every miss (a call left unanswered, a report late or never made) costs 1.6 times the one before
(`NightDirector.missGrowth`): an 8-point miss costs 8, then 13, 20, 33, 52, so four or five misses end the night. A
wrong report is a smaller mistake: +4, then 1.3 times more each time (`wrongGrowth`), and never more than 60% of what
the next miss would cost (`wrongAtMostOfMiss`). A report that goes unmade after its call was already missed costs a flat
+6 and isn't another step up: one ignored call is one miss. `NightDirector.Strikes` and `WrongReports` count them.

The briefing doesn't count: the clock only starts once the player has answered each of Ruth's three calls (she
asks again if they don't). A call cut off by a power failure is tried again once the generator is running.

### The Echo

Story fakes play at their times in the script, but only if the Echo has heard every piece (XY1, the player's own voice
at 5:15, is performed whole and needs none). Between real calls the `EchoPool` adds more: about 1 an in-game hour at Low
insanity (below 20), 2 at Mid (below 45) and 3 at High, once XD1 has played, never twice. At High the
radio hallucinations join them (N03 plays the player's last reply back clean). All the numbers are on `NightTask`
(`NightDirector`, `EchoPool`).

### The Echo itself

There is one skinwalker, and one script decides what it does: `Echo`, on the skinwalker. It's always doing exactly
one of these, in this order of priority:

| State | What it's doing | Run by |
|---|---|---|
| **Gone** / **Inside** | The night is over: at dawn (D15) it runs off past the fog; caught, it's in the cab | `Echo` |
| **Climbing** | Coming up the stairs (below). A visit cuts anything else short | `EchoStairs` |
| **Catwalk** | Up a tower leg after a player who stayed out too long (below) | `EchoCatwalk` |
| **Posing** | Standing where a fake sent the player to look (a sign below), or once a night at the photo spot | `EchoSightings` asks, `Echo` decides |
| **Prowling** | Waiting among the trees below the tower, seen only from the catwalk; the forest goes quiet when it moves, and it leaves prints in the snow | `EchoProwl` (forest atmosphere) |

Anything that sees it tells `Echo` (`Echo.Seen`): the flashlight's eyeshine (`EchoEyeshine`), the binoculars, a stare
at it while it poses. What that does depends on what it's doing:

- **Prowling or at the photo spot:** it freezes and stares back while the forest falls silent, and goes once the
  player looks away (or after 8 s).
- **Posing for a sign:** the sign's reaction (below).
- **Climbing or on the catwalk:** only the flashlight counts: 1.5 s of it and it runs back down (about 0.5 s while
  it's coming through the open trapdoor).

Watching it costs the same everywhere: 1.5 insanity a second, up to 6 a sighting (`Echo.insanityPerSecond`,
`maxPerSighting`), charged when the sighting ends. The signs that aren't the body cost the same. The prowl's own tuning
(how far out, how long it waits, the photo spot at 3 AM) is on `EchoProwl`; the stairs' timing is on `Echo`.

### Echo sightings

A fake that sends the player to look somewhere (its *Look* in the script: XD1 and XD3 east, XD4 and XD5 west, XD2 and
XD6 the top of the stairs) puts something of the Echo's out there instead of what was reported (`EchoSightings`, on
`RadioTask`). It stands about 30 degrees round from the real reports' spot on that side (at least 12 m from any real
one), or on the highest stretch of the stairs that can actually be seen from the platform (setup finds it, through the
missing plank, and marks the place to look from as `Spots/Stairs Lookout`). One is picked at random, never the same
twice running:

| Sign | Where | When the player stares |
|---|---|---|
| The Echo itself, standing at the tree line, pale | any side, from 25 insanity (three times as likely above 45), when it's free | its head turns to the tower; gone when he looks away |
| Eyes low among the trunks, a dark shape behind them | any side, or the stairs | the eyes go out, come back a metre closer, go out for good |
| A deer carcass, opened up, its head twisted back | any side | gone when he looks away or lowers the binoculars |
| An antler-and-bone effigy on a post, a hide hung off it | any side | gone the same way |
| Walt's things: hat, rifle, pack, a flare burning blue, drag marks | south or west | gone the same way |
| A small fire with something too tall crouched beside it | any side, from 20 insanity | its head turns to the tower; gone when he looks away |
| The Echo on the stairs | the stairs, when it's free | its eyes go out, then it's gone |

The two that are the monster are the Echo's one body, not copies: it's posed there only if it's free (prowling, and
not being watched at that moment); otherwise something else goes out. Watching one costs what watching the Echo costs
(above), charged when it's gone, and after 2.5 seconds of looking it reacts. The next real report takes it in, and so
does dawn; the Echo goes back to the forest.

### Radio controls

| | Desktop | Quest |
|---|---|---|
| Lift / hang up the microphone | **E** on the radio (walking away also hangs up) | Grab the microphone / let go |
| Say a reply (microphone lifted) | **1**, **2**, **3**, or **E** on a reply | Touch a reply, or point and pull the trigger |
| Report what you saw (microphone lifted) | **1**, **2**, **3**, or **E** on a reply | Touch it, or point and pull the trigger |
| Skip to the next call (testing) | **N** | |

### Reports

Every hour from 12 AM to 4 AM Ruth passes on a report and names a side: smoke east (D01), a fire north (D03), a flare
south (D07), someone west (D10), and at 4 AM whether the fire north is still going (D12: it isn't). The thing appears on
that side as her call starts (`SweepTask`). The player answers "copy, looking now" like any call; then three report
lines (the right one and two others) stay on the reply panel, with no timer, until he lifts the microphone and says
one. Other calls and fakes can come in meanwhile; the report lines come back once the channel is clear.

| Report | Result (insanity) | Ruth |
|---|---|---|
| Right | Succeeded (-5) | R01 or R02 ("nothing out there"), or the hour's own answer (D04, D08, D11), then what follows it (D02) |
| Wrong | Failed (+4) | R03: take another look. The report lines come back |
| None by the half hour | Missed (+6) | M03: still waiting on that report |

The photo is pinned to the map board on the south wall: the four sides as seen from the catwalk by day. The binoculars
lie at the front left of the desk under the east windows, away from the lantern, eyepieces towards you. In VR they sit level in the hand with
the eyepieces towards you however you pick them up (a fixed grip), so raising them puts the eyepieces at your eyes. All the numbers are on `NightDirector` (`reportRight`, `reportWrong`, `reportLate`,
`reportChaseAfter`).

Where things stand: setup tries spots 32 to 70 m out (farthest first, about 23 to 45 degrees down from the cab) within
20 degrees of each side, and keeps the first one every sight line reaches from the catwalk railing and most reach from
just inside the window. A sight line is blocked by trees, the ground, and the tower as it's drawn (posts, rails, deck,
sill), not by its solid collision. Each spot is logged with its distance, angle and clear lines, and a warning if it's
hard to see.

| | Desktop | Quest |
|---|---|---|
| Take the binoculars | **E** on them | Grab them |
| Look through them | Hold **F** | Raise them to your eyes |
| Put them back | **G** | Let go (they return to the desk) |

Looking through them draws a second camera's 12-degree view inside two lens circles (`Binoculars`,
`Shaders/BinocularLens`):

- **Up to the eyes.** In VR they count once they're within 18 cm of the head and in front of the face (within 50
  degrees of where it points), and stop only past 26 cm, so the view doesn't flicker at the edge. It irises open and
  shut over 0.12 s. The binoculars themselves hide while you look, so they don't clip into your face.
- **Steady.** The lens camera follows the head through a one-euro filter (`steadiness`, `turnResponse`): still at
  rest, so head tremor isn't magnified six times, but quick when you turn.
- **Easy on the eyes.** The view is drawn 20 m away, so both eyes rest near infinity instead of converging on a
  picture at arm's length.
- **Sharp.** The picture is 3:2, the shape of the two circles (720 px high), with 4x MSAA and no shadows; it's a little
  brighter than the naked eye (`gain`).
- **Compass.** A faint heading tape runs along the bottom: ticks every 15 degrees, N (red), E, S and W.

## Wood stove

The stove in the NE corner burns down. Carry logs from the firewood pile (by the cab door, as Ruth says) and put them
in through the stove door. As the fire
dies, condensation creeps over every pane of cab glass until nothing outside can be seen, and insanity rises while the
windows are badly fogged. The cab windows don't open (only the door does), and the catwalk view is never fogged.

| Value | Default | Where |
|---|---|---|
| Full stove burns for | 400 s (6 min 40 s) | `WoodStove.burnSeconds` |
| One log adds | 0.25 (100 s) | `WoodStove.fuelPerLog` |
| Fuel at the start of the night | 0.45 (3 min) | `WoodStove.fuel` |
| Windows start fogging below fire level | 0.25 | `CabFog.fogBelowFire` |
| Fog rises / clears | 1/240 per s (4 min to opaque) / 1/60 per s | `CabFog.risePerSecond` / `clearPerSecond` |
| Insanity from fog | from opacity 0.5, up to 0.5 per s at full fog | `CabFog.insanityFrom` / `insanityPerSecond` |
| Sightings through cab glass stop counting | opacity 0.85 | `CabFog.blockViewFrom` |
| Insanity when the fire goes out | +10, then 1.35 times more each time it goes out again (a failed `Stove` result) | `WoodStove.onFireOut` / `repeatGrowth` |

So a stove left alone from full goes out after 6 min 40 s. The windows start fogging 2 minutes before that, are half
fogged as it dies, and are opaque about 2 minutes later. Relighting clears them within a minute.

### Stove controls

| | Desktop | Quest |
|---|---|---|
| Take a log | **E** on the firewood pile | Grip on the pile (reach in, or point at it): a log lands in your hand |
| Open / shut the stove door | **E** on the stove | Point and pull the trigger at the stove |
| Put the log in | **E** on the stove, door open | Push or drop the log into the open firebox |
| Drop the log | **G** | Let go (a dropped log vanishes after a few seconds) |

A full stove refuses the log. The pile never runs out (`FirewoodPile.stock = -1`, with `Restock()` ready for later).

## Generator

A petrol generator in the SE corner of the catwalk powers the cab's electric lights (the work lamp on the desk, the
ceiling light, the floodlight on the railing) and the radio. In the cold it ices up while it runs. Knock the ice off
with the hammer (a rubber mallet) that hangs by the trapdoor; let it freeze solid and it stalls: the lights go out, the trapdoor's electric bolt lets go and the trapdoor falls open
(`TrapdoorLock.openOnPowerLoss`; shut it and lock it again once the power's back), the radio goes dead
(calls are lost, and Ruth tries again when it's back), and insanity creeps up in the dark. Knock the ice off and pull the starter cord
until it catches. Only the stove glow, the moon and the flashlight (**F**) are left in a blackout.

| Value | Default | Where |
|---|---|---|
| Clear to frozen solid while running | 250 s (4 min 10 s) | `Generator.freezeSeconds` |
| Sputters (lights flicker, engine misses) | from 0.75 ice (about 3 min) | `Generator.sputterFrom` |
| Ice layers | 8; a new layer shows every 31 s of running | `GeneratorIce` |
| One mallet hit | knocks off the outermost visible layer (0.125) | `IceMallet.iceLayersPerHit` |
| Restart possible | at 0.25 ice or less (two layers); above that it coughs | `Generator.restartBelowIce` |
| Pulls to start | 1 to 3 (random), one more if dead over 60 s | `minPulls` / `maxPulls` / `coldAfterSeconds` |
| Stalling | +10, then 1.35 times more each time it stalls again (a failed `Generator` result) | `Generator.onStall` / `repeatGrowth` |
| Keeping clear of the stove | due at least 45 s after the fire needs wood: while they'd come due closer, the ice grows at 35% | `Generator.gapFromStove` / `holdBackRate` |
| Blackout | +0.3 a second after 5 s of darkness | `Blackout.insanityPerSecond` / `graceSeconds` |

So the generator needs a visit about every 3 minutes, and never in the same moment as the stove: it holds back until it's
due well after the fire (not once it's sputtering, or while the fire is out). From frozen solid it takes six blows and a pull or three.

### Generator controls

| | Desktop | Quest |
|---|---|---|
| Take / hang up the hammer | **E** on the hook by the trapdoor (**G** also hangs it up) | Grab it / let go near the hook |
| Knock ice off | **E** on the generator while carrying the mallet | Hit the generator with the mallet's head (bring it away again for the next hit) |
| Pull the starter cord | **E** on the stalled generator, once per pull | Grab the T-handle and yank it out at least 35 cm |

The player carries one thing at a time on the desktop: a log or the mallet (`HeldItem.DesktopHeld`). A mallet dropped
in VR returns to its hook after 5 seconds, or at once if it falls off the catwalk. In VR it's held upright by the bottom
of its handle, a face of the head forward, however the hand closes on it (its `Grip`), and it can hang on the tool belt.

### The tool belt (VR)

A belt at the player's waist (`ToolBelt`, on the rig) with a holster on each hip (`ToolHolster`): the flashlight's
sleeve on the left, the mallet's loop on the right. Let go of a tool by its holster and it slips in and hangs there
(the flashlight lens down, the mallet head up), leaving both hands free; grab it to take it out. Each holster takes
only its own tool. The belt follows the body, not the head: below the eyes at 60% of their height (lower when
crouching), and turning only once the head has looked more than 40° away. A holstered tool stays put: the mallet doesn't
go back to its hook, and the flashlight isn't taken for lost.

The engine sound is made in code (`EngineHum`) because there's no engine recording yet; the ice knocks and the pull
use trimmed door and ratchet sounds as stand-ins. `Power` (`Power.On`, `Power.Changed`) is what the lights
(`PoweredLight`) and `RadioController.Powered` listen to.

## The tower at night

What Ruth tells the player about the tower is true:

- **The trapdoor bolt (I01, I08).** An electric bolt on the floor by the trapdoor, with a lamp that shows its state
  across the cab: red while locked, green while unlocked, dark without power, with a faint spill of the same colour on
  the floor just around it (`GlowPool` shader). **E** on it (VR: point and pull the
  trigger) locks or unlocks the trapdoor. It starts locked. When the generator stops, the bolt lets go with a rattle and
  the trapdoor falls open (`TrapdoorLock.openOnPowerLoss`; with it off, the lid only jumps in its frame and bounces back
  down, `HingedOpenable.Jolt`). It stays unlocked until the power is back and the player shuts it and locks it again.
- **The missing planks (I04).** One plank is gone from the east catwalk, in line with the top of the stairs, so the
  player can look (and shine the flashlight) down at the stairs. Four more are gone around the catwalk (one west, one
  north, one south, a second east) to look down through. The cuts are made in the tower's own meshes
  (`Generated/Catwalk`). They're too narrow to fall through.
- **The flashlight battery (I04).** About 3 minutes of light from full, dimming in the last fifth. A flat one won't
  switch on. It charges on its charger (a minute from flat), only while the generator runs (`FlashlightBattery`).
- **The flashlight's beam.** A strong spot (intensity 6.5, a 30° hot spot in its 55° cone, reaching 28 m) with a beam
  you can see in the air (`FlashlightBeamVisual`, shader `SomethingIsCalling/LightBeam`): a soft cone up to 10 m long
  that stops where the light lands on something and dims with the battery.
- **Comfort.** Within 2 m of the lit stove or a powered lamp, insanity falls by 0.2 a second (`Comfort`).

### The thing on the stairs

From 2 AM the Echo leaves the forest and climbs the tower's stairs, about once every 80 s at Low insanity, 60 at Mid and 40 at High,
sooner after the player falls for a fake that wants them out or wants the trapdoor open (going onto the catwalk, or
opening or unlocking the trapdoor, within 20 s of it). Footsteps on the stairs carry up to the cab (`Echo` decides when, `EchoStairs` climbs).
Once it's back down it returns to the forest.

Between 12:30 and 5:30 AM, while it prowls, someone now and then cries out from deep in the trees, 70–110 m off the way the
Echo is: a man or a girl calling for help, or a girl's wordless scream (`EchoLureCries`, 14 clips in
`Assets/Monster/Skinwalker/Audio/Lure`). They're rare (one every 95–170 s at random, a little more often as insanity
climbs, so a handful a night), never the same cry until each has been heard, never over the radio or another voice, and
quiet: muffled, a little wrong, barely above the wind. It's the Echo drawing the player out, so stepping onto the
catwalk within 20 s of one counts as falling for it, like a fake on the radio. The clips are built by
`Tools/MonsterAudio/build_lure_audio.py` from the takes in `Tools/MonsterAudio/lure_takes/` (sources and licences in
its `sources.json` and the folder's `CREDITS.md`).

It runs in from the trees and gallops up all twenty flights, freezing silent on a landing three or four times on the way (2–4.5 s each, spread up the stairs; `EchoStairs.stops`), so the steps stop and the player is left wondering where it is. Its own sounds
(`SkinwalkerSounds`, clips in `Assets/Monster/Skinwalker/Audio`, made by `Tools/MonsterAudio/generate_skinwalker_audio.py`)
are a fast, uneven four-limbed gallop with claws on the treads, a deep thump of weight under every step (heaviest on the last beat of each gallop, and carrying further than the steps, so it's heard from well down the stairs), treads creaking under it (about one beat in three), a wet breath, and a hiss and a sinking growl when the light hits it.

- **Lit by the flashlight** (through the missing plank or the open trapdoor) for 1.5 s, it hisses and runs back
  down a few flights, lurks, then comes up again.
- **At a locked trapdoor** it knocks (knuckles on the wood, a real recording) for a few seconds (+5) and leaves. If the bolt lets go while it's there, it
  starts forcing.
- **At an unlocked trapdoor** it knocks and scratches at it (3 groups of knocks), then forces it open, peers up, and climbs in:
  the night is over (Caught). Standing on the trapdoor holds it shut (it gives up after about 9 s), locking the bolt
  sends it away, and the flashlight down the open hatch drives it back.

### The thing on the catwalk

From 2 AM, a player who stays out on the catwalk too long (30 s at 0 insanity, down to 10 s at 100) is hunted: it
runs to the nearest tower leg away from them, climbs it and comes over the railing (`EchoCatwalk`, started by `Echo`;
45 s before it'll do it again). It climbs hand over hand (the Climb animation), in surges of a second or two with a
moment's stillness between, and stops dead two or three times on the way up for 3–5 s, clinging to the leg and
watching the player (the Cling animation). The climb is heard from where it is, in bursts with silence between: claws
and hands slapping onto the steel, a heavy thump of its body hitting the leg under every grab, the leg booming low as it takes the weight at each surge, the frame groaning under its weight and old wood creaking at the start of a
surge, and slow low creaks while it clings still, carried up to
the catwalk and growing as it nears, so the player can tell which corner to lean over (`EchoCatwalk`, Climbing up;
`SkinwalkerSounds`, Climbing the tower). 3D sounds go through Meta XR Audio (`com.meta.xr.sdk.audio`, the project's
spatializer), so it's heard below and behind, not only left or right.

- **Still outside:** it runs round the catwalk at them: caught (YOU STAYED OUT TOO LONG).
- **Inside, door shut:** it creeps round the catwalk staring in for 20–35 s, then climbs back down.
- **Inside, door open:** it comes in (THE DOOR WAS OPEN).
- **The flashlight** on it drives it back down a leg, away from the player.

**At high insanity it comes anyway.** Once insanity reaches 75 (`Echo.siegeAt`), at any hour after the briefing, it
climbs to the catwalk even with the player shut in the cab (`EchoCatwalk`, the siege). It keeps to the stretch of
catwalk outside whichever window the player is nearest (out by the railing, `siegeStalkRadius` 4.4 m, so it never clips the glass), moving round as they move and staring in at them the
whole time, for 15 s (8 s at a full bar; `siegeStareSeconds`). Then it goes round the catwalk to the cab door (never
through a wall), throws it open, waits for it to swing wide, stands in the doorway a moment (`doorwayPause`) and steps
in, and that's the end (TOO FAR GONE). Holding the door shut doesn't help.

- **The flashlight** on it drops it out of sight under the catwalk at the corner furthest from the player; 10–15 s
  later it climbs back over the railing there (`siegeReturnSeconds`). That works once a siege
  (`siegeLightRepels`): after that the light does nothing, and back over the railing it goes straight for the door.
- **Calming down** below 62 (`Echo.siegeCalmBelow`) calls it off: it stares a while longer and leaves (or, if it was
  hiding under the catwalk, it's gone). It won't start another for 35 s after a catwalk visit (`Echo.siegeCooldown`).
- **Out on the catwalk** when it comes over the railing (siege or not), it rushes the player at 8 m/s
  (`EchoCatwalk.rushSpeed`): caught within a second or two unless the light stops it.

Once it's in the cab or has caught the player on the catwalk, it's on them in 0.4 s (`Echo.stareAtDoorSeconds`; the
trapdoor keeps its 2.5 s stare), and there's one lunge: the jumpscare, without its own bite animation first.

**Paced to the siege.** Because misses now escalate and the siege comes at 75, every insanity-driven sign is tuned
to show up on the way there: Mid insanity starts at 20 and High at 45 (`EchoPool.tierFrom`), the moon starts reddening
at 25 and is fully red at 70, hallucinations start at 40 (`Hallucinations.fromInsanity`; every 30–50 s at first, closing to 9–18 s by 80), the moon moves at 45, the
pale figure at the tree line at 25, and the fake meteor and fake distant lights from 1 AM at Mid.

### Insanity makes it worse

`Echo.Aggression` is the insanity (0 to 1, times `Echo.insanityInfluence`). At full it runs and climbs 1.4x as
fast, freezes less on landings, needs twice as much light to be driven off and goes back fewer flights, lurks for
less time, forces the trapdoor after 1 group of knocks, peers up for less time, keeps pushing against a player holding the trapdoor twice as long,
and comes up a leg after 10 s outside instead of 30 (all on `EchoStairs` and `EchoCatwalk`, the `…AtFull` fields).

## How the night ends

| Ending | When | Card |
|---|---|---|
| Dawn (won) | 6 AM: Ruth's D15 (the relief is on his way up), then three slow knocks on the trapdoor | FIRST LIGHT |
| Breakdown | Insanity reaches 100: static swells and the voices heard tonight talk at once | STATIC |
| Caught | The thing on the stairs forces the unlocked trapdoor | THE TRAPDOOR WAS OPEN |
| Caught | It comes over the railing at a player still on the catwalk | YOU STAYED OUT TOO LONG |
| Caught | It comes in off the catwalk through the open door | THE DOOR WAS OPEN |

The screen fades to black and the card shows the calls answered and missed, the fakes resisted and answered, and the
insanity. **R** on the keyboard, or a controller's trigger or A/X button, starts the night again (`NightOutcome`).

## For the insanity and Echo systems

Every call, every report, every time the fire goes out and every time the generator stalls reports one `TaskResult`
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
meter's scale: the radio as above, the fire going out +10, the
generator stalling +10, the thing knocking at the trapdoor +5, fully fogged windows +0.5 a second (+30 a minute), a
blackout +0.3 a second, and comfort -0.2 a second.

## Changing the lines

`RadioScript_v2.md` is the source of truth. Edit it, put any new recordings in `Assets/RadioCalls/AudioV2/<ID>.wav`, and run
**Tools ▸ Something Is Calling ▸ Import Radio Script**. It writes one `RadioLine` per line to `Night/Lines/<ID>.asset` and
the timeline to `Night/Night.asset`, and warns about lines with no clip.

The clips in `AudioV2` are placeholders until the real recordings arrive. Lines carried over from the first script use
their old clips. The rest are ElevenLabs takes in `Tools/RadioPlaceholders/takes_v2/` (listed in its `takes.json`), turned
into radio clips by `Tools/RadioPlaceholders/build_radio_audio_v2.py`, which also cuts the fakes XD1 to XD6 from their
source lines and makes N04. To replace a take, overwrite `takes_v2/<ID>.mp3` (and its `takes_v2/words/<ID>.json` if
fakes are cut from it), rerun the script, then import again. It needs numpy, scipy and ffmpeg.

## The sky

`SkyCycle` (`Sky/SkyCycle.cs`) follows the `NightClock` and moves the moon and sun the way the real sky does: round
the pole star, 15° an hour, for a northern latitude (44°N) in December. The moon is 49° up in the southwest at midnight,
sinks through the west and sets west-northwest at 4:48, so the last hour of the night is dark; it's only low enough to
see from the cab windows after about 2:30. The sky starts to lighten about 5, and the sun rises east-southeast at 6:12,
low and slow, angling south. After the clock stops at dawn the sky keeps going at half pace for 45 in-game minutes,
so the sun lingers on the horizon through the ending. The night is darker than the scene as authored (moonlight at 0.7
of it) and the morning is dim and grey; all of it is on the component (latitude, moon and sun declination, set and
rise times, colours).

You can see the moon and the sun: two quads (`MoonDisc`, `SunDisc`, shader `Shaders/SkyDisc`) kept 240 m out along their
lights, inside the camera's 260 m far clip, so trees pass in front of them. They ignore fog, like the anomalies. Both look
a little larger low on the horizon than high up (`horizonSwell`), and the sun's disc shows in full as soon as it clears
the trees, even while its light is still weak.

**Blood moon.** As insanity climbs from 25 to 70 the moon, and its light, turn red (`bloodMoonRange`, `bloodMoonColor`).
It eases over a few seconds, so it creeps up on the player rather than switching.

**Dawn sounds.** `DawnAmbience` follows the sky: the owl stops calling once the sky starts to lighten, the wind calms to
about half, and birds start in the trees below the tower, a few at first, then a chorus. The birds are real recordings
in `Audio/Birds` (cardinal, robin and three songbird calls; sources and licenses in `Audio/Birds/CREDITS.md`, two of
them CC BY, so keep that credit), each played from a random spot in the trees; Set Up Sky Cycle loads every clip in that
folder into `birdCalls`, so adding a recording there adds a bird. Drop a recorded dawn chorus into `chorusLoop` to layer
one under them. When the Echo hushes the forest the birds go quiet too.

**Clouds.** Every one to three minutes a cloud covers the moon for 20-40 s (`MoonClouds`): the moonlight drops to a
tenth or so and the ambient dims, so the forest goes properly dark and the flashlight matters. No meteors while it's
overcast.

**The moon going wrong** (`MoonOmens`, High insanity, 45+). While the player isn't looking, the moon jumps 45-110° to
another part of the sky, light and shadows with it, and later goes back the same way. Stare at it and it may blink once,
like an eye (+1.5 insanity).

**Meteors** (`Meteors`). Real ones from about 12:24, every few minutes: a quick streak that burns out. Once a night,
between 1 and about 3:40 AM and only at Mid insanity or above with the Echo prowling, a fake one falls: slower,
reddening, curving down into the trees 90-160 m out, where it keeps glowing for 25 s. It's a lure (`Lure.Out`, through
`Echo.Lured`, as the cries from the trees use): go out on the catwalk to look while it's up and the Echo comes up the stairs. To test, use
**Drop the fake meteor now** on the component's context menu.

## The forest at night

`ForestEvents` holds two things that make the night outside feel alive (and give the Echo more places to hide).

**Snow** (`Forest/Snowfall`). Drives the scene's existing snowfall (`SnowFollow` on "Snow") through the night: a few
flakes at midnight (a quarter of the builder's snowfall), a real storm around 3 AM (1.6 times it, about six times the
midnight snow), clearing by 5:30 (`intensityByHour`). The snow's flake limit is raised for the storm (up to `maxFlakes`,
7000) and put back after. To see it, tick **Override Time** on Snowfall and drag **Preview Hour**.

**Distant lights** (`Forest/DistantLights`). Every two or three minutes, a light far across the valley (140-235 m): a
campfire on a ridge, headlights crawling along, someone's flashlight. Real ones don't mind being watched. From 1 AM at
Mid insanity, about half are the Echo's: look straight at one for a moment and it goes out at once, and watching it costs
insanity like the Echo's other signs. The Echo's flashlight blinks toward the tower. Test with **Light one now** and
**Light one of the Echo's now** on the component's context menu. The glows ignore fog (`Shaders/DistantGlow`), like the
anomalies.

## Setup tools (Tools ▸ Something Is Calling)

- **Set Up Radio Task**: updates `Prop_Radio`, splits the desk chair's collider, creates missing materials, and rebuilds
  the scene's `RadioTask` object (reply panel, the anomalies Ruth's reports put out). Edits made inside it are replaced.
- **Set Up Stove Task**: updates `Prop_WoodStove` (door, embers, light, firebox) and `Prop_Firewood`, makes the
  `FirewoodLog` prefab, locks the cab windows shut and puts a fog overlay on every pane of cab glass (meshes in
  `Generated/WindowFog`), and rebuilds the scene's `StoveTask` object (`CabFog`).
- **Set Up Generator Task**: builds `Prefabs/Prop_Generator` (ice, starter cord, engine, power cable) and stands it in
  the catwalk's SE corner, hangs the mallet hook by the trapdoor, turns the desk lantern into an electric work lamp,
  adds the ceiling light and the railing floodlight, puts the radio's dials on the power, and rebuilds the scene's
  `GeneratorTask` object (`Blackout`).
- **Set Up Night**: imports the radio script; in the `LookoutTower` prefab, moves the firewood pile by the door and
  cuts the missing planks; and rebuilds the scene's `NightTask` object (`NightDirector`, `EchoPool`, `NightOutcome`, the
  trapdoor bolt, the stalker's path up the stairs). It also puts the battery and the visible beam on the flashlight, makes the binoculars
  usable, renders the daylight photo (`Generated/ValleyPhoto.png`) for the map board, and puts the Echo's signs and
  their spots under `RadioTask` (`EchoSightings`). The night clock no longer starts by itself: the director starts it
  after the briefing.
- **Set Up Sky Cycle**: rebuilds the scene's `SkyCycle` object (`SkyCycle`, `MoonClouds`, `MoonOmens`, `Meteors`,
  `DawnAmbience`, a `Sunlight`, and the moon and sun discs; materials `M_MoonDisc`, `M_SunDisc`, `M_MeteorStreak` and
  `M_FallenStar`), which moves the sky with the night clock (see
  **The sky**). Run it any time.
- **Set Up Forest Events**: rebuilds the scene's `ForestEvents` object (`Snowfall`, `DistantLights`; material
  `M_DistantGlow`). Run it any time.
- **Set Up VR**: puts the tool belt on the rig and gives the mallet its upright grip and the binoculars their level one (`ToolBeltSetup`); makes the microphone, the firewood log, the mallet, the starter handle and the binoculars XR Interaction Toolkit grabs,
  and the reply rows pokeable, for the scene's `Player (VR Rig)`. It also sets where the teleport arc can land
  (`VR Teleport Floors`, a `StandableTeleportArea`): the tower's floors, stairs and the forest ground, but only where
  the body fits (floor on both sides of the spot, room above it, a body's width from any wall or window). Aimed too
  close to a wall, the glass, the railing or furniture, it lands up to 40 cm away where it fits, on the same side; the
  railing tops, the window sills, the slab over the ceiling and the roof show the blocked arc. A slab under the cab
  roof (`VR Roof Blocker`) stops arcs thrown up at it.
  Run it last, and again after **Set Up Radio Task**, which rebuilds the buttons.

Run them in this order: Radio, Stove, Generator, Night, VR.

The models come from `SourceArt/build_radio.py`, `build_stove.py`, `build_generator.py` and `build_night.py` (Blender),
exported to `Models/RadioParts.fbx`, `StoveParts.fbx`, `GeneratorParts.fbx` and `NightParts.fbx`. `NightParts` holds the
night's props: the trapdoor bolt and its lamp, the reply console, keys and timer bar, the photo print, the broken plank
stubs at the gap, the four things Ruth's reports put out (a camp with a tent, a road flare with red smoke, a smoke
column, a hiker), and the Echo's signs (`Echo_*`). The skinwalker in the Echo's signs is a copy of
`Monster/Skinwalker/Skinwalker.prefab`. `SourceArt/preview_night.py` renders them for a look (`props`, `anomalies`,
`echo`). In the game they're drawn unlit (`Shaders/AnomalyUnlit`); the two smokes are see-through and soft at each puff's
edge (`Shaders/AnomalySoft`), so they read as smoke through the binoculars, not a flat cut-out.
