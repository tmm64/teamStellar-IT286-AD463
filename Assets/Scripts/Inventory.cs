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
    public Image itemSpriteButBigger;
    public TextMeshProUGUI itemName;
    public TextMeshProUGUI itemDescription;

    private bool menuOpened; // is the menu opened?

   
    /*
    private void Awake()
    {
        // If there is an instance, and it's not me, delete myself.

        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            Debug.Log("Instance destroyed!");
            return;
        }
       

        Instance = this;
        Debug.Log("Instance kept!");
        DontDestroyOnLoad(gameObject); //Inventory doesn't get destroyed after changing scenes.
        
    }  
     */
        // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        inputInventory = InputSystem.actions.FindAction("Inventory");
        inventoryMenu.SetActive(false);
        menuOpened = false;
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



    
}
