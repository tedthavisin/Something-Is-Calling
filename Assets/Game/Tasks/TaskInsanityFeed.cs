using System.Collections.Generic;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Feeds the tasks' insanity into the <see cref="InsanityMeter"/>: every <see cref="TaskEvents.Reported"/> result
    /// adds its <see cref="TaskResult.InsanityDelta"/> at once, and gradual insanity from
    /// <see cref="TaskEvents.InsanityAdded"/> (e.g. fogged windows) flows in as it comes. One per scene.
    /// With <see cref="logToConsole"/> on, results are logged, and gradual changes once a second per source.
    /// </summary>
    public class TaskInsanityFeed : MonoBehaviour
    {
        [Tooltip("Leave empty to use InsanityMeter.Instance (the InsanityHUD in the scene).")]
        public InsanityMeter meter;
        public bool logToConsole = true;

        readonly Dictionary<string, float> _pending = new Dictionary<string, float>();
        float _nextFlush;
        bool _warned;

        InsanityMeter Meter => meter != null ? meter : InsanityMeter.Instance;

        void OnEnable()
        {
            TaskEvents.Reported += OnReported;
            TaskEvents.InsanityAdded += OnAdded;
        }

        void OnDisable()
        {
            TaskEvents.Reported -= OnReported;
            TaskEvents.InsanityAdded -= OnAdded;
        }

        void OnReported(TaskResult result)
        {
            Apply(result.InsanityDelta);
            if (logToConsole) Debug.Log($"[Task] {result}. Insanity is now {Shown}.");
        }

        void OnAdded(string source, float amount)
        {
            Apply(amount);
            if (!logToConsole) return;
            _pending.TryGetValue(source, out float sum);
            _pending[source] = sum + amount;
        }

        void Apply(float amount)
        {
            var m = Meter;
            if (m != null) { m.Add(amount); return; }
            if (_warned) return;
            _warned = true;
            Debug.LogWarning("TaskInsanityFeed: no InsanityMeter in the scene, so task insanity goes nowhere. " +
                             "Add Assets/UI/Insanity/InsanityHUD.prefab.", this);
        }

        string Shown => Meter != null ? Meter.Value.ToString("0.#") : "n/a (no meter)";

        void Update()
        {
            if (_pending.Count == 0 || Time.time < _nextFlush) return;
            _nextFlush = Time.time + 1f;
            foreach (var pair in _pending)
                Debug.Log($"[Insanity] {pair.Key}: {pair.Value:+0.##;-0.##}. Insanity is now {Shown}.");
            _pending.Clear();
        }
    }
}
