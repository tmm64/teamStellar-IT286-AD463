using UnityEngine;

/**
 * Script for identifying and pairing chronolocket pads across scenes.
 * Each pad has a unique ID so it can be paired with its counterpart in the other scene.
 * @author Tanib Momen
 */
public class LocketPad : MonoBehaviour
{
    [SerializeField] public int padID = 1;
    
    public int GetPadID()
    {
        return padID;
    }
}
