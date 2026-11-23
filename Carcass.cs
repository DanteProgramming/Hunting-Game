using UnityEngine;

// A dead animal the player can pick up (E) and carry to a merchant.
// AnimalAI adds this automatically when an animal dies, so you don't have to add it yourself.
public class Carcass : MonoBehaviour
{
    public AnimalData data;

    [SerializeField] private float pickupRange = 3f;
    [SerializeField] private KeyCode pickupKey = KeyCode.E;
    [Tooltip("Seconds before an uncollected carcass disappears. 0 = never.")]
    [SerializeField] private float lifetime = 120f;

    private PlayerController.PlayerController player;
    private GUIStyle style;

    // Only the closest carcass in range reacts to the key, so a pile doesn't all get picked up at once
    private static Carcass nearest;
    private static float nearestDistance;
    private static int nearestFrame = -1;

    void Start()
    {
        if (lifetime > 0f) Destroy(gameObject, lifetime);
    }

    void Update()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerController.PlayerController>();
            if (player == null) return;
        }

        Vector3 a = transform.position;
        Vector3 b = player.transform.position;
        a.y = 0f;
        b.y = 0f;
        float distance = Vector3.Distance(a, b);
        if (distance > pickupRange) return;

        if (nearestFrame != Time.frameCount || distance < nearestDistance)
        {
            nearest = this;
            nearestDistance = distance;
            nearestFrame = Time.frameCount;
        }
    }

    void LateUpdate()
    {
        if (nearest != this || nearestFrame != Time.frameCount) return;
        if (GameManager.PlayerInputBlocked) return;

        if (Input.GetKeyDown(pickupKey))
        {
            PlayerInventory inv = PlayerInventory.Instance;
            if (inv != null && inv.TryAdd(data))
                Destroy(gameObject);
        }
    }

    void OnGUI()
    {
        if (nearest != this || nearestFrame != Time.frameCount) return;
        if (GameManager.PlayerInputBlocked) return;

        PlayerInventory inv = PlayerInventory.Instance;
        string animalName = data != null ? data.displayName : "animal";
        string text = (inv != null && inv.IsFull)
            ? "Carrying too much (" + inv.Count + "/" + inv.Capacity + ")"
            : "[" + pickupKey + "] Pick up " + animalName + (data != null ? " ($" + data.sellValue + ")" : "");

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        }
        style.fontSize = Mathf.RoundToInt(Screen.height * 0.035f);

        Rect rect = new Rect(0f, Screen.height * 0.62f, Screen.width, style.fontSize * 1.6f);
        style.normal.textColor = Color.black;
        GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), text, style);
        style.normal.textColor = Color.white;
        GUI.Label(rect, text, style);
    }
}