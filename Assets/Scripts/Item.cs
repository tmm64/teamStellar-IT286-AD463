using UnityEngine;
/**
 * Generic item container. 
 * @author Tanib Momen
 */
[CreateAssetMenu(fileName = "New Item", menuName = "Assets/Items")]
public class Item : ScriptableObject
{
    public string itemName;
    [TextArea]
    public string itemDescription;
    public int itemID;
    public Sprite itemSprite;

    
}
