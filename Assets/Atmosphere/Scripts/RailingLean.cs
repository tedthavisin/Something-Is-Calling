using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// On the desktop, looking down while you stand at the catwalk railing leans you out over it, the way you would
    /// in VR, so you can see the ground below the tower past the rails and the deck. Back away from the railing or
    /// look up and you straighten up again. Goes on the desktop player, next to its <see cref="DesktopExplorer"/>.
    /// </summary>
    [DefaultExecutionOrder(-50)]      // before anything that reads where the camera is this frame (eyeshine, binoculars)
    [RequireComponent(typeof(DesktopExplorer))]
    public class RailingLean : MonoBehaviour
    {
        [Tooltip("Furthest your head goes out over the railing (metres).")]
        public float maxLean = 0.55f;
        [Tooltip("How far it rises at full lean, to clear the top rail (metres).")]
        public float rise = 0.08f;
        [Tooltip("Looking further down than this (degrees) starts the lean...")]
        public float startAt = 25f;
        [Tooltip("...and it's full by here.")]
        public float fullAt = 60f;
        [Tooltip("The railing has to be this close in front of your body (metres).")]
        public float reach = 0.6f;
        [Tooltip("Seconds to lean out or straighten up, roughly.")]
        public float smoothing = 0.15f;

        /// <summary>How far you're leaning, 0 (upright) to 1 (as far out as you go).</summary>
        public float Lean { get; private set; }

        DesktopExplorer _ex;
        CharacterController _cc;
        float _vel;
        readonly RaycastHit[] _hits = new RaycastHit[8];

        void Awake()
        {
            _ex = GetComponent<DesktopExplorer>();
            _cc = GetComponent<CharacterController>();
        }

        void LateUpdate()
        {
            var cam = _ex.cam;
            if (cam == null) return;
            float pitch = cam.transform.localEulerAngles.x;
            if (pitch > 180f) pitch -= 360f;
            float want = AtRailing() ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(startAt, fullAt, pitch)) : 0f;
            Lean = Mathf.SmoothDamp(Lean, want, ref _vel, smoothing);
            // DesktopExplorer puts the camera back in place every frame, so this never adds up
            if (Lean > 0.001f) cam.transform.localPosition += new Vector3(0f, rise * Lean, maxLean * Lean);
        }

        /// <summary>The catwalk railing is right in front of you, at waist height.</summary>
        bool AtRailing()
        {
            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) return false;
            fwd.Normalize();
            Vector3 waist = transform.position + Vector3.up * 0.9f;
            float range = (_cc != null ? _cc.radius : 0.3f) + reach;
            int n = Physics.RaycastNonAlloc(waist, fwd, _hits, range, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = _hits[i].collider;
                if (c == _cc || c.transform.IsChildOf(transform) || c.GetComponentInParent<HingedOpenable>() != null) continue;
                // the railing is the one solid thing the eye sees through (Sight): outside the cab, below the top rail
                if (Sight.SeeThrough(_hits[i])) return true;
            }
            return false;
        }
    }
}
