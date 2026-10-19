using UnityEngine;
using UnityEngine.InputSystem;

public class mouse_Movement : MonoBehaviour
{
    [SerializeField] private float mouseLook = 0.0f;
    [SerializeField] private float mouseSens = 25.0f;
    [SerializeField] private float mouseLimit = 88.0f;

    private Camera mainCamera;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        mainCamera = GetComponentInChildren<Camera>();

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
            LockCursor();
        }

        if (Cursor.lockState != CursorLockMode.Locked || mouse == null)
        {
            return;
        }

        Vector2 mouseDelta = new Vector2(mouse.delta.x.ReadValue(), mouse.delta.y.ReadValue());
        HandleMouseMovement(mouseDelta);
    }

    private void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void HandleMouseMovement(Vector2 mouseDelta)
    {
        mouseLook += -mouseDelta.y * mouseSens * Time.deltaTime;
        mouseLook = Mathf.Clamp(mouseLook, -mouseLimit, mouseLimit);
        mainCamera.transform.localRotation = Quaternion.Euler(mouseLook, 0.0f, 0.0f);
        transform.rotation *= Quaternion.Euler(0.0f, mouseDelta.x * mouseSens * Time.deltaTime, 0.0f);
    }
}
