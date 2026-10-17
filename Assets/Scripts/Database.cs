using UnityEngine;
using System.Collections.Generic;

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
        if (Instance.items.allItems.TryGetValue(ID, out Item foundItem))
        {
            return foundItem;
        }
        
        Debug.LogWarning($"Item ID {ID} not found in database.");
        return null;
    }

    public static bool RemoveItemByID(int ID)
    {
        if (Instance.items.allItems.Remove(ID))
        {
            Debug.Log($"Successfully removed item with ID {ID}");
            return true;
        }
        Debug.LogWarning($"Couldn't remove item ID {ID}.");
        return false;
    }
}
