using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

namespace LookoutTower
{
    /// <summary>
    /// Stops a VR player from walking (in real life) through walls, railings and furniture, or off the catwalk.
    /// The rig's CharacterController only collides when the thumbstick or teleport moves it, so without this the
    /// player's own feet carry the camera anywhere.
    /// <para>
    /// It keeps a "body" point on the floor that follows the head. The head may lean up to <see cref="leanReach"/>
    /// from the body (towards a map, a window); past that the body steps after it, but only where a capsule fits and
    /// there is floor to stand on. Over something below the head that stops the feet (the catwalk railing, an open
    /// window's sill) it may lean out to <see cref="overReach"/>, far enough to look down the tower. When the head
    /// pushes further than that, or the head itself hits a wall, the whole rig slides back instead, so the world never
    /// lets the player through.
    /// </para>
    /// The body is also what the locomotion system uses (<see cref="IXRBodyPositionEvaluator"/>): snap turns pivot on
    /// it, teleports land it, and the CharacterController stands on it.
    /// Held and grabbable items, triggers and loose physics props never block.
    /// </summary>
    [RequireComponent(typeof(XROrigin))]
    [DefaultExecutionOrder(100)]
    public class VrBodyGuard : MonoBehaviour, IXRBodyPositionEvaluator
    {
        [Tooltip("How far the head may lean away from where the body stands, in metres.")]
        public float leanReach = 0.45f;
        [Tooltip("How far the head may lean out over something below it that stops the feet (the catwalk railing, an " +
                 "open window's sill, the trapdoor hole): far enough to look down the outside of the tower.")]
        public float overReach = 0.8f;
        [Tooltip("How fast the body creeps back under the head while the player stands still, in metres per second.")]
        public float recenterSpeed = 0.6f;
        [Tooltip("Radius of the body capsule, in metres.")]
        public float bodyRadius = 0.18f;
        [Tooltip("Height of the body capsule's top above the feet. Above the railings (1.15 m) so they block.")]
        public float bodyHeight = 1.4f;
        [Tooltip("Radius of the head, in metres.")]
        public float headRadius = 0.12f;
        [Tooltip("Highest step the body walks up without the thumbstick, in metres.")]
        public float stepUp = 0.3f;
        [Tooltip("Furthest drop the body walks down; any deeper and it stays put (the catwalk edge, the trapdoor).")]
        public float maxDrop = 0.45f;
        [Tooltip("A head jump bigger than this in one frame is a recenter, not walking: the body just follows.")]
        public float recenterJump = 1f;
        [Tooltip("What blocks the player.")]
        public LayerMask blocking = ~(1 << 2);   // everything but Ignore Raycast

        const float Skin = 0.02f;

        XROrigin _origin;
        CharacterController _cc;
        Transform _space;           // XROrigin.Origin: body positions are kept local to it, so locomotion carries them
        Vector3 _body;              // feet, local to _space, y = 0
        Vector3 _lastHead;          // head, local to _space
        bool _started;
        readonly RaycastHit[] _hits = new RaycastHit[32];
        readonly Dictionary<Collider, bool> _blocks = new Dictionary<Collider, bool>();

        void Awake()
        {
            _origin = GetComponent<XROrigin>();
            _cc = GetComponent<CharacterController>();
        }

        void Start()
        {
            // The XR Body Transformer asks this where the body is, for turning, teleporting and the CharacterController.
            var transformer = GetComponentInChildren<XRBodyTransformer>(true);
            if (transformer != null) transformer.bodyPositionEvaluator = this;
        }

        void OnEnable() => _started = false;

        /// <summary>Put the body straight under the head (no sweep), e.g. after a scripted jump.</summary>
        public void SnapBodyToHead() => _started = false;

        public Vector3 GetBodyGroundLocalPosition(XROrigin xrOrigin)
        {
            if (!_started || xrOrigin != _origin) return Flat(xrOrigin.CameraInOriginSpacePos);
            return _body;
        }

        void LateUpdate()
        {
            if (_origin == null || _origin.Camera == null || _origin.Origin == null) return;
            _space = _origin.Origin.transform;
            Vector3 headLocal = _space.InverseTransformPoint(_origin.Camera.transform.position);

            if (!_started || (headLocal - _lastHead).magnitude > recenterJump)
            {
                _body = Flat(headLocal);
                _lastHead = headLocal;
                _started = true;
                return;
            }

            BlockHead(headLocal);
            FollowHead(headLocal);
            _lastHead = headLocal;
        }

        /// <summary>The head may not move into a wall: slide the rig back by however far it got in.</summary>
        void BlockHead(Vector3 headLocal)
        {
            Vector3 head = _space.TransformPoint(headLocal);
            Vector3 from = _space.TransformPoint(_lastHead);
            from.y = head.y;
            Vector3 move = head - from;
            move.y = 0f;
            float length = move.magnitude;
            if (length < 1e-4f) return;
            Vector3 dir = move / length;
            // Back towards the body is always open: that's the way it came. (Blocking it, with the head out over the
            // railing and below its top, would shove the whole rig out past the railing.)
            Vector3 feet = _space.TransformPoint(_body);
            if (Vector3.Dot(dir, Vector3.ProjectOnPlane(from - feet, _space.up)) < 0f) return;
            int n = Physics.SphereCastNonAlloc(from, headRadius, dir, _hits, length + Skin, blocking, QueryTriggerInteraction.Ignore);
            if (!Nearest(n, out var hit, from, dir)) return;
            float allowed = Mathf.Max(0f, hit.distance - Skin);
            if (allowed < length) Shift(-dir * (length - allowed));
        }

