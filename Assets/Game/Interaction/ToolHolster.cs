using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace SomethingIsCalling
{
    /// <summary>
    /// A holster on the <see cref="ToolBelt"/>: let go of its tool close to it and the tool slips in and hangs there
    /// until a hand takes it out again. It takes only its own tool (the flashlight on the left hip, the mallet on the
    /// right), so nothing else gets snatched out of the air as the hands pass the belt.
    /// </summary>
    public class ToolHolster : XRSocketInteractor
    {
        [Tooltip("The one tool this holster takes.")]
        public XRGrabInteractable accepts;

        public override bool CanHover(IXRHoverInteractable interactable)
            => Accepts(interactable) && base.CanHover(interactable);

        public override bool CanSelect(IXRSelectInteractable interactable)
            => Accepts(interactable) && base.CanSelect(interactable);

        bool Accepts(object interactable) => accepts == null || ReferenceEquals(interactable, accepts);
    }
}
