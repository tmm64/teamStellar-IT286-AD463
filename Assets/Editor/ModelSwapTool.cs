/*
 * ====================================================================================================
 * ModelSwapTool.cs  (Editor tool: Tools > Models > Preview Updated Model Swap / Swap To Updated Models)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Replaces the outdated prop models with the updated ones in testingColliders and testingCollidersPastUpdated, without
 *  losing anything set up on them:
 *    PF_RoomClockBroken / PF_RoomClockWorking / RoomClock  -> PF_Clock
 *    PF_Gramaphone / Gramaphone_ClockNoir                  -> PF_UpdatedGramaphone
 *    OUTDATED SUITCASE / Suitecase                         -> PF_Suitecase
 *    OUTDATED BOTTLES / Bottles                            -> PF_Bottles
 *  For every old object it:
 *   1. places the new prefab in the same spot (same parent, order, name, rotation, layer, tag, static and active state);
 *   2. scales it so its overall size matches the old model, standing on the same spot (bottom and centre lined up);
 *   3. copies every script and collider from the old object (and from its model parts) onto the new one, with the same
 *      settings; colliders are converted so they keep their exact size and place in the world;
 *   4. moves over any children that aren't part of the old model (e.g. the clock's puzzle camera);
 *   5. points every reference in the scene/prefab at the new object, its copied components, or the new model part
 *      with the same name (e.g. the clock's knob), then deletes the old object.
 *  The clocks and gramophones live inside the PF_2ndFloor room prefab, and a suitcase inside "Tutorial Suitcase Key Hunt 1",
 *  so those prefabs are updated too. Anything the scenes switched off or pointed at on those (e.g. floor 3 and 4's
 *  copies) is recorded first and put back afterwards.
 *
 * HOW TO USE IT
 *  1. Save your scenes. Run Tools > Models > Preview Updated Model Swap and read the Console: it lists everything it would change.
 *  2. Run Tools > Models > Swap To Updated Models. Both scenes are opened (added to the Hierarchy) and changed; the
 *     prefabs are saved straight away. A backup of the scenes and prefabs is put in SceneBackups/ first.
 *  3. Check the Console report ("check rotation" warnings especially), look at the props, then save the scenes.
 *     Scene changes can be undone with Ctrl/Cmd+Z; the prefab changes are restored from the backup if needed.
 *
 * HOW TO ADD ONTO IT
 *  - To swap other models, add "old prefab or model path" -> "new prefab path" to Swaps below.
 * ====================================================================================================
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class ModelSwapTool
{
    private const string ClockNew = "Assets/Prefabs/AssetPrefabs/Props/PF_Clock.prefab";
    private const string GramNew = "Assets/Prefabs/AssetPrefabs/Props/PF_UpdatedGramaphone.prefab";
    private const string SuitNew = "Assets/Prefabs/AssetPrefabs/Props/PF_Suitecase.prefab";
    private const string BottlesNew = "Assets/Prefabs/AssetPrefabs/Props/PF_Bottles.prefab";

    // Old prefab or model (as the nearest prefab of an object in the scene) -> the new prefab that replaces it.
    private static readonly Dictionary<string, string> Swaps = new Dictionary<string, string>
    {
        { "Assets/Prefabs/PuzzlePrefabs/PF_RoomClockBroken.prefab", ClockNew },
        { "Assets/Prefabs/PuzzlePrefabs/PF_RoomClockWorking.prefab", ClockNew },
        { "Assets/Prefabs/AssetPrefabs/Props/PF_RoomClockWorking.prefab", ClockNew },
        { "Assets/James/TestAssets/PreProps/RoomClock.fbx", ClockNew },
        { "Assets/Prefabs/AssetPrefabs/Props/PF_Gramaphone.prefab", GramNew },
        { "Assets/James/TestAssets/PreProps/Gramaphone_ClockNoir.fbx", GramNew },
        { "Assets/Prefabs/AssetPrefabs/Props/OUTDATED SUITCASE.prefab", SuitNew },
        { "Assets/James/TestAssets/PreProps/Suitecase.obj", SuitNew },
        { "Assets/Prefabs/AssetPrefabs/Props/OUTDATED BOTTLES.prefab", BottlesNew },
        { "Assets/James/TestAssets/PreProps/Bottles.obj", BottlesNew },
    };

    private static readonly string[] ScenePaths =
    {
        "Assets/Scenes/testingColliders.unity",
        "Assets/Scenes/testingCollidersPastUpdated.unity",
    };

    // Prefabs used by those scenes that contain old models (updated in the prefab itself).
    private static readonly string[] PrefabPaths =
    {
        "Assets/Prefabs/AssetPrefabs/Rooms/PF_2ndFloor.prefab",
        "Assets/Prefabs/PuzzlePrefabs/Tutorial Suitcase Key Hunt 1.prefab",
    };

    // ================================================================== Menu items

    [MenuItem("Tools/Models/Preview Updated Model Swap")]
    private static void Preview() => Run(false);

    [MenuItem("Tools/Models/Swap To Updated Models")]
    private static void Swap()
    {
        if (!EditorUtility.DisplayDialog("Swap To Updated Models",
                "This replaces the old clocks, gramophones, suitcases and bottles in testingColliders and " +
                "testingCollidersPastUpdated (and in the PF_2ndFloor and Tutorial Suitcase prefabs) with the updated models, " +
                "keeping their scripts, colliders, size and position.\n\nThe prefabs are saved straight away; the scenes are " +
                "left open for you to check and save. A backup goes in SceneBackups/ first.", "Swap", "Cancel")) return;
        Run(true);
    }

    private static void Run(bool apply)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        foreach (string path in Swaps.Values.Distinct())
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                Debug.LogError("Model Swap: new prefab not found: " + path);
                return;
            }

        List<Scene> scenes = OpenTargetScenes();
        StringBuilder report = new StringBuilder(apply ? "Model Swap: DONE.\n" : "Model Swap PREVIEW (nothing changed):\n");

        if (apply) Backup(report);
        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();

        // 1. Things inside the prefabs: remember what the scenes switch off / point at on them, update the prefabs,
        //    then put those back on the new objects.
        List<Carry> carried = RecordNestedInScenes(scenes);
        foreach (string prefabPath in PrefabPaths) SwapInPrefab(prefabPath, apply, report);
        if (apply) RestoreNestedInScenes(carried, report);
        else foreach (Carry c in carried)
            report.AppendLine($"  [{c.scene.name}] inside {c.outerName}: \"{c.oldName}\" (scene settings on it will be kept)");

        // 2. Things placed directly in the scenes.
        foreach (Scene scene in scenes)
        {
            List<GameObject> olds = FindOld(scene.GetRootGameObjects(), true);
            report.AppendLine($"\n[{scene.name}] {olds.Count} object(s) placed in the scene:");
            if (!apply) { foreach (GameObject old in olds) report.AppendLine($"  {PathOf(old.transform)}  ({Path.GetFileNameWithoutExtension(NearestPath(old))} -> {Path.GetFileNameWithoutExtension(Swaps[NearestPath(old)])})"); continue; }

            var map = new Dictionary<Object, Object>();
            var done = new List<GameObject>();
            foreach (GameObject old in olds)
            {
                GameObject neu = Replace(old, map, report);
                if (neu != null) done.Add(old);
            }
            Remap(scene.GetRootGameObjects(), map, done);
            foreach (GameObject old in done) Undo.DestroyObjectImmediate(old);
            if (done.Count > 0) EditorSceneManager.MarkSceneDirty(scene);
            report.AppendLine(CheckMissingReferences(scene.GetRootGameObjects(), scene.name));
        }

        Undo.CollapseUndoOperations(undoGroup);
        if (apply) report.AppendLine("\nCheck the props in both scenes, then save them (Cmd/Ctrl+S). Scene changes can be undone with Cmd/Ctrl+Z.");
        Debug.Log(report.ToString());
    }

    // ================================================================== Scenes and backups

    private static List<Scene> OpenTargetScenes()
    {
        List<Scene> result = new List<Scene>();
        foreach (string path in ScenePaths)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            if (!scene.IsValid() || !scene.isLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            result.Add(scene);
        }
        return result;
    }

    private static void Backup(StringBuilder report)
    {
        string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "SceneBackups",
            "model-swap-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        Directory.CreateDirectory(folder);
        foreach (string path in ScenePaths.Concat(PrefabPaths))
            File.Copy(path, Path.Combine(folder, Path.GetFileName(path)), true);
        report.AppendLine("Backup: " + folder);
    }

    // ================================================================== Prefabs (clocks, gramophones, tutorial suitcase)

    private static void SwapInPrefab(string prefabPath, bool apply, StringBuilder report)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            List<GameObject> olds = FindOld(new[] { contents }, true).Where(g => g != contents).ToList();
            report.AppendLine($"\n[{Path.GetFileNameWithoutExtension(prefabPath)} prefab] {olds.Count} object(s):");
            if (!apply)
            {
                foreach (GameObject old in olds) report.AppendLine($"  {PathOf(old.transform)}  ({Path.GetFileNameWithoutExtension(NearestPath(old))} -> {Path.GetFileNameWithoutExtension(Swaps[NearestPath(old)])})");
                return;
            }
            if (olds.Count == 0) return;
            var map = new Dictionary<Object, Object>();
            var done = new List<GameObject>();
            foreach (GameObject old in olds)
                if (Replace(old, map, report) != null) done.Add(old);
            Remap(new[] { contents }, map, done);
            foreach (GameObject old in done) Object.DestroyImmediate(old);
            report.AppendLine(CheckMissingReferences(new[] { contents }, Path.GetFileNameWithoutExtension(prefabPath)));
            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    // What a scene had set on an old object inside one of those prefabs (switched off, referenced), to put back afterwards.
    private class Carry
    {
        public Scene scene;
        public Transform outer;          // the room prefab instance in the scene
        public int[] path;               // sibling indices from outer down to the old object
        public string outerName, oldName;
        public bool active;
        public List<(Type type, int ordinal, bool enabled)> states = new List<(Type, int, bool)>();
        public List<(Object owner, string property, string target)> refs = new List<(Object, string, string)>();
    }

    private static List<Carry> RecordNestedInScenes(List<Scene> scenes)
    {
        var list = new List<Carry>();
        foreach (Scene scene in scenes)
        {
            foreach (GameObject old in FindOld(scene.GetRootGameObjects(), false))
            {
                if (PrefabUtility.IsOutermostPrefabInstanceRoot(old)) continue; // placed directly: handled later
                GameObject outer = PrefabUtility.GetOutermostPrefabInstanceRoot(old);
                if (outer == null || !PrefabPaths.Contains(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(outer))) continue;

                var c = new Carry { scene = scene, outer = outer.transform, outerName = outer.name, oldName = old.name, active = old.activeSelf };
                var path = new List<int>();
                for (Transform t = old.transform; t != outer.transform; t = t.parent) path.Insert(0, t.GetSiblingIndex());
                c.path = path.ToArray();

                Classify(old, out HashSet<Object> model, out List<Transform> kept);
                List<Component> moved = MovedComponents(old, model);
                var counts = new Dictionary<Type, int>();
                var targets = new Dictionary<Object, string>();
                foreach (Component comp in moved)
                {
                    counts.TryGetValue(comp.GetType(), out int n);
                    counts[comp.GetType()] = n + 1;
                    c.states.Add((comp.GetType(), n, IsEnabled(comp)));
                    targets[comp] = $"C|{comp.GetType().AssemblyQualifiedName}|{n}";
                }
                foreach (Transform t in old.GetComponentsInChildren<Transform>(true))
                {
                    if (t == old.transform) { targets[t.gameObject] = "G|"; targets[t] = "T|"; continue; }
                    if (model.Contains(t.gameObject)) { string rel = RelPath(old.transform, t); targets[t.gameObject] = "MG|" + rel; targets[t] = "MT|" + rel; }
                }
                foreach (Transform k in kept)
                    foreach (Transform t in k.GetComponentsInChildren<Transform>(true))
                    {
                        string rel = RelPath(old.transform, t, k);
                        targets[t.gameObject] = "KG|" + rel;
                        targets[t] = "KT|" + rel;
                        foreach (Component comp in t.GetComponents<Component>())
                            if (comp != null && !(comp is Transform))
                            {
                                int ord = Array.IndexOf(t.GetComponents(comp.GetType()), comp);
                                targets[comp] = $"KC|{rel}|{comp.GetType().AssemblyQualifiedName}|{ord}";
                            }
                    }

                // References from anywhere else in the scene to the old object.
                foreach (GameObject root in scene.GetRootGameObjects())
                    foreach (Component owner in root.GetComponentsInChildren<Component>(true))
                    {
                        if (owner == null || owner is Transform || owner.transform.IsChildOf(old.transform)) continue;
                        SerializedObject so = new SerializedObject(owner);
                        SerializedProperty it = so.GetIterator();
                        bool enter = true;
                        while (it.Next(enter))
                        {
                            enter = it.propertyType != SerializedPropertyType.String;
                            if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue != null &&
                                IsUserReference(owner, it) && targets.TryGetValue(it.objectReferenceValue, out string key))
                                c.refs.Add((owner, it.propertyPath, key));
                        }
                    }
                list.Add(c);
            }
        }
        return list;
    }

    private static void RestoreNestedInScenes(List<Carry> carried, StringBuilder report)
    {
        foreach (Carry c in carried)
        {
            if (c.outer == null) { report.AppendLine($"  [{c.scene.name}] {c.outerName}: room prefab copy no longer found; check \"{c.oldName}\" by hand."); continue; }
            Transform t = c.outer;
            foreach (int i in c.path) t = i < t.childCount ? t.GetChild(i) : null;
            if (t == null || t.name != c.oldName || Swaps.ContainsKey(NearestPath(t.gameObject) ?? ""))
            {
                // Fall back to a search by name under the same parent.
                Transform parent = c.outer;
                for (int i = 0; i < c.path.Length - 1 && parent != null; i++) parent = c.path[i] < parent.childCount ? parent.GetChild(c.path[i]) : null;
                t = parent != null ? parent.Cast<Transform>().FirstOrDefault(x => x.name == c.oldName) : null;
            }
            if (t == null || Swaps.ContainsKey(NearestPath(t.gameObject) ?? ""))
            {
                report.AppendLine($"  [{c.scene.name}] {c.outerName}: couldn't find the new \"{c.oldName}\" (the scene may not have refreshed yet); " +
                                  "its scene settings weren't put back. Reopen the scene and check it by hand.");
                continue;
            }
            GameObject neu = t.gameObject;

            if (neu.activeSelf != c.active) { Undo.RecordObject(neu, "Model Swap"); neu.SetActive(c.active); }
            var byType = new Dictionary<Type, Component[]>();
            foreach ((Type type, int ord, bool enabled) in c.states)
            {
                if (!byType.TryGetValue(type, out Component[] comps)) byType[type] = comps = neu.GetComponents(type).Where(x => x.GetType() == type).ToArray();
                if (ord < comps.Length && IsEnabled(comps[ord]) != enabled) SetEnabled(comps[ord], enabled);
            }
            int fixedRefs = 0;
            foreach ((Object owner, string property, string key) in c.refs)
            {
                if (owner == null) continue;
                Object target = Resolve(neu, key);
                SerializedObject so = new SerializedObject(owner);
                SerializedProperty p = so.FindProperty(property);
                if (p == null || target == null) { report.AppendLine($"  [{c.scene.name}] couldn't re-point {owner.name}.{property} to the new \"{c.oldName}\"; set it by hand."); continue; }
                p.objectReferenceValue = target;
                so.ApplyModifiedProperties();
                fixedRefs++;
            }
            EditorSceneManager.MarkSceneDirty(c.scene);
            report.AppendLine($"  [{c.scene.name}] {c.outerName}/{c.oldName}: scene settings put back ({(c.active ? "active" : "switched off")}, {c.states.Count(s => !s.enabled)} component(s) off, {fixedRefs} reference(s) re-pointed).");
        }
    }

    private static Object Resolve(GameObject neu, string key)
    {
        string[] k = key.Split('|');
        switch (k[0])
        {
            case "G": return neu;
            case "T": return neu.transform;
            case "MG": case "MT":
            {
                Transform part = FindByPath(neu.transform, k[1]) ?? neu.transform;
                return k[0] == "MG" ? (Object)part.gameObject : part;
            }
            case "KG": case "KT": case "KC":
            {
                Transform kept = FindByPath(neu.transform, k[1]);
                if (kept == null) return null;
                if (k[0] == "KG") return kept.gameObject;
                if (k[0] == "KT") return kept;
                Type type = Type.GetType(k[2]);
                Component[] comps = type != null ? kept.GetComponents(type) : new Component[0];
                int ord = int.Parse(k[3]);
                return ord < comps.Length ? comps[ord] : null;
            }
            case "C":
            {
                Type type = Type.GetType(k[1]);
                if (type == null) return null;
                Component[] comps = neu.GetComponents(type).Where(x => x.GetType() == type).ToArray();
                int ord = int.Parse(k[2]);
                return ord < comps.Length ? comps[ord] : null;
            }
        }
        return null;
    }

    // ================================================================== Finding old objects

    private static string NearestPath(GameObject go) => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);

    // Old prefab instance roots under these roots. outermostOnly: only ones placed directly (not inside another prefab).
    private static List<GameObject> FindOld(IEnumerable<GameObject> roots, bool outermostOnly)
    {
        var found = new List<GameObject>();
        foreach (GameObject root in roots)
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = t.gameObject;
                if (!PrefabUtility.IsAnyPrefabInstanceRoot(go)) continue;
                if (outermostOnly && !PrefabUtility.IsOutermostPrefabInstanceRoot(go)) continue;
                string path = NearestPath(go);
                if (string.IsNullOrEmpty(path) || !Swaps.ContainsKey(path)) continue;
                if (found.Any(f => t.IsChildOf(f.transform))) continue; // inside one already found
                found.Add(go);
            }
        return found;
    }

    private static bool IsFromModel(Object o)
    {
        Object src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(o);
        if (src == null) return false;
        return AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(src)) is ModelImporter;
    }

    // Which objects/components are parts of the old 3D model, and which children are extra (kept and moved over).
    private static void Classify(GameObject old, out HashSet<Object> model, out List<Transform> kept)
    {
        model = new HashSet<Object>();
        kept = new List<Transform>();
        foreach (Transform t in old.GetComponentsInChildren<Transform>(true))
        {
            if (t == old.transform || IsFromModel(t.gameObject)) model.Add(t.gameObject);
            foreach (Component c in t.GetComponents<Component>())
                if (c != null && IsFromModel(c)) model.Add(c);
        }
        foreach (Transform t in old.GetComponentsInChildren<Transform>(true))
        {
            if (t == old.transform || model.Contains(t.gameObject)) continue;
            if (t.parent == old.transform || model.Contains(t.parent.gameObject)) kept.Add(t);
        }
    }

    // Scripts and colliders to copy: everything on the root and on the model parts that isn't part of the model itself.
    private static List<Component> MovedComponents(GameObject old, HashSet<Object> model)
    {
        var list = new List<Component>();
        foreach (Transform t in old.GetComponentsInChildren<Transform>(true))
        {
            if (t != old.transform && !model.Contains(t.gameObject)) continue; // kept children move as they are
            foreach (Component c in t.GetComponents<Component>())
            {
                if (c == null || c is Transform || model.Contains(c)) continue;
                if (c is MeshFilter || c is Renderer || c is LODGroup) continue; // the new model brings its own look
                list.Add(c);
            }
        }
        return list;
    }

    // ================================================================== Replacing one object

    private static GameObject Replace(GameObject old, Dictionary<Object, Object> map, StringBuilder report)
    {
        string oldPath = NearestPath(old);
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(Swaps[oldPath]);
        Transform ot = old.transform;
        Classify(old, out HashSet<Object> model, out List<Transform> kept);
        List<Component> moved = MovedComponents(old, model);
        bool hadOldBounds = MeshBounds(old.transform, t => model.Contains(t.gameObject), out Bounds oldBounds);

        // Model-part paths (for references to e.g. the clock's knob).
        var partPaths = new Dictionary<Transform, string>();
        foreach (Transform t in old.GetComponentsInChildren<Transform>(true))
            if (t != ot && model.Contains(t.gameObject)) partPaths[t] = RelPath(ot, t);

        // Unpack so extra children can be moved out of it.
        if (PrefabUtility.IsOutermostPrefabInstanceRoot(old))
            PrefabUtility.UnpackPrefabInstance(old, PrefabUnpackMode.Completely, InteractionMode.UserAction);

        GameObject neu = ot.parent != null
            ? (GameObject)PrefabUtility.InstantiatePrefab(asset, ot.parent)
            : (GameObject)PrefabUtility.InstantiatePrefab(asset, old.scene);
        Undo.RegisterCreatedObjectUndo(neu, "Model Swap");
        Transform nt = neu.transform;
        neu.name = old.name;
        nt.SetSiblingIndex(ot.GetSiblingIndex());
        nt.SetPositionAndRotation(ot.position, ot.rotation);
        neu.layer = old.layer;
        neu.tag = old.tag;
        GameObjectUtility.SetStaticEditorFlags(neu, GameObjectUtility.GetStaticEditorFlags(old));

        // Same overall size as the old model, standing on the same spot.
        string sizeNote = "size kept";
        if (hadOldBounds && MeshBounds(nt, _ => true, out Bounds nb) && nb.size.sqrMagnitude > 1e-12f)
        {
            float factor = oldBounds.size.magnitude / nb.size.magnitude;
            nt.localScale *= factor;
            MeshBounds(nt, _ => true, out nb);
            nt.position += new Vector3(oldBounds.center.x - nb.center.x, oldBounds.min.y - nb.min.y, oldBounds.center.z - nb.center.z);
            MeshBounds(nt, _ => true, out nb);
            sizeNote = $"scaled x{factor:0.###}";
            if (ShapeDiffers(oldBounds.size, nb.size))
                sizeNote += $"  ⚠ check rotation: old was {Fmt(oldBounds.size)}, new is {Fmt(nb.size)}";
        }
        else if (!hadOldBounds) sizeNote = "⚠ old model had no mesh to measure; size not matched";

        // Scripts and colliders.
        var pre = new HashSet<Component>(neu.GetComponents<Component>());
        var pasted = new HashSet<Component>();
        var names = new List<string>();
        foreach (Component c in moved)
        {
            Component nc = PasteCopy(c, neu, pre, pasted);
            if (nc == null) { report.AppendLine($"    ⚠ couldn't copy {c.GetType().Name} from {c.name}"); continue; }
            nc = FixCollider(c, nc, neu);
            map[c] = nc;
            names.Add(c.GetType().Name);
        }

        // Extra children (e.g. the clock's puzzle camera) move over unchanged.
        foreach (Transform k in kept) Undo.SetTransformParent(k, nt, "Model Swap");

        // References: old root -> new root; old model parts -> the same-named part of the new model, else the new root.
        map[old] = neu;
        map[ot] = nt;
        foreach (var pair in partPaths)
        {
            Transform part = FindByPath(nt, pair.Value) ?? nt;
            map[pair.Key] = part;
            map[pair.Key.gameObject] = part.gameObject;
        }
        if (!old.activeSelf) neu.SetActive(false);

        report.AppendLine($"  {PathOf(nt)}: {Path.GetFileNameWithoutExtension(oldPath)} -> {asset.name}, {sizeNote}" +
                          (names.Count > 0 ? $", kept: {string.Join(", ", names)}" : "") +
                          (kept.Count > 0 ? $", moved children: {string.Join(", ", kept.Select(k => k.name))}" : ""));
        return neu;
    }

    private static Component PasteCopy(Component c, GameObject target, HashSet<Component> pre, HashSet<Component> pasted)
    {
        Type type = c.GetType();
        if (!ComponentUtility.CopyComponent(c)) return null;
        // A component added automatically by [RequireComponent] while pasting another one: fill it in instead of adding a second.
        Component auto = target.GetComponents(type).FirstOrDefault(x => x.GetType() == type && !pre.Contains(x) && !pasted.Contains(x));
        if (auto != null)
        {
            ComponentUtility.PasteComponentValues(auto);
            pasted.Add(auto);
            return auto;
        }
        if (!ComponentUtility.PasteComponentAsNew(target)) return null;
        Component made = target.GetComponents(type).LastOrDefault(x => x.GetType() == type && !pre.Contains(x) && !pasted.Contains(x));
        if (made != null) pasted.Add(made);
        return made;
    }

    // Keeps a copied collider's exact size and place in the world on the new (differently scaled) object.
    private static Component FixCollider(Component oldC, Component newC, GameObject neu)
    {
        Transform from = oldC.transform, to = neu.transform;
        if (oldC is BoxCollider ob && newC is BoxCollider nb)
        {
            Bounds b = BoxInto(from, ob.center, ob.size, to);
            Undo.RecordObject(nb, "Model Swap");
            nb.center = b.center;
            nb.size = b.size;
        }
        else if (oldC is SphereCollider os && newC is SphereCollider ns)
        {
            Undo.RecordObject(ns, "Model Swap");
            ns.center = to.InverseTransformPoint(from.TransformPoint(os.center));
            ns.radius = os.radius * MaxAbs(from.lossyScale) / Mathf.Max(1e-6f, MaxAbs(to.lossyScale));
        }
        else if (oldC is CapsuleCollider oc && newC is CapsuleCollider nc)
        {
            float ratio = MaxAbs(from.lossyScale) / Mathf.Max(1e-6f, MaxAbs(to.lossyScale));
            Undo.RecordObject(nc, "Model Swap");
            nc.center = to.InverseTransformPoint(from.TransformPoint(oc.center));
            nc.radius = oc.radius * ratio;
            nc.height = oc.height * ratio;
        }
        else if (oldC is MeshCollider om && newC is MeshCollider nm && om.sharedMesh != null &&
                 AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(om.sharedMesh)) is ModelImporter)
        {
            // It used the old model's mesh: use the new model's mesh(es) instead.
            MeshFilter rootMesh = neu.GetComponent<MeshFilter>();
            if (rootMesh != null) { Undo.RecordObject(nm, "Model Swap"); nm.sharedMesh = rootMesh.sharedMesh; return nm; }
            Component first = null;
            foreach (MeshFilter mf in neu.GetComponentsInChildren<MeshFilter>(true))
            {
                MeshCollider mc = Undo.AddComponent<MeshCollider>(mf.gameObject);
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = om.convex;
                mc.isTrigger = om.isTrigger;
                mc.sharedMaterial = om.sharedMaterial;
                if (first == null) first = mc;
            }
            Undo.DestroyObjectImmediate(nm);
            return first;
        }
        return newC;
    }

    // ================================================================== References

    // Unity's own links (which object a component is on, a Transform's parent/children, prefab bookkeeping). These must
    // never be re-pointed: changing them corrupts the hierarchy and crashes the editor.
    private static readonly HashSet<string> InternalProperties = new HashSet<string>
    {
        "m_GameObject", "m_Father", "m_Children", "m_PrefabInstance", "m_PrefabAsset", "m_CorrespondingSourceObject",
        "m_Script", "m_Component", "m_Mesh", "m_Materials",
    };

    // True for a reference a script or setting uses (e.g. ClockPuzzle.knob, a UnityEvent target), false for Unity's own links.
    private static bool IsUserReference(Component owner, SerializedProperty p)
    {
        if (owner is Transform) return false;
        string first = p.propertyPath;
        int dot = first.IndexOf('.');
        if (dot >= 0) first = first.Substring(0, dot);
        return !InternalProperties.Contains(first);
    }

    private static void Remap(IEnumerable<GameObject> roots, Dictionary<Object, Object> map, ICollection<GameObject> oldRoots)
    {
        if (map.Count == 0) return;
        foreach (GameObject root in roots)
        {
            if (root == null) continue;
            foreach (Component c in root.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform || map.ContainsKey(c)) continue; // old components are about to be deleted
                if (oldRoots.Any(o => o != null && c.transform.IsChildOf(o.transform))) continue; // part of an old object
                SerializedObject so = new SerializedObject(c);
                SerializedProperty it = so.GetIterator();
                bool enter = true, changed = false;
                while (it.Next(enter))
                {
                    enter = it.propertyType != SerializedPropertyType.String;
                    if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null) continue;
                    if (!IsUserReference(c, it)) continue;
                    if (map.TryGetValue(it.objectReferenceValue, out Object replacement))
                    {
                        it.objectReferenceValue = replacement;
                        changed = true;
                    }
                }
                if (changed) so.ApplyModifiedProperties();
            }
        }
    }

    // Lists references that point at something that no longer exists (so nothing is silently broken).
    private static string CheckMissingReferences(IEnumerable<GameObject> roots, string where)
    {
        var missing = new List<string>();
        foreach (GameObject root in roots)
            foreach (Component c in root.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform) continue;
                SerializedObject so = new SerializedObject(c);
                SerializedProperty it = so.GetIterator();
                bool enter = true;
                while (it.Next(enter))
                {
                    enter = it.propertyType != SerializedPropertyType.String;
                    if (it.propertyType == SerializedPropertyType.ObjectReference && IsUserReference(c, it) && it.objectReferenceValue == null &&
                        !it.objectReferenceEntityIdValue.Equals(default(EntityId)))
                        missing.Add($"    {PathOf(c.transform)} ({c.GetType().Name}).{it.propertyPath}");
                }
            }
        return missing.Count == 0 ? $"  [{where}] no missing references." :
            $"  [{where}] ⚠ {missing.Count} missing reference(s) (may have been missing before):\n" + string.Join("\n", missing.Take(40));
    }

    // ================================================================== Helpers

    private static bool IsEnabled(Component c) =>
        c is Behaviour b ? b.enabled : c is Collider col ? col.enabled : c is Renderer r ? r.enabled : true;

    private static void SetEnabled(Component c, bool on)
    {
        Undo.RecordObject(c, "Model Swap");
        if (c is Behaviour b) b.enabled = on;
        else if (c is Collider col) col.enabled = on;
        else if (c is Renderer r) r.enabled = on;
        PrefabUtility.RecordPrefabInstancePropertyModifications(c);
    }

    // World-space box around the meshes under root (only transforms passing include), from the meshes themselves so it
    // works for switched-off objects too.
    private static bool MeshBounds(Transform root, Func<Transform, bool> include, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null || !include(mf.transform)) continue;
            Encapsulate(ref bounds, ref any, mf.transform, mf.sharedMesh.bounds);
        }
        foreach (SkinnedMeshRenderer sr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (sr.sharedMesh == null || !include(sr.transform)) continue;
            Encapsulate(ref bounds, ref any, sr.transform, sr.sharedMesh.bounds);
        }
        return any;
    }

    private static void Encapsulate(ref Bounds bounds, ref bool any, Transform t, Bounds local)
    {
        foreach (Vector3 corner in Corners(local.center, local.size))
        {
            Vector3 w = t.TransformPoint(corner);
            if (!any) { bounds = new Bounds(w, Vector3.zero); any = true; }
            else bounds.Encapsulate(w);
        }
    }

    private static Bounds BoxInto(Transform from, Vector3 center, Vector3 size, Transform to)
    {
        Bounds b = default;
        bool any = false;
        foreach (Vector3 corner in Corners(center, size))
        {
            Vector3 p = to.InverseTransformPoint(from.TransformPoint(corner));
            if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
            else b.Encapsulate(p);
        }
        return b;
    }

    private static IEnumerable<Vector3> Corners(Vector3 c, Vector3 s)
    {
        Vector3 h = s * 0.5f;
        for (int i = 0; i < 8; i++)
            yield return c + new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z);
    }

    // True when the new model's proportions are very different from the old one's (likely lying on its side / turned).
    private static bool ShapeDiffers(Vector3 a, Vector3 b)
    {
        Vector3 na = a / Mathf.Max(1e-6f, a.magnitude), nb = b / Mathf.Max(1e-6f, b.magnitude);
        for (int i = 0; i < 3; i++)
        {
            float x = Mathf.Max(na[i], 1e-3f), y = Mathf.Max(nb[i], 1e-3f);
            if (x / y > 1.6f || y / x > 1.6f) return true;
        }
        return false;
    }

    private static float MaxAbs(Vector3 v) => Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    private static string Fmt(Vector3 v) => $"{v.x:0.##} x {v.y:0.##} x {v.z:0.##}";

    private static string RelPath(Transform root, Transform t, Transform stopBelow = null)
    {
        var parts = new List<string>();
        for (Transform x = t; x != null && x != root; x = x.parent)
        {
            parts.Insert(0, x.name);
            if (x == stopBelow) break;
        }
        return string.Join("/", parts);
    }

    private static Transform FindByPath(Transform root, string path)
    {
        if (string.IsNullOrEmpty(path)) return root;
        Transform direct = root.Find(path);
        if (direct != null) return direct;
        string last = path.Substring(path.LastIndexOf('/') + 1); // same name anywhere in the new model
        return root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == last);
    }

    private static string PathOf(Transform t)
    {
        var parts = new List<string>();
        for (Transform x = t; x != null; x = x.parent) parts.Insert(0, x.name);
        return string.Join("/", parts);
    }
}
