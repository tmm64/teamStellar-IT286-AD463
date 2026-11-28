using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// One-time setup: adds Previous/Next page buttons and a page label to the InventoryCanvas prefab and wires them
// into the Inventory component. Every scene using the prefab picks them up. Safe to run again: existing ones are kept.
public static class AddInventoryPageButtons
{
    private const string PrefabPath = "Assets/Prefabs/InventoryCanvas.prefab";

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
