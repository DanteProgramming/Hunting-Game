using UnityEngine;
using UnityEngine.Rendering;

// Makes the sky look good. It reads the time from TimeManager and drives:
//   - a sun and moon(s) that cross the sky for real. The moon goes through phases and rises later each night.
//   - skies that crossfade between sunrise / day / sunset / night (random picture each time), or a
//     built-in gradient sky wherever you haven't given it a picture
//   - stars (a cubemap that turns slowly), twinkling and shooting stars
//   - clouds that drift, with weather that changes by itself (clear, partly cloudy, overcast)
//   - ambient light and fog colour that follow the time of day
// It uses the shader "Skybox/WildTide Sky". Put ONE of these in the scene.
//
// IMPORTANT: sky pictures must NOT contain a sun, moon or stars. They are drawn by this script.
public class SkyManager : MonoBehaviour
{
    public enum MoonMode { RandomEachCycle, AlternateEachCycle, ShowTwoMoons }
    private enum Phase { Night = 0, Sunrise = 1, Day = 2, Sunset = 3 }

    // ------------------------------------------------------------------
    [Header("References")]
    [Tooltip("Found automatically if left empty.")]
    [SerializeField] private TimeManager timeManager;
    [Tooltip("A material that uses the shader 'Skybox/WildTide Sky'. While playing, a COPY is used, so this asset is never changed.")]
    [SerializeField] private Material skyMaterial;
    [Tooltip("Your main Directional Light (the sun).")]
    [SerializeField] private Light sunLight;
    [Tooltip("OPTIONAL: a second Directional Light used as moonlight. Set its shadows to None to keep it cheap.")]
    [SerializeField] private Light moonLight;

    // ------------------------------------------------------------------
    [Header("Sky Pictures (SUN-LESS and MOON-LESS panoramas. One is picked at random each time.)")]
    [Tooltip("Panorama images (2:1, lat-long). Leave a list EMPTY to use the built-in gradient sky for that part of the day (recommended for sunrise, sunset and night).")]
    [SerializeField] private Texture2D[] sunriseSkies;
    [SerializeField] private Texture2D[] daySkies;
    [SerializeField] private Texture2D[] sunsetSkies;
    [SerializeField] private Texture2D[] nightSkies;
    [Tooltip("Turns every panorama around, so a bright patch (e.g. a glowing horizon) lines up with the direction the sun rises and sets.")]
    [Range(0f, 360f)][SerializeField] private float skyRotation = 0f;

    [Header("When the Sky Changes (hours, 0-24)")]
    [Tooltip("x = when the crossfade starts, y = when it is finished. Between two crossfades the sky stays as it is.")]
    [SerializeField] private Vector2 nightToSunrise = new Vector2(4.5f, 6.5f);
    [SerializeField] private Vector2 sunriseToDay = new Vector2(7f, 9f);
    [SerializeField] private Vector2 dayToSunset = new Vector2(16.5f, 18.5f);
    [SerializeField] private Vector2 sunsetToNight = new Vector2(19.5f, 21.5f);

    [Header("Sky Look")]
    [Range(0f, 3f)][SerializeField] private float skyExposure = 1f;
    [Tooltip("How much the sky fades into the fog colour at the horizon. Hides the join between sky and distant land or sea.")]
    [Range(0f, 1f)][SerializeField] private float horizonHaze = 0.55f;
    [Tooltip("Higher = a thinner band of haze.")]
    [Range(1f, 30f)][SerializeField] private float horizonSharpness = 7f;

    // ------------------------------------------------------------------
    [Header("Sun")]
    [Tooltip("Hour the sun comes up and goes down. A longer gap = longer days.")]
    [Range(0f, 24f)][SerializeField] private float sunriseHour = 6f;
    [Range(0f, 24f)][SerializeField] private float sunsetHour = 18f;
    [Tooltip("Which way the sun travels across the sky (compass direction).")]
    [Range(0f, 360f)][SerializeField] private float sunDirection = 170f;
    [Tooltip("Leans the sun's path to one side so it doesn't pass exactly overhead.")]
    [Range(-60f, 60f)][SerializeField] private float sunPathTilt = 20f;
    [Range(0.5f, 15f)][SerializeField] private float sunSizeDegrees = 3f;
    [Range(0f, 3f)][SerializeField] private float sunGlow = 1f;
    [Tooltip("The sun and moon look bigger when they are low in the sky, like in real life. 0 = no change.")]
    [Range(0f, 1f)][SerializeField] private float horizonSizeBoost = 0.35f;

