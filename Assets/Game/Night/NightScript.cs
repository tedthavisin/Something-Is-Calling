using System;
using System.Collections.Generic;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>The task a call sets, so it can play early when that problem first comes up.</summary>
    public enum NightTask { None, Stove, Generator, Stairs, Sweep, Flashlight }

    /// <summary>
    /// The night as written in <c>RadioScript_v2.md</c>: the timed calls in order, the Echo's pool, the replies to a fake,
    /// the missed-call lines and the hallucinations. Made by Tools ▸ Something Is Calling ▸ Import Radio Script.
    /// </summary>
    public class NightScript : ScriptableObject
    {
        [Serializable]
        public class Beat
        {
            public RadioLine line;
            [Tooltip("In-game minutes after midnight; negative is before (the briefing). Ignored when After is set.")]
            public int minute;
            [Tooltip("Plays once this line has played (or, for a reply, once the player said it).")]
            public string after;
            [Tooltip("The replies offered once it has played. None: nobody expects an answer.")]
            public List<RadioLine> replies = new List<RadioLine>();
            public NightTask task;
            [Tooltip("Never played itself: the Echo overheard it (H01), or it's mixed into another call (XH1 under W04).")]
            public bool silent;

            [Header("Reports")]
            [Tooltip("Ruth asks the player to look on one side and tell her what he sees.")]
            public bool report;
            public Side look;
            [Tooltip("The report line (S) that's right.")]
            public string answer;
            [Tooltip("The right answer is that there's nothing there: nothing is put out on that side.")]
            public bool nothingThere;
            [Tooltip("Plays after a right report in place of Ruth's usual answer (D04 after D03).")]
            public bool insteadOfAnswer;

            public bool Timed => string.IsNullOrEmpty(after);
            public bool ExpectsReply => replies.Count > 0;
        }

        /// <summary>A beat's <c>after</c> is the report call's ID and this when it plays once the player has reported.</summary>
        public const string AfterReport = "#report";

        public List<Beat> beats = new List<Beat>();
        [Tooltip("Extra fakes drawn by insanity.")]
        public List<RadioLine> pool = new List<RadioLine>();
        [Tooltip("Offered whenever a fake plays: those for any fake, and the one for its voice.")]
        public List<RadioLine> fakeReplies = new List<RadioLine>();
        [Tooltip("Ruth when a call goes unanswered: the first, then the second for every miss after.")]
        public List<RadioLine> missed = new List<RadioLine>();
        [Tooltip("High insanity only. A line with no clip (N03) is the player's last reply, played back clean.")]
        public List<RadioLine> hallucinations = new List<RadioLine>();

        [Header("Reports")]
        [Tooltip("Offered after a report call: the player's \"copy, looking now\".")]
        public List<RadioLine> acknowledgements = new List<RadioLine>();
        [Tooltip("What the player can say he saw.")]
        public List<RadioLine> sightings = new List<RadioLine>();
        [Tooltip("Ruth after a report: right, right with nothing there, wrong.")]
        public RadioLine reportRight, reportNothing, reportWrong;
        [Tooltip("Ruth when a report hasn't come by the half hour.")]
        public RadioLine reportChase;

        [Header("The player")]
        [Tooltip("Said in the cab the first time the generator quits: the trapdoor's unlocked (PlayerThoughts).")]
        public RadioLine blackoutThought;
        [Tooltip("Said in the cab soon after the briefing: walk the catwalk, check every side, light anything out there.")]
        public RadioLine patrolThought;
        [Tooltip("Said in the cab after the first taunt in his own voice: that's my voice.")]
        public RadioLine ownVoiceThought;
        [Tooltip("Said in the cab the first time he hears the Echo climbing the tower.")]
        public RadioLine climbingThought;
        [Tooltip("T07: a report is waiting and the binoculars haven't left the desk.")]
        public RadioLine binocularsThought;

        [Header("The Echo's taunts")]
        [Tooltip("When he looks at the stove while it burns low (EchoTaunts).")]
        public RadioLine stoveTaunt;
        [Tooltip("One more each time he lets a fake play out, from the second on, each in a new voice (EchoTaunts).")]
        public List<RadioLine> ignoredChain = new List<RadioLine>();

        public Beat BeatFor(string lineId) => beats.Find(b => b.line != null && b.line.id == lineId);

        /// <summary>Replies to offer for a fake in this voice: the ones for any fake, then the voice's own.</summary>
        public List<RadioLine> RepliesToFake(Voice voice)
        {
            var list = fakeReplies.FindAll(r => r.offeredFor == Voice.None);
            var own = fakeReplies.Find(r => r.offeredFor == voice && voice != Voice.None);
            if (own != null) list.Add(own);
            return list;
        }
    }
}
