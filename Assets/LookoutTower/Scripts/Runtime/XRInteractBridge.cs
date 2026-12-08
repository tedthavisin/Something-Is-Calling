using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LookoutTower
{
    /// <summary>
    /// Lets VR controllers use the same <see cref="IInteractable"/>s as the desktop explorer: point a controller at a
    /// door, the trapdoor, a window, the fire finder or a radio reply and pull its trigger. What a free controller points
    /// at is told so if it's an <see cref="IAimTarget"/> (the reply rows light up). For testing, Y or B (or T on the keyboard)
    /// jumps between the path and the cab, like T on the desktop, which saves the 20-flight climb. The jump only works in
    /// the Editor and development builds (or with <see cref="cabJumpInReleaseBuilds"/>): Y and B are buttons players
    /// press.
    /// </summary>
    public class XRInteractBridge : MonoBehaviour
    {
        public Transform leftController;
        public Transform rightController;
        [Tooltip("Rig root moved by the cab jump (the XR Origin).")]
        public Transform rigRoot;
        public Transform cabSpawn;
        [Tooltip("How far a controller reaches when pointing, in metres. 6 reaches the radio's replies from anywhere in the cab.")]
        public float reach = 6f;
        [Tooltip("Let Y / B jump between the path and the cab in release builds too. It always works in the Editor and development builds.")]
        public bool cabJumpInReleaseBuilds;
        [Tooltip("Material for the prompt shown beside what a controller points at (e.g. \"Open door\"). Empty = the font's own.")]
        public Material promptMaterial;
        [Tooltip("Prompt text height, as a fraction of its distance from the eyes.")]
        public float promptSize = 0.03f;

        InputAction _leftTrigger, _rightTrigger, _cabJump;
        readonly RaycastHit[] _hits = new RaycastHit[16];
        IAimTarget _aimedLeft, _aimedRight;
        TextMesh _leftPrompt, _rightPrompt;
        Vector3 _groundSpawn;
        Quaternion _groundRot;

        void OnEnable()
        {
            _leftTrigger = new InputAction("LeftInteract", InputActionType.Button, "<XRController>{LeftHand}/triggerPressed");
            _rightTrigger = new InputAction("RightInteract", InputActionType.Button, "<XRController>{RightHand}/triggerPressed");
            _leftTrigger.Enable();
            _rightTrigger.Enable();
            if (Debug.isDebugBuild || cabJumpInReleaseBuilds)
            {
                // Y on a Quest controller; B on the right one too, and T on the keyboard (same key as the desktop explorer),
                // because simulators don't always map a gamepad's Y to the left controller's Y.
                _cabJump = new InputAction("CabJump", InputActionType.Button, "<XRController>{LeftHand}/secondaryButton");
                _cabJump.AddBinding("<XRController>{RightHand}/secondaryButton");
                _cabJump.AddBinding("<Keyboard>/t");
                _cabJump.Enable();
            }
            if (rigRoot != null)
            {
                _groundSpawn = rigRoot.position;
                _groundRot = rigRoot.rotation;
            }
        }

        void OnDisable()
        {
            _leftTrigger?.Dispose();
            _rightTrigger?.Dispose();
            _cabJump?.Dispose();
            _cabJump = null;
            UpdateAim(null, null);
            if (_leftPrompt != null) _leftPrompt.gameObject.SetActive(false);
            if (_rightPrompt != null) _rightPrompt.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (_leftPrompt != null) Destroy(_leftPrompt.gameObject);
            if (_rightPrompt != null) Destroy(_rightPrompt.gameObject);
        }

        void Update()
        {
            if (SomethingIsCalling.StartScreen.Showing)
            {
                // the start card is up: its trigger press begins the night, it doesn't reach the cab
                ShowPrompt(ref _leftPrompt, null, default);
                ShowPrompt(ref _rightPrompt, null, default);
                return;
            }
            if (_leftTrigger.WasPressedThisFrame()) TryInteract(leftController);
            if (_rightTrigger.WasPressedThisFrame()) TryInteract(rightController);
            if (_cabJump != null && _cabJump.WasPressedThisFrame()) CabJump();
            var left = Find(leftController, out var leftPoint) as IAimTarget;
            var right = Find(rightController, out var rightPoint) as IAimTarget;
            UpdateAim(left, right);
            ShowPrompt(ref _leftPrompt, left, leftPoint);
            // both hands on the same thing: one label is enough
            ShowPrompt(ref _rightPrompt, ReferenceEquals(right, left) ? null : right, rightPoint);
        }

        /// <summary>A short label just in front of what a hand points at, saying what its trigger does.</summary>
        void ShowPrompt(ref TextMesh label, IAimTarget target, Vector3 point)
        {
            string text = target != null && target.ShowsPrompt && !PlayerHud.Hidden ? ((IInteractable)target).Prompt : null;
            var cam = Camera.main;
            if (string.IsNullOrEmpty(text) || cam == null)
            {
                if (label != null && label.gameObject.activeSelf) label.gameObject.SetActive(false);
                return;
            }
            if (label == null) label = MakePrompt();
            if (!label.gameObject.activeSelf) label.gameObject.SetActive(true);
            var eye = cam.transform.position;
            Vector3 toEye = eye - point;
            float distance = toEye.magnitude;
            // pulled a little toward the eyes so it isn't inside the door, and a touch above the ray's end
            var at = point + toEye.normalized * Mathf.Min(0.12f, distance * 0.3f) + Vector3.up * distance * promptSize * 1.2f;
            label.transform.SetPositionAndRotation(at, Quaternion.LookRotation(at - eye, Vector3.up));
            label.characterSize = distance * promptSize / 6.4f;     // 64 pt: about ten character sizes tall
            if (label.text != text) label.text = text;
        }

        TextMesh MakePrompt()
        {
            var go = new GameObject("VR Aim Prompt");
            var text = go.AddComponent<TextMesh>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 64;
            text.anchor = TextAnchor.LowerCenter;
            text.alignment = TextAlignment.Center;
            text.color = new Color(1f, 0.9f, 0.65f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = promptMaterial != null ? promptMaterial : text.font.material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            // a text material of our own doesn't know the font's texture: without this every letter is a solid block
            if (promptMaterial != null) go.AddComponent<SomethingIsCalling.WorldLabel>();
            // after the other see-through things (the fogged door window was drawn over it), still hidden by walls
            r.material.renderQueue = 3100;
            go.SetActive(false);
            return text;
        }

        /// <summary>Tells what each hand points at now that it's aimed at, and what neither hand points at any more that it isn't.</summary>
        void UpdateAim(IAimTarget left, IAimTarget right)
        {
            void Drop(IAimTarget old)
            {
                if (old != null && !ReferenceEquals(old, left) && !ReferenceEquals(old, right) && !(old is Object o && o == null))
                    old.SetAimed(false);
            }
            Drop(_aimedLeft);
            Drop(_aimedRight);
            left?.SetAimed(true);
            right?.SetAimed(true);
            _aimedLeft = left;
            _aimedRight = right;
        }

        void TryInteract(Transform hand)
        {
            var target = Find(hand);
            if (target == null) return;
            target.Interact();
            if (target is HingedOpenable h && h.locked) Debug.Log($"[LookoutTower] The {h.displayName} won't budge.");
        }

        /// <summary>What this controller points at within <see cref="reach"/>, or null (also while it holds something).</summary>
        IInteractable Find(Transform hand) => Find(hand, out _);

        IInteractable Find(Transform hand, out Vector3 point)
        {
            point = default;
            if (hand == null || !hand.gameObject.activeInHierarchy || Holding(hand)) return null;   // a held item's trigger is its own (e.g. the flashlight switch)
            var ray = new Ray(hand.position, hand.forward);
            // nearest hit that isn't part of the rig itself (its CharacterController body can sit in the ray's path)
            int n = Physics.RaycastNonAlloc(ray, _hits, reach, ~0, QueryTriggerInteraction.Ignore);
            Collider nearest = null;
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var c = _hits[i].collider;
                if (rigRoot != null && c.transform.IsChildOf(rigRoot)) continue;
                if (_hits[i].distance < best) { best = _hits[i].distance; nearest = c; point = _hits[i].point; }
            }
            if (nearest == null) return null;
            // something small (binoculars, the trapdoor bolt): the label goes over the top of it, not into its side
            var b = nearest.bounds;
            if (Mathf.Max(b.size.x, b.size.y, b.size.z) < 0.35f) point.y = Mathf.Max(point.y, b.max.y + 0.01f);
            return nearest.GetComponentInParent<IInteractable>();
        }

        readonly System.Collections.Generic.Dictionary<Transform, UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor[]> _interactors =
            new System.Collections.Generic.Dictionary<Transform, UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor[]>();

        /// <summary>Whether this controller is holding something (an XRI grab), whose trigger then belongs to that item.</summary>
        bool Holding(Transform hand)
        {
            if (!_interactors.TryGetValue(hand, out var interactors))
                _interactors[hand] = interactors = hand.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor>(true);
            foreach (var interactor in interactors)
                if (interactor.hasSelection) return true;
            return false;
        }

        void CabJump()
        {
            if (rigRoot == null || cabSpawn == null) return;
            var origin = rigRoot.GetComponent<XROrigin>();
            var head = origin != null && origin.Camera != null ? origin.Camera.transform : rigRoot;
            bool inCab = Vector3.Distance(head.position, cabSpawn.position) < 8f;
            Vector3 targetPos = inCab ? _groundSpawn : cabSpawn.position;
            Quaternion targetRot = inCab ? _groundRot : cabSpawn.rotation;

            var cc = rigRoot.GetComponentInChildren<CharacterController>();
            if (cc != null) cc.enabled = false;
            if (origin != null)
            {
                // Turn so the head faces the target's forward, then put the HEAD (not the rig's floor origin) on the
                // target: the player may be standing well off-centre in their play area.
                Vector3 camFwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
                Vector3 tgtFwd = Vector3.ProjectOnPlane(targetRot * Vector3.forward, Vector3.up);
                if (camFwd.sqrMagnitude > 1e-4f && tgtFwd.sqrMagnitude > 1e-4f)
                    origin.RotateAroundCameraUsingOriginUp(Vector3.SignedAngle(camFwd, tgtFwd, Vector3.up));
                Vector3 p = rigRoot.position;
                p.x += targetPos.x - head.position.x;
                p.z += targetPos.z - head.position.z;
                p.y = targetPos.y;
                rigRoot.position = p;
            }
            else rigRoot.SetPositionAndRotation(targetPos, targetRot);
            if (cc != null) cc.enabled = true;
            var guard = rigRoot.GetComponent<VrBodyGuard>();
            if (guard != null) guard.SnapBodyToHead();
        }
    }
}
