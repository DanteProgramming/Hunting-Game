using UnityEngine;

// A settings file for one kind of animal (no behavior, just numbers).
// Create one per species: right-click in the Project window > Create > Wild Tide > Animal Data.
// Then drag it into the "Data" slot of the AnimalAI on that animal's prefab.
[CreateAssetMenu(fileName = "NewAnimalData", menuName = "Wild Tide/Animal Data")]
public class AnimalData : ScriptableObject
{
    public enum Temperament
    {
        Skittish,   // Runs away when it notices you or gets shot (rabbit, deer)
        Defensive,  // Ignores you until shot, then charges (boar)
        Aggressive  // Chases you as soon as it notices you (wolf, bear)
    }

    [Header("Identity")]
    public string displayName = "Deer";
    public Temperament temperament = Temperament.Skittish;

    [Header("Stats")]
    public float maxHealth = 60f;
    [Tooltip("Speed while wandering (units per second).")]
    public float walkSpeed = 2f;
    [Tooltip("Speed while fleeing or chasing. The player runs at 6.")]
    public float runSpeed = 9f;

    [Header("Senses")]
    [Tooltip("Hears you inside this distance when you walk. Running doubles it, standing still quarters it.")]
    public float hearingRange = 18f;
    [Tooltip("Sees you inside this distance (needs a clear line of sight).")]
    public float sightRange = 30f;
    [Tooltip("Total field of view in degrees. 360 = sees all around.")]
    [Range(30f, 360f)] public float fieldOfView = 140f;
    [Tooltip("Height of the eyes above the animal's feet.")]
    public float eyeHeight = 1f;

    [Header("Reactions")]
    [Tooltip("Seconds it freezes and stares after noticing you, before reacting.")]
    public float alertTime = 1f;
    [Tooltip("How far a skittish animal runs each time it flees.")]
    public float fleeDistance = 30f;
    [Tooltip("Gives up fleeing or chasing once you're farther than this.")]
    public float loseInterestDistance = 50f;

    [Header("Wandering")]
    [Tooltip("Roams within this distance of where it spawned. 0 = stands still.")]
    public float wanderRadius = 20f;
    public float idleTimeMin = 3f;
    public float idleTimeMax = 8f;

    [Header("Attack (Defensive and Aggressive only)")]
    public float attackDamage = 15f;
    public float attackRange = 2f;
    [Tooltip("Seconds between attacks.")]
    public float attackCooldown = 1.5f;

    [Header("Economy")]
    [Tooltip("What a merchant pays for this animal.")]
    public int sellValue = 120;
    [Tooltip("Optional: spawned in place of the animal when it dies (for your pickup/carcass).")]
    public GameObject carcassPrefab;
}
