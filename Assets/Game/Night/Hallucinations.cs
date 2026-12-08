using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Past 80 insanity the cab stops being trustworthy. Every so often one of these happens, none of them real:
    /// <list type="bullet">
    /// <item><b>A figure</b> stands out on the catwalk at the edge of the player's view, watching through the glass. It's
    /// gone the moment they look straight at it (or come close, or after a few seconds).</item>
    /// <item><b>Knocks</b> on the trapdoor from below.</item>
    /// <item><b>A whisper</b> right behind the head: a scrap of a voice they've heard tonight, slowed and quiet.</item>
    /// <item><b>Footsteps</b> walking around the catwalk, behind them.</item>
    /// </list>
    /// They cost nothing and can't hurt; they're there to make the real Echo harder to pick out.
    /// </summary>
    public class Hallucinations : MonoBehaviour
    {
        public enum Kind { Figure, Knocks, Whisper, Footsteps }

        public NightDirector director;
        [Tooltip("The Echo's model, without its brain: what the figure looks like.")]
        public GameObject figurePrefab;
        [Tooltip("Drawn the way the Echo is when it poses (pale, unlit), so it reads through fogged glass at night. " +
                 "Empty: its own materials.")]
        public Material paleMaterial;
        public Material eyeMaterial;
        public Material bloodMaterial;
        [Tooltip("Where the knocks come from.")]
        public Transform trapdoor;
        public SoundCue knock;
        public SoundCue footstep;

        [Header("When")]
        [Range(0f, 100f)] public float fromInsanity = 40f;
        [Tooltip("Seconds between hallucinations at fullAt insanity and above (random in this range).")]
        public Vector2 every = new Vector2(9f, 18f);
        [Tooltip("Seconds between hallucinations just over fromInsanity: they come rarely at first and closer together " +
                 "as insanity climbs to fullAt.")]
        public Vector2 everyAtStart = new Vector2(30f, 50f);
        [Range(0f, 100f)] public float fullAt = 80f;
        [Tooltip("Seconds after crossing the line before the first one.")]
        public float firstAfter = 3f;

        [Header("The figure")]
        [Tooltip("Where around the tower it stands: half the width of the square it walks, from the tower's middle (the " +
                 "catwalk's outer edge, so it leans in no further than the glass).")]
        public float catwalkRadius = 4.45f;
        public float catwalkHeight = 30.5f;
        public Vector3 towerCentre = Vector3.zero;
        [Tooltip("Degrees off the player's gaze it stands at (the edge of view).")]
        public Vector2 offGaze = new Vector2(55f, 85f);
        [Tooltip("Looking within this many degrees of it makes it go.")]
        public float lookedAtWithin = 18f;
        public float figureSeconds = 5f;

        /// <summary>Raised as each one starts.</summary>
        public event System.Action<Kind> Happened;
        public bool Active => InsanityMeter.Instance != null && InsanityMeter.Instance.Value >= fromInsanity;
        /// <summary>The figure is standing out there now.</summary>
        public bool FigureShown => _figure != null && _figure.activeSelf;
        public GameObject Figure => _figure;

        GameObject _figure;
        float _next = -1f, _figureUntil;
        Kind _last = Kind.Footsteps;

        void OnDestroy()
        {
            if (_figure != null) Destroy(_figure);
        }

        void Update()
        {
            if (FigureShown) WatchFigure();
            bool allowed = Active && !StartScreen.Showing
                           && (director == null || director.BriefingDone)
                           && (NightOutcome.Instance == null || NightOutcome.Instance.Result == NightOutcome.Ending.None);
            if (!allowed)
            {
                _next = -1f;
                if (FigureShown && NightOutcome.Instance != null && NightOutcome.Instance.Result != NightOutcome.Ending.None)
                    HideFigure();
                return;
            }
            if (_next < 0f) _next = Time.time + firstAfter;
            if (Time.time < _next) return;
            float k = Mathf.InverseLerp(fromInsanity, Mathf.Max(fromInsanity + 1f, fullAt),
                                        InsanityMeter.Instance != null ? InsanityMeter.Instance.Value : fromInsanity);
            Vector2 gap = Vector2.Lerp(everyAtStart, every, k);
            _next = Time.time + Random.Range(gap.x, gap.y);
            // never the same twice running
            var kinds = new List<Kind> { Kind.Figure, Kind.Knocks, Kind.Whisper, Kind.Footsteps };
            kinds.Remove(_last);
            Play(kinds[Random.Range(0, kinds.Count)]);
        }

        /// <summary>Makes one happen now (tests and the debug keys). Returns false if it couldn't.</summary>
        public bool Play(Kind kind)
        {
            bool ok = kind switch
            {
                Kind.Figure => ShowFigure(),
                Kind.Knocks => Knocks(),
                Kind.Whisper => Whisper(),
                _ => Footsteps(),
            };
            if (!ok && kind != Kind.Knocks) ok = Knocks();      // something always happens
            if (ok)
            {
                _last = kind;
                Debug.Log($"[Night] Hallucination: {kind}.");
                Happened?.Invoke(kind);
            }
            return ok;
        }

        // ------------------------------------------------------------------ the figure

        bool ShowFigure()
        {
            var cam = Camera.main;
            if (figurePrefab == null || cam == null) return false;
            var head = cam.transform;
            var gaze = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (gaze.sqrMagnitude < 0.01f) gaze = Vector3.ProjectOnPlane(head.up, Vector3.up);
            gaze.Normalize();
            var centre = new Vector3(towerCentre.x, catwalkHeight, towerCentre.z);
            // try spots around the catwalk off to one side of the view, nearest the wanted angle first
            for (int attempt = 0; attempt < 24; attempt++)
            {
                float side = attempt % 2 == 0 ? 1f : -1f;
                float off = Random.Range(offGaze.x, offGaze.y) * side;
                var dir = Quaternion.AngleAxis(off, Vector3.up) * gaze;
                // where a line from the head that way meets the catwalk ring
                if (!RingHit(head.position, dir, centre, catwalkRadius, out var spot)) continue;
                spot.y = catwalkHeight;
                if (!CanSee(head.position, spot + Vector3.up * 1.4f)) continue;
                if (Vector3.Distance(head.position, spot) < 2.2f) continue;
                if (_figure == null)
                {
                    _figure = Instantiate(figurePrefab);
                    _figure.name = "Hallucination";
                    foreach (var c in _figure.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                    if (paleMaterial != null)
                        foreach (var r in _figure.GetComponentsInChildren<Renderer>(true))
                            r.sharedMaterials = r.sharedMaterials.Select(m =>
                                m != null && m.name.Contains("Eye") && eyeMaterial != null ? eyeMaterial
                                : m != null && (m.name.Contains("Blood") || m.name.Contains("Mouth")) && bloodMaterial != null ? bloodMaterial
                                : paleMaterial).ToArray();
                }
                var face = head.position - spot;
                face.y = 0f;
                _figure.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(face));
                _figure.SetActive(true);
                _figureUntil = Time.time + figureSeconds;
                return true;
            }
            return false;
        }

        void WatchFigure()
        {
            var cam = Camera.main;
            if (cam == null) { HideFigure(); return; }
            var head = cam.transform;
            var at = _figure.transform.position + Vector3.up * 1.4f;
            bool lookedAt = Vector3.Angle(head.forward, at - head.position) < lookedAtWithin;
            bool close = Vector3.Distance(head.position, at) < 1.6f;
            if (lookedAt || close || Time.time > _figureUntil) HideFigure();
        }

        void HideFigure()
        {
            if (_figure != null) _figure.SetActive(false);
        }

        /// <summary>Where a ray from inside the cab, going <paramref name="dir"/>, crosses the square catwalk ring.</summary>
        static bool RingHit(Vector3 from, Vector3 dir, Vector3 centre, float halfSize, out Vector3 spot)
        {
            var o = new Vector2(from.x - centre.x, from.z - centre.z);
            var d = new Vector2(dir.x, dir.z).normalized;
            float t = float.PositiveInfinity;
            if (Mathf.Abs(d.x) > 1e-4f) t = Mathf.Min(t, (Mathf.Sign(d.x) * halfSize - o.x) / d.x);
            if (Mathf.Abs(d.y) > 1e-4f) t = Mathf.Min(t, (Mathf.Sign(d.y) * halfSize - o.y) / d.y);
            spot = default;
            if (float.IsInfinity(t) || t <= 0.5f) return false;
            spot = new Vector3(from.x + d.x * t, centre.y, from.z + d.y * t);
            return true;
        }

        static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        /// <summary>Nothing solid between, counting window glass as clear.</summary>
        static bool CanSee(Vector3 from, Vector3 to)
        {
            var d = to - from;
            int n = Physics.RaycastNonAlloc(from, d.normalized, s_Hits, d.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = s_Hits[i].collider;
                if (c is CharacterController || c.name.StartsWith("Window")) continue;
                if (c.GetComponentInParent<CabWindow>() != null) continue;
                return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ sounds

        bool Knocks()
        {
            if (!knock.IsSet || trapdoor == null) return false;
            StartCoroutine(KnockRoutine(Random.Range(2, 4)));
            return true;
        }

        IEnumerator KnockRoutine(int count)
        {
            for (int i = 0; i < count; i++)
            {
                Sfx.Play(knock, trapdoor.position + Vector3.down * 0.3f, 1f, 20f, 0.7f);
                yield return new WaitForSeconds(Random.Range(0.8f, 1.4f));
            }
        }

        bool Whisper()
        {
            var cam = Camera.main;
            if (director == null || director.script == null || cam == null) return false;
            // never over a voice that is really there: the radio, or the player thinking aloud
            if (VoiceChannel.Busy || VoiceChannel.RadioTalking(director.radio)) return false;
            var script = director.script;
            var heard = script.beats.Select(b => b.line).Concat(script.missed)
                .Where(l => l != null && l.clip != null && l.clip.length > 2f && director.Memory.HasHeard(l.id)).Distinct().ToList();
            if (heard.Count == 0) return false;
            var clip = heard[Random.Range(0, heard.Count)].clip;
            float length = Random.Range(1.4f, 2.4f);
            float start = Random.Range(0f, Mathf.Max(0f, clip.length - length));
            var head = cam.transform;
            var behind = head.position - Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized * 0.5f
                         + head.right * Random.Range(-0.3f, 0.3f);
            Sfx.Play(SoundCue.Of(clip, start, length, 0.45f, 0.72f), behind, 1f, 4f, 1f, 0.3f);
            VoiceChannel.Hold(length / 0.72f + 0.3f);   // pitched down, so it plays longer
            return true;
        }

        bool Footsteps()
        {
            var cam = Camera.main;
            if (!footstep.IsSet || cam == null) return false;
            StartCoroutine(StepRoutine(cam.transform));
            return true;
        }

        IEnumerator StepRoutine(Transform head)
        {
            // around the catwalk behind the player, a quarter of the way round
            var centre = new Vector3(towerCentre.x, catwalkHeight, towerCentre.z);
            var back = -Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            float from = Mathf.Atan2(back.z, back.x) * Mathf.Rad2Deg - 45f;
            float dirSign = Random.value < 0.5f ? 1f : -1f;
            for (int i = 0; i < 6; i++)
            {
                float a = (from + dirSign * i * 15f) * Mathf.Deg2Rad;
                var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var at = centre + way * (4.1f / Mathf.Max(Mathf.Abs(way.x), Mathf.Abs(way.z)));   // on the catwalk's middle
                Sfx.Play(footstep, at, 1f, 18f, 0.8f);
                yield return new WaitForSeconds(0.75f);
            }
        }
    }
}
