/*
 * ====================================================================================================
 * ObjectiveAnchorSync.cs  (Editor tool: Tools > Story > Sync Objective Anchors, and automatic on scene save)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Copies every Objective Anchor in a scene into the ObjectiveDatabase asset: that objective's Restart Scene, Restart
 *  Position and Restart Yaw. It runs by itself every time a scene is saved, and can be run by hand from the menu.
 *  It's an editor script (in the Editor folder), so it never ends up in the built game.
 *
 * HOW TO ADD ONTO IT
 *  - To copy more from the anchor (e.g. the camera tilt), add a field to Objective (ObjectiveDatabase.cs) and set it in Sync().
 * ====================================================================================================
 */

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class ObjectiveAnchorSync
{
    // Runs when the editor loads scripts: start listening for scene saves.
    static ObjectiveAnchorSync()
    {
        EditorSceneManager.sceneSaved -= OnSceneSaved;
        EditorSceneManager.sceneSaved += OnSceneSaved;
    }

    private static void OnSceneSaved(Scene scene) => Sync(scene, false);

    [MenuItem("Tools/Story/Sync Objective Anchors")]
    private static void SyncOpenScenes()
    {
        int total = 0;
        for (int i = 0; i < SceneManager.sceneCount; i++) total += Sync(SceneManager.GetSceneAt(i), true);
        if (total == 0) Debug.Log("Objective Anchors: none found in the open scene(s).");
    }

    // Copies this scene's anchors into the database. Returns how many were copied.
    private static int Sync(Scene scene, bool report)
    {
        if (!scene.IsValid() || !scene.isLoaded) return 0;
        ObjectiveDatabase database = ObjectiveDatabase.LoadDefault();
        if (database == null) return 0;

        int count = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (ObjectiveAnchor anchor in root.GetComponentsInChildren<ObjectiveAnchor>(true))
            {
                string id = anchor.objectiveId != null ? anchor.objectiveId.Trim() : "";
                Objective objective = database.FindById(id);
                if (objective == null)
                {
                    Debug.LogWarning($"Objective Anchor '{anchor.name}' in {scene.name}: no objective with the ID '{id}' in the ObjectiveDatabase, so it wasn't used.", anchor);
                    continue;
                }

                Vector3 position = anchor.transform.position;
                float yaw = anchor.transform.eulerAngles.y;
                bool changed = objective.restartScene != scene.name || objective.restartPosition != position || !Mathf.Approximately(objective.restartYaw, yaw);
                if (changed)
                {
                    Undo.RecordObject(database, "Sync Objective Anchor");
                    objective.restartScene = scene.name;
                    objective.restartPosition = position;
                    objective.restartYaw = yaw;
                    EditorUtility.SetDirty(database);
                    Debug.Log($"Objective Anchor: {id} restart point set ({scene.name}, {position}).", anchor);
                }
                else if (report) Debug.Log($"Objective Anchor: {id} restart point already up to date ({scene.name}).", anchor);
                count++;
            }
        if (count > 0) AssetDatabase.SaveAssetIfDirty(database);
        return count;
    }
}
