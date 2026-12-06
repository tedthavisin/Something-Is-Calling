using System;
using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The electric bolt on the trapdoor. It starts locked (Ruth's rule five). <b>E</b> or the trigger on the bolt locks
    /// or unlocks it; it only locks with the trapdoor shut and the power on. When the generator quits, the bolt lets go
    /// and the trapdoor stays unlocked until the power is back and the player locks it again.
    /// </summary>
    public class TrapdoorLock : MonoBehaviour, IInteractable, IAimTarget
    {
        public HingedOpenable trapdoor;
        public bool startLocked = true;
        [Tooltip("Moves to show the bolt shot or drawn (local X).")]
        public Transform bolt;
        public float boltTravel = 0.04f;
        public SoundCue lockSound;
        public SoundCue unlockSound;
        public SoundCue deadSound;

        public bool Locked { get; private set; }
        /// <summary>Raised with the new state; the stalker listens.</summary>
        public event Action<bool> Changed;

        Vector3 _boltRest;

        public string Prompt => !Power.On ? "The trapdoor lock is dead"
            : Locked ? "Unlock the trapdoor"
            : trapdoor != null && trapdoor.IsOpen ? "Shut the trapdoor to lock it" : "Lock the trapdoor";

        void Awake()
        {
            if (bolt != null) _boltRest = bolt.localPosition;
        }

        void Start() => Set(startLocked && Power.On, false);

        void OnEnable() => Power.Changed += OnPower;
        void OnDisable() => Power.Changed -= OnPower;

        void OnPower(bool on)
        {
            if (!on && Locked) Set(false, true);
        }

        public void Interact() => Toggle();

        AimGlow _glow;
        /// <summary>VR: a controller points at the lock (the bolt and its plate brighten).</summary>
        public void SetAimed(bool aimed) => (_glow ??= AimGlow.On(this)).Set(aimed);
        public bool ShowsPrompt => true;

        public bool Toggle()
        {
            if (!Power.On)
            {
                Sfx.Play(deadSound, transform.position, 1f, 6f);
                return false;
            }
            if (!Locked && trapdoor != null && (trapdoor.IsOpen || trapdoor.IsMoving)) return false;
            Set(!Locked, true);
            return true;
        }

        void Set(bool locked, bool sound)
        {
            Locked = locked;
            if (trapdoor != null) trapdoor.locked = locked;
            // drawn back (towards +X, away from the trapdoor) when unlocked
            if (bolt != null) bolt.localPosition = _boltRest + Vector3.right * (locked ? 0f : boltTravel);
            if (sound) Sfx.Play(locked ? lockSound : unlockSound, transform.position, 1f, 8f);
            Changed?.Invoke(locked);
        }
    }
}
