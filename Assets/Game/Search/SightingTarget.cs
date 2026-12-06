using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>Something out in the valley for the sweep to find. Hidden until the sweep puts it out.</summary>
    public class SightingTarget : MonoBehaviour
    {
        [Tooltip("Its name in the logs.")]
        public string id;
        [Tooltip("The point the player has to look at.")]
        public Transform aimPoint;
        [Tooltip("Everything that appears and disappears.")]
        public GameObject visual;

        public Vector3 AimPosition => aimPoint != null ? aimPoint.position : transform.position;
        public bool IsShown => visual != null && visual.activeSelf;

        public void Show(bool shown)
        {
            if (visual != null) visual.SetActive(shown);
        }
    }
}
