using UnityEngine;

// Owns all the bullet logic. FirstPersonCameraScript calls FireBullet() when you left-click.
// Put this on any object in the scene (e.g. your Player) and drag your bullet prefab into it.
public class ClickManager : MonoBehaviour
{
    [Header("Bullet Settings")]
    [Tooltip("Drag your bullet prefab here.")]
    [SerializeField] private GameObject bulletPrefab;
    [Tooltip("Optional: an empty object at the tip of the barrel. If empty, bullets spawn just in front of the camera.")]
    [SerializeField] private Transform muzzlePoint;
    [Tooltip("Bullet speed in units per second.")]
    [SerializeField] private float bulletSpeed = 80f;
    [Tooltip("Seconds before the bullet is destroyed if it hasn't hit anything.")]
    [SerializeField] private float bulletLifetime = 3f;
    [Tooltip("Rotate the bullet model if it doesn't point along its forward (Z) axis. E.g. a capsule lying along Y needs (90, 0, 0).")]
    [SerializeField] private Vector3 bulletRotationOffset = Vector3.zero;
    [Tooltip("Spawn distance in front of the camera when no Muzzle Point is assigned.")]
    [SerializeField] private float fallbackSpawnDistance = 0.6f;
    [Tooltip("What bullets can hit (and what the crosshair aim-check sees).")]
    [SerializeField] private LayerMask bulletHitMask = ~0;

    [Tooltip("Animals within this distance hear the gunshot and react.")]
    [SerializeField] private float gunshotNoiseRadius = 60f;

    [Header("Effects")]
    [Tooltip("Drag your particle effect here. Works with a prefab from the Project window (spawned each shot) OR an object that's already on the gun in the scene (replayed each shot).")]
    [SerializeField] private GameObject muzzleFlashEffect;
    [Tooltip("Rotate the effect if it points the wrong way. Particle effects normally emit along forward (Z).")]
    [SerializeField] private Vector3 effectRotationOffset = Vector3.zero;
    [Tooltip("Size multiplier for a spawned (prefab) effect. Raise this if the flash looks too small.")]
    [SerializeField] private float effectScale = 1f;
    [Tooltip("Seconds before a spawned (prefab) effect is cleaned up.")]
    [SerializeField] private float effectLifetime = 2f;

    [Header("Ammo")]
    [Tooltip("Bullets the gun holds before it needs a reload.")]
    [SerializeField] private int magazineSize = 12;
    [Tooltip("Extra bullets carried (not loaded in the gun) at the start.")]
    [SerializeField] private int startingReserveAmmo = 60;
    [SerializeField] private KeyCode reloadKey = KeyCode.R;
    [Tooltip("Seconds a reload takes. You can't shoot while reloading.")]
    [SerializeField] private float reloadTime = 1.5f;
    [Tooltip("ON = reload automatically when the magazine runs dry (if there's reserve ammo). OFF = the player must press the reload key.")]
    [SerializeField] private bool autoReloadWhenEmpty = false;

    [Header("Ammo Sounds")]
    [Tooltip("Played when you click with an empty gun. Drag your out-of-ammo .wav here.")]
    [SerializeField] private AudioClip outOfAmmoSound;
    [Range(0f, 1f)]
    [SerializeField] private float outOfAmmoVolume = 1f;
    [Tooltip("Minimum seconds between empty clicks (stops it machine-gunning in automatic fire).")]
    [SerializeField] private float emptyClickInterval = 0.3f;
    [Tooltip("Optional: played when a reload starts.")]
    [SerializeField] private AudioClip reloadSound;

    [Header("Ammo HUD")]
    [SerializeField] private bool showAmmoHUD = true;
    [Tooltip("Text height as a fraction of screen height.")]
    [Range(0.02f, 0.1f)]
    [SerializeField] private float hudTextSize = 0.05f;
    [Tooltip("Distance from the bottom-right corner, in pixels.")]
    [SerializeField] private float hudMargin = 30f;

    [Header("Audio")]
    [Tooltip("Drag your gunshot sound here.")]
    [SerializeField] private AudioClip gunshotSound;
    [Range(0f, 1f)]
    [SerializeField] private float gunshotVolume = 1f;
    [Tooltip("Random pitch change per shot so rapid fire doesn't sound robotic. 0 = none.")]
    [Range(0f, 0.3f)]
    [SerializeField] private float pitchVariation = 0.05f;
    [Tooltip("Optional. If empty, one is created automatically.")]
    [SerializeField] private AudioSource audioSource;

