/*
 * ====================================================================================================
 * DialogueChoices.cs  (component next to a StoryInteractable, e.g. on an NPC)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant), then edited, updated and iterated
 *    on with Claude Code over several rounds of testing and feedback.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  A conversation menu: the player picks what to talk about from a list of options (like "Ask about the clock").
 *  Put it on the same object as the StoryInteractable. The StoryInteractable's own once-only events still play first (e.g.
 *  an introduction); after that, once Menu Required Flags are set, interacting opens this menu.
 *
 * FEATURES
 *  - Each option (DialogueOption) can require flags or items to show up, and hide once flags are set or while items are held.
 *  - Options can be once-only, give an item, take the required items (handing something over), set flags and run UnityEvents.
 *  - Return To Menu brings the player back to the menu after an option's lines; a Goodbye option leaves.
 *  - Completed options are recorded in FlagTracker by Event ID (filled in automatically if blank).
 *  - [Claude Code] Conditional Responses: one option can reply differently depending on flags at the moment it's picked
 *    (first match wins, otherwise the option's own lines/results). Each response has its own lines and results, and both
 *    options and responses can CLEAR flags. Together these make order puzzles, e.g. ordering drinks in the right order:
 *      - the right drink at the right step: a response that needs the previous step's flag and sets the next one;
 *      - a wrong drink: the option's own lines, which clear the step flags so the order starts over.
 *    Don't tick Once Only on options used like this; hide them with Hidden When Flags (e.g. the solved flag) instead.
 *  - [Claude Code] Conditional menus: Menu Hidden When Flags switches the whole menu off. An NPC can have several
 *    DialogueChoices; the first available one (top of the Inspector) is used, so a second menu can take over later.
 *  - [Claude Code] Sub-Menus (nested choices): an option's Opens Menu opens another menu from the Sub-Menus list, whose
 *    options are the ones with that ID in their In Menu. Sub-menus can open more sub-menus; each ends with a Back
 *    option that returns to the menu it was opened from. A Conditional Response can open a different sub-menu.
 *  - [Claude Code] Save Game: tick it on an option (e.g. "Sign the guest book") to save the game when it's picked, the
 *    same save as the pause menu. The saved / overwrite lines are set on the component under Save Game Option.
 *
 * HOW TO ADD ONTO IT
 *  - Add new options in the Inspector; no code needed.
 *  - To add a new condition (e.g. requires a stance), add a field to DialogueOption and check it in IsVisible().
 *  - To add a new result (e.g. play a sound), add a field to DialogueOption and apply it in Complete().
 * ====================================================================================================
 */

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// One option in an NPC's conversation menu.
// DATA: one option in the menu. All of its settings are edited in the Inspector.
[Serializable]
public class DialogueOption
{
    [Tooltip("Text shown in the menu, e.g. \"Ask about the clock\".")]
    public string label = "Ask about...";
    [Tooltip("Recorded in FlagTracker when this option completes. Filled in automatically if left blank.")]
    public string eventId;
    [Tooltip("Removed from the menu after it has been picked once (e.g. receiving an item).")]
    public bool onceOnly;

    // [Claude Code] Added: sub-menus (nested choices).
    [Header("Sub-Menus (optional)")]
    [Tooltip("Which menu this option appears in: leave empty for the main menu, or type a Sub-Menu ID from the component's " +
             "Sub-Menus list (e.g. \"ask-about-party\") to show it only inside that sub-menu.")]
    public string inMenu;
    [Tooltip("After this option's lines and results, open this Sub-Menu (its ID from the Sub-Menus list) instead of returning " +
             "to the current menu. Leave empty for normal behaviour.")]
    public string opensMenu;

    [Header("When It Shows Up")]
    [Tooltip("Only shown once all of these flags are set.")]
    public string[] requiredFlags;
    [Tooltip("Only shown while the player has all of these items.")]
    public Item[] requiredItems;
    [Tooltip("Hidden once ANY ONE of these flags is set.")]
    public string[] hiddenWhenFlags;
    // [Claude Code] Added: hide only when every flag in the list is set.
    [Tooltip("Hidden once ALL of these flags are set (one on its own isn't enough). Empty = never hides.")]
    public string[] hiddenWhenAllFlags;
    [Tooltip("Hidden while the player has any of these items, e.g. Winding, so it is only offered when they've run out.")]
    public Item[] hiddenWhenItems;

