using UnityEngine;
using System.Collections.Generic;
/**
 * List that holds the player's items. 
 * @author Tanib Momen
 */

[CreateAssetMenu(fileName = "New Item Database", menuName = "Assets/ItemDatabase")]
public class ItemDatabase : ScriptableObject
{
    public List<Item> playerItems = new List<Item>(); // List that holds the items that the player has. 

    
}
