using System;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Where every task reports its result. Subscribe in OnEnable and unsubscribe in OnDisable:
    /// <code>TaskEvents.Reported += OnTask;</code>
    /// </summary>
    public static class TaskEvents
    {
        public static event Action<TaskResult> Reported;

        public static void Report(in TaskResult result) => Reported?.Invoke(result);

        /// <summary>
        /// Gradual insanity from an ongoing condition (e.g. fogged windows), as opposed to one task's result.
        /// Arguments: source, amount.
        /// </summary>
        public static event Action<string, float> InsanityAdded;

        public static void AddInsanity(string source, float amount)
        {
            if (amount != 0f) InsanityAdded?.Invoke(source, amount);
        }

        // Clears listeners left over from the last Play session when domain reload is turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Reported = null;
            InsanityAdded = null;
        }
    }
}
