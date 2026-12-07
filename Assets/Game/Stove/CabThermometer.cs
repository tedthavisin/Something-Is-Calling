using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The big thermometer on the wall by the door: how warm the cab is, which is how much fire is in the stove. A good
    /// fire holds it near 68°F; as the fuel runs low it slides down, and with the fire out it falls to the cold outside.
    /// The red column, the number and the word under it all show it, so it reads from across the cab.
    /// </summary>
    public class CabThermometer : MonoBehaviour
    {
        public WoodStove stove;

        [Header("Temperature (°F)")]
        public float warmF = 68f;
        public float coldF = 18f;
        [Tooltip("Fuel at and above this keeps the cab fully warm; below it the cab cools in step.")]
        [Range(0.05f, 1f)] public float fullWarmthAt = 0.35f;
        [Tooltip("Seconds for the reading to cover most of a change (it lags the fire like a real room).")]
        [Min(0.1f)] public float responseSeconds = 25f;

        [Header("Scale")]
        public float scaleMinF = 0f;
        public float scaleMaxF = 80f;
        [Tooltip("Scaled in Y from its bottom: 0 at the bottom of the scale, 1 at the top.")]
        public Transform column;
        [Tooltip("The column and the bulb: red, or blue once it's cold.")]
        public Renderer[] liquid = new Renderer[0];
        public TextMesh readout;
        public TextMesh status;

        [Header("Colours")]
        public Color warmColor = new Color(1f, 0.55f, 0.25f);
        public Color coolColor = new Color(0.95f, 0.95f, 0.9f);
        public Color coldColor = new Color(0.45f, 0.75f, 1f);

        /// <summary>The cab's temperature now, in °F.</summary>
        public float Temperature { get; private set; }
        /// <summary>Where the temperature is heading, in °F.</summary>
        public float Target => stove == null ? warmF
            : stove.IsLit ? Mathf.Lerp(coldF, warmF, Mathf.Clamp01(stove.FireLevel / fullWarmthAt)) : coldF;

        MaterialPropertyBlock _block;
        int _shown = int.MinValue;

        void Start()
        {
            Temperature = Target;
            Apply(true);
        }

        void Update()
        {
            float k = 1f - Mathf.Exp(-Time.deltaTime / responseSeconds);
            Temperature += (Target - Temperature) * k;
            Apply(false);
        }

        /// <summary>For tests and the editor: jump straight to a temperature.</summary>
        public void Set(float fahrenheit)
        {
            Temperature = fahrenheit;
            Apply(true);
        }

        void Apply(bool force)
        {
            float fill = Mathf.InverseLerp(scaleMinF, scaleMaxF, Temperature);
            if (column != null)
            {
                var s = column.localScale;
                column.localScale = new Vector3(s.x, Mathf.Max(0.001f, fill), s.z);
            }
            int whole = Mathf.RoundToInt(Temperature);
            if (!force && whole == _shown) return;
            _shown = whole;
            var color = Temperature >= 55f ? warmColor : Temperature >= 40f ? coolColor : coldColor;
            if (readout != null)
            {
                readout.text = whole + "°F";
                readout.color = color;
            }
            if (status != null)
            {
                status.text = Temperature >= 55f ? "WARM" : Temperature >= 40f ? "COOLING\nfeed the stove" : "FREEZING\nfeed the stove";
                status.color = color;
            }
            _block ??= new MaterialPropertyBlock();
            var tint = Temperature >= 40f ? new Color(0.85f, 0.08f, 0.06f) : new Color(0.25f, 0.45f, 0.95f);
            foreach (var r in liquid)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_block);
                _block.SetColor("_BaseColor", tint);
                _block.SetColor("_EmissionColor", tint * 0.6f);
                r.SetPropertyBlock(_block);
            }
        }
    }
}
