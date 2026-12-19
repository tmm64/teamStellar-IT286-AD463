/*
 * ====================================================================================================
 * Gramophone.cs  (component on a gramophone, next to its StoryInteractable)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - The original version was written by Tanib Momen (a starting script with the speaker and music fields). It was rewritten by Peter using Claude Code (Anthropic's
 *    AI coding assistant), then edited, updated and iterated on with Claude Code.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  The gramophone menu: play collected records at different speeds to hear hidden messages, wind it up with a Winding
 *  item when it runs down, and use any extra options (like trying the padlock). The StoryInteractable's events still play
 *  first (the first inspection and any once-only events); after that, interacting opens this menu once Menu Required
 *  Flags are set.
 *
 * FEATURES
 *  - Play: lists the records the player has; each speed (RPM) either plays a hidden message or just music at a higher/lower pitch.
 *  - Messages (GramophoneMessage): lines, speaker IDs, optional audio, flags to set, and the first time only: update the
 *    record's inventory description, give an item (e.g. a Memory), or remove the record.
 *  - Winding: limited plays (Max Plays); a Winding item refills it. The first time it runs down a hint is shown and
 *    Unwound Flag is set. Plays and speed are remembered across scene changes (session-only).
 *  - Broken: the present-day gramophone can't play records until Repaired Flag is set (extra options still show).
 *  - Extra Options (GramophoneOption): menu entries that run a UnityEvent, shown/hidden by flags.
 *
 * HOW TO ADD ONTO IT
 *  - Add records, messages and options in the Inspector; no code needed. Each message's RPM must match one of the Speeds.
 *  - To add a new menu entry with code, add it in ShowMainMenu() and write a method for it like Wind().
 *  - To add a new effect when a message is heard, add a field to GramophoneMessage and apply it in Play().
 * ====================================================================================================
 */

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// A message hidden on a record, heard only when the gramophone is set to this speed.
[Serializable]
public class GramophoneMessage
{
    [Tooltip("Speed (RPM) this message plays at. Must match one of the gramophone's Speeds.")]
    public float rpm = 78f;
    [TextArea(2, 6)] public string[] lines;
    [Tooltip("Optional: speaker ID for each line above. A single ID applies to every line.")]
    public string[] speakerIds;
    [Tooltip("Optional: audio for this message. Leave empty to play the record's music at this speed instead.")]
    public AudioClip clip;
    [Tooltip("Set when this message is heard, e.g. to complete an objective task.")]
    public string[] flagsToSet;

    [Header("After Hearing It (first time only)")]
    [Tooltip("Optional: new text for the record's description in the inventory, so the clue is saved there.")]
    [TextArea(2, 6)] public string updatedRecordDescription;
    [Tooltip("On: adds the text above under the record's current description. Off: replaces the description.")]
    public bool appendToDescription = true;
    [Tooltip("Optional: item given when the message is heard, e.g. a Memory that holds the clue.")]
    public Item itemToGive;
    [Tooltip("Removes the record from the inventory after the message is heard (e.g. when it turns into a Memory).")]
    public bool removeRecord;
}

// DATA: one record the gramophone can play, its music and its hidden messages.
[Serializable]
public class GramophoneRecord
{
    [Tooltip("The record item. It shows up in the Play menu once the player has it in their inventory.")]
    public Item recordItem;
    [Tooltip("Optional: name shown in the menu. Leave blank to use the item's name.")]
    public string displayName;
    [Tooltip("Music on this record. Played faster or slower (higher or lower pitch) depending on the speed.")]
    public AudioClip music;
    [Tooltip("Lines shown when the record is played at a speed with no message.")]
    [TextArea(2, 6)] public string[] noMessageLines = { "Just music. Nothing stands out at this speed." };
    public GramophoneMessage[] messages;

    public string Name =>
        !string.IsNullOrWhiteSpace(displayName) ? displayName : recordItem != null ? recordItem.itemName : "Unknown Record";
}

