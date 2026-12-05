using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    public enum LogbookEntry { Smoke, Flare, Campfire, Figure, ReportFalse }

    /// <summary>One button on the logbook. Desktop: <b>E</b>. VR: call <see cref="Press"/> from a poke event.</summary>
    public class LogbookChoice : MonoBehaviour, IInteractable
    {
        public RadioController radio;
        public LogbookEntry entry;
        [Tooltip("The part that dips when pressed.")]
        public Transform cap;
        public RadioHaptics haptics;
        public SoundCue accepted;
        public SoundCue ignored;

        float _readyAt, _capRest;

        public string Prompt => entry == LogbookEntry.ReportFalse ? "Report a false call" : $"Log: {entry}";

        void Awake()
        {
            if (cap != null) _capRest = cap.localPosition.y;
        }

        public void Interact() => Press();

        public void Press()
        {
            if (radio == null || Time.time < _readyAt) return;   // one press per poke
            _readyAt = Time.time + 0.5f;
            bool used = entry == LogbookEntry.ReportFalse ? radio.ReportFalse() : radio.Log((Observation)(int)entry);
            Sfx.Play(used ? accepted : ignored, transform.position, 1f, 8f);
            if (haptics != null) haptics.Pulse();
        }

        void Update()
        {
            if (cap == null) return;
            var p = cap.localPosition;
            p.y = Mathf.MoveTowards(p.y, Time.time < _readyAt - 0.35f ? _capRest - 0.006f : _capRest, 0.1f * Time.deltaTime);
            cap.localPosition = p;
        }
    }
}
