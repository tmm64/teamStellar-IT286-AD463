using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// One option in an NPC's conversation menu.
[Serializable]
public class DialogueOption
{
    [Tooltip("Text shown in the menu, e.g. \"Ask about the clock\".")]
    public string label = "Ask about...";
    [Tooltip("Recorded in FlagTracker when this option completes. Filled in automatically if left blank.")]
    public string eventId;
    [Tooltip("Removed from the menu after it has been picked once (e.g. receiving an item).")]
    public bool onceOnly;

    [Header("When It Shows Up")]
    [Tooltip("Only shown once all of these flags are set.")]
    public string[] requiredFlags;
    [Tooltip("Only shown while the player has all of these items.")]
    public Item[] requiredItems;
    [Tooltip("Hidden once any of these flags is set.")]
    public string[] hiddenWhenFlags;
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
    public Item itemToCollect;
    [Tooltip("Removes the Required Items from the inventory when this option completes (e.g. handing an item over).")]
    public bool consumeRequiredItems;
    public UnityEvent onCompleted = new UnityEvent();
}

/**
 * Conversation menu for an NPC (or any object): the player picks what to talk about from a list of options.
 * Options can appear only with certain flags or items, disappear after being used once, give or take items,
 * and set flags. Put it on the same GameObject as the StoryInteractable. The StoryInteractable's own events still
 * play first (e.g. a once-only introduction); after that, interacting opens this menu once Menu Required Flags are set.
 */
[RequireComponent(typeof(StoryInteractable))]
public class DialogueChoices : MonoBehaviour, IInteractionMenu
{
    [Header("Menu")]
    [Tooltip("The menu replaces the StoryInteractable's repeatable events once all of these flags are set. Leave empty to use it right away.")]
    public string[] menuRequiredFlags;
    public string menuPrompt = "Talk";
    [Tooltip("Shown above the options, e.g. \"What do you want to ask about?\".")]
    public string menuQuestion = "What do you want to talk about?";
    [Tooltip("Optional: speaker ID for the question, e.g. the NPC's.")]
    public string menuSpeakerId;
    public string leaveLabel = "Goodbye";

    [Header("Options (shown in this order)")]
    public DialogueOption[] options;

    private DialogueUI dialogue;

    public bool MenuAvailable => isActiveAndEnabled && FlagTracker.Current.HasAll(menuRequiredFlags);
    public string MenuPrompt => menuPrompt;

    public void OpenMenu(DialogueUI dialogueUI)
    {
        dialogue = dialogueUI;
        ShowMenu();
    }

    private void ShowMenu()
    {
        List<DialogueOption> visible = new List<DialogueOption>();
        if (options != null)
            foreach (DialogueOption option in options)
                if (IsVisible(option)) visible.Add(option);

        string[] labels = new string[visible.Count + 1];
        for (int i = 0; i < visible.Count; i++) labels[i] = visible[i].label;
        labels[visible.Count] = leaveLabel;

        dialogue.ShowChoices(menuQuestion, labels, menuSpeakerId, index =>
        {
            if (index >= 0 && index < visible.Count) Choose(visible[index]);
        });
    }

    private static bool IsVisible(DialogueOption option)
    {
        if (option == null) return false;
        FlagTracker tracker = FlagTracker.Current;
        if (option.onceOnly && !string.IsNullOrWhiteSpace(option.eventId) && tracker.IsComplete(option.eventId)) return false;
        if (!tracker.HasAll(option.requiredFlags)) return false;
        if (option.hiddenWhenFlags != null)
            foreach (string flag in option.hiddenWhenFlags)
                if (tracker.HasFlag(flag)) return false;
        if (option.requiredItems != null)
            foreach (Item item in option.requiredItems)
                if (item != null && !Database.HasItem(item)) return false;
        if (option.hiddenWhenItems != null)
            foreach (Item item in option.hiddenWhenItems)
                if (item != null && Database.HasItem(item)) return false;
        return true;
    }

    private void Choose(DialogueOption option)
    {
        if (option.dialogueLines == null || option.dialogueLines.Length == 0)
        {
            Complete(option);
            return;
        }
        dialogue.Show(option.dialogueLines, option.dialogueSpeakerIds, readToEnd =>
        {
            if (readToEnd) Complete(option);
        });
    }

    private void Complete(DialogueOption option)
    {
        if (option.itemToCollect != null && !Database.TryAddItem(option.itemToCollect))
        {
            Debug.LogError($"DialogueChoices: could not give '{option.itemToCollect.name}'. Is there an active Database?", this);
            return;
        }
        // Record progress before callbacks, so the same option cannot award twice.
        FlagTracker.Current.Complete(option.eventId, option.flagsToSet);
        if (option.consumeRequiredItems && option.requiredItems != null)
            foreach (Item item in option.requiredItems)
                Database.RemoveItem(item);
        option.onCompleted.Invoke();

        if (option.returnToMenu && this != null && isActiveAndEnabled) ShowMenu();
    }

    private void OnValidate()
    {
        if (options == null) return;
        foreach (DialogueOption option in options)
            if (option != null && string.IsNullOrWhiteSpace(option.eventId)) option.eventId = Guid.NewGuid().ToString("N");
    }
}
