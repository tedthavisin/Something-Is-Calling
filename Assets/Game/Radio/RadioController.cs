using System;
using System.Collections.Generic;
using UnityEngine;

namespace SomethingIsCalling
{
    public enum RadioState
    {
        /// <summary>No call.</summary>
        Idle,
        /// <summary>Waiting for the handset to be lifted.</summary>
        Ringing,
        /// <summary>Message heard, search running. The handset may be hung up again meanwhile.</summary>
        Answered,
        /// <summary>Result reported, waiting for the handset to go back.</summary>
        Resolved,
    }

    /// <summary>
    /// The rules of the radio task. Each call produces exactly one <see cref="TaskResult"/>.
    /// Has no VR or audio code: handsets, buttons and detectors call its methods and listen to its events.
    /// </summary>
    public class RadioController : MonoBehaviour
    {
        [Tooltip("Pause before a queued call starts ringing.")]
        [Min(0f)] public float gapBetweenCalls = 3f;

        public RadioState State { get; private set; }
        /// <summary>The call being rung, searched or just resolved. Null when idle.</summary>
        public RadioCall Current { get; private set; }
        public bool OffHook { get; private set; }
        /// <summary>The player has seen the target of the current call.</summary>
        public bool TargetSeen { get; private set; }
        /// <summary>Seconds left to answer (while ringing) or to search (once answered).</summary>
        public float TimeLeft { get; private set; }
        public int QueuedCalls => _queue.Count;
        /// <summary>
        /// False while the generator is down: calls still come in and their timers run (so they end Missed), but the
        /// radio is silent and lifting the microphone does nothing until the power is back.
        /// </summary>
        public bool Powered { get; private set; } = true;

        public event Action<RadioCall> RingStarted;
        public event Action<RadioCall> RingStopped;
        /// <summary>The handset was lifted on a live call: play its message from the start.</summary>
        public event Action<RadioCall> MessageStarted;
        public event Action MessageStopped;
        public event Action<RadioCall> SearchStarted;
        public event Action<RadioCall> Sighted;
        public event Action<RadioCall, TaskResult> Resolved;
        public event Action<bool> PowerChanged;

        readonly Queue<RadioCall> _queue = new Queue<RadioCall>();
        float _gap;

        /// <summary>Rings now if the radio is free, otherwise queues the call.</summary>
        public void ReceiveCall(RadioCall call)
        {
            if (call == null) return;
            _queue.Enqueue(call);
            TryStartNext();
        }

        public void PickUp()
        {
            if (OffHook) return;
            OffHook = true;
            if (!Powered) return;           // a dead radio: nothing on the line
            if (State == RadioState.Ringing) Answer();
            else if (State == RadioState.Answered) MessageStarted?.Invoke(Current);
        }

        void Answer()
        {
            RingStopped?.Invoke(Current);
            State = RadioState.Answered;
            TimeLeft = Current.searchSeconds;
            MessageStarted?.Invoke(Current);
            SearchStarted?.Invoke(Current);
        }

        /// <summary>
        /// Power off silences a ringing call and cuts off a message mid-way; power back on rings again, answers a call
        /// whose microphone was lifted in the dark, or plays a live call's message from the start.
        /// </summary>
        public void SetPowered(bool on)
        {
            if (on == Powered) return;
            Powered = on;
            PowerChanged?.Invoke(on);
            if (!on)
            {
                if (State == RadioState.Ringing) RingStopped?.Invoke(Current);
                else if (State == RadioState.Answered && OffHook) MessageStopped?.Invoke();
                return;
            }
            if (State == RadioState.Ringing)
            {
                if (OffHook) Answer();
                else RingStarted?.Invoke(Current);
            }
            else if (State == RadioState.Answered && OffHook) MessageStarted?.Invoke(Current);
        }

        void OnEnable()
        {
            Power.Changed += SetPowered;
            SetPowered(Power.On);
        }

        void OnDisable() => Power.Changed -= SetPowered;

        public void HangUp()
        {
            if (!OffHook) return;
            OffHook = false;
            MessageStopped?.Invoke();
            if (State == RadioState.Resolved) ReturnToIdle();
            else TryStartNext();
        }

        /// <summary>The player has looked at the current call's target.</summary>
        public void TargetSighted()
        {
            if (State != RadioState.Answered || TargetSeen) return;
            TargetSeen = true;
            Sighted?.Invoke(Current);
            if (Current.isEcho) Resolve(TaskOutcome.Failed, "looked at the Echo");
        }

        /// <summary>Writes an observation in the logbook. Returns false if it was ignored.</summary>
        public bool Log(Observation observation)
        {
            // Nothing to log until the target has been seen, so the player can't guess.
            if (State != RadioState.Answered || !TargetSeen) return false;
            if (observation == Current.correctObservation)
                Resolve(TaskOutcome.Succeeded, $"logged {observation}");
            else
                Resolve(TaskOutcome.Failed, $"logged {observation}, it was {Current.correctObservation}");
            return true;
        }

        /// <summary>Reports the current call as the Echo. Returns false if there was no call to report.</summary>
        public bool ReportFalse()
        {
            if (State != RadioState.Answered) return false;
            if (Current.isEcho) Resolve(TaskOutcome.Succeeded, "reported the false call");
            else Resolve(TaskOutcome.Failed, "reported a real call as false");
            return true;
        }

        void Update() => Tick(Time.deltaTime);

        /// <summary>Advances the timers. Public so tests can run a call without waiting.</summary>
        public void Tick(float seconds)
        {
            if (State == RadioState.Idle)
            {
                if (_gap > 0f) _gap -= seconds;
                TryStartNext();
                return;
            }
            if (State == RadioState.Resolved) return;
            TimeLeft -= seconds;
            if (TimeLeft > 0f) return;
            if (State == RadioState.Ringing)
            {
                RingStopped?.Invoke(Current);
                Resolve(TaskOutcome.Missed, "never answered");
            }
            else Resolve(TaskOutcome.Missed, "search time ran out");
        }

        void TryStartNext()
        {
            if (State != RadioState.Idle || OffHook || _gap > 0f || _queue.Count == 0) return;
            Current = _queue.Dequeue();
            TargetSeen = false;
            State = RadioState.Ringing;
            TimeLeft = Current.ringSeconds;
            RingStarted?.Invoke(Current);
        }

        void Resolve(TaskOutcome outcome, string reason)
        {
            var call = Current;
            float delta = outcome == TaskOutcome.Succeeded ? call.onSucceeded
                : outcome == TaskOutcome.Failed ? call.onFailed
                : call.onMissed;
            var result = new TaskResult(call.id, outcome, reason, delta);
            State = RadioState.Resolved;
            TimeLeft = 0f;
            Resolved?.Invoke(call, result);
            TaskEvents.Report(result);
            if (!OffHook && State == RadioState.Resolved) ReturnToIdle();
        }

        void ReturnToIdle()
        {
            State = RadioState.Idle;
            Current = null;
            TargetSeen = false;
            _gap = gapBetweenCalls;
        }
    }
}
