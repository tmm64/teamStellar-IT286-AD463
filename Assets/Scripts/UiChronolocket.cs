using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class Uichronolocket : MonoBehaviour
{
    
    [SerializeField] Sprite spriteClosed,spriteOpened; // Array of sprites for the chronolocket
    private Image spriteDisplay;
    

    private void Awake()
    {
        spriteDisplay = GetComponent<Image>();
        chronoActive(false);// Set the initial sprite to the first sprite in the array
    }
    public void chronoActive(bool isActive)
    {
        if (isActive)
        {
            spriteDisplay.sprite = spriteOpened;
        }
        else
        {
            spriteDisplay.sprite = spriteClosed;
        }
    }

}
