using UnityEngine;
using UnityEngine.UI;
public class InventorySlot : MonoBehaviour
{
    public Image icon;

    public void Set(Item item)
    {
        icon.sprite = item.itemSprite;
        icon.enabled = item.itemSprite != null;
    }
}
