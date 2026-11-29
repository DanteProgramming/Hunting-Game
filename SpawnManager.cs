
using UnityEngine;
using System.Collections.Generic;

public class SpawnManager : MonoBehaviour
{
    [Header("Spawn Settings")]
    public GameObject animalPrefab;
    public int initialSpawnCount = 5;
    public float spawnRadius = 10f;
    public float minSpawnDistanceFromPlayer = 15f;
    public float maxSpawnDistanceFromPlayer = 30f;

    [Header("Player Reference")]
    public Transform playerTransform;

    [Header("Seagull References")]
    public GameObject centerPoint;
    public GameObject waterPlane;

    [Header("Spawn Timing")]
    public float spawnInterval = 5f;
    public bool autoSpawn = true;

    private List<GameObject> spawnedAnimals = new List<GameObject>();
    private float lastSpawnTime = 0f;

    void Start()
    {
        if (playerTransform == null)
        {
            // Try to find player automatically
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");

            if (playerObj != null)
                playerTransform = playerObj.transform;
        }

        // Spawn initial animals
        for (int i = 0; i < initialSpawnCount; i++)
        {
            SpawnAnimal();
        }
    }

    void Update()
    {
        if (autoSpawn && Time.time > lastSpawnTime + spawnInterval)
        {
            SpawnAnimal();
            lastSpawnTime = Time.time;
        }
    }

    public void SpawnAnimal()
    {
        if (animalPrefab == null || playerTransform == null)
            return;

        Vector3 spawnPosition = GetRandomSpawnPosition();

        GameObject newAnimal = Instantiate(
            animalPrefab,
            spawnPosition,
            Quaternion.identity
        );

        // Assign SeagullBehavior references
        // Assign SeagullBehavior references
        SeagullBehavior seagull = newAnimal.GetComponent<SeagullBehavior>();

        if (seagull != null)
        {
            seagull.Initialize(centerPoint, waterPlane);
        }

        spawnedAnimals.Add(newAnimal);

        // Assign SpawnManager reference to AnimalAI
        AnimalAI animalAI = newAnimal.GetComponent<AnimalAI>();

        if (animalAI != null)
        {
            animalAI.SpawnManager = this;
        }
    }

    private Vector3 GetRandomSpawnPosition()
    {
        Vector3 playerPos = playerTransform.position;

        // Create a random direction from player
        Vector3 randomDirection = Random.insideUnitSphere;
        randomDirection.y = 0;
        randomDirection.Normalize();

        // Set distance outside player's view
        float spawnDistance = Random.Range(
            minSpawnDistanceFromPlayer,
            maxSpawnDistanceFromPlayer
        );

        Vector3 spawnPosition = playerPos + randomDirection * spawnDistance;

        // Add some randomness to position
        spawnPosition += Random.insideUnitSphere * spawnRadius;

        return spawnPosition;
    }

    public void RemoveAnimal(GameObject animal)
    {
        spawnedAnimals.Remove(animal);
    }
}
