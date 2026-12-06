using System;
using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// How the Echo comes up the stairs. <see cref="Echo"/> decides when (from 2 AM, more often the higher the insanity,
    /// and soon after the player falls for a fake's lure) and when the flashlight drives it off; this is the how. It
    /// climbs the last flights, pausing on the landings. At the top it tries the trapdoor: locked, it scratches and
    /// knocks and goes back down; unlocked, it gets in.
    /// <code>
    /// stairs.Begin();                // Echo: a visit
    /// stairs.Repel();                // Echo: the flashlight held on it long enough
    /// stairs.Finished += ...;        // back down: the body is free again
    /// stairs.GotIn += ...;           // the trapdoor was open
    /// </code>
    /// </summary>
    public class EchoStairs : MonoBehaviour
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

        [Header("Climbing")]
        [Tooltip("Visits start this many waypoints below the top.")]
        [Min(1)] public int climbFrom = 8;
        [Tooltip("Pause on each landing (seconds, min/max).")]
        public Vector2 landingPause = new Vector2(1.5f, 3.5f);
        [Tooltip("Seconds of flashlight on it before it runs (Echo counts them).")]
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
        /// <summary>Back down after a visit: the body is free.</summary>
        public event Action Finished;
        /// <summary>The trapdoor was open: it's in the cab.</summary>
        public event Action GotIn;

        int _target;
        float _pauseUntil, _knockUntil, _nextKnock, _nextStep;

        void Awake()
        {
            if (walker == null) walker = GetComponentInChildren<SkinwalkerController>();
        }

        /// <summary>Starts a visit: it appears a few flights down and climbs.</summary>
        public bool Begin()
        {
            if (path.Length < 2 || State == Phase.Inside) return false;
            _target = Mathf.Max(1, path.Length - climbFrom);
            transform.position = path[_target - 1].position;
            Face(path[_target].position);
            State = Phase.Climbing;
            if (walker != null) walker.Walk();
            Debug.Log("[Echo] On the stairs.");
            return true;
        }

        /// <summary>The light drove it off: it runs back down.</summary>
        public void Repel()
        {
            if (State != Phase.Climbing) return;
            Debug.Log("[Echo] Driven off the stairs by the light.");
            State = Phase.Retreating;
            _target = Mathf.Max(0, _target - 1);
            if (walker != null) walker.Run();
        }

        /// <summary>Stops where it stands (the night is over).</summary>
        public void Halt()
        {
            if (State == Phase.Inside) return;
            State = Phase.Away;
            if (walker != null) walker.Stop();
        }

        void Update()
        {
            switch (State)
            {
                case Phase.Climbing: Climb(); break;
                case Phase.Knocking: Knock(); break;
                case Phase.Retreating: Retreat(); break;
            }
        }

        void Climb()
        {
            if (Time.time < _pauseUntil)
            {
                if (walker != null) walker.Stop();
                return;
            }
            // caught in the light it freezes, so a beam that finds it can hold it until it runs
            if (InBeam())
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
            if (Locked)
            {
                State = Phase.Knocking;
                _knockUntil = Time.time + knockSeconds;
                if (walker != null) walker.Stop();
                TaskEvents.Report(new TaskResult("Stalker", TaskOutcome.Failed, "it knocked at the locked trapdoor", knockInsanity));
            }
            else GetIn();
        }

        bool Locked => trapdoorLock != null && trapdoorLock.Locked || trapdoor != null && trapdoor.locked;

        void Knock()
        {
            if (Time.time >= _nextKnock)
            {
                _nextKnock = Time.time + UnityEngine.Random.Range(0.6f, 1.4f);
                var at = trapdoor != null ? trapdoor.transform.position : transform.position;
                Sfx.Play(knock, at, 1f, 20f, UnityEngine.Random.Range(0.85f, 1.05f));
            }
            // the lock can fail while it's there
            if (!Locked)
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
            Finished?.Invoke();
        }

        void GetIn()
        {
            Debug.Log("[Echo] The trapdoor was open. It's in.");
            State = Phase.Inside;
            if (trapdoor != null) { trapdoor.locked = false; trapdoor.Open(); }
            if (inside != null) transform.SetPositionAndRotation(inside.position, inside.rotation);
            var cam = Camera.main;
            if (cam != null) Face(cam.transform.position);
            GotIn?.Invoke();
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
    }
}
