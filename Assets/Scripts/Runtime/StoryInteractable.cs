/*
 * ====================================================================================================
 * StoryInteractable.cs  (any object the player can interact with in the story)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Originally written by Peter Balasis (generated with ChatGPT) for the team. Edited, updated and iterated on by Peter using Claude Code
 *    (Anthropic's AI coding assistant). Sections added or changed with Claude Code are marked "[Claude Code]".
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  The main story component. Put it on anything the player can interact with (notes, NPCs, suitcases, doors, puzzles).
 *  It holds one or more events: each has a prompt, dialogue lines, requirements (flags, items, stance) and results (flags
 *  to set, an item to collect, a UnityEvent). When the player interacts, it picks the first event that can play, shows its
 *  lines, then records it as complete in FlagTracker. Components that implement IInteractionMenu on the same object
 *  (SwingDoor, ClockPuzzle, SafeLockPuzzle, Gramophone, DialogueChoices) can take the interaction over.
 *
 * FEATURES
 *  - Main event plus Additional Events, chosen in list order; once-only events finish for good, others repeat.
 *  - Locked lines (with speaker IDs) play when nothing's requirements are met yet.  [Claude Code: speaker IDs]
 *  - IInteractionMenu hand-over: pending once-only events still play first, then the component's menu opens.  [Claude Code]
 *  - Required Stance (standing, crouching, crawling), Hidden When Flags, Hidden When Items, and Consume Required Items
 *    (e.g. using up a key).  [Claude Code]
 *  - Hide After Completion hides the object once every event is finished (e.g. a picked-up note).
 *  - Also Collect: more items given by the same event, on top of Item To Collect (e.g. everything in the safe).  [Claude Code]
 *  - On a SwingDoor with Share Events With Linked Doors on, the linked doors' Additional Events are offered here too,
 *    after this door's own (skipping Event IDs it already has), so a double door's event is set up on one half.  [Claude Code]
 *
 * HOW TO ADD ONTO IT
 *  - Add events in the Inspector; no code needed for normal story beats.
 *  - For new interactive behaviour (a new puzzle, a machine with a menu), write a component that implements IInteractionMenu
 *    and put it next to the StoryInteractable, like ClockPuzzle or SafeLockPuzzle, instead of adding special cases to Interact().
 *  - A new event requirement goes in StoryEvent, the main fields, EventAt() (to copy it), and RequirementsMet().
 *    A new result goes in CompleteEvent(). If it's a flag field, add its name to StoryFlagChecker's Fields table.
 * ====================================================================================================
 */

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;




