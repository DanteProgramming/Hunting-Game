using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// One script for EVERY animal. The differences between animals come from the AnimalData file you assign.
// Needs: a NavMesh baked on your terrain, and a Collider on the animal (so bullets can hit it).
// Optional Animator parameters: Speed (float), Attack (trigger), Die (trigger).
[RequireComponent(typeof(NavMeshAgent))]
public class AnimalAI : MonoBehaviour
{
    public enum State { Idle, Wander, Alert, Flee, Chase, Attack, Dead }

    [Header("Setup")]
    [Tooltip("This animal's stats. Create one via Assets > Create > Wild Tide > Animal Data.")]
    [SerializeField] private AnimalData data;
    [Tooltip("Damage one bullet does to this animal.")]
    [SerializeField] private float bulletDamage = 50f;
    [Tooltip("Seconds a dead animal stays in the world (only used when the data has no Carcass Prefab).")]
    [SerializeField] private float despawnDelay = 120f;

    [Header("Live Values (for debugging)")]
    [SerializeField] private State state = State.Idle;
    [SerializeField] private float health;

    public event System.Action<AnimalAI> Died;
    public State CurrentState => state;
    public bool IsDead => state == State.Dead;
    public AnimalData Data => data;

    private NavMeshAgent agent;
    private Animator animator;
    private PlayerController.PlayerController player;
    private readonly HashSet<string> animatorParams = new HashSet<string>();

    private Vector3 homePosition;
    private Vector3 lastThreatPosition;
    private bool playerSensed;
    private bool provoked;        // becomes true once the animal has been shot
    private float senseTimer;
    private float stateStart;
    private float idleDuration;
    private float nextRepath;
    private float nextAttackTime;
    private float calmUntil;      // Defensive animals ignore you until this time after watching you
    private bool warnedNoNavMesh;
    internal SpawnManager SpawnManager;
    private static readonly List<AnimalAI> allAnimals = new List<AnimalAI>();
    private static readonly float[] FleeAngles = { 0f, 40f, -40f, 80f, -80f, 140f, -140f };

    // ------------------------------------------------------------------
    // Setup
    // ------------------------------------------------------------------
    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();

        if (animator != null && animator.runtimeAnimatorController != null)
            foreach (AnimatorControllerParameter p in animator.parameters)
                animatorParams.Add(p.name);

        if (data == null)
        {
            Debug.LogError("AnimalAI on " + name + " has no AnimalData assigned.", this);
            enabled = false;
            return;
        }

