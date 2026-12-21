/*
 * ====================================================================================================
 * ObjectiveTaskBoard.cs  (HUD: "Current Lead" and its task list)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Originally written by Peter for the team. Edited, updated and iterated on by Peter using Claude Code
 *    (Anthropic's AI coding assistant). Sections added or changed with Claude Code are marked "[Claude Code]".
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Shows the active objective ("Current Lead : ...") and its tasks on the HUD. It picks the first objective in the
 *  ObjectiveDatabase whose required flags are set and that isn't complete, shows its unlocked tasks, checks them off as
 *  their flags are set, and sets the objective's Completion Flag when it's done.
 *
 * FEATURES
 *  - Reads objectives from the shared ObjectiveDatabase asset (loads Resources/ObjectiveDatabase if none is assigned), so
 *    both scenes always agree.  [Claude Code]
 *  - An objective completes when every unlocked task is done, or straight away when its Finish Flag is set.  [Claude Code]
 *  - Completed tasks are checked off, struck through and greyed out, then hidden after a delay; a key can show all tasks.
 *
 * HOW TO ADD ONTO IT
 *  - Edit objectives and tasks in the ObjectiveDatabase asset, not here.
 *  - To change how a task looks when done, edit ApplyStyle(); to change when an objective counts as done, edit IsObjectiveDone().
 * ====================================================================================================
 */

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Drives the tasksCurrent HUD for the active objective. Objectives and tasks come from the shared ObjectiveDatabase asset.
public class ObjectiveTaskBoard : MonoBehaviour
{
    // [Claude Code] Changed: objectives moved out of this component into the shared ObjectiveDatabase asset.
    [Header("Objectives")]
    [Tooltip("Shared asset holding every objective and task. Leave empty to load Resources/ObjectiveDatabase.")]
    public ObjectiveDatabase objectiveDatabase;

    [Header("References")]
    [Tooltip("Parent for the task rows. Created automatically under this object if left empty.")]
    public RectTransform objectiveParent;
    [Tooltip("Text area next to 'Current Lead :' in questCurrent.")]
    public TMP_Text leadText;
    public Sprite markUnfinishedSprite;
    public Sprite markFinishedSprite;
    [Tooltip("Optional: font for task rows. Leave empty to use the TMP default.")]
    public TMP_FontAsset taskFont;

    [Header("Display")]
    [Min(1)] public int maxVisibleTasks = 3;
    [Tooltip("Seconds a completed (struck-out) task stays on screen before it is hidden.")]
    public float hideCompletedAfterSeconds = 120f;
    public float fontSize = 30f;
    public Color activeColor = Color.white;
    public Color completedColor = new Color(0.5f, 0.5f, 0.5f, 1f);
    public float rowHeight = 40f;
    public float iconSize = 20f;

    [Header("Input")]
    [Tooltip("Action in InputSystem_Actions that expands or collapses the full task list (bound to Q).")]
    public string toggleActionName = "ToggleTasks";

    private FlagTracker tracker;
    // [Claude Code] Added: the inventory, found when needed. ToggleTasks (RB) also turns inventory pages, so the task list
    // ignores it while the inventory is open.
    private Inventory inventory;
    private InputAction toggleAction;
    private bool showAll;
    private bool built;
    private string builtObjectiveId;
    private bool refreshing;
    private float nextRefresh;
    private readonly List<TaskRow> rows = new List<TaskRow>();
    private readonly Dictionary<string, float> completedAt = new Dictionary<string, float>();

    private class TaskRow
    {
        public ObjectiveTask task;
        public GameObject root;
        public Image icon;
        public TMP_Text label;
        public FontStyles baseStyle = FontStyles.Normal;
        public bool unlocked;
        public bool completed;
        public bool expired;
        public bool styledCompleted;
    }

