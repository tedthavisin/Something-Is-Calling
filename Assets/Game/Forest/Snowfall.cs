using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// How hard it snows through the night: light at midnight, heavy around 3 AM, clearing before dawn
    /// (<see cref="intensityByHour"/>). It drives the scene's existing snowfall (<see cref="SnowFollow"/> on "Snow",
    /// which already follows the player, allows for the wind and keeps the flakes out of the cab).
    /// </summary>
    public class Snowfall : MonoBehaviour
    {
        public NightClock clock;
        [Tooltip("The scene's snowfall. Found in the scene if empty.")]
        public SnowFollow snow;

        [Tooltip("Snow intensity (SnowFollow: 0 none, 1 the builder's light snowfall, 2 heaviest) by hour of the day.")]
        public AnimationCurve intensityByHour = Curve((0f, 0.7f), (1.5f, 1f), (2.8f, 2f), (3.6f, 1.8f), (4.6f, 0.6f), (5.5f, 0f));
        [Tooltip("Scales the whole curve (0 turns the snow off).")]
        [Min(0f)] public float scale = 1f;

        /// <summary>The intensity being applied now.</summary>
        public float Intensity { get; private set; }

        float _sceneIntensity;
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
            _captured = true;
        }

        void Update()
        {
            float hour = clock != null ? clock.startHour + clock.Elapsed / clock.nightLength * clock.nightHours : 0f;
            Intensity = Mathf.Clamp(intensityByHour.Evaluate(hour) * scale, 0f, 2f);
            snow.intensity = Intensity;
        }

        void OnDisable()
        {
            if (_captured && snow != null) snow.intensity = _sceneIntensity;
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