    // Ammo state
    private int currentAmmo;
    private int reserveAmmo;
    private bool isReloading;
    private float reloadEndTime;
    private float nextEmptyClickTime;
    private GUIStyle hudStyle;

    // Read-only access for other scripts (e.g. a Canvas UI later)
    public int CurrentAmmo => currentAmmo;
    public int ReserveAmmo => reserveAmmo;
    public int MagazineSize => magazineSize;
    public bool IsReloading => isReloading;

    private bool flashIsSceneObject;
    private ParticleSystem[] flashSystems;

    private readonly RaycastHit[] aimHits = new RaycastHit[16];

    void Awake()
    {
        currentAmmo = magazineSize;
        reserveAmmo = startingReserveAmmo;

        // Make sure we have an AudioSource for the gunshot
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f; // 2D sound: always full volume, since the gun is held by the player

        // If the effect is an object already in the scene (not a prefab asset), prepare it for replaying
        if (muzzleFlashEffect != null && muzzleFlashEffect.scene.IsValid())
        {
            flashIsSceneObject = true;
            flashSystems = muzzleFlashEffect.GetComponentsInChildren<ParticleSystem>(true);
            foreach (ParticleSystem ps in flashSystems)
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystem.MainModule main = ps.main;
                main.loop = false;          // play once per shot instead of looping forever
                main.playOnAwake = false;
            }
        }
    }

    void Update()
    {
        // Finish a reload that's in progress
        if (isReloading && Time.time >= reloadEndTime)
            FinishReload();

        if (Cursor.lockState == CursorLockMode.Locked && !GameManager.PlayerInputBlocked && Input.GetKeyDown(reloadKey))
            StartReload();
    }

    // ------------------------------------------------------------------
    // AMMO
    // ------------------------------------------------------------------
    public void StartReload()
    {
        if (isReloading) return;
        if (currentAmmo >= magazineSize) return; // already full
        if (reserveAmmo <= 0) return;            // nothing to reload with

        isReloading = true;
        reloadEndTime = Time.time + reloadTime;

        if (reloadSound != null && audioSource != null)
        {
            audioSource.pitch = 1f;
            audioSource.PlayOneShot(reloadSound);
        }
    }

    private void FinishReload()
    {
        isReloading = false;
        int needed = magazineSize - currentAmmo;
        int taken = Mathf.Min(needed, reserveAmmo);
        currentAmmo += taken;
        reserveAmmo -= taken;
    }

    // For ammo pickups: ClickManager.AddReserveAmmo(30);
    public void AddReserveAmmo(int amount)
    {
        reserveAmmo += Mathf.Max(0, amount);
    }

    private void PlayOutOfAmmoClick()
    {
        if (Time.time < nextEmptyClickTime) return;
        nextEmptyClickTime = Time.time + emptyClickInterval;

        if (outOfAmmoSound == null || audioSource == null) return;
        audioSource.pitch = 1f;
        audioSource.PlayOneShot(outOfAmmoSound, outOfAmmoVolume);
    }

    void OnGUI()
    {
        if (!showAmmoHUD) return;

        if (hudStyle == null)
        {
            hudStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.LowerRight,
                fontStyle = FontStyle.Bold,
                wordWrap = false
            };
        }

        int bigSize = Mathf.RoundToInt(Screen.height * hudTextSize);
        int smallSize = Mathf.RoundToInt(bigSize * 0.5f);
        float width = 500f;

        // Main counter: loaded / reserve
        Color mainColor = Color.white;
        if (currentAmmo <= 0) mainColor = Color.red;
        else if (currentAmmo <= Mathf.CeilToInt(magazineSize * 0.25f)) mainColor = Color.yellow;

        hudStyle.fontSize = bigSize;
        Rect mainRect = new Rect(Screen.width - width - hudMargin,
            Screen.height - bigSize * 1.3f - hudMargin, width, bigSize * 1.3f);
        DrawShadowLabel(mainRect, currentAmmo + " / " + reserveAmmo, mainColor);

        // Status line above it
        string status = "";
        if (isReloading) status = "RELOADING...";
        else if (currentAmmo <= 0) status = reserveAmmo > 0 ? "PRESS " + reloadKey + " TO RELOAD" : "OUT OF AMMO";

        if (status.Length > 0)
        {
            hudStyle.fontSize = smallSize;
            Rect statusRect = new Rect(mainRect.x, mainRect.y - smallSize * 1.4f, width, smallSize * 1.4f);
            DrawShadowLabel(statusRect, status, isReloading ? Color.white : Color.red);
        }
    }

    private void DrawShadowLabel(Rect rect, string text, Color color)
    {
        hudStyle.normal.textColor = Color.black;
        GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), text, hudStyle);
        hudStyle.normal.textColor = color;
        GUI.Label(rect, text, hudStyle);
    }

    private void PlayGunshot()
    {
        if (gunshotSound == null || audioSource == null) return;

        audioSource.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        // PlayOneShot lets rapid shots overlap instead of cutting each other off
        audioSource.PlayOneShot(gunshotSound, gunshotVolume);
    }

    private void PlayMuzzleFlash(Vector3 position, Vector3 direction, Transform followTarget)
    {
        if (muzzleFlashEffect == null) return;

        if (flashIsSceneObject)
        {
            if (!muzzleFlashEffect.activeSelf) muzzleFlashEffect.SetActive(true);
            foreach (ParticleSystem ps in flashSystems)
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.Play();
            }
        }
        else
        {
            // Spawn a fresh copy at the muzzle, pointing the way the bullet is going.
            // It follows the camera (normal scale) instead of the muzzle point, because a
            // scaled-down gun model would shrink the particles to nothing (lights don't shrink).
            Quaternion rot = Quaternion.LookRotation(direction) * Quaternion.Euler(effectRotationOffset);
            GameObject fx = Instantiate(muzzleFlashEffect, position, rot, followTarget);
            fx.transform.localScale = Vector3.one * effectScale;
            foreach (ParticleSystem ps in fx.GetComponentsInChildren<ParticleSystem>())
                ps.Play();
            Destroy(fx, effectLifetime);
        }
    }

    // aimOrigin = the camera's transform. Bullets travel toward what the crosshair points at.
    // Returns true if a bullet was actually fired (false = reloading or out of ammo).
    public bool FireBullet(Transform aimOrigin)
    {
        if (isReloading) return false;

        if (currentAmmo <= 0)
        {
            PlayOutOfAmmoClick();
            if (autoReloadWhenEmpty) StartReload();
            return false;
        }

        if (bulletPrefab == null)
        {
            Debug.LogWarning("ClickManager: No bullet prefab assigned.");
            return false;
        }
        if (aimOrigin == null) return false;

        currentAmmo--;
        PlayGunshot();
        AnimalAI.MakeNoise(aimOrigin.position, gunshotNoiseRadius);

        // Everything under this root (player, camera, gun) is ignored by aiming and bullet hits
        Transform shooterRoot = aimOrigin.root;

        Vector3 camPos = aimOrigin.position;
        Vector3 camForward = aimOrigin.forward;

        Vector3 spawnPos = muzzlePoint != null
            ? muzzlePoint.position
            : camPos + camForward * fallbackSpawnDistance;

        // Find what the crosshair points at so the bullet flies to that exact spot,
        // even if the muzzle is off to the side of the screen center.
        const float maxAimDistance = 500f;
        Vector3 aimPoint = camPos + camForward * maxAimDistance;
        int count = Physics.RaycastNonAlloc(camPos, camForward, aimHits, maxAimDistance,
            bulletHitMask, QueryTriggerInteraction.Ignore);
        float closest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            if (aimHits[i].collider.transform.IsChildOf(shooterRoot)) continue;
            if (aimHits[i].distance < closest) closest = aimHits[i].distance;
        }
        if (closest < float.PositiveInfinity)
            aimPoint = camPos + camForward * closest;

        Vector3 direction = aimPoint - spawnPos;
        // Safety: if the target is behind/too close to the muzzle, shoot straight ahead
        if (direction.sqrMagnitude < 0.01f || Vector3.Dot(direction, camForward) <= 0f)
            direction = camForward;
        direction.Normalize();

        GameObject bulletObj = Instantiate(bulletPrefab, spawnPos,
            Quaternion.LookRotation(direction) * Quaternion.Euler(bulletRotationOffset));

        Bullet bullet = bulletObj.GetComponent<Bullet>();
        if (bullet == null) bullet = bulletObj.AddComponent<Bullet>();
        bullet.Init(direction, bulletSpeed, bulletLifetime, shooterRoot, bulletHitMask);

        PlayMuzzleFlash(spawnPos, direction, aimOrigin);

        // Just fired the last bullet
        if (currentAmmo <= 0 && autoReloadWhenEmpty)
            StartReload();

        return true;
    }
}