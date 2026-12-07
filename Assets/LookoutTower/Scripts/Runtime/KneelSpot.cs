using System.Collections.Generic;
using UnityEngine;

namespace LookoutTower
{
    /// <summary>
    /// A place worth getting down low for (the missing plank on the east catwalk, where the stairs show through). Near
    /// it, crouching goes all the way down to <see cref="eyeHeight"/>: <see cref="DesktopExplorer"/>'s C, and
    /// <see cref="VrCrouch"/>'s stick click everywhere. Until the player has crouched once, a hint floats here saying how.
    /// <code>
    /// float eye = KneelSpot.EyeHeightNear(player.position, 1.0f);   // 0.7 at the plank, else 1.0
    /// </code>
    /// </summary>
    public class KneelSpot : MonoBehaviour
    {
        static readonly List<KneelSpot> All = new List<KneelSpot>();

        [Tooltip("Eye height above the floor when crouched here, in metres.")]
        public float eyeHeight = 0.7f;
        [Tooltip("How far from this point the low crouch works, and the hint shows (metres, across the floor).")]
        public float radius = 1.3f;

        [Header("Hint")]
        [Tooltip("Shown here until the player first crouches; turned to face them.")]
        public TextMesh hint;
        public string vrHint = "Click the right stick to crouch";
        public string desktopHint = "Press C to crouch";
        [Tooltip("Height of the hint above this point, in metres.")]
        public float hintHeight = 1.0f;

        /// <summary>The player has crouched at least once (the hints are done).</summary>
        public static bool Learned { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Learned = false;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>Crouched eye height at <paramref name="position"/>: the lowest of the spots it's near, else <paramref name="usual"/>.</summary>
        public static float EyeHeightNear(Vector3 position, float usual)
        {
            float eye = usual;
            foreach (var s in All)
                if (s.Near(position)) eye = Mathf.Min(eye, s.eyeHeight);
            return eye;
        }

        public bool Near(Vector3 position)
        {
            Vector3 d = position - transform.position;
            d.y = 0f;
            return d.magnitude <= radius && Mathf.Abs(position.y - transform.position.y) < 2.5f;
        }

        void LateUpdate()
        {
            if (hint == null) return;
            var cam = Camera.main;
            bool show = !Learned && !PlayerHud.Hidden && cam != null && Near(cam.transform.position);
            if (hint.gameObject.activeSelf != show) hint.gameObject.SetActive(show);
            if (!show) return;
            hint.text = PlayerModeSwitch.VrActive ? vrHint : desktopHint;
            var t = hint.transform;
            t.position = transform.position + Vector3.up * hintHeight;
            Vector3 away = Vector3.ProjectOnPlane(t.position - cam.transform.position, Vector3.up);
            if (away.sqrMagnitude > 1e-4f) t.rotation = Quaternion.LookRotation(away);
        }
    }
}
