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
 *  - Pages: when there are more items than fit (Slots Per Page), Previous/Next buttons and a "1 / 2" label appear. They
 *    hide when everything fits on one page.  [Claude Code]
 *  - Keyboard / controller cursor: move a highlight between the slots, Inspect the highlighted item, Back out of the
 *    Inspect view, and change pages, with no mouse needed. The mouse still works exactly as before.  [Claude Code]
 *  - While the inventory is open the player's movement is paused, so buttons shared with the inventory (B, A, R3...)
 *    can't crouch, jump or crawl the player underneath it.  [Claude Code]
 *  - Shows the item's current description from Database.GetDescription, so descriptions changed during play appear.  [Claude Code]
 *
 * HOW TO ADD ONTO IT
 *  - Tools > Inventory > Add Page Buttons To InventoryCanvas creates the page controls in the prefab.
 *  - If the slot art changes size, change Slots Per Page to match how many fit.
 *  - Anything that changes what's shown should finish by calling UpdateSlots().
 *
 * HOW THE CONTROLS WORK (where the player's input is read)  [Claude Code]
 *  Start() finds every action once (from the project's Input Actions, so keyboard and gamepad both work):
 *     Action               Keyboard              Gamepad          In the inventory
 *     Player/Inventory     E                     Select / View    open / close the inventory
 *     Player/Move          W A S D               left stick       move the highlight between slots (cursor)
 *     Player/Interact      F                     Y / north        Inspect the highlighted item
 *     UI/Cancel            Esc                   B / east         Inspect view: back to the grid. Grid: close the inventory
 *     Player/PreviousPage  left arrow key        LB               previous page straight away
 *     Player/NextPage      right arrow key       RB               next page straight away
 *     (mouse)              click a slot, click Inspect, click the page arrows: unchanged
 *  Update() every frame:
 *   1. Inventory pressed -> OpenInventory() / CloseInventory() (Tanib's original code).
 *   2. Inspect view showing -> only Back is read: ClosePanel() returns to the grid.
 *   3. Grid showing -> Back pressed (Esc / B) closes the inventory, like E / Select. Otherwise HandleGridInput():
 *        PreviousPage / NextPage pressed -> ChangePage(-1 / +1), keeping the highlight in the same spot.
 *        Move pushed -> MoveCursor(): the highlight goes to the slot next to it ON SCREEN. Pushing right on a slot with
 *          nothing to its right (the right-hand column), or left on the left-hand column, turns the page instead, and
 *          the highlight lands on the same row at the other side.
 *        Interact pressed -> InspectHighlighted(): selects the highlighted slot and opens the Inspect view, exactly as if
 *          it had been clicked and then the Inspect button clicked.
 *  The arrow keys are also part of Move. While the left/right arrow (a page key) is held, Move's left/right is ignored,
 *  so on keyboard the arrows only change pages and W/A/S/D move the highlight.
 *  ESC AND THE MOUSE CURSOR: mouse_Movement also listens for Esc, to free the cursor. CloseInventory() records the frame
 *  it closed on (ClosedThisFrame), and mouse_Movement ignores an Esc press while the inventory is open or on the frame it
 *  closed, so closing with Esc leaves the cursor locked for playing, whichever script runs first that frame.
 *  The highlight is the slot's own "selected" art (the same sprite as when the mouse hovers it), shown by selecting
 *  the slot in Unity's EventSystem.
 * ====================================================================================================
 */

using UnityEngine;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using System;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

/**
 * Inventory script, responsible for the Inventory UI. 
 * @author Tanib Momen
 */
public class Inventory : MonoBehaviour
{   //This is a part of the InventoryCanvas prefab, make sure theres an EventSystem in the scene!!!
    // public static Inventory Instance { get; private set; } // might not need this anymore if we're instancing the Database

    private InputAction inputInventory;

    // [Claude Code] Added: keyboard / controller controls for the grid (see HOW THE CONTROLS WORK at the top).
    private InputAction inputMove;         // Player/Move: W A S D / arrows, gamepad left stick -> move the highlight
    private InputAction inputInteract;     // Player/Interact: F, gamepad Y -> Inspect the highlighted item
    private InputAction inputBack;         // UI/Cancel: Esc, gamepad B -> leave the Inspect view
    private InputAction inputPreviousPage; // Player/PreviousPage: left arrow key, gamepad LB
    private InputAction inputNextPage;     // Player/NextPage: right arrow key, gamepad RB
    // Turn Move into one step per push (no hold-to-repeat, so holding right can't run through several pages).
    private readonly PlayerControls.DirectionSteps cursorX = new PlayerControls.DirectionSteps();
    private readonly PlayerControls.DirectionSteps cursorY = new PlayerControls.DirectionSteps();

    // [Claude Code] Added: the cursor. pageSlots are the slots on the current page (in the order they were created);
    // slotCells is where each one sits on screen as (column, row), row 0 being the top row; cursor is the highlighted one.
    private readonly List<InventorySlot> pageSlots = new List<InventorySlot>();
    private readonly List<Vector2Int> slotCells = new List<Vector2Int>();
    private int cursor;
    // [Claude Code] Added: player movement scripts switched off while the inventory is open (switched back on when it closes).
    private readonly List<Behaviour> pausedWhileOpen = new List<Behaviour>();

    // [Claude Code] Added: the frame the inventory last closed on. Other scripts that use Esc (mouse_Movement, and a pause
    // menu later) check ClosedThisFrame so the Esc press that closed the inventory doesn't also do their own thing.
    private int closedOnFrame = -1;
    public bool ClosedThisFrame => Time.frameCount == closedOnFrame;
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

    // [Claude Code] Added: the HUD's suitcase icon changes to the open suitcase while the inventory is open (like the
    // Chronolocket icon), instead of this canvas showing its own copy, which scaled differently on other screen sizes.
    [Header("HUD Suitcase Icon")]
    [Tooltip("Switch the player HUD's suitcase icon to the open suitcase while the inventory is open, and hide this canvas's own open-suitcase image.")]
    public bool swapHudSuitcaseIcon = true;
    [Tooltip("The HUD's suitcase icon. Leave empty to find the HUD image called \"buttonInventory\".")]
    public Image hudSuitcaseIcon;
    [Tooltip("The open suitcase sprite. Leave empty to use the sprite of this canvas's \"openedInventory\" image.")]
    public Sprite hudSuitcaseOpenSprite;
    private Sprite hudSuitcaseClosedSprite;
    private GameObject ownOpenSuitcase;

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
        // [Claude Code] INPUT SETUP: find the grid's actions once (keyboard and gamepad bindings come with them).
        inputMove = PlayerControls.Find(PlayerControls.MoveName);
        inputInteract = PlayerControls.Find(PlayerControls.InteractName);
        inputBack = PlayerControls.Find(PlayerControls.BackName);
        inputPreviousPage = PlayerControls.Find(PlayerControls.PreviousPageName);
        inputNextPage = PlayerControls.Find(PlayerControls.NextPageName);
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

        // [Claude Code] Added: keyboard / controller controls while the inventory is open.
        if (!menuOpened) return;

        // INSPECT VIEW: Back (Esc / B) returns to the grid, the same as clicking the Inspect view's back button.
        if (inventoryInspectPanel.activeSelf)
        {
            if (inputBack != null && inputBack.WasPressedThisFrame()) ClosePanel();
            return;
        }

        if (!inventoryMenu.activeSelf) return;

        // GRID, BACK (Esc / B): close the inventory, the same as pressing E / Select.
        if (inputBack != null && inputBack.WasPressedThisFrame())
        {
            CloseInventory();
            return;
        }

        // GRID: move the highlight, change pages, Inspect.
        HandleGridInput();
    }

    // [Claude Code] Added method: the grid's controls (see HOW THE CONTROLS WORK at the top).
    private void HandleGridInput()
    {
        // QUICK PAGE CHANGE (left/right arrow keys, LB/RB): WasPressedThisFrame() is true on the frame the button goes down.
        if (inputPreviousPage != null && inputPreviousPage.WasPressedThisFrame()) { ChangePage(-1); return; }
        if (inputNextPage != null && inputNextPage.WasPressedThisFrame()) { ChangePage(1); return; }

        // MOVE THE HIGHLIGHT (W A S D / left stick). Move.x: -1 left, +1 right. Move.y: +1 up, -1 down.
        // The arrow keys are part of Move too, so while a page key is held its left/right is ignored here.
        Vector2 move = inputMove != null ? inputMove.ReadValue<Vector2>() : Vector2.zero;
        bool pageKeyHeld = (inputPreviousPage != null && inputPreviousPage.IsPressed()) ||
                           (inputNextPage != null && inputNextPage.IsPressed());
        int right = cursorX.Step(pageKeyHeld ? 0f : move.x);
        int up = cursorY.Step(move.y);
        if (right != 0) MoveCursor(right, 0);
        else if (up != 0) MoveCursor(0, -up); // rows are counted from the top, so "up" is the row before (row - 1)

        // INSPECT (F / Y): same as clicking the highlighted slot and then the Inspect button.
        if (inputInteract != null && inputInteract.WasPressedThisFrame()) InspectHighlighted();
    }

    // [Claude Code] Added method: moves the highlight one slot in a direction (columnStep: -1 left / +1 right,
    // rowStep: -1 up / +1 down). Pushing past the left or right edge of the grid turns the page.
    private void MoveCursor(int columnStep, int rowStep)
    {
        RefreshCells();
        if (pageSlots.Count == 0) return;
        cursor = Mathf.Clamp(cursor, 0, pageSlots.Count - 1);
        Vector2Int here = slotCells[cursor];

        // 1. Is there a slot right next to this one in that direction? Go there.
        int next = FindSlot(here.x + columnStep, here.y + rowStep);
        if (next >= 0) { SetCursor(next); return; }

        // 2. Nothing to the right (the right-hand edge): next page, landing on the same row's FIRST slot.
        if (columnStep > 0 && currentPage < PageCount - 1)
        {
            GoToPage(currentPage + 1);
            RefreshCells();
            SetCursor(Nearest(0, here.y));
            return;
        }

        // 3. Nothing to the left (the left-hand edge): previous page, landing on the same row's LAST slot.
        if (columnStep < 0 && currentPage > 0)
        {
            GoToPage(currentPage - 1);
            RefreshCells();
            SetCursor(Nearest(int.MaxValue / 2, here.y));
            return;
        }

        // 4. Up/down into a row that is shorter than this one (the last page may not be full): closest slot in that row.
        if (rowStep != 0 && RowExists(here.y + rowStep)) SetCursor(Nearest(here.x, here.y + rowStep));
    }

    // [Claude Code] Added method: LB/RB or the arrow keys. Turns the page and keeps the highlight in the same spot (or
    // the closest slot to it, if the new page has fewer items).
    private void ChangePage(int direction)
    {
        RefreshCells();
        Vector2Int spot = pageSlots.Count > 0 ? slotCells[Mathf.Clamp(cursor, 0, pageSlots.Count - 1)] : Vector2Int.zero;
        int before = currentPage;
        GoToPage(currentPage + direction);
        if (currentPage == before) return; // already on the first / last page
        RefreshCells();
        SetCursor(Nearest(spot.x, spot.y));
    }

    // [Claude Code] Added method: Inspect with the keyboard / controller. Clicks the highlighted slot (selects its item and
    // shows its details) and then does what the Inspect button does.
    private void InspectHighlighted()
    {
        if (pageSlots.Count == 0) return;
        cursor = Mathf.Clamp(cursor, 0, pageSlots.Count - 1);
        pageSlots[cursor].SlotSelected();
        InspectItem();
    }

    // [Claude Code] Added method: highlights slot index and selects its item (shows its name and description), exactly like
    // clicking it with the mouse.
    private void SetCursor(int index)
    {
        if (index < 0 || index >= pageSlots.Count) return;
        cursor = index;
        pageSlots[cursor].SlotSelected();
        HighlightCursor();
    }

    // [Claude Code] Added method: shows the highlight by selecting the slot in Unity's EventSystem, which switches its Button
    // to the "Selected" sprite (the same art as when the mouse hovers over it).
    private void HighlightCursor()
    {
        if (EventSystem.current == null || pageSlots.Count == 0 || !inventoryMenu.activeInHierarchy) return;
        cursor = Mathf.Clamp(cursor, 0, pageSlots.Count - 1);
        EventSystem.current.SetSelectedGameObject(pageSlots[cursor].gameObject);
    }

    // [Claude Code] Added method: works out where each slot is on screen, as (column, row).
    // Why: the grid (a GridLayoutGroup) can fill down the columns instead of along the rows, so the order the slots were
    // created in doesn't always match where they appear. Reading their real positions always matches what the player sees.
    private void RefreshCells()
    {
        slotCells.Clear();
        if (pageSlots.Count == 0) return;
        // Make the grid place any slots created this frame before reading positions.
        if (inventoryLayout.gameObject.activeInHierarchy)
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)inventoryLayout);

        // Every different x position is a column (left to right); every different y position is a row (top to bottom).
        List<int> columns = new List<int>();
        List<int> rows = new List<int>();
        foreach (InventorySlot slot in pageSlots)
        {
            Vector2 p = ((RectTransform)slot.transform).anchoredPosition;
            if (!columns.Contains(Mathf.RoundToInt(p.x))) columns.Add(Mathf.RoundToInt(p.x));
            if (!rows.Contains(Mathf.RoundToInt(p.y))) rows.Add(Mathf.RoundToInt(p.y));
        }
        columns.Sort();
        rows.Sort();
        rows.Reverse(); // higher y is higher on screen, so the top row comes first

        foreach (InventorySlot slot in pageSlots)
        {
            Vector2 p = ((RectTransform)slot.transform).anchoredPosition;
            slotCells.Add(new Vector2Int(columns.IndexOf(Mathf.RoundToInt(p.x)), rows.IndexOf(Mathf.RoundToInt(p.y))));
        }
    }

    // [Claude Code] Added helpers for the cursor.
    // The slot at exactly (column, row), or -1 if there isn't one.
    private int FindSlot(int column, int row) => slotCells.IndexOf(new Vector2Int(column, row));

    private bool RowExists(int row)
    {
        foreach (Vector2Int cell in slotCells) if (cell.y == row) return true;
        return false;
    }

    // The slot closest to (column, row): the same row if possible, then the nearest column.
    private int Nearest(int column, int row)
    {
        int best = -1;
        long bestScore = long.MaxValue;
        for (int i = 0; i < slotCells.Count; i++)
        {
            long score = Mathf.Abs(slotCells[i].y - row) * 100000L + Mathf.Abs(slotCells[i].x - column);
            if (score < bestScore) { bestScore = score; best = i; }
        }
        return best;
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
            // [Claude Code] Hidden first: Destroy only happens at the end of the frame, and the cursor needs the grid to
            // lay out the NEW slots straight away (hidden slots are ignored by the grid).
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
        pageSlots.Clear(); // [Claude Code]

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

                // [Claude Code] Added: clicking a slot with the mouse also moves the keyboard / controller highlight to it.
                int slotIndex = pageSlots.Count;
                slot.slotSelected += _ => cursor = slotIndex;
                // [Claude Code] Added: switch off Unity's built-in UI navigation on the slot, so only this script moves the
                // highlight (otherwise W/A/S/D would move it twice: once here and once by the EventSystem).
                Button button = slot.GetComponent<Button>();
                if (button != null) button.navigation = new Navigation { mode = Navigation.Mode.None };
                pageSlots.Add(slot);
            }
            index++;
        }

        UpdatePageControls(pageCount);

        // [Claude Code] Keep the highlight on a slot that still exists (e.g. after an item was used up).
        cursor = Mathf.Clamp(cursor, 0, Mathf.Max(0, pageSlots.Count - 1));
        if (menuOpened) HighlightCursor();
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
            HighlightCursor(); // [Claude Code] show the highlight again on the slot that was inspected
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
        ShowHudSuitcase(false); // [Claude Code]
        menuOpened = false;
        closedOnFrame = Time.frameCount; // [Claude Code] lets mouse_Movement ignore the Esc press that closed it
        // [Claude Code] Added: clear the highlight and give the player their movement back.
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        foreach (Behaviour behaviour in pausedWhileOpen) if (behaviour != null) behaviour.enabled = true;
        pausedWhileOpen.Clear();
        Time.timeScale = 1;
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
    }

    public void OpenInventory()
    {
        inventoryMenu.SetActive(true);
        foreach (GameObject button in InventoryCanvas) button.SetActive(true);
        ShowHudSuitcase(true); // [Claude Code]
        menuOpened = true;
        // [Claude Code] Added: pause the player's movement, so buttons the inventory shares (e.g. B = Crouch, A = Jump,
        // R3 = Crawl) don't also move the player while it's open. Switched back on in CloseInventory().
        foreach (player_Movement movement in FindObjectsByType<player_Movement>(FindObjectsSortMode.None))
        {
            if (!movement.enabled) continue;
            movement.enabled = false;
            pausedWhileOpen.Add(movement);
        }
        // [Claude Code] Added: the highlight starts on the first item of the page; a direction already held (e.g. still
        // walking) is ignored until it's let go.
        cursorX.Reset();
        cursorY.Reset();
        RefreshCells();
        SetCursor(0);
        Time.timeScale = 0;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    // [Claude Code] Added: open/closed suitcase on the player HUD (see the HUD Suitcase Icon settings).
    private void ShowHudSuitcase(bool open)
    {
        if (!swapHudSuitcaseIcon) return;
        if (ownOpenSuitcase == null && InventoryCanvas != null)
            ownOpenSuitcase = Array.Find(InventoryCanvas, g => g != null && g.name == "openedInventory");
        if (hudSuitcaseIcon == null)
            foreach (Image image in FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (image.name == "buttonInventory") { hudSuitcaseIcon = image; break; }
        if (hudSuitcaseOpenSprite == null && ownOpenSuitcase != null && ownOpenSuitcase.TryGetComponent(out Image own))
            hudSuitcaseOpenSprite = own.sprite;
        if (hudSuitcaseIcon == null || hudSuitcaseOpenSprite == null) return; // nothing to swap: keep the old behaviour

        if (ownOpenSuitcase != null) ownOpenSuitcase.SetActive(false); // the HUD icon shows it instead
        if (open)
        {
            if (hudSuitcaseIcon.sprite != hudSuitcaseOpenSprite) hudSuitcaseClosedSprite = hudSuitcaseIcon.sprite;
            hudSuitcaseIcon.sprite = hudSuitcaseOpenSprite;
        }
        else if (hudSuitcaseClosedSprite != null) hudSuitcaseIcon.sprite = hudSuitcaseClosedSprite;
    }
}
