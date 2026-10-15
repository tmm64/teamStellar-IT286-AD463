using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using System;
using Unity.VisualScripting;

public class Inventory : MonoBehaviour
{   //This is a part of the InventoryCanvas prefab, make sure theres an EventSystem in the scene!!!
    public static Inventory Instance { get; private set; } //Singleton instance, whatever item scripts or anything that needs to interact with the inventory will use this instance.

    private InputAction inputInventory;
    public GameObject inventoryMenu;
    private bool menuOpened; // is the menu opened?


    public enum ItemType
    {
        Key,
        Clue,
        Profile,
        Interactable
    }

    //public List<Item> inventoryList = new List<Item>();
    //public Dictionary<int, GameObject> prefabs;
    //public Dictionary<int, Item> items;


    private void Awake()
    {
        // If there is an instance, and it's not me, delete myself.

        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            Debug.Log("Instance destroyed!");
            return;
        }
        /*else
        {
            Instance = this;
            Debug.Log("Instance kept!");
        }*/

        Instance = this;
        Debug.Log("Instance kept!");
        DontDestroyOnLoad(gameObject); //Inventory doesn't get destroyed after changing scenes.
        
    } 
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
        }
        else if (inputInventory.WasPressedThisFrame() && menuOpened)
        {
            // close the menu
            Debug.Log("Inventory closed !");
            inventoryMenu.SetActive(false);
            menuOpened = false;
        }
    }

    
}
