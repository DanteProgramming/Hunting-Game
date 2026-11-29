using System.Reflection;
using UnityEngine;
using InfimaGames.LowPolyShooterPack;

// Physics-tethered carry system: triggers Infima's native holster animation so hands & weapon put away cleanly.
public class Carcass : MonoBehaviour
{
    [Header("Pickup Settings")]
    public AnimalData data;
    [SerializeField] private float pickupRange = 3.5f;
    [SerializeField] private float maxVerticalRange = 3f;
    [SerializeField] private KeyCode pickupKey = KeyCode.E;
    [SerializeField] private KeyCode throwKey = KeyCode.Mouse0;
    [SerializeField] private float lifetime = 120f;

    [Header("UI Settings")]
    [Tooltip("Drag any Font asset (.ttf / .otf) here to customize the pickup/drop prompt.")]
    [SerializeField] private Font promptFont;

    [Header("Physics Carry & Whip Feel")]
    [SerializeField] private Vector3 holdOffset = new Vector3(0.25f, -0.25f, 1.35f);
    [SerializeField] private float minHoldDistance = 0.8f;
    [SerializeField] private float maxHoldDistance = 2.6f;
    [SerializeField] private float scrollSensitivity = 0.35f;

    [Tooltip("How snappy the carcass follows the camera. Lower = more lag and whip.")]
    [SerializeField] private float followSpringStrength = 14f;
    [Tooltip("Caps maximum follow speed so objects don't glitch through walls.")]
    [SerializeField] private float maxFollowSpeed = 22f;
    [Tooltip("How fast the carcass rotates to match your view.")]
    [SerializeField] private float rotationFollowSpeed = 8f;
    [Tooltip("Adds extra rotational whip when swinging the camera.")]
    [SerializeField] private float whipTorqueStrength = 0.35f;

    [Header("Throwing")]
    [SerializeField] private float throwForce = 12f;
    [SerializeField] private float upwardThrowBoost = 2.5f;
    [SerializeField] private float throwSpinForce = 8f;

    private Transform playerTransform;
    private Camera playerCamera;
    private Rigidbody rb;
    private Collider[] animalColliders;
    private Collider[] playerColliders;
    private bool[] originalColliderStates;

    private CharacterBehaviour characterBehaviour;
    private Animator characterAnimator;
    private bool wasAlreadyHolstered;

    private float lifetimeRemaining;
    private float currentHoldDistance;
    private Vector3 lastTargetPos;
    private GUIStyle style;

    private static Carcass nearest;
    private static float nearestDistance;
    private static int nearestFrame = -1;
    private static Carcass heldCarcass;

    private bool IsHeld => heldCarcass == this;
    public static bool IsCarryingAny => heldCarcass != null;

    void Start()
    {
        lifetimeRemaining = lifetime;
        currentHoldDistance = holdOffset.z;

        rb = GetComponent<Rigidbody>();
        if (rb == null)
            rb = gameObject.AddComponent<Rigidbody>();

        animalColliders = GetComponentsInChildren<Collider>(true);
        originalColliderStates = new bool[animalColliders.Length];

        for (int i = 0; i < animalColliders.Length; i++)
            originalColliderStates[i] = animalColliders[i].enabled;
    }

    void Update()
    {
        // Pause lifetime while the animal is being carried.
        if (!IsHeld && lifetime > 0f)
        {
            lifetimeRemaining -= Time.deltaTime;

            if (lifetimeRemaining <= 0f)
            {
                Destroy(gameObject);
                return;
            }
        }

        // Cache Infima CharacterBehaviour & Player references.
        if (playerTransform == null)
        {
            if (ServiceLocator.Current != null)
            {
                var gameMode = ServiceLocator.Current.Get<IGameModeService>();
                if (gameMode != null)
                    characterBehaviour = gameMode.GetPlayerCharacter();
            }

            if (characterBehaviour != null)
            {
                playerTransform = characterBehaviour.transform;
                playerCamera = characterBehaviour.GetCameraWorld();
                characterAnimator = characterBehaviour.GetComponentInChildren<Animator>(true);
            }
            else
            {
                GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
                if (playerObject == null)
                    return;

                playerTransform = playerObject.transform;
                characterAnimator = playerTransform.GetComponentInChildren<Animator>(true);
            }

            playerColliders = playerTransform.GetComponentsInChildren<Collider>(true);
        }

        if (playerCamera == null)
        {
            playerCamera = playerTransform.GetComponentInChildren<Camera>(true);
            if (playerCamera == null)
                return;
        }

        if (IsHeld)
        {
            // Adjust hold distance with the mouse scroll wheel.
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                currentHoldDistance = Mathf.Clamp(
                    currentHoldDistance + scroll * scrollSensitivity,
                    minHoldDistance,
                    maxHoldDistance
                );
            }
            return;
        }

