using UnityEngine;


namespace PlayerController // Or any other appropriate namespace
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement Settings")]
        [SerializeField] private float walkSpeed = 3f;
        [SerializeField] private float runSpeed = 6f;
        [SerializeField] private float jumpHeight = 2f;
        [SerializeField] private float gravity = -9.81f;

        [Header("Ground Check")]
        [SerializeField] private Transform groundCheck;
        [SerializeField] private float groundDistance = 0.4f;
        [SerializeField] private LayerMask groundMask = 1;

        [Header("Movement Smoothing")]
        [Tooltip("Seconds to go from standing to full input. Lower = snappier.")]
        [SerializeField] private float accelerationTime = 0.08f;
        [Tooltip("Seconds to go from full input to standing.")]
        [SerializeField] private float decelerationTime = 0.06f;
        [Tooltip("How fast speed blends between walk and run (units/sec^2).")]
        [SerializeField] private float speedChangeRate = 20f;

        [Header("Input Settings")]
        [SerializeField] private KeyCode runKey = KeyCode.LeftShift;
        [SerializeField] private KeyCode jumpKey = KeyCode.Space;

        // Components
        private CharacterController controller;

        // Movement variables
        private Vector3 velocity;
        private bool isGrounded;
        private Vector2 currentInputVector;

        // Movement state
        private bool isRunning;
        private float currentSpeed;

        // Reusable buffer so the ground check doesn't allocate every frame
        private readonly Collider[] groundHits = new Collider[8];

        void Start()
        {
            // Get required components
            controller = GetComponent<CharacterController>();
            currentSpeed = walkSpeed;

            // Create ground check if it doesn't exist
            if (groundCheck == null)
            {
                GameObject groundCheckObj = new GameObject("GroundCheck");
                groundCheckObj.transform.SetParent(transform);
                groundCheckObj.transform.localPosition =
                    new Vector3(0f, controller.center.y - controller.height / 2f, 0f);
                groundCheck = groundCheckObj.transform;
            }
        }

        void Update()
        {
            HandleGroundCheck();
            HandleInput();
            HandleMovement();
            HandleGravityAndJump();

            // Apply movement to character controller (single Move call per frame)
            controller.Move(velocity * Time.deltaTime);
        }

        private void HandleGroundCheck()
        {
            // The CharacterController's own result OR a sphere check that IGNORES the player's own colliders.
            // (Previously the sphere overlapped the player's own capsule, so the player could count as
            // "always grounded", which fed a constant downward push into Move and made running feel off.)
            bool sphereGrounded = false;
            int count = Physics.OverlapSphereNonAlloc(groundCheck.position, groundDistance, groundHits,
                groundMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!groundHits[i].transform.IsChildOf(transform))
                {
                    sphereGrounded = true;
                    break;
                }
            }

            isGrounded = controller.isGrounded || sphereGrounded;

            // Reset velocity when grounded
            if (isGrounded && velocity.y < 0)
            {
                velocity.y = -2f; // Small negative value to keep grounded
            }
        }

        private void HandleInput()
        {
            // Get input
            // Frozen while a dialogue or shop is open (or the game is over)
            bool blocked = GameManager.PlayerInputBlocked;
            float horizontal = blocked ? 0f : Input.GetAxisRaw("Horizontal");
            float vertical = blocked ? 0f : Input.GetAxisRaw("Vertical");

            // Check if running
            isRunning = !blocked && Input.GetKey(runKey);

            // ClampMagnitude keeps diagonals from being faster without snapping partial input to full
            Vector2 targetInputVector = Vector2.ClampMagnitude(new Vector2(horizontal, vertical), 1f);

            // Linear ramp (MoveTowards) instead of SmoothDamp: no long exponential tail = no "lag",
            // and the direction stays straight instead of curving, which was part of the drift.
            bool hasInput = targetInputVector.sqrMagnitude > 0f;
            float rampTime = hasInput ? accelerationTime : decelerationTime;

            if (rampTime <= 0f)
                currentInputVector = targetInputVector;
            else
                currentInputVector = Vector2.MoveTowards(currentInputVector, targetInputVector,
                    Time.deltaTime / rampTime);
        }

        private void HandleMovement()
        {
            // Blend between walk and run speed instead of popping instantly
            float targetSpeed = isRunning ? runSpeed : walkSpeed;
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, speedChangeRate * Time.deltaTime);

            // Calculate movement direction relative to player rotation
            Vector3 moveDirection = transform.right * currentInputVector.x + transform.forward * currentInputVector.y;

            // Apply movement
            velocity.x = moveDirection.x * currentSpeed;
            velocity.z = moveDirection.z * currentSpeed;
        }

        private void HandleGravityAndJump()
        {
            // Handle jumping
            if (Input.GetKeyDown(jumpKey) && isGrounded && !GameManager.PlayerInputBlocked)
            {
                velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }

            // Apply gravity
            velocity.y += gravity * Time.deltaTime;
        }

        // Public methods for external access
        public bool IsGrounded()
        {
            return isGrounded;
        }

        public bool IsRunning()
        {
            return isRunning && currentInputVector.magnitude > 0.1f;
        }

        public bool IsMoving()
        {
            return currentInputVector.magnitude > 0.1f;
        }

        public float GetCurrentSpeed()
        {
            return currentSpeed;
        }

        public Vector3 GetVelocity()
        {
            return velocity;
        }

        public void SetMovementSpeeds(float newWalkSpeed, float newRunSpeed)
        {
            walkSpeed = newWalkSpeed;
            runSpeed = newRunSpeed;
        }

        public void SetJumpHeight(float newJumpHeight)
        {
            jumpHeight = newJumpHeight;
        }

        // Gizmos for debugging
        private void OnDrawGizmosSelected()
        {
            if (groundCheck != null)
            {
                Gizmos.color = isGrounded ? Color.green : Color.red;
                Gizmos.DrawWireSphere(groundCheck.position, groundDistance);
            }
        }
    }
}