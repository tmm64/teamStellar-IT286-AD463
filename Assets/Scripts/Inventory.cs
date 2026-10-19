using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using System;
using Unity.VisualScripting;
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
        inputInventory = InputSystem.actions.FindAction("Inventory");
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
            Debug.LogWarning("THERES NO ITEM !!!!");
        }
        
        itemName.text = i.itemName;
        itemDescription.text = i.itemDescription;
        itemSpriteChosen.sprite = i.itemSprite;
    }

    
}
