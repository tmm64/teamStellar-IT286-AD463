using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using System;

public class Inventory : MonoBehaviour
{
    private InputAction inputInventory;
    public GameObject InventoryMenu;
    private bool menuOpened; // is the menu opened?

    //public List<Item> items = new List<Item>(); No idea what im doing with this yet - Tanib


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
}
