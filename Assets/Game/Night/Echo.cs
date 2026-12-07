using System;
using System.Collections;
using System.Collections.Generic;
using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The Echo's body: the one skinwalker, and the one place that decides what it does. It's always in exactly one
    /// <see cref="State"/>, and only this changes it:
    /// <list type="bullet">
    /// <item><b>Prowling</b> the forest below the tower (<see cref="EchoProwl"/>), and once a night at the photo spot.</item>
    /// <item><b>Posing</b> where a fake sent the player to look (<see cref="EchoSightings"/> asks, <see cref="TryPose"/>).</item>
    /// <item><b>Climbing</b> the stairs (<see cref="EchoStairs"/>): from 2 AM now and then, sooner after a lure.</item>
    /// <item><b>Catwalk</b>: from 2 AM, if the player stays out on the catwalk too long, it climbs a leg and comes for
    ///   them (<see cref="EchoCatwalk"/>).</item>
    /// <item><b>Siege</b>: any time in the night once insanity reaches <see cref="siegeAt"/>, it climbs to the catwalk
    ///   even with the player shut in, stares in through the glass, then breaks in. Calming down below
    ///   <see cref="siegeCalmBelow"/> before it does calls it off; the flashlight drives it down as usual.</item>
    /// <item><b>Inside</b>: the trapdoor was open (<see cref="Caught"/>). <b>Gone</b>: dawn, or another ending.</item>
    /// </list>
    /// Priority: an ending, then a stairs or catwalk visit (either cuts a pose or the photo spot short), then a pose, then
    /// the prowl. <see cref="Aggression"/>, from the insanity bar, makes the visits faster and harder to drive off.
    /// Anything that sees it calls <see cref="Seen"/> (the flashlight's eyeshine, the binoculars, a stare at a pose);
    /// what that does depends on the state: prowling, it freezes and stares back, then goes; on the stairs, only the
    /// flashlight counts, and enough of it drives it down; posing, the sign's reaction plays. Watching it costs insanity,
    /// the same rate wherever it is (<see cref="Charge"/>; the signs that aren't the body cost the same).
    /// The night's time and dawn come from the <see cref="NightDirector"/>.
    /// </summary>
    [RequireComponent(typeof(SkinwalkerController))]
    public class Echo : MonoBehaviour
    {
        public enum State { Prowling, Posing, Climbing, Inside, Gone, Catwalk }
        /// <summary>How it got the player.</summary>
        public enum CaughtBy { Trapdoor, Catwalk, Door, BrokeIn }
        public enum SeenBy { Flashlight, Binoculars, Eyes }

        public static Echo Instance { get; private set; }

        public NightDirector director;
        public EchoPool pool;
        [Tooltip("The forest prowl. Empty = on the same object; none = it waits out of sight between visits.")]
        public EchoProwl prowl;
        [Tooltip("The stairs. Empty = on the same object.")]
        public EchoStairs stairs;
        [Tooltip("Coming for a player who stays out on the catwalk. Empty = on the same object; none = the catwalk is safe.")]
        public EchoCatwalk catwalk;
        [Tooltip("Its noises on the stairs and the catwalk. Empty = on the same object. Silent while it prowls.")]
        public SkinwalkerSounds sounds;
        public EchoSightings sightings;
        [Tooltip("What something looking at it aims at: the middle of its chest.")]
        public Transform aim;

        [Header("Stairs visits")]
        [Tooltip("In-game minute it first comes (2 AM).")]
        public int fromMinute = 120;
        [Tooltip("Real seconds between visits at Low, Mid and High insanity (± a quarter).")]
        public Vector3 visitEvery = new Vector3(80f, 60f, 40f);
        [Tooltip("A visit this many seconds after the player falls for a lure.")]
        public float afterLure = 12f;
        [Tooltip("Seconds the player has, after a fake that wants them out or the trapdoor open, to fall for it.")]
        public float lureWindow = 20f;

        [Tooltip("Plays from the stairs below when the player falls for a lure (steps out for a fake, opens the " +
                 "trapdoor): the tell that doing what the voice asked is what brought it. Empty = a heavy, slow footstep.")]
        public SoundCue lureTell;

        [Header("Aggression")]
        [Tooltip("How much the insanity bar drives its aggression: at 1, a full bar makes it fully aggressive.")]
        [Range(0f, 1f)] public float insanityInfluence = 1f;

        [Header("Siege (high insanity)")]
        [Tooltip("Insanity (0-100) at which it comes up onto the catwalk for the player wherever they are.")]
        [Range(0f, 100f)] public float siegeAt = 75f;
        [Tooltip("Insanity below which a siege still staring in is called off (it leaves instead of breaking in).")]
        [Range(0f, 100f)] public float siegeCalmBelow = 62f;
        [Tooltip("Real seconds after a catwalk visit before a siege can start.")]
        public float siegeCooldown = 35f;

        [Header("Getting in")]
        [Tooltip("Seconds it stands in the cab, watching the player, before it lunges.")]
        public float stareSeconds = 2.5f;
        [Tooltip("The same, once it's come in through the cab door or caught them on the catwalk: it's on the player " +
                 "almost at once.")]
        public float stareAtDoorSeconds = 0.4f;

        [Header("Watching it")]
        public float insanityPerSecond = 1.5f;
        [Tooltip("Most one sighting costs.")]
        public float maxPerSighting = 6f;

        [Header("Posing far off")]
        [Tooltip("Drawn unlit while it poses out in the forest, so it reads at fifty metres at night. Empty = as it is.")]
        public Material paleMaterial;
        public Material eyeMaterial;
        public Material bloodMaterial;

        public const float DefaultInsanityPerSecond = 1.5f, DefaultMaxPerSighting = 6f;

        public State Now { get; private set; }
        /// <summary>Something can see it right now.</summary>
        public bool IsSeen => Time.time - _lastSeen < 0.25f;
        /// <summary>Seconds it's been seen without a break, this sighting.</summary>
        public float SeenFor => IsSeen ? Time.time - _seenSince : 0f;
        /// <summary>Seconds of flashlight on it on this visit up the stairs.</summary>
        public float Exposure { get; private set; }
        /// <summary>How far through the night, 0 (midnight) .. 1 (dawn).</summary>
        public float NightFraction
        {
            get
            {
                var clock = director != null ? director.clock : NightClock.Instance;
                return clock != null ? Mathf.Clamp01(clock.Elapsed / clock.nightLength) : 0f;
            }
        }
        /// <summary>0 (calm) .. 1 (frenzied), from the insanity bar: faster, harder to drive off, back sooner.</summary>
        public float Aggression => Mathf.Clamp01((InsanityMeter.Instance != null ? InsanityMeter.Instance.Normalized : 0f) * insanityInfluence);
        /// <summary>How it got the player (when <see cref="Now"/> is Inside).</summary>
        public CaughtBy How { get; private set; }
        /// <summary>The state changed (old, new).</summary>
        public event Action<State, State> Changed;
        /// <summary>It got in: the night is over.</summary>
        public event Action Caught;

        SkinwalkerController _walker;
        SkinwalkerIdle _idle;
        Renderer[] _renderers;
        readonly Dictionary<Renderer, Material[]> _ownMaterials = new Dictionary<Renderer, Material[]>();
        float _lastSeen = -999f, _seenSince, _flashlightAt = -999f, _watched, _nextVisit = -1f, _lureUntil, _idleTurn;
        float _outsideFor, _catwalkAgain, _siegeAgain;
        bool _signPose, _photoDone, _caughtSent, _ended;
        Lure _lure;

        void Awake()
        {
            Instance = this;
            _walker = GetComponent<SkinwalkerController>();
            _idle = GetComponentInChildren<SkinwalkerIdle>();
            if (_idle != null) _idleTurn = _idle.turnSpeed;
            // its own body, not the eyeshine glints (EchoEyeshine adds those, and draws them itself)
            _renderers = System.Array.FindAll(GetComponentsInChildren<Renderer>(true), r => !r.name.StartsWith("Eyeshine"));
            if (prowl == null) prowl = GetComponent<EchoProwl>();
            if (stairs == null) stairs = GetComponent<EchoStairs>();
            if (catwalk == null) catwalk = GetComponent<EchoCatwalk>();
            if (sounds == null) sounds = GetComponent<SkinwalkerSounds>();
            if (aim == null) aim = transform;
            if (_walker != null) _walker.onBite.AddListener(OnBite);
            Now = State.Prowling;
        }

        void OnEnable()
        {
            if (director != null) director.FakeHeard += OnFake;
            if (stairs != null) { stairs.Finished += OnStairsDone; stairs.GotIn += OnGotIn; }
            if (catwalk != null) { catwalk.Finished += OnCatwalkDone; catwalk.GotIn += OnCatwalkGotIn; }
            if (stairs != null && stairs.trapdoor != null) stairs.trapdoor.onOpened.AddListener(OnTrapdoorOpened);
            if (stairs != null && stairs.trapdoorLock != null) stairs.trapdoorLock.Changed += OnLockChanged;
        }

        void OnDisable()
        {
            if (director != null) director.FakeHeard -= OnFake;
            if (stairs != null) { stairs.Finished -= OnStairsDone; stairs.GotIn -= OnGotIn; }
            if (catwalk != null) { catwalk.Finished -= OnCatwalkDone; catwalk.GotIn -= OnCatwalkGotIn; }
            if (stairs != null && stairs.trapdoor != null) stairs.trapdoor.onOpened.RemoveListener(OnTrapdoorOpened);
            if (stairs != null && stairs.trapdoorLock != null) stairs.trapdoorLock.Changed -= OnLockChanged;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            // without a prowl it waits out of sight between visits
            Show(prowl != null);
            if (prowl != null) prowl.StartWander(true);
        }

        // ------------------------------------------------------------------ being seen

        /// <summary>Call every frame something can see it.</summary>
        public void Seen(SeenBy by)
        {
            if (!Visible || Now == State.Gone) return;
            if (!IsSeen) _seenSince = Time.time;
            _lastSeen = Time.time;
            if (by == SeenBy.Flashlight) _flashlightAt = Time.time;
        }

        /// <summary>Whether it's drawn at all (it's hidden between visits when there's no prowl).</summary>
        public bool Visible => _renderers.Length == 0 || _renderers[0] == null || _renderers[0].enabled;

        /// <summary>Charges insanity for watching it (or one of its signs) for <paramref name="seconds"/>.</summary>
        public void Charge(string task, float seconds, string what) => ChargeAt(task, seconds, what, insanityPerSecond, maxPerSighting);

        internal static void ChargeAt(string task, float seconds, string what, float rate, float max)
        {
            if (seconds <= 0f) return;
            float cost = Mathf.Min(seconds * rate, max);
            TaskEvents.Report(new TaskResult(task, TaskOutcome.Failed, $"watched {what} for {seconds:0.0} s", cost));
        }

        // ------------------------------------------------------------------ the one loop

        void Update()
        {
            if (Now == State.Inside || Now == State.Gone) return;
            if (director != null && director.DawnDone)
            {
                End(NightOutcome.Ending.Dawn);
                return;
            }

            float ag = Aggression;
            if (stairs != null) stairs.aggression = ag;
            if (catwalk != null) catwalk.aggression = ag;

            // the catwalk: out there too long, and it comes
            if (catwalk != null && stairs != null && (Now == State.Prowling || Now == State.Posing && !_signPose) &&
                NightAllows && Time.time >= _catwalkAgain && stairs.PlayerOnCatwalk())
            {
                _outsideFor += Time.deltaTime;
                if (_outsideFor >= catwalk.Patience) ClimbToCatwalk();
            }
            else if (Now != State.Catwalk) _outsideFor = 0f;

            // the siege: too far gone, and it comes up for the player even inside
            float insanity = InsanityMeter.Instance != null ? InsanityMeter.Instance.Value : 0f;
            if (catwalk != null && SiegeAllowed && insanity >= siegeAt && Time.time >= _siegeAgain &&
                (Now == State.Prowling || Now == State.Posing && !_signPose))
                ClimbToCatwalk(true);
            if (Now == State.Catwalk && catwalk.Siege && insanity < siegeCalmBelow) catwalk.CallOff();

            // the stairs, by the clock or a lure
            if (Now != State.Climbing && Now != State.Catwalk && stairs != null)
            {
                if (_lure == Lure.Out && Time.time <= _lureUntil && stairs.PlayerOnCatwalk()) FellFor(Lure.Out);
                if (NightAllows)
                {
                    if (_nextVisit < 0f) Schedule();
                    if (Time.time >= _nextVisit && !(Now == State.Posing && IsSeen)) Visit();
                }
            }

            switch (Now)
            {
                case State.Climbing:
                    if (stairs.CanBeRepelled)
                    {
                        if (stairs.InBeam()) Seen(SeenBy.Flashlight);
                        if (Time.time - _flashlightAt < 0.1f)
                        {
                            Exposure += Time.deltaTime;
                            if (Exposure >= stairs.RepelSeconds) { stairs.Repel(); Exposure = 0f; }
                        }
                    }
                    else Exposure = 0f;
                    break;
                case State.Catwalk:
                    if (catwalk.CanBeRepelled)
                    {
                        if (stairs.InBeam()) Seen(SeenBy.Flashlight);
                        if (Time.time - _flashlightAt < 0.1f)
                        {
                            Exposure += Time.deltaTime;
                            if (Exposure >= catwalk.RepelSeconds) { catwalk.Repel(); Exposure = 0f; }
                        }
                    }
                    break;
                case State.Prowling:
                    if (prowl != null && PhotoDue && !IsSeen && !prowl.IsMoving) GoToPhotoSpot();
                    WatchCost();
                    break;
                case State.Posing:
                    if (!_signPose) WatchCost();    // a sign's watching is charged by the sightings
                    break;
            }
        }

        // what watching it in the forest costs: charged when the sighting ends
        void WatchCost()
        {
            if (IsSeen) _watched += Time.deltaTime;
            else if (_watched > 0f && Time.time - _lastSeen > 1f)
            {
                Charge("Echo", _watched, "the Echo in the forest");
                _watched = 0f;
            }
        }

        bool SiegeAllowed => director == null || director.BriefingDone && !director.DawnDone;

        bool NightAllows => director == null || director.BriefingDone && !director.DawnDone && director.Minute >= fromMinute;

        bool PhotoDue => prowl != null && prowl.photoSpot != null && !_photoDone && director != null && director.BriefingDone &&
                         director.Minute >= prowl.photoSpotHour * 60;

        void SetState(State next)
        {
            if (next == Now) return;
            var old = Now;
            Now = next;
            // it only makes its noises when it comes for the player; the prowl is silent
            if (sounds != null) sounds.SetHidden(!(next == State.Climbing || next == State.Catwalk || next == State.Inside));
            Debug.Log($"[Echo] {old} -> {next}.");
            Changed?.Invoke(old, next);
        }

        // ------------------------------------------------------------------ the stairs

        void Schedule()
        {
            int tier = pool != null ? pool.Tier : 0;
            float every = tier == 2 ? visitEvery.z : tier == 1 ? visitEvery.y : visitEvery.x;
            _nextVisit = Time.time + every * UnityEngine.Random.Range(0.75f, 1.25f);
        }

        /// <summary>A visit up the stairs, now (the schedule, a lure, or a test). It cuts a pose short.</summary>
        public void Visit()
        {
            if (stairs == null || Now == State.Inside || Now == State.Gone || Now == State.Climbing || Now == State.Catwalk) return;
            bool wasSign = Now == State.Posing && _signPose;
            if (prowl != null) prowl.Halt();
            EndLook();
            SetState(State.Climbing);
            Exposure = 0f;
            _flashlightAt = -999f;
            if (wasSign && sightings != null) sightings.Clear();     // the body was the sign: that sign's gone
            if (!stairs.Begin())
            {
                SetState(State.Prowling);
                if (prowl != null) prowl.StartWander(true);
                Schedule();
                return;
            }
            Show(true);
        }

        void OnStairsDone()
        {
            if (Now != State.Climbing) return;
            SetState(State.Prowling);
            if (prowl != null) prowl.StartWander(true); else Show(false);
            Schedule();
        }

        // ------------------------------------------------------------------ the catwalk

        /// <summary>Up a leg onto the catwalk, now (the player stayed out too long, or a test).</summary>
        public void ClimbToCatwalk() => ClimbToCatwalk(false);

        /// <summary>Up a leg onto the catwalk, now; with <paramref name="siege"/>, it comes in after the player.</summary>
        public void ClimbToCatwalk(bool siege)
        {
            if (catwalk == null || Now == State.Inside || Now == State.Gone || Now == State.Climbing || Now == State.Catwalk) return;
            bool wasSign = Now == State.Posing && _signPose;
            if (prowl != null) prowl.Halt();
            ChargeOpenSighting();
            EndLook();
            SetState(State.Catwalk);
            Exposure = 0f;
            _flashlightAt = -999f;
            if (wasSign && sightings != null) sightings.Clear();
            if (!(siege ? catwalk.BeginSiege() : catwalk.Begin()))
            {
                SetState(State.Prowling);
                if (prowl != null) prowl.StartWander(true);
                return;
            }
            Show(true);
        }

        void OnCatwalkDone()
        {
            if (Now != State.Catwalk) return;
            _outsideFor = 0f;
            _catwalkAgain = Time.time + catwalk.cooldown;
            _siegeAgain = Time.time + siegeCooldown;
            SetState(State.Prowling);
            if (prowl != null) prowl.StartWander(true); else Show(false);
            if (_nextVisit < Time.time + 10f) _nextVisit = Time.time + 10f;   // not straight up the stairs as well
        }

        void OnCatwalkGotIn()
        {
            How = catwalk.How == EchoCatwalk.Way.Door ? CaughtBy.Door
                : catwalk.How == EchoCatwalk.Way.BrokeIn ? CaughtBy.BrokeIn : CaughtBy.Catwalk;
            GetInside();
        }

        void OnGotIn()
        {
            How = CaughtBy.Trapdoor;
            GetInside();
        }

        void GetInside()
        {
            if (prowl != null) prowl.Halt();
            SetState(State.Inside);
            if (_walker != null) { _walker.Stop(); StartCoroutine(StareThenEat()); }
            else OnBite();
        }

        // a moment with it before the end: it stands in the cab and looks at the player
        IEnumerator StareThenEat()
        {
            if (_idle != null) { _idle.watchPlayer = true; _idle.turnSpeed = _idleTurn; }
            yield return new WaitForSeconds(How == CaughtBy.Trapdoor ? stareSeconds : stareAtDoorSeconds);
            // straight to the ending's lunge into the player's face: its own lunge-and-bite first would be two lunges
            OnBite();
        }

        void OnBite()
        {
            if (_caughtSent) return;
            _caughtSent = true;
            Caught?.Invoke();
        }

        // ------------------------------------------------------------------ lures

        void OnFake(RadioLine fake) => Lured(fake.wants);

        /// <summary>
        /// It just tried to draw the player out (a fake on the radio, a cry from the trees): doing what it wants within
        /// <see cref="lureWindow"/> brings it sooner.
        /// </summary>
        public void Lured(Lure wants)
        {
            if (wants == Lure.None) return;
            _lure = wants;
            _lureUntil = Time.time + lureWindow;
        }

        void OnTrapdoorOpened() => FellFor(Lure.Open);
        void OnLockChanged(bool locked) { if (!locked) FellFor(Lure.Open); }

        void FellFor(Lure what)
        {
            if (_lure != what || Time.time > _lureUntil) return;
            _lure = Lure.None;
            Debug.Log($"[Echo] The player fell for it ({what}): it's coming.");
            Tell();
            if (Now != State.Climbing && _nextVisit > Time.time + afterLure) _nextVisit = Time.time + afterLure;
        }

        /// <summary>A slow, heavy step on the stairs below, where its climb will start.</summary>
        void Tell()
        {
            if (stairs == null || stairs.path.Length == 0) return;
            var cue = lureTell;
            if (!cue.IsSet)
            {
                cue = stairs.footstep;
                if (!cue.IsSet) return;
                cue.pitch = (cue.pitch > 0f ? cue.pitch : 1f) * 0.7f;
                cue.pitchJitter = 0f;
                cue.volume = 1f;
            }
            var at = stairs.path[Mathf.Clamp(stairs.path.Length - stairs.climbFrom, 0, stairs.path.Length - 1)];
            Sfx.Play(cue, at.position, 1f, 60f);
        }

        // ------------------------------------------------------------------ posing

        /// <summary>
        /// Stands the body at <paramref name="spot"/> for a fake's sign, if it's free: prowling, and not being watched
        /// (it doesn't vanish from under the player's eyes). False: the sightings put out something else.
        /// </summary>
        public bool TryPose(Transform spot, EchoLook where)
        {
            if (spot == null || Now != State.Prowling || IsSeen) return false;
            if (prowl != null) prowl.Halt();
            ChargeOpenSighting();
            var p = spot.position;
            if (where != EchoLook.Stairs) p.y = EchoProwl.Ground(p);
            transform.SetPositionAndRotation(p, spot.rotation);
            if (_walker != null) _walker.Stop();
            if (_idle != null) { _idle.watchPlayer = false; _idle.turnSpeed = _idleTurn; }
            if (where != EchoLook.Stairs) Pale(true);
            Show(true);
            _signPose = true;
            SetState(State.Posing);
            return true;
        }

        /// <summary>The sign it was posing as is taken in: back to the forest, out of sight.</summary>
        public void EndPose()
        {
            if (Now != State.Posing || !_signPose) return;
            EndLook();
            SetState(State.Prowling);
            if (prowl != null) prowl.StartWander(true); else Show(false);
        }

        void GoToPhotoSpot()
        {
            _photoDone = true;
            ChargeOpenSighting();
            _signPose = false;
            SetState(State.Posing);
            prowl.StartVisit(prowl.photoSpot.position, prowl.photoSpotStay, () =>
            {
                if (Now != State.Posing || _signPose) return;
                ChargeOpenSighting();
                SetState(State.Prowling);
                prowl.StartWander(false);
            });
        }

        void ChargeOpenSighting()
        {
            if (_watched > 0f) Charge("Echo", _watched, "the Echo in the forest");
            _watched = 0f;
        }

        // puts its own look back: lit, head free
        void EndLook()
        {
            _signPose = false;
            Pale(false);
            if (_idle != null) { _idle.watchPlayer = true; _idle.turnSpeed = _idleTurn; }
        }

        void Pale(bool on)
        {
            if (on && paleMaterial == null) return;
            foreach (var r in _renderers)
            {
                if (r == null) continue;
                if (on)
                {
                    if (!_ownMaterials.ContainsKey(r)) _ownMaterials[r] = r.sharedMaterials;
                    var own = _ownMaterials[r];
                    var pale = new Material[own.Length];
                    for (int i = 0; i < own.Length; i++)
                    {
                        var m = own[i];
                        pale[i] = m == null ? paleMaterial
                            : m.name.Contains("Eye") && eyeMaterial != null ? eyeMaterial
                            : (m.name.Contains("Blood") || m.name.Contains("Mouth")) && bloodMaterial != null ? bloodMaterial
                            : paleMaterial;
                    }
                    r.sharedMaterials = pale;
                }
                else if (_ownMaterials.TryGetValue(r, out var own)) r.sharedMaterials = own;
            }
        }

        void Show(bool shown)
        {
            foreach (var r in _renderers)
                if (r != null) r.enabled = shown;
            if (!shown && sounds != null) sounds.SetHidden(true);
        }

        // ------------------------------------------------------------------ the end

        /// <summary>The night is over. At dawn it leaves for good; otherwise it stops where it is.</summary>
        public void End(NightOutcome.Ending ending)
        {
            if (_ended) return;
            _ended = true;
            if (ending == NightOutcome.Ending.Caught || Now == State.Inside) return;
            bool wasSign = Now == State.Posing && _signPose;
            ChargeOpenSighting();
            EndLook();
            if (stairs != null) stairs.Halt();
            if (catwalk != null) catwalk.Halt();
            if (prowl != null) prowl.Halt();
            SetState(State.Gone);
            if (wasSign && sightings != null) sightings.Clear();
            if (ending == NightOutcome.Ending.Dawn && prowl != null && prowl.leaveAtDawn) prowl.StartLeave();
        }
    }
}
