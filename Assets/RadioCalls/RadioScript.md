# Radio Script: Something Is Calling

Every line heard on the cab radio over the one night, 12 AM to 6 AM (about 10 minutes of real time, so roughly 100
seconds per in-game hour). Record each line as `<ID>.wav` into `Assets/RadioCalls/Audio/`.

The player is a new lookout in Tower Four on his first night. Something in the woods is listening to the radio. The
locals call it **the Echo**. (It's a skinwalker, but nobody on air ever says the word. Keep it hinted, never
confirmed.)

## How the Echo talks

- **It can only say what it has heard,** on this channel or in the woods. Every fake is cut together from lines
  heard earlier in the night. The *Pieced from* column lists where each piece comes from, so attentive players will
  recognize them.
- **It can only use what you give it.** Its fakes in the player's voice are built from the player's own replies. A
  player who stays quiet starves it.
- **It sounds obviously wrong, and equally wrong all night:** you can hear the cuts between pieces, and the rhythm
  is off. Spotting it is easy; not answering is the hard part.
- **It never drops the act.** Every call is someone else: Dale (far off, behind Walt's last call), Walt, then
  Dispatch, then Mom, then you. At dawn it stops needing pieces: it comes out of the woods as Dale.
- **It wants you outside or the trapdoor open:** onto the catwalk (**Out**), or the trapdoor unlocked (**Open**).

## Calls and replies

- **The night opens with Ruth's briefing** (the I lines) before the clock starts: what the job is, and her five
  rules. The Echo's Dispatch fakes break her first rule (they come off the hour), and Mom's break her fifth (they
  ask you to leave).
- **Dispatch (Ruth)** calls on the hour and opens with "Tower Four, Dispatch." She only calls off the hour to answer
  something or to patch a call through. **Walt** is on a handheld and calls whenever.
- After a call, **up to three replies** appear for about **10 seconds**. The player character says the one you pick.
  Picking nothing counts as staying silent.
- **When you answer a fake, the Echo plays your reply straight back at you,** cut up, in your own voice. That's the
  caught-you moment, and it needs no extra recordings.

## The insanity meter

| What you do | Meter |
|---|---|
| Answer a fake | Up (and the Echo now has your words) |
| Let a fake play out without answering | Down a little |
| Answer a real call | Down |
| Miss a real call (no reply in 10 seconds) | Up, and Ruth's missed-call line plays |
| Stay near the stove or a light | Slowly down (game system, not radio) |

Higher insanity makes the Echo more aggressive and draws more fakes from the pool (see The Echo's pool). At high
insanity the radio also starts playing things that aren't there (see Radio hallucinations).

## Expressions

Lines are written for **ElevenLabs Eleven v3 or v4** (the placeholders use v4). Words in square brackets are audio tags (`[tired]`,
`[whispers]`, `[sighs]`): the model performs them and doesn't read them out. `...` is a pause. Tags only shape the
performance. The radio sound (mic click, hiss, squelch) is added afterwards, not by tags. For any other voice model,
strip the bracketed tags first.

Two things the samples taught us: don't give Ruth `[tired]` (with her voice it turns into a breathy creak that
sounds like a different person), and keep `[softly]`/`[quietly]` off radio lines that matter (they come out about
10 dB quieter and half-whispered, and vanish under the radio sound). Walt's `[whispers]` in W04 is the exception: it's
meant to be hard to hear.

## Cast

| Voice | Who | Direction |
|---|---|---|
| **Dispatch (Ruth)** | Night dispatcher at the ranger station | Calm, dry, tired. Twenty-two years on the desk. Calls the player "Four". Thinks the legend is old stories, and gets rattled for the first time at 4 AM. Tells him her name at 5 AM. |
| **Walt Haskins** | Old local search volunteer, seventies, on a handheld | Gravelly, slow, out of breath in the snow. Calls the player "kid", protocol or not. His brother was the Tower Two lookout who vanished in 1987. |
| **Mom** | The player's mother, on a phone patch | Worried, loving, a little embarrassing. Calls him "Sprout". |
| **You** | The player: a young man on his first night as a lookout | Quiet and earnest. Polite on the radio, still learning how it works. Swears when he's scared. |
| **Dale Pruitt** | The overdue hunter, fifties, local | Southern accent, a slow easy drawl. Friendly and a little loud. The Echo heard him hollering in the woods early in the night, so his voice turns up behind Walt's last call and in the pool. At dawn SAR finds him, and he isn't quite himself. |
| **The Echo** | No voice of its own | Only the pieces it has stolen. Fakes are cut from the other actors' recordings, so it needs no actor of its own. At dawn it talks through Dale (H02), so Dale's actor plays that one. |

---

## The night

`Real` lines are genuine, `Reply` lines are the player's choices, and `Fake` lines are the Echo. A `Source` line is
recorded but never played whole: it's something the Echo overheard, and only its pieces are heard. Times are in-game.
Task calls play when the problem first comes up, or at the listed time at the latest. Fakes in these tables are the
fixed story beats. More come from the pool depending on insanity.

### Before midnight: Shift start

Ruth's briefing plays before the clock starts, so it doesn't count against the 10-minute night. It also teaches the
reply choices: the night only starts once the player has answered.

| ID | Time | Voice | Type | Line | Notes |
|---|---|---|---|---|---|
| I01 | 23:57 | Dispatch | Real | [clears throat] Tower Four, Dispatch. [dry] Evening, and welcome to the Cold Creek district. Here's the job. You're the night lookout. There are six towers on this ridge, and yours is the only one staffed this time of year. You watch for smoke, you keep that tower running, and you stay put till your relief comes up at first light. I'm on the desk at the ranger station all night. How copy? | The job. |
| I02 | after I01 | You | Reply | [nervous] Dispatch, Tower Four. Copy. | |
| I03 | after I01 | You | Reply | Copy. Watch for smoke, stay put till first light. | |
| I04 | 23:58 | Dispatch | Real | [dry] Good. Now the rules, and they're short. One: I call on the hour, every hour. Two: I always open with your sign, then mine. "Tower Four, Dispatch." And on this channel, you're Four. Not your name, not "kid." Just Four. That's protocol. Three: when I call, you answer. If you don't, I log it, and then I worry. Four, and I mean the rule, not you: anybody else on this channel, you don't talk to them. We get scanner nuts, drunks, kids with walkie-talkies. You don't answer. You talk to me. ... [firm] And five: that trapdoor stays locked, and you don't leave the tower before sunup. No matter who asks. Copy? | The rules. |
| I05 | after I04 | You | Reply | Copy. On the hour, answer you, nobody else. | |
| I06 | after I04 | You | Reply | [hesitant] Copy. ... Who else would be on here? | Plays I07. |
| I07 | after I06 | Dispatch | Real | [dry] You'd be surprised. ... Clock's about to start. Stand by. | Only if the player asks. |

### 12 AM: First night

| ID | Time | Voice | Type | Line | Notes |
|---|---|---|---|---|---|
| D01 | 00:00 | Dispatch | Real | [dry] Tower Four, Dispatch. That's midnight. First thing they don't tell you: keep the stove fed. Wood's by the door. Let it die and your windows fog over, and you're blind up there. How copy? | Task: the stove. |
| P01 | after D01 | You | Reply | [nervous] Dispatch, Tower Four. Copy. | |
| P02 | after D01 | You | Reply | [clears throat] Copy. Stove's lit. | |
| D02 | 00:01 | Dispatch | Real | Copy. Heads up, Dale Pruitt's overdue from a hunt past the creek. Walt Haskins is out looking, you'll hear him on here. [dry] He's old, and he talks a lot. Dispatch clear. | |
| W01 | 00:20 | Walt | Real | [out of breath] Dispatch, Haskins. Past the creek, no sign of Dale. Snow's coming in sideways. ... [warmly] That the new kid up in Four? Evening, kid. If I find him, I'll walk him to the bottom of your stairs. You're closer than the road. | |
| P03 | after W01 | You | Reply | Evening. I'll keep an eye out for him. | |
| P04 | after W01 | You | Reply | Copy. Be careful out there. | |
| H01 | 00:30 | Dale | Source | [shouting] Hello? ... Anybody out there? ... [shouting] It's Dale! Dale Pruitt! ... [in pain] I'm hurt! I'm over here! ... [shouting] Walt? Walt, that you? | Never played. Dale hollering in the woods when he hears Walt; the wind takes it before Walt does, but the Echo hears every word. Every fake in Dale's voice is cut from this. Record it outdoors or far from the mic. |

### 1 AM: People

| ID | Time | Voice | Type | Line | Notes |
|---|---|---|---|---|---|
| D03 | 01:00 | Dispatch | Real | Tower Four, Dispatch. Your generator ices up on nights like this. If it quits, the trapdoor lock goes with it, and the trapdoor unlocks. Hammer's by the hatch. Knock the ice off. Copy? | Task: the generator. |
| P05 | after D03 | You | Reply | Copy. I'll keep the ice off it. | |
| P06 | after D03 | You | Reply | Copy. Trapdoor's locked. | |
| D04 | 01:10 | Dispatch | Real | [sighs] Four, Dispatch. Got a phone patch for you. Your mother. [dry] Make it quick, this isn't a phone booth. | |
| F01 | 01:10 | Mom | Real | [worried] Sprout? It's Mom. [nervous laugh] I know, I know, you said don't call, but the lady said it was fine. Are you warm up there? ... [softly] You're all alone up there. I hate that. Come home if it's too much, okay? Door's always open. Call me in the morning. [warmly] Love you, Sprout. | Her only real call. |
| P07 | after F01 | You | Reply | [embarrassed] Mom, I'm fine. I'm okay. I promise. | |
| P08 | after F01 | You | Reply | [softly] Love you too, Mom. I'll call in the morning. | |
| W02 | 01:40 | Walt | Real | [serious] Kid, it's Haskins. Listen to me. Anything calls you tonight and it sounds wrong, you don't answer. Don't even key up. The Echo can only use what you give it. ... [quietly] And lock your trapdoor. My brother didn't. | The warning. |
| P09 | after W02 | You | Reply | [hesitant] What happened to your brother? | Plays W03. |
| P10 | after W02 | You | Reply | Copy. Thanks, Walt. | |
| W03 | after P09 | Walt | Real | [heavy sigh] Tower Two, across the valley. Nineteen eighty-seven. ... [sadly] He answered. | Only if the player asks. |
| D05 | 01:42 | Dispatch | Real | [annoyed] Walt, keep your ghost stories off my channel. ... [dry] Old stories, Four. Ignore him. | |

### 2 AM: Walt goes to look

| ID | Time | Voice | Type | Line | Notes |
|---|---|---|---|---|---|
| D06 | 02:00 | Dispatch | Real | Tower Four, Dispatch. East side of your catwalk's missing a plank. You can see the top of your stairs through the gap. Go out on the catwalk and take a look now and then. [firm] Anything on those stairs, you get inside and lock that trapdoor. Copy? | Task: the stairs. |
| P11 | after D06 | You | Reply | Copy. Going out on the catwalk. | |
| P12 | after D06 | You | Reply | Copy. I'll check the stairs. | |
| W04 | 02:20 | Walt | Real | [whispers] Dispatch, Haskins. ... Someone's calling my name out here. ... [shocked] Christ. That's Dale. That's Dale's voice. [determined] I'm going to check it out. | Walt's last call. XH1 plays under it. |
| XH1 | 02:20 | Dale | Fake | Walt? / I'm over here / Walt, that you? | Pieced from H01 / H01 / H01. Mixed faint and far off under W04, in the gaps between Walt's words, as if his mic is picking it up. Part of W04, not a call of its own: no replies, no insanity change. |
| P13 | after W04 | You | Reply | [urgent] Walt, wait. Isn't that what you warned me about? | |
| P14 | after W04 | You | Reply | [scared] Walt? Walt, don't go. | |
| D07 | 02:21 | Dispatch | Real | Walt? Walt, Dispatch. ... [worried] Walt, come back. | No answer, ever. |
| XW1 | 02:40 | Walt | Fake | Kid / Dale / the bottom of your stairs / Don't / lock your trapdoor. | Pieced from W01 / W04 / W01 / W02 / W02. Wants: Open. The first fake on the channel. |

### 3 AM: Dispatch's voice

| ID | Time | Voice | Type | Line | Notes |
|---|---|---|---|---|---|
| D08 | 03:00 | Dispatch | Real | [serious] Tower Four, Dispatch. Still nothing from Walt. ... That photo on your wall is the valley in daylight. Take the binoculars and sweep all four sides. Anything that isn't in the photo, a downed tree, tracks, you tell me which side. Copy? | Task: the binocular sweep. |
| P15 | after D08 | You | Reply | Copy. Sweeping now. | |
| P16 | after D08 | You | Reply | Copy. I'll call it in if I see anything. | |
| XD1 | 03:20 | Dispatch | Fake | Tower Four, Dispatch / Go out on the catwalk / East side / take a look. | Pieced from D01 / D06 / D06 / D06. Wants: Out. Off the hour. |

### 4 AM: Mom's voice

| ID | Time | Voice | Type | Line | Notes |
|---|---|---|---|---|---|
| D09 | 04:00 | Dispatch | Real | Tower Four, Dispatch. Your flashlight's on the charger by the radio. It only charges while the generator runs. Anything on those stairs, you put the light on it. ... [shaken] Shit. Four, I keep hearing my own voice on this channel. That's not me. I call on the hour. [firm] Only on the hour. | Task: the flashlight. Ruth rattled for the first time. |
| P17 | after D09 | You | Reply | [quietly] Copy. I've heard it too. | |
| P18 | after D09 | You | Reply | Copy. Only on the hour. | |
| XM1 | 04:20 | Mom | Fake | Sprout? / It's Mom / Come home / Door's always open. | Pieced from F01. Wants: Open. |

### 5 AM: Your voice

| ID | Time | Voice | Type | Line | Notes |
|---|---|---|---|---|---|
| D10 | 05:00 | Dispatch | Real | [dry] Tower Four, Dispatch. One more hour, Four. ... [warmly] And listen. I know it's not protocol. My name's Ruth. Twenty-two years on this desk, and nobody up there ever asks. You should know who you're talking to. Dispatch clear. | |
| P19 | after D10 | You | Reply | [softly] Thanks, Ruth. | |
| P20 | after D10 | You | Reply | Copy, Ruth. One more hour. | |
| XY1 | 05:15 | You | Fake | Dispatch, Tower Four / Going out on the catwalk / I'm fine / I promise. | Pieced from P01 / P11 / P07 / P07, so only the pieces the player actually said. Talks to Ruth, not you. Skipped if the player never said any of them. |
| D11 | after XY1 | Dispatch | Real | [confused] Four? ... [worried] That didn't sound like you. Talk to me. | |
| P21 | after D11 | You | Reply | [panicked] Ruth, that wasn't me. I'm still in the cab. | |
| P22 | after D11 | You | Reply | [shaky breath] That wasn't me. Fuck. That wasn't me. | |

### 6 AM: Dawn

| ID | Time | Voice | Type | Line | Notes |
|---|---|---|---|---|---|
| D12 | 06:00 | Dispatch | Real | [relieved] Tower Four, Dispatch. Sun's up, Four. You made it. ... SAR found Dale Pruitt at first light. Alive, sitting up in a deer stand past the creek. [puzzled] No coat, no gloves, not a scratch on him. ... [sadly] Still nothing on Walt. ... [warmly] They're walking Dale up to you to get warm. He's on their handheld, asking for you. Go ahead, Dale. | Sunup: her rule five no longer covers him. |
| H02 | 06:01 | Dale | Ending | [warmly] Tower Four, Dispatch. ... It's Dale. ... [chuckles] Evening, kid. Are you warm up there? ... You're closer than the road. ... [warmly] I'll walk him to the bottom of your stairs. | Dale's own voice, smooth, no cuts. Play it warm and friendly, not creepy. The tell is the words: every phrase is borrowed from tonight (D01 / H01 / W01 / F01 / W01 / W01). He calls himself Dispatch, says "Evening" at sunrise, and "him" is nobody. Then three slow knocks on the trapdoor, and the night ends. |

---

## The Echo's pool

Extra fakes the game draws from between real calls, never over one. It only picks from voices it has already used
in a story beat (*From*), from its current insanity tier or lower, and only lines whose pieces have actually been
heard. In the player's voice, that means replies the player chose. Dale's pieces come from H01, which the Echo heard
in the woods.

| Insanity | Pool fakes per hour |
|---|---|
| Low | about 1 |
| Mid | about 2 |
| High | about 3, plus radio hallucinations |

| ID | Voice | Insanity | From | Line | Pieced from | Wants |
|---|---|---|---|---|---|---|
| XW2 | Walt | Low | 02:40 | Evening, kid / Evening, kid / I'm going to check it out. | W01 / W01 / W04 | Out |
| XW3 | Walt | Mid | 02:40 | Kid / Someone's calling / your / name / the bottom of your stairs. | W01 / W04 / W01 / W04 / W01 | Out |
| XW4 | Walt | High | 02:40 | Don't / lock your trapdoor / Don't / lock your trapdoor / My brother didn't. | W02 / W02 / W02 / W02 / W02 | Open |
| XH2 | Dale | Mid | 02:20 | Hello? / I'm hurt / I'm over here / Anybody out there? | H01 / H01 / H01 / H01 | Out |
| XH3 | Dale | High | 02:20 | It's Dale / Dale Pruitt / I'm over here / I'm over here. | H01 / H01 / H01 / H01 | Out |
| XD2 | Dispatch | Low | 03:20 | Tower Four / Old stories, Four / Go out on the catwalk. | D01 / D05 / D06 | Out |
| XD3 | Dispatch | Mid | 03:20 | Tower Four, Dispatch / Walt / the top of your stairs / the trapdoor unlocks. | D01 / D02 / D06 / D03 | Open |
| XD4 | Dispatch | High | 03:20 | Four / Four / Make it quick / Go out on the catwalk. | D05 / D05 / D04 / D06 | Out |
| XM2 | Mom | Low | 04:20 | Are you warm up there? / Come home / Sprout. | F01 / F01 / F01 | Out |
| XM3 | Mom | Mid | 04:20 | You're all alone up there / I hate that / Come home. | F01 / F01 / F01 | Out |
| XM4 | Mom | High | 04:20 | Sprout / Sprout / Sprout / Door's always open. | F01 / F01 / F01 / F01 | Open |
| XY2 | You | Low | 05:15 | Tower Four / Trapdoor's locked / I'm okay / Who is this? | P01 / P06 / P07 / P30 | Open |
| XY3 | You | High | 05:15 | Mom? / Mom, I'm fine / Going out on the catwalk. | P33 / P07 / P11 | Out |

## Replies to a fake

Offered whenever a fake plays. Every one of them raises insanity and hands the Echo your voice. Staying silent is
always the safe choice.

| ID | Offered for | Line |
|---|---|---|
| P30 | Any fake | [nervous] Who is this? |
| P31 | Any fake | Say again? |
| P32 | Walt | [hopeful] Walt? Is that you? |
| P33 | Mom | [voice breaking] Mom? |
| P34 | Dispatch | [uncertain] Dispatch? Is that you? |
| P35 | You | [whispers] That's not me. |
| P36 | Dale | [uncertain] Dale? Is that you? |

## Missed-call lines

Real Ruth, when the player doesn't answer an hourly call within about 10 seconds.

| ID | Line |
|---|---|
| M01 | [dry] Four, Dispatch. Radio check. |
| M02 | [annoyed] Four, pick up the damn radio. |

## Radio hallucinations

High insanity only. These aren't the Echo, just the player losing it, so they have no *Wants*. Answering one still
counts as answering a fake.

| ID | What plays |
|---|---|
| N01 | A mic click, then an open channel for a few seconds. Nobody there. |
| N02 | Murmuring under the static, like people talking far away. No words you can make out. |
| N03 | The player's last reply, played back clean, with no radio sound at all. |
| N04 | Mom's "Sprout?" from F01, once, very quietly. |

---

## Production notes

- **What to record:** Ruth (I01, I04, I07, D01 to D12, M01, M02), Walt (W01 to W04), Mom (F01), Dale (H01, H02),
  and the player (I02, I03, I05, I06, P01 to P22, P30 to P36). That's 57 recordings. The Echo needs none: its lines
  are cut from these, except H02, which Dale's actor performs whole.
- **Dale:** H01 is shouted outdoors, far off. XH1 goes under W04 quiet and distant, with no radio filter of its own,
  since it's only what Walt's mic picks up. H02 is a normal clean transmission (click, hiss, squelch), then three
  slow knocks on the trapdoor, from inside the cab.
- **Real calls:** radio filter (roughly 250 to 3,400 Hz, a little distortion), a mic click at the start, a low steady
  hiss, and a squelch burst when they let go of the button. The hiss must never cover a word: level the voice first
  so whispers and trailing-off lines sit as high as the rest. Player replies are recorded clean (he's in the cab) and go out
  through the radio filter only when the Echo uses them.
- **Building a fake:** cut each piece from its source recording, in the order shown. Don't smooth the joins. Each
  piece keeps its own level, room tone and hiss, with 150 to 400 ms of dead air between pieces. Play the pieces in a
  flat, even rhythm and stretch a vowel now and then. No squelch tail at the end: the channel just cuts.
- **Caught-you:** after the player answers a fake, play their reply back cut into two or three pieces, in the
  Echo's rhythm.
- **N02** can be built by layering a few cast lines reversed and low-passed under the hiss.
- **Light is a trade-off on purpose:** the stove and lantern keep insanity down and the windows clear, but light is
  what draws the Echo in.

## Placeholder audio

`Audio/` has a clip for every line in this script: the 57 recordings, the 18 fakes, and hallucinations N01, N02 and N04
(N03 is the player's own reply, replayed at runtime). The voices are ElevenLabs takes (Eleven v4, one take per line,
text exactly as written here, tags included):

| Voice | ElevenLabs voice |
|---|---|
| Dispatch (Ruth) | Eryn |
| Walt | Jessie |
| Mom | Carol |
| Dale | Nav |
| You | Jerry B. |

The takes live in `Tools/RadioPlaceholders/takes/` (`takes.json` has each voice id and generation id).
`Tools/RadioPlaceholders/build_radio_audio.py` turns them into `Audio/`. It adds the radio sound to real calls and keeps
player lines dry. It cuts the fakes from their *Pieced from* sources at the word times in `takes/words/`, each cut moved
onto the nearest silence.
`W04.wav` already has XH1 in it: Walt's pauses are stretched so Dale is heard far off between his words. `XH1.wav` is
Dale's layer on its own, in case the game wants to mix it itself. To change a line, regenerate it on the same voice,
replace `takes/<ID>.mp3` (and `takes/words/<ID>.json` if fakes are cut from it), and rerun the build.
