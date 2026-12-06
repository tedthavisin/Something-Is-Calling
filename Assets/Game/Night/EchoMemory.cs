using System.Collections.Generic;
using System.Linq;

namespace SomethingIsCalling
{
    /// <summary>
    /// What the Echo has to work with: every line heard on the channel, every reply
    /// the player has said, and the voices it has already put on the air. It can only say what it has heard.
    /// </summary>
    public class EchoMemory
    {
        readonly HashSet<string> _heard = new HashSet<string>();
        readonly HashSet<string> _said = new HashSet<string>();
        readonly HashSet<string> _fakes = new HashSet<string>();

        /// <summary>The player's last reply, for the hallucination that plays it back clean.</summary>
        public RadioLine LastReply { get; private set; }
        public int RepliesSaid => _said.Count;

        public void Heard(string id) => _heard.Add(id);

        public void Said(RadioLine reply)
        {
            _said.Add(reply.id);
            LastReply = reply;
        }

        public void FakePlayed(RadioLine fake) => _fakes.Add(fake.id);

        public bool HasHeard(string id) => _heard.Contains(id);
        public bool HasSaid(string id) => _said.Contains(id);
        public bool HasPlayed(string fakeId) => _fakes.Contains(fakeId);

        /// <summary>
        /// Whether the Echo has the pieces for this fake. A story fake in the player's voice needs only one of them said
        /// (the script skips XY1 only when none were); anything else needs every piece.
        /// </summary>
        public bool CanPlay(RadioLine fake, bool story)
        {
            if (fake.piecedFrom == null || fake.piecedFrom.Length == 0) return true;
            if (fake.voice == Voice.You && story) return fake.piecedFrom.Any(_said.Contains);
            return fake.piecedFrom.All(p => _heard.Contains(p) || _said.Contains(p));
        }
    }
}
