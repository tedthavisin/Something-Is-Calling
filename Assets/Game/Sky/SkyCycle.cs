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

        [Header("Sky (real geometry: the sky turns 15° an hour round the pole star)")]
        [Tooltip("Latitude of the tower, degrees north. Sets how steeply the moon and sun rise and set " +
                 "(44: the northern US; a winter sun there rises slowly and stays low).")]
        [Range(0f, 70f)] public float latitude = 44f;
        [Tooltip("Which way north is, as a turn round the up axis in degrees. 0: north is +Z, as the cab's compass labels.")]
        public float northYaw = 0f;

        [Header("Moon")]
        [Tooltip("The scene's moonlight. Falls back to the scene's sun light (Lighting settings).")]
        public Light moon;
        [Tooltip("The moon's declination in degrees (how far north of the sky's equator it runs). Higher rides higher.")]
        [Range(-28f, 28f)] public float moonDeclination = 12f;
        [Tooltip("Hour of the day the moon sets (it sets in the west-northwest). Before dawn, so the last hour is dark.")]
        public float moonSetHour = 4.8f;
        [Tooltip("Moonlight relative to the scene's Moonlight as authored. Below 1 for a darker night.")]
        [Range(0f, 1.5f)] public float moonLightScale = 0.7f;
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
        public Vector2 bloodMoonRange = new Vector2(25f, 70f);
        [Tooltip("Seconds for the moon's colour to catch up with the insanity, so it creeps rather than jumps.")]
        [Min(0.01f)] public float bloodMoonEase = 6f;
        [Tooltip("How much a cloud over the moon also darkens the ambient light at night.")]
        [Range(0f, 1f)] public float cloudAmbientDim = 0.3f;

        [Header("Sun")]
        [Tooltip("The dawn sun. Created at runtime if left empty. It rises in the southeast.")]
        public Light sun;
        [Tooltip("The sun's declination in degrees: about -22 in December, so it rises in the southeast and climbs slowly.")]
        [Range(-24f, 24f)] public float sunDeclination = -22f;
        [Tooltip("Hour of the day the sun's top clears the horizon.")]
        public float sunriseHour = 6.2f;
        [Tooltip("Sun colour from just under the horizon (left) to well up (right).")]
        public Gradient sunColor = Grad((0f, new Color(0.85f, 0.32f, 0.18f)), (0.45f, new Color(1f, 0.6f, 0.36f)), (1f, new Color(1f, 0.84f, 0.68f)));
        [Min(0f)] public float sunMaxIntensity = 0.55f;
        [Tooltip("Optional: a far-away quad showing the sun (SkyDisc shader).")]
        public Transform sunDisc;
        [Tooltip("How far out the discs sit. Keep it inside the camera's far clip plane (260 m in the tower scene).")]
        [Min(1f)] public float discDistance = 240f;
        [Tooltip("Moon disc brightness relative to its light's colour (it needs to read against the night grade).")]
        [Min(0f)] public float moonDiscBrightness = 2.2f;
        [Tooltip("Sun disc brightness relative to its light's colour and intensity.")]
        [Min(0f)] public float sunDiscBrightness = 1.3f;
        [Tooltip("How much bigger the discs look low on the horizon than high up (0 = no change). The real moon and sun " +
                 "look larger near the horizon; this sells it in VR.")]
        [Range(0f, 1f)] public float horizonSwell = 0.35f;

        [Header("Dawn colours (lerped from the scene's night look as the sky lightens)")]
        public Gradient ambientSkyDawn = Grad((0f, new Color(0.17f, 0.2f, 0.28f)), (0.5f, new Color(0.22f, 0.24f, 0.31f)), (1f, new Color(0.3f, 0.32f, 0.38f)));
        public Gradient ambientEquatorDawn = Grad((0f, new Color(0.13f, 0.14f, 0.2f)), (0.5f, new Color(0.21f, 0.19f, 0.22f)), (1f, new Color(0.29f, 0.27f, 0.28f)));
        public Color ambientGroundDawn = new Color(0.11f, 0.1f, 0.11f);
        [Tooltip("Fog colour as the sky lightens. Keep it well short of white: the fog is thick, so a pale colour washes " +
                 "the whole view out.")]
        public Gradient fogDawn = Grad((0f, new Color(0.1f, 0.11f, 0.17f)), (0.5f, new Color(0.17f, 0.18f, 0.23f)), (1f, new Color(0.26f, 0.27f, 0.31f)));
        [Tooltip("Skybox exposure at full daylight.")]
        public float skyExposureDawn = 0.95f;
        public Color skyTintDawn = new Color(0.5f, 0.49f, 0.52f, 0.5f);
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
        [Range(0f, 2f)] public float dawnDomeStrength = 0.45f;
        [Tooltip("Sun elevation (degrees) where the sky starts lightening and where it's fully light.")]
        public Vector2 daylightRange = new Vector2(-12f, 10f);

        [Header("After dawn")]
        [Tooltip("In-game hours the sky keeps moving after the clock stops at dawn.")]
        [Min(0f)] public float afterDawnHours = 0.75f;
        [Tooltip("Speed of the sky after dawn, relative to the night's pace. Below 1 so the sun lingers low on the horizon.")]
        [Min(0f)] public float afterDawnSpeed = 0.5f;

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
        float _moonIntensity, _skyExposure, _skyRotation;
        Color _moonColor, _ambientSky, _ambientEquator, _ambientGround, _fogColor, _skyTint;
        Light _sceneSun;
        Material _sceneSkybox, _sky;
        Quaternion _moonRotation;
        Vector3 _moonDiscScale, _sunDiscScale;
        bool _moonDiscScaleSet, _sunDiscScaleSet;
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

            // sun first: how light the sky is decides the rest
            Vector3 sunDir = SunDirectionAt(t);
            float sunElev = Elevation(sunDir);
            Daylight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(daylightRange.x, daylightRange.y, sunElev));

            // moon: on its own arc, then moved off it by the omens if the player is losing it
            Vector3 moonDir = MoonDirectionAt(t);
            if (moonShift != Vector2.zero)
                moonDir = Quaternion.AngleAxis(moonShift.y, Vector3.up) *
                          Quaternion.AngleAxis(-moonShift.x, Vector3.Cross(Vector3.up, moonDir).normalized) * moonDir;
            float moonElev = Elevation(moonDir);
            moon.transform.rotation = Quaternion.LookRotation(-moonDir);
            float clear = 1f - Mathf.Clamp01(moonCover);
            float moonI = _moonIntensity * moonLightScale * AboveHorizon(moonElev) * (1f - Daylight * moonFadeAtDawn) * clear;
            MoonShowing = moonElev > 0f && clear > 0.5f;
            moon.intensity = moonI;
            if (insanity == null) insanity = InsanityMeter.Instance; // it may wake after us
            float bloodTarget = insanity != null
                ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(bloodMoonRange.x, bloodMoonRange.y, insanity.Value)) : 0f;
            BloodMoon = Mathf.MoveTowards(BloodMoon, bloodTarget, Time.deltaTime / bloodMoonEase);
            moon.color = Color.Lerp(_moonColor, bloodMoonColor, BloodMoon);

            sun.transform.rotation = Quaternion.LookRotation(-sunDir);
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
                float swell = Swell(moonElev);
                moonDisc.localScale = new Vector3(_moonDiscScale.x * swell, _moonDiscScale.y * swell * Mathf.Clamp01(moonOpen), _moonDiscScale.z);
            }
            if (sunDisc != null)
            {
                if (!_sunDiscScaleSet) { _sunDiscScale = sunDisc.localScale; _sunDiscScaleSet = true; }
                sunDisc.localScale = _sunDiscScale * Swell(sunElev);
            }
            PlaceDome();
            PlaceDisc(moonDisc, moon.transform, moonElev, moon.color * (moonGlow * moonDiscBrightness));
            // the disc is fully there as soon as it clears the trees, even while its light is still weak
            float sunShows = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-2.5f, 1.5f, sunElev));
            PlaceDisc(sunDisc, sun.transform, sunElev, sun.color * (sunShows * sunDiscBrightness));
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

        // ------------------------------------------------------------------ sky geometry

        /// <summary>
        /// Direction to a body of declination <paramref name="declination"/> at hour angle <paramref name="hourAngle"/>
        /// (degrees west of the meridian), for this <see cref="latitude"/>. Local frame: x east, y up, z north, then turned
        /// by <see cref="northYaw"/>.
        /// </summary>
        Vector3 SkyDirection(float declination, float hourAngle)
        {
            float phi = latitude * Mathf.Deg2Rad, dec = declination * Mathf.Deg2Rad, h = hourAngle * Mathf.Deg2Rad;
            var pole = new Vector3(0f, Mathf.Sin(phi), Mathf.Cos(phi));       // the pole star
            var meridian = new Vector3(0f, Mathf.Cos(phi), -Mathf.Sin(phi));  // the sky's equator, due south
            var west = new Vector3(-1f, 0f, 0f);
            Vector3 d = Mathf.Cos(dec) * (Mathf.Cos(h) * meridian + Mathf.Sin(h) * west) + Mathf.Sin(dec) * pole;
            return Quaternion.Euler(0f, northYaw, 0f) * d.normalized;
        }

        /// <summary>Hour angle (degrees) at which a body of this declination sits on the horizon.</summary>
        float HorizonHourAngle(float declination)
        {
            float c = -Mathf.Tan(latitude * Mathf.Deg2Rad) * Mathf.Tan(declination * Mathf.Deg2Rad);
            return Mathf.Acos(Mathf.Clamp(c, -1f, 1f)) * Mathf.Rad2Deg;
        }

        /// <summary>Direction to the moon at hour <paramref name="hour"/> of the day (it sets at <see cref="moonSetHour"/>).</summary>
        public Vector3 MoonDirectionAt(float hour)
        {
            float transit = moonSetHour - HorizonHourAngle(moonDeclination) / 15f;
            return SkyDirection(moonDeclination, (hour - transit) * 15f);
        }

        /// <summary>Direction to the sun at hour <paramref name="hour"/> of the day (it rises at <see cref="sunriseHour"/>).</summary>
        public Vector3 SunDirectionAt(float hour)
        {
            float transit = sunriseHour + HorizonHourAngle(sunDeclination) / 15f;
            return SkyDirection(sunDeclination, (hour - transit) * 15f);
        }

        static float Elevation(Vector3 dir) => Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;

        /// <summary>0 well below the horizon, 1 a little above it.</summary>
        float Swell(float elevation) => 1f + horizonSwell * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 25f, elevation)));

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
