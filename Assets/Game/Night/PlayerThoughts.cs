using System.Collections;
using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The player talking himself through it, in his own voice in the cab (not calls: Ruth only ever calls on the hour,
    /// and the radio is dead in a blackout). A caption under the view carries the words, and stands in for a recording
    /// until there is one.
    /// <list type="bullet">
    /// <item><b>Patrol</b>, a little after the briefing: walk the catwalk, check every side, put the light on anything.</item>
    /// <item><b>Blackout</b>, the first time the generator quits: the trapdoor bolt is electric, so it let go; get the
    /// power back and lock it again.</item>
    /// <item><b>Climbing</b>, the first time he hears the Echo coming up the tower: what was that sound?</item>
    /// <item><b>Binoculars</b>, the first report call he hasn't picked them up for within <see cref="binocularsAfter"/>
    /// seconds: where they are. Not if he's used them before.</item>
    /// <item><b>His own voice</b>, after the first taunt in it: that's my voice, don't answer it. Not after a story
    /// fake (XY1 has Ruth to answer it).</item>
    /// </list>
    /// Each is said once a night.
    /// </summary>
    public class PlayerThoughts : MonoBehaviour
    {
        public NightDirector director;
        [Tooltip("He waits for the radio to stop talking before he says anything.")]
        public RadioController radio;
        [Tooltip("Most seconds he waits for a quiet moment; a thought that waits longer goes unsaid.")]
        [Min(0f)] public float radioWait = 60f;
        [Tooltip("The first time the generator quits (voice: You).")]
        public RadioLine blackout;
        [Tooltip("A little after the briefing (voice: You).")]
        public RadioLine patrol;
        [Tooltip("After the first taunt or pool fake in his own voice.")]
        public RadioLine ownVoiceReaction;
        [Tooltip("The first time he hears it climbing the tower.")]
        public RadioLine climbing;
        [Tooltip("A report is waiting and he hasn't touched the binoculars (voice: You).")]
        public RadioLine binocularsNudge;
        public Binoculars binoculars;
        [Tooltip("Seconds a report call waits, binoculars untouched, before he reminds himself where they are.")]
        [Min(0f)] public float binocularsAfter = 20f;
        [Tooltip("Whose climbing he hears.")]
        public SkinwalkerSounds monster;
        [Tooltip("Seconds after the climbing starts before he says it.")]
        [Min(0f)] public float climbingDelay = 1.2f;
        [Tooltip("Seconds after the fake ends before he reacts.")]
        [Min(0f)] public float reactionDelay = 1.2f;
        [Tooltip("Seconds after the briefing ends before the patrol line.")]
        [Min(0f)] public float patrolAfter = 20f;
        [Tooltip("Material for the caption (SomethingIsCalling/WorldText).")]
        public Material textMaterial;
        [Tooltip("Seconds after the lights die before he says it.")]
        [Min(0f)] public float delay = 1.5f;
        [Tooltip("Seconds the caption stays after the line ends.")]
        [Min(0f)] public float captionHold = 4f;
        [Range(0f, 1f)] public float volume = 0.9f;

        /// <summary>He has said the blackout line.</summary>
        public bool Said { get; private set; }
        /// <summary>He has said the patrol line.</summary>
        public bool SaidPatrol { get; private set; }
        /// <summary>He has said the climbing line.</summary>
        public bool SaidClimbing { get; private set; }
        /// <summary>He has reacted to his own voice on the radio.</summary>
        public bool ReactedToOwnVoice { get; private set; }
        /// <summary>He has reminded himself where the binoculars are.</summary>
        public bool SaidBinoculars { get; private set; }

        TextMesh _caption;
        float _briefedAt = -1f;
        bool _talking;      // one thought at a time: the next waits rather than cutting this one off

        void Update()
        {
            NudgeBinoculars();
            if (SaidPatrol || patrol == null || director == null || !director.BriefingDone) return;
            if (_briefedAt < 0f) _briefedAt = Time.time;
            if (Time.time - _briefedAt < patrolAfter || Ended) return;
            SaidPatrol = true;
            Speak(patrol, 0f);
        }

        float _reportSince = -1f;

        // a report call is waiting on him and the binoculars haven't left the desk: once a night, where they are
        void NudgeBinoculars()
        {
            if (SaidBinoculars || binocularsNudge == null || director == null || Ended) return;
            if (SomethingIsCalling.Binoculars.EverTaken || (binoculars != null && binoculars.IsHeld)) { SaidBinoculars = true; return; }
            if (director.PendingReport == null) { _reportSince = -1f; return; }
            if (_reportSince < 0f) _reportSince = Time.time;
            if (Time.time - _reportSince < binocularsAfter || ChannelBusy) return;
            SaidBinoculars = true;
            Speak(binocularsNudge, 0f);
        }

        // the radio busy (talking, or waiting on his answer), or another voice in the air
        bool ChannelBusy => _talking || VoiceChannel.Busy || VoiceChannel.RadioTalking(radio);

        static bool Ended => NightOutcome.Instance != null && NightOutcome.Instance.Result != NightOutcome.Ending.None;

        void OnEnable()
        {
            Power.Changed += OnPower;
            if (director != null) director.FakeHeard += OnFake;
            if (monster != null) monster.StartedClimbing += OnClimbing;
        }

        void OnDisable()
        {
            Power.Changed -= OnPower;
            if (director != null) director.FakeHeard -= OnFake;
            if (monster != null) monster.StartedClimbing -= OnClimbing;
            _talking = false;       // its coroutines stop with it
        }

        void OnClimbing(RouteKind kind)
        {
            if (SaidClimbing || climbing == null || Ended || director == null || !director.BriefingDone) return;
            SaidClimbing = true;
            Speak(climbing, climbingDelay);
        }

        void OnFake(RadioLine fake)
        {
            if (fake == null || fake.voice != Voice.You || ReactedToOwnVoice || ownVoiceReaction == null || Ended) return;
            if (director.script != null && director.script.BeatFor(fake.id) != null) return;
            ReactedToOwnVoice = true;
            Speak(ownVoiceReaction, reactionDelay);
        }

        void OnDestroy()
        {
            if (_caption != null) Destroy(_caption.gameObject);
        }

        void OnPower(bool on)
        {
            if (on || Said || blackout == null || Ended) return;
            Said = true;
            Speak(blackout, delay);
        }

        void Speak(RadioLine what, float after)
        {
            StartCoroutine(Say(what, after));
        }

        IEnumerator Say(RadioLine line, float after)
        {
            yield return new WaitForSeconds(after);
            // not over Ruth (or the Echo), his own answer or a whisper: wait for a quiet moment
            float until = Time.time + radioWait;
            while (ChannelBusy && Time.time < until) yield return null;
            if (Ended || ChannelBusy) yield break;     // the moment passed: he keeps it to himself
            _talking = true;
            VoiceChannel.Hold(line.Length + 0.4f);       // the radio holds its next call until he is done
            var cam = Camera.main;
            if (line.clip != null && cam != null)
                Sfx.Play(SoundCue.Of(line.clip, volume: volume), cam.transform.position, 0f, 5f);
            Debug.Log($"[Night] {line.id}: {line.caption}");
            ShowCaption(line.caption);
            yield return new WaitForSeconds(line.Length + captionHold);
            if (_caption != null) _caption.gameObject.SetActive(false);
            _talking = false;
        }

        void ShowCaption(string text)
        {
            if (textMaterial == null) return;
            if (_caption == null)
            {
                var go = new GameObject("Player Thought");
                _caption = go.AddComponent<TextMesh>();
                _caption.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                _caption.fontSize = 64;
                _caption.characterSize = 0.0042f;
                _caption.anchor = TextAnchor.UpperCenter;
                _caption.alignment = TextAlignment.Center;
                _caption.fontStyle = FontStyle.Italic;
                _caption.color = new Color(0.92f, 0.9f, 0.82f);
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = textMaterial;
                go.AddComponent<WorldLabel>();
                r.material.renderQueue = 3990;      // over the world, under the ending curtain
            }
            _caption.text = Wrap(text, 38);
            _caption.gameObject.SetActive(true);
            LateUpdate();
        }

        void LateUpdate()
        {
            if (_caption == null || !_caption.gameObject.activeSelf) return;
            var cam = Camera.main;
            if (cam == null) return;
            var head = cam.transform;
            // low in the view, like a subtitle
            _caption.transform.SetPositionAndRotation(head.position + head.forward * 0.9f - head.up * 0.2f, head.rotation);
        }

        static string Wrap(string text, int width)
        {
            var words = (text ?? "").Split(' ');
            var sb = new System.Text.StringBuilder();
            int col = 0;
            foreach (var w in words)
            {
                if (col > 0 && col + w.Length + 1 > width) { sb.Append('\n'); col = 0; }
                else if (col > 0) { sb.Append(' '); col++; }
                sb.Append(w);
                col += w.Length;
            }
            return sb.ToString();
        }
    }
}
