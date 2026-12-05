using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// A pane of cab glass (a window, or the door's glass). The cab windows don't open; their glass fogs with
    /// <see cref="CabFog"/>. <see cref="SightingDetector"/> treats it as see-through until the fog is thick.
    /// </summary>
    public class CabWindow : MonoBehaviour
    {
        [Tooltip("The fog overlay drawn just inside the glass.")]
        public MeshRenderer fogOverlay;
    }
}
