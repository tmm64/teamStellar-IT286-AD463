/*
 * ====================================================================================================
 * RestoreLostInteractions.cs  (Editor window: Tools > Story > Restore Lost Interactions)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant), then edited, updated and iterated
 *    on with Claude Code over several rounds of testing and feedback.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Puts back interactions that were lost when teammates swapped models on 7 Dec 2026 (Unity drops components that were
 *  added onto a part of a model when that part no longer exists). The original settings were recovered from git
 *  commit 1323606 and are stored in this file, so they can be applied onto the new model. It also finds objects that
 *  ended up with two copies of the same interaction and lets you keep the scene's own version.
 *
 * FEATURES
 *  - Nightstand: restores 'Check Nightstand' (needs record-hunt + record1-message, gives the Rose Record, sets record2-recieved)
 *    and the follow-up 'Check Cabinet' onto the object you choose (or the one it finds automatically).
 *  - Lobby doors: restores the 'Inspect Lobby Door' flavor text onto the selected door objects.
 *  - Adds a Box Collider sized to the model if the object has none, so the player can aim at it.
 *  - Duplicates: lists objects with two interactions of the same kind (one from a prefab, one from the scene) and can remove
 *    the prefab's copy in this scene only.
 *  - Everything is undoable; save the scene afterwards.
 *
 * HOW TO ADD ONTO IT
 *  - To restore another lost interaction: copy its settings from an old commit (git show <commit>:<scene>), write them as a new
 *    string[] in the Data section using the same "path|kind|value" lines, and add a button in OnGUI that calls Restore(targets, NewData, "name").
 *  - The data format is explained above Apply(): s = text, n = number/bool/enum, r = asset reference (guid:fileID), z = array size.
 *    Array sizes must come before the array's elements.
 *  - If StoryInteractable fields are renamed, update the property paths in the Data section to match.
 * ====================================================================================================
 */

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/**
 * Tools → Story → Restore Lost Interactions
 *
 * When teammates swapped some models on 7 Dec 2026, interactions that had been added onto parts of the OLD models were
 * dropped (Unity removes a component when the model part it sat on no longer exists). This window puts them back,
 * exactly as they were in commit 1323606, onto whatever new object you choose:
 *   - Nightstand: "Check Nightstand" (needs record-hunt + record1-message, gives the Rose Record, sets record2-recieved)
 *     and "Check Cabinet" afterwards. testingColliders only.
 *   - Lobby doors: the "Inspect Lobby Door" flavor text (4 doors, both scenes).
 * A Box Collider sized to the model is added too if the object has none, so the player can aim at it.
 *
 * It also finds objects that now have TWO interactions of the same kind because a teammate built one into a prefab
 * while the scene still had its own (e.g. the Past clock: the new clock prefab brings the Present "broken clock"
 * setup, while the Past scene still has its "Set the Alarm" setup). The game only uses the first one, so the scene's
 * own setup is ignored. "Keep this scene's version" removes the prefab's copy on that object in this scene only.
 *
 * Everything is undoable. Save the scene afterwards.
 */
// Editor window class. The fields below hold what the window remembers while it's open.
public class RestoreLostInteractions : EditorWindow
{
    private GameObject nightstandTarget;
    private readonly List<string> log = new List<string>();
    private List<Duplicate> duplicates;
    private Vector2 scroll;

    // One object that has the same kind of interaction twice: which copies came from the prefab and which from the scene.
    private class Duplicate
    {
        public GameObject go;
        public List<Component> fromPrefab = new List<Component>();
        public List<Component> fromScene = new List<Component>();
        public string summary;
    }

    // MENU: opens the window.
    [MenuItem("Tools/Story/Restore Lost Interactions")]
    private static void Open()
    {
        var w = GetWindow<RestoreLostInteractions>("Restore Interactions");
        w.FindNightstand();
    }

