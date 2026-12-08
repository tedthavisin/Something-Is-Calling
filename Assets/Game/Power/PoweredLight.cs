using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// A light (and/or glowing parts) on the generator's power: off in a blackout, flickering while the engine
    /// sputters, and stuttering on for a moment when the power comes back.
    /// </summary>
    public class PoweredLight : MonoBehaviour
    {
        public Light lamp;
        [Tooltip("Optional: drives the light's intensity; its sputter follows the engine.")]
        public LanternFlicker flicker;
        public float intensity = 1.2f;
        [Tooltip("Renderers using the glow material (bulbs, lenses, dials).")]
        public Renderer[] glowRenderers;
        public Material glowMaterial;
        [Tooltip("How long the light stutters when the power comes back.")]
        public float restoreFlickerSeconds = 1.1f;

        /// <summary>How lit it is this frame, 0 to 1 (off, sputtering, stuttering back on).</summary>
        public float Level { get; private set; }

        Material _glow;
        Color _emission, _base;
        float _seed;

        void Awake()
        {
            _seed = Random.value * 100f;
            if (lamp == null) lamp = GetComponentInChildren<Light>(true);
            if (glowMaterial == null) return;
            _glow = new Material(glowMaterial) { name = glowMaterial.name + " (powered)" };
            _emission = glowMaterial.GetColor("_EmissionColor");
            _base = glowMaterial.GetColor("_BaseColor");
            foreach (var r in glowRenderers)
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) if (mats[i] == glowMaterial) mats[i] = _glow;
                r.sharedMaterials = mats;
            }
        }

        /// <summary>Recolours the glow and the light (the trapdoor bolt's lamp: red locked, green unlocked).</summary>
        public void SetColour(Color colour, float glow)
        {
            _emission = colour * glow;
            _base = colour;
            if (lamp != null) lamp.color = colour;
            if (_glow != null) _glow.EnableKeyword("_EMISSION");
        }

        void OnDestroy()
        {
            if (_glow != null) Destroy(_glow);
        }

        void Update()
        {
            bool on = Power.On;
            float since = Time.time - Power.RestoredAt;
            if (on && since < restoreFlickerSeconds)
                on = Mathf.PerlinNoise(Time.time * 18f, _seed) > Mathf.Lerp(0.65f, 0.2f, since / restoreFlickerSeconds);

            float level = on ? 1f : 0f;
            if (lamp != null)
            {
                lamp.enabled = on;
                if (flicker != null)
                {
                    flicker.baseIntensity = intensity;
                    flicker.sputter = Power.Sputter;
                    if (on && intensity > 0f) level = lamp.intensity / intensity;
                }
                else lamp.intensity = intensity;
            }
            else if (on && Power.Sputter > 0f)
                level = Mathf.PerlinNoise(Time.time * 28f, _seed) < 0.45f * Power.Sputter ? 0.1f : 1f;

            Level = level;
            if (_glow != null)
            {
                _glow.SetColor("_EmissionColor", _emission * level);
                _glow.SetColor("_BaseColor", Color.Lerp(_base * 0.25f, _base, level));
            }
        }
    }
}
