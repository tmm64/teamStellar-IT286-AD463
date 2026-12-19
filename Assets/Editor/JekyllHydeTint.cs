/*
 * ====================================================================================================
 * JekyllHydeTint.cs  (Editor tool: Tools > NPCs > Give Jekyll n Hyde Their Own Colour)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Jekyll n Hyde and Harry use the same bartender model and the same materials. This makes copies of those
 *  materials (which use the recoloured textures in Assets/Textures/Bartender/JekyllHyde) (in Assets/Materials/JekyllHyde) and puts them on Jekyll n Hyde only, in the Past scene, so they look
 *  slightly different from Harry. Harry, the original materials and every script stay as they are. The scene is saved.
 *
 * CHANGING THE COLOUR LATER
 *  Select a material in Assets/Materials/JekyllHyde and change its Base Map colour (white = no tint). Or change the
 *  tints below and run the menu item again (it updates the copies it already made).
 *  Undo: on Jekyll n Hyde's mesh, set the materials back to Body / Head_Others (or revert that override).
 * ====================================================================================================
 */

using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class JekyllHydeTint
{
    private const string ScenePath = "Assets/Scenes/testingCollidersPastUpdated.unity";
    private const string CharacterName = "Jekyll n Hyde";
    private const string Folder = "Assets/Materials/JekyllHyde";

    // Original material -> tint multiplied over its texture. Jekyll's green and Hyde's teal, kept light so the
    // texture still shows. Materials not listed (the cup, the rag) stay shared with Harry.
    private static readonly Dictionary<string, Color> Tints = new Dictionary<string, Color>
    {
        // White = no tint: the colours now come from recoloured textures (Assets/Textures/Bartender/JekyllHyde: teal-green
        // shirt, dark teal trousers / suspenders / shoes, teal pinstripes and fur spots), already set on the copies.
        { "Assets/Materials/Body.mat",        Color.white }, // clothes and legs
        { "Assets/Materials/Head_Others.mat", Color.white }, // head, ears, suspenders, shoes
    };

    // For running without opening the editor: Unity -batchmode -executeMethod JekyllHydeTint.RunBatch
    public static void RunBatch() => Run();

    [MenuItem("Tools/NPCs/Give Jekyll n Hyde Their Own Colour")]
    private static void Run()
    {
        if (Application.isPlaying) { EditorUtility.DisplayDialog("Jekyll n Hyde Colour", "Stop Play mode first.", "OK"); return; }

        // Make (or update) the tinted copies.
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Materials", "JekyllHyde");
        var swap = new Dictionary<Material, Material>();
        foreach (var pair in Tints)
        {
            Material original = AssetDatabase.LoadAssetAtPath<Material>(pair.Key);
            if (original == null) { Debug.LogWarning($"Jekyll n Hyde Colour: {pair.Key} not found, skipped."); continue; }
            string copyPath = $"{Folder}/{original.name}_JekyllHyde.mat";
            Material copy = AssetDatabase.LoadAssetAtPath<Material>(copyPath);
            if (copy == null)
            {
                AssetDatabase.CopyAsset(pair.Key, copyPath);
                copy = AssetDatabase.LoadAssetAtPath<Material>(copyPath);
            }
            if (copy.HasProperty("_BaseColor")) copy.SetColor("_BaseColor", pair.Value);
            if (copy.HasProperty("_Color")) copy.SetColor("_Color", pair.Value);
            EditorUtility.SetDirty(copy);
            swap[original] = copy;
        }
        AssetDatabase.SaveAssets();

        // Open the Past scene (asking to save the current one first if needed).
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.isLoaded)
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        GameObject jekyll = null;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == CharacterName && PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) { jekyll = t.gameObject; break; }
        if (jekyll == null) { EditorUtility.DisplayDialog("Jekyll n Hyde Colour", $"No \"{CharacterName}\" found in the Past scene.", "OK"); return; }

        int changed = 0;
        foreach (Renderer r in jekyll.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            bool any = false;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && swap.TryGetValue(mats[i], out Material copy)) { mats[i] = copy; any = true; changed++; }
            if (!any) continue;
            Undo.RecordObject(r, "Give Jekyll n Hyde Their Own Colour");
            r.sharedMaterials = mats;
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }

        if (changed > 0) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
        Debug.Log(changed > 0
            ? $"Jekyll n Hyde Colour: {changed} material slot(s) on {CharacterName} now use the tinted copies in {Folder}. Harry is unchanged. Scene saved."
            : $"Jekyll n Hyde Colour: {CharacterName} already uses the tinted materials (their colours were updated).", jekyll);
    }
}
