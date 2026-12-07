using System.Collections.Generic;
using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Fakes the Echo plays because of something the player did, not from the pool (RadioScript_v2.md, "The Echo's
    /// taunts"). Each plays once a night, only when the channel is clear and no call is due soon.
    /// <list type="bullet">
    /// <item><b>The stove</b>: he looks at it from close by while it burns low, at Mid insanity or higher, and the Echo
    /// tells him so (it can see him).</item>
    /// <item><b>The ignored chain</b>: from the second fake he lets play out, each one he ignores brings the next line,
    /// getting closer: stopped answering, I'll come up, I'm on the stairs (footsteps follow), and, in his own voice, I'm
    /// under the floor (knocking on the trapdoor follows).</item>
    /// </list>
    /// </summary>
    public class EchoTaunts : MonoBehaviour
    {
        public NightDirector director;
        public RadioController radio;
        [Tooltip("For its insanity tier.")]
        public EchoPool pool;
        public Hallucinations visions;

        [Header("The stove")]
        public WoodStove stove;
        public RadioLine stoveLine;
        [Tooltip("Fire level (0 to 1) below which it counts as low.")]
        [Range(0f, 1f)] public float stoveLow = 0.3f;
        [Tooltip("He has to be this close to it, in metres...")]
        [Min(0f)] public float stoveRange = 2.6f;
        [Tooltip("...looking within this many degrees of it...")]
        [Range(1f, 60f)] public float stoveAngle = 20f;
        [Tooltip("...for this many seconds.")]
        [Min(0f)] public float stoveLookFor = 0.8f;
        [Tooltip("Lowest insanity tier (0 Low, 1 Mid, 2 High) it says this at.")]
        [Range(0, 2)] public int stoveFromTier = 1;

        [Header("The ignored chain")]
        public List<RadioLine> chain = new List<RadioLine>();
        [Tooltip("The chain starts with this many fakes let play out.")]
        [Min(1)] public int startAfter = 2;
        [Tooltip("Real seconds after the ignored fake ends before the next chain line.")]
        public Vector2 chainDelay = new Vector2(6f, 11f);
        [Tooltip("Chain step after which footsteps come up the stairs (-1: none).")]
        public int footstepsAfter = 2;
        [Tooltip("Chain step after which something knocks on the trapdoor (-1: none).")]
        public int knocksAfter = 3;

        [Tooltip("Never within this many real seconds of a real call being due.")]
        [Min(0f)] public float clearOfCalls = 20f;

        public int Ignored { get; private set; }
        public int ChainPlayed { get; private set; }
        public bool StoveSaid { get; private set; }

        RadioLine _queued;
        float _queuedAt;
        float _lookingSince = -1f;

        void OnEnable()
        {
            if (director == null) return;
            director.FakeIgnored += OnIgnored;
            director.FakeHeard += OnHeard;
        }

        void OnDisable()
        {
            if (director == null) return;
            director.FakeIgnored -= OnIgnored;
            director.FakeHeard -= OnHeard;
        }

        bool Mine(RadioLine line) => line == stoveLine || chain.Contains(line);

        void OnIgnored(RadioLine fake)
        {
            if (Mine(fake)) return;           // its own taunts don't move the chain on
            Ignored++;
            int step = Ignored - startAfter;
            if (step < 0 || step >= chain.Count || step != ChainPlayed || _queued != null) return;
            _queued = chain[step];
            _queuedAt = Time.time + Random.Range(chainDelay.x, chainDelay.y);
        }

        void OnHeard(RadioLine fake)
        {
            int step = chain.IndexOf(fake);
            if (step < 0 || visions == null) return;
            if (step == footstepsAfter) visions.Play(Hallucinations.Kind.Footsteps);
            else if (step == knocksAfter) visions.Play(Hallucinations.Kind.Knocks);
        }

        void Update()
        {
            if (director == null || radio == null || !director.BriefingDone || director.DawnDone || Ended) return;
            WatchStove();
            if (_queued != null && Time.time >= _queuedAt && Clear() && director.PlayFake(_queued, false))
            {
                Debug.Log($"[Echo] Taunt: {_queued.id} ({Ignored} ignored).");
                _queued = null;
                ChainPlayed++;
            }
        }

        void WatchStove()
        {
            if (StoveSaid || stoveLine == null || stove == null || pool == null || pool.Tier < stoveFromTier) return;
            var cam = Camera.main;
            if (cam == null || stove.FireLevel >= stoveLow) { _lookingSince = -1f; return; }
            var head = cam.transform;
            var to = stove.transform.position + Vector3.up * 0.4f - head.position;
            bool looking = to.magnitude <= stoveRange && Vector3.Angle(head.forward, to) <= stoveAngle;
            if (!looking) { _lookingSince = -1f; return; }
            if (_lookingSince < 0f) _lookingSince = Time.time;
            if (Time.time - _lookingSince < stoveLookFor || !Clear()) return;
            if (!director.PlayFake(stoveLine, false)) return;
            StoveSaid = true;
            Debug.Log("[Echo] Taunt: the stove.");
        }

        bool Clear() => Power.On && !radio.Busy && director.SecondsToNextCall() >= clearOfCalls;

        static bool Ended => NightOutcome.Instance != null && NightOutcome.Instance.Result != NightOutcome.Ending.None;

        /// <summary>Testing: queue the next chain line now, as if he'd ignored enough fakes.</summary>
        public void QueueNext()
        {
            if (ChainPlayed >= chain.Count) return;
            _queued = chain[ChainPlayed];
            _queuedAt = Time.time;
        }
    }
}