// An extra menu option, e.g. "Try the padlock" wired to ComboLockPuzzle.StartPuzzle.
[Serializable]
public class GramophoneOption
{
    public string label = "Try the padlock";
    [Tooltip("Only shown once all of these flags are set.")]
    public string[] requiredFlags;
    [Tooltip("Hidden once any of these flags is set, e.g. padlock-solved.")]
    public string[] hiddenWhenFlags;
    public UnityEvent onChosen = new UnityEvent();
}

/**
 * Gramophone menu: play collected records at different speeds to hear hidden messages, wind it up with a
 * Winding item when it runs down, and any extra options (like trying the padlock). Put it on the same
 * GameObject as the StoryInteractable. The StoryInteractable's events still play first (the first inspection
 * and any once-only events); after that, interacting opens this menu once Menu Required Flags are set.
 */
public class Gramophone : MonoBehaviour, IInteractionMenu
{
    [Header("Audio")]
    public AudioSource gramophoneSpeaker;
    [Tooltip("Played when the StoryInteractable's normal events run (before the menu is available).")]
    public AudioClip gramophoneMusic;
    public float volume = 1f;

    [Header("Menu")]
    [Tooltip("The menu opens instead of the repeatable events once all of these flags are set, e.g. padlock-puzzle.")]
    public string[] menuRequiredFlags;
    public string menuPrompt = "Use Gramophone";
    public string menuQuestion = "What should I do with the gramophone?";
    [Tooltip("Optional: speaker ID used for the menu and the gramophone's own lines.")]
    public string speakerId;
    [Tooltip("Extra options shown in the menu, e.g. trying the padlock.")]
    public GramophoneOption[] extraOptions;

    [Header("Broken")]
    [Tooltip("Tick on the present-day scene's gramophone. While broken, records can't be played and the speed and winding options are hidden; extra options still show.")]
    public bool broken;
    [Tooltip("Optional: once this flag is set, the gramophone works again even if Broken is ticked.")]
    public string repairedFlag;
    [TextArea(2, 6)] public string[] brokenLines = { "The gramophone is broken.", "The needle arm is snapped and the crank won't turn." };

    [Header("Speeds")]
    public float[] speeds = { 33.3f, 45f, 78f };
    [Min(0)] public int startingSpeedIndex = 2;
    [Tooltip("The speed the music sounds normal at. Other speeds raise or lower its pitch.")]
    public float normalRpm = 78f;

    [Header("Records")]
    public GramophoneRecord[] records;
    [TextArea(2, 6)] public string[] noRecordsLines = { "I don't have any records to play." };

    [Header("Winding")]
    [Tooltip("Unique per gramophone. Its winding and speed are remembered across scene changes, like flags.")]
    public string gramophoneId = "gramophone";
    [Min(1)] public int maxPlays = 3;
    [Min(0)] public int startingPlays = 3;
    [Tooltip("The Winding item. Using one removes it from the inventory and refills the gramophone.")]
    public Item windingItem;
    [TextArea(2, 6)] public string[] unwoundLines = { "The gramophone has wound down.", "It needs winding before it can play again." };
    [TextArea(2, 6)] public string[] windLines = { "You wind the gramophone back up." };

    [Header("First Time It Runs Down")]
    [Tooltip("Shown once, after the Unwound Lines, the first time the player finds it wound down (skipped if they already carry a Winding). A nudge to go looking for more.")]
    [TextArea(2, 6)] public string[] firstUnwoundLines = { "I'll need something to wind this with.", "Maybe someone around the hotel could help me out." };
    [Tooltip("Speaker IDs for the lines above. A single ID applies to every line, e.g. \"Thought McGruff\".")]
    public string[] firstUnwoundSpeakerIds = { "Thought McGruff" };
    [Tooltip("Set the first time it runs down, e.g. so an NPC's 'Ask for winding' option only shows up after that.")]
    public string unwoundFlag = "gramophone-unwound";

    private DialogueUI dialogue;

    // SAVED STATE: plays left and current speed for each gramophone, kept for the whole playthrough by Gramophone ID.
    private class State { public int plays; public int speedIndex; }
    // Session-only, like FlagTracker: survives scene loads, resets each time the game starts.
    private static readonly Dictionary<string, State> states = new Dictionary<string, State>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { states.Clear(); }

