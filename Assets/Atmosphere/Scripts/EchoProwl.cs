using System;
using System.Collections;
using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// How the Echo prowls the forest around the tower (forest atmosphere). <see cref="Echo"/> decides when; this is the
    /// how. It waits somewhere among the trees, facing the cab, then moves to another spot. Before it moves the forest
    /// goes quiet (<see cref="AmbienceDirector.SetHushed"/>) and stays quiet until a little after it has stopped. Its
    /// feet leave prints in the snow (<see cref="SnowPrints"/>), so the trails pile up through the night, and it waits
    /// closer to the tower as dawn nears.
    /// It waits close in, below the tower, where the cab's windows can't see it even with your face to the glass but
    /// the catwalk can (<see cref="onlyFromCatwalk"/>): to see it at all you have to go outside.
    /// Seen (<see cref="Echo.IsSeen"/>: the flashlight's eyeshine, the binoculars), it holds still and stares back while
    /// the forest falls silent. Look away and it goes.
    /// The photo spot and the dawn exit are tuned here and run by <see cref="Echo"/>.
    /// <code>
    /// prowl.StartWander(true);              // Echo: back to the forest
    /// prowl.StartVisit(spot, 100f, done);   // Echo: stand at the photo spot
    /// prowl.Halt();                         // Echo: something else has the body
    /// </code>
    /// </summary>
    [RequireComponent(typeof(SkinwalkerController))]
    public class EchoProwl : MonoBehaviour
    {
        [Tooltip("What it circles: the tower (its CabCentre marker). Empty = found by name, else the world origin.")]
        public Transform centre;
        [Tooltip("Empty = found in the scene.")]
        public AmbienceDirector ambience;
        [Tooltip("Empty = SnowPrints.Instance.")]
        public SnowPrints prints;

        [Header("Waiting")]
        [Tooltip("How far from the tower (metres, along the ground) it waits at midnight, x..y. Nearer than about 20 m " +
                 "it's too far below the windows to see from the cab, but leaning over the catwalk railing you can see it.")]
        public Vector2 radiusAtMidnight = new Vector2(15f, 20f);
        [Tooltip("...and just before dawn. It closes in as the night goes on.")]
        public Vector2 radiusAtDawn = new Vector2(10f, 15f);
        [Tooltip("Seconds it waits in one spot at midnight, x..y.")]
        public Vector2 waitAtMidnight = new Vector2(30f, 55f);
        [Tooltip("...and just before dawn.")]
        public Vector2 waitAtDawn = new Vector2(14f, 28f);
        [Tooltip("It never waits closer than this to the player, and leaves if they come this close.")]
        public float keepAwayFromPlayer = 14f;
        [Tooltip("Furthest round the tower it goes in one move, in degrees.")]
        public float maxTurn = 110f;

        [Header("Seen only from the catwalk")]
        [Tooltip("It only waits where none of the cab's windows can see it, even with your face to the glass, but you " +
                 "can leaning over the catwalk railing. The photo spot is the exception: that one is meant to be found " +
                 "from inside.")]
        public bool onlyFromCatwalk = true;
        [Tooltip("Distance from the cab's centre to its window glass (metres).")]
        public float glassOut = 3.53f;
        [Tooltip("...and to your eyes leaning out over the catwalk railing (in VR, or with RailingLean on the desktop).")]
        public float leanOut = 4.75f;
        [Tooltip("How close to the glass the cab check puts the eye (metres): a head pressed against it.")]
        public float glassLean = 0.08f;
        [Tooltip("Eye heights above the floor the checks look from (metres), for short and tall players.")]
        public Vector2 eyeHeights = new Vector2(1.5f, 1.85f);

        [Header("Moving")]
        [Tooltip("Seconds of silence before it moves. The forest knows first.")]
        public float hushLead = 3.5f;
        [Tooltip("Seconds the forest stays silent after it stops.")]
        public float hushTail = 3f;
        [Tooltip("Metres between footprints while it runs.")]
        public float strideLength = 0.95f;
        [Tooltip("Distance between its left and right feet, in metres.")]
        public float footSpacing = 0.22f;
        [Tooltip("Room it needs to pass between trees, rocks and the tower's legs (metres, radius).")]
        public float clearance = 0.4f;

        [Header("Being seen")]
        [Tooltip("Once seen, how long it waits after you look away before it goes.")]
        public float lookAwayGrace = 0.4f;
        [Tooltip("It stops staring back and leaves anyway after this many seconds of being watched.")]
        public float maxStare = 8f;

        [Header("Photo spot (Echo sends it)")]
        [Tooltip("Where it stands for the photo scare: in view of the wall panorama, which shows nothing there. " +
                 "Empty = no photo scare.")]
        public Transform photoSpot;
        [Tooltip("Hour of the night (0 = 12 AM .. 5 = 5 AM) when it goes to the photo spot.")]
        [Range(0, 5)] public int photoSpotHour = 3;
        [Tooltip("Seconds it stands there if nobody sees it.")]
        public float photoSpotStay = 100f;

        [Header("Dawn (Echo sends it)")]
        [Tooltip("At dawn it leaves for good, out past the fog.")]
        public bool leaveAtDawn = true;
        public float dawnRadius = 75f;

        /// <summary>Running between spots.</summary>
        public bool IsMoving { get; private set; }
        /// <summary>Standing at the photo spot.</summary>
        public bool AtPhotoSpot { get; private set; }
        /// <summary>Something is running: wandering, a visit or the dawn exit.</summary>
        public bool Active { get; private set; }

        Echo _echo;
        SkinwalkerController _sw;
        Collider[] _own;
        readonly Collider[] _overlap = new Collider[8];

        Echo Echo => _echo != null ? _echo : _echo = GetComponent<Echo>();
        bool IsSeen => Echo != null && Echo.IsSeen;
        float SeenFor => Echo != null ? Echo.SeenFor : 0f;
        float Night => Echo != null ? Echo.NightFraction : 0f;
        Vector3 Centre => centre != null ? centre.position : Vector3.zero;

        void Awake()
        {
            _sw = GetComponent<SkinwalkerController>();
            _own = GetComponentsInChildren<Collider>();
            if (centre == null)
            {
                var m = GameObject.Find("CabCentre");
                if (m != null) centre = m.transform;
            }
            if (ambience == null) ambience = FindAnyObjectByType<AmbienceDirector>();
        }

        void OnDisable() => Halt();

        // ------------------------------------------------------------------ what Echo asks for

        /// <summary>Stops whatever it was doing, where it stands. The forest's sound comes back.</summary>
        public void Halt()
        {
            StopAllCoroutines();
            Active = false;
            IsMoving = false;
            AtPhotoSpot = false;
            if (ambience != null) ambience.SetHushed(false);
            if (_sw != null) _sw.Stop();
        }

        /// <summary>Prowls until halted. <paramref name="place"/>: start at a waiting spot (it's out of sight now).</summary>
        public void StartWander(bool place)
        {
            Halt();
            if (!isActiveAndEnabled) return;
            Active = true;
            StartCoroutine(Wander(place));
        }

        /// <summary>Runs to <paramref name="spot"/> and stands there (the photo scare); <paramref name="done"/> once it goes.</summary>
        public void StartVisit(Vector3 spot, float stay, Action done)
        {
            Halt();
            if (!isActiveAndEnabled) return;
            Active = true;
            StartCoroutine(Visit(spot, stay, done));
        }

        /// <summary>Leaves for good, out past the fog (dawn).</summary>
        public void StartLeave()
        {
            Halt();
            if (!isActiveAndEnabled) return;
            Active = true;
            StartCoroutine(Leave());
        }

        // ------------------------------------------------------------------ the prowl

        IEnumerator Wander(bool place)
        {
            if (prints == null) prints = SnowPrints.Instance;
            if (place)
            {
                PlaceAt(PickSpot(AngleOf(transform.position) + UnityEngine.Random.Range(-60f, 60f)));
                FaceTower(1f);
                yield return WaitHere(UnityEngine.Random.Range(waitAtMidnight.x, waitAtMidnight.y) * 0.5f, false);
            }
            while (true)
            {
                yield return Move(PickSpot(AngleOf(transform.position)), IsSeen);
                float wait = UnityEngine.Random.Range(Mathf.Lerp(waitAtMidnight.x, waitAtDawn.x, Night),
                                                      Mathf.Lerp(waitAtMidnight.y, waitAtDawn.y, Night));
                yield return WaitHere(wait, false);
            }
        }

        IEnumerator Visit(Vector3 spot, float stay, Action done)
        {
            if (prints == null) prints = SnowPrints.Instance;
            yield return Move(spot, IsSeen);
            AtPhotoSpot = true;
            yield return WaitHere(stay, true);
            AtPhotoSpot = false;
            Active = false;
            done?.Invoke();
        }

        IEnumerator Leave()
        {
            if (prints == null) prints = SnowPrints.Instance;
            yield return Move(SpotAt(AngleOf(transform.position) + UnityEngine.Random.Range(-40f, 40f), dawnRadius), false);
            if (ambience != null) ambience.SetHushed(false);
            _sw.Stop();
            Active = false;
        }

        IEnumerator WaitHere(float duration, bool photo)
        {
            float until = Time.time + duration;
            bool watched = false;
            float lastSeen = -999f;
            while (true)
            {
                if (IsSeen)
                {
                    watched = true;
                    lastSeen = Time.time;
                    if (ambience != null) ambience.SetHushed(true);    // the forest holds its breath while you look
                    if (SeenFor > maxStare) yield break;
                }
                else if (watched)
                {
                    if (Time.time - lastSeen > lookAwayGrace) yield break;      // you looked away: it goes
                }
                else if (Time.time >= until || (!photo && PlayerWithin(keepAwayFromPlayer * 0.8f)))
                    yield break;
                yield return null;
            }
        }

        IEnumerator Move(Vector3 target, bool alreadyHushed)
        {
            if (ambience != null) ambience.SetHushed(true);
            yield return new WaitForSeconds(alreadyHushed ? 0.3f : hushLead);

            Vector3 start = transform.position;
            float a0 = AngleOf(start), r0 = RadiusOf(start);
            float da = Mathf.DeltaAngle(a0, AngleOf(target)), r1 = RadiusOf(target);
            Vector3 Path(float t) => SpotAt(a0 + da * t, Mathf.Lerp(r0, r1, t));

            float length = 0f;
            Vector3 prev = start;
            for (int i = 1; i <= 32; i++)
            {
                Vector3 q = Path(i / 32f);
                length += Vector2.Distance(new Vector2(prev.x, prev.z), new Vector2(q.x, q.z));
                prev = q;
            }

            float top = SkinwalkerController.RunSpeed * transform.lossyScale.x;
            _sw.Run();
            IsMoving = true;
            float s = 0f, nextPrint = strideLength * 0.5f, t0 = Time.time;
            bool left = false;
            while (s < length)
            {
                float speedUp = Mathf.Clamp01((Time.time - t0) / 0.4f);
                float slowDown = Mathf.Clamp((length - s) / 1.5f, 0.3f, 1f);
                s = Mathf.Min(length, s + top * Mathf.Min(speedUp, slowDown) * Time.deltaTime);
                Vector3 p = Path(length > 0f ? s / length : 1f);
                p.y = Ground(p);
                Vector3 dir = p - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 1e-6f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir),
                                                          1f - Mathf.Exp(-12f * Time.deltaTime));
                transform.position = p;

                while (prints != null && s >= nextPrint)
                {
                    Vector3 at = Path(nextPrint / length), ahead = Path(Mathf.Min(1f, (nextPrint + 0.2f) / length));
                    Vector3 f = ahead - at;
                    f.y = 0f;
                    if (f.sqrMagnitude > 1e-6f) StampFoot(at, f.normalized, left);
                    left = !left;
                    nextPrint += strideLength;
                }
                yield return null;
            }

            _sw.Stop();
            IsMoving = false;
            if (prints != null)
            {
                Vector3 f = transform.forward;
                f.y = 0f;
                StampFoot(transform.position, f.normalized, !left);
            }
            yield return Turn(0.7f);
            yield return new WaitForSeconds(hushTail);
            if (!IsSeen && ambience != null) ambience.SetHushed(false);
        }

        void StampFoot(Vector3 at, Vector3 forward, bool left)
        {
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            prints.Stamp(at + right * (left ? -0.5f : 0.5f) * footSpacing, forward, left, transform.lossyScale.x);
        }

        IEnumerator Turn(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                FaceTower(1f - Mathf.Exp(-6f * Time.deltaTime));
                yield return null;
            }
        }

        void FaceTower(float amount)
        {
            Vector3 d = Centre - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), amount);
        }

        /// <summary>
        /// A spot to wait at, some way round the tower from <paramref name="fromAngle"/>, clear of trees and the player
        /// and, with <see cref="onlyFromCatwalk"/>, out of sight of the cab but in sight of the catwalk.
        /// </summary>
        Vector3 PickSpot(float fromAngle)
        {
            Vector2 r = Vector2.Lerp(radiusAtMidnight, radiusAtDawn, Night);
            Vector3 here = transform.position;
            Vector3 best = SpotAt(fromAngle + 60f, (r.x + r.y) * 0.5f);
            bool haveBest = false;
            for (int i = 0; i < 40; i++)
            {
                float turn = UnityEngine.Random.Range(25f, maxTurn) * (UnityEngine.Random.value < 0.5f ? -1f : 1f);
                Vector3 p = SpotAt(fromAngle + turn, UnityEngine.Random.Range(r.x, r.y));
                p.y = Ground(p);
                if (!Clear(p) || PlayerWithinOf(p, keepAwayFromPlayer)) continue;
                if (onlyFromCatwalk && !OnlyFromCatwalk(p)) continue;
                if (!haveBest) { best = p; haveBest = true; }      // fine but for the path: the fallback
                if (i < 28 && !PathClear(here, p)) continue;     // later tries accept a path that brushes something
                return p;
            }
            return best;
        }

        /// <summary>
        /// True if the Echo standing at <paramref name="p"/> can't be seen from anywhere inside the cab, at any window,
        /// but can be by someone leaning over the catwalk railing somewhere along it.
        /// </summary>
        bool OnlyFromCatwalk(Vector3 p)
        {
            if (centre == null) return true;
            float s = transform.lossyScale.y;
            Vector3 eyes = p + Vector3.up * 2.3f * s, chest = p + Vector3.up * 1.3f * s;
            Transform player = Camera.main != null ? Camera.main.transform.root : null;     // not their own body
            bool fromCatwalk = false;
            for (int side = 0; side < 4; side++)
            {
                // the cab's four walls, and the catwalk outside each
                Vector3 n = centre.rotation * (side == 0 ? Vector3.forward : side == 1 ? Vector3.right : side == 2 ? Vector3.back : Vector3.left);
                Vector3 along = Vector3.Cross(Vector3.up, n);
                Vector3 flat = p - centre.position;
                flat.y = 0f;
                if (Vector3.Dot(n, flat.normalized) < 0.05f) continue;           // a wall facing away from it
                for (int k = 0; k < 2; k++)
                {
                    float h = k == 0 ? eyeHeights.x : eyeHeights.y;
                    for (float a = -2.6f; a <= 2.61f; a += 0.65f)
                    {
                        Vector3 inCab = centre.position + n * (glassOut - glassLean) + along * a + Vector3.up * h;
                        if (!Sight.Blocked(inCab, eyes, transform, player) || !Sight.Blocked(inCab, chest, transform, player)) return false;
                    }
                    if (fromCatwalk) continue;
                    for (float a = -3.9f; a <= 3.91f; a += 0.65f)
                    {
                        Vector3 outside = centre.position + n * leanOut + along * a + Vector3.up * h;
                        if (!Sight.Blocked(outside, eyes, transform, player)) { fromCatwalk = true; break; }
                    }
                }
            }
            return fromCatwalk;
        }

        bool PathClear(Vector3 from, Vector3 to)
        {
            float a0 = AngleOf(from), da = Mathf.DeltaAngle(a0, AngleOf(to));
            float r0 = RadiusOf(from), r1 = RadiusOf(to);
            float approx = Mathf.Abs(da) * Mathf.Deg2Rad * Mathf.Max(r0, r1) + Mathf.Abs(r1 - r0);
            int steps = Mathf.Max(2, Mathf.CeilToInt(approx / 1.2f));
            for (int i = 1; i < steps; i++)
            {
                float t = i / (float)steps;
                Vector3 p = SpotAt(a0 + da * t, Mathf.Lerp(r0, r1, t));
                p.y = Ground(p);
                if (!Clear(p)) return false;
            }
            return true;
        }

        /// <summary>Nothing solid (a trunk, a rock, a tower leg) at chest height around <paramref name="p"/>.</summary>
        bool Clear(Vector3 p)
        {
            int n = Physics.OverlapSphereNonAlloc(p + Vector3.up * 1.1f, clearance, _overlap, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = _overlap[i];
                if (c is TerrainCollider || Array.IndexOf(_own, c) >= 0) continue;
                return false;
            }
            return true;
        }

        bool PlayerWithin(float distance) => PlayerWithinOf(transform.position, distance);

        static bool PlayerWithinOf(Vector3 p, float distance)
        {
            var cam = Camera.main;
            return cam != null && (cam.transform.position - p).sqrMagnitude < distance * distance;
        }

        void PlaceAt(Vector3 p)
        {
            p.y = Ground(p);
            transform.position = p;
        }

        float AngleOf(Vector3 p) => Mathf.Atan2(p.x - Centre.x, p.z - Centre.z) * Mathf.Rad2Deg;

        float RadiusOf(Vector3 p) => new Vector2(p.x - Centre.x, p.z - Centre.z).magnitude;

        Vector3 SpotAt(float angle, float radius)
        {
            float a = angle * Mathf.Deg2Rad;
            Vector3 p = new Vector3(Centre.x + Mathf.Sin(a) * radius, 0f, Centre.z + Mathf.Cos(a) * radius);
            p.y = Ground(p);
            return p;
        }

        /// <summary>The ground under <paramref name="p"/> (the terrain), or its own height off the terrain.</summary>
        public static float Ground(Vector3 p)
        {
            var t = Terrain.activeTerrain;
            return t != null ? t.SampleHeight(p) + t.transform.position.y : p.y;
        }
    }
}
