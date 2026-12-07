using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace SomethingIsCalling
{
    /// <summary>
    /// The rubber mallet for knocking ice off the generator. It lives on a <see cref="MalletHook"/> by the trapdoor ("the hammer", on the radio).
    /// Desktop: carried in front of the camera; <b>E</b> on the generator swings it, <b>G</b> hangs it back up. VR:
    /// grabbed and hit against the generator: each time the head touches the iced generator, a layer of ice comes off. Let go of anywhere but the hook, it falls and returns to the hook a few
    /// seconds later (or at once if it drops off the catwalk). It's held upright by its handle, and hangs head-up in its
    /// holster on the tool belt (<see cref="ToolBelt"/>), where it stays.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class IceMallet : HeldItem
    {
        public MalletHook hook;
        [Tooltip("The middle of the rubber head.")]
        public Transform head;

        [Header("Hitting the ice")]
        [Tooltip("Layers of ice (of the generator's 8) one hit knocks off.")]
        [Min(1)] public int iceLayersPerHit = 1;
        [Tooltip("VR: the head must come away from the generator before the next hit counts, and hits are at least this far apart.")]
        public float hitCooldown = 0.25f;
        public float returnAfterSeconds = 5f;
        [Tooltip("Let go this close to the hook, it hangs itself back up.")]
        public float hangDistance = 0.18f;

        [Header("Desktop swing")]
        public float swingSeconds = 0.38f;
        public Vector3 swingRaise = new Vector3(-55f, 0f, 0f);
        public Vector3 swingStrike = new Vector3(50f, 0f, 0f);

        public bool OnHook { get; private set; } = true;

        Rigidbody _body;
        bool _dropPending, _wasDesktop;
        float _releasedAt, _nextHit, _swingT = -1f;
        Generator _swingAt;
        bool _swingLanded;
        Vector3 _baseHold;
        bool _touching;
        RadioHaptics _haptics;

        protected override void Awake()
        {
            base.Awake();
            _body = GetComponent<Rigidbody>();
            _baseHold = holdRotation;
            _haptics = FindAnyObjectByType<RadioHaptics>();
        }

        void Start() => ReturnToHook(false);

        public override string DesktopHint => "[E] Knock off ice at the generator    [G] Put the mallet down";

        protected override void OnTaken()
        {
            OnHook = false;
            _wasDesktop = HeldOnDesktop;
            _body.isKinematic = true;
            _dropPending = false;
            _swingT = -1f;
            holdRotation = _baseHold;
            if (hook != null && !InHolster) hook.PlayTake();   // not when it's slipped into the belt
        }

        protected override void OnReleased()
        {
            _swingT = -1f;
            holdRotation = _baseHold;
            bool nearHook = hook != null && hook.rest != null
                            && Vector3.Distance(transform.position, hook.rest.position) < hangDistance;
            if (_wasDesktop || nearHook) { ReturnToHook(true); return; }
            // the grab system may still be restoring the body's state this frame, so let it fall from the next one
            _dropPending = true;
            _releasedAt = Time.time;
        }

        protected override void WhileFree()
        {
            if (OnHook) return;
            if (_dropPending)
            {
                _dropPending = false;
                _body.isKinematic = false;
                _body.useGravity = true;
            }
            bool fellOff = hook != null && transform.position.y < hook.transform.position.y - 2.5f;
            if (fellOff || Time.time - _releasedAt > returnAfterSeconds) ReturnToHook(true);
        }

        public void ReturnToHook(bool sound)
        {
            OnHook = true;
            _dropPending = false;
            _body.isKinematic = true;
            if (hook != null && hook.rest != null)
                transform.SetPositionAndRotation(hook.rest.position, hook.rest.rotation);
            if (sound && hook != null) hook.PlayHang();
        }

        /// <summary>Desktop: swing at the generator; the blow lands part-way through.</summary>
        public void Swing(Generator generator)
        {
            if (!HeldOnDesktop || _swingT >= 0f) return;
            _swingAt = generator;
            _swingT = 0f;
            _swingLanded = false;
        }

        readonly Collider[] _overlap = new Collider[16];

        /// <summary>One hit on the generator: knocks off <see cref="iceLayersPerHit"/> layers. False if there was no ice.</summary>
        public bool Hit(Generator generator)
        {
            bool any = false;
            for (int i = 0; i < iceLayersPerHit; i++) any |= generator.Knock();
            return any;
        }

        // VR: each time the head comes into contact with the generator's ice, that's a hit
        void FixedUpdate()
        {
            if (head == null) return;
            GeneratorIce touched = null;
            if (HeldInHand)
            {
                int n = Physics.OverlapSphereNonAlloc(head.position, 0.045f, _overlap, ~0, QueryTriggerInteraction.Collide);
                for (int i = 0; i < n && touched == null; i++) touched = _overlap[i].GetComponent<GeneratorIce>();
            }
            bool touching = touched != null && touched.generator != null;
            if (touching && !_touching && Time.time >= _nextHit)
            {
                _nextHit = Time.time + hitCooldown;
                if (Hit(touched.generator) && _haptics != null) _haptics.Pulse();
            }
            _touching = touching;
        }

        protected override void LateUpdate()
        {
            if (_swingT >= 0f)
            {
                _swingT += Time.deltaTime / swingSeconds;
                float t = Mathf.Clamp01(_swingT);
                // up and back, then down hard, then settle
                Vector3 r = t < 0.45f ? Vector3.Lerp(Vector3.zero, swingRaise, Mathf.SmoothStep(0f, 1f, t / 0.45f))
                    : t < 0.6f ? Vector3.Lerp(swingRaise, swingStrike, (t - 0.45f) / 0.15f)
                    : Vector3.Lerp(swingStrike, Vector3.zero, Mathf.SmoothStep(0f, 1f, (t - 0.6f) / 0.4f));
                holdRotation = _baseHold + r;
                if (!_swingLanded && t >= 0.6f)
                {
                    _swingLanded = true;
                    if (_swingAt != null) Hit(_swingAt);
                }
                if (_swingT >= 1f) { _swingT = -1f; holdRotation = _baseHold; }
            }
            base.LateUpdate();
#if ENABLE_INPUT_SYSTEM
            if (DesktopKeys && Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame) ReleaseDesktop();
#endif
        }
    }
}