    [Header("Moon")]
    [Tooltip("Your moon pictures. Use a FULL moon on a transparent background: the script shades it into phases.")]
    [SerializeField] private Texture2D[] moonTextures;
    [Tooltip("Random / Alternate: a new picture is used after every new moon. Show Two Moons: the first two pictures are shown together, each with its own phases.")]
    [SerializeField] private MoonMode moonMode = MoonMode.RandomEachCycle;
    [Tooltip("Game days from one new moon to the next. Real life is 29.5. Try 6-10 so the player sees the phases change.")]
    [SerializeField] private float lunarCycleDays = 8f;
    [Tooltip("0 = new moon, 0.25 = first quarter, 0.5 = full moon, 0.75 = last quarter. The phase the game starts in.")]
    [Range(0f, 1f)][SerializeField] private float startMoonPhase = 0.5f;
    [Tooltip("Shade the moon into phases (crescent, half, gibbous...). Untick to draw your pictures exactly as they are.")]
    [SerializeField] private bool moonPhases = true;
    [Tooltip("How visible the dark part of the moon is at night.")]
    [Range(0f, 0.3f)][SerializeField] private float moonEarthshine = 0.06f;
    [Tooltip("How much of the picture the moon fills. 1 = the moon touches the edges of the picture. Lower it if your picture has a margin around the moon.")]
    [Range(0.5f, 1f)][SerializeField] private float moonTextureFill = 0.95f;
    [Range(1f, 30f)][SerializeField] private float moonSizeDegrees = 8f;
    [SerializeField] private Color moonColor = Color.white;
    [Tooltip("Tick if the moon pictures have a transparent background (PNG). Untick if the picture is a moon on a black background.")]
    [SerializeField] private bool moonTexturesHaveAlpha = true;
    [Range(0f, 1f)][SerializeField] private float moonGlow = 0.4f;
    [Tooltip("How visible the moon is in the daytime sky.")]
    [Range(0f, 1f)][SerializeField] private float daytimeMoonVisibility = 0.35f;
    [Tooltip("How far the moon's path leans away from the sun's (degrees). A little is more natural.")]
    [Range(0f, 15f)][SerializeField] private float moonPathOffset = 5f;
    [Tooltip("Moonlight never drops below this fraction of its strength, even at new moon.")]
    [Range(0f, 1f)][SerializeField] private float minMoonlight = 0.1f;
    [Tooltip("Only for 'Show Two Moons': the second moon's own cycle in game days, and its starting phase.")]
    [SerializeField] private float secondMoonCycleDays = 5f;
    [Range(0f, 1f)][SerializeField] private float secondMoonStartPhase = 0.2f;

    // ------------------------------------------------------------------
    [Header("Stars")]
    [Tooltip("Your cubemap of stars.")]
    [SerializeField] private Cubemap starsCubemap;
    [Range(0f, 3f)][SerializeField] private float starsBrightness = 1.2f;
    [Range(0f, 1f)][SerializeField] private float starsTwinkle = 0.35f;
    [Tooltip("Full turns of the starfield per day. 1 = once a day.")]
    [SerializeField] private float starsRotationsPerDay = 1f;
    [Range(0f, 90f)][SerializeField] private float starsTilt = 30f;
    [Tooltip("A shooting star streaks across the sky roughly this often (real seconds). 0 = none.")]
    [SerializeField] private float shootingStarEverySeconds = 25f;

