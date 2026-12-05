using LookoutTower;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace SomethingIsCalling
{
    /// <summary>
    /// Something the player carries: in front of the camera on the desktop, in a hand in VR (call
    /// <see cref="GrabStarted"/> and <see cref="GrabEnded"/> from the grab events). Subclasses say what taking it and
    /// letting go mean.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public abstract class HeldItem : MonoBehaviour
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

        /// <summary>False for things that don't fill the player's hands on the desktop.</summary>
        protected virtual bool FillsHands => true;

        public bool IsHeld => _grabs > 0 || _holder != null;
        public bool HeldOnDesktop => _holder != null;
        public bool HeldInHand => _grabs > 0;

        /// <summary>True when playing in VR, where things are picked up by grabbing rather than with E.</summary>
        protected static bool InVr => PlayerModeSwitch.VrActive;

        /// <summary>Desktop only: a point the player can't carry it further than <see cref="LeashLength"/> from.</summary>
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
            if (FillsHands) DesktopHeld = this;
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
        }

        protected virtual void OnDisable()
        {
            _grabs = 0;
            _holder = null;
            if (DesktopHeld == this) DesktopHeld = null;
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
