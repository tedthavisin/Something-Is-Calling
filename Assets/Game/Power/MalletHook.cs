using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The wall hook the ice mallet hangs on, on the outside of the cab beside the generator. Desktop: <b>E</b> takes the mallet, or hangs it back up.
    /// VR: the mallet is grabbed straight off the hook.
    /// </summary>
    public class MalletHook : MonoBehaviour, IInteractable
    {
        public IceMallet mallet;
        [Tooltip("Where the mallet hangs.")]
        public Transform rest;
        public SoundCue takeSound;
        public SoundCue hangSound;

        public string Prompt
        {
            get
            {
                if (mallet == null) return "Hook";
                if (mallet.HeldOnDesktop) return "Hang up the hammer";
                if (!mallet.OnHook) return "Hammer hook";
                return HeldItem.DesktopHeld != null ? "Your hands are full" : "Take the hammer";
            }
        }

        public void Interact()
        {
            if (mallet == null || PlayerModeSwitch.VrActive) return;
            if (mallet.HeldOnDesktop) mallet.ReleaseDesktop();
            else if (mallet.OnHook && HeldItem.DesktopHeld == null) mallet.HoldOnDesktop();
        }

        public void PlayTake() => Sfx.Play(takeSound, transform.position, 1f, 8f);
        public void PlayHang() => Sfx.Play(hangSound, transform.position, 1f, 8f);
    }
}
