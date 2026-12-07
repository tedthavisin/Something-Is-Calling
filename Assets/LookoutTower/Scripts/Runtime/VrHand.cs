using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LookoutTower
{
    /// <summary>
    /// Shows a gloved hand holding the controller instead of the controller model. Put it on the rig's
    /// <c>Left Controller</c> / <c>Right Controller</c> (the objects that follow the tracked controllers).
    /// <para>
    /// The fingers follow the controller: the grip curls the middle, ring and little fingers, the trigger curls the
    /// index finger (squeeze the grip and let go of the trigger to point), and resting the thumb on the stick or a
    /// face button lowers the thumb. The poke point moves to the index fingertip, so you press the radio's buttons
    /// with the finger you see.
    /// </para>
    /// The hand model is a skinned OpenXR hand (joints named <c>XRHand_IndexProximal</c> and so on, fingers along +z,
    /// palm toward -y), such as <c>OpenXRLeftHand.fbx</c> in the Meta XR Core SDK.
    /// <code>
    /// leftHand.SetPose(grip: 1f, trigger: 0f, thumb: 1f);   // e.g. to preview a pose in the Editor
    /// </code>
    /// </summary>
    public class VrHand : MonoBehaviour
    {
        [Tooltip("The skinned hand model to show (OpenXRLeftHand.fbx or OpenXRRightHand.fbx).")]
        public GameObject handModel;
        public bool rightHand;
        public Material material;

        [Header("Placement (controller space)")]
        [Tooltip("Where the left wrist sits, in metres; the right hand mirrors it (x flipped).")]
        public Vector3 wristPosition = new Vector3(-0.035f, 0.019f, -0.133f);
        [Tooltip("Turn of the hand in controller space, in degrees, from fingers-forward with the back of the hand "
                 + "outward. The same value suits both hands.")]
        public Vector3 wristRotation = new Vector3(53f, 0f, 0f);

        [Header("Replaced parts")]
        [Tooltip("The controller model, hidden while the hand shows.")]
        public GameObject controllerVisual;
        [Tooltip("The poke interactor's attach point, moved to the index fingertip.")]
        public Transform pokePoint;

        [Header("Fingers")]
        [Tooltip("How fast the fingers follow the buttons (1/seconds).")]
        public float followSpeed = 18f;

        /// <summary>The hand model made at start, or null.</summary>
        public Transform Hand { get; private set; }

        // Curl in degrees around each joint's x axis, relaxed (button released) and full (button held).
        struct Joint
        {
            public Transform bone;
            public Quaternion rest;
            public Vector3 relaxed, full;
        }

        enum Source { Index, Grip, Thumb }

        static readonly (string bone, Source source, Vector3 relaxed, Vector3 full)[] Joints =
        {
            ("XRHand_IndexProximal",      Source.Index, new Vector3(18f, 0f, 0f), new Vector3(70f, 0f, 0f)),
            ("XRHand_IndexIntermediate",  Source.Index, new Vector3(20f, 0f, 0f), new Vector3(85f, 0f, 0f)),
            ("XRHand_IndexDistal",        Source.Index, new Vector3(10f, 0f, 0f), new Vector3(45f, 0f, 0f)),
            ("XRHand_MiddleProximal",     Source.Grip,  new Vector3(25f, 0f, 0f), new Vector3(80f, 0f, 0f)),
            ("XRHand_MiddleIntermediate", Source.Grip,  new Vector3(25f, 0f, 0f), new Vector3(95f, 0f, 0f)),
            ("XRHand_MiddleDistal",       Source.Grip,  new Vector3(10f, 0f, 0f), new Vector3(50f, 0f, 0f)),
            ("XRHand_RingProximal",       Source.Grip,  new Vector3(28f, 0f, 0f), new Vector3(85f, 0f, 0f)),
            ("XRHand_RingIntermediate",   Source.Grip,  new Vector3(25f, 0f, 0f), new Vector3(95f, 0f, 0f)),
            ("XRHand_RingDistal",         Source.Grip,  new Vector3(10f, 0f, 0f), new Vector3(50f, 0f, 0f)),
            ("XRHand_LittleProximal",     Source.Grip,  new Vector3(30f, 0f, 0f), new Vector3(90f, 0f, 0f)),
            ("XRHand_LittleIntermediate", Source.Grip,  new Vector3(25f, 0f, 0f), new Vector3(90f, 0f, 0f)),
            ("XRHand_LittleDistal",       Source.Grip,  new Vector3(10f, 0f, 0f), new Vector3(45f, 0f, 0f)),
            ("XRHand_ThumbProximal",      Source.Thumb, new Vector3(0f, 0f, 0f),  new Vector3(20f, 0f, 0f)),
            ("XRHand_ThumbDistal",        Source.Thumb, new Vector3(5f, 0f, 0f),  new Vector3(30f, 0f, 0f)),
        };

        readonly List<(Joint joint, Source source)> _joints = new List<(Joint, Source)>();
        InputAction _grip, _trigger, _thumb;
        float _gripValue, _triggerValue, _thumbValue;

        void Awake()
        {
            if (handModel == null) return;
            Hand = Instantiate(handModel, transform, false).transform;
            Hand.name = rightHand ? "Right Hand" : "Left Hand";
            Place(Hand);
            foreach (var r in Hand.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (material != null) r.sharedMaterial = material;
                r.updateWhenOffscreen = true;   // small, and its bounds move with the fingers
            }
            FindJoints(Hand, _joints);

            if (controllerVisual != null) controllerVisual.SetActive(false);
            var tip = FindBone(Hand, "XRHand_IndexTip");
            if (pokePoint != null && tip != null)
            {
                pokePoint.SetParent(tip, false);
                pokePoint.localPosition = Vector3.zero;
                pokePoint.localRotation = Quaternion.identity;
                // the controller's poke ring would sit on the fingertip; the finger shows where it is
                foreach (var r in pokePoint.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            }

            string hand = rightHand ? "{RightHand}" : "{LeftHand}";
            _grip = new InputAction("Hand Grip", InputActionType.Value, $"<XRController>{hand}/grip");
            _trigger = new InputAction("Hand Trigger", InputActionType.Value, $"<XRController>{hand}/trigger");
            _thumb = new InputAction("Hand Thumb Rest", InputActionType.Button);
            foreach (var control in new[] { "thumbstickTouched", "primaryTouched", "secondaryTouched", "thumbrestTouched" })
                _thumb.AddBinding($"<XRController>{hand}/{control}");
        }

        void OnEnable()
        {
            _grip?.Enable();
            _trigger?.Enable();
            _thumb?.Enable();
        }

        void OnDisable()
        {
            _grip?.Disable();
            _trigger?.Disable();
            _thumb?.Disable();
        }

        void OnDestroy()
        {
            _grip?.Dispose();
            _trigger?.Dispose();
            _thumb?.Dispose();
        }

        void Update()
        {
            if (_joints.Count == 0) return;
            float k = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
            _gripValue = Mathf.Lerp(_gripValue, _grip.ReadValue<float>(), k);
            _triggerValue = Mathf.Lerp(_triggerValue, _trigger.ReadValue<float>(), k);
            _thumbValue = Mathf.Lerp(_thumbValue, _thumb.IsPressed() ? 1f : 0f, k);
            Pose(_joints, _gripValue, _triggerValue, _thumbValue);
        }

        /// <summary>Poses the fingers now: grip, trigger and thumb each 0 (released) to 1 (held / resting).</summary>
        public void SetPose(float grip, float trigger, float thumb)
        {
            _gripValue = grip;
            _triggerValue = trigger;
            _thumbValue = thumb;
            Pose(_joints, grip, trigger, thumb);
        }

        /// <summary>Puts a hand model's wrist at <see cref="wristPosition"/> / <see cref="wristRotation"/>.</summary>
        public void Place(Transform hand)
        {
            var wrist = FindBone(hand, "XRHand_Wrist");
            if (wrist == null) return;
            // The joints are in metres but the model's import scales its skeleton by 100: bring it back to life size.
            float scale = wrist.lossyScale.x / Mathf.Max(1e-6f, transform.lossyScale.x);
            if (Mathf.Abs(scale - 1f) > 0.01f) hand.localScale /= scale;
            // fingers forward (+z), back of the hand outward: -x for the left hand, +x for the right
            Quaternion wristRot = Quaternion.Euler(wristRotation)
                                  * Quaternion.LookRotation(Vector3.forward, rightHand ? Vector3.right : Vector3.left);
            Quaternion wristInModel = Quaternion.Inverse(hand.rotation) * wrist.rotation;
            hand.localRotation = wristRot * Quaternion.Inverse(wristInModel);
            hand.localPosition = Vector3.zero;
            Vector3 at = rightHand ? new Vector3(-wristPosition.x, wristPosition.y, wristPosition.z) : wristPosition;
            hand.position += transform.TransformPoint(at) - wrist.position;
        }

        /// <summary>Poses a freshly made hand model (for previews): grip, trigger and thumb each 0 to 1.</summary>
        public static void PoseModel(Transform hand, float grip, float trigger, float thumb)
        {
            var joints = new List<(Joint, Source)>();
            FindJoints(hand, joints);
            Pose(joints, grip, trigger, thumb);
        }

        static void FindJoints(Transform hand, List<(Joint, Source)> into)
        {
            into.Clear();
            foreach (var (name, source, relaxed, full) in Joints)
            {
                var bone = FindBone(hand, name);
                if (bone == null) continue;
                into.Add((new Joint { bone = bone, rest = bone.localRotation, relaxed = relaxed, full = full }, source));
            }
        }

        static void Pose(List<(Joint joint, Source source)> joints, float grip, float trigger, float thumb)
        {
            foreach (var (joint, source) in joints)
            {
                float t = source == Source.Index ? trigger : source == Source.Grip ? grip : thumb;
                joint.bone.localRotation = joint.rest * Quaternion.Euler(Vector3.Lerp(joint.relaxed, joint.full, t));
            }
        }

        static Transform FindBone(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }
    }
}