        /// <summary>The body steps after the head where it fits; the head may not lean further than leanReach.</summary>
        void FollowHead(Vector3 headLocal)
        {
            Vector3 up = _space.up;
            Vector3 feet = _space.TransformPoint(_body);
            Vector3 head = _space.TransformPoint(headLocal);
            Vector3 toHead = Vector3.ProjectOnPlane(head - feet, up);
            float dist = toHead.magnitude;
            if (dist < 1e-4f) return;
            Vector3 dir = toHead / dist;

            float step = Mathf.Min(dist, Mathf.Max(0f, dist - leanReach) + recenterSpeed * Time.deltaTime);
            if (step > 1e-4f)
            {
                float radius = BodyRadius;
                Vector3 bottom = feet + up * (stepUp + radius);
                Vector3 top = feet + up * Mathf.Max(stepUp + radius, bodyHeight - radius);
                int n = Physics.CapsuleCastNonAlloc(bottom, top, radius, dir, _hits, step + Skin, blocking, QueryTriggerInteraction.Ignore);
                if (Nearest(n, out var wall)) step = Mathf.Min(step, Mathf.Max(0f, wall.distance - Skin));

                Vector3 next = feet + dir * step;
                if (step > 1e-4f && Ground(next, out float rise))
                {
                    _body = Flat(_space.InverseTransformPoint(next));
                    // Walked up a step or down one: lift or lower the whole rig so the feet stay on the floor.
                    if (Mathf.Abs(rise) > 0.01f) Shift(up * rise);
                    feet = _space.TransformPoint(_body);
                }
            }

            // However far the body got, the head may lean only leanReach from it; overReach when what stops the feet is
            // below the head (leaning over the railing to look down the tower).
            toHead = Vector3.ProjectOnPlane(_space.TransformPoint(headLocal) - feet, up);
            dist = toHead.magnitude;
            float reach = dist > leanReach && LeaningOver(feet, _space.TransformPoint(headLocal)) ? overReach : leanReach;
            if (dist > reach) Shift(-toHead / dist * (dist - reach));
        }

        /// <summary>
        /// Whether the head got where it is over the top of whatever stops the feet: clear across from above the body
        /// (at head height, or the top of the body capsule if the head is lower) and clear down to the head. So once out
        /// over the railing the head may drop below its top rail to look back under the deck, but never through it.
        /// </summary>
        bool LeaningOver(Vector3 feet, Vector3 head)
        {
            Vector3 up = _space.up;
            float over = Mathf.Max(Vector3.Dot(head - feet, up), bodyHeight);
            Vector3 a = feet + up * over;
            Vector3 b = head + up * (over - Vector3.Dot(head - feet, up));
            return Clear(a, b) && Clear(b, head);
        }

        bool Clear(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 1e-4f) return true;
            int n = Physics.SphereCastNonAlloc(from, headRadius * 0.5f, d / length, _hits, length, blocking, QueryTriggerInteraction.Ignore);
            return !Nearest(n, out _);
        }

        /// <summary>
        /// The body never gets closer to a wall than the rig's CharacterController will sit (its radius and skin).
        /// Closer, and the controller's next move (gravity, every frame) pushes the whole rig back off the wall: the
        /// body steps up again, gets pushed again, and the player is rubber-banded away from the railing.
        /// </summary>
        float BodyRadius => _cc != null ? Mathf.Max(bodyRadius, _cc.radius + _cc.skinWidth) : bodyRadius;

        /// <summary>Whether there is floor under <paramref name="feet"/> within a step up or a small drop.</summary>
        bool Ground(Vector3 feet, out float rise)
        {
            rise = 0f;
            Vector3 up = _space.up;
            float radius = bodyRadius;   // wide enough to step over the missing plank's gap, not through the trapdoor
            Vector3 from = feet + up * (stepUp + radius);
            int n = Physics.SphereCastNonAlloc(from, radius, -up, _hits, stepUp + maxDrop, blocking, QueryTriggerInteraction.Ignore);
            if (!Nearest(n, out var floor)) return false;
            rise = stepUp - floor.distance;
            return true;
        }

        /// <summary>The nearest hit that blocks the player, ignoring ones the cast started inside.</summary>
        bool Nearest(int count, out RaycastHit nearest) => Nearest(count, out nearest, Vector3.zero, Vector3.zero);

        /// <summary>As above, for the head's sphere cast from <paramref name="from"/> along <paramref name="dir"/>: a hit
        /// well below the sphere's centre is the top of something the head is passing over (the railing), not a wall.
        /// </summary>
        bool Nearest(int count, out RaycastHit nearest, Vector3 from, Vector3 dir)
        {
            nearest = default;
            float best = float.MaxValue;
            bool head = dir != Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                var h = _hits[i];
                if (h.distance <= 0f || h.distance >= best || !Blocks(h.collider)) continue;
                if (head && Vector3.Dot(from + dir * h.distance - h.point, _space.up) > headRadius * 0.5f) continue;
                best = h.distance;
                nearest = h;
            }
            return best < float.MaxValue;
        }

        bool Blocks(Collider c)
        {
            if (_blocks.TryGetValue(c, out bool blocks)) return blocks;
            var body = c.attachedRigidbody;
            blocks = !c.transform.IsChildOf(transform)                          // the rig itself
                     && c.GetComponentInParent<XRBaseInteractable>() == null    // anything you can pick up or poke
                     && (body == null || body.isKinematic);                     // loose props get knocked, not walked into
            _blocks[c] = blocks;
            return blocks;
        }

        void Shift(Vector3 by) => _space.position += by;

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
