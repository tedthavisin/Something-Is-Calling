using System.Collections.Generic;
using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Shows the target of the current call and decides when the player has seen it: from the cab or catwalk,
    /// held near the centre of view for a moment, with no wall in the way.
    /// </summary>
    public class SightingDetector : MonoBehaviour
    {
        public RadioController radio;
        [Tooltip("The tower's Markers/CabCentre.")]
        public Transform cabCentre;
        [Tooltip("Height of the cab floor in the world.")]
        public float floorHeight = 30.5f;
        [Tooltip("Half-width of the cab plus catwalk.")]
        public float platformHalfWidth = 4.9f;
        [Tooltip("Half-width of the cab to the outside of its walls.")]
        public float cabHalfWidth = 3.7f;
        public List<SightingTarget> targets = new List<SightingTarget>();

        [Range(1f, 30f)] public float viewAngle = 8f;
        [Min(0f)] public float dwellSeconds = 1.5f;
        [Tooltip("Only walls this close to the head block the view. Distant trees don't.")]
        public float wallCheckDistance = 6f;
        [Tooltip("How long targets stay after the call is resolved.")]
        public float lingerSeconds = 2f;

        public SightingTarget Active { get; private set; }

        float _dwell, _hideAt;
        readonly RaycastHit[] _hits = new RaycastHit[16];

        void OnEnable()
        {
            foreach (var t in targets) if (t != null) t.Show(false);
            if (radio == null) return;
            radio.SearchStarted += OnSearchStarted;
            radio.Resolved += OnResolved;
        }

        void OnDisable()
        {
            if (radio == null) return;
            radio.SearchStarted -= OnSearchStarted;
            radio.Resolved -= OnResolved;
        }

        void OnSearchStarted(RadioCall call)
        {
            HideActive();
            Active = targets.Find(t => t != null && t.id == call.targetId);
            if (Active == null)
            {
                Debug.LogWarning($"[Radio] Call {call.id}: no SightingTarget with id '{call.targetId}' in the scene.");
                return;
            }
            Active.Show(true);
            _dwell = 0f;
            _hideAt = 0f;
        }

        void OnResolved(RadioCall call, TaskResult result) => _hideAt = Time.time + lingerSeconds;

        void HideActive()
        {
            if (Active != null) Active.Show(false);
            Active = null;
        }

        void Update()
        {
            if (Active == null) return;
            if (_hideAt > 0f)
            {
                if (Time.time >= _hideAt) HideActive();
                return;
            }
            if (radio.State != RadioState.Answered || radio.TargetSeen) return;
            var cam = Camera.main;
            bool looking = cam != null && CanSee(cam.transform.position, cam.transform.forward, Active.AimPosition);
            _dwell = looking ? _dwell + Time.deltaTime : 0f;
            if (looking && _dwell >= dwellSeconds) radio.TargetSighted();
        }

        /// <summary>Would a head here, facing this way, count as looking at the point?</summary>
        public bool CanSee(Vector3 head, Vector3 forward, Vector3 point)
        {
            if (cabCentre != null)
            {
                Vector3 c = cabCentre.position;
                if (Mathf.Abs(head.x - c.x) > platformHalfWidth || Mathf.Abs(head.z - c.z) > platformHalfWidth) return false;
                if (head.y < floorHeight - 0.2f || head.y > floorHeight + 3f) return false;
            }
            Vector3 to = point - head;
            if (Vector3.Angle(forward, to) > viewAngle) return false;
            int n = Physics.RaycastNonAlloc(head, to.normalized, _hits, Mathf.Min(wallCheckDistance, to.magnitude), ~0,
                                            QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = _hits[i].collider;
                if (c is CharacterController) continue;
                if (IsRailing(_hits[i].point)) continue;
                if (c.GetComponentInParent<RadioHandset>() != null) continue;
                var openable = c.GetComponentInParent<HingedOpenable>();
                if (openable != null && openable.displayName == "window") continue;    // glass
                return false;
            }
            return true;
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
