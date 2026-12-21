/*
 * ====================================================================================================
 * ObjectiveDatabase.cs  (ScriptableObject asset: Assets/Resources/ObjectiveDatabase)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant), then edited, updated and iterated
 *    on with Claude Code over several rounds of testing and feedback.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  The shared list of every objective ("Current Lead") and its tasks. Every scene's ObjectiveTaskBoard reads this same
 *  asset, so objectives carry on correctly between the Present and Past scenes.
 *
 * FEATURES
 *  - Objectives are checked in list order: the first one whose Required Flags are set and that isn't complete is active.
 *  - Each task can appear only after an Unlock Flag, and is checked off when its Complete Flag is set.
 *  - Completion Flag is set when an objective completes (use it to unlock the next objective, stairs, doors, etc.).
 *  - Finish Flag completes an objective straight away even if some tasks were skipped.
 *  - The moment a Finish Flag is set (in any scene, even with no objective HUD), the objective is completed and its
 *    Completion Flag is set automatically. A blank Completion Flag is filled in as "<Objective ID>-complete".  [Claude Code]
 *  - Warns in the Console about missing or duplicate IDs and tasks that can never complete.
 *  - Hint (on objectives and tasks): text shown in the pause menu to help the player.  [Claude Code]
 *  - Restart Point: where the pause menu's Restart button puts the player for each objective, filled in from an
 *    Objective Anchor placed in a scene.  [Claude Code]
 *
 * HOW TO ADD ONTO IT
 *  - Add objectives and tasks in the asset's Inspector; no code needed.
 *  - To add a new setting to objectives or tasks, add a field to Objective/ObjectiveTask here, use it in ObjectiveTaskBoard,
 *    and (if it's a flag) add its field name to StoryFlagChecker's Fields table so the Flag Checker understands it.
 * ====================================================================================================
 */

using System;
using System.Collections.Generic;
using UnityEngine;

// DATA: one task line under an objective.
[Serializable]
public class ObjectiveTask
{
    [Tooltip("Unique within its objective.")]
    public string taskId;
    [TextArea(1, 3)] public string text;
    [Tooltip("Optional: the task only appears once this flag is set. Leave empty to show as soon as the objective starts.")]
    public string unlockFlag;
    [Tooltip("Optional: once this flag is set the task is checked off, struck through, greyed out and hidden after a delay.")]
    public string completeFlag;
    // [Claude Code] Added: pause menu hint.
    [Tooltip("Pause menu: a short hint shown under this task while it's still to do (what the player has to do, or where to look). Leave empty for no hint.")]
    [TextArea(1, 4)] public string hint;
}

// DATA: one objective, its activation/completion flags and its tasks.
[Serializable]
public class Objective
{
    [Tooltip("Unique ID for this objective (e.g. tutorial, level2). Used as the completion record ID.")]
    public string objectiveId;
    [Tooltip("Shown next to 'Current Lead :'.")]
    public string leadText;
    [Tooltip("Flags that must all be set before this objective becomes active. Leave empty for the starting objective.")]
    public string[] requiredFlags;
    [Tooltip("Flag set automatically when this objective completes (including the moment its Finish Flag is set). Use it as a required flag on the next objective and on anything that should open once this objective is done. Left blank, it's filled in as \"<Objective ID>-complete\".")]
    public string completionFlag;
    [Tooltip("Optional: the objective completes as soon as this flag is set, even if some tasks were skipped (e.g. the player guessed the final lock's code without reading the clue). Leave empty to complete only when every unlocked task is done.")]
    public string finishFlag;
    // [Claude Code] Added: pause menu hint for the whole objective.
    [Tooltip("Pause menu: shown under the objective's name. What the player has to do to finish this objective as a whole. Leave empty for no hint.")]
    [TextArea(2, 6)] public string hint;
    public ObjectiveTask[] tasks;

