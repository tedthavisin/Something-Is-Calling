using System;
using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The electric bolt on the trapdoor. It starts locked (Ruth's rule five). <b>E</b> or the trigger on the bolt locks
    /// or unlocks it; it only locks with the trapdoor shut and the power on. When the generator quits, the bolt lets go
    /// and the trapdoor stays unlocked until the power is back and the player locks it again. As it lets go the lid jumps
    /// in its frame with a rattle (it stays shut). The lamp on the bolt shows the state across the cab: red while locked,
    /// green while unlocked, dark without power.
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

        [Header("Lamp")]
        [Tooltip("The bolt's lamp: red while locked, green while unlocked, dark without power.")]
        public PoweredLight lamp;
        public Color lockedColour = new Color(1f, 0.02f, 0.01f);
        public Color unlockedColour = new Color(0.05f, 1f, 0.12f);
        [Tooltip("Emission multiplier on the lamp's lens (higher washes the colour out towards white).")]
        public float lampGlow = 0.8f;
        [Tooltip("A soft pool of the lamp's colour on the floor around the bolt (GlowPool shader), so it reads across the cab.")]
        public Renderer floorGlow;
        public float floorGlowStrength = 0.8f;

        [Header("Rattle")]
        [Tooltip("Plays when the power fails and the bolt lets go; the lid jumps in its frame to match.")]
        public SoundCue rattleSound;
        [Tooltip("How far the lid jumps (degrees about its hinge).")]
        public float rattleDegrees = 1.2f;

        public bool Locked { get; private set; }
        /// <summary>Raised with the new state; the stalker listens.</summary>
        public event Action<bool> Changed;

        Vector3 _boltRest;
        MaterialPropertyBlock _mpb;
        static readonly int ColorId = Shader.PropertyToID("_Color");

        public string Prompt => !Power.On ? "The trapdoor lock is dead"
            : Locked ? "Unlock the trapdoor"
            : trapdoor != null && trapdoor.IsOpen ? "Shut the trapdoor to lock it" : "Lock the trapdoor";

        void Awake()
        {
            if (bolt != null) _boltRest = bolt.localPosition;
        }

        void Start() => Set(startLocked && Power.On, false);

        void LateUpdate()
        {
            if (floorGlow == null) return;
            float level = lamp != null ? lamp.Level : Power.On ? 1f : 0f;
            floorGlow.enabled = level > 0.01f;
            if (!floorGlow.enabled) return;
            _mpb ??= new MaterialPropertyBlock();
            _mpb.SetColor(ColorId, (Locked ? lockedColour : unlockedColour) * floorGlowStrength * level);
            floorGlow.SetPropertyBlock(_mpb);
        }

        void OnEnable() => Power.Changed += OnPower;
        void OnDisable() => Power.Changed -= OnPower;

        void OnPower(bool on)
        {
            if (!on && Locked)
            {
                Set(false, true);
                Rattle();
            }
        }

        /// <summary>The bolt has just let go: the lid jumps in its frame and bounces to rest, still shut.</summary>
        public void Rattle()
        {
            if (trapdoor == null || trapdoor.IsOpen || trapdoor.IsMoving) return;
            trapdoor.Jolt(rattleDegrees);
            Sfx.Play(rattleSound, trapdoor.LeafPoint, 1f, 18f);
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
            if (lamp != null) lamp.SetColour(locked ? lockedColour : unlockedColour, lampGlow);
            Changed?.Invoke(locked);
        }
    }
}
