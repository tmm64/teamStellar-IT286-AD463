using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using System;

/**
 * Database script that holds methods of manipulating the player list. 
 * @author Tanib Momen
 */
public class Database : MonoBehaviour
{
    public ItemDatabase items; //Reference to the list in ItemDatabase.
    public static Database Instance { get; private set; } //Singleton instance, accessible from any script. 
    public event Action inventoryUpdate;

    private void Awake() //Singleton pattern, makes sure duplicate instances aren't made and if they are, destroy them. 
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

    /**
     * This function returns the item that matches the given ID you enter.
     *@param ID Checks against the itemID integer variable in an item container.
     *@return The item whose itemID matches the ID parameter.
     */
    public static Item GetItemByID(int ID)
    {
        return Instance.items.playerItems.FirstOrDefault(i => i != null && i.itemID == ID);
    }

    /**
     * This function checks if an item already exists in the player's inventory.
     * @param item The item to check for in the player's inventory.
     * @return True if the item exists in the inventory, false otherwise.
     */
    public static bool HasItem(Item item)
    {
        if (item == null) return false;
        if (Instance.items.playerItems == null) return false;

        foreach (Item ownedItem in Instance.items.playerItems)
        {
            if (ownedItem.itemID == item.itemID) return true;
        }

        return false;
    }

    /**
     * This function removes the item that matches the given ID in items. 
     * @param ID Checks against the itemID integer variable in an item container.
     * @return Item thats removed. 
     */
    public static Item RemoveItemByID(int ID)
    {
        Item item = GetItemByID(ID);
        if (item != null)
        {
            Instance.items.playerItems.Remove(item);
            Instance.inventoryUpdate?.Invoke();
        }
        return item;
    }

    /**
     * This function adds a new item to the playerItems list. 
     * @param Item that is going to be added. 
     */
    public void AddItem(Item item)
    {
        if (item == null) return;
        
        if (Instance.items.playerItems == null) Instance.items.playerItems = new List<Item>();
        if (GetItemByID(item.itemID) != null)
        {
            Debug.Log($"{item.itemName} is already in the inventory.");
            return;
        }
        Instance.items.playerItems.Add(item);
        inventoryUpdate?.Invoke();
    }
    
    /**
     * This function tries to add an item to the player's inventory.
     * @param item The item to add to the inventory.
     * @return True if the item was successfully added, false otherwise.
     */
    public static bool TryAddItem(Item item)
    {
        if (item == null || Instance == null || Instance.items == null) return false;
        Database.Instance.AddItem(item);
        return HasItem(item);
    }
}
