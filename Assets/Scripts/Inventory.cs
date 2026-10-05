using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using System;

public class Inventory : MonoBehaviour
{
    public static Inventory Instance { get; private set; } //Singleton instance, whatever item scripts or anything that needs to interact with the inventory will use this instance.

    private InputAction inputInventory;
    public GameObject InventoryMenu;
    private bool menuOpened; // is the menu opened?

    //public List<Item> items = new List<Item>(); No idea what im doing with this yet - Tanib

    private void Awake()
    {
        // If there is an instance, and it's not me, delete myself.

        if (Instance != null && Instance != this)
        {
            Destroy(this);
        }
        else
        {
            Instance = this;
        }

        DontDestroyOnLoad(gameObject); //Inventory doesn't get destroyed after changing scenes.
    } 
        // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        inputInventory = InputSystem.actions.FindAction("Inventory");
        InventoryMenu.SetActive(false);
    }

    // Update is called once per frame
    void Update()
    {
        if (inputInventory.IsPressed() && !menuOpened)
        {
            // open the menu
            Debug.Log("Inventory opened !");
            InventoryMenu.SetActive(true);
            menuOpened = true;
        }
        else if (inputInventory.IsPressed() && menuOpened)
        {
            // close the menu
            Debug.Log("Inventory closed !");
            InventoryMenu.SetActive(false);
            menuOpened = false;
        }
    }

    void addItem(GameObject item)
    {
        //Method can be used in other item scripts so that it can be added to the inventory
    }

    void removeItem(GameObject item)
    {
        //Method can be used when the item needs to be removed from the inventory
    }
}
