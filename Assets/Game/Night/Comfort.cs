using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// "Stay near the stove or a light": insanity eases slowly while the player's head is close to the lit stove or to a
    /// working electric light. Light is a trade-off: it's also what draws the Echo in.
    /// </summary>
    public class Comfort : MonoBehaviour
    {
        public const string Source = "Near a light";

        [Tooltip("Insanity per second while near a light (negative calms).")]
        public float perSecond = -0.2f;
        [Min(0.1f)] public float radius = 2f;

        WoodStove[] _stoves;
        PoweredLight[] _lights;

        /// <summary>The player is near the lit stove or a lit lamp.</summary>
        public bool Comforted { get; private set; }

        void Start()
        {
            _stoves = FindObjectsByType<WoodStove>(FindObjectsSortMode.None);
            _lights = FindObjectsByType<PoweredLight>(FindObjectsSortMode.None);
        }

        void Update()
        {
            var cam = Camera.main;
            Comforted = cam != null && Near(cam.transform.position);
            if (Comforted) TaskEvents.AddInsanity(Source, perSecond * Time.deltaTime);
        }

        public bool Near(Vector3 head)
        {
            float r2 = radius * radius;
            foreach (var s in _stoves)
                if (s != null && s.IsLit && (s.transform.position - head).sqrMagnitude < r2) return true;
            if (!Power.On) return false;
            foreach (var l in _lights)
                if (l != null && l.lamp != null && (l.lamp.transform.position - head).sqrMagnitude < r2) return true;
            return false;
        }
    }
}
