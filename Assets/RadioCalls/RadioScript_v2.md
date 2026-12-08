# Radio Script v2 (streamlined): Something Is Calling

Every line heard on the cab radio over the one night, 12 AM to 6 AM (about 10 minutes of real time, so roughly 100
seconds per in-game hour). Record each line as `<ID>.wav` into `Assets/RadioCalls/Audio/`.

The player is a new lookout in Tower Four on his first night. Something in the woods is listening to the radio. The
locals call it **the Echo**. (It's a skinwalker, but nobody on air ever says the word. Keep it hinted, never
confirmed.)

## What changed from v1

- **One briefing, up front.** Ruth's first call (I01, I04, I08) now explains the whole job before the clock starts:
  keep the stove fed, keep the ice off the generator, put the flashlight on anything on the stairs, and answer her
  reports. The hourly "here's a new task" calls are gone.
- **The flashlight is for animals.** Ruth says mountain lions and the odd bear come up the stairs on cold nights. She
  doesn't believe in the Echo, so she never says what it's really for.
- **The night is built on reports.** Every hour Ruth passes on something someone called in, names a side of the
  tower, and asks the player to look through the binoculars and tell her what he sees. The player acknowledges, looks,
  then picks a report line (S01 to S05).
- **The Echo fakes reports too.** Most of its fakes now sound like Ruth asking the player to look somewhere, and they
  give themselves away in the same ways as before: off the hour, wrong names, wrong call signs, broken rhythm. See
  *How to tell a fake*.
- **A smaller cast.** Only Ruth is heard all night. Walt calls once, at 12:20, to warn the player about the Echo,
  and is never heard again. Mom and Dale are gone (Ruth still mentions Dale, the overdue hunter Walt is out looking
  for). The only other voice is the Echo's last fake at 5:15: the player's own voice, taunting him.
- **The player still answers on the radio,** in his own recorded voice: replies, "copy, looking now", and his reports.
- **Dawn is Ruth's.** Her sunup call (D15) says the relief is on his way up and will knock. Then three knocks, and the
  night ends.
- Line IDs have been renumbered since v1, and a few were dropped (there is no D05).

## How the Echo talks

- **It starts with what it has heard** on this channel. The story fakes and XD3 to XD6 are cut together from Ruth's
  lines heard earlier in the night. The *Pieced from* column lists where each piece comes from, so attentive players
  will recognize them. Later pool fakes (XD7 to XD10) are its own words in Ruth's voice, and sound even less like her.
- **It can only use what you give it.** Answer a fake and it plays your reply straight back at you, cut up.
- **It sounds obviously wrong, and equally wrong all night:** you can hear the cuts between pieces, and the rhythm
  is off. Spotting it is easy; not answering is the hard part.
- **It never drops the act until the end.** All night it's Ruth. At 5:15 it stops needing pieces and talks to the
  player in his own voice, smooth and whole (XY1).
- **It wants you outside or the trapdoor open:** onto the catwalk (**Out**), or the trapdoor unlocked (**Open**). Its
  fake reports always ask the player to look from somewhere he shouldn't go, or at the stairs instead of the valley.

## How to tell a fake

Every fake breaks at least one of these. Each fake's *Notes* say which.

| Tell | What it sounds like | Why |
|---|---|---|
| **Off the hour** | Ruth calling at 2:40 or 4:20 | Ruth holds every report and calls on the hour. She says so in I08 and again at 4 AM (D12). |
| **Wrong call sign** | "Dispatch, Tower Four" (backwards), "Tower Four" with no "Dispatch", "Tower Six" | Ruth always opens with the player's sign, then hers: "Tower Four, Dispatch." |
| **Wrong name** | Ruth calling him "kid" | On this channel he's Four to Ruth. She says so in I08. |
| **Wrong place to look** | "Go out on the catwalk", "the top of your stairs" | Real reports are about the valley, seen from the cab. Ruth never sends him outside on a report. |
| **Doesn't add up** | "A fire north of you. Look west." | The pieces are from different calls, so the details don't match. |
| **Broken speech** | Cuts mid-breath, level and room tone jumping between words, a word said twice, no squelch at the end | It's stitched, not spoken. See *Building a fake*. |
| **A voice that shouldn't be there** | The player's own voice | The player is in the cab, not on the radio. |

