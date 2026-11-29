using System.Collections.Generic;
using InfimaGames.LowPolyShooterPack;
using UnityEngine;

// Sounds for the beach island level:
//   - footsteps on sand and on wooden planks (it works out what you're standing on)
//   - wading in the shallows, a splash when you enter / leave deep water, and a swimming loop
//   - waves hitting the shore, played from the shoreline closest to the player
//   - an optional background sea loop
// Put ONE of these on an empty object in the beach island scene. No pack script is edited.
// It only plays sounds: it does not make the player float or swim.
public class BeachSoundManager : MonoBehaviour
{
    private enum Surface { Sand, Wood }

    // ------------------------------------------------------------------
    [Header("Footsteps")]
    [Tooltip("Footstep sounds on sand. A different one is picked at random for each step.")]
    [SerializeField] private AudioClip[] sandSteps;
    [Tooltip("Footstep sounds on wooden planks (docks, piers, boardwalks).")]
    [SerializeField] private AudioClip[] woodSteps;
    [Range(0f, 1f)]
    [SerializeField] private float stepVolume = 0.7f;
    [Tooltip("Random pitch change on every step so it doesn't sound repetitive. 0 = none.")]
    [Range(0f, 0.3f)]
    [SerializeField] private float pitchVariation = 0.08f;
    [Tooltip("How long each footstep sound plays, in seconds. Try 0.15–0.25 for a short footstep.")]
    [Range(0.05f, 1f)]
    [SerializeField] private float footstepClipDuration = 0.2f;
    [Tooltip("Distance the player walks between two footsteps (units). Smaller = faster steps.")]
    [SerializeField] private float walkStepDistance = 2.5f;
    [Tooltip("Same, but while running.")]
    [SerializeField] private float runStepDistance = 3.5f;
    [Tooltip("Volume of the thud when landing after a fall or jump. 0 = off.")]
    [Range(0f, 1f)]
    [SerializeField] private float landingVolume = 1f;
    [Tooltip("Silences the pack's own footstep sound (on its Movement script's AudioSource) so you don't hear two. Untick it if you lose other player sounds.")]
    [SerializeField] private bool muteBuiltInFootsteps = true;

    // ------------------------------------------------------------------
    [Header("Surface Detection")]
    [Tooltip("Anything with this Tag counts as wood. Add the tag first: Tag Manager > +.")]
    [SerializeField] private string woodTag = "Wood";
    [Tooltip("Or: anything (or a parent of it) whose NAME contains one of these words counts as wood, so you don't have to tag anything. Everything else counts as sand.")]
    [SerializeField] private string[] woodNameWords = { "wood", "plank", "dock", "pier", "boardwalk" };
    [Tooltip("What the ray under the player's feet can hit.")]
    [SerializeField] private LayerMask groundMask = ~0;

    // ------------------------------------------------------------------
    [Header("Water")]
    [Tooltip("Drag your sea / water surface here. Its height (Y) is used as the water level.")]
    [SerializeField] private Transform waterSurface;
    [Tooltip("Only used when no Water Surface is assigned: the height (Y) of the water.")]
    [SerializeField] private float waterLevel = 0f;
    [Tooltip("Swimming starts when this fraction of the player's body is under water (0.6 = about chest height).")]
    [Range(0.2f, 1f)]
    [SerializeField] private float swimBodyFraction = 0.6f;
    [Tooltip("Feet deeper under the surface than this count as wading in the shallows.")]
    [SerializeField] private float wadeMinDepth = 0.1f;
    [Tooltip("Footsteps in the shallows. If empty, the normal footsteps are used.")]
    [SerializeField] private AudioClip[] wadeSteps;
    [Tooltip("Played when the player goes into deep water.")]
    [SerializeField] private AudioClip[] splashIn;
    [Tooltip("Played when the player comes out of deep water.")]
    [SerializeField] private AudioClip[] splashOut;
    [Tooltip("Looping swimming sound. It fades in and out by itself.")]
    [SerializeField] private AudioClip swimLoop;
    [Range(0f, 1f)]
    [SerializeField] private float swimMovingVolume = 0.8f;
    [Tooltip("Quieter volume while treading water without moving.")]
    [Range(0f, 1f)]
    [SerializeField] private float swimIdleVolume = 0.3f;

