using UnityEngine;
using System.Collections;

public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 5f;
    public float rotationSpeed = 10f;

    [Header("Hunting")]
    public float huntingRange = 3f;
    public LayerMask animalLayer;

    [Header("Inventory")]
    public int maxInventorySlots = 10;
    public int currentInventoryCount = 0;

    private Rigidbody rb;
    private Animator animator;
    private bool isMoving = false;
    private Vector3 targetPosition;
    private bool isHunting = false;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        animator = GetComponent<Animator>();
        targetPosition = transform.position;
    }

    void Update()
    {
        if (GameManager.Instance.isGameRunning && !GameManager.Instance.isGameOver)
        {
            HandleInput();
            UpdateAnimation();
        }
    }

    void HandleInput()
    {
        if (Input.GetMouseButtonDown(0))
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            RaycastHit hit;

            if (Physics.Raycast(ray, out hit, 100f))
            {
                targetPosition = hit.point;
                isMoving = true;
            }
        }

        if (Input.GetMouseButtonDown(1))
        {
            Hunt();
        }
    }

    void FixedUpdate()
    {
        if (isMoving)
        {
            MoveToTarget();
        }
    }

    void MoveToTarget()
    {
        Vector3 direction = targetPosition - transform.position;
        direction.y = 0f; // Keep movement on ground plane

        if (direction.magnitude > 0.1f)
        {
            // Rotate towards target
            Quaternion targetRotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);

            // Move forward
            rb.MovePosition(transform.position + transform.forward * moveSpeed * Time.deltaTime);
        }
        else
        {
            isMoving = false;
        }
    }

    void UpdateAnimation()
    {
        if (animator != null)
        {
            animator.SetFloat("Speed", isMoving ? 1f : 0f);
        }
    }

    void Hunt()
    {
        if (isHunting) return;

        Collider[] hitColliders = Physics.OverlapSphere(transform.position, huntingRange, animalLayer);

        if (hitColliders.Length > 0)
        {
            isHunting = true;

            // Play hunting animation
            if (animator != null)
            {
                animator.SetTrigger("Hunt");
            }

            // Drop item at player's location
            DropItem();

            // Disable hunting for a short time to prevent spamming
            StartCoroutine(ResetHunting());
        }
    }

    void DropItem()
    {
        if (currentInventoryCount < maxInventorySlots)
        {
            currentInventoryCount++;
            Debug.Log("Hunted an animal! Inventory count: " + currentInventoryCount);
        }
    }

    IEnumerator ResetHunting()
    {
        yield return new WaitForSeconds(1f);
        isHunting = false;
    }

    public void AddItemToInventory(int amount)
    {
        currentInventoryCount += amount;
        if (currentInventoryCount > maxInventorySlots)
        {
            currentInventoryCount = maxInventorySlots;
        }
    }

    public bool CanAfford(float price)
    {
        return true; // For now, always allow purchase
    }
}