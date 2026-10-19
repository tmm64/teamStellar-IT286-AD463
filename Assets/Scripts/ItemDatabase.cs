using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;
using Unity.VisualScripting;
using NUnit.Framework.Constraints;
[CreateAssetMenu(fileName = "New Item Database", menuName = "Assets/ItemDatabase")]
public class ItemDatabase : ScriptableObject
{
    public List<Item> playerItems; // Doing a list instead, dictionaries are lowkey a headache

    
}