    [Header("Conversation")]
    [TextArea(2, 6)] public string[] dialogueLines;
    [Tooltip("Optional: speaker ID for each line above, in the same order. A single ID applies to every line.")]
    public string[] dialogueSpeakerIds;
    [Tooltip("Go back to the menu after this conversation, so the player can keep talking. Off ends the conversation.")]
    public bool returnToMenu = true;

    [Header("Results")]
    public string[] flagsToSet;
    [Tooltip("Removed when this option completes, before Flags To Set are added (e.g. resetting an order puzzle after a wrong pick).")]
    public string[] flagsToClear;
    public Item itemToCollect;
    [Tooltip("More items given at the same time as Item To Collect.")]
    public Item[] alsoCollect;
    [Tooltip("Removes the Required Items from the inventory when this option completes (e.g. handing an item over).")]
    public bool consumeRequiredItems;
    [Tooltip("Saves the game after this option's lines (the same save as the pause menu's Save button). Asks before " +
             "overwriting a save from another playthrough, then shows the Saved Line (set on the component, under Save Game Option).")]
    public bool saveGame;
    public UnityEvent onCompleted = new UnityEvent();

    [Header("Conditional Responses (optional)")]
    [Tooltip("Checked top to bottom when the option is picked. The FIRST response whose flags match replaces the Conversation " +
             "and Results above. If none match (or the list is empty), the Conversation and Results above are used.")]
    public DialogueResponse[] responses;
}

// [Claude Code] DATA: a different reply (and different results) for the same option, depending on the flags at the moment
// it is picked. E.g. ordering a drink: the correct next drink in the sequence gets one reply and sets the next step's flag;
// anything else falls through to the option's own (wrong) reply.
[Serializable]
public class DialogueResponse
{
    [Tooltip("Just a name for this response in the Inspector, e.g. \"Correct (1st drink)\". Not shown in game.")]
    public string note;

    [Header("When It's Used")]
    [Tooltip("Used only if all of these flags are set when the option is picked.")]
    public string[] requiredFlags;
    [Tooltip("Skipped if ANY ONE of these flags is set when the option is picked.")]
    public string[] hiddenWhenFlags;
    [Tooltip("Skipped if ALL of these flags are set when the option is picked. Empty = never skipped for this.")]
    public string[] hiddenWhenAllFlags;

    [Header("Conversation")]
    [TextArea(2, 6)] public string[] dialogueLines;
    [Tooltip("Optional: speaker ID for each line above, in the same order. A single ID applies to every line.")]
    public string[] dialogueSpeakerIds;
    [Tooltip("Go back to the menu afterwards. Off ends the conversation.")]
    public bool returnToMenu = true;
    [Tooltip("Optional: open this Sub-Menu afterwards instead of the option's Opens Menu. Leave empty to use the option's.")]
    public string opensMenu;

    [Header("Results")]
    public string[] flagsToSet;
    [Tooltip("Removed before Flags To Set are added.")]
    public string[] flagsToClear;
    public Item itemToCollect;
    [Tooltip("More items given at the same time as Item To Collect.")]
    public Item[] alsoCollect;
    public UnityEvent onCompleted = new UnityEvent();
}

// [Claude Code] DATA: a menu opened from an option (Opens Menu), holding the options whose In Menu is this ID.
[Serializable]
public class DialogueSubMenu
{
    [Tooltip("Typed into options' In Menu (to put them in here) and Opens Menu (to open it), e.g. \"ask-about-party\".")]
    public string id;
    [Tooltip("Shown above this sub-menu's options, e.g. \"What about the party?\".")]
    public string question = "What do you want to ask?";
    [Tooltip("Optional: speaker ID for the question. Leave empty to use the main menu's Menu Speaker ID.")]
    public string speakerId;
    [Tooltip("The last option, which goes back to the menu this sub-menu was opened from.")]
    public string backLabel = "Back";
}

