using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>Keeps a TextMesh using a depth-tested material pointed at its font's current texture.</summary>
    [RequireComponent(typeof(TextMesh), typeof(MeshRenderer))]
    public class WorldLabel : MonoBehaviour
    {
        Material _material;
        TextMesh _text;

        void OnEnable()
        {
            _text = GetComponent<TextMesh>();
            var renderer = GetComponent<MeshRenderer>();
            if (_material == null) _material = renderer.material;
            Font.textureRebuilt += Refresh;
            Refresh(_text.font);
        }

        void OnDisable() => Font.textureRebuilt -= Refresh;

        void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }

        void Refresh(Font font)
        {
            if (font != null && font == _text.font) _material.mainTexture = font.material.mainTexture;
        }
    }
}
