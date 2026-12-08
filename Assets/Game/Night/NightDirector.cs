using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SomethingIsCalling
{
    /// <summary>
    /// Runs the night from the <see cref="NightScript"/>: Ruth's briefing before the clock starts, then each call at its
    /// in-game time, the lines that follow a call or a reply, the Echo's story fakes once it has the pieces, missed-call
    /// lines, and the insanity each answer is worth. A report call puts its thing out on that side (<see cref="SweepTask"/>);
    /// once the player has said "copy", what he can report stays on the reply panel until he reports, and Ruth answers.
    /// <b>N</b> skips to the next call, for testing.
    /// </summary>
    public class NightDirector : MonoBehaviour
    {
        public static NightDirector Instance { get; private set; }

        public NightScript script;
        public RadioController radio;
        public NightClock clock;
        public SweepTask sweep;
        [Tooltip("What the Echo puts out where its fakes send the player to look.")]
        public EchoSightings echo;
        public Generator generator;

        [Header("Timing")]
        [Tooltip("Real seconds after the scene starts before Ruth's briefing.")]
        [Min(0f)] public float briefingDelay = 4f;
        [Tooltip("Real seconds a fake may wait for the channel before it's dropped.")]
        [Min(1f)] public float fakeWaits = 20f;
        [Tooltip("The generator's call plays early once its ice is this thick.")]
        [Range(0f, 1f)] public float generatorCallAtIce = 0.5f;
        [Tooltip("In-game minutes after a report call before Ruth chases the report.")]
        public int reportChaseAfter = 30;

        [Header("Insanity")]
        public float answerReal = -3f;
        public float missReal = 8f;
        public float answerFake = 12f;
        public float ignoreFake = -2f;
        public float reportRight = -5f;
        public float reportWrong = 4f;
        public float reportLate = 6f;
        [Tooltip("Each miss (a call left unanswered, a report never made) costs this many times the one before: with " +
                 "the default 1.6, an 8-point miss is 8, then 13, 20, 33, 52, so four or five misses end the night.")]
        [Min(1f)] public float missGrowth = 1.6f;
        [Tooltip("Each wrong report costs this many times the one before (smaller steps than a miss).")]
        [Min(1f)] public float wrongGrowth = 1.3f;
        [Tooltip("A wrong report never costs more than this share of what the next miss would.")]
        [Range(0f, 1f)] public float wrongAtMostOfMiss = 0.6f;

        [Header("Testing")]
        [Tooltip("N skips to the next call.")]
        public bool debugKeys = true;

        public EchoMemory Memory { get; } = new EchoMemory();
        public bool BriefingDone { get; private set; }
        /// <summary>Ruth's call at dawn has played.</summary>
        public bool DawnDone { get; private set; }
        public int Missed { get; private set; }
        /// <summary>Misses so far that count towards the next miss's cost: calls unanswered, reports late or never made.</summary>
        public int Strikes { get; private set; }
        /// <summary>Wrong reports so far.</summary>
        public int WrongReports { get; private set; }
        public int RealAnswered { get; private set; }
        public int FakesAnswered { get; private set; }
        public int FakesResisted { get; private set; }
        public int ReportsRight { get; private set; }
        /// <summary>The report call the player still owes Ruth a report on, or null.</summary>
        public NightScript.Beat PendingReport { get; private set; }

        /// <summary>A fake (story or pool) has played to the end or been answered. The stalker listens for lures.</summary>
        public event Action<RadioLine> FakeHeard;
        /// <summary>The player answered a fake with this reply.</summary>
        public event Action<RadioLine, RadioLine> FakeAnswered;
        /// <summary>The player let a fake play out without answering it.</summary>
        public event Action<RadioLine> FakeIgnored;
        /// <summary>Ruth's call at dawn has played: the night is over.</summary>
        public event Action Dawn;

        readonly HashSet<NightScript.Beat> _sent = new HashSet<NightScript.Beat>();
        readonly System.Random _rng = new System.Random();
        List<NightScript.Beat> _timed, _briefing;
        int _briefingAt;          // index into _briefing of the call being played
        bool _briefingPlaying, _dawnCleared;
        float _startAt;
        InputAction _skip;

        /// <summary>In-game minutes into the night; past the end once it's dawn, so the dawn calls are all due.</summary>
        public int Minute => clock == null || !BriefingDone ? -1 : clock.IsDawn ? int.MaxValue : clock.MinutesIntoNight;
        /// <summary>Real seconds per in-game minute.</summary>
        public float SecondsPerMinute => clock != null ? clock.nightLength / (clock.nightHours * 60f) : 100f / 60f;

        void Awake()
        {
            Instance = this;
            if (clock != null) clock.runOnStart = false;   // the clock starts after the briefing
            _timed = script != null
                ? script.beats.Where(b => b.Timed).OrderBy(b => b.minute).ToList()   // stable: file order within a minute
                : new List<NightScript.Beat>();
            _briefing = _timed.Where(b => b.minute < 0).ToList();
            _timed.RemoveAll(b => b.minute < 0);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            _skip = new InputAction("SkipBeat", InputActionType.Button, "<Keyboard>/n");
            _skip.Enable();
        }

        void OnDisable() => _skip?.Dispose();

        void Start() => _startAt = Time.time + briefingDelay;

        void Update()
        {
            if (script == null || radio == null) return;
            if (debugKeys && _skip.WasPressedThisFrame()) SkipToNextBeat();
            if (!BriefingDone)
            {
                UpdateBriefing();
                return;
            }
            int now = Minute;
            if (now == int.MaxValue && !_dawnCleared)
            {
                // sunup: whatever the night didn't get round to is dropped, so dawn isn't a pile of old calls
                _dawnCleared = true;
                int dawn = clock.nightHours * 60;
                foreach (var beat in _timed.Where(b => b.minute < dawn && !_sent.Contains(b)))
                {
                    _sent.Add(beat);
                    Debug.Log($"[Night] {beat.line.id} dropped: it's dawn.");
                }
                radio.Drop(t => t.line != null && t.line.IsEcho);
                CloseReport();
                if (sweep != null) sweep.Clear();
                if (echo != null) echo.Clear();
            }
            // (not while the player is talking: a report begun before the half hour counts once it's said)
            if (PendingReport != null && !_chased && now != int.MaxValue && now >= PendingReport.minute + reportChaseAfter
                && (radio == null || radio.State != RadioState.Replying))
            {
                _chased = true;
                Report(PendingReport.line.id, TaskOutcome.Missed, "no report by the half hour", ReportMissCost(PendingReport));
                var chase = script.reportChase;
                if (chase != null) Send(chase, null, true, 0f, (t, r, h) => Memory.Heard(chase.id));
            }
            foreach (var beat in _timed)
            {
                if (beat.minute > now || _sent.Contains(beat)) continue;
                // a fake waits for a quiet channel, and only then checks it has its pieces: the call it's cut from
                // (W04 under XW1) may still be playing when its time comes
                if (beat.line.kind == LineKind.Fake && !beat.silent && radio.Busy) continue;
                Play(beat);
            }
            if (generator != null && generator.Ice >= generatorCallAtIce) Trigger(NightTask.Generator);
        }

        // ------------------------------------------------------------------ briefing
        void UpdateBriefing()
        {
            if (Time.time < _startAt || _briefingPlaying) return;
            if (_briefingAt < _briefing.Count)
            {
                _briefingPlaying = true;
                var beat = _briefing[_briefingAt];
                _sent.Add(beat);
                SendBriefing(beat, beat.line);
                return;
            }
            if (radio.Busy) return;     // I07, if the player asked
            StartNight();
        }

        /// <summary>
        /// One call of the briefing, and what follows it. The night only starts once the player has answered, but
        /// Ruth doesn't read a whole briefing call again: she checks the radio (the first missed-call line), with the
        /// same replies open, until they do.
        /// </summary>
        void SendBriefing(NightScript.Beat beat, RadioLine line)
        {
            Send(line, beat.replies, true, 0f, (t, reply, how) =>
            {
                Memory.Heard(line.id);
                var nudge = script.missed.FirstOrDefault();
                if (beat.ExpectsReply && reply == null && nudge != null)
                {
                    SendBriefing(beat, nudge);
                    return;
                }
                if (reply != null) Said(reply);
                _briefingAt++;
                _briefingPlaying = false;
            });
        }

        void StartNight()
        {
            BriefingDone = true;
            if (clock != null) clock.StartNight();
            Debug.Log("[Night] Briefing over: the clock is running.");
        }

        // ------------------------------------------------------------------ calls
        /// <summary>Plays a task's call now if it hasn't played yet and every call before it has.</summary>
        public void Trigger(NightTask task)
        {
            if (!BriefingDone) return;
            var beat = _timed.FirstOrDefault(b => b.task == task && !_sent.Contains(b));
            if (beat == null || _timed.Any(b => b.minute < beat.minute && !_sent.Contains(b))) return;
            Debug.Log($"[Night] {beat.line.id} plays early: the {task} needs it.");
            Play(beat);
        }

        void Play(NightScript.Beat beat)
        {
            _sent.Add(beat);
            var line = beat.line;
            if (beat.silent)
            {
                // overheard (H01) or mixed into another call (XH1): the Echo has it, nobody hears it as a call
                Memory.Heard(line.id);
                if (line.kind == LineKind.Fake) Memory.FakePlayed(line);
                return;
            }
            if (line.kind == LineKind.Fake)
            {
                PlayFake(line, true);
                return;
            }
            if (beat.report)
            {
                // a new report: the last one is over, reported or not
                if (PendingReport != null && !_chased)
                    Report(PendingReport.line.id, TaskOutcome.Missed, "never reported", ReportMissCost(PendingReport));
                CloseReport();
                if (sweep != null) sweep.Post(beat.look, !beat.nothingThere);
                // a real report: whatever the Echo put out is gone
                if (echo != null) echo.Clear();
            }
            Send(line, beat.replies, true, 0f, (t, reply, how) => OnRealDone(beat, reply, how));
        }

        void OnRealDone(NightScript.Beat beat, RadioLine reply, TransmissionEnd how)
        {
            var line = beat.line;
            if (how != TransmissionEnd.Lost) Memory.Heard(line.id);
            if (beat.ExpectsReply)
            {
                if (reply != null)
                {
                    RealAnswered++;
                    Report(line.id, TaskOutcome.Succeeded, $"answered with {reply.id}", answerReal);
                    Said(reply);
                }
                else if (how == TransmissionEnd.Lost && !Power.On && !_retried.Contains(beat))
                {
                    // the power went: Ruth tries again once the radio is back on
                    _retried.Add(beat);
                    Send(line, beat.replies, true, 0f, (t, r, h) => OnRealDone(beat, r, h));
                    return;
                }
                else
                {
                    Missed++;
                    _callMissed.Add(beat);
                    Report(line.id, TaskOutcome.Missed, how == TransmissionEnd.Lost ? "the radio was dead" : "no answer", MissCost(missReal));
                    var missedLine = script.missed.Count == 0 ? null : script.missed[Mathf.Min(Missed - 1, script.missed.Count - 1)];
                    Send(missedLine, null, true, 0f, (t, r, h) => Memory.Heard(missedLine.id));
                }
            }
            if (beat.report && how != TransmissionEnd.Lost) OpenReport(beat);
            if (line.kind == LineKind.Ending)
            {
                DawnDone = true;
                Debug.Log("[Night] Dawn.");
                Dawn?.Invoke();
            }
            PlayAfter(line.id);
        }

        readonly HashSet<NightScript.Beat> _retried = new HashSet<NightScript.Beat>();
        readonly HashSet<NightScript.Beat> _callMissed = new HashSet<NightScript.Beat>();

        /// <summary>A report not made. If the call that asked for it went unanswered, that miss was already counted:
        /// the report costs its flat <see cref="reportLate"/> and isn't another step up the miss ladder.</summary>
        float ReportMissCost(NightScript.Beat beat) => _callMissed.Contains(beat) ? reportLate : MissCost(reportLate);

        // ------------------------------------------------------------------ what a mistake costs
        /// <summary>What the next miss costs: <paramref name="baseCost"/> grown by <see cref="missGrowth"/> per earlier
        /// miss. Counts this one.</summary>
        float MissCost(float baseCost)
        {
            float cost = baseCost * Mathf.Pow(missGrowth, Strikes);
            Strikes++;
            if (Strikes > 1) Debug.Log($"[Night] Miss {Strikes}: costs {cost:0.#} (x{missGrowth} each time).");
            return cost;
        }

        /// <summary>What the next wrong report costs: smaller steps than a miss, and never more than
        /// <see cref="wrongAtMostOfMiss"/> of what the next miss would cost. Counts this one.</summary>
        float WrongCost()
        {
            float cost = reportWrong * Mathf.Pow(wrongGrowth, WrongReports);
            cost = Mathf.Min(cost, missReal * Mathf.Pow(missGrowth, Strikes) * wrongAtMostOfMiss);
            WrongReports++;
            return cost;
        }

        // ------------------------------------------------------------------ reports
        bool _chased;

        /// <summary>Offers what the player can report, until he reports: the right answer and two others.</summary>
        void OpenReport(NightScript.Beat beat)
        {
            PendingReport = beat;
            var right = script.sightings.Find(s => s.id == beat.answer);
            var others = script.sightings.Where(s => s != right).OrderBy(_ => _rng.Next()).Take(2);
            var options = (right != null ? new[] { right } : new RadioLine[0]).Concat(others).OrderBy(s => s.id).ToList();
            radio.SetStanding(options, reply => OnReported(beat, reply));
        }

        void CloseReport()
        {
            PendingReport = null;
            _chased = false;
            radio.ClearStanding();
        }

        void OnReported(NightScript.Beat beat, RadioLine reply)
        {
            Said(reply);
            if (PendingReport != beat) return;
            string key = beat.line.id + NightScript.AfterReport;
            if (reply.id != beat.answer)
            {
                Report(beat.line.id, TaskOutcome.Failed, $"reported {reply.id}, not {beat.answer}", WrongCost());
                var wrong = script.reportWrong;
                // "take another look": the report lines come back once she's said it
                if (wrong != null) Send(wrong, null, true, 0f, (t, r, h) => { Memory.Heard(wrong.id); if (PendingReport == beat) OpenReport(beat); });
                else OpenReport(beat);
                return;
            }
            ReportsRight++;
            if (!_chased) Report(beat.line.id, TaskOutcome.Succeeded, $"reported {reply.id}", reportRight);
            CloseReport();
            // the hour's own answer (D04 after D03) plays instead of Ruth's usual one
            if (script.beats.Any(b => b.after == key && b.insteadOfAnswer))
            {
                PlayAfter(key);
                return;
            }
            var answer = beat.nothingThere && script.reportNothing != null ? script.reportNothing : script.reportRight;
            if (answer == null) PlayAfter(key);
            else Send(answer, null, true, 0f, (t, r, h) => { Memory.Heard(answer.id); PlayAfter(key); });
        }

        /// <summary>The player said this: the Echo has it now, and anything that follows it plays.</summary>
        void Said(RadioLine reply)
        {
            Memory.Said(reply);
            PlayAfter(reply.id);
        }

        void PlayAfter(string id)
        {
            foreach (var beat in script.beats)
                if (beat.after == id && !_sent.Contains(beat)) Play(beat);
        }

        // ------------------------------------------------------------------ the Echo
        /// <summary>
        /// Puts a fake on the channel if the Echo has its pieces. Story fakes are the script's timed ones; pool fakes and
        /// hallucinations come from <see cref="EchoPool"/>. Returns whether it was sent.
        /// </summary>
        public bool PlayFake(RadioLine fake, bool story, AudioClip clipOverride = null, bool dry = false)
        {
            if (fake.kind == LineKind.Fake && !Memory.CanPlay(fake, story))
            {
                // and what answers it (D11 after XY1) doesn't play either
                Debug.Log($"[Night] {fake.id} skipped: the Echo doesn't have its pieces.");
                return false;
            }
            var t = Send(fake, script.RepliesToFake(fake.voice), false, Time.time + fakeWaits, (tr, reply, how) =>
            {
                if (how == TransmissionEnd.Lost) return;
                if (fake.kind == LineKind.Fake) Memory.FakePlayed(fake);
                if (reply != null)
                {
                    FakesAnswered++;
                    Report(fake.id, TaskOutcome.Failed, $"answered with {reply.id}", answerFake);
                    Said(reply);
                    FakeAnswered?.Invoke(fake, reply);
                    CaughtYou(reply);
                }
                else
                {
                    FakesResisted++;
                    Report(fake.id, TaskOutcome.Succeeded, "let it play out", ignoreFake);
                    FakeIgnored?.Invoke(fake);
                }
                FakeHeard?.Invoke(fake);
                if (story) PlayAfter(fake.id);
            });
            t.clip = clipOverride;
            t.dry = dry;
            // "look east": something of the Echo's is out there to be found
            if (fake.look != EchoLook.None && echo != null) echo.Post(fake.look);
            return true;
        }

        /// <summary>Plays the player's reply back at them, cut up, through the radio.</summary>
        void CaughtYou(RadioLine reply)
        {
            var clip = EchoReplay.Make(reply.clip, _rng);
            if (clip == null) return;
            var t = Send(reply, null, true, 0f, null);
            t.clip = clip;
        }

        Transmission Send(RadioLine line, List<RadioLine> replies, bool urgent, float expires,
                          Action<Transmission, RadioLine, TransmissionEnd> done)
        {
            var t = new Transmission
            {
                line = line,
                replies = replies != null ? new List<RadioLine>(replies) : new List<RadioLine>(),
                urgent = urgent,
                expires = expires,
                done = done,
            };
            if (line != null) radio.Send(t);
            return t;
        }

        void Report(string id, TaskOutcome outcome, string reason, float delta)
            => TaskEvents.Report(new TaskResult(id, outcome, reason, delta));

        // ------------------------------------------------------------------ testing and the pool
        /// <summary>Real seconds until the next timed call is due (infinity if none is left).</summary>
        public float SecondsToNextCall()
        {
            if (!BriefingDone || clock == null) return 0f;
            var next = _timed.FirstOrDefault(b => !_sent.Contains(b) && b.line.kind != LineKind.Fake && !b.silent);
            if (next == null) return float.PositiveInfinity;
            return Mathf.Max(0f, next.minute * SecondsPerMinute - clock.Elapsed);
        }

        /// <summary>Testing: ends the briefing, or moves the clock on to the next call that hasn't played.</summary>
        public void SkipToNextBeat()
        {
            if (!BriefingDone)
            {
                radio.Drop(_ => true);
                _briefingAt = _briefing.Count;
                _briefingPlaying = false;
                foreach (var b in _briefing) _sent.Add(b);
                StartNight();
                return;
            }
            var next = _timed.FirstOrDefault(b => !_sent.Contains(b));
            if (next == null || clock == null) return;
            clock.JumpTo(Mathf.Min(clock.nightLength, (next.minute + 0.01f) * SecondsPerMinute));
            Debug.Log($"[Night] Skipped to {next.line.id}.");
        }
    }
}
