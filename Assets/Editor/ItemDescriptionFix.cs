/*
 * ====================================================================================================
 * ItemDescriptionFix.cs  (Editor tool: Tools > Inventory > Fix Item Description Text)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  The inventory's item description (InventoryCanvas prefab > InventoryDescription > ItemDescriptionPanel >
 *  ItemDescription) looked squished and blurry: its parent, InventoryDescription, is scaled unevenly (about 0.61 wide x
 *  1.53 tall), which squeezed every letter sideways and stretched it upwards. The rest of the panel (frame, picture,
 *  name) was laid out around that scale, so it is left alone. This only fixes the description text:
 *   - gives it the opposite scale, so its letters are their true shape (sharp, not squished),
 *   - sizes it to fill the right-hand column under the item's name, with no hidden margins,
 *   - makes the letters a little thicker (a copy of the font's material with Face Dilate raised:
 *     Assets/TextMesh Pro/Fonts/JosefinSans Description Thick.mat), still bold and gold as before,
 *   - auto-sizes it between Min and Max so long descriptions still fit.
 *  Running it again just applies the same settings again.
 * ====================================================================================================
 */

using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

public static class ItemDescriptionFix
{
    private const string PrefabPath = "Assets/Prefabs/InventoryCanvas.prefab";
    private const string ThickMaterialPath = "Assets/TextMesh Pro/Fonts/JosefinSans Description Thick.mat";

    // The description's area on screen (in canvas units, 1920 x 1080), inside the dark box in InventoryDescription's right column, with padding.
    private static readonly Vector2 AreaSize = new Vector2(194f, 390f);
    // Where its centre is, in InventoryDescription's own units, measured from its centre (the right column, under the name).
    private static readonly Vector2 AreaCentre = new Vector2(668f, -32f);
    private const float Thickness = 0.18f; // Face Dilate: 0 = the font as it is, ~0.3 = very thick
    private const float MinSize = 18f, MaxSize = 27f;

    // For running without opening the editor: Unity -batchmode -executeMethod ItemDescriptionFix.RunBatch
    public static void RunBatch() => Apply();

    [MenuItem("Tools/Inventory/Fix Item Description Text")]
    private static void Apply()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Transform t = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "ItemDescription");
            Transform area = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "InventoryDescription");
            TMP_Text text = t != null ? t.GetComponent<TMP_Text>() : null;
            if (text == null || area == null || !t.IsChildOf(area)) { Debug.LogError("Item Description Fix: ItemDescription not found under InventoryDescription."); return; }

            // The scale everything between InventoryDescription (included) and the description's parent adds up to.
            Vector3 parentScale = Vector3.one;
            for (Transform p = t.parent; p != null; p = p.parent)
            {
                parentScale = Vector3.Scale(parentScale, p.localScale);
                if (p == area) break;
            }
            RectTransform rect = (RectTransform)t;
            RectTransform parentRect = (RectTransform)t.parent;
            rect.localScale = new Vector3(1f / parentScale.x, 1f / parentScale.y, 1f);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = AreaSize; // true size on screen now that the scales cancel out
            // AreaCentre is in InventoryDescription's units; turn it into the panel's (its parent's) position. Done with
            // local positions only: the prefab's top canvas object has a scale of 0, so world positions can't be used.
            var chain = new System.Collections.Generic.List<Transform>();
            for (Transform p = t.parent; p != area; p = p.parent) chain.Insert(0, p);
            Vector2 point = AreaCentre;
            foreach (Transform p in chain)
                point = new Vector2((point.x - p.localPosition.x) / p.localScale.x, (point.y - p.localPosition.y) / p.localScale.y);
            rect.anchoredPosition = point - parentRect.rect.center;

            // A little thicker: the font's own material with Face Dilate raised (a copy, so other texts aren't changed).
            TMP_FontAsset font = text.font;
            Material thick = AssetDatabase.LoadAssetAtPath<Material>(ThickMaterialPath);
            if (thick == null && font != null)
            {
                thick = new Material(font.material) { name = "JosefinSans Description Thick" };
                AssetDatabase.CreateAsset(thick, ThickMaterialPath);
            }
            if (thick != null)
            {
                thick.SetFloat(ShaderUtilities.ID_FaceDilate, Thickness);
                EditorUtility.SetDirty(thick);
                text.fontSharedMaterial = thick;
            }

            text.margin = Vector4.zero;
            text.characterSpacing = 0.5f;
            text.lineSpacing = 6f;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.enableAutoSizing = true;
            text.fontSizeMin = MinSize;
            text.fontSizeMax = MaxSize;
            text.fontSize = MaxSize;

            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log($"Item Description Fix: done (scale {rect.localScale.x:0.###} x {rect.localScale.y:0.###}, {AreaSize.x} x {AreaSize.y}, thickness {Thickness}).");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