        // Enforce one item at a time.
        if (IsCarryingAny)
            return;

        // Reset nearest carcass tracking once per frame.
        if (nearestFrame != Time.frameCount)
        {
            nearest = null;
            nearestDistance = float.PositiveInfinity;
            nearestFrame = Time.frameCount;
        }

        float verticalDiff = Mathf.Abs(transform.position.y - playerTransform.position.y);
        if (verticalDiff > maxVerticalRange)
            return;

        Vector3 a = transform.position;
        Vector3 b = playerTransform.position;
        a.y = 0f;
        b.y = 0f;

        float distance = Vector3.Distance(a, b);
        if (distance > pickupRange)
            return;

        if (distance < nearestDistance)
        {
            nearest = this;
            nearestDistance = distance;
        }
    }

    void FixedUpdate()
    {
        if (!IsHeld || playerCamera == null || rb == null)
            return;

        // Calculate world target position slightly delayed from camera view.
        Vector3 targetPos = playerCamera.transform.TransformPoint(
            new Vector3(holdOffset.x, holdOffset.y, currentHoldDistance)
        );

        // Velocity-driven spring pull creates natural lag and whipping momentum.
        Vector3 displacement = targetPos - rb.position;
        Vector3 desiredVelocity = displacement * followSpringStrength;

        if (desiredVelocity.magnitude > maxFollowSpeed)
            desiredVelocity = desiredVelocity.normalized * maxFollowSpeed;

        rb.linearVelocity = desiredVelocity;

        // Smoothly orient toward camera direction while adding whip torque from swing speed.
        Quaternion targetRot = playerCamera.transform.rotation;
        Quaternion deltaRot = targetRot * Quaternion.Inverse(rb.rotation);
        deltaRot.ToAngleAxis(out float angle, out Vector3 axis);

        if (angle > 180f) angle -= 360f;

        if (Mathf.Abs(angle) > 0.1f && axis.sqrMagnitude > 0.001f)
        {
            Vector3 angularTarget = axis.normalized * (angle * Mathf.Deg2Rad * rotationFollowSpeed);
            rb.angularVelocity = Vector3.Lerp(rb.angularVelocity, angularTarget, Time.fixedDeltaTime * 10f);
        }

        // Add subtle swing torque proportional to how fast the target point is moving.
        Vector3 targetVelocity = (targetPos - lastTargetPos) / Time.fixedDeltaTime;
        Vector3 swingTorque = Vector3.Cross(Vector3.up, targetVelocity) * whipTorqueStrength;
        rb.AddTorque(swingTorque, ForceMode.Acceleration);

        lastTargetPos = targetPos;
    }

    void LateUpdate()
    {
        if (GameManager.PlayerInputBlocked)
            return;

        if (IsHeld)
        {
            // Keep weapon holstered while carrying so pressing H or scrolling weapons won't pull it out.
            if (!IsCharacterHolstered())
                SetCharacterHolstered(true);

            if (Input.GetKeyDown(pickupKey))
            {
                ReleaseAnimal(false);
            }
            else if (Input.GetKeyDown(throwKey))
            {
                ReleaseAnimal(true);
            }
            return;
        }

        // Enforce holding only one item at a time.
        if (IsCarryingAny)
            return;

        // Only the nearest carcass can be picked up.
        if (nearest != this || nearestFrame != Time.frameCount)
            return;

        if (Input.GetKeyDown(pickupKey))
            PickUpAnimal();
    }

    private void PickUpAnimal()
    {
        if (playerCamera == null || rb == null || IsCarryingAny)
            return;

        heldCarcass = this;

        // Remember if the player already had their weapon put away, then trigger Infima's holster animation.
        wasAlreadyHolstered = IsCharacterHolstered();
        if (!wasAlreadyHolstered)
            SetCharacterHolstered(true);

        // Keep unparented so physics & spring lag work freely.
        transform.SetParent(null, true);

        // Re-enable colliders so the carried carcass bumps against walls/ground realistically.
        for (int i = 0; i < animalColliders.Length; i++)
            animalColliders[i].enabled = originalColliderStates[i];

        // Ignore collisions with the player so swinging it doesn't push you around.
        SetIgnorePlayerCollisions(true);

        rb.constraints = RigidbodyConstraints.None;
        rb.isKinematic = false;
        rb.useGravity = false;
        rb.linearDamping = 2f;
        rb.angularDamping = 3f;
        rb.WakeUp();

        lastTargetPos = playerCamera.transform.TransformPoint(
            new Vector3(holdOffset.x, holdOffset.y, currentHoldDistance)
        );
    }

    private void ReleaseAnimal(bool throwForward)
    {
        heldCarcass = null;

        // Draw the weapon back out if it wasn't holstered before picking up the carcass.
        if (!wasAlreadyHolstered)
            SetCharacterHolstered(false);

        SetIgnorePlayerCollisions(false);

        rb.isKinematic = false;
        rb.useGravity = true;
        rb.linearDamping = 0.3f;
        rb.angularDamping = 0.5f;

        if (throwForward && playerCamera != null)
        {
            Vector3 throwDir = playerCamera.transform.forward * throwForce + Vector3.up * upwardThrowBoost;
            rb.linearVelocity = (rb.linearVelocity * 0.5f) + throwDir;
            rb.AddTorque(Random.insideUnitSphere * throwSpinForce, ForceMode.Impulse);
        }
    }

    private bool IsCharacterHolstered()
    {
        if (characterAnimator != null)
        {
            foreach (var param in characterAnimator.parameters)
            {
                if (param.type == AnimatorControllerParameterType.Bool &&
                    (param.name == "Holstered" || param.name == "Holster"))
                {
                    return characterAnimator.GetBool(param.name);
                }
            }
        }
        return false;
    }

    private void SetCharacterHolstered(bool holstered)
    {
        // 1. Try Infima's Character / CharacterBehaviour holster field or method if present.
        if (characterBehaviour != null)
        {
            var type = characterBehaviour.GetType();
            var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            MethodInfo setHolsterMethod = type.GetMethod("SetHolstered", flags);
            if (setHolsterMethod != null)
            {
                setHolsterMethod.Invoke(characterBehaviour, new object[] { holstered });
                return;
            }

            FieldInfo holsteredField = type.GetField("holstered", flags);
            if (holsteredField != null && holsteredField.FieldType == typeof(bool))
            {
                holsteredField.SetValue(characterBehaviour, holstered);
            }
        }

        // 2. Drive the Infima Character Animator's "Holstered" boolean directly so the put-away animation plays.
        if (characterAnimator != null)
        {
            foreach (var param in characterAnimator.parameters)
            {
                if (param.type == AnimatorControllerParameterType.Bool &&
                    (param.name == "Holstered" || param.name == "Holster"))
                {
                    characterAnimator.SetBool(param.name, holstered);
                    break;
                }
            }
        }
    }

    private void SetIgnorePlayerCollisions(bool ignore)
    {
        if (playerColliders == null || animalColliders == null) return;

        foreach (var ac in animalColliders)
        {
            if (ac == null || !ac.enabled) continue;
            foreach (var pc in playerColliders)
            {
                if (pc == null || !pc.enabled) continue;
                Physics.IgnoreCollision(ac, pc, ignore);
            }
        }
    }

    void OnDisable()
    {
        if (IsHeld)
        {
            heldCarcass = null;
            if (!wasAlreadyHolstered)
                SetCharacterHolstered(false);
            SetIgnorePlayerCollisions(false);
        }
    }

    void OnGUI()
    {
        if (GameManager.PlayerInputBlocked)
            return;

        string prompt;

        if (IsHeld)
        {
            prompt = "[" + pickupKey + "] Drop  |  [Left Click] Throw  |  [Scroll] Distance";
        }
        else if (!IsCarryingAny && nearest == this && nearestFrame == Time.frameCount)
        {
            string animalName = data != null ? data.displayName : "animal";
            prompt = "[" + pickupKey + "] Pick up " + animalName;
        }
        else
        {
            return;
        }

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold
            };
        }

        if (promptFont != null && style.font != promptFont)
            style.font = promptFont;

        style.fontSize = Mathf.RoundToInt(Screen.height * 0.032f);

        Rect rect = new Rect(
            0f,
            Screen.height * 0.62f,
            Screen.width,
            style.fontSize * 1.6f
        );

        style.normal.textColor = Color.black;
        GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), prompt, style);

        style.normal.textColor = Color.white;
        GUI.Label(rect, prompt, style);
    }
}
