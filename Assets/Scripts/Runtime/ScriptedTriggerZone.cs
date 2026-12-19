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
 *  - Push Back (blocker): while the player is inside, they're pushed back out (Away From Center, or along/against the
 *    blue arrow), so the zone works as an invisible wall, e.g. behind the Ballroom bars. It can be switched on/off in the
 *    Inspector, by flags (Push Only When Flags / Stop Pushing When Flags) or from UnityEvents (EnablePushBack,
 *    DisablePushBack, TogglePushBack), and can show a line when it pushes.  [Claude Code]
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

        // [Claude Code] Added: Push Back turns the zone into a blocker that pushes the player back out (e.g. behind the bar).
        // It can be switched on and off in the Inspector, by flags, or from UnityEvents (EnablePushBack / DisablePushBack).
        public enum PushDirection { AwayFromCenter, AlongBlueArrow, AgainstBlueArrow }

        [Header("Push Back (blocker)")]
        [Tooltip("Pushes the player back out while they're inside the zone, so they can't get through. Untick to let them walk through.")]
        public bool pushBack;
        [Tooltip("Away From Center: out through whichever side they came in. Along/Against Blue Arrow: always toward/away from the zone's forward (Z) direction.")]
        public PushDirection pushDirection = PushDirection.AwayFromCenter;
        [Tooltip("How fast the player is pushed, in meters per second. Keep it above the sprint speed (9.25) so they can't push through.")]
        [Min(0.1f)] public float pushSpeed = 12f;
        [Tooltip("Keeps pushing this many seconds after the player leaves the zone, so they end up a little clear of it.")]
        [Min(0f)] public float pushOutTime = 0.15f;
        [Tooltip("Optional: the zone only pushes once all of these flags are set (e.g. the bar closes later in the story).")]
        public string[] pushOnlyWhenFlags;
        [Tooltip("Optional: the zone stops pushing for good once any of these flags is set (e.g. bar-unlocked), so the player can walk through.")]
        public string[] stopPushingWhenFlags;
        [Tooltip("Optional: shown each time the player is pushed back, e.g. \"I shouldn't go back there.\" (at most once per Push Line Cooldown).")]
        [TextArea(2, 6)] public string[] pushLines;
        [Tooltip("Optional: speaker ID for each push line, in the same order. A single ID applies to every line.")]
        public string[] pushSpeakerIds;
        [Tooltip("Seconds before the push lines can show again.")]
        [Min(0f)] public float pushLineCooldown = 4f;

        // True while the zone's lines are waiting for another dialogue to close.
        private bool dialoguePending;

        // [Claude Code] Added: push-back state (the player's controller while inside, and when pushing stops after leaving).
        private CharacterController pushedPlayer;
        private bool playerInside;
        private float pushUntil = float.NegativeInfinity;
        private float lastPushLineTime = float.NegativeInfinity;

        /// <summary>True when the zone is pushing the player back right now (Push Back on, and its flags allow it).</summary>
        public bool IsPushing =>
            pushBack && FlagTracker.Current.HasAll(pushOnlyWhenFlags) && !AnyFlag(stopPushingWhenFlags);

        // [Claude Code] Added: switch the push on/off from UnityEvents or other scripts (e.g. a StoryInteractable's On Completed).
        public void EnablePushBack() => pushBack = true;
        public void DisablePushBack() => pushBack = false;
        public void TogglePushBack() => pushBack = !pushBack;
        public void SetPushBack(bool on) => pushBack = on;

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
            PushPlayer(); // [Claude Code] Added: push-back.

            if (!dialoguePending || dialogue == null || dialogue.IsOpen) return;
            dialoguePending = false;
            dialogue.Show(dialogueLines, dialogueSpeakerIds, null);
        }

        // [Claude Code] Added method: moves the player out of the zone each frame while they're inside (and briefly after).
        private void PushPlayer()
        {
            if (pushedPlayer == null) return;
            if (!pushedPlayer.enabled || !pushedPlayer.gameObject.activeInHierarchy) { ClearPlayer(); return; } // e.g. took the stairs
            if (!playerInside && Time.time > pushUntil) { pushedPlayer = null; return; }
            if (!IsPushing) return;
            pushedPlayer.Move(PushDirectionFor(pushedPlayer.transform.position) * (pushSpeed * Time.deltaTime));
        }

        // [Claude Code] Added method: which way to push (always flat, so the player is never pushed into the floor or the air).
        private Vector3 PushDirectionFor(Vector3 playerPosition)
        {
            Vector3 dir;
            switch (pushDirection)
            {
                case PushDirection.AlongBlueArrow: dir = transform.forward; break;
                case PushDirection.AgainstBlueArrow: dir = -transform.forward; break;
                default: dir = playerPosition - GetComponent<BoxCollider>().bounds.center; break;
            }
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) // standing exactly on the centre: fall back to the blue arrow's opposite
            {
                dir = -transform.forward;
                dir.y = 0f;
            }
            return dir.sqrMagnitude < 1e-4f ? Vector3.back : dir.normalized;
        }

        // [Claude Code] Added: the player leaving the zone (pushing continues for Push Out Time).
        private void OnTriggerExit(Collider other)
        {
            if (pushedPlayer == null || other.GetComponentInParent<CharacterController>() != pushedPlayer) return;
            playerInside = false;
            pushUntil = Time.time + pushOutTime;
        }

        private void OnDisable() => ClearPlayer();

        private void ClearPlayer()
        {
            pushedPlayer = null;
            playerInside = false;
        }

        // [Claude Code] Added method: shows the push lines (not more often than Push Line Cooldown, and never over other dialogue).
        private void ShowPushLines()
        {
            if (pushLines == null || pushLines.Length == 0 || Time.time < lastPushLineTime + pushLineCooldown) return;
            if (dialogue == null) dialogue = FindAnyObjectByType<DialogueUI>();
            if (dialogue == null || dialogue.IsOpen) return;
            lastPushLineTime = Time.time;
            dialogue.Show(pushLines, pushSpeakerIds, null);
        }

        private static bool AnyFlag(string[] flags)
        {
            if (flags == null) return false;
            foreach (string flag in flags)
                if (!string.IsNullOrWhiteSpace(flag) && FlagTracker.Current.HasFlag(flag)) return true;
            return false;
        }

        // ====================================================================================================
        // EDITOR-ONLY SECTION (#if UNITY_EDITOR ... #endif)
        // What #if UNITY_EDITOR means: everything between it and #endif only exists while working in the Unity Editor.
        // When the game is built, Unity leaves this code out completely, as if it was never written. That's needed because
        // editor-only tools (UnityEditor.*, Scene-view drawing, Inspector checks) don't exist in a built game and would
        // otherwise stop the build from compiling. None of it affects gameplay.
        //
        // WHAT IT DOES: [Claude Code] Added. OnDrawGizmosSelected() is called by Unity only in the Scene view, only while this zone is
        //   selected, and only when Push Back is ticked. It shows the area that pushes the player out and which way they get
        //   pushed, so the bar blockers can be placed and aimed without playing.
        // WHAT IT LOOKS LIKE: With the zone selected, the Scene view shows an ORANGE wireframe box the size of the zone's BoxCollider. If
        //   Push Direction is Along Blue Arrow or Against Blue Arrow, an orange line with a small ball on the end comes out
        //   of the centre, pointing the way the player will be pushed. (Away From Center shows only the box, because the
        //   direction depends on where the player is standing.) Nothing shows if Push Back is off or there's no BoxCollider.
        // ====================================================================================================
#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (!pushBack || !TryGetComponent(out BoxCollider box)) return;
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.9f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(box.center, box.size);
            Gizmos.matrix = Matrix4x4.identity;
            if (pushDirection == PushDirection.AwayFromCenter) return;
            Vector3 dir = pushDirection == PushDirection.AlongBlueArrow ? transform.forward : -transform.forward;
            Vector3 from = box.bounds.center;
            Gizmos.DrawLine(from, from + dir * 1.5f);
            Gizmos.DrawSphere(from + dir * 1.5f, 0.1f);
        }
#endif

        // MAIN STEP: when the player enters and the zone hasn't fired yet (and its flags are set), record it, then run its actions.
        private void OnTriggerEnter(Collider other)
        {
            if (!IsPlayer(other)) return;

            // [Claude Code] Added: remember the player's controller for push-back (works even after the event below has fired).
            CharacterController controller = other.GetComponentInParent<CharacterController>();
            if (controller != null)
            {
                pushedPlayer = controller;
                playerInside = true;
                if (IsPushing) ShowPushLines();
            }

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