    // ------------------------------------------------------------------
    [Header("Clouds")]
    [SerializeField] private bool enableClouds = true;
    [Tooltip("The cloud cover to start with. 0 = clear, 1 = overcast.")]
    [Range(0f, 1f)][SerializeField] private float cloudCoverage = 0.4f;
    [Tooltip("Lets the weather change by itself between the two values below.")]
    [SerializeField] private bool randomWeather = true;
    [SerializeField] private Vector2 coverageRange = new Vector2(0.1f, 0.85f);
    [Tooltip("A new random cloud cover is picked every this many in-game hours.")]
    [SerializeField] private int weatherChangeEveryHours = 8;
    [Tooltip("Real seconds the clouds take to thicken or clear from 0 to 1.")]
    [SerializeField] private float weatherTransitionSeconds = 60f;
    [Tooltip("Smaller = bigger clouds.")]
    [SerializeField] private float cloudScale = 1.5f;
    [SerializeField] private float windSpeed = 0.02f;
    [Range(0f, 360f)][SerializeField] private float windDirection = 45f;
    [Tooltip("Higher = fluffier, softer edges.")]
    [Range(0.05f, 0.6f)][SerializeField] private float cloudSoftness = 0.28f;
    [Range(0f, 1f)][SerializeField] private float cloudOpacity = 0.95f;
    [Tooltip("Bright rim where the sun shines through the cloud edges.")]
    [Range(0f, 2f)][SerializeField] private float cloudSilverLining = 0.8f;
    [SerializeField] private float cloudBrightness = 1f;

    // ------------------------------------------------------------------
    [Header("Lighting (all follow the sun's HEIGHT, so they work with any day length)")]
    [Tooltip("Sunlight colour. Left = sun at the bottom, right = sun overhead.")]
    [SerializeField]
    private Gradient sunColor = MakeGradient(
        (0.00f, new Color(0.10f, 0.12f, 0.20f)),
        (0.23f, new Color(1.00f, 0.45f, 0.20f)),
        (0.30f, new Color(1.00f, 0.65f, 0.40f)),
        (0.45f, new Color(1.00f, 0.88f, 0.72f)),
        (0.70f, new Color(1.00f, 0.96f, 0.88f)),
        (1.00f, new Color(1.00f, 0.98f, 0.94f)));
    [Tooltip("Sunlight strength by the sun's height (x: -0.2 = below the horizon, 0 = horizon, 1 = overhead).")]
    [SerializeField] private AnimationCurve sunIntensity = MakeSunCurve();
    [SerializeField] private Color moonLightColor = new Color(0.55f, 0.65f, 0.95f);
    [SerializeField] private float moonLightIntensity = 0.25f;
    [Tooltip("How much overcast skies dim the sun (0 = not at all).")]
    [Range(0f, 1f)][SerializeField] private float overcastDimming = 0.55f;

    [Header("Gradient Sky (used wherever a part of the day has no picture)")]
    [Tooltip("Colour of the sky straight up.")]
    [SerializeField]
    private Gradient zenithColor = MakeGradient(
        (0.00f, new Color(0.005f, 0.010f, 0.030f)),
        (0.18f, new Color(0.020f, 0.030f, 0.080f)),
        (0.23f, new Color(0.180f, 0.200f, 0.400f)),
        (0.30f, new Color(0.250f, 0.380f, 0.700f)),
        (0.50f, new Color(0.200f, 0.420f, 0.850f)),
        (1.00f, new Color(0.150f, 0.380f, 0.850f)));
    [Tooltip("Colour of the sky near the horizon.")]
    [SerializeField]
    private Gradient horizonSkyColor = MakeGradient(
        (0.00f, new Color(0.010f, 0.020f, 0.050f)),
        (0.17f, new Color(0.050f, 0.060f, 0.140f)),
        (0.23f, new Color(1.000f, 0.550f, 0.300f)),
        (0.30f, new Color(0.950f, 0.750f, 0.600f)),
        (0.45f, new Color(0.700f, 0.820f, 0.950f)),
        (1.00f, new Color(0.650f, 0.800f, 0.950f)));

    [Header("Ambient and Fog")]
    [Tooltip("Let this script set the ambient light colour.")]
    [SerializeField] private bool controlAmbient = true;
    [SerializeField]
    private Gradient ambientColor = MakeGradient(
        (0.00f, new Color(0.03f, 0.04f, 0.08f)),
        (0.20f, new Color(0.06f, 0.07f, 0.14f)),
        (0.23f, new Color(0.45f, 0.33f, 0.30f)),
        (0.35f, new Color(0.50f, 0.52f, 0.58f)),
        (1.00f, new Color(0.58f, 0.64f, 0.72f)));

