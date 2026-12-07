using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The forest's sound turning toward morning, following <see cref="SkyCycle.Daylight"/>: the owl stops calling,
    /// the wind calms, and birds start up in the trees, a few at first, then more. The birds are field recordings
    /// (<see cref="birdCalls"/>, from Assets/Game/Audio/Birds), each played from a random spot in the trees below the
    /// cab; put a recorded dawn chorus in <see cref="chorusLoop"/> to lay one under them.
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
        [Min(0f)] public float phrasesPerMinute = 18f;
        [Range(0f, 1f)] public float birdVolume = 0.5f;
        [Tooltip("How far out in the trees the birds are, in metres from the cab.")]
        public Vector2 birdDistance = new Vector2(18f, 55f);
        [Tooltip("Height of the birds relative to the cab (the forest is below the tower).")]
        public Vector2 birdHeight = new Vector2(-16f, -4f);
        [Tooltip("Recorded bird calls. Each call picks one, never the same twice running.")]
        public AudioClip[] birdCalls;
        [Tooltip("Random pitch spread per call, so the same recording doesn't sound like a loop.")]
        [Range(0f, 0.2f)] public float pitchSpread = 0.05f;
        [Tooltip("Optional recorded dawn chorus, looped under the birds and faded in with the daylight.")]
        public AudioClip chorusLoop;
        [Range(0f, 1f)] public float chorusVolume = 0.25f;

        AudioSource[] _voices;
        AudioSource _chorus;
        int _nextVoice, _lastCall = -1;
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
                src.minDistance = 10f;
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

            bool haveBirds = birdCalls != null && birdCalls.Length > 0;
            if (haveBirds && chorus > 0.001f && hush < 0.05f && Random.value < phrasesPerMinute / 60f * chorus * Time.deltaTime)
                Sing(chorus);
        }

        void Sing(float chorus)
        {
            var src = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            Vector3 centre = ambience != null && ambience.cabCentre != null ? ambience.cabCentre.position : transform.position;
            Vector2 d = Random.insideUnitCircle.normalized * Random.Range(birdDistance.x, birdDistance.y);
            src.transform.position = centre + new Vector3(d.x, Random.Range(birdHeight.x, birdHeight.y), d.y);
            int call = Random.Range(0, birdCalls.Length);
            if (birdCalls.Length > 1 && call == _lastCall) call = (call + 1) % birdCalls.Length;
            _lastCall = call;
            if (birdCalls[call] == null) return;
            src.clip = birdCalls[call];
            src.pitch = 1f + Random.Range(-pitchSpread, pitchSpread);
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
        }
    }
}