/**
 * Conversation menu for an NPC (or any object): the player picks what to talk about from a list of options.
 * Options can appear only with certain flags or items, disappear after being used once, give or take items,
 * and set flags. Put it on the same GameObject as the StoryInteractable. The StoryInteractable's own events still
 * play first (e.g. a once-only introduction); after that, interacting opens this menu once Menu Required Flags are set.
 */
// THE MENU COMPONENT. Implements IInteractionMenu, which is how StoryInteractable hands interaction over to it.
[RequireComponent(typeof(StoryInteractable))]
public class DialogueChoices : MonoBehaviour, IInteractionMenu
{
    [Header("Menu")]
    [Tooltip("The menu replaces the StoryInteractable's repeatable events once all of these flags are set. Leave empty to use it right away.")]
    public string[] menuRequiredFlags;
    // [Claude Code] Added: switch the whole menu off, e.g. so a second DialogueChoices on the same NPC takes over.
    [Tooltip("The whole menu is switched off once ANY of these flags is set. With two DialogueChoices on one NPC, the first " +
             "one (top of the Inspector) that's switched on is used, so this lets a second menu take over.")]
    public string[] menuHiddenWhenFlags;
    [Tooltip("The whole menu is switched off once ALL of these flags are set (one on its own isn't enough). Empty = never.")]
    public string[] menuHiddenWhenAllFlags;
    public string menuPrompt = "Talk";
    [Tooltip("Shown above the options, e.g. \"What do you want to ask about?\".")]
    public string menuQuestion = "What do you want to talk about?";
    [Tooltip("Optional: speaker ID for the question, e.g. the NPC's.")]
    public string menuSpeakerId;
    public string leaveLabel = "Goodbye";

    [Header("Options (shown in this order)")]
    public DialogueOption[] options;

    [Header("Sub-Menus (nested choices)")]
    [Tooltip("Extra menus an option can open (its Opens Menu). Put options in one by typing its ID into their In Menu. " +
             "A sub-menu's options can open further sub-menus. Each sub-menu ends with its Back Label option.")]
    public DialogueSubMenu[] subMenus;

    // [Claude Code] Added: what's said when an option with Save Game ticked is picked.
    [Header("Save Game Option (for options with Save Game ticked)")]
    [Tooltip("Speaker ID for the lines below. Leave empty for narration.")]
    public string saveSpeakerId = "";
    [TextArea(1, 3)] public string saveOverwriteQuestion = "There's already a saved game from another playthrough. Overwrite it with this one?";
    [TextArea(1, 3)] public string savedLine = "Your progress has been saved.";
    [TextArea(1, 3)] public string saveFailedLine = "The game couldn't be saved.";

    private DialogueUI dialogue;
    // [Claude Code] Added: which menu is showing ("" = main) and the menus it was opened from, for Back.
    private string currentMenu = "";
    private readonly Stack<string> menuTrail = new Stack<string>();

    public bool MenuAvailable => isActiveAndEnabled && FlagTracker.Current.HasAll(menuRequiredFlags) &&
                                 !AnySet(menuHiddenWhenFlags) && !AllSet(menuHiddenWhenAllFlags);

    private static bool AnySet(string[] flags)
    {
        if (flags == null) return false;
        foreach (string flag in flags)
            if (FlagTracker.Current.HasFlag(flag)) return true;
        return false;
    }
    public string MenuPrompt => menuPrompt;

    // IInteractionMenu: called by StoryInteractable when the player interacts and the menu is available.
    public void OpenMenu(DialogueUI dialogueUI)
    {
        dialogue = dialogueUI;
        currentMenu = ""; // every conversation starts at the main menu
        menuTrail.Clear();
        ShowMenu();
    }

