using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class chronolocketOpenClose : MonoBehaviour
{
    
   
    [SerializeField] Sprite spriteClosed,spriteOpened; // Array of sprites for the chronolocket
    private Image spriteDisplay;

    private void Awake()
    {
        spriteDisplay = GetComponent<Image>();
        spriteDisplay.sprite = spriteClosed; // Set the initial sprite to the first sprite in the array
    }
    private void OnTriggerStay(Collider other)
    {
        Debug.Log("OnTriggerStay called with: " + other.gameObject.name + " | Tag: " + other.tag);
        Debug.Log("Checking tag match: '" + other.tag + "' == 'LocketActive' ? " + other.gameObject.CompareTag("LocketActive"));
        if (other.gameObject.CompareTag("Player"))
        {
            Debug.Log("Tag matched! Changing sprite to: " + spriteOpened.name);
            spriteDisplay.sprite = spriteOpened;
        }
        else
        {
            Debug.LogWarning("Tag did NOT match! Expected 'LocketActive' but got '" + other.tag + "'");
        }
    }

    // When the player exits the trigger collider
    private void OnTriggerExit(Collider other)
    {
        Debug.Log("OnTriggerExit called with: " + other.gameObject.name + " | Tag: " + other.tag);
        if (other.gameObject.CompareTag("LocketActive"))
        {
            Debug.Log("Tag matched! Reverting sprite to: " + spriteClosed.name);
            spriteDisplay.sprite = spriteClosed;
        }
    }
}
