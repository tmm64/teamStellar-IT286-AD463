/*
 * ====================================================================================================
 * RebuildLostTutorialWork.cs  (Editor tool: Tools > Rebuild Lost Tutorial Work)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant), then edited, updated and iterated
 *    on with Claude Code over several rounds of testing and feedback.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  A one-time recovery tool. After the Nov 24 crash lost the newest tutorial objects, this rebuilds them inside the
 *  TempTesting scene by copying existing, working objects (a tutorial suitcase and the first Reception Note) and filling
 *  in the new codes, flags, dialogue and rewards.
 *
 * FEATURES
 *  - Builds the Cigar suitcase (code 9753) beside Sofa 2 (16).
 *  - Builds Reception Notes 2-4 inside a group that a FlagGate shows once 'reception-note' is set.
 *  - Builds the final reception lock (code 6767) that gives the Room 145 key.
 *  - Skips anything that already exists, so running it twice doesn't make copies. One Ctrl/Cmd+Z undoes the whole run.
 *  - Shows a report of what was added or skipped.
 *
 * HOW TO ADD ONTO IT
 *  - This tool was for a one-time recovery and can be deleted once the scene is saved; it is kept as an example of building
 *    story objects from code.
 *  - To build another suitcase lock, call BuildSuitcase(...) with new names, code, flags, lines and reward, inside an
 *    "if (Find(scene, name) != null) skip" check like the ones in Rebuild().
 *  - To build another note, call BuildNote(...) with the note's name, position, event ID, flag, item and lines.
 *  - Fields are filled through SerializedObject/FindProperty using the field names in the scripts (e.g. "_PuzzleCode");
 *    if a field is renamed in ComboLockPuzzle or StoryInteractable, update the matching string here.
 * ====================================================================================================
 */

using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// One-time helper that rebuilds the tutorial objects lost in the Nov 24 crash, inside the open TempTesting scene.
// Run it from Tools > Rebuild Lost Tutorial Work, check the result, then save the scene. Every step can be undone
// with Ctrl/Cmd+Z. Safe to delete this file once the scene is saved.
// Static editor class: only exists in the editor, never in the built game.
public static class RebuildLostTutorialWork
{
    // The scene this tool works on, and the suitcase it copies to make new suitcase locks.
    private const string SceneName = "TempTesting";
    private const string SourceSuitcase = "Tutorial Suitcase Key Hunt 2";

