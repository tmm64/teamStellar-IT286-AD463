using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;
using Unity.VisualScripting;
using NUnit.Framework.Constraints;
[CreateAssetMenu(fileName = "New Item Database", menuName = "Assets/ItemDatabase")]
public class ItemDatabase : ScriptableObject
{
    [SerializeField]
    public Dictionary<int, Item> allItems = new Dictionary<int, Item>(); // Dictionary to store items with their IDs as keys
     
}
