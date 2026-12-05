using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SomethingIsCalling
{
    /// <summary>
    /// Sends calls to the radio after set delays. Stands in for the night timeline.
    /// <see cref="RingNow"/> skips the wait, for testing.
    /// </summary>
    public class RadioCallScheduler : MonoBehaviour
    {
        [Serializable]
        public struct Entry
        {
            public RadioCall call;
            [Tooltip("Seconds after the previous call was sent (after Play, for the first).")]
            [Min(0f)] public float delay;
        }

        public RadioController radio;
        public List<Entry> calls = new List<Entry>();

        int _next;
        float _wait;
        InputAction _ringNow;

        void OnEnable()
        {
            // test control: R on the keyboard, X on the left Quest controller
            _ringNow = new InputAction("RingNow", InputActionType.Button, "<Keyboard>/r");
            _ringNow.AddBinding("<XRController>{LeftHand}/primaryButton");
            _ringNow.Enable();
        }

        void OnDisable() => _ringNow?.Dispose();

        void Start() => Arm();

        void Update()
        {
            if (_ringNow.WasPressedThisFrame()) RingNow();
            // The clock only runs while the radio is free, so calls don't pile up behind a long search.
            if (_next >= calls.Count || radio == null || radio.State != RadioState.Idle) return;
            _wait -= Time.deltaTime;
            if (_wait <= 0f) RingNow();
        }

        /// <summary>Sends the next call immediately.</summary>
        public void RingNow()
        {
            if (radio == null || _next >= calls.Count) return;
            radio.ReceiveCall(calls[_next++].call);
            Arm();
        }

        void Arm() => _wait = _next < calls.Count ? calls[_next].delay : 0f;
    }
}
