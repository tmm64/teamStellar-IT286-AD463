using System;
using UnityEngine;
using UnityEngine.Events;




    public class StoryInteractable : MonoBehaviour
    {   
        [Tooltip("Unique across scenes; use the same ID only for the same logical event in different scenes.")]
        public string eventId;
        public string prompt = "Inspect";
        public bool onceOnly = true;
        public bool hideAfterCompletion;
        [TextArea(2, 6)] public string[] dialogueLines;
        public string[] requiredFlags;
        public Item[] requiredItems;
        [TextArea(2, 6)] public string[] lockedLines = { "I need another clue first." };
        public string[] flagsToSet;
        public Item itemToCollect;
        public UnityEvent onCompleted = new UnityEvent();
        private bool busy;
        private FlagTracker progress;
        

        public bool CanInteract => isActiveAndEnabled && !busy &&
            !string.IsNullOrWhiteSpace(eventId) && (!onceOnly || !FlagTracker.Current.IsComplete(eventId));

        private void OnEnable()
        {
            progress = FlagTracker.Current;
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
            if (!FlagTracker.Current.HasAll(requiredFlags)) return false;
            if (requiredItems != null)
                foreach (Item item in requiredItems)
                    if (!Database.HasItem(item)) return false;
            return true;
        }

        public bool Interact(DialogueUI dialogue)
        {
            if (!CanInteract || dialogue == null) 
                return false;
            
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

            Gramophone gramophone = GetComponent<Gramophone>();
            if (gramophone != null)
        {
            gramophone.gramophoneSpeaker.PlayOneShot(gramophone.gramophoneMusic, gramophone.volume);
            Debug.Log("WEE WOOO WEE WOO*gramaphone sounds*");
            return true;
        }

        if (!RequirementsMet()) return dialogue.Show(lockedLines, null);
            if (itemToCollect != null && !(Database.Instance != null && Database.Instance.items != null))
            {
                Debug.LogError("Cannot collect item: add an active Database component and assign its Items asset.", this);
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
            if (itemToCollect != null && !Database.TryAddItem(itemToCollect)) return;
            // Record progress before callbacks, so the same event cannot award twice.
            FlagTracker.Current.Complete(eventId, flagsToSet);
            onCompleted.Invoke();
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(eventId)) eventId = System.Guid.NewGuid().ToString("N");
        }

        internal void Interact()
        {
            throw new NotImplementedException();
        }
    }

