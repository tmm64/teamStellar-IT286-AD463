/*
 * ====================================================================================================
 * Inventory.cs  (the inventory screen)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Originally written by Tanib Momen for the team. Edited, updated and iterated on by Peter using Claude Code
 *    (Anthropic's AI coding assistant). Sections added or changed with Claude Code are marked "[Claude Code]".
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Runs the inventory UI: opening and closing the inventory, building a slot for each item in the player's Database,
 *  and showing an item's name, picture and description when it's selected.
 *
 * FEATURES
 *  - Opens/closes the inventory and rebuilds the slots whenever the Database reports a change.
 *  - Pages: when there are more items than fit (Slots Per Page), Previous/Next buttons, a "1 / 2" label and the arrow keys
 *    (or A/D) flip pages. The controls hide when everything fits on one page.  [Claude Code]
 *  - Shows the item's current description from Database.GetDescription, so descriptions changed during play appear.  [Claude Code]
 *
 * HOW TO ADD ONTO IT
 *  - Tools > Inventory > Add Page Buttons To InventoryCanvas creates the page controls in the prefab.
 *  - If the slot art changes size, change Slots Per Page to match how many fit.
 *  - Anything that changes what's shown should finish by calling UpdateSlots().
 * ====================================================================================================
 */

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

    // [Claude Code] Added: inventory pages (settings, optional controls, and how many pages there are).
    [Header("Pages")]
    [Tooltip("How many slots fit on one page of the grid. The current art fits 12 (6 columns x 2 rows).")]
    [Min(1)] public int slotsPerPage = 12;
    [Tooltip("Optional: button that goes to the previous page. Hidden when everything fits on one page.")]
    public Button previousPageButton;
    [Tooltip("Optional: button that goes to the next page. Hidden when everything fits on one page.")]
    public Button nextPageButton;
    [Tooltip("Optional: text showing the page, e.g. '1 / 2'. Hidden when everything fits on one page.")]
    public TextMeshProUGUI pageLabel;
    private int currentPage;

    private int PageCount
    {
        get
        {
            int count = 0;
            foreach (Item item in Database.Instance.items.playerItems)
                if (item != null) count++;
            return Mathf.Max(1, Mathf.CeilToInt(count / (float)slotsPerPage));
        }
    }
  


    void Start()
    {
        inputInventory = InputSystem.actions.FindAction("Inventory");
        inventoryMenu.SetActive(false);
        menuOpened = false;
        slotChosen = false;
        // [Claude Code] Added: hook up the page buttons.
        if (previousPageButton != null) previousPageButton.onClick.AddListener(PreviousPage);
        if (nextPageButton != null) nextPageButton.onClick.AddListener(NextPage);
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

        // [Claude Code] Added.
        // Arrow keys (or A/D) flip pages while the grid is showing.
        if (menuOpened && inventoryMenu.activeSelf && Keyboard.current != null)
        {
            if (Keyboard.current.leftArrowKey.wasPressedThisFrame || Keyboard.current.aKey.wasPressedThisFrame) PreviousPage();
            else if (Keyboard.current.rightArrowKey.wasPressedThisFrame || Keyboard.current.dKey.wasPressedThisFrame) NextPage();
        }
    }

    // [Claude Code] Added: page controls (also callable from buttons).
    public void NextPage() => GoToPage(currentPage + 1);
    public void PreviousPage() => GoToPage(currentPage - 1);

    public void GoToPage(int page)
    {
        int clamped = Mathf.Clamp(page, 0, PageCount - 1);
        if (clamped == currentPage) return;
        currentPage = clamped;
        UpdateSlots();
    }

    /**
    * This function takes the item and uses the information within it's container to populate their description in the inventory. This is mostly for when the item is selected
    * @param Item that will be displayed in the inventory
    */
    public void SetUISelected(Item i)
    {
        if (itemName != null) itemName.text = i.itemName;
        // [Claude Code] Changed: shows the description as updated this playthrough.
        if (itemDescription != null) itemDescription.text = Database.GetDescription(i);
        if (itemSpriteChosen != null)
        {
            itemSpriteChosen.sprite = i.itemSprite;
            itemSpriteChosen.enabled = i.itemSprite != null;
        }
    }

    /**
     * When the inventory changes or the page flips, destroy the existing slots and re-add the ones for the current page.
     */
    private void UpdateSlots()
    {
        foreach (Transform child in inventoryLayout)
        {
            Destroy(child.gameObject);
        }

        // [Claude Code] Changed: only the current page's items get slots.
        // Stay on the same page, unless removing items made it disappear.
        int pageCount = PageCount;
        currentPage = Mathf.Clamp(currentPage, 0, pageCount - 1);
        int first = currentPage * slotsPerPage;

        int index = 0;
        foreach (Item item in Database.Instance.items.playerItems)
        {
            if (item == null) continue;
            if (index >= first && index < first + slotsPerPage)
            {
                InventorySlot slot = Instantiate(slotPrefab, inventoryLayout);
                slot.Set(item);
                slot.slotSelected += OnSlotSelected;
            }
            index++;
        }

        UpdatePageControls(pageCount);
    }

    // [Claude Code] Added method: shows/hides and enables the page controls and updates the label.
    private void UpdatePageControls(int pageCount)
    {
        bool multiplePages = pageCount > 1;
        if (previousPageButton != null)
        {
            previousPageButton.gameObject.SetActive(multiplePages);
            previousPageButton.interactable = currentPage > 0;
        }
        if (nextPageButton != null)
        {
            nextPageButton.gameObject.SetActive(multiplePages);
            nextPageButton.interactable = currentPage < pageCount - 1;
        }
        if (pageLabel != null)
        {
            pageLabel.gameObject.SetActive(multiplePages);
            pageLabel.text = $"{currentPage + 1} / {pageCount}";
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
