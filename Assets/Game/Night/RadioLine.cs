using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>Who a line is in the voice of.</summary>
    public enum Voice { None, Dispatch, Walt, Mom, Dale, You }

    public enum LineKind
    {
        /// <summary>A genuine call.</summary>
        Real,
        /// <summary>One of the player's replies.</summary>
        Reply,
        /// <summary>The Echo, cut from lines heard earlier.</summary>
        Fake,
        /// <summary>Recorded, never played whole: something the Echo overheard.</summary>
        Source,
        /// <summary>The call at dawn that ends the night.</summary>
        Ending,
        /// <summary>Ruth, when a call goes unanswered.</summary>
        Missed,
        /// <summary>High insanity only: things that aren't there.</summary>
        Hallucination,
    }

    /// <summary>What a fake is trying to get the player to do.</summary>
    public enum Lure { None, Out, Open }

    /// <summary>Where a fake tells the player to look. The Echo puts something of its own there (<see cref="EchoSightings"/>).</summary>
    public enum EchoLook { None, North, East, South, West, Stairs }

    /// <summary>
    /// One line of <c>Assets/RadioCalls/RadioScript.md</c>. Made by Tools ▸ Something Is Calling ▸ Import Radio Script;
    /// edit the script and import again rather than editing these.
    /// </summary>
    public class RadioLine : ScriptableObject
    {
        public string id;
        public Voice voice;
        public LineKind kind;
        public AudioClip clip;
        [Tooltip("As written in the script, audio tags included.")]
        [TextArea(2, 6)] public string text;
        [Tooltip("What the caption shows: the text without its audio tags.")]
        [TextArea(2, 6)] public string caption;

        [Header("Fakes")]
        [Tooltip("The lines each piece was cut from, in order.")]
        public string[] piecedFrom = new string[0];
        public Lure wants;
        [Tooltip("Where the fake sends the player to look; something of the Echo's shows up there.")]
        public EchoLook look;
        [Tooltip("Pool fakes: 0 Low, 1 Mid, 2 High.")]
        [Range(0, 2)] public int tier;
        [Tooltip("Pool fakes: the story fake that has to have played first (it put this voice on the channel).")]
        public string unlockedBy;

        [Header("Replies to a fake")]
        [Tooltip("The fake's voice this reply is offered for. None = offered for any fake.")]
        public Voice offeredFor;

        public bool IsEcho => kind == LineKind.Fake || kind == LineKind.Hallucination;

        /// <summary>Seconds the line takes. Lines without a clip get a reading time from their caption.</summary>
        public float Length => clip != null ? clip.length : Mathf.Max(1.5f, (caption ?? "").Split(' ').Length * 0.38f);

        public override string ToString() => $"{id} ({voice} {kind})";
    }
}
