using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Shooting stars. Real ones now and then through the night: a quick streak across the sky, gone in a second.
    /// That teaches the player what a meteor looks like, so the fake one reads as wrong.
    /// <para>
    /// <b>The fake</b> (once a night, from <see cref="fakeWindow"/>.x, if insanity has reached
    /// <see cref="fakeFromInsanity"/>): it's too slow, it curves down into the forest instead of burning out, and it
    /// keeps glowing where it fell. It's the Echo's: it's a lure (<see cref="Lure.Out"/>), so going out on the catwalk
    /// to look while it glows brings the Echo up the stairs.
    /// </para>
    /// </summary>
    public class Meteors : MonoBehaviour
    {
        public SkyCycle sky;
        [Tooltip("No meteors while a cloud covers the sky.")]
        public MoonClouds clouds;
        [Tooltip("Falls back to InsanityMeter.Instance.")]
        public InsanityMeter insanity;
        [Tooltip("Additive streak material (Shaders/SkyStreak).")]
        public Material streakMaterial;
        [Tooltip("Glow where the fake lands (Shaders/SkyDisc).")]
        public Material glowMaterial;

        [Header("Real meteors")]
        [Tooltip("Hour of the day of the first one (0.4 is about 12:24 AM).")]
        public float firstAt = 0.4f;
        [Tooltip("Seconds between meteors.")]
        public Vector2 every = new Vector2(100f, 240f);
        [Tooltip("How far out the streaks are drawn. Keep it inside the camera's far clip (260 m).")]
        public float distance = 230f;
        public Color realColor = new Color(0.8f, 0.9f, 1f) * 2.2f;

        [Header("The fake")]
        [Tooltip("Hours of the day it can come in (2.5 = 2:30 AM).")]
        public Vector2 fakeWindow = new Vector2(2.5f, 4.5f);
        [Tooltip("Insanity it needs (34 is Mid).")]
        public float fakeFromInsanity = 34f;
        [Tooltip("Seconds it takes to fall: slower than any real one.")]
        public float fakeFall = 2.6f;
        [Tooltip("How far from the tower it lands, in metres.")]
        public Vector2 landAt = new Vector2(90f, 160f);
        [Tooltip("Seconds it glows where it fell (the lure lasts as long as the Echo's lure window).")]
        public float glowFor = 25f;
        public float glowSize = 7f;
        public Color glowColor = new Color(1f, 0.45f, 0.15f) * 2.5f;

        LineRenderer _line;
        Transform _glow;
        Renderer _glowRenderer;
        MaterialPropertyBlock _block;
        Transform _cab;

        Vector3 _p0, _p1, _p2;
        float _flightStart = -1f, _flightTime, _tail, _glowStart = -1f, _next = -1f, _fakeAt;
        bool _flightIsFake, _fakeDone;

        static readonly int ColorId = Shader.PropertyToID("_Color");

        void Start()
        {
            if (sky == null) sky = GetComponent<SkyCycle>();
            if (clouds == null) clouds = GetComponent<MoonClouds>();
            var c = GameObject.Find("CabCentre");
            _cab = c != null ? c.transform : null;
            _block = new MaterialPropertyBlock();

            var lineGo = new GameObject("Meteor");
            lineGo.transform.SetParent(transform, false);
            _line = lineGo.AddComponent<LineRenderer>();
            _line.useWorldSpace = true;
            _line.positionCount = 2;
            _line.textureMode = LineTextureMode.Stretch;
            _line.widthMultiplier = 1.1f;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _line.receiveShadows = false;
            _line.sharedMaterial = streakMaterial;
            _line.enabled = false;

            if (glowMaterial != null)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
                g.name = "Fallen star";
                Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(transform, false);
                g.transform.localScale = Vector3.one * glowSize;
                _glowRenderer = g.GetComponent<Renderer>();
                _glowRenderer.sharedMaterial = glowMaterial;
                _glowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _glow = g.transform;
                g.SetActive(false);
            }

            _fakeAt = Random.Range(fakeWindow.x, Mathf.Lerp(fakeWindow.x, fakeWindow.y, 0.6f));
        }

        void Update()
        {
            if (sky == null || streakMaterial == null) return;
            if (insanity == null) insanity = InsanityMeter.Instance;
            var cam = Camera.main;
            if (cam == null) return;
            float hour = sky.TimeOfDay;
            bool dark = sky.Daylight < 0.25f && (clouds == null || !clouds.Overcast);

            if (_flightStart < 0f && dark)
            {
                bool fakeReady = !_fakeDone && hour >= _fakeAt && hour <= fakeWindow.y
                                 && insanity != null && insanity.Value >= fakeFromInsanity
                                 && (Echo.Instance == null || Echo.Instance.Now == Echo.State.Prowling);
                if (fakeReady) LaunchFake(cam);
                else if (hour >= firstAt && (_next < 0f || Time.time >= _next)) LaunchReal(cam);
            }

            if (_flightStart >= 0f) Fly();
            if (_glowStart >= 0f) Glow(cam);
        }

        // ------------------------------------------------------------------ flights

        void LaunchReal(Camera cam)
        {
            _next = Time.time + Random.Range(every.x, every.y);
            Vector3 eye = cam.transform.position;
            float yaw = Yaw(cam) + Random.Range(-70f, 70f);
            float elev = Random.Range(28f, 60f);
            float across = Random.Range(14f, 28f) * (Random.value < 0.5f ? -1f : 1f);
            float drop = Random.Range(6f, 16f);
            _p0 = eye + Dir(elev, yaw) * distance;
            _p2 = eye + Dir(elev - drop, yaw + across) * distance;
            _p1 = eye + Dir(elev - drop * 0.4f, yaw + across * 0.5f) * distance;
            Begin(Random.Range(0.55f, 1.1f), 0.22f, false);
        }

        void LaunchFake(Camera cam)
        {
            _fakeDone = true;
            Vector3 eye = cam.transform.position;
            Vector3 centre = _cab != null ? _cab.position : eye;
            float yaw = Yaw(cam) + Random.Range(-35f, 35f);
            Vector3 flat = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 land = centre + flat * Random.Range(landAt.x, landAt.y);
            land.y = Ground(land, centre.y - 30f) + 1.5f;
            _p0 = eye + Dir(Random.Range(32f, 45f), yaw + Random.Range(-25f, 25f)) * distance;
            _p1 = eye + Dir(14f, yaw) * (distance * 0.85f);
            _p2 = land;
            Begin(fakeFall, 0.16f, true);
            Debug.Log("[Sky] A star is falling into the forest (the Echo's).");
        }

        void Begin(float seconds, float tail, bool fake)
        {
            _flightStart = Time.time;
            _flightTime = seconds;
            _tail = tail;
            _flightIsFake = fake;
            _line.enabled = true;
        }

        void Fly()
        {
            float k = (Time.time - _flightStart) / _flightTime;
            if (_flightIsFake) k = k * k * 0.35f + k * 0.65f; // it gathers speed as it comes down
            if (k >= 1f)
            {
                _line.enabled = false;
                _flightStart = -1f;
                if (_flightIsFake) Land();
                return;
            }
            Vector3 head = Bezier(k), tail = Bezier(Mathf.Max(0f, k - _tail));
            _line.SetPosition(0, tail);
            _line.SetPosition(1, head);
            // real ones flare and fade; the fake reddens as it falls
            float fade = _flightIsFake ? 1f : Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI);
            Color c = _flightIsFake ? Color.Lerp(realColor, glowColor, k) : realColor;
            c.a = Mathf.Clamp01(0.35f + fade);
            _line.startColor = c;
            _line.endColor = c;
        }

        void Land()
        {
            if (_glow != null)
            {
                _glow.position = _p2;
                _glow.gameObject.SetActive(true);
                _glowStart = Time.time;
            }
            if (Echo.Instance != null) Echo.Instance.Lured(Lure.Out);
        }

        void Glow(Camera cam)
        {
            float t = Time.time - _glowStart;
            if (t >= glowFor || _glow == null)
            {
                if (_glow != null) _glow.gameObject.SetActive(false);
                _glowStart = -1f;
                return;
            }
            _glow.rotation = Quaternion.LookRotation(_glow.position - cam.transform.position);
            float fade = Mathf.Clamp01(t / 0.4f) * Mathf.Clamp01((glowFor - t) / 6f);
            float pulse = 0.75f + 0.15f * Mathf.Sin(t * 2.3f) + 0.1f * Mathf.Sin(t * 7.9f);
            _glowRenderer.GetPropertyBlock(_block);
            _block.SetColor(ColorId, glowColor * (fade * pulse));
            _glowRenderer.SetPropertyBlock(_block);
        }

        // ------------------------------------------------------------------ helpers

        Vector3 Bezier(float k)
        {
            float u = 1f - k;
            return u * u * _p0 + 2f * u * k * _p1 + k * k * _p2;
        }

        static float Yaw(Camera cam)
        {
            Vector3 f = cam.transform.forward;
            return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }

        static Vector3 Dir(float elevation, float yaw) => Quaternion.Euler(-elevation, yaw, 0f) * Vector3.forward;

        static float Ground(Vector3 p, float fallback)
        {
            var terrain = Terrain.activeTerrain;
            return terrain != null ? terrain.SampleHeight(p) + terrain.transform.position.y : fallback;
        }

        /// <summary>Sends the fake now (testing).</summary>
        [ContextMenu("Drop the fake meteor now")]
        public void DropFakeNow()
        {
            var cam = Camera.main;
            if (cam != null && _flightStart < 0f) LaunchFake(cam);
        }

        [ContextMenu("Real meteor now")]
        void RealNow()
        {
            var cam = Camera.main;
            if (cam != null && _flightStart < 0f) LaunchReal(cam);
        }
    }
}