    // WINDOW LAYOUT: draws the three sections (Nightstand, Lobby doors, Duplicates) and their buttons every repaint.
    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);

        // ---------------------------------------------------------- Nightstand
        EditorGUILayout.LabelField("Nightstand (testingColliders)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("\"Check Nightstand\": needs record-hunt + record1-message, gives the Rose Record and sets record2-recieved. " +
                                "Then \"Check Cabinet\": \"The cabinet is now empty\". It used to be on PF_Nightstand (1) in PF_2ndFloor, " +
                                "which is now \"Nightstand (1)\".", MessageType.None);
        using (new EditorGUILayout.HorizontalScope())
        {
            nightstandTarget = (GameObject)EditorGUILayout.ObjectField("Put it on", nightstandTarget, typeof(GameObject), true);
            if (GUILayout.Button("Find", GUILayout.Width(50))) FindNightstand();
            if (GUILayout.Button("Use Selection", GUILayout.Width(100)) && Selection.activeGameObject != null) nightstandTarget = Selection.activeGameObject;
        }
        using (new EditorGUI.DisabledScope(nightstandTarget == null))
            if (GUILayout.Button("Restore Nightstand Interaction")) Restore(new[] { nightstandTarget }, NightstandData, "nightstand");

        // ---------------------------------------------------------- Lobby doors
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Lobby doors (both scenes)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("\"Inspect Lobby Door\": \"This door looks ornate and a bit too gaudy. / I don't think I need to be investigating over here.\" " +
                                "It was on 4 lobby doors. Select the new door models in the Hierarchy (Ctrl/Cmd-click several), then press the button.",
                                MessageType.None);
        using (new EditorGUI.DisabledScope(Selection.gameObjects.Length == 0))
            if (GUILayout.Button($"Restore on {Selection.gameObjects.Length} Selected Object(s)")) Restore(Selection.gameObjects, LobbyDoorData, "lobby door");

        // ---------------------------------------------------------- Duplicates
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Doubled-up interactions (open scenes)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Objects with two StoryInteractables or two interaction menus (e.g. two ClockPuzzles). Only the first one is used in game.",
                                MessageType.None);
        if (GUILayout.Button("Scan Open Scenes")) ScanDuplicates();
        if (duplicates != null)
        {
            if (duplicates.Count == 0) EditorGUILayout.HelpBox("None found.", MessageType.Info);
            foreach (Duplicate d in duplicates.ToList())
            {
                if (d.go == null) { duplicates.Remove(d); continue; }
                EditorGUILayout.HelpBox(d.summary, MessageType.Warning);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Show", GUILayout.Width(50))) { Selection.activeGameObject = d.go; EditorGUIUtility.PingObject(d.go); }
                    using (new EditorGUI.DisabledScope(d.fromPrefab.Count == 0 || d.fromScene.Count == 0))
                        if (GUILayout.Button("Keep this scene's version (remove the prefab's copy here)")) KeepSceneVersion(d);
                }
            }
        }

        if (log.Count > 0)
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.HelpBox(string.Join("\n", log.Skip(Mathf.Max(0, log.Count - 8))), MessageType.Info);
        }
        EditorGUILayout.EndScrollView();
    }

    private void OnSelectionChange() => Repaint();

    // ------------------------------------------------------------------ Restore

    // Looks for the new nightstand model in the open scene so the target field can be filled automatically.
    private void FindNightstand()
    {
        foreach (Transform t in AllTransforms())
            if (t.name == "Nightstand (1)" && t.gameObject.scene.name.Contains("testingColliders") && !t.gameObject.scene.name.Contains("Past"))
            { nightstandTarget = t.gameObject; return; }
    }

    // RESTORE: for each target object, adds a StoryInteractable (and a BoxCollider if there's no collider), then writes the
    // saved settings onto it with Apply(). Reports any setting that couldn't be written.
    private void Restore(IEnumerable<GameObject> targets, string[] data, string what)
    {
        string eventId = data[0].Split('\t')[2];
        Undo.SetCurrentGroupName("Restore " + what);
        int group = Undo.GetCurrentGroup();
        foreach (GameObject go in targets.Where(g => g != null && g.scene.IsValid()))
        {
            if (go.GetComponents<StoryInteractable>().Any(s => s.eventId == eventId))
            {
                log.Add($"{go.name} already has the {what} interaction.");
                continue;
            }
            if (go.GetComponent<StoryInteractable>() != null)
                log.Add($"Note: {go.name} already had another StoryInteractable; the first one on the object is the one that plays.");

            StoryInteractable story = Undo.AddComponent<StoryInteractable>(go);
            var so = new SerializedObject(story);
            List<string> problems = Apply(so, data);
            so.ApplyModifiedProperties();

            bool collider = go.GetComponentsInChildren<Collider>(true).Any(c => !c.isTrigger);
            if (!collider && TryLocalBounds(go.transform, out Bounds b))
            {
                BoxCollider box = Undo.AddComponent<BoxCollider>(go);
                box.center = b.center;
                box.size = b.size;
            }
            EditorSceneManager.MarkSceneDirty(go.scene);
            log.Add($"Restored the {what} interaction on {go.name}{(collider ? "" : " (+ Box Collider)")}." +
                    (problems.Count > 0 ? " Couldn't set: " + string.Join(", ", problems) : ""));
        }
        Undo.CollapseUndoOperations(group);
    }

    // Each line: property path, kind (s string, n number/bool/enum, r asset reference "guid:fileID", z array size), value.
    private static List<string> Apply(SerializedObject so, string[] data)
    {
        var problems = new List<string>();
        foreach (string line in data)
        {
            string[] p = line.Split('\t');
            string path = p[0], kind = p[1], value = p.Length > 2 ? p[2] : "";
            SerializedProperty prop = so.FindProperty(path);
            if (prop == null) { problems.Add(path); continue; }
            switch (kind)
            {
                case "z":
                    prop.arraySize = int.Parse(value, CultureInfo.InvariantCulture);
                    so.ApplyModifiedPropertiesWithoutUndo(); so.Update();
                    break;
                case "s": prop.stringValue = value; break;
                case "n":
                    double n = double.Parse(value, CultureInfo.InvariantCulture);
                    switch (prop.propertyType)
                    {
                        case SerializedPropertyType.Boolean: prop.boolValue = n != 0; break;
                        case SerializedPropertyType.Float: prop.floatValue = (float)n; break;
                        case SerializedPropertyType.Enum: prop.intValue = (int)n; break;
                        default: prop.intValue = (int)n; break;
                    }
                    break;
                case "r":
                    if (string.IsNullOrEmpty(value)) { prop.objectReferenceValue = null; break; }
                    string[] r = value.Split(':');
                    string assetPath = AssetDatabase.GUIDToAssetPath(r[0]);
                    Object asset = AssetDatabase.LoadAllAssetsAtPath(assetPath).FirstOrDefault(o =>
                        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out string _, out long id) && id.ToString() == r[1])
                        ?? AssetDatabase.LoadMainAssetAtPath(assetPath);
                    if (asset == null) problems.Add(path + " (missing asset)");
                    prop.objectReferenceValue = asset;
                    break;
            }
        }
        return problems;
    }

    // Measures the model's renderers in the object's own space, used to size the added BoxCollider.
    private static bool TryLocalBounds(Transform root, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (f.sharedMesh == null) continue;
            Bounds m = f.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = m.center + Vector3.Scale(m.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = root.InverseTransformPoint(f.transform.TransformPoint(c));
                if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; } else bounds.Encapsulate(p);
            }
        }
        return any;
    }

    // ------------------------------------------------------------------ Duplicates

    // DUPLICATE SCAN: finds objects whose interaction components come both from a prefab and from the scene.
    private void ScanDuplicates()
    {
        duplicates = new List<Duplicate>();
        foreach (Transform t in AllTransforms())
        {
            var stories = t.GetComponents<StoryInteractable>();
            var menus = t.GetComponents<MonoBehaviour>().Where(m => m is IInteractionMenu).ToList();
            var byType = menus.GroupBy(m => m.GetType()).Where(g => g.Count() > 1).SelectMany(g => g).ToList();
            if (stories.Length < 2 && byType.Count == 0) continue;

            var all = new List<Component>();
            if (stories.Length > 1) all.AddRange(stories);
            all.AddRange(byType);
            var d = new Duplicate { go = t.gameObject };
            foreach (Component c in all)
            {
                bool fromPrefab = PrefabUtility.IsPartOfPrefabInstance(c) && !PrefabUtility.IsAddedComponentOverride(c);
                (fromPrefab ? d.fromPrefab : d.fromScene).Add(c);
            }
            string Describe(Component c) => c is StoryInteractable s ? $"StoryInteractable \"{s.eventId}\" ({s.prompt})" : c.GetType().Name;
            d.summary = $"{t.gameObject.scene.name}: {PathOf(t)}\n" +
                        (d.fromPrefab.Count > 0 ? "From the prefab: " + string.Join(", ", d.fromPrefab.Select(Describe)) + "\n" : "") +
                        (d.fromScene.Count > 0 ? "Added in this scene: " + string.Join(", ", d.fromScene.Select(Describe)) : "");
            duplicates.Add(d);
        }
    }

    // Removes the prefab-provided copies on that object (in this scene only), so the scene's own setup is used.
    private void KeepSceneVersion(Duplicate d)
    {
        Undo.SetCurrentGroupName("Keep scene's interaction");
        int group = Undo.GetCurrentGroup();
        int removed = 0;
        foreach (Component c in d.fromPrefab)
        {
            try { Undo.DestroyObjectImmediate(c); removed++; }
            catch (System.Exception e) { log.Add($"Couldn't remove {c.GetType().Name} on {d.go.name}: {e.Message}"); }
        }
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(d.go.scene);
        log.Add($"{d.go.scene.name}: removed {removed} prefab copy/copies on {d.go.name}; this scene's own setup is used now.");
        duplicates.Remove(d);
    }

    // ------------------------------------------------------------------ Helpers

    private static IEnumerable<Transform> AllTransforms()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (!s.isLoaded) continue;
            foreach (GameObject r in s.GetRootGameObjects())
                foreach (Transform t in r.GetComponentsInChildren<Transform>(true)) yield return t;
        }
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

    // ------------------------------------------------------------------ Data (from commit 1323606, testingColliders)

    private static readonly string[] NightstandData =
    {
        "eventId\ts\tcheck-nightstand",
        "prompt\ts\tCheck Nightstand",
        "onceOnly\tn\t1",
        "hideAfterCompletion\tn\t0",
        "dialogueLines\tz\t4",
        "dialogueLines.Array.data[0]\ts\tIt's a nightstand. ",
        "dialogueLines.Array.data[1]\ts\tIt looks like there's something in the cabinet. ",
        "dialogueLines.Array.data[2]\ts\tIt looks like the message in the record was right.",
        "dialogueLines.Array.data[3]\ts\tThere was something here. But why?",
        "dialogueSpeakerIds\tz\t4",
        "dialogueSpeakerIds.Array.data[0]\ts\t",
        "dialogueSpeakerIds.Array.data[1]\ts\t",
        "dialogueSpeakerIds.Array.data[2]\ts\tMcGruff",
        "dialogueSpeakerIds.Array.data[3]\ts\tMcGruff",
        "silent\tn\t0",
        "requiredFlags\tz\t2",
        "requiredFlags.Array.data[0]\ts\trecord-hunt",
        "requiredFlags.Array.data[1]\ts\trecord1-message",
        "requiredItems\tz\t0",
        "requiredStance\tn\t0",
        "hiddenWhenFlags\tz\t0",
        "hiddenWhenItems\tz\t0",
        "consumeRequiredItems\tn\t0",
        "lockedLines\tz\t2",
        "lockedLines.Array.data[0]\ts\tIt's a nightstand. ",
        "lockedLines.Array.data[1]\ts\tI shouldn't get distracted and get back to the investigation.",
        "lockedSpeakerIds\tz\t0",
        "flagsToSet\tz\t1",
        "flagsToSet.Array.data[0]\ts\trecord2-recieved",
        "itemToCollect\tr\t1d895e0216fd8438ca6a9ed6c788e2ca:11400000",
        "onCompleted.m_PersistentCalls.m_Calls\tz\t0",
        "additionalEvents\tz\t1",
        "additionalEvents.Array.data[0].eventId\ts\tempty-cabinet",
        "additionalEvents.Array.data[0].prompt\ts\tCheck Cabinet",
        "additionalEvents.Array.data[0].onceOnly\tn\t0",
        "additionalEvents.Array.data[0].dialogueLines\tz\t1",
        "additionalEvents.Array.data[0].dialogueLines.Array.data[0]\ts\tThe cabinet is now empty",
        "additionalEvents.Array.data[0].dialogueSpeakerIds\tz\t0",
        "additionalEvents.Array.data[0].silent\tn\t0",
        "additionalEvents.Array.data[0].requiredFlags\tz\t1",
        "additionalEvents.Array.data[0].requiredFlags.Array.data[0]\ts\trecord2-recieved",
        "additionalEvents.Array.data[0].requiredItems\tz\t0",
        "additionalEvents.Array.data[0].requiredStance\tn\t0",
        "additionalEvents.Array.data[0].hiddenWhenFlags\tz\t0",
        "additionalEvents.Array.data[0].hiddenWhenItems\tz\t0",
        "additionalEvents.Array.data[0].consumeRequiredItems\tn\t0",
        "additionalEvents.Array.data[0].flagsToSet\tz\t0",
        "additionalEvents.Array.data[0].itemToCollect\tr\t",
        "additionalEvents.Array.data[0].onCompleted.m_PersistentCalls.m_Calls\tz\t0",
    };

    private static readonly string[] LobbyDoorData =
    {
        "eventId\ts\tMiscLobbyDoor",
        "prompt\ts\tInspect Lobby Door",
        "onceOnly\tn\t0",
        "hideAfterCompletion\tn\t0",
        "dialogueLines\tz\t2",
        "dialogueLines.Array.data[0]\ts\tThis door looks ornate and a bit too gaudy.  ",
        "dialogueLines.Array.data[1]\ts\tI don't think I need to be investigating over here.",
        "dialogueSpeakerIds\tz\t1",
        "dialogueSpeakerIds.Array.data[0]\ts\tMcGruff",
        "silent\tn\t0",
        "requiredFlags\tz\t0",
        "requiredItems\tz\t0",
        "requiredStance\tn\t0",
        "hiddenWhenFlags\tz\t0",
        "hiddenWhenItems\tz\t0",
        "consumeRequiredItems\tn\t0",
        "lockedLines\tz\t1",
        "lockedLines.Array.data[0]\ts\tI need another clue first.",
        "lockedSpeakerIds\tz\t0",
        "flagsToSet\tz\t0",
        "itemToCollect\tr\t",
        "onCompleted.m_PersistentCalls.m_Calls\tz\t0",
        "additionalEvents\tz\t0",
    };
}
