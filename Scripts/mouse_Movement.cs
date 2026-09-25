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

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

    }

    // Update is called once per frame
    void Update()
    {
        Vector2 mouseDelta = new Vector2(Mouse.current.delta.x.ReadValue(), Mouse.current.delta.y.ReadValue());
        HandleMouseMovement(mouseDelta);
    }

    private void HandleMouseMovement(Vector2 mouseDelta)
    {
        mouseLook += -mouseDelta.y * mouseSens * Time.deltaTime;
        mouseLook = Mathf.Clamp(mouseLook, -mouseLimit, mouseLimit);
        mainCamera.transform.localRotation = Quaternion.Euler(mouseLook, 0.0f, 0.0f);
        transform.rotation *= Quaternion.Euler(0.0f, mouseDelta.x * mouseSens * Time.deltaTime, 0.0f);
    }
}
