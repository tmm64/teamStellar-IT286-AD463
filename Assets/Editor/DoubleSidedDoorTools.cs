/*
 * ====================================================================================================
 * DoubleSidedDoorTools.cs  (Editor tools: Tools > Doors > ...)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant), then edited, updated and iterated
 *    on with Claude Code over several rounds of testing and feedback.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Tools for turning door models into working, openable doors, and fixing doors that were only modelled from one side
 *  (see-through from behind, or with a handle on one side only).
 *
 * FEATURES
 *  - Make Swing Door From Selected Model(s): creates a hinge with SwingDoor + StoryInteractable on the panel's edge (away
 *    from the handle), copies the panel under it, fixes its back side and switches the original off. If an existing door hinge
 *    is also selected, it replaces that door's model and keeps its dialogue, key and flags.
 *  - Add Mirrored Back Side: a panel with the handle on one face gets a mirrored handle on the other face (saved in
 *    Assets/Models/Generated); a one-sided model gets a mirror-image back. Works mesh by mesh, so frames and panels each get the right fix.
 *  - Flip Hinge Side: moves the hinge to the other edge and reverses Open Angle.
 *  - Link As Double Door (Open Toward Scene Camera): links two doors so they open together, copies the locking from the first
 *    one clicked, and makes both swing toward the side the Scene view camera is on.
 *  - Turns on the model's Read/Write import setting when it needs to read the mesh. Everything else is undoable.
 *
 * HOW TO ADD ONTO IT
 *  - Add a new door tool as another [MenuItem("Tools/Doors/...")] method in its own ==== section, with a matching validate
 *    method (the Can... methods) so it's greyed out when it can't run.
 *  - Analyze(mesh) is the shared mesh analysis (front/back faces, thickness axis, handle position) used by these tools and by
 *    DoorFitToWall; improve detection there.
 *  - MakeSwingDoor() is internal so other editor tools (e.g. SwingDoorSetup) can call it.
 * ====================================================================================================
 */

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/**
 * Tools for door models that only look right from one side.
 *
 * Tools → Doors → Make Swing Door From Selected Model(s)
 *   Select the door PANEL that should swing (for HotelDoors: "polySurface122", not the frame "pCube55").
 *   - To replace the model on an existing door (e.g. Room 145), also Ctrl/Cmd-click that door's hinge ("Door Hinge").
 *     The hinge keeps its StoryInteractable (locked lines, key) and SwingDoor settings; only the old swinging model is
 *     replaced and the hinge moves to the new panel's edge.
 *   - Otherwise a new "Door Hinge (...)" with a SwingDoor + StoryInteractable is created.
 *   The panel is copied under the hinge (the original can stay inside its room prefab) and switched off, along with any
 *   other selected models (e.g. a turned-around copy behind it). The back side is fixed automatically:
 *     - a panel modelled on both faces but with the handle on only one face gets a mirrored handle on the other face;
 *     - a panel modelled on one face only gets a full mirror-image back.
 *
 * Tools → Doors → Add Mirrored Back Side
 *   Same back-side fix for any selected model (e.g. the one-sided frame "pCube55"), or for every piece of a SwingDoor
 *   when its hinge is selected.
 *
 * Tools → Doors → Flip Hinge Side
 *   Moves a SwingDoor's hinge to the other vertical edge (and reverses Open Angle so it swings into the same room).
 *
 * The model file's Read/Write import setting is switched on when needed (to read the handle's shape). Generated handle
 * meshes are saved in Assets/Models/Generated. Everything else is undoable (Ctrl/Cmd+Z).
 */
public static class DoubleSidedDoorTools
{
    private const string BackSuffix = " (Back)";
    internal const string HandleName = "Back Handle";
    internal const string GeneratedFolder = "Assets/Models/Generated";

    // ================================================================== Make Swing Door

    // MAKE SWING DOOR: works out which selected model is the panel, finds or creates the hinge, puts the hinge on the edge away
    // from the handle, copies the panel under it as the swinging part, fixes the back side, and switches the originals off.
    [MenuItem("Tools/Doors/Make Swing Door From Selected Model(s)")]
    internal static void MakeSwingDoor()
    {
        GameObject[] selected = Selection.gameObjects.Where(InScene).ToArray();
        SwingDoor existing = selected.Select(g => g.GetComponent<SwingDoor>()).FirstOrDefault(d => d != null);
        GameObject front = Selection.activeGameObject;
        if (front == null || front.GetComponent<SwingDoor>() != null)
            front = selected.FirstOrDefault(g => g.GetComponent<SwingDoor>() == null);

        // If the selection holds a whole door model (frame + panel), swing only the panel: the part modelled on both
        // faces. One-sided parts (e.g. HotelDoors' frame "pCube55") stay where they are.
        if (front != null)
        {
            MeshFilter[] all = front.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).ToArray();
            if (all.Length > 1)
            {
                foreach (MeshFilter f in all) EnsureReadable(f.sharedMesh);
                MeshFilter[] panels = all.Where(f => { PanelInfo i = Analyze(f.sharedMesh); return i.valid && !i.oneSided; }).ToArray();
                if (panels.Length == 1) front = panels[0].gameObject;
            }
        }

