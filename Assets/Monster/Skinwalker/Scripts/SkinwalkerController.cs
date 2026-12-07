using UnityEngine;
using UnityEngine.Events;

namespace SomethingIsCalling
{
    /// <summary>
    /// Drives the skinwalker's Animator. The walk and run clips play in place, so whatever moves the monster
    /// (a NavMeshAgent, a scripted path) should move it at <see cref="WalkSpeed"/> / <see cref="RunSpeed"/> to
    /// keep the feet from sliding.
    /// <code>
    /// skinwalker.Walk();  skinwalker.Run();  skinwalker.Stop();
    /// skinwalker.Eat();   skinwalker.onBite.AddListener(KillPlayer);
    /// </code>
    /// To test in Play mode: drag <see cref="gait"/> in the Inspector, or right-click the component ▸ Eat.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class SkinwalkerController : MonoBehaviour
    {
        /// <summary>Ground speed (m/s) the walk cycle's feet travel at, at scale 1.</summary>
        public const float WalkSpeed = 0.7f;
        /// <summary>Ground speed (m/s) the run cycle's feet travel at, at scale 1.</summary>
        public const float RunSpeed = 4.2f;
        /// <summary>Seconds into the eat clip when the jaws snap shut.</summary>
        public const float BiteTime = 1.62f;

        [Tooltip("0 = stand, 1 = walk, 2 = run. Values in between blend.")]
        [Range(0f, 2f)] public float gait;
        [Tooltip("Seconds to blend between gaits.")]
        public float gaitBlendTime = 0.3f;
        [Tooltip("On a tower leg: the climb (moving) and cling (still) animations instead of walking.")]
        public bool climbing;

        [Tooltip("Raised when the jaws snap shut during the eat animation.")]
        public UnityEvent onBite = new UnityEvent();

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int EatId = Animator.StringToHash("Eat");
        static readonly int ClimbId = Animator.StringToHash("Climb");

        Animator _animator;
        bool _biteSent;

        public bool IsEating
        {
            get
            {
                if (!_animator) return false;
                return _animator.GetCurrentAnimatorStateInfo(0).IsTag("Eat") ||
                       (_animator.IsInTransition(0) && _animator.GetNextAnimatorStateInfo(0).IsTag("Eat"));
            }
        }

        public void Stop() => gait = 0f;
        public void Walk() => gait = 1f;
        public void Run() => gait = 2f;

        [ContextMenu("Eat")]
        public void Eat()
        {
            if (!_animator || IsEating) return;
            _animator.SetTrigger(EatId);
        }

        [ContextMenu("Walk")] void WalkFromMenu() => Walk();
        [ContextMenu("Run")] void RunFromMenu() => Run();
        [ContextMenu("Stop")] void StopFromMenu() => Stop();

        void Awake() => _animator = GetComponent<Animator>();

        void Update()
        {
            _animator.SetFloat(SpeedId, gait, gaitBlendTime, Time.deltaTime);
            _animator.SetBool(ClimbId, climbing);

            var state = _animator.GetCurrentAnimatorStateInfo(0);
            if (state.IsTag("Eat"))
            {
                float clipTime = state.normalizedTime * state.length;
                if (!_biteSent && clipTime >= BiteTime)
                {
                    _biteSent = true;
                    onBite.Invoke();
                }
            }
            else _biteSent = false;
        }
    }
}