    // [Claude Code] Added: where the pause menu's Restart button puts the player for this objective. Filled in
    // automatically from an Objective Anchor placed in a scene (saved with the scene), so it works from either scene.
    [Header("Restart Point (filled in by an Objective Anchor)")]
    [Tooltip("Scene the Objective Anchor for this objective is in. Filled in automatically when a scene with an Objective Anchor is saved. Empty = no anchor: Restart uses the spot where the player was when the objective started.")]
    public string restartScene;
    [Tooltip("Where the player is placed by Restart. Filled in automatically from the Objective Anchor.")]
    public Vector3 restartPosition;
    [Tooltip("Which way the player faces (degrees around the vertical axis). Filled in automatically from the Objective Anchor.")]
    public float restartYaw;

    public bool HasRestartPoint => !string.IsNullOrWhiteSpace(restartScene);

    // [Claude Code] Added: the Completion Flag actually used: the one typed in, or "<Objective ID>-complete" if it's blank.
    public string CompletionFlagName => !string.IsNullOrWhiteSpace(completionFlag)
        ? completionFlag.Trim()
        : DefaultCompletionFlag(objectiveId);

    public static string DefaultCompletionFlag(string objectiveId) =>
        string.IsNullOrWhiteSpace(objectiveId) ? null : objectiveId.Trim() + "-complete";

    // [Claude Code] Added: the record FlagTracker keeps for a completed objective (same ID the HUD board always used).
    public string CompletionId => "objective:" + objectiveId;

    // [Claude Code] Added: true once the Finish Flag is set (always false if there's no Finish Flag).
    public bool FinishFlagSet(FlagTracker tracker) =>
        !string.IsNullOrWhiteSpace(finishFlag) && tracker.HasFlag(finishFlag.Trim());
}

// Shared asset that holds every objective and its tasks, so every scene's ObjectiveTaskBoard reads the same data.
// Create it with Assets > Create > Objectives > Objective Database. If a board has no database assigned, it loads
// the one named "ObjectiveDatabase" from a Resources folder.
// THE ASSET: holds the objectives. Create one with Assets > Create > Objectives > Objective Database.
[CreateAssetMenu(fileName = "ObjectiveDatabase", menuName = "Objectives/Objective Database")]
public class ObjectiveDatabase : ScriptableObject
{
    public const string ResourcesName = "ObjectiveDatabase";

    [Tooltip("Checked in list order: the first objective whose required flags are set and that is not yet complete is active.")]
    public Objective[] objectives;

    // Loads the asset named ObjectiveDatabase from a Resources folder (used when a board has none assigned).
    public static ObjectiveDatabase LoadDefault() => Resources.Load<ObjectiveDatabase>(ResourcesName);

    // [Claude Code] Added: the active objective, by the same rule the HUD uses: the first objective in list order whose
    // Required Flags are all set and that isn't complete yet. Null when there's none. Used by the pause menu and SaveSystem.
    public Objective FindActive(FlagTracker tracker)
    {
        if (objectives == null || tracker == null) return null;
        foreach (Objective objective in objectives)
        {
            if (objective == null || string.IsNullOrWhiteSpace(objective.objectiveId)) continue;
            if (tracker.IsComplete(objective.CompletionId)) continue;
            if (tracker.HasAll(objective.requiredFlags)) return objective;
        }
        return null;
    }

    public Objective FindById(string objectiveId)
    {
        if (objectives == null || string.IsNullOrWhiteSpace(objectiveId)) return null;
        foreach (Objective objective in objectives)
            if (objective != null && objective.objectiveId == objectiveId) return objective;
        return null;
    }

    // ------------------------------------------------------------------ Finish Flag -> Completion Flag
    // [Claude Code] Added: from the moment the game starts, watch FlagTracker. As soon as any objective's Finish Flag is
    // set, that objective is completed and its Completion Flag is set, in any scene, even with no objective HUD showing.
    // (Objectives that finish by completing all their tasks are still handled by the HUD's ObjectiveTaskBoard.)
    private static ObjectiveDatabase watched;
    private static bool checking;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartWatchingFinishFlags()
    {
        watched = LoadDefault();
        if (watched == null) return;
        FlagTracker.Current.Changed += CompleteFinishedObjectives;
        CompleteFinishedObjectives();
    }

