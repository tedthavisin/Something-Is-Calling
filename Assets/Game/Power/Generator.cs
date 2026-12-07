using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The petrol generator on the catwalk. It powers the cab's lights and the radio (<see cref="Power"/>). While it
    /// runs, ice builds on it; heavily iced it sputters, and frozen solid it stalls. Knock the ice off with the mallet
    /// (<see cref="Knock"/>), then pull the starter cord (<see cref="Pull"/>) until it catches.
    /// Desktop: <b>E</b> with the mallet knocks off ice; <b>E</b> without it (or with no ice left) pulls the cord.
    /// VR: swing the mallet into the ice, and grab the starter handle and yank it.
    /// </summary>
    public class Generator : MonoBehaviour, IInteractable
    {
        [Header("Ice (0 = clear, 1 = frozen solid)")]
        [Range(0f, 1f)] public float ice;
        [Tooltip("Seconds from clear to frozen solid while running.")]
        [Min(1f)] public float freezeSeconds = 250f;
        [Tooltip("From this much ice the engine misses and the lights flicker.")]
        [Range(0f, 1f)] public float sputterFrom = 0.75f;
        [Tooltip("The engine won't catch with more ice than this on it.")]
        [Range(0f, 1f)] public float restartBelowIce = 0.25f;

        [Header("Restarting")]
        [Min(1)] public int minPulls = 1;
        [Min(1)] public int maxPulls = 3;
        [Tooltip("Dead longer than this, it takes one more pull.")]
        public float coldAfterSeconds = 60f;

        [Header("Letting it freeze")]
        [Tooltip("Insanity change reported (as a failed task) each time it stalls.")]
        public float onStall = 10f;
        [Tooltip("Each stall after the first costs this many times the one before.")]
        [Min(1f)] public float repeatGrowth = 1.35f;

        [Header("Keeping clear of the stove")]
        [Tooltip("The stove whose fire it keeps its distance from. Empty = found in the scene.")]
        public WoodStove stove;
        [Tooltip("The generator freezes up at least this many real seconds after the stove needs wood, so the two " +
                 "never need the player at once: while they'd come due closer together, the ice grows slower.")]
        [Min(0f)] public float gapFromStove = 45f;
        [Tooltip("How fast the ice grows while it's holding back for the stove (1 = normal).")]
        [Range(0.05f, 1f)] public float holdBackRate = 0.35f;

        /// <summary>Times it has stalled tonight.</summary>
        public int Stalls { get; private set; }
        /// <summary>Real seconds until it stalls, at the normal rate (infinite while it's stopped).</summary>
        public float SecondsLeft => Running ? (1f - ice) * freezeSeconds : float.PositiveInfinity;

        [Header("Parts")]
        public GeneratorIce iceShell;
        public StarterCord starter;
        public EngineHum engine;
        [Tooltip("Shakes while the engine runs.")]
        public Transform shakeBody;
        public float shakeAmount = 0.0012f;

        [Header("Sounds")]
        public SoundCue knockSound;
        public SoundCue clearSound;
        public SoundCue pullSound;
        public SoundCue catchSound;

        public const string TaskId = "Generator";

        public bool Running { get; private set; } = true;
        public float Ice => ice;
        public bool Sputtering => Running && ice >= sputterFrom;
        public int IceChunks => iceShell != null ? iceShell.ChunkCount : 8;
        /// <summary>Pulls it takes to start right now (counting those already made since it stalled).</summary>
        public int PullsNeeded => _pullsNeeded + (Time.time - _stalledAt > coldAfterSeconds ? 1 : 0);
        public int PullsMade => _pulls;

        int _pullsNeeded, _pulls;
        float _stalledAt;
        Vector3 _shakeHome;
        Vector3 Centre => transform.position + Vector3.up * 0.25f;

        public string Prompt
        {
            get
            {
                bool mallet = HeldItem.DesktopHeld is IceMallet;
                if (mallet && ice > 0f) return "Knock the ice off";
                if (!Running) return ice > restartBelowIce ? "Pull the starter cord (it's iced up)" : "Pull the starter cord";
                if (mallet) return "No ice on the generator";
                return ice >= 1f / IceChunks ? "Iced up: knock it off with the hammer" : "Generator";
            }
        }

        void Awake()
        {
            if (shakeBody != null) _shakeHome = shakeBody.localPosition;
            Running = ice < 1f;
            _stalledAt = Time.time;
            _pullsNeeded = Random.Range(minPulls, maxPulls + 1);
        }

        void OnEnable() => Apply();

        void OnDisable()
        {
            // the cab isn't left dark if the generator is removed or the scene unloads
            Power.Set(true);
            Power.SetSputter(0f);
        }

        public void Interact()
        {
            var mallet = HeldItem.DesktopHeld as IceMallet;
            if (mallet != null && ice > 0f) mallet.Swing(this);
            else if (!Running && starter != null) starter.PullOnce();
            else if (!Running) Pull();
        }

        /// <summary>One mallet blow: the outermost layer of ice falls off. False if there was no ice.</summary>
        public bool Knock()
        {
            if (ice <= 0f) return false;
            // the outermost visible layer comes off; a glaze too thin to show yet is just brushed away
            int shown = Mathf.Clamp(Mathf.FloorToInt(ice * IceChunks + 1e-4f), 0, IceChunks);
            ice = shown > 0 ? (shown - 1f) / IceChunks : 0f;
            if (shown > 0 && iceShell != null) iceShell.KnockOff(shown - 1);
            Sfx.Play(ice <= 0f ? clearSound : knockSound, Centre, 1f, 14f);
            Apply();
            return true;
        }

        /// <summary>One pull of the starter cord. True if the engine started.</summary>
        public bool Pull()
        {
            if (Running) return false;
            Sfx.Play(pullSound, Centre, 1f, 12f);
            if (ice > restartBelowIce)
            {
                if (engine != null) engine.Cough(2);
                return false;
            }
            _pulls++;
            if (_pulls < PullsNeeded)
            {
                if (engine != null) engine.Cough();
                return false;
            }
            StartEngine();
            return true;
        }

        void StartEngine()
        {
            Running = true;
            Sfx.Play(catchSound, Centre, 1f, 14f);
            Apply();
        }

        void Stall()
        {
            Running = false;
            ice = 1f;
            _stalledAt = Time.time;
            _pulls = 0;
            _pullsNeeded = Random.Range(minPulls, maxPulls + 1);
            if (engine != null) engine.Cough(4);
            Apply();
            float cost = onStall * Mathf.Pow(repeatGrowth, Stalls);
            Stalls++;
            TaskEvents.Report(new TaskResult(TaskId, TaskOutcome.Failed,
                Stalls > 1 ? $"let the generator freeze ({Stalls} times)" : "let the generator freeze", cost));
        }

        void Update()
        {
            if (Running && !NightClock.Holding)     // no ice during the briefing
            {
                ice = Mathf.Min(1f, ice + Time.deltaTime / freezeSeconds * Pace());
                if (ice >= 1f) Stall();
            }
            Apply();
        }

        /// <summary>
        /// 1, or <see cref="holdBackRate"/> while it would come due within <see cref="gapFromStove"/> seconds of the
        /// stove (either side): the generator drifts back until it's due well after the fire needs wood. Not once it's
        /// sputtering (the player's been warned) or while the fire is out.
        /// </summary>
        float Pace()
        {
            if (gapFromStove <= 0f || ice >= sputterFrom) return 1f;
            if (stove == null) stove = FindAnyObjectByType<WoodStove>();
            if (stove == null || !stove.IsLit) return 1f;
            float mine = (1f - ice) * freezeSeconds;
            return Mathf.Abs(mine - stove.SecondsLeft) < gapFromStove ? holdBackRate : 1f;
        }

        void Apply()
        {
            float sputter = Running ? Mathf.InverseLerp(sputterFrom, 1f, ice) : 0f;
            Power.Set(Running);
            Power.SetSputter(sputter);
            if (engine != null)
            {
                engine.Running = Running;
                engine.sputter = sputter;
            }
            if (shakeBody != null)
                shakeBody.localPosition = Running
                    ? _shakeHome + Random.insideUnitSphere * shakeAmount * (1f + sputter * 2f)
                    : _shakeHome;
        }

        /// <summary>For tests and debugging: stall or start it now.</summary>
        public void ForceRunning(bool run)
        {
            if (run) { ice = Mathf.Min(ice, restartBelowIce); StartEngine(); }
            else Stall();
        }
    }
}
