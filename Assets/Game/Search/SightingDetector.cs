using System.Collections.Generic;
using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Decides when the player has seen one of the sweep's anomalies: from the cab or catwalk, held near the centre of
    /// view for a moment, with no wall in the way.
    /// </summary>
    public class SightingDetector : MonoBehaviour
    {
        public SweepTask sweep;
        [Tooltip("The tower's Markers/CabCentre.")]
        public Transform cabCentre;
        [Tooltip("Height of the cab floor in the world.")]
        public float floorHeight = 30.5f;
        [Tooltip("Half-width of the cab plus catwalk.")]
        public float platformHalfWidth = 4.9f;
        [Tooltip("Half-width of the cab to the outside of its walls.")]
        public float cabHalfWidth = 3.7f;

        [Range(1f, 30f)] public float viewAngle = 8f;
        [Min(0f)] public float dwellSeconds = 1.5f;
        [Tooltip("Only things this close to the head block the view: far enough to cross the whole platform (the far wall, "
                 + "the sill, the deck), not out to the trees. Trees never block (the targets stand where they can be seen).")]
        public float wallCheckDistance = 14f;

        /// <summary>Anomalies the player has had a good look at during this sweep.</summary>
        public readonly HashSet<SightingTarget> Seen = new HashSet<SightingTarget>();
        public event System.Action<SightingTarget> Sighted;

        readonly Dictionary<SightingTarget, float> _dwell = new Dictionary<SightingTarget, float>();
        readonly RaycastHit[] _hits = new RaycastHit[16];

        void OnEnable()
        {
            if (sweep != null) sweep.Started += OnStarted;
        }

        void OnDisable()
        {
            if (sweep != null) sweep.Started -= OnStarted;
        }

        void OnStarted()
        {
            Seen.Clear();
            _dwell.Clear();
        }

        void Update()
        {
            if (sweep == null || !sweep.Running) return;
            var cam = Camera.main;
            if (cam == null) return;
            foreach (var t in sweep.Active)
            {
                if (Seen.Contains(t)) continue;
                bool looking = CanSee(cam.transform.position, cam.transform.forward, t.AimPosition);
                _dwell.TryGetValue(t, out float d);
                d = looking ? d + Time.deltaTime : 0f;
                _dwell[t] = d;
                if (d < dwellSeconds) continue;
                Seen.Add(t);
                Debug.Log($"[Sweep] Sighted the {t.id} ({sweep.SideOf(t)}).");
                Sighted?.Invoke(t);
            }
        }

        /// <summary>Would a head here, facing this way, count as looking at the point?</summary>
        public bool CanSee(Vector3 head, Vector3 forward, Vector3 point) => CanSee(head, forward, point, default);

        /// <summary>The same, but nothing inside <paramref name="seeThrough"/> blocks the view (the stair core's frame).</summary>
        public bool CanSee(Vector3 head, Vector3 forward, Vector3 point, Bounds seeThrough)
        {
            if (cabCentre != null)
            {
                Vector3 c = cabCentre.position;
                if (Mathf.Abs(head.x - c.x) > platformHalfWidth || Mathf.Abs(head.z - c.z) > platformHalfWidth) return false;
                if (head.y < floorHeight - 0.2f || head.y > floorHeight + 3f) return false;
            }
            Vector3 to = point - head;
            if (Vector3.Angle(forward, to) > viewAngle) return false;
            bool through = seeThrough.size != Vector3.zero;
            // looking down through the gap at the stairs: the whole way there counts, not just the first few metres
            float reach = through ? to.magnitude : Mathf.Min(wallCheckDistance, to.magnitude);
            int n = Physics.RaycastNonAlloc(head, to.normalized, _hits, reach, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = _hits[i].collider;
                if (through && seeThrough.Contains(_hits[i].point)) continue;
                if (c.GetComponentInParent<SkinwalkerController>() != null) continue;
                if (IsTree(c.transform)) continue;
                if (c is CharacterController) continue;
                if (IsRailing(_hits[i].point)) continue;
                if (c.GetComponentInParent<RadioHandset>() != null) continue;
                // cab glass is see-through until it fogs up
                if (c.GetComponentInParent<CabWindow>() != null && !CabFog.BlocksView) continue;
                return false;
            }
            return true;
        }

        static bool IsTree(Transform t)
        {
            for (; t != null; t = t.parent)
                if (t.name.StartsWith("Tree_")) return true;
            return false;
        }

        // The catwalk railing is a solid collider so nobody falls off, but you can see between its rails. Anything outside
        // the cab walls and above the deck counts as railing; the deck itself still hides what is under it.
        bool IsRailing(Vector3 hit)
        {
            if (cabCentre == null) return false;
            Vector3 d = hit - cabCentre.position;
            bool outside = Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.z)) > cabHalfWidth;
            return outside && hit.y > floorHeight + 0.12f && hit.y < floorHeight + 1.3f;
        }
    }
}
