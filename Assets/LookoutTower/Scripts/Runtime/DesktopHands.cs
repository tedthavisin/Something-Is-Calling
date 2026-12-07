using System.Collections.Generic;
using UnityEngine;

namespace LookoutTower
{
    /// <summary>What a carried thing shows at the bottom of the desktop screen, e.g. "[F] Look through    [G] Put back".</summary>
    public interface IDesktopHint
    {
        string DesktopHint { get; }
    }

    /// <summary>
    /// Desktop: everything the player is carrying, in the order it was picked up. F and G act on the last one only (the
    /// flashlight and the binoculars can both be carried, and F used to switch on the one and raise the other).
    /// </summary>
    public static class DesktopHands
    {
        static readonly List<Object> s_Carried = new List<Object>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => s_Carried.Clear();

        public static void Took(Object item)
        {
            if (item == null) return;
            s_Carried.Remove(item);
            s_Carried.Add(item);
        }

        public static void LetGo(Object item) => s_Carried.Remove(item);

        /// <summary>The thing F and G act on: the last one picked up that's still carried. Null if hands are empty.</summary>
        public static Object Active
        {
            get
            {
                s_Carried.RemoveAll(o => o == null);
                return s_Carried.Count > 0 ? s_Carried[s_Carried.Count - 1] : null;
            }
        }

        /// <summary>F and G go to <paramref name="item"/> (it's the last thing picked up, or nothing is tracked).</summary>
        public static bool KeysAct(Object item)
        {
            var active = Active;
            return active == null || active == item;
        }
    }
}
