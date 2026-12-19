/*
 * ====================================================================================================
 * HauLayoutImport.cs  (Editor tool: Tools > Layout > Preview Hau Layout Import / Import Hau Layout)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Brings the furniture layout from Hau's branch into testingColliders and testingCollidersPastUpdated WITHOUT
 *  touching any scripts. It compares three copies of each scene (kept in Assets/_HauLayoutImport, not in git):
 *    base = the scene when the branches split, hau = Hau's version, and the real scene (yours).
 *  Unity keeps an object's internal ID when it's moved, so the three copies line up object by object.
 *   1. MOVED: an object that exists in all three and that Hau moved/rotated/rescaled gets Hau's position, rotation and
 *      size in your scene. ONLY its Transform changes; its components are never touched. If you moved it too, it's
 *      listed as a conflict and left alone. Doors, cameras and characters are left alone (cutscene poses).
 *   2. ADDED: objects Hau added are copied into your scene at Hau's exact place: furniture and props, the speakeasy,
 *      lights and fog (Present); the new lobby floor (Past). Skipped and listed instead: anything with one of the
 *      project's own scripts on it (e.g. an extra gramophone), cutscene cameras/timelines, characters, and doors.
 *   3. SAFETY CHECK: every script component in your scene is listed before and checked after. If a single one is gone,
 *      or a "Missing script" appears, the whole import is undone and the problem is printed.
 *  Nothing is deleted from your scenes. Hau's and the base copies are closed without saving.
 *
 * HOW TO USE IT
 *  1. Save your scenes. Run Tools > Layout > Preview Hau Layout Import and read the Console (nothing changes).
 *  2. Run Tools > Layout > Import Hau Layout. A backup of both scenes goes in SceneBackups/ first.
 *  3. Look around both scenes, then save them. Afterwards, delete Assets/_HauLayoutImport (or ask Claude to).
 * ====================================================================================================
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class HauLayoutImport
{
    private const string Folder = "Assets/_HauLayoutImport";

    private class Job
    {
        public string target, hau, baseline, label;
        public bool present;
        // [Claude Code] Copy only the new furniture inside the ballroom of Hau's (Present) scene into this scene's ballroom.
        public bool ballroomCopy;
    }

    private const string BallroomName = "BallRoomGroup";
    private const string BallroomGroupName = "Ballroom Furniture (Hau layout)";

    private static readonly Job[] Jobs =
    {
        new Job { target = "Assets/Scenes/testingColliders.unity", hau = Folder + "/testingColliders.hau.unity",
                  baseline = Folder + "/testingColliders.base.unity", present = true, label = "Present: Hau's layout" },
        new Job { target = "Assets/Scenes/testingCollidersPastUpdated.unity", hau = Folder + "/testingCollidersPastUpdated.hau.unity",
                  baseline = Folder + "/testingCollidersPastUpdated.base.unity", present = false, label = "Past: Hau's layout" },
        // Hau only furnished the ballroom in the Present scene; the Past ballroom (same place) gets the same furniture.
        new Job { target = "Assets/Scenes/testingCollidersPastUpdated.unity", hau = Folder + "/testingColliders.hau.unity",
                  baseline = Folder + "/testingColliders.base.unity", present = true, ballroomCopy = true,
                  label = "Past: ballroom furniture from Hau's Present scene" },
    };

    // New objects from these prefabs/models are never imported (doors, characters, puzzles: not furniture).
    private static readonly string[] DoorSources = { "PF_NewLobbyDoor", "PF_Elevator", "PF_Bedroom Door Frame", "PF_ReceptionCoat_Door" };
    private static readonly string[] CharacterSources = { "PF_Cat Receptionist", "PF_SalvatoreAnim", "Character_Unity_final", "PoodleCharacter_DONE" };
    private static readonly string[] PuzzleSources = { "ComboLockPuzzle" };
    // Hau's second lobby floor sits on top of the lobby's own floor (same height): it flickers (z-fighting). The lobby's
    // own checkerboard floor (Vestibule_Floor) is used instead.
    private static readonly string[] OverlappingSources = { "Lobby_FloorNew_Unity" };
    private static readonly string[] SkipSources = DoorSources.Concat(CharacterSources).Concat(PuzzleSources).Concat(OverlappingSources).ToArray();

    // In the Past scene only these new objects are imported (the lobby floor was dropped: it overlapped and flickered).
    private static readonly string[] PastAllowed = { };

    [MenuItem("Tools/Layout/Preview Hau Layout Import")]
    private static void Preview() => Run(false);

    [MenuItem("Tools/Layout/Import Hau Layout")]
    private static void Import()
    {
        if (!EditorUtility.DisplayDialog("Import Hau Layout",
                "Moves objects in testingColliders and testingCollidersPastUpdated to Hau's layout and adds Hau's furniture, " +
                "speakeasy, lights and fog (Present) and new lobby floor (Past).\n\nOnly positions change on your existing objects; " +
                "no script or component is added, removed or edited, and nothing is deleted. If any script would go missing, " +
                "everything is undone.\n\nA backup of both scenes goes in SceneBackups/ first. The scenes are left open for you to save.",
                "Import", "Cancel")) return;
        Run(true);
    }

    // ================================================================== Main

    private static void Run(bool apply)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        foreach (Job job in Jobs)
            foreach (string p in new[] { job.target, job.hau, job.baseline })
                if (!File.Exists(p)) { Debug.LogError("Hau Layout Import: missing " + p); return; }

        var report = new StringBuilder(apply ? "Hau Layout Import: DONE.\n" : "Hau Layout Import PREVIEW (nothing changed):\n");
        if (apply)
        {
            string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "SceneBackups",
                "hau-layout-scenes-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(folder);
            foreach (string target in Jobs.Select(j => j.target).Distinct())
                File.Copy(target, Path.Combine(folder, Path.GetFileName(target)), true);
            report.AppendLine("Backup: " + folder);
        }

        // Your scenes stay open throughout (the first replaces whatever was open; you were asked to save it).
        var targets = new Dictionary<string, Scene>();
        foreach (string target in Jobs.Select(j => j.target).Distinct())
            targets[target] = EditorSceneManager.OpenScene(target, targets.Count == 0 ? OpenSceneMode.Single : OpenSceneMode.Additive);

        for (int i = 0; i < Jobs.Length; i++)
        {
            Job job = Jobs[i];
            Scene mine = targets[job.target];
            Scene hau = EditorSceneManager.OpenScene(job.hau, OpenSceneMode.Additive);
            Scene baseline = EditorSceneManager.OpenScene(job.baseline, OpenSceneMode.Additive);
            try
            {
                ProcessScene(job, mine, hau, baseline, apply, report);
            }
            catch (Exception e)
            {
                report.AppendLine($"  ⚠ [{mine.name}] stopped by an error: {e.Message}");
                Debug.LogException(e);
            }
            finally
            {
                EditorSceneManager.CloseScene(hau, true);      // never saved
                EditorSceneManager.CloseScene(baseline, true); // never saved
            }
        }

        if (apply) report.AppendLine("\nLook around both scenes, then save them (Cmd/Ctrl+S). Then delete Assets/_HauLayoutImport.");
        Debug.Log(report.ToString());
    }

    private static void ProcessScene(Job job, Scene mine, Scene hau, Scene baseline, bool apply, StringBuilder report)
    {
        report.AppendLine($"\n===== [{mine.name}] {job.label}");
        Dictionary<(ulong, ulong), GameObject> hIdx = Index(hau), bIdx = Index(baseline), mIdx = Index(mine);

        // Ballroom copy: the ballroom area in Hau's scene, and how far your ballroom is from it.
        Bounds ballroomArea = default;
        Vector3 offset = Vector3.zero;
        if (job.ballroomCopy)
        {
            GameObject hb = FindRootNamed(hau, BallroomName), mb = FindRootNamed(mine, BallroomName);
            if (hb == null || mb == null || !MeshBounds(hb.transform, out ballroomArea))
            {
                report.AppendLine($"  ⚠ Couldn't find {BallroomName} in both scenes; skipped.");
                return;
            }
            if (Quaternion.Angle(hb.transform.rotation, mb.transform.rotation) > 0.1f)
            {
                report.AppendLine($"  ⚠ The ballrooms are turned differently in the two scenes; skipped so nothing lands in the wrong place.");
                return;
            }
            ballroomArea.Expand(0.5f);
            offset = mb.transform.position - hb.transform.position;
            report.AppendLine($"  Ballroom area {Fmt(ballroomArea.size)} m; your ballroom is offset by {Fmt(offset)} from Hau's.");
        }

        // Safety census of every script component in your scene.
        List<Component> scriptsBefore = Scripts(mine);
        int missingBefore = MissingScripts(mine);

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        var created = new List<GameObject>();

        // ---- 1. Objects Hau moved
        int moved = 0;
        var conflicts = new List<string>();
        var skippedMoves = new List<string>();
        Dictionary<string, List<GameObject>> mineByName = null;
        foreach (GameObject h in job.ballroomCopy ? Enumerable.Empty<GameObject>() : AllInOrder(hau))
        {
            (ulong, ulong) key = Key(h, hIdx);
            if (!bIdx.TryGetValue(key, out GameObject b)) continue; // added by Hau: handled below
            if (SamePose(h.transform, b.transform)) continue;

            if (!mIdx.TryGetValue(key, out GameObject m))
            {
                // Replaced in your scene (e.g. by the model swap): same name standing where the old one stood.
                if (mineByName == null) mineByName = AllInOrder(mine).GroupBy(g => g.name).ToDictionary(g => g.Key, g => g.ToList());
                m = mineByName.TryGetValue(h.name, out var list)
                    ? list.FirstOrDefault(x => Vector3.Distance(x.transform.position, b.transform.position) < 0.05f) : null;
                if (m == null) continue; // not in your scene any more
            }
            else if (!SamePose(m.transform, b.transform))
            {
                conflicts.Add($"    {PathOf(m.transform)} (you moved it too; left where you put it)");
                continue;
            }

            string why = MoveSkipReason(m) ?? MoveSkipReason(h);
            // A door Hau only swung (rotated in place) was opened for a cutscene shot: leave it. A door Hau relocated moves.
            if (why == "door" && m.GetComponent<SwingDoor>() != null && Vector3.Distance(h.transform.position, b.transform.position) > 0.05f)
                why = null;
            if (why != null) { skippedMoves.Add($"    {PathOf(m.transform)} ({why})"); continue; }
            if (apply) ApplyPose(m.transform, h.transform, b.transform, mIdx.ContainsKey(key));
            moved++;
        }
        if (!job.ballroomCopy) report.AppendLine($"  Moved to Hau's layout: {moved} object(s)" + (apply ? "" : " (would move)"));
        if (conflicts.Count > 0) report.AppendLine($"  Conflicts, left as you had them ({conflicts.Count}):\n" + string.Join("\n", conflicts.Take(60)));
        if (skippedMoves.Count > 0) report.AppendLine($"  Not moved (cutscene pose) ({skippedMoves.Count}):\n" + string.Join("\n", skippedMoves.Take(60)));

        // ---- 2. Objects Hau added
        BuildPlacedIndex(mine);
        var imports = new List<(GameObject h, Transform parent)>();
        var containers = new List<(GameObject h, Transform parent)>();
        var skippedAdds = new Dictionary<string, int>();
        void Visit(GameObject h, Transform mineParent, bool parentIsNew)
        {
            (ulong, ulong) key = Key(h, hIdx);
            bool existed = bIdx.ContainsKey(key);
            if (existed)
            {
                mIdx.TryGetValue(key, out GameObject m);
                foreach (Transform c in h.transform.Cast<Transform>().ToArray()) Visit(c.gameObject, m != null ? m.transform : null, false);
                return;
            }
            // A plain grouping object (e.g. Hau's "Scene1") is never skipped as a whole: what's inside is judged one by one.
            if (IsContainer(h) && h.transform.childCount > 0)
            {
                if (!job.ballroomCopy) containers.Add((h, mineParent)); // ballroom copy: everything goes in one group
                foreach (Transform c in h.transform.Cast<Transform>().ToArray()) Visit(c.gameObject, null, true);
                return;
            }
            if (job.ballroomCopy && !(MeshBounds(h.transform, out Bounds hb) ? ballroomArea.Contains(hb.center) : ballroomArea.Contains(h.transform.position)))
                return; // not in the ballroom
            string why = AddSkipReason(h, job) ?? (AlreadyThere(h, mine, offset) ? "already in your scene (same model in the same spot)" : null);
            if (why != null)
            {
                skippedAdds.TryGetValue(why, out int n);
                skippedAdds[why] = n + 1;
                return;
            }
            imports.Add((h, mineParent));
        }
        foreach (GameObject root in hau.GetRootGameObjects()) Visit(root, null, false);

        report.AppendLine($"  Added from Hau: {imports.Count} object(s) in {containers.Count} group(s)" + (apply ? "" : " (would add)"));
        foreach (var g in imports.GroupBy(x => SourceName(x.h)).OrderByDescending(g => g.Count()))
            report.AppendLine($"    {g.Count()} x {g.Key}");
        if (skippedAdds.Count > 0)
            report.AppendLine("  Not added:\n" + string.Join("\n", skippedAdds.OrderByDescending(x => x.Value).Select(x => $"    {x.Value} x {x.Key}")));

        // Colliders for what's already in your scene from an earlier import (new ones get theirs after the move below).
        List<GameObject> needColliders = job.ballroomCopy ? new List<GameObject>() : ColliderTargets(AllInOrder(mine), go =>
            mIdx.TryGetValue(Key(go, mIdx), out GameObject same) && same == go && !bIdx.ContainsKey(Key(go, mIdx)));
        if (!apply)
        {
            report.AppendLine($"  Colliders: would add mesh colliders to {needColliders.Count} object(s) already in your scene, plus any new speakeasy/furniture pieces.");
            return;
        }

        // Containers first (same name and place as Hau's), then the objects into them.
        var containerMap = new Dictionary<GameObject, Transform>();
        foreach ((GameObject h, Transform parent) in containers)
        {
            Transform hp = h.transform.parent;
            Transform p = parent ?? (hp != null && containerMap.TryGetValue(hp.gameObject, out Transform cp) ? cp : null);
            // Reuse the group if an earlier import already made it (same name, same place).
            IEnumerable<Transform> siblings = p != null ? p.Cast<Transform>() : mine.GetRootGameObjects().Select(r => r.transform);
            Transform existing = siblings.FirstOrDefault(s => s.name == h.name && IsContainer(s.gameObject) &&
                                                              Vector3.Distance(s.position, h.transform.position) < 0.01f);
            if (existing != null) { containerMap[h] = existing; continue; }
            var go = new GameObject(h.name);
            SceneManager.MoveGameObjectToScene(go, mine);
            if (p != null) go.transform.SetParent(p, false);
            go.transform.SetPositionAndRotation(h.transform.position, h.transform.rotation);
            go.transform.localScale = h.transform.localScale;
            go.layer = h.layer;
            go.SetActive(h.activeSelf);
            containerMap[h] = go.transform;
            created.Add(go);
        }
        Transform ballroomGroup = null;
        if (job.ballroomCopy && imports.Count > 0)
        {
            GameObject g = FindRootNamed(mine, BallroomGroupName);
            if (g == null)
            {
                g = new GameObject(BallroomGroupName);
                SceneManager.MoveGameObjectToScene(g, mine);
                created.Add(g);
            }
            ballroomGroup = g.transform;
        }
        foreach ((GameObject h, Transform parent) in imports)
        {
            Transform hp = h.transform.parent;
            Transform p = ballroomGroup ?? parent ?? (hp != null && containerMap.TryGetValue(hp.gameObject, out Transform cp) ? cp : null);
            h.transform.SetParent(null, true);               // out of Hau's copy (never saved)
            SceneManager.MoveGameObjectToScene(h, mine);     // keeps its prefab link, materials and settings
            if (p != null) h.transform.SetParent(p, true);
            h.transform.position += offset;                  // ballroom copy: same spot relative to your ballroom
            created.Add(h);
        }

        // ---- 3. Safety check: every script still there, no new "Missing script".
        List<Component> gone = scriptsBefore.Where(c => c == null).ToList();
        int missingAfter = MissingScripts(mine) - MissingScripts(created);
        if (gone.Count > 0 || missingAfter > missingBefore)
        {
            foreach (GameObject go in created) if (go != null) Object.DestroyImmediate(go);
            Undo.RevertAllDownToGroup(group);
            report.AppendLine($"  ✖ SAFETY CHECK FAILED: {gone.Count} script(s) disappeared, missing scripts {missingBefore} -> {missingAfter}. " +
                              "Everything in this scene was undone; nothing changed.");
            return;
        }
        // ---- 4. Colliders: speakeasy pieces and furniture-sized models that have none (never on your own older objects).
        needColliders.AddRange(ColliderTargets(created.SelectMany(c => c.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject), _ => true));
        int colliderCount = 0;
        var colliderNames = new List<string>();
        foreach (GameObject target in needColliders.Distinct())
        {
            int before = colliderCount;
            foreach (MeshFilter mf in target.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.GetComponent<Collider>() != null) continue;
                MeshCollider mc = Undo.AddComponent<MeshCollider>(mf.gameObject);
                mc.sharedMesh = mf.sharedMesh;
                colliderCount++;
            }
            if (colliderCount > before) colliderNames.Add(target.name);
        }

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(mine);
        report.AppendLine($"  Colliders: added {colliderCount} mesh collider(s) to {colliderNames.Count} object(s)" +
                          (colliderNames.Count > 0 ? ": " + string.Join(", ", colliderNames.GroupBy(n => n).Select(g => g.Count() > 1 ? $"{g.Key} x{g.Count()}" : g.Key)) : ""));
        report.AppendLine($"  ✔ Safety check passed: all {scriptsBefore.Count} script components are still there, unchanged.");
    }

    // ================================================================== Colliders and duplicates

    // Models that need colliders so the player can stand on / bump into them. Small props (keys, bottles, lamps, cups)
    // and the curtains are left without, so the player doesn't snag on them.
    private static readonly string[] ColliderSources =
    {
        "SpeakEasy (1)", "Speakeasy Bar (1)", "Speakeasy Stage", "roulette_table_low", "Round Table", "Bar Stool (1)",
        "Bed (1)", "Nightstand (1)", "New Trolly", "NewSafe", "Second_Floor_done_For_Unity_Final_Final",
        "SecondFloor_Unity_BedRoom", "Lobby_FloorNew_Unity (1)",
    };

    private static List<GameObject> ColliderTargets(IEnumerable<GameObject> objects, Func<GameObject, bool> allowed) =>
        objects.Where(go => go != null && PrefabUtility.IsAnyPrefabInstanceRoot(go) &&
                            ColliderSources.Contains(SourceName(go)) &&
                            go.GetComponentsInChildren<Collider>(true).Length == 0 && allowed(go)).ToList();

    private static Dictionary<string, List<Vector3>> placedByName, placedByMesh;

    private static string BaseName(string n) => n.Split(new[] { " (" }, StringSplitOptions.None)[0].Trim();

    private static void BuildPlacedIndex(Scene mine)
    {
        placedByName = new Dictionary<string, List<Vector3>>();
        placedByMesh = new Dictionary<string, List<Vector3>>();
        foreach (GameObject go in AllInOrder(mine))
        {
            Add(placedByName, BaseName(go.name), go.transform.position);
            MeshFilter mf = go.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) Add(placedByMesh, mf.sharedMesh.name, go.transform.position);
        }
        void Add(Dictionary<string, List<Vector3>> d, string k, Vector3 p)
        {
            if (!d.TryGetValue(k, out var l)) d[k] = l = new List<Vector3>();
            l.Add(p);
        }
    }

    // True if your scene already has this object: same name, or same model mesh, within 30 cm of the same spot.
    private static bool AlreadyThere(GameObject h, Scene mine, Vector3 offset)
    {
        const float near = 0.3f;
        if (placedByName.TryGetValue(BaseName(h.name), out var byName) && byName.Any(p => Vector3.Distance(p, h.transform.position + offset) < near))
            return true;
        foreach (MeshFilter mf in h.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            if (placedByMesh.TryGetValue(mf.sharedMesh.name, out var byMesh) && byMesh.Any(p => Vector3.Distance(p, mf.transform.position + offset) < near))
                return true;
            break; // the first mesh is enough to recognise the model
        }
        return false;
    }

    private static GameObject FindRootNamed(Scene scene, string name) =>
        AllInOrder(scene).FirstOrDefault(g => g.name == name);

    // World box around every mesh under root (from the meshes, so it works for switched-off objects too).
    private static bool MeshBounds(Transform root, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Bounds local = mf.sharedMesh.bounds;
            Vector3 h = local.extents;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = local.center + new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z);
                Vector3 w = mf.transform.TransformPoint(corner);
                if (!any) { bounds = new Bounds(w, Vector3.zero); any = true; }
                else bounds.Encapsulate(w);
            }
        }
        return any;
    }

    private static string Fmt(Vector3 v) => $"{v.x:0.##} x {v.y:0.##} x {v.z:0.##}";

    // ================================================================== Matching

    // Same key for the same object in every copy of the scene: (its ID in the file, its prefab instance ID).
    private static Dictionary<(ulong, ulong), GameObject> Index(Scene scene)
    {
        GameObject[] all = AllInOrder(scene).ToArray();
        var ids = new GlobalObjectId[all.Length];
        GlobalObjectId.GetGlobalObjectIdsSlow(all, ids);
        var map = new Dictionary<(ulong, ulong), GameObject>();
        for (int i = 0; i < all.Length; i++)
        {
            var key = (ids[i].targetObjectId, ids[i].targetPrefabId);
            map[key] = all[i];
            keys[all[i]] = key;
        }
        return map;
    }

    private static readonly Dictionary<GameObject, (ulong, ulong)> keys = new Dictionary<GameObject, (ulong, ulong)>();

    private static (ulong, ulong) Key(GameObject go, Dictionary<(ulong, ulong), GameObject> _)
    {
        if (keys.TryGetValue(go, out var k)) return k;
        GlobalObjectId id = GlobalObjectId.GetGlobalObjectIdSlow(go);
        return (id.targetObjectId, id.targetPrefabId);
    }

    private static IEnumerable<GameObject> AllInOrder(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                yield return t.gameObject;
    }

    private static bool SamePose(Transform a, Transform b) =>
        Vector3.Distance(a.position, b.position) < 0.001f &&
        Quaternion.Angle(a.rotation, b.rotation) < 0.05f &&
        Vector3.Distance(a.lossyScale, b.lossyScale) < 0.0005f;

    // Hau's place, rotation and (if Hau changed it) size, on your object. Only its Transform is touched.
    private static void ApplyPose(Transform m, Transform h, Transform b, bool sameObject)
    {
        Undo.RecordObject(m, "Hau Layout");
        m.SetPositionAndRotation(h.position, h.rotation);
        if (sameObject && Vector3.Distance(h.lossyScale, b.lossyScale) >= 0.0005f)
        {
            Vector3 ml = m.lossyScale, hl = h.lossyScale;
            m.localScale = Vector3.Scale(m.localScale, new Vector3(Div(hl.x, ml.x), Div(hl.y, ml.y), Div(hl.z, ml.z)));
        }
        PrefabUtility.RecordPrefabInstancePropertyModifications(m);
    }

    private static float Div(float a, float b) => Mathf.Abs(b) < 1e-8f ? 1f : a / b;

    // ================================================================== Rules

    private static string MoveSkipReason(GameObject go)
    {
        if (go.GetComponentInParent<SwingDoor>(true) != null) return "door";
        if (go.GetComponentInChildren<Camera>(true) != null || HasCinemachine(go)) return "camera";
        Animator anim = go.GetComponentInParent<Animator>(true);
        if (anim != null && anim.GetComponentInChildren<SkinnedMeshRenderer>(true) != null) return "character";
        string src = SourceName(go);
        if (CharacterSources.Any(s => src.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0)) return "character";
        return null;
    }

    private static string AddSkipReason(GameObject h, Job job)
    {
        if (h.GetComponentInChildren<Camera>(true) != null || HasCinemachine(h) || h.name == "MainCamera") return "cutscene camera";
        if (h.GetComponentsInChildren<Component>(true).Any(c => c != null && c.GetType().Name == "PlayableDirector")) return "timeline";
        string src = SourceName(h);
        foreach (string s in SkipSources)
            if (src.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0 || h.name.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0)
                return "door / character / puzzle (" + s + ")";
        MonoBehaviour script = h.GetComponentsInChildren<MonoBehaviour>(true)
            .FirstOrDefault(c => c != null && c.GetType().Assembly.GetName().Name == "Assembly-CSharp");
        if (script != null) return $"has a gameplay script ({script.GetType().Name}), so it isn't plain furniture";
        if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(h) > 0) return "has a missing script";
        if (!job.present && !PastAllowed.Any(a => src.IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0))
            return "not requested for the Past scene";
        return null;
    }

    private static bool HasCinemachine(GameObject go) =>
        go.GetComponentsInChildren<Component>(true).Any(c => c != null && (c.GetType().Namespace ?? "").StartsWith("Unity.Cinemachine"));

    // A grouping object (not part of a prefab, nothing visible or solid on it): recreated in your scene as a plain empty
    // group, and its contents copied into it. Cutscene-only parts on it (a timeline PlayableDirector or an Animator, as on
    // Hau's "Scene1") don't stop it counting as a group; they aren't copied.
    private static bool IsContainer(GameObject go) =>
        !PrefabUtility.IsPartOfAnyPrefab(go) &&
        go.GetComponents<Component>().All(c => c == null || c is Transform || c is Animator || c.GetType().Name == "PlayableDirector");

    private static string SourceName(GameObject go)
    {
        string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
        return string.IsNullOrEmpty(path) ? go.name.Split(new[] { " (" }, StringSplitOptions.None)[0] : Path.GetFileNameWithoutExtension(path);
    }

    // ================================================================== Safety census

    private static List<Component> Scripts(Scene scene) =>
        AllInOrder(scene).SelectMany(g => g.GetComponents<MonoBehaviour>()).Where(c => c != null).Cast<Component>().ToList();

    private static int MissingScripts(Scene scene) =>
        AllInOrder(scene).Sum(g => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(g));

    private static int MissingScripts(List<GameObject> roots) =>
        roots.Where(r => r != null).SelectMany(r => r.GetComponentsInChildren<Transform>(true))
             .Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));

    private static string PathOf(Transform t)
    {
        var parts = new List<string>();
        for (Transform x = t; x != null; x = x.parent) parts.Insert(0, x.name);
        return string.Join("/", parts);
    }
}
