using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace SomethingIsCalling
{
    /// <summary>
    /// Draws an <see cref="InsanityMeter"/> as a bar. The bar eases toward the value, shifts from bone to blood red,
    /// and shakes and flickers when insanity is high.
    /// <para>
    /// With the desktop player it is a screen-space overlay in the lower-left corner. Overlay UI isn't drawn in a
    /// headset, so when the main camera belongs to an <see cref="XROrigin"/> (the VR rig) the same canvas becomes a
    /// small world-space panel parented to that camera, in the lower-left of the view (<see cref="vrOffset"/>), turned
    /// to face the eyes and following the head, so it stays out of the middle of the view. It is drawn over the scene
    /// so the cab's walls can't hide it.
    /// The mode is picked once, on the first frame a main camera exists.
    /// </para>
    /// <code>
    /// // Move the VR panel before it appears (e.g. from a comfort setting), or tune the fields in the Inspector:
    /// insanityBar.vrOffset = new Vector3(-0.4f, -0.35f, 1f);  // x right, y up, z forward from the eyes, in metres
    /// insanityBar.vrMetresPerPixel = 0.001f;                // bigger panel
    /// if (insanityBar.InVR) Debug.Log("HUD is a world-space panel");
    /// </code>
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public class InsanityBar : MonoBehaviour
    {
        public InsanityMeter meter;

        [Header("Parts")]
        public RectTransform bar;
        public RectTransform fill;
        public Image fillImage;
        public TMP_Text valueText;
        public CanvasGroup group;

        [Header("Look")]
        public Gradient fillColor = DefaultGradient();
        [Tooltip("Seconds for the bar to catch up with a change.")]
        public float easeTime = 0.35f;
        [Tooltip("Above this value the bar starts to shake and flicker.")]
        [Range(0f, 100f)] public float unstableAbove = 75f;
        public float maxShakePixels = 3f;

        [Header("VR")]
        [Tooltip("Where the panel's centre sits relative to the VR camera, in metres (x right, y up, z forward). "
                 + "The default puts it about 27° left of and 22° below the centre of the view, 1.2 m away. "
                 + "The panel turns to face the eyes. Read when the panel is set up, on the first frame with a main camera.")]
        public Vector3 vrOffset = new Vector3(-0.5f, -0.45f, 1f);
        [Tooltip("Size of one canvas pixel in VR, in metres. 0.0009 makes the 340 px bar about 0.3 m wide, "
                 + "with 20 px text about 1° tall at 1.1 m.")]
        public float vrMetresPerPixel = 0.0009f;
        [Tooltip("Draw the VR panel over the scene, so a wall or window frame closer than the panel can't hide it.")]
        public bool vrDrawOnTop = true;

        /// <summary>True once the HUD has become a world-space panel on the VR camera.</summary>
        public bool InVR { get; private set; }

        Canvas _canvas;
        float _shown;
        float _velocity;
        Vector2 _barHome;
        bool _modeChosen;
        readonly List<Material> _onTopMaterials = new List<Material>();

        void Awake()
        {
            _canvas = GetComponent<Canvas>();
            if (meter == null) meter = GetComponentInParent<InsanityMeter>();
            if (bar != null) _barHome = bar.anchoredPosition;
            _shown = meter != null ? meter.Value : 0f;
            Draw(_shown, 0f);
        }

        void LateUpdate()
        {
            if (!_modeChosen) ChooseMode();
            if (meter == null) return;

            _shown = Mathf.SmoothDamp(_shown, meter.Value, ref _velocity, easeTime);
            if (Mathf.Abs(_shown - meter.Value) < 0.01f) _shown = meter.Value;
            float unstable = Mathf.InverseLerp(unstableAbove, InsanityMeter.Max, _shown);
            Draw(_shown, unstable);
        }

        void Draw(float shownValue, float unstable)
        {
            float t = shownValue / InsanityMeter.Max;
            if (fill != null) fill.anchorMax = new Vector2(t, 1f);
            if (fillImage != null) fillImage.color = fillColor.Evaluate(t);
            if (valueText != null) valueText.text = Mathf.RoundToInt(shownValue).ToString();

            if (bar != null)
            {
                Vector2 shake = Vector2.zero;
                if (unstable > 0f)
                {
                    float time = Time.unscaledTime * 23f;
                    shake = new Vector2(Mathf.PerlinNoise(time, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, time) - 0.5f) * (2f * maxShakePixels * unstable);
                }
                bar.anchoredPosition = _barHome + shake;
            }
            if (group != null)
            {
                float flicker = unstable > 0f && Mathf.PerlinNoise(Time.unscaledTime * 9f, 4.2f) > 1f - 0.35f * unstable ? 0.45f : 1f;
                group.alpha = flicker;
            }
        }

        void ChooseMode()
        {
            Camera cam = Camera.main;
            if (cam == null) return; // PlayerModeSwitch may not have turned a player on yet
            _modeChosen = true;
            // Only the VR rig's camera sits under an XROrigin. The desktop player keeps the overlay, even when an
            // XR runtime is running in the Editor with desktopInEditor ticked.
            if (cam.GetComponentInParent<XROrigin>() == null) return;
            UseWorldSpace(cam);
        }

        /// <summary>
        /// Turns the overlay into a small panel on the VR camera: only the bar, at <see cref="vrOffset"/>, square
        /// to the line of sight so it isn't foreshortened. Parenting to the camera keeps it steady in view, because
        /// the camera's tracked pose is applied just before rendering.
        /// </summary>
        void UseWorldSpace(Camera cam)
        {
            _canvas.renderMode = RenderMode.WorldSpace;
            _canvas.worldCamera = cam;

            Vector2 size = new Vector2(340f, 52f);
            if (bar != null)
            {
                size = bar.rect.size;
                bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(0.5f, 0.5f);
                bar.anchoredPosition = _barHome = Vector2.zero;
            }

            var rt = (RectTransform)transform;
            rt.SetParent(cam.transform, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.localPosition = vrOffset;
            rt.localRotation = Quaternion.LookRotation(vrOffset, Vector3.up); // face the eyes
            rt.localScale = Vector3.one * vrMetresPerPixel;

            if (vrDrawOnTop) DrawOnTop();
            InVR = true;
        }

        /// <summary>
        /// Gives every graphic a copy of its material that skips the depth test. UI and TextMesh Pro shaders read
        /// their ZTest from <c>unity_GUIZTestMode</c>, which the canvas sets to LessEqual in world space; a value set
        /// on the material wins. One copy per source material, so the bar still draws in a couple of batches.
        /// </summary>
        void DrawOnTop()
        {
            var copies = new Dictionary<Material, Material>();
            Material OnTop(Material source)
            {
                if (source == null) return null;
                if (copies.TryGetValue(source, out Material copy)) return copy;
                copy = new Material(source) { name = source.name + " (HUD on top)" };
                copy.SetFloat(GuiZTestMode, (float)CompareFunction.Always);
                copies.Add(source, copy);
                _onTopMaterials.Add(copy);
                return copy;
            }

            foreach (Graphic graphic in GetComponentsInChildren<Graphic>(true))
            {
                if (graphic is TMP_Text text) text.fontSharedMaterial = OnTop(text.fontSharedMaterial);
                else graphic.material = OnTop(graphic.material);
            }
        }

        static readonly int GuiZTestMode = Shader.PropertyToID("unity_GUIZTestMode");

        void OnDestroy()
        {
            foreach (Material material in _onTopMaterials) Destroy(material);
            _onTopMaterials.Clear();
        }

        static Gradient DefaultGradient()
        {
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.62f, 0.58f, 0.50f), 0f),   // dull bone
                    new GradientColorKey(new Color(0.58f, 0.36f, 0.20f), 0.5f), // rust
                    new GradientColorKey(new Color(0.62f, 0.06f, 0.05f), 1f),   // blood
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }
    }
}
