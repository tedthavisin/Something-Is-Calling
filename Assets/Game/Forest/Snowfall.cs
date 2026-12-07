using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// How hard it snows through the night: a few flakes at midnight, a real storm around 3 AM, clearing before dawn
    /// (<see cref="intensityByHour"/>). It drives the scene's existing snowfall (<see cref="SnowFollow"/> on "Snow",
    /// which already follows the player, allows for the wind and keeps the flakes out of the cab). That system is
    /// nearly full at its normal rate, so for the storm its flake limit is raised as far as the rate needs
    /// (<see cref="maxFlakes"/>) and put back afterwards.
    /// </summary>
    public class Snowfall : MonoBehaviour
    {
        public NightClock clock;
        [Tooltip("The scene's snowfall. Found in the scene if empty.")]
        public SnowFollow snow;

        [Tooltip("Snow intensity (SnowFollow: 1 = the builder's snowfall) by hour of the day.")]
        public AnimationCurve intensityByHour = Curve((0f, 0.25f), (1.5f, 0.5f), (2.8f, 1.6f), (3.6f, 1.4f), (4.6f, 0.4f), (5.5f, 0f));
        [Tooltip("Scales the whole curve (0 turns the snow off).")]
        [Min(0f)] public float scale = 1f;
        [Tooltip("Most flakes allowed at once in the storm. The snow's own limit is raised up to this as needed.")]
        [Min(100)] public int maxFlakes = 7000;
        [Tooltip("Seconds for the snow to ease into a new intensity, so a jump in time doesn't snap it.")]
        [Min(0f)] public float ease = 3f;

        [Header("Testing")]
        [Tooltip("Ignore the clock and snow as at Preview Hour (play mode).")]
        public bool overrideTime;
        [Range(0f, 8f)] public float previewHour = 3f;

        /// <summary>The intensity being applied now.</summary>
        public float Intensity { get; private set; }

        float _sceneIntensity;
        int _sceneMax;
        float _baseRate, _lifetime;
        ParticleSystem _ps;
        bool _captured;

        void Start()
        {
            if (clock == null) clock = NightClock.Instance;
            if (snow == null) snow = FindAnyObjectByType<SnowFollow>();
            if (snow == null)
            {
                Debug.LogWarning("[Forest] No SnowFollow in the scene: the snow won't change through the night.", this);
                enabled = false;
                return;
            }
            _sceneIntensity = snow.intensity;
            _ps = snow.GetComponent<ParticleSystem>();
            if (_ps != null)
            {
                _sceneMax = _ps.main.maxParticles;
                _baseRate = _ps.emission.rateOverTimeMultiplier / Mathf.Max(0.01f, snow.intensity);
                _lifetime = _ps.main.startLifetime.constantMax;
            }
            Intensity = Target();
            _captured = true;
        }

        float Hour => overrideTime || clock == null
            ? previewHour
            : clock.startHour + clock.Elapsed / clock.nightLength * clock.nightHours;

        float Target() => Mathf.Max(0f, intensityByHour.Evaluate(Hour) * scale);

        void Update()
        {
            if (!_captured) return;
            float target = Target();
            Intensity = ease > 0f ? Mathf.MoveTowards(Intensity, target, Time.deltaTime / ease * 2f) : target;

            // room for the storm: the limit follows the rate (flakes a second x seconds each flake lives)
            if (_ps != null && _baseRate > 0f)
            {
                int need = Mathf.CeilToInt(_baseRate * Intensity * _lifetime * 1.05f);
                var main = _ps.main;
                main.maxParticles = Mathf.Clamp(need, _sceneMax, Mathf.Max(_sceneMax, maxFlakes));
            }
            snow.intensity = Intensity;
        }

        void OnDisable()
        {
            if (!_captured) return;
            if (snow != null) snow.intensity = _sceneIntensity;
            if (_ps != null) { var main = _ps.main; main.maxParticles = _sceneMax; }
        }

        static AnimationCurve Curve(params (float hour, float value)[] keys)
        {
            var c = new AnimationCurve();
            foreach (var k in keys) c.AddKey(k.hour, k.value);
            for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f);
            return c;
        }
    }
}
