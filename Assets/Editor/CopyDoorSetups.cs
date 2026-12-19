/*
 * ====================================================================================================
 * CopyDoorSetups.cs  (Editor window: Tools > Doors > Copy Door Setups To Another Scene)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant), then edited, updated and iterated
 *    on with Claude Code over several rounds of testing and feedback.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Repeats the door work done in one scene in the other scene (the Present and Past scenes started as copies, so they
 *  share their doors). For every SwingDoor in the source scene it copies the door over, or updates the existing one, and
 *  repeats the model changes made around it.
 *
 * FEATURES
 *  - New doors are copied over with their hinge, SwingDoor, StoryInteractable and swinging model (back handle / thick mesh).
 *  - Doors that already exist in the target keep their own StoryInteractable and locking flags; only position, swing settings
 *    and the swinging model are replaced.
 *  - Plain models around each door that were switched off, switched on, added or deleted are changed the same way.
 *    Only visual-only objects (no scripts or colliders) near a door are ever touched.
 *  - Preview first, untick anything you don't want, then Apply. Double doors are re-linked to their copies. Nothing is saved
 *    automatically; save the target scene after checking it.
 *
 * HOW TO ADD ONTO IT
 *  - To copy another kind of change, add a value to the Kind enum, a heading in Heading(), find the changes in Preview(),
 *    and perform them in Apply()'s switch.
 *  - Objects are matched across scenes by ObjectIndex (shared object IDs first, then hierarchy path); doors by position.
 *    Adjust ObjectIndex if objects stop matching after a reorganisation.
 *  - The search area around each door comes from DoorArea(); widen b.Expand(...) to include objects further from the door.
 * ====================================================================================================
 */

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/**
 * Tools → Doors → Copy Door Setups To Another Scene
 *
 * Repeats the door work done in one scene (e.g. testingColliders) in another (e.g. testingCollidersPastUpdated), for
 * every SwingDoor in the source scene:
 *   - Doors: a door that does not exist in the target yet is copied over (hinge, SwingDoor, StoryInteractable, the
 *     swinging model with its back handle / thickened mesh). A door that already exists there (e.g. Room 145's
 *     "Door Hinge (1)") keeps its own StoryInteractable (dialogue, key, flags) and SwingDoor locking settings; only its
 *     position, swing settings and swinging model are replaced.
 *   - Around each door: plain models that were switched off, switched on, added (e.g. "pCube55 (Back)") or deleted
 *     (e.g. AccentLeft/AccentRight) are changed the same way.
 * Objects are matched by their shared object IDs (the scenes started as copies of each other), then by hierarchy path;
 * doors are matched by position. Press Preview, untick anything you don't want, then Apply. Nothing is saved: check the
 * target scene, then save it (Ctrl/Cmd+S with it active, or right-click it in the Hierarchy → Save Scene).
 */
public class CopyDoorSetups : EditorWindow
{
    private SceneAsset sourceScene, targetScene;
    private readonly List<Action> actions = new List<Action>();
    private Vector2 scroll;
    private string message = "";

    // The kinds of change this tool can make; each preview line is one Action of one Kind.
    private enum Kind { NewDoor, UpdateDoor, SwitchOff, SwitchOn, Add, Remove }

    // One planned change: what kind, which objects in the source/target scene, a description, and whether it's ticked.
    private class Action
    {
        public bool apply = true;
        public Kind kind;
        public string label;
        public GameObject source;       // object in the source scene
        public GameObject target;       // existing object in the target scene (if any)
        public Transform targetParent;  // for Add
    }

