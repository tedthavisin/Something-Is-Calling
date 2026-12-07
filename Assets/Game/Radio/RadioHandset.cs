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

        [Tooltip("Caption lines shown at once; a longer line scrolls with the voice.")]
        [Min(1)] public int captionRows = 3;
        [Tooltip("Seconds a caption stays up after its line has finished, so it can be read to the end. The next line "
                 + "or reply replaces it sooner.")]
        [Min(0f)] public float captionHoldSeconds = 30f;

        Vector3 _restPosition;
        Quaternion _restRotation;
        string[] _captionLines;
        float _captionStart, _captionLength, _captionClearAt = -1f;
        int _captionShown = -1;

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
            ShowCaption(t.Caption.Length == 0 ? null : $"{Speaker(t.line.voice)}: {t.Caption}", t.Length);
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

        /// <summary>The line is over: its caption stays up for <see cref="captionHoldSeconds"/>, then clears.</summary>
        void HoldCaption()
        {
            if (_captionLines == null) return;
            _captionClearAt = Time.time + captionHoldSeconds;
        }

        static string Speaker(Voice v) => v == Voice.None ? "Radio" : v == Voice.Dispatch ? "Dispatch" : v.ToString();

        /// <summary>Shows the text; if it's longer than <see cref="captionRows"/>, it scrolls over <paramref name="seconds"/>.</summary>
        void ShowCaption(string text, float seconds = 0f)
        {
            _captionLines = string.IsNullOrEmpty(text) ? null : Wrap(text, 40).Split('\n');
            _captionStart = Time.time;
            _captionLength = seconds;
            _captionShown = -1;
            _captionClearAt = -1f;
            if (captionText != null && _captionLines == null) captionText.text = "";
            ScrollCaption();
        }

        void ScrollCaption()
        {
            if (captionText == null || _captionLines == null) return;
            if (_captionClearAt >= 0f && Time.time >= _captionClearAt)
            {
                ShowCaption(null);
                return;
            }
            int extra = Mathf.Max(0, _captionLines.Length - captionRows);
            float f = _captionLength > 0f ? Mathf.Clamp01((Time.time - _captionStart) / _captionLength) : 0f;
            int first = Mathf.Min(extra, Mathf.FloorToInt(f * (extra + 1)));
            if (first == _captionShown) return;
            _captionShown = first;
            captionText.text = string.Join("\n", _captionLines, first, Mathf.Min(captionRows, _captionLines.Length - first));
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