    [Tooltip("Let this script set the fog colour (also used for the haze at the horizon). Turn fog on in the Lighting window.")]
    [SerializeField] private bool controlFog = true;
    [SerializeField]
    private Gradient fogColor = MakeGradient(
        (0.00f, new Color(0.02f, 0.03f, 0.07f)),
        (0.17f, new Color(0.04f, 0.05f, 0.12f)),
        (0.23f, new Color(0.95f, 0.50f, 0.32f)),
        (0.30f, new Color(0.85f, 0.65f, 0.55f)),
        (0.45f, new Color(0.70f, 0.78f, 0.88f)),
        (1.00f, new Color(0.62f, 0.78f, 0.95f)));

    // ------------------------------------------------------------------
    // For other scripts
    // ------------------------------------------------------------------
    // The sun's height: -1 (straight down) ... 0 (horizon) ... 1 (straight up)
    public float SunHeight { get; private set; }
    public bool IsNight => SunHeight < -0.05f;
    public float Coverage => coverage;

    // 0 = new moon, 0.25 = first quarter, 0.5 = full moon, 0.75 = last quarter
    public float MoonPhase01 { get; private set; }
    public bool IsFullMoon => Mathf.Abs(MoonPhase01 - 0.5f) < 0.06f;
    public bool IsNewMoon => MoonPhase01 < 0.06f || MoonPhase01 > 0.94f;

    // Force the weather. 0 = clear sky, 1 = overcast.  instant = skip the slow change.
    public void SetWeather(float coverage01, bool instant = false)
    {
        coverageTarget = Mathf.Clamp01(coverage01);
        if (instant) coverage = coverageTarget;
    }

    // ------------------------------------------------------------------
    private Material sky;
    private readonly Texture2D[] chosen = new Texture2D[4];
    private readonly int[] chosenIndex = { -1, -1, -1, -1 };
    private int segmentId = -1;
    private int moonIndex = -1;
    private int lastMoonCycle = int.MinValue;
    private Texture2D moon1, moon2;
    private float coverage, coverageTarget;
    private Vector2 cloudOffset;

    // ------------------------------------------------------------------
    void Awake()
    {
        if (timeManager == null) timeManager = FindFirstObjectByType<TimeManager>();
        if (timeManager == null)
        {
            Debug.LogError("SkyManager: there's no TimeManager in the scene.", this);
            enabled = false;
            return;
        }
        if (skyMaterial == null)
        {
            Debug.LogError("SkyManager: no Sky Material assigned (a material that uses the 'Skybox/WildTide Sky' shader).", this);
            enabled = false;
            return;
        }

        sky = new Material(skyMaterial);   // a copy, so the asset on disk is never changed
        RenderSettings.skybox = sky;
        if (sunLight != null) RenderSettings.sun = sunLight;

        coverage = coverageTarget = cloudCoverage;
        for (int i = 0; i < 4; i++) chosen[i] = PickSky((Phase)i);
        ReportAssets();
    }

    void Start()
    {
        if (timeManager != null) timeManager.HourChanged += OnHourChanged;
    }

    void OnDestroy()
    {
        if (timeManager != null) timeManager.HourChanged -= OnHourChanged;
        if (sky != null) Destroy(sky);
    }

    void Update()
    {
        float hour = timeManager.HourFloat;
        UpdateSkyVariants(hour);
        UpdateWeather();
        UpdateCelestialAndLighting(hour);
    }

    // ------------------------------------------------------------------
    // Sky pictures: which ones are showing, and how far we are into the crossfade
    // ------------------------------------------------------------------
    private void UpdateSkyVariants(float hour)
    {
        Phase from, to;
        float t;
        int id;
        EvaluateSky(hour, out from, out to, out t, out id);

        if (id != segmentId)
        {
            segmentId = id;

            // A crossfade is starting: pick the picture we're fading INTO now, at random
            if (from != to) chosen[(int)to] = PickSky(to);

            Texture2D a = chosen[(int)from];
            Texture2D b = chosen[(int)to];
            sky.SetTexture("_Texture1", a);
            sky.SetTexture("_Texture2", b);
            // No picture = the shader draws its built-in gradient sky there instead
            sky.SetFloat("_Texture1Weight", a != null ? 1f : 0f);
            sky.SetFloat("_Texture2Weight", b != null ? 1f : 0f);
        }

        sky.SetFloat("_Blend", t);
        sky.SetFloat("_SkyRotation", skyRotation);
    }

