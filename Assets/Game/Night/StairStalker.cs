using System;
using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The thing on the stairs. From 2 AM it comes up the last flights now and then (more often the higher the insanity,
    /// and soon after the player falls for a fake's lure), pausing on the landings. A flashlight beam held on it for
    /// 1.5 seconds sends it running back down. At the top it tries the trapdoor: locked, it scratches and knocks and
    /// leaves; unlocked, it gets in, and the night is over.
    /// </summary>
    public class StairStalker : MonoBehaviour
    {
        public enum Phase { Away, Climbing, Knocking, Retreating, Inside }

        public SkinwalkerController walker;
        [Tooltip("Bottom to top: landings up the stairs, the last one under the trapdoor.")]
        public Transform[] path = new Transform[0];
        [Tooltip("Where it stands once it's in the cab.")]
        public Transform inside;
        public TrapdoorLock trapdoorLock;
        public HingedOpenable trapdoor;
        public Flashlight flashlight;
        public NightDirector director;
        public EchoPool pool;
        [Tooltip("The same body's forest prowl (forest atmosphere). It has the body while this one is away.")]
        public EchoStalker prowler;

        [Header("Visits")]
        [Tooltip("In-game minute it first comes (2 AM).")]
        public int fromMinute = 120;
        [Tooltip("Real seconds between visits at Low, Mid and High insanity (± a quarter).")]
        public Vector3 visitEvery = new Vector3(80f, 60f, 40f);
        [Tooltip("A visit this many seconds after the player falls for a lure.")]
        public float afterLure = 12f;
        [Tooltip("Seconds the player has, after a fake that wants them out or the trapdoor open, to fall for it.")]
        public float lureWindow = 20f;
        [Tooltip("Visits start this many waypoints below the top.")]
        [Min(1)] public int climbFrom = 8;
        [Tooltip("Pause on each landing (seconds, min/max).")]
        public Vector2 landingPause = new Vector2(0.5f, 2.5f);

        [Header("Light")]
        [Tooltip("Seconds of flashlight on it before it runs.")]
        public float repelSeconds = 1.5f;

        [Header("At the hatch")]
        public float knockSeconds = 5f;
        public float knockInsanity = 5f;
        public SoundCue knock;
        public SoundCue footstep;
        [Tooltip("Platform-level check: the player is out on the catwalk (head outside the cab walls).")]
        public Transform cabCentre;
        [Tooltip("World box the light passes through: the stairwell's collision is one solid block, but you can see between the stairs.")]
        public Bounds seeThrough;
        public float cabHalfWidth = 3.6f;

        public Phase State { get; private set; }
        public float Exposure { get; private set; }
        /// <summary>It got in.</summary>
        public event Action Caught;

        int _target;
        float _nextVisit = -1f, _pauseUntil, _knockUntil, _nextKnock, _nextStep, _lureUntil;
        Lure _lure;
        Renderer[] _renderers;
        bool _caughtSent;

        void Awake()
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
            if (walker == null) walker = GetComponentInChildren<SkinwalkerController>();
            if (walker != null) walker.onBite.AddListener(OnBite);
            if (prowler == null) prowler = GetComponent<EchoStalker>();
            // away, it's either out in the forest (the prowler has it) or nowhere
            Show(prowler != null);
        }

        void OnEnable()
        {
            if (director != null) director.FakeHeard += OnFake;
            if (trapdoor != null) trapdoor.onOpened.AddListener(OnTrapdoorOpened);
            if (trapdoorLock != null) trapdoorLock.Changed += OnLockChanged;
        }

        void OnDisable()
        {
            if (director != null) director.FakeHeard -= OnFake;
            if (trapdoor != null) trapdoor.onOpened.RemoveListener(OnTrapdoorOpened);
            if (trapdoorLock != null) trapdoorLock.Changed -= OnLockChanged;
        }

        // ------------------------------------------------------------------ lures
        void OnFake(RadioLine fake)
        {
            if (fake.wants == Lure.None) return;
            _lure = fake.wants;
            _lureUntil = Time.time + lureWindow;
        }

        void OnTrapdoorOpened() => FellFor(Lure.Open);
        void OnLockChanged(bool locked) { if (!locked) FellFor(Lure.Open); }

        void FellFor(Lure what)
        {
            if (_lure != what || Time.time > _lureUntil) return;
            _lure = Lure.None;
            Debug.Log($"[Stalker] The player fell for it ({what}): it's coming.");
            if (State == Phase.Away && _nextVisit > Time.time + afterLure) _nextVisit = Time.time + afterLure;
        }

        // ------------------------------------------------------------------ visits
        bool NightAllows => director == null || director.BriefingDone && !director.DawnDone && director.Minute >= fromMinute;

        void Schedule()
        {
            int tier = pool != null ? pool.Tier : 0;
            float every = tier == 2 ? visitEvery.z : tier == 1 ? visitEvery.y : visitEvery.x;
            _nextVisit = Time.time + every * UnityEngine.Random.Range(0.75f, 1.25f);
        }

        /// <summary>Starts a visit now (testing, or the director).</summary>
        public void Visit()
        {
            if (path.Length < 2 || State == Phase.Inside) return;
            _target = Mathf.Max(1, path.Length - climbFrom);
            if (prowler != null) prowler.Pause();
            transform.position = path[_target - 1].position;
            Face(path[_target].position);
            Exposure = 0f;
            State = Phase.Climbing;
            Show(true);
            if (walker != null) walker.Walk();
            Debug.Log("[Stalker] On the stairs.");
        }

        void Update()
        {
            if (State == Phase.Away)
            {
                if (_lure == Lure.Out && Time.time <= _lureUntil && OnCatwalk()) FellFor(Lure.Out);
                if (!NightAllows) return;
                if (_nextVisit < 0f) Schedule();
                if (Time.time >= _nextVisit) Visit();
                return;
            }
            switch (State)
            {
                case Phase.Climbing: Climb(); break;
                case Phase.Knocking: Knock(); break;
                case Phase.Retreating: Retreat(); break;
            }
        }

        void Climb()
        {
            if (InBeam())
            {
                Exposure += Time.deltaTime;
                if (Exposure >= repelSeconds)
                {
                    Debug.Log("[Stalker] Driven off by the light.");
                    State = Phase.Retreating;
                    _target = Mathf.Max(0, _target - 1);
                    if (walker != null) walker.Run();
                    return;
                }
            }
            if (Time.time < _pauseUntil)
            {
                if (walker != null) walker.Stop();
                return;
            }
            if (walker != null) walker.Walk();
            if (!MoveTo(path[_target].position, SkinwalkerController.WalkSpeed * Scale)) return;
            if (_target < path.Length - 1)
            {
                _target++;
                _pauseUntil = Time.time + UnityEngine.Random.Range(landingPause.x, landingPause.y);
                return;
            }
            // under the trapdoor
            if (trapdoorLock != null && trapdoorLock.Locked || trapdoor != null && trapdoor.locked)
            {
                State = Phase.Knocking;
                _knockUntil = Time.time + knockSeconds;
                if (walker != null) walker.Stop();
                TaskEvents.Report(new TaskResult("Stalker", TaskOutcome.Failed, "it knocked at the locked trapdoor", knockInsanity));
            }
            else GetIn();
        }

        void Knock()
        {
            if (Time.time >= _nextKnock)
            {
                _nextKnock = Time.time + UnityEngine.Random.Range(0.6f, 1.4f);
                var at = trapdoor != null ? trapdoor.transform.position : transform.position;
                Sfx.Play(knock, at, 1f, 20f, UnityEngine.Random.Range(0.85f, 1.05f));
            }
            // the lock can fail while it's there
            if (trapdoorLock != null && !trapdoorLock.Locked && (trapdoor == null || !trapdoor.locked))
            {
                GetIn();
                return;
            }
            if (Time.time < _knockUntil) return;
            State = Phase.Retreating;
            _target = path.Length - 2;
            if (walker != null) walker.Walk();
        }

        void Retreat()
        {
            float speed = (walker != null && walker.gait > 1.5f ? SkinwalkerController.RunSpeed : SkinwalkerController.WalkSpeed) * Scale;
            if (!MoveTo(path[_target].position, speed)) return;
            if (_target > Mathf.Max(0, path.Length - climbFrom - 1))
            {
                _target--;
                return;
            }
            State = Phase.Away;
            if (walker != null) walker.Stop();
            if (prowler != null) prowler.Resume();
            else Show(false);
            Schedule();
        }

        void GetIn()
        {
            Debug.Log("[Stalker] The trapdoor was open. It's in.");
            State = Phase.Inside;
            if (prowler != null) prowler.Pause();
            if (trapdoor != null) { trapdoor.locked = false; trapdoor.Open(); }
            if (inside != null) transform.SetPositionAndRotation(inside.position, inside.rotation);
            var cam = Camera.main;
            if (cam != null) Face(cam.transform.position);
            if (walker != null) { walker.Stop(); walker.Eat(); }
            else OnBite();
        }

        void OnBite()
        {
            if (_caughtSent) return;
            _caughtSent = true;
            Caught?.Invoke();
        }

        // ------------------------------------------------------------------ helpers
        float Scale => transform.lossyScale.y;

        /// <summary>Moves toward the point; true once there.</summary>
        bool MoveTo(Vector3 point, float speed)
        {
            Face(point);
            transform.position = Vector3.MoveTowards(transform.position, point, speed * Time.deltaTime);
            if (Time.time >= _nextStep && speed > 0f)
            {
                _nextStep = Time.time + (speed > 2f ? 0.28f : 0.55f);
                Sfx.Play(footstep, transform.position, 0.8f, 25f, UnityEngine.Random.Range(0.8f, 1f));
            }
            return (transform.position - point).sqrMagnitude < 0.0004f;
        }

        void Face(Vector3 point)
        {
            var d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(d);
        }

        bool OnCatwalk()
        {
            var cam = Camera.main;
            if (cam == null || cabCentre == null) return false;
            var d = cam.transform.position - cabCentre.position;
            return Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.z)) > cabHalfWidth && d.y > -0.5f;
        }

        /// <summary>The flashlight is on, pointed at it, and nothing's in between.</summary>
        public bool InBeam()
        {
            if (flashlight == null || !flashlight.IsOn || flashlight.beam == null) return false;
            // lit if any of its head, chest or legs is in the cone with nothing in between (the tower frame is full of beams)
            foreach (float h in BodyHeights)
                if (Lights(transform.position + Vector3.up * h * Scale)) return true;
            return false;
        }

        static readonly float[] BodyHeights = { 1.6f, 1.1f, 0.5f };

        bool Lights(Vector3 point)
        {
            var beam = flashlight.beam;
            Vector3 to = point - beam.transform.position;
            if (to.magnitude > beam.range) return false;
            if (Vector3.Angle(beam.transform.forward, to) > beam.spotAngle * 0.5f) return false;
            int n = Physics.RaycastNonAlloc(beam.transform.position, to.normalized, _hits, to.magnitude - 0.2f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var t = _hits[i].collider.transform;
                if (t.IsChildOf(transform) || t.IsChildOf(flashlight.transform)) continue;
                if (seeThrough.size != Vector3.zero && seeThrough.Contains(_hits[i].point)) continue;
                return false;
            }
            return true;
        }

        readonly RaycastHit[] _hits = new RaycastHit[8];

        void Show(bool shown)
        {
            if (_renderers == null) return;
            foreach (var r in _renderers) if (r != null) r.enabled = shown;
        }
    }
}
