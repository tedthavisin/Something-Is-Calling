using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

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
    /// <item><description><see cref="VrPlacement.LeftHand"/> (default): just above the left hand, always turned to face
    /// you. Raise the hand in front of you to read it, the way you'd glance at a note in your hand; no wrist turning.
    /// It is hidden the rest of the time, so nothing floats in your view. Only the bar moves to the hand; the
    /// <see cref="InsanityMeter"/> stays where it is.</description></item>
    /// <item><description><see cref="VrPlacement.ViewCorner"/>: fixed in the lower-left of the view, following the
    /// head. Also used when the rig has no left controller.</description></item>
    /// </list>
    /// <para>
    /// Either way it is drawn over the scene (<see cref="vrDrawOnTop"/>), so a wall, the controller or a held
    /// flashlight can't hide it. The mode is picked once, on the first frame a main camera exists.
    /// </para>
    /// <code>
    /// // Before the bar appears (e.g. from a comfort setting), or in the Inspector:
    /// insanityBar.vrPlacement = InsanityBar.VrPlacement.ViewCorner;  // always visible instead of above the hand
    /// insanityBar.handLift = 0.12f;                                   // higher above the hand
    /// if (insanityBar.InVR) Debug.Log("HUD is in the world");
    /// </code>
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public class InsanityBar : MonoBehaviour
    {
        /// <summary>Where the bar goes with the VR rig.</summary>
        public enum VrPlacement
        {
            /// <summary>Above the left hand, facing you; shown when you raise the hand into view.</summary>
            LeftHand,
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
        [Tooltip("Where the bar goes with the VR rig: above the left hand, shown when you raise the hand into view, or "
                 + "fixed in the lower-left of the view. Read on the first frame with a main camera.")]
        public VrPlacement vrPlacement = VrPlacement.LeftHand;
        [Tooltip("Draw the bar over the scene, so a wall, the controller or a held flashlight can't hide it.")]
        public bool vrDrawOnTop = true;

        [Header("VR: left hand")]
        [Tooltip("How far above the left hand the bar's centre floats, in metres (straight up, whichever way the hand "
                 + "is turned).")]
        public float handLift = 0.09f;
        [Tooltip("Size of one canvas pixel above the hand, in metres. 0.00035 makes the 340 px bar about 12 cm long, "
                 + "with 20 px text about 1° tall at 40 cm.")]
        public float handMetresPerPixel = 0.00035f;
        [Tooltip("The bar shows while the left hand is at most this many degrees from the middle of the view...")]
        [Range(10f, 90f)] public float handGazeAngle = 30f;
        [Tooltip("...and at most this far from the eyes, in metres (held up in front, not hanging at your side).")]
        public float handMaxDistance = 0.75f;
        [Tooltip("Seconds to fade in or out.")]
        public float handFadeTime = 0.15f;
        [Tooltip("The left controller gives a short buzz each time insanity climbs past another multiple of this, "
                 + "stronger the higher it is, so you feel it rising without looking. 0 turns it off.")]
        public float buzzEvery = 10f;

        [Header("VR: view corner")]
        [Tooltip("Where the bar's centre sits relative to the VR camera, in metres (x right, y up, z forward). "
                 + "The default puts it about 27° left of and 22° below the centre of the view, 1.2 m away, "
                 + "turned to face the eyes.")]
        public Vector3 vrOffset = new Vector3(-0.5f, -0.45f, 1f);
        [Tooltip("Size of one canvas pixel in the view corner, in metres. 0.0009 makes the 340 px bar about 0.3 m wide, "
                 + "with 20 px text about 1° tall at 1.2 m.")]
        public float vrMetresPerPixel = 0.0009f;

        /// <summary>True once the bar has moved into the world for the VR rig (above the hand or in the view corner).</summary>
        public bool InVR { get; private set; }

        /// <summary>True when the bar is above the left hand; <see cref="HandVisibility"/> says how much it shows.</summary>
        public bool OnHand => _handCanvas != null;

        /// <summary>0 (hidden) to 1 (shown): how far the hand bar has faded in. 0 when it isn't on the hand.</summary>
        public float HandVisibility => _handGroup != null ? _handGroup.alpha : 0f;

        Canvas _canvas;
        float _shown;
        float _velocity;
        Vector2 _barHome;
        bool _modeChosen;
        Camera _vrCamera;
        Canvas _handCanvas;
        HapticImpulsePlayer _haptics;
        int _buzzStep;
        CanvasGroup _handGroup;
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
            if (LookoutTower.PlayerHud.Hidden)
            {
                // the night is over: nothing on top of the ending card
                if (_canvas != null) _canvas.enabled = false;
                if (_handCanvas != null) _handCanvas.enabled = false;
                return;
            }
            if (_handCanvas != null) UpdateHand();
            if (meter == null) return;
            if (_haptics != null) BuzzWhenRising();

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
            Transform leftController = vrPlacement == VrPlacement.LeftHand ? FindLeftController(origin) : null;
            if (leftController != null) UseHand(cam, leftController, size);
            else UseViewCorner(cam, size);
            Transform buzzHand = leftController != null ? leftController : FindLeftController(origin);
            _haptics = buzzHand != null ? buzzHand.GetComponentInChildren<HapticImpulsePlayer>(true) : null;
            _buzzStep = BuzzStep();

            if (vrDrawOnTop) DrawOnTop();
            InVR = true;
        }

        int BuzzStep() => meter != null && buzzEvery > 0f ? Mathf.FloorToInt(meter.Value / buzzEvery) : 0;

        /// <summary>A short buzz in the left hand each time insanity climbs past another <see cref="buzzEvery"/>.</summary>
        void BuzzWhenRising()
        {
            int step = BuzzStep();
            if (step > _buzzStep) _haptics.SendHapticImpulse(0.25f + 0.55f * meter.Normalized, 0.12f);
            _buzzStep = step;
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
        /// hides the hand bar with it.
        /// </summary>
        static Transform FindLeftController(XROrigin origin)
        {
            var modality = origin.GetComponentInChildren<XRInputModalityManager>(true);
            GameObject left = modality != null ? modality.leftController : null;
            return left != null ? left.transform : null;
        }

        /// <summary>
        /// Moves the bar onto its own small world-space canvas that rides with the left controller. The HUD's own
        /// canvas has nothing left to draw, so it is turned off: still one canvas drawing, and the
        /// <see cref="InsanityMeter"/> on this object stays put. <see cref="UpdateHand"/> places it every frame.
        /// </summary>
        void UseHand(Camera cam, Transform leftController, Vector2 size)
        {
            var hand = new GameObject("Insanity Hand Bar", typeof(RectTransform));
            hand.layer = gameObject.layer;
            _handCanvas = hand.AddComponent<Canvas>();
            _handCanvas.renderMode = RenderMode.WorldSpace;
            _handCanvas.worldCamera = cam;
            _handCanvas.sortingOrder = _canvas.sortingOrder;
            _handGroup = hand.AddComponent<CanvasGroup>();
            _handGroup.alpha = 0f;
            _handGroup.interactable = false;
            _handGroup.blocksRaycasts = false;
            _handCanvas.enabled = false;

            var rt = (RectTransform)hand.transform;
            // Under the controller, so it follows the hand and goes when the controller loses tracking.
            rt.SetParent(leftController, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.localScale = Vector3.one * handMetresPerPixel;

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
        /// Holds the bar <see cref="handLift"/> straight above the left hand, upright and turned to face the eyes, and
        /// fades it in while the hand is held up in view (near the middle of the view and within
        /// <see cref="handMaxDistance"/>), out otherwise. A fully faded-out bar's canvas is turned off, so it costs
        /// nothing while hidden.
        /// </summary>
        void UpdateHand()
        {
            if (_vrCamera == null) return;
            Transform panel = _handCanvas.transform;
            Transform hand = panel.parent;
            Transform eyes = _vrCamera.transform;
            Vector3 up = hand.parent != null ? hand.parent.up : Vector3.up;   // the rig's up

            Vector3 toHand = hand.position - eyes.position;
            bool looking = Vector3.Angle(eyes.forward, toHand) <= handGazeAngle && toHand.magnitude <= handMaxDistance;
            float target = looking ? 1f : 0f;
            _handGroup.alpha = Mathf.MoveTowards(_handGroup.alpha, target,
                Time.unscaledDeltaTime / Mathf.Max(0.01f, handFadeTime));
            _handCanvas.enabled = _handGroup.alpha > 0f;
            if (!_handCanvas.enabled) return;

            panel.position = hand.position + up * handLift;
            Vector3 away = Vector3.ProjectOnPlane(panel.position - eyes.position, up);
            if (away.sqrMagnitude > 1e-6f) panel.rotation = Quaternion.LookRotation(away, up);   // canvas faces -forward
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
            if (_handCanvas != null) Destroy(_handCanvas.gameObject); // it lives on the controller, not under this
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
