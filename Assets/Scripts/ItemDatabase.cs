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
}
