using UnityEngine;

// You don't need to add this to your bullet prefab yourself.
// FirstPersonCameraScript adds it automatically when a bullet is fired.
// (You can still add it manually if you want to tweak things.)
public class Bullet : MonoBehaviour
{
    private Vector3 direction;
    private float speed;
    private Transform ignoreRoot;
    private LayerMask hitMask = ~0;

    // Shared buffer so we don't allocate every frame
    private static readonly RaycastHit[] hitBuffer = new RaycastHit[16];

    public void Init(Vector3 travelDirection, float bulletSpeed, float lifetime,
                     Transform ownerRoot, LayerMask mask)
    {
        direction = travelDirection.normalized;
        speed = bulletSpeed;
        ignoreRoot = ownerRoot;
        hitMask = mask;

        // If the prefab has a Rigidbody, stop physics from fighting our movement
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.useGravity = false;
            rb.isKinematic = true;
        }

        // Disappear after a little while
        Destroy(gameObject, lifetime);
    }

    private void Update()
    {
        float step = speed * Time.deltaTime;

        // Raycast along this frame's movement so fast bullets can't tunnel through thin walls
        int count = Physics.RaycastNonAlloc(transform.position, direction, hitBuffer, step,
            hitMask, QueryTriggerInteraction.Ignore);

        float closest = float.PositiveInfinity;
        int closestIndex = -1;
        for (int i = 0; i < count; i++)
        {
            Transform t = hitBuffer[i].collider.transform;
            if (t.IsChildOf(transform)) continue;                       // our own colliders
            if (ignoreRoot != null && t.IsChildOf(ignoreRoot)) continue; // the shooter
            if (hitBuffer[i].distance < closest)
            {
                closest = hitBuffer[i].distance;
                closestIndex = i;
            }
        }

        if (closestIndex >= 0)
        {
            RaycastHit hit = hitBuffer[closestIndex];
            transform.position = hit.point;

            // Optional hook: any script on the hit object (or a parent of it) with a method named
            // OnBulletHit(RaycastHit hit) will be called (nothing happens if there isn't one).
            hit.collider.SendMessageUpwards("OnBulletHit", hit, SendMessageOptions.DontRequireReceiver);

            Destroy(gameObject);
            return;
        }

        transform.position += direction * step;
    }
}
