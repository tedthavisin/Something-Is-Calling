using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace LookoutTower
{
    /// <summary>
    /// VR comfort settings: the menu button on the left controller opens a small panel in front of the eyes. Point at a
    /// row and pull the trigger (like a door or a reply): the snap-turn angle steps through <see cref="snapAngles"/>,
    /// "Reset height" puts the eyes back at the standard height from wherever the player is now (seated or standing),
    /// and "Close" (or the menu button again) puts it away. The snap angle is remembered between sessions.
    /// </summary>
    public class VrComfortMenu : MonoBehaviour
    {
        public SnapTurnProvider snapTurn;
        public VREyeHeight eyes;
        [Tooltip("Material for the rows' text (e.g. M_WorldText). Empty = the font's own.")]
        public Material textMaterial;
        public float[] snapAngles = { 30f, 45f, 60f, 90f };
        [Tooltip("How far in front of the eyes the panel opens, in metres.")]
        public float distance = 0.9f;

        const string SnapKey = "vr.snapTurnAngle";
        static readonly Color PanelColor = new Color(0.05f, 0.05f, 0.06f, 0.92f);

        InputAction _toggle;
        GameObject _panel;
        Row _snapRow;
        Material _panelMat;

        public bool IsOpen => _panel != null && _panel.activeSelf;

        void Awake()
        {
            if (snapTurn == null) snapTurn = GetComponentInChildren<SnapTurnProvider>(true);
            if (eyes == null) eyes = GetComponent<VREyeHeight>();
            if (snapTurn != null && PlayerPrefs.HasKey(SnapKey)) snapTurn.turnAmount = PlayerPrefs.GetFloat(SnapKey);
        }

        void OnEnable()
        {
            _toggle = new InputAction("ComfortMenu", InputActionType.Button, "<XRController>{LeftHand}/menuButton");
            _toggle.AddBinding("<XRController>{LeftHand}/start");
            _toggle.Enable();
        }

        void OnDisable()
        {
            _toggle?.Dispose();
            _toggle = null;
            Show(false);
        }

        void OnDestroy()
        {
            if (_panel != null) Destroy(_panel);
            if (_panelMat != null) Destroy(_panelMat);
        }

        void Update()
        {
            if (_toggle != null && _toggle.WasPressedThisFrame()) Show(!IsOpen);
            if (IsOpen && PlayerHud.Hidden) Show(false);
        }

        public void Show(bool open)
        {
            if (open == IsOpen) return;
            if (!open) { _panel.SetActive(false); return; }
            var cam = Camera.main;
            if (cam == null) return;
            if (_panel == null) Build();
            // level, in front of where the player faces, a little below the eyes
            var head = cam.transform;
            var flat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (flat.sqrMagnitude < 1e-4f) flat = head.rotation * Vector3.up;
            flat.Normalize();
            _panel.transform.SetPositionAndRotation(head.position + flat * distance - Vector3.up * 0.12f,
                                                     Quaternion.LookRotation(flat, Vector3.up));
            Refresh();
            _panel.SetActive(true);
        }

        void Build()
        {
            // not under the rig: the pointing bridge skips the rig's own colliders. Layer 2 (Ignore Raycast) keeps
            // VrBodyGuard from treating the panel as a wall.
            _panel = new GameObject("VR Comfort Menu");
            _panel.layer = 2;
            var back = GameObject.CreatePrimitive(PrimitiveType.Quad);
            back.name = "Back";
            back.layer = 2;
            Destroy(back.GetComponent<Collider>());
            back.transform.SetParent(_panel.transform, false);
            back.transform.localPosition = new Vector3(0f, 0f, 0.01f);
            back.transform.localScale = new Vector3(0.56f, 0.36f, 1f);
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null)
            {
                _panelMat = new Material(shader);
                _panelMat.SetColor("_BaseColor", PanelColor);
                back.GetComponent<MeshRenderer>().sharedMaterial = _panelMat;
            }
            back.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Label("Comfort", new Vector3(0f, 0.135f, 0f), 0.0042f, new Color(0.75f, 0.75f, 0.72f));
            _snapRow = AddRow("Snap", new Vector3(0f, 0.06f, 0f), NextSnapAngle);
            AddRow("Reset height", new Vector3(0f, -0.02f, 0f), ResetHeight).Text = "Reset height";
            AddRow("Close", new Vector3(0f, -0.1f, 0f), () => Show(false)).Text = "Close";
            _panel.SetActive(false);
        }

        void Refresh()
        {
            if (_snapRow != null)
                _snapRow.Text = snapTurn != null ? $"Snap turn: {snapTurn.turnAmount:0}°" : "Snap turn: (none)";
        }

        void NextSnapAngle()
        {
            if (snapTurn == null || snapAngles == null || snapAngles.Length == 0) return;
            int at = Array.FindIndex(snapAngles, a => Mathf.Approximately(a, snapTurn.turnAmount));
            snapTurn.turnAmount = snapAngles[(at + 1) % snapAngles.Length];
            PlayerPrefs.SetFloat(SnapKey, snapTurn.turnAmount);
            Refresh();
        }

        void ResetHeight()
        {
            if (eyes != null) eyes.Recalibrate();
        }

        TextMesh Label(string text, Vector3 at, float size, Color color)
        {
            var go = new GameObject(text);
            go.layer = 2;
            go.transform.SetParent(_panel.transform, false);
            go.transform.localPosition = at;
            var mesh = go.AddComponent<TextMesh>();
            mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.fontSize = 64;
            mesh.characterSize = size;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = color;
            mesh.text = text;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = textMaterial != null ? textMaterial : mesh.font.material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // a text material of our own doesn't know the font's texture: without this every letter is a solid block
            if (textMaterial != null) go.AddComponent<SomethingIsCalling.WorldLabel>();
            return mesh;
        }

        Row AddRow(string name, Vector3 at, Action press)
        {
            var label = Label(name, at, 0.0055f, Row.Normal);
            var box = label.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(0.5f, 0.07f, 0.02f);
            var row = label.gameObject.AddComponent<Row>();
            row.label = label;
            row.press = press;
            return row;
        }

        /// <summary>One line of the menu: pointing lights it, the trigger presses it.</summary>
        public class Row : MonoBehaviour, IInteractable, IAimTarget
        {
            public static readonly Color Normal = new Color(0.92f, 0.9f, 0.85f);
            static readonly Color Aimed = new Color(1f, 0.82f, 0.35f);

            public TextMesh label;
            public Action press;

            public string Text
            {
                get => label != null ? label.text : "";
                set { if (label != null) label.text = value; }
            }

            public string Prompt => Text;
            public void Interact() => press?.Invoke();
            public bool ShowsPrompt => false;
            public void SetAimed(bool aimed) { if (label != null) label.color = aimed ? Aimed : Normal; }
            void OnDisable() => SetAimed(false);
        }
    }
}