    // ------------------------------------------------------------------
    [Header("Waves")]
    [Tooltip("Waves hitting the shore. One is picked at random each time.")]
    [SerializeField] private AudioClip[] waveClips;
    [Tooltip("Empty objects placed along the shoreline. Each wave plays from the one closest to the player, so it sounds like it comes from the sea. Leave empty to play waves all around the player instead.")]
    [SerializeField] private Transform[] shorePoints;
    [Tooltip("Seconds between waves (random between these two).")]
    [SerializeField] private float waveIntervalMin = 4f;
    [SerializeField] private float waveIntervalMax = 10f;
    [Range(0f, 1f)]
    [SerializeField] private float waveVolume = 0.9f;
    [Tooltip("Inside this distance a wave is at full volume.")]
    [SerializeField] private float waveMinDistance = 8f;
    [Tooltip("Beyond this distance a wave can't be heard.")]
    [SerializeField] private float waveMaxDistance = 80f;
    [Tooltip("OPTIONAL: a looping background sea sound.")]
    [SerializeField] private AudioClip oceanLoop;
    [Range(0f, 1f)]
    [SerializeField] private float oceanLoopVolume = 0.35f;

    // ------------------------------------------------------------------
    private Transform playerTransform;
    private Rigidbody body;
    private CapsuleCollider capsule;
    private bool warnedNoPlayerParts;

    private AudioSource footstepSource;
    private int footstepPlaybackVersion;
    private AudioSource swimSource;
    private AudioSource oceanSource;
    private AudioSource[] waveSources;
    private int nextWaveSource;
    private float nextWaveTime;

    private float stepDistanceWalked;
    private bool wasSwimming;
    private bool wasGrounded = true;
    private float airTime;

    private int lastSand = -1, lastWood = -1, lastWade = -1, lastWave = -1, lastSplashIn = -1, lastSplashOut = -1;

    private readonly RaycastHit[] hits = new RaycastHit[8];

    private float WaterLevelY => waterSurface != null ? waterSurface.position.y : waterLevel;

    // ------------------------------------------------------------------
    // Setup
    // ------------------------------------------------------------------
    void Awake()
    {
        footstepSource = CreateSource("Footsteps", 0f, false);

        swimSource = CreateSource("Swimming", 0f, true);
        swimSource.clip = swimLoop;
        swimSource.volume = 0f;

        oceanSource = CreateSource("Ocean Loop", 0f, true);
        if (oceanLoop != null)
        {
            oceanSource.clip = oceanLoop;
            oceanSource.volume = oceanLoopVolume;
            oceanSource.Play();
        }

        // A few sources taken in turns, so waves can overlap
        waveSources = new AudioSource[4];
        for (int i = 0; i < waveSources.Length; i++)
        {
            waveSources[i] = CreateSource("Wave " + (i + 1), 1f, false);
            waveSources[i].rolloffMode = AudioRolloffMode.Logarithmic;
            waveSources[i].minDistance = waveMinDistance;
            waveSources[i].maxDistance = waveMaxDistance;
        }

        nextWaveTime = Time.time + Random.Range(1f, 3f);
    }

    void Start()
    {
        // Tell the developer about anything they forgot to assign
        List<string> missing = new List<string>();
        if (IsEmpty(sandSteps)) missing.Add("sand footsteps");
        if (IsEmpty(woodSteps)) missing.Add("wood footsteps");
        if (IsEmpty(splashIn) && IsEmpty(splashOut)) missing.Add("splashes");
        if (swimLoop == null) missing.Add("swim loop");
        if (IsEmpty(waveClips)) missing.Add("waves");
        if (missing.Count > 0)
            Debug.LogWarning("BeachSoundManager: nothing assigned for: " + string.Join(", ", missing) + ".", this);
    }

    private AudioSource CreateSource(string childName, float spatialBlend, bool loop)
    {
        GameObject go = new GameObject(childName);
        go.transform.SetParent(transform, false);
        AudioSource source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = spatialBlend;
        return source;
    }

    // The pack's game mode creates the player at startup, so we look it up lazily
    private bool FindPlayer()
    {
        if (playerTransform != null) return true;

        CharacterBehaviour player = PlayerRef.Player;
        if (player == null) return false;

        Rigidbody rb = player.GetComponent<Rigidbody>();
        CapsuleCollider cap = player.GetComponent<CapsuleCollider>();
        if (rb == null || cap == null)
        {
            if (!warnedNoPlayerParts)
            {
                Debug.LogWarning("BeachSoundManager: the player needs a Rigidbody and a CapsuleCollider (the pack's player has both).", this);
                warnedNoPlayerParts = true;
            }
            return false;
        }

        body = rb;
        capsule = cap;
        playerTransform = player.transform;

        if (muteBuiltInFootsteps)
        {
            Movement movement = player.GetComponent<Movement>();
            if (movement != null)
            {
                AudioSource packSource = movement.GetComponent<AudioSource>();
                if (packSource != null) packSource.mute = true;
            }
        }
        return true;
    }