## Calls and replies

- **The night opens with Ruth's briefing** (I01, I04, I08) before the clock starts.
- **Dispatch (Ruth)** calls on the hour and opens with "Tower Four, Dispatch." She only speaks off the hour to answer
  something the player just said, or to call Walt. **Walt** is on a handheld, and calls once.
- After a call, **up to three replies** appear for about **10 seconds**. The player character says the one you pick.
  Picking nothing counts as staying silent.
- **Reports come in two steps.** After a report call, the player has 10 seconds to acknowledge (A01 or A02). Then he
  looks, and the report lines (S01 to S05) stay up until he picks one: the right one, plus two others. Ruth answers
  with R01 or R02 if he's right, or R03 if he isn't, and the report lines come back. No report by the next half hour,
  and she chases him with M03.
- **When you answer a fake, the Echo plays your reply straight back at you,** cut up, in your own voice. That's the
  caught-you moment, and it needs no extra recordings.

## The insanity meter

| What you do | Meter |
|---|---|
| Answer a fake | Up (and the Echo now has your words) |
| Let a fake play out without answering | Down a little |
| Answer a real call | Down |
| Report the right thing | Down |
| Report the wrong thing | Up a little, and Ruth asks again (R03) |
| Miss a real call (no reply in 10 seconds) | Up, and Ruth's missed-call line plays |
| Stay near the stove or a light | Slowly down (game system, not radio) |

Higher insanity makes the Echo more aggressive and draws more fakes from the pool (see The Echo's pool). At high
insanity the radio also starts playing things that aren't there (see Radio hallucinations).

## Expressions

Lines are written for **ElevenLabs Eleven v3 or v4** (the placeholders use v4). Words in square brackets are audio
tags (`[dry]`, `[whispers]`, `[sighs]`): the model performs them and doesn't read them out. `...` is a pause. Tags
only shape the performance. The radio sound (mic click, hiss, squelch) is added afterwards, not by tags. For any other
voice model, strip the bracketed tags first.

Two things the samples taught us: don't give Ruth `[tired]` (with her voice it turns into a breathy creak that
sounds like a different person), and keep `[softly]`/`[quietly]` off radio lines that matter (they come out about
10 dB quieter and half-whispered, and vanish under the radio sound).

**The fakes are cut from exact words.** Phrases in *Pieced from* must be read exactly as written in their source line
(for example Ruth's "not 'kid'" in I08, "Six towers" in I01, "Go out on the catwalk now and then and take a look" in
I04). Rewording a real line can break a fake: check the fakes before changing one.

## Cast

| Voice | Who | Direction |
|---|---|---|
| **Dispatch (Ruth)** | Night dispatcher at the ranger station | Calm, dry, tired. Twenty-two years on the desk. Calls the player "Four". Thinks the legend is old stories and the stairs are an animal problem. Gets rattled for the first time at 4 AM. Tells him her name at 5 AM. |
| **Walt Haskins** | Old local search volunteer, seventies, on a handheld | Gravelly, slow, serious. Calls the player "kid", protocol or not. His brother was the Tower Two lookout who vanished in 1987. One call only (W01). |
| **You** | The player: a young man on his first night as a lookout | Quiet and earnest. Polite on the radio, still learning how it works. Swears when he's scared. Also performs the Echo's last fake (XY1) in his own voice: calm, warm, unhurried, and wrong. |
| **The Echo** | No voice of its own | Only the pieces it has stolen. Its fakes are cut from Ruth's recordings, so it needs no actor, except XY1, which the player's actor performs whole. |

---

## The night

`Real` lines are genuine, `Reply` lines are the player's choices, `Report` lines are Ruth asking him to look, and
`Fake` lines are the Echo. Times are in-game. Fakes in these tables are the fixed story beats. More come from the
pool depending on insanity.

### Before midnight: The briefing

One call from Ruth in three parts. The player answers after each.

