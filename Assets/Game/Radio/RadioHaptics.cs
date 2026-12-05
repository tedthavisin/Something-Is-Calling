using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace SomethingIsCalling
{
    /// <summary>
    /// Controller vibration while the radio rings, and a short tick (<see cref="Pulse"/>) for logbook buttons and the
    /// like. Uses the VR rig's haptic players; does nothing on the desktop.
    /// </summary>
    public class RadioHaptics : MonoBehaviour
    {
        public RadioController radio;
        [Range(0f, 1f)] public float ringStrength = 0.25f;
        [Range(0f, 1f)] public float pressStrength = 0.5f;

        const float Step = 0.05f;   // impulses are sent this often, each lasting a little longer, so they join up

        HapticImpulsePlayer[] _players;
        float _pulseUntil, _nextImpulse;

        public void Pulse() => _pulseUntil = Time.time + 0.08f;

        void Update()
        {
            if (!LookoutTower.PlayerModeSwitch.VrActive) return;
            bool ringing = radio != null && radio.Powered && radio.State == RadioState.Ringing && Time.time % 2.6f < 0.5f;
            bool pulsing = Time.time < _pulseUntil;
            float strength = pulsing ? pressStrength : ringing ? ringStrength : 0f;
            if (strength <= 0f || Time.time < _nextImpulse) return;
            _nextImpulse = Time.time + Step;
            if (_players == null || _players.Length == 0)
                _players = FindObjectsByType<HapticImpulsePlayer>(FindObjectsSortMode.None);
            foreach (var p in _players)
                if (p != null && p.isActiveAndEnabled) p.SendHapticImpulse(strength, Step * 1.6f);
        }
    }
}
