using System.Collections.Generic;
using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Now and then, while the Echo prowls, someone cries out from deep in the trees: a man or a girl calling for help,
    /// or a scream with no words. Never close, never loud (barely above the wind), from the way the Echo is out there.
    /// It's the Echo, drawing the player out: stepping out onto the catwalk soon after counts as falling for it, the
    /// same as for a fake on the radio, and brings it up the stairs sooner.
    /// Rare: a few a night at most, at random, never the same cry until each has been heard.
    /// </summary>
    public class EchoLureCries : MonoBehaviour
    {
        public NightDirector director;
        public Echo echo;
        [Tooltip("The cries (Monster/Skinwalker/Audio/Lure). Played at random, each once before any comes again.")]
        public AudioClip[] cries;

        [Header("When")]
        [Tooltip("In-game minute the first one can come (12:30 AM).")]
        public int fromMinute = 30;
        [Tooltip("In-game minute the last one can come (5:30 AM).")]
        public int untilMinute = 330;
        [Tooltip("Real seconds between cries (random in this range); a frenzied Echo cries a little more often.")]
        public Vector2 every = new Vector2(95f, 170f);
        [Tooltip("At full aggression the gap is this fraction of it.")]
        [Range(0.3f, 1f)] public float atFullAggression = 0.7f;
        [Tooltip("Real seconds after it's first allowed before the first one (random in this range).")]
        public Vector2 firstAfter = new Vector2(30f, 80f);
        [Tooltip("When one is due but can't play (someone's talking, the Echo's busy), try again this much later.")]
        public float retry = 6f;

        [Header("Where")]
        public Vector3 towerCentre = Vector3.zero;
        [Tooltip("Metres from the tower it cries from (random in this range), out in the trees.")]
        public Vector2 distance = new Vector2(70f, 110f);
        [Tooltip("Degrees either side of the way the Echo is (it's out there somewhere, not exactly where).")]
        public float bearingSpread = 35f;
        [Tooltip("Metres above the ground (a voice, not a footstep).")]
        public float height = 1.6f;

        [Header("How loud")]
        [Tooltip("The clips are already made to sound far off; this is how loud they land at the tower.")]
        [Range(0f, 1f)] public float volume = 0.45f;

        /// <summary>Raised as each starts, with the clip.</summary>
        public event System.Action<AudioClip> Cried;
        public AudioClip LastCry { get; private set; }
        public Vector3 LastFrom { get; private set; }

        readonly List<AudioClip> _bag = new List<AudioClip>();
        float _next = -1f;

        bool Allowed =>
            cries != null && cries.Length > 0 && !StartScreen.Showing &&
            (NightOutcome.Instance == null || NightOutcome.Instance.Result == NightOutcome.Ending.None) &&
            (director == null || director.BriefingDone && !director.DawnDone &&
                director.Minute >= fromMinute && director.Minute <= untilMinute);

        void Reset() => echo = GetComponent<Echo>();

        void Update()
        {
            if (!Allowed) { _next = -1f; return; }
            if (_next < 0f) _next = Time.time + Random.Range(firstAfter.x, firstAfter.y);
            if (Time.time < _next) return;
            if (!CanCry()) { _next = Time.time + retry; return; }
            Cry();
        }

        /// <summary>Only while it prowls out there, and over no one else's voice.</summary>
        bool CanCry()
        {
            var e = echo != null ? echo : Echo.Instance;
            if (e != null && e.Now != Echo.State.Prowling) return false;
            if (VoiceChannel.Busy) return false;
            return director == null || !VoiceChannel.RadioTalking(director.radio);
        }

        /// <summary>Cries out now (tests and the debug keys). Returns false if there's nothing to play.</summary>
        public bool Cry()
        {
            var clip = Draw();
            if (clip == null) return false;
            float aggression = (echo != null ? echo : Echo.Instance) is Echo e ? e.Aggression : 0f;
            _next = Time.time + Random.Range(every.x, every.y) * Mathf.Lerp(1f, atFullAggression, aggression);

            var from = Where();
            // full volume out to where it is, so the distance is in the clip (its muffling and reverb), not the
            // rolloff, and lands the same however far it's placed
            float d = Vector3.Distance(from, towerCentre) + 40f;
            Sfx.Play(SoundCue.Of(clip, volume: 1f, pitchJitter: 0.02f), from, 1f, d * 1.6f, volume, d);
            VoiceChannel.Hold(clip.length);
            if (echo != null) echo.Lured(Lure.Out);
            else if (Echo.Instance != null) Echo.Instance.Lured(Lure.Out);

            LastCry = clip;
            LastFrom = from;
            Debug.Log($"[Echo] A cry from the trees: {clip.name}, {Vector3.Distance(from, towerCentre):0} m out.");
            Cried?.Invoke(clip);
            return true;
        }

        AudioClip Draw()
        {
            if (cries == null || cries.Length == 0) return null;
            if (_bag.Count == 0)
            {
                foreach (var c in cries) if (c != null && c != LastCry) _bag.Add(c);
                if (_bag.Count == 0 && LastCry != null) _bag.Add(LastCry);
                if (_bag.Count == 0) return null;
            }
            int i = Random.Range(0, _bag.Count);
            var clip = _bag[i];
            _bag.RemoveAt(i);
            return clip;
        }

        /// <summary>Out in the trees, roughly the way the Echo is (anywhere, if it isn't out there to go by).</summary>
        Vector3 Where()
        {
            var e = echo != null ? echo : Echo.Instance;
            Vector3 way = e != null ? Vector3.ProjectOnPlane(e.transform.position - towerCentre, Vector3.up) : Vector3.zero;
            if (way.sqrMagnitude < 4f) way = Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up) * Vector3.forward;
            way = Quaternion.AngleAxis(Random.Range(-bearingSpread, bearingSpread), Vector3.up) * way.normalized;
            var spot = towerCentre + way * Random.Range(distance.x, distance.y);
            var t = Terrain.activeTerrain;
            spot.y = (t != null ? t.SampleHeight(spot) + t.transform.position.y : towerCentre.y) + height;
            return spot;
        }
    }
}
