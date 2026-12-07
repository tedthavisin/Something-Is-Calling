using LookoutTower;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SomethingIsCalling
{
    /// <summary>
    /// The replies offered after a call, on a monitor beside the radio, with the time left to answer. On the desktop
    /// a reply is picked with the microphone lifted: <b>1</b>–<b>3</b> (or <b>E</b> on a row). In VR there's no need to
    /// lift it: point at a row and pull the trigger (the row lights up while pointed at), or touch it. Between calls it shows the radio's standing replies (what the
    /// player saw, while Ruth waits for a report), with no time limit.
    /// </summary>
    public class ReplyPanel : MonoBehaviour
    {
        public RadioController radio;
        public ReplyButton[] rows = new ReplyButton[3];
        [Tooltip("Says how to answer.")]
        public TextMesh header;
        [Tooltip("Shrinks as the time to answer runs out (scaled on X).")]
        public Transform timerBar;
        [Tooltip("Everything shown only while replies are up.")]
        public GameObject body;
        [Tooltip("The rule between the captions and the replies on the monitor: only there while replies are up, so " +
                 "the captions can use the whole screen the rest of the time. Empty = the monitor's Divider.")]
        public GameObject divider;
        public RadioHaptics haptics;
        public SoundCue picked;
        public SoundCue refused;

        InputAction[] _keys;
        float _barWidth = 1f, _nagUntil;
        bool _standingShown;

        void Awake()
        {
            if (timerBar != null) _barWidth = timerBar.localScale.x;
            if (divider == null) divider = transform.Find("Monitor/Divider")?.gameObject;
            Show(false);
        }

        void OnEnable()
        {
            _keys = new InputAction[rows.Length];
            for (int i = 0; i < _keys.Length; i++)
            {
                _keys[i] = new InputAction("Reply" + (i + 1), InputActionType.Button, $"<Keyboard>/{i + 1}");
                _keys[i].AddBinding($"<Keyboard>/numpad{i + 1}");
                _keys[i].Enable();
            }
            if (radio == null) return;
            radio.RepliesOffered += OnOffered;
            radio.RepliesClosed += OnClosed;
        }

        void OnDisable()
        {
            if (_keys != null) foreach (var k in _keys) k.Dispose();
            _keys = null;
            if (radio == null) return;
            radio.RepliesOffered -= OnOffered;
            radio.RepliesClosed -= OnClosed;
        }

        void OnOffered(Transmission t)
        {
            _standingShown = false;
            Fill(t.replies);
            Show(true);
            if (haptics != null) haptics.Pulse();
        }

        void Fill(System.Collections.Generic.IReadOnlyList<RadioLine> replies)
        {
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i] == null) continue;
                var reply = i < replies.Count ? replies[i] : null;
                rows[i].gameObject.SetActive(reply != null);
                if (reply != null) rows[i].Set(i, reply);
            }
        }

        void OnClosed() => Show(false);

        /// <summary>Shows the standing replies while they can be said, and hides them when they can't.</summary>
        void UpdateStanding()
        {
            bool up = radio.StandingUp;
            if (up == _standingShown) return;
            _standingShown = up;
            if (up)
            {
                Fill(radio.Standing);
                if (timerBar != null)
                {
                    var s = timerBar.localScale;
                    s.x = _barWidth;
                    timerBar.localScale = s;
                }
            }
            if (radio.State != RadioState.AwaitingReply) Show(up);
        }

        /// <summary>Whether the replies are on the screen (the captions keep to the top of it while they are).</summary>
        public bool Showing => body != null && body.activeSelf;

        void Show(bool shown)
        {
            if (body != null) body.SetActive(shown);
            if (divider != null) divider.SetActive(shown);
        }

        /// <summary>Says the reply on this row, if the microphone is lifted. Returns whether it was said.</summary>
        public bool Pick(int index)
        {
            if (radio == null || radio.State != RadioState.AwaitingReply && !radio.StandingUp) return false;
            var row = index >= 0 && index < rows.Length ? rows[index] : null;
            var at = row != null ? row.transform.position : transform.position;
            if (!radio.Pick(index))
            {
                Sfx.Play(refused, at, 1f, 6f);
                _nagUntil = Time.time + 2f;      // the header says to lift the microphone
                return false;
            }
            Sfx.Play(picked, at, 1f, 6f);
            if (haptics != null) haptics.Pulse();
            return true;
        }

        void Update()
        {
            if (radio == null) return;
            UpdateStanding();
            bool standing = radio.StandingUp;
            if (radio.State != RadioState.AwaitingReply && !standing) return;
            for (int i = 0; i < _keys.Length; i++)
                if (_keys[i].WasPressedThisFrame()) Pick(i);
            if (timerBar != null && !standing)
            {
                var s = timerBar.localScale;
                s.x = _barWidth * Mathf.Clamp01(radio.TimeLeft / radio.replyWindow);
                timerBar.localScale = s;
            }
            if (header != null)
                header.text = !radio.CanTalk
                    ? (Time.time < _nagUntil ? "LIFT THE MICROPHONE FIRST" : standing ? "Lift the microphone to report" : "Lift the microphone to answer")
                    : standing ? (PlayerModeSwitch.VrActive ? "Point at what you saw and pull the trigger" : "Press 1, 2 or 3 to report what you saw")
                    : PlayerModeSwitch.VrActive ? "Point at a reply and pull the trigger" : "Press 1, 2 or 3 to say it";
        }
    }
}
