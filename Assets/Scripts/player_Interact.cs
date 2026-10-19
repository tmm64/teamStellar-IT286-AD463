
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.EventSystems.StandaloneInputModule;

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
    private void tryInteract()
    {
        mousePos = Mouse.current.position.ReadValue();

        Ray ray = mainCamera.ScreenPointToRay(mousePos);

        if (Physics.Raycast(ray, out RaycastHit hit, interactRange))
        {
            Debug.Log("Hit?");

            /*  if (hit.collider.TryGetComponent(enter the item thing here when making it and calling it, react)
              {
                 react.Interact();<-- this is for interact to call either npc dialouge or an item in inventory
              }*/


        }
    }
}