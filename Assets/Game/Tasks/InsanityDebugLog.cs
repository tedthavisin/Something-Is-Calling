using System.Collections.Generic;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Stand-in for the insanity meter: totals task results and gradual insanity from <see cref="TaskEvents"/> and logs
    /// them (gradual changes once a second at most).
    /// </summary>
    public class InsanityDebugLog : MonoBehaviour
    {
        public float total;

        readonly Dictionary<string, float> _pending = new Dictionary<string, float>();
        float _nextFlush;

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
            total = Mathf.Max(0f, total + result.InsanityDelta);
            Debug.Log($"[Task] {result}. Insanity is now {total:0.#}.");
        }

        void OnAdded(string source, float amount)
        {
            total = Mathf.Max(0f, total + amount);
            _pending.TryGetValue(source, out float sum);
            _pending[source] = sum + amount;
        }

        void Update()
        {
            if (_pending.Count == 0 || Time.time < _nextFlush) return;
            _nextFlush = Time.time + 1f;
            foreach (var pair in _pending)
                Debug.Log($"[Insanity] {pair.Key}: {pair.Value:+0.##;-0.##}. Insanity is now {total:0.#}.");
            _pending.Clear();
        }
    }
}
