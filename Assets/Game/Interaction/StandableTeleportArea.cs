using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace SomethingIsCalling
{
    /// <summary>
    /// The teleport floors, but only where someone could stand: level ground under their feet and room for their body
    /// above, a body's width from any wall. The tower's collision mesh is one piece, so without this the arc also lands
    /// on the tops of the catwalk railings (a metre up, head in the eaves: as good as on the roof), on the slab over the
    /// cab ceiling, and on the window sills or hard against the glass, where the body lands in the pane and the
    /// character controller can push it out the far side.
    /// <para>
    /// Aimed at the floor too close to a wall (or a railing, or furniture), it lands a little way off instead, where the
    /// body fits, on the same side of the wall. Where there's nowhere to stand within <see cref="nudge"/> (a railing
    /// top, a sill, the roof), the arc shows blocked, like a wall.
    /// </para>
    /// </summary>
    public class StandableTeleportArea : TeleportationArea
    {
        [Header("Somewhere to stand")]
        [Tooltip("Metres either side of the landing point that must also be floor, on at least one side each way " +
                 "(half a footprint): a railing or a sill drops away on both.")]
        public float footprint = 0.18f;
        [Tooltip("How far up or down that floor may be (a stair's rise, uneven ground).")]
        public float stepTolerance = 0.25f;
        [Tooltip("Clear space needed above the landing point, from knee height up.")]
        public float headroom = 1.5f;
        [Tooltip("Radius of the body that needs the headroom. The rig's CharacterController's (with its skin) if " +
                 "that's bigger, so a landing never leaves the body in a wall or a window.")]
        public float bodyRadius = 0.2f;
        [Tooltip("Too close to a wall, it lands up to this many metres away, where the body fits.")]
        public float nudge = 0.4f;
        [Tooltip("What counts as solid, for the footing and the headroom.")]
        public LayerMask solid = ~0;

        static readonly Vector3[] k_Around =
        {
            // in opposite pairs
            Vector3.forward, Vector3.back, Vector3.left, Vector3.right,
            new Vector3(0.7071f, 0f, 0.7071f), new Vector3(-0.7071f, 0f, -0.7071f),
            new Vector3(-0.7071f, 0f, 0.7071f), new Vector3(0.7071f, 0f, -0.7071f),
        };
        const int Rings = 4, Spokes = 16;

        readonly Collider[] _overlaps = new Collider[16];
        readonly RaycastHit[] _hits = new RaycastHit[16];
        // worked out again after a script reload or an Inspector change
        [System.NonSerialized] Transform _rig;
        [System.NonSerialized] float _radius = -1f;
        [System.NonSerialized] Vector3 _lastPoint = new Vector3(float.NaN, 0f, 0f);
        [System.NonSerialized] bool _lastResult;
        [System.NonSerialized] Vector3 _lastStand;

        protected override void Awake()
        {
            base.Awake();
            FindRig();
        }

        void OnValidate()
        {
            _radius = -1f;
            _lastPoint = new Vector3(float.NaN, 0f, 0f);
        }

        void FindRig()
        {
            var origin = FindAnyObjectByType<XROrigin>(FindObjectsInactive.Include);   // off until the game picks VR
            _rig = origin != null ? origin.transform : null;
            var cc = _rig != null ? _rig.GetComponentInChildren<CharacterController>(true) : null;
            _radius = cc != null ? Mathf.Max(bodyRadius, cc.radius + cc.skinWidth) : bodyRadius;
        }

        public override bool IsHoverableBy(IXRHoverInteractor interactor)
            => base.IsHoverableBy(interactor) && Standable(interactor);

        public override bool IsSelectableBy(IXRSelectInteractor interactor)
            => base.IsSelectableBy(interactor) && Standable(interactor);

        protected override bool GenerateTeleportRequest(IXRInteractor interactor, RaycastHit raycastHit,
                                                        ref TeleportRequest teleportRequest)
        {
            if (raycastHit.collider == null || !CanStandAt(raycastHit.point, raycastHit.normal, out var stand)) return false;
            if (!base.GenerateTeleportRequest(interactor, raycastHit, ref teleportRequest)) return false;
            teleportRequest.destinationPosition = stand;
            return true;
        }

        /// <summary>The ray's current hit, if it's on this area, is somewhere to stand (or close to one).</summary>
        bool Standable(object interactor)
        {
            if (interactor is not XRRayInteractor ray || ray == null || !ray.TryGetCurrent3DRaycastHit(out var hit)) return true;
            if (!colliders.Contains(hit.collider)) return true;
            return CanStandAt(hit.point, hit.normal, out _);
        }

        /// <summary>
        /// Whether a teleport aimed at <paramref name="point"/> can land, and where: the point itself, or the nearest
        /// spot within <see cref="nudge"/> where the body fits, on the same floor and the same side of any wall.
        /// </summary>
        public bool CanStandAt(Vector3 point, Vector3 normal, out Vector3 stand)
        {
            if (point != _lastPoint)
            {
                _lastPoint = point;
                _lastResult = Find(point, normal, out _lastStand);
            }
            stand = _lastStand;
            return _lastResult;
        }

        public bool CanStandAt(Vector3 point, Vector3 normal) => CanStandAt(point, normal, out _);

        bool Find(Vector3 point, Vector3 normal, out Vector3 stand)
        {
            stand = point;
            if (_radius < 0f) FindRig();
            if (filterSelectionByHitNormal && Vector3.Angle(Vector3.up, normal) > upNormalToleranceDegrees) return false;
            // not buried: the floor's top, not a surface sealed inside something (the slab over the cab ceiling)
            if (Buried(point)) return false;
            if (Fits(point)) return true;

            for (int ring = 1; ring <= Rings; ring++)
            {
                float r = nudge * ring / Rings;
                for (int s = 0; s < Spokes; s++)
                {
                    float a = (s + (ring % 2) * 0.5f) * Mathf.PI * 2f / Spokes;
                    var c = point + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    if (!FloorUnder(c, point.y, out var floor)) continue;
                    if (!Reachable(point, floor) || Buried(floor) || !Fits(floor)) continue;
                    stand = floor;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Floor under the whole footprint and room for the body above.</summary>
        bool Fits(Vector3 point)
        {
            // footing: a narrow top (a railing, a beam, a sill) drops away on both sides of it within half a
            // footprint; the edge of a floor, or a spot next to a missing plank, only on one
            for (int i = 0; i < k_Around.Length; i += 2)
                if (!Floor(point, k_Around[i]) && !Floor(point, k_Around[i + 1])) return false;

            // headroom: from knee height to the top of a body, nothing solid but the player themselves; as wide as the
            // body, so it stays clear of the walls and the window glass
            var bottom = point + Vector3.up * (0.45f + _radius);
            var top = point + Vector3.up * Mathf.Max(0.45f + _radius, headroom - _radius);
            return !Blocked(Physics.OverlapCapsuleNonAlloc(bottom, top, _radius, _overlaps, solid, QueryTriggerInteraction.Ignore));
        }

        bool Floor(Vector3 point, Vector3 dir)
        {
            var from = point + dir * footprint + Vector3.up * (stepTolerance + 0.05f);
            return Physics.Raycast(from, Vector3.down, out _, stepTolerance * 2f + 0.05f, solid, QueryTriggerInteraction.Ignore);
        }

        /// <summary>This area's level floor under <paramref name="at"/>, within a step of <paramref name="y"/>.</summary>
        bool FloorUnder(Vector3 at, float y, out Vector3 floor)
        {
            floor = at;
            var from = new Vector3(at.x, y + stepTolerance + 0.05f, at.z);
            int n = Physics.RaycastNonAlloc(from, Vector3.down, _hits, stepTolerance * 2f + 0.05f, solid, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                var h = _hits[i];
                if (h.distance >= best || IsRig(h.collider)) continue;
                best = h.distance;
                found = colliders.Contains(h.collider) &&
                        (!filterSelectionByHitNormal || Vector3.Angle(Vector3.up, h.normal) <= upNormalToleranceDegrees);
                floor = h.point;
            }
            return found;
        }

        /// <summary>Nothing solid between the two, at knee and chest height: the nudge never crosses a wall or the glass.</summary>
        bool Reachable(Vector3 from, Vector3 to)
        {
            foreach (var h in new[] { 0.5f, 1.2f })
            {
                var a = from + Vector3.up * h;
                var b = to + Vector3.up * h;
                var d = b - a;
                int n = Physics.RaycastNonAlloc(a, d.normalized, _hits, d.magnitude, solid, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                    if (!IsRig(_hits[i].collider)) return false;
            }
            return true;
        }

        bool Buried(Vector3 point)
            => Blocked(Physics.OverlapSphereNonAlloc(point + Vector3.up * 0.15f, 0.1f, _overlaps, solid, QueryTriggerInteraction.Ignore));

        bool Blocked(int overlaps)
        {
            for (int i = 0; i < overlaps; i++)
                if (!IsRig(_overlaps[i])) return true;
            return false;
        }

        bool IsRig(Collider c) => _rig != null && c.transform.IsChildOf(_rig);
    }
}
