using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>Something a radio call sends the player looking for. Hidden until its call is answered.</summary>
    public class SightingTarget : MonoBehaviour
    {
        [Tooltip("Matches RadioCall.targetId.")]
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