    // MAIN STEP: checks the right scene is open and the source objects exist, then builds the three
    // groups of objects (numbered 1-3 below). Everything is grouped into one undo step and the scene is marked as changed.
    [MenuItem("Tools/Rebuild Lost Tutorial Work")]
    private static void Rebuild()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            EditorUtility.DisplayDialog("Rebuild Lost Tutorial Work", $"Open the {SceneName} scene first.", "OK");
            return;
        }

        GameObject suitcase = Find(scene, SourceSuitcase);
        GameObject receptionNote = Find(scene, "Reception Note");
        GameObject sofa = Find(scene, "Sofa 2 (16)");
        if (suitcase == null || receptionNote == null)
        {
            EditorUtility.DisplayDialog("Rebuild Lost Tutorial Work",
                $"Could not find '{SourceSuitcase}' or 'Reception Note' in the scene. Nothing was changed.", "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Rebuild Lost Tutorial Work");
        int group = Undo.GetCurrentGroup();
        List<string> report = new List<string>();

        float floorY = suitcase.transform.position.y;
        Vector3 notePos = receptionNote.transform.position;

        // 1. Cigar suitcase near Sofa 2 (16)
        if (Find(scene, "Tutorial Suitcase Key Hunt 4") != null)
            report.Add("Skipped Cigar suitcase: 'Tutorial Suitcase Key Hunt 4' already exists.");
        else
        {
            Vector3 pos = sofa != null ? sofa.transform.position + sofa.transform.right * 1.2f : notePos + new Vector3(4f, 0f, 0f);
            pos.y = floorY;
            BuildSuitcase(suitcase, "Tutorial Suitcase Key Hunt 4", "Tutorial Suitcase 4", "Tutorial Suitcase Lock 4", pos,
                code: "9753", solvedFlag: "suitcase4-unlocked",
                lockedEventId: "LockedSuitcase4", unlockEventId: "UnlockSuitcase4", openedEventId: "Suitcase4Unlocked",
                introLines: new[] { "This suitcase looks to be tucked beside the sofa. ", "It looks like there's a padlock on it. ", "Guess I need a code to unlock it." },
                introSpeakers: new[] { "", "", "McGruff" },
                unlockRequiredFlag: "reception-note",
                openedLines: new[] { "You unlock the suitcase.", "There was a cigar inside." },
                reward: LoadItem("Cigar"));
            report.Add(sofa != null
                ? "Added 'Tutorial Suitcase Key Hunt 4' beside Sofa 2 (16): code 9753, gives the Cigar."
                : "Added 'Tutorial Suitcase Key Hunt 4' (Sofa 2 (16) not found, placed near the Reception Note): code 9753, gives the Cigar.");
        }

        // 2. Reception Notes 2-4, shown by a FlagGate once the first Reception Note is read
        if (Find(scene, "Reception Notes 2-4") != null)
            report.Add("Skipped notes: 'Reception Notes 2-4' already exists.");
        else
        {
            GameObject group24 = new GameObject("Reception Notes 2-4");
            Undo.RegisterCreatedObjectUndo(group24, "Create notes group");
            SceneManager.MoveGameObjectToScene(group24, scene);

            BuildNote(receptionNote, group24, "Reception Note 2", notePos + new Vector3(0f, 0f, 1.0f), "ReceptionNote2", "reception-note-2",
                LoadItem("ReceptionNote2"),
                new[] { "There's another note here.", "It just has a list of numbers on it.", "I wonder what they're for..." },
                new[] { "", "", "McGruff" });
            BuildNote(receptionNote, group24, "Reception Note 3", notePos + new Vector3(0f, 0f, 2.0f), "ReceptionNote3", "reception-note-3",
                LoadItem("ReceptionNote3"),
                new[] { "[PLACEHOLDER] There's another note here.", "[PLACEHOLDER] Replace these lines with Reception Note 3's text." },
                new string[0]);
            BuildNote(receptionNote, group24, "Reception Note 4", notePos + new Vector3(0f, 0f, 3.0f), "ReceptionNote4", "reception-note-4",
                LoadItem("ReceptionNote4"),
                new[] { "[PLACEHOLDER] There's another note here.", "[PLACEHOLDER] Replace these lines with Reception Note 4's text." },
                new string[0]);

            GameObject gateObj = new GameObject("Reception Notes Gate");
            Undo.RegisterCreatedObjectUndo(gateObj, "Create notes gate");
            SceneManager.MoveGameObjectToScene(gateObj, scene);
            FlagGate gate = Undo.AddComponent<FlagGate>(gateObj);
            SerializedObject so = new SerializedObject(gate);
            so.FindProperty("target").objectReferenceValue = group24;
            SetStrings(so.FindProperty("requiredFlags"), "reception-note");
            so.ApplyModifiedProperties();

            group24.SetActive(false); // the gate turns it on once 'reception-note' is set
            report.Add("Added 'Reception Notes 2-4' (Notes 2, 3, 4) and 'Reception Notes Gate', which shows them once 'reception-note' is set.");
        }

        // 3. Final reception lock that gives the Room 145 key
        if (Find(scene, "Tutorial Reception Final Lock") != null)
            report.Add("Skipped final lock: 'Tutorial Reception Final Lock' already exists.");
        else
        {
            Vector3 pos = notePos + new Vector3(1.5f, 0f, 0f);
            pos.y = floorY;
            BuildSuitcase(suitcase, "Tutorial Reception Final Lock", "Tutorial Reception Lockbox", "Tutorial Reception Lock Final", pos,
                code: "6767", solvedFlag: "final-lock-unlocked",
                lockedEventId: "FinalReceptionLock", unlockEventId: "UnlockFinalReceptionLock", openedEventId: "FinalReceptionLockOpened",
                introLines: new[] { "There's a case hidden behind the reception desk. ", "It has a padlock on it. ", "This must be where the last key is hidden." },
                introSpeakers: new[] { "", "", "McGruff" },
                unlockRequiredFlag: "reception-note",
                openedLines: new[] { "You unlock the case.", "There's a room key inside. Room 145." },
                reward: LoadItem("Room145Key"));
            report.Add("Added 'Tutorial Reception Final Lock' next to the Reception Note: code 6767, gives Room Key 145.");
        }

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        report.Add("");
        report.Add("Move the new objects into place, then save the scene (Cmd+S).");
        string message = string.Join("\n", report);
        Debug.Log("[RebuildLostTutorialWork]\n" + message);
        EditorUtility.DisplayDialog("Rebuild Lost Tutorial Work", message, "OK");
    }

    // Copies a working suitcase (case + combo lock), renames the parts and fills in:
    //  - the ComboLockPuzzle: code, solved flag, starting digits all 0, no cylinders locked;
    //  - the StoryInteractable: the intro lines, then additionalEvents[0] = "unlock" (opens the lock once unlockRequiredFlag is set)
    //    and additionalEvents[1] = "opened" (plays once the lock is solved and gives the reward item).
    private static void BuildSuitcase(GameObject source, string rootName, string caseName, string lockName, Vector3 position,
        string code, string solvedFlag, string lockedEventId, string unlockEventId, string openedEventId,
        string[] introLines, string[] introSpeakers, string unlockRequiredFlag, string[] openedLines, Item reward)
    {
        GameObject root = Duplicate(source);
        root.name = rootName;
        root.transform.position = position;

        StoryInteractable story = root.GetComponentInChildren<StoryInteractable>(true);
        ComboLockPuzzle combo = root.GetComponentInChildren<ComboLockPuzzle>(true);
        foreach (Transform child in root.transform)
        {
            if (story != null && story.transform.IsChildOf(child)) child.name = caseName;
            else if (combo != null && combo.transform.IsChildOf(child)) child.name = lockName;
        }

        if (combo != null)
        {
            SerializedObject lockSo = new SerializedObject(combo);
            lockSo.FindProperty("_PuzzleCode").stringValue = code;
            lockSo.FindProperty("_SolvedFlagName").stringValue = solvedFlag;
            SerializedProperty digits = lockSo.FindProperty("_StartingDigits");
            for (int i = 0; i < digits.arraySize; i++) digits.GetArrayElementAtIndex(i).intValue = 0;
            SerializedProperty locked = lockSo.FindProperty("_LockedCylinders");
            for (int i = 0; i < locked.arraySize; i++) locked.GetArrayElementAtIndex(i).boolValue = false;
            lockSo.ApplyModifiedProperties();
        }

        if (story == null) return;
        SerializedObject so = new SerializedObject(story);
        so.FindProperty("eventId").stringValue = lockedEventId;
        SetStrings(so.FindProperty("dialogueLines"), introLines);
        SetStrings(so.FindProperty("dialogueSpeakerIds"), introSpeakers);

        SerializedProperty events = so.FindProperty("additionalEvents");
        if (events.arraySize >= 2)
        {
            SerializedProperty unlock = events.GetArrayElementAtIndex(0);
            unlock.FindPropertyRelative("eventId").stringValue = unlockEventId;
            SetStrings(unlock.FindPropertyRelative("requiredFlags"), unlockRequiredFlag);
            // Point "Unlock" at this copy's own lock (duplicating should already do this; this makes sure).
            SerializedProperty calls = unlock.FindPropertyRelative("onCompleted.m_PersistentCalls.m_Calls");
            if (calls != null && calls.arraySize > 0 && combo != null)
                calls.GetArrayElementAtIndex(0).FindPropertyRelative("m_Target").objectReferenceValue = combo;

            SerializedProperty opened = events.GetArrayElementAtIndex(1);
            opened.FindPropertyRelative("eventId").stringValue = openedEventId;
            SetStrings(opened.FindPropertyRelative("requiredFlags"), solvedFlag);
            SetStrings(opened.FindPropertyRelative("dialogueLines"), openedLines);
            SetStrings(opened.FindPropertyRelative("dialogueSpeakerIds"));
            opened.FindPropertyRelative("itemToCollect").objectReferenceValue = reward;
        }
        so.ApplyModifiedProperties();
    }

    // Copies the first Reception Note and fills in its event ID, lines, the flag it sets and the item it gives.
    // Each note needs 'reception-note' and hides itself once read (hideAfterCompletion).
    private static void BuildNote(GameObject source, GameObject parent, string name, Vector3 position, string eventId,
        string flag, Item item, string[] lines, string[] speakers)
    {
        GameObject note = Duplicate(source);
        note.name = name;
        Undo.SetTransformParent(note.transform, parent.transform, "Parent note");
        note.transform.position = position;
        note.SetActive(true);

        StoryInteractable story = note.GetComponent<StoryInteractable>();
        if (story == null) return;
        SerializedObject so = new SerializedObject(story);
        so.FindProperty("eventId").stringValue = eventId;
        so.FindProperty("prompt").stringValue = "Inspect Note";
        so.FindProperty("onceOnly").boolValue = true;
        so.FindProperty("hideAfterCompletion").boolValue = true;
        SetStrings(so.FindProperty("dialogueLines"), lines);
        SetStrings(so.FindProperty("dialogueSpeakerIds"), speakers);
        SetStrings(so.FindProperty("requiredFlags"), "reception-note");
        SetStrings(so.FindProperty("flagsToSet"), flag);
        so.FindProperty("itemToCollect").objectReferenceValue = item;
        so.ApplyModifiedProperties();
    }

    // Duplicates like Edit > Duplicate, so prefab links and references inside the copied hierarchy are kept.
    private static GameObject Duplicate(GameObject source)
    {
        Selection.activeGameObject = source;
        Unsupported.DuplicateGameObjectsUsingPasteboard();
        return Selection.activeGameObject;
    }

    // Loads an item asset from Assets/Items by file name (warns in the Console if it's missing).
    private static Item LoadItem(string assetName)
    {
        Item item = AssetDatabase.LoadAssetAtPath<Item>($"Assets/Items/{assetName}.asset");
        if (item == null) Debug.LogWarning($"[RebuildLostTutorialWork] Item 'Assets/Items/{assetName}.asset' not found.");
        return item;
    }

    // Helper: replaces a string array field (lines, flags, speaker IDs) with the given values.
    private static void SetStrings(SerializedProperty array, params string[] values)
    {
        array.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).stringValue = values[i];
    }

    // Helper: finds an object anywhere in the scene by exact name, including inactive objects.
    private static GameObject Find(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t.gameObject;
        return null;
    }
}
