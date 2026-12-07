using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Keeps the voices from talking over each other. The radio already plays one transmission at a time; this is for
    /// the voices outside it (the player thinking aloud, a hallucination's whisper). Whoever speaks holds the channel
    /// for as long as their line runs: the radio waits before starting its next transmission, the player can't key up
    /// a reply, and other voices wait their turn or skip it.
    /// </summary>
    public static class VoiceChannel
    {
        static float s_Until;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => s_Until = 0f;

        /// <summary>Someone (not the radio) is talking.</summary>
        public static bool Busy => Time.time < s_Until;

        /// <summary>Holds the channel for <paramref name="seconds"/> from now.</summary>
        public static void Hold(float seconds) => s_Until = Mathf.Max(s_Until, Time.time + seconds);

        /// <summary>Lets go early (the line was cut off).</summary>
        public static void Release() => s_Until = 0f;

        /// <summary>The radio is saying something, or waiting on the player's answer (who might key up any moment).</summary>
        public static bool RadioTalking(RadioController radio) =>
            radio != null && Power.On && radio.State != RadioState.Idle;
    }
}
