using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The player's breath fogging in the cold: a soft puff from just below the eyes every few seconds. Outside it's
    /// always cold. In the cab it follows the stove (<see cref="WoodStove.Warmth"/>), so it shows once the fire has been
    /// out a while and fades again after it's relit. Follows whichever camera is the main one (desktop or VR).
    /// The puffs are emitted by this script; the particle system only draws and moves them.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class ColdBreath : MonoBehaviour
    {
        [Tooltip("Empty = found in the scene.")]
        public WoodStove stove;
        float _nextFind;
        [Tooltip("The cab's floor centre (the tower's Markers/CabCentre). Empty = found by name.")]
        public Transform cabCentre;
        [Tooltip("Half the cab's width and depth, and its height, in metres: inside this box the stove keeps you warm.")]
        public Vector3 cabSize = new Vector3(3.6f, 2.9f, 3.6f);

        [Tooltip("Where the mouth is, relative to the eyes.")]
        public Vector3 mouthOffset = new Vector3(0f, -0.085f, 0.06f);
        [Tooltip("Seconds from one breath to the next, x..y.")]
        public Vector2 breathEvery = new Vector2(3.4f, 4.6f);
        [Tooltip("Seconds each breath out lasts.")]
        public float exhaleTime = 0.75f;
        public float puffsPerSecond = 18f;
        [Tooltip("How fast the breath leaves the mouth (m/s).")]
        public float speed = 0.38f;
        [Tooltip("Breath shows once it's at least this cold (0..1).")]
        [Range(0f, 1f)] public float showAbove = 0.35f;
        public Color colour = new Color(0.78f, 0.8f, 0.84f, 0.2f);

        /// <summary>How cold it is where the player stands, 0 (warm) .. 1 (freezing).</summary>
        public float Cold { get; private set; }

        ParticleSystem _ps;
        float _nextBreath, _exhaleEnd, _carry;

        void Awake()
        {
            _ps = GetComponent<ParticleSystem>();
            var main = _ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = true;
            main.loop = true;
            main.maxParticles = 200;
            var emission = _ps.emission;
            emission.enabled = false;          // the script emits each puff
            if (cabCentre == null)
            {
                var m = GameObject.Find("CabCentre");
                if (m != null) cabCentre = m.transform;
            }
            _nextBreath = Time.time + Random.Range(0.5f, breathEvery.y);
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (stove == null && Time.time >= _nextFind)
            {
                stove = FindAnyObjectByType<WoodStove>();
                _nextFind = Time.time + 2f;
            }
            Transform eye = cam.transform;
            Vector3 mouth = eye.TransformPoint(mouthOffset);
            transform.SetPositionAndRotation(mouth, eye.rotation);

            float target = InCab(eye.position) ? (stove != null ? 1f - stove.Warmth : 0f) : 1f;
            Cold = Mathf.MoveTowards(Cold, target, Time.deltaTime / 3f);

            if (Time.time >= _nextBreath)
            {
                _exhaleEnd = Time.time + exhaleTime;
                _nextBreath = Time.time + Random.Range(breathEvery.x, breathEvery.y);
            }
            float strength = Mathf.InverseLerp(showAbove, 1f, Cold);
            if (Time.time >= _exhaleEnd || strength <= 0f) { _carry = 0f; return; }

            // a breath out swells then trails off
            float u = 1f - (_exhaleEnd - Time.time) / exhaleTime;
            float envelope = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
            _carry += puffsPerSecond * Time.deltaTime;
            Vector3 forward = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.5f) forward = eye.forward;
            Vector3 dir = (eye.forward * 0.6f + forward * 0.4f - Vector3.up * 0.25f).normalized;
            while (_carry >= 1f)
            {
                _carry -= 1f;
                var p = new ParticleSystem.EmitParams
                {
                    position = mouth + Random.insideUnitSphere * 0.012f,
                    velocity = dir * speed * Random.Range(0.6f, 1.2f) + Random.insideUnitSphere * 0.05f,
                    startSize = Random.Range(0.04f, 0.07f),
                    startLifetime = Random.Range(1.3f, 2.1f),
                    rotation = Random.Range(0f, 360f),
                    angularVelocity = Random.Range(-40f, 40f),
                    startColor = new Color(colour.r, colour.g, colour.b, colour.a * strength * envelope),
                };
                _ps.Emit(p, 1);
            }
        }

        bool InCab(Vector3 p)
        {
            if (cabCentre == null) return false;
            Vector3 d = cabCentre.InverseTransformPoint(p);
            return Mathf.Abs(d.x) < cabSize.x && Mathf.Abs(d.z) < cabSize.z && d.y > -0.3f && d.y < cabSize.y;
        }
    }
}
