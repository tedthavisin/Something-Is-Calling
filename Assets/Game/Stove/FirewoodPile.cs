using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The firewood pile. Desktop: <b>E</b> takes a log. VR: a loose log always lies on top of the pile to grab; another
    /// takes its place once it is picked up.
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

        void Update()
        {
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
