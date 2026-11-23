using UnityEngine;
using UnityEngine.UI;

public class ShopItemUI : MonoBehaviour
{
    [Header("UI References")]
    public Text itemNameText;
    public Text itemDescriptionText;
    public Text itemPriceText;
    public Button buyButton;

    private ShopItem shopItem;
    private ShopManager shopManager;

    public void Initialize(ShopItem item, ShopManager manager)
    {
        shopItem = item;
        shopManager = manager;

        if (itemNameText != null)
            itemNameText.text = item.itemName;

        if (itemDescriptionText != null)
            itemDescriptionText.text = item.description;

        if (itemPriceText != null)
            itemPriceText.text = "$" + item.price;

        if (buyButton != null)
            buyButton.onClick.AddListener(BuyItem);
    }

    public void BuyItem()
    {
        shopManager.BuyItem(shopItem);
    }
}