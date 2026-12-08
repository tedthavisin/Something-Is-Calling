using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The Echo's extra fakes between real calls, more of them the higher the player's insanity: about 1 an in-game hour
    /// at Low, 2 at Mid, 3 at High, where radio hallucinations join in. It only uses voices it has already put on the
    /// air in a story fake, lines from the current tier or lower, and lines whose pieces it has heard. No repeats.
    /// </summary>
    public class EchoPool : MonoBehaviour
    {
        public NightDirector director;
        public RadioController radio;
        [Tooltip("Empty: InsanityMeter.Instance.")]
        public InsanityMeter meter;

        [Tooltip("Insanity at which the Mid and High tiers start.")]
        public Vector2 tierFrom = new Vector2(20f, 45f);
        [Tooltip("Fakes per in-game hour at Low, Mid and High.")]
        public Vector3 perHour = new Vector3(1f, 2f, 3f);
        [Tooltip("Never within this many real seconds of a real call being due.")]
        [Min(0f)] public float clearOfCalls = 20f;

        public int Tier => TierOf(Insanity);
        float Insanity => (meter != null ? meter : InsanityMeter.Instance) is InsanityMeter m ? m.Value : 0f;

        readonly HashSet<RadioLine> _played = new HashSet<RadioLine>();
        float _next = -1f;

        public int TierOf(float insanity) => insanity >= tierFrom.y ? 2 : insanity >= tierFrom.x ? 1 : 0;

        void Update()
        {
            if (director == null || radio == null || !director.BriefingDone || director.DawnDone) return;
            if (_next < 0f) Schedule();
            if (Time.time < _next || radio.Busy || director.SecondsToNextCall() < clearOfCalls) return;
            if (!PlayOne()) _next = Time.time + 10f;   // nothing it can say yet: listen a while longer
            else Schedule();
        }

        void Schedule()
        {
            float hour = director.SecondsPerMinute * 60f;
            float rate = Tier == 2 ? perHour.z : Tier == 1 ? perHour.y : perHour.x;
            _next = Time.time + hour / Mathf.Max(0.1f, rate) * Random.Range(0.7f, 1.3f);
        }

        /// <summary>Plays one fake (or, at High, maybe a hallucination) now. Returns false if there was nothing to play.</summary>
        public bool PlayOne()
        {
            var script = director.script;
            int tier = Tier;
            var candidates = script.pool.Where(f => !_played.Contains(f) && f.tier <= tier
                    && director.Memory.HasPlayed(f.unlockedBy) && director.Memory.CanPlay(f, false))
                .ToList();
            if (tier == 2)
                candidates.AddRange(script.hallucinations.Where(h => !_played.Contains(h)
                    && (h.clip != null || director.Memory.LastReply != null)));
            if (candidates.Count == 0) return false;
            var pick = candidates[Random.Range(0, candidates.Count)];
            _played.Add(pick);
            Debug.Log($"[Echo] Pool ({"Low Mid High".Split(' ')[tier]}): {pick.id}.");
            // N03: the player's last reply, clean, in their head
            if (pick.kind == LineKind.Hallucination && pick.clip == null)
                return director.PlayFake(pick, false, director.Memory.LastReply.clip, true);
            return director.PlayFake(pick, false);
        }
    }
}