        health = data.maxHealth;
        homePosition = transform.position;
    }

    void OnEnable() { allAnimals.Add(this); }
    void OnDisable() { allAnimals.Remove(this); }

    void Start()
    {
        player = FindFirstObjectByType<PlayerController.PlayerController>();
        if (player == null)
            Debug.LogWarning("AnimalAI: couldn't find the player (PlayerController) in the scene.", this);

        SetState(State.Idle);
    }

    // ------------------------------------------------------------------
    // Main loop
    // ------------------------------------------------------------------
    void Update()
    {
        UpdateAnimator();
        if (state == State.Dead || player == null) return;

        if (!agent.isOnNavMesh)
        {
            if (!warnedNoNavMesh)
            {
                Debug.LogWarning("AnimalAI: " + name + " isn't on a NavMesh. Bake one on your terrain.", this);
                warnedNoNavMesh = true;
            }
            return;
        }

        // Check the senses a few times per second instead of every frame
        senseTimer -= Time.deltaTime;
        if (senseTimer <= 0f)
        {
            senseTimer = 0.2f;
            playerSensed = CanSensePlayer();
            if (playerSensed) lastThreatPosition = player.transform.position;
        }

        float distance = Vector3.Distance(transform.position, player.transform.position);

        switch (state)
        {
            case State.Idle:
                if (playerSensed && Time.time >= calmUntil) { SetState(State.Alert); break; }
                if (data.wanderRadius > 0.1f && Time.time - stateStart >= idleDuration)
                    SetState(State.Wander);
                break;

            case State.Wander:
                if (playerSensed && Time.time >= calmUntil) { SetState(State.Alert); break; }
                if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.2f)
                    SetState(State.Idle);
                break;

            case State.Alert:
                FaceTowards(lastThreatPosition);
                if (Time.time - stateStart >= data.alertTime) DecideReaction();
                break;

            case State.Flee:
                if (Time.time >= nextRepath)
                {
                    nextRepath = Time.time + 0.5f;
                    FleeFrom(lastThreatPosition);
                }
                if (distance >= data.loseInterestDistance && !playerSensed)
                {
                    provoked = false;
                    SetState(State.Idle);
                }
                break;

            case State.Chase:
                if (distance <= data.attackRange) { SetState(State.Attack); break; }
                if (distance >= data.loseInterestDistance && !playerSensed)
                {
                    provoked = false;
                    SetState(State.Idle);
                    break;
                }
                if (Time.time >= nextRepath)
                {
                    nextRepath = Time.time + 0.2f;
                    agent.SetDestination(player.transform.position);
                }
                break;

            case State.Attack:
                FaceTowards(player.transform.position);
                if (distance > data.attackRange * 1.3f) { SetState(State.Chase); break; }
                if (Time.time >= nextAttackTime)
                {
                    nextAttackTime = Time.time + data.attackCooldown;
                    DoAttack();
                }
                break;
        }
    }

    // ------------------------------------------------------------------
    // States
    // ------------------------------------------------------------------
    private void SetState(State newState)
    {
        state = newState;
        stateStart = Time.time;

        if (newState == State.Dead || !agent.enabled || !agent.isOnNavMesh) return;

        switch (newState)
        {
            case State.Idle:
                StopMoving();
                idleDuration = Random.Range(data.idleTimeMin, data.idleTimeMax);
                break;

            case State.Wander:
                agent.isStopped = false;
                agent.speed = data.walkSpeed;
                agent.stoppingDistance = 0.3f;
                if (!GoToRandomPoint()) SetState(State.Idle);
                break;

            case State.Alert:
                StopMoving();
                break;

            case State.Flee:
                agent.isStopped = false;
                agent.speed = data.runSpeed;
                agent.stoppingDistance = 0.3f;
                nextRepath = 0f; // pick a flee point right away
                break;

            case State.Chase:
                agent.isStopped = false;
                agent.speed = data.runSpeed;
                agent.stoppingDistance = data.attackRange * 0.8f;
                nextRepath = 0f;
                break;

            case State.Attack:
                StopMoving();
                break;
        }
    }

    // Called when the alert time is over: react depending on the animal's temperament
    private void DecideReaction()
    {
        switch (data.temperament)
        {
            case AnimalData.Temperament.Skittish:
                SetState(State.Flee);
                break;

            case AnimalData.Temperament.Aggressive:
                SetState(State.Chase);
                break;

            case AnimalData.Temperament.Defensive:
                if (provoked)
                {
                    SetState(State.Chase);
                }
                else
                {
                    calmUntil = Time.time + 6f; // watched you, decided you're no threat (for now)
                    SetState(State.Idle);
                }
                break;
        }
    }

    private void DoAttack()
    {
        Trigger("Attack");
        // Sends a TakeDamage(float) message to the player. A PlayerHealth script can receive it later.
        player.SendMessage("TakeDamage", data.attackDamage, SendMessageOptions.DontRequireReceiver);
    }

    // ------------------------------------------------------------------
    // Senses
    // ------------------------------------------------------------------
    private bool CanSensePlayer()
    {
        Vector3 playerPos = player.transform.position;
        Vector3 toPlayer = playerPos - transform.position;
        float distance = toPlayer.magnitude;

        // Hearing: louder when you run, quieter when you stand still (works through walls)
        float noise = player.IsRunning() ? 2f : (player.IsMoving() ? 1f : 0.25f);
        if (distance <= data.hearingRange * noise) return true;

        // Sight: inside range, inside the field of view, and nothing blocking the view
        if (distance > data.sightRange) return false;

        Vector3 flatToPlayer = new Vector3(toPlayer.x, 0f, toPlayer.z);
        if (Vector3.Angle(transform.forward, flatToPlayer) > data.fieldOfView * 0.5f) return false;

        Vector3 eye = transform.position + Vector3.up * data.eyeHeight;
        Vector3 target = playerPos + Vector3.up;
        if (Physics.Linecast(eye, target, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
            return hit.transform.IsChildOf(player.transform);

        return true;
    }

    // Anything loud (like a gunshot) can alert every animal in range:
    //     AnimalAI.MakeNoise(transform.position, 60f);
    public static void MakeNoise(Vector3 position, float radius)
    {
        for (int i = allAnimals.Count - 1; i >= 0; i--)
        {
            AnimalAI a = allAnimals[i];
            if (a != null && Vector3.Distance(a.transform.position, position) <= radius)
                a.HearNoise(position);
        }
    }

    private void HearNoise(Vector3 source)
    {
        if (state == State.Dead) return;
        lastThreatPosition = source;
        if ((state == State.Idle || state == State.Wander) && Time.time >= calmUntil)
            SetState(State.Alert);
    }

    // ------------------------------------------------------------------
    // Damage and death
    // ------------------------------------------------------------------
    // Bullet.cs calls this automatically when a bullet hits (via the "OnBulletHit" message)
    void OnBulletHit(RaycastHit hit)
    {
        TakeDamage(bulletDamage);
    }

    public void TakeDamage(float amount)
    {
        if (state == State.Dead || data == null) return;

        health -= amount;
        provoked = true;
        if (player != null) lastThreatPosition = player.transform.position;

        if (health <= 0f)
        {
            Die();
            return;
        }

        if (data.temperament == AnimalData.Temperament.Skittish) SetState(State.Flee);
        else if (state != State.Attack) SetState(State.Chase);
    }

    private void Die()
    {
        SetState(State.Dead);
        agent.enabled = false;
        Trigger("Die");
        Died?.Invoke(this);

        // Your own carcass prefab replaces the animal (it gets a Carcass component if it has none)
        if (data.carcassPrefab != null)
        {
            GameObject body = Instantiate(data.carcassPrefab, transform.position, transform.rotation);
            Carcass bodyCarcass = body.GetComponent<Carcass>();
            if (bodyCarcass == null) bodyCarcass = body.AddComponent<Carcass>();
            bodyCarcass.data = data;
            Destroy(gameObject);
            return;
        }

        // No carcass prefab and no death animation: just topple over
        if (animator == null || !animatorParams.Contains("Die"))
            transform.Rotate(0f, 0f, 90f);

        // The body itself becomes the pick-up (press E near it)
        Carcass carcass = gameObject.AddComponent<Carcass>();
        carcass.data = data;

        Destroy(gameObject, despawnDelay);
    }

    // ------------------------------------------------------------------
    // Movement helpers
    // ------------------------------------------------------------------
    private void StopMoving()
    {
        agent.isStopped = true;
        agent.ResetPath();
    }

    private bool GoToRandomPoint()
    {
        for (int i = 0; i < 5; i++)
        {
            Vector2 offset = Random.insideUnitCircle * data.wanderRadius;
            Vector3 point = homePosition + new Vector3(offset.x, 0f, offset.y);
            if (NavMesh.SamplePosition(point, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                return true;
            }
        }
        return false;
    }

    // Run directly away from the threat; if that's blocked, try angling left or right
    private void FleeFrom(Vector3 threat)
    {
        Vector3 away = transform.position - threat;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = transform.forward;
        away.Normalize();

        foreach (float angle in FleeAngles)
        {
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * away;
            Vector3 target = transform.position + dir * data.fleeDistance;
            if (NavMesh.SamplePosition(target, out NavMeshHit hit, 4f, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                return;
            }
        }
    }

    private void FaceTowards(Vector3 target)
    {
        Vector3 dir = target - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 6f * Time.deltaTime);
    }

    // ------------------------------------------------------------------
    // Animator (all optional: only used if the parameter exists)
    // ------------------------------------------------------------------
    private void UpdateAnimator()
    {
        if (animator == null || !animatorParams.Contains("Speed")) return;
        float speed = agent.enabled ? agent.velocity.magnitude : 0f;
        animator.SetFloat("Speed", speed, 0.1f, Time.deltaTime);
    }

    private void Trigger(string triggerName)
    {
        if (animator != null && animatorParams.Contains(triggerName))
            animator.SetTrigger(triggerName);
    }

    // Shows hearing (yellow) and sight (red) ranges in the Scene view when the animal is selected
    void OnDrawGizmosSelected()
    {
        if (data == null) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, data.hearingRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, data.sightRange);
    }
}