    /// <summary>Completes every objective whose Finish Flag is set, setting its Completion Flag.</summary>
    public static void CompleteFinishedObjectives()
    {
        if (checking || watched == null || watched.objectives == null) return;
        checking = true; // Complete() fires Changed again; this stops it from re-entering
        try
        {
            FlagTracker tracker = FlagTracker.Current;
            foreach (Objective objective in watched.objectives)
            {
                if (objective == null || string.IsNullOrWhiteSpace(objective.objectiveId)) continue;
                if (tracker.IsComplete(objective.CompletionId) || !objective.FinishFlagSet(tracker)) continue;
                tracker.Complete(objective.CompletionId, new[] { objective.CompletionFlagName });
            }
        }
        finally { checking = false; }
    }

    // ====================================================================================================
    // EDITOR-ONLY SECTION (#if UNITY_EDITOR ... #endif)
    // What #if UNITY_EDITOR means: everything between it and #endif only exists while working in the Unity Editor.
    // When the game is built, Unity leaves this code out completely, as if it was never written. That's needed because
    // editor-only tools (UnityEditor.*, Scene-view drawing, Inspector checks) don't exist in a built game and would
    // otherwise stop the build from compiling. None of it affects gameplay.
    //
    // WHAT IT DOES: OnValidate() is called by Unity every time something in the Objective Database is changed in the Inspector.
    //   It catches setup mistakes straight away: objectives with no Objective ID or a duplicate one, tasks with no Task ID
    //   or a duplicate one, and tasks with no Complete Flag (the objective could never finish). It also fills in a blank
    //   Completion Flag with "<objectiveId>-complete" (e.g. objective1-complete) so it's visible and can be referenced.
    // WHAT IT LOOKS LIKE: Mostly invisible. A blank Completion Flag field fills itself in as soon as you click away from it. Mistakes show
    //   as yellow warnings in the Console, e.g. "ObjectiveDatabase: duplicate Task ID 'find-key' in 'objective1'."
    // ====================================================================================================
#if UNITY_EDITOR
    private void OnValidate()
    {
        if (objectives == null) return;
        HashSet<string> objectiveIds = new HashSet<string>();
        foreach (Objective objective in objectives)
        {
            if (objective == null) continue;
            if (string.IsNullOrWhiteSpace(objective.objectiveId))
            {
                Debug.LogWarning($"ObjectiveDatabase: an objective ('{objective.leadText}') has no Objective ID and will be skipped.", this);
                continue;
            }
            if (!objectiveIds.Add(objective.objectiveId.Trim()))
                Debug.LogWarning($"ObjectiveDatabase: duplicate Objective ID '{objective.objectiveId}'.", this);

            // [Claude Code] Added: a blank Completion Flag is filled in automatically, so it's visible and can be referenced.
            if (string.IsNullOrWhiteSpace(objective.completionFlag))
                objective.completionFlag = Objective.DefaultCompletionFlag(objective.objectiveId);

            if (objective.tasks == null) continue;
            HashSet<string> taskIds = new HashSet<string>();
            foreach (ObjectiveTask task in objective.tasks)
            {
                if (task == null) continue;
                if (string.IsNullOrWhiteSpace(task.taskId))
                    Debug.LogWarning($"ObjectiveDatabase: task '{task.text}' in '{objective.objectiveId}' has no Task ID.", this);
                else if (!taskIds.Add(task.taskId.Trim()))
                    Debug.LogWarning($"ObjectiveDatabase: duplicate Task ID '{task.taskId}' in '{objective.objectiveId}'.", this);
                if (string.IsNullOrWhiteSpace(task.completeFlag))
                    Debug.LogWarning($"ObjectiveDatabase: task '{task.taskId}' in '{objective.objectiveId}' has no Complete Flag, so '{objective.objectiveId}' can never finish once it unlocks.", this);
            }
        }
    }
#endif
}
