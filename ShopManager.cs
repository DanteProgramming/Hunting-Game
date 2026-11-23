using UnityEngine;
using UnityEngine.UI;

public enum ShopItemType
{
    Ammo,     // adds bullets to your reserve
    PayDebt   // pays money toward the debt (use this on the Harbormaster's shop)
}

[System.Serializable]
public class ShopItem
{
    public string itemName;
    public ShopItemType type = ShopItemType.Ammo;
    [Tooltip("Ammo: how many bullets you get. (Ignored for PayDebt.)")]
    public int quantity = 1;
    [Tooltip("Ammo: what it costs. PayDebt: how much you pay toward the debt.")]
    public int price = 0;
    public string description;
}

// A shop window. Each merchant's MerchantNPC opens it (drag the shop into the merchant's "Shop" slot).
public class ShopManager : MonoBehaviour
{
    // True while ANY shop is open (the player is frozen and the cursor is free)
    public static bool IsOpen { get; private set; }

    [Header("Shop Items")]
    public ShopItem[] shopItems;

    [Header("UI References")]
    public GameObject shopPanel;
    public Text shopTitleText;
    public Transform itemsContainer;
    public GameObject itemPrefab;

    [Header("Optional UI")]
    [Tooltip("Shows your money and debt.")]
    public Text moneyText;
    [Tooltip("A button that sells every animal you're carrying.")]
    public Button sellAllButton;
    public Text sellAllLabel;

    [Header("Controls")]
    [SerializeField] private KeyCode closeKey = KeyCode.Tab;

    private ClickManager clickManager;
    private MerchantNPC currentMerchant;
    private bool isShopOpen;

    void Start()
    {
        clickManager = FindFirstObjectByType<ClickManager>();
        if (sellAllButton != null) sellAllButton.onClick.AddListener(SellAllAnimals);
        shopPanel.SetActive(false);
    }

    void Update()
    {
        if (!isShopOpen) return;

        if (Input.GetKeyDown(closeKey)) CloseShop();
        else RefreshHeader();
    }

    void OnDisable()
    {
        if (isShopOpen) { isShopOpen = false; IsOpen = false; }
    }

    // Parameterless version so you can also call it from a UnityEvent in the Inspector
    public void OpenShop() { OpenShop(null); }

    public void OpenShop(MerchantNPC merchant)
    {
        if (isShopOpen) return;

        currentMerchant = merchant;
        isShopOpen = true;
        IsOpen = true;
        shopPanel.SetActive(true);

        // Free the mouse so the buttons can be clicked
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Rebuild the item list
        foreach (Transform child in itemsContainer)
            Destroy(child.gameObject);

        for (int i = 0; i < shopItems.Length; i++)
        {
            GameObject itemObj = Instantiate(itemPrefab, itemsContainer);
            ShopItemUI itemUI = itemObj.GetComponent<ShopItemUI>();
            if (itemUI != null) itemUI.Initialize(shopItems[i], this);
        }

        RefreshHeader();
    }

    public void CloseShop()
    {
        if (!isShopOpen) return;

        isShopOpen = false;
        IsOpen = false;
        shopPanel.SetActive(false);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        // Let the merchant show the "E" prompt again
        if (currentMerchant != null)
        {
            currentMerchant.EndInteraction();
            currentMerchant = null;
        }
    }

    public void BuyItem(ShopItem item)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
        {
            Debug.LogWarning("ShopManager: there's no GameManager in the scene.");
            return;
        }

        switch (item.type)
        {
            case ShopItemType.Ammo:
                if (!gm.TrySpend(item.price))
                {
                    Debug.Log("Not enough money to buy " + item.itemName);
                    return;
                }
                if (clickManager != null) clickManager.AddReserveAmmo(item.quantity);
                Debug.Log("Bought " + item.itemName + " for $" + item.price);
                break;

            case ShopItemType.PayDebt:
                if (gm.Money < item.price)
                {
                    Debug.Log("Not enough money to pay $" + item.price);
                    return;
                }
                int paid = gm.PayDebt(item.price);
                Debug.Log("Paid $" + paid + " toward the debt.");
                break;
        }

        RefreshHeader();
    }

    // Sells every animal the player is carrying
    public void SellAllAnimals()
    {
        PlayerInventory inv = PlayerInventory.Instance;
        if (inv == null || inv.Count == 0 || GameManager.Instance == null) return;

        int total = inv.SellAll();
        GameManager.Instance.AddMoney(total);
        Debug.Log("Sold animals for $" + total);
        RefreshHeader();
    }

    private void RefreshHeader()
    {
        GameManager gm = GameManager.Instance;
        if (moneyText != null && gm != null)
            moneyText.text = "Money: $" + gm.Money + "   Debt: $" + gm.Debt;

        PlayerInventory inv = PlayerInventory.Instance;
        int count = inv != null ? inv.Count : 0;
        if (sellAllLabel != null)
            sellAllLabel.text = count > 0 ? "Sell animals ($" + inv.TotalValue + ")" : "No animals to sell";
        if (sellAllButton != null)
            sellAllButton.interactable = count > 0;
    }
}