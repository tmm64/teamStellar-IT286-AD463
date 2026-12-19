/*
 * ====================================================================================================
 * AnimatedCigarBox.cs  (Editor tool: Tools > Models > Use Animated Cigar Box Model / Undo Animated Cigar Box Model)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Gives every cigar box James's newer animated model (CigarBoxAnimation.fbx) instead of the old CigarBox.obj, by
 *  changing the PF_CigarBox prefab itself. The cigar box OBJECT is kept exactly as it is, so every script, collider,
 *  lock and event on it (in the prefab, the room prefabs and both scenes) keeps working and nothing points at a
 *  missing object. It only:
 *   1. adds the animated model as a child, scaled and placed to match the old model (same size, standing on the same spot);
 *   2. switches off the old model's renderers (they stay in the prefab, so this can be undone).
 *  Every scene that uses PF_CigarBox (directly or inside PF_2ndFloor / PF_JoinedLobby) updates by itself.
 *
 * HOW TO USE IT
 *  Tools > Models > Use Animated Cigar Box Model. A backup of the prefab goes in SceneBackups/ first.
 *  Tools > Models > Undo Animated Cigar Box Model puts the old model back.
 *  The model imports with an Animator but no controller: to play its "Take 001" animation (the lid), give the Animator a
 *  controller with that clip, or trigger it from the cigar box's events.
 * ====================================================================================================
 */

