using System.Collections;
using System.Collections.Generic;
using InfimaGames.LowPolyShooterPack;
using UnityEngine;

// Keeps track of the pack's weapon WITHOUT changing any of the pack's scripts. It watches the
// equipped weapon's ammunition and does four things:
//   1. Spare ammunition (reserve): reloads take their bullets from it.
//   2. Gunshot noise: every shot alerts nearby animals.
//   3. A "Reserve" counter on the screen.
//   4. Console warnings that explain why a weapon isn't firing.
// Put ONE of these on any object in the scene (for example next to your GameManager).
public class WeaponTracker : MonoBehaviour
{
    public static WeaponTracker Instance { get; private set; }

    [Header("Reserve Ammunition")]
    [Tooltip("Spare bullets for each weapon at the start (not counting the loaded magazine).")]
    [SerializeField] private int startingReserve = 60;
    [Tooltip("Tick for unlimited spare ammunition (how the pack normally works).")]
    [SerializeField] private bool infiniteReserve = false;

    [Header("Gunshot")]
    [Tooltip("Animals within this distance hear every shot and react.")]
    [SerializeField] private float gunshotNoiseRadius = 60f;

    [Header("Reserve Counter")]
    [SerializeField] private bool showReserveCounter = true;
    [Tooltip("Text height as a fraction of screen height.")]
    [Range(0.02f, 0.08f)]
    [SerializeField] private float counterTextSize = 0.035f;
    [Tooltip("Distance from the bottom-right corner in pixels (x = from the right, y = from the bottom). Move it so it doesn't cover the pack's ammunition counter.")]
    [SerializeField] private Vector2 counterMargin = new Vector2(30f, 150f);

    [Header("Debug")]
    [Tooltip("Writes a line in the Console for every shot and reload. Use it to check that ammunition goes down.")]
    [SerializeField] private bool logShots = false;

    private readonly Dictionary<WeaponBehaviour, int> reserves = new Dictionary<WeaponBehaviour, int>();
    private WeaponBehaviour tracked;
    private int lastAmmo;
    private bool needBaseline;
    private GUIStyle style;

    public bool IsInfinite => infiniteReserve;

