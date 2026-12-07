using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// A row of small LEDs on top of the flashlight, near the tail, showing what's left in its
    /// <see cref="FlashlightBattery"/>: one LED per fifth, green, turning red once the beam starts to dim and blinking
    /// when it's nearly flat. On a powered charger the next LED blinks green while it fills.
    /// It reads the same on the desktop and in VR: look at the flashlight in your hand.
    /// The LEDs are built when the game starts, as children of the flashlight with no colliders.
    /// </summary>
    [RequireComponent(typeof(FlashlightBattery))]
    public class FlashlightBatteryMeter : MonoBehaviour
    {
        [Min(1)] public int segments = 5;
        public Material ledOn;
        public Material ledOff;
        [Tooltip("Used instead of ledOn once the battery is below its dimBelow (the beam starts to fade).")]
        public Material ledLow;

        [Header("Placement (flashlight space, metres)")]
        [Tooltip("Centre of the row: on top of the body, towards the tail.")]
        public Vector3 rowCentre = new Vector3(0f, 0.0295f, -0.035f);
        [Tooltip("Size of one LED.")]
        public Vector3 ledSize = new Vector3(0.010f, 0.004f, 0.007f);
        [Tooltip("Gap between LEDs.")]
        public float gap = 0.003f;

        [Tooltip("Below this charge the LEDs blink.")]
        [Range(0f, 0.5f)] public float blinkBelow = 0.1f;

        FlashlightBattery _battery;
        Renderer[] _leds;

        /// <summary>How many LEDs are lit now (the blinking one counts while it's on).</summary>
        public int Lit { get; private set; }

        void Awake()
        {
            _battery = GetComponent<FlashlightBattery>();
            Build();
        }

        void Build()
        {
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            _leds = new Renderer[segments];
            float step = ledSize.z + gap;
            float first = -(segments - 1) * step * 0.5f;
            var row = new GameObject("Battery Meter").transform;
            row.SetParent(transform, false);
            row.localPosition = rowCentre;
            for (int i = 0; i < segments; i++)
            {
                var led = new GameObject("LED " + (i + 1));
                led.transform.SetParent(row, false);
                // LED 1 is at the tail end, so the row fills towards the lens
                led.transform.localPosition = new Vector3(0f, 0f, first + i * step);
                led.transform.localScale = ledSize;
                led.AddComponent<MeshFilter>().sharedMesh = cube;
                var r = led.AddComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.sharedMaterial = ledOff;
                _leds[i] = r;
            }
        }

        void Update()
        {
            float charge = _battery.charge;
            int full = Mathf.Clamp(Mathf.CeilToInt(charge * segments - 0.001f), 0, segments);
            bool blinkOn = Mathf.Repeat(Time.time, 1f) < 0.5f;
            bool low = charge < _battery.dimBelow;
            Material on = low && ledLow != null ? ledLow : ledOn;

            int lit = full;
            if (_battery.Charging)
            {
                on = ledOn;
                if (full < segments && blinkOn) lit = full + 1;                 // filling: the next one blinks
            }
            else if (charge < blinkBelow && !blinkOn) lit = 0;                  // nearly flat: blink

            Lit = lit;
            for (int i = 0; i < _leds.Length; i++)
            {
                Material m = i < lit ? on : ledOff;
                if (_leds[i].sharedMaterial != m) _leds[i].sharedMaterial = m;
            }
        }
    }
}
