using LookoutTower;
using UnityEngine;
using UnityEngine.Events;

namespace SomethingIsCalling
{
    /// <summary>
    /// The wood stove's fire. It burns down on its own; E on the stove (the trigger with an empty hand in VR) feeds it
    /// a log from the pile beside it, or relights it if it's gone out. Its light flickers and sinks as the fuel runs low.
    /// <see cref="Warmth"/> rises while it burns and fades once it's out. <see cref="ColdBreath"/> uses it (breath
    /// shows in the cab once it's cold).
    /// <code>
    /// StoveFire.Instance.onWentOut.AddListener(() => windows.StartFogging());
    /// if (StoveFire.Instance.Warmth &lt; 0.3f) insanity.Add(...);
    /// </code>
    /// </summary>
    public class StoveFire : MonoBehaviour, IInteractable
    {
        public static StoveFire Instance { get; private set; }

        public Light fireLight;

        [Header("Fuel (seconds of burning)")]
        [Tooltip("Fuel at the start of the night.")]
        public float startFuel = 140f;
        [Tooltip("Most the stove holds.")]
        public float maxFuel = 240f;
        [Tooltip("Burn time one log adds.")]
        public float logBurnTime = 80f;
        [Tooltip("Below this the fire dies down.")]
        public float lowFuel = 30f;

        [Header("Light")]
        public float intensity = 1.4f;
        [Range(0f, 1f)] public float flicker = 0.3f;

        [Header("Warmth")]
        [Tooltip("Seconds for the cab to warm up once the fire is going.")]
        public float warmUpTime = 20f;
        [Tooltip("Seconds for the cab to go cold once it's out.")]
        public float coolDownTime = 40f;

        public UnityEvent onLit = new UnityEvent();
        public UnityEvent onWentOut = new UnityEvent();

        /// <summary>Seconds of burning left.</summary>
        public float Fuel { get; private set; }
        public bool IsLit => Fuel > 0f;
        /// <summary>How warm the cab is from the fire, 0 (cold) .. 1 (warm).</summary>
        public float Warmth { get; private set; }

        public string Prompt => !IsLit ? "Relight the stove" : Fuel > maxFuel - logBurnTime * 0.5f ? "" : "Put a log on the fire";

        public void Interact() => AddLog();

        /// <summary>A log from the pile: more fuel, or a fresh fire if it was out.</summary>
        public void AddLog()
        {
            bool wasLit = IsLit;
            Fuel = Mathf.Min(maxFuel, Fuel + logBurnTime);
            if (!wasLit) onLit.Invoke();
        }

        /// <summary>Put the fire out now (e.g. a scripted gust down the stovepipe).</summary>
        public void Extinguish()
        {
            if (!IsLit) return;
            Fuel = 0f;
            onWentOut.Invoke();
        }

        float _seed, _shown;

        void Awake()
        {
            if (Instance != null && Instance != this)
                Debug.LogWarning($"More than one StoveFire in the scene; using the one on '{name}'.", this);
            Instance = this;
            _seed = Random.value * 100f;
            Fuel = startFuel;
            Warmth = IsLit ? 1f : 0f;
            _shown = IsLit ? 1f : 0f;
        }

        void Update()
        {
            if (IsLit)
            {
                Fuel = Mathf.Max(0f, Fuel - Time.deltaTime);
                if (!IsLit) onWentOut.Invoke();
            }
            Warmth = Mathf.MoveTowards(Warmth, IsLit ? 1f : 0f, Time.deltaTime / (IsLit ? warmUpTime : coolDownTime));

            // the flames: full while there's fuel, sinking to embers as it runs out, then a slow fade
            float level = IsLit ? Mathf.Lerp(0.25f, 1f, Mathf.Clamp01(Fuel / lowFuel)) : 0f;
            _shown = Mathf.MoveTowards(_shown, level, Time.deltaTime / (level > _shown ? 1.5f : 5f));
            if (fireLight != null)
            {
                float t = Time.time;
                float f = 1f - flicker * (0.6f * Mathf.PerlinNoise(t * 7f, _seed) + 0.4f * Mathf.PerlinNoise(t * 17f, _seed + 3f));
                fireLight.intensity = intensity * _shown * f;
                fireLight.enabled = _shown > 0.01f;
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
