using LookoutTower;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace SomethingIsCalling
{
    /// <summary>
    /// The firewood pile. Desktop: <b>E</b> takes a log. VR: grabbing the pile (reaching into it or pointing at it with the
    /// grip) puts a log in that hand; a loose log also lies on top to grab, and another takes its place once it is
    /// picked up.
    /// </summary>
    public class FirewoodPile : MonoBehaviour, IInteractable
    {
        public FirewoodLog logPrefab;
        [Tooltip("Where the loose log lies for VR players.")]
        public Transform spareSpot;
        [Tooltip("Logs left. -1 = endless. (Restocking is a later task.)")]
        public int stock = -1;
        public float respawnSeconds = 0.8f;
        public SoundCue takeSound;

        FirewoodLog _spare;
        XRSimpleInteractable _vrTake;
        IXRSelectInteractor _handing;
        float _respawnAt;

        public bool IsEmpty => stock == 0;

        public string Prompt => IsEmpty ? "The woodpile is empty"
            : HeldItem.DesktopHeld != null ? "Your hands are full" : "Take a log";

        public void Interact()
        {
            // in VR logs are grabbed off the pile, not taken with the trigger
            if (PlayerModeSwitch.VrActive || HeldItem.DesktopHeld != null) return;
            var log = Spawn(Camera.main != null ? Camera.main.transform.position : transform.position, transform.rotation);
            if (log == null) return;
            Sfx.Play(takeSound, transform.position, 1f, 8f);
            log.HoldOnDesktop();
        }

        /// <summary>Adds logs, for a restocking task later.</summary>
        public void Restock(int logs)
        {
            if (stock >= 0) stock += logs;
        }

        void Awake()
        {
            // The pile's solid collider surrounds the loose log, so a hand reaching for the log reaches the pile first:
            // the pile itself can be grabbed, and hands over a log.
            _vrTake = GetComponent<XRSimpleInteractable>();
            if (_vrTake == null) _vrTake = gameObject.AddComponent<XRSimpleInteractable>();
            _vrTake.selectEntered.AddListener(OnVrGrab);
        }

        void OnDestroy()
        {
            if (_vrTake != null) _vrTake.selectEntered.RemoveListener(OnVrGrab);
        }

        // swapping what the hand holds inside the select event isn't allowed: do it in Update
        void OnVrGrab(SelectEnterEventArgs args) => _handing = args.interactorObject;

        void HandOver()
        {
            var hand = _handing;
            _handing = null;
            var manager = _vrTake.interactionManager;
            if (manager == null || hand == null) return;
            if (_vrTake.isSelected) manager.SelectExit(hand, _vrTake);
            if (hand is XRSocketInteractor || hand.hasSelection) return;
            var at = hand.GetAttachTransform(_vrTake);
            var log = _spare != null ? _spare : Spawn(at.position, at.rotation);
            if (log == null) return;
            log.transform.SetPositionAndRotation(at.position, at.rotation);
            var grab = log.GetComponent<XRGrabInteractable>();
            if (grab != null) manager.SelectEnter(hand, grab);
            if (log != _spare) Sfx.Play(takeSound, transform.position, 1f, 8f);
        }

        void Update()
        {
            if (_handing != null) HandOver();
            if (!PlayerModeSwitch.VrActive || _spare != null || spareSpot == null || IsEmpty || Time.time < _respawnAt) return;
            _spare = Spawn(spareSpot.position, spareSpot.rotation);
            if (_spare != null) _spare.Taken += OnSpareTaken;
        }

        void OnSpareTaken(FirewoodLog log)
        {
            log.Taken -= OnSpareTaken;
            _spare = null;
            _respawnAt = Time.time + respawnSeconds;
            Sfx.Play(takeSound, transform.position, 1f, 8f);
        }

        FirewoodLog Spawn(Vector3 position, Quaternion rotation)
        {
            if (logPrefab == null || IsEmpty) return null;
            if (stock > 0) stock--;
            return Instantiate(logPrefab, position, rotation);
        }
    }
}
