using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Spawns animals around an island. Put one on an empty object in each island scene.
// Animals are placed by raycasting DOWN onto the terrain, then snapped to the NavMesh.
// Needs: a baked NavMesh, and animal prefabs that have AnimalAI.
public class AnimalSpawner : MonoBehaviour
{
    [System.Serializable]
    public class SpawnEntry
    {
        [Tooltip("An animal prefab with AnimalAI (it also needs a NavMeshAgent and a Collider).")]
        public GameObject prefab;
        [Tooltip("How many of this animal should be alive at once.")]
        public int maxAlive = 5;
    }

    [Header("Area")]
    [Tooltip("Centre of the spawn area. Leave empty to use this object.")]
    [SerializeField] private Transform center;
    [SerializeField] private float radius = 80f;
    [Tooltip("What the downward ray can land on. Set this to your Terrain layer so it ignores trees, animals and the player.")]
    [SerializeField] private LayerMask groundMask = ~0;
    [Tooltip("The ray starts this far above the centre. Must be higher than your tallest hill.")]
    [SerializeField] private float rayStartHeight = 200f;

    [Header("Animals")]
    [SerializeField] private SpawnEntry[] animals;
    [Tooltip("Fill every species up to its max when the scene starts.")]
    [SerializeField] private bool fillAtStart = true;

    [Header("Respawning")]
    [Tooltip("Every this many seconds, each species that is below its max gets one new animal.")]
    [SerializeField] private float respawnInterval = 20f;
    [SerializeField] private float minDistanceFromPlayer = 25f;
    [Tooltip("Don't spawn animals where the player can see them appear.")]
    [SerializeField] private bool spawnOutOfSight = true;
    [Tooltip("How many random spots to try before giving up on a spawn.")]
    [SerializeField] private int attemptsPerSpawn = 20;

    private readonly List<List<AnimalAI>> alive = new List<List<AnimalAI>>();
    private Transform player;
    private float nextRespawn;

    void Start()
    {
        if (center == null) center = transform;

        PlayerController.PlayerController pc = FindFirstObjectByType<PlayerController.PlayerController>();
        if (pc != null) player = pc.transform;

        for (int i = 0; i < animals.Length; i++)
            alive.Add(new List<AnimalAI>());

        if (fillAtStart)
        {
            for (int i = 0; i < animals.Length; i++)
                while (alive[i].Count < animals[i].maxAlive)
                    if (!TrySpawn(i)) break;
        }

        nextRespawn = Time.time + respawnInterval;
    }

    void Update()
    {
        if (Time.time < nextRespawn) return;
        nextRespawn = Time.time + respawnInterval;

        for (int i = 0; i < animals.Length; i++)
        {
            alive[i].RemoveAll(a => a == null); // animals that despawned
            if (alive[i].Count < animals[i].maxAlive)
                TrySpawn(i);
        }
    }

    private bool TrySpawn(int index)
    {
        SpawnEntry entry = animals[index];
        if (entry.prefab == null) return false;

        for (int attempt = 0; attempt < attemptsPerSpawn; attempt++)
        {
            // Random spot in the circle, then shoot a ray down from high above it
            Vector2 offset = Random.insideUnitCircle * radius;
            Vector3 top = center.position + new Vector3(offset.x, rayStartHeight, offset.y);

            if (!Physics.Raycast(top, Vector3.down, out RaycastHit hit, rayStartHeight * 2f,
                    groundMask, QueryTriggerInteraction.Ignore))
                continue;

            // Make sure animals can actually walk there
            if (!NavMesh.SamplePosition(hit.point, out NavMeshHit nav, 3f, NavMesh.AllAreas))
                continue;

            if (!IsGoodSpot(nav.position)) continue;

            GameObject go = Instantiate(entry.prefab, nav.position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            AnimalAI ai = go.GetComponent<AnimalAI>();
            if (ai == null)
            {
                Debug.LogWarning("AnimalSpawner: prefab " + entry.prefab.name + " has no AnimalAI.", this);
                Destroy(go);
                return false;
            }

            ai.Died += OnAnimalDied;
            alive[index].Add(ai);
            return true;
        }
        return false;
    }

    private bool IsGoodSpot(Vector3 pos)
    {
        if (player != null)
        {
            Vector3 a = pos; a.y = 0f;
            Vector3 b = player.position; b.y = 0f;
            if (Vector3.Distance(a, b) < minDistanceFromPlayer) return false;
        }

        if (spawnOutOfSight)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 v = cam.WorldToViewportPoint(pos + Vector3.up);
                if (v.z > 0f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f) return false; // on screen
            }
        }
        return true;
    }

    // A killed animal frees up its slot so a new one can spawn later
    private void OnAnimalDied(AnimalAI ai)
    {
        foreach (List<AnimalAI> list in alive) list.Remove(ai);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(center != null ? center.position : transform.position, radius);
    }
}