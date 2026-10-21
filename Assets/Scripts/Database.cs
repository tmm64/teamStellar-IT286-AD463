using UnityEngine;
using System.Collections.Generic;
using System.Linq;

public class Database : MonoBehaviour
{
    public ItemDatabase items;
    public static Database Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        if (items == null)
        {
            Debug.LogError("Assign an ItemDatabase asset to the Database component.", this);
            return;
        }
        if (items.playerItems == null) items.playerItems = new List<Item>();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public static Item GetItemByID(int ID)
    {
        if (Instance == null || Instance.items == null || Instance.items.playerItems == null)
            return null;
        return Instance.items.playerItems.FirstOrDefault(i => i != null && i.itemID == ID);
    }

    public static Item RemoveItemByID(int ID)
    {
        Item item = GetItemByID(ID);
        if (item != null) Instance.items.playerItems.Remove(item);
        return item;
    }

    public static void AddItem(Item item)
    {
        if (item == null) return;
        if (Instance == null || Instance.items == null)
        {
            Debug.LogError("Cannot add an item: the scene needs a configured Database component.");
            return;
        }
        if (Instance.items.playerItems == null) Instance.items.playerItems = new List<Item>();
        if (GetItemByID(item.itemID) != null)
        {
            Debug.Log($"{item.itemName} is already in the inventory.");
            return;
        }
        Instance.items.playerItems.Add(item);
    }
}
