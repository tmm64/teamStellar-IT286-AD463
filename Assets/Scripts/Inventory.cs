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
{   //This is a part of the InventoryCanvas prefab, make sure theres an EventSystem in the scene!!!
    // public static Inventory Instance { get; private set; } // might not need this anymore if we're instancing the Database

    private InputAction inputInventory;
    public GameObject inventoryMenu;
    public Image itemSprite;
    public Image itemSpriteChosen;
    public TextMeshProUGUI itemName;
    public TextMeshProUGUI itemDescription;
    public Transform inventoryLayout;
    public InventorySlot slotPrefab;
    public bool menuOpened; // is the menu opened?
    public GameObject inventoryInspectPanel;
    public GameObject InspectBackButton;
    public GameObject[] InventoryCanvas;
    private bool slotChosen;
  


    void Start()
    {
        inputInventory = InputSystem.actions.FindAction("Inventory");
        inventoryMenu.SetActive(false);
        menuOpened = false;
        slotChosen = false;
        Database.Instance.inventoryUpdate += UpdateSlots;
        UpdateSlots();
        Debug.Log("UI set");
        Time.timeScale = 1;
    }

    private void OnDestroy()
    {
        if (Database.Instance != null)
        {
            Database.Instance.inventoryUpdate -= UpdateSlots;
        }
    }

    // Update is called once per frame
    /**
    * Handles input logic, pauses the game and opens inventory when the E key is pressed. 
    */
    void Update()
    {
        if (inputInventory.WasPressedThisFrame() && !menuOpened)
        {
           OpenInventory();

        }
        else if (inputInventory.WasPressedThisFrame() && menuOpened)
        {
            if (inventoryInspectPanel.activeSelf) return;
               
            CloseInventory();
        }

    }

    /**
    * This function takes the item and uses the information within it's container to populate their description in the inventory. This is mostly for when the item is selected
    * @param Item that will be displayed in the inventory
    */
    public void SetUISelected(Item i)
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
     * When a new item is added to the inventory, it will destroy all the existing slots and then re-add them.
     */
    private void UpdateSlots()
    {
        foreach (Transform child in inventoryLayout)
        {
            Destroy(child.gameObject);
        }

        foreach (Item item in Database.Instance.items.playerItems)
        {
            if (item == null) continue;
            InventorySlot slot = Instantiate(slotPrefab, inventoryLayout);
            slot.Set(item);
            slot.slotSelected += OnSlotSelected;


        }
    }

    /**
     * WIP: This should be called when the "Inspect" button is pressed. It should look into the inventorySlot and take the image for better inspection. Will probably have to add more stuff to InventorySlot.cs later
     */
    public void InspectItem()
    {
        if (slotChosen == false) return;
        inventoryMenu.SetActive(false);
        Debug.Log("Inventory menu set to false");
        inventoryInspectPanel.SetActive(true);
        InspectBackButton.SetActive(true);
    }

    public void ClosePanel()
    {
        if (inventoryMenu.activeSelf) CloseInventory();
        else
        {
            inventoryInspectPanel.SetActive(false);
            inventoryMenu.SetActive(true);
            slotChosen = false;
        }
    }

    private void OnSlotSelected(Item item)
    {
        slotChosen = true;
        SetUISelected(item);
    }

    public void CloseInventory()
    {
        inventoryMenu.SetActive(false);
        foreach (GameObject button in InventoryCanvas) button.SetActive(false);
        menuOpened = false;
        Time.timeScale = 1;
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
    }

    public void OpenInventory()
    {
        inventoryMenu.SetActive(true);
        foreach (GameObject button in InventoryCanvas) button.SetActive(true);
        menuOpened = true;
        Time.timeScale = 0;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }
}