// A component on the same GameObject as a StoryInteractable that takes over the interaction with its own menu
// (for example the Gramophone). Once MenuAvailable is true, the StoryInteractable still plays any pending
// once-only event first, then opens this menu instead of its repeatable events or locked lines.
// [Claude Code] Added: the hand-over interface used by SwingDoor, ClockPuzzle, SafeLockPuzzle, Gramophone and DialogueChoices.
public interface IInteractionMenu
{
    bool MenuAvailable { get; }
    string MenuPrompt { get; }
    void OpenMenu(DialogueUI dialogue);
}

    // How the player has to be positioned for an event to happen (see player_Movement's crouch and crawl).
    // [Claude Code] Added: stance requirement options.
    public enum PlayerStance { Any, Standing, Crouching, Crawling, CrouchingOrCrawling }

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
        // [Claude Code] Added: stance, hide-when and consume-items settings for additional events.
        [Tooltip("The player has to be standing, crouching or crawling for this event. Events with a stance are checked before events set to Any.")]
        public PlayerStance requiredStance = PlayerStance.Any;
        [Tooltip("This event disappears for good once any of these flags is set, e.g. a path the player didn't take.")]
        public string[] hiddenWhenFlags;
        [Tooltip("This event is skipped while the player has any of these items.")]
        public Item[] hiddenWhenItems;
        [Tooltip("Removes the Required Items from the inventory when this event completes (one-time use, e.g. a key).")]
        public bool consumeRequiredItems;
        public string[] flagsToSet;
        public Item itemToCollect;
        // [Claude Code] Added: more than one item from the same event.
        [Tooltip("More items given at the same time as Item To Collect, e.g. everything inside the safe.")]
        public Item[] alsoCollect;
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
        // [Claude Code] Added: the same settings for the main event.
        [Tooltip("The player has to be standing, crouching or crawling for this event. If nothing on this object fits the player's stance, it can't be interacted with at all (no prompt).")]
        public PlayerStance requiredStance = PlayerStance.Any;
        [Tooltip("This event disappears for good once any of these flags is set (no locked lines either), e.g. a path the player didn't take.")]
        public string[] hiddenWhenFlags;
        [Tooltip("This event is skipped while the player has any of these items.")]
        public Item[] hiddenWhenItems;
        [Tooltip("Removes the Required Items from the inventory when this event completes (one-time use, e.g. a key).")]
        public bool consumeRequiredItems;
        [TextArea(2, 6)] public string[] lockedLines = { "I need another clue first." };
        // [Claude Code] Added: speaker IDs for the locked lines.
        [Tooltip("Optional: speaker ID for each locked line above, in the same order. A single ID applies to every line. Blank uses the default text color.")]
        public string[] lockedSpeakerIds;
        public string[] flagsToSet;
        public Item itemToCollect;
        // [Claude Code] Added: more than one item from the same event.
        [Tooltip("More items given at the same time as Item To Collect, e.g. everything inside the safe.")]
        public Item[] alsoCollect;
        public UnityEvent onCompleted = new UnityEvent();
        [Header("Additional Events")]
        [Tooltip("Extra conversations for this object, checked in order after the main event above. The first one whose required flags are set and that is not already completed is used. Leave onceOnly on to play it only once.")]
        public StoryEvent[] additionalEvents;
        private bool busy;
        private StoryEvent activeEvent;
        private FlagTracker progress;
        

        // [Claude Code] Changed: an object can also be interacted with when its menu component is available.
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
        // [Claude Code] Added method.
        private bool MenuReady(out IInteractionMenu menu, out StoryEvent pending)
        {
            pending = null;
            // [Claude Code] Changed: an object can have several menus (e.g. two DialogueChoices for before / after
            // something happened); the first one (top of the Inspector) that's available right now is used.
            menu = null;
            foreach (IInteractionMenu candidate in GetComponents<IInteractionMenu>())
                if (candidate != null && candidate.MenuAvailable) { menu = candidate; break; }
            if (menu == null) return false;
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
                    requiredStance = requiredStance,
                    hiddenWhenFlags = hiddenWhenFlags,
                    hiddenWhenItems = hiddenWhenItems,
                    consumeRequiredItems = consumeRequiredItems,
                    flagsToSet = flagsToSet,
                    itemToCollect = itemToCollect,
                    alsoCollect = alsoCollect,
                    onCompleted = onCompleted,
                };
            int own = additionalEvents != null ? additionalEvents.Length : 0;
            if (index - 1 < own) return additionalEvents[index - 1];
            return SharedEvents()[index - 1 - own]; // [Claude Code] events borrowed from a linked door
        }

        // [Claude Code] Added: the Additional Events borrowed from linked doors (SwingDoor's Share Events With Linked
        // Doors), skipping any whose Event ID this object already has. Rebuilt at most once per frame.
        private readonly List<StoryEvent> shared = new List<StoryEvent>();
        private int sharedFrame = -1;

        private List<StoryEvent> SharedEvents()
        {
            if (sharedFrame == Time.frameCount) return shared;
            sharedFrame = Time.frameCount;
            shared.Clear();
            if (!TryGetComponent(out SwingDoor door) || !door.shareEventsWithLinkedDoors || door.linkedDoors == null) return shared;

            HashSet<string> ids = new HashSet<string>();
            if (!string.IsNullOrWhiteSpace(eventId)) ids.Add(eventId.Trim());
            if (additionalEvents != null)
                foreach (StoryEvent e in additionalEvents)
                    if (e != null && !string.IsNullOrWhiteSpace(e.eventId)) ids.Add(e.eventId.Trim());

            foreach (SwingDoor other in door.linkedDoors)
            {
                if (other == null || other == door || !other.TryGetComponent(out StoryInteractable story) || story.additionalEvents == null) continue;
                foreach (StoryEvent e in story.additionalEvents)
                    if (e != null && !string.IsNullOrWhiteSpace(e.eventId) && ids.Add(e.eventId.Trim())) shared.Add(e);
            }
            return shared;
        }

        // [Claude Code] Added: whether an event gives any item (Item To Collect or Also Collect).
        private static bool GivesItems(StoryEvent e)
        {
            if (e.itemToCollect != null) return true;
            if (e.alsoCollect != null)
                foreach (Item item in e.alsoCollect)
                    if (item != null) return true;
            return false;
        }

        private int EventCount => 1 + (additionalEvents != null ? additionalEvents.Length : 0) + SharedEvents().Count;

        private static bool IsFinished(StoryEvent e) =>
            e.onceOnly && !string.IsNullOrWhiteSpace(e.eventId) && FlagTracker.Current.IsComplete(e.eventId);

        // [Claude Code] Added: an event is unavailable if it has no ID, is finished, or is hidden by flags or items.
        private static bool IsUnavailable(StoryEvent e) =>
            string.IsNullOrWhiteSpace(e.eventId) || IsFinished(e) || ClosedByFlags(e) || HiddenByItems(e);

        // Flags are never removed, so a path closed by a flag stays closed (it also counts as finished for Hide After Completion).
        private static bool ClosedByFlags(StoryEvent e)
        {
            if (e.hiddenWhenFlags == null) return false;
            foreach (string flag in e.hiddenWhenFlags)
                if (FlagTracker.Current.HasFlag(flag)) return true;
            return false;
        }

        // [Claude Code] Added method.
        private static bool HiddenByItems(StoryEvent e)
        {
            if (e.hiddenWhenItems == null) return false;
            foreach (Item item in e.hiddenWhenItems)
                if (item != null && Database.HasItem(item)) return true;
            return false;
        }

        // Returns the first available event whose requirements are met. Events that need a stance (crouching,
        // crawling...) are checked first, so they win over a general "Any" event. If none are met, returns the main
        // event with locked=true so its locked lines play, but only while the main event itself is still available
        // and the player's stance fits it (otherwise there is nothing to interact with).
        private StoryEvent SelectEvent(out bool locked)
        {
            locked = false;
            // [Claude Code] Changed: two passes, so events that need a stance are checked before general ones.
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < EventCount; i++)
                {
                    StoryEvent e = EventAt(i);
                    if (e == null || IsUnavailable(e)) continue;
                    bool needsStance = e.requiredStance != PlayerStance.Any;
                    if (needsStance != (pass == 0)) continue;
                    if (RequirementsMet(e)) return e;
                }

            StoryEvent main = EventAt(0);
            if (IsUnavailable(main) || !StanceMatches(main.requiredStance)) return null;
            locked = true;
            return main;
        }

        // [Claude Code] Added: checks the player's stance (cached lookup of player_Movement).
        private static player_Movement player;

        private static bool StanceMatches(PlayerStance stance)
        {
            if (stance == PlayerStance.Any) return true;
            if (player == null) player = FindAnyObjectByType<player_Movement>(FindObjectsInactive.Include);
            if (player == null) return false;

            bool crouching = player.IsCrouching, crawling = player.IsCrawling;
            switch (stance)
            {
                case PlayerStance.Standing: return !crouching && !crawling;
                case PlayerStance.Crouching: return crouching;
                case PlayerStance.Crawling: return crawling;
                case PlayerStance.CrouchingOrCrawling: return crouching || crawling;
                default: return true;
            }
        }

        private bool AllEventsFinished()
        {
            for (int i = 0; i < EventCount; i++)
            {
                StoryEvent e = EventAt(i);
                if (e != null && !IsFinished(e) && !ClosedByFlags(e)) return false;
            }
            return true;
        }

        private static bool RequirementsMet(StoryEvent e)
        {
            // [Claude Code] Added: stance requirement.
            if (!StanceMatches(e.requiredStance)) return false;
            if (!FlagTracker.Current.HasAll(e.requiredFlags)) return false;
            if (e.requiredItems != null)
                foreach (Item item in e.requiredItems)
                    if (item != null && !Database.HasItem(item)) return false; // an empty slot is ignored
            return true;
        }

        public bool Interact(DialogueUI dialogue)
        {
            if (!CanInteract || dialogue == null) 
                return false;

            StoryEvent e = SelectEvent(out bool locked);
            // [Claude Code] Added: hand over to the menu component, after any pending once-only event.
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
            
            // SafeLockPuzzle is an IInteractionMenu now (like ClockPuzzle), so it opens through the menu below.

            if (useMenu && pending == null)
            {
                menu.OpenMenu(dialogue);
                return true;
            }

            Gramophone gramophone = GetComponent<Gramophone>();
            if (gramophone != null) gramophone.PlayInspectMusic();

            if (locked) return dialogue.Show(lockedLines, lockedSpeakerIds, null);
            if (GivesItems(e) && !(Database.Instance != null && Database.Instance.items != null))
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
            // [Claude Code] Added: the Also Collect items (the Database is known to work if the first item was added).
            if (e.alsoCollect != null)
                foreach (Item item in e.alsoCollect)
                    if (item != null && !Database.TryAddItem(item))
                        Debug.LogError($"StoryInteractable: could not give '{item.name}'. Is there an active Database?", this);
            // Record progress before callbacks, so the same event cannot award twice.
            FlagTracker.Current.Complete(e.eventId, e.flagsToSet);
            // [Claude Code] Added: use up the required items when the event completes.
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

