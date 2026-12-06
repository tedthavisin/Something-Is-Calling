using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Frost feathering in from the corners of the cab glass when the cab goes cold. It's the early warning for the
    /// stove: it starts as soon as the cab cools (<see cref="WoodStove.Warmth"/>), well before the condensation of
    /// <see cref="CabFog"/> costs anything, and it's worst in the coldest part of the night, just before dawn. It costs
    /// nothing itself and never blocks the view; it melts off once the fire is going. Every pane's overlay
    /// (<c>Shaders/WindowFog</c>) reads the global shader value <c>_CabFrost</c>.
    /// </summary>
    public class CabFrost : MonoBehaviour
    {
        public WoodStove stove;
        public NightClock clock;

        [Tooltip("How cold it is outside, 0..1, by hour of the day (coldest before dawn).")]
        public AnimationCurve coldByHour = Curve((0f, 0.45f), (2f, 0.6f), (4.5f, 1f), (6f, 0.85f), (7f, 0.6f));
        [Tooltip("Frost the glass reaches when the cab is fully cold on the coldest night (0..1; 1 creeps about halfway in).")]
        [Range(0f, 1f)] public float maxFrost = 0.85f;
        [Tooltip("Frost gained per second while the cab is cold.")]
        public float growPerSecond = 1f / 150f;
        [Tooltip("Frost lost per second once it's warm.")]
        public float meltPerSecond = 1f / 30f;

        /// <summary>Frost on the glass now, 0..1.</summary>
        [Range(0f, 1f)] public float frost;

        static readonly int FrostId = Shader.PropertyToID("_CabFrost");

        /// <summary>Where the frost is heading: how cold the cab is, times how cold the night is.</summary>
        public float Target
        {
            get
            {
                float cabCold = stove != null ? Mathf.Clamp01((1f - stove.Warmth) * 1.25f) : 0f;
                float hour = clock != null ? clock.startHour + clock.Elapsed / clock.nightLength * clock.nightHours : 0f;
                return cabCold * Mathf.Clamp01(coldByHour.Evaluate(hour)) * maxFrost;
            }
        }

        void OnEnable()
        {
            if (clock == null) clock = NightClock.Instance;
            Shader.SetGlobalFloat(FrostId, frost);
        }

        void OnDisable() => Shader.SetGlobalFloat(FrostId, 0f);

        void Update()
        {
            float target = Target;
            frost = Mathf.MoveTowards(frost, target, (target > frost ? growPerSecond : meltPerSecond) * Time.deltaTime);
            Shader.SetGlobalFloat(FrostId, frost);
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
