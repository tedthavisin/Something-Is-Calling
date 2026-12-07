using LookoutTower;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace SomethingIsCalling
{
    /// <summary>
    /// Puts a loose item back where it lives when it ends up somewhere the player can't get to: thrown off the tower,
    /// dropped through the trapdoor, or let go of out past the railing. It waits until nobody holds it (a VR hand, a
    /// socket or holster, or the desktop player's hand), then gives it a moment to settle before it goes back. Carried
    /// down the tower, it stays in the hand.
    /// </summary>
    public class ReturnIfLost : MonoBehaviour
    {
        [Tooltip("Where it goes back to. Empty: where it was when the night started.")]
        public Transform home;
        [Tooltip("Slots it into this socket after putting it back (the flashlight's charger).")]
        public XRSocketInteractor socket;
        [Tooltip("The area it may lie in, in world space: the cab and the catwalk.")]
        public Bounds reachable = new Bounds(new Vector3(0f, 31.5f, 0f), new Vector3(11f, 5f, 11f));
        [Tooltip("Seconds it has to be out of reach (and not held) before it goes back.")]
        [Min(0f)] public float after = 1.5f;

        XRGrabInteractable _grab;
        Pickup _pickup;
        Rigidbody _body;
        Pose _start;
        float _lostFor;

        /// <summary>How many times it has been put back.</summary>
        public int Returns { get; private set; }

        void Awake()
        {
            _grab = GetComponent<XRGrabInteractable>();
            _body = GetComponent<Rigidbody>();
            _pickup = GetComponent<Pickup>();
            _start = new Pose(transform.position, transform.rotation);
        }

        void Update()
        {
            // a VR hand or a holster/charger socket, or the desktop player's hand (that isn't an XR selection)
            bool held = _grab != null && _grab.isSelected || _pickup != null && _pickup.IsHeld;
            if (held || reachable.Contains(transform.position)) { _lostFor = 0f; return; }
            _lostFor += Time.deltaTime;
            if (_lostFor >= after) PutBack();
        }

        public void PutBack()
        {
            _lostFor = 0f;
            if (_pickup != null && _pickup.IsHeld) return;     // never out of someone's hand
            Returns++;
            if (_body != null && !_body.isKinematic)
            {
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
            }
            var pose = home != null ? new Pose(home.position, home.rotation) : _start;
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            if (_body != null) _body.position = pose.position;
            if (socket != null && _grab != null && socket.isActiveAndEnabled && !socket.hasSelection)
                socket.interactionManager.SelectEnter((IXRSelectInteractor)socket, (IXRSelectInteractable)_grab);
            Debug.Log($"[Items] {name} was out of reach; put it back.");
        }
    }
}
