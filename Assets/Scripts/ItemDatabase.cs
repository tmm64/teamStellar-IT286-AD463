using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;
using Unity.VisualScripting;
using NUnit.Framework.Constraints;
[CreateAssetMenu(fileName = "New Item Database", menuName = "Assets/ItemDatabase")]
public class ItemDatabase : ScriptableObject
{
    [SerializeField]
    public Dictionary<int, Item> allItems = new Dictionary<int, Item>(); // Dictionary to store all items in the scenes, might need to make one that stores what the player has (?)

     
}
