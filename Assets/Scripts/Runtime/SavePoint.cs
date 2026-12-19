/*
 * ====================================================================================================
 * SavePoint.cs  (on an object in the world the player can save at, e.g. a typewriter, a guest book, a phone)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Makes an object a place to save the game. Aiming at it shows "F — Save Game"; interacting asks "Save your progress?"
 *  (Save / Not now). Choosing Save writes the save file through SaveSystem.Save(), the same as the pause menu's Save
 *  button. If the save on the computer is from a different playthrough, it asks whether to overwrite it first.
 *  Can be placed in as many spots as wanted, in any scene.
 *
 * HOW TO SET ONE UP
 *  1. Pick the object (it needs a collider the player can aim at).
 *  2. Add Component > StoryInteractable (needed: it's what the player's Interact button talks to), and SavePoint.
 *     Leave the StoryInteractable's events empty, or use them for lines that should play the first time.
 *  3. Optional: change the prompt and the lines below. Speaker ID uses the Dialogue Speaker Palette (blank = narration).
 *
 * HOW THE CONTROLS WORK
 *  Nothing is read here. PlayerInteractor reads Interact (F / Y) and hands over to StoryInteractable, which calls
 *  OpenMenu() below because this is an IInteractionMenu. The question is a normal dialogue choice menu (Up/Down to pick,
 *  Interact to confirm, Back to leave), so DialogueUI handles those keys.
 * ====================================================================================================
 */

using UnityEngine;

[RequireComponent(typeof(StoryInteractable))]
public class SavePoint : MonoBehaviour, IInteractionMenu
{
    [Tooltip("Shown after the button name when the player aims at it, e.g. 'F — Save Game'.")]
    public string prompt = "Save Game";
    [Tooltip("Speaker ID from the Dialogue Speaker Palette for these lines. Leave empty for narration.")]
    public string speakerId = "";
    [TextArea(1, 3)] public string question = "Save your progress?";
    [TextArea(1, 3)] public string overwriteQuestion = "There's already a saved game from another playthrough. Overwrite it with this one?";
    [TextArea(1, 3)] public string savedLine = "Your progress has been saved.";
    [TextArea(1, 3)] public string failedLine = "The game couldn't be saved.";

    // IInteractionMenu: the StoryInteractable uses these.
    public bool MenuAvailable => isActiveAndEnabled;
    public string MenuPrompt => prompt;

    public void OpenMenu(DialogueUI dialogue)
    {
        // choice: 0 = Save, 1 = Not now, -1 = backed out.
        dialogue.ShowChoices(question, new[] { "Save", "Not now" }, speakerId, choice =>
        {
            if (choice != 0) return;
            if (SaveSystem.SaveBelongsToAnotherPlaythrough)
                dialogue.ShowChoices(overwriteQuestion, new[] { "Overwrite", "Cancel" }, speakerId, overwrite =>
                {
                    if (overwrite == 0) WriteSave(dialogue);
                });
            else WriteSave(dialogue);
        });
    }

    private void WriteSave(DialogueUI dialogue)
    {
        bool saved = SaveSystem.Save(out string error);
        if (!saved) Debug.LogWarning("SavePoint: " + error, this);
        dialogue.Show(new[] { saved ? savedLine : failedLine }, new[] { speakerId }, null);
    }
}
