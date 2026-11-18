using UnityEngine;
using UnityEngine.InputSystem;

/**
 * This script handles mouse movement for a first-person camera in Unity.
 * It allows the player to look around using the mouse, with sensitivity and limits on vertical rotation.
 * The cursor is locked to the center of the screen when the game starts or when the left mouse button is clicked.
 * Pressing the Escape key unlocks the cursor and makes it visible.
 * author: Steven Flores Camacho
 */
public class mouse_Movement : MonoBehaviour
{
    [SerializeField] private float mouseLook = 0.0f;
    [SerializeField] private float mouseSens = 8.0f;
    [SerializeField] private float mouseLimit = 88.0f;
    public Inventory inventoryRef; //This gets populated at runtime !!!
    private Camera mainCamera;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        mainCamera = GetComponentInChildren<Camera>();
        inventoryRef = FindAnyObjectByType<Inventory>();
        LockCursor();
    }

    private void OnEnable()
    {
        LockCursor();
    }

    private void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // Update is called once per frame
    void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            if (inventoryRef.menuOpened)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return;
            }
            LockCursor();
        }

        if (Cursor.lockState != CursorLockMode.Locked || mouse == null)
        {
            return;
        }

        Vector2 mouseDelta = new Vector2(mouse.delta.x.ReadValue(), mouse.delta.y.ReadValue());
        HandleMouseMovement(mouseDelta);
    }
    // Lock the cursor to the center of the screen and make it invisible
    private void LockCursor()
    {
        
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
    // Handle mouse movement and apply rotation to the camera and player
    private void HandleMouseMovement(Vector2 mouseDelta)
    {
        mouseLook += -mouseDelta.y * mouseSens * Time.deltaTime;
        mouseLook = Mathf.Clamp(mouseLook, -mouseLimit, mouseLimit);
        mainCamera.transform.localRotation = Quaternion.Euler(mouseLook, 0.0f, 0.0f);
        transform.rotation *= Quaternion.Euler(0.0f, mouseDelta.x * mouseSens * Time.deltaTime, 0.0f);
    }
}
