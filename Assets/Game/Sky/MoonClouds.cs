using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Clouds passing over the moon: every minute or few, the moonlight and the moon dim for 20-40 seconds and the
    /// night goes properly dark, then the light comes back. A good moment for the Echo, and for the flashlight.
    /// Writes <see cref="SkyCycle.moonCover"/>.
    /// </summary>
    [DefaultExecutionOrder(90)] // before SkyCycle applies it
    public class MoonClouds : MonoBehaviour
    {
        public SkyCycle sky;
        [Tooltip("Seconds of clear sky between clouds.")]
        public Vector2 gap = new Vector2(60f, 180f);
        [Tooltip("Seconds a cloud covers the moon, at its thickest.")]
        public Vector2 duration = new Vector2(18f, 40f);
        [Tooltip("Seconds for a cloud to slide over the moon, and off it.")]
        [Min(0.1f)] public float edge = 5f;
        [Tooltip("How much a cloud dims the moon (1 = all of it).")]
        public Vector2 thickness = new Vector2(0.6f, 0.9f);
        [Tooltip("Seconds into the scene before the first cloud.")]
        public float firstAfter = 90f;

        /// <summary>How much of the moon is covered right now, 0..1.</summary>
        public float Cover { get; private set; }
        public bool Overcast => Cover > 0.3f;

        float _start, _hold, _depth;

        void Start()
        {
            if (sky == null) sky = GetComponent<SkyCycle>();
            Schedule(firstAfter);
        }

        void Schedule(float after)
        {
            _start = Time.time + after;
            _hold = Random.Range(duration.x, duration.y);
            _depth = Random.Range(thickness.x, thickness.y);
        }

        void Update()
        {
            float t = Time.time - _start;
            if (t < 0f) Cover = 0f;
            else if (t < edge) Cover = _depth * Ease(t / edge);
            else if (t < edge + _hold) Cover = _depth;
            else if (t < edge * 2f + _hold) Cover = _depth * Ease(1f - (t - edge - _hold) / edge);
            else
            {
                Cover = 0f;
                Schedule(Random.Range(gap.x, gap.y));
            }
            if (sky != null) sky.moonCover = Cover;
        }

        static float Ease(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));

        void OnDisable()
        {
            Cover = 0f;
            if (sky != null) sky.moonCover = 0f;
        }
    }
}
