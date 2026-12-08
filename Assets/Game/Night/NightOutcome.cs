using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LookoutTower;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SomethingIsCalling
{
    /// <summary>
    /// How the night ends, and the card after it.
    /// <list type="bullet">
    /// <item><b>Dawn</b>: Ruth's sunup call (D15), then three slow knocks on the trapdoor. You made it.</item>
    /// <item><b>Breakdown</b>: insanity reaches 100. The static swells and every voice you've heard talks at once.</item>
    /// <item><b>Caught</b>: it got into the cab (through the trapdoor or the cab door), or caught the player on the catwalk.</item>
    /// </list>
    /// The card is drawn on a black curtain just in front of the eyes, so it reads the same on the desktop and in VR.
    /// <b>R</b> on the keyboard, or a controller's trigger or A/X button, starts the night again (reloads the scene).
    /// </summary>
    public class NightOutcome : MonoBehaviour
    {
        public enum Ending { None, Dawn, Breakdown, Caught }

        public NightDirector director;
        public EchoPool pool;
        [Tooltip("The Echo: getting in ends the night; any other ending stops it.")]
        public Echo echo;
        public RadioController radio;
        [Tooltip("Where the dawn knocks come from.")]
        public Transform trapdoor;
        public SoundCue knock;
        [Tooltip("The breakdown's static (looped, swelling).")]
        public AudioClip staticClip;
        [Tooltip("Material using SomethingIsCalling/Curtain.")]
        public Material curtainMaterial;
        [Tooltip("Material for the card's text (SomethingIsCalling/WorldText).")]
        public Material textMaterial;
        [Tooltip("The Echo in the player's face before a lost night cuts to black. Empty: a plain fade.")]
        public Jumpscare jumpscare;

        [Header("Timing")]
        public float knockGap = 1.8f;
        public float fadeSeconds = 2.5f;
        public float breakdownSeconds = 5f;
        [Tooltip("Seconds the card is up before a restart is taken.")]
        public float restartAfter = 1.5f;
        public float cardDistance = 0.6f;

        public static NightOutcome Instance { get; private set; }
        public Ending Result { get; private set; }
        /// <summary>The card is up.</summary>
        public bool CardShown { get; private set; }
        public event System.Action<Ending> Ended;

        Transform _curtain;
        Material _curtainMat;
        TextMesh _title, _body, _hint;
        InputAction _restart;
        float _cardAt;
        readonly List<AudioSource> _sources = new List<AudioSource>();

        void Awake()
        {
            Instance = this;
            if (director == null) director = GetComponent<NightDirector>();
            if (pool == null) pool = GetComponent<EchoPool>();
        }

        void OnEnable()
        {
            if (director != null) director.Dawn += OnDawn;
            if (echo != null) echo.Caught += OnCaught;
            if (InsanityMeter.Instance != null) InsanityMeter.Instance.onChanged.AddListener(OnInsanity);
            _restart = new InputAction("Restart", InputActionType.Button);
            _restart.AddBinding("<Keyboard>/r");
            _restart.AddBinding("<XRController>/triggerPressed");
            _restart.AddBinding("<XRController>/primaryButton");
            _restart.Enable();
        }

        void Start()
        {
            // the meter may wake after us
            if (InsanityMeter.Instance != null)
            {
                InsanityMeter.Instance.onChanged.RemoveListener(OnInsanity);
                InsanityMeter.Instance.onChanged.AddListener(OnInsanity);
            }
        }

        void OnDisable()
        {
            if (director != null) director.Dawn -= OnDawn;
            if (echo != null) echo.Caught -= OnCaught;
            if (InsanityMeter.Instance != null) InsanityMeter.Instance.onChanged.RemoveListener(OnInsanity);
            _restart?.Dispose();
            _restart = null;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_curtainMat != null) Destroy(_curtainMat);
            if (_curtain != null) Destroy(_curtain.gameObject);
            foreach (var t in _cardOffsets.Keys) if (t != null) Destroy(t.gameObject);
            foreach (var s in _sources) if (s != null) Destroy(s.gameObject);
            AudioListener.volume = 1f;
        }

        void OnDawn() => End(Ending.Dawn);
        void OnCaught() => End(Ending.Caught);

        void OnInsanity(float value)
        {
            if (value >= InsanityMeter.Max - 0.01f) End(Ending.Breakdown);
        }

        /// <summary>Ends the night (the first ending wins).</summary>
        public void End(Ending ending)
        {
            if (Result != Ending.None || ending == Ending.None) return;
            Result = ending;
            Debug.Log($"[Night] The night is over: {ending}.");
            // the meter stops where it ended, and the HUD stays off the ending card
            if (InsanityMeter.Instance != null) InsanityMeter.Instance.Frozen = true;
            PlayerHud.Hidden = true;
            // nothing else happens tonight
            if (director != null) director.enabled = false;
            if (pool != null) pool.enabled = false;
            if (echo != null) echo.End(ending);
            if (radio != null) radio.Drop(_ => true);
            StartCoroutine(ending == Ending.Dawn ? DawnRoutine() : ending == Ending.Breakdown ? BreakdownRoutine() : CaughtRoutine());
            Ended?.Invoke(ending);
        }

        IEnumerator DawnRoutine()
        {
            yield return new WaitForSeconds(1.2f);
            var at = trapdoor != null ? trapdoor.position : transform.position;
            for (int i = 0; i < 3; i++)
            {
                Sfx.Play(knock, at, 1f, 30f);
                yield return new WaitForSeconds(knockGap);
            }
            yield return new WaitForSeconds(1.5f);
            yield return Fade(fadeSeconds);
            ShowCard("FIRST LIGHT", "You made it to six.\nThe sun is up over the valley.", true);
        }

        IEnumerator BreakdownRoutine()
        {
            var head = Camera.main != null ? Camera.main.transform : transform;
            var hiss = Loop(staticClip, head, 0f);
            // every voice you've heard tonight, all at once
            var heard = director != null && director.script != null
                ? director.script.beats.Select(b => b.line).Concat(director.script.pool)
                          .Where(l => l != null && l.clip != null && director.Memory.HasHeard(l.id)).Distinct().ToList()
                : new List<RadioLine>();
            var voices = heard.OrderBy(_ => Random.value).Take(6).ToList();
            float t = 0f, nextVoice = 0.3f;
            int v = 0;
            while (t < breakdownSeconds)
            {
                t += Time.deltaTime;
                if (hiss != null) hiss.volume = Mathf.Clamp01(t / breakdownSeconds) * 0.9f;
                if (v < voices.Count && t >= nextVoice)
                {
                    var s = Loop(voices[v].clip, head, 0.6f);
                    if (s != null)
                    {
                        s.loop = false;
                        s.pitch = Random.Range(0.85f, 1.05f);
                        s.time = Random.Range(0f, voices[v].clip.length * 0.5f);
                    }
                    v++;
                    nextVoice += Random.Range(0.35f, 0.8f);
                }
                yield return null;
            }
            if (jumpscare != null)
            {
                foreach (var s in _sources) if (s != null) s.volume *= 0.5f;
                yield return jumpscare.Run();
                Cut();
            }
            else yield return Fade(1.2f);
            foreach (var s in _sources) if (s != null) s.Stop();
            ShowCard("STATIC", "You stopped being able to tell\nwhich voices were real.", false);
        }

        IEnumerator CaughtRoutine()
        {
            var how = echo != null ? echo.How : Echo.CaughtBy.Trapdoor;
            if (jumpscare != null)
            {
                // the one in the cab becomes the one in your face
                if (echo != null) echo.gameObject.SetActive(false);
                yield return jumpscare.Run();
                Cut();
            }
            else
            {
                yield return new WaitForSeconds(0.8f);
                yield return Fade(0.4f);
            }
            if (how == Echo.CaughtBy.Catwalk) ShowCard("YOU STAYED OUT TOO LONG", "It came over the railing.", false);
            else if (how == Echo.CaughtBy.Door) ShowCard("THE DOOR WAS OPEN", "It came in off the catwalk.", false);
            else if (how == Echo.CaughtBy.BrokeIn) ShowCard("TOO FAR GONE", "It came in through the door.", false);
            else ShowCard("THE TRAPDOOR WAS OPEN", "It came up the stairs.", false);
        }

        AudioSource Loop(AudioClip clip, Transform at, float volume)
        {
            if (clip == null) return null;
            var go = new GameObject("Ending Sound");
            go.transform.SetParent(at, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.spatialBlend = 0f;
            s.volume = volume;
            s.Play();
            _sources.Add(s);
            return s;
        }

        // ------------------------------------------------------------------ the curtain and the card
        IEnumerator Fade(float seconds)
        {
            BuildCurtain();
            float start = AudioListener.volume;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / seconds);
                SetCurtain(k);
                AudioListener.volume = Mathf.Lerp(start, 0.25f, k);
                yield return null;
            }
            SetCurtain(1f);
        }

        /// <summary>Straight to black and near silence, no fade (after the jumpscare).</summary>
        void Cut()
        {
            BuildCurtain();
            SetCurtain(1f);
            AudioListener.volume = 0.25f;
        }

        void BuildCurtain()
        {
            if (_curtain != null || curtainMaterial == null) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Night Curtain";
            Destroy(go.GetComponent<Collider>());
            _curtain = go.transform;
            _curtain.localScale = Vector3.one * cardDistance * 4f;      // well past the edges of any view
            _curtainMat = new Material(curtainMaterial);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _curtainMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (textMaterial != null)
            {
                // top to bottom: the title, the body (which grows downwards), the restart hint
                _title = Text("Title", 0.012f, new Vector3(0f, 0.1f, 0f), new Color(0.95f, 0.9f, 0.8f));
                _body = Text("Body", 0.0055f, new Vector3(0f, 0.05f, 0f), new Color(0.8f, 0.8f, 0.78f));
                _body.anchor = TextAnchor.UpperCenter;
                _hint = Text("Hint", 0.004f, new Vector3(0f, -0.24f, 0f), new Color(0.6f, 0.6f, 0.6f));
            }
            SetCurtain(0f);
        }

        TextMesh Text(string name, float size, Vector3 pos, Color color)
        {
            var go = new GameObject(name);
            // children of the curtain would take its scale: keep them beside it and move them together
            go.transform.SetParent(_curtain.parent, false);
            var text = go.AddComponent<TextMesh>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 64;
            text.characterSize = size;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = color;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = textMaterial;
            go.AddComponent<WorldLabel>();
            r.material.renderQueue = 4001;       // over the curtain
            go.SetActive(false);
            _cardOffsets[text] = pos;
            return text;
        }

        readonly Dictionary<TextMesh, Vector3> _cardOffsets = new Dictionary<TextMesh, Vector3>();

        void SetCurtain(float alpha)
        {
            if (_curtainMat != null) _curtainMat.SetColor("_Color", new Color(0f, 0f, 0f, alpha));
        }

        void ShowCard(string title, string body, bool won)
        {
            BuildCurtain();
            SetCurtain(1f);
            string stats = director == null ? "" :
                $"\n\nRuth's calls answered: {director.RealAnswered}    missed: {director.Missed}" +
                $"\nVoices you let talk: {director.FakesResisted}    voices you answered: {director.FakesAnswered}" +
                (InsanityMeter.Instance != null ? $"\nInsanity: {InsanityMeter.Instance.Value:0}" : "");
            if (_title != null)
            {
                _title.text = title;
                _body.text = body + stats;
                _hint.text = "Press R, or a trigger, to start the night again";
                foreach (var t in new[] { _title, _body, _hint }) t.gameObject.SetActive(true);
            }
            CardShown = true;
            _cardAt = Time.unscaledTime;
            Debug.Log($"[Night] {title}. {body.Replace('\n', ' ')}{stats.Replace('\n', ' ')}");
        }

        void LateUpdate()
        {
            if (_curtain != null)
            {
                var cam = Camera.main;
                if (cam != null)
                {
                    var head = cam.transform;
                    var flat = head.rotation;
                    _curtain.SetPositionAndRotation(head.position + head.forward * cardDistance, flat);
                    foreach (var kv in _cardOffsets)
                        kv.Key.transform.SetPositionAndRotation(
                            head.position + head.forward * (cardDistance - 0.01f) + flat * kv.Value, flat);
                }
            }
            if (CardShown && Time.unscaledTime - _cardAt > restartAfter && _restart != null && _restart.WasPressedThisFrame())
                Restart();
        }

        public void Restart()
        {
            StartScreen.SkipNext = true;        // straight back into the night, not the title card
            AudioListener.volume = 1f;
            Time.timeScale = 1f;
            var scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else SceneManager.LoadScene(scene.name);
        }
    }
}
