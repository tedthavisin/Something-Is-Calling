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

        // Clears listeners left over from the last Play session when domain reload is turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Reported = null;
    }
}
