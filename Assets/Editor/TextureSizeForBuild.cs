/*
 * ====================================================================================================
 * TextureSizeForBuild.cs  (Editor tool: Tools > Build > Shrink Textures For The Built Game)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  The built game was about 2.5 GB, 92% of it textures (634 textures at 2048 x 2048). This gives every texture a
 *  PC & Mac ("Standalone") override with a smaller maximum size: 1024, or 512 for MetallicSmoothness maps (shine and
 *  roughness, where the detail is hardly visible). The image files and the editor's own (Default) settings are not
 *  changed, so the editor still looks the same; only the built game gets the smaller versions. UI sprites, menu art
 *  and textures that are already small are left alone.
 *  To undo: Tools > Build > Remove Shrink Overrides (or untick "Override for PC, Mac & Linux Standalone" on a texture).
 * ====================================================================================================
 */

using System.Linq;
using UnityEditor;
using UnityEngine;

public static class TextureSizeForBuild
{
    const string Platform = "Standalone";
    const int MaxSize = 1024, MaxSizeShine = 512;

    public static void RunBatch() => Shrink();

    [MenuItem("Tools/Build/Shrink Textures For The Built Game")]
    private static void Shrink()
    {
        var paths = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Distinct().ToArray();
        int changed = 0, skipped = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string path in paths)
            {
                if (!(AssetImporter.GetAtPath(path) is TextureImporter imp)) continue;
                // leave UI art alone (sprites, editor GUI, cursors) and anything outside the 3D world
                if (imp.textureType == TextureImporterType.Sprite || imp.textureType == TextureImporterType.GUI ||
                    imp.textureType == TextureImporterType.Cursor || path.Contains("/Ui&Ux/") || path.Contains("/TextMesh Pro/"))
                { skipped++; continue; }
                imp.GetSourceTextureWidthAndHeight(out int w, out int h);
                bool shine = path.Contains("MetallicSmoothness") || path.Contains("_Metallic") || path.Contains("Occlusion") || path.Contains("_AO");
                int cap = shine ? MaxSizeShine : MaxSize;
                if (Mathf.Max(w, h) <= cap && imp.maxTextureSize <= cap) { skipped++; continue; }
                var s = imp.GetPlatformTextureSettings(Platform);
                s.overridden = true;
                s.maxTextureSize = Mathf.Min(cap, imp.maxTextureSize);
                s.format = TextureImporterFormat.Automatic;
                s.textureCompression = imp.textureCompression == TextureImporterCompression.Uncompressed ? TextureImporterCompression.Compressed : imp.textureCompression;
                imp.SetPlatformTextureSettings(s);
                EditorUtility.SetDirty(imp);
                imp.SaveAndReimport();
                changed++;
            }
        }
        finally { AssetDatabase.StopAssetEditing(); AssetDatabase.SaveAssets(); }
        Debug.Log($"SHRINK: {changed} textures now capped for the built game ({MaxSize}, MetallicSmoothness {MaxSizeShine}); {skipped} left as they were (UI or already small).");
    }

    [MenuItem("Tools/Build/Remove Shrink Overrides")]
    private static void Undo()
    {
        int n = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string path in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Distinct())
            {
                if (!(AssetImporter.GetAtPath(path) is TextureImporter imp)) continue;
                var s = imp.GetPlatformTextureSettings(Platform);
                if (!s.overridden) continue;
                s.overridden = false; imp.SetPlatformTextureSettings(s); imp.SaveAndReimport(); n++;
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }
        Debug.Log($"SHRINK: removed the PC & Mac override from {n} textures.");
    }
}
