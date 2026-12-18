/*
 * ====================================================================================================
 * Database.cs  (the player's inventory data)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Originally written by Tanib Momen for the team. Edited, updated and iterated on by Peter using Claude Code
 *    (Anthropic's AI coding assistant). Sections added or changed with Claude Code are marked "[Claude Code]".
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Holds and changes the player's items: adding, checking, removing and looking up items, and notifying the inventory
 *  UI when anything changes. There is one Database (Database.Instance) that any script can use.
 *
 * FEATURES
 *  - Works on a runtime copy of the ItemDatabase asset, rebuilt from the starting lists every time the game starts, so
 *    playing never changes the asset.  [Claude Code]
 *  - HasItem compares the item asset itself; RemoveItem takes an item away (e.g. a used key).  [Claude Code]
 *  - GetDescription / SetDescription: an item's description can change during play (e.g. after hearing a record's message)
 *    without changing the asset.  [Claude Code]
 *  - AddItem / TryAddItem / GetItemByID / RemoveItemByID, and the inventoryUpdate event for the UI.
 *
 * HOW TO ADD ONTO IT
 *  - Use the static methods (Database.TryAddItem, HasItem, RemoveItem...) from other scripts.
 *  - Anything that changes the items should end with inventoryUpdate?.Invoke() so the inventory UI refreshes.
 * ====================================================================================================
 */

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
    // Descriptions changed during play (e.g. after hearing a record's message). Session-only; item assets are never changed.
    // [Claude Code] Added: changed descriptions for this playthrough.
    private readonly Dictionary<Item, string> descriptionOverrides = new Dictionary<Item, string>();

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

        // [Claude Code] Added: runtime copy and starting items.
        // Work on a runtime copy, so collecting or using items never changes the asset on disk or in the editor.
        // Every time the game starts, the inventory is rebuilt from the starting lists.
        items = Instantiate(items);
        items.name = "Runtime Item Database";
        items.playerItems = new List<Item>();
        GiveStartingItems(items.startingItems);
        if (Application.isEditor) GiveStartingItems(items.editorTestItems);
    }

    // [Claude Code] Added: clears the singleton when the game starts (needed with fast Play mode), and gives the starting items.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; }

    private void GiveStartingItems(List<Item> list)
    {
        if (list == null) return;
        foreach (Item item in list)
            if (item != null && !items.playerItems.Contains(item)) items.playerItems.Add(item);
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
        if (Instance == null || Instance.items == null) return null;
        return Instance.items.playerItems.FirstOrDefault(i => i != null && i.itemID == ID);
    }

    /**
     * This function checks if an item already exists in the player's inventory.
     * @param item The item to check for in the player's inventory.
     * @return True if the item exists in the inventory, false otherwise.
     */
    public static bool HasItem(Item item)
    {
        // Compares the item asset itself, so two items that happen to share an itemID never get mixed up.
        if (item == null || Instance == null || Instance.items == null || Instance.items.playerItems == null) return false;
        return Instance.items.playerItems.Contains(item);
    }

    /**
     * This function removes an item from the player's inventory, e.g. a key that is used up.
     * @param item The item to remove.
     * @return True if the player had the item and it was removed.
     */
    // [Claude Code] Added method.
    public static bool RemoveItem(Item item)
    {
        if (!HasItem(item)) return false;
        Instance.items.playerItems.Remove(item);
        Instance.inventoryUpdate?.Invoke();
        return true;
    }

    /**
     * The item's description as the player should see it: the updated one if it was changed this playthrough.
     */
    // [Claude Code] Added method.
    public static string GetDescription(Item item)
    {
        if (item == null) return string.Empty;
        if (Instance != null && Instance.descriptionOverrides.TryGetValue(item, out string text)) return text;
        return item.itemDescription;
    }

    /**
     * Changes an item's description for the rest of this playthrough.
     * @param append True adds the text on a new paragraph after the current description; false replaces it.
     */
    // [Claude Code] Added method.
    public static void SetDescription(Item item, string text, bool append)
    {
        if (item == null || Instance == null || string.IsNullOrWhiteSpace(text)) return;
        string current = GetDescription(item);
        Instance.descriptionOverrides[item] = append && !string.IsNullOrWhiteSpace(current) ? current + "\n\n" + text : text;
        Instance.inventoryUpdate?.Invoke();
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
        if (HasItem(item))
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
