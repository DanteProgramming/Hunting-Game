using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class ShopManager : MonoBehaviour
{
    [Header("Shop Items")]
    public ShopItem[] shopItems;

    [Header("UI References")]
    public GameObject shopPanel;
    public Text shopTitleText;
    public Transform itemsContainer;
    public GameObject itemPrefab;

    [Header("Player References")]
    public PlayerController player;
    public GameManager gameManager;

    private bool isShopOpen = false;

    void Start()
    {
        shopPanel.SetActive(false);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Tab) && !isShopOpen)
        {
            OpenShop();
        }
        else if (Input.GetKeyDown(KeyCode.Tab) && isShopOpen)
        {
            CloseShop();
        }
    }

    public void OpenShop()
    {
        isShopOpen = true;
        shopPanel.SetActive(true);

        // Populate items
        foreach (Transform child in itemsContainer)
        {
            Destroy(child.gameObject);
        }

        for (int i = 0; i < shopItems.Length; i++)
        {
            GameObject itemObj = Instantiate(itemPrefab, itemsContainer);
            ShopItemUI itemUI = itemObj.GetComponent<ShopItemUI>();

            if (itemUI != null)
            {
                itemUI.Initialize(shopItems[i], this);
            }
        }
    }

    public void CloseShop()
    {
        isShopOpen = false;
        shopPanel.SetActive(false);
    }

    public void BuyItem(ShopItem item)
    {
        if (player.CanAfford(item.price))
        {
            // Deduct price from player's money
            gameManager.ReduceDebt(item.price);

            // Give player the item (for now just increase inventory)
            player.AddItemToInventory(item.quantity);

            Debug.Log("Purchased " + item.itemName + " for ___CODE_BLOCK_4___quot; + item.price);
        }
        else
        {
            Debug.Log("Not enough money to purchase " + item.itemName);
        }
    }

    public void SellItem(int quantity)
    {
        // For now, just reduce inventory count (this would need to be expanded with actual selling logic)
        if (player.currentInventoryCount >= quantity)
        {
            player.currentInventoryCount -= quantity;
            Debug.Log("Sold " + quantity + " items");
        }
    }
}

[System.Serializable]
public class ShopItem
{
    public string itemName;
    public int quantity = 1;
    public float price = 0f;
    public string description;
}
