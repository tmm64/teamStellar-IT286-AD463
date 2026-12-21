/*
 * ====================================================================================================
 * ItemDatabase.cs  (ScriptableObject asset holding the player's item lists)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Originally written by Tanib Momen for the team. Edited, updated and iterated on by Peter using Claude Code
 *    (Anthropic's AI coding assistant). Sections added or changed with Claude Code are marked "[Claude Code]".
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Holds the lists of items the player starts with. At runtime the Database makes a copy of this asset and works on the
 *  copy, so items collected while playing never change the asset and every new playthrough starts fresh.
 *
 * FEATURES
 *  - Starting Items: given every time the game starts (editor and builds).  [Claude Code]
 *  - Editor Test Items: extra items given only when playing in the Unity editor, for testing. Builds ignore them.  [Claude Code]
 *  - Player Items: the player's current items, filled in at runtime (anything typed into the asset is ignored).
 *  - All Items: every Item asset in the project, filled in automatically in the editor, so saved games can be loaded.  [Claude Code]
 *
 * HOW TO ADD ONTO IT
 *  - To give the player a new item at the start, add it to Starting Items in the asset's Inspector.
 *  - For a new kind of item list, add a List<Item> field here and copy it into the runtime copy in Database.cs.
 * ====================================================================================================
 */

using UnityEngine;
using System.Collections.Generic;
/**
 * Holds the item lists the player starts with. At runtime the Database works on a copy of this asset,
 * so items collected while playing never change the asset and every new playthrough starts fresh.
 * @author Tanib Momen
 */

[CreateAssetMenu(fileName = "New Item Database", menuName = "Assets/ItemDatabase")]
public class ItemDatabase : ScriptableObject
{
    // [Claude Code] Added: the starting-items and editor-test-items lists, so the inventory resets each playthrough
    // instead of keeping items saved in the asset. Database.cs reads these when the game starts.
    [Tooltip("Given to the player every time the game starts, in the editor and in builds.")]
    public List<Item> startingItems = new List<Item>();

    [Tooltip("Testing only: also given at start, but only when playing in the Unity editor. Builds ignore this list.")]
    public List<Item> editorTestItems = new List<Item>();

    [Tooltip("The player's current items. Filled in at runtime from the two lists above; anything typed here in the asset is ignored.")]
    public List<Item> playerItems = new List<Item>();

    // [Claude Code] Added: every item in the project, so a saved game (which stores item names) can find the items again.
    [Tooltip("Every Item asset in the project. Filled in automatically in the editor; used to load saved games. No need to edit it.")]
    public List<Item> allItems = new List<Item>();

    // ====================================================================================================
    // EDITOR-ONLY SECTION (#if UNITY_EDITOR ... #endif)  [Claude Code]
    // What #if UNITY_EDITOR means: everything between it and #endif only exists while working in the Unity Editor. When
    // the game is built, Unity leaves this code out, because UnityEditor tools (like AssetDatabase) don't exist in a build.
    //
    // WHAT IT DOES: whenever this asset is loaded or changed in the editor, it searches the project for every Item asset
    //   and fills the All Items list with them. A saved game remembers items by name, and this list is how the game finds
    //   the item again when the save is loaded, so new items are covered without anyone having to add them by hand.
    // WHAT IT LOOKS LIKE: the All Items list in this asset's Inspector fills itself in. Nothing else changes.
    // ====================================================================================================
#if UNITY_EDITOR
    // Waits one editor tick first: searching the project while Unity is still loading this asset isn't allowed.
    private void OnValidate() => UnityEditor.EditorApplication.delayCall += () => { if (this != null) RefreshAllItems(); };

    public void RefreshAllItems()
    {
        List<Item> found = new List<Item>();
        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:Item"))
        {
            Item item = UnityEditor.AssetDatabase.LoadAssetAtPath<Item>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
            if (item != null) found.Add(item);
        }
        found.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        bool same = found.Count == allItems.Count;
        for (int i = 0; same && i < found.Count; i++) same = found[i] == allItems[i];
        if (same) return;
        allItems = found;
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}
