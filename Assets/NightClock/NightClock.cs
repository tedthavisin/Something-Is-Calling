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
        [Tooltip("Before the night starts (during the briefing) the clock shows the last minutes before startHour, " +
                 "from this many minutes before it, one minute per preNightMinuteSeconds, stopping a minute short.")]
        [Range(0, 30)] public int preNightMinutes = 4;
        [Min(1f)] public float preNightMinuteSeconds = 30f;

        [Tooltip("Raised when the clock reaches a new hour, with the hour of the day (0-23).")]
        public UnityEvent<int> onHour = new UnityEvent<int>();
        [Tooltip("Raised once when the clock reaches the end of the night.")]
        public UnityEvent onDawn = new UnityEvent();

        /// <summary>Real seconds since the night started.</summary>
        public float Elapsed { get; private set; }
        public bool Running { get; private set; }
        public bool IsDawn => Elapsed >= nightLength;
        /// <summary>The night hasn't started yet (e.g. Ruth's briefing): time-based chores wait for it.</summary>
        public bool BeforeNight => !_started && Elapsed <= 0f;
        /// <summary>True when there is a clock and it hasn't started: stove, generator and the like hold still.</summary>
        public static bool Holding => Instance != null && Instance.BeforeNight;
        /// <summary>In-game minutes since the start of the night.</summary>
        public int MinutesIntoNight => Mathf.FloorToInt(Mathf.Clamp01(Elapsed / nightLength) * nightHours * 60f);
        /// <summary>Hour of the day, 0-23.</summary>
        public int Hour => (startHour + MinutesIntoNight / 60) % 24;
        public int Minute => MinutesIntoNight % 60;

        int _shownMinutes = int.MinValue;
        bool _started;

        public void StartNight()
        {
            Running = !IsDawn;
            _started = true;
            Refresh();
        }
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
            _started = false;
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
            if (!Running)
            {
                if (BeforeNight) Refresh();
                return;
            }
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
            if (display == null) return;
            // before the night: a few minutes to midnight, counting up (shown as negative minutes)
            int shown = BeforeNight && preNightMinutes > 0
                ? -preNightMinutes + Mathf.Min(preNightMinutes - 1,
                      Mathf.FloorToInt(Time.timeSinceLevelLoad / Mathf.Max(1f, preNightMinuteSeconds)))
                : MinutesIntoNight;
            if (shown == _shownMinutes) return;
            _shownMinutes = shown;
            int total = ((startHour * 60 + shown) % (24 * 60) + 24 * 60) % (24 * 60);
            display.text = Format(total / 60, total % 60);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
