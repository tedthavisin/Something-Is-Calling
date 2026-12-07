using LookoutTower;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace SomethingIsCalling
{
    /// <summary>
    /// Something the player carries: in front of the camera on the desktop, in a hand in VR (call
    /// <see cref="GrabStarted"/> and <see cref="GrabEnded"/> from the grab events). Subclasses say what taking it and
    /// letting go mean.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public abstract class HeldItem : MonoBehaviour, IDesktopHint
    {
        [Header("Desktop hold, relative to the camera")]
        public Vector3 holdPosition = new Vector3(0.17f, -0.13f, 0.36f);
        public Vector3 holdRotation = new Vector3(0f, 18f, 0f);

        Camera _holder;
        int _grabs;
        Collider[] _colliders;
        XRGrabInteractable _grab;

        /// <summary>
        /// Desktop: the one thing the player is carrying (a log or the mallet). The radio microphone doesn't count: it
        /// stays on its cord and can be picked up with something else in hand.
        /// </summary>
        public static HeldItem DesktopHeld { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCarried() => DesktopHeld = null;

        /// <summary>Desktop: the keys line at the bottom of the screen while it's carried (and F/G act on it).</summary>
        public virtual string DesktopHint => "[G] Put it down";

        /// <summary>Desktop: F and G act on this (it's the last thing picked up).</summary>
        protected bool DesktopKeys => HeldOnDesktop && DesktopHands.KeysAct(this);

        /// <summary>False for things that don't fill the player's hands on the desktop.</summary>
        protected virtual bool FillsHands => true;

        public bool IsHeld => _grabs > 0 || _holder != null;
        public bool HeldOnDesktop => _holder != null;
        /// <summary>In a VR hand (not hanging in a holster on the tool belt).</summary>
        public bool HeldInHand => _grabs > 0 && !InHolster;
        /// <summary>VR: hanging in a socket (a holster on the tool belt) rather than held.</summary>
        public bool InHolster => _grab != null && _grab.isSelected && _grab.firstInteractorSelecting is XRSocketInteractor;

        /// <summary>True when playing in VR, where things are picked up by grabbing rather than with E.</summary>
        protected static bool InVr => PlayerModeSwitch.VrActive;

        /// <summary>
        /// A point it can't be carried further than <see cref="LeashLength"/> from (the microphone's cord). Past it, the
        /// desktop player puts it back and a VR hand lets go.
        /// </summary>
        protected virtual Transform Leash => null;
        protected virtual float LeashLength => float.PositiveInfinity;

        /// <summary>Picked up, on the desktop or in a hand.</summary>
        protected abstract void OnTaken();
        /// <summary>Let go of: put back on the desktop or released by the last hand.</summary>
        protected abstract void OnReleased();
        /// <summary>Called every frame while nobody holds it.</summary>
        protected virtual void WhileFree() { }

        protected virtual void Awake()
        {
            _colliders = GetComponentsInChildren<Collider>(true);
            _grab = GetComponent<XRGrabInteractable>();
        }

        /// <summary>
        /// VR: the attach point of the hand holding it, or null. For items whose grab doesn't move them (they follow the
        /// hand themselves, within limits).
        /// </summary>
        protected Transform Hand => _grab != null && _grab.isSelected
            ? _grab.firstInteractorSelecting.GetAttachTransform(_grab) : null;

        /// <summary>Desktop: put it in front of the camera.</summary>
        public void HoldOnDesktop()
        {
            if (IsHeld) return;
            if (FillsHands && DesktopHeld != null && DesktopHeld != this) return;   // hands full
            _holder = Camera.main;
            if (_holder == null) return;
            if (FillsHands)
            {
                DesktopHeld = this;
                DesktopHands.Took(this);
            }
            SetColliders(false);      // don't block the interaction ray while carried
            FollowCamera();
            OnTaken();
        }

        /// <summary>Desktop: stop carrying it.</summary>
        public void ReleaseDesktop()
        {
            if (_holder == null) return;
            _holder = null;
            if (DesktopHeld == this) DesktopHeld = null;
            DesktopHands.LetGo(this);
            SetColliders(true);
            OnReleased();
        }

        public void GrabStarted()
        {
            if (++_grabs > 1) return;       // a second hand taking hold changes nothing
            if (_holder != null)
            {
                _holder = null;
                if (DesktopHeld == this) DesktopHeld = null;
                DesktopHands.LetGo(this);
                SetColliders(true);
            }
            OnTaken();
        }

        public void GrabEnded()
        {
            if (_grabs == 0 || --_grabs > 0) return;
            OnReleased();
        }

        protected virtual void LateUpdate()
        {
            if (_holder != null)
            {
                var leash = Leash;
                if (!_holder.isActiveAndEnabled
                    || leash != null && Vector3.Distance(_holder.transform.position, leash.position) > LeashLength)
                    ReleaseDesktop();
                else FollowCamera();
            }
            else if (_grabs == 0) WhileFree();
            else if (PastLeash()) LetGoInVr();
        }

        protected virtual void OnDisable()
        {
            _grabs = 0;
            _holder = null;
            if (DesktopHeld == this) DesktopHeld = null;
            DesktopHands.LetGo(this);
        }

        /// <summary>VR: whether a hand has pulled it further than the leash allows.</summary>
        bool PastLeash()
        {
            var leash = Leash;
            return leash != null && Vector3.Distance(transform.position, leash.position) > LeashLength;
        }

        /// <summary>VR: makes every hand holding it let go (their grabs end, so <see cref="OnReleased"/> runs).</summary>
        void LetGoInVr()
        {
            if (_grab == null || !_grab.isSelected || _grab.interactionManager == null) return;
            _grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)_grab);
        }

        void FollowCamera()
        {
            var cam = _holder.transform;
            transform.SetPositionAndRotation(cam.TransformPoint(holdPosition), cam.rotation * Quaternion.Euler(holdRotation));
        }

        void SetColliders(bool on)
        {
            if (_colliders == null) return;
            foreach (var c in _colliders) if (c != null) c.enabled = on;
        }
    }
}
