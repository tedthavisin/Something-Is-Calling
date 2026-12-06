using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>What a sign does once the player has stared at it long enough.</summary>
    public enum EchoReaction
    {
        /// <summary>It's gone the moment the player looks away (or lowers the binoculars).</summary>
        Gone,
        /// <summary>Its head turns to the tower; then it's gone the moment the player looks away.</summary>
        Turn,
        /// <summary>The eyes go out, come back a metre closer, then go out for good.</summary>
        Blink,
    }

    /// <summary>One thing the Echo can put out where a fake sends the player to look.</summary>
    [Serializable]
    public class EchoSign
    {
        public string id;
        public GameObject root;
        [Tooltip("What the player has to look at to count as watching it.")]
        public Transform aim;
        public EchoReaction reaction;
        [Tooltip("Compass sides it may stand on. Empty = only the stairs.")]
        public Side[] sides = new Side[0];
        [Tooltip("It can stand on the stairs (seen through the catwalk gap).")]
        public bool stairs;
        [Tooltip("Not shown below this much insanity.")]
        public float minInsanity;
        [Tooltip("How much likelier it is to be picked at high insanity.")]
        public float highWeight = 1f;
        [Tooltip("Turn: the skinwalker's idle script, whose head follows the camera once it reacts.")]
        public SkinwalkerIdle watcher;
        [Tooltip("Turn, when there is no skinwalker: this turns to face the tower.")]
        public Transform head;
        [Tooltip("Blink: the eyes.")]
        public Renderer[] eyes = new Renderer[0];
        [Tooltip("The Echo itself (root is its body): posed there by the Echo, only when it's free.")]
        public bool body;
    }

    /// <summary>
    /// When an Echo fake tells the player to look somewhere (<see cref="RadioLine.look"/>), something of the Echo's is out
    /// there instead of what was reported: signs of the monster, or the monster itself. Watching it costs insanity; stare
    /// long enough and it reacts. It's gone at the next real report (<see cref="NightDirector"/>), and at dawn.
    /// The signs that are the monster itself are the one body: <see cref="Echo.TryPose"/> stands it there if it's free,
    /// and if not (on the stairs, or being watched) something else goes out. Watching costs what watching the Echo
    /// anywhere costs (<see cref="Echo.Charge"/>).
    /// </summary>
    public class EchoSightings : MonoBehaviour
    {
        public List<EchoSign> signs = new List<EchoSign>();
        [Tooltip("Where a sign stands on each side, North, East, South, West: off to one side of the real reports' spots.")]
        public Transform[] spots = new Transform[4];
        [Tooltip("The highest stair waypoint that can be seen from the platform.")]
        public Transform stairsSpot;
        [Tooltip("Where on the platform the stairs spot can be seen from (found by setup; for reference and tests).")]
        public Transform stairsLookout;
        public SightingDetector detector;
        [Tooltip("The Echo: the body the monster signs pose, and what watching costs.")]
        public Echo body;
        [Tooltip("The stair core: the view through it isn't blocked by the stairs' own frame.")]
        public Bounds stairsSeeThrough;

        [Header("Watching")]
        public float reactAfter = 2.5f;
        [Tooltip("Above this insanity, signs with a high weight are picked more.")]
        public float highInsanity = 70f;

        public EchoSign Current { get; private set; }
        public EchoLook Where { get; private set; }
        public float Watched { get; private set; }
        public bool Reacted { get; private set; }
        public event Action<EchoSign> Shown;
        public event Action<EchoSign> Reacting;
        public event Action<EchoSign> Hidden;

        readonly System.Random _rng = new System.Random();
        string _last = "";
        float _lookedAway, _blinkAt;
        int _blinkStep;
        bool _throughBinoculars;

        void Awake()
        {
            foreach (var s in signs) if (s.root != null && !s.body) s.root.SetActive(false);
        }

        static float Insanity => InsanityMeter.Instance != null ? InsanityMeter.Instance.Value : 0f;

        /// <summary>Puts something out where a fake told the player to look, in place of whatever was out before.</summary>
        public void Post(EchoLook look)
        {
            Clear();
            if (look == EchoLook.None) return;
            Transform spot;
            List<EchoSign> pick;
            if (look == EchoLook.Stairs)
            {
                spot = stairsSpot;
                pick = signs.Where(s => s.stairs && s.root != null).ToList();
            }
            else
            {
                var side = (Side)((int)look - 1);
                spot = spots != null && spots.Length > (int)side ? spots[(int)side] : null;
                pick = signs.Where(s => s.root != null && s.sides.Contains(side) && Insanity >= s.minInsanity).ToList();
            }
            if (spot == null || pick.Count == 0)
            {
                Debug.Log($"[Echo] Nothing to put out at {look}.");
                return;
            }
            var all = new List<EchoSign>(pick);
            if (pick.Count > 1) pick.RemoveAll(s => s.id == _last);
            var sign = Weighted(pick);
            if (sign.body && (body == null || !body.TryPose(spot, look)))
            {
                // the Echo's busy (on the stairs, or someone's watching it): something of its own instead, even the
                // same as last time
                pick = all;
                pick.RemoveAll(s => s.body);
                if (pick.Count == 0)
                {
                    Debug.Log($"[Echo] Nothing to put out at {look}: the Echo's busy.");
                    return;
                }
                sign = Weighted(pick);
            }
            if (!sign.body)
            {
                sign.root.transform.SetPositionAndRotation(spot.position, spot.rotation);
                if (sign.watcher != null) sign.watcher.watchPlayer = false;
                sign.root.SetActive(true);
            }
            foreach (var e in sign.eyes) if (e != null) e.enabled = true;
            Current = sign;
            Where = look;
            Watched = 0f;
            Reacted = false;
            _blinkStep = 0;
            _last = sign.id;
            Debug.Log($"[Echo] {sign.id} out at {look}.");
            Shown?.Invoke(sign);
        }

        EchoSign Weighted(List<EchoSign> pick)
        {
            bool high = Insanity >= highInsanity;
            float total = pick.Sum(s => high ? s.highWeight : 1f);
            float r = (float)_rng.NextDouble() * total;
            foreach (var s in pick)
            {
                r -= high ? s.highWeight : 1f;
                if (r <= 0f) return s;
            }
            return pick[pick.Count - 1];
        }

        /// <summary>Takes in whatever is out, and charges for the watching.</summary>
        public void Clear()
        {
            if (Current == null) return;
            var sign = Current;
            Current = null;
            if (sign.body)
            {
                foreach (var e in sign.eyes) if (e != null) e.enabled = true;
                if (body != null) body.EndPose();
            }
            else sign.root.SetActive(false);
            string what = $"the {sign.id} at {Where}";
            if (body != null) body.Charge("Echo sign", Watched, what);
            else Echo.ChargeAt("Echo sign", Watched, what, Echo.DefaultInsanityPerSecond, Echo.DefaultMaxPerSighting);
            Hidden?.Invoke(sign);
        }

        void Update()
        {
            var sign = Current;
            if (sign == null) return;
            // the Echo was posing here and has gone (up the stairs, or the night's over)
            if (sign.body && (body == null || body.Now != Echo.State.Posing))
            {
                Clear();
                return;
            }
            var cam = Camera.main;
            if (cam == null || sign.aim == null) return;
            bool looking = detector != null
                ? detector.CanSee(cam.transform.position, cam.transform.forward, sign.aim.position,
                                  Where == EchoLook.Stairs ? stairsSeeThrough : default)
                : Vector3.Angle(cam.transform.forward, sign.aim.position - cam.transform.position) < 8f;
            if (looking)
            {
                Watched += Time.deltaTime;
                _lookedAway = 0f;
                _throughBinoculars = Binoculars.LookingThrough;
                if (sign.body && body != null) body.Seen(_throughBinoculars ? Echo.SeenBy.Binoculars : Echo.SeenBy.Eyes);
            }
            else _lookedAway += Time.deltaTime;

            if (!Reacted && Watched >= reactAfter)
            {
                Reacted = true;
                React(sign);
            }
            if (!Reacted) return;
            switch (sign.reaction)
            {
                case EchoReaction.Blink:
                    Blink(sign);
                    break;
                default:
                    // gone when you look again
                    if (_lookedAway > 0.4f || (_throughBinoculars && !Binoculars.LookingThrough)) Clear();
                    break;
            }
        }

        void React(EchoSign sign)
        {
            Debug.Log($"[Echo] {sign.id} reacts ({sign.reaction}).");
            if (sign.reaction == EchoReaction.Turn)
            {
                if (sign.watcher != null)
                {
                    sign.watcher.watchPlayer = true;
                    sign.watcher.turnSpeed = 3f;
                }
                else if (sign.head != null && Camera.main != null)
                {
                    var to = Camera.main.transform.position - sign.head.position;
                    sign.head.rotation = Quaternion.LookRotation(to);
                }
            }
            if (sign.reaction == EchoReaction.Blink) _blinkAt = Time.time;
            Reacting?.Invoke(sign);
        }

        void Blink(EchoSign sign)
        {
            float t = Time.time - _blinkAt;
            if (_blinkStep == 0)
            {
                SetEyes(sign, false);
                _blinkStep = 1;
            }
            else if (_blinkStep == 1 && t > 0.7f)
            {
                // back, a metre closer
                var root = sign.root.transform;
                var cam = Camera.main;
                if (cam != null)
                {
                    var to = cam.transform.position - root.position;
                    to.y = 0f;
                    root.position += to.normalized;
                }
                SetEyes(sign, true);
                _blinkStep = 2;
            }
            else if (_blinkStep == 2 && t > 1.6f) Clear();
        }

        static void SetEyes(EchoSign sign, bool on)
        {
            if (sign.eyes.Length == 0) sign.root.SetActive(on);
            foreach (var e in sign.eyes) if (e != null) e.enabled = on;
        }
    }
}
