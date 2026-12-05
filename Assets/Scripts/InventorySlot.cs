using UnityEngine;
using UnityEngine.UI;
using System;
public class InventorySlot : MonoBehaviour
{
    public Image icon;
    public event Action<Item> slotSelected;
    private Item slotItem;

  
    public void Set(Item item)
    {
        slotItem = item;
        icon.sprite = slotItem.itemSprite;
        icon.enabled = slotItem.itemSprite != null;
    }
    public void SlotSelected()
    {
        slotSelected?.Invoke(slotItem);
        Debug.Log("a slot was selected");
    }
}