    // [Claude Code] Added: used by SaveSystem. Every gramophone's plays left and speed, by Gramophone ID, as
    // (plays, speedIndex), and a way to put saved ones back (New Game passes null to reset them all).
    public static Dictionary<string, Vector2Int> ExportStates()
    {
        Dictionary<string, Vector2Int> result = new Dictionary<string, Vector2Int>();
        foreach (KeyValuePair<string, State> pair in states) result[pair.Key] = new Vector2Int(pair.Value.plays, pair.Value.speedIndex);
        return result;
    }

    public static void ImportStates(Dictionary<string, Vector2Int> saved)
    {
        states.Clear();
        if (saved == null) return;
        foreach (KeyValuePair<string, Vector2Int> pair in saved)
            states[pair.Key] = new State { plays = pair.Value.x, speedIndex = pair.Value.y };
    }

    private State Current
    {
        get
        {
            string key = string.IsNullOrWhiteSpace(gramophoneId) ? name : gramophoneId;
            if (!states.TryGetValue(key, out State state))
            {
                state = new State
                {
                    plays = Mathf.Clamp(startingPlays, 0, maxPlays),
                    speedIndex = Mathf.Clamp(startingSpeedIndex, 0, Mathf.Max(0, speeds.Length - 1)),
                };
                states[key] = state;
            }
            return state;
        }
    }

    public bool IsBroken => broken && (string.IsNullOrWhiteSpace(repairedFlag) || !FlagTracker.Current.HasFlag(repairedFlag));

    // Can be called from a UnityEvent, e.g. when the player fixes it.
    public void Repair()
    {
        broken = false;
        if (!string.IsNullOrWhiteSpace(repairedFlag)) FlagTracker.Current.SetFlag(repairedFlag);
    }

    public int PlaysLeft => Current.plays;
    public float CurrentSpeed => speeds != null && speeds.Length > 0 ? speeds[Mathf.Clamp(Current.speedIndex, 0, speeds.Length - 1)] : normalRpm;

    // IInteractionMenu
    public bool MenuAvailable => isActiveAndEnabled && FlagTracker.Current.HasAll(menuRequiredFlags);
    public string MenuPrompt => menuPrompt;

    // IInteractionMenu: called by StoryInteractable when the player uses the gramophone and the menu is available.
    public void OpenMenu(DialogueUI dialogueUI)
    {
        dialogue = dialogueUI;
        ShowMainMenu();
    }

    // Called by StoryInteractable for its normal (non-menu) events, as before.
    public void PlayInspectMusic()
    {
        if (!IsBroken && gramophoneSpeaker != null && gramophoneMusic != null)
            gramophoneSpeaker.PlayOneShot(gramophoneMusic, volume);
    }

    // Can also be called from a UnityEvent, e.g. a different refill source.
    public void Rewind() { Current.plays = maxPlays; }

    // MAIN MENU: Play a record, Change speed, Wind it up (only when needed and possible), extra options, and Leave.
    private void ShowMainMenu()
    {
        List<string> labels = new List<string>();
        List<Action> actions = new List<Action>();

        bool isBroken = IsBroken;
        labels.Add("Play a record"); actions.Add(ShowRecordMenu);
        if (!isBroken && speeds != null && speeds.Length > 1) { labels.Add("Change the speed"); actions.Add(ShowSpeedMenu); }
        if (!isBroken && windingItem != null && Database.HasItem(windingItem) && Current.plays < maxPlays) { labels.Add("Wind the gramophone"); actions.Add(Wind); }

        if (extraOptions != null)
            foreach (GramophoneOption option in extraOptions)
            {
                if (option == null || !FlagTracker.Current.HasAll(option.requiredFlags) || HasAny(option.hiddenWhenFlags)) continue;
                GramophoneOption chosen = option;
                labels.Add(option.label);
                actions.Add(() => chosen.onChosen.Invoke());
            }

        labels.Add("Leave"); actions.Add(null);

        string status = isBroken ? "<size=80%>It looks broken.</size>"
            : $"<size=80%>Speed: {SpeedLabel(CurrentSpeed)}    Winding: {Current.plays}/{maxPlays}</size>";
        dialogue.ShowChoices(menuQuestion + "\n" + status, labels.ToArray(), speakerId, index =>
        {
            if (index >= 0 && actions[index] != null) actions[index]();
        });
    }

