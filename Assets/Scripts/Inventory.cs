using UnityEngine;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using System;
using UnityEngine.UI;
using TMPro;

public class Inventory : MonoBehaviour
{   //This is a part of the InventoryCanvas prefab, make sure theres an EventSystem in the scene!!!
   // public static Inventory Instance { get; private set; } // might not need this anymore if we're instancing the Database

    private InputAction inputInventory;
    public GameObject inventoryMenu;
    public Image itemSprite;
    public Image itemSpriteChosen;
    public TextMeshProUGUI itemName;
    public TextMeshProUGUI itemDescription;
    
    private bool menuOpened; // is the menu opened?


    void Start()
    {
        inputInventory = InputSystem.actions != null
            ? InputSystem.actions.FindAction("Inventory") : null;
        if (inventoryMenu == null || inputInventory == null)
        {
            Debug.LogError("Inventory needs an Inventory Menu and an input action named Inventory.", this);
            enabled = false;
            return;
        }
        inventoryMenu.SetActive(false);
        menuOpened = false;
        Item testItem = Database.GetItemByID(2);
        SetUI(testItem);
        Debug.Log("UI set");
    }

    // Update is called once per frame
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

    private void SetUI(Item i)
    {
        if (i == null)
        {
            if (itemName != null) itemName.text = "";
            if (itemDescription != null) itemDescription.text = "";
            if (itemSpriteChosen != null)
            {
                itemSpriteChosen.sprite = null;
                itemSpriteChosen.enabled = false;
            }
            return;
        }
        
        if (itemName != null) itemName.text = i.itemName;
        if (itemDescription != null) itemDescription.text = i.itemDescription;
        if (itemSpriteChosen != null)
        {
            itemSpriteChosen.sprite = i.itemSprite;
            itemSpriteChosen.enabled = i.itemSprite != null;
        }
    }

    
}