        if (front == null || !TryLocalBounds(front.transform, front.transform, out Bounds b))
        {
            EditorUtility.DisplayDialog("Make Swing Door",
                "Select the door panel that should swing (for HotelDoors: \"polySurface122\").\n\n" +
                "To replace the model on an existing door (e.g. Room 145), also Ctrl/Cmd-click its \"Door Hinge\".", "OK");
            return;
        }
        if (existing != null && front.transform.IsChildOf(existing.transform))
        {
            EditorUtility.DisplayDialog("Make Swing Door", "Select the NEW door panel (outside the hinge) together with the hinge.", "OK");
            return;
        }
        if (existing == null && front.GetComponentInParent<SwingDoor>() != null)
        {
            EditorUtility.DisplayDialog("Make Swing Door", "This model already swings with a door. Use \"Add Mirrored Back Side\" instead.", "OK");
            return;
        }

        MeshFilter[] filters = front.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).ToArray();
        if (filters.Length > 1 && !EditorUtility.DisplayDialog("Make Swing Door",
                $"\"{front.name}\" contains {filters.Length} separate meshes ({string.Join(", ", filters.Select(f => f.name))}).\n\n" +
                "Usually only the door panel should swing, not the frame (for HotelDoors select \"polySurface122\").\n\nMake all of them swing anyway?",
                "Make them swing", "Cancel"))
            return;

        // Read the panel's shape (for the hinge side and the back handle).
        foreach (MeshFilter f in filters) EnsureReadable(f.sharedMesh);
        var infos = filters.Select(f => Analyze(f.sharedMesh)).ToList();

        Transform t = front.transform;
        Vector3 worldSize = Vector3.Scale(b.size, Abs(t.lossyScale));
        int w = worldSize.x >= worldSize.z ? 0 : 2; // width axis
        int k = 2 - w;                               // thickness axis
        int side = HingeSide(t, b, w, filters, infos, out bool guessed);

        Vector3 local = b.center;
        local[w] = b.center[w] + side * b.extents[w];
        local.y = b.min.y;
        Vector3 normal = t.TransformDirection(k == 0 ? Vector3.right : Vector3.forward);
        normal.y = 0f;
        if (normal.sqrMagnitude < 1e-6f) normal = Vector3.forward;
        Vector3 hingePos = t.TransformPoint(local);
        Quaternion hingeRot = Quaternion.LookRotation(normal.normalized, Vector3.up);

        Undo.SetCurrentGroupName("Make Swing Door");
        int group = Undo.GetCurrentGroup();

        GameObject hinge;
        SwingDoor door;
        if (existing != null)
        {
            // Replace the old swinging model, keep everything else on the hinge.
            hinge = existing.gameObject;
            door = existing;
            Transform oldLeaf = door.doorLeaf != null ? door.doorLeaf : hinge.transform.childCount > 0 ? hinge.transform.GetChild(0) : null;
            var keep = new List<(Transform tr, Vector3 p, Quaternion r)>();
            foreach (Transform c in hinge.transform) if (c != oldLeaf) keep.Add((c, c.position, c.rotation));

            if (oldLeaf != null) Undo.DestroyObjectImmediate(oldLeaf.gameObject);
            Undo.RecordObject(hinge.transform, "Move hinge");
            foreach (var c in keep) Undo.RecordObject(c.tr, "Keep in place");
            hinge.transform.SetPositionAndRotation(hingePos, hingeRot);
            foreach (var c in keep) c.tr.SetPositionAndRotation(c.p, c.r);
        }
        else
        {
            hinge = new GameObject($"Door Hinge ({front.name})");
            Undo.RegisterCreatedObjectUndo(hinge, "Create hinge");
            if (hinge.scene != front.scene) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(hinge, front.scene);
            hinge.transform.SetPositionAndRotation(hingePos, hingeRot);
            door = Undo.AddComponent<SwingDoor>(hinge);

            StoryInteractable story = hinge.GetComponent<StoryInteractable>();
            if (story == null) story = Undo.AddComponent<StoryInteractable>(hinge);
            var so = new SerializedObject(story);
            SetIfBlank(so, "eventId", "door-" + front.name.Trim().ToLowerInvariant().Replace(' ', '-'));
            SetIfBlank(so, "prompt", "Open Door");
            SerializedProperty lines = so.FindProperty("dialogueLines");
            if (lines != null) { lines.arraySize = 1; lines.GetArrayElementAtIndex(0).stringValue = "It won't budge."; }
            // Not once-only: a once-only event with no requirements would play its line on the first press instead of
            // the door opening. The line only shows while the door is locked (SwingDoor's Unlocked Flags not set).
            SerializedProperty once = so.FindProperty("onceOnly");
            if (once != null) once.boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        var leaf = new GameObject("Door Leaf");
        Undo.RegisterCreatedObjectUndo(leaf, "Create leaf");
        leaf.transform.SetParent(hinge.transform, false);

        GameObject copy = CloneInPlace(t, leaf.transform, front.name);
        string backResult = FixBackSide(leaf.transform, new List<Transform> { copy.transform });

        // Switch off the original panel and any other selected copies, but never a selected parent of the panel
        // (that would hide the frame too).
        // For another selected copy that has its own frame (e.g. the turned-around ReceptionCoat_Door behind it), only its
        // panel is switched off: its frame faces the other way and gives the doorway a frame on that side.
        var switchOff = new List<GameObject>();
        foreach (GameObject original in selected.Append(front).Distinct())
        {
            if (original.GetComponent<SwingDoor>() != null) continue;
            if (original != front && front.transform.IsChildOf(original.transform)) continue;
            MeshFilter[] parts = original.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).ToArray();
            if (original != front && parts.Length > 1)
            {
                foreach (MeshFilter f in parts) EnsureReadable(f.sharedMesh);
                MeshFilter[] panels = parts.Where(f => { PanelInfo i = Analyze(f.sharedMesh); return i.valid && !i.oneSided; }).ToArray();
                if (panels.Length > 0) { switchOff.AddRange(panels.Select(p => p.gameObject)); continue; }
            }
            switchOff.Add(original);
        }
        foreach (GameObject g in switchOff.Distinct())
        {
            Undo.RecordObject(g, "Switch off original door model");
            g.SetActive(false);
        }

        Undo.RecordObject(door, "Set door leaf");
        door.doorLeaf = leaf.transform;

        Undo.CollapseUndoOperations(group);
        Selection.activeGameObject = hinge;
        EditorGUIUtility.PingObject(hinge);
        EditorSceneManager.MarkSceneDirty(hinge.scene);

        Debug.Log($"{(existing != null ? "Replaced the model on" : "Made swing door")} \"{hinge.name}\". {backResult} The original model(s) were switched off. " +
                  (guessed ? "The hinge side was a guess (no handle found): " : "The hinge was put on the edge away from the handle. ") +
                  "With the hinge selected, the green box in the Scene view shows the door when open. Wrong edge: Tools → Doors → Flip Hinge Side. " +
                  "Swings into the wrong room: make Open Angle negative.", hinge);
    }

    // Greys out the menu item unless a scene object is selected (same for the other Can... methods).
    [MenuItem("Tools/Doors/Make Swing Door From Selected Model(s)", true)]
    private static bool CanMakeSwingDoor() => Selection.gameObjects.Any(InScene);

    // ================================================================== Add Mirrored Back Side

    // ADD MIRRORED BACK SIDE: runs FixBackSide() on the selected models, or on every piece of a selected door.
    [MenuItem("Tools/Doors/Add Mirrored Back Side")]
    private static void AddBackSide()
    {
        // Selecting a SwingDoor hinge (or its swinging part, or a piece inside it) fixes every piece of that door.
        var groups = new Dictionary<Transform, List<Transform>>();
        foreach (GameObject g in Selection.gameObjects.Where(InScene))
        {
            SwingDoor door = g.GetComponent<SwingDoor>();
            Transform leaf = door != null ? LeafOf(door)
                : IsLeaf(g.transform) ? g.transform
                : g.transform.parent != null && IsLeaf(g.transform.parent) ? g.transform.parent : null;
            if (leaf != null)
            {
                foreach (Transform c in leaf)
                    if (!c.name.EndsWith(BackSuffix)) AddTo(groups, leaf, c);
            }
            else if (g.transform.parent != null) AddTo(groups, g.transform.parent, g.transform);
            else
            {
                EditorUtility.DisplayDialog("Add Mirrored Back Side", $"\"{g.name}\" has no parent. Put it under an empty object first.", "OK");
                return;
            }
        }

        Undo.SetCurrentGroupName("Add Mirrored Back Side");
        int undoGroup = Undo.GetCurrentGroup();
        var results = new List<string>();
        foreach (var pair in groups)
        {
            bool already = pair.Value.Any(tr => pair.Key.Find(tr.name + BackSuffix) != null || tr.Find(HandleName) != null);
            if (already && !EditorUtility.DisplayDialog("Add Mirrored Back Side",
                    $"\"{pair.Key.name}\" already has a back side. Delete the old \"(Back)\" / \"{HandleName}\" objects first, or add another anyway?",
                    "Add anyway", "Skip"))
                continue;
            foreach (Transform tr in pair.Value)
                foreach (MeshFilter f in tr.GetComponentsInChildren<MeshFilter>(true))
                    EnsureReadable(f.sharedMesh);
            results.Add(FixBackSide(pair.Key, pair.Value));
        }
        Undo.CollapseUndoOperations(undoGroup);

        if (results.Count == 0)
        {
            EditorUtility.DisplayDialog("Add Mirrored Back Side", "Select a door model (or a door's hinge) in the scene.", "OK");
            return;
        }
        Debug.Log("Add Mirrored Back Side: " + string.Join(" ", results));
    }

    [MenuItem("Tools/Doors/Add Mirrored Back Side", true)]
    private static bool CanAddBackSide() => Selection.gameObjects.Any(InScene);

    // ================================================================== Link As Double Door

    // Select both halves (their hinges or anything under them). Links them so they open and close together, copies the
    // locking (Unlocked Flags) from the one you clicked first to the other, and makes both swing toward the side the
    // Scene view camera is on, so look at the doors from the side they should open toward (e.g. the lobby) first.
    [MenuItem("Tools/Doors/Link As Double Door (Open Toward Scene Camera)")]
    private static void LinkDoubleDoor()
    {
        List<SwingDoor> doors = Selection.gameObjects.Select(g => g.GetComponentInParent<SwingDoor>()).Where(d => d != null).Distinct().ToList();
        SceneView view = SceneView.lastActiveSceneView;
        if (doors.Count != 2 || view == null || view.camera == null)
        {
            EditorUtility.DisplayDialog("Link As Double Door",
                "Select the two halves (their \"Door Hinge\" objects), and look at them in the Scene view from the side they should open toward (e.g. from the lobby).", "OK");
            return;
        }
        SwingDoor first = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<SwingDoor>() : null;
        if (first == null || !doors.Contains(first)) first = doors[0];
        SwingDoor second = doors.First(d => d != first);
        Vector3 cam = view.camera.transform.position;

        Undo.SetCurrentGroupName("Link As Double Door");
        int group = Undo.GetCurrentGroup();
        Undo.RecordObjects(new Object[] { first, second }, "Link doors");
        first.linkedDoors = new[] { second };
        second.linkedDoors = new[] { first };
        second.unlockedFlags = first.unlockedFlags != null ? (string[])first.unlockedFlags.Clone() : null;
        second.openWhenUnlocked = first.openWhenUnlocked;

        var report = new List<string>();
        foreach (SwingDoor d in doors)
        {
            Transform leaf = LeafOf(d);
            if (leaf == null || !TryLocalBounds(d.transform, leaf, out Bounds b)) { report.Add($"{d.name}: no door model found"); continue; }
            Transform h = d.transform;
            float angle = Mathf.Abs(d.openAngle) > 1f ? Mathf.Abs(d.openAngle) : 90f;
            Vector3 rel = h.TransformPoint(b.center) - h.position;
            Vector3 moved = Quaternion.AngleAxis(angle, h.up) * rel;
            bool towardCamera = Vector3.Dot(moved - rel, cam - h.position) >= 0f;
            d.openAngle = towardCamera ? angle : -angle;
            report.Add($"{d.name}: Open Angle {d.openAngle:0}");
        }
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(first.gameObject.scene);
        Debug.Log($"Linked \"{first.name}\" and \"{second.name}\" as a double door, opening toward the Scene camera's side ({string.Join(", ", report)}). " +
                  $"Unlocked Flags copied from \"{first.name}\": {(first.unlockedFlags == null || first.unlockedFlags.Length == 0 ? "none (always open-able)" : string.Join(", ", first.unlockedFlags))}. " +
                  "Select a hinge to see the green open position.", first);
    }

    [MenuItem("Tools/Doors/Link As Double Door (Open Toward Scene Camera)", true)]
    private static bool CanLinkDoubleDoor() => Selection.gameObjects.Select(g => g.GetComponentInParent<SwingDoor>()).Where(d => d != null).Distinct().Count() == 2;

    // ================================================================== Flip Hinge Side

    // FLIP HINGE SIDE: moves the hinge across the panel's width to the other edge, keeping the panel where it is,
    // and negates Open Angle so the door still opens into the same room.
    [MenuItem("Tools/Doors/Flip Hinge Side")]
    private static void FlipHinge()
    {
        SwingDoor door = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<SwingDoor>() : null;
        Transform leaf = door != null ? LeafOf(door) : null;
        if (leaf == null || !TryLocalBounds(door.transform, leaf, out Bounds b))
        {
            EditorUtility.DisplayDialog("Flip Hinge Side", "Select a door's hinge (the object with the SwingDoor script).", "OK");
            return;
        }

        Transform hinge = door.transform;
        int w = b.size.x >= b.size.z ? 0 : 2;
        Vector3 edge = Vector3.zero;
        edge[w] = Mathf.Abs(b.min[w]) > Mathf.Abs(b.max[w]) ? b.min[w] : b.max[w]; // the edge away from the current hinge
        Vector3 newPos = hinge.TransformPoint(edge);

        var children = new List<(Transform t, Vector3 p, Quaternion r)>();
        foreach (Transform c in hinge) children.Add((c, c.position, c.rotation));

        Undo.SetCurrentGroupName("Flip Hinge Side");
        int group = Undo.GetCurrentGroup();
        Undo.RecordObject(hinge, "Move hinge");
        foreach (var c in children) Undo.RecordObject(c.t, "Keep door in place");
        Undo.RecordObject(door, "Reverse open angle");

        hinge.position = newPos;
        foreach (var c in children) c.t.SetPositionAndRotation(c.p, c.r);
        door.openAngle = -door.openAngle;

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(hinge.gameObject.scene);
    }

    [MenuItem("Tools/Doors/Flip Hinge Side", true)]
    private static bool CanFlipHinge() => Selection.activeGameObject != null && Selection.activeGameObject.GetComponentInParent<SwingDoor>() != null;

    // ================================================================== Back side

    // Pieces modelled on both faces but with the handle on one face get a mirrored handle; pieces modelled on one face
    // only are mirrored together (as one door) through the middle of their combined thickness.
    // Works mesh by mesh, so a frame and a panel in the same model each get the right fix.
    private static string FixBackSide(Transform parent, List<Transform> pieces)
    {
        var toMirror = new Dictionary<Transform, List<Transform>>();
        int handles = 0, fine = 0;
        foreach (Transform piece in pieces)
            foreach (MeshFilter f in piece.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null || f.name == HandleName) continue;
                PanelInfo info = Analyze(f.sharedMesh);
                if (info.oneSided || !info.valid)
                {
                    // One-sided meshes under the same parent are mirrored together, across their combined thickness.
                    AddTo(toMirror, f.transform.parent != null ? f.transform.parent : parent, f.transform);
                }
                else if (info.handleSide != 0 && AddBackHandle(f, info)) handles++;
                else fine++;
            }
        var mirrored = new List<GameObject>();
        foreach (var pair in toMirror) mirrored.AddRange(MirrorGroup(pair.Key, pair.Value));

        var parts = new List<string>();
        if (handles > 0) parts.Add($"Added a mirrored handle to the other face of {handles} panel(s).");
        if (mirrored.Count > 0) parts.Add($"Added a mirror-image back to {mirrored.Count} one-sided piece(s).");
        if (fine > 0) parts.Add($"{fine} piece(s) already look right from both sides.");
        return parts.Count > 0 ? string.Join(" ", parts) : "Nothing to fix on the back.";
    }

    // What Analyze() found out about a mesh (all positions are in the mesh's own space).
    internal class PanelInfo
    {
        public bool valid;       // a clear front and back face were found
        public bool oneSided;    // faces only point one way (see-through from behind)
        public int k;            // thickness axis in mesh space
        public float back, front; // positions of the back (-k) and front (+k) faces along k
        public int handleSide;   // -1: something sticks out past the back face only, +1: past the front only, 0: neither/both
        public Vector3 handleCenter; // mesh space
        public float eps;        // how far past a face counts as sticking out (deeper than the panel's trim)
        public Bounds footprint; // mesh space; where the handle sits on the face (unbounded along k)
        public bool hasProtrusion;       // something sticks out of a face (on one or both sides)
        public Vector3 protrusionCenter; // mesh space; used to put the hinge on the other edge
    }

    // MESH ANALYSIS: groups the triangles by which way they face to find the panel's thickness axis and its front and back faces,
    // then finds anything sticking out past a face (the handle) and which face it's on.
    internal static PanelInfo Analyze(Mesh mesh)
    {
        var info = new PanelInfo();
        if (mesh == null || !mesh.isReadable) return info;
        Vector3[] v = mesh.vertices;
        Bounds bb = mesh.bounds;
        int k = bb.size.x <= bb.size.y ? (bb.size.x <= bb.size.z ? 0 : 2) : (bb.size.y <= bb.size.z ? 1 : 2);
        info.k = k;
        float bucket = Mathf.Max(bb.size[k] / 60f, 1e-5f);

        // Area of large flat faces facing along ±k, grouped by where they sit along k.
        var area = new Dictionary<int, float>();
        float plus = 0f, minus = 0f;
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            int[] tri = mesh.GetTriangles(s);
            for (int i = 0; i + 2 < tri.Length; i += 3)
            {
                Vector3 a = v[tri[i]], b = v[tri[i + 1]], c = v[tri[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                float len = n.magnitude;
                if (len <= 1e-12f || Mathf.Abs(n[k]) / len < 0.9f) continue;
                float A = len * 0.5f;
                if (n[k] > 0) plus += A; else minus += A;
                int key = Mathf.RoundToInt(((a[k] + b[k] + c[k]) / 3f) / bucket);
                area.TryGetValue(key, out float cur);
                area[key] = cur + A;
            }
        }
        float total = plus + minus;
        if (total <= 0f) return info;
        if (plus < total * 0.05f || minus < total * 0.05f) { info.oneSided = true; info.valid = true; return info; }

        // The two biggest flat layers at different depths are the door's two faces.
        var layers = area.OrderByDescending(p => p.Value).ToList();
        int first = layers[0].Key;
        var second = layers.Skip(1).FirstOrDefault(p => Mathf.Abs(p.Key - first) > 3);
        if (second.Value <= 0f) return info;
        info.back = Mathf.Min(first, second.Key) * bucket;
        info.front = Mathf.Max(first, second.Key) * bucket;
        info.valid = true;

        float eps = Mathf.Max((info.front - info.back) * 0.15f, bucket); // ignores shallow trim/moulding on the faces
        info.eps = eps;
        var behind = v.Where(p => p[k] < info.back - eps).ToList();
        var ahead = v.Where(p => p[k] > info.front + eps).ToList();
        // Handles on both faces: nothing to add on the back, but they still show which edge the handle side is.
        if (behind.Count > 0 && ahead.Count > 0) { info.protrusionCenter = Average(behind.Concat(ahead).ToList()); info.hasProtrusion = true; }
        List<Vector3> deep = behind.Count > 0 && ahead.Count == 0 ? behind : ahead.Count > 0 && behind.Count == 0 ? ahead : null;
        if (deep == null) return info;
        info.protrusionCenter = Average(deep);
        info.hasProtrusion = true;
        info.handleSide = deep == behind ? -1 : 1;
        info.handleCenter = Average(deep);
        // The handle's footprint on the door face (grown a little to take in its base plate).
        info.footprint = new Bounds(deep[0], Vector3.zero);
        foreach (Vector3 p in deep) info.footprint.Encapsulate(p);
        Vector3 grow = Vector3.one * (info.front - info.back) * 0.8f;
        grow[k] = 0f; // depth is not checked against the footprint
        info.footprint.size += grow;
        return info;
    }

    // Copies the triangles that stick out past one face (the handle), mirrors them to the other face, saves them as a
    // mesh asset and shows them on a "Back Handle" child that lines up exactly with the panel.
    internal static bool AddBackHandle(MeshFilter filter, PanelInfo info)
    {
        Mesh src = filter.sharedMesh;
        int k = info.k;
        float eps = Mathf.Max((info.front - info.back) * 0.02f, 1e-5f);
        float sum = info.back + info.front;

        Vector3[] v = src.vertices;
        Vector3[] n = src.normals;
        Vector4[] tg = src.tangents;
        var uv0 = new List<Vector2>(); src.GetUVs(0, uv0);
        var uv1 = new List<Vector2>(); src.GetUVs(1, uv1);
        Color[] col = src.colors;

        bool OnHandleSide(Vector3 p) => (info.handleSide < 0 ? p[k] <= info.back + eps : p[k] >= info.front - eps) && Inside(p);
        bool Inside(Vector3 p) { Vector3 q = p; q[k] = info.footprint.center[k]; return info.footprint.Contains(q); }
        float Off(Vector3 p) => info.handleSide < 0 ? info.back - p[k] : p[k] - info.front; // how far it sticks out
        // A triangle (near the handle) belongs to it if any corner sits clearly off the face: the lever, its base plate and
        // the plate's edges. Shallow trim on the face stays closer than that and is left alone.
        bool PartOfHandle(Vector3 a, Vector3 b, Vector3 c) =>
            Off(a) > info.eps * 0.5f || Off(b) > info.eps * 0.5f || Off(c) > info.eps * 0.5f;

        var map = new Dictionary<int, int>();
        var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nt = new List<Vector4>();
        var nu0 = new List<Vector2>(); var nu1 = new List<Vector2>(); var nc = new List<Color>();
        var subTris = new List<List<int>>();
        var subMats = new List<Material>();
        Material[] mats = filter.GetComponent<MeshRenderer>() != null ? filter.GetComponent<MeshRenderer>().sharedMaterials : new Material[0];

        int Add(int i)
        {
            if (map.TryGetValue(i, out int j)) return j;
            j = nv.Count; map[i] = j;
            Vector3 p = v[i]; p[k] = sum - p[k]; nv.Add(p);
            if (n.Length == v.Length) { Vector3 q = n[i]; q[k] = -q[k]; nn.Add(q); }
            if (tg.Length == v.Length) { Vector4 q = tg[i]; q[k] = -q[k]; q.w = -q.w; nt.Add(q); }
            if (uv0.Count == v.Length) nu0.Add(uv0[i]);
            if (uv1.Count == v.Length) nu1.Add(uv1[i]);
            if (col.Length == v.Length) nc.Add(col[i]);
            return j;
        }

        for (int s = 0; s < src.subMeshCount; s++)
        {
            int[] tri = src.GetTriangles(s);
            var outTris = new List<int>();
            for (int i = 0; i + 2 < tri.Length; i += 3)
            {
                Vector3 a = v[tri[i]], b = v[tri[i + 1]], c = v[tri[i + 2]];
                if (!OnHandleSide(a) || !OnHandleSide(b) || !OnHandleSide(c)) continue;
                if (!PartOfHandle(a, b, c)) continue; // the flat face itself, or trim
                // Mirroring flips the winding, so swap two corners to keep the faces pointing outwards.
                outTris.Add(Add(tri[i])); outTris.Add(Add(tri[i + 2])); outTris.Add(Add(tri[i + 1]));
            }
            if (outTris.Count == 0) continue;
            subTris.Add(outTris);
            subMats.Add(s < mats.Length ? mats[s] : mats.LastOrDefault());
        }
        if (nv.Count == 0) return false;

        var mesh = new Mesh { name = src.name + " " + HandleName };
        if (nv.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(nv);
        if (nn.Count == nv.Count) mesh.SetNormals(nn); else mesh.RecalculateNormals();
        if (nt.Count == nv.Count) mesh.SetTangents(nt);
        if (nu0.Count == nv.Count) mesh.SetUVs(0, nu0);
        if (nu1.Count == nv.Count) mesh.SetUVs(1, nu1);
        if (nc.Count == nv.Count) mesh.SetColors(nc);
        mesh.subMeshCount = subTris.Count;
        for (int s = 0; s < subTris.Count; s++) mesh.SetTriangles(subTris[s], s);
        mesh.RecalculateBounds();

        if (!AssetDatabase.IsValidFolder(GeneratedFolder))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Models")) AssetDatabase.CreateFolder("Assets", "Models");
            AssetDatabase.CreateFolder("Assets/Models", "Generated");
        }
        string path = AssetDatabase.GenerateUniqueAssetPath($"{GeneratedFolder}/{Safe(src.name)} {HandleName}.asset");
        AssetDatabase.CreateAsset(mesh, path);
        AssetDatabase.SaveAssets();

        var go = new GameObject(HandleName);
        Undo.RegisterCreatedObjectUndo(go, "Create back handle");
        go.layer = filter.gameObject.layer;
        go.transform.SetParent(filter.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = subMats.ToArray();
        MeshRenderer srcR = filter.GetComponent<MeshRenderer>();
        if (srcR != null)
        {
            r.shadowCastingMode = srcR.shadowCastingMode;
            r.receiveShadows = srcR.receiveShadows;
        }
        return true;
    }

    // Mirror-image copies of one-sided `pieces` (children of `parent`), reflected together through the middle of their
    // combined thickness, so the copies' faces point the other way and a handle keeps its edge.
    // Colliders/scripts are removed from the copies: the originals' colliders already cover the same space.
    private static List<GameObject> MirrorGroup(Transform parent, List<Transform> pieces)
    {
        var created = new List<GameObject>();
        Bounds b = default;
        bool any = false;
        foreach (Transform p in pieces)
        {
            if (!TryLocalBounds(parent, p, out Bounds pb)) continue;
            if (!any) { b = pb; any = true; } else b.Encapsulate(pb);
        }
        if (!any) return created;

        Vector3 worldSize = Vector3.Scale(b.size, Abs(parent.lossyScale));
        int k = worldSize.x <= worldSize.z ? (worldSize.x <= worldSize.y ? 0 : 1) : (worldSize.z <= worldSize.y ? 2 : 1); // thinnest axis
        float c = b.center[k];

        foreach (Transform front in pieces)
        {
            GameObject back = Object.Instantiate(front.gameObject, parent);
            Undo.RegisterCreatedObjectUndo(back, "Create mirrored back side");
            back.name = front.name + BackSuffix;
            back.transform.SetSiblingIndex(front.GetSiblingIndex() + 1);

            // Reflect across the parent's axis k at c: position mirrored; rotation conjugated by the reflection
            // (keep the k component, negate the other two); the reflection itself goes into the scale's k component.
            Vector3 pos = front.localPosition;
            pos[k] = 2f * c - pos[k];
            Quaternion q = front.localRotation;
            back.transform.localPosition = pos;
            back.transform.localRotation = new Quaternion(k == 0 ? q.x : -q.x, k == 1 ? q.y : -q.y, k == 2 ? q.z : -q.z, q.w);
            Vector3 scale = front.localScale;
            scale[k] = -scale[k];
            back.transform.localScale = scale;

            foreach (Collider col in back.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
            foreach (MonoBehaviour m in back.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(m);
            created.Add(back);
        }
        return created;
    }

    // ================================================================== Helpers

    // The hinge goes on the edge away from the handle. Returns -1/+1 along the width axis of `model`.
    private static int HingeSide(Transform model, Bounds b, int w, MeshFilter[] filters, List<PanelInfo> infos, out bool guessed)
    {
        for (int i = 0; i < filters.Length; i++)
        {
            if (!infos[i].hasProtrusion) continue;
            Vector3 handle = model.InverseTransformPoint(filters[i].transform.TransformPoint(infos[i].protrusionCenter));
            float offCenter = (handle[w] - b.center[w]) / Mathf.Max(1e-5f, b.extents[w]);
            if (Mathf.Abs(offCenter) < 0.2f) continue;
            guessed = false;
            return offCenter > 0 ? -1 : 1;
        }
        guessed = true;
        return -1;
    }

    // Turns on Read/Write in the model's import settings so the mesh's vertices can be read.
    internal static void EnsureReadable(Mesh mesh)
    {
        if (mesh == null || mesh.isReadable) return;
        if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(mesh)) is ModelImporter importer && !importer.isReadable)
        {
            importer.isReadable = true;
            importer.SaveAndReimport();
        }
    }

    // The part of a SwingDoor that swings (doorLeaf, or the hinge's first child).
    internal static Transform LeafOf(SwingDoor door) =>
        door.doorLeaf != null ? door.doorLeaf : door.transform.childCount > 0 ? door.transform.GetChild(0) : null;

    // Small helpers: whether a transform is a door's swinging part, grouping pieces by parent, whether an object is in a scene,
    // and copying an object in place.
    private static bool IsLeaf(Transform t)
    {
        SwingDoor door = t.parent != null ? t.parent.GetComponent<SwingDoor>() : null;
        return door != null && LeafOf(door) == t;
    }

    private static void AddTo(Dictionary<Transform, List<Transform>> groups, Transform parent, Transform t)
    {
        if (!groups.TryGetValue(parent, out var list)) groups[parent] = list = new List<Transform>();
        if (!list.Contains(t)) list.Add(t);
    }

    private static bool InScene(GameObject g) => g != null && !EditorUtility.IsPersistent(g) && g.scene.IsValid();

    private static GameObject CloneInPlace(Transform source, Transform parent, string name)
    {
        GameObject copy = Object.Instantiate(source.gameObject, parent);
        Undo.RegisterCreatedObjectUndo(copy, "Copy door model");
        copy.name = name;
        copy.SetActive(true);
        copy.transform.SetPositionAndRotation(source.position, source.rotation);
        Vector3 ps = parent.lossyScale, s = source.lossyScale;
        copy.transform.localScale = new Vector3(s.x / NonZero(ps.x), s.y / NonZero(ps.y), s.z / NonZero(ps.z));
        foreach (MonoBehaviour m in copy.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(m);
        return copy;
    }

    // Mesh bounds of everything under `root`, in the local space of `space`.
    internal static bool TryLocalBounds(Transform space, Transform root, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh mesh = f.sharedMesh;
            if (mesh == null) continue;
            Bounds m = mesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = m.center + Vector3.Scale(m.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = space.InverseTransformPoint(f.transform.TransformPoint(corner));
                if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                else bounds.Encapsulate(p);
            }
        }
        return any;
    }

    // Sets a string field only if it's empty, so existing settings are never overwritten.
    private static void SetIfBlank(SerializedObject so, string field, string value)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p != null && string.IsNullOrWhiteSpace(p.stringValue)) p.stringValue = value;
    }

    // Math helpers: average of points, a file-safe name, avoiding divide-by-zero, and absolute value of a vector.
    private static Vector3 Average(List<Vector3> pts)
    {
        Vector3 s = Vector3.zero;
        foreach (Vector3 p in pts) s += p;
        return s / Mathf.Max(1, pts.Count);
    }

    internal static string Safe(string s) => string.Concat(s.Select(ch => System.IO.Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
    private static float NonZero(float v) => Mathf.Abs(v) < 1e-6f ? 1f : v;
    private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
}
