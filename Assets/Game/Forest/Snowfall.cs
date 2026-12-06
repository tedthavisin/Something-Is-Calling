using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Snow falling around the player through the night: light at midnight, heavy around 3 AM, clearing before dawn
    /// (<see cref="rateByHour"/>). The flakes drift with the wind's gusts (<see cref="AmbienceDirector.Gust"/>) and stop
    /// on whatever they land on, so none fall inside the cab. One particle system, built here, that follows the camera.
    /// </summary>
    public class Snowfall : MonoBehaviour
    {
        public NightClock clock;
        [Tooltip("The wind to drift with. Found in the scene if empty.")]
        public AmbienceDirector ambience;
        [Tooltip("Flake material: a soft round particle (Particles/Unlit), e.g. M_BreathPuff.")]
        public Material flakeMaterial;

        [Tooltip("Flakes a second, by hour of the day.")]
        public AnimationCurve rateByHour = Curve((0f, 40f), (1.5f, 90f), (2.8f, 420f), (3.6f, 380f), (4.6f, 110f), (5.5f, 0f));
        [Tooltip("Scales the whole curve (0 turns the snow off).")]
        [Min(0f)] public float intensity = 1f;
        [Tooltip("Size of the box the flakes start in, centred above the player.")]
        public Vector3 area = new Vector3(36f, 1f, 36f);
        public float height = 10f;
        public Vector2 flakeSize = new Vector2(0.025f, 0.06f);
        public Vector2 fallSpeed = new Vector2(0.9f, 1.5f);
        [Tooltip("Direction the wind blows toward (degrees around).")]
        public float windHeading = 60f;
        [Tooltip("Sideways drift in a calm and in the strongest gust, m/s.")]
        public Vector2 drift = new Vector2(0.3f, 2.6f);
        [Range(0.1f, 1f)] public float flakeBrightness = 0.75f;
        [Min(100)] public int maxFlakes = 1800;

        /// <summary>Flakes a second right now.</summary>
        public float Rate { get; private set; }

        ParticleSystem _ps;

        void Start()
        {
            if (clock == null) clock = NightClock.Instance;
            if (ambience == null) ambience = FindAnyObjectByType<AmbienceDirector>();

            _ps = gameObject.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 10f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 11f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(flakeSize.x, flakeSize.y);
            main.startColor = new Color(flakeBrightness, flakeBrightness, flakeBrightness * 1.05f, 0.9f);
            main.maxParticles = maxFlakes;
            main.gravityModifier = 0f;

            var shape = _ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = area;

            var vel = _ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            // all three axes in the same mode (two constants), or Unity complains
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(-fallSpeed.y, -fallSpeed.x);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var noise = _ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.2f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var collision = _ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.Low;
            collision.lifetimeLoss = 1f; // gone when it lands
            collision.radiusScale = 0.5f;

            var renderer = GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = flakeMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            _ps.Play();
        }

        void LateUpdate()
        {
            if (_ps == null) return;
            var cam = Camera.main;
            if (cam != null) transform.position = cam.transform.position + Vector3.up * height;
            transform.rotation = Quaternion.identity;

            float hour = clock != null ? clock.startHour + clock.Elapsed / clock.nightLength * clock.nightHours : 0f;
            Rate = Mathf.Max(0f, rateByHour.Evaluate(hour)) * intensity;
            var emission = _ps.emission;
            emission.rateOverTime = Rate;

            float gust = ambience != null ? ambience.Gust : 0.4f;
            float speed = Mathf.Lerp(drift.x, drift.y, gust);
            Vector3 dir = Quaternion.Euler(0f, windHeading, 0f) * Vector3.forward;
            var vel = _ps.velocityOverLifetime;
            vel.x = new ParticleSystem.MinMaxCurve(dir.x * speed * 0.8f, dir.x * speed);
            vel.z = new ParticleSystem.MinMaxCurve(dir.z * speed * 0.8f, dir.z * speed);
        }

        static AnimationCurve Curve(params (float hour, float value)[] keys)
        {
            var c = new AnimationCurve();
            foreach (var k in keys) c.AddKey(k.hour, k.value);
            for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f);
            return c;
        }
    }
}