    // Spare ammunition of the weapon being held
    public int Reserve
    {
        get
        {
            int value;
            return tracked != null && reserves.TryGetValue(tracked, out value) ? value : 0;
        }
    }

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        StartCoroutine(CheckSetup());
    }

    void Update()
    {
        WeaponBehaviour weapon = PlayerRef.EquippedWeapon;
        if (weapon == null) return;

        // A different weapon (or the first one): give it a frame to finish its own setup before we read it
        if (weapon != tracked)
        {
            tracked = weapon;
            if (!reserves.ContainsKey(weapon)) reserves[weapon] = startingReserve;
            needBaseline = true;
            return;
        }
        if (needBaseline)
        {
            lastAmmo = weapon.GetAmmunitionCurrent();
            needBaseline = false;
            return;
        }

        int current = weapon.GetAmmunitionCurrent();

        if (current < lastAmmo)
            OnShot(lastAmmo - current, current);
        else if (current > lastAmmo)
            current = OnAmmunitionAdded(weapon, current - lastAmmo, current);

        lastAmmo = current;
    }

    // ------------------------------------------------------------------
    // Shots and reloads
    // ------------------------------------------------------------------
    private void OnShot(int bullets, int magazineNow)
    {
        Transform player = PlayerRef.PlayerTransform;
        if (player != null)
            AnimalAI.MakeNoise(player.position, gunshotNoiseRadius);

        if (logShots)
            Debug.Log("Shot fired. Magazine: " + magazineNow + " / " + tracked.GetAmmunitionTotal() +
                      "   Reserve: " + (infiniteReserve ? "unlimited" : Reserve.ToString()), this);
    }

    // The magazine just gained bullets (a reload). They have to come out of the reserve.
    private int OnAmmunitionAdded(WeaponBehaviour weapon, int added, int current)
    {
        if (infiniteReserve) return current;

        int reserve = reserves[weapon];
        int allowed = Mathf.Min(added, reserve);
        int excess = added - allowed;
        reserves[weapon] = reserve - allowed;

        // Not enough in the reserve: take the extra bullets back out.
        // (The pack's Weapon.FillAmmunition adds the amount it is given, so a negative amount removes bullets.)
        if (excess > 0)
        {
            weapon.FillAmmunition(-excess);
            current = weapon.GetAmmunitionCurrent();
        }

        if (logShots)
            Debug.Log("Reloaded +" + allowed + ". Magazine: " + current + " / " + weapon.GetAmmunitionTotal() +
                      "   Reserve left: " + reserves[weapon], this);

        return current;
    }

    // For shops and ammo pickups
    public void AddReserve(int amount)
    {
        WeaponBehaviour weapon = tracked != null ? tracked : PlayerRef.EquippedWeapon;
        if (weapon == null) return;

        if (!reserves.ContainsKey(weapon)) reserves[weapon] = startingReserve;
        reserves[weapon] += Mathf.Max(0, amount);
    }

    // ------------------------------------------------------------------
    // Setup checks: explain in the Console why shooting might not use ammunition
    // ------------------------------------------------------------------
    private IEnumerator CheckSetup()
    {
        yield return new WaitForSeconds(1f); // let the pack finish its own setup

        // Old shooting scripts fire their own bullets, which never use the pack weapon's ammunition
        foreach (MonoBehaviour mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            if (mb == null) continue;
            string typeName = mb.GetType().Name;
            if (typeName == "ClickManager" || typeName == "FirstPersonCameraScript" ||
                mb.GetType().FullName == "PlayerController.PlayerController")
            {
                Debug.LogWarning("WeaponTracker: the old script '" + typeName + "' is still on '" + mb.name +
                                 "'. It fires its own bullets that don't use the weapon's ammunition. Remove it.", mb);
            }
        }

        CharacterBehaviour player = PlayerRef.Player;
        if (player == null)
        {
            Debug.LogWarning("WeaponTracker: couldn't find the pack's player character. Is the pack's Game Mode in the scene?", this);
            yield break;
        }

        Camera worldCamera = player.GetCameraWorld();
        if (worldCamera == null)
        {
            Debug.LogWarning("WeaponTracker: the player has no World Camera, so its weapon can't fire.", this);
        }
        else
        {
            // After replacing the camera on the player prefab, these three must all point at the NEW camera
            if (!worldCamera.isActiveAndEnabled)
                Debug.LogWarning("WeaponTracker: the Character's 'Camera World' (" + worldCamera.name + ") is disabled. " +
                                 "It isn't the camera you look through, so bullets are aimed from the wrong place. " +
                                 "Drag your new camera into Character > Camera World.", worldCamera);
            else if (Camera.main != null && Camera.main != worldCamera)
                Debug.LogWarning("WeaponTracker: the Character's 'Camera World' (" + worldCamera.name + ") is not the main camera (" +
                                 Camera.main.name + "). Bullets are aimed from the wrong camera. " +
                                 "Drag the camera you look through into Character > Camera World (and delete the old one).", worldCamera);

            if (worldCamera.GetComponentInParent<CameraLook>() == null)
                Debug.LogWarning("WeaponTracker: no CameraLook script is on the Camera World (or above it), so the camera won't turn with the mouse.", worldCamera);
        }

        WeaponBehaviour weapon = PlayerRef.EquippedWeapon;
        if (weapon == null)
        {
            Debug.LogWarning("WeaponTracker: the player has no equipped weapon.", this);
            yield break;
        }

        WeaponAttachmentManagerBehaviour attachments = weapon.GetAttachmentManager();
        if (attachments == null || attachments.GetEquippedMuzzle() == null)
            Debug.LogWarning("WeaponTracker: weapon '" + weapon.name + "' has no Muzzle selected, so it can't fire. " +
                             "Check the Muzzle Array and Muzzle Index on its Weapon Attachment Manager.", weapon);
    }

    // ------------------------------------------------------------------
    // On-screen reserve counter
    // ------------------------------------------------------------------
    void OnGUI()
    {
        if (!showReserveCounter || tracked == null) return;

        if (style == null)
            style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerRight, fontStyle = FontStyle.Bold };
        style.fontSize = Mathf.RoundToInt(Screen.height * counterTextSize);

        string text = infiniteReserve ? "Reserve: INF" : "Reserve: " + Reserve;
        Color color = (!infiniteReserve && Reserve == 0) ? Color.red : Color.white;

        float height = style.fontSize * 1.4f;
        Rect rect = new Rect(Screen.width - 400f - counterMargin.x, Screen.height - height - counterMargin.y, 400f, height);

        style.normal.textColor = Color.black;
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, style);
        style.normal.textColor = color;
        GUI.Label(rect, text, style);
    }
}