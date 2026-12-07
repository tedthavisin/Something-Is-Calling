using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// VR: a belt at the player's waist with a holster on each hip (<see cref="ToolHolster"/>): the flashlight on the
    /// left, the mallet on the right. Let go of a tool by its holster and it hangs there, so both hands are free for
    /// the radio or the generator's cord; reach down and grab it to take it out.
    /// <para>
    /// The belt follows the body, not the head: under the eyes, a little behind them, at a share of their height (so it
    /// drops when the player crouches), and only turning once the head has looked well off to one side, like hips do.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-150)]   // before the interaction manager moves what hangs in the holsters
    public class ToolBelt : MonoBehaviour
    {
        [Tooltip("The player's head (the VR camera).")]
        public Transform head;
        [Tooltip("The rig's floor (the XR Origin).")]
        public Transform floor;
        [Tooltip("Waist height as a share of eye height above the floor.")]
        [Range(0.4f, 0.8f)] public float waist = 0.6f;
        [Tooltip("Metres the waist is behind the eyes.")]
        public float behindEyes = 0.1f;
        [Tooltip("Degrees the head can turn before the belt turns with it.")]
        public float turnFreely = 40f;
        [Tooltip("How quickly it comes round to face where the head faces, once turned.")]
        public float settle = 1.5f;
        [Tooltip("Its tools' colliders never block the rig's own CharacterController (they hang inside it).")]
        public CharacterController body;
        public ToolHolster[] holsters;

        float _yaw;
        bool _placed;

        void OnEnable()
        {
            _placed = false;
            Application.onBeforeRender += Track;
            IgnoreBody();
        }

        void OnDisable() => Application.onBeforeRender -= Track;

        void Update() => Follow(true);

        // again just before drawing, after the head's last tracking update, so the belt doesn't trail the body
        void Track() => Follow(false);

        void IgnoreBody()
        {
            if (body == null || holsters == null) return;
            foreach (var holster in holsters)
            {
                if (holster == null || holster.accepts == null) continue;
                foreach (var c in holster.accepts.GetComponentsInChildren<Collider>(true))
                    Physics.IgnoreCollision(body, c, true);
            }
        }

        void Follow(bool turn)
        {
            if (head == null) return;
            // which way the face points, flat; looking straight down at the belt, the top of the head says it
            var flat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (flat.sqrMagnitude < 0.25f) flat = Vector3.ProjectOnPlane(head.forward + head.up, Vector3.up);
            float headYaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            if (!_placed) { _yaw = headYaw; _placed = true; }
            float off = Mathf.DeltaAngle(_yaw, headYaw);
            if (Mathf.Abs(off) > turnFreely) _yaw += off - Mathf.Sign(off) * turnFreely;          // the hips turn
            if (turn) _yaw = Mathf.LerpAngle(_yaw, headYaw, 1f - Mathf.Exp(-settle * Time.deltaTime));   // and settle

            var facing = Quaternion.Euler(0f, _yaw, 0f);
            float floorY = floor != null ? floor.position.y : head.position.y - 1.6f;
            float eyes = Mathf.Max(0.5f, head.position.y - floorY);
            var at = head.position - facing * Vector3.forward * behindEyes;
            at.y = floorY + eyes * waist;
            transform.SetPositionAndRotation(at, facing);
        }
    }
}
