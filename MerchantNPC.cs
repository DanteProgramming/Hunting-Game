using UnityEngine;
using UnityEngine.Events;

// Put this on each merchant. When the player walks within range, a bouncing "E" appears above
// the merchant's head. Pressing E inside the range fires the "On Interact" event, where you hook up
// your dialogue (drag your dialogue object in and pick its start method).
public class MerchantNPC : MonoBehaviour
{
    [Header("Interaction")]
    [Tooltip("How close the player must be (in units) to see the prompt and talk.")]
    [SerializeField] private float interactRange = 3f;
    [SerializeField] private KeyCode interactKey = KeyCode.E;
    [Tooltip("Hide the prompt while the conversation is open. Call EndInteraction() when your dialogue closes.")]
    [SerializeField] private bool hidePromptWhileTalking = true;

    [Header("Prompt")]
    [Tooltip("Height of the prompt above the merchant's pivot (their feet). Raise it if it sits inside their head.")]
    [SerializeField] private float promptHeight = 2.3f;
    [Tooltip("How far the prompt bounces up and down.")]
    [SerializeField] private float bounceHeight = 0.15f;
    [SerializeField] private float bounceSpeed = 4f;
    [Tooltip("Size of the on-screen \"E\" box as a fraction of screen height (only for the built-in prompt).")]
    [Range(0.02f, 0.12f)]
    [SerializeField] private float promptSize = 0.05f;
    [Tooltip("OPTIONAL: your own prompt object (a child of the merchant, e.g. a world-space text or sprite). If empty, a simple built-in \"E\" box is drawn instead.")]
    [SerializeField] private GameObject promptObject;

    [Header("Events")]
    [SerializeField] private UnityEvent onPlayerEnterRange;
    [SerializeField] private UnityEvent onPlayerExitRange;
    [Tooltip("Fired when the player presses the interact key in range. Hook your dialogue up here.")]
    [SerializeField] private UnityEvent onInteract;

    [Header("Dialogue and Shop (optional)")]
    [Tooltip("Your DialogueBox for this merchant. It plays when the player presses E.")]
    [SerializeField] private DialogueBox dialogue;
    [Tooltip("The shop window this merchant opens.")]
    [SerializeField] private ShopManager shop;
    [Tooltip("ON = the shop opens after the dialogue finishes. OFF = the dialogue ends the interaction and the shop doesn't open.")]
    [SerializeField] private bool openShopAfterDialogue = true;

    private PlayerController.PlayerController player;
    private Vector3 promptBaseLocalPos;
    private bool waitingForDialogue;
    private int endFrame = -1;
    private GUIStyle keyStyle;
    private bool playerInRange;
    private bool isInteracting;

    public bool IsPlayerInRange => playerInRange;
    public bool IsInteracting => isInteracting;

    private bool ShowPrompt => playerInRange && !(isInteracting && hidePromptWhileTalking);

    void Awake()
    {
        if (dialogue != null)
            dialogue.onFinished.AddListener(OnDialogueFinished);

        if (promptObject != null)
        {
            promptBaseLocalPos = promptObject.transform.localPosition;
            promptObject.SetActive(false);
        }
    }

    void Update()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerController.PlayerController>();
            if (player == null) return;
        }

        // Distance on the ground plane, so height differences don't matter
        Vector3 a = transform.position;
        Vector3 b = player.transform.position;
        a.y = 0f;
        b.y = 0f;
        bool inRange = Vector3.Distance(a, b) <= interactRange;

        if (inRange && !playerInRange) onPlayerEnterRange.Invoke();
        if (!inRange && playerInRange)
        {
            onPlayerExitRange.Invoke();
            isInteracting = false; // walking away ends the conversation
            waitingForDialogue = false;
        }
        playerInRange = inRange;

        // (endFrame check: the E that closes a dialogue must not instantly start it again)
        if (playerInRange && !isInteracting && Time.frameCount != endFrame
            && !DialogueBox.IsAnyPlaying && !ShopManager.IsOpen && Input.GetKeyDown(interactKey))
            Interact();

        UpdateCustomPrompt();
    }

    // Starts the conversation. Called automatically on key press, or call it from other scripts.
    public void Interact()
    {
        if (isInteracting) return;
        isInteracting = true;
        onInteract.Invoke();

        if (dialogue != null)
        {
            waitingForDialogue = true;
            dialogue.Play();
        }
        else if (shop != null)
        {
            shop.OpenShop(this);
        }
    }

    // Call this when your dialogue/shop closes so the prompt comes back and E works again.
    public void EndInteraction()
    {
        isInteracting = false;
        waitingForDialogue = false;
        endFrame = Time.frameCount;
    }

    // Called by the DialogueBox when its last line is done
    private void OnDialogueFinished()
    {
        if (!waitingForDialogue) return; // not our conversation
        waitingForDialogue = false;

        if (shop != null && openShopAfterDialogue) shop.OpenShop(this);
        else EndInteraction();
    }

    void OnDestroy()
    {
        if (dialogue != null)
            dialogue.onFinished.RemoveListener(OnDialogueFinished);
    }

    private float BounceOffset()
    {
        // Smooth 0 -> bounceHeight -> 0 loop
        return (Mathf.Sin(Time.time * bounceSpeed) * 0.5f + 0.5f) * bounceHeight;
    }

    // ------------------------------------------------------------------
    // Your own prompt object (optional)
    // ------------------------------------------------------------------
    private void UpdateCustomPrompt()
    {
        if (promptObject == null) return;

        bool show = ShowPrompt;
        if (promptObject.activeSelf != show) promptObject.SetActive(show);
        if (!show) return;

        Transform t = promptObject.transform;
        t.localPosition = promptBaseLocalPos + Vector3.up * BounceOffset();

        // Always face the player's camera
        Camera cam = Camera.main;
        if (cam != null)
            t.rotation = Quaternion.LookRotation(t.position - cam.transform.position);
    }

    // ------------------------------------------------------------------
    // Built-in prompt: an "E" box that follows the merchant's head on screen
    // ------------------------------------------------------------------
    void OnGUI()
    {
        if (promptObject != null || !ShowPrompt) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 world = transform.position + Vector3.up * (promptHeight + BounceOffset());
        Vector3 screen = cam.WorldToScreenPoint(world);
        if (screen.z <= 0f) return; // behind the camera

        float size = Screen.height * promptSize;
        Rect box = new Rect(screen.x - size * 0.5f, Screen.height - screen.y - size * 0.5f, size, size);

        if (keyStyle == null)
        {
            keyStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold
            };
            keyStyle.normal.textColor = Color.white;
        }
        keyStyle.fontSize = Mathf.RoundToInt(size * 0.6f);

        GUI.Box(box, GUIContent.none);
        GUI.Label(box, interactKey.ToString(), keyStyle);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, interactRange);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position + Vector3.up * promptHeight, 0.1f);
    }
}