    private void OnEnable()
    {
        tracker = FlagTracker.Current;
        tracker.Changed += Refresh;

        // [Claude Code] Added: fall back to Resources/ObjectiveDatabase, and report if it's missing.
        if (objectiveDatabase == null) objectiveDatabase = ObjectiveDatabase.LoadDefault();
        if (objectiveDatabase == null)
            Debug.LogError($"ObjectiveTaskBoard: no ObjectiveDatabase assigned and none found at Resources/{ObjectiveDatabase.ResourcesName}.", this);

        toggleAction = InputSystem.actions.FindAction(toggleActionName);
        if (toggleAction == null)
            Debug.LogError($"ObjectiveTaskBoard: no '{toggleActionName}' action found in InputSystem_Actions.", this);

        if (objectiveParent == null) objectiveParent = CreateObjectiveParent();
        EnsureLayout();
        built = false;
        Refresh();
    }

    private void OnDisable()
    {
        if (tracker == null) return;
        tracker.Changed -= Refresh;
    }

    private void Update()
    {
        if (inventory == null) inventory = FindAnyObjectByType<Inventory>();
        bool inventoryOpen = inventory != null && inventory.menuOpened;
        if (toggleAction != null && toggleAction.WasPressedThisFrame() && !inventoryOpen)
        {
            showAll = !showAll;
            Refresh();
        }

        // Re-check at a low rate so struck-out tasks expire on time.
        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 0.25f;
            Refresh();
        }
    }

    private void Rebuild(Objective objective)
    {
        foreach (TaskRow row in rows)
            if (row.root != null) Destroy(row.root);
        rows.Clear();
        completedAt.Clear();
        showAll = false;

        built = true;
        builtObjectiveId = objective != null ? objective.objectiveId : null;
        if (leadText != null) leadText.text = objective != null ? objective.leadText : string.Empty;

        if (objective != null && objective.tasks != null)
            foreach (ObjectiveTask task in objective.tasks)
                if (task != null) rows.Add(CreateRow(task));
    }

    // Objectives are checked in list order. The first one whose required flags are set and that is not yet complete is active.
    private Objective FindActiveObjective()
    {
        if (objectiveDatabase == null || objectiveDatabase.objectives == null) return null;
        foreach (Objective objective in objectiveDatabase.objectives)
        {
            if (objective == null || string.IsNullOrWhiteSpace(objective.objectiveId)) continue;
            if (tracker.IsComplete(CompletionId(objective))) continue;
            if (tracker.HasAll(objective.requiredFlags)) return objective;
        }
        return null;
    }

    private static string CompletionId(Objective objective) => objective.CompletionId;

    // Complete when the objective's finishFlag is set, or when at least one task is unlocked and every unlocked task
    // has its completeFlag set.
    private bool IsObjectiveDone(Objective objective)
    {
        // [Claude Code] Added: Finish Flag completes the objective even if some tasks were skipped.
        if (objective.FinishFlagSet(tracker)) return true;
        int unlocked = 0;
        foreach (ObjectiveTask task in objective.tasks ?? Array.Empty<ObjectiveTask>())
        {
            if (task == null || !IsUnlocked(task)) continue;
            unlocked++;
            if (!IsCompleteTask(task)) return false;
        }
        return unlocked > 0;
    }

    private bool IsUnlocked(ObjectiveTask task) =>
        string.IsNullOrWhiteSpace(task.unlockFlag) || tracker.HasFlag(task.unlockFlag);

    private bool IsCompleteTask(ObjectiveTask task) =>
        !string.IsNullOrWhiteSpace(task.completeFlag) && tracker.HasFlag(task.completeFlag);

    private void Refresh()
    {
        if (tracker == null || refreshing) return;
        refreshing = true;
        try
        {
            // Completing an objective fires Changed, which is ignored while refreshing, so loop until stable.
            while (true)
            {
                Objective active = FindActiveObjective();
                string activeId = active != null ? active.objectiveId : null;
                if (!built || builtObjectiveId != activeId) Rebuild(active);

                if (active == null || !IsObjectiveDone(active)) break;
                // [Claude Code] Changed: uses the Completion Flag name (auto-filled "<id>-complete" if left blank).
                tracker.Complete(CompletionId(active), new[] { active.CompletionFlagName });
            }

            UpdateRows();
        }
        finally
        {
            refreshing = false;
        }
    }

    private void UpdateRows()
    {
        float now = Time.unscaledTime;

        foreach (TaskRow row in rows)
        {
            row.unlocked = string.IsNullOrWhiteSpace(row.task.unlockFlag) || tracker.HasFlag(row.task.unlockFlag);
            row.completed = !string.IsNullOrWhiteSpace(row.task.completeFlag) && tracker.HasFlag(row.task.completeFlag);

            string key = row.task.taskId;
            if (row.completed && !completedAt.ContainsKey(key)) completedAt[key] = now;
            row.expired = row.completed && now - completedAt[key] >= hideCompletedAfterSeconds;
        }

        List<TaskRow> shown = new List<TaskRow>();
        if (showAll)
        {
            // Q shows every unlocked task in this objective, including ones already hidden.
            foreach (TaskRow row in rows)
                if (row.unlocked) shown.Add(row);
        }
        else
        {
            // Unfinished tasks take priority over recently completed ones; list order breaks ties.
            foreach (TaskRow row in rows)
                if (row.unlocked && !row.completed) shown.Add(row);
            foreach (TaskRow row in rows)
                if (row.unlocked && row.completed && !row.expired) shown.Add(row);
            if (shown.Count > maxVisibleTasks)
                shown.RemoveRange(maxVisibleTasks, shown.Count - maxVisibleTasks);
        }

        foreach (TaskRow row in rows)
        {
            if (row.completed != row.styledCompleted) ApplyStyle(row);
            row.root.SetActive(shown.Contains(row));
        }

        foreach (TaskRow row in shown)
            row.root.transform.SetAsLastSibling();
    }

    private TaskRow CreateRow(ObjectiveTask task)
    {
        GameObject rootObj = new GameObject("Task_" + task.taskId, typeof(RectTransform), typeof(LayoutElement));
        rootObj.transform.SetParent(objectiveParent, false);
        rootObj.GetComponent<LayoutElement>().preferredHeight = rowHeight;

        Image icon = new GameObject("Mark", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        icon.transform.SetParent(rootObj.transform, false);
        icon.preserveAspect = true;
        RectTransform iconRect = icon.rectTransform;
        
        // Set to native sprite resolution, then scale down
        if (icon.sprite != null)
        {
            float nativeWidth = icon.sprite.rect.width;
            float nativeHeight = icon.sprite.rect.height;
            float scaleFactor = iconSize / Mathf.Max(nativeWidth, nativeHeight);
            iconRect.sizeDelta = new Vector2(nativeWidth * scaleFactor, nativeHeight * scaleFactor);
        }
        else
        {
            iconRect.sizeDelta = new Vector2(iconSize, iconSize);
        }
        
        iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0f);
        iconRect.pivot = new Vector2(0f, 0f);
        iconRect.anchoredPosition = new Vector2(6f, -12f);
        iconRect.localRotation = Quaternion.Euler(0, 0, 45f);

        TextMeshProUGUI label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI))
            .GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(rootObj.transform, false);
        RectTransform labelRect = label.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(iconSize + 10f - 8f, -6f);
        labelRect.offsetMax = new Vector2(0f, -12f);
        if (taskFont != null) label.font = taskFont;
        label.fontSize = fontSize;
        label.alignment = TextAlignmentOptions.Left;
        label.text = task.text;

        TaskRow row = new TaskRow
        {
            task = task,
            root = rootObj,
            icon = icon,
            label = label,
            baseStyle = label.fontStyle,
        };
        ApplyStyle(row);
        rootObj.SetActive(false);
        return row;
    }

    private void ApplyStyle(TaskRow row)
    {
        row.styledCompleted = row.completed;
        row.icon.sprite = row.completed ? markFinishedSprite : markUnfinishedSprite;
        row.icon.enabled = row.icon.sprite != null;
        row.label.color = row.completed ? completedColor : activeColor;
        row.label.fontStyle = row.completed ? row.baseStyle | FontStyles.Strikethrough : row.baseStyle;
    }

    private RectTransform CreateObjectiveParent()
    {
        GameObject go = new GameObject("ObjectiveParent", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -68f);
        rect.sizeDelta = new Vector2(0f, 200f);
        return rect;
    }

    private void EnsureLayout()
    {
        if (!objectiveParent.TryGetComponent<VerticalLayoutGroup>(out VerticalLayoutGroup layout))
            layout = objectiveParent.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        layout.spacing = 5f;
    }
}
