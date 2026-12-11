using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// A sun that moves like the real one. The game starts at sunrise: the sun comes up in the east,
    /// low and warm, so the meadow starts with long shadows. It climbs across the southern sky to
    /// midday (short shadows), goes down in the west at sunset and the night follows with a pale
    /// moonlight, then the next day begins.
    ///
    /// It drives the scene's directional light (<see cref="RenderSettings.sun"/>): direction, colour,
    /// intensity and soft shadows, plus the ambient light, the fog colour and the sky's tint, and it
    /// shows a glowing sun disc in the sky that hides behind hills and trees.
    ///
    /// Made by <see cref="MagicDemoBootstrap"/>; put it on any object to use it in your own scene.
    /// Other code reads the sun with <see cref="SunDirection"/> and <see cref="Elevation"/>.
    /// </summary>
    public class SunCycle : MonoBehaviour
    {
        [Tooltip("Real seconds from sunrise to sunset.")]
        public float dayLengthSeconds = 300f;
        [Tooltip("Real seconds from sunset to the next sunrise: the moon rises and sets in this time.")]
        public float nightLengthSeconds = 300f;
        [Tooltip("Highest the moon climbs in the middle of the night (degrees above the horizon).")]
        [Range(10f, 89f)] public float moonElevation = 55f;
        [Tooltip("Where the day starts: 0 = sunrise, 0.5 = midday, 1 = sunset.")]
        [Range(0f, 1f)] public float startDayFraction = 0.01f;
        [Tooltip("Highest the sun climbs at midday (degrees above the horizon).")]
        [Range(10f, 89f)] public float middayElevation = 62f;
        [Tooltip("Compass direction of sunrise (degrees, 90 = east). The sun sets opposite.")]
        public float sunriseAzimuth = 80f;
        [Tooltip("Speeds the whole cycle up (1 = as set above).")]
        public float timeScale = 1f;
        [Tooltip("Shadow darkness (0..1).")]
        [Range(0f, 1f)] public float shadowStrength = 0.85f;

        /// <summary>The running sun (null if there is none).</summary>
        public static SunCycle Instance { get; private set; }

        /// <summary>How stormy the sky is (0..1, set by <see cref="Storm"/>): darker, greyer light and sky.</summary>
        public static float StormAmount;
        /// <summary>A lightning flash lighting up the land (0..1, set by <see cref="Storm"/>, fades by itself).</summary>
        public static float StormFlash;


        /// <summary>Direction towards the light that casts the shadows (sun by day, moon by night), normalised.</summary>
        public static Vector3 SunDirection
        {
            get
            {
                if (Instance != null) return Instance.lightDir;
                var sun = RenderSettings.sun;
                return sun != null ? -sun.transform.forward : new Vector3(0.3f, 0.8f, -0.5f).normalized;
            }
        }

        /// <summary>Height of the shadow-casting light above the horizon (degrees).</summary>
        public static float Elevation => Mathf.Asin(Mathf.Clamp(SunDirection.y, -1f, 1f)) * Mathf.Rad2Deg;

        /// <summary>0..1 through the day (sunrise to sunset); above 1 it is night.</summary>
        public float DayFraction => clock < dayLengthSeconds ? clock / dayLengthSeconds : 1f + (clock - dayLengthSeconds) / Mathf.Max(1f, nightLengthSeconds);
        public bool IsNight => clock >= dayLengthSeconds;

        /// <summary>True while the moon is in the sky (the whole night, from moonrise to moonset).</summary>
        public static bool MoonUp => Instance != null && Instance.IsNight;

        Light sun;
        float clock;                 // seconds since sunrise
        Vector3 lightDir = Vector3.up;
        Material sky;
        Color skyTint = Color.white;
        float skyExposure = 1f;
        Transform disc;
        Material discMat;
        float discAlpha;

        public static SunCycle Create()
        {
            var go = new GameObject("Sun Cycle");
            return go.AddComponent<SunCycle>();
        }

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            sun = RenderSettings.sun;
            if (sun == null)
            {
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional) { sun = l; break; }
            }
            if (sun == null)
            {
                sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            RenderSettings.sun = sun;
            sun.shadows = LightShadows.Soft;

            // A copy of the sky material, so tinting it at runtime never changes the asset.
            if (RenderSettings.skybox != null)
            {
                sky = new Material(RenderSettings.skybox);
                RenderSettings.skybox = sky;
                if (sky.HasProperty("_Tint")) skyTint = sky.GetColor("_Tint");
                if (sky.HasProperty("_Exposure")) skyExposure = sky.GetFloat("_Exposure");
            }

            BuildDisc();
            BuildMoon();
            clock = Mathf.Clamp01(startDayFraction) * dayLengthSeconds;
            Apply();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            clock += Time.deltaTime * Mathf.Max(0f, timeScale);
            float cycle = dayLengthSeconds + Mathf.Max(1f, nightLengthSeconds);
            if (clock >= cycle) clock -= cycle;
            Apply();
        }

        // ---------------------------------------------------------------- sky

        static readonly Color DawnLight = new Color(1f, 0.62f, 0.38f);
        static readonly Color NoonLight = new Color(1f, 0.96f, 0.9f);
        static readonly Color MoonLight = new Color(0.55f, 0.62f, 0.95f);

        void Apply()
        {
            bool night = IsNight;
            float t = night ? (clock - dayLengthSeconds) / Mathf.Max(1f, nightLengthSeconds) : clock / dayLengthSeconds;

            // Along an arc from the sunrise direction over the south to the sunset direction. The moon
            // takes the same path by night, lower.
            float az = sunriseAzimuth + 180f * t;
            float peak = night ? moonElevation : middayElevation;
            float el = Mathf.Max(2f, peak * Mathf.Sin(Mathf.PI * t)); // never quite at the horizon: shadows stay finite
            lightDir = Direction(az, el);
            sun.transform.rotation = Quaternion.LookRotation(-lightDir, Vector3.up);

            // How far into the day: 0 at the horizon, 1 high up.
            float high = Mathf.Clamp01(el / 35f);
            // Fades between day and night around sunrise and sunset.
            float dayness = night ? 0f : Mathf.Clamp01(Mathf.Min(t, 1f - t) / 0.04f);
            float nightness = night ? Mathf.Clamp01(Mathf.Min(t, 1f - t) / 0.08f) : 0f;

            Color dayCol = Color.Lerp(DawnLight, NoonLight, MagicBuild.Smooth01(high));
            sun.color = night ? MoonLight : dayCol;
            sun.intensity = night ? 0.65f * nightness : Mathf.Lerp(0.35f, 1.25f, MagicBuild.Smooth01(high)) * Mathf.Lerp(0.3f, 1f, dayness);
            sun.shadowStrength = shadowStrength * (night ? 0.6f : 1f);

            // Ambient light, fog and sky follow: warm and dim at dawn, bright at noon, blue at night.
            float light = night ? 0.52f : Mathf.Lerp(0.55f, 1f, MagicBuild.Smooth01(high)); // nights bright enough to see (and film)
            Color warm = Color.Lerp(new Color(1f, 0.78f, 0.7f), Color.white, MagicBuild.Smooth01(high));
            Color tint = night ? new Color(0.55f, 0.6f, 0.95f) : warm;
            RenderSettings.ambientSkyColor = new Color(0.82f, 0.86f, 1f) * tint * light;
            RenderSettings.ambientEquatorColor = new Color(1f, 0.88f, 0.86f) * tint * light;
            RenderSettings.ambientGroundColor = new Color(0.72f, 0.66f, 0.8f) * tint * light;
            RenderSettings.fogColor = new Color(0.98f, 0.9f, 0.93f) * Color.Lerp(Color.white, tint, 0.7f) * Mathf.Lerp(0.45f, 1f, light);
            if (sky != null)
            {
                if (sky.HasProperty("_Tint")) sky.SetColor("_Tint", skyTint * Color.Lerp(Color.white, tint, 0.8f));
                if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", skyExposure * Mathf.Lerp(0.3f, 1f, light));
            }

            if (StormAmount > 0f || StormFlash > 0f) ApplyStorm();

            UpdateDisc(night, el);

            UpdateMoon(night, nightness);
        }

        /// <summary>Electricity's storm: the light, fog and sky go dark and grey; lightning flashes light everything up.</summary>
        void ApplyStorm()
        {
            float s = Mathf.Clamp01(StormAmount), f = Mathf.Clamp01(StormFlash);
            sun.intensity = sun.intensity * Mathf.Lerp(1f, 0.15f, s) + 1.4f * f;
            sun.shadowStrength *= Mathf.Lerp(1f, 0.35f, s);
            Color flash = new Color(0.75f, 0.8f, 1f) * (1.6f * f);
            RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, new Color(0.3f, 0.33f, 0.4f), s) + flash;
            RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, new Color(0.25f, 0.27f, 0.32f), s) + flash;
            RenderSettings.ambientGroundColor = Color.Lerp(RenderSettings.ambientGroundColor, new Color(0.17f, 0.18f, 0.21f), s) + flash * 0.6f;
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, new Color(0.29f, 0.31f, 0.36f), s) + flash * 0.4f;
            if (sky != null)
            {
                if (sky.HasProperty("_Tint")) sky.SetColor("_Tint", Color.Lerp(sky.GetColor("_Tint"), new Color(0.38f, 0.4f, 0.45f), s));
                if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", sky.GetFloat("_Exposure") * Mathf.Lerp(1f, 0.3f, s) + 0.8f * f);
            }
        }

        /// <summary>Unit vector towards a compass direction (0 = north = +z, 90 = east = +x) and elevation (degrees).</summary>
        public static Vector3 Direction(float azimuthDeg, float elevationDeg)
        {
            float az = azimuthDeg * Mathf.Deg2Rad, el = elevationDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(el) * Mathf.Sin(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Cos(az));
        }

        // ---------------------------------------------------------------- sun disc

        // ---------------------------------------------------------------- moon

        Transform moon;
        Material moonFaceMat, moonHaloMat;
        float moonAlpha;

        /// <summary>A pale full moon with soft grey seas and a glowing halo.</summary>
        void BuildMoon()
        {
            moonHaloMat = MagicMaterials.Additive(MagicMaterials.SoftDot);
            moonHaloMat.renderQueue = 3500;
            moonFaceMat = MagicMaterials.Alpha();
            moonFaceMat.renderQueue = 3501;
            moon = new GameObject("Moon").transform;
            moon.SetParent(transform, false);
            MagicBuild.Disc("Moon Halo", moon, 1f, new Color(0.75f, 0.8f, 1f, 0.55f), new Color(0.6f, 0.65f, 1f, 0f), moonHaloMat, 40);
            var face = MagicBuild.Disc("Moon Face", moon, 0.3f, new Color(0.98f, 0.97f, 1f, 1f), new Color(0.86f, 0.86f, 0.95f, 1f), moonFaceMat, 48);
            face.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            Vector3[] seas = { new Vector3(-0.08f, 0.07f, 0f), new Vector3(0.09f, -0.03f, 0f), new Vector3(-0.02f, -0.11f, 0f), new Vector3(0.05f, 0.12f, 0f) };
            float[] sizes = { 0.09f, 0.07f, 0.05f, 0.04f };
            for (int i = 0; i < seas.Length; i++)
            {
                var sea = MagicBuild.Disc("Moon Sea", moon, sizes[i], new Color(0.72f, 0.72f, 0.84f, 0.8f), new Color(0.8f, 0.8f, 0.9f, 0f), moonFaceMat, 20);
                sea.transform.localPosition = seas[i] + new Vector3(0f, 0f, -0.02f);
            }
            moon.gameObject.SetActive(false);
        }

        void UpdateMoon(bool night, float nightness)
        {
            var cam = Camera.main;
            if (cam == null || moon == null) return;
            Vector3 eye = cam.transform.position;
            bool blocked = Physics.Raycast(eye, lightDir, 1000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float target = night && !blocked ? Mathf.Clamp01(nightness * 1.5f) : 0f;
            moonAlpha = Mathf.MoveTowards(moonAlpha, target, Time.deltaTime * 2f);
            moon.gameObject.SetActive(moonAlpha > 0.01f);
            if (moonAlpha <= 0.01f) return;

            moon.position = eye + lightDir * DiscDistance;
            moon.rotation = Quaternion.LookRotation(lightDir, Vector3.up);
            moon.localScale = Vector3.one * (DiscDistance * 0.1f);
            MagicMaterials.SetColor(moonFaceMat, new Color(1f, 1f, 1f, moonAlpha));
            MagicMaterials.SetColor(moonHaloMat, new Color(1f, 1f, 1f, moonAlpha));
        }

        const float DiscDistance = 60f;   // inside the fog start, so the fog does not hide it

        void BuildDisc()
        {
            discMat = MagicMaterials.Additive(MagicMaterials.SoftDot);
            discMat.renderQueue = 3500;
            disc = MagicBuild.Disc("Sun Disc", transform, 1f, Color.white, new Color(1f, 1f, 1f, 0f), discMat, 40).transform;
            var core = MagicBuild.Disc("Sun Core", disc, 0.28f, Color.white, new Color(1f, 0.98f, 0.9f, 0.9f), discMat, 40);
            core.transform.localPosition = new Vector3(0f, 0f, -0.01f);
        }

        void UpdateDisc(bool night, float elevation)
        {
            var cam = Camera.main;
            if (cam == null || disc == null) return;
            Vector3 eye = cam.transform.position;

            // Hidden behind hills and trees, and by night.
            bool blocked = Physics.Raycast(eye, lightDir, 1000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float target = night || blocked ? 0f : 1f;
            discAlpha = Mathf.MoveTowards(discAlpha, target, Time.deltaTime * 3f);
            disc.gameObject.SetActive(discAlpha > 0.01f);
            if (discAlpha <= 0.01f) return;

            disc.position = eye + lightDir * DiscDistance;
            disc.rotation = Quaternion.LookRotation(lightDir, Vector3.up); // faces the camera (the disc faces -Z)
            float size = DiscDistance * 0.09f;
            disc.localScale = Vector3.one * size;
            float high = Mathf.Clamp01(elevation / 30f);
            Color c = Color.Lerp(new Color(1f, 0.55f, 0.3f), new Color(1f, 0.95f, 0.8f), high);
            c.a = discAlpha;
            MagicMaterials.SetColor(discMat, c);
        }
    }
}
