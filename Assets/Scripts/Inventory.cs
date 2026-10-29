using UnityEngine;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using System;
using UnityEngine.UI;
using TMPro;

/**
 * Inventory script, responsible for the Inventory UI. 
 * @author Tanib Momen
 */
public class Inventory : MonoBehaviour
{   //This is a part of the InventoryCanvas prefab, make sure there is an EventSystem in the scene!!!
   // public static Inventory Instance { get; private set; } // might not need this anymore if we're instancing the Database

    private InputAction inputInventory;
    public GameObject inventoryMenu;
    public Image itemSprite;
    public Image itemSpriteChosen;
    public TextMeshProUGUI itemName;
    public TextMeshProUGUI itemDescription;
    
    private bool menuOpened; // is the menu opened?


    void Start() {
        inputInventory = InputSystem.actions.FindAction("Inventory");
        inventoryMenu.SetActive(false);
        menuOpened = false;
        Item testItem = Database.GetItemByID(2);
        SetUI(testItem);
        Debug.Log("UI set");
    }

    // Update is called once per frame
    /**
    * Handles input logic, pauses the game and opens inventory when the E key is pressed. 
    */
    void Update()
    {
        if (inputInventory.WasPressedThisFrame() && !menuOpened)
        {
            // open the menu
            Debug.Log("Inventory opened !");
            inventoryMenu.SetActive(true);
            menuOpened = true;
            Time.timeScale = 0;
        }
        else if (inputInventory.WasPressedThisFrame() && menuOpened)
        {
            // close the menu
            Debug.Log("Inventory closed !");
            inventoryMenu.SetActive(false);
            menuOpened = false;
            Time.timeScale = 1;
        }
    }

    /**
    * This function takes the item and uses the information within it's container to populate their description in the inventory. This is mostly for when the item is selected
    * @param Item that will be displayed in the inventory
    */
    private void SetUI(Item i)
    {
        if (itemName != null) itemName.text = i.itemName;
        if (itemDescription != null) itemDescription.text = i.itemDescription;
        if (itemSpriteChosen != null)
        {
            itemSpriteChosen.sprite = i.itemSprite;
            itemSpriteChosen.enabled = i.itemSprite != null;
        }
    }

    /**
    * Public method to update the displayed item. Called when items are added via Database.
    * @param item The item to display
    */
    /*
    public void DisplayItem(Item item)
    {
        if (item != null) SetUI(item);
    }
    */
}
