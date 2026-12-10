/*
 * ====================================================================================================
 * ScriptedTriggerZone.cs  (an invisible area that starts a story moment)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using GitHub Copilot in Visual Studio (Copilot's Claude agent), then edited, updated and iterated
 *    on with Copilot over several rounds of testing and feedback.
 *  - These explanatory comments were added afterwards with Claude Code; the code itself was not changed.
 *    Later change by Steven Flores Camacho: FindObjectOfType was updated to FindAnyObjectByType.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Put it on an object with a BoxCollider. The first time the player walks into the box (and its Required Flags are set),
 *  it runs a scripted event: sets flags, plays an animation trigger, shows dialogue and runs any extra actions. It's used
 *  for moments like the dialogue at the beginning of the game.
 *
 * FEATURES
 *  - Fires once per playthrough, recorded in FlagTracker by Event ID (filled in automatically), even across scene changes.
 *  - Required Flags: if they aren't set yet, nothing happens and the player can walk in again later.
 *  - Flags To Set, an Animator trigger, dialogue lines with speaker IDs, and an On Triggered UnityEvent.
 *  - If another dialogue is already open, the lines wait and show once it closes.
 *
 * HOW TO ADD ONTO IT
 *  - Set everything up in the Inspector; the BoxCollider is switched to a trigger automatically.
 *  - To add a new kind of action, add a field (with a [Tooltip]) and run it in OnTriggerEnter() after the event is recorded.
 *  - If the player isn't detected, check the player has the "Player" tag or a PlayerInteractor (see IsPlayer()).
 * ====================================================================================================
 */

using UnityEngine;
using UnityEngine.Events;

// Attach to a GameObject with a BoxCollider. Runs a scripted event the first time the player enters it.


    // Settings for when the zone fires (event ID, flags), what it shows (dialogue, animation) and extra actions.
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

        // True while the zone's lines are waiting for another dialogue to close.
        private bool dialoguePending;

        // Editor only: gives the zone a unique Event ID if it has none, and makes its BoxCollider a trigger.
        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(eventId)) eventId = System.Guid.NewGuid().ToString("N");
            // Trigger events need the collider to be a trigger.
            GetComponent<BoxCollider>().isTrigger = true;
        }

        // Shows the waiting lines as soon as the other dialogue closes.
        private void Update()
        {
            if (!dialoguePending || dialogue == null || dialogue.IsOpen) return;
            dialoguePending = false;
            dialogue.Show(dialogueLines, dialogueSpeakerIds, null);
        }

        // MAIN STEP: when the player enters and the zone hasn't fired yet (and its flags are set), record it, then run its actions.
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

        // The player is anything tagged "Player", or anything under the PlayerInteractor.
        private static bool IsPlayer(Collider other) =>
            other.CompareTag("Player") || other.GetComponentInParent<PlayerInteractor>() != null;

        // Shows the zone's lines, finding the DialogueUI in the scene if none is assigned.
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
