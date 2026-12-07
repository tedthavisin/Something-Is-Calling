using System.Collections;
using System.Collections.Generic;
using LookoutTower;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace SomethingIsCalling
{
    /// <summary>
    /// The title card the game opens on: the name, a line about the night ahead, the controls for the mode being
    /// played (VR or desktop), and how to begin. It's drawn on the same black curtain as the ending card, just in front
    /// of the eyes. Until the player begins, time stands still (nothing drains, the briefing waits), the HUD is off and
    /// the VR hands can't grab, point or teleport. A trigger, A/X, Enter, Space, E or a click begins; the curtain then
    /// fades and the night runs.
    /// <para>
    /// "Start the night again" on the ending card reloads the scene without this card (<see cref="SkipNext"/>).
    /// </para>
    /// </summary>
    public class StartScreen : MonoBehaviour
    {
        [Tooltip("Material using SomethingIsCalling/Curtain.")]
        public Material curtainMaterial;
        [Tooltip("Material for the card's text (SomethingIsCalling/WorldText).")]
        public Material textMaterial;
        [Tooltip("Finds the VR rig, whose hands are held still while the card is up.")]
        public PlayerModeSwitch modeSwitch;

        public string title = "SOMETHING IS CALLING";
        [TextArea] public string tagline = "Tower Four, Cold Creek district. Your first night on watch.\n" +
                                           "Keep the stove fed, keep the generator running, and keep listening.";
        public string footnote = "Best played with headphones.";
        [TextArea] public string vrControls = "Trigger: use what you point at      Grip: pick up and hold\n" +
                                              "Stick forward: teleport      Stick left or right: turn\n" +
                                              "Click a stick: crouch      Left menu button: comfort settings";
        [TextArea] public string desktopControls = "WASD: move      Mouse: look      Shift: run      C: crouch\n" +
                                                   "E: use      F: use what you hold      G: put it down\n" +
                                                   "On the radio: 1, 2 or 3 to answer";
        public float cardDistance = 0.6f;
        [Tooltip("Seconds the card is up before a press is taken (so a stray press doesn't skip it).")]
        public float acceptAfter = 1f;
        public float fadeSeconds = 1.2f;

        /// <summary>The card is up: the night hasn't begun.</summary>
        public static bool Showing { get; private set; }

        /// <summary>Set before reloading the scene to go straight into the night.</summary>
        public static bool SkipNext { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Showing = false;
            SkipNext = false;
        }

        Transform _curtain;
        Material _curtainMat;
        TextMesh _title, _tagline, _controls, _hint, _footnote;
        readonly Dictionary<TextMesh, Vector3> _offsets = new Dictionary<TextMesh, Vector3>();
        readonly List<Behaviour> _heldStill = new List<Behaviour>();
        InputAction _begin;
        float _shownAt;
        bool _vrShown, _modeKnown;

        void Awake()
        {
            // the HUD flag outlives a reload (the ending card turns it off): every night starts with it on
            PlayerHud.Hidden = false;
            if (SkipNext)
            {
                SkipNext = false;
                enabled = false;
                return;
            }
            Showing = true;
            Time.timeScale = 0f;
            PlayerHud.Hidden = true;
            if (modeSwitch == null) modeSwitch = FindAnyObjectByType<PlayerModeSwitch>(FindObjectsInactive.Include);
            if (modeSwitch != null && modeSwitch.xrRig != null)
                foreach (var interactor in modeSwitch.xrRig.GetComponentsInChildren<XRBaseInteractor>(true))
                    if (interactor.enabled)
                    {
                        interactor.enabled = false;
                        _heldStill.Add(interactor);
                    }
            Build();
            _shownAt = Time.unscaledTime;
        }

        void OnEnable()
        {
            _begin = new InputAction("Begin", InputActionType.Button);
            _begin.AddBinding("<XRController>/triggerPressed");
            _begin.AddBinding("<XRController>/primaryButton");
            _begin.AddBinding("<Keyboard>/enter");
            _begin.AddBinding("<Keyboard>/numpadEnter");
            _begin.AddBinding("<Keyboard>/space");
            _begin.AddBinding("<Keyboard>/e");
            _begin.AddBinding("<Mouse>/leftButton");
            _begin.Enable();
        }

        void OnDisable()
        {
            _begin?.Dispose();
            _begin = null;
        }

        void OnDestroy()
        {
            // leaving the scene with the card up: don't leave the next one frozen
            if (Showing)
            {
                Showing = false;
                Time.timeScale = 1f;
            }
            Clear();
        }

        void Build()
        {
            if (curtainMaterial == null) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Start Curtain";
            Destroy(go.GetComponent<Collider>());
            _curtain = go.transform;
            _curtain.localScale = Vector3.one * cardDistance * 4f;      // well past the edges of any view
            _curtainMat = new Material(curtainMaterial);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _curtainMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            SetAlpha(1f);
            if (textMaterial == null) return;
            // top to bottom: the name, the line about the night, the controls, how to begin
            _title = Text(title, 0.013f, new Vector3(0f, 0.15f, 0f), new Color(0.95f, 0.9f, 0.8f));
            _tagline = Text(tagline, 0.0052f, new Vector3(0f, 0.09f, 0f), new Color(0.8f, 0.8f, 0.78f));
            _tagline.anchor = TextAnchor.UpperCenter;
            _controls = Text("", 0.0042f, new Vector3(0f, -0.005f, 0f), new Color(0.7f, 0.68f, 0.62f));
            _controls.anchor = TextAnchor.UpperCenter;
            _hint = Text("", 0.0055f, new Vector3(0f, -0.16f, 0f), new Color(1f, 0.85f, 0.55f));
            _footnote = Text(footnote, 0.0036f, new Vector3(0f, -0.22f, 0f), new Color(0.55f, 0.55f, 0.55f));
            ShowMode(PlayerModeSwitch.VrActive);
        }

        TextMesh Text(string text, float size, Vector3 offset, Color color)
        {
            var go = new GameObject("Start Card Text");
            var mesh = go.AddComponent<TextMesh>();
            mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.fontSize = 64;
            mesh.characterSize = size;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = color;
            mesh.text = text;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = textMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<WorldLabel>();          // points our text material at the font's letters
            r.material.renderQueue = 4001;          // over the curtain
            _offsets[mesh] = offset;
            return mesh;
        }

        void ShowMode(bool vr)
        {
            _vrShown = vr;
            if (_controls != null) _controls.text = vr ? vrControls : desktopControls;
            if (_hint != null) _hint.text = vr ? "Pull a trigger to begin" : "Click, or press Enter, to begin";
        }

        void LateUpdate()
        {
            if (_curtain != null)
            {
                var cam = Camera.main;
                if (cam != null)
                {
                    var head = cam.transform;
                    var rot = head.rotation;
                    _curtain.SetPositionAndRotation(head.position + head.forward * cardDistance, rot);
                    foreach (var kv in _offsets)
                        kv.Key.transform.SetPositionAndRotation(
                            head.position + head.forward * (cardDistance - 0.01f) + rot * kv.Value, rot);
                }
            }
            if (!Showing) return;
            // the mode is settled a moment after the scene starts (the XR runtime gets a few seconds to show up)
            if (!_modeKnown && modeSwitch != null && !modeSwitch.enabled)
            {
                _modeKnown = true;
                ShowMode(PlayerModeSwitch.VrActive);
            }
            else if (PlayerModeSwitch.VrActive != _vrShown) ShowMode(PlayerModeSwitch.VrActive);
            // handled here, after every Update: the press that begins can't also open a door this frame
            if (Time.unscaledTime - _shownAt > acceptAfter && _begin != null && _begin.WasPressedThisFrame())
                Begin();
        }

        /// <summary>Starts the night: time runs again, the hands come back, and the curtain fades.</summary>
        public void Begin()
        {
            if (!Showing) return;
            Showing = false;
            Time.timeScale = 1f;
            foreach (var b in _heldStill) if (b != null) b.enabled = true;
            _heldStill.Clear();
            Debug.Log("[Night] Start screen: begun.");
            StartCoroutine(FadeOut());
        }

        IEnumerator FadeOut()
        {
            for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
            {
                float a = 1f - Mathf.Clamp01(t / fadeSeconds);
                SetAlpha(a);
                foreach (var kv in _offsets)
                {
                    var c = kv.Key.color;
                    c.a = a;
                    kv.Key.color = c;
                }
                yield return null;
            }
            Clear();
            PlayerHud.Hidden = false;
            enabled = false;
        }

        void SetAlpha(float alpha)
        {
            if (_curtainMat != null) _curtainMat.SetColor("_Color", new Color(0f, 0f, 0f, alpha));
        }

        void Clear()
        {
            if (_curtain != null) Destroy(_curtain.gameObject);
            _curtain = null;
            if (_curtainMat != null) Destroy(_curtainMat);
            _curtainMat = null;
            foreach (var t in _offsets.Keys) if (t != null) Destroy(t.gameObject);
            _offsets.Clear();
        }
    }
}
