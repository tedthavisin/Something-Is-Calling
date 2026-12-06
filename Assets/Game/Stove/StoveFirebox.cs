using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Trigger volume inside the stove. A log that gets in while the door is open is burned. A log let go of inside a
    /// full stove is put back down in front of it.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class StoveFirebox : MonoBehaviour
    {
        public WoodStove stove;
        [Tooltip("Where a refused log is put down, in front of the stove.")]
        public Transform ejectPoint;

        void OnTriggerEnter(Collider other) => Consider(other);
        void OnTriggerStay(Collider other) => Consider(other);

        void Consider(Collider other)
        {
            if (stove == null) return;
            var log = other.GetComponentInParent<FirewoodLog>();
            if (log == null || log.IsConsumed || log.HeldOnDesktop) return;
            if (!stove.IsDoorOpen) return;
            if (!stove.IsFull) { stove.TryFeed(log); return; }
            if (!log.IsHeld && ejectPoint != null && log.CanBeRefused)
            {
                stove.TryFeed(log);   // plays the refusal
                log.PutDown(ejectPoint.position, ejectPoint.rotation);
            }
        }
    }
}
