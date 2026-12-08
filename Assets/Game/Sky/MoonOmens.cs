using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The moon going wrong as the player loses it (High insanity by default):
    /// <list type="bullet">
    /// <item><b>Moved</b>: while the player isn't looking at it, the moon (and its light, so every shadow swings) jumps
    /// to another part of the sky. It goes back the same way, unseen, a little later.</item>
    /// <item><b>Blink</b>: stare at the moon and, now and then, it shuts and opens once, like an eye.</item>
    /// </list>
    /// Writes <see cref="SkyCycle.moonShift"/> and <see cref="SkyCycle.moonOpen"/>.
    /// </summary>
    [DefaultExecutionOrder(90)] // before SkyCycle applies it
    public class MoonOmens : MonoBehaviour
    {
        public SkyCycle sky;
        [Tooltip("Falls back to InsanityMeter.Instance.")]
        public InsanityMeter insanity;
        [Tooltip("Insanity (0-100) from which the moon misbehaves. 67 is High.")]
        public float fromInsanity = 45f;

        [Header("Moved")]
        [Tooltip("Seconds between moves, while insanity is high enough.")]
        public Vector2 moveEvery = new Vector2(70f, 160f);
        [Tooltip("Seconds it stays moved before it creeps back (again only while unseen).")]
        public Vector2 movedFor = new Vector2(20f, 45f);
        [Tooltip("How far it jumps around the sky, in degrees.")]
        public Vector2 turn = new Vector2(45f, 110f);
        [Tooltip("How much higher or lower it can end up, in degrees.")]
        public float rise = 12f;
        [Tooltip("The moon only moves when it's at least this many degrees outside the player's view.")]
        public float unseenAngle = 75f;

        [Header("Blink")]
        [Tooltip("Degrees from the centre of view that count as looking at the moon.")]
        public float lookAngle = 7f;
        [Tooltip("Seconds of staring before it might blink.")]
        public float stareFor = 1.5f;
        [Tooltip("Chance of a blink each time the player stares at it.")]
        [Range(0f, 1f)] public float blinkChance = 0.4f;
        [Min(0.05f)] public float blinkSeconds = 0.35f;
        [Tooltip("Insanity added when the player sees it blink.")]
        public float blinkInsanity = 1.5f;

        const string Source = "The moon";

        float _nextMove, _moveBackAt = -1f, _staredFor, _blinkAt = -1f;
        bool _rolledThisStare;
        Vector2 _shift;

        void Start()
        {
            if (sky == null) sky = GetComponent<SkyCycle>();
            _nextMove = Time.time + Random.Range(moveEvery.x, moveEvery.y);
        }

        void Update()
        {
            if (sky == null) return;
            if (insanity == null) insanity = InsanityMeter.Instance;
            bool wrong = insanity != null && insanity.Value >= fromInsanity && sky.Daylight < 0.4f;
            var cam = Camera.main;
            float angle = cam != null ? Vector3.Angle(cam.transform.forward, sky.MoonDirection) : 180f;
            bool unseen = angle > unseenAngle;

            // moved, and back, only behind the player's back
            if (_moveBackAt < 0f)
            {
                if (wrong && Time.time >= _nextMove && unseen)
                {
                    float side = Random.value < 0.5f ? -1f : 1f;
                    _shift = new Vector2(Random.Range(-rise, rise * 0.5f), side * Random.Range(turn.x, turn.y));
                    _moveBackAt = Time.time + Random.Range(movedFor.x, movedFor.y);
                    Debug.Log("[Sky] The moon has moved.");
                }
            }
            else if (Time.time >= _moveBackAt && (unseen || !wrong))
            {
                _shift = Vector2.zero;
                _moveBackAt = -1f;
                _nextMove = Time.time + Random.Range(moveEvery.x, moveEvery.y);
            }
            sky.moonShift = _shift;

            // the blink
            bool staring = wrong && sky.MoonShowing && angle < lookAngle;
            _staredFor = staring ? _staredFor + Time.deltaTime : 0f;
            if (!staring) _rolledThisStare = false;
            if (staring && !_rolledThisStare && _staredFor >= stareFor && _blinkAt < 0f)
            {
                _rolledThisStare = true;
                if (Random.value < blinkChance)
                {
                    _blinkAt = Time.time;
                    if (blinkInsanity > 0f) TaskEvents.AddInsanity(Source, blinkInsanity);
                }
            }
            float open = 1f;
            if (_blinkAt >= 0f)
            {
                float k = (Time.time - _blinkAt) / blinkSeconds;
                if (k >= 1f) _blinkAt = -1f;
                else open = Mathf.Abs(Mathf.Cos(k * Mathf.PI)); // shut at the middle, open again
            }
            sky.moonOpen = Mathf.Max(0.04f, open);
        }

        void OnDisable()
        {
            if (sky == null) return;
            sky.moonShift = Vector2.zero;
            sky.moonOpen = 1f;
        }
    }
}
