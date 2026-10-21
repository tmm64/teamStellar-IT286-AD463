using UnityEngine;
using System.Collections.Generic;
[CreateAssetMenu(fileName = "New Item Database", menuName = "Assets/ItemDatabase")]
public class ItemDatabase : ScriptableObject
{
    public List<Item> playerItems = new List<Item>(); // Doing a list instead, dictionaries are lowkey a headache

    
}