    // ------------------------------------------------------------------
    // Every frame
    // ------------------------------------------------------------------
    void Update()
    {
        UpdateWaves();

        if (!FindPlayer()) return;

        Vector3 velocity = body.linearVelocity;
        float speed = new Vector2(velocity.x, velocity.z).magnitude;
        bool running = PlayerRef.IsRunning;

        Bounds bounds = capsule.bounds;
        float depth = WaterLevelY - bounds.min.y;                    // how far the feet are under the surface
        bool swimming = depth >= bounds.size.y * swimBodyFraction;
        bool wading = !swimming && depth > wadeMinDepth;

        Collider ground;
        bool grounded = GetGround(bounds, out ground);

        // Splash when going into / coming out of deep water
        if (swimming != wasSwimming)
        {
            AudioClip splash = swimming ? Pick(splashIn, ref lastSplashIn) : Pick(splashOut, ref lastSplashOut);
            PlayStepClip(splash, 1f);
            wasSwimming = swimming;
        }
        UpdateSwimLoop(swimming, speed);

        // Landing thud after a fall or jump
        if (grounded)
        {
            if (!wasGrounded && airTime > 0.25f && !swimming && landingVolume > 0f)
                PlayFootstep(ground, wading, landingVolume);
            airTime = 0f;
        }
        else
        {
            airTime += Time.deltaTime;
        }
        wasGrounded = grounded;

        // Footsteps: one every few units walked, so they follow the real speed
        if (grounded && !swimming && speed > 0.5f)
        {
            stepDistanceWalked += speed * Time.deltaTime;
            float needed = running ? runStepDistance : walkStepDistance;
            if (stepDistanceWalked >= needed)
            {
                stepDistanceWalked = 0f;
                PlayFootstep(ground, wading, stepVolume);
            }
        }
        else if (speed <= 0.5f)
        {
            // Standing still: the first step after starting to walk comes quickly
            stepDistanceWalked = walkStepDistance * 0.6f;
        }
    }

    // ------------------------------------------------------------------
    // Footsteps
    // ------------------------------------------------------------------
    private void PlayFootstep(Collider ground, bool wading, float volume)
    {
        AudioClip clip;
        if (wading && !IsEmpty(wadeSteps))
            clip = Pick(wadeSteps, ref lastWade);
        else if (GetSurface(ground) == Surface.Wood)
            clip = Pick(woodSteps, ref lastWood);
        else
            clip = Pick(sandSteps, ref lastSand);

        PlayFootstepClip(clip, volume);
    }

    // Full-length playback is kept for splashes and other non-footstep sounds.
    private void PlayStepClip(AudioClip clip, float volume)
    {
        if (clip == null) return;
        footstepSource.pitch = 1f;
        footstepSource.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    // Footsteps use a short, configurable slice of the selected clip.
    private void PlayFootstepClip(AudioClip clip, float volume)
    {
        if (clip == null) return;

        // The version check prevents an older coroutine from stopping a newer step.
        footstepPlaybackVersion++;
        int thisPlayback = footstepPlaybackVersion;

        footstepSource.Stop();
        footstepSource.clip = clip;
        footstepSource.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        footstepSource.volume = Mathf.Clamp01(volume);
        footstepSource.time = 0f;
        footstepSource.Play();

        StartCoroutine(StopFootstepAfterDuration(thisPlayback));
    }

    private System.Collections.IEnumerator StopFootstepAfterDuration(int playbackVersion)
    {
        yield return new WaitForSeconds(footstepClipDuration);

        if (playbackVersion == footstepPlaybackVersion && footstepSource != null)
            footstepSource.Stop();
    }

    // Shoots a ray down from the middle of the player to find what they're standing on
    private bool GetGround(Bounds bounds, out Collider ground)
    {
        ground = null;
        float distance = bounds.extents.y + 0.3f; // down to the feet, plus a little leeway
        int count = Physics.RaycastNonAlloc(bounds.center, Vector3.down, hits, distance,
            groundMask, QueryTriggerInteraction.Ignore);

        float best = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            Collider c = hits[i].collider;
            if (c.transform.IsChildOf(playerTransform)) continue; // the player's own colliders
            if (hits[i].distance < best)
            {
                best = hits[i].distance;
                ground = c;
            }
        }
        return ground != null;
    }

