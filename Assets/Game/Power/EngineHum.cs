using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// A small single-cylinder engine, made on the audio thread: a thump per firing (~30 a second), a little exhaust
    /// noise and the alternator's hum. <see cref="sputter"/> drops firings; <see cref="Cough"/> fires a few ragged ones
    /// (a failed pull). There's no engine recording in the project, so this stands in for one.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class EngineHum : MonoBehaviour
    {
        [Range(0f, 1f)] public float volume = 0.3f;
        [Tooltip("Muffles the engine: frequencies above this are rolled off, which takes the rattle out of the "
                 + "exhaust noise and the click out of each firing. Lower is softer.")]
        [Range(200f, 4000f)] public float toneHz = 700f;
        [Tooltip("Firings per second while running.")]
        public float firingRate = 29f;
        [Tooltip("Pitch of each thump.")]
        public float thumpHz = 68f;

        // read on the audio thread
        volatile bool _running;
        volatile float _sputter, _volume, _firingRate = 29f, _thumpHz = 68f, _toneHz = 700f;
        int _coughFirings;

        AudioSource _source;
        int _rate;
        double _phase, _sinceFire = 1.0, _gain, _humPhase;
        float _env, _noiseLp, _out1, _out2;
        readonly System.Random _rng = new System.Random();

        public bool Running
        {
            get => _running;
            set => _running = value;
        }

        public float sputter
        {
            get => _sputter;
            set => _sputter = Mathf.Clamp01(value);
        }

        /// <summary>A few ragged firings that die away: the engine tried and didn't catch.</summary>
        public void Cough(int firings = 5) => System.Threading.Interlocked.Exchange(ref _coughFirings, firings);

        void Awake()
        {
            _source = GetComponent<AudioSource>();
            _rate = AudioSettings.outputSampleRate;
            Update();
            // a streamed clip that never ends, filled by OnRead
            _source.clip = AudioClip.Create("Engine", _rate, 1, _rate, true, OnRead);
            _source.loop = true;
            _source.playOnAwake = false;
        }

        void OnEnable()
        {
            if (_source != null && !_source.isPlaying) _source.Play();
        }

        void Update()
        {
            _volume = volume;
            _firingRate = Mathf.Max(1f, firingRate);
            _thumpHz = thumpHz;
            _toneHz = toneHz;
        }

        void OnRead(float[] data)
        {
            double dt = 1.0 / _rate;
            double period = 1.0 / _firingRate;
            float decay = Mathf.Exp(-1f / (0.028f * _rate));
            bool running = _running;
            // two one-pole low-passes in a row: a gentle 12 dB/octave roll-off above toneHz
            float tone = 1f - Mathf.Exp(-2f * Mathf.PI * _toneHz / _rate);
            float sputter = _sputter, vol = _volume;
            for (int i = 0; i < data.Length; i++)
            {
                _phase += dt;
                _sinceFire += dt;
                if (_phase >= period)
                {
                    _phase -= period * (0.97 + 0.06 * _rng.NextDouble());
                    bool fire = false;
                    if (running) fire = _rng.NextDouble() > sputter * 0.55;
                    else if (_coughFirings > 0)
                    {
                        System.Threading.Interlocked.Decrement(ref _coughFirings);
                        fire = _rng.NextDouble() > 0.35;
                        _phase -= period * _rng.NextDouble() * 1.5;     // ragged timing
                    }
                    if (fire)
                    {
                        _env = 0.7f + 0.3f * (float)_rng.NextDouble();
                        _sinceFire = 0;
                    }
                }
                _env *= decay;
                float noise = (float)(_rng.NextDouble() * 2.0 - 1.0);
                _noiseLp += (noise - _noiseLp) * 0.08f;
                float thump = (float)System.Math.Sin(2.0 * System.Math.PI * _thumpHz * _sinceFire) * 0.65f + _noiseLp * 0.9f;
                // the alternator whines only while the engine turns over
                double target = running ? 1.0 : 0.0;
                _gain += (target - _gain) * 0.00005;
                _humPhase = (_humPhase + dt * 120.0) % 1.0;
                float hum = (float)(System.Math.Sin(2.0 * System.Math.PI * _humPhase) * 0.04 * _gain);
                float raw = thump * _env + hum;
                _out1 += (raw - _out1) * tone;
                _out2 += (_out1 - _out2) * tone;
                data[i] = _out2 * vol;
            }
        }
    }
}
