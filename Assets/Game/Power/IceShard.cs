using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>A knocked-off piece of ice: tumbles, then shrinks away.</summary>
    public class IceShard : MonoBehaviour
    {
        public float life = 3f;
        float _born;
        Vector3 _scale;

        void Start()
        {
            _born = Time.time;
            _scale = transform.localScale;
        }

        void Update()
        {
            float left = life - (Time.time - _born);
            if (left <= 0f) { Destroy(gameObject); return; }
            if (left < 0.6f) transform.localScale = _scale * (left / 0.6f);
        }
    }
}
