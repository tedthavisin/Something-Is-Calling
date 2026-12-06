using UnityEngine;
using UnityEngine.InputSystem;

namespace LookoutTower
{
    /// <summary>
    /// VR crouch: click either thumbstick to lower the view to <see cref="crouchEyeHeight"/> (lower still at a
    /// <see cref="KneelSpot"/>), and again to stand. It works the same seated or standing, since it moves the view, not
    /// the player. Teleporting stands you back up. Needs the rig's <see cref="VREyeHeight"/>.
    /// <code>
    /// crouch.Crouched = true;   // e.g. from a menu
    /// </code>
    /// </summary>
    [RequireComponent(typeof(VREyeHeight))]
    public class VrCrouch : MonoBehaviour
    {
        [Tooltip("Eye height above the floor while crouched, in metres (a KneelSpot can go lower).")]
        public float crouchEyeHeight = 1.0f;
        [Tooltip("Seconds to go down or come up.")]
        public float moveTime = 0.25f;

        VREyeHeight _eyes;
        InputAction _click;
        UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationProvider _teleport;
        float _velocity;

        public bool Crouched { get; set; }

        void Awake() => _eyes = GetComponent<VREyeHeight>();

        void OnEnable()
        {
            _click = new InputAction("Crouch", InputActionType.Button, "<XRController>{RightHand}/thumbstickClicked");
            _click.AddBinding("<XRController>{LeftHand}/thumbstickClicked");
            _click.Enable();
            _teleport = GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationProvider>(true);
            if (_teleport != null) _teleport.locomotionEnded += StandUp;
        }

        void StandUp(UnityEngine.XR.Interaction.Toolkit.Locomotion.LocomotionProvider _) => Crouched = false;

        void OnDisable()
        {
            _click?.Dispose();
            _click = null;
            if (_teleport != null) _teleport.locomotionEnded -= StandUp;
            Crouched = false;
            if (_eyes != null) _eyes.Lowered = 0f;
        }

        void Update()
        {
            if (_click != null && _click.WasPressedThisFrame())
            {
                Crouched = !Crouched;
                if (Crouched) KneelSpot.Learned = true;
            }

            float target = 0f;
            if (Crouched)
            {
                var cam = Camera.main;
                float eye = KneelSpot.EyeHeightNear(cam != null ? cam.transform.position : transform.position, crouchEyeHeight);
                target = Mathf.Max(0f, _eyes.eyeHeight - eye);
            }
            _eyes.Lowered = Mathf.SmoothDamp(_eyes.Lowered, target, ref _velocity, moveTime * 0.5f);
        }
    }
}
