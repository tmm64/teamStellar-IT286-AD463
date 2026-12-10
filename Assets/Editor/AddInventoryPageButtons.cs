/*
 * ====================================================================================================
 * AddInventoryPageButtons.cs  (Editor tool: Tools > Inventory > Add Page Buttons To InventoryCanvas)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant), then edited, updated and iterated
 *    on with Claude Code over several rounds of testing and feedback.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  A one-time setup tool. It opens the InventoryCanvas prefab, adds a Previous button, a Next button and a page label
 *  ("1 / 2") to the inventory grid, connects them to the Inventory component's previousPageButton, nextPageButton and
 *  pageLabel fields, and saves the prefab. Every scene that uses the prefab gets the buttons automatically.
 *
 * FEATURES
 *  - Safe to run more than once: anything already assigned on the Inventory component is kept, not duplicated.
 *  - The buttons are parented to inventoryMenu so they hide together with the grid (e.g. while inspecting an item).
 *  - The buttons start hidden. Inventory.cs shows them only when there is more than one page of items.
 *  - Uses the same font as the item name text so the buttons match the rest of the UI.
 *
 * HOW TO ADD ONTO IT
 *  - To change the look, edit the created objects in the prefab afterwards (or change the sizes/colours in CreateButton and CreateLabel).
 *  - To add another control, write a Create... helper like CreateButton, call it from Run() only when the matching Inventory field is empty,
 *    and assign the result to that field so Inventory.cs can use it.
 *  - PrefabPath must point at the inventory prefab if it is ever moved or renamed.
 * ====================================================================================================
 */

using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// One-time setup: adds Previous/Next page buttons and a page label to the InventoryCanvas prefab and wires them
// into the Inventory component. Every scene using the prefab picks them up. Safe to run again: existing ones are kept.
// Static editor class: it only exists in the editor and is never part of the built game.
public static class AddInventoryPageButtons
{
    private const string PrefabPath = "Assets/Prefabs/InventoryCanvas.prefab";

    // MAIN STEP: loads the prefab into an isolated editing copy, adds whatever is missing, saves it back,
    // and always unloads the copy (the finally block) even if something fails part-way.
    [MenuItem("Tools/Inventory/Add Page Buttons To InventoryCanvas")]
    private static void Run()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Inventory inventory = root.GetComponentInChildren<Inventory>(true);
            if (inventory == null || inventory.inventoryMenu == null)
            {
                Debug.LogError($"[Inventory Pages] No Inventory with an inventoryMenu found in {PrefabPath}.");
                return;
            }

            // Parent to inventoryMenu so they hide with the grid (including while inspecting an item).
            RectTransform menu = (RectTransform)inventory.inventoryMenu.transform;
            TMP_FontAsset font = inventory.itemName != null ? inventory.itemName.font : null;

            if (inventory.previousPageButton == null)
                inventory.previousPageButton = CreateButton(menu, "PreviousPageButton", "<", new Vector2(0f, 0.5f), new Vector2(-90f, 0f), font);
            if (inventory.nextPageButton == null)
                inventory.nextPageButton = CreateButton(menu, "NextPageButton", ">", new Vector2(1f, 0.5f), new Vector2(90f, 0f), font);
            if (inventory.pageLabel == null)
                inventory.pageLabel = CreateLabel(menu, font);

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log($"[Inventory Pages] Page buttons added to {PrefabPath}. Move them in the prefab if you want them elsewhere.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // Builds one page button: a dark Image background, a Button using that image, and a big arrow text.
    // LayoutElement.ignoreLayout stops inventoryMenu's layout group from moving the button into the item grid.
    private static Button CreateButton(RectTransform parent, string name, string arrow, Vector2 anchor, Vector2 position, TMP_FontAsset font)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.GetComponent<LayoutElement>().ignoreLayout = true; // inventoryMenu has a layout group
        RectTransform rect = Place(go, parent, anchor, position, new Vector2(140f, 220f));

        Image background = go.GetComponent<Image>();
        background.color = new Color(0f, 0f, 0f, 0.6f);
        go.GetComponent<Button>().targetGraphic = background;

        TextMeshProUGUI text = CreateText(rect, arrow, 140f, font);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
        text.raycastTarget = false;

        go.SetActive(false); // Inventory shows it when there is more than one page
        return go.GetComponent<Button>();
    }

    // Builds the "page X / Y" label under the grid. Inventory.cs updates its text when the page changes.
    private static TextMeshProUGUI CreateLabel(RectTransform parent, TMP_FontAsset font)
    {
        TextMeshProUGUI text = CreateText(parent, "1 / 1", 64f, font);
        text.gameObject.name = "PageLabel";
        text.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        Place(text.gameObject, parent, new Vector2(0.5f, 0f), new Vector2(0f, -60f), new Vector2(400f, 100f));
        text.raycastTarget = false;
        text.gameObject.SetActive(false);
        return text;
    }

    // Shared helper: a centred white TextMeshPro text with the given size and font.
    private static TextMeshProUGUI CreateText(RectTransform parent, string value, float size, TMP_FontAsset font)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.text = value;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        return text;
    }

    // Shared helper: parents a UI object, anchors it to one point of the parent and sets its offset and size.
    private static RectTransform Place(GameObject go, RectTransform parent, Vector2 anchor, Vector2 position, Vector2 size)
    {
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.SetAsLastSibling();
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }
}
