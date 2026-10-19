using UnityEngine;
using UnityEngine.Events;

namespace Stellar.Mystery
{
    public sealed class MysteryInteractable : MonoBehaviour
    {
        [Tooltip("Unique across scenes; use the same ID only for the same logical event in different scenes.")]
        public string eventId;
        public string prompt = "Inspect";
        public bool onceOnly = true;
        public bool hideAfterCompletion;
        [TextArea(2, 6)] public string[] dialogueLines;
        public string[] requiredFlags;
        public MysteryItem[] requiredItems;
        [TextArea(2, 6)] public string[] lockedLines = { "I need another clue first." };
        public string[] flagsToSet;
        public MysteryItem itemToCollect;
        public UnityEvent onCompleted = new UnityEvent();
        private bool busy;
        private MysteryProgress progress;

        public bool CanInteract => isActiveAndEnabled && !busy &&
            !string.IsNullOrWhiteSpace(eventId) && (!onceOnly || !MysteryProgress.Current.IsComplete(eventId));

        private void OnEnable()
        {
            progress = MysteryProgress.Current;
            progress.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() { if (progress != null) progress.Changed -= Refresh; }

        private void Refresh()
        {
            if (onceOnly && hideAfterCompletion && progress.IsComplete(eventId)) gameObject.SetActive(false);
        }

        private bool RequirementsMet()
        {
            if (!MysteryProgress.Current.HasAll(requiredFlags)) return false;
            if (requiredItems != null)
                foreach (MysteryItem item in requiredItems)
                    if (!MysteryInventoryBridge.Has(item)) return false;
            return true;
        }

        public bool Interact(MysteryDialogue dialogue)
        {
            if (!CanInteract || dialogue == null) return false;
            if (!RequirementsMet()) return dialogue.Show(lockedLines, null);
            if (itemToCollect != null && (Inventory.Instance == null || string.IsNullOrWhiteSpace(itemToCollect.id)))
            {
                Debug.LogError("Cannot collect item: add the team's InventoryCanvas and set a non-empty Mystery Item ID.", this);
                return false;
            }
            busy = true;
            if (dialogue.Show(dialogueLines, FinishReading)) return true;
            busy = false;
            return false;
        }

        private void FinishReading(bool readToEnd)
        {
            if (this == null) return;
            busy = false;
            if (!readToEnd || !isActiveAndEnabled || !RequirementsMet()) return;
            if (itemToCollect != null && !MysteryInventoryBridge.TryAdd(itemToCollect)) return;
            // Record progress before callbacks, so the same event cannot award twice.
            MysteryProgress.Current.Complete(eventId, flagsToSet);
            onCompleted.Invoke();
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(eventId)) eventId = System.Guid.NewGuid().ToString("N");
        }
    }
}