    private Surface GetSurface(Collider ground)
    {
        if (ground == null) return Surface.Sand;

        // Check the collider object and every parent. Often the collider is on
        // a child while the Wood tag is assigned to the main platform object.
        Transform t = ground.transform;
        while (t != null)
        {
            if (!string.IsNullOrEmpty(woodTag) && t.tag == woodTag)
                return Surface.Wood;

            string lowerName = t.name.ToLowerInvariant();
            if (woodNameWords != null)
            {
                foreach (string word in woodNameWords)
                    if (!string.IsNullOrEmpty(word) && lowerName.Contains(word.ToLowerInvariant()))
                        return Surface.Wood;
            }

            t = t.parent;
        }

        return Surface.Sand;
    }

    // ------------------------------------------------------------------
    // Swimming
    // ------------------------------------------------------------------
    private void UpdateSwimLoop(bool swimming, float speed)
    {
        if (swimLoop == null) return;

        float target = swimming ? (speed > 0.5f ? swimMovingVolume : swimIdleVolume) : 0f;
        swimSource.volume = Mathf.MoveTowards(swimSource.volume, target, 3f * Time.deltaTime);

        if (target > 0f && !swimSource.isPlaying) swimSource.Play();
        else if (target <= 0f && swimSource.volume <= 0.001f && swimSource.isPlaying) swimSource.Stop();
    }

    // ------------------------------------------------------------------
    // Waves
    // ------------------------------------------------------------------
    private void UpdateWaves()
    {
        if (IsEmpty(waveClips) || Time.time < nextWaveTime) return;
        nextWaveTime = Time.time + Random.Range(waveIntervalMin, Mathf.Max(waveIntervalMin, waveIntervalMax));

        AudioClip clip = Pick(waveClips, ref lastWave);
        if (clip == null) return;

        AudioSource source = waveSources[nextWaveSource];
        nextWaveSource = (nextWaveSource + 1) % waveSources.Length;

        Transform shore = NearestShorePoint();
        if (shore != null)
        {
            source.transform.position = shore.position;
            source.spatialBlend = 1f; // heard coming from the shoreline
        }
        else
        {
            source.spatialBlend = 0f; // no shore points: a plain sound around the player
        }

        source.clip = clip;
        source.volume = waveVolume * Random.Range(0.85f, 1f);
        source.pitch = Random.Range(0.95f, 1.05f);
        source.Play();
    }

    private Transform NearestShorePoint()
    {
        if (shorePoints == null || shorePoints.Length == 0) return null;

        Transform reference = playerTransform;
        if (reference == null && Camera.main != null) reference = Camera.main.transform;

        Transform best = null;
        float bestDistance = float.PositiveInfinity;
        foreach (Transform point in shorePoints)
        {
            if (point == null) continue;
            if (reference == null) return point;

            float d = (point.position - reference.position).sqrMagnitude;
            if (d < bestDistance)
            {
                bestDistance = d;
                best = point;
            }
        }
        return best;
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------
    private static bool IsEmpty(AudioClip[] clips)
    {
        return clips == null || clips.Length == 0;
    }

    // A random clip that isn't the same as the last one played
    private static AudioClip Pick(AudioClip[] clips, ref int lastIndex)
    {
        if (IsEmpty(clips)) return null;
        if (clips.Length == 1)
        {
            lastIndex = 0;
            return clips[0];
        }

        int index;
        do { index = Random.Range(0, clips.Length); } while (index == lastIndex);
        lastIndex = index;
        return clips[index];
    }

    // Select the object in the Scene view: shows the water level (blue) and the shore points (cyan)
    void OnDrawGizmosSelected()
    {
        float y = waterSurface != null ? waterSurface.position.y : waterLevel;
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.8f);
        Gizmos.DrawWireCube(new Vector3(transform.position.x, y, transform.position.z), new Vector3(30f, 0f, 30f));

        if (shorePoints == null) return;
        Gizmos.color = Color.cyan;
        foreach (Transform point in shorePoints)
            if (point != null) Gizmos.DrawWireSphere(point.position, 1.5f);
    }
}