| ID | Time | Voice | Type | Line | Notes |
|---|---|---|---|---|---|
| I01 | 23:56 | Dispatch | Real | [clears throat] Tower Four, Dispatch. [dry] Evening, and welcome to the Cold Creek district. You're the night lookout. Six towers on this ridge, and yours is the only one staffed this time of year. You stay put till your relief comes up at first light. Three things keep that tower running. One: keep the stove fed. Wood's by the door. Let it die and your windows fog over, and you're blind up there. Two: your generator ices up on nights like this. Hammer's on the wall by the generator. Knock the ice off. If it quits, the trapdoor lock goes with it, and the trapdoor unlocks. How copy? | The stove and the generator. |
| I02 | after I01 | You | Reply | [nervous] Dispatch, Tower Four. Copy. | |
| I03 | after I01 | You | Reply | Copy. Stove's lit, trapdoor's locked. | |
| I04 | 23:57 | Dispatch | Real | [dry] Three: animals. Mountain lions and the odd bear come up those stairs on cold nights, looking for somewhere warm. East side of your catwalk's missing a plank. You can see the top of your stairs through the gap. Go out on the catwalk now and then and take a look. Anything on those stairs, you put your flashlight on it. They hate the light. They'll run. Flashlight's on the charger by the radio. It only charges while the generator runs. Copy? | The flashlight. Ruth means animals. |
| I05 | after I04 | You | Reply | Copy. I'll go out on the catwalk and check the stairs. | |
| I06 | after I04 | You | Reply | [hesitant] Copy. ... Bears? | Plays I07. |
| I07 | after I06 | Dispatch | Real | [dry] Bears. Keep your trapdoor locked and they're not your problem. | Only if the player asks. |
| I08 | 23:58 | Dispatch | Real | [dry] Last thing, and it's most of the job. Folks call in reports all night. Smoke, lights, somebody where they shouldn't be. I hold them, and on the hour I call you, I tell you which side, and you take the binoculars, look, and tell me what you see. That photo on your wall is the valley in daylight. Anything that isn't in the photo, you tell me. ... [firm] And the rules. They're short. I call on the hour, every hour. I always open with your sign, then mine. "Tower Four, Dispatch." On this channel you're Four. Not your name, not "kid." Just Four. When I call, you answer, even if it's just "stand by." Anybody else on this channel, you don't talk to them. And that trapdoor stays locked, and you don't leave the tower before sunup. No matter who asks. Copy? | Reports and the rules. |
| I09 | after I08 | You | Reply | Copy. On the hour, look, and tell you what I see. | |
| I10 | after I08 | You | Reply | [hesitant] Copy. ... Who else would be on here? | Plays I11. |
| I11 | after I10 | Dispatch | Real | [dry] You'd be surprised. ... Clock's about to start. Stand by. | Only if the player asks. |

### 12 AM: Smoke, east

| ID | Time | Voice | Type | Line | Notes |
|---|---|---|---|---|---|
| D01 | 00:00 | Dispatch | Report | Tower Four, Dispatch. That's midnight. First report of the night. Trucker on the county road says he saw smoke east of you. Take the binoculars, look east, and tell me what you see. | Look: East. Answer: S01 (smoke). |
| D02 | after the report | Dispatch | Real | Heads up, Dale Pruitt's overdue from a hunt past the creek. Walt Haskins is out looking. You'll hear him on here. Walt's one of ours, you can talk to Walt. [dry] He's old, and he means well. Dispatch clear. | After R01. |
| W01 | 00:20 | Walt | Real | [serious] Kid, it's Haskins. Listen to me. Anything calls you tonight and it sounds wrong, you don't answer. Don't even key up. The Echo can only use what you give it. ... [quietly] And lock your trapdoor. My brother didn't. | Walt's only call: the warning. |
| P01 | after W01 | You | Reply | Copy. Thanks, Walt. | |
| P02 | after W01 | You | Reply | Copy. Be careful out there. | |
| D06 | 00:22 | Dispatch | Real | [annoyed] Walt, keep your ghost stories off my channel. ... [dry] Old stories, Four. Ignore him. | |

### 1 AM: A fire, north

| ID | Time | Voice | Type | Line | Notes |
|---|---|---|---|---|---|
| D03 | 01:00 | Dispatch | Report | Tower Four, Dispatch. Got a report of a fire north of you, past the creek. Could be Dale, keeping warm. Look north and tell me what you see. | Look: North. Answer: S02 (campfire). |
| D04 | after the report | Dispatch | Real | [hopeful] Copy, a campfire. I'll pass it to Walt. | Plays instead of R01. |

### 2 AM: A flare, south

| ID | Time | Voice | Type | Line | Notes |
|---|---|---|---|---|---|
| D07 | 02:00 | Dispatch | Report | Tower Four, Dispatch. Walt's late checking in. He carries flares, and he lights one when he wants us to know where he is. Look south and tell me what you see. | Look: South. Answer: S03 (flare). |
| D08 | after the report | Dispatch | Real | Copy, a flare. That's Walt. Good. | Plays instead of R01. |
| D09 | 02:20 | Dispatch | Real | [worried] Walt, Dispatch. You've gone quiet. ... Walt? ... Walt, come back. | No answer, ever. Walt is gone. |
| XD1 | 02:40 | Dispatch | Fake | Tower Four, Dispatch / Got a report / east of you / Go out on the catwalk / and take a look / and tell me what you see. | Pieced from D01 / D03 / D01 / I04 / I04 / D01. Wants: Out. Look: East. The first fake on the channel. Tells: off the hour; sends him outside. |

### 3 AM: Someone, west

| ID | Time | Voice | Type | Line | Notes |
|---|---|---|---|---|---|
| D10 | 03:00 | Dispatch | Report | [serious] Tower Four, Dispatch. Still nothing from Walt. Hunter on the west road says somebody's standing at the tree line west of you. Not moving. Look west and tell me what you see. | Look: West. Answer: S04 (someone). |
| D11 | after the report | Dispatch | Real | [uneasy] Copy. ... Could be Walt. Could be Dale. I'll send someone at first light. Keep your trapdoor locked. | Plays instead of R01. |

### 4 AM: Ruth hears herself

| ID | Time | Voice | Type | Line | Notes |
|---|---|---|---|---|---|
| D12 | 04:00 | Dispatch | Report | Tower Four, Dispatch. ... [shaken] Shit. Four, I keep hearing my own voice on this channel. That's not me. I call on the hour. [firm] Only on the hour. ... Look north again. That fire still going? Tell me what you see. | Ruth rattled for the first time. Look: North. Answer: S05 (nothing): the campfire is out. |
| XD2 | 04:20 | Dispatch | Fake | Kid / Dispatch / Tower Four / Got a report / the top of your stairs / Look / and tell me what you see. | Pieced from I08 / D01 / D01 / D03 / I04 / D12 / D01. Wants: Out. Look: Stairs. Tells: off the hour; Ruth calling him "kid"; call signs backwards; a report about the stairs, not the valley. |

### 5 AM: Your voice

| ID | Time | Voice | Type | Line | Notes |
|---|---|---|---|---|---|
| D13 | 05:00 | Dispatch | Real | [dry] Tower Four, Dispatch. One more hour, Four. ... [warmly] And listen. I know it's not protocol. My name's Ruth. Twenty-two years on this desk, and nobody up there ever asks. You should know who you're talking to. Dispatch clear. | No report this hour. |
| P03 | after D13 | You | Reply | [softly] Thanks, Ruth. | |
| P04 | after D13 | You | Reply | Copy, Ruth. One more hour. | |
| XY1 | 05:15 | You | Fake | [calm] Dispatch, Tower Four. ... Copy. Looking now. ... Nothing out there. Just trees. ... [chuckles] That's you, isn't it? That's how you sound. ... I've got all of it now, Four. ... I'll go out on the catwalk. I'll check the stairs. ... [warmly] Come and see. | The Echo's last fake, and the only one it doesn't cut together: the player's actor performs it whole, smooth and unhurried, almost friendly. Every phrase until "That's you" is one the player can say tonight. Wants: Out. |
| D14 | after XY1 | Dispatch | Real | [confused] Four? ... [worried] That didn't sound like you. Talk to me. | |
| P05 | after D14 | You | Reply | [panicked] Ruth, that wasn't me. I'm still in the cab. | |
| P06 | after D14 | You | Reply | [shaky breath] That wasn't me. Fuck. That wasn't me. | |

