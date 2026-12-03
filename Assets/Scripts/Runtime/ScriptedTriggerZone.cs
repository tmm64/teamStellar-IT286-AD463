using UnityEngine;
using UnityEngine.Events;

// Attach to a GameObject with a BoxCollider. Runs a scripted event the first time the player enters it.


    [RequireComponent(typeof(BoxCollider))]
    public class ScriptedTriggerZone : MonoBehaviour
    {
        [Tooltip("Recorded in FlagTracker so this zone fires only once, even across scene changes. Filled in automatically if left blank.")]
        public string eventId;
        [Tooltip("Optional: flags that must all be set before the zone fires. If they are not set, the player can enter again later.")]
        public string[] requiredFlags;
        [Tooltip("Flags this zone sets when it fires.")]
        public string[] flagsToSet;

        [Header("Dialogue")]
        [Tooltip("Optional: assign a DialogueUI, or leave empty to use the one in the scene.")]
        public DialogueUI dialogue;
        [TextArea(2, 6)] public string[] dialogueLines;
        [Tooltip("Optional: speaker ID for each line above, in the same order. A single ID applies to every line. Blank uses the default text color. IDs come from a DialogueSpeakerPalette.")]
        public string[] dialogueSpeakerIds;

        [Header("Animation")]
        [Tooltip("Optional: an Animator that gets the trigger below when the zone fires.")]
        public Animator animator;
        public string animatorTrigger;

        [Header("Extra")]
        [Tooltip("Extra actions to run when the zone fires, such as sounds or other scripts.")]
        public UnityEvent onTriggered = new UnityEvent();

        private bool dialoguePending;

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(eventId)) eventId = System.Guid.NewGuid().ToString("N");
            // Trigger events need the collider to be a trigger.
            GetComponent<BoxCollider>().isTrigger = true;
        }

        private void Update()
        {
            if (!dialoguePending || dialogue == null || dialogue.IsOpen) return;
            dialoguePending = false;
            dialogue.Show(dialogueLines, dialogueSpeakerIds, null);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsPlayer(other)) return;

            FlagTracker progress = FlagTracker.Current;
            if (progress.IsComplete(eventId) || !progress.HasAll(requiredFlags)) return;

            // Record before running actions, so the same zone cannot fire twice.
            progress.Complete(eventId, flagsToSet);

            if (animator != null && !string.IsNullOrWhiteSpace(animatorTrigger))
                animator.SetTrigger(animatorTrigger);

            if (dialogueLines != null && dialogueLines.Length > 0) ShowDialogue();

            onTriggered.Invoke();
        }

        private static bool IsPlayer(Collider other) =>
            other.CompareTag("Player") || other.GetComponentInParent<PlayerInteractor>() != null;

        private void ShowDialogue()
        {
            if (dialogue == null) dialogue = FindAnyObjectByType<DialogueUI>();
            if (dialogue == null)
            {
                Debug.LogError("ScriptedTriggerZone has dialogue lines but no DialogueUI was found in the scene.", this);
                return;
            }

            // If another dialogue is open, show these lines once it closes.
            if (dialogue.IsOpen) dialoguePending = true;
            else dialogue.Show(dialogueLines, dialogueSpeakerIds, null);
        }
    }