    // Builds the list of visible options in the current menu (plus Goodbye, or Back in a sub-menu) and shows it as
    // choices in the dialogue box.
    private void ShowMenu()
    {
        DialogueSubMenu sub = FindSubMenu(currentMenu);
        if (sub == null) currentMenu = ""; // e.g. the ID was renamed: fall back to the main menu

        List<DialogueOption> visible = new List<DialogueOption>();
        if (options != null)
            foreach (DialogueOption option in options)
                if (option != null && SameMenu(option.inMenu, currentMenu) && IsVisible(option)) visible.Add(option);

        string[] labels = new string[visible.Count + 1];
        for (int i = 0; i < visible.Count; i++) labels[i] = visible[i].label;
        labels[visible.Count] = sub != null ? sub.backLabel : leaveLabel;

        string question = sub != null ? sub.question : menuQuestion;
        string speaker = sub != null && !string.IsNullOrWhiteSpace(sub.speakerId) ? sub.speakerId : menuSpeakerId;
        dialogue.ShowChoices(question, labels, speaker, index =>
        {
            if (index >= 0 && index < visible.Count) Choose(visible[index]);
            else if (index == visible.Count && sub != null) GoBack(); // Back: the menu this one was opened from
            // Goodbye, or backing out of the box (-1), ends the conversation.
        });
    }