### 6 AM: Dawn

| ID | Time | Voice | Type | Line | Notes |
|---|---|---|---|---|---|
| D15 | 06:00 | Dispatch | Ending | [relieved] Tower Four, Dispatch. Sun's up, Four. You made it. ... [sadly] Still nothing on Walt. Or Dale. ... [warmly] Your relief's on his way up the stairs now. He'll knock. Open up for him, and get some sleep. Dispatch clear. | Then three slow knocks on the trapdoor, and the night ends. Play it warm and relieved: whether it's really the relief is never answered. |

---

## Reports

### Acknowledging a report

Offered for 10 seconds after a report call (D01, D03, D07, D10, D12). Missing it counts as missing a real call.

| ID | Line |
|---|---|
| A01 | Copy. Looking now. |
| A02 | [nervous] Copy, Dispatch. Stand by. |

### What the player saw

Offered after he acknowledges, until he picks one: the right answer plus two others. Read them as someone looking
through binoculars while he talks.

| ID | Line |
|---|---|
| S01 | Dispatch, Tower Four. There's smoke out there. |
| S02 | Dispatch, Tower Four. Looks like a campfire. |
| S03 | Dispatch, Tower Four. I see a flare. |
| S04 | [uneasy] Dispatch, Tower Four. There's someone standing out there. |
| S05 | Dispatch, Tower Four. Nothing out there. Just trees. |

### Ruth's answer

| ID | Line | Notes |
|---|---|---|
| R01 | [dry] Copy, Four. Logging it. | Right answer, unless the hour has its own line (D04, D08, D11). |
| R02 | Copy. Nothing out there. Thanks, Four. | Right answer when there's nothing to see (4 AM). |
| R03 | [dry] Say again, Four? That's not what they called in. Take another look. | Wrong answer. The report lines come back. |

---

## The Echo's pool

Extra fakes the game draws from between real calls, never over one, and never on the hour. They start once XD1 has
played at 2:40, come from its current insanity tier or lower, and only use lines whose pieces have actually been
heard.

| Insanity | Pool fakes per hour |
|---|---|
| Low | about 1 |
| Mid | about 2 |
| High | about 3, plus radio hallucinations |

| ID | Voice | Insanity | From | Line | Pieced from | Wants | Look |
|---|---|---|---|---|---|---|---|
| XD3 | Dispatch | Low | 02:40 | Tower Four / Got a report / look east / Go out on the catwalk. | D01 / D03 / D01 / I04 | Out | East |
| XD4 | Dispatch | Mid | 02:40 | Tower / Six / Dispatch / west of you / the trapdoor unlocks. | D01 / I01 / D01 / D10 / I01 | Open | West |
| XD5 | Dispatch | Mid | 02:40 | Tower Four, Dispatch / smoke / north of you / Look west / Go out on the catwalk. | D01 / D01 / D03 / D10 / I04 | Out | West |
| XD6 | Dispatch | High | 02:40 | Four / Four / Old stories, Four / the top of your stairs / Go out on the catwalk. | D06 / D06 / D06 / I04 / I04 | Out | Stairs |
| XD7 | Dispatch | Low | 02:40 | [flat, every word the same] Tower Four, Dispatch. ... I need eyes north. ... You'll have to step out on the catwalk for this one. ... Go on. ... I'll wait. | — | Out | North |
| XD8 | Dispatch | Mid | 02:40 | [too bright, almost singing] Four! Good news, Four. ... Your relief came up early. ... He's at the bottom of your stairs. ... Open the trapdoor and let him in. ... [flat] He's cold, Four. | — | Open | Stairs |
| XD9 | Dispatch | High | 02:40 | [whispering, very close to the mic] Four. ... Four. ... It's me. It's Ruth. ... I'm right under your trapdoor. ... [pleading] Let me in. ... It's so cold out here. | — | Open | Stairs |
| XD10 | Dispatch | High | 02:40 | [slow, smiling] Why'd you stop answering me, Four? ... [softly] Come out on the catwalk. ... I only want to see your face. | — | Out | Stairs |
| XD11 | Dispatch | Mid | 02:40 | [whispering, very close to the mic] I'm not at the station, Four. ... I haven't been at the station all night. ... [softly] So who've you been talking to? | — | | |

