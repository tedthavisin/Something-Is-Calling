using UnityEngine;

namespace LookoutTower
{
    /// <summary>
    /// A trigger filling a door's opening, so an open door can be closed by aiming at the gap it left. From inside the
    /// cab the open cab door is almost all hidden behind the wall beside the frame. Made by
    /// <see cref="HingedOpenable.closeFromOpening"/>; the desktop player's aim stops at it while its door is open.
    /// </summary>
    public class DoorOpening : MonoBehaviour, IInteractable
    {
        public HingedOpenable door;

        public string Prompt => door != null && door.IsOpen ? door.Prompt : "";

        public void Interact()
        {
            if (door != null && door.IsOpen) door.Interact();
        }
    }
}
