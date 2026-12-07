using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The beam you can see: a soft cone of light from the lens (<c>SomethingIsCalling/LightBeam</c>), on while the
    /// flashlight is, as bright as its light (so it fades with the battery), and stopping where the light lands on
    /// something instead of passing through walls and floors. Sits on the beam's <see cref="Light"/>, along its +Z.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class FlashlightBeamVisual : MonoBehaviour
    {
        public Light source;
        [Tooltip("Furthest the visible beam reaches (metres).")]
        public float maxLength = 10f;
        [Tooltip("Half the cone's angle (degrees). Narrower than the light's own cone: the bright middle of it.")]
        [Range(2f, 45f)] public float halfAngle = 10f;
        [Tooltip("What it stops at.")]
        public LayerMask stopsAt = ~0;

        MeshRenderer _renderer;
        MaterialPropertyBlock _block;
        float _fullIntensity;
        Transform _ignore;
        float _builtFor = -1f;
        readonly RaycastHit[] _hits = new RaycastHit[8];
        static readonly int k_Scale = Shader.PropertyToID("_Scale");
        static readonly int k_Bright = Shader.PropertyToID("_Bright");

        void Awake()
        {
            _renderer = GetComponent<MeshRenderer>();
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _block = new MaterialPropertyBlock();
            if (source == null) source = GetComponentInParent<Light>();
            if (source != null) _fullIntensity = source.intensity;
            var flashlight = GetComponentInParent<Flashlight>();
            _ignore = flashlight != null ? flashlight.transform : transform.root;
            Build();
        }

        void OnValidate()
        {
            if (Application.isPlaying && _renderer != null) Build();
        }

        void LateUpdate()
        {
            bool on = source != null && source.enabled && source.isActiveAndEnabled && source.intensity > 0f;
            _renderer.enabled = on;
            if (!on) return;
            if (!Mathf.Approximately(_builtFor, halfAngle)) Build();

            float length = maxLength;
            int n = Physics.RaycastNonAlloc(transform.position, transform.forward, _hits, maxLength, stopsAt, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = _hits[i].collider;
                // not the flashlight itself, nor the body of whoever's carrying it
                if (c is CharacterController || c.transform.IsChildOf(_ignore)) continue;
                if (_hits[i].distance < length) length = _hits[i].distance;
            }
            length = Mathf.Max(0.05f, length);
            transform.localScale = Vector3.one * length;

            float bright = _fullIntensity > 0f ? source.intensity / _fullIntensity : 1f;
            _renderer.GetPropertyBlock(_block);
            _block.SetFloat(k_Scale, length);
            _block.SetFloat(k_Bright, bright);     // dims with the battery
            _renderer.SetPropertyBlock(_block);
        }

        /// <summary>An open cone, one unit long, apex at the origin, along +Z: rings so the fade along it is smooth.</summary>
        void Build()
        {
            _builtFor = halfAngle;
            const int sides = 24, rings = 6;
            float r = Mathf.Tan(halfAngle * Mathf.Deg2Rad);
            var verts = new Vector3[(sides + 1) * (rings + 1)];
            var normals = new Vector3[verts.Length];
            var tris = new int[sides * rings * 6];
            float slope = Mathf.Atan(r);
            for (int j = 0; j <= rings; j++)
            {
                float z = (float)j / rings;
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    int v = j * (sides + 1) + i;
                    verts[v] = dir * (r * z) + Vector3.forward * z;
                    normals[v] = (dir * Mathf.Cos(slope) - Vector3.forward * Mathf.Sin(slope)).normalized;
                }
            }
            int t = 0;
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < sides; i++)
                {
                    int a = j * (sides + 1) + i, b = a + 1, c = a + sides + 1, d = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b;
                    tris[t++] = b; tris[t++] = c; tris[t++] = d;
                }
            var mesh = new Mesh { name = "Flashlight Beam" };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(Vector3.forward * 0.5f, new Vector3(r * 2f, r * 2f, 1f));
            var filter = GetComponent<MeshFilter>();
            if (filter.sharedMesh != null && filter.sharedMesh.name == mesh.name && !Application.isPlaying) DestroyImmediate(filter.sharedMesh);
            filter.sharedMesh = mesh;
        }
    }
}
