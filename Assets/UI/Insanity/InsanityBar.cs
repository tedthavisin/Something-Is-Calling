using TMPro;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Draws an <see cref="InsanityMeter"/> as a bar in the lower-left of the view. On a flat screen it is a normal
    /// overlay HUD; when the camera renders in stereo (a headset or the Meta XR Simulator) the canvas becomes a small
    /// world-space panel riding in front of the camera, because overlay UI isn't drawn in a headset.
    /// The bar eases toward the value, shifts from bone to blood red, and shakes and flickers when insanity is high.
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public class InsanityBar : MonoBehaviour
    {
        public InsanityMeter meter;

        [Header("Parts")]
        public RectTransform bar;
        public RectTransform fill;
        public UnityEngine.UI.Image fillImage;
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
        [Tooltip("Where the panel sits relative to the camera in VR (metres).")]
        public Vector3 vrOffset = new Vector3(0f, -0.05f, 0.55f);
        public float vrMetresPerPixel = 0.0004f;

        Canvas _canvas;
        float _shown;
        float _velocity;
        Vector2 _barHome;
        bool _modeChosen;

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
            if (cam == null) return; // the player may not be active yet
            _modeChosen = true;
            if (!cam.stereoEnabled) return; // stays a screen overlay

            _canvas.renderMode = RenderMode.WorldSpace;
            _canvas.worldCamera = cam;
            var rt = (RectTransform)transform;
            rt.SetParent(cam.transform, false);
            rt.sizeDelta = new Vector2(900f, 500f);
            rt.localPosition = vrOffset;
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one * vrMetresPerPixel;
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