using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class AnimatedCigarBox
{
    private const string PrefabPath = "Assets/Prefabs/AssetPrefabs/Props/PF_CigarBox.prefab";
    private const string OldModelPath = "Assets/James/TestAssets/PreProps/CigarBox.obj";
    private const string NewModelPath = "Assets/James/TestAssets/PreProps/CigarBoxAnimation.fbx";
    private const string ChildName = "CigarBox (animated model)";

    [MenuItem("Tools/Models/Use Animated Cigar Box Model")]
    internal static void Apply()
    {
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(NewModelPath);
        if (model == null) { Debug.LogError("Animated Cigar Box: model not found: " + NewModelPath); return; }
        Backup();

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            if (root.transform.Find(ChildName) != null) { Debug.Log("Animated Cigar Box: already using the animated model."); return; }

            Renderer[] oldRenderers = OldRenderers(root);
            if (oldRenderers.Length == 0 || !Bounds(oldRenderers, out Bounds oldB))
            {
                Debug.LogError("Animated Cigar Box: couldn't find the old model's meshes in PF_CigarBox; nothing changed.");
                return;
            }

            var child = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            child.name = ChildName;
            child.transform.localPosition = Vector3.zero;
            child.transform.localRotation = Quaternion.identity;
            child.transform.localScale = Vector3.one;

            Renderer[] newRenderers = child.GetComponentsInChildren<Renderer>(true);
            Bounds(newRenderers, out Bounds newB);
            float factor = newB.size.magnitude > 1e-6f ? oldB.size.magnitude / newB.size.magnitude : 1f;
            child.transform.localScale *= factor;
            Bounds(newRenderers, out newB);
            child.transform.position += new Vector3(oldB.center.x - newB.center.x, oldB.min.y - newB.min.y, oldB.center.z - newB.center.z);
            Bounds(newRenderers, out newB);

            foreach (Renderer r in oldRenderers) r.enabled = false;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log($"Animated Cigar Box: PF_CigarBox now uses CigarBoxAnimation.fbx (scaled x{factor:0.###}). " +
                      $"Old model {Fmt(oldB.size)}, new model {Fmt(newB.size)}. {oldRenderers.Length} old renderer(s) switched off. " +
                      "Every cigar box in both scenes updates automatically; their scripts, colliders and events are unchanged.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    [MenuItem("Tools/Models/Undo Animated Cigar Box Model")]
    private static void Undo()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Transform child = root.transform.Find(ChildName);
            if (child == null) { Debug.Log("Animated Cigar Box: the animated model isn't in PF_CigarBox; nothing to undo."); return; }
            Backup();
            UnityEngine.Object.DestroyImmediate(child.gameObject);
            foreach (Renderer r in OldRenderers(root)) r.enabled = true;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log("Animated Cigar Box: PF_CigarBox is back to the old CigarBox.obj model.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // ================================================================== Past cigar box opening

    private const string PastScene = "Assets/Scenes/testingCollidersPastUpdated.unity";

    [MenuItem("Tools/Models/Set Up Past Cigar Box Opening")]
    private static void SetUpPastOpening()
    {
        if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        // The animated model has to be in PF_CigarBox first.
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PrefabPath);
        bool hasModel = prefabRoot.transform.Find(ChildName) != null;
        PrefabUtility.UnloadPrefabContents(prefabRoot);
        if (!hasModel) Apply();

        UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(PastScene);
        if (!scene.IsValid() || !scene.isLoaded)
            scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(PastScene, UnityEditor.SceneManagement.OpenSceneMode.Additive);

        // The lobby cigar box: the one whose StoryInteractable has the "unlock-cigarbox" event.
        Transform interactable = null;
        foreach (GameObject r in scene.GetRootGameObjects())
            foreach (StoryInteractable s in r.GetComponentsInChildren<StoryInteractable>(true))
                if (s.additionalEvents != null && s.additionalEvents.Any(e => e != null && e.eventId == "unlock-cigarbox")) { interactable = s.transform; break; }
        if (interactable == null) { Debug.LogError("Cigar Box Opening: couldn't find the cigar box with the 'unlock-cigarbox' event in the Past scene."); return; }

        Transform box = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .Where(t => t.Find(ChildName) != null)
            .OrderBy(t => Vector3.Distance(t.position, interactable.position)).FirstOrDefault();
        if (box == null) { Debug.LogError("Cigar Box Opening: the Past cigar box doesn't have the animated model yet. Run Use Animated Cigar Box Model first."); return; }

        Transform model = box.Find(ChildName);
        Transform lid = FindDeep(model, "polySurface5"), cover = FindDeep(model, "pCube2"), body = FindDeep(model, "polySurface4");
        if (lid == null || cover == null || body == null) { Debug.LogError("Cigar Box Opening: couldn't find the lid (polySurface5), compartment (pCube2) or body (polySurface4)."); return; }

        CigarBoxOpener opener = box.GetComponent<CigarBoxOpener>();
        if (opener == null) opener = UnityEditor.Undo.AddComponent<CigarBoxOpener>(box.gameObject);
        UnityEditor.Undo.RecordObject(opener, "Cigar Box Opening");
        opener.lid = lid;
        opener.compartment = cover;

        // Lid: Rotation Z 90 (closed) -> 0 (open). Compartment: Rotation X 0 (closed) -> -45 (open).
        // The other two axes stay as the model has them.
        Vector3 lr = WrapAngles(lid.localEulerAngles), cr = WrapAngles(cover.localEulerAngles);
        opener.lidClosedRotation = new Vector3(lr.x, lr.y, 90f);
        opener.lidOpenRotation = new Vector3(lr.x, lr.y, 0f);
        opener.compartmentClosedRotation = new Vector3(0f, cr.y, cr.z);
        opener.compartmentOpenRotation = new Vector3(-45f, cr.y, cr.z);

        EditorUtility.SetDirty(opener);
        PrefabUtility.RecordPrefabInstancePropertyModifications(opener);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = box.gameObject;
        Debug.Log($"Cigar Box Opening: set up on {box.name} in the Past scene. Lid Rotation {opener.lidClosedRotation} -> {opener.lidOpenRotation} " +
                  $"on {opener.lidOpenFlag}; compartment Rotation {opener.compartmentClosedRotation} -> {opener.compartmentOpenRotation} " +
                  $"on {opener.compartmentOpenFlag}. Save the scene, then press Play to check.", box);
    }

    // Inspector-style angles (-180..180) instead of 0..360.
    private static Vector3 WrapAngles(Vector3 e) =>
        new Vector3(Mathf.DeltaAngle(0f, e.x), Mathf.DeltaAngle(0f, e.y), Mathf.DeltaAngle(0f, e.z));

    private static Bounds LocalBounds(Transform space, Transform part)
    {
        MeshFilter mf = part.GetComponent<MeshFilter>();
        Bounds local = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.zero);
        Bounds b = default;
        bool any = false;
        Vector3 e = local.extents;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = local.center + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
            Vector3 p = space.InverseTransformPoint(part.TransformPoint(corner));
            if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
        }
        return b;
    }

    private static Transform FindDeep(Transform root, string name) =>
        root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

    // The renderers that come from the old CigarBox.obj (not from anything else added to the prefab).
    private static Renderer[] OldRenderers(GameObject root) =>
        root.GetComponentsInChildren<Renderer>(true).Where(r =>
        {
            Renderer src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(r);
            return src != null && AssetDatabase.GetAssetPath(src) == OldModelPath;
        }).ToArray();

    private static bool Bounds(Renderer[] renderers, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (Renderer r in renderers)
        {
            Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh == null) continue;
            Bounds local = mesh.bounds;
            Vector3 e = local.extents;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = local.center + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                Vector3 w = r.transform.TransformPoint(corner);
                if (!any) { bounds = new Bounds(w, Vector3.zero); any = true; }
                else bounds.Encapsulate(w);
            }
        }
        return any;
    }

    private static void Backup()
    {
        string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "SceneBackups",
            "cigarbox-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        Directory.CreateDirectory(folder);
        File.Copy(PrefabPath, Path.Combine(folder, Path.GetFileName(PrefabPath)), true);
    }

    private static string Fmt(Vector3 v) => $"{v.x:0.###} x {v.y:0.###} x {v.z:0.###}";
}
