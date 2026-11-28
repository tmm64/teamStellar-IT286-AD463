using System;
using UnityEngine;
using UnityEngine.Events;




// A component on the same GameObject as a StoryInteractable that takes over the interaction with its own menu
// (for example the Gramophone). Once MenuAvailable is true, the StoryInteractable still plays any pending
// once-only event first, then opens this menu instead of its repeatable events or locked lines.
public interface IInteractionMenu
{
    bool MenuAvailable { get; }
    string MenuPrompt { get; }
    void OpenMenu(DialogueUI dialogue);
}

    [Serializable]
    public class StoryEvent
    {
        [Tooltip("Recorded in FlagTracker when this event completes. Filled in automatically if left blank.")]
        public string eventId;
        [Tooltip("Optional: prompt shown for this event. Leave blank to use the main prompt.")]
        public string prompt;
        public bool onceOnly = true;
        [TextArea(2, 6)] public string[] dialogueLines;
        [Tooltip("Optional: speaker ID for each line above, in the same order. A single ID applies to every line.")]
        public string[] dialogueSpeakerIds;
        [Tooltip("Runs the completion actions without showing any dialogue box.")]
        public bool silent;
        [Tooltip("Flags that must all be set before this event can run.")]
        public string[] requiredFlags;
        public Item[] requiredItems;
        [Tooltip("Removes the Required Items from the inventory when this event completes (one-time use, e.g. a key).")]
        public bool consumeRequiredItems;
        public string[] flagsToSet;
        public Item itemToCollect;
        public UnityEvent onCompleted = new UnityEvent();
    }

    public class StoryInteractable : MonoBehaviour
    {   
        [Tooltip("Unique across scenes; use the same ID only for the same logical event in different scenes.")]
        public string eventId;
        public string prompt = "Inspect";
        public bool onceOnly = true;
        public bool hideAfterCompletion;
        [TextArea(2, 6)] public string[] dialogueLines;
        [Tooltip("Optional: speaker ID for each line above, in the same order. A single ID applies to every line. Blank uses the default text color. IDs come from a DialogueSpeakerPalette.")]
        public string[] dialogueSpeakerIds;
        [Tooltip("Runs the completion actions without showing any dialogue box.")]
        public bool silent;
        public string[] requiredFlags;
        public Item[] requiredItems;
        [Tooltip("Removes the Required Items from the inventory when this event completes (one-time use, e.g. a key).")]
        public bool consumeRequiredItems;
        [TextArea(2, 6)] public string[] lockedLines = { "I need another clue first." };
        [Tooltip("Optional: speaker ID for each locked line above, in the same order. A single ID applies to every line. Blank uses the default text color.")]
        public string[] lockedSpeakerIds;
        public string[] flagsToSet;
        public Item itemToCollect;
        public UnityEvent onCompleted = new UnityEvent();
        [Header("Additional Events")]
        [Tooltip("Extra conversations for this object, checked in order after the main event above. The first one whose required flags are set and that is not already completed is used. Leave onceOnly on to play it only once.")]
        public StoryEvent[] additionalEvents;
        private bool busy;
        private StoryEvent activeEvent;
        private FlagTracker progress;
        

        public bool CanInteract => isActiveAndEnabled && !busy && (MenuReady(out _, out _) || SelectEvent(out _) != null);

        public string CurrentPrompt
        {
            get
            {
                if (MenuReady(out IInteractionMenu menu, out StoryEvent pending))
                    return pending == null ? menu.MenuPrompt : PromptFor(pending);
                return PromptFor(SelectEvent(out _));
            }
        }

        private string PromptFor(StoryEvent e) => e != null && !string.IsNullOrWhiteSpace(e.prompt) ? e.prompt : prompt;

        // True when a menu component (e.g. Gramophone) on this object is available. Once-only events whose
        // requirements are met still play first: pending is that event, or null when the menu should open.
        private bool MenuReady(out IInteractionMenu menu, out StoryEvent pending)
        {
            pending = null;
            menu = GetComponent<IInteractionMenu>();
            if (menu == null || !menu.MenuAvailable) return false;
            for (int i = 0; i < EventCount; i++)
            {
                StoryEvent e = EventAt(i);
                if (e == null || !e.onceOnly || IsUnavailable(e) || !RequirementsMet(e)) continue;
                pending = e;
                break;
            }
            return true;
        }

        private void OnEnable()
        {
            progress = FlagTracker.Current;
            progress.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() { if (progress != null) progress.Changed -= Refresh; }

        private void Refresh()
        {
            if (hideAfterCompletion && AllEventsFinished()) gameObject.SetActive(false);
        }

        // Event 0 is the main event on this component; the rest come from additionalEvents.
        private StoryEvent EventAt(int index)
        {
            if (index == 0)
                return new StoryEvent
                {
                    eventId = eventId,
                    prompt = prompt,
                    onceOnly = onceOnly,
                    dialogueLines = dialogueLines,
                    dialogueSpeakerIds = dialogueSpeakerIds,
                    silent = silent,
                    requiredFlags = requiredFlags,
                    requiredItems = requiredItems,
                    consumeRequiredItems = consumeRequiredItems,
                    flagsToSet = flagsToSet,
                    itemToCollect = itemToCollect,
                    onCompleted = onCompleted,
                };
            return additionalEvents[index - 1];
        }

        private int EventCount => 1 + (additionalEvents != null ? additionalEvents.Length : 0);

        private static bool IsFinished(StoryEvent e) =>
            e.onceOnly && !string.IsNullOrWhiteSpace(e.eventId) && FlagTracker.Current.IsComplete(e.eventId);

        private static bool IsUnavailable(StoryEvent e) => string.IsNullOrWhiteSpace(e.eventId) || IsFinished(e);

        // Returns the first available event whose requirements are met. If none are, returns the main event
        // with locked=true so its locked lines play, but only while the main event itself is still available.
        private StoryEvent SelectEvent(out bool locked)
        {
            locked = false;
            for (int i = 0; i < EventCount; i++)
            {
                StoryEvent e = EventAt(i);
                if (e == null || IsUnavailable(e)) continue;
                if (RequirementsMet(e)) return e;
            }

            StoryEvent main = EventAt(0);
            if (IsUnavailable(main)) return null;
            locked = true;
            return main;
        }

        private bool AllEventsFinished()
        {
            for (int i = 0; i < EventCount; i++)
            {
                StoryEvent e = EventAt(i);
                if (e != null && !IsFinished(e)) return false;
            }
            return true;
        }

        private static bool RequirementsMet(StoryEvent e)
        {
            if (!FlagTracker.Current.HasAll(e.requiredFlags)) return false;
            if (e.requiredItems != null)
                foreach (Item item in e.requiredItems)
                    if (!Database.HasItem(item)) return false;
            return true;
        }

        public bool Interact(DialogueUI dialogue)
        {
            if (!CanInteract || dialogue == null) 
                return false;

            StoryEvent e = SelectEvent(out bool locked);
            bool useMenu = MenuReady(out IInteractionMenu menu, out StoryEvent pending);
            if (useMenu && pending != null)
            {
                e = pending;
                locked = false;
            }

            // Check if this is part of a combo lock puzzle
            ComboLockPuzzle comboLock = GetComponentInParent<ComboLockPuzzle>();
            if (comboLock != null)
            {
                comboLock.StartPuzzle();
                return true;
            }
            
            // Check if this is part of a safe lock puzzle
            SafeLockPuzzle safeLock = GetComponentInParent<SafeLockPuzzle>();
            if (safeLock != null)
            {
                safeLock.StartPuzzle();
                return true;
            }

            if (useMenu && pending == null)
            {
                menu.OpenMenu(dialogue);
                return true;
            }

            Gramophone gramophone = GetComponent<Gramophone>();
            if (gramophone != null) gramophone.PlayInspectMusic();

            if (locked) return dialogue.Show(lockedLines, lockedSpeakerIds, null);
            if (e.itemToCollect != null && !(Database.Instance != null && Database.Instance.items != null))
            {
                Debug.LogError("Cannot collect item: add an active Database component and assign its Items asset.", this);
                return false;
            }
            if (e.silent)
            {
                CompleteEvent(e);
                return true;
            }
            busy = true;
            activeEvent = e;
            if (dialogue.Show(e.dialogueLines, e.dialogueSpeakerIds, FinishReading)) return true;
            busy = false;
            activeEvent = null;
            return false;
        }

        private void FinishReading(bool readToEnd)
        {
            if (this == null) return;
            busy = false;
            StoryEvent e = activeEvent;
            activeEvent = null;
            if (e == null || !readToEnd) return;
            CompleteEvent(e);
        }

        private void CompleteEvent(StoryEvent e)
        {
            if (!isActiveAndEnabled || !RequirementsMet(e)) return;
            if (e.itemToCollect != null && !Database.TryAddItem(e.itemToCollect)) return;
            // Record progress before callbacks, so the same event cannot award twice.
            FlagTracker.Current.Complete(e.eventId, e.flagsToSet);
            if (e.consumeRequiredItems && e.requiredItems != null)
                foreach (Item item in e.requiredItems)
                    Database.RemoveItem(item);
            e.onCompleted.Invoke();
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(eventId)) eventId = System.Guid.NewGuid().ToString("N");
            if (additionalEvents == null) return;
            foreach (StoryEvent e in additionalEvents)
                if (e != null && string.IsNullOrWhiteSpace(e.eventId)) e.eventId = System.Guid.NewGuid().ToString("N");
        }

        internal void Interact()
        {
            throw new NotImplementedException();
        }
    }