    // [Claude Code] Added: sub-menu helpers.
    private DialogueSubMenu FindSubMenu(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || subMenus == null) return null;
        foreach (DialogueSubMenu sub in subMenus)
            if (sub != null && SameMenu(sub.id, id)) return sub;
        return null;
    }

    private static bool SameMenu(string a, string b) =>
        string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);

    private void GoBack()
    {
        currentMenu = menuTrail.Count > 0 ? menuTrail.Pop() : "";
        ShowMenu();
    }

    // After an option finishes: open its sub-menu, return to the current menu, or end the conversation.
    private void AfterOption(bool returnToMenu, string opensMenu)
    {
        if (this == null || !isActiveAndEnabled) return;
        if (!string.IsNullOrWhiteSpace(opensMenu))
        {
            if (FindSubMenu(opensMenu) != null)
            {
                menuTrail.Push(currentMenu);
                currentMenu = opensMenu.Trim();
                ShowMenu();
                return;
            }
            Debug.LogWarning($"DialogueChoices: no Sub-Menu with the ID '{opensMenu}' on {name}.", this);
        }
        if (returnToMenu) ShowMenu();
    }

    // Whether an option should be shown right now (flags, items, and once-only options already used).
    private static bool IsVisible(DialogueOption option)
    {
        if (option == null) return false;
        FlagTracker tracker = FlagTracker.Current;
        if (option.onceOnly && !string.IsNullOrWhiteSpace(option.eventId) && tracker.IsComplete(option.eventId)) return false;
        if (!tracker.HasAll(option.requiredFlags)) return false;
        if (option.hiddenWhenFlags != null)
            foreach (string flag in option.hiddenWhenFlags)
                if (tracker.HasFlag(flag)) return false;
        if (AllSet(option.hiddenWhenAllFlags)) return false; // [Claude Code]
        if (option.requiredItems != null)
            foreach (Item item in option.requiredItems)
                if (item != null && !Database.HasItem(item)) return false;
        if (option.hiddenWhenItems != null)
            foreach (Item item in option.hiddenWhenItems)
                if (item != null && Database.HasItem(item)) return false;
        return true;
    }

    // Plays the chosen option's lines (or the matching Conditional Response's), then completes it.
    // [Claude Code] Changed: the response is picked HERE, from the flags at the moment of choosing, so the results
    // applied afterwards always belong to the lines that were shown.
    private void Choose(DialogueOption option)
    {
        DialogueResponse response = FindResponse(option);
        string[] lines = response != null ? response.dialogueLines : option.dialogueLines;
        string[] speakers = response != null ? response.dialogueSpeakerIds : option.dialogueSpeakerIds;

        if (lines == null || lines.Length == 0)
        {
            Complete(option, response);
            return;
        }
        dialogue.Show(lines, speakers, readToEnd =>
        {
            if (readToEnd) Complete(option, response);
        });
    }

    // [Claude Code] Added: the first Conditional Response whose flags match right now, or null to use the option itself.
    private static DialogueResponse FindResponse(DialogueOption option)
    {
        if (option.responses == null) return null;
        FlagTracker tracker = FlagTracker.Current;
        foreach (DialogueResponse response in option.responses)
        {
            if (response == null || !tracker.HasAll(response.requiredFlags)) continue;
            bool hidden = false;
            if (response.hiddenWhenFlags != null)
                foreach (string flag in response.hiddenWhenFlags)
                    if (tracker.HasFlag(flag)) { hidden = true; break; }
            if (!hidden && !AllSet(response.hiddenWhenAllFlags)) return response;
        }
        return null;
    }

    // [Claude Code] Added: true only if the list has at least one flag and every flag in it is set (empty slots ignored).
    private static bool AllSet(string[] flags)
    {
        if (flags == null) return false;
        bool any = false;
        foreach (string flag in flags)
        {
            if (string.IsNullOrWhiteSpace(flag)) continue;
            if (!FlagTracker.Current.HasFlag(flag.Trim())) return false;
            any = true;
        }
        return any;
    }

    // Applies the results (flags, items, events, completion record), then returns to the menu or ends.
    // With a Conditional Response, its flags / item / event / Return To Menu are used instead of the option's.
    // Consume Required Items and the Event ID record always come from the option.
    private void Complete(DialogueOption option, DialogueResponse response)
    {
        Item item = response != null ? response.itemToCollect : option.itemToCollect;
        if (item != null && !Database.TryAddItem(item))
        {
            Debug.LogError($"DialogueChoices: could not give '{item.name}'. Is there an active Database?", this);
            return;
        }
        // [Claude Code] Added: the Also Collect items (from the response if one is used, otherwise from the option).
        Item[] more = response != null ? response.alsoCollect : option.alsoCollect;
        if (more != null)
            foreach (Item extra in more)
                if (extra != null && !Database.TryAddItem(extra))
                    Debug.LogError($"DialogueChoices: could not give '{extra.name}'. Is there an active Database?", this);
        // Clear first, so a response can reset a sequence and start it again in one go.
        FlagTracker.Current.ClearFlags(response != null ? response.flagsToClear : option.flagsToClear);
        // Record progress before callbacks, so the same option cannot award twice.
        FlagTracker.Current.Complete(option.eventId, response != null ? response.flagsToSet : option.flagsToSet);
        if (option.consumeRequiredItems && option.requiredItems != null)
            foreach (Item required in option.requiredItems)
                Database.RemoveItem(required);
        if (response != null) response.onCompleted.Invoke();
        else option.onCompleted.Invoke();

        bool returnToMenu = response != null ? response.returnToMenu : option.returnToMenu;
        // [Claude Code] A response's Opens Menu wins over the option's.
        string opensMenu = response != null && !string.IsNullOrWhiteSpace(response.opensMenu) ? response.opensMenu : option.opensMenu;
        if (option.saveGame) { SaveGame(() => AfterOption(returnToMenu, opensMenu)); return; } // saves after the flags above, so they're in the save
        AfterOption(returnToMenu, opensMenu);
    }

    // [Claude Code] Added: the Save Game result. Same save as the pause menu and SavePoint (SaveSystem.Save), asking
    // first if the save on the computer is from another playthrough. Picking the option is the "yes, save" already.
    private void SaveGame(Action then)
    {
        void Then() => then?.Invoke();
        void Write()
        {
            bool saved = SaveSystem.Save(out string error);
            if (!saved) Debug.LogWarning("DialogueChoices: " + error, this);
            if (!dialogue.Show(new[] { saved ? savedLine : saveFailedLine }, new[] { saveSpeakerId }, _ => Then())) Then();
        }

        if (SaveSystem.SaveBelongsToAnotherPlaythrough)
        {
            // choice: 0 = Overwrite, 1 = Cancel, -1 = backed out.
            bool asked = dialogue.ShowChoices(saveOverwriteQuestion, new[] { "Overwrite", "Cancel" }, saveSpeakerId, choice =>
            {
                if (choice == 0) Write();
                else Then();
            });
            if (!asked) Then();
        }
        else Write();
    }

    // Editor only: fills in blank Event IDs so each option can be recorded.
    private void OnValidate()
    {
        if (options == null) return;
        foreach (DialogueOption option in options)
            if (option != null && string.IsNullOrWhiteSpace(option.eventId)) option.eventId = Guid.NewGuid().ToString("N");
    }
}
