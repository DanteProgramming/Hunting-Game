using InfimaGames.LowPolyShooterPack;
using UnityEngine;

// Add this to the BULLET PREFAB that the pack's Weapon spawns (the one in its "Prefab Projectile" slot).
// No pack script is edited.
//
// THE PROBLEM: Weapon.Fire() aims the bullet at the crosshair only when its ray hits something. When the ray
// hits nothing (sky, horizon, open sea, or beyond 500 units) it aims at  camera.forward * 1000  measured from
// the world ORIGIN instead of from the camera. So the shot only goes the right way when the player stands
// near (0,0,0), and gets more wrong the farther from the origin the player is.
//
// THE FIX: Weapon spawns the bullet and THEN reads its forward direction to give it speed. A script's Awake()
// runs inside Instantiate(), so this one can correct the bullet's rotation before Weapon uses it.
public class ProjectileAim : MonoBehaviour
{
    [SerializeField] private float maxDistance = 500f;
    [Tooltip("Things the aiming ray can hit. The player and other bullets are always ignored.")]
    [SerializeField] private LayerMask aimMask = ~0;
    [Tooltip("Writes a Console line whenever the pack aimed more than 1 degree away from the crosshair. Tells you how wrong the pack's aim was.")]
    [SerializeField] private bool logCorrections = false;

    private static readonly RaycastHit[] hitBuffer = new RaycastHit[32];

    void Awake()
    {
        CharacterBehaviour player = PlayerRef.Player;
        if (player == null) return;

        // The camera the pack's weapon aims from. If it isn't the camera in use, fall back to the main camera.
        Camera cam = player.GetCameraWorld();
        if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
        if (cam == null) return;
        Transform camT = cam.transform;

        // Nothing hit: aim far away along the view direction, measured from the CAMERA (not the origin)
        Vector3 target = camT.position + camT.forward * 1000f;

        int count = Physics.RaycastNonAlloc(camT.position, camT.forward, hitBuffer, maxDistance,
            aimMask, QueryTriggerInteraction.Ignore);
        float closest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hitBuffer[i];
            if (hit.collider.transform.IsChildOf(player.transform)) continue;        // the player and its weapon
            if (hit.collider.GetComponentInParent<Projectile>() != null) continue;    // other bullets in flight
            if (hit.distance < closest)
            {
                closest = hit.distance;
                target = hit.point;
            }
        }

        Vector3 direction = target - transform.position;
        // Target behind the muzzle (looking at something very close): just shoot along the view
        if (direction.sqrMagnitude < 0.0001f || Vector3.Dot(direction, camT.forward) <= 0f)
            direction = camT.forward;

        Quaternion corrected = Quaternion.LookRotation(direction);

        if (logCorrections)
        {
            float off = Quaternion.Angle(transform.rotation, corrected);
            if (off > 1f)
                Debug.Log("ProjectileAim: the pack aimed " + off.ToString("F1") + " degrees away from the crosshair. Corrected.", this);
        }

        transform.rotation = corrected;
    }
}