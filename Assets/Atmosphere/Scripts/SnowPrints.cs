using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Footprints pressed into the snow, all drawn as one mesh (one draw call however many there are). A print only
    /// lands where the terrain's snow layer covers the ground (<see cref="minSnow"/>), and follows the slope. After
    /// <see cref="maxPrints"/> the oldest are reused. Keep this object at the origin with no rotation or scale.
    /// <code>
    /// SnowPrints.Instance.Stamp(footPosition, walkDirection, left: true);
    /// </code>
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class SnowPrints : MonoBehaviour
    {
        public static SnowPrints Instance { get; private set; }

        [Tooltip("Width and length of one print, in metres.")]
        public Vector2 printSize = new Vector2(0.21f, 0.4f);
        [Tooltip("Most prints kept; the oldest are reused after that.")]
        [Min(1)] public int maxPrints = 1500;
        [Tooltip("Height above the ground, so the terrain doesn't hide them.")]
        public float lift = 0.03f;
        [Tooltip("Name of the terrain layer that holds the snow.")]
        public string snowLayer = "TL_Snow";
        [Tooltip("Prints only land where the snow layer covers at least this much of the ground.")]
        [Range(0f, 1f)] public float minSnow = 0.35f;
        [Tooltip("Random turn of each print, in degrees, so a trail isn't ruler-straight.")]
        public float angleJitter = 7f;

        /// <summary>Prints on the ground right now.</summary>
        public int Count { get; private set; }

        Mesh _mesh;
        Vector3[] _verts;
        Vector3[] _normals;
        Vector2[] _uvs;
        int _next;
        bool _dirty;

        Terrain _terrain;
        float[,] _snow;     // [y, x] weight of the snow layer, from the terrain's splat map
        int _snowW, _snowH;

        void Awake()
        {
            if (Instance != null && Instance != this)
                Debug.LogWarning($"More than one SnowPrints in the scene; using the one on '{name}'.", this);
            Instance = this;

            int v = maxPrints * 4;
            _verts = new Vector3[v];
            _normals = new Vector3[v];
            _uvs = new Vector2[v];
            var tris = new int[maxPrints * 6];
            for (int i = 0; i < maxPrints; i++)
            {
                int b = i * 4, t = i * 6;
                tris[t] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                tris[t + 3] = b; tris[t + 4] = b + 3; tris[t + 5] = b + 2;
                _normals[b] = _normals[b + 1] = _normals[b + 2] = _normals[b + 3] = Vector3.up;
            }
            _mesh = new Mesh { name = "Snow Prints" };
            _mesh.MarkDynamic();
            if (v > 65535) _mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            _mesh.vertices = _verts;
            _mesh.normals = _normals;
            _mesh.uv = _uvs;
            _mesh.triangles = tris;
            GetComponent<MeshFilter>().sharedMesh = _mesh;

            _terrain = Terrain.activeTerrain;
            if (_terrain != null)
            {
                var td = _terrain.terrainData;
                // the prints can be anywhere on the terrain, so don't let the mesh be culled by its (changing) bounds
                _mesh.bounds = new Bounds(_terrain.transform.position + td.size * 0.5f, td.size + Vector3.up * 20f);
                int layer = -1;
                for (int i = 0; i < td.terrainLayers.Length; i++)
                    if (td.terrainLayers[i] != null && td.terrainLayers[i].name == snowLayer) layer = i;
                if (layer >= 0)
                {
                    _snowW = td.alphamapWidth;
                    _snowH = td.alphamapHeight;
                    var maps = td.GetAlphamaps(0, 0, _snowW, _snowH);
                    _snow = new float[_snowH, _snowW];
                    for (int y = 0; y < _snowH; y++)
                        for (int x = 0; x < _snowW; x++)
                            _snow[y, x] = maps[y, x, layer];
                }
            }
        }

        /// <summary>How snowy the ground is at <paramref name="p"/>, 0..1 (1 if there's no snow layer to ask).</summary>
        public float SnowAt(Vector3 p)
        {
            if (_terrain == null || _snow == null) return 1f;
            var td = _terrain.terrainData;
            Vector3 o = _terrain.transform.position;
            int x = Mathf.Clamp(Mathf.FloorToInt((p.x - o.x) / td.size.x * _snowW), 0, _snowW - 1);
            int y = Mathf.Clamp(Mathf.FloorToInt((p.z - o.z) / td.size.z * _snowH), 0, _snowH - 1);
            return _snow[y, x];
        }

        /// <summary>Height of the ground at <paramref name="p"/> (its x and z).</summary>
        public float GroundY(Vector3 p) => _terrain != null ? _terrain.SampleHeight(p) + _terrain.transform.position.y : p.y;

        /// <summary>
        /// Press a print into the snow under <paramref name="position"/>, toes along <paramref name="forward"/>.
        /// Returns false where there isn't enough snow to hold one.
        /// </summary>
        public bool Stamp(Vector3 position, Vector3 forward, bool left, float scale = 1f)
        {
            if (SnowAt(position) < minSnow) return false;

            Vector3 n = Vector3.up;
            if (_terrain != null)
            {
                var td = _terrain.terrainData;
                Vector3 o = _terrain.transform.position;
                n = td.GetInterpolatedNormal((position.x - o.x) / td.size.x, (position.z - o.z) / td.size.z);
            }
            forward = Quaternion.AngleAxis(Random.Range(-angleJitter, angleJitter), n) * forward;
            Vector3 f = Vector3.ProjectOnPlane(forward, n).normalized;
            if (f.sqrMagnitude < 0.5f) return false;
            Vector3 r = Vector3.Cross(n, f);
            float hw = printSize.x * 0.5f * scale, hl = printSize.y * 0.5f * scale;

            int b = _next * 4;
            Corner(b, position - r * hw - f * hl, n);
            Corner(b + 1, position + r * hw - f * hl, n);
            Corner(b + 2, position + r * hw + f * hl, n);
            Corner(b + 3, position - r * hw + f * hl, n);
            // the texture is a right foot; mirror it for the left
            float u0 = left ? 1f : 0f, u1 = 1f - u0;
            _uvs[b] = new Vector2(u0, 0f);
            _uvs[b + 1] = new Vector2(u1, 0f);
            _uvs[b + 2] = new Vector2(u1, 1f);
            _uvs[b + 3] = new Vector2(u0, 1f);

            _next = (_next + 1) % maxPrints;
            Count = Mathf.Min(Count + 1, maxPrints);
            _dirty = true;
            return true;
        }

        /// <summary>Take every print off the ground.</summary>
        public void Clear()
        {
            System.Array.Clear(_verts, 0, _verts.Length);
            _next = 0;
            Count = 0;
            _dirty = true;
        }

        void Corner(int i, Vector3 world, Vector3 n)
        {
            world.y = GroundY(world) + lift;
            _verts[i] = transform.InverseTransformPoint(world);
            _normals[i] = n;
        }

        void LateUpdate()
        {
            if (!_dirty) return;
            _dirty = false;
            _mesh.SetVertices(_verts);
            _mesh.SetNormals(_normals);
            _mesh.SetUVs(0, _uvs);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
