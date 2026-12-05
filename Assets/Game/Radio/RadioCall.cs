using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>What the player can write in the logbook.</summary>
    public enum Observation { Smoke, Flare, Campfire, Figure }

    /// <summary>Direction from the tower. +Z is north.</summary>
    public enum CompassBearing { North, NorthEast, East, SouthEast, South, SouthWest, West, NorthWest }

    /// <summary>
    /// One radio call. Make one with Assets ▸ Create ▸ Something Is Calling ▸ Radio Call.
    /// A fake (Echo) call must be recognisable from its audio alone: wrong callsign, odd phrasing, distortion.
    /// </summary>
    [CreateAssetMenu(fileName = "RadioCall", menuName = "Something Is Calling/Radio Call")]
    public class RadioCall : ScriptableObject
    {
        [Tooltip("Task id reported with the result. Keep it unique.")]
        public string id;

        [Header("Message")]
        [Tooltip("The voice line, played in the handset.")]
        public AudioClip voice;
        [Tooltip("Text of the voice line. Shown while there is no clip.")]
        [TextArea(2, 5)] public string caption;

        [Header("Search")]
        public CompassBearing bearing;
        [Tooltip("Id of the SightingTarget that appears for this call. For a fake call, the Echo artifact.")]
        public string targetId;
        [Tooltip("What a real call turns out to be. Ignored for fake calls.")]
        public Observation correctObservation;
        [Tooltip("This call is The Echo: report it as false without looking.")]
        public bool isEcho;

        [Header("Timing (seconds)")]
        [Min(1f)] public float ringSeconds = 20f;
        [Tooltip("Counted from the first time the handset is lifted.")]
        [Min(1f)] public float searchSeconds = 90f;

        [Header("Insanity change")]
        public float onSucceeded = -5f;
        public float onFailed = 15f;
        public float onMissed = 10f;
    }
}
