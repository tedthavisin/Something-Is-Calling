using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The generator's recoil starter: a T-handle on a cord. Desktop: <see cref="PullOnce"/> plays a pull (the
    /// generator calls it on <b>E</b>). VR: grab the handle and yank it at least <see cref="pullDistance"/> out; it counts
    /// once per grab and springs back when let go.
    /// </summary>
    public class StarterCord : HeldItem
    {
        public Generator generator;
        [Tooltip("Where the cord leaves the starter housing; its forward points out of the housing.")]
        public Transform anchor;
        public LineRenderer cord;
        public float pullDistance = 0.35f;
        public float maxLength = 0.7f;
        public float pullSeconds = 0.5f;

        Vector3 _restPos;
        Quaternion _restRot;
        bool _pulledThisGrab;
        float _anim = -1f;
        bool _animCounted;

        protected override bool FillsHands => false;

        protected override void Awake()
        {
            base.Awake();
            _restPos = transform.localPosition;
            _restRot = transform.localRotation;
        }

        /// <summary>Desktop: one pull, animated; the generator hears it at full stretch.</summary>
        public void PullOnce()
        {
            if (_anim >= 0f || HeldInHand) return;
            _anim = 0f;
            _animCounted = false;
        }

        protected override void OnTaken() => _pulledThisGrab = false;

        protected override void OnReleased() { }

        protected override void WhileFree()
        {
            if (_anim >= 0f)
            {
                _anim += Time.deltaTime / pullSeconds;
                float t = Mathf.Clamp01(_anim);
                // out fast, back slower
                float k = t < 0.35f ? Mathf.SmoothStep(0f, 1f, t / 0.35f) : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.35f) / 0.65f);
                transform.localPosition = _restPos + LocalOut * (pullDistance + 0.08f) * k;
                transform.localRotation = _restRot;
                if (!_animCounted && t >= 0.35f)
                {
                    _animCounted = true;
                    if (generator != null) generator.Pull();
                }
                if (_anim >= 1f) _anim = -1f;
                return;
            }
            // spring back to the housing
            transform.localPosition = Vector3.Lerp(transform.localPosition, _restPos, 1f - Mathf.Exp(-Time.deltaTime * 18f));
            transform.localRotation = Quaternion.Slerp(transform.localRotation, _restRot, 1f - Mathf.Exp(-Time.deltaTime * 18f));
        }

        // out of the housing, in the handle's parent space
        Vector3 LocalOut
        {
            get
            {
                if (anchor == null || transform.parent == null) return Vector3.back;
                return transform.parent.InverseTransformDirection(anchor.forward).normalized;
            }
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (HeldInHand && anchor != null)
            {
                // the grab doesn't move the handle: it follows the hand, as far as the cord reaches
                var hand = Hand;
                if (hand != null) transform.SetPositionAndRotation(hand.position, transform.parent != null ? transform.parent.rotation * _restRot : _restRot);
                Vector3 d = transform.position - anchor.position;
                if (d.magnitude > maxLength) transform.position = anchor.position + d.normalized * maxLength;
                if (!_pulledThisGrab && d.magnitude >= pullDistance)
                {
                    _pulledThisGrab = true;
                    if (generator != null) generator.Pull();
                }
            }
            if (cord != null && anchor != null)
                CordLine.Draw(cord, anchor.position, transform.position, anchor.forward * 0.02f,
                    Mathf.Min(0.06f, Vector3.Distance(anchor.position, transform.position) * 0.15f));
        }
    }
}
