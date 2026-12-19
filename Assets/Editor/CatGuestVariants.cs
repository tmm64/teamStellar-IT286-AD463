/*
 * ====================================================================================================
 * CatGuestVariants.cs  (Editor tool: Tools > NPCs > Make Cat Guest Variants)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Makes background "guest" cats for populating the scenes, in different colours: one prefab variant of the Evelyn
 *  model (PF_Cat Receptionist 1) or the Eleanor model (PF_Cat Receptionist 2) for every recoloured texture in
 *  Assets/Textures/CatGuests ("CatGuest 1 Navy.png" = model 1, colour scheme Navy). Each gets its own material
 *  (Assets/Materials/CatGuests) and a solid Box Collider fitted around the model so the player can't walk through it.
 *  The prefabs go in Assets/Prefabs/AssetPrefabs/Characters/Guests. They have no dialogue; drag them into a scene.
 *  Evelyn, Eleanor and their prefabs are not changed. Running it again updates what it made before.
 *
 *  Textures named "CatGuest <1 or 2> NEW <Colour>.png" (the newest batch) go in Guests/NEW Guests instead.
 *
 * ADDING ANOTHER COLOUR
 *  Put a new texture in Assets/Textures/CatGuests named "CatGuest <1 or 2> <Colour name>.png" and run it again.
 * ====================================================================================================
 */

using System.IO;
using UnityEditor;
using UnityEngine;

public static class CatGuestVariants
{
    private const string TextureFolder = "Assets/Textures/CatGuests";
    private const string MaterialFolder = "Assets/Materials/CatGuests";
    private const string PrefabFolder = "Assets/Prefabs/AssetPrefabs/Characters/Guests";
    private static readonly string[] BasePrefabs =
    {
        null,
        "Assets/Prefabs/AssetPrefabs/Characters/PF_Cat Receptionist 1.prefab", // Evelyn's model
        "Assets/Prefabs/AssetPrefabs/Characters/PF_Cat Receptionist 2.prefab", // Eleanor's model
    };
    private static readonly string[] BaseMaterials = { null, "Assets/Materials/CatReception1.mat", "Assets/Materials/CatReception2.mat" };

    // For running without opening the editor: Unity -batchmode -executeMethod CatGuestVariants.RunBatch
    public static void RunBatch() => Run();

    [MenuItem("Tools/NPCs/Make Cat Guest Variants")]
    private static void Run()
    {
        Directory.CreateDirectory(MaterialFolder);
        Directory.CreateDirectory(PrefabFolder);
        AssetDatabase.Refresh();

        int made = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TextureFolder }))
        {
            string texPath = AssetDatabase.GUIDToAssetPath(guid);
            string file = Path.GetFileNameWithoutExtension(texPath); // "CatGuest 1 Navy"
            string[] parts = file.Split(new[] { ' ' }, 3);
            if (parts.Length < 3 || parts[0] != "CatGuest" || !int.TryParse(parts[1], out int model) || model < 1 || model > 2)
            { Debug.LogWarning($"Cat Guests: {texPath} isn't named \"CatGuest <1 or 2> <Colour>\", skipped."); continue; }
            string colour = parts[2];
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

            // Material: a copy of the original cat material using the recoloured texture.
            string matPath = $"{MaterialFolder}/CatGuest {model} {colour}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { AssetDatabase.CopyAsset(BaseMaterials[model], matPath); mat = AssetDatabase.LoadAssetAtPath<Material>(matPath); }
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            EditorUtility.SetDirty(mat);

            // Prefab variant of the cat model with that material and a box collider.
            GameObject basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefabs[model]);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
            instance.name = $"PF_Cat Guest {model} - {colour}";
            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
            if (instance.GetComponent<BoxCollider>() == null) FitBox(instance);
            // Colours whose name starts with "NEW" (the latest batch) go in their own folder so they are easy to find.
            string folder = colour.StartsWith("NEW ") ? PrefabFolder + "/NEW Guests" : PrefabFolder;
            Directory.CreateDirectory(folder);
            string prefabPath = $"{folder}/PF_Cat Guest {model} - {colour}.prefab";
            PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            Object.DestroyImmediate(instance);
            made++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"Cat Guests: {made} guest cat prefab(s) are in {PrefabFolder}. Drag them into a scene to place them.");
    }

    private static void FitBox(GameObject go)
    {
        Bounds world = default; bool any = false;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            Bounds b = r.bounds;
            if (b.size.sqrMagnitude <= 0f) continue;
            if (!any) { world = b; any = true; } else world.Encapsulate(b);
        }
        if (!any) return;
        BoxCollider box = go.AddComponent<BoxCollider>();
        Transform t = go.transform;
        Bounds local = new Bounds(t.InverseTransformPoint(world.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
            local.Encapsulate(t.InverseTransformPoint(world.center + Vector3.Scale(world.extents,
                new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
        box.center = local.center;
        box.size = new Vector3(Mathf.Abs(local.size.x), Mathf.Abs(local.size.y), Mathf.Abs(local.size.z));
    }
}
