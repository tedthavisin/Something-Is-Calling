using LookoutTower;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace SomethingIsCalling
{
    /// <summary>
    /// The lookout's binoculars: a <see cref="Pickup"/> you can look through. On the desktop, F raises and lowers them.
    /// In VR, lift them to your eyes (or press the trigger while holding them). The view through them is a
    /// second camera, <see cref="magnification"/> times closer, drawn on a black eyepiece mask in front of your eyes and
    /// over everything else. It only renders while you're looking. In VR it steadies itself a little so the zoom
    /// doesn't magnify every tremor of your head.
    /// Like real binoculars at night they gather light: their view is brighter (<see cref="lightGain"/>) and reaches
    /// further into the fog (<see cref="fogInView"/>) than your eyes, which is what makes a sweep of the treeline worth it.
    /// While you look, the <see cref="EchoStalker"/> is told when it's in the middle of the view and in plain sight.
    /// </summary>
    [RequireComponent(typeof(Pickup))]
    public class Binoculars : MonoBehaviour
    {
        /// <summary>The binoculars being looked through right now, if any.</summary>
        public static Binoculars Active { get; private set; }

        [Tooltip("How much closer things look.")]
        [Range(1.5f, 12f)] public float magnification = 6f;
        [Tooltip("How wide the round view looks, in degrees across.")]
        public float viewAngle = 64f;
        [Tooltip("Width of the view's render texture in pixels (it's half as tall).")]
        public int resolution = 1024;
        [Tooltip("The eyepiece mask: black, with two overlapping clear circles.")]
        public Texture eyepieceMask;
        [Tooltip("How far in front of the eyes the view is drawn (metres).")]
        public float viewDistance = 0.2f;

        [Header("Seeing in the dark")]
        [Tooltip("Fog density in their view, as a fraction of the night's: they see further into the murk.")]
        [Range(0.05f, 1f)] public float fogInView = 0.45f;
        [Tooltip("Moonlight in their view is multiplied by this: big lenses gather light.")]
        [Range(1f, 4f)] public float lightGain = 1.7f;
        [Tooltip("Binoculars can't focus this close (metres): the window glass and the catwalk railing just in front blur " +
                 "away to nothing, so you see past them. A wall or the deck nearer than this still shows.")]
        public float minFocus = 3f;

        [Header("VR")]
        [Tooltip("Held this close to the eyes (metres), you're looking through them.")]
        public float eyeDistance = 0.17f;
        [Tooltip("How much the view lags behind your head, to steady the magnified shake. 0 = none.")]
        [Range(0f, 0.95f)] public float steadying = 0.75f;

        [Header("Desktop")]
        [Tooltip("Mouse look speed while looking through them, as a fraction of normal.")]
        [Range(0.05f, 1f)] public float desktopLookScale = 0.25f;

        [Header("Spotting the Echo")]
        [Tooltip("The Echo counts as seen when it's within this fraction of the way from the middle of the view to the edge.")]
        [Range(0.1f, 1f)] public float spotRadius = 0.55f;

        public UnityEvent<bool> onLooking = new UnityEvent<bool>();

        public bool IsLooking { get; private set; }
        /// <summary>The camera that renders the magnified view (only enabled while looking).</summary>
        public Camera ViewCamera => _cam;

        Pickup _pickup;
        bool _raised;
        Camera _cam;
        RenderTexture _rt;
        GameObject _overlay;
        Canvas _overlayCanvas;
        RawImage _viewImage;
        Material _onTop;
        DesktopExplorer _desktop;
        float _desktopLook;
        EchoStalker _echo;
        float _nextFind;
        static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        void Awake()
        {
            _pickup = GetComponent<Pickup>();
            _pickup.onUse.AddListener(() => _raised = !_raised);
            _pickup.onDropped.AddListener(() => _raised = false);
        }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += BeforeView;
            RenderPipelineManager.endCameraRendering += AfterView;
        }

        // The fog and the moonlight are scene-wide, so they're changed just for the view camera's render and put back after.
        float _fogBefore;
        Light _moon;
        float _moonBefore;
        bool _changed;

        void BeforeView(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _cam || _changed) return;
            _changed = true;
            _fogBefore = RenderSettings.fogDensity;
            RenderSettings.fogDensity = _fogBefore * fogInView;
            if (_moon == null) _moon = RenderSettings.sun != null ? RenderSettings.sun : FindMoon();
            if (_moon != null)
            {
                _moonBefore = _moon.intensity;
                _moon.intensity = _moonBefore * lightGain;
            }
        }

        void AfterView(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _cam || !_changed) return;
            _changed = false;
            RenderSettings.fogDensity = _fogBefore;
            if (_moon != null) _moon.intensity = _moonBefore;
        }

        static Light FindMoon()
        {
            foreach (var l in FindObjectsByType<Light>())
                if (l.type == LightType.Directional) return l;
            return null;
        }

        void LateUpdate()
        {
            var main = Camera.main;
            bool looking = false;
            if (main != null && _pickup.IsHeld)
            {
                bool xr = UnityEngine.XR.XRSettings.isDeviceActive && main.stereoEnabled;
                bool atEyes = xr && Vector3.Distance(transform.position, main.transform.position) < eyeDistance;
                looking = _raised || atEyes;
            }
            if (looking != IsLooking) SetLooking(looking, main);
            if (!IsLooking || main == null) return;

            Transform eye = main.transform;
            _cam.transform.position = eye.position;
            bool vr = main.stereoEnabled;
            _cam.transform.rotation = vr ? Quaternion.Slerp(_cam.transform.rotation, eye.rotation, 1f - steadying)
                                         : eye.rotation;
            _cam.nearClipPlane = NearPlane();
            SpotEcho();
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeView;
            RenderPipelineManager.endCameraRendering -= AfterView;
            if (_changed) AfterView(default, _cam);
            // this can run while the camera carrying them (and the eyepiece overlay) is itself being switched off,
            // when Unity refuses to move things in or out of it: just hide the overlay, it's taken back next time
            if (IsLooking) SetLooking(false, Camera.main, hierarchyBusy: true);
        }

        void OnDestroy()
        {
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
            if (_onTop != null) Destroy(_onTop);
            if (_overlay != null) Destroy(_overlay);
            if (_cam != null) Destroy(_cam.gameObject);
        }

        void SetLooking(bool on, Camera main, bool hierarchyBusy = false)
        {
            IsLooking = on;
            if (on)
            {
                Build(main);
                _cam.transform.SetPositionAndRotation(main.transform.position, main.transform.rotation);
                _cam.cullingMask = main.cullingMask & ~(1 << _overlay.layer);
                _overlay.transform.SetParent(main.transform, false);
                _overlay.transform.localPosition = new Vector3(0f, 0f, viewDistance);
                _overlay.transform.localRotation = Quaternion.identity;
                _overlayCanvas.enabled = true;
                _overlay.SetActive(true);
                _cam.enabled = true;
                Active = this;
                _desktop = main.GetComponentInParent<DesktopExplorer>();
                if (_desktop != null)
                {
                    _desktopLook = _desktop.lookSensitivity;
                    _desktop.lookSensitivity = _desktopLook * desktopLookScale;
                }
            }
            else
            {
                if (_cam != null) _cam.enabled = false;
                if (_overlay != null && hierarchyBusy) _overlayCanvas.enabled = false;
                else if (_overlay != null)
                {
                    _overlay.SetActive(false);
                    _overlay.transform.SetParent(transform, false);
                }
                if (Active == this) Active = null;
                if (_desktop != null) _desktop.lookSensitivity = _desktopLook;
                _desktop = null;
            }
            onLooking.Invoke(on);
        }

        /// <summary>Makes the view camera, its render texture and the eyepiece overlay, the first time they're needed.</summary>
        void Build(Camera main)
        {
            float hfov = 2f * Mathf.Atan(Mathf.Tan(viewAngle * 0.5f * Mathf.Deg2Rad) / magnification) * Mathf.Rad2Deg;
            float vfov = Camera.HorizontalToVerticalFieldOfView(hfov, 2f);
            if (_cam == null)
            {
                _rt = new RenderTexture(resolution, resolution / 2, 24, RenderTextureFormat.Default) { name = "Binocular View", antiAliasing = 1 };
                var go = new GameObject("Binocular View Camera");
                _cam = go.AddComponent<Camera>();
                _cam.CopyFrom(main);
                _cam.targetTexture = _rt;
                _cam.depth = main.depth - 1f;
                _cam.nearClipPlane = 0.3f;
                _cam.enabled = false;
                var data = go.AddComponent<UniversalAdditionalCameraData>();
                var mainData = main.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = mainData == null || mainData.renderPostProcessing;
                data.antialiasing = AntialiasingMode.None;
                data.renderShadows = true;
                data.requiresDepthTexture = false;
                data.requiresColorTexture = false;
            }
            _cam.fieldOfView = vfov;
            _cam.aspect = 2f;
            _cam.farClipPlane = main.farClipPlane;
            if (_overlay == null) BuildOverlay();
            float width = 2f * viewDistance * Mathf.Tan(viewAngle * 0.5f * Mathf.Deg2Rad);
            _overlay.transform.localScale = Vector3.one * (width / 1000f);
        }

        void BuildOverlay()
        {
            _overlay = new GameObject("Binocular Eyepieces", typeof(RectTransform));
            _overlay.layer = LayerMask.NameToLayer("UI") >= 0 ? LayerMask.NameToLayer("UI") : 5;
            _overlay.SetActive(false);
            var canvas = _overlayCanvas = _overlay.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 500;
            ((RectTransform)_overlay.transform).sizeDelta = new Vector2(1000f, 500f);

            // UI shaders take their depth test from unity_GUIZTestMode; set on the material, it wins, so the view
            // draws over walls, hands and the binoculars themselves
            _onTop = new Material(Canvas.GetDefaultCanvasMaterial()) { name = "Binocular On Top" };
            _onTop.SetFloat("unity_GUIZTestMode", (float)CompareFunction.Always);

            _viewImage = AddImage("View", Vector2.zero, new Vector2(1000f, 500f), _rt, Color.white);
            AddImage("Eyepieces", Vector2.zero, new Vector2(1000f, 500f), eyepieceMask, Color.white);
            // black all around the eyepieces, out past the edge of a headset's view
            const float far = 9000f;
            AddImage("Surround Top", new Vector2(0f, 250f + far * 0.5f), new Vector2(far * 2f + 1000f, far), null, Color.black);
            AddImage("Surround Bottom", new Vector2(0f, -250f - far * 0.5f), new Vector2(far * 2f + 1000f, far), null, Color.black);
            AddImage("Surround Left", new Vector2(-500f - far * 0.5f, 0f), new Vector2(far, 500f), null, Color.black);
            AddImage("Surround Right", new Vector2(500f + far * 0.5f, 0f), new Vector2(far, 500f), null, Color.black);
        }

        RawImage AddImage(string name, Vector2 pos, Vector2 size, Texture tex, Color colour)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = _overlay.layer;
            go.transform.SetParent(_overlay.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<RawImage>();
            img.texture = tex;
            img.color = colour;
            img.material = _onTop;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// <see cref="minFocus"/>, or less if something solid is nearer than that anywhere in the view. What the eye
        /// sees through anyway (<see cref="Sight.SeeThrough"/>), the player and the binoculars themselves don't count.
        /// </summary>
        float NearPlane()
        {
            Transform t = _cam.transform;
            Transform player = Camera.main != null ? Camera.main.transform.root : null;
            float near = minFocus;
            float y = Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad), x = y * _cam.aspect;
            for (int i = 0; i < 5; i++)
            {
                // the middle of the view and its four corners
                float sx = i == 0 ? 0f : (i & 1) == 1 ? -x : x, sy = i == 0 ? 0f : i < 3 ? -y : y;
                Vector3 dir = t.TransformDirection(new Vector3(sx, sy, 1f)).normalized;
                int n = Physics.RaycastNonAlloc(t.position, dir, s_Hits, minFocus, ~0, QueryTriggerInteraction.Ignore);
                for (int h = 0; h < n; h++)
                {
                    var hit = s_Hits[h];
                    Transform c = hit.collider.transform;
                    if (hit.distance >= near || c.IsChildOf(transform) || (player != null && c.IsChildOf(player)) ||
                        Sight.SeeThrough(hit)) continue;
                    near = hit.distance;
                }
            }
            return Mathf.Max(0.05f, near * 0.9f);
        }

        /// <summary>Tells the Echo it's been seen when it's near the middle of the view with nothing in between.</summary>
        void SpotEcho()
        {
            if (_echo == null && Time.time >= _nextFind)
            {
                _echo = FindAnyObjectByType<EchoStalker>();
                _nextFind = Time.time + 2f;
            }
            if (_echo == null || !_echo.isActiveAndEnabled) return;

            Vector3 chest = _echo.transform.position + Vector3.up * 1.2f * _echo.transform.lossyScale.y;
            Vector3 v = _cam.WorldToViewportPoint(chest);
            if (v.z <= 0f) return;
            // the view is twice as wide as tall: measure from the centre in units of its height
            float dx = (v.x - 0.5f) * 2f, dy = v.y - 0.5f;
            if (dx * dx + dy * dy > spotRadius * spotRadius * 0.25f) return;

            Transform player = Camera.main != null ? Camera.main.transform.root : null;
            if (Sight.Blocked(_cam.transform.position, chest, _echo.transform, player, transform)) return;
            _echo.NotifySeen();
        }
    }
}
