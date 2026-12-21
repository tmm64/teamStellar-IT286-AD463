/*
 * ====================================================================================================
 * NpcColliderSetup.cs  (Editor tool: Tools > NPCs > Make All NPCs Interactable (Both Scenes))
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  The player can only talk to a character when the aim ray hits a solid collider on it (PlayerInteractor then finds
 *  the StoryInteractable on that object or one of its parents). Salvatore has one (the green box); the other
 *  characters didn't, or had one that ended up the wrong size or in the wrong place.
 *  This goes through every character (any prefab from Assets/Prefabs/AssetPrefabs/Characters) in the Present and the
 *  Past scene. If it has no usable solid collider, it adds a Box Collider sized to fit around the character's model,
 *  on the object that holds its StoryInteractable (or the character's top object). Nothing is removed or changed:
 *  scripts, dialogue and existing colliders all stay as they were. Both scenes are saved. A report goes to the Console.
 *  Undo: select the added Box Collider and Remove Component (it is the one listed as an added override).
 * ====================================================================================================
 */

using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class NpcColliderSetup
{
    private const string CharacterFolder = "Assets/Prefabs/AssetPrefabs/Characters/";
    private static readonly string[] Scenes =
    {
        "Assets/Scenes/testingColliders.unity",
        "Assets/Scenes/testingCollidersPastUpdated.unity",
    };

    // For running without opening the editor: Unity -batchmode -executeMethod NpcColliderSetup.RunBatch
    public static void RunBatch() => Run();

    // Also gives a character a box on its top object when its only collider is on an animated part of the model (which
    // can move away from the character while the animation plays). Used for the bartenders (Harry, Jekyll n Hyde).
    private static string forceForPrefab;
    public static void RunBatchBartenders() { forceForPrefab = "PF_BartenderFinal"; try { Run(); } finally { forceForPrefab = null; } }

    [MenuItem("Tools/NPCs/Also Box The Bartenders On Their Top Object (Both Scenes)")]
    private static void RunBartenders() => RunBatchBartenders();

    [MenuItem("Tools/NPCs/Make All NPCs Interactable (Both Scenes)")]
    private static void Run()
    {
        if (Application.isPlaying) { EditorUtility.DisplayDialog("NPC Colliders", "Stop Play mode first.", "OK"); return; }
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string startScene = SceneManager.GetActiveScene().path;

        var report = new StringBuilder("NPC Colliders:\n");
        foreach (string path in Scenes)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) { report.AppendLine($"  (scene {path} not found)"); continue; }
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            report.AppendLine($"  {scene.name}:");
            int added = Process(scene, report);
            if (added > 0) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
        }
        if (!string.IsNullOrEmpty(startScene)) EditorSceneManager.OpenScene(startScene, OpenSceneMode.Single);
        Debug.Log(report.ToString());
    }

    private static int Process(Scene scene, StringBuilder report)
    {
        int added = 0;
        var npcs = new List<GameObject>();
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = t.gameObject;
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(go)) continue;
                string prefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                if (prefab != null && prefab.StartsWith(CharacterFolder)) npcs.Add(go);
            }
        if (npcs.Count == 0) report.AppendLine("    no characters found.");

        foreach (GameObject npc in npcs)
        {
            StoryInteractable story = npc.GetComponentInChildren<StoryInteractable>(true);
            string who = npc.name;
            if (story == null)
                report.AppendLine($"    {who}: ⚠ has no StoryInteractable (no dialogue), so there is nothing to talk to yet. Collider still checked.");

            if (!Measure(npc, out Bounds world)) { report.AppendLine($"    {who}: ⚠ no visible model to measure, skipped."); continue; }

            Collider good = npc.GetComponentsInChildren<Collider>(true).FirstOrDefault(c => Usable(c, npc.transform, world));
            GameObject hostGo = story != null ? story.gameObject : npc;
            bool force = forceForPrefab != null && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(npc).Contains(forceForPrefab)
                         && !hostGo.GetComponents<Collider>().Any(c => c.enabled && !c.isTrigger);
            if (good != null && !force)
            {
                report.AppendLine($"    {who}: already has a usable collider ({Path(good.transform, npc.transform)}), left as it is.");
                continue;
            }

            GameObject host = hostGo;
            BoxCollider box = Undo.AddComponent<BoxCollider>(host);
            Transform ht = host.transform;
            Bounds local = new Bounds(ht.InverseTransformPoint(world.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = world.center + Vector3.Scale(world.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                local.Encapsulate(ht.InverseTransformPoint(c));
            }
            box.center = local.center;
            box.size = new Vector3(Mathf.Abs(local.size.x), Mathf.Abs(local.size.y), Mathf.Abs(local.size.z));
            box.isTrigger = false;
            added++;
            report.AppendLine($"    {who}: ADDED a Box Collider on {Path(ht, npc.transform)} ({world.size.x:0.00} x {world.size.y:0.00} x {world.size.z:0.00} m).");
        }
        return added;
    }

    // The character's model in world space: every mesh under it (also when the character is switched off for now).
    private static bool Measure(GameObject npc, out Bounds world)
    {
        world = default;
        bool any = false;
        foreach (Renderer r in npc.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
            Bounds b;
            if (r.gameObject.activeInHierarchy && r.enabled && r.bounds.size.sqrMagnitude > 0f) b = r.bounds;
            else
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : (mf != null ? mf.sharedMesh : null);
                if (mesh == null) continue;
                b = new Bounds(r.transform.TransformPoint(mesh.bounds.center), Vector3.zero);
                for (int i = 0; i < 8; i++)
                    b.Encapsulate(r.transform.TransformPoint(mesh.bounds.center + Vector3.Scale(mesh.bounds.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            }
            if (!any) { world = b; any = true; } else world.Encapsulate(b);
        }
        return any && world.size.y > 0.05f;
    }

    // A collider counts if it is solid, switched on (with its objects, up to the character), and actually covers a good
    // part of the character (not a tiny or misplaced box).
    private static bool Usable(Collider c, Transform npcRoot, Bounds model)
    {
        if (c == null || !c.enabled || c.isTrigger) return false;
        for (Transform t = c.transform; t != null && t != npcRoot.parent; t = t.parent)
            if (!t.gameObject.activeSelf) return false;
        Bounds b = WorldBounds(c);
        if (b.size.y < model.size.y * 0.4f) return false;
        if (b.size.y > model.size.y * 3f + 1f) return false;
        Bounds overlap = model; overlap.Expand(0.2f);
        return overlap.Intersects(b) && model.Contains(new Vector3(model.center.x, b.center.y, model.center.z));
    }

    private static Bounds WorldBounds(Collider c)
    {
        if (c.gameObject.activeInHierarchy && c.bounds.size.sqrMagnitude > 0f) return c.bounds;
        Vector3 center, size;
        if (c is BoxCollider bx) { center = bx.center; size = bx.size; }
        else if (c is CapsuleCollider cp) { center = cp.center; size = new Vector3(cp.radius * 2, cp.height, cp.radius * 2); }
        else if (c is SphereCollider sp) { center = sp.center; size = Vector3.one * sp.radius * 2; }
        else if (c is MeshCollider mc && mc.sharedMesh != null) { center = mc.sharedMesh.bounds.center; size = mc.sharedMesh.bounds.size; }
        else return new Bounds(c.transform.position, Vector3.zero);
        Bounds b = new Bounds(c.transform.TransformPoint(center), Vector3.zero);
        for (int i = 0; i < 8; i++)
            b.Encapsulate(c.transform.TransformPoint(center + Vector3.Scale(size * 0.5f,
                new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
        return b;
    }

    private static string Path(Transform t, Transform root)
    {
        string p = t.name;
        for (Transform x = t.parent; x != null && x != root.parent; x = x.parent) p = x.name + "/" + p;
        return p;
    }
}
