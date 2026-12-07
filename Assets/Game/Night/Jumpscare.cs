using System.Collections;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// How a lost night ends: the Echo lunges into the player's face with its jaw hanging open, lit from below by a
    /// stuttering light, screaming, and the view shakes. Then a hard cut to black. It's fixed to the head, so there's no
    /// looking away from it, on the desktop or in VR.
    /// </summary>
    public class Jumpscare : MonoBehaviour
    {
        [Tooltip("The Echo's model (no brain): what lunges.")]
        public GameObject figurePrefab;
        public AudioClip scream;
        [Range(0f, 1f)] public float screamVolume = 1f;

        [Header("Timing")]
        [Tooltip("Seconds from first sight to the face filling the view.")]
        public float lungeSeconds = 0.14f;
        [Tooltip("Seconds it holds in the face before the cut.")]
        public float holdSeconds = 0.95f;

        [Header("Where")]
        [Tooltip("Where its head starts and ends, in front of the eyes (metres).")]
        public float fromDistance = 1.8f;
        public float toDistance = 0.36f;
        [Tooltip("Degrees the jaw drops past where the animation has it.")]
        public float jawOpen = 40f;
        [Tooltip("Degrees its head tips back after aiming, so the face (eyes and open mouth) is front on.")]
        public float aimPitch = -30f;
        public float shake = 0.018f;

        /// <summary>It's on screen now.</summary>
        public bool Playing { get; private set; }
        public GameObject Figure => _figure;

        GameObject _figure;
        Transform _head, _jaw, _rig, _mouth;
        Light _light;
        AudioSource _voice;
        Quaternion _jawRest;
        float _distance, _open;

        /// <summary>Plays it and returns when the screen should go black.</summary>
        public IEnumerator Run()
        {
            var cam = Camera.main;
            if (cam == null || figurePrefab == null) yield break;
            Playing = true;
            AudioListener.volume = 1f;
            Build(cam.transform);
            if (scream != null)
            {
                _voice.clip = scream;
                _voice.volume = screamVolume;
                _voice.Play();
            }
            for (float t = 0f; t < lungeSeconds; t += Time.unscaledDeltaTime)
            {
                float k = t / lungeSeconds;
                _distance = Mathf.Lerp(fromDistance, toDistance, k * k);
                _open = Mathf.SmoothStep(0f, 1f, k);
                yield return null;
            }
            _distance = toDistance;
            _open = 1f;
            for (float t = 0f; t < holdSeconds; t += Time.unscaledDeltaTime) yield return null;
            Clear();
        }

        void Build(Transform head)
        {
            _rig = new GameObject("Jumpscare").transform;
            _rig.SetParent(head, false);
            _figure = Instantiate(figurePrefab, _rig);
            _figure.name = "Jumpscare Echo";
            foreach (var c in _figure.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var b in _figure.GetComponentsInChildren<Behaviour>(true))
                if (b is MonoBehaviour || b is Animator) b.enabled = false;   // held still in its rest pose, no idle turning
            Renderer jawMesh = null, eyes = null;
            Vector3? mouthAt = null;
            foreach (var t in _figure.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Head")
                {
                    _head = t;
                    mouthAt = SubmeshCentre(t, "Mouth");
                }
                else if (t.name == "Jaw") { _jaw = t; jawMesh = t.GetComponent<Renderer>(); }
                else if (t.name == "Eyes") eyes = t.GetComponent<Renderer>();
            }
            if (_jaw != null) _jawRest = _jaw.localRotation;
            // what it's aimed by and held at: the middle of its mouth (or the jaw, or the head)
            _mouth = new GameObject("Mouth").transform;
            _mouth.SetParent(_head != null ? _head : _figure.transform, false);
            // the jaw, shut: aiming the head-to-jaw line at the eyes shows the face front on (the teeth ring low, the eyes
            // above); the mouth material runs the length of the snout, so it's only the fallback
            _mouth.position = jawMesh != null ? jawMesh.bounds.center : mouthAt ?? _figure.transform.position + Vector3.up * 1.6f;
            Aim(jawMesh, eyes);

            var lightGo = new GameObject("Jumpscare Light");
            lightGo.transform.SetParent(_rig, false);
            lightGo.transform.localPosition = new Vector3(0.12f, -0.3f, 0.05f);   // from below, like a dropped flashlight
            _light = lightGo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.range = 2.5f;
            _light.color = new Color(1f, 0.86f, 0.8f);
            _light.renderMode = LightRenderMode.ForcePixel;

            _voice = _rig.gameObject.AddComponent<AudioSource>();
            _voice.spatialBlend = 0f;
            _voice.playOnAwake = false;
            _voice.ignoreListenerVolume = true;
            _distance = fromDistance;
            Place();
        }

        /// <summary>
        /// Turns it so its snout points straight at the eyes with its own eyes on top, and works out which way its jaw
        /// drops. The model's rest pose has the head hanging, so this goes by where its parts are rather than fixed angles.
        /// </summary>
        void Aim(Renderer jawMesh, Renderer eyes)
        {
            var f = _figure.transform;
            f.localRotation = Quaternion.Euler(0f, 180f, 0f);
            if (_head == null || jawMesh == null) return;
            var pivot = _head.position;
            var snout = _mouth.position - pivot;
            var toEyes = -_rig.forward;
            var turn = Quaternion.FromToRotation(snout.normalized, toEyes);
            f.rotation = turn * f.rotation;
            f.position = pivot + turn * (f.position - pivot);
            if (eyes != null)
            {
                // roll about the line of sight until its eyes are above its snout
                var up = Vector3.ProjectOnPlane(eyes.bounds.center - _head.position, toEyes);
                var want = Vector3.ProjectOnPlane(_rig.up, toEyes);
                if (up.sqrMagnitude > 1e-6f)
                {
                    var roll = Quaternion.AngleAxis(Vector3.SignedAngle(up, want, toEyes), toEyes);
                    pivot = _head.position;
                    f.rotation = roll * f.rotation;
                    f.position = pivot + roll * (f.position - pivot);
                }
            }
            // tip it back so the eyes and the mouth face us, not the top of the snout
            var tip = Quaternion.AngleAxis(aimPitch, _rig.right);
            var about = _mouth.position;
            f.rotation = tip * f.rotation;
            f.position = about + tip * (f.position - about);
            // the jaw hinges about the head's sideways axis: pick the way that takes it down
            if (_jaw != null)
            {
                var side = _jaw.InverseTransformDirection(_rig.right);
                var before = jawMesh.bounds.center.y;
                _jaw.localRotation = _jawRest * Quaternion.AngleAxis(jawOpen, side);
                bool down = jawMesh.bounds.center.y < before;
                _jaw.localRotation = _jawRest;
                _jawHinge = down ? side : -side;
            }
        }

        Vector3 _jawHinge = Vector3.right;

        /// <summary>World centre of the part of <paramref name="part"/>'s mesh drawn with a material named like <paramref name="material"/>.</summary>
        static Vector3? SubmeshCentre(Transform part, string material)
        {
            var r = part.GetComponent<Renderer>();
            var mesh = part.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
            if (r == null || mesh == null) return null;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length && i < mesh.subMeshCount; i++)
                if (mats[i] != null && mats[i].name.Contains(material))
                    return part.TransformPoint(mesh.GetSubMesh(i).bounds.center);
            return null;
        }

        void LateUpdate()
        {
            if (!Playing || _figure == null) return;
            Place();
            if (_jaw != null) _jaw.localRotation = _jawRest * Quaternion.AngleAxis(jawOpen * _open, _jawHinge);
            if (_light != null) _light.intensity = Random.value < 0.25f ? 0.15f : Random.Range(0.9f, 1.8f);
        }

        void Place()
        {
            // put its head (not its feet) where we want it, with a shake
            var jitter = Random.insideUnitSphere * shake * _open;
            var mouthLocal = _rig.InverseTransformPoint(_mouth.position);
            var want = new Vector3(0f, -0.03f, _distance) + jitter;
            _figure.transform.localPosition += want - mouthLocal;
        }

        void Clear()
        {
            Playing = false;
            if (_voice != null) _voice.Stop();
            if (_rig != null) Destroy(_rig.gameObject);
            _figure = null;
        }

        void OnDestroy()
        {
            if (_rig != null) Destroy(_rig.gameObject);
        }
    }
}
