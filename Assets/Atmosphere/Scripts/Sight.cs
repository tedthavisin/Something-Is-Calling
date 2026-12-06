using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Line-of-sight tests that see the tower the way the player does. Two things in it stop the player but not their
    /// eyes: the cab's window glass, and the catwalk railing (the tower's one mesh collider walls the railing in solid,
    /// up to the top rail, but the rails you see have gaps between them). The catwalk deck and the cab's walls do block.
    /// </summary>
    public static class Sight
    {
        static readonly RaycastHit[] s_Hits = new RaycastHit[16];
        static Transform s_Cab;

        /// <summary>Railing height above the catwalk deck (the cab floor), in metres.</summary>
        const float RailingHeight = 1.25f;
        /// <summary>Half the cab's width: the walls are 3.53 m out, the railing about 4.5 m.</summary>
        const float CabHalfWidth = 3.75f;

        /// <summary>
        /// True if something solid lies between <paramref name="from"/> and <paramref name="to"/>. Colliders under any of
        /// <paramref name="ignore"/> (e.g. the target itself, the player) don't count.
        /// </summary>
        public static bool Blocked(Vector3 from, Vector3 to, params Transform[] ignore)
        {
            Vector3 d = to - from;
            float dist = d.magnitude;
            if (dist < 0.01f) return false;
            int n = Physics.RaycastNonAlloc(from, d / dist, s_Hits, dist - 0.05f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var hit = s_Hits[i];
                if (Ignored(hit.collider.transform, ignore) || SeeThrough(hit)) continue;
                return true;
            }
            return false;
        }

        /// <summary>Window glass, or the catwalk railing's solid collider between the deck and the top rail.</summary>
        public static bool SeeThrough(RaycastHit hit)
        {
            var c = hit.collider;
            if (c.name.StartsWith("Window") && c.GetComponent<HingedOpenable>() != null) return true;
            if (Mathf.Abs(hit.normal.y) > 0.3f || c.GetComponentInParent<HingedOpenable>() != null) return false;
            if (s_Cab == null)
            {
                var m = GameObject.Find("CabCentre");
                if (m == null) return false;
                s_Cab = m.transform;
            }
            Vector3 p = s_Cab.InverseTransformPoint(hit.point);
            return Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) > CabHalfWidth && p.y > 0.05f && p.y < RailingHeight;
        }

        static bool Ignored(Transform t, Transform[] ignore)
        {
            if (ignore == null) return false;
            foreach (var root in ignore)
                if (root != null && t.IsChildOf(root)) return true;
            return false;
        }
    }
}
