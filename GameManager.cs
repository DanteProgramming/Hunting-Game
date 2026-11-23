using UnityEngine;
using UnityEngine.SceneManagement;

// Tracks the player's money, the debt, the day deadline and win/lose.
// Put ONE of these on an object in the Core scene.
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Money and Debt")]
    [SerializeField] private int startingMoney = 0;
    [SerializeField] private int startingDebt = 3000;
    [Tooltip("The debt must be paid before this many in-game days have passed.")]
    [SerializeField] private int deadlineDays = 12;
    [Tooltip("Your TimeManager. Found automatically if left empty.")]
    [SerializeField] private TimeManager timeManager;

    [Header("HUD")]
    [SerializeField] private bool showHUD = true;

    public int Money { get; private set; }
    public int Debt { get; private set; }
    public bool isGameOver { get; private set; }
    public bool Won { get; private set; }
    public int CurrentDay => timeManager != null ? timeManager.Days + 1 : 1;

    private string endMessage = "";
    private GUIStyle style;

    // True while the player shouldn't be able to move, look or shoot (dialogue, shop, game over)
    public static bool PlayerInputBlocked
    {
        get
        {
            if (DialogueBox.PlayerFrozen || ShopManager.IsOpen) return true;
            return Instance != null && Instance.isGameOver;
        }
    }

    void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;
        Money = startingMoney;
        Debt = startingDebt;
    }

    void Start()
    {
        if (timeManager == null) timeManager = FindFirstObjectByType<TimeManager>();
    }

    void Update()
    {
        if (isGameOver)
        {
            if (Input.GetKeyDown(KeyCode.R))
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
            return;
        }

        // Ran out of days with the debt still unpaid
        if (timeManager != null && Debt > 0 && timeManager.Days >= deadlineDays)
            LoseGame("Day " + deadlineDays + " ended and the debt is still unpaid.");
    }

    public void AddMoney(int amount)
    {
        Money += Mathf.Max(0, amount);
    }

    // Returns false (and spends nothing) if the player can't afford it
    public bool TrySpend(int amount)
    {
        if (amount < 0 || Money < amount) return false;
        Money -= amount;
        return true;
    }

    // Pays up to 'amount' toward the debt (limited by your money and the debt left). Returns what was paid.
    public int PayDebt(int amount)
    {
        int pay = Mathf.Min(amount, Money, Debt);
        if (pay <= 0) return 0;

        Money -= pay;
        Debt -= pay;
        if (Debt <= 0) WinGame();
        return pay;
    }

    public void WinGame()
    {
        if (isGameOver) return;
        Won = true;
        EndGame("You paid off the debt!");
    }

    // Call this from a PlayerHealth script when the player dies, too
    public void LoseGame(string reason)
    {
        if (isGameOver) return;
        Won = false;
        EndGame(reason);
    }

    private void EndGame(string message)
    {
        isGameOver = true;
        endMessage = message;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void OnGUI()
    {
        if (style == null)
            style = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = false };

        if (showHUD)
        {
            style.fontSize = Mathf.RoundToInt(Screen.height * 0.03f);
            style.alignment = TextAnchor.UpperLeft;

            string text = "$" + Money + "     Debt: $" + Debt +
                          "     Day " + Mathf.Min(CurrentDay, deadlineDays) + "/" + deadlineDays;
            PlayerInventory inv = PlayerInventory.Instance;
            if (inv != null)
                text += "\nCarrying: " + inv.Count + "/" + inv.Capacity + " ($" + inv.TotalValue + ")";

            DrawShadow(new Rect(20f, 20f, 900f, style.fontSize * 3.2f), text, Color.white);
        }

        if (isGameOver)
        {
            style.fontSize = Mathf.RoundToInt(Screen.height * 0.07f);
            style.alignment = TextAnchor.MiddleCenter;
            string title = Won ? "YOU WIN" : "GAME OVER";
            DrawShadow(new Rect(0f, Screen.height * 0.3f, Screen.width, style.fontSize * 1.5f),
                title, Won ? Color.green : Color.red);

            style.fontSize = Mathf.RoundToInt(Screen.height * 0.035f);
            DrawShadow(new Rect(0f, Screen.height * 0.45f, Screen.width, style.fontSize * 3f),
                endMessage + "\nPress R to restart", Color.white);
        }
    }

    private void DrawShadow(Rect rect, string text, Color color)
    {
        style.normal.textColor = Color.black;
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, style);
        style.normal.textColor = color;
        GUI.Label(rect, text, style);
    }
}