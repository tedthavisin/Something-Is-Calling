using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace SomethingIsCalling
{
    /// <summary>
    /// Placeholder clock for the night: shows in-game time on a <see cref="TMP_Text"/>, from 12:00 AM to 6:00 AM over
    /// <see cref="nightLength"/> real seconds (600 s by default, so about 100 s per in-game hour, as in the radio
    /// script). It stops at dawn.
    /// <code>
    /// NightClock.Instance.onHour.AddListener(hour => PlayDispatchCall(hour));   // 1..6 (1 AM .. 6 AM)
    /// NightClock.Instance.onDawn.AddListener(StartEnding);
    /// clock.runOnStart = false; ... clock.StartNight();                         // e.g. after Ruth's briefing
    /// </code>
    /// </summary>
    public class NightClock : MonoBehaviour
    {
        public static NightClock Instance { get; private set; }

        [Tooltip("The text the time is written to.")]
        public TMP_Text display;

        [Tooltip("Hour the night starts at, 0-23 (0 is 12 AM).")]
        [Range(0, 23)] public int startHour = 0;
        [Tooltip("In-game hours until dawn.")]
        [Range(1, 12)] public int nightHours = 6;
        [Tooltip("Real seconds the whole night takes.")]
        [Min(1f)] public float nightLength = 600f;
        [Tooltip("Start the clock as soon as the scene starts. Turn off to start it yourself with StartNight().")]
        public bool runOnStart = true;

        [Tooltip("Raised when the clock reaches a new hour, with the hour of the day (0-23).")]
        public UnityEvent<int> onHour = new UnityEvent<int>();
        [Tooltip("Raised once when the clock reaches the end of the night.")]
        public UnityEvent onDawn = new UnityEvent();

        /// <summary>Real seconds since the night started.</summary>
        public float Elapsed { get; private set; }
        public bool Running { get; private set; }
        public bool IsDawn => Elapsed >= nightLength;
        /// <summary>In-game minutes since the start of the night.</summary>
        public int MinutesIntoNight => Mathf.FloorToInt(Mathf.Clamp01(Elapsed / nightLength) * nightHours * 60f);
        /// <summary>Hour of the day, 0-23.</summary>
        public int Hour => (startHour + MinutesIntoNight / 60) % 24;
        public int Minute => MinutesIntoNight % 60;

        int _shownMinutes = -1;

        public void StartNight() => Running = !IsDawn;
        public void Pause() => Running = false;

        /// <summary>Moves the clock to this many real seconds into the night (for testing). Skipped hours don't raise onHour.</summary>
        public void JumpTo(float elapsed)
        {
            Elapsed = Mathf.Clamp(elapsed, 0f, nightLength);
            Refresh();
        }

        public void ResetNight()
        {
            Elapsed = 0f;
            Running = false;
            Refresh();
        }

        /// <summary>"12:00 AM" style, with a smaller AM/PM.</summary>
        public static string Format(int hour, int minute)
        {
            int h12 = hour % 12 == 0 ? 12 : hour % 12;
            return $"{h12}:{minute:00}<size=45%> {(hour < 12 ? "AM" : "PM")}</size>";
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
                Debug.LogWarning($"More than one NightClock in the scene; using the one on '{name}'.", this);
            Instance = this;
            Refresh();
        }

        void Start()
        {
            if (runOnStart) StartNight();
        }

        void Update()
        {
            if (!Running) return;
            int before = MinutesIntoNight / 60;
            Elapsed = Mathf.Min(Elapsed + Time.deltaTime, nightLength);
            Refresh();
            if (MinutesIntoNight / 60 != before) onHour.Invoke(Hour);
            if (IsDawn)
            {
                Running = false;
                onDawn.Invoke();
            }
        }

        void Refresh()
        {
            if (display == null || MinutesIntoNight == _shownMinutes) return;
            _shownMinutes = MinutesIntoNight;
            display.text = Format(Hour, Minute);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
