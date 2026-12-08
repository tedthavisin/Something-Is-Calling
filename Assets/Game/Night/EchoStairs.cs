using System;
using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// How the Echo comes up the stairs. <see cref="Echo"/> decides when (from 2 AM, more often the higher the insanity,
    /// and soon after the player falls for a fake's lure) and when the flashlight drives it off; this is the how.
    /// <list type="bullet">
    /// <item>It runs from the forest to the foot of the stairs and gallops up all twenty flights, loud enough to hear in
    ///   the cab (<see cref="SkinwalkerSounds"/>). Three or four times a climb it freezes on a landing, silent, then comes on.</item>
    /// <item>At a <b>locked</b> trapdoor it knocks and goes back down.</item>
    /// <item>At an <b>unlocked</b> one it bangs and scratches, then forces it open, peers up and climbs in. Standing on
    ///   the trapdoor holds it shut until it gives up; locking the bolt again sends it away; the flashlight on it drives it
    ///   back down (from anywhere on the stairs or under the hatch).</item>
    /// <item>Driven off, it runs down some flights, lurks, and comes back up; at high insanity it runs less far and comes
    ///   back sooner.</item>
    /// </list>
    /// <see cref="aggression"/> (0..1, from the insanity bar, set by Echo) makes all of it faster and harder to stop.
    /// <code>
    /// stairs.Begin();                // Echo: a visit
    /// stairs.Repel();                // Echo: the flashlight held on it long enough
    /// stairs.Finished += ...;        // back down: the body is free again
    /// stairs.GotIn += ...;           // it got into the cab
    /// </code>
    /// </summary>
    public class EchoStairs : MonoBehaviour
    {
        public enum Phase { Away, Climbing, Knocking, Retreating, Inside, Approaching, Forcing, Peeking, Lurking, Entering }

        public SkinwalkerController walker;
        [Tooltip("Empty = on the same object. Without it the footstep and knock cues below are used.")]
        public SkinwalkerSounds sounds;
        [Tooltip("Bottom to top: landings up the stairs, the last one under the trapdoor.")]
        public Transform[] path = new Transform[0];
        [Tooltip("Where it stands once it's in the cab.")]
        public Transform inside;
        public TrapdoorLock trapdoorLock;
        public HingedOpenable trapdoor;
        public Flashlight flashlight;

        [Header("Climbing")]
        [Tooltip("Visits start this many waypoints below the top. 0 = it runs in from the forest and climbs from the foot.")]
        [Min(0)] public int climbFrom = 0;
        [Tooltip("Ground speed running to the stairs, and up them (m/s), at no insanity.")]
        public float runSpeed = 4.2f;
        public float stairSpeed = 2.6f;
        [Tooltip("Landings it's sure to freeze on, silent, each climb (min/max), spread up the stairs: the steps stop, " +
                 "and the player has time to wonder where it is and to look down for it.")]
        public Vector2Int stops = new Vector2Int(3, 4);
        [Tooltip("Chance it freezes on any other landing as well.")]
        [Range(0f, 1f)] public float pauseChance = 0.05f;
        [Tooltip("How long a freeze on a landing lasts (seconds, min/max).")]
        public Vector2 landingPause = new Vector2(2f, 4.5f);
        [Tooltip("Seconds of flashlight on it before it runs (Echo counts them), at no insanity.")]
        public float repelSeconds = 1.5f;
        [Tooltip("Waypoints it runs back down when the light drives it off (there are two a flight).")]
        public int repelWaypoints = 12;
        [Tooltip("Seconds it lurks, silent, before it comes back up after being driven off.")]
        public Vector2 lurkSeconds = new Vector2(5f, 9f);

        [Header("At the hatch")]
        [Tooltip("How long it knocks at a locked trapdoor before it goes.")]
        public float knockSeconds = 5f;
        public float knockInsanity = 5f;
        public SoundCue knock;
        public SoundCue footstep;
        [Tooltip("Seconds from one group of knocks to the next at a locked trapdoor (each clip is ~1 s of knocks).")]
        public Vector2 knockGap = new Vector2(1.6f, 2.4f);
        [Tooltip("Groups of knocks on an unlocked trapdoor before it forces it open.")]
        public int bangsBeforeForcing = 3;
        public Vector2 bangGap = new Vector2(1.5f, 2.6f);
        [Tooltip("Seconds it peers up through the open hatch before it climbs in.")]
        public Vector2 peekSeconds = new Vector2(1.2f, 2.5f);
        [Tooltip("Seconds of the player standing on the trapdoor before it gives up and goes.")]
        public float holdGiveUpSeconds = 9f;
        [Tooltip("Platform-level check: the player is out on the catwalk (head outside the cab walls).")]
        public Transform cabCentre;
        [Tooltip("World box the light passes through: the stairwell's collision is one solid block, but you can see between the stairs.")]
        public Bounds seeThrough;
        public float cabHalfWidth = 3.6f;

        [Header("Insanity (at a full bar)")]
        [Tooltip("0 calm .. 1 frenzied. Echo sets it from the insanity bar.")]
        [Range(0f, 1f)] public float aggression;
        public float speedAtFull = 1.4f;
        public float repelAtFull = 2f;
        public int repelWaypointsAtFull = 4;
        [Range(0f, 1f)] public float lurkAtFull = 0.3f;
        public int bangsAtFull = 1;
        [Range(0f, 1f)] public float peekAtFull = 0.3f;
        public float holdAtFull = 2f;
        [Range(0f, 1f)] public float pausesAtFull = 0.25f;

        public Phase State { get; private set; }
        /// <summary>Back down after a visit: the body is free.</summary>
        public event Action Finished;
        /// <summary>It's in the cab.</summary>
        public event Action GotIn;

        /// <summary>The flashlight can drive it off right now.</summary>
        public bool CanBeRepelled => State == Phase.Climbing || State == Phase.Approaching || State == Phase.Knocking ||
                                     State == Phase.Forcing || State == Phase.Peeking || State == Phase.Lurking ||
                                     State == Phase.Entering;
        /// <summary>Seconds of flashlight on it before it runs, at the current insanity.</summary>
        public float RepelSeconds => repelSeconds * Mathf.Lerp(1f, repelAtFull, aggression) *
                                     (State == Phase.Entering || State == Phase.Peeking ? 0.35f : 1f); // face-first in the hatch: it can't take the light

        int _target, _retreatTo, _bangs;
        float _pauseUntil, _knockUntil, _nextKnock, _nextStep, _lurkUntil, _peekUntil, _nextScratch, _held;
        bool _moved;
        readonly System.Collections.Generic.HashSet<int> _stopAt = new System.Collections.Generic.HashSet<int>();
        RouteKind _kind;
        Bounds _hatch;
        Vector3[] _entry;
        int _entryIdx;

        void Awake()
        {
            if (walker == null) walker = GetComponentInChildren<SkinwalkerController>();
            if (sounds == null) sounds = GetComponent<SkinwalkerSounds>();
            if (trapdoor != null && trapdoor.TryGetComponent<BoxCollider>(out var box)) _hatch = box.bounds;
        }

        /// <summary>Starts a visit: it runs in from where it is (or appears a few flights down) and climbs.</summary>
        public bool Begin()
        {
            if (path.Length < 2 || State == Phase.Inside) return false;
            _held = 0f;
            _bangs = 0;
            if (climbFrom <= 0)
            {
                _target = 0;
                // too far away to run in from: start at the edge of the trees
                Vector3 foot = path[0].position;
                Vector3 off = transform.position - foot;
                off.y = 0f;
                if (off.magnitude > 40f) transform.position = Ground(foot + off.normalized * 25f);
                State = Phase.Approaching;
            }
            else
            {
                _target = Mathf.Max(1, path.Length - climbFrom);
                transform.position = path[_target - 1].position;
                State = Phase.Climbing;
            }
            PlanStops();
            Face(path[_target].position);
            Debug.Log("[Echo] On the stairs.");
            return true;
        }

        /// <summary>The light drove it off: it shrieks and runs back down.</summary>
        public void Repel()
        {
            if (!CanBeRepelled) return;
            Debug.Log("[Echo] Driven off the stairs by the light.");
            if (sounds != null) sounds.Shriek(transform.position + Vector3.up * 2f * Scale);
            int back = Mathf.RoundToInt(Mathf.Lerp(repelWaypoints, repelWaypointsAtFull, aggression));
            int from = State == Phase.Approaching ? 0 : State == Phase.Entering ? path.Length - 1 : Mathf.Min(_target, path.Length - 1);
            StartRetreat(Mathf.Max(0, from - Mathf.Max(1, back)));
        }

        /// <summary>Stops where it stands (the night is over).</summary>
        public void Halt()
        {
            if (State == Phase.Inside || State == Phase.Entering) return;
            State = Phase.Away;
            if (walker != null) walker.Stop();
            Motion(false);
        }

        void Update()
        {
            _moved = false;
            switch (State)
            {
                case Phase.Approaching: Approach(); break;
                case Phase.Climbing: Climb(); break;
                case Phase.Knocking: Knock(); break;
                case Phase.Forcing: Force(); break;
                case Phase.Peeking: Peek(); break;
                case Phase.Retreating: Retreat(); break;
                case Phase.Lurking: Lurk(); break;
                case Phase.Entering: Enter(); break;
            }
            if (State != Phase.Inside && State != Phase.Away && walker != null)
            {
                if (!_moved) walker.Stop();
                else if (Speed(_kind) > 1.5f) walker.Run();
                else walker.Walk();
            }
            // only while it's on the stairs: away, the body may be climbing a leg (EchoCatwalk drives the sounds then,
            // and a "standing still" from here every frame silenced its claws on the frame)
            if (State != Phase.Away) Motion(_moved);
        }

        // ------------------------------------------------------------------ getting there
        void Approach()
        {
            if (MoveTo(Ground(path[0].position), Speed(RouteKind.Ground), RouteKind.Ground, true))
            {
                _target = 1;
                State = Phase.Climbing;
            }
        }

        void Climb()
        {
            if (Time.time < _pauseUntil) return;   // frozen on a landing: no steps, no breath
            // caught in the light it freezes, so a beam that finds it can hold it until it runs
            if (InBeam()) return;
            if (!MoveTo(path[_target].position, Speed(RouteKind.Stairs), RouteKind.Stairs)) return;
            if (_target < path.Length - 1)
            {
                _target++;
                // waypoints come in pairs (a flight's foot, then its head): it can freeze on arriving at a landing
                if (_target % 2 == 0 && (_stopAt.Remove(_target) ||
                                         UnityEngine.Random.value < pauseChance * Mathf.Lerp(1f, pausesAtFull, aggression)))
                {
                    _pauseUntil = Time.time + UnityEngine.Random.Range(landingPause.x, landingPause.y);
                    Debug.Log($"[Echo] Frozen on the stairs at {transform.position.y:0} m.");
                }
                return;
            }
            // under the trapdoor
            if (Locked) StartKnocking();
            else StartForcing();
        }

        /// <summary>Picks the landings it will freeze on this climb: one in each stretch of the stairs above it, so the
        /// stops are spread out. Fewer as insanity rises.</summary>
        void PlanStops()
        {
            _stopAt.Clear();
            int first = Mathf.Max(2, _target + 1);
            first += first % 2;                                   // landings are the even waypoints
            int last = path.Length - 2;                           // not under the trapdoor itself
            int landings = last >= first ? (last - first) / 2 + 1 : 0;
            int n = Mathf.RoundToInt(UnityEngine.Random.Range(stops.x, stops.y + 1) * Mathf.Lerp(1f, pausesAtFull, aggression));
            n = Mathf.Min(Mathf.Max(0, n), landings);
            for (int i = 0; i < n; i++)
            {
                int from = i * landings / n, to = Mathf.Max(from, (i + 1) * landings / n - 1);
                _stopAt.Add(first + 2 * UnityEngine.Random.Range(from, to + 1));
            }
        }

        // ------------------------------------------------------------------ the hatch
        bool Locked => trapdoorLock != null && trapdoorLock.Locked || trapdoor != null && trapdoor.locked;
        float Open => trapdoor != null ? trapdoor.OpenAmount : 1f;

        void StartKnocking()
        {
            State = Phase.Knocking;
            _knockUntil = Time.time + knockSeconds;
            TaskEvents.Report(new TaskResult("Stalker", TaskOutcome.Failed, "it knocked at the locked trapdoor", knockInsanity));
        }

        void Knock()
        {
            FaceUp();
            if (Time.time >= _nextKnock) Bang(UnityEngine.Random.Range(knockGap.x, knockGap.y));
            // the lock can fail while it's there
            if (!Locked) { StartForcing(); return; }
            if (Time.time >= _knockUntil) StartRetreat(0);
        }

        void StartForcing()
        {
            State = Phase.Forcing;
            _bangs = 0;
            _nextKnock = Time.time + UnityEngine.Random.Range(0.8f, 1.6f);
            _nextScratch = Time.time + 0.2f;
        }

        void Force()
        {
            FaceUp();
            if (Locked && Open < 0.05f) { StartKnocking(); return; }     // the bolt went back on
            if (Open > 0.85f) { StartPeeking(); return; }
            if (PlayerOnHatch())
            {
                // held shut: it bangs on it, and gives up in the end
                _held += Time.deltaTime;
                if (Time.time >= _nextKnock) Bang(UnityEngine.Random.Range(bangGap.x, bangGap.y));
                if (_held >= holdGiveUpSeconds * Mathf.Lerp(1f, holdAtFull, aggression))
                {
                    Debug.Log("[Echo] The trapdoor was held shut: it gave up.");
                    if (trapdoor != null && trapdoor.IsOpen && Open < 0.5f) trapdoor.Close();
                    StartRetreat(0);
                }
                return;
            }
            if (Open > 0.02f) return;    // swinging: wait
            if (_bangs == 0 && Time.time >= _nextScratch)
            {
                if (sounds != null) sounds.Scratch(HatchPoint);
                _nextScratch = Time.time + UnityEngine.Random.Range(2.5f, 4f);
            }
            if (Time.time < _nextKnock) return;
            int needed = Mathf.RoundToInt(Mathf.Lerp(bangsBeforeForcing, bangsAtFull, aggression));
            if (_bangs >= needed && trapdoor != null)
            {
                trapdoor.locked = false;
                trapdoor.Open();
                _nextKnock = Time.time + 1.5f;
            }
            else Bang(UnityEngine.Random.Range(bangGap.x, bangGap.y));
        }

        void StartPeeking()
        {
            State = Phase.Peeking;
            _peekUntil = Time.time + UnityEngine.Random.Range(peekSeconds.x, peekSeconds.y) * Mathf.Lerp(1f, peekAtFull, aggression);
        }

        void Peek()
        {
            FaceUp();
            if (Open < 0.6f) { StartForcing(); return; }    // shut on it
            if (Time.time >= _peekUntil) StartEntering();
        }

        void Bang(float gap)
        {
            _bangs++;
            _nextKnock = Time.time + gap;
            if (sounds != null) sounds.Bang(HatchPoint);
            else Sfx.Play(knock, HatchPoint, 1f, 20f, UnityEngine.Random.Range(0.85f, 1.05f));
        }

        Vector3 HatchPoint => trapdoor != null ? (_hatch.size != Vector3.zero ? _hatch.center : trapdoor.transform.position) : transform.position;

        /// <summary>The player is standing on the trapdoor: head above the lid, within its outline.</summary>
        bool PlayerOnHatch()
        {
            var cam = Camera.main;
            if (cam == null || _hatch.size == Vector3.zero) return false;
            Vector3 p = cam.transform.position;
            const float margin = 0.2f;
            return p.x > _hatch.min.x - margin && p.x < _hatch.max.x + margin &&
                   p.z > _hatch.min.z - margin && p.z < _hatch.max.z + margin &&
                   p.y > _hatch.center.y + 0.4f && p.y < _hatch.center.y + 2.4f;
        }

        // ------------------------------------------------------------------ in
        void StartEntering()
        {
            Debug.Log("[Echo] The trapdoor was open. It's coming in.");
            State = Phase.Entering;
            var under = path[path.Length - 1].position;
            var end = inside != null ? inside.position : under + Vector3.up * 2.4f;
            _entry = new[] { Vector3.Lerp(under, end, 0.5f) + Vector3.up * 0.3f, end };
            _entryIdx = 0;
        }

        void Enter()
        {
            if (!MoveTo(_entry[_entryIdx], Speed(RouteKind.Ladder), RouteKind.Ladder)) return;
            if (++_entryIdx < _entry.Length) return;
            GetIn();
        }

        void GetIn()
        {
            Debug.Log("[Echo] It's in.");
            State = Phase.Inside;
            if (trapdoor != null) { trapdoor.locked = false; trapdoor.Open(); }
            if (inside != null) transform.SetPositionAndRotation(inside.position, inside.rotation);
            var cam = Camera.main;
            if (cam != null) Face(cam.transform.position);
            GotIn?.Invoke();
        }

        // ------------------------------------------------------------------ away
        void StartRetreat(int toWaypoint)
        {
            State = Phase.Retreating;
            _retreatTo = Mathf.Clamp(toWaypoint, 0, path.Length - 1);
            _target = Mathf.Clamp(Mathf.Min(_target, path.Length - 1), 0, path.Length - 1);
        }

        void Retreat()
        {
            if (!MoveTo(path[_target].position, Speed(RouteKind.Stairs) * 1.2f, RouteKind.Stairs)) return;
            if (_target > _retreatTo) { _target--; return; }
            if (_retreatTo > 0)
            {
                // it stops partway down and waits, then comes back up
                State = Phase.Lurking;
                _lurkUntil = Time.time + UnityEngine.Random.Range(lurkSeconds.x, lurkSeconds.y) * Mathf.Lerp(1f, lurkAtFull, aggression);
                return;
            }
            State = Phase.Away;
            if (walker != null) walker.Stop();
            Motion(false);
            Finished?.Invoke();
        }

        void Lurk()
        {
            if (Time.time < _lurkUntil) return;
            _target = Mathf.Min(_target + 1, path.Length - 1);
            State = Phase.Climbing;
        }

        // ------------------------------------------------------------------ helpers
        float Scale => transform.lossyScale.y;

        float Speed(RouteKind kind)
        {
            float boost = Mathf.Lerp(1f, speedAtFull, aggression);
            switch (kind)
            {
                case RouteKind.Ground: return runSpeed * boost;
                case RouteKind.Ladder: return 1.4f * boost;
                default: return stairSpeed * boost;
            }
        }

        static Vector3 Ground(Vector3 p)
        {
            p.y = EchoProwl.Ground(p);
            return p;
        }

        /// <summary>Moves toward the point; true once there.</summary>
        bool MoveTo(Vector3 point, float speed, RouteKind kind, bool onGround = false)
        {
            Face(point);
            Vector3 next = Vector3.MoveTowards(transform.position, point, speed * Time.deltaTime);
            if (onGround) next.y = EchoProwl.Ground(next);
            transform.position = next;
            _moved = true;
            _kind = kind;
            if (sounds == null && Time.time >= _nextStep && speed > 0f)
            {
                _nextStep = Time.time + (speed > 2f ? 0.28f : 0.55f);
                Sfx.Play(footstep, transform.position, 0.8f, 25f, UnityEngine.Random.Range(0.8f, 1f));
            }
            Vector3 d = transform.position - point;
            if (onGround) d.y = 0f;
            return d.sqrMagnitude < 0.0004f;
        }

        void Motion(bool moving)
        {
            if (sounds == null) return;
            bool hushed = State == Phase.Climbing && Time.time < _pauseUntil || State == Phase.Lurking;
            sounds.SetMotion(_kind, moving ? Speed(_kind) : 0f, moving, hushed);
        }

        void Face(Vector3 point)
        {
            var d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(d);
        }

        // under the hatch it faces up the ladder
        void FaceUp()
        {
            if (path.Length >= 2) Face(transform.position + (path[path.Length - 1].position - path[path.Length - 2].position));
        }

        /// <summary>The player is out on the catwalk (head outside the cab walls).</summary>
        public bool PlayerOnCatwalk()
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
                if (Lights(transform.position + transform.up * h * Scale)) return true;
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
                if (t.name.StartsWith("Window")) continue;     // the cab's glass: the beam goes through it
                return false;
            }
            return true;
        }

        readonly RaycastHit[] _hits = new RaycastHit[8];
    }
}
