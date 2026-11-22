using UnityEngine;

public class GameManager : MonoBehaviour
{
    [Header("Game Settings")]
    public int currentScore = 0;
    public int targetScore = 100;
    public float gameTime = 0f;

    [Header("Spawn Manager Reference")]
    public SpawnManager spawnManager;

    [Header("Player Reference")]
    public Transform playerTransform;

    private bool isGameActive = true;

    void Start()
    {
        if (spawnManager == null)
        {
            // Try to find spawn manager automatically
            SpawnManager sm = FindObjectOfType<SpawnManager>();
            if (sm != null)
                spawnManager = sm;
        }

        if (playerTransform == null)
        {
            // Try to find player automatically
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
                playerTransform = playerObj.transform;
        }
    }

    void Update()
    {
        if (!isGameActive) return;

        gameTime += Time.deltaTime;

        // Check for win condition
        if (currentScore >= targetScore)
        {
            GameWon();
        }
    }

    public void AddScore(int points)
    {
        currentScore += points;
        Debug.Log("Score: " + currentScore);
    }

    public void GameOver()
    {
        isGameActive = false;
        Debug.Log("Game Over!");
    }

    public void GameWon()
    {
        isGameActive = false;
        Debug.Log("You Win!");
    }

    public bool IsGameActive()
    {
        return isGameActive;
    }
}