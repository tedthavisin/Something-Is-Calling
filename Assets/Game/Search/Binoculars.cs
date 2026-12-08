using LookoutTower;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace SomethingIsCalling
{
    /// <summary>
    /// The binoculars at the front of the desk under the east windows, for Ruth's reports ("take the binoculars, look, and tell me what
    /// you see").
    /// Desktop: <b>E</b> takes them, hold <b>F</b> to look through them, <b>G</b> puts them back.
    /// VR: grab them and raise them to your eyes; they sit level in the hand, eyepieces towards you, however they were
    /// picked up (a fixed grip, made by Set Up VR). Let go and they go back to the desk.
    /// Looking through them draws a second camera's narrow view on a quad far in front of the eyes (so both eyes rest
    /// near infinity), irised in and out. The lens camera follows the head through a one-euro filter, so the tremor of
    /// a held head isn't magnified but turning stays quick. A compass tape runs along the bottom of the view.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Binoculars : HeldItem, IInteractable, IAimTarget
    {
        [Tooltip("Where they're put back. Made at their starting pose if empty.")]
        public Transform rest;
        [Tooltip("Vertical field of view through the lenses, in degrees.")]
        [Range(2f, 30f)] public float zoomFov = 12f;
        [Tooltip("VR: held this close to the head starts looking through them.")]
        public float eyeDistance = 0.18f;
        [Tooltip("VR: looking stops only once they're this far from the head (so it doesn't flicker at the edge).")]
        public float letGoDistance = 0.26f;
        [Tooltip("VR: they must be in front of the face, within this angle of where the head points.")]
        [Range(10f, 90f)] public float maxAngle = 50f;
        [Tooltip("Material using SomethingIsCalling/BinocularLens.")]
        public Material lensMaterial;
        [Tooltip("Height of the lens picture in pixels; it's 3:2, the shape of the two circles.")]
        public int lensResolution = 1440;
        [Header("Detail through the lenses")]
        [Tooltip("Terrain trees stay full models out to this far in the lens view (they're flat billboards past the " +
                 "terrain's own distance). Only what's in the narrow view is drawn, so it stays cheap.")]
        public float lensTreeDistance = 300f;
        [Tooltip("Terrain grass and details drawn out to this far in the lens view.")]
        public float lensDetailDistance = 200f;
        [Tooltip("Terrain mesh error in the lens view, pixels: lower is a finer ground.")]
        [Range(1f, 20f)] public float lensPixelError = 1f;
        [Tooltip("How far in front of the eyes the view is drawn. Far, so the eyes don't converge on a near picture.")]
        public float viewDistance = 20f;
        [Tooltip("Steadiness: the filter's cut-off at rest, Hz. Lower is steadier but lags more.")]
        [Range(0.2f, 10f)] public float steadiness = 1.2f;
        [Tooltip("How quickly the filter lets go when the head turns (per degree per second).")]
        [Range(0f, 0.2f)] public float turnResponse = 0.04f;
        [Tooltip("Seconds for the view to iris open or shut.")]
        public float irisSeconds = 0.12f;
        [Tooltip("Light gathering: how much brighter the view is than the naked eye.")]
        [Range(0.5f, 3f)] public float gain = 1.4f;
        [Range(0f, 1f)] public float compass = 0.6f;
        [Tooltip("Fog density through the lenses, as a share of the night's: they see further into the murk.")]
        [Range(0.05f, 1f)] public float fogInView = 0.45f;
        [Tooltip("Desktop: mouse look speed while looking through them, as a share of normal.")]
        [Range(0.05f, 1f)] public float desktopLookScale = 0.25f;
        [Tooltip("The prowling Echo (forest atmosphere) counts as spotted within this share of the way from the middle of "
                 + "the view to its edge.")]
        [Range(0.1f, 1f)] public float spotRadius = 0.55f;
        [Tooltip("Editor only, for tuning: look through them from the main camera without holding them.")]
        public bool lookInEditor;
        public SoundCue raise;

        [Header("First time in VR")]
        [Tooltip("Shown by the binoculars the first time they're picked up in VR, until they're raised or a few seconds pass.")]
        public string vrHowTo = "Raise them to your eyes";
        [Min(0f)] public float howToSeconds = 6f;
        [Tooltip("Material for the label (SomethingIsCalling/WorldText).")]
        public Material textMaterial;

        /// <summary>True while the player is looking through them.</summary>
        public static bool LookingThrough { get; private set; }

        /// <summary>They've been picked up at least once this run (the player knows where they are).</summary>
        public static bool EverTaken { get; private set; }
        static bool s_ShownHowTo;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetLooking() { LookingThrough = false; EverTaken = false; s_ShownHowTo = false; }

        public string Prompt => IsHeld ? "" : InVr ? "Grab the binoculars" : "Take the binoculars";

        AimGlow _glow;
        /// <summary>VR: a controller points at them (they brighten, and the prompt says to grab them).</summary>
        public void SetAimed(bool aimed) => (_glow ??= AimGlow.On(this)).Set(aimed && !IsHeld);
        public bool ShowsPrompt => true;

        TextMesh _howTo;
        float _howToUntil;

        /// <summary>The lens camera's (steadied) heading: 0 north, 90 east.</summary>
        public float Heading { get; private set; }
        /// <summary>The lens camera, once built.</summary>
        public Camera LensCamera => _lensCam;

        Camera _lensCam;
        RenderTexture _rt;
        GameObject _view;
        Material _viewMat;
        Renderer[] _renderers;
        Rigidbody _body;
        float _open, _lastRaise = -10f, _speed;
        Quaternion _steady, _lastRaw;
        bool _fresh;
        DesktopExplorer _desktop;
        float _desktopLook, _fogBefore, _nextFind;
        bool _fogChanged;
        Echo _echo;

        // the lens circles: radius and centres apart, as a share of the view quad (tuned when the quad was 2.86 across)
        const float Across = 4.6f, Tuned = 2.86f;
        static float Radius => 0.2f * Tuned / Across;
        static float Apart => 0.2f * Tuned / Across;

        protected override void Awake()
        {
            base.Awake();
            _body = GetComponent<Rigidbody>();
            _renderers = GetComponentsInChildren<Renderer>(true);
            if (rest == null)
            {
                rest = new GameObject("Binoculars Rest").transform;
                rest.SetParent(transform.parent, false);
                rest.SetPositionAndRotation(transform.position, transform.rotation);
            }
        }

        void Start() => PutBack();

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += BeforeLens;
            RenderPipelineManager.endCameraRendering += AfterLens;
        }

        // The fog is scene-wide: thin it just for the lens camera's render, and put it back after.
        void BeforeLens(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _lensCam || _fogChanged) return;
            _fogChanged = true;
            _fogBefore = RenderSettings.fogDensity;
            RenderSettings.fogDensity = _fogBefore * fogInView;
            // magnified, the terrain's distance cut-offs show: flat trees, bare ground, a coarse mesh
            _terrains = Terrain.activeTerrains;
            if (_terrainBefore == null || _terrainBefore.Length != _terrains.Length) _terrainBefore = new Vector4[_terrains.Length];
            for (int i = 0; i < _terrains.Length; i++)
            {
                var t = _terrains[i];
                if (t == null) continue;
                _terrainBefore[i] = new Vector4(t.treeBillboardDistance, t.detailObjectDistance, t.heightmapPixelError, t.basemapDistance);
                t.treeBillboardDistance = Mathf.Max(t.treeBillboardDistance, lensTreeDistance);
                t.detailObjectDistance = Mathf.Max(t.detailObjectDistance, lensDetailDistance);
                t.heightmapPixelError = Mathf.Min(t.heightmapPixelError, lensPixelError);
                t.basemapDistance = Mathf.Max(t.basemapDistance, lensTreeDistance);
            }
        }

        Terrain[] _terrains;
        Vector4[] _terrainBefore;

        void AfterLens(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _lensCam || !_fogChanged) return;
            _fogChanged = false;
            RenderSettings.fogDensity = _fogBefore;
            if (_terrains == null) return;
            for (int i = 0; i < _terrains.Length; i++)
            {
                var t = _terrains[i];
                if (t == null) continue;
                var b = _terrainBefore[i];
                t.treeBillboardDistance = b.x;
                t.detailObjectDistance = b.y;
                t.heightmapPixelError = b.z;
                t.basemapDistance = b.w;
            }
            _terrains = null;
        }

        public void Interact()
        {
            if (!InVr) HoldOnDesktop();
        }

        public override string DesktopHint => "[F] Look through (hold)    [G] Put the binoculars back";

        protected override void OnTaken()
        {
            _body.isKinematic = true;
            EverTaken = true;
            _glow?.Set(false);
            if (InVr && !s_ShownHowTo && !string.IsNullOrEmpty(vrHowTo) && textMaterial != null)
            {
                s_ShownHowTo = true;
                _howToUntil = Time.time + howToSeconds;
            }
        }

        /// <summary>VR, the first time: a small label just above them saying what to do, facing the eyes.</summary>
        void UpdateHowTo(Camera cam)
        {
            bool show = IsHeld && !LookingThrough && Time.time < _howToUntil && cam != null;
            if (!show)
            {
                if (_howTo != null && _howTo.gameObject.activeSelf) _howTo.gameObject.SetActive(false);
                if (_howTo != null && LookingThrough) _howToUntil = 0f;      // done: they found it
                return;
            }
            if (_howTo == null)
            {
                var go = new GameObject("Binoculars How-To");
                _howTo = go.AddComponent<TextMesh>();
                _howTo.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                _howTo.fontSize = 64;
                _howTo.characterSize = 0.0022f;
                _howTo.anchor = TextAnchor.LowerCenter;
                _howTo.alignment = TextAlignment.Center;
                _howTo.color = new Color(1f, 0.9f, 0.65f);
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = textMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                go.AddComponent<WorldLabel>();
                r.material.renderQueue = 3100;
                _howTo.text = vrHowTo;
            }
            if (!_howTo.gameObject.activeSelf) _howTo.gameObject.SetActive(true);
            var eye = cam.transform.position;
            var at = transform.position + Vector3.up * 0.12f;
            _howTo.transform.SetPositionAndRotation(at, Quaternion.LookRotation(at - eye, Vector3.up));
        }

        protected override void OnReleased()
        {
            SetLooking(false);
            PutBack();
        }

        void PutBack()
        {
            _body.isKinematic = true;
            transform.SetPositionAndRotation(rest.position, rest.rotation);
        }

        /// <summary>
        /// VR: whether binoculars held <paramref name="distance"/> from the head, <paramref name="angle"/> degrees off where
        /// it points, count as looking through them. Once looking, they have to come further away to stop.
        /// </summary>
        public static bool HeldToEyes(bool lookingNow, float distance, float angle, float start, float stop, float maxAngle)
        {
            if (distance >= (lookingNow ? stop : start)) return false;
            // right up against the face the angle means nothing
            return distance < 0.06f || angle < maxAngle;
        }

        void Update()
        {
            var cam = Camera.main;
            UpdateHowTo(cam);
            bool looking = false;
            if (cam != null && IsHeld)
            {
                if (HeldOnDesktop) looking = DesktopKeys && FHeld();
                else if (HeldInHand)
                {
                    var to = transform.position - cam.transform.position;
                    looking = HeldToEyes(LookingThrough, to.magnitude, Vector3.Angle(cam.transform.forward, to),
                                         eyeDistance, letGoDistance, maxAngle);
                }
            }
            if (DesktopKeys && GPressed()) { ReleaseDesktop(); looking = false; }
#if UNITY_EDITOR
            if (lookInEditor && cam != null) looking = true;
#endif
            SetLooking(looking);

            // iris
            if (_view != null)
            {
                float target = LookingThrough ? 1f : 0f;
                _open = irisSeconds > 0f ? Mathf.MoveTowards(_open, target, Time.unscaledDeltaTime / irisSeconds) : target;
                _viewMat.SetFloat("_Open", Mathf.SmoothStep(0f, 1f, _open));
                if (!LookingThrough && _open <= 0f && _view.activeSelf)
                {
                    _view.SetActive(false);
                    _lensCam.enabled = false;
                }
            }
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (_view == null || !_view.activeSelf) return;
            var cam = Camera.main;
            if (cam == null) { SetLooking(false); return; }
            var head = cam.transform;
            var raw = head.rotation;
            float dt = Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
            if (_fresh)
            {
                _steady = _lastRaw = raw;
                _speed = 0f;
                _fresh = false;
            }
            // one-euro filter: steady at rest, quick when turning
            float speed = Quaternion.Angle(_lastRaw, raw) / dt;
            _lastRaw = raw;
            _speed = Mathf.Lerp(_speed, speed, Alpha(1f, dt));
            _steady = Quaternion.Slerp(_steady, raw, Alpha(steadiness + turnResponse * _speed, dt));
            _lensCam.transform.SetPositionAndRotation(head.position, _steady);
            var f = _steady * Vector3.forward;
            Heading = Mathf.Repeat(Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, 360f);
            _viewMat.SetFloat("_Heading", Heading);
            if (LookingThrough) SpotEcho();
            // the circles stay put in front of the eyes; only the picture in them is steadied
            _view.transform.SetPositionAndRotation(head.position + head.forward * viewDistance, head.rotation);
        }

        /// <summary>Tells the Echo it's been seen when it's near the middle of the view with nothing in between.</summary>
        void SpotEcho()
        {
            if (_echo == null && Time.time >= _nextFind)
            {
                _echo = Echo.Instance != null ? Echo.Instance : FindAnyObjectByType<Echo>();
                _nextFind = Time.time + 2f;
            }
            if (_echo == null || !_echo.isActiveAndEnabled || !_echo.Visible) return;
            Vector3 chest = _echo.aim.position;
            Vector3 v = _lensCam.WorldToViewportPoint(chest);
            if (v.z <= 0f) return;
            // from the middle, in units of the view's height
            float dx = (v.x - 0.5f) * _lensCam.aspect, dy = v.y - 0.5f;
            if (dx * dx + dy * dy > spotRadius * spotRadius * 0.25f) return;
            var player = Camera.main != null ? Camera.main.transform.root : null;
            if (Sight.Blocked(_lensCam.transform.position, chest, _echo.transform, player, transform)) return;
            _echo.Seen(Echo.SeenBy.Binoculars);
        }

        static float Alpha(float cutoffHz, float dt)
        {
            float tau = 1f / (2f * Mathf.PI * cutoffHz);
            return 1f / (1f + tau / dt);
        }

        void SetLooking(bool on)
        {
            if (on == LookingThrough || on && lensMaterial == null) return;
            LookingThrough = on;
            if (on)
            {
                Build();
                _lensCam.enabled = true;
                _view.SetActive(true);
                _fresh = true;
                if (Time.unscaledTime - _lastRaise > 0.5f) Sfx.Play(raise, transform.position, 0.6f, 3f);
                _lastRaise = Time.unscaledTime;
                var main = Camera.main;
                _desktop = main != null ? main.GetComponentInParent<DesktopExplorer>() : null;
                if (_desktop != null)
                {
                    _desktopLook = _desktop.lookSensitivity;
                    _desktop.lookSensitivity = _desktopLook * desktopLookScale;
                }
            }
            else if (_desktop != null)
            {
                _desktop.lookSensitivity = _desktopLook;
                _desktop = null;
            }
            // held right in front of the eyes they'd cover the view (or clip into the face in VR)
            foreach (var r in _renderers) if (r != null) r.enabled = !on;
        }

        void Build()
        {
            if (_lensCam != null) return;
            float aspect = (Apart + 2f * Radius) / (2f * Radius);
            int h = Mathf.Max(64, lensResolution), w = Mathf.RoundToInt(h * aspect);
            var desc = new RenderTextureDescriptor(w, h, RenderTextureFormat.Default, 24) { msaaSamples = 4 };
            _rt = new RenderTexture(desc) { name = "Binocular view", wrapMode = TextureWrapMode.Clamp };
            // made and cleared now: the view quad's first frame used to sample a texture that didn't exist yet (magenta)
            _rt.Create();
            var active = RenderTexture.active;
            RenderTexture.active = _rt;
            GL.Clear(true, true, Color.black);
            RenderTexture.active = active;
            var camGo = new GameObject("Binocular Lens Camera");
            _lensCam = camGo.AddComponent<Camera>();
            _lensCam.fieldOfView = zoomFov;
            _lensCam.nearClipPlane = 0.5f;        // past the binoculars (the view quad is on a layer it skips)
            _lensCam.farClipPlane = 400f;
            _lensCam.targetTexture = _rt;
            _lensCam.aspect = aspect;
            _lensCam.stereoTargetEye = StereoTargetEyeMask.None;
            _lensCam.enabled = false;
            var main = Camera.main;
            var data = _lensCam.GetUniversalAdditionalCameraData();
            data.renderShadows = false;           // night: they're faint anyway, and this camera is a second full render
            data.antialiasing = AntialiasingMode.None;
            // no post-processing: URP's on-tile post pass can't take the 4x MSAA picture (sample count mismatch), and
            // the lens shader's gain does the brightening
            data.renderPostProcessing = false;
            if (main != null)
            {
                _lensCam.clearFlags = main.clearFlags;
                _lensCam.backgroundColor = main.backgroundColor;
                _lensCam.cullingMask = main.cullingMask;
                _lensCam.allowHDR = main.allowHDR;
                // before the main camera each frame, so the view never shows last frame's (or no) picture
                _lensCam.depth = main.depth - 1f;
            }

            _view = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _view.name = "Binocular View";
            // the quad is far out in front of the lens camera too: keep it out of the lens's own picture
            int layer = ViewLayer(main != null ? main.cullingMask : ~0);
            _view.layer = layer;
            _lensCam.cullingMask &= ~(1 << layer);
            Destroy(_view.GetComponent<Collider>());
            // about 133 degrees across, past the edges of any view
            _view.transform.localScale = Vector3.one * viewDistance * Across;
            var r = _view.GetComponent<MeshRenderer>();
            _viewMat = new Material(lensMaterial) { mainTexture = _rt };
            _viewMat.SetFloat("_Radius", Radius);
            _viewMat.SetFloat("_Apart", Apart);
            _viewMat.SetFloat("_Gain", gain);
            _viewMat.SetFloat("_Compass", compass);
            _viewMat.SetFloat("_Open", 0f);
            r.sharedMaterial = _viewMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            _view.SetActive(false);
        }

        /// <summary>An unnamed layer the main camera draws, for the view quad (the lens camera leaves it out).</summary>
        static int ViewLayer(int mainMask)
        {
            for (int i = 31; i >= 8; i--)
                if (string.IsNullOrEmpty(LayerMask.LayerToName(i)) && (mainMask & (1 << i)) != 0) return i;
            return 2;   // Ignore Raycast
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            RenderPipelineManager.beginCameraRendering -= BeforeLens;
            RenderPipelineManager.endCameraRendering -= AfterLens;
            if (_fogChanged) AfterLens(default, _lensCam);
            SetLooking(false);
            _open = 0f;
            if (_view != null) _view.SetActive(false);
            if (_lensCam != null) _lensCam.enabled = false;
            if (_howTo != null) _howTo.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (_howTo != null) Destroy(_howTo.gameObject);
            if (_lensCam != null) Destroy(_lensCam.gameObject);
            if (_view != null) Destroy(_view);
            if (_viewMat != null) Destroy(_viewMat);
            if (_rt != null) _rt.Release();
        }

        static bool FHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.fKey.isPressed;
#else
            return Input.GetKey(KeyCode.F);
#endif
        }

        static bool GPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.G);
#endif
        }
    }
}
