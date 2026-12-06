using UnityEngine;
using UnityEngine.Events;

namespace SomethingIsCalling
{
    /// <summary>
    /// The player's insanity, 0 (calm) to 100 (gone). Nothing drives it yet: call
    /// <see cref="Add"/> or <see cref="Set"/> from game events, or drag the slider in the Inspector to test.
    /// <code>
    /// InsanityMeter.Instance.Add(15f);                    // e.g. the skinwalker is seen
    /// InsanityMeter.Instance.onChanged.AddListener(v => { if (v >= 100f) GameOver(); });
    /// </code>
    /// </summary>
    public class InsanityMeter : MonoBehaviour
    {
        public const float Max = 100f;

        public static InsanityMeter Instance { get; private set; }

        [SerializeField, Range(0f, Max)] float value;

        [Tooltip("Raised with the new value whenever it changes.")]
        public UnityEvent<float> onChanged = new UnityEvent<float>();

        public float Value => value;

        /// <summary>Once set (the night is over) the value stays where it is.</summary>
        public bool Frozen { get; set; }
        public float Normalized => value / Max;

        public void Set(float newValue)
        {
            if (Frozen) return;
            newValue = Mathf.Clamp(newValue, 0f, Max);
            if (Mathf.Approximately(newValue, value)) return;
            value = newValue;
            onChanged.Invoke(value);
        }

        public void Add(float amount) => Set(value + amount);

        void Awake()
        {
            if (Instance != null && Instance != this)
                Debug.LogWarning($"More than one InsanityMeter in the scene; using the one on '{name}'.", this);
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnValidate()
        {
            value = Mathf.Clamp(value, 0f, Max);
            if (Application.isPlaying) onChanged.Invoke(value);
        }
    }
}