    // RECORD MENU: the records the player is carrying.
    private void ShowRecordMenu()
    {
        if (IsBroken)
        {
            Say(brokenLines, null, ShowMainMenu);
            return;
        }

        List<GramophoneRecord> owned = new List<GramophoneRecord>();
        if (records != null)
            foreach (GramophoneRecord record in records)
                if (record != null && record.recordItem != null && Database.HasItem(record.recordItem)) owned.Add(record);

        if (owned.Count == 0)
        {
            Say(noRecordsLines, null, ShowMainMenu);
            return;
        }

        string[] labels = new string[owned.Count + 1];
        for (int i = 0; i < owned.Count; i++) labels[i] = owned[i].Name;
        labels[owned.Count] = "Back";

        dialogue.ShowChoices($"Which record? (Speed: {SpeedLabel(CurrentSpeed)})", labels, speakerId, index =>
        {
            if (index < 0) return;
            if (index == owned.Count) ShowMainMenu();
            else Play(owned[index]);
        });
    }

    // SPEED MENU: pick one of the Speeds (remembered for next time).
    private void ShowSpeedMenu()
    {
        string[] labels = new string[speeds.Length + 1];
        for (int i = 0; i < speeds.Length; i++)
            labels[i] = SpeedLabel(speeds[i]) + (i == Current.speedIndex ? " (current)" : "");
        labels[speeds.Length] = "Back";

        dialogue.ShowChoices("Set the speed to:", labels, speakerId, index =>
        {
            if (index < 0) return;
            if (index < speeds.Length) Current.speedIndex = index;
            ShowMainMenu();
        });
    }

    // PLAYING: uses one play, plays the audio at the current speed, then shows the hidden message for this speed (and applies
    // its first-time results) or the no-message lines. If it has run down, shows the unwound lines instead.
    private void Play(GramophoneRecord record)
    {
        if (IsBroken)
        {
            Say(brokenLines, null, ShowMainMenu);
            return;
        }
        if (Current.plays <= 0)
        {
            Say(unwoundLines, null, FirstUnwoundHint);
            return;
        }
        Current.plays--;

        GramophoneMessage message = FindMessage(record, CurrentSpeed);
        if (message != null && message.clip != null) PlayAudio(message.clip, 1f);
        else PlayAudio(record.music != null ? record.music : gramophoneMusic, CurrentSpeed / Mathf.Max(1f, normalRpm));

        if (message != null) OnMessageHeard(record, message);

        if (message != null) Say(message.lines, message.speakerIds, null);
        else Say(record.noMessageLines, null, null);
    }

    // Flags every time; the description update, the new item and removing the record only the first time.
    private void OnMessageHeard(GramophoneRecord record, GramophoneMessage message)
    {
        FlagTracker tracker = FlagTracker.Current;
        if (message.flagsToSet != null)
            foreach (string flag in message.flagsToSet) tracker.SetFlag(flag);

        string heardId = $"gramophone:{gramophoneId}:{record.Name}:{message.rpm:0.#}";
        if (tracker.IsComplete(heardId)) return;
        tracker.Complete(heardId, null);

        if (!string.IsNullOrWhiteSpace(message.updatedRecordDescription))
            Database.SetDescription(record.recordItem, message.updatedRecordDescription, message.appendToDescription);
        if (message.itemToGive != null) Database.TryAddItem(message.itemToGive);
        if (message.removeRecord) Database.RemoveItem(record.recordItem);
    }

