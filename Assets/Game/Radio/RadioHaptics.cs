using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace SomethingIsCalling
{
    /// <summary>
    /// Controller vibration: a short buzz when something comes over the radio, and a tick (<see cref="Pulse"/>) for
    /// buttons and replies. Uses the VR rig's haptic players; does nothing on the desktop.
    /// </summary>
    public class RadioHaptics : MonoBehaviour
    {
        public RadioController radio;
        [Range(0f, 1f)] public float incomingStrength = 0.25f;
        [Range(0f, 1f)] public float pressStrength = 0.5f;

        const float Step = 0.05f;   // impulses are sent this often, each lasting a little longer, so they join up

        HapticImpulsePlayer[] _players;
        float _pulseUntil, _incomingUntil, _nextImpulse;

        public void Pulse() => _pulseUntil = Time.time + 0.08f;

        void OnEnable()
        {
            if (radio != null) radio.TransmissionStarted += OnIncoming;
        }

        void OnDisable()
        {
            if (radio != null) radio.TransmissionStarted -= OnIncoming;
        }

        void OnIncoming(Transmission t)
        {
            if (!t.dry) _incomingUntil = Time.time + 0.3f;
        }

        void Update()
        {
            if (!LookoutTower.PlayerModeSwitch.VrActive) return;
            float strength = Time.time < _pulseUntil ? pressStrength : Time.time < _incomingUntil ? incomingStrength : 0f;
            if (strength <= 0f || Time.time < _nextImpulse) return;
            _nextImpulse = Time.time + Step;
            if (_players == null || _players.Length == 0)
                _players = FindObjectsByType<HapticImpulsePlayer>(FindObjectsSortMode.None);
            foreach (var p in _players)
                if (p != null && p.isActiveAndEnabled) p.SendHapticImpulse(strength, Step * 1.6f);
        }
    }
}