    // Works out which two skies are showing and how far we are from one to the other.
    // The ids just tell when something new starts (a crossfade or a steady stretch).
    private void EvaluateSky(float hour, out Phase from, out Phase to, out float t, out int id)
    {
        t = 0f;
        if (InWindow(hour, nightToSunrise)) { from = Phase.Night; to = Phase.Sunrise; t = Window01(hour, nightToSunrise); id = 0; }
        else if (hour >= nightToSunrise.y && hour < sunriseToDay.x) { from = to = Phase.Sunrise; id = 1; }
        else if (InWindow(hour, sunriseToDay)) { from = Phase.Sunrise; to = Phase.Day; t = Window01(hour, sunriseToDay); id = 2; }
        else if (hour >= sunriseToDay.y && hour < dayToSunset.x) { from = to = Phase.Day; id = 3; }
        else if (InWindow(hour, dayToSunset)) { from = Phase.Day; to = Phase.Sunset; t = Window01(hour, dayToSunset); id = 4; }
        else if (hour >= dayToSunset.y && hour < sunsetToNight.x) { from = to = Phase.Sunset; id = 5; }
        else if (InWindow(hour, sunsetToNight)) { from = Phase.Sunset; to = Phase.Night; t = Window01(hour, sunsetToNight); id = 6; }
        else { from = to = Phase.Night; id = 7; }
    }

