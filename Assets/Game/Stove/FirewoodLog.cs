using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace SomethingIsCalling
{
    /// <summary>
    /// A log from the firewood pile. Desktop: carried in front of the camera (<b>G</b> drops it). VR: grabbed. A log let
    /// go of anywhere but the firebox falls, then shrinks away after a few seconds.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class FirewoodLog : HeldItem
    {
        [Tooltip("Seconds a dropped log lies before it disappears.")]
        public float lingerSeconds = 4f;

        /// <summary>The log carried on the desktop, if any.</summary>
        public static FirewoodLog Carried { get; private set; }

        /// <summary>Raised the first time the log is picked up (the pile listens to lay out the next one).</summary>
        public event System.Action<FirewoodLog> Taken;

        public bool IsConsumed { get; private set; }
        /// <summary>A refused log isn't refused again until it has been picked up.</summary>
        public bool CanBeRefused { get; private set; } = true;

        Rigidbody _body;
        bool _wasTaken, _dropPending;
        float _vanishAt = float.PositiveInfinity;
        Vector3 _scale;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Carried = null;

        protected override void Awake()
        {
            base.Awake();
            _body = GetComponent<Rigidbody>();
            _body.isKinematic = true;     // rests on the pile until taken
            _scale = transform.localScale;
            // Logs pass through the stove's solid body so they can reach the firebox through the door.
            var stove = FindAnyObjectByType<WoodStove>();
            if (stove != null)
                foreach (var mine in GetComponentsInChildren<Collider>(true))
                foreach (var its in stove.GetComponentsInChildren<Collider>(true))
                    if (!its.isTrigger) Physics.IgnoreCollision(mine, its);
        }

        protected override void OnTaken()
        {
            _body.isKinematic = true;
            _dropPending = false;
            _vanishAt = float.PositiveInfinity;
            transform.localScale = _scale;
            CanBeRefused = true;
            if (HeldOnDesktop) Carried = this;
            if (!_wasTaken) { _wasTaken = true; Taken?.Invoke(this); }
        }

        protected override void OnReleased()
        {
            if (Carried == this) Carried = null;
            if (IsConsumed) return;
            // the grab system may still be restoring the body's state this frame, so let it fall from the next one
            _dropPending = true;
            _vanishAt = Time.time + lingerSeconds;
        }

        protected override void WhileFree()
        {
            if (_dropPending)
            {
                _dropPending = false;
                _body.isKinematic = false;
                _body.useGravity = true;
            }
            float left = _vanishAt - Time.time;
            if (left <= 0f) { Destroy(gameObject); return; }
            if (left < 0.5f) transform.localScale = _scale * (left / 0.5f);
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
#if ENABLE_INPUT_SYSTEM
            if (HeldOnDesktop && Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame) ReleaseDesktop();
#endif
        }

        /// <summary>Burned in the stove.</summary>
        public void Consume()
        {
            if (IsConsumed) return;
            IsConsumed = true;
            if (Carried == this) Carried = null;
            gameObject.SetActive(false);      // lets go of any hand holding it
            Destroy(gameObject);
        }

        /// <summary>Lays a refused log down at a spot; it can be picked up again.</summary>
        public void PutDown(Vector3 position, Quaternion rotation)
        {
            CanBeRefused = false;
            _body.isKinematic = true;
            transform.SetPositionAndRotation(position, rotation);
            _vanishAt = Time.time + lingerSeconds * 3f;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (Carried == this) Carried = null;
        }
    }
}
