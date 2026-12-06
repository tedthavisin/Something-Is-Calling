using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>Writes the compass directions round the walls of the cab, above the windows. +Z is north.</summary>
    public class CompassLabels : MonoBehaviour
    {
        public Transform cabCentre;
        public float floorHeight = 30.5f;
        public float wallDistance = 3.46f;
        public float height = 2.4f;
        [Tooltip("Uses SomethingIsCalling/WorldText, so labels are hidden behind walls.")]
        public Material textMaterial;
        public Color color = new Color(0.85f, 0.75f, 0.55f);

        Material _material;
        Font _font;

        void Start()
        {
            if (cabCentre == null || textMaterial == null) return;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _material = new Material(textMaterial);
            string[] names = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            for (int i = 0; i < names.Length; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                bool corner = i % 2 == 1;
                // walls are a square: reach the wall along an axis, and just short of the corner on a diagonal
                float reach = corner ? (wallDistance - 0.12f) * 1.4142f : wallDistance;
                var go = new GameObject("Compass " + names[i]);
                go.transform.SetParent(transform, false);
                var p = cabCentre.position + dir * reach;
                p.y = floorHeight + height;
                go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(dir));
                var text = go.AddComponent<TextMesh>();
                text.font = _font;
                text.fontSize = 96;
                text.characterSize = 0.018f;
                text.anchor = TextAnchor.MiddleCenter;
                text.color = color;
                text.text = names[i];
                go.GetComponent<MeshRenderer>().sharedMaterial = _material;
            }
            Refresh(_font);
            Font.textureRebuilt += Refresh;
        }

        void OnDestroy()
        {
            Font.textureRebuilt -= Refresh;
            if (_material != null) Destroy(_material);
        }

        void Refresh(Font font)
        {
            if (font == _font && _material != null) _material.mainTexture = font.material.mainTexture;
        }
    }
}
