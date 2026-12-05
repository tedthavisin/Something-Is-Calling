using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>Stand-in for the insanity meter: totals the deltas from <see cref="TaskEvents"/> and logs them.</summary>
    public class InsanityDebugLog : MonoBehaviour
    {
        public float total;

        void OnEnable() => TaskEvents.Reported += OnReported;
        void OnDisable() => TaskEvents.Reported -= OnReported;

        void OnReported(TaskResult result)
        {
            total = Mathf.Max(0f, total + result.InsanityDelta);
            Debug.Log($"[Task] {result}. Insanity is now {total:0.#}.");
        }
    }
}
