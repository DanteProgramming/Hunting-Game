using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class UnderwaterEffects : MonoBehaviour
{
    // =========================================================
    // REFERENCES
    // =========================================================

    [Header("References")]
    [SerializeField] private Transform playerCamera;
    [SerializeField] private Transform waterPlane;
    [SerializeField] private GameObject underwaterVolume;


    // =========================================================
    // PARTICLE EFFECTS
    // =========================================================

    [Header("Particle Effects")]
    [SerializeField] private ParticleSystem bubbles;
    [SerializeField] private ParticleSystem splashEffect;


    // =========================================================
    // WATER SETTINGS
    // =========================================================

    [Header("Water Settings")]
    [SerializeField] private float waterOffset = 0f;


    // =========================================================
    // UNDERWATER FOG
    // =========================================================

    [Header("Underwater Fog")]
    [SerializeField]
    private Color underwaterFogColor = new Color(0.02f, 0.18f, 0.3f);

    [SerializeField] private float underwaterFogDensity = 0.015f;


    // =========================================================
    // DYNAMIC VIGNETTE
    // =========================================================

    [Header("Dynamic Vignette")]
    [SerializeField] private Light sunLight;
    [SerializeField] private float maxDepthForVignette = 30f;

    [SerializeField, Range(0f, 1f)]
    private float daytimeIntensity = 0.18f;

    [SerializeField, Range(0f, 1f)]
    private float nighttimeIntensity = 0.42f;

    [SerializeField, Range(0f, 1f)]
    private float depthBonus = 0.35f;

    [SerializeField] private float vignetteTransitionSpeed = 2f;


    // =========================================================
    // UNDERWATER AUDIO
    // =========================================================

    [Header("Audio Clips")]
    [SerializeField] private AudioClip surfaceAmbientClip;
    [SerializeField] private AudioClip underwaterAmbientClip;
    [SerializeField] private AudioClip enterWaterSplashClip;
    [SerializeField] private AudioClip exitWaterSplashClip;


    [Header("Audio Volumes & Crossfade")]
    [SerializeField, Range(0f, 1f)]
    private float surfaceVolume = 0.6f;

    [SerializeField, Range(0f, 1f)]
    private float underwaterAudioVolume = 0.8f;

    [SerializeField] private float fadeSpeed = 3.5f;


    [Header("Audio Low-Pass Filter")]
    [SerializeField] private float airCutoffFrequency = 22000f;
    [SerializeField] private float underwaterCutoffFrequency = 650f;
    [SerializeField] private float filterLerpSpeed = 6f;


    // =========================================================
    // PRIVATE VARIABLES
    // =========================================================

    private bool underwater;

    // Fog
    private bool originalFogEnabled;
    private Color originalFogColor;
    private FogMode originalFogMode;
    private float originalFogDensity;

    // Volume
    private Volume volume;
    private Vignette vignette;

    // Audio
    private AudioSource surfaceSource;
    private AudioSource underwaterSource;
    private AudioSource sfxSource;

    private AudioLowPassFilter audioFilter;
    private float originalFilterFrequency;
    private bool originalFilterEnabled;


    // =========================================================
    // START
    // =========================================================

    private void Start()
    {
        // Save original fog settings.
        originalFogEnabled = RenderSettings.fog;
        originalFogColor = RenderSettings.fogColor;
        originalFogMode = RenderSettings.fogMode;
        originalFogDensity = RenderSettings.fogDensity;

        // Get underwater Volume.
        if (underwaterVolume != null)
        {
            volume = underwaterVolume.GetComponent<Volume>();

            if (volume != null && volume.profile != null)
            {
                volume.profile.TryGet(out vignette);

                if (vignette != null)
                    vignette.intensity.overrideState = true;
            }
        }

        // Initialize audio.
        SetupAudio();

        // Initialize particle effects.
        if (bubbles != null)
        {
            bubbles.Stop(
                true,
                ParticleSystemStopBehavior.StopEmittingAndClear
            );
        }

        if (splashEffect != null)
        {
            splashEffect.Stop(
                true,
                ParticleSystemStopBehavior.StopEmittingAndClear
            );
        }

        // Detect initial camera position.
        underwater = IsBelowWater();

        ApplyUnderwaterEffects();
        UpdateAudio();
    }


    // =========================================================
    // UPDATE
    // =========================================================

    private void Update()
    {
        if (playerCamera == null || waterPlane == null)
            return;

        // Detect underwater state.
        bool belowWater = IsBelowWater();

        // Detect entering or exiting water.
        if (belowWater != underwater)
        {
            underwater = belowWater;

            ApplyUnderwaterEffects();
            PlaySplash();
            PlayWaterSound();
        }

        // Update dynamic vignette.
        if (underwater)
            UpdateVignette();

        // Update underwater audio.
        UpdateAudio();
    }


    // =========================================================
    // WATER DETECTION
    // =========================================================

    private bool IsBelowWater()
    {
        if (playerCamera == null || waterPlane == null)
            return false;

        return playerCamera.position.y <
               waterPlane.position.y + waterOffset;
    }


    // =========================================================
    // UNDERWATER VISUAL EFFECTS
    // =========================================================

    private void ApplyUnderwaterEffects()
    {
        // Enable or disable underwater Volume.
        if (underwaterVolume != null)
            underwaterVolume.SetActive(underwater);

        // Control bubbles.
        if (bubbles != null)
        {
            if (underwater)
                bubbles.Play();
            else
                bubbles.Stop();
        }

        // Control underwater fog.
        if (underwater)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = underwaterFogColor;
            RenderSettings.fogDensity = underwaterFogDensity;
        }
        else
        {
            RenderSettings.fog = originalFogEnabled;
            RenderSettings.fogMode = originalFogMode;
            RenderSettings.fogColor = originalFogColor;
            RenderSettings.fogDensity = originalFogDensity;
        }
    }


    // =========================================================
    // SPLASH PARTICLE EFFECT
    // =========================================================

    private void PlaySplash()
    {
        if (splashEffect == null)
            return;

        Vector3 splashPosition = new Vector3(
            playerCamera.position.x,
            waterPlane.position.y,
            playerCamera.position.z
        );

        splashEffect.transform.position = splashPosition;

        splashEffect.Stop(
            true,
            ParticleSystemStopBehavior.StopEmittingAndClear
        );

        splashEffect.Play();
    }


    // =========================================================
    // DYNAMIC VIGNETTE
    // =========================================================

    private void UpdateVignette()
    {
        if (vignette == null)
            return;

        // Calculate underwater depth.
        float depth = Mathf.Max(
            0f,
            waterPlane.position.y - playerCamera.position.y
        );

        float depthFactor = Mathf.Clamp01(
            depth / Mathf.Max(0.01f, maxDepthForVignette)
        );

        // Calculate daylight from directional light.
        float daylight = 1f;

        if (sunLight != null)
        {
            float sunElevation = Vector3.Dot(
                -sunLight.transform.forward,
                Vector3.up
            );

            daylight = Mathf.InverseLerp(
                -0.1f,
                0.25f,
                sunElevation
            );
        }

        float nighttime = 1f - daylight;

        // Calculate final vignette intensity.
        float targetIntensity = Mathf.Lerp(
            daytimeIntensity,
            nighttimeIntensity,
            nighttime
        ) + depthFactor * depthBonus;

        targetIntensity = Mathf.Clamp01(targetIntensity);

        // Smooth transition.
        vignette.intensity.value = Mathf.Lerp(
            vignette.intensity.value,
            targetIntensity,
            1f - Mathf.Exp(
                -vignetteTransitionSpeed * Time.deltaTime
            )
        );
    }


    // =========================================================
    // AUDIO INITIALIZATION
    // =========================================================

    private void SetupAudio()
    {
        // Reuse existing AudioSources where possible.
        AudioSource[] sources = GetComponents<AudioSource>();

        if (sources.Length > 0)
            surfaceSource = sources[0];
        else
            surfaceSource = gameObject.AddComponent<AudioSource>();

        if (sources.Length > 1)
            underwaterSource = sources[1];
        else
            underwaterSource = gameObject.AddComponent<AudioSource>();

        if (sources.Length > 2)
            sfxSource = sources[2];
        else
            sfxSource = gameObject.AddComponent<AudioSource>();

        // Surface ambient audio.
        surfaceSource.clip = surfaceAmbientClip;
        surfaceSource.loop = true;
        surfaceSource.volume = 0f;
        surfaceSource.spatialBlend = 0f;

        if (surfaceAmbientClip != null && !surfaceSource.isPlaying)
            surfaceSource.Play();

        // Underwater ambient audio.
        underwaterSource.clip = underwaterAmbientClip;
        underwaterSource.loop = true;
        underwaterSource.volume = 0f;
        underwaterSource.spatialBlend = 0f;

        if (underwaterAmbientClip != null && !underwaterSource.isPlaying)
            underwaterSource.Play();

        // Splash sound effects.
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f;

        // Attach Low-Pass Filter to the scene's AudioListener so all sounds (including guns) are muffled.
        AudioListener listener = FindFirstObjectByType<AudioListener>();
        GameObject filterTarget = listener != null
            ? listener.gameObject
            : (playerCamera != null ? playerCamera.gameObject : gameObject);

        audioFilter = filterTarget.GetComponent<AudioLowPassFilter>();

        if (audioFilter == null)
            audioFilter = filterTarget.AddComponent<AudioLowPassFilter>();

        originalFilterFrequency = audioFilter.cutoffFrequency;
        originalFilterEnabled = audioFilter.enabled;

        audioFilter.enabled = true;
        audioFilter.cutoffFrequency = airCutoffFrequency;
    }


    // =========================================================
    // AUDIO TRANSITIONS
    // =========================================================

    private void UpdateAudio()
    {
        if (surfaceSource != null)
        {
            float targetSurfaceVolume = underwater
                ? 0f
                : surfaceVolume;

            surfaceSource.volume = Mathf.MoveTowards(
                surfaceSource.volume,
                targetSurfaceVolume,
                fadeSpeed * Time.deltaTime
            );
        }

        if (underwaterSource != null)
        {
            float targetUnderwaterVolume = underwater
                ? underwaterAudioVolume
                : 0f;

            underwaterSource.volume = Mathf.MoveTowards(
                underwaterSource.volume,
                targetUnderwaterVolume,
                fadeSpeed * Time.deltaTime
            );
        }

        // Muffle audio while underwater.
        if (audioFilter != null)
        {
            float targetFrequency = underwater
                ? underwaterCutoffFrequency
                : airCutoffFrequency;

            audioFilter.cutoffFrequency = Mathf.Lerp(
                audioFilter.cutoffFrequency,
                targetFrequency,
                Time.deltaTime * filterLerpSpeed
            );
        }
    }


    // =========================================================
    // WATER TRANSITION SOUNDS
    // =========================================================

    private void PlayWaterSound()
    {
        if (sfxSource == null)
            return;

        if (underwater)
        {
            if (enterWaterSplashClip != null)
                sfxSource.PlayOneShot(enterWaterSplashClip);
        }
        else
        {
            if (exitWaterSplashClip != null)
                sfxSource.PlayOneShot(exitWaterSplashClip);
        }
    }


    // =========================================================
    // CLEANUP
    // =========================================================

    private void OnDisable()
    {
        // Restore original fog.
        RenderSettings.fog = originalFogEnabled;
        RenderSettings.fogMode = originalFogMode;
        RenderSettings.fogColor = originalFogColor;
        RenderSettings.fogDensity = originalFogDensity;

        // Restore original audio filter.
        if (audioFilter != null)
        {
            audioFilter.cutoffFrequency = originalFilterFrequency;
            audioFilter.enabled = originalFilterEnabled;
        }
    }
}