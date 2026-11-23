using System.Collections.Generic;
using UnityEngine;

// What the player is carrying: animals picked up from carcasses, waiting to be sold to a merchant.
// Put this on the Player (or any object in the Core scene).
public class PlayerInventory : MonoBehaviour
{
    public static PlayerInventory Instance { get; private set; }

    [Tooltip("How many animals the player can carry at once. Forces trips back to the merchant.")]
    [SerializeField] private int capacity = 3;

    private readonly List<AnimalData> carried = new List<AnimalData>();

    public int Count => carried.Count;
    public int Capacity => capacity;
    public bool IsFull => carried.Count >= capacity;

    public int TotalValue
    {
        get
        {
            int total = 0;
            foreach (AnimalData a in carried) total += a.sellValue;
            return total;
        }
    }

    void Awake() { Instance = this; }

    public bool TryAdd(AnimalData animal)
    {
        if (animal == null || IsFull) return false;
        carried.Add(animal);
        return true;
    }

    // Empties the inventory and returns how much it was worth
    public int SellAll()
    {
        int total = TotalValue;
        carried.Clear();
        return total;
    }
}