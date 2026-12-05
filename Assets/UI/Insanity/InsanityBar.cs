using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Inputs;

namespace SomethingIsCalling
{
    /// <summary>
    /// Draws an <see cref="InsanityMeter"/> as a bar. The bar eases toward the value, shifts from bone to blood red,
    /// and shakes and flickers when insanity is high.
    /// <para>
    /// With the desktop player it is a screen-space overlay in the lower-left corner. Overlay UI isn't drawn in a
    /// headset, so when the main camera belongs to an <see cref="XROrigin"/> (the VR rig) the bar moves into the world,
    /// as <see cref="vrPlacement"/> says:
    /// </para>
    /// <list type="bullet">
    /// <item><description><see cref="VrPlacement.LeftWrist"/> (default): on the back of the left wrist, like a watch.
    /// It fades in when you turn the wrist toward your eyes and look at it, and is hidden the rest of the time, so
    /// nothing floats in your view. Only the bar moves to the wrist; the <see cref="InsanityMeter"/> stays where it
    /// is.</description></item>
    /// <item><description><see cref="VrPlacement.ViewCorner"/>: fixed in the lower-left of the view, following the
    /// head. Also used when the rig has no left controller.</description></item>
    /// </list>
    /// <para>
    /// Either way it is drawn over the scene (<see cref="vrDrawOnTop"/>), so a wall, the controller or a held
    /// flashlight can't hide it. The mode is picked once, on the first frame a main camera exists.
    /// </para>
    /// <code>
    /// // Before the bar appears (e.g. from a comfort setting), or in the Inspector:
    /// insanityBar.vrPlacement = InsanityBar.VrPlacement.ViewCorner;  // always visible instead of on the wrist
    /// insanityBar.wristOffset = new Vector3(-0.04f, 0.12f, -0.01f);  // further up the forearm
    /// if (insanityBar.InVR) Debug.Log("HUD is in the world");
    /// </code>
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public class InsanityBar : MonoBehaviour
    {
        /// <summary>Where the bar goes with the VR rig.</summary>
        public enum VrPlacement
        {
            /// <summary>On the back of the left wrist; shown when you look at it.</summary>
            LeftWrist,
            /// <summary>Fixed in the lower-left of the view, following the head.</summary>
            ViewCorner,
        }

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
        [Tooltip("Where the bar goes with the VR rig: on the back of the left wrist, shown when you look at it, or fixed "
                 + "in the lower-left of the view. Read on the first frame with a main camera.")]
        public VrPlacement vrPlacement = VrPlacement.LeftWrist;
        [Tooltip("Draw the bar over the scene, so a wall, the controller or a held flashlight can't hide it.")]
        public bool vrDrawOnTop = true;

        [Header("VR: left wrist")]
        [Tooltip("Centre of the bar in the left controller's grip space, in metres: x out of the palm (so negative is the "
                 + "back of the hand), y along the forearm toward the elbow, z along the handle toward the thumb.")]
        public Vector3 wristOffset = new Vector3(-0.04f, 0.1f, -0.01f);
        [Tooltip("Size of one canvas pixel on the wrist, in metres. 0.0003 makes the 340 px bar about 10 cm long, "
                 + "with 20 px text about 0.9° tall at 40 cm.")]
        public float wristMetresPerPixel = 0.0003f;
        [Tooltip("The bar shows when the back of the wrist is turned at most this many degrees away from the eyes...")]
        [Range(10f, 90f)] public float wristFacingAngle = 50f;
        [Tooltip("...and is at most this many degrees from the middle of the view.")]
        [Range(10f, 90f)] public float wristGazeAngle = 35f;
        [Tooltip("Seconds to fade in or out.")]
        public float wristFadeTime = 0.15f;

        [Header("VR: view corner")]
        [Tooltip("Where the bar's centre sits relative to the VR camera, in metres (x right, y up, z forward). "
                 + "The default puts it about 27° left of and 22° below the centre of the view, 1.2 m away, "
                 + "turned to face the eyes.")]
        public Vector3 vrOffset = new Vector3(-0.5f, -0.45f, 1f);
        [Tooltip("Size of one canvas pixel in the view corner, in metres. 0.0009 makes the 340 px bar about 0.3 m wide, "
                 + "with 20 px text about 1° tall at 1.2 m.")]
        public float vrMetresPerPixel = 0.0009f;

        /// <summary>True once the bar has moved into the world for the VR rig (wrist or view corner).</summary>
        public bool InVR { get; private set; }

        /// <summary>True when the bar is on the left wrist; <see cref="WristVisibility"/> says how much it shows.</summary>
        public bool OnWrist => _wristCanvas != null;

        /// <summary>0 (hidden) to 1 (shown): how far the wrist bar has faded in. 0 when it isn't on the wrist.</summary>
        public float WristVisibility => _wristGroup != null ? _wristGroup.alpha : 0f;

        Canvas _canvas;
        float _shown;
        float _velocity;
        Vector2 _barHome;
        bool _modeChosen;
        Camera _vrCamera;
        Canvas _wristCanvas;
        CanvasGroup _wristGroup;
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
            if (_wristCanvas != null) UpdateWristVisibility();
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
            var origin = cam.GetComponentInParent<XROrigin>();
            if (origin == null) return;

            _vrCamera = cam;
            Vector2 size = CentreBar();
            Transform leftController = vrPlacement == VrPlacement.LeftWrist ? FindLeftController(origin) : null;
            if (leftController != null) UseWrist(cam, leftController, size);
            else UseViewCorner(cam, size);

            if (vrDrawOnTop) DrawOnTop();
            InVR = true;
        }

