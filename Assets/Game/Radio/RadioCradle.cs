using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>Makes the whole radio body a target for <b>E</b>, so the microphone can be hung back while it is held.</summary>
    public class RadioCradle : MonoBehaviour, IInteractable
    {
        public RadioHandset handset;

        public string Prompt => handset != null ? handset.Prompt : "Radio";

        public void Interact()
        {
            if (handset != null) handset.Interact();
        }
    }
}
