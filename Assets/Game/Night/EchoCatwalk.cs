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
    /// player is outside or not; with the player shut in, it stares in through the glass for
    /// <see cref="siegeStareSeconds"/>, then throws the door open and comes in. The flashlight still drives it off.
    /// </summary>
    public class EchoCatwalk : MonoBehaviour
    {
        public enum Phase { Away, ToLeg, Climbing, Hunting, Stalking, Entering, Leaving, Inside }
        public enum Way { Catwalk, Door }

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
        [Tooltip("Within this distance it stops following the catwalk and goes straight for the player.")]
        public float approachRange = 3f;
        [Tooltip("How far in front of the player it stands to eat them.")]
        public float eatDistance = 1.15f;
        [Tooltip("Seconds of flashlight on it before it climbs down (no insanity / full bar).")]
        public Vector2 repelSeconds = new Vector2(1f, 3f);

        [Header("Siege (high insanity)")]
        [Tooltip("Seconds it stares in through the glass before it breaks in (at the siege threshold / a full bar).")]
        public Vector2 siegeStareSeconds = new Vector2(25f, 12f);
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
        public bool CanBeRepelled => State == Phase.ToLeg || State == Phase.Climbing || State == Phase.Hunting ||
                                     State == Phase.Stalking || State == Phase.Entering;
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
            Debug.Log("[Echo] Driven off the catwalk by the light.");
            if (sounds != null) sounds.Shriek(transform.position + transform.up * 2f * Scale);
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
                case Phase.Entering: Hunt(); break;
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
            // breaking in: the player can't hold the door shut against it
            if (Siege && State == Phase.Entering && cabDoor != null && !cabDoor.IsOpen) cabDoor.Open();
            var pz = PlayerZone();
            bool doorOpen = cabDoor == null || cabDoor.OpenAmount > 0.6f;
            if (pz == TowerZone.Cab && !doorOpen && State != Phase.Entering) { StartStalking(); return; }
            if (pz != TowerZone.Cab && pz != TowerZone.Catwalk) { StartLeaving(); return; }   // went down the hatch

            Vector3 feet = PlayerFeet();
            var mz = _routes.ZoneAt(transform.position + Vector3.up * 0.1f);
            Vector3 d = feet - transform.position;
            Vector3 stand = feet - Flat(d).normalized * eatDistance;
            stand.y = transform.position.y;
            if (pz == TowerZone.Catwalk) stand = OutsideCab(stand);
            if (mz == pz && Flat(d).magnitude < approachRange && Mathf.Abs(d.y) < 1.5f && ClearLine(transform.position, stand, pz))
            {
                _pathIdx = -1;
                if (MoveTowards(stand, Speed(catwalkSpeed), RouteKind.Catwalk, false)) Eat(pz == TowerZone.Cab ? Way.Door : Way.Catwalk);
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
            State = Phase.Stalking;
            _pathIdx = -1;
            _waitUntil = 0f;
            if (float.IsPositiveInfinity(_stalkUntil))
                _stalkUntil = Time.time + (Siege ? Mathf.Lerp(siegeStareSeconds.x, siegeStareSeconds.y, aggression)
                                                 : Mathf.Lerp(stalkSeconds.x, stalkSeconds.y, aggression));
        }

        void Stalk()
        {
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

        /// <summary>The siege's end: the door flies open and it comes in for the player.</summary>
        void BreakIn()
        {
            Debug.Log("[Echo] It's done staring. It throws the door open.");
            if (cabDoor != null) { cabDoor.Unlock(); cabDoor.Open(); }
            Vector3 at = cabDoor != null ? cabDoor.transform.position : transform.position;
            if (breakInSound.clip != null) Sfx.Play(breakInSound, at, 1f, 20f);
            else if (sounds != null) sounds.Shriek(transform.position + transform.up * 2f * Scale);
            State = Phase.Entering;
            _pathIdx = -1;
            _goal = -1;
            _repathAt = 0f;
            _stalkUntil = float.PositiveInfinity;
        }

        void StartLeaving()
        {
            Siege = false;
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
            Debug.Log(how == Way.Door ? "[Echo] The cab door was open. It's in." : "[Echo] It caught the player on the catwalk.");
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

        void FaceTowards(Vector3 point, bool snap = false)
        {
            Vector3 h = Flat(point - transform.position);
            if (h.sqrMagnitude < 1e-4f) return;
            var want = Quaternion.LookRotation(h, Vector3.up);
            transform.rotation = snap ? want : Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-5f * Time.deltaTime));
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
