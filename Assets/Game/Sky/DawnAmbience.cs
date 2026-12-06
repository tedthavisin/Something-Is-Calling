using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The forest's sound turning toward morning, following <see cref="SkyCycle.Daylight"/>: the owl stops calling,
    /// the wind calms, and birds start up in the trees, a few at first, then more. The birds are made in code (short
    /// whistled phrases), so no clip is needed; put a recorded dawn chorus in <see cref="chorusLoop"/> to add one.
    /// <para>
    /// When the Echo hushes the forest (<see cref="AmbienceDirector.SetHushed"/>) the birds go quiet with it, so a
    /// sudden silence at dawn still means something.
    /// </para>
    /// </summary>
    public class DawnAmbience : MonoBehaviour
    {
        public SkyCycle sky;
        [Tooltip("The night ambience (wind, creaks, owl). Found in the scene if empty.")]
        public AmbienceDirector ambience;

        [Header("Night sounds giving way")]
        [Tooltip("Daylight (0-1) after which the owl stops calling.")]
        [Range(0f, 1f)] public float owlStopsAt = 0.3f;
        [Tooltip("Wind volume at full daylight, relative to the night's.")]
        [Range(0f, 1f)] public float windAtDawn = 0.55f;

        [Header("Birds")]
        [Tooltip("Daylight (0-1) where the first bird sings, and where they're in full chorus.")]
        public Vector2 birdRange = new Vector2(0.12f, 0.8f);
        [Tooltip("Phrases a minute at full chorus.")]
        [Min(0f)] public float phrasesPerMinute = 40f;
        [Range(0f, 1f)] public float birdVolume = 0.35f;
        [Tooltip("How far out in the trees the birds are, in metres from the cab.")]
        public Vector2 birdDistance = new Vector2(18f, 55f);
        [Tooltip("Height of the birds relative to the cab (the forest is below the tower).")]
        public Vector2 birdHeight = new Vector2(-16f, -4f);
        [Tooltip("Different songs to make. Each bird call picks one.")]
        [Range(1, 12)] public int songs = 6;
        [Tooltip("Optional recorded dawn chorus, looped under the birds and faded in with the daylight.")]
        public AudioClip chorusLoop;
        [Range(0f, 1f)] public float chorusVolume = 0.25f;

        AudioClip[] _songs;
        AudioSource[] _voices;
        AudioSource _chorus;
        int _nextVoice;
        float _windVolume;
        Vector2 _owlInterval;
        bool _captured;

        const int Voices = 4;

        void Start()
        {
            if (sky == null) sky = FindAnyObjectByType<SkyCycle>();
            if (ambience == null) ambience = FindAnyObjectByType<AmbienceDirector>();
            if (ambience != null)
            {
                _windVolume = ambience.windVolume;
                _owlInterval = ambience.owlInterval;
                _captured = true;
            }

            _songs = new AudioClip[songs];
            int rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
            for (int i = 0; i < songs; i++) _songs[i] = MakeSong(i, rate);

            // its own few voices, so the birds never cut off the game's sound effects
            _voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("Bird " + i);
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.minDistance = 8f;
                src.maxDistance = 120f;
                src.dopplerLevel = 0f;
                _voices[i] = src;
            }
            if (chorusLoop != null)
            {
                _chorus = gameObject.AddComponent<AudioSource>();
                _chorus.clip = chorusLoop;
                _chorus.loop = true;
                _chorus.spatialBlend = 0f;
                _chorus.volume = 0f;
                _chorus.Play();
            }
        }

        void Update()
        {
            if (sky == null) return;
            float day = sky.Daylight;
            float hush = ambience != null ? ambience.Hush : 0f;

            if (ambience != null && _captured)
            {
                ambience.windVolume = _windVolume * Mathf.Lerp(1f, windAtDawn, day);
                // a long interval rather than a flag: the owl simply doesn't come round again
                ambience.owlInterval = day >= owlStopsAt ? new Vector2(9999f, 9999f) : _owlInterval;
            }

            float chorus = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(birdRange.x, birdRange.y, day)) * (1f - hush);
            if (_chorus != null) _chorus.volume = chorusVolume * chorus;

            if (chorus > 0.001f && hush < 0.05f && Random.value < phrasesPerMinute / 60f * chorus * Time.deltaTime)
                Sing(chorus);
        }

        void Sing(float chorus)
        {
            var src = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            Vector3 centre = ambience != null && ambience.cabCentre != null ? ambience.cabCentre.position : transform.position;
            Vector2 d = Random.insideUnitCircle.normalized * Random.Range(birdDistance.x, birdDistance.y);
            src.transform.position = centre + new Vector3(d.x, Random.Range(birdHeight.x, birdHeight.y), d.y);
            src.clip = _songs[Random.Range(0, _songs.Length)];
            src.pitch = Random.Range(0.92f, 1.08f);
            src.volume = birdVolume * Mathf.Lerp(0.6f, 1f, chorus) * Random.Range(0.7f, 1f);
            src.Play();
        }

        void OnDestroy()
        {
            if (ambience != null && _captured)
            {
                ambience.windVolume = _windVolume;
                ambience.owlInterval = _owlInterval;
            }
            if (_songs != null)
                foreach (var clip in _songs) if (clip != null) Destroy(clip);
        }

        /// <summary>
        /// A short whistled phrase: a few notes, each a quick pitch sweep with a soft envelope and a little warble.
        /// Seeded by <paramref name="index"/>, so the same songs come back every night.
        /// </summary>
        static AudioClip MakeSong(int index, int rate)
        {
            var rng = new System.Random(1031 + index * 7919);
            System.Func<float, float, float> R = (a, b) => a + (float)rng.NextDouble() * (b - a);

            int notes = rng.Next(3, 9);
            float baseFreq = R(2400f, 4200f);
            bool trill = rng.NextDouble() < 0.35; // some songs end in a fast trill of the same note

            // lay the notes out first to size the clip
            var lengths = new float[notes];
            var gaps = new float[notes];
            float total = 0.05f;
            for (int n = 0; n < notes; n++)
            {
                bool inTrill = trill && n >= notes / 2;
                lengths[n] = inTrill ? R(0.03f, 0.045f) : R(0.06f, 0.16f);
                gaps[n] = inTrill ? R(0.012f, 0.02f) : R(0.03f, 0.1f);
                total += lengths[n] + gaps[n];
            }

            var data = new float[Mathf.CeilToInt(total * rate)];
            int pos = Mathf.RoundToInt(0.02f * rate);
            double phase = 0;
            for (int n = 0; n < notes; n++)
            {
                bool inTrill = trill && n >= notes / 2;
                float f0 = baseFreq * R(0.8f, 1.35f);
                float f1 = inTrill ? f0 * R(0.9f, 1.1f) : f0 * R(0.6f, 1.6f);
                float warbleRate = R(25f, 60f), warbleDepth = R(0f, 0.04f);
                int len = Mathf.RoundToInt(lengths[n] * rate);
                for (int i = 0; i < len && pos + i < data.Length; i++)
                {
                    float t = i / (float)len;
                    float freq = Mathf.Lerp(f0, f1, t * t * (3f - 2f * t));
                    freq *= 1f + warbleDepth * Mathf.Sin(2f * Mathf.PI * warbleRate * i / rate);
                    phase += 2.0 * System.Math.PI * freq / rate;
                    float env = Mathf.Sin(Mathf.PI * t);
                    env *= env;
                    // a touch of the second harmonic so it reads as a whistle, not a test tone
                    data[pos + i] = env * (0.85f * (float)System.Math.Sin(phase) + 0.15f * (float)System.Math.Sin(phase * 2.0));
                }
                pos += len + Mathf.RoundToInt(gaps[n] * rate);
            }

            var clip = AudioClip.Create("DawnBird" + index, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
