using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;

/**
 * Tools → Doors → Convert Old doorOpening Door (formerly "Set Up Swing Door"): converts a door that uses the old
 * doorOpening script into a SwingDoor. Select the hinge (optionally also the frame that holds the door's
 * StoryInteractable) and run it. Everything is undoable.
 * For a plain door model (no doorOpening script), use Tools → Doors → Make Swing Door From Selected Model(s); this
 * command hands over to it automatically when nothing with doorOpening is selected.
 */
public static class SwingDoorSetup
{
    [MenuItem("Tools/Doors/Convert Old doorOpening Door")]
    private static void SetUp()
    {
        GameObject hinge = Selection.gameObjects.FirstOrDefault(g => g.GetComponent<doorOpening>() != null || g.GetComponent<SwingDoor>() != null);
        if (hinge == null)
        {
            // A plain door model (e.g. BallRoomDoor_low): that's what Make Swing Door From Selected Model(s) is for.
            if (EditorUtility.DisplayDialog("Convert Old doorOpening Door",
                    "Nothing selected uses the old doorOpening script.\n\nTo make a plain door model (e.g. BallRoomDoor_low) open and close, " +
                    "use Tools → Doors → Make Swing Door From Selected Model(s). Run it now on the selection?", "Make Swing Door", "Cancel"))
                DoubleSidedDoorTools.MakeSwingDoor();
            return;
        }

        doorOpening oldScript = hinge.GetComponent<doorOpening>();
        StoryInteractable source = FindSource(hinge, oldScript);
        List<string> report = new List<string>();

        Undo.SetCurrentGroupName("Set Up Swing Door");
        int group = Undo.GetCurrentGroup();

        StoryInteractable target = hinge.GetComponent<StoryInteractable>();
        if (target == null) target = Undo.AddComponent<StoryInteractable>(hinge);

        if (source != null && source != target)
        {
            Undo.RecordObject(target, "Copy StoryInteractable");
            EditorUtility.CopySerialized(source, target);
            target.hideAfterCompletion = false;
            report.Add($"Moved the StoryInteractable from \"{source.name}\" (event \"{source.eventId}\") onto \"{hinge.name}\".");
        }

        SwingDoor door = hinge.GetComponent<SwingDoor>();
        if (door == null) door = Undo.AddComponent<SwingDoor>(hinge);
        Undo.RecordObject(door, "Set Up Swing Door");
        if (door.doorLeaf == null && hinge.transform.childCount > 0) door.doorLeaf = hinge.transform.GetChild(0);
        if (oldScript != null) door.openAngle = oldScript.openAngle;

        // A locked door (needs flags or items first) becomes openable once its unlock event's flags are set.
        bool locked = (target.requiredFlags != null && target.requiredFlags.Any(f => !string.IsNullOrWhiteSpace(f))) ||
                      (target.requiredItems != null && target.requiredItems.Any(i => i != null));
        if (locked && target.flagsToSet != null && target.flagsToSet.Length > 0)
        {
            door.unlockedFlags = target.flagsToSet.Where(f => !string.IsNullOrWhiteSpace(f)).ToArray();
            report.Add($"Unlocked Flags set to: {string.Join(", ", door.unlockedFlags)}. Until then the locked lines and key event play as before.");
        }
        else if (locked)
            report.Add("WARNING: the door's StoryInteractable has requirements but sets no flags. Fill in Unlocked Flags on SwingDoor, or the door can be opened before it is unlocked.");

        if (oldScript != null)
        {
            Undo.RecordObject(target, "Remove doorOpening calls");
            int removed = RemoveCallsTo(target.onCompleted, oldScript);
            if (target.additionalEvents != null)
                foreach (StoryEvent e in target.additionalEvents)
                    if (e != null) removed += RemoveCallsTo(e.onCompleted, oldScript);
            if (removed > 0) report.Add($"Removed {removed} event call(s) to doorOpening (SwingDoor opens and closes the door itself).");
            Undo.DestroyObjectImmediate(oldScript);
            report.Add("Removed the old doorOpening script.");
        }

        if (source != null && source != target)
        {
            Undo.RecordObject(source, "Disable old StoryInteractable");
            source.enabled = false;
            foreach (Collider c in source.GetComponents<Collider>())
            {
                if (!c.enabled) continue;
                Undo.RecordObject(c, "Disable old door collider");
                c.enabled = false;
                report.Add($"Turned off the {c.GetType().Name} on \"{source.name}\" (it was the old aim spot and sat in the doorway).");
            }
            report.Add($"Turned off the old StoryInteractable on \"{source.name}\" (kept, not deleted).");
        }
        else if (source == null)
            report.Add("No StoryInteractable pointing at this door was found. Fill in the one on the hinge (prompt, locked lines, etc.).");

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(hinge.scene);
        Selection.activeGameObject = hinge;

        string message = string.Join("\n\n", report) +
                         "\n\nCheck the green box in the Scene view: that's where the door ends up when open. If it swings the wrong way, make Open Angle negative.";
        Debug.Log($"Swing door set up on \"{hinge.name}\":\n{message}", hinge);
        EditorUtility.DisplayDialog("Set Up Swing Door", message, "OK");
    }

    [MenuItem("Tools/Doors/Convert Old doorOpening Door", true)]
    private static bool CanSetUp() => Selection.gameObjects.Length > 0;

    // The other selected object with a StoryInteractable, or any StoryInteractable in the scene whose events call this door.
    private static StoryInteractable FindSource(GameObject hinge, doorOpening oldScript)
    {
        foreach (GameObject g in Selection.gameObjects)
        {
            if (g == hinge) continue;
            StoryInteractable s = g.GetComponent<StoryInteractable>();
            if (s != null) return s;
        }

        if (oldScript == null) return null;
        foreach (StoryInteractable s in Object.FindObjectsByType<StoryInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (s.gameObject == hinge || s.gameObject.scene != hinge.scene) continue;
            if (CallsTo(s.onCompleted, oldScript)) return s;
            if (s.additionalEvents != null && s.additionalEvents.Any(e => e != null && CallsTo(e.onCompleted, oldScript))) return s;
        }
        return null;
    }

    private static bool CallsTo(UnityEventBase evt, Object target)
    {
        if (evt == null) return false;
        for (int i = 0; i < evt.GetPersistentEventCount(); i++)
            if (evt.GetPersistentTarget(i) == target) return true;
        return false;
    }

    private static int RemoveCallsTo(UnityEventBase evt, Object target)
    {
        if (evt == null) return 0;
        int removed = 0;
        for (int i = evt.GetPersistentEventCount() - 1; i >= 0; i--)
            if (evt.GetPersistentTarget(i) == target)
            {
                UnityEventTools.RemovePersistentListener(evt, i);
                removed++;
            }
        return removed;
    }
}
