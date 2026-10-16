using UnityEditor.Search;
using UnityEngine;
using System.Collections.Generic;

public class Database : MonoBehaviour
{

    public ItemDatabase items;

    private static Database Instance;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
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
