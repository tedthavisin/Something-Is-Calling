using System;
using System.Collections.Generic;
using UnityEngine;

namespace SomethingIsCalling
{
    public enum RadioState
    {
        /// <summary>Nothing on the channel.</summary>
        Idle,
        /// <summary>A line is playing from the speaker.</summary>
        Transmitting,
        /// <summary>The line has played and replies are offered for a few seconds.</summary>
        AwaitingReply,
        /// <summary>The player is saying the reply they picked.</summary>
        Replying,
    }

    /// <summary>How a transmission ended.</summary>
    public enum TransmissionEnd
    {
        /// <summary>The player picked a reply.</summary>
        Replied,
        /// <summary>It played, and nobody answered (or no answer was expected).</summary>
        Silent,
        /// <summary>Cut off or never played: the power went, or it waited too long to play.</summary>
        Lost,
    }

    /// <summary>One thing heard on the radio: a line, and the replies offered once it has played.</summary>
    public class Transmission
    {
        public RadioLine line;
        public List<RadioLine> replies = new List<RadioLine>();
        /// <summary>Played instead of the line's own clip (the Echo replaying the player's words).</summary>
        public AudioClip clip;
        /// <summary>Played clean at the player's head, not from the radio's speaker (a hallucination of their own voice).</summary>
        public bool dry;
        /// <summary>Goes ahead of everything queued that isn't.</summary>
        public bool urgent;
        /// <summary>Time.time after which it is dropped (as Lost) if it hasn't started. 0 = never.</summary>
        public float expires;
        /// <summary>Called once, with the reply picked (or null) and how it ended.</summary>
        public Action<Transmission, RadioLine, TransmissionEnd> done;

        public AudioClip Clip => clip != null ? clip : line != null ? line.clip : null;
        public float Length => clip != null ? clip.length : line != null ? line.Length : 1f;
        public string Caption => line == null ? "" : line.kind == LineKind.Hallucination || clip != null ? "" : line.caption;
        public override string ToString() => line != null ? line.id : "(empty)";
    }

    /// <summary>
    /// The radio's rules: one transmission at a time from a queue, then a reply window. On the desktop a reply can only
    /// be picked while the microphone is lifted (keyed up); in VR it's picked straight off the panel (see
    /// <see cref="vrNeedsMicrophone"/>). Between calls, replies can stand offered with no time limit (what the
    /// player saw, for a report Ruth is waiting on): see <see cref="SetStanding"/>. Has no audio code: <see cref="RadioHandset"/> plays what the events
    /// say, and timing comes from the clips' lengths, so the radio runs the same with the sound off.
    /// </summary>
    public class RadioController : MonoBehaviour
    {
        [Tooltip("Seconds the replies stay up once a line has played.")]
        [Min(1f)] public float replyWindow = 10f;
        [Tooltip("Pause between one transmission and the next.")]
        [Min(0f)] public float gap = 1.2f;
        [Tooltip("Dead air after a reply before the channel is free.")]
        [Min(0f)] public float afterReply = 0.4f;
        [Tooltip("VR players pick a reply by pointing at it and pulling the trigger, without lifting the microphone. "
                 + "Tick to make them lift it first, like desktop players.")]
        public bool vrNeedsMicrophone;

        public RadioState State { get; private set; }
        public Transmission Current { get; private set; }
        /// <summary>The reply being said, while <see cref="RadioState.Replying"/>.</summary>
        public RadioLine Reply { get; private set; }
        /// <summary>The microphone is lifted.</summary>
        public bool OffHook { get; private set; }
        /// <summary>A reply can be said now: the microphone is lifted, or the player is in VR (unless <see cref="vrNeedsMicrophone"/>).</summary>
        public bool CanTalk => OffHook || !vrNeedsMicrophone && LookoutTower.PlayerModeSwitch.VrActive;
        /// <summary>Seconds left of the current line, reply window or reply.</summary>
        public float TimeLeft { get; private set; }
        public int Queued => _queue.Count;
        public bool Busy => State != RadioState.Idle || _queue.Count > 0;
        /// <summary>False while the generator is down: the radio is dead, and nothing plays until it's back.</summary>
        public bool Powered { get; private set; } = true;

        public event Action<Transmission> TransmissionStarted;
        /// <summary>The line stopped playing: finished, or cut off.</summary>
        public event Action<Transmission> TransmissionStopped;
        public event Action<Transmission> RepliesOffered;
        public event Action RepliesClosed;
        /// <summary>The player keyed up and said this.</summary>
        public event Action<RadioLine> Replied;
        public event Action<Transmission, RadioLine, TransmissionEnd> Finished;
        public event Action<bool> PowerChanged;
        public event Action<bool> HookChanged;
        /// <summary>The standing replies were set or cleared.</summary>
        public event Action StandingChanged;

        List<RadioLine> _standing;
        Action<RadioLine> _standingPicked;

        /// <summary>Replies offered between calls, until one is said or they're cleared.</summary>
        public IReadOnlyList<RadioLine> Standing => _standing;
        /// <summary>The standing replies can be said now: nothing on the channel or waiting for it.</summary>
        public bool StandingUp => State == RadioState.Idle && _queue.Count == 0 && Powered && _standing != null && _standing.Count > 0;

        /// <summary>Offers these between calls until one is said (then <paramref name="picked"/> runs, once it's been said) or <see cref="ClearStanding"/>.</summary>
        public void SetStanding(List<RadioLine> replies, Action<RadioLine> picked)
        {
            _standing = replies != null ? new List<RadioLine>(replies) : null;
            _standingPicked = picked;
            StandingChanged?.Invoke();
        }

        public void ClearStanding()
        {
            if (_standing == null) return;
            _standing = null;
            _standingPicked = null;
            StandingChanged?.Invoke();
        }

        readonly List<Transmission> _queue = new List<Transmission>();
        float _gap;

        /// <summary>Plays the transmission when the channel is free.</summary>
        public void Send(Transmission t)
        {
            if (t == null || t.line == null) return;
            int at = _queue.Count;
            if (t.urgent)
            {
                at = _queue.FindIndex(q => !q.urgent);
                if (at < 0) at = _queue.Count;
            }
            _queue.Insert(at, t);
        }

        /// <summary>Removes queued transmissions that haven't started (they end as Lost).</summary>
        public void Drop(Predicate<Transmission> which)
        {
            for (int i = _queue.Count - 1; i >= 0; i--)
            {
                if (!which(_queue[i])) continue;
                var t = _queue[i];
                _queue.RemoveAt(i);
                End(t, null, TransmissionEnd.Lost);
            }
        }

        public void PickUp()
        {
            if (OffHook) return;
            OffHook = true;
            HookChanged?.Invoke(true);
        }

        public void HangUp()
        {
            if (!OffHook) return;
            OffHook = false;
            HookChanged?.Invoke(false);
        }

        /// <summary>The reply offered at this index (0-based), or null.</summary>
        public RadioLine Offered(int index)
        {
            var list = State == RadioState.AwaitingReply ? Current.replies : StandingUp ? _standing : null;
            return list != null && index >= 0 && index < list.Count ? list[index] : null;
        }

        /// <summary>Says the reply at this index. Only while replies are up, the player <see cref="CanTalk"/> and there's power.</summary>
        public bool Pick(int index)
        {
            var reply = Offered(index);
            if (reply == null || !CanTalk || !Powered) return false;
            // a standing report can be keyed any time: not over the player's own thought (or a whisper)
            if (State == RadioState.Idle && VoiceChannel.Busy) return false;
            if (State == RadioState.AwaitingReply) RepliesClosed?.Invoke();
            else
            {
                // a standing reply: said as a transmission of its own, so the channel is busy while he talks
                var picked = _standingPicked;
                Current = new Transmission
                {
                    replies = new List<RadioLine>(_standing),
                    done = (t, r, how) => { if (how == TransmissionEnd.Replied) picked?.Invoke(r); },
                };
                ClearStanding();
            }
            State = RadioState.Replying;
            Reply = reply;
            TimeLeft = reply.Length + afterReply;
            Replied?.Invoke(reply);
            return true;
        }

        public void SetPowered(bool on)
        {
            if (on == Powered) return;
            Powered = on;
            PowerChanged?.Invoke(on);
            if (on || State == RadioState.Idle) return;
            // a dead radio cuts whatever was on it
            var t = Current;
            if (State == RadioState.Transmitting) TransmissionStopped?.Invoke(t);
            else if (State == RadioState.AwaitingReply) RepliesClosed?.Invoke();
            if (State == RadioState.Replying) End(t, Reply, TransmissionEnd.Replied);
            else End(t, null, TransmissionEnd.Lost);
        }

        void OnEnable()
        {
            Power.Changed += SetPowered;
            SetPowered(Power.On);
        }

        void OnDisable() => Power.Changed -= SetPowered;

        void Update() => Tick(Time.deltaTime);

        /// <summary>Advances the timers. Public so tests can run the radio without waiting.</summary>
        public void Tick(float seconds)
        {
            if (State == RadioState.Idle)
            {
                if (_gap > 0f) _gap -= seconds;
                TryStartNext();
                return;
            }
            TimeLeft -= seconds;
            if (TimeLeft > 0f) return;
            var t = Current;
            switch (State)
            {
                case RadioState.Transmitting:
                    TransmissionStopped?.Invoke(t);
                    if (t.replies.Count == 0)
                    {
                        End(t, null, TransmissionEnd.Silent);
                        break;
                    }
                    State = RadioState.AwaitingReply;
                    TimeLeft = replyWindow;
                    RepliesOffered?.Invoke(t);
                    break;
                case RadioState.AwaitingReply:
                    RepliesClosed?.Invoke();
                    End(t, null, TransmissionEnd.Silent);
                    break;
                case RadioState.Replying:
                    End(t, Reply, TransmissionEnd.Replied);
                    break;
            }
        }

        void TryStartNext()
        {
            // and not over a voice outside the radio (the player thinking aloud, a whisper): it waits for the end
            if (!Powered || _gap > 0f || VoiceChannel.Busy) return;
            while (_queue.Count > 0)
            {
                var t = _queue[0];
                _queue.RemoveAt(0);
                if (t.expires > 0f && Time.time > t.expires)
                {
                    End(t, null, TransmissionEnd.Lost);
                    if (State != RadioState.Idle) return;   // a listener sent something urgent and it started
                    continue;
                }
                Current = t;
                State = RadioState.Transmitting;
                TimeLeft = t.Length;
                TransmissionStarted?.Invoke(t);
                return;
            }
        }

        void End(Transmission t, RadioLine reply, TransmissionEnd how)
        {
            if (t == Current)
            {
                State = RadioState.Idle;
                Current = null;
                Reply = null;
                TimeLeft = 0f;
                _gap = gap;
            }
            Finished?.Invoke(t, reply, how);
            t.done?.Invoke(t, reply, how);
        }
    }
}
