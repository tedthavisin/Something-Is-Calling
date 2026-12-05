using LookoutTower;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace SomethingIsCalling
{
    /// <summary>
    /// Wall charger the <see cref="Flashlight"/> sits in, by the radio. The flashlight docks through an
    /// <see cref="XRSocketInteractor"/>, so a VR hand can slot it in or pull it out, and a flashlight dropped onto it
    /// snaps in. On the desktop, E on the charger takes the flashlight, or puts back the one you're carrying.
    /// Docking switches the flashlight off. The LED is green while it's docked.
    /// The battery isn't modelled yet. Hook it up here: charge while <see cref="IsDocked"/> (the radio script says only
    /// while the generator runs).
    /// <code>
    /// charger.onDocked.AddListener(() => battery.StartCharging());
    /// charger.onTaken.AddListener(() => battery.StopCharging());
    /// </code>
    /// </summary>
    public class FlashlightCharger : MonoBehaviour, IInteractable
    {
        [Tooltip("Where the flashlight sits. Set its Starting Selected Interactable to start the night docked.")]
        public XRSocketInteractor socket;
        [Tooltip("The charger's light: shows indicatorDocked while a flashlight is on the charger.")]
        public Renderer indicator;
        public Material indicatorDocked;
        public Material indicatorEmpty;

        public UnityEvent onDocked = new UnityEvent();
        public UnityEvent onTaken = new UnityEvent();

        /// <summary>The flashlight on the charger, or null.</summary>
        public Flashlight Docked { get; private set; }
        public bool IsDocked => Docked != null;

        public string Prompt
        {
            get
            {
                if (IsDocked) return "Take flashlight";
                return CarriedFlashlight() != null ? "Put flashlight on charger" : "";   // empty: nothing to do here
            }
        }

        DesktopExplorer _player;

        void Awake()
        {
            socket.selectEntered.AddListener(OnSocketed);
            socket.selectExited.AddListener(OnUnsocketed);
            Refresh();
        }

        /// <summary>E on the desktop: take the flashlight, or put back the one being carried.</summary>
        public void Interact()
        {
            var player = Player();
            if (player == null) return;
            if (IsDocked)
            {
                player.Hold(Docked.GetComponent<Pickup>());
                return;
            }
            var carried = CarriedFlashlight();
            if (carried != null) Dock(carried);
        }

        /// <summary>Put a flashlight on the charger, wherever it is (taking it from the desktop player if needed).</summary>
        public void Dock(Flashlight flashlight)
        {
            if (IsDocked) return;
            var pickup = flashlight.GetComponent<Pickup>();
            var player = Player();
            var at = socket.GetAttachTransform(null);
            if (player != null && player.Held == pickup) player.LetGo(at.position, at.rotation);
            var grab = flashlight.GetComponent<XRGrabInteractable>();
            socket.interactionManager.SelectEnter((IXRSelectInteractor)socket, (IXRSelectInteractable)grab);
        }

        void OnSocketed(SelectEnterEventArgs args)
        {
            Docked = args.interactableObject.transform.GetComponent<Flashlight>();
            if (Docked != null) Docked.SetOn(false);
            Refresh();
            onDocked.Invoke();
        }

        void OnUnsocketed(SelectExitEventArgs args)
        {
            Docked = null;
            Refresh();
            onTaken.Invoke();
        }

        void Refresh()
        {
            if (indicator != null) indicator.sharedMaterial = IsDocked ? indicatorDocked : indicatorEmpty;
        }

        Flashlight CarriedFlashlight()
        {
            var player = Player();
            return player != null && player.Held != null ? player.Held.GetComponent<Flashlight>() : null;
        }

        DesktopExplorer Player()
        {
            if (_player == null || !_player.isActiveAndEnabled) _player = FindAnyObjectByType<DesktopExplorer>();
            return _player;
        }
    }
}
