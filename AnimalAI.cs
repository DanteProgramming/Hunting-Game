using UnityEngine;

public class AnimalAI : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 2f;
    public float rotationSpeed = 5f;

    [Header("Behavior Settings")]
    public float seekDistance = 10f;
    public float fleeDistance = 5f;
    public float avoidDistance = 3f;

    [Header("Spawning")]
    public SpawnManager spawnManager;

    private Transform playerTransform;
    private Rigidbody rb;
    private Vector3 targetPosition;
    private bool isFleeing = false;

    void Start()
    {
        rb = GetComponent<Rigidbody>();

        // Try to find player automatically
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
            playerTransform = playerObj.transform;

        // Set initial target position outside view
        targetPosition = transform.position + Random.insideUnitSphere * 5f;
    }

    void Update()
    {
        if (playerTransform == null) return;

        Vector3 directionToPlayer = playerTransform.position - transform.position;
        float distanceToPlayer = directionToPlayer.magnitude;

        // Basic AI behavior
        if (distanceToPlayer < fleeDistance)
        {
            isFleeing = true;
            FleeFromPlayer();
        }
        else if (distanceToPlayer < seekDistance)
        {
            isFleeing = false;
            SeekPlayer();
        }
        else
        {
            // Continue with random movement or target behavior
            if (Vector3.Distance(transform.position, targetPosition) < 1f)
            {
                // Set new random target position
                targetPosition = transform.position + Random.insideUnitSphere * 5f;
            }

            MoveTowardsTarget();
        }

        // Rotate towards movement direction
        if (rb.velocity.magnitude > 0.1f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation,
                                                Quaternion.LookRotation(rb.velocity),
                                                rotationSpeed * Time.deltaTime);
        }
    }

    void FleeFromPlayer()
    {
        Vector3 directionFromPlayer = transform.position - playerTransform.position;
        targetPosition = transform.position + directionFromPlayer.normalized * 5f;

        MoveTowardsTarget();
    }

    void SeekPlayer()
    {
        targetPosition = playerTransform.position;
        MoveTowardsTarget();
    }

    void MoveTowardsTarget()
    {
        Vector3 directionToTarget = targetPosition - transform.position;
        if (directionToTarget.magnitude > 0.1f)
        {
            rb.AddForce(directionToTarget.normalized * moveSpeed * Time.deltaTime, ForceMode.VelocityChange);
        }

        // Limit speed
        if (rb.velocity.magnitude > moveSpeed)
        {
            rb.velocity = rb.velocity.normalized * moveSpeed;
        }
    }

    void OnTriggerEnter(Collider other)
    {
        // If animal collides with player or other animals, adjust behavior
        if (other.CompareTag("Player"))
        {
            // Trigger flee behavior when touched by player
            isFleeing = true;
            FleeFromPlayer();
        }
    }
}