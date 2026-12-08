using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The cab's wood stove. Fuel burns down over time; logs put in through the open door top it up. The fire level
    /// drives the glow, the stove light and the crackle, and <see cref="CabFog"/> fogs the windows as it dies.
    /// Desktop: <b>E</b> opens or shuts the door, or puts in the log being carried. VR: the trigger works the door, and a
    /// log pushed or dropped into the firebox goes in.
    /// </summary>
    public class WoodStove : MonoBehaviour, IInteractable, IAimTarget
    {
        [Header("Fuel (0 = out, 1 = full)")]
        [Range(0f, 1f)] public float fuel = 0.45f;
        [Tooltip("Seconds a full stove burns for.")]
        [Min(1f)] public float burnSeconds = 400f;
        [Tooltip("Fuel one log adds.")]
        [Range(0.05f, 1f)] public float fuelPerLog = 0.25f;

        [Header("Parts")]
        public HingedOpenable door;
        [Tooltip("Renderers with the glowing material (embers, the window in the door).")]
        public Renderer[] glowRenderers;
        public Material glowMaterial;
        public Light fireLight;
        public LanternFlicker lightFlicker;
        public float lightIntensity = 1.4f;
        public AudioSource crackle;
        public float crackleVolume = 0.35f;

        [Header("Sounds")]
        public SoundCue feedSound;
        public SoundCue refuseSound;

        [Header("Letting the fire go out")]
        [Tooltip("Insanity change reported (as a failed task) each time the fire dies.")]
        public float onFireOut = 10f;
        [Tooltip("Each time the fire dies after the first costs this many times the time before.")]
        [Min(1f)] public float repeatGrowth = 1.35f;

        /// <summary>Times the fire has gone out tonight.</summary>
        public int TimesOut { get; private set; }
        /// <summary>Real seconds until the fire dies, at the rate it burns.</summary>
        public float SecondsLeft => fuel * burnSeconds;

        public const string TaskId = "Stove";

        [Header("Warmth")]
        [Tooltip("Seconds for the cab to warm up once the fire is going.")]
        public float warmUpTime = 20f;
        [Tooltip("Seconds for the cab to go cold once it's out.")]
        public float coolDownTime = 40f;

        /// <summary>How warm the cab is from the fire, 0 (cold) .. 1 (warm). <see cref="ColdBreath"/> follows it.</summary>
        public float Warmth { get; private set; } = 1f;

        /// <summary>0 when out, 1 when full.</summary>
        public float FireLevel => fuel;
        public bool IsLit => fuel > 0f;
        public bool IsDoorOpen => door != null && door.IsOpen;
        public bool IsFull => fuel > 1f - fuelPerLog * 0.5f;

        Material _glow;
        Color _emission, _base;
        float _seed;

        public string Prompt
        {
            get
            {
                var log = FirewoodLog.Carried;
                if (log != null && IsDoorOpen) return IsFull ? "The stove is full" : "Put the log in the stove";
                if (door == null) return "Stove";
                return IsDoorOpen ? "Shut the stove door" : "Open the stove door";
            }
        }

        AimGlow _aimGlow;
        /// <summary>VR: a controller points at the stove (its door brightens, or the stove if it has none).</summary>
        public void SetAimed(bool aimed) => (_aimGlow ??= door != null ? AimGlow.On(door) : AimGlow.On(this)).Set(aimed);
        public bool ShowsPrompt => true;

        void Awake()
        {
            _seed = Random.value * 100f;
            if (glowMaterial != null)
            {
                _glow = new Material(glowMaterial) { name = glowMaterial.name + " (fire)" };
                _emission = glowMaterial.GetColor("_EmissionColor");
                _base = glowMaterial.GetColor("_BaseColor");
                foreach (var r in glowRenderers)
                {
                    if (r == null) continue;
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) if (mats[i] == glowMaterial) mats[i] = _glow;
                    r.sharedMaterials = mats;
                }
            }
            if (crackle != null) { crackle.loop = true; crackle.Play(); }
            Apply();
        }

        void OnDestroy()
        {
            if (_glow != null) Destroy(_glow);
        }

        public void Interact()
        {
            var log = FirewoodLog.Carried;
            if (log != null && IsDoorOpen) TryFeed(log);
            else if (door != null) door.Toggle();
        }

        /// <summary>Puts a log in. Refused (with a clunk) when the door is shut or the stove is full.</summary>
        public bool TryFeed(FirewoodLog log)
        {
            if (log == null) return false;
            if (!IsDoorOpen || IsFull)
            {
                Sfx.Play(refuseSound, transform.position + Vector3.up * 0.4f, 1f, 10f);
                return false;
            }
            fuel = Mathf.Min(1f, fuel + fuelPerLog);
            log.Consume();
            Sfx.Play(feedSound, transform.position + Vector3.up * 0.4f, 1f, 12f);
            return true;
        }

        void Update()
        {
            // it holds through the briefing: the night's chores start with the clock
            if (fuel > 0f && !NightClock.Holding)
            {
                fuel -= Time.deltaTime / burnSeconds;
                if (fuel <= 0f)
                {
                    fuel = 0f;
                    float cost = onFireOut * Mathf.Pow(repeatGrowth, TimesOut);
                    TimesOut++;
                    TaskEvents.Report(new TaskResult(TaskId, TaskOutcome.Failed,
                        TimesOut > 1 ? $"let the fire go out ({TimesOut} times)" : "let the fire go out", cost));
                }
            }
            Warmth = Mathf.MoveTowards(Warmth, IsLit ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, IsLit ? warmUpTime : coolDownTime));
            Apply();
        }

        void Apply()
        {
            // a low fire still glows a little; a dead one is black
            float heat = fuel > 0f ? Mathf.Lerp(0.3f, 1f, Mathf.Sqrt(fuel)) : 0f;
            float n = Mathf.PerlinNoise(Time.time * 3f, _seed);
            float flicker = 0.85f + 0.3f * n;
            if (_glow != null)
            {
                _glow.SetColor("_EmissionColor", _emission * (heat * flicker));
                _glow.SetColor("_BaseColor", Color.Lerp(new Color(0.05f, 0.04f, 0.035f), _base, heat));
            }
            if (fireLight != null)
            {
                fireLight.enabled = heat > 0f;
                if (lightFlicker != null) lightFlicker.baseIntensity = lightIntensity * heat * (IsDoorOpen ? 1.6f : 1f);
                else fireLight.intensity = lightIntensity * heat * flicker;
            }
            if (crackle != null) crackle.volume = crackleVolume * heat * (IsDoorOpen ? 1.5f : 1f);
        }
    }
}