    private static bool InWindow(float hour, Vector2 window) { return hour >= window.x && hour < window.y; }
    private static float Window01(float hour, Vector2 window) { return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(window.x, window.y, hour)); }

    private Texture2D[] SkiesFor(Phase phase)
    {
        switch (phase)
        {
            case Phase.Sunrise: return sunriseSkies;
            case Phase.Day: return daySkies;
            case Phase.Sunset: return sunsetSkies;
            default: return nightSkies;
        }
    }

    // A random picture that isn't the one used last time (null = use the gradient sky)
    private Texture2D PickSky(Phase phase)
    {
        Texture2D[] list = SkiesFor(phase);
        if (list == null || list.Length == 0) return null;

        int p = (int)phase;
        int index = 0;
        if (list.Length > 1)
            do { index = Random.Range(0, list.Length); } while (index == chosenIndex[p]);

        chosenIndex[p] = index;
        return list[index];
    }

    // ------------------------------------------------------------------
    // Moon pictures: a new one after each new moon
    // ------------------------------------------------------------------
    private void ChooseMoon()
    {
        int n = moonTextures != null ? moonTextures.Length : 0;
        if (n == 0)
        {
            moon1 = moon2 = null;
        }
        else
        {
            switch (moonMode)
            {
                case MoonMode.RandomEachCycle:
                    if (n > 1)
                    {
                        int next;
                        do { next = Random.Range(0, n); } while (next == moonIndex);
                        moonIndex = next;
                    }
                    else moonIndex = 0;
                    break;
                case MoonMode.AlternateEachCycle:
                    moonIndex = (moonIndex + 1) % n;
                    break;
                default:
                    moonIndex = 0;
                    break;
            }
            moon1 = moonTextures[moonIndex];
            moon2 = (moonMode == MoonMode.ShowTwoMoons && n > 1) ? moonTextures[1] : null;
        }

        sky.SetTexture("_MoonTex", moon1);
        sky.SetTexture("_Moon2Tex", moon2);
    }

    // ------------------------------------------------------------------
    // Weather
    // ------------------------------------------------------------------
    private void OnHourChanged(int hour)
    {
        if (!randomWeather || weatherChangeEveryHours <= 0) return;
        if (hour % weatherChangeEveryHours == 0)
            coverageTarget = Random.Range(coverageRange.x, coverageRange.y);
    }

    private void UpdateWeather()
    {
        if (weatherTransitionSeconds > 0.01f)
            coverage = Mathf.MoveTowards(coverage, coverageTarget, Time.deltaTime / weatherTransitionSeconds);
        else
            coverage = coverageTarget;

        float a = windDirection * Mathf.Deg2Rad;
        cloudOffset += new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * (windSpeed * Time.deltaTime);
    }

    // ------------------------------------------------------------------
    // Sun, moon, stars, clouds, lights: everything that depends on the time of day
    // ------------------------------------------------------------------
    private void UpdateCelestialAndLighting(float hour)
    {
        // --- the moon's phase and which picture it uses ---
        float daysElapsed = timeManager.Days + timeManager.TimeOfDay01;
        float cycle1 = Mathf.Max(0.1f, lunarCycleDays);
        float phase1 = Mathf.Repeat(daysElapsed / cycle1 + startMoonPhase, 1f);
        float phase2 = Mathf.Repeat(daysElapsed / Mathf.Max(0.1f, secondMoonCycleDays) + secondMoonStartPhase, 1f);
        MoonPhase01 = phase1;

        int moonCycle = Mathf.FloorToInt(daysElapsed / cycle1 + startMoonPhase);
        if (moonCycle != lastMoonCycle)
        {
            lastMoonCycle = moonCycle;
            ChooseMoon();
        }

        // --- where the sun and moons are. A moon trails the sun by its phase: new moon = next to the sun,
        //     full moon = on the opposite side of the sky, and it rises about 50 minutes later each day. ---
        float sunAngle = SunAngleDegrees(hour);
        Vector3 sunDir = DirectionFromAngle(sunAngle, sunDirection, sunPathTilt);
        Vector3 moonDir1 = DirectionFromAngle(sunAngle - phase1 * 360f, sunDirection, sunPathTilt + moonPathOffset);
        Vector3 moonDir2 = DirectionFromAngle(sunAngle - phase2 * 360f, sunDirection, sunPathTilt - moonPathOffset);

        float h = sunDir.y;
        SunHeight = h;
        float night = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.22f, 0.02f, h));          // 1 = full night
        float overcast = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 1f, coverage));            // 1 = grey and overcast
        float daylight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.12f, 0.25f, h));

        // how much of the moon the sun lights up, from the real angle between them (0 = new, 1 = full)
        float moonLit = (1f - Mathf.Cos(Vector3.Angle(sunDir, moonDir1) * Mathf.Deg2Rad)) * 0.5f;
        float moonUp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(moonDir1.y * 3f));

        // --- colours from the gradients ---
        float h01 = Mathf.InverseLerp(-0.3f, 1f, h);
        Color sunCol = sunColor.Evaluate(h01);
        Color ambientCol = ambientColor.Evaluate(h01);
        Color fogCol = fogColor.Evaluate(h01);
        Color zenithCol = zenithColor.Evaluate(h01);
        Color horizonSkyCol = horizonSkyColor.Evaluate(h01);

        // overcast skies wash the colours out towards grey
        fogCol = Color.Lerp(fogCol, Grey(fogCol), overcast * 0.6f);
        ambientCol = Color.Lerp(ambientCol, Grey(ambientCol), overcast * 0.5f) * Mathf.Lerp(1f, 0.8f, overcast);
        zenithCol = Color.Lerp(zenithCol, Grey(zenithCol) * 0.9f, overcast * 0.7f);
        horizonSkyCol = Color.Lerp(horizonSkyCol, Grey(horizonSkyCol) * 0.95f, overcast * 0.7f);

        // --- the lights ---
        float sunI = sunIntensity.Evaluate(h) * Mathf.Lerp(1f, 1f - overcastDimming, overcast);
        if (sunLight != null)
        {
            sunLight.transform.rotation = Quaternion.LookRotation(-sunDir, Vector3.up);
            sunLight.color = sunCol;
            sunLight.intensity = sunI;
            sunLight.enabled = sunI > 0.005f;       // off at night: no upward light, no shadow cost
        }

        if (moonLight != null)
        {
            // a full moon lights the night well; a new moon leaves it dark
            float moonI = moonLightIntensity * moonUp * night * Mathf.Lerp(1f, 0.4f, overcast)
                          * Mathf.Lerp(minMoonlight, 1f, moonLit);
            moonLight.transform.rotation = Quaternion.LookRotation(-moonDir1, Vector3.up);
            moonLight.color = moonLightColor;
            moonLight.intensity = moonI;
            moonLight.enabled = moonI > 0.003f;
        }

        if (controlAmbient)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambientCol;
        }
        if (controlFog) RenderSettings.fogColor = fogCol;

        // --- the sky shader ---
        sky.SetFloat("_Exposure", skyExposure * Mathf.Lerp(1f, 0.8f, overcast));
        sky.SetColor("_HorizonColor", fogCol);
        sky.SetFloat("_HorizonBlend", horizonHaze);
        sky.SetFloat("_HorizonSharpness", horizonSharpness);
        sky.SetColor("_ZenithColor", zenithCol);
        sky.SetColor("_HorizonSkyColor", horizonSkyCol);

        // sun (bigger when low in the sky)
        float lowSun = 1f - Mathf.Clamp01(sunDir.y * 3f);
        sky.SetVector("_SunDir", sunDir);
        sky.SetColor("_SunColor", sunCol);
        sky.SetFloat("_SunSize", sunSizeDegrees * (1f + horizonSizeBoost * lowSun) * 0.5f * Mathf.Deg2Rad);
        sky.SetFloat("_SunGlow", sunGlow);

        // stars: only when the sun is well below the horizon, and a bright moon washes some of them out
        float starDim = 1f - 0.4f * moonLit * moonUp * night;
        sky.SetFloat("_StarsIntensity", starsBrightness * night * starDim);
        sky.SetFloat("_StarsTwinkle", starsTwinkle);
        sky.SetFloat("_ShootingStarEvery", shootingStarEverySeconds);
        sky.SetFloat("_StarsAngle", timeManager.TimeOfDay01 * 360f * starsRotationsPerDay);
        sky.SetFloat("_StarsTilt", starsTilt);
        if (starsCubemap != null) sky.SetTexture("_StarsCube", starsCubemap);

        // moons: bright at night, fainter in the day; the dark part of the disc fades in at night only
        float moonVisible = Mathf.Lerp(daytimeMoonVisibility, 1f, night);
        float lowMoon1 = 1f - Mathf.Clamp01(moonDir1.y * 3f);
        float lowMoon2 = 1f - Mathf.Clamp01(moonDir2.y * 3f);
        sky.SetColor("_MoonColor", moonColor);
        sky.SetFloat("_MoonUseAlpha", moonTexturesHaveAlpha ? 1f : 0f);
        sky.SetFloat("_MoonPhases", moonPhases ? 1f : 0f);
        sky.SetFloat("_MoonEarthshine", moonEarthshine * night);
        sky.SetFloat("_MoonDiscFill", moonTextureFill);
        sky.SetFloat("_MoonGlow", moonGlow * moonLit);
        sky.SetVector("_MoonDir", moonDir1);
        sky.SetFloat("_MoonSize", moonSizeDegrees * (1f + horizonSizeBoost * lowMoon1) * 0.5f * Mathf.Deg2Rad);
        sky.SetFloat("_MoonVisibility", moon1 != null ? moonVisible : 0f);
        sky.SetVector("_Moon2Dir", moonDir2);
        sky.SetFloat("_Moon2Size", moonSizeDegrees * 0.8f * (1f + horizonSizeBoost * lowMoon2) * 0.5f * Mathf.Deg2Rad);
        sky.SetFloat("_Moon2Visibility", moon2 != null ? moonVisible : 0f);

        // clouds: lit by the sun by day, dark with a hint of moonlight at night
        Color nightCloud = new Color(0.10f, 0.12f, 0.20f, 1f) + moonColor * (0.10f * night * Mathf.Lerp(0.3f, 1f, moonLit));
        Color cloudLit = Color.Lerp(nightCloud, sunCol * (cloudBrightness * 1.15f), daylight) * Mathf.Lerp(1f, 0.75f, overcast);
        Color cloudShadow = fogCol * 0.55f + cloudLit * 0.2f;
        cloudLit.a = 1f;
        cloudShadow.a = 1f;
        sky.SetFloat("_CloudCoverage", enableClouds ? coverage : 0f);
        sky.SetFloat("_CloudScale", cloudScale);
        sky.SetVector("_CloudOffset", cloudOffset);
        sky.SetFloat("_CloudSoftness", cloudSoftness);
        sky.SetFloat("_CloudOpacity", cloudOpacity);
        sky.SetFloat("_CloudSilver", cloudSilverLining);
        sky.SetColor("_CloudLit", cloudLit);
        sky.SetColor("_CloudShadow", cloudShadow);
    }

    private static Color Grey(Color c)
    {
        return new Color(c.grayscale, c.grayscale, c.grayscale, 1f);
    }

    // Angle of the sun along its path: 0 = rising, 90 = highest, 180 = setting, 270 = lowest.
    // Daytime and night-time can have different lengths.
    private float SunAngleDegrees(float hour)
    {
        float dayLength = Mathf.Max(0.5f, sunsetHour - sunriseHour);
        if (hour >= sunriseHour && hour <= sunsetHour)
            return (hour - sunriseHour) / dayLength * 180f;

        float nightLength = Mathf.Max(0.5f, 24f - dayLength);
        float sinceSunset = hour >= sunsetHour ? hour - sunsetHour : hour + 24f - sunsetHour;
        return 180f + sinceSunset / nightLength * 180f;
    }

    // Direction TOWARDS the sun (or moon) for an angle along its path
    private static Vector3 DirectionFromAngle(float angleDegrees, float yaw, float tilt)
    {
        float a = angleDegrees * Mathf.Deg2Rad;
        Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);        // x along the path, y = height
        dir = Quaternion.AngleAxis(tilt, Vector3.right) * dir;             // lean the path to one side
        dir = Quaternion.Euler(0f, yaw, 0f) * dir;                         // which way it travels
        return dir.normalized;
    }

    // ------------------------------------------------------------------
    // Defaults for the gradients (key = sun height from -0.3 to 1, scaled to 0-1)
    // ------------------------------------------------------------------
    private static Gradient MakeGradient(params (float t, Color c)[] keys)
    {
        GradientColorKey[] colorKeys = new GradientColorKey[keys.Length];
        for (int i = 0; i < keys.Length; i++)
            colorKeys[i] = new GradientColorKey(keys[i].c, keys[i].t);

        Gradient g = new Gradient();
        g.SetKeys(colorKeys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }

    private static AnimationCurve MakeSunCurve()
    {
        AnimationCurve curve = new AnimationCurve(
            new Keyframe(-0.2f, 0f),
            new Keyframe(0f, 0.1f),
            new Keyframe(0.2f, 0.8f),
            new Keyframe(1f, 1.1f));
        for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0f);
        return curve;
    }

    private void ReportAssets()
    {
        string gradientParts = "";
        if (sunriseSkies == null || sunriseSkies.Length == 0) gradientParts += " sunrise,";
        if (daySkies == null || daySkies.Length == 0) gradientParts += " day,";
        if (sunsetSkies == null || sunsetSkies.Length == 0) gradientParts += " sunset,";
        if (nightSkies == null || nightSkies.Length == 0) gradientParts += " night,";
        if (gradientParts.Length > 0)
            Debug.Log("SkyManager: no sky pictures for" + gradientParts.TrimEnd(',') + ", so the built-in gradient sky is used there. That's fine.", this);

        string missing = "";
        if (starsCubemap == null) missing += " stars cubemap,";
        if (moonTextures == null || moonTextures.Length == 0) missing += " moon pictures,";
        if (missing.Length > 0)
            Debug.LogWarning("SkyManager: nothing assigned for:" + missing.TrimEnd(',') + ". Those parts of the sky will be empty.", this);
    }

    // Keeps the times in a sensible order when you edit them in the Inspector
    void OnValidate()
    {
        nightToSunrise.y = Mathf.Max(nightToSunrise.y, nightToSunrise.x + 0.1f);
        sunriseToDay.y = Mathf.Max(sunriseToDay.y, sunriseToDay.x + 0.1f);
        dayToSunset.y = Mathf.Max(dayToSunset.y, dayToSunset.x + 0.1f);
        sunsetToNight.y = Mathf.Max(sunsetToNight.y, sunsetToNight.x + 0.1f);
        sunsetHour = Mathf.Max(sunsetHour, sunriseHour + 1f);
    }
}