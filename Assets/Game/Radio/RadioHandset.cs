using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The microphone, and the radio's sounds. Calls play from the speaker whether it's lifted or not; lifting it keys
    /// up, so a reply can be picked (<see cref="ReplyPanel"/>), and the picked reply is heard in the player's own voice.
    /// Desktop: <b>E</b> on the radio. VR: grab it (<see cref="GrabStarted"/> and <see cref="GrabEnded"/>).
    /// </summary>
    public class RadioHandset : HeldItem, IInteractable
    {
        public RadioController radio;

        [Header("Cord")]
        public Transform cordJack;
        public Transform cordSocket;
        public LineRenderer cord;
        [Min(0f)] public float cordSag = 0.12f;
        [Tooltip("How far the cord reaches from the radio. Desktop: walking further puts the microphone back. VR: pulling it further makes the hand let go.")]
        public float cordReach = 2.2f;

        [Header("Sound")]
        [Tooltip("On the radio's speaker: the transmissions.")]
        public AudioSource voiceSource;
        [Tooltip("On the radio's speaker: the hiss under a transmission.")]
        public AudioSource staticSource;
        [Tooltip("The player's own voice, at their head. Made at start if empty.")]
        public AudioSource replySource;
        public SoundCue lift;
        public SoundCue putBack;
        [Tooltip("The mic's click when a reply is keyed.")]
        public SoundCue keyUp;

        [Tooltip("Shows who is talking and what they say.")]
        public TextMesh captionText;

        [Tooltip("Caption lines shown while the replies are on the monitor below them; a longer line scrolls with the voice.")]
        [Min(1)] public int captionRows = 3;
        [Tooltip("Caption lines shown the rest of the time, with the whole screen free: what was said before (Ruth's " +
                 "call above your answer) stays up until newer lines push it off the top.")]
        [Min(1)] public int captionRowsAlone = 10;
        [Tooltip("The replies' monitor, under the captions. Empty = found.")]
        public ReplyPanel replies;
        [Tooltip("Seconds the captions stay up after the radio goes quiet.")]
        [Min(0f)] public float captionHoldSeconds = 30f;

        Vector3 _restPosition;
        Quaternion _restRotation;
        string[] _captionLines;                                         // the line being said
        readonly System.Collections.Generic.List<string> _captionLog = new System.Collections.Generic.List<string>();   // lines said before it
        const int CaptionLogMax = 60;
        float _captionStart, _captionLength, _captionClearAt = -1f;
        int _captionShownRows = -1, _captionShownCount = -1;

        protected override bool FillsHands => false;
        protected override Transform Leash => cordJack;
        protected override float LeashLength => cordReach;

        public string Prompt => radio == null ? "Radio"
            : radio.OffHook ? "Hang up the microphone"
            : radio.State == RadioState.AwaitingReply ? "Pick up the microphone to answer" : "Pick up the microphone";

        protected override void Awake()
        {
            base.Awake();
            _restPosition = transform.localPosition;
            _restRotation = transform.localRotation;
            if (replySource == null)
            {
                replySource = gameObject.AddComponent<AudioSource>();
                replySource.playOnAwake = false;
                replySource.spatialBlend = 0f;   // in the player's head
                replySource.volume = 0.9f;
            }
            ShowCaption(null);
        }

        void OnEnable()
        {
            if (radio == null) return;
            radio.TransmissionStarted += OnStarted;
            radio.TransmissionStopped += OnStopped;
            radio.Replied += OnReplied;
            radio.Finished += OnFinished;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (radio == null) return;
            radio.TransmissionStarted -= OnStarted;
            radio.TransmissionStopped -= OnStopped;
            radio.Replied -= OnReplied;
            radio.Finished -= OnFinished;
        }

        /// <summary>Desktop: toggles the microphone in and out of the player's hand.</summary>
        public void Interact()
        {
            // in VR the microphone is picked up by grabbing it, not by pointing and pulling the trigger
            if (radio == null || HeldInHand || InVr) return;
            if (HeldOnDesktop) ReleaseDesktop();
            else HoldOnDesktop();
        }

        protected override void OnTaken()
        {
            if (radio == null) return;
            Sfx.Play(lift, transform.position, 1f, 8f);
            radio.PickUp();
        }

        protected override void OnReleased()
        {
            Rest();
            if (radio == null) return;
            Sfx.Play(putBack, transform.position, 1f, 8f);
            radio.HangUp();
        }

        // a released grab always ends up back on the clip
        protected override void WhileFree() => Rest();

        void Rest()
        {
            transform.localPosition = _restPosition;
            transform.localRotation = _restRotation;
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            DrawCord();
            ScrollCaption();
        }

        void DrawCord()
        {
            if (cord == null || cordJack == null || cordSocket == null) return;
            CordLine.Draw(cord, cordJack.position, cordSocket.position, cordJack.forward * 0.07f, cordSag);
        }

        void OnStarted(Transmission t)
        {
            var source = t.dry ? replySource : voiceSource;
            if (!t.dry && staticSource != null) staticSource.Play();
            if (source != null && t.Clip != null)
            {
                source.clip = t.Clip;
                source.Play();
            }
            // no caption (a hallucination, the Echo playing you back): what's on the screen stays
            if (t.Caption.Length > 0) ShowCaption($"{Speaker(t.line.voice)}: {t.Caption}", t.Length);
        }

        void OnStopped(Transmission t)
        {
            if (staticSource != null) staticSource.Stop();
            if (voiceSource != null) voiceSource.Stop();
            if (t.dry && replySource != null) replySource.Stop();
            HoldCaption();
        }

        void OnReplied(RadioLine reply)
        {
            Sfx.Play(keyUp, transform.position, 1f, 6f);
            if (replySource != null && reply.clip != null)
            {
                replySource.clip = reply.clip;
                replySource.Play();
            }
            ShowCaption($"You: {reply.caption}", reply.Length);
        }

        void OnFinished(Transmission t, RadioLine reply, TransmissionEnd how)
        {
            // the power going mid-reply cuts the player's voice too: the radio's dead, so is the mic
            if (how == TransmissionEnd.Lost) OnStopped(t);
            if (reply != null && replySource != null && how != TransmissionEnd.Replied) replySource.Stop();
            if (how == TransmissionEnd.Lost) ShowCaption(null);    // the radio died: so did its screen's text
            else HoldCaption();
        }

        /// <summary>The radio's gone quiet: the captions stay up for <see cref="captionHoldSeconds"/>, then clear.</summary>
        void HoldCaption()
        {
            if (_captionLines == null) return;
            _captionClearAt = Time.time + captionHoldSeconds;
        }

        void ClearCaptions()
        {
            _captionLines = null;
            _captionLog.Clear();
            _captionClearAt = -1f;
            _captionShownRows = _captionShownCount = -1;
            if (captionText != null) captionText.text = "";
        }

        static string Speaker(Voice v) => v == Voice.None ? "Radio" : v == Voice.Dispatch ? "Dispatch" : v.ToString();

        /// <summary>
        /// Adds a line under the ones before it (null clears the screen). It appears with the voice over
        /// <paramref name="seconds"/>, a row at a time once it's longer than the screen has room for.
        /// </summary>
        void ShowCaption(string text, float seconds = 0f)
        {
            if (string.IsNullOrEmpty(text)) { ClearCaptions(); return; }
            if (_captionLines != null)
            {
                _captionLog.AddRange(_captionLines);
                _captionLog.Add("");                                     // a gap between who said what
                if (_captionLog.Count > CaptionLogMax) _captionLog.RemoveRange(0, _captionLog.Count - CaptionLogMax);
            }
            _captionLines = Wrap(text, 40).Split('\n');
            _captionStart = Time.time;
            _captionLength = seconds;
            _captionClearAt = -1f;
            _captionShownRows = -1;
            ScrollCaption();
        }

        void ScrollCaption()
        {
            if (captionText == null || _captionLines == null) return;
            if (_captionClearAt >= 0f && Time.time >= _captionClearAt)
            {
                ClearCaptions();
                return;
            }
            if (replies == null) replies = FindAnyObjectByType<ReplyPanel>();
            int rows = replies != null && replies.Showing ? captionRows : Mathf.Max(captionRows, captionRowsAlone);
            // as much of the line as the voice has got to: the first few rows at once, then a row at a time
            int n = _captionLines.Length;
            int extra = Mathf.Max(0, n - captionRows);
            float f = _captionLength > 0f ? Mathf.Clamp01((Time.time - _captionStart) / _captionLength) : 1f;
            int count = Mathf.Min(n, captionRows + Mathf.FloorToInt(f * (extra + 1)));
            if (count == _captionShownCount && rows == _captionShownRows) return;
            _captionShownCount = count;
            _captionShownRows = rows;
            // the newest rows that fit, the earlier lines above them
            int fromLog = Mathf.Min(_captionLog.Count, Mathf.Max(0, rows - count));
            var shown = new System.Text.StringBuilder();
            for (int i = _captionLog.Count - fromLog; i < _captionLog.Count; i++) shown.Append(_captionLog[i]).Append('\n');
            for (int i = Mathf.Max(0, count - rows); i < count; i++) shown.Append(_captionLines[i]).Append('\n');
            captionText.text = shown.ToString().Trim('\n');
        }

        public static string Wrap(string text, int width)
        {
            var result = new System.Text.StringBuilder();
            int line = 0;
            foreach (var word in text.Split(' '))
            {
                if (line > 0 && line + word.Length >= width) { result.Append('\n'); line = 0; }
                else if (line > 0) { result.Append(' '); line++; }
                result.Append(word);
                line += word.Length;
            }
            return result.ToString();
        }
    }
}
