using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Stellar.Mystery
{
    [DefaultExecutionOrder(-100)]
    public sealed class MysteryInteractor : MonoBehaviour
    {
        public Camera playerCamera;
        [Tooltip("Assign the Inventory component on this scene's InventoryCanvas.")]
        public Inventory inventory;
        public MysteryDialogue dialogue;
        public TMP_Text promptText;
        [Min(0.1f)] public float reach = 3f;
        [Tooltip("Include walls as well as interactables, so you cannot interact through walls.")]
        public LayerMask raycastLayers = ~0;
        public string keyboardBinding = "<Keyboard>/f";
        public string controlLabel = "F / gamepad north";
        private InputAction interact;

        private void Awake()
        {
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
            interact = new InputAction("Mystery Interact", InputActionType.Button, keyboardBinding);
            interact.AddBinding("<Gamepad>/buttonNorth");
        }

        private void OnEnable() { interact?.Enable(); }
        private void OnDisable() { interact?.Disable(); SetPrompt(""); }
        private void OnDestroy() { interact?.Dispose(); }

        private void Update()
        {
            if (dialogue == null || playerCamera == null) { SetPrompt(""); return; }
            bool pressed = interact.WasPressedThisFrame();
            if (dialogue.IsOpen)
            {
                SetPrompt(controlLabel + " — Continue");
                if (pressed) dialogue.Advance();
                return; // The final advance never interacts with another object in this frame.
            }
            if (inventory != null && inventory.inventoryMenu != null &&
                inventory.inventoryMenu.activeInHierarchy)
            { SetPrompt(""); return; }

            MysteryInteractable target = null;
            Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
            if (Physics.Raycast(ray, out RaycastHit hit, reach, raycastLayers, QueryTriggerInteraction.Ignore))
                target = hit.collider.GetComponentInParent<MysteryInteractable>();
            if (target == null || !target.CanInteract) { SetPrompt(""); return; }
            SetPrompt(controlLabel + " — " + target.prompt);
            if (pressed) target.Interact(dialogue);
        }

        private void SetPrompt(string value) { if (promptText != null) promptText.text = value; }
    }
}
