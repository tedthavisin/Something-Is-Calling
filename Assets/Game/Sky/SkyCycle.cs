using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// Moves the sky with the <see cref="NightClock"/>: the moon crosses the sky and sets toward dawn, the sun comes up
    /// opposite it at the end of the night, and the ambient light, fog colour and skybox go from the scene's night
    /// look to dawn. At 12 AM everything matches the scene as it was authored, so the night itself looks the same
    /// until the sky starts to lighten (about 4:30 AM by default).
    /// <para>
    /// Times are hours of the day (5.5 is 5:30 AM). After the clock stops at dawn the sky keeps going a little
    /// (<see cref="afterDawnHours"/>), so the sun is still rising during the ending.
    /// </para>
    /// <para>
    /// Fog density is left alone: <see cref="Binoculars"/> changes it while they're up. Only the fog colour moves.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(100)] // after NightClock has ticked
    public class SkyCycle : MonoBehaviour
    {
        [Tooltip("The clock to follow. Falls back to NightClock.Instance.")]
        public NightClock clock;

        [Header("Moon")]
        [Tooltip("The scene's moonlight. Falls back to the scene's sun light (Lighting settings).")]
        public Light moon;
        [Tooltip("Moon height above the horizon in degrees, by hour of the day.")]
        public AnimationCurve moonElevation = Curve((0f, 35f), (2f, 30f), (4f, 16f), (5.5f, 3f), (7f, -8f));
        [Tooltip("How far the moon and sun travel across the sky each hour, in degrees. The real sky turns 15° an hour.")]
        public float degreesPerHour = 15f;
        [Tooltip("How much the moon fades as the sky lightens (0 = not at all, 1 = gone by full daylight).")]
        [Range(0f, 1f)] public float moonFadeAtDawn = 0.85f;
        [Tooltip("Optional: a far-away quad showing the moon (SkyDisc shader). It's kept in the moonlight's direction.")]
        public Transform moonDisc;

        [Header("Blood moon (insanity)")]
        [Tooltip("Falls back to InsanityMeter.Instance. Leave empty and unfound to turn the blood moon off.")]
        public InsanityMeter insanity;
        [Tooltip("Colour the moon turns as the player loses it.")]
        public Color bloodMoonColor = new Color(1f, 0.3f, 0.22f);
        [Tooltip("Insanity (0-100) where the moon starts turning, and where it's fully red.")]
        public Vector2 bloodMoonRange = new Vector2(45f, 90f);
        [Tooltip("Seconds for the moon's colour to catch up with the insanity, so it creeps rather than jumps.")]
        [Min(0.01f)] public float bloodMoonEase = 6f;
        [Tooltip("How much a cloud over the moon also darkens the ambient light at night.")]
        [Range(0f, 1f)] public float cloudAmbientDim = 0.3f;

        [Header("Sun")]
        [Tooltip("The dawn sun. Created at runtime if left empty. It rises opposite where the moon sets.")]
        public Light sun;
        [Tooltip("Sun height above the horizon in degrees, by hour of the day.")]
        public AnimationCurve sunElevation = Curve((3.5f, -20f), (5f, -9f), (6f, 0f), (7f, 9f));
        [Tooltip("Extra turn of the sun's direction, in degrees, relative to opposite the moon.")]
        public float sunYawOffset = 0f;
        [Tooltip("Sun colour from just under the horizon (left) to well up (right).")]
        public Gradient sunColor = Grad((0f, new Color(0.85f, 0.32f, 0.18f)), (0.45f, new Color(1f, 0.6f, 0.36f)), (1f, new Color(1f, 0.84f, 0.68f)));
        [Min(0f)] public float sunMaxIntensity = 0.9f;
        [Tooltip("Optional: a far-away quad showing the sun (SkyDisc shader).")]
        public Transform sunDisc;
        [Tooltip("How far out the discs sit. Keep it inside the camera's far clip plane (260 m in the tower scene).")]
        [Min(1f)] public float discDistance = 240f;
        [Tooltip("Moon disc brightness relative to its light's colour (it needs to read against the night grade).")]
        [Min(0f)] public float moonDiscBrightness = 3.5f;
        [Tooltip("Sun disc brightness relative to its light's colour and intensity.")]
        [Min(0f)] public float sunDiscBrightness = 1.3f;

        [Header("Dawn colours (lerped from the scene's night look as the sky lightens)")]
        public Gradient ambientSkyDawn = Grad((0f, new Color(0.2f, 0.23f, 0.34f)), (0.5f, new Color(0.34f, 0.32f, 0.42f)), (1f, new Color(0.45f, 0.48f, 0.56f)));
        public Gradient ambientEquatorDawn = Grad((0f, new Color(0.15f, 0.16f, 0.23f)), (0.5f, new Color(0.38f, 0.28f, 0.28f)), (1f, new Color(0.46f, 0.4f, 0.38f)));
        public Color ambientGroundDawn = new Color(0.16f, 0.15f, 0.16f);
        [Tooltip("Fog colour as the sky lightens. Keep it well short of white: the fog is thick, so a pale colour washes " +
                 "the whole view out.")]
        public Gradient fogDawn = Grad((0f, new Color(0.11f, 0.12f, 0.2f)), (0.5f, new Color(0.34f, 0.26f, 0.31f)), (1f, new Color(0.42f, 0.42f, 0.49f)));
        [Tooltip("Skybox exposure at full daylight.")]
        public float skyExposureDawn = 1.05f;
        public Color skyTintDawn = new Color(0.58f, 0.52f, 0.5f, 0.5f);
        [Tooltip("The night sky panorama has a moon painted in, where the Moonlight starts. Once this moon moves there " +
                 "would be two, so the painted one is covered over with the sky beside it, out to this many degrees " +
                 "(skybox shader NightSkyClouds, _HideMoonSize). 0 leaves it.")]
        [Range(0f, 20f)] public float hidePaintedMoon = 6f;
        [Tooltip("Turns the skybox so the stars drift, in degrees an hour. 0 to keep it still.")]
        public float starDriftPerHour = 6f;
        [Tooltip("Optional: a sphere around the player (Shaders/SkyDawn) that brightens the sky itself at dawn. " +
                 "Without it the night skybox stays dark behind the sunrise.")]
        public Renderer dawnDome;
        [Tooltip("Radius of the dawn dome. Keep it inside the camera's far clip and in front of the discs.")]
        [Min(1f)] public float dawnDomeRadius = 230f;
        public Color dawnZenith = new Color(0.2f, 0.3f, 0.48f);
        [Tooltip("How bright the dawn dome gets at full daylight.")]
        [Range(0f, 2f)] public float dawnDomeStrength = 0.7f;
        [Tooltip("Sun elevation (degrees) where the sky starts lightening and where it's fully light.")]
        public Vector2 daylightRange = new Vector2(-12f, 8f);

        [Header("After dawn")]
        [Tooltip("In-game hours the sky keeps moving after the clock stops at dawn.")]
        [Min(0f)] public float afterDawnHours = 0.75f;
        [Tooltip("Speed of the sky after dawn, relative to the night's pace.")]
        [Min(0f)] public float afterDawnSpeed = 1f;

        [Tooltip("Seconds for the sky to glide to a new time when the time jumps (a skip, the preview slider), so the " +
                 "moon and sun never snap. Normal running is already smooth. 0 to follow exactly.")]
        [Min(0f)] public float timeEase = 1.5f;

        [Header("Testing")]
        [Tooltip("Ignore the clock and show the sky at Preview Hour (play mode).")]
        public bool overrideTime;
        [Range(0f, 8f)] public float previewHour = 5.5f;

        /// <summary>Hour of the day the sky is showing (5.5 is 5:30 AM).</summary>
        public float TimeOfDay { get; private set; }
        /// <summary>0 at night, 1 in full daylight.</summary>
        public float Daylight { get; private set; }
        /// <summary>How red the moon is, 0..1 (follows insanity, eased).</summary>
        public float BloodMoon { get; private set; }
        /// <summary>Direction from the player toward the moon (where they'd look to see it).</summary>
        public Vector3 MoonDirection => moon != null ? -moon.transform.forward : Vector3.up;
        /// <summary>The moon is above the horizon and not hidden by a cloud.</summary>
        public bool MoonShowing { get; private set; }

        // set by the other sky pieces each frame (MoonClouds, MoonOmens); not saved
        /// <summary>How much a cloud covers the moon, 0..1 (<see cref="MoonClouds"/>).</summary>
        [System.NonSerialized] public float moonCover;
        /// <summary>Where the moon has been moved from its path, in degrees (elevation, turn) (<see cref="MoonOmens"/>).</summary>
        [System.NonSerialized] public Vector2 moonShift;
        /// <summary>How open the moon disc is, 1 = round, 0 = shut like an eyelid (<see cref="MoonOmens"/>).</summary>
        [System.NonSerialized] public float moonOpen = 1f;

        // the scene's night look, captured on enable and put back on disable
        float _moonIntensity, _moonYaw, _skyExposure, _skyRotation;
        Color _moonColor, _ambientSky, _ambientEquator, _ambientGround, _fogColor, _skyTint;
        Light _sceneSun;
        Material _sceneSkybox, _sky;
        Quaternion _moonRotation;
        Vector3 _moonDiscScale;
        bool _moonDiscScaleSet;
        float _afterDawn, _shownTime, _timeVelocity;
        bool _timeShown;
        bool _captured;

        static readonly int ExposureId = Shader.PropertyToID("_Exposure");
        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int RotationId = Shader.PropertyToID("_Rotation");
        static readonly int HideMoonDirId = Shader.PropertyToID("_HideMoonDir");
        static readonly int HideMoonSizeId = Shader.PropertyToID("_HideMoonSize");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int ZenithId = Shader.PropertyToID("_ZenithColor");
        static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        static readonly int SunColorId = Shader.PropertyToID("_SunColor");
        static readonly int SunDirId = Shader.PropertyToID("_SunDir");
        static readonly int AmountId = Shader.PropertyToID("_Amount");
        MaterialPropertyBlock _discBlock;

        void OnEnable()
        {
            if (clock == null) clock = NightClock.Instance;
            if (moon == null) moon = RenderSettings.sun;
            if (moon == null)
            {
                Debug.LogWarning("[SkyCycle] No moonlight to move.", this);
                enabled = false;
                return;
            }
            if (sun == null) sun = MakeSun();
            if (insanity == null) insanity = InsanityMeter.Instance;

            _moonIntensity = moon.intensity;
            _moonColor = moon.color;
            _moonRotation = moon.transform.rotation;
            _moonYaw = moon.transform.eulerAngles.y;
            _sceneSun = RenderSettings.sun;
            _ambientSky = RenderSettings.ambientSkyColor;
            _ambientEquator = RenderSettings.ambientEquatorColor;
            _ambientGround = RenderSettings.ambientGroundColor;
            _fogColor = RenderSettings.fogColor;

            // work on a copy so the skybox asset isn't changed in the editor
            _sceneSkybox = RenderSettings.skybox;
            if (_sceneSkybox != null)
            {
                _sky = new Material(_sceneSkybox) { name = _sceneSkybox.name + " (SkyCycle)" };
                _skyExposure = _sky.HasProperty(ExposureId) ? _sky.GetFloat(ExposureId) : 1f;
                _skyTint = _sky.HasProperty(TintId) ? _sky.GetColor(TintId) : Color.gray;
                _skyRotation = _sky.HasProperty(RotationId) ? _sky.GetFloat(RotationId) : 0f;
                // the painted moon sits where the scene's Moonlight starts
                if (_sky.HasProperty(HideMoonSizeId))
                {
                    _sky.SetVector(HideMoonDirId, -moon.transform.forward);
                    _sky.SetFloat(HideMoonSizeId, hidePaintedMoon);
                }
                RenderSettings.skybox = _sky;
            }
            _captured = true;
            Apply();
        }

        void OnDisable()
        {
            if (!_captured) return;
            _captured = false;
            if (moon != null)
            {
                moon.intensity = _moonIntensity;
                moon.color = _moonColor;
                moon.transform.rotation = _moonRotation;
                moon.enabled = true;
            }
            if (sun != null) sun.enabled = false;
            RenderSettings.sun = _sceneSun;
            RenderSettings.ambientSkyColor = _ambientSky;
            RenderSettings.ambientEquatorColor = _ambientEquator;
            RenderSettings.ambientGroundColor = _ambientGround;
            RenderSettings.fogColor = _fogColor;
            if (_sky != null)
            {
                RenderSettings.skybox = _sceneSkybox;
                Destroy(_sky);
                _sky = null;
            }
        }

        void LateUpdate() => Apply();

        float StartHour => clock != null ? clock.startHour : 0f;

        float CurrentTime()
        {
            if (overrideTime || clock == null) return previewHour;
            float hoursIn = clock.Elapsed / clock.nightLength * clock.nightHours;
            if (clock.IsDawn)
                _afterDawn = Mathf.Min(_afterDawn + Time.deltaTime * clock.nightHours / clock.nightLength * afterDawnSpeed, afterDawnHours);
            else
                _afterDawn = 0f; // the night was restarted
            return clock.startHour + hoursIn + _afterDawn;
        }

        void Apply()
        {
            float target = CurrentTime();
            // glide to a jumped-to time; snap if it's a different night altogether
            if (!_timeShown || timeEase <= 0f || Mathf.Abs(target - _shownTime) > 3f)
            {
                _shownTime = target;
                _timeVelocity = 0f;
                _timeShown = true;
            }
            else _shownTime = Mathf.SmoothDamp(_shownTime, target, ref _timeVelocity, timeEase);
            TimeOfDay = _shownTime;
            float t = TimeOfDay;
            float travel = (t - StartHour) * degreesPerHour;

            // sun first: how light the sky is decides the rest
            float sunElev = sunElevation.Evaluate(t);
            Daylight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(daylightRange.x, daylightRange.y, sunElev));

            // moon: starts where the scene put it, turns with the sky, sinks toward the horizon
            float pathElev = moonElevation.Evaluate(t);
            float moonYaw = _moonYaw + travel;
            float moonElev = pathElev + moonShift.x;
            moon.transform.rotation = Quaternion.Euler(moonElev, moonYaw + moonShift.y, 0f);
            float clear = 1f - Mathf.Clamp01(moonCover);
            float moonI = _moonIntensity * AboveHorizon(moonElev) * (1f - Daylight * moonFadeAtDawn) * clear;
            MoonShowing = moonElev > 0f && clear > 0.5f;
            moon.intensity = moonI;
            if (insanity == null) insanity = InsanityMeter.Instance; // it may wake after us
            float bloodTarget = insanity != null
                ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(bloodMoonRange.x, bloodMoonRange.y, insanity.Value)) : 0f;
            BloodMoon = Mathf.MoveTowards(BloodMoon, bloodTarget, Time.deltaTime / bloodMoonEase);
            moon.color = Color.Lerp(_moonColor, bloodMoonColor, BloodMoon);

            // sun: opposite where the moon is
            sun.transform.rotation = Quaternion.Euler(sunElev, moonYaw + 180f + sunYawOffset, 0f);
            sun.color = sunColor.Evaluate(Mathf.InverseLerp(-2f, 14f, sunElev));
            float sunI = sunMaxIntensity * AboveHorizon(sunElev);
            sun.intensity = sunI;

            // one main light for URP: the brighter of the two; the other is switched off once it's dark
            moon.enabled = moonI > 0.001f;
            sun.enabled = sunI > 0.001f;
            RenderSettings.sun = sunI > moonI ? sun : moon;

            float overcast = 1f - Mathf.Clamp01(moonCover) * cloudAmbientDim * (1f - Daylight);
            RenderSettings.ambientSkyColor = Color.Lerp(_ambientSky, ambientSkyDawn.Evaluate(Daylight), Daylight) * overcast;
            RenderSettings.ambientEquatorColor = Color.Lerp(_ambientEquator, ambientEquatorDawn.Evaluate(Daylight), Daylight) * overcast;
            RenderSettings.ambientGroundColor = Color.Lerp(_ambientGround, ambientGroundDawn, Daylight) * overcast;
            RenderSettings.fogColor = Color.Lerp(_fogColor, fogDawn.Evaluate(Daylight), Daylight);

            if (_sky != null)
            {
                if (_sky.HasProperty(ExposureId)) _sky.SetFloat(ExposureId, Mathf.Lerp(_skyExposure, skyExposureDawn, Daylight));
                if (_sky.HasProperty(TintId)) _sky.SetColor(TintId, Color.Lerp(_skyTint, skyTintDawn, Daylight));
                if (_sky.HasProperty(RotationId)) _sky.SetFloat(RotationId, Mathf.Repeat(_skyRotation + (t - StartHour) * starDriftPerHour, 360f));
            }

            // the moon disc stays visible a while after its light has faded, like the real morning moon
            float moonGlow = AboveHorizon(moonElev) * (1f - Daylight * 0.6f) * (_moonIntensity > 0f ? 1f : 0f)
                             * (1f - Mathf.Clamp01(moonCover) * 0.9f);
            if (moonDisc != null)
            {
                if (!_moonDiscScaleSet) { _moonDiscScale = moonDisc.localScale; _moonDiscScaleSet = true; }
                moonDisc.localScale = new Vector3(_moonDiscScale.x, _moonDiscScale.y * Mathf.Clamp01(moonOpen), _moonDiscScale.z);
            }
            PlaceDome();
            PlaceDisc(moonDisc, moon.transform, moonElev, moon.color * (moonGlow * moonDiscBrightness));
            PlaceDisc(sunDisc, sun.transform, sunElev, sun.color * (sunI / Mathf.Max(0.01f, sunMaxIntensity) * sunDiscBrightness));
        }

        void PlaceDome()
        {
            if (dawnDome == null) return;
            bool on = Daylight > 0.002f && dawnDomeStrength > 0f;
            if (dawnDome.enabled != on) dawnDome.enabled = on;
            if (!on) return;
            var cam = Camera.main;
            var t = dawnDome.transform;
            t.position = cam != null ? cam.transform.position : Vector3.zero;
            t.rotation = Quaternion.identity;
            t.localScale = Vector3.one * (dawnDomeRadius * 2f); // the built-in sphere is 1 m across
            if (_discBlock == null) _discBlock = new MaterialPropertyBlock();
            dawnDome.GetPropertyBlock(_discBlock);
            _discBlock.SetColor(ZenithId, dawnZenith);
            _discBlock.SetColor(HorizonId, RenderSettings.fogColor); // the far treeline melts into the sky
            _discBlock.SetColor(SunColorId, sun.color * 0.7f);
            _discBlock.SetVector(SunDirId, -sun.transform.forward);
            _discBlock.SetFloat(AmountId, Daylight * dawnDomeStrength);
            dawnDome.SetPropertyBlock(_discBlock);
        }

        void PlaceDisc(Transform disc, Transform light, float elevation, Color tint)
        {
            if (disc == null) return;
            bool up = elevation > -3f;
            if (disc.gameObject.activeSelf != up) disc.gameObject.SetActive(up);
            if (!up) return;
            var r = disc.GetComponentInChildren<Renderer>();
            if (r != null)
            {
                if (_discBlock == null) _discBlock = new MaterialPropertyBlock();
                r.GetPropertyBlock(_discBlock);
                _discBlock.SetColor(ColorId, tint);
                r.SetPropertyBlock(_discBlock);
            }
            var cam = Camera.main;
            Vector3 eye = cam != null ? cam.transform.position : Vector3.zero;
            disc.position = eye - light.forward * discDistance;
            disc.rotation = Quaternion.LookRotation(light.forward); // faces back toward the player
        }

        /// <summary>0 well below the horizon, 1 a little above it.</summary>
        static float AboveHorizon(float elevation) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-3f, 8f, elevation));

        Light MakeSun()
        {
            var go = new GameObject("Sunlight (SkyCycle)");
            go.transform.SetParent(transform, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.shadows = moon.shadows;
            l.intensity = 0f;
            l.enabled = false;
            return l;
        }

        [ContextMenu("Preview 12 AM")] void Preview0() => SetPreview(0f);
        [ContextMenu("Preview 4:30 AM")] void Preview45() => SetPreview(4.5f);
        [ContextMenu("Preview 5:30 AM")] void Preview55() => SetPreview(5.5f);
        [ContextMenu("Preview 6:30 AM (after dawn)")] void Preview65() => SetPreview(6.5f);
        [ContextMenu("Follow the clock")] void FollowClock() => overrideTime = false;

        void SetPreview(float hour)
        {
            overrideTime = true;
            previewHour = hour;
        }

        static AnimationCurve Curve(params (float hour, float value)[] keys)
        {
            var c = new AnimationCurve();
            foreach (var k in keys) c.AddKey(k.hour, k.value);
            for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f);
            return c;
        }

        static Gradient Grad(params (float time, Color color)[] keys)
        {
            var g = new Gradient();
            var colors = new GradientColorKey[keys.Length];
            for (int i = 0; i < keys.Length; i++) colors[i] = new GradientColorKey(keys[i].color, keys[i].time);
            g.SetKeys(colors, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }
    }
}
