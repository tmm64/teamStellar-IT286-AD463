using UnityEngine;
using UnityEngine.InputSystem;

namespace Stellar.Mystery
{
    // Only used in the generated example scene. Keep your team's controller in the real game.
    [RequireComponent(typeof(CharacterController))]
    public sealed class MysteryDemoWalker : MonoBehaviour
    {
        public Transform view;
        private CharacterController controller;
        private float pitch;
        private void Awake() { controller = GetComponent<CharacterController>(); }
        private void Start() { LockCursor(); }
        private void OnDisable() { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        private void OnEnable() { LockCursor(); }

        private void LockCursor() { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }

        private void Update()
        {
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keys == null) return;
            if (keys.escapeKey.wasPressedThisFrame)
            { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) LockCursor();
            if (Cursor.lockState != CursorLockMode.Locked) return;
            if (Inventory.Instance != null && Inventory.Instance.inventoryMenu != null &&
                Inventory.Instance.inventoryMenu.activeInHierarchy) return;
            if (mouse != null && view != null)
            {
                Vector2 delta = mouse.delta.ReadValue() * 0.12f;
                transform.Rotate(0, delta.x, 0);
                pitch = Mathf.Clamp(pitch - delta.y, -80, 80);
                view.localRotation = Quaternion.Euler(pitch, 0, 0);
            }
            float x = (keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0);
            float z = (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0);
            Vector3 direction = Vector3.ClampMagnitude(transform.right * x + transform.forward * z, 1);
            controller.SimpleMove(direction * 3f);
        }
    }
}
