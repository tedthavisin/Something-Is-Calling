using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Eyeshine: the Echo's eyes throw the flashlight beam straight back, like an animal's at night. When the beam
    /// finds its face and you can see it (<see cref="Sight"/>: window glass and the catwalk railing don't block) two glints light up, far beyond
    /// where the beam lights anything else. They don't blink. They're drawn at least <see cref="minAngularSize"/>
    /// across, so they still read at forty metres in a headset. While they shine it tells the
    /// <see cref="EchoStalker"/> it's been seen.
    /// </summary>
    [DefaultExecutionOrder(100)]     // after SkinwalkerIdle has turned the head this frame
    public class EchoEyeshine : MonoBehaviour
    {
        [Tooltip("The model's eye mesh (both eyes). The glints sit on it.")]
        public MeshFilter eyes;
        [Tooltip("The head: which way the eyes face.")]
        public Transform head;
        [Tooltip("Empty = found in the scene.")]
        public Flashlight flashlight;
        [Tooltip("Empty = on the same object.")]
        public EchoStalker stalker;
        [Tooltip("Additive material for the glints (Particles/Unlit, Additive).")]
        public Material glintMaterial;

        [ColorUsage(false, true)] public Color shineColor = new Color(1f, 0.72f, 0.32f) * 4f;
        [Tooltip("Eyes reflect the beam from much further than it lights anything else (metres).")]
        public float shineRange = 70f;
        [Tooltip("The glints never look smaller than this many degrees across.")]
        public float minAngularSize = 0.3f;
        [Tooltip("Real size of one glint, in metres.")]
        public float glintSize = 0.06f;
        [Tooltip("How squarely the eyes must face the light (dot product, 1 = straight on).")]
        [Range(-1f, 1f)] public float facing = 0.2f;
        [Tooltip("Eyeshine only goes back toward the light: the viewer's eyes must be within this many degrees of it.")]
        public float retroAngle = 6f;
        public float fadeIn = 0.06f;
        public float fadeOut = 0.3f;

        /// <summary>0 (dark) .. 1 (shining).</summary>
        public float Level { get; private set; }

        Vector3 _eyeL, _eyeR;       // eye centres in the eye mesh's space
        Transform[] _glints;
        MeshRenderer[] _renderers;
        MaterialPropertyBlock _mpb;
        float _nextFind;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        void Awake()
        {
            if (stalker == null) stalker = GetComponent<EchoStalker>();
            if (head == null && eyes != null) head = eyes.transform.parent;
            _mpb = new MaterialPropertyBlock();

            if (eyes != null && eyes.sharedMesh != null)
            {
                // the two eyes lie along the mesh's longest axis
                var b = eyes.sharedMesh.bounds;
                Vector3 s = b.size;
                Vector3 axis = s.x >= s.y && s.x >= s.z ? Vector3.right : (s.y >= s.z ? Vector3.up : Vector3.forward);
                float along = Vector3.Dot(s, axis);
                float across = Mathf.Min(s.x == along ? s.y : s.x, s.z == along ? s.y : s.z);
                float half = Mathf.Max(0.01f, (along - across) * 0.5f);
                _eyeL = b.center - axis * half;
                _eyeR = b.center + axis * half;
            }

            var quad = BuildQuad();
            _glints = new Transform[2];
            _renderers = new MeshRenderer[2];
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject(i == 0 ? "Eyeshine L" : "Eyeshine R");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = glintMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                r.enabled = false;
                _glints[i] = go.transform;
                _renderers[i] = r;
            }
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (eyes == null || cam == null || glintMaterial == null) return;
            if (flashlight == null && Time.time >= _nextFind)
            {
                flashlight = FindAnyObjectByType<Flashlight>();
                _nextFind = Time.time + 2f;
            }

            Vector3 eyeL = eyes.transform.TransformPoint(_eyeL), eyeR = eyes.transform.TransformPoint(_eyeR);
            Vector3 mid = (eyeL + eyeR) * 0.5f;
            float target = Lit(mid, cam.transform);
            Level = Mathf.MoveTowards(Level, target, Time.deltaTime / Mathf.Max(0.01f, target > Level ? fadeIn : fadeOut));
            if (Level > 0.6f && stalker != null) stalker.NotifySeen();

            bool show = Level > 0.005f;
            for (int i = 0; i < 2; i++) _renderers[i].enabled = show;
            if (!show) return;

            // Big enough to read at a distance; the eyes spread apart to match so the two glints don't merge.
            float dist = Vector3.Distance(cam.transform.position, mid);
            float size = Mathf.Max(glintSize, dist * Mathf.Tan(minAngularSize * Mathf.Deg2Rad));
            float spread = Mathf.Max(1f, size / glintSize);
            _mpb.SetColor(BaseColor, shineColor * Level);
            for (int i = 0; i < 2; i++)
            {
                Vector3 p = mid + ((i == 0 ? eyeL : eyeR) - mid) * spread;
                _glints[i].SetPositionAndRotation(p, Quaternion.LookRotation(p - cam.transform.position, cam.transform.up));
                _glints[i].localScale = Vector3.one * (size / Mathf.Max(0.01f, transform.lossyScale.x));
                _renderers[i].SetPropertyBlock(_mpb);
            }
        }

        /// <summary>How brightly the beam lights the eyes from the viewer's side, 0..1.</summary>
        float Lit(Vector3 eye, Transform viewer)
        {
            if (flashlight == null || !flashlight.IsOn || flashlight.beam == null || !flashlight.beam.isActiveAndEnabled) return 0f;
            Transform light = flashlight.beam.transform;
            Vector3 toEye = eye - light.position;
            float dist = toEye.magnitude;
            if (dist > shineRange || dist < 0.01f) return 0f;

            float half = flashlight.beam.spotAngle * 0.5f;
            float off = Vector3.Angle(light.forward, toEye);
            if (off > half) return 0f;
            float centred = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(half * 0.4f, half, off));

            Vector3 back = -toEye / dist;
            if (head != null && Vector3.Dot(head.forward, back) < facing) return 0f;
            if (Vector3.Angle(viewer.position - eye, light.position - eye) > retroAngle) return 0f;
            // the light comes from beside your head, so what matters is whether you can see the eyes
            if (Sight.Blocked(viewer.position, eye, transform, viewer.root, flashlight.transform)) return 0f;
            return Mathf.Lerp(0.55f, 1f, centred);
        }

        static Mesh BuildQuad()
        {
            var m = new Mesh { name = "Eyeshine Quad" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            m.bounds = new Bounds(Vector3.zero, Vector3.one);
            return m;
        }
    }
}
