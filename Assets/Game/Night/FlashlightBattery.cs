using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The flashlight's battery: about three minutes of light from full, dimming in the last fifth and dead at empty. It
    /// charges on its charger, but only while the generator runs (Ruth's 4 AM call).
    /// </summary>
    [RequireComponent(typeof(Flashlight))]
    public class FlashlightBattery : MonoBehaviour
    {
        [Range(0f, 1f)] public float charge = 1f;
        [Min(1f)] public float lightSeconds = 180f;
        [Tooltip("Seconds on a powered charger from empty to full.")]
        [Min(1f)] public float chargeSeconds = 60f;
        [Range(0f, 1f)] public float dimBelow = 0.2f;
        [Tooltip("Below this it won't switch on (a few seconds of light).")]
        [Range(0f, 0.2f)] public float switchOnAbove = 0.03f;
        public FlashlightCharger charger;

        Flashlight _light;
        float _fullIntensity;
        bool _warned;

        public bool Charging => charger != null && charger.Docked == _light && Power.On;
        public bool Empty => charge <= 0f;
        /// <summary>Too flat to switch on.</summary>
        public bool Flat => charge < switchOnAbove;

        void Awake()
        {
            _light = GetComponent<Flashlight>();
            if (_light.beam != null) _fullIntensity = _light.beam.intensity;
            // a flat battery won't switch on
            _light.onSwitched.AddListener(on => { if (on && Flat) _light.SetOn(false); });
            if (charger == null) charger = FindAnyObjectByType<FlashlightCharger>();
        }

        void Update()
        {
            if (_light.IsOn) charge = Mathf.Max(0f, charge - Time.deltaTime / lightSeconds);
            else if (Charging) charge = Mathf.Min(1f, charge + Time.deltaTime / chargeSeconds);
            if (_light.IsOn && Empty) _light.SetOn(false);
            if (_light.beam != null) _light.beam.intensity = _fullIntensity * Mathf.Clamp01(charge / dimBelow * 0.7f + 0.3f);
            if (!_warned && charge < 0.3f && NightDirector.Instance != null)
            {
                _warned = true;   // the flashlight's call comes early once it's running low
                NightDirector.Instance.Trigger(NightTask.Flashlight);
            }
        }
    }
}