    // MENU: opens the window.
    [MenuItem("Tools/Doors/Copy Door Setups To Another Scene")]
    private static void Open()
    {
        var w = GetWindow<CopyDoorSetups>("Copy Door Setups");
        w.sourceScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SceneManager.GetActiveScene().path);
        string past = AssetDatabase.FindAssets("testingCollidersPastUpdated t:Scene").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
        if (past != null && past != SceneManager.GetActiveScene().path) w.targetScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(past);
    }

    // WINDOW LAYOUT: choose source and target scenes, Preview, the list of changes (grouped by Kind) and Apply.
    private void OnGUI()
    {
        EditorGUILayout.HelpBox("Copies every SwingDoor and the door-model changes around it from the source scene into the target scene. " +
                                "Preview first; nothing is saved until you save the target scene.", MessageType.None);
        EditorGUI.BeginChangeCheck();
        sourceScene = (SceneAsset)EditorGUILayout.ObjectField("From (done)", sourceScene, typeof(SceneAsset), false);
        targetScene = (SceneAsset)EditorGUILayout.ObjectField("To", targetScene, typeof(SceneAsset), false);
        if (EditorGUI.EndChangeCheck()) actions.Clear();

        using (new EditorGUI.DisabledScope(sourceScene == null || targetScene == null || sourceScene == targetScene || Application.isPlaying))
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Preview", GUILayout.Height(24))) Preview();
            using (new EditorGUI.DisabledScope(actions.Count == 0))
                if (GUILayout.Button("Apply Ticked", GUILayout.Height(24))) Apply();
        }

        if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, MessageType.Info);
        if (actions.Count == 0) return;

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Tick all", EditorStyles.miniButtonLeft)) actions.ForEach(a => a.apply = true);
            if (GUILayout.Button("Untick all", EditorStyles.miniButtonRight)) actions.ForEach(a => a.apply = false);
        }
        scroll = EditorGUILayout.BeginScrollView(scroll);
        Kind? last = null;
        foreach (Action a in actions)
        {
            if (last != a.kind) { EditorGUILayout.Space(4); EditorGUILayout.LabelField(Heading(a.kind), EditorStyles.boldLabel); last = a.kind; }
            using (new EditorGUILayout.HorizontalScope())
            {
                a.apply = EditorGUILayout.ToggleLeft(a.label, a.apply);
                GameObject ping = a.target != null ? a.target : a.source;
                if (ping != null && GUILayout.Button("Show", EditorStyles.miniButton, GUILayout.Width(44)))
                { Selection.activeGameObject = ping; EditorGUIUtility.PingObject(ping); SceneView.FrameLastActiveSceneView(); }
            }
        }
        EditorGUILayout.EndScrollView();
    }

    // The heading shown above each group of changes in the preview.
    private static string Heading(Kind k) => k switch
    {
        Kind.NewDoor => "Copy door (new in target)",
        Kind.UpdateDoor => "Update existing door (keeps its dialogue, key and flags)",
        Kind.SwitchOff => "Switch off (as in source)",
        Kind.SwitchOn => "Switch on (as in source)",
        Kind.Add => "Add (only in source)",
        Kind.Remove => "Delete (gone from source)",
        _ => k.ToString(),
    };

    // ------------------------------------------------------------------ Preview

    // Makes sure both chosen scenes are open (opening them alongside the current one if needed).
    private bool LoadScenes(out Scene src, out Scene dst)
    {
        src = Load(AssetDatabase.GetAssetPath(sourceScene));
        dst = Load(AssetDatabase.GetAssetPath(targetScene));
        return src.IsValid() && dst.IsValid();
    }

    // Returns the scene if it's open, otherwise opens it additively.
    private static Scene Load(string path)
    {
        Scene s = SceneManager.GetSceneByPath(path);
        if (s.IsValid() && s.isLoaded) return s;
        return EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
    }

    // PREVIEW: compares every door in the source with the target and builds the list of changes (nothing is changed yet).
    private void Preview()
    {
        actions.Clear();
        if (!LoadScenes(out Scene src, out Scene dst)) { message = "Couldn't open both scenes."; return; }

        var srcDoors = All<SwingDoor>(src);
        var dstDoors = All<SwingDoor>(dst);
        var dstIndex = new ObjectIndex(dst);
        var srcIndex = new ObjectIndex(src);

        // 1) Doors
        var areas = new List<Bounds>();
        var matched = new HashSet<SwingDoor>();
        foreach (SwingDoor d in srcDoors)
        {
            Bounds area = DoorArea(d);
            areas.Add(area);
            GameObject same = dstIndex.Find(d.gameObject);
            SwingDoor other = null;
            if (same != null && same.TryGetComponent(out SwingDoor byId) && !matched.Contains(byId)) other = byId;
            if (other == null)
                other = dstDoors.Where(t => !matched.Contains(t))
                                .OrderBy(t => Vector3.Distance(DoorArea(t).center, area.center))
                                .FirstOrDefault(t => Vector3.Distance(DoorArea(t).center, area.center) < 2.5f);
            if (other != null)
            {
                matched.Add(other);
                areas.Add(DoorArea(other));
                actions.Add(new Action { kind = Kind.UpdateDoor, source = d.gameObject, target = other.gameObject, label = $"{d.name}  →  {other.name}" });
            }
            else actions.Add(new Action { kind = Kind.NewDoor, source = d.gameObject, label = d.name });
        }

        // 2) Plain models around the doors
        bool Near(Transform t) => areas.Any(a => a.Intersects(WorldBounds(t)));
        bool UnderDoor(Transform t, IEnumerable<SwingDoor> doors) => doors.Any(d => t.IsChildOf(d.transform));

        var seenTargets = new HashSet<GameObject>();
        foreach (Transform t in AllTransforms(src))
        {
            if (UnderDoor(t, srcDoors) || !Near(t)) continue;
            GameObject other = dstIndex.Find(t.gameObject);
            if (other != null)
            {
                seenTargets.Add(other);
                if (!VisualOnly(t) || other.activeSelf == t.gameObject.activeSelf) continue;
                actions.Add(new Action
                {
                    kind = t.gameObject.activeSelf ? Kind.SwitchOn : Kind.SwitchOff,
                    source = t.gameObject, target = other, label = PathOf(other.transform),
                });
            }
            else if (VisualOnly(t) && (t.parent == null || srcIndex.Find(t.parent.gameObject) != null && dstIndex.Find(t.parent.gameObject) != null))
            {
                // Only the top-most new object; its children come with it.
                Transform parentInDst = t.parent != null ? dstIndex.Find(t.parent.gameObject)?.transform : null;
                if (t.parent != null && parentInDst == null) continue;
                actions.Add(new Action { kind = Kind.Add, source = t.gameObject, targetParent = parentInDst, label = PathOf(t) });
            }
        }
        foreach (Transform t in AllTransforms(dst))
        {
            if (UnderDoor(t, dstDoors) || !Near(t) || seenTargets.Contains(t.gameObject)) continue;
            if (srcIndex.Find(t.gameObject) != null || !VisualOnly(t)) continue;
            if (t.parent != null && srcIndex.Find(t.parent.gameObject) == null) continue; // parent is also gone/new: delete the parent instead
            actions.Add(new Action { kind = Kind.Remove, target = t.gameObject, label = PathOf(t) });
        }

        actions.Sort((a, b) => a.kind.CompareTo(b.kind));
        message = actions.Count == 0 ? "Nothing to copy: the doors already match." :
            $"{actions.Count} change(s) found. Untick anything that should stay different in {targetScene.name}, then Apply Ticked.";
    }

    // ------------------------------------------------------------------ Apply

    // APPLY: performs every ticked change in the target scene as one undo step, then re-links double doors to their copies.
    private void Apply()
    {
        if (!LoadScenes(out Scene src, out Scene dst)) { message = "Couldn't open both scenes."; return; }
        Undo.SetCurrentGroupName("Copy Door Setups");
        int group = Undo.GetCurrentGroup();
        int done = 0;
        var doorMap = new Dictionary<SwingDoor, SwingDoor>(); // source door -> its door in the target, to re-link double doors

        foreach (Action a in actions.Where(x => x.apply))
        {
            switch (a.kind)
            {
                case Kind.NewDoor:
                {
                    GameObject copy = Instantiate(a.source);
                    copy.name = a.source.name;
                    SceneManager.MoveGameObjectToScene(copy, dst);
                    copy.transform.SetPositionAndRotation(a.source.transform.position, a.source.transform.rotation);
                    copy.transform.localScale = a.source.transform.lossyScale;
                    Undo.RegisterCreatedObjectUndo(copy, "Copy door");
                    ClearSceneReferences(copy, src);
                    doorMap[a.source.GetComponent<SwingDoor>()] = copy.GetComponent<SwingDoor>();
                    done++;
                    break;
                }
                case Kind.UpdateDoor:
                {
                    SwingDoor from = a.source.GetComponent<SwingDoor>(), to = a.target.GetComponent<SwingDoor>();
                    Transform fromLeaf = DoubleSidedDoorTools.LeafOf(from);
                    Transform oldLeaf = DoubleSidedDoorTools.LeafOf(to);
                    if (fromLeaf == null) continue;

                    var keep = new List<(Transform t, Vector3 p, Quaternion r)>();
                    foreach (Transform c in to.transform) if (c != oldLeaf) keep.Add((c, c.position, c.rotation));
                    if (oldLeaf != null) Undo.DestroyObjectImmediate(oldLeaf.gameObject);

                    Undo.RecordObject(to.transform, "Move hinge");
                    foreach (var c in keep) Undo.RecordObject(c.t, "Keep in place");
                    to.transform.SetPositionAndRotation(from.transform.position, from.transform.rotation);
                    foreach (var c in keep) c.t.SetPositionAndRotation(c.p, c.r);

                    GameObject leaf = Instantiate(fromLeaf.gameObject, to.transform);
                    leaf.name = fromLeaf.name;
                    leaf.transform.localPosition = fromLeaf.localPosition;
                    leaf.transform.localRotation = fromLeaf.localRotation;
                    leaf.transform.localScale = fromLeaf.localScale;
                    Undo.RegisterCreatedObjectUndo(leaf, "Copy door model");
                    ClearSceneReferences(leaf, src);

                    Undo.RecordObject(to, "Copy swing settings");
                    to.doorLeaf = leaf.transform;
                    to.openAngle = from.openAngle;
                    to.swingSpeed = from.swingSpeed;
                    to.blockerThickness = from.blockerThickness;
                    to.addAimCollider = from.addAimCollider;
                    doorMap[from] = to;
                    done++;
                    break;
                }
                case Kind.SwitchOff:
                case Kind.SwitchOn:
                    Undo.RecordObject(a.target, "Copy active state");
                    a.target.SetActive(a.kind == Kind.SwitchOn);
                    done++;
                    break;
                case Kind.Add:
                {
                    GameObject copy = Instantiate(a.source);
                    copy.name = a.source.name;
                    if (a.targetParent != null) copy.transform.SetParent(a.targetParent, false);
                    else SceneManager.MoveGameObjectToScene(copy, dst);
                    copy.transform.localPosition = a.source.transform.localPosition;
                    copy.transform.localRotation = a.source.transform.localRotation;
                    copy.transform.localScale = a.source.transform.localScale;
                    copy.transform.SetSiblingIndex(Mathf.Min(a.source.transform.GetSiblingIndex(), copy.transform.GetSiblingIndex()));
                    Undo.RegisterCreatedObjectUndo(copy, "Copy model");
                    done++;
                    break;
                }
                case Kind.Remove:
                    if (a.target == null) continue;
                    if (PrefabUtility.IsPartOfPrefabInstance(a.target) && !PrefabUtility.IsAddedGameObjectOverride(a.target))
                    {   // can't delete part of a prefab here: switch it off instead
                        Undo.RecordObject(a.target, "Switch off");
                        a.target.SetActive(false);
                    }
                    else Undo.DestroyObjectImmediate(a.target);
                    done++;
                    break;
            }
        }

        // Double doors: point each copied half at the other half's copy (links into the source scene were cleared).
        foreach (var pair in doorMap)
        {
            if (pair.Key == null || pair.Value == null || pair.Key.linkedDoors == null || pair.Key.linkedDoors.Length == 0) continue;
            Undo.RecordObject(pair.Value, "Link doors");
            pair.Value.linkedDoors = pair.Key.linkedDoors
                .Select(l => l != null && doorMap.TryGetValue(l, out SwingDoor m) ? m : null)
                .Where(m => m != null).ToArray();
        }

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(dst);
        actions.Clear();
        message = $"Applied {done} change(s) to {targetScene.name}. Check the doors there, then save that scene.";
    }

    // ------------------------------------------------------------------ Helpers

    // Where a door is: its swinging model plus a margin, so frames, old copies and leftovers around it are included.
    private static Bounds DoorArea(SwingDoor d)
    {
        Transform leaf = DoubleSidedDoorTools.LeafOf(d);
        Bounds b = new Bounds(d.transform.position, Vector3.one * 0.1f);
        if (leaf != null) foreach (MeshFilter f in leaf.GetComponentsInChildren<MeshFilter>(true)) b.Encapsulate(WorldBounds(f.transform));
        b.Expand(1.0f);
        return b;
    }

    // Helper: a mesh object's box in world space.
    private static Bounds WorldBounds(Transform t)
    {
        MeshFilter f = t.GetComponent<MeshFilter>();
        if (f == null || f.sharedMesh == null) return new Bounds(t.position, Vector3.zero);
        Bounds m = f.sharedMesh.bounds;
        Bounds b = new Bounds(t.TransformPoint(m.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
            b.Encapsulate(t.TransformPoint(m.center + Vector3.Scale(m.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
        return b;
    }

    // Plain models only (no scripts, colliders, lights...), so nothing with gameplay is ever touched.
    private static bool VisualOnly(Transform t) =>
        t.GetComponentsInChildren<Component>(true).All(c => c is Transform || c is MeshFilter || c is MeshRenderer || c is LODGroup);

    // Helpers: every component of a type / every transform in a scene, and an object's hierarchy path.
    private static List<T> All<T>(Scene s) where T : Component =>
        s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToList();

    private static IEnumerable<Transform> AllTransforms(Scene s) =>
        s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true));

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

    // Drops references a copied object kept to objects in the source scene (they can't cross scenes).
    private static void ClearSceneReferences(GameObject root, Scene source)
    {
        foreach (Component c in root.GetComponentsInChildren<Component>(true))
        {
            if (c == null) continue;
            var so = new SerializedObject(c);
            SerializedProperty it = so.GetIterator();
            bool changed = false;
            while (it.Next(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null) continue;
                Object o = it.objectReferenceValue;
                GameObject g = o as GameObject ?? (o as Component)?.gameObject;
                if (g != null && g.scene == source) { it.objectReferenceValue = null; changed = true; }
            }
            if (changed) so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    // Finds the same object in another scene: first by the object IDs the two scenes share (they started as copies),
    // then by hierarchy path (sibling order breaks ties between same-named objects).
    private class ObjectIndex
    {
        private readonly Dictionary<(ulong, ulong), GameObject> byId = new Dictionary<(ulong, ulong), GameObject>();
        private readonly Dictionary<string, GameObject> byPath = new Dictionary<string, GameObject>();

        // Builds the lookup tables for one scene: by shared object ID and by hierarchy path.
        public ObjectIndex(Scene s)
        {
            foreach (Transform t in AllTransforms(s))
            {
                GlobalObjectId id = GlobalObjectId.GetGlobalObjectIdSlow(t.gameObject);
                byId[(id.targetObjectId, id.targetPrefabId)] = t.gameObject;
                byPath[Key(t)] = t.gameObject;
            }
        }

        // Finds the object in this scene matching an object from the other scene (ID first, then path).
        public GameObject Find(GameObject other)
        {
            GlobalObjectId id = GlobalObjectId.GetGlobalObjectIdSlow(other);
            if (id.targetObjectId != 0 && byId.TryGetValue((id.targetObjectId, id.targetPrefabId), out GameObject g)) return g;
            return byPath.TryGetValue(Key(other.transform), out g) ? g : null;
        }

        // Hierarchy path used as a fallback key when IDs don't match.
        private static string Key(Transform t)
        {
            string self = t.name;
            int n = 0;
            if (t.parent != null)
                for (int i = 0; i < t.GetSiblingIndex(); i++) if (t.parent.GetChild(i).name == t.name) n++;
            self += "#" + n;
            return t.parent == null ? self : Key(t.parent) + "/" + self;
        }
    }
}
