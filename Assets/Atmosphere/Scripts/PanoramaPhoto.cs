using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The framed panorama on the cab's north wall: an old black-and-white daytime photo of the view from the
    /// tower, with compass headings along the top. Compare it with the forest through the binoculars: at
    /// <see cref="EchoStalker.photoSpotHour"/> something stands out there that the photo doesn't show.
    /// The photo is taken from the scene itself, without the Echo, by
    /// <c>Tools ▸ Something Is Calling ▸ Retake Panorama Photo</c>. Retake it after moving trees or the tower.
    /// These fields only matter to that tool.
    /// </summary>
    public class PanoramaPhoto : MonoBehaviour
    {
        [Tooltip("Where the photo is taken from: the cab, at eye height.")]
        public Transform viewpoint;
        [Tooltip("Compass heading at the middle of the photo, in degrees (0 = north, +Z).")]
        public float centreHeading = 0f;
        [Tooltip("How far round the photo goes, in degrees.")]
        [Range(30f, 360f)] public float span = 180f;
        [Tooltip("Highest and lowest angles in the photo, in degrees above (+) or below (-) the horizon.")]
        public float top = 4f;
        public float bottom = -60f;
        [Tooltip("Width of the photo, in pixels. The height follows from the angles.")]
        public int width = 2048;
        [Tooltip("Nothing nearer than this is in the photo (metres), so the cab and the catwalk railing don't show.")]
        public float near = 5.5f;

        [Header("Daylight for the photo")]
        [Tooltip("The moon stands in for the sun while the photo is taken: its brightness is multiplied by this.")]
        public float sunlight = 4f;
        public float skylight = 6f;
        [Tooltip("The night fog is thinned by this much: a clear day.")]
        [Range(0f, 1f)] public float fogScale = 0.25f;

        [Header("Output")]
        public string texturePath = "Assets/Atmosphere/Textures/T_PanoramaPhoto.png";
        [Tooltip("The photo's printed paper; its material gets the new texture.")]
        public Renderer paper;
    }
}
