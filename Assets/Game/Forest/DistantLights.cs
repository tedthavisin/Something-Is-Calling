using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Lights far out across the valley, now and then: a campfire flickering on a ridge, a car's headlights crawling
    /// along, someone's flashlight. Most are real and don't care if you watch them.
    /// <para>
    /// <b>Some aren't.</b> From <see cref="fakeFromHour"/>, at Mid insanity or above, some of the lights are the
    /// Echo's. Look straight at one for a moment and it goes out, instantly, like something knew it was seen, and
    /// watching it costs insanity the way the Echo's other signs do. The fake flashlight also blinks toward the tower.
    /// The rule for the player to learn: real lights don't mind being watched.
    /// </para>
    /// </summary>
    public class DistantLights : MonoBehaviour
    {
        public enum Kind { Campfire, Headlights, Flashlight }

        public NightClock clock;
        [Tooltip("Falls back to InsanityMeter.Instance.")]
        public InsanityMeter insanity;
        [Tooltip("Additive, fog-free glow (Shaders/DistantGlow).")]
        public Material glowMaterial;

        [Header("When")]
        [Tooltip("Seconds between lights.")]
        public Vector2 every = new Vector2(90f, 200f);
        [Tooltip("Seconds into the night before the first.")]
        public float firstAfter = 60f;
        [Tooltip("No lights after this hour of the day (it's getting light).")]
        public float lastHour = 5.2f;

        [Header("Where")]
        [Tooltip("How far from the tower, in metres. Keep it inside the camera's far clip (260 m).")]
        public Vector2 distance = new Vector2(140f, 235f);
        [Tooltip("Glow size in metres (a light at 200 m needs to be big to read).")]
        public float size = 2.6f;

        [Header("The Echo's")]
        [Tooltip("Hour of the day from which a light can be the Echo's.")]
        public float fakeFromHour = 1f;
        [Tooltip("Insanity it needs (34 is Mid).")]
        public float fakeFromInsanity = 20f;
        [Tooltip("Chance a light is the Echo's, once they can be.")]
        [Range(0f, 1f)] public float fakeChance = 0.5f;
        [Tooltip("Degrees from the centre of view that count as looking at it.")]
        public float lookAngle = 4f;
        [Tooltip("Seconds of looking before a fake goes out.")]
        public float stareFor = 1.2f;

        public Color fireColor = new Color(1f, 0.45f, 0.12f) * 2f;
        public Color headlightColor = new Color(1f, 0.92f, 0.75f) * 2.2f;
        public Color flashlightColor = new Color(0.85f, 0.9f, 1f) * 1.8f;

        /// <summary>A light is out there right now.</summary>
        public bool Active => _until > 0f;
        public bool ActiveIsFake => Active && _fake;
        public Kind ActiveKind => _kind;

        Transform[] _glows;
        Renderer[] _renderers;
        MaterialPropertyBlock _block;
        Transform _cab;

        Kind _kind;
        bool _fake;
        float _started, _until, _next, _looked, _seed;
        Vector3 _origin, _travel;

        const string Task = "Distant light";
        static readonly int ColorId = Shader.PropertyToID("_Color");

        void Start()
        {
            if (clock == null) clock = NightClock.Instance;
            var c = GameObject.Find("CabCentre");
            _cab = c != null ? c.transform : transform;
            _block = new MaterialPropertyBlock();
            _glows = new Transform[2];
            _renderers = new Renderer[2];
            for (int i = 0; i < 2; i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
                g.name = "Distant light " + i;
                Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(transform, false);
                g.transform.localScale = Vector3.one * size;
                var r = g.GetComponent<Renderer>();
                r.sharedMaterial = glowMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                _glows[i] = g.transform;
                _renderers[i] = r;
                g.SetActive(false);
            }
            _next = Time.time + firstAfter;
        }

        float Hour => clock != null ? clock.startHour + clock.Elapsed / clock.nightLength * clock.nightHours : 0f;
        // during the briefing too, before the clock starts; never once it is dawn
        bool NightRunning => clock == null || !clock.IsDawn;

        void Update()
        {
            if (glowMaterial == null) return;
            if (insanity == null) insanity = InsanityMeter.Instance;

            if (!Active)
            {
                if (Time.time >= _next && NightRunning && Hour < lastHour) Begin();
                return;
            }
            if (Time.time >= _until || Hour >= lastHour + 0.3f)
            {
                End(Random.Range(every.x, every.y));
                return;
            }

            var cam = Camera.main;
            float t = Time.time - _started, life = _until - _started;
            // fade in and out over a few seconds, except a fake snuffed out by a look (below)
            float fade = Mathf.Clamp01(t / 3f) * Mathf.Clamp01((_until - Time.time) / 4f);

            switch (_kind)
            {
                case Kind.Campfire:
                {
                    float flicker = 0.7f + 0.2f * Mathf.PerlinNoise(_seed, t * 3.1f) + 0.1f * Mathf.Sin(t * 13f + _seed);
                    Show(0, _origin, fireColor * (fade * flicker), cam);
                    Hide(1);
                    break;
                }
                case Kind.Headlights:
                {
                    Vector3 p = _origin + _travel * (t / life);
                    Vector3 side = Vector3.Cross(Vector3.up, _travel.normalized) * 0.85f;
                    // brightest when the car points at the tower, as the road turns
                    Vector3 toCab = (_cab.position - p).normalized;
                    float facing = Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(Vector3.Dot(_travel.normalized, toCab) * 0.5f + 0.5f + Mathf.Sin(t * 0.4f + _seed) * 0.25f));
                    Show(0, p + side, headlightColor * (fade * facing), cam);
                    Show(1, p - side, headlightColor * (fade * facing), cam);
                    break;
                }
                case Kind.Flashlight:
                {
                    // someone walking about down there; the Echo's one blinks at the tower
                    Vector3 p = _origin + _travel * Mathf.PingPong(t / life * 2f, 1f);
                    p.y += Mathf.Sin(t * 5.5f) * 0.12f;
                    float blink = _fake ? (Mathf.Repeat(t, 2.4f) < 0.25f || Mathf.Repeat(t - 0.5f, 2.4f) < 0.25f ? 1f : 0.15f) : 1f;
                    Show(0, p, flashlightColor * (fade * blink), cam);
                    Hide(1);
                    break;
                }
            }

            if (_fake && cam != null) Watch(cam);
        }

        void Watch(Camera cam)
        {
            Vector3 eye = cam.transform.position;
            Vector3 at = _glows[0].position;
            bool looking = Vector3.Angle(cam.transform.forward, at - eye) < lookAngle;
            _looked = looking ? _looked + Time.deltaTime : 0f;
            if (_looked < stareFor) return;

            // it knew: out, at once
            Debug.Log($"[Forest] The {_kind} went out when it was looked at (the Echo's).");
            if (Echo.Instance != null) Echo.Instance.Charge(Task, _looked + 1.5f, "a light that wasn't there");
            else TaskEvents.AddInsanity(Task, 3f);
            End(Random.Range(every.x, every.y) * 1.3f);
        }

        void Begin()
        {
            bool canFake = Hour >= fakeFromHour && insanity != null && insanity.Value >= fakeFromInsanity;
            _fake = canFake && Random.value < fakeChance;
            float roll = Random.value;
            _kind = _fake
                ? (roll < 0.55f ? Kind.Campfire : Kind.Flashlight)
                : (roll < 0.4f ? Kind.Campfire : roll < 0.75f ? Kind.Headlights : Kind.Flashlight);

            float yaw = Random.Range(0f, 360f);
            Vector3 flat = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            _origin = _cab.position + flat * Random.Range(distance.x, distance.y);
            _origin.y = Ground(_origin) + (_kind == Kind.Campfire ? 0.6f : 1.1f);

            float life;
            switch (_kind)
            {
                case Kind.Headlights:
                    life = Random.Range(25f, 40f);
                    Vector3 across = Vector3.Cross(Vector3.up, flat) * (Random.value < 0.5f ? -1f : 1f);
                    _travel = across * Random.Range(90f, 140f);
                    _origin -= _travel * 0.5f; // drive past, centred on the spot
                    break;
                case Kind.Flashlight:
                    life = Random.Range(40f, 80f);
                    _travel = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(8f, 20f);
                    break;
                default:
                    life = Random.Range(60f, 140f);
                    _travel = Vector3.zero;
                    break;
            }
            _started = Time.time;
            _until = _started + life;
            _looked = 0f;
            _seed = Random.value * 100f;
        }

        void End(float nextIn)
        {
            _until = 0f;
            _fake = false;
            Hide(0);
            Hide(1);
            _next = Time.time + nextIn;
        }

        void Show(int i, Vector3 p, Color c, Camera cam)
        {
            var g = _glows[i];
            if (!g.gameObject.activeSelf) g.gameObject.SetActive(true);
            // headlights ride the ground as they go
            if (_kind == Kind.Headlights) p.y = Ground(p) + 1.1f;
            g.position = p;
            if (cam != null) g.rotation = Quaternion.LookRotation(p - cam.transform.position);
            _renderers[i].GetPropertyBlock(_block);
            _block.SetColor(ColorId, c);
            _renderers[i].SetPropertyBlock(_block);
        }

        void Hide(int i)
        {
            if (_glows[i].gameObject.activeSelf) _glows[i].gameObject.SetActive(false);
        }

        float Ground(Vector3 p)
        {
            var terrain = Terrain.activeTerrain;
            return terrain != null ? terrain.SampleHeight(p) + terrain.transform.position.y : _cab.position.y - 30f;
        }

        [ContextMenu("Light one now")] void Now() { End(0f); Begin(); }

        [ContextMenu("Light one of the Echo's now")]
        void FakeNow()
        {
            End(0f);
            float chance = fakeChance, from = fakeFromHour, ins = fakeFromInsanity;
            fakeChance = 1f; fakeFromHour = -1f; fakeFromInsanity = -1f;
            if (insanity == null) insanity = InsanityMeter.Instance;
            Begin();
            if (insanity == null) _fake = true;
            fakeChance = chance; fakeFromHour = from; fakeFromInsanity = ins;
        }
    }
}
