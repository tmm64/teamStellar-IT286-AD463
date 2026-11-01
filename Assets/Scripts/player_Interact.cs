
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.EventSystems.StandaloneInputModule;
/**
 * Interaction script when near an interactable object the player can interact with it whether it be an item or an NPC 
 * @author Steven Flores Camacho
 */

public class player_Interact : MonoBehaviour
{
    
    [SerializeField] private float interactRange = 3f;
    private Vector2 mousePos;
    private InputAction inputInteract;
    private Camera mainCamera;
    private float nearestDistance;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        inputInteract = InputSystem.actions.FindAction("Interact");
        mainCamera = GetComponentInChildren<Camera>();
    }

    // Update is called once per frame
    void Update()
    {
        if (inputInteract == null)
            return;
        if (inputInteract.IsPressed())
        {
            tryInteract();
        }

    }
    // This method checks if the player is near an interactable object and if so, it calls the Interact method on that object
    private void tryInteract()
    {
        mousePos = Mouse.current.position.ReadValue();

        Ray ray = mainCamera.ScreenPointToRay(mousePos);

        if (Physics.Raycast(ray, out RaycastHit hit, interactRange))
        {
            IInteractable interactable = hit.collider.GetComponent<IInteractable>();
            if (interactable != null)
            {
                interactable.Interact();
            }
        }
    }
}