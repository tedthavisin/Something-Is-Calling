using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>A side of the tower. +Z is north.</summary>
    public enum Side { North, East, South, West }

    /// <summary>
    /// What Ruth's reports are about: when she calls one in, the thing out in the valley on that side appears (the smoke
    /// east, the campfire north, the flare south, the figure west), or nothing does, if the right answer is that
    /// there's nothing there. The player reports what he saw over the radio (<see cref="NightDirector"/>).
    /// </summary>
    public class SweepTask : MonoBehaviour
    {
        [Tooltip("The anomalies, one per side. Each one's side is worked out from where it stands.")]
        public List<SightingTarget> targets = new List<SightingTarget>();
        [Tooltip("The tower's Markers/CabCentre.")]
        public Transform cabCentre;

        /// <summary>A report is out: the player has a side to look at.</summary>
        public bool Running { get; private set; }
        /// <summary>The side of the current report.</summary>
        public Side Looking { get; private set; }
        /// <summary>What's out there for the current report (empty if nothing is).</summary>
        public IReadOnlyList<SightingTarget> Active => _active;
        public event Action Started;
        public event Action Ended;

        readonly List<SightingTarget> _active = new List<SightingTarget>();

        void Awake()
        {
            foreach (var t in targets) if (t != null) t.Show(false);
        }

        public Side SideOf(SightingTarget t)
        {
            var d = t.transform.position - (cabCentre != null ? cabCentre.position : Vector3.zero);
            float bearing = Mathf.Repeat(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 360f);
            return (Side)(Mathf.RoundToInt(bearing / 90f) % 4);
        }

        /// <summary>The anomaly on this side, if there is one.</summary>
        public SightingTarget On(Side side) => targets.FirstOrDefault(t => t != null && SideOf(t) == side);

        /// <summary>A report for this side: puts its anomaly out (if <paramref name="something"/>) and takes the last one in.</summary>
        public void Post(Side side, bool something)
        {
            Clear();
            Looking = side;
            var t = something ? On(side) : null;
            if (t != null)
            {
                _active.Add(t);
                t.Show(true);
            }
            Running = true;
            Debug.Log($"[Sweep] Report: look {side}; out there: {(t != null ? t.id : "nothing")}.");
            Started?.Invoke();
        }

        /// <summary>Takes in whatever is out.</summary>
        public void Clear()
        {
            foreach (var a in _active) a.Show(false);
            _active.Clear();
            if (!Running) return;
            Running = false;
            Ended?.Invoke();
        }
    }
}