        /// <summary>Re-anchors the bar to its own centre, for the world-space panels. Returns its size in pixels.</summary>
        Vector2 CentreBar()
        {
            if (bar == null) return new Vector2(340f, 52f);
            Vector2 size = bar.rect.size;
            bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(0.5f, 0.5f);
            bar.anchoredPosition = _barHome = Vector2.zero;
            return size;
        }

        /// <summary>
        /// The rig's left controller, as its <see cref="XRInputModalityManager"/> knows it. That object follows the
        /// controller's grip pose, and the modality manager turns it off while the controller isn't tracked, which
        /// hides the wrist bar with it.
        /// </summary>
        static Transform FindLeftController(XROrigin origin)
        {
            var modality = origin.GetComponentInChildren<XRInputModalityManager>(true);
            GameObject left = modality != null ? modality.leftController : null;
            return left != null ? left.transform : null;
        }

        /// <summary>
        /// Moves the bar onto its own small world-space canvas on the back of the left wrist. The HUD's own canvas has
        /// nothing left to draw, so it is turned off: still one canvas drawing, and the <see cref="InsanityMeter"/> on
        /// this object stays put.
        /// </summary>
        void UseWrist(Camera cam, Transform leftController, Vector2 size)
        {
            var wrist = new GameObject("Insanity Wrist Bar", typeof(RectTransform));
            wrist.layer = gameObject.layer;
            _wristCanvas = wrist.AddComponent<Canvas>();
            _wristCanvas.renderMode = RenderMode.WorldSpace;
            _wristCanvas.worldCamera = cam;
            _wristCanvas.sortingOrder = _canvas.sortingOrder;
            _wristGroup = wrist.AddComponent<CanvasGroup>();
            _wristGroup.alpha = 0f;
            _wristGroup.interactable = false;
            _wristGroup.blocksRaycasts = false;
            _wristCanvas.enabled = false;

            var rt = (RectTransform)wrist.transform;
            rt.SetParent(leftController, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.localPosition = wristOffset;
            // Face out of the back of the wrist (-x), reading from the elbow toward the hand (-y), with the
            // little-finger side (-z) up, which is how it sits when you turn the wrist to look at it.
            rt.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.back);
            rt.localScale = Vector3.one * wristMetresPerPixel;

            if (bar != null) bar.SetParent(rt, false);
            _canvas.enabled = false;
        }

        /// <summary>
        /// Turns the HUD's canvas into a small panel on the VR camera at <see cref="vrOffset"/>, square to the line of
        /// sight so it isn't foreshortened. Parenting to the camera keeps it steady in view, because the camera's
        /// tracked pose is applied just before rendering.
        /// </summary>
        void UseViewCorner(Camera cam, Vector2 size)
        {
            _canvas.renderMode = RenderMode.WorldSpace;
            _canvas.worldCamera = cam;

            var rt = (RectTransform)transform;
            rt.SetParent(cam.transform, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.localPosition = vrOffset;
            rt.localRotation = Quaternion.LookRotation(vrOffset, Vector3.up); // face the eyes
            rt.localScale = Vector3.one * vrMetresPerPixel;
        }

        /// <summary>
        /// Fades the wrist bar in while the back of the wrist faces the eyes and is near the middle of the view, and
        /// out otherwise. A fully faded-out bar's canvas is turned off, so it costs nothing while hidden.
        /// </summary>
        void UpdateWristVisibility()
        {
            if (_vrCamera == null) return;
            Transform panel = _wristCanvas.transform;
            Vector3 eye = _vrCamera.transform.position;
            Vector3 toEye = eye - panel.position;
            bool facing = Vector3.Angle(-panel.forward, toEye) <= wristFacingAngle;
            bool looking = Vector3.Angle(_vrCamera.transform.forward, -toEye) <= wristGazeAngle;
            float target = facing && looking ? 1f : 0f;
            _wristGroup.alpha = Mathf.MoveTowards(_wristGroup.alpha, target,
                Time.unscaledDeltaTime / Mathf.Max(0.01f, wristFadeTime));
            _wristCanvas.enabled = _wristGroup.alpha > 0f;
        }

        /// <summary>
        /// Gives every graphic of the bar a copy of its material that skips the depth test. UI and TextMesh Pro shaders
        /// read their ZTest from <c>unity_GUIZTestMode</c>, which a world-space canvas sets to LessEqual; a value set on
        /// the material wins. One copy per source material, so the bar still draws in a couple of batches.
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

            Transform root = bar != null ? bar : transform;
            foreach (Graphic graphic in root.GetComponentsInChildren<Graphic>(true))
            {
                if (graphic is TMP_Text text) text.fontSharedMaterial = OnTop(text.fontSharedMaterial);
                else graphic.material = OnTop(graphic.material);
            }
        }

        static readonly int GuiZTestMode = Shader.PropertyToID("unity_GUIZTestMode");

        void OnDestroy()
        {
            if (_wristCanvas != null) Destroy(_wristCanvas.gameObject); // it lives on the controller, not under this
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
