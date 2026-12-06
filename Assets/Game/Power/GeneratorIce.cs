using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The ice on the generator: chunk i shows once the ice passes i / count (growing in over a moment), and a mallet
    /// blow knocks the outermost one off as a tumbling shard. Also the VR hit zone: a trigger round the generator that
    /// the mallet's head is swung into.
    /// </summary>
    public class GeneratorIce : MonoBehaviour
    {
        public Generator generator;
        [Tooltip("Thinnest glaze first, thickest crust last.")]
        public Transform[] chunks;
        public float growSeconds = 1.5f;
        public float shardSeconds = 3f;

        public int ChunkCount => chunks != null && chunks.Length > 0 ? chunks.Length : 8;
        /// <summary>How many chunks the current ice shows.</summary>
        public int Shown => generator == null ? 0 : Mathf.Clamp(Mathf.FloorToInt(generator.Ice * ChunkCount + 1e-4f), 0, ChunkCount);

        float[] _grow;
        Vector3[] _scale;
        Collider[] _solid;

        void Awake()
        {
            _grow = new float[chunks.Length];
            _scale = new Vector3[chunks.Length];
            for (int i = 0; i < chunks.Length; i++)
            {
                _scale[i] = chunks[i].localScale;
                _grow[i] = 1f;
            }
            _solid = generator != null ? generator.GetComponentsInChildren<Collider>(true) : new Collider[0];
            Refresh(true);
        }

        void Update() => Refresh(false);

        void Refresh(bool instant)
        {
            int shown = Shown;
            for (int i = 0; i < chunks.Length; i++)
            {
                var c = chunks[i];
                bool on = i < shown;
                if (on && !c.gameObject.activeSelf)
                {
                    c.gameObject.SetActive(true);
                    _grow[i] = instant ? 1f : 0f;
                }
                else if (!on && c.gameObject.activeSelf) c.gameObject.SetActive(false);
                if (on && _grow[i] < 1f)
                {
                    _grow[i] = Mathf.Min(1f, _grow[i] + Time.deltaTime / growSeconds);
                    float k = Mathf.SmoothStep(0.35f, 1f, _grow[i]);
                    c.localScale = _scale[i] * k;
                }
                else if (on) c.localScale = _scale[i];
            }
        }

        /// <summary>Hides chunk <paramref name="index"/> and drops a loose copy of it off the generator.</summary>
        public void KnockOff(int index)
        {
            if (index < 0 || index >= chunks.Length) return;
            var c = chunks[index];
            if (!c.gameObject.activeSelf) return;
            var filter = c.GetComponent<MeshFilter>();
            var renderer = c.GetComponent<MeshRenderer>();
            if (filter != null && renderer != null && filter.sharedMesh != null)
            {
                var shard = new GameObject(c.name + " (knocked off)");
                shard.transform.SetPositionAndRotation(c.position, c.rotation);
                shard.transform.localScale = c.lossyScale;
                shard.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var r = shard.AddComponent<MeshRenderer>();
                r.sharedMaterials = renderer.sharedMaterials;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var box = shard.AddComponent<BoxCollider>();
                var b = filter.sharedMesh.bounds;
                box.center = b.center;
                box.size = Vector3.Max(b.size, Vector3.one * 0.02f);
                foreach (var s in _solid) if (s != null && !s.isTrigger) Physics.IgnoreCollision(box, s);
                var body = shard.AddComponent<Rigidbody>();
                body.mass = 0.4f;
                Vector3 away = c.position - (generator != null ? generator.transform.position : transform.position);
                away.y = 0f;
                body.linearVelocity = away.normalized * Random.Range(0.4f, 0.9f) + Vector3.up * Random.Range(0.3f, 0.8f);
                body.angularVelocity = Random.insideUnitSphere * 6f;
                shard.AddComponent<IceShard>().life = shardSeconds;
            }
            c.gameObject.SetActive(false);
        }
    }
}
