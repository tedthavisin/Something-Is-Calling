using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;

namespace LookoutTower
{
    /// <summary>
    /// Starts every VR player's eyes at the same height above the cab floor (<see cref="eyeHeight"/>, the desktop
    /// player's eye height), however tall they are and whether they stand or sit.
    /// The rig tracks from where the headset was when the app started (Device tracking). Once tracking settles this
    /// measures the head and lifts the camera so the eyes are at <see cref="eyeHeight"/>. From then on the player's own
    /// movement counts: crouching in real life crouches in the game.
    /// Recentering (hold the Meta button on a Quest) measures again, and so does <see cref="Recalibrate"/>.
    /// <code>
    /// eyeHeight.Recalibrate();   // e.g. from a "reset height" button in a pause menu
    /// </code>
    /// </summary>
    [RequireComponent(typeof(XROrigin))]
    public class VREyeHeight : MonoBehaviour
    {
        [Tooltip("Eye height above the floor every player starts at, in metres. The desktop player's is 1.65.")]
        public float eyeHeight = 1.65f;
        [Tooltip("Wait this long after tracking starts, or after a recenter, before measuring, so the pose has settled.")]
        public float settleTime = 0.5f;

        /// <summary>Head height (in tracking space) at the last measurement.</summary>
        public float MeasuredHeadHeight { get; private set; }

        /// <summary>How far the view is lowered below <see cref="eyeHeight"/> (a crouch: <see cref="VrCrouch"/>), in metres.</summary>
        public float Lowered
        {
            get => _lowered;
            set
            {
                _lowered = Mathf.Max(0f, value);
                if (_origin != null) _origin.CameraYOffset = eyeHeight - (_measured ? MeasuredHeadHeight : 0f) - _lowered;
            }
        }

        float _lowered;
        bool _measured;

        XROrigin _origin;
        readonly List<XRInputSubsystem> _inputs = new List<XRInputSubsystem>();
        float _measureAt = -1f;

        void Awake()
        {
            _origin = GetComponent<XROrigin>();
            // Device tracking puts the origin at the headset rather than the floor, so CameraYOffset sets the height.
            _origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
            _origin.CameraYOffset = eyeHeight;
        }

        void OnEnable()
        {
            SubsystemManager.GetSubsystems(_inputs);
            foreach (var s in _inputs) s.trackingOriginUpdated += OnRecentered;
            Recalibrate();
        }

        void OnDisable()
        {
            foreach (var s in _inputs) s.trackingOriginUpdated -= OnRecentered;
        }

        void OnRecentered(XRInputSubsystem _) => Recalibrate();

        /// <summary>Measure the head again (after <see cref="settleTime"/>) and put the eyes back at eyeHeight.</summary>
        public void Recalibrate() => _measureAt = Time.unscaledTime + settleTime;

        void LateUpdate()
        {
            if (_measureAt < 0f || Time.unscaledTime < _measureAt || !HeadTracked()) return;
            _measureAt = -1f;
            // The camera's local height is the head's height in tracking space (about 0 just after a recenter).
            MeasuredHeadHeight = _origin.Camera.transform.localPosition.y;
            _measured = true;
            _origin.CameraYOffset = eyeHeight - MeasuredHeadHeight - _lowered;
            Debug.Log($"[LookoutTower] VR eye height set to {eyeHeight:F2} m (headset measured at {MeasuredHeadHeight:F2} m)");
        }

        static bool HeadTracked()
        {
            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!head.isValid) return false;
            // Runtimes that don't report isTracked count as tracked once the head device exists.
            return !head.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) || tracked;
        }
    }
}
