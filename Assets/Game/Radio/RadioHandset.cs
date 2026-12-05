using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The microphone and the radio's sounds. Lifting the microphone answers; putting it back hangs up.
    /// Desktop: <b>E</b> on the radio. VR: call <see cref="GrabStarted"/> and <see cref="GrabEnded"/> from the grab events.
    /// </summary>
    public class RadioHandset : HeldItem, IInteractable
    {
        public RadioController radio;

        [Header("Cord")]
        public Transform cordJack;
        public Transform cordSocket;
        public LineRenderer cord;
        [Min(0f)] public float cordSag = 0.12f;
        [Tooltip("Desktop: walking further than this from the radio puts the microphone back.")]
        public float cordReach = 2.2f;

        [Header("Sound")]
        [Tooltip("On the radio's speaker. The voice line and static have their own sources: pooled voices can be stolen.")]
        public AudioSource voiceSource;
        public AudioSource staticSource;
        public SoundCue ring;
        [Min(0.5f)] public float ringEvery = 2.6f;
        public SoundCue lift;
        public SoundCue putBack;

        [Tooltip("Shows the caption of calls that have no voice clip yet.")]
        public TextMesh captionText;

        Vector3 _restPosition;
        Quaternion _restRotation;
        bool _ringing;
        float _nextRing;
        AudioSource _ringVoice;

        protected override bool FillsHands => false;
        protected override Transform Leash => cordJack;
        protected override float LeashLength => cordReach;

        public string Prompt => radio == null ? "Radio"
            : radio.OffHook ? "Hang up the microphone"
            : radio.State == RadioState.Ringing ? "Answer the radio" : "Pick up the microphone";

        protected override void Awake()
        {
            base.Awake();
            _restPosition = transform.localPosition;
            _restRotation = transform.localRotation;
            ShowCaption(null);
        }

        void OnEnable()
        {
            if (radio == null) return;
            radio.RingStarted += OnRingStarted;
            radio.RingStopped += OnRingStopped;
            radio.MessageStarted += OnMessageStarted;
            radio.MessageStopped += OnMessageStopped;
            radio.Resolved += OnResolved;
            radio.PowerChanged += OnPowerChanged;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (radio == null) return;
            radio.RingStarted -= OnRingStarted;
            radio.RingStopped -= OnRingStopped;
            radio.MessageStarted -= OnMessageStarted;
            radio.MessageStopped -= OnMessageStopped;
            radio.Resolved -= OnResolved;
            radio.PowerChanged -= OnPowerChanged;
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

        void Update()
        {
            if (!_ringing || Time.time < _nextRing || radio != null && !radio.Powered) return;
            _nextRing = Time.time + ringEvery;
            _ringVoice = Sfx.Play(ring, Speaker, 1f, 40f, 1f, 3f);
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            DrawCord();
        }

        void DrawCord()
        {
            if (cord == null || cordJack == null || cordSocket == null) return;
            CordLine.Draw(cord, cordJack.position, cordSocket.position, cordJack.forward * 0.07f, cordSag);
        }

        Vector3 Speaker => voiceSource != null ? voiceSource.transform.position : transform.position;

        void OnRingStarted(RadioCall call)
        {
            _ringing = true;
            _nextRing = Time.time;
        }

        void OnRingStopped(RadioCall call)
        {
            _ringing = false;
            if (_ringVoice != null) _ringVoice.Stop();
            _ringVoice = null;
        }

        void OnMessageStarted(RadioCall call)
        {
            if (staticSource != null) staticSource.Play();
            if (voiceSource != null && call.voice != null)
            {
                voiceSource.clip = call.voice;
                voiceSource.Play();
            }
            ShowCaption(call.voice == null ? call.caption : null);
        }

        void OnMessageStopped()
        {
            if (staticSource != null) staticSource.Stop();
            if (voiceSource != null) voiceSource.Stop();
            ShowCaption(null);
        }

        void OnResolved(RadioCall call, TaskResult result) => OnMessageStopped();

        // the controller raises RingStopped/MessageStopped too; this catches a ring sound already playing
        void OnPowerChanged(bool on)
        {
            if (on) return;
            if (_ringVoice != null) _ringVoice.Stop();
            _ringVoice = null;
        }

        void ShowCaption(string text)
        {
            if (captionText == null) return;
            captionText.text = string.IsNullOrEmpty(text) ? "" : Wrap(text, 34);
        }

        static string Wrap(string text, int width)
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