    // The first time it is found wound down: sets Unwound Flag and, unless they already have a Winding, shows the hint once.
    private void FirstUnwoundHint()
    {
        FlagTracker tracker = FlagTracker.Current;
        if (!string.IsNullOrWhiteSpace(unwoundFlag)) tracker.SetFlag(unwoundFlag);

        string hintId = $"gramophone:{gramophoneId}:first-unwound";
        bool hasWinding = windingItem != null && Database.HasItem(windingItem);
        if (tracker.IsComplete(hintId) || hasWinding || firstUnwoundLines == null || firstUnwoundLines.Length == 0)
        {
            ShowMainMenu();
            return;
        }
        tracker.Complete(hintId, null);
        Say(firstUnwoundLines, firstUnwoundSpeakerIds, ShowMainMenu);
    }

    // WINDING: uses up a Winding item and refills the plays.
    private void Wind()
    {
        if (!Database.RemoveItem(windingItem)) { ShowMainMenu(); return; }
        Rewind();
        Say(windLines, null, ShowMainMenu);
    }

    // Shows lines, then runs next (if any) when they are read to the end.
    private void Say(string[] lines, string[] lineSpeakerIds, Action next)
    {
        string[] ids = lineSpeakerIds != null && lineSpeakerIds.Length > 0 ? lineSpeakerIds
            : string.IsNullOrWhiteSpace(speakerId) ? null : new[] { speakerId };
        dialogue.Show(lines, ids, readToEnd => { if (readToEnd) next?.Invoke(); });
    }

    // Plays a clip at the pitch matching the speed (normal RPM = normal pitch).
    private void PlayAudio(AudioClip clip, float pitch)
    {
        if (gramophoneSpeaker == null || clip == null) return;
        gramophoneSpeaker.Stop();
        gramophoneSpeaker.clip = clip;
        gramophoneSpeaker.pitch = pitch;
        gramophoneSpeaker.volume = volume;
        gramophoneSpeaker.Play();
    }

    // The record's message for this speed, if any.
    private static GramophoneMessage FindMessage(GramophoneRecord record, float rpm)
    {
        if (record.messages == null) return null;
        foreach (GramophoneMessage message in record.messages)
            if (message != null && Mathf.Abs(message.rpm - rpm) < 0.5f) return message;
        return null;
    }

    // Small helpers: any flag set, and speed text like "45 RPM".
    private static bool HasAny(string[] flags)
    {
        if (flags == null) return false;
        foreach (string flag in flags)
            if (FlagTracker.Current.HasFlag(flag)) return true;
        return false;
    }

    private static string SpeedLabel(float rpm) => $"{rpm:0.#} RPM";

    // ====================================================================================================
    // EDITOR-ONLY SECTION (#if UNITY_EDITOR ... #endif)
    // What #if UNITY_EDITOR means: everything between it and #endif only exists while working in the Unity Editor.
    // When the game is built, Unity leaves this code out completely, as if it was never written. That's needed because
    // editor-only tools (UnityEditor.*, Scene-view drawing, Inspector checks) don't exist in a built game and would
    // otherwise stop the build from compiling. None of it affects gameplay.
    //
    // WHAT IT DOES: OnValidate() is called by Unity every time a value on this component is changed in the Inspector. It checks every
    //   record's hidden messages against the gramophone's Speeds: a message set to an RPM that isn't one of the Speeds
    //   could never be heard, because the player can only pick from the Speeds.
    // WHAT IT LOOKS LIKE: Invisible unless there's a mistake. Then a yellow warning appears in the Console, e.g.
    //   "Gramophone: 'Blue Record' has a message at 50 RPM, which is not one of the Speeds, so it can never play."
    //   Fix it by changing the message's RPM or adding that speed.
    // ====================================================================================================
#if UNITY_EDITOR
    private void OnValidate()
    {
        if (records == null || speeds == null) return;
        foreach (GramophoneRecord record in records)
        {
            if (record == null || record.messages == null) continue;
            foreach (GramophoneMessage message in record.messages)
            {
                if (message == null) continue;
                bool found = false;
                foreach (float speed in speeds) if (Mathf.Abs(speed - message.rpm) < 0.5f) found = true;
                if (!found) Debug.LogWarning($"Gramophone: '{record.Name}' has a message at {message.rpm} RPM, which is not one of the Speeds, so it can never play.", this);
            }
        }
    }
#endif
}
