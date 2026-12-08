using System;
using System.Collections.Generic;
using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// How the Echo comes for a player who stays out on the catwalk. <see cref="Echo"/> decides when (from 2 AM, once
    /// the player has been outside longer than <see cref="Patience"/>); this is the how. It runs to the nearest of the
    /// tower's legs and climbs it, claws clicking on the frame, out under the catwalk and over the railing, then runs at
    /// the player.
    /// <list type="bullet">
    /// <item>Still outside when it gets there: it eats them (<see cref="GotIn"/>, <see cref="How"/> = Catwalk).</item>
    /// <item>Back inside with the door shut: it creeps round the catwalk staring in through the glass, then climbs down.</item>
    /// <item>Inside with the door open: it comes in (How = Door).</item>
    /// <item>The flashlight on it (Echo counts) drives it back down the leg.</item>
    /// </list>
    /// A <b>siege</b> (<see cref="BeginSiege"/>, when the insanity bar is high) comes up the same way whether the
    /// player is outside or not. With the player shut in, it keeps to the stretch of catwalk outside whichever window
    /// they're nearest, staring in at them as they move, for <see cref="siegeStareSeconds"/>; then it goes round to the
    /// door, throws it open and has them. The flashlight makes it drop out of sight under the catwalk, and
    /// <see cref="siegeReturnSeconds"/> later it climbs back over the railing at another corner.
    /// </summary>
    public class EchoCatwalk : MonoBehaviour
    {
        public enum Phase { Away, ToLeg, Climbing, Hunting, Stalking, Entering, Leaving, Inside, Regrouping }
        public enum Way { Catwalk, Door, BrokeIn }

        public SkinwalkerController walker;
        [Tooltip("Empty = on the same object.")]
        public SkinwalkerSounds sounds;
        [Tooltip("The LookoutTower. Empty = found by name.")]
        public Transform tower;
        [Tooltip("The cab door. Empty = the tower's Openables/Door.")]
        public HingedOpenable cabDoor;

        [Header("When")]
        [Tooltip("Seconds the player can stay out on the catwalk before it comes: at no insanity (x) and a full bar (y).")]
        public Vector2 patience = new Vector2(30f, 10f);
        [Tooltip("Seconds after a catwalk visit before it can come again.")]
        public float cooldown = 45f;

        [Header("Moving (m/s at no insanity)")]
        public float runSpeed = 4.2f;
        public float climbSpeed = 2.2f;
        public float catwalkSpeed = 3.4f;
        [Tooltip("Creeping round the catwalk while the player's inside.")]
        public float stalkSpeed = 0.75f;
        [Tooltip("How far it leans into the leg as it climbs (degrees).")]
        public float climbLean = 25f;
        [Tooltip("How far out from the leg it hangs as it climbs (metres): its claws on the leg and its body on the " +
                 "outside, where a player leaning over the railing can see it coming. 0 = the body inside the tower.")]
        public float climbStandOff = 1.4f;

        [Header("Climbing up")]
        [Tooltip("It climbs in surges (seconds moving), with a moment's stillness between (seconds): the claws come " +
                 "in bursts with silence between, not one long rattle.")]
        public Vector2 surgeSeconds = new Vector2(1.2f, 2f);
        public Vector2 holdSeconds = new Vector2(0.6f, 1.3f);
        [Tooltip("Times on the way up it stops dead, clinging to the leg and watching (a range: 2 to 3).")]
        public Vector2Int pauses = new Vector2Int(2, 3);
        [Tooltip("Seconds each of those stops lasts (no insanity; half as long at a full bar).")]
        public Vector2 pauseSeconds = new Vector2(3f, 5f);
        [Tooltip("Heights up the tower (metres) between which it stops.")]
        public Vector2 pauseBetween = new Vector2(5f, 26f);

        [Header("On the catwalk")]
        [Tooltip("Seconds it creeps round staring in before it climbs down (no insanity / full bar).")]
        public Vector2 stalkSeconds = new Vector2(20f, 35f);
        [Tooltip("Metres a second it rushes the player when they're out on the catwalk with it (no insanity): no " +
                 "waiting about, it's on them in a second or two unless the light stops it.")]
        public float rushSpeed = 8f;
        [Tooltip("Within this distance it stops following the catwalk and goes straight for the player.")]
        public float approachRange = 3f;
        [Tooltip("How far in front of the player it stands to eat them.")]
        public float eatDistance = 1.15f;
        [Tooltip("Seconds of flashlight on it before it climbs down (no insanity / full bar).")]
        public Vector2 repelSeconds = new Vector2(1f, 3f);

        [Header("Siege (high insanity)")]
        [Tooltip("Seconds it stares in through the glass before it breaks in (at the siege threshold / a full bar).")]
        public Vector2 siegeStareSeconds = new Vector2(15f, 8f);
        [Tooltip("Metres a second it keeps pace round the catwalk with the player inside (no insanity).")]
        public float siegeStalkSpeed = 2.4f;
        [Tooltip("How far out from the middle of the tower it walks round while it stalks (metres). The cab's walls are " +
                 "3.62 out and the railing about 4.75: out here its head stays clear of the glass when it turns to stare in.")]
        public float siegeStalkRadius = 4.4f;
        [Tooltip("Seconds it stays out of sight under the catwalk after the flashlight drives it off, before it comes " +
                 "back over the railing at another corner.")]
        public Vector2 siegeReturnSeconds = new Vector2(10f, 15f);
        [Tooltip("Times the flashlight can drive it off in one siege. After that the light does nothing: back over the " +
                 "railing, it goes straight for the door.")]
        [Min(0)] public int siegeLightRepels = 1;
        [Tooltip("Seconds it stands in the open doorway, looking in, before it steps through.")]
        public float doorwayPause = 0.7f;
        [Tooltip("Plays at the door as it throws it open. Empty = its shriek.")]
        public SoundCue breakInSound;

        [Header("Insanity")]
        [Tooltip("0 calm .. 1 frenzied. Echo sets it from the insanity bar.")]
        [Range(0f, 1f)] public float aggression;
        public float speedAtFull = 1.4f;

        public Phase State { get; private set; }
        public Way How { get; private set; }
        /// <summary>Back on the ground: the body is free.</summary>
        public event Action Finished;
        /// <summary>It got the player.</summary>
        public event Action GotIn;

        public float Patience => Mathf.Lerp(patience.x, patience.y, aggression);
        public float RepelSeconds => Mathf.Lerp(repelSeconds.x, repelSeconds.y, aggression);
        public bool CanBeRepelled => (State == Phase.ToLeg || State == Phase.Climbing || State == Phase.Hunting ||
                                      State == Phase.Stalking || State == Phase.Entering) && !LightSpent;
        /// <summary>This siege has had all the flashlight it'll take: the light does nothing now.</summary>
        public bool LightSpent => Siege && _siegeRepelled >= siegeLightRepels;
        public bool Busy => State != Phase.Away;
        /// <summary>This visit ends with it coming in, unless it's driven off or called off (<see cref="CallOff"/>).</summary>
        public bool Siege { get; private set; }

        TowerRoutes _routes;
        readonly List<int> _path = new List<int>();
        readonly List<int> _scratch = new List<int>();
        int _pathIdx = -1, _atNode = -1, _legBase = -1, _goal = -1;
        float _stalkUntil, _waitUntil, _repathAt;
        bool _moved;
        RouteKind _kind;
        float _holdUntil, _surgeUntil;
        readonly List<float> _pauseAt = new List<float>();
        float _speed;

        void Awake()
        {
            if (walker == null) walker = GetComponentInChildren<SkinwalkerController>();
            if (sounds == null) sounds = GetComponent<SkinwalkerSounds>();
        }

        void Start()
        {
            if (tower == null) { var t = GameObject.Find("LookoutTower"); if (t != null) tower = t.transform; }
            if (tower == null) { Debug.LogWarning("[Echo] No LookoutTower: it can't climb to the catwalk.", this); enabled = false; return; }
            if (cabDoor == null)
                foreach (var h in tower.GetComponentsInChildren<HingedOpenable>(true))
                    if (h.name == "Door") { cabDoor = h; break; }
            _routes = new TowerRoutes(tower, EchoProwl.Ground);
        }

        // ------------------------------------------------------------------ Echo's calls
        /// <summary>Starts a visit: it runs to the nearest leg and climbs. False if it can't.</summary>
        public bool Begin()
        {
            if (_routes == null || State != Phase.Away) return false;
            _legBase = NearestLeg(transform.position);
            if (_legBase < 0) return false;
            // far off in the trees: start nearer, out of sight
            Vector3 b = _routes.Pos(_legBase);
            Vector3 off = Flat(transform.position - b);
            if (off.magnitude > 40f) transform.position = Ground(b + off.normalized * 25f);
            _climbOff = Vector3.zero;
            Siege = false;
            _siegeRepelled = 0;
            PlanPauses();
            State = Phase.ToLeg;
            _atNode = -1;
            Debug.Log("[Echo] Climbing to the catwalk.");
            return true;
        }

        /// <summary>A visit that ends with it coming in through the door (see <see cref="Siege"/>). False if it can't.</summary>
        public bool BeginSiege()
        {
            if (!Begin()) return false;
            Siege = true;
            Debug.Log("[Echo] Siege: it's coming up for the player, inside or not.");
            return true;
        }

        /// <summary>The player has calmed down: this visit goes back to an ordinary one (it stares a while and leaves).</summary>
        public void CallOff()
        {
            if (!Siege || State == Phase.Entering || State == Phase.Inside) return;
            Siege = false;
            Debug.Log("[Echo] Siege called off.");
        }

        /// <summary>The light drove it off: it shrieks and climbs back down.</summary>
        public void Repel()
        {
            if (!CanBeRepelled) return;
            if (sounds != null) sounds.Shriek(transform.position + transform.up * 2f * Scale);
            if (Siege) { Regroup(); return; }
            Debug.Log("[Echo] Driven off the catwalk by the light.");
            StartLeaving();
        }

        /// <summary>Stops where it stands (the night is over).</summary>
        public void Halt()
        {
            if (State == Phase.Inside) return;
            State = Phase.Away;
            _pathIdx = -1;
            if (walker != null) walker.Stop();
        }

        // ------------------------------------------------------------------ the loop
        void Update()
        {
            if (walker != null) walker.climbing = State != Phase.Away && State != Phase.Inside && _kind == RouteKind.Climb;
            if (_routes == null || State == Phase.Away || State == Phase.Inside) return;
            _moved = false;
            switch (State)
            {
                case Phase.ToLeg: ToLeg(); break;
                case Phase.Climbing: if (!Holding() && Step()) StartHunting(); break;
                case Phase.Hunting: Hunt(); break;
                case Phase.Stalking: Stalk(); break;
                case Phase.Entering: if (Siege) SiegeEnter(); else Hunt(); break;
                case Phase.Regrouping: Regrouping(); break;
                case Phase.Leaving: Leave(); break;
            }
            if (State == Phase.Away || State == Phase.Inside) return;
            if (walker != null)
            {
                if (!_moved) walker.Stop();
                else if (_speed > 1.5f) walker.Run();
                else walker.Walk();
            }
            if (sounds != null) sounds.SetMotion(_kind, _moved ? _speed : 0f, _moved, false);
        }

        void ToLeg()
        {
            Vector3 b = _routes.Pos(_legBase);
            if (MoveTowards(b, Speed(runSpeed), RouteKind.Ground, true))
            {
                _atNode = _legBase;
                int corner = _routes.Nearest(b, n => n.zone == TowerZone.Catwalk);
                if (!PathTo(corner, e => e.kind == RouteKind.Climb || e.kind == RouteKind.Catwalk)) { StartLeaving(); return; }
                State = Phase.Climbing;
            }
        }

        // ------------------------------------------------------------------ the climb's rhythm
        /// <summary>Where on the way up it will stop and cling: 2–3 heights spread up the leg.</summary>
        void PlanPauses()
        {
            _pauseAt.Clear();
            _holdUntil = _surgeUntil = 0f;
            int n = UnityEngine.Random.Range(pauses.x, pauses.y + 1);
            float span = (pauseBetween.y - pauseBetween.x) / Mathf.Max(1, n);
            for (int i = 0; i < n; i++)
                _pauseAt.Add(pauseBetween.x + span * (i + UnityEngine.Random.Range(0.2f, 0.8f)));
        }

        /// <summary>
        /// On the leg going up: true while it holds still, between surges or at one of its stops (it doesn't move, so
        /// the claws go quiet and the cling animation plays; its head turns to watch the player).
        /// </summary>
        bool Holding()
        {
            if (_kind != RouteKind.Climb || tower == null) return false;
            float now = Time.time;
            if (now < _holdUntil) return true;
            float y = tower.InverseTransformPoint(transform.position).y;
            if (_pauseAt.Count > 0 && y >= _pauseAt[0])
            {
                _pauseAt.RemoveAt(0);
                _holdUntil = now + UnityEngine.Random.Range(pauseSeconds.x, pauseSeconds.y) * Mathf.Lerp(1f, 0.5f, aggression);
                _surgeUntil = _holdUntil + UnityEngine.Random.Range(surgeSeconds.x, surgeSeconds.y);
                Debug.Log($"[Echo] Clinging to the leg at {y:0} m.");
                return true;
            }
            if (now >= _surgeUntil)
            {
                if (_surgeUntil > 0f)
                {
                    _holdUntil = now + UnityEngine.Random.Range(holdSeconds.x, holdSeconds.y) * Mathf.Lerp(1f, 0.6f, aggression);
                    _surgeUntil = _holdUntil + UnityEngine.Random.Range(surgeSeconds.x, surgeSeconds.y);
                    return true;
                }
                _surgeUntil = now + UnityEngine.Random.Range(surgeSeconds.x, surgeSeconds.y);
            }
            return false;
        }

        void StartHunting()
        {
            State = Phase.Hunting;
            _repathAt = 0f;
            _goal = -1;
            _stalkUntil = float.PositiveInfinity;
        }

        void Hunt()
        {
            var pz = PlayerZone();
            bool doorOpen = cabDoor == null || cabDoor.OpenAmount > 0.6f;
            if (pz == TowerZone.Cab && !doorOpen && State != Phase.Entering) { StartStalking(); return; }
            if (pz != TowerZone.Cab && pz != TowerZone.Catwalk) { StartLeaving(); return; }   // went down the hatch

            _rush = pz == TowerZone.Catwalk;
            Vector3 feet = PlayerFeet();
            var mz = _routes.ZoneAt(transform.position + Vector3.up * 0.1f);
            Vector3 d = feet - transform.position;
            Vector3 stand = feet - Flat(d).normalized * eatDistance;
            stand.y = transform.position.y;
            if (pz == TowerZone.Catwalk) stand = OutsideCab(stand);
            if (mz == pz && Flat(d).magnitude < approachRange && Mathf.Abs(d.y) < 1.5f && ClearLine(transform.position, stand, pz))
            {
                _pathIdx = -1;
                if (MoveTowards(stand, Speed(_rush ? rushSpeed : catwalkSpeed), RouteKind.Catwalk, false)) Eat(pz == TowerZone.Cab ? Way.Door : Way.Catwalk);
                return;
            }

            if (Time.time >= _repathAt || !Following)
            {
                _repathAt = Time.time + 0.5f;
                int goal;
                if (pz == TowerZone.Cab)
                {
                    State = Phase.Entering;
                    goal = _routes.Nearest(feet, n => n.zone == TowerZone.Cab);
                }
                else goal = _routes.Nearest(feet, n => n.zone == TowerZone.Catwalk);
                if (goal != _goal || !Following)
                {
                    _goal = goal;
                    PathTo(goal, e => e.kind == RouteKind.Catwalk || e.kind == RouteKind.Cab || e.kind == RouteKind.Door);
                }
            }
            Step();
        }

        void StartStalking()
        {
            // back after the light drove it off: no more staring, it goes for the door
            if (LightSpent) { BreakIn(); return; }
            State = Phase.Stalking;
            _pathIdx = -1;
            _waitUntil = 0f;
            if (float.IsPositiveInfinity(_stalkUntil))
                _stalkUntil = Time.time + (Siege ? Mathf.Lerp(siegeStareSeconds.x, siegeStareSeconds.y, aggression)
                                                 : Mathf.Lerp(stalkSeconds.x, stalkSeconds.y, aggression));
        }

        void Stalk()
        {
            if (Siege) { SiegeStalk(); return; }
            var pz = PlayerZone();
            if (pz == TowerZone.Catwalk || (pz == TowerZone.Cab && (cabDoor == null || cabDoor.OpenAmount > 0.6f))) { StartHunting(); return; }
            if (pz != TowerZone.Cab) { StartLeaving(); return; }
            if (Following) { if (Step()) _waitUntil = Time.time + UnityEngine.Random.Range(3f, 6f); return; }
            if (Time.time < _waitUntil) { FaceTowards(PlayerFeet()); return; }
            if (Time.time >= _stalkUntil) { if (Siege) BreakIn(); else StartLeaving(); return; }
            // creep one step round towards wherever the player is inside
            int here = _atNode >= 0 && _routes.nodes[_atNode].zone == TowerZone.Catwalk ? _atNode
                : _routes.Nearest(transform.position, n => n.zone == TowerZone.Catwalk);
            int target = _routes.Nearest(PlayerFeet(), n => n.zone == TowerZone.Catwalk);
            if (target == here)
            {
                var near = _routes.nodes[here].edges.FindAll(e => e.kind == RouteKind.Catwalk && _routes.nodes[e.to].zone == TowerZone.Catwalk);
                if (near.Count > 0) target = near[UnityEngine.Random.Range(0, near.Count)].to;
            }
            _atNode = here;
            if (_routes.FindPath(here, target, e => e.kind == RouteKind.Catwalk, _scratch) && _scratch.Count > 1)
            {
                _path.Clear();
                _path.Add(here);
                _path.Add(_scratch[1]);
                _pathIdx = 1;
            }
        }

        // ------------------------------------------------------------------ the siege
        /// <summary>
        /// The siege, with the player shut in: it keeps to the catwalk right outside the window they're nearest, moving
        /// round as they move and staring in the whole time, until it's done staring; then it goes for the door.
        /// </summary>
        void SiegeStalk()
        {
            var pz = PlayerZone();
            if (pz == TowerZone.Catwalk || (pz == TowerZone.Cab && cabDoor != null && cabDoor.OpenAmount > 0.6f)) { StartHunting(); return; }
            if (pz != TowerZone.Cab) { StartLeaving(); return; }
            float speed = Speed(siegeStalkSpeed);
            RingMove(RingS(PlayerFeet()), speed, 0.15f);
            FaceTowards(PlayerFeet(), false, 10f);
            if (Time.time >= _stalkUntil) BreakIn();
        }

        /// <summary>The siege's end: it goes round to the door.</summary>
        void BreakIn()
        {
            _throughDoor = false;
            Debug.Log("[Echo] It's done staring. It's going for the door.");
            State = Phase.Entering;
            _pathIdx = -1;
            _stalkUntil = float.PositiveInfinity;
        }

        /// <summary>
        /// Round the catwalk to the cab door (it never cuts through the cab's walls), throws it open, waits for it to
        /// swing wide, then steps in through the doorway; once it's inside the door it has the player.
        /// </summary>
        void SiegeEnter()
        {
            var pz = PlayerZone();
            if (!_throughDoor)
            {
                if (pz == TowerZone.Catwalk) { StartHunting(); return; }   // came out to it: the ordinary hunt
                if (pz != TowerZone.Cab) { StartLeaving(); return; }
                if (!RingMove(RingS(_routes.Pos(_routes.CatwalkSouth)), Speed(catwalkSpeed), 0.15f)) return;
                _throughDoor = true;
                if (cabDoor != null) { cabDoor.Unlock(); cabDoor.Open(); }
                Vector3 at = cabDoor != null ? cabDoor.transform.position : transform.position;
                if (breakInSound.clip != null) Sfx.Play(breakInSound, at, 1f, 20f);
                else if (sounds != null) sounds.Shriek(transform.position + transform.up * 2f * Scale);
                Debug.Log("[Echo] It throws the door open.");
            }
            Vector3 inside = _routes.Pos(_routes.CabDoorInside);
            // the door swings all the way open first, then it stands in the doorway a moment, then it steps in
            if (cabDoor != null && cabDoor.OpenAmount < 0.95f)
            {
                if (!cabDoor.IsOpen) cabDoor.Open();      // the player can't hold it shut against it
                FaceTowards(inside, false, 10f);
                _doorwayUntil = Time.time + doorwayPause;
                return;
            }
            if (Time.time < _doorwayUntil) { FaceTowards(PlayerFeet(), false, 10f); return; }
            if (MoveTowards(inside, Speed(rushSpeed), RouteKind.Door, false))
            {
                _throughDoor = false;
                _atNode = _routes.CabDoorInside;
                Eat(Way.BrokeIn);
            }
        }

        bool _throughDoor;
        float _doorwayUntil;

        /// <summary>Driven off by the light mid-siege: it drops out of sight under the catwalk at the corner furthest
        /// from the player, and comes back over the railing there a little later.</summary>
        void Regroup()
        {
            int leg = FarLeg();
            int edge = leg >= 0 ? NodeNamed($"Leg {leg} catwalk edge") : -1;
            if (edge < 0) { StartLeaving(); return; }
            _siegeRepelled++;
            Debug.Log("[Echo] The light drove it off the catwalk. It'll be back, and the light won't work again.");
            _climbOff = Vector3.zero;
            transform.position = _routes.Pos(edge);
            _atNode = edge;
            _pathIdx = -1;
            _pauseAt.Clear();
            _holdUntil = _surgeUntil = 0f;
            _regroupLeg = leg;
            _waitUntil = Time.time + UnityEngine.Random.Range(siegeReturnSeconds.x, siegeReturnSeconds.y);
            State = Phase.Regrouping;
        }

        int _regroupLeg = -1, _siegeRepelled;
        bool _rush;

        void Regrouping()
        {
            if (!Siege)
            {
                // called off while it was hidden: it's gone, back on the ground at the foot of that leg
                transform.position = Ground(_routes.Pos(_routes.LegBases[Mathf.Clamp(_regroupLeg, 0, 3)]));
                Done();
                return;
            }
            if (Time.time < _waitUntil) return;
            int corner = _routes.Nearest(_routes.Pos(_atNode), n => n.zone == TowerZone.Catwalk);
            if (!PathTo(corner, e => e.kind == RouteKind.Climb || e.kind == RouteKind.Catwalk)) { StartLeaving(); return; }
            Debug.Log("[Echo] Back over the railing.");
            State = Phase.Climbing;
        }

        /// <summary>The leg whose top is furthest round the catwalk from the player.</summary>
        int FarLeg()
        {
            Vector3 player = PlayerFeet();
            int best = -1;
            float bestD = -1f;
            for (int i = 0; i < _routes.LegBases.Length; i++)
            {
                Vector3 top = _routes.Pos(_routes.Nearest(_routes.Pos(_routes.LegBases[i]), n => n.zone == TowerZone.Catwalk));
                float d = Flat(top - player).sqrMagnitude;
                if (d > bestD) { bestD = d; best = i; }
            }
            return best;
        }

        int NodeNamed(string n)
        {
            for (int i = 0; i < _routes.nodes.Count; i++) if (_routes.nodes[i].name == n) return i;
            return -1;
        }

        // ---- moving round the catwalk as a square ring (it can't cut through the cab)
        float R => siegeStalkRadius;

        /// <summary>Where round the catwalk a point is, 0 .. 8R: along the north side west to east, then down the east,
        /// back along the south, up the west.</summary>
        float RingS(Vector3 world)
        {
            Vector3 p = tower.InverseTransformPoint(world);
            float x = Mathf.Clamp(p.x, -R, R), z = Mathf.Clamp(p.z, -R, R);
            if (Mathf.Abs(p.z) >= Mathf.Abs(p.x)) return p.z >= 0f ? x + R : 4f * R + (R - x);
            return p.x >= 0f ? 2f * R + (R - z) : 6f * R + (z + R);
        }

        Vector3 RingPos(float s)
        {
            s = Mathf.Repeat(s, 8f * R);
            Vector3 p;
            if (s < 2f * R) p = new Vector3(s - R, 0f, R);
            else if (s < 4f * R) p = new Vector3(R, 0f, R - (s - 2f * R));
            else if (s < 6f * R) p = new Vector3(R - (s - 4f * R), 0f, -R);
            else p = new Vector3(-R, 0f, (s - 6f * R) - R);
            p.y = TowerRoutes.CabFloorY;
            return tower.TransformPoint(p);
        }

        /// <summary>Moves round the ring the short way towards <paramref name="target"/>. True once within
        /// <paramref name="close"/> metres of it.</summary>
        bool RingMove(float target, float speed, float close)
        {
            float here = RingS(transform.position);
            float d = Mathf.Repeat(target - here + 4f * R, 8f * R) - 4f * R;
            float step = Mathf.Clamp(d, -speed * Time.deltaTime, speed * Time.deltaTime);
            Vector3 np = RingPos(here + step);
            Vector3 move = np - transform.position;
            transform.position = np;
            _climbOff = Vector3.zero;
            _kind = RouteKind.Catwalk;
            _speed = speed;
            _moved = Mathf.Abs(d) > close;
            if (_moved && move.sqrMagnitude > 1e-6f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(Flat(move), Vector3.up), 1f - Mathf.Exp(-8f * Time.deltaTime));
            return Mathf.Abs(d) <= close;
        }

        void StartLeaving()
        {
            Siege = false;
            _rush = false;
            State = Phase.Leaving;
            int start = StartNode();
            int leg = LegAwayFromPlayer();
            if (start < 0 || leg < 0 || !PathTo(leg, null))
            {
                Done();
                return;
            }
        }

        void Leave()
        {
            if (Step()) Done();
        }

        void Done()
        {
            State = Phase.Away;
            _pathIdx = -1;
            if (walker != null) walker.Stop();
            if (sounds != null) sounds.SetMotion(RouteKind.Ground, 0f, false, true);
            Finished?.Invoke();
        }

        void Eat(Way how)
        {
            How = how;
            State = Phase.Inside;
            FaceTowards(PlayerFeet(), true);
            Debug.Log(how == Way.Door ? "[Echo] The cab door was open. It's in."
                : how == Way.BrokeIn ? "[Echo] It came in through the door." : "[Echo] It caught the player on the catwalk.");
            GotIn?.Invoke();
        }

        // ------------------------------------------------------------------ moving along routes
        bool Following => _pathIdx >= 0 && _pathIdx < _path.Count;

        bool PathTo(int goal, Func<TowerRoutes.Edge, bool> passable)
        {
            int start = StartNode();
            if (start < 0 || goal < 0 || !_routes.FindPath(start, goal, passable, _scratch)) return false;
            _path.Clear();
            _path.AddRange(_scratch);
            _pathIdx = 0;
            // already on its way along the first stretch: carry on to its far end rather than going back
            if (_path.Count > 1 && (_routes.Pos(_path[1]) - transform.position).sqrMagnitude <
                                   (_routes.Pos(_path[1]) - _routes.Pos(_path[0])).sqrMagnitude)
                _pathIdx = 1;
            return true;
        }

        int StartNode()
        {
            if (Following)
            {
                int next = _path[_pathIdx];
                int prev = _pathIdx > 0 ? _path[_pathIdx - 1] : -1;
                if (prev < 0) return next;
                return (_routes.Pos(next) - transform.position).sqrMagnitude <= (_routes.Pos(prev) - transform.position).sqrMagnitude ? next : prev;
            }
            if (_atNode >= 0 && (_routes.Pos(_atNode) - transform.position).sqrMagnitude < 0.25f) return _atNode;
            var zone = _routes.ZoneAt(transform.position + Vector3.up * 0.1f);
            if (zone == TowerZone.Ground && transform.position.y - EchoProwl.Ground(transform.position) > 0.6f) zone = TowerZone.Climbing;
            int i = _routes.Nearest(transform.position, n => n.zone == zone);
            return i >= 0 ? i : _routes.Nearest(transform.position, null);
        }

        /// <summary>Moves along the route. True once it's at the end.</summary>
        bool Step()
        {
            if (!Following) return true;
            int target = _path[_pathIdx];
            RouteKind kind = RouteKind.Catwalk;
            if (_pathIdx > 0)
            {
                var e = _routes.EdgeBetween(_path[_pathIdx - 1], target);
                if (e.HasValue) kind = e.Value.kind;
            }
            else kind = _routes.nodes[target].zone == TowerZone.Climbing ? RouteKind.Climb : RouteKind.Catwalk;
            float speed = kind == RouteKind.Climb ? climbSpeed
                : kind == RouteKind.Ground ? runSpeed
                : State == Phase.Stalking ? stalkSpeed
                : State == Phase.Leaving ? catwalkSpeed * 0.8f
                : State == Phase.Hunting && _rush ? rushSpeed
                : catwalkSpeed;
            if (MoveTowards(_routes.Pos(target), Speed(speed), kind, kind == RouteKind.Ground))
            {
                _atNode = target;
                _pathIdx++;
                if (!Following) return true;
            }
            return false;
        }

        // where it's held out from the route while climbing (see climbStandOff); the route itself is the leg
        Vector3 _climbOff;

        bool MoveTowards(Vector3 target, float speed, RouteKind kind, bool onGround)
        {
            Vector3 p = transform.position - _climbOff;
            Vector3 d = target - p;
            if (onGround) d.y = 0f;
            float dist = d.magnitude;
            float step = speed * Time.deltaTime;
            Vector3 np = dist <= step ? (onGround ? new Vector3(target.x, p.y, target.z) : target) : p + d / Mathf.Max(dist, 1e-5f) * step;
            if (onGround) np.y = EchoProwl.Ground(np);
            // out on the leg's outside face; easing in over the last stretch, as it comes up over the railing
            Vector3 wantOff = Vector3.zero;
            if (kind == RouteKind.Climb && tower != null)
            {
                Vector3 outward = Flat(np - tower.position);
                float overRail = TowerRoutes.CabFloorY + 1.25f - tower.InverseTransformPoint(np).y;
                if (outward.sqrMagnitude > 1e-4f) wantOff = outward.normalized * climbStandOff * Mathf.Clamp01(overRail / 1.5f);
            }
            _climbOff = Vector3.MoveTowards(_climbOff, wantOff, 2f * Time.deltaTime);
            transform.position = np + _climbOff;
            _moved = dist > 1e-4f;
            _kind = kind;
            _speed = speed;

            Quaternion want = transform.rotation;
            if (kind == RouteKind.Climb)
            {
                // face the tower and lean into it, going up or down
                Vector3 inward = Flat(tower.position - np);
                if (inward.sqrMagnitude > 1e-4f)
                    want = Quaternion.LookRotation(inward, Vector3.up) * Quaternion.Euler(climbLean, 0f, 0f);
            }
            else
            {
                Vector3 h = Flat(d);
                if (h.sqrMagnitude > 1e-4f) want = Quaternion.LookRotation(h, Vector3.up);
            }
            transform.rotation = Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-8f * Time.deltaTime));
            return dist <= step;
        }

        void FaceTowards(Vector3 point, bool snap = false, float rate = 5f)
        {
            Vector3 h = Flat(point - transform.position);
            if (h.sqrMagnitude < 1e-4f) return;
            var want = Quaternion.LookRotation(h, Vector3.up);
            transform.rotation = snap ? want : Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-rate * Time.deltaTime));
        }

        // ------------------------------------------------------------------ helpers
        float Scale => transform.lossyScale.y;
        float Speed(float baseSpeed) => baseSpeed * Mathf.Lerp(1f, speedAtFull, aggression);

        /// <summary>Every point along the line from a to b is in the same part of the tower (no cutting through the cab's walls).</summary>
        bool ClearLine(Vector3 a, Vector3 b, TowerZone zone)
        {
            for (int i = 1; i <= 6; i++)
                if (_routes.ZoneAt(Vector3.Lerp(a, b, i / 6f) + Vector3.up * 0.1f) != zone) return false;
            return true;
        }

        /// <summary>Pushes a point on the catwalk out past the cab's walls.</summary>
        Vector3 OutsideCab(Vector3 world)
        {
            Vector3 p = tower.InverseTransformPoint(world);
            const float min = TowerRoutes.CabHalf + 0.3f;
            if (Mathf.Abs(p.x) < min && Mathf.Abs(p.z) < min)
            {
                if (Mathf.Abs(p.x) > Mathf.Abs(p.z)) p.x = Mathf.Sign(p.x) * min;
                else p.z = Mathf.Sign(p.z) * min;
            }
            return tower.TransformPoint(p);
        }

        /// <summary>The nearest leg it can get down without running past the player.</summary>
        int LegAwayFromPlayer()
        {
            Vector3 me = transform.position, player = PlayerFeet();
            float meToPlayer = Flat(player - me).magnitude;
            int best = -1;
            float bestScore = float.PositiveInfinity;
            foreach (int b in _routes.LegBases)
            {
                Vector3 top = _routes.Pos(_routes.Nearest(_routes.Pos(b), n => n.zone == TowerZone.Catwalk));
                float score = Flat(top - me).magnitude;
                // a way down past the player (its top nearer them than we are, on our side) is a last resort
                if (Flat(top - player).magnitude < meToPlayer && Vector3.Dot(Flat(top - me), Flat(player - me)) > 0f) score += 100f;
                if (score < bestScore) { bestScore = score; best = b; }
            }
            return best;
        }

        int NearestLeg(Vector3 from)
        {
            int best = -1;
            float bestD = float.PositiveInfinity;
            foreach (int b in _routes.LegBases)
            {
                float d = Flat(_routes.Pos(b) - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = b; }
            }
            return best;
        }

        TowerZone PlayerZone() => _routes.ZoneAt(PlayerFeet() + Vector3.up * 0.1f);

        Vector3 PlayerFeet()
        {
            var cam = Camera.main;
            if (cam == null) return Vector3.up * 1000f;
            // eyes to feet: the first floor below the eyes that isn't the player's own body (or this)
            Vector3 eye = cam.transform.position;
            var rig = cam.transform.root;
            int n = Physics.RaycastNonAlloc(eye, Vector3.down, _feetHits, 2.5f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                var c = _feetHits[i].collider;
                if (c is CharacterController || c.transform.IsChildOf(rig) || c.transform.IsChildOf(transform)) continue;
                best = Mathf.Min(best, _feetHits[i].distance);
            }
            return float.IsPositiveInfinity(best) ? eye - Vector3.up * 1.6f : eye - Vector3.up * best;
        }

        readonly RaycastHit[] _feetHits = new RaycastHit[8];

        static Vector3 Ground(Vector3 p)
        {
            p.y = EchoProwl.Ground(p);
            return p;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
