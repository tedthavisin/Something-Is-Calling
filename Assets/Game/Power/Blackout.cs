using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>Insanity rises slowly while the power is out, after a short grace.</summary>
    public class Blackout : MonoBehaviour
    {
        [Tooltip("Seconds of darkness before insanity starts to rise.")]
        public float graceSeconds = 15f;
        [Tooltip("Insanity per second in the dark (0-100 meter).")]
        public float insanityPerSecond = 0.15f;

        public const string Source = "Blackout";

        /// <summary>Seconds since the power went out (0 while it's on).</summary>
        public float DarkFor { get; private set; }

        void Update()
        {
            if (Power.On) { DarkFor = 0f; return; }
            DarkFor += Time.deltaTime;
            if (DarkFor > graceSeconds) TaskEvents.AddInsanity(Source, insanityPerSecond * Time.deltaTime);
        }
    }
}