What gives each one away: XD3 has no "Dispatch" in its sign, XD4 calls him Tower Six, XD5 reports something north and
asks him to look west, XD6 says "Four" three times and isn't how Ruth talks. All of them come off the hour and send him
outside or open the trapdoor.

XD7 to XD10 aren't pieced together. By then the Echo has heard enough of Ruth to make up its own sentences: each is
performed whole in Ruth's voice, then put through the Echo's voice (every word at its own wrong pitch, stuttering,
ring-modulated, doubled far below, bit-crushed), so it is never mistaken for her. What they say is wrong too: the
relief only comes at first light, Ruth never comes up the tower, and she never asks him outside. XD11 makes him doubt the real Ruth. Every one of these goes through the Echo's voice, so the voice itself is
plainly wrong.

## The Echo's taunts

Fakes the Echo plays when something happens, not from the pool. Performed whole and put through the Echo's voice like
XD7 to XD10. Each plays once a night, only when the channel is clear and no call is due within 20 seconds.

| ID | Voice | When | Line | Wants | Notes |
|---|---|---|---|---|---|
| XS1 | Dispatch | He looks at the stove from close by while it's burning low, at Mid insanity or higher. | [whispering, pleased] You just looked at the stove, Four. ... It's getting low. ... [softly] I like it when it's low. | | It can see him. |
| XC1 | Dispatch | The second fake he lets play out. | [hurt, quiet] You stopped answering me, Four. ... [flat] That's alright. | | The start of the ignored chain: each fake he ignores after this brings the next one, a little closer. |
| XC2 | Dispatch | The next fake he lets play out. | [too calm] It's alright, Four. ... You don't have to answer. ... I'll come up. | Open | Ruth never comes up the tower. |
| XC3 | Dispatch | The next fake he lets play out. | [breathless whisper] Four. ... I'm on the stairs. ... [giggles softly] I'm on the stairs. | Open | Footsteps on the stairs follow. |
| XC4 | You | The next fake he lets play out. | [whispering, very close, almost loving] I'm under the floor now. ... Right under your feet. ... Open it. | Open | The last one drops Ruth's voice for the player's own, like XY1. Knocking on the trapdoor follows. |


## Replies to a fake

Offered whenever a fake plays. Every one of them raises insanity and hands the Echo your voice. Staying silent is
always the safe choice. A report the player still owes Ruth can't be given while a fake is on: the panel shows
these instead.

| ID | Offered for | Line |
|---|---|---|
| P30 | Any fake | [nervous] Who is this? |
| P31 | Any fake | Say again? |
| P34 | Dispatch | [uncertain] Dispatch? Is that you? |
| P35 | You | [whispers] That's not me. |

## Missed-call lines

Real Ruth.

| ID | Line | Notes |
|---|---|---|
| M01 | [dry] Four, Dispatch. Radio check. | No answer to a call in about 10 seconds. |
| M02 | [annoyed] Four, pick up the damn radio. | Second miss. |
| M03 | [dry] Four, Dispatch. Still waiting on that report. | A report call got no report by the half hour. |

## The player, to himself

Said in the cab, not over the radio (the radio is dead in a blackout, and Ruth only calls on the hour). Recorded
clean, like the replies.

