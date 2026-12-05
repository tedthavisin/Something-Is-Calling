using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Procedural life layered on top of whatever the Animator is playing (idle, walk or run): slow breathing,
    /// a head that slowly follows the player, sudden wrong-angled head tilts, a jaw that works open and shut,
    /// and eyes that faintly pulse. It fades out while the eat animation plays so that clip has full control.
    /// </summary>
    public class SkinwalkerIdle : MonoBehaviour
    {
        [Header("Rig (filled in by the builder)")]
        public Animator animator;
        public Transform spine;
        public Transform neck;
        public Transform head;
        public Transform jaw;
        public Transform armL;
        public Transform armR;
        [Tooltip("Cheek-skin slats that open with the jaw, and how much of the jaw angle each follows.")]
        public Transform[] webs;
        public float[] webFractions;
        public Renderer eyeRenderer;
        public Light eyeLight;

        [Header("Eyes")]
        [ColorUsage(false, true)] public Color eyeColor = new Color(1f, 0.7f, 0.3f) * 1.3f;
        [Range(0f, 1f)] public float eyePulse = 0.18f;
        public float eyeLightIntensity = 0.03f;

        [Header("Watching")]
        [Tooltip("Turn the head toward the main camera. Off = it stares straight ahead.")]
        public bool watchPlayer = true;
        public float maxYaw = 70f;
        public float maxPitch = 35f;
        [Tooltip("How fast the head turns to follow you. Low is creepier.")]
        public float turnSpeed = 0.8f;

        [Header("Twitches")]
        public Vector2 twitchInterval = new Vector2(3f, 9f);
        public Vector2 twitchTilt = new Vector2(18f, 38f);

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        Quaternion _spine0, _neck0, _head0, _jaw0, _armL0, _armR0;
        Quaternion[] _web0;
        Quaternion _look = Quaternion.identity;
        float _tilt, _tiltTarget, _nextTwitch, _twitchEnd, _seed, _weight = 1f;
        MaterialPropertyBlock _mpb;

        void Awake()
        {
            _seed = Random.value * 100f;
            if (spine) _spine0 = spine.localRotation;
            if (neck) _neck0 = neck.localRotation;
            if (head) _head0 = head.localRotation;
            if (jaw) _jaw0 = jaw.localRotation;
            if (armL) _armL0 = armL.localRotation;
            if (armR) _armR0 = armR.localRotation;
            if (webs != null)
            {
                _web0 = new Quaternion[webs.Length];
                for (int i = 0; i < webs.Length; i++) if (webs[i]) _web0[i] = webs[i].localRotation;
            }
            _mpb = new MaterialPropertyBlock();
            _nextTwitch = Time.time + Random.Range(twitchInterval.x, twitchInterval.y);
        }

        // LateUpdate runs after the Animator has posed the rig this frame, so these offsets ride on top of it.
        void LateUpdate()
        {
            float t = Time.time;
            bool animated = animator && animator.isActiveAndEnabled && animator.runtimeAnimatorController;
            bool eating = animated && (animator.GetCurrentAnimatorStateInfo(0).IsTag("Eat") ||
                                       (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsTag("Eat")));
            _weight = Mathf.MoveTowards(_weight, eating ? 0f : 1f, Time.deltaTime * 4f);

            // Without an Animator nothing resets the pose each frame, so build on the rest pose instead.
            Quaternion Base(Transform tr, Quaternion rest) => animated ? tr.localRotation : rest;

            // Slow, deep, slightly uneven breathing.
            float breath = (Mathf.Sin(t * 1.45f) + 0.3f * Mathf.Sin(t * 0.53f + _seed)) * _weight;
            if (spine) spine.localRotation = Base(spine, _spine0) * Quaternion.Euler(-breath * 1.3f, 0f, 0f);
            if (neck) neck.localRotation = Base(neck, _neck0) * Quaternion.Euler(breath * 1.6f, 0f, 0f);

            // Long arms sway a little, never quite in sync.
            if (armL) armL.localRotation = Base(armL, _armL0) * Quaternion.Euler(Mathf.Sin(t * 0.61f + _seed) * 2.5f * _weight, 0f, -Mathf.Sin(t * 0.43f) * 1.5f * _weight);
            if (armR) armR.localRotation = Base(armR, _armR0) * Quaternion.Euler(Mathf.Sin(t * 0.57f + _seed + 2f) * 2.5f * _weight, 0f, Mathf.Sin(t * 0.47f + 1f) * 1.5f * _weight);

            // Jaw hangs slightly open and works as it breathes; the cheek webbing follows.
            float open = (7f + 6f * Mathf.Max(0f, Mathf.Sin(t * 0.9f + _seed)) + 2f * Mathf.PerlinNoise(t * 3f, _seed)) * _weight;
            if (jaw) jaw.localRotation = Base(jaw, _jaw0) * Quaternion.Euler(open, 0f, 0f);
            if (webs != null && webFractions != null && _web0 != null)
                for (int i = 0; i < webs.Length && i < webFractions.Length; i++)
                    if (webs[i]) webs[i].localRotation = Base(webs[i], _web0[i]) * Quaternion.Euler(open * webFractions[i], 0f, 0f);

            UpdateHead(t, animated);
            UpdateEyes(t);
        }

        void UpdateHead(float t, bool animated)
        {
            if (!head) return;

            Quaternion target;
            Camera cam = watchPlayer ? Camera.main : null;
            if (cam && head.parent)
            {
                Vector3 d = head.parent.InverseTransformDirection(cam.transform.position - head.position);
                float yaw = Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -maxYaw, maxYaw);
                float pitch = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -maxPitch, maxPitch);
                target = Quaternion.Euler(pitch, yaw, 0f);
            }
            else
            {
                target = Quaternion.Euler((Mathf.PerlinNoise(t * 0.1f, _seed) - 0.5f) * 20f,
                                          (Mathf.PerlinNoise(_seed, t * 0.08f) - 0.5f) * 80f, 0f);
            }
            _look = Quaternion.Slerp(_look, target, 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));

            // Every few seconds the head snaps to a wrong angle, holds, then snaps back.
            if (t >= _nextTwitch)
            {
                _tiltTarget = Random.Range(twitchTilt.x, twitchTilt.y) * (Random.value < 0.5f ? -1f : 1f);
                _twitchEnd = t + Random.Range(0.5f, 2.2f);
                _nextTwitch = _twitchEnd + Random.Range(twitchInterval.x, twitchInterval.y);
            }
            if (t >= _twitchEnd) _tiltTarget = 0f;
            _tilt = Mathf.Lerp(_tilt, _tiltTarget, 1f - Mathf.Exp(-22f * Time.deltaTime));

            float tremor = (Mathf.PerlinNoise(t * 9f, _seed + 5f) - 0.5f) * 1.5f;
            Quaternion offset = Quaternion.Slerp(Quaternion.identity, _look * Quaternion.Euler(tremor, 0f, _tilt), _weight);
            head.localRotation = (animated ? head.localRotation : _head0) * offset;
        }

        void UpdateEyes(float t)
        {
            float k = 1f - eyePulse + eyePulse * (0.6f * Mathf.PerlinNoise(t * 0.7f, _seed + 9f) + 0.4f * (0.5f + 0.5f * Mathf.Sin(t * 1.45f)));
            if (eyeRenderer)
            {
                eyeRenderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionId, eyeColor * k);
                eyeRenderer.SetPropertyBlock(_mpb);
            }
            if (eyeLight) eyeLight.intensity = eyeLightIntensity * k;
        }
    }
}
