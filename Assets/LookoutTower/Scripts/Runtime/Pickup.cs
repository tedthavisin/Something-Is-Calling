using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LookoutTower
{
    /// <summary>
    /// Something the player can pick up, carry, and drop anywhere. It's a physics object, so it falls and lands
    /// wherever it's dropped.
    /// Desktop: E picks it up (it's carried in front of the camera), F uses it, G drops it.
    /// VR: put an <see cref="XRGrabInteractable"/> on it too. Grip holds it, the trigger uses it, and letting go drops
    /// or throws it.
    /// <code>
    /// pickup.onUse.AddListener(() => Debug.Log("used"));      // F on the desktop, the trigger in VR
    /// pickup.onPickedUp.AddListener(() => insanity.Calm(5));   // either kind of player
    /// </code>
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Pickup : MonoBehaviour, IInteractable
    {
        [Tooltip("Shown in prompts: \"Pick up {displayName}\".")]
        public string displayName = "item";
        [Tooltip("Hint for what using it does (F on the desktop), e.g. \"Flashlight on/off\". Empty if it does nothing.")]
        public string useHint = "";
        [Tooltip("Where it's carried, relative to the desktop camera.")]
        public Vector3 holdPosition = new Vector3(0.18f, -0.2f, 0.3f);
        public Vector3 holdEuler;

        public UnityEvent onPickedUp = new UnityEvent();
        public UnityEvent onDropped = new UnityEvent();
        public UnityEvent onUse = new UnityEvent();

        /// <summary>In a hand: carried by the desktop player or held by a VR controller (not sitting in a socket).</summary>
        public bool IsHeld { get; private set; }

        public string Prompt => IsHeld ? "" : $"Pick up {displayName}";

        Rigidbody _rb;
        Collider[] _colliders;
        XRGrabInteractable _grab;
        Transform _homeParent;
        RigidbodyInterpolation _interpolation;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _interpolation = _rb.interpolation;
            _colliders = GetComponentsInChildren<Collider>();
            _grab = GetComponent<XRGrabInteractable>();
            if (_grab != null)
            {
                _grab.selectEntered.AddListener(OnSelectEntered);
                _grab.selectExited.AddListener(OnSelectExited);
                _grab.activated.AddListener(_ => Use());
            }
        }

        /// <summary>E on the desktop. In VR the desktop player is off, so this does nothing there.</summary>
        public void Interact()
        {
            var player = FindAnyObjectByType<DesktopExplorer>();
            if (player != null) player.Hold(this);
        }

        public void Use() => onUse.Invoke();

        /// <summary>Carry it in front of <paramref name="holder"/> (the desktop camera).</summary>
        public void AttachTo(Transform holder)
        {
            ReleaseFromInteractors();      // e.g. take it out of a charger's socket
            if (!_rb.isKinematic)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }
            _rb.isKinematic = true;
            // interpolation would keep drawing it where the body last was (metres behind after a teleport)
            if (_rb.interpolation != RigidbodyInterpolation.None) _interpolation = _rb.interpolation;
            _rb.interpolation = RigidbodyInterpolation.None;
            // no colliders while carried: they'd block the player's own capsule and catch on doorways
            foreach (var c in _colliders) c.enabled = false;
            _homeParent = transform.parent;
            transform.SetParent(holder, false);
            transform.localPosition = holdPosition;
            transform.localRotation = Quaternion.Euler(holdEuler);
            SetHeld(true);
        }

        /// <summary>Let go of it at a pose, moving at <paramref name="velocity"/>.</summary>
        public void Detach(Vector3 position, Quaternion rotation, Vector3 velocity)
        {
            transform.SetParent(_homeParent, true);
            transform.SetPositionAndRotation(position, rotation);
            foreach (var c in _colliders) c.enabled = true;
            _rb.isKinematic = false;
            _rb.interpolation = _interpolation;
            _rb.linearVelocity = velocity;
            SetHeld(false);
        }

        void ReleaseFromInteractors()
        {
            if (_grab == null || !_grab.isSelected || _grab.interactionManager == null) return;
            for (int i = _grab.interactorsSelecting.Count - 1; i >= 0; i--)
                _grab.interactionManager.SelectExit(_grab.interactorsSelecting[i], _grab);
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (!(args.interactorObject is XRSocketInteractor)) SetHeld(true);
        }

        void OnSelectExited(SelectExitEventArgs args)
        {
            if (!(args.interactorObject is XRSocketInteractor)) SetHeld(false);
        }

        void SetHeld(bool held)
        {
            if (IsHeld == held) return;
            IsHeld = held;
            if (held) onPickedUp.Invoke(); else onDropped.Invoke();
        }
    }
}
