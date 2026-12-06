using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Condensation on the cab windows, 0 (clear) to 1 (opaque). Rises as the stove dies, clears once it is burning
    /// well, adds insanity while the windows are badly fogged, and blocks sightings through closed cab glass when
    /// thick. Every pane's fog overlay reads the global shader value <c>_CabFog</c>.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class CabFog : MonoBehaviour
    {
        public WoodStove stove;

        [Header("Fog")]
        [Range(0f, 1f)] public float opacity;
        [Tooltip("Below this fire level the windows start to fog.")]
        [Range(0f, 1f)] public float fogBelowFire = 0.25f;
        [Tooltip("Opacity gained per second at most while fogging (1/240: about 4 minutes from clear to opaque).")]
        public float risePerSecond = 1f / 240f;
        [Tooltip("Opacity lost per second while the fire is above the fog level.")]
        public float clearPerSecond = 1f / 60f;

        [Header("Effects")]
        [Tooltip("From this opacity, insanity rises.")]
        [Range(0f, 1f)] public float insanityFrom = 0.5f;
        [Tooltip("Insanity per second at full fog (scales up from 0 at Insanity From).")]
        public float insanityPerSecond = 0.25f;
        [Tooltip("From this opacity, nothing can be made out through closed cab glass.")]
        [Range(0f, 1f)] public float blockViewFrom = 0.85f;

        public const string Source = "Fogged windows";
        static readonly int FogId = Shader.PropertyToID("_CabFog");

        public static CabFog Instance { get; private set; }

        /// <summary>The fog thick enough that sightings through the cab glass don't count.</summary>
        public static bool BlocksView => Instance != null && Instance.opacity >= Instance.blockViewFrom;

        /// <summary>Where the fog is heading for the current fire level.</summary>
        public float Target
        {
            get
            {
                if (stove == null) return opacity;
                float fire = stove.FireLevel;
                return fire >= fogBelowFire ? 0f : 1f - fire / Mathf.Max(0.001f, fogBelowFire);
            }
        }

        void OnEnable()
        {
            Instance = this;
            Shader.SetGlobalFloat(FogId, opacity);
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            Shader.SetGlobalFloat(FogId, 0f);
        }

        void Update()
        {
            float target = Target;
            float rate = target > opacity ? risePerSecond : clearPerSecond;
            opacity = Mathf.MoveTowards(opacity, target, rate * Time.deltaTime);
            Shader.SetGlobalFloat(FogId, opacity);
            if (opacity > insanityFrom)
            {
                float k = (opacity - insanityFrom) / Mathf.Max(0.001f, 1f - insanityFrom);
                TaskEvents.AddInsanity(Source, insanityPerSecond * k * Time.deltaTime);
            }
        }
    }
}
