using System;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The cab's electricity, as the generator leaves it. Lights and the radio read it; only the <see cref="Generator"/>
    /// writes it. With no generator in the scene the power simply stays on.
    /// </summary>
    public static class Power
    {
        /// <summary>True while the generator runs.</summary>
        public static bool On { get; private set; } = true;
        /// <summary>0 = steady, 1 = the engine is missing badly (lights flicker).</summary>
        public static float Sputter { get; private set; }
        /// <summary>Time.time when the power last came back on (lights flicker on for a moment).</summary>
        public static float RestoredAt { get; private set; } = float.NegativeInfinity;

        /// <summary>Raised with the new state when the power goes off or comes back.</summary>
        public static event Action<bool> Changed;

        public static void Set(bool on)
        {
            if (on == On) return;
            On = on;
            if (on) RestoredAt = Time.time;
            else Sputter = 0f;
            Changed?.Invoke(on);
        }

        public static void SetSputter(float amount) => Sputter = On ? Mathf.Clamp01(amount) : 0f;

        // Fresh state for each Play session when domain reload is turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            On = true;
            Sputter = 0f;
            RestoredAt = float.NegativeInfinity;
            Changed = null;
        }
    }
}
