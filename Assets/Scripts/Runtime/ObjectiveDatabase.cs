using System;
using System.Collections.Generic;
using UnityEngine;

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
}

[Serializable]
public class Objective
{
    [Tooltip("Unique ID for this objective (e.g. tutorial, level2). Used as the completion record ID.")]
    public string objectiveId;
    [Tooltip("Shown next to 'Current Lead :'.")]
    public string leadText;
    [Tooltip("Flags that must all be set before this objective becomes active. Leave empty for the starting objective.")]
    public string[] requiredFlags;
    [Tooltip("Flag set when every unlocked task in this objective is complete. Use it as a required flag on the next objective.")]
    public string completionFlag;
    public ObjectiveTask[] tasks;
}

// Shared asset that holds every objective and its tasks, so every scene's ObjectiveTaskBoard reads the same data.
// Create it with Assets > Create > Objectives > Objective Database. If a board has no database assigned, it loads
// the one named "ObjectiveDatabase" from a Resources folder.
[CreateAssetMenu(fileName = "ObjectiveDatabase", menuName = "Objectives/Objective Database")]
public class ObjectiveDatabase : ScriptableObject
{
    public const string ResourcesName = "ObjectiveDatabase";

    [Tooltip("Checked in list order: the first objective whose required flags are set and that is not yet complete is active.")]
    public Objective[] objectives;

    public static ObjectiveDatabase LoadDefault() => Resources.Load<ObjectiveDatabase>(ResourcesName);

#if UNITY_EDITOR
    // Warn about data mistakes as soon as they are made in the Inspector.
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
