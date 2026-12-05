using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The microphone and the radio's sounds. Lifting the microphone answers; putting it back hangs up.
    /// Desktop: <b>E</b> on the radio. VR: call <see cref="GrabStarted"/> and <see cref="GrabEnded"/> from the grab events.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class RadioHandset : MonoBehaviour, IInteractable
    {
        public RadioController radio;

        [Header("Cord")]
        public Transform cordJack;
        public Transform cordSocket;
        public LineRenderer cord;
        [Min(0f)] public float cordSag = 0.12f;
        [Tooltip("Desktop: walking further than this from the radio puts the microphone back.")]
        public float cordReach = 2.2f;

        [Header("Desktop hold, relative to the camera")]
        public Vector3 holdPosition = new Vector3(0.17f, -0.13f, 0.36f);
        public Vector3 holdRotation = new Vector3(0f, 18f, 0f);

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
        Collider _collider;
        Camera _holder;
        bool _ringing;
        int _grabs;
        float _nextRing;
        AudioSource _ringVoice;

        public bool IsHeld => _grabs > 0 || _holder != null;

        public string Prompt => radio == null ? "Radio"
            : radio.OffHook ? "Hang up the microphone"
            : radio.State == RadioState.Ringing ? "Answer the radio" : "Pick up the microphone";

        void Awake()
        {
            _restPosition = transform.localPosition;
            _restRotation = transform.localRotation;
            _collider = GetComponent<Collider>();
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
        }

        void OnDisable()
        {
            if (radio == null) return;
            radio.RingStarted -= OnRingStarted;
            radio.RingStopped -= OnRingStopped;
            radio.MessageStarted -= OnMessageStarted;
            radio.MessageStopped -= OnMessageStopped;
            radio.Resolved -= OnResolved;
        }

        /// <summary>Desktop: toggles the microphone in and out of the player's hand.</summary>
        public void Interact()
        {
            // in VR the microphone is picked up by grabbing it, not by pointing and pulling the trigger
            if (radio == null || _grabs > 0 || PlayerModeSwitch.VrActive) return;
            if (_holder != null) { PutBack(); return; }
            _holder = Camera.main;
            if (_holder == null) return;
            if (_collider != null) _collider.enabled = false;   // don't block the interaction ray while held
            Lift();
        }

        public void GrabStarted()
        {
            if (radio == null || ++_grabs > 1) return;      // the second hand taking hold changes nothing
            _holder = null;
            Lift();
        }

        public void GrabEnded()
        {
            if (_grabs == 0 || --_grabs > 0) return;
            PutBack();
        }

        void Lift()
        {
            Sfx.Play(lift, transform.position, 1f, 8f);
            radio.PickUp();
        }

        void PutBack()
        {
            _holder = null;
            if (_collider != null) _collider.enabled = true;
            Rest();
            Sfx.Play(putBack, transform.position, 1f, 8f);
            radio.HangUp();
        }

        void Rest()
        {
            transform.localPosition = _restPosition;
            transform.localRotation = _restRotation;
        }

        void Update()
        {
            if (!_ringing || Time.time < _nextRing) return;
            _nextRing = Time.time + ringEvery;
            _ringVoice = Sfx.Play(ring, Speaker, 1f, 40f, 1f, 3f);
        }

        void LateUpdate()
        {
            if (_holder != null)
            {
                var cam = _holder.transform;
                transform.SetPositionAndRotation(cam.TransformPoint(holdPosition), cam.rotation * Quaternion.Euler(holdRotation));
                if (!_holder.isActiveAndEnabled || cordJack != null
                    && Vector3.Distance(cam.position, cordJack.position) > cordReach) PutBack();
            }
            else if (_grabs == 0) Rest();    // a released grab always ends up back on the clip
            DrawCord();
        }

        void DrawCord()
        {
            if (cord == null || cordJack == null || cordSocket == null) return;
            Vector3 a = cordJack.position, b = cordSocket.position;
            Vector3 down = Vector3.down * cordSag;
            Vector3 c1 = a + cordJack.forward * 0.07f + down, c2 = b + down;
            int n = cord.positionCount;
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f), u = 1f - t;
                cord.SetPosition(i, u * u * u * a + 3f * u * u * t * c1 + 3f * u * t * t * c2 + t * t * t * b);
            }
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