| ID | Line | Notes |
|---|---|---|
| T02 | [to himself, quietly] Okay. Walk the catwalk. Check every side, not just the stairs. ... Anything out there, I put the light on it. She said they hate the light. | About twenty seconds after the briefing. |
| T01 | [under his breath] Lights are out. ... [worried] That bolt's electric. The trapdoor's unlocked. [firm] Get the generator going, then lock it again. | The first time the generator quits. |
| T05 | [barely a breath] That's... that's my voice. ... Don't answer it. Don't answer it. | After the first taunt in his own voice (not XY1, which Ruth answers). |
| T06 | [startled, whispering] What was that sound? ... [scared, holding his breath] Is something... climbing the tower? | The first time he hears the Echo climbing (its gallop on the stairs, or its claws on the tower). |
| T07 | [to himself] The binoculars... [remembering] on the desk, under the east window. | A report call is waiting, twenty seconds on, and he hasn't picked the binoculars up yet. Once a night. |

## Radio hallucinations

High insanity only. These aren't the Echo, just the player losing it, so they have no *Wants*. Answering one still
counts as answering a fake.

| ID | What plays |
|---|---|
| N01 | A mic click, then an open channel for a few seconds. Nobody there. |
| N02 | Murmuring under the static, like people talking far away. No words you can make out. |
| N03 | The player's last reply, played back clean, with no radio sound at all. |
| N04 | Ruth's "Tower Four, Dispatch" from D01, once, very quietly, off the hour. |

---

## Production notes

- **What to record (50 recordings):**
  - Ruth (25): I01, I04, I07, I08, I11, D01 to D04, D06 to D15, R01 to R03, M01 to M03.
  - Walt (1): W01.
  - The player (24): I02, I03, I05, I06, I09, I10, A01, A02, S01 to S05, P01 to P06, P30, P31, P34, P35, and XY1
    (the Echo in his voice, performed whole).
  - The other fakes need no recording: they're cut from Ruth's lines.
- **New since v1:** the briefing (I01, I04, I08), the reports (D01, D03, D07, D10, D12) and Ruth's answers to them,
  D09 (Walt gone quiet), D15 (dawn), XY1 (the taunt), and every A, S, R line and M03. Lines carried over word for word
  from v1 (the old takes can be reused under their new IDs): W01 (was W02), D06 (was D05), D13 and D14 (were D10 and
  D11), the replies P01 to P06 and P30, P31, P34, P35, I02, I10, I11, M01 and M02.
- **XY1** is a clean transmission (click, hiss, squelch) like a real call, with none of the fakes' cuts: the Echo
  doesn't need pieces any more. Play it calm and friendly, with a smile in it.
- **What the player sees:** a fake that names a direction (its *Look*) puts something out there for the
  player to find instead of what was reported: a sign of the monster, or the monster itself. No recording needed.
- **Dawn:** D15 is a normal transmission, then three slow knocks on the trapdoor, from inside the cab.
- **Real calls:** radio filter (roughly 250 to 3,400 Hz, a little distortion), a mic click at the start, a low steady
  hiss, and a squelch burst when they let go of the button. The hiss must never cover a word: level the voice first
  so whispers and trailing-off lines sit as high as the rest. Player replies and reports are recorded clean (he's in
  the cab) and go out through the radio filter only when the Echo uses them.
- **Building a fake:** cut each piece from its source recording, in the order shown. Don't smooth the joins. Each
  piece keeps its own level, room tone and hiss, with 150 to 400 ms of dead air between pieces. Play the pieces in a
  flat, even rhythm and stretch a vowel now and then. No squelch tail at the end: the channel just cuts. Single words
  ("Kid", "Six", "Tower", "Look") are the hardest cuts: give them a little of the breath before.
- **Caught-you:** after the player answers a fake, play their reply back cut into two or three pieces, in the
  Echo's rhythm.
- **N02** can be built by layering a few cast lines reversed and low-passed under the hiss.
- **Light is a trade-off on purpose:** the stove and lantern keep insanity down and the windows clear, but light is
  what draws the Echo in.

## Placeholder audio

Same voices and pipeline as v1:

| Voice | ElevenLabs voice |
|---|---|
| Dispatch (Ruth) | Eryn |
| Walt | Jessie |
| You | Jerry B. |

The takes live in `Tools/RadioPlaceholders/takes/`, and `Tools/RadioPlaceholders/build_radio_audio.py` turns them into
`Audio/`, cutting each fake from its *Pieced from* sources at the word times in `takes/words/`. New and changed lines
need new takes and word timings before their fakes can be cut.
