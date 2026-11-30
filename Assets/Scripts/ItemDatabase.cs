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
    [Tooltip("Given to the player every time the game starts, in the editor and in builds.")]
    public List<Item> startingItems = new List<Item>();

    [Tooltip("Testing only: also given at start, but only when playing in the Unity editor. Builds ignore this list.")]
    public List<Item> editorTestItems = new List<Item>();

    [Tooltip("The player's current items. Filled in at runtime from the two lists above; anything typed here in the asset is ignored.")]
    public List<Item> playerItems = new List<Item>();
}
