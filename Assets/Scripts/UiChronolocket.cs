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
        spriteDisplay.sprite = spriteClosed; // Set the initial sprite to the first sprite in the array
    }
    private void OnTriggerStay(Collider other)
    {
        if (IsPlayer(other) && other.gameObject.tag == "LocketActive")
        {
            spriteDisplay.sprite = spriteOpened;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (IsPlayer(other))
        {
            spriteDisplay.sprite = spriteClosed;
        }
    }
    private bool IsPlayer(Collider other)
    {
        
        CharacterController controller = other.GetComponentInParent<CharacterController>();
        Debug.Log(controller ? controller.name : other.name);
        return controller != null && controller.CompareTag("Player");
    }
}
