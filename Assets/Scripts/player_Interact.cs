
using UnityEngine;
using UnityEngine.InputSystem;
using Stellar.Mystery;

/**
 * Interaction script when near an interactable object the player can interact with it whether it be an item or an NPC 
 * @author Steven Flores Camacho
 */

public class player_Interact : MonoBehaviour
{
    [SerializeField] private float interactRange = 3f;
    [SerializeField] private MysteryDialogue dialogue;
    private InputAction inputInteract;
    private Camera mainCamera;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        inputInteract = InputSystem.actions.FindAction("Interact");
        mainCamera = GetComponentInChildren<Camera>();
        if (dialogue == null)
            dialogue = GetComponentInChildren<MysteryDialogue>();

        if (inputInteract == null)
            Debug.LogError("The Input System action 'Interact' could not be found.", this);
        if (mainCamera == null)
            Debug.LogError("player_Interact requires a Camera on this GameObject or one of its children.", this);
        if (dialogue == null)
            Debug.LogError("Assign a MysteryDialogue component to player_Interact or add one to a child GameObject.", this);
    }

    // Update is called once per frame
    void Update()
    {
        if (inputInteract == null || mainCamera == null || dialogue == null)
            return;

        if (inputInteract.WasPressedThisFrame())
        {
            if (dialogue.IsOpen)
            {
                dialogue.Advance();
                return;
            }

            tryInteract();
        }
    }

    // This method checks if the player is near an interactable object and if so, it calls the Interact method on that object
    private void tryInteract()
    {
        if (Mouse.current == null)
            return;

        Vector2 mousePos = Mouse.current.position.ReadValue();
        Ray ray = mainCamera.ScreenPointToRay(mousePos);

        if (Physics.Raycast(ray, out RaycastHit hit, interactRange))
        {
            MysteryInteractable interactable = hit.collider.GetComponentInParent<MysteryInteractable>();
            if (interactable != null)
                interactable.Interact(dialogue);
        }
    }
}