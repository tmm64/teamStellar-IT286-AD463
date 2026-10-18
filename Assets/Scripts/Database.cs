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
        }
        else
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
    }

    public static Item GetItemByID(int ID)
    {
        return Instance.items.playerItems.FirstOrDefault(i => i.itemID == ID);
    }

    public static Item RemoveItemByID(int ID)
    {
        Item item = Instance.items.playerItems.FirstOrDefault(i => i.itemID == ID);
        if (item != null)
        {
            Instance.items.playerItems.Remove(item);
        }
        return item;
    }

    public static void AddItem(Item item)
    {
        if (item == null) return;

        if (Instance.items.playerItems.Contains(item))
        {
            Debug.Log($"{item.itemName} is already in the inventory.");
            return;
        }

        Instance.items.playerItems.Add(item);
    }

}
