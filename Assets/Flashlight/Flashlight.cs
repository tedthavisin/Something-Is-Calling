using LookoutTower;
using UnityEngine;
using UnityEngine.Events;

namespace SomethingIsCalling
{
    /// <summary>
    /// The player's flashlight: a <see cref="Pickup"/> whose use (F on the desktop, the trigger in VR) switches the
    /// beam on and off. It stays on wherever it's dropped, and goes off when it's put on its charger.
    /// The battery isn't modelled yet. When it is: drain while <see cref="IsOn"/>, and refuse <c>SetOn(true)</c> when
    /// it's flat.
    /// <code>
    /// flashlight.onSwitched.AddListener(on => battery.SetDraining(on));
    /// flashlight.SetOn(false);   // e.g. when the battery dies
    /// </code>
    /// </summary>
    [RequireComponent(typeof(Pickup))]
    public class Flashlight : MonoBehaviour
    {
        public Light beam;
        [Tooltip("The lens, which glows while the flashlight is on.")]
        public Renderer lens;
        public Material lensOff;
        public Material lensOn;
        public bool startOn;

        public UnityEvent<bool> onSwitched = new UnityEvent<bool>();

        public bool IsOn { get; private set; }

        void Awake()
        {
            GetComponent<Pickup>().onUse.AddListener(Toggle);
            Apply(startOn);
        }

        public void Toggle() => SetOn(!IsOn);

        public void SetOn(bool on)
        {
            if (on == IsOn) return;
            Apply(on);
            onSwitched.Invoke(on);
        }

        void Apply(bool on)
        {
            IsOn = on;
            if (beam != null) beam.enabled = on;
            if (lens != null) lens.sharedMaterial = on ? lensOn : lensOff;
        }
    }
}
