using UnityEngine;
using UnityEditor;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public class AutoMaterialConfigurator : EditorWindow
{
    [Serializable]
    private class TextureFolderEntry
    {
        public DefaultAsset folder;
    }

    private enum TextureMapType
    {
        Unknown,
        BaseColor,
        Normal,
        Metallic,
        Roughness,
        Height,
        MetallicSmoothness
    }

    private class TextureSet
    {
        public string originalName;
        public string normalizedName;

        public Texture2D baseColor;
        public Texture2D normal;
        public Texture2D metallic;
        public Texture2D roughness;
        public Texture2D height;
        public Texture2D metallicSmoothness;

        public bool wasUsed;
    }

    private class MaterialMatch
    {
        public Material material;
        public TextureSet textureSet;
        public float confidence;
        public bool approved;
        public bool expanded;
    }

    private DefaultAsset materialFolder;
    private DefaultAsset generatedTextureFolder;

    [SerializeField]
    private List<TextureFolderEntry> textureFolders =
        new List<TextureFolderEntry>();

    private readonly List<MaterialMatch> matches =
        new List<MaterialMatch>();

    private List<TextureSet> scannedTextureSets =
        new List<TextureSet>();

    private Vector2 scrollPosition;

    private const float AutoApproveThreshold = 0.90f;
    private const float ReviewThreshold = 0.70f;

    [MenuItem("Tools/James/Auto Material Configurator")]
    public static void ShowWindow()
    {
        AutoMaterialConfigurator window =
            GetWindow<AutoMaterialConfigurator>();

        window.titleContent =
            new GUIContent("Auto Materials");

        window.minSize =
            new Vector2(570, 600);
    }

    private void OnGUI()
    {
        GUILayout.Space(8);

        EditorGUILayout.LabelField(
            "AUTO MATERIAL CONFIGURATOR",
            EditorStyles.boldLabel
        );

        EditorGUILayout.HelpBox(
            "Converts approved extracted materials to URP/Lit and assigns matching texture maps. " +
            "Original source textures are preserved.",
            MessageType.Info
        );

        GUILayout.Space(10);

        DrawMaterialFolder();

        GUILayout.Space(10);

        DrawTextureFolders();

        GUILayout.Space(10);

        DrawGeneratedTextureFolder();

        GUILayout.Space(15);

        GUI.enabled =
            materialFolder != null &&
            textureFolders.Any(
                x => x.folder != null
            );

        if (GUILayout.Button(
            "SCAN MATERIALS",
            GUILayout.Height(32)))
        {
            Scan();
        }

        GUI.enabled = true;

        GUILayout.Space(15);

        if (matches.Count > 0)
        {
            DrawResults();
        }
    }

    // =========================================================
    // UI
    // =========================================================

    private void DrawMaterialFolder()
    {
        EditorGUILayout.LabelField(
            "Extracted Material Folder",
            EditorStyles.boldLabel
        );

        materialFolder =
            (DefaultAsset)EditorGUILayout.ObjectField(
                materialFolder,
                typeof(DefaultAsset),
                false
            );
    }

    private void DrawTextureFolders()
    {
        EditorGUILayout.LabelField(
            "Texture Folders",
            EditorStyles.boldLabel
        );

        for (int i = 0;
            i < textureFolders.Count;
            i++)
        {
            EditorGUILayout.BeginHorizontal();

            textureFolders[i].folder =
                (DefaultAsset)EditorGUILayout.ObjectField(
                    textureFolders[i].folder,
                    typeof(DefaultAsset),
                    false
                );

            if (GUILayout.Button(
                "-",
                GUILayout.Width(30)))
            {
                textureFolders.RemoveAt(i);
                i--;
            }

            EditorGUILayout.EndHorizontal();
        }

        if (GUILayout.Button(
            "+ Add Texture Folder"))
        {
            textureFolders.Add(
                new TextureFolderEntry()
            );
        }
    }

    private void DrawGeneratedTextureFolder()
    {
        EditorGUILayout.LabelField(
            "Generated Texture Folder",
            EditorStyles.boldLabel
        );

        generatedTextureFolder =
            (DefaultAsset)EditorGUILayout.ObjectField(
                generatedTextureFolder,
                typeof(DefaultAsset),
                false
            );

        EditorGUILayout.HelpBox(
            "Generated Metallic/Smoothness maps are stored here. " +
            "Source textures are never overwritten.",
            MessageType.None
        );
    }

    // =========================================================
    // SCANNING
    // =========================================================

    private void Scan()
    {
        matches.Clear();

        string materialPath =
            AssetDatabase.GetAssetPath(
                materialFolder
            );

        if (!AssetDatabase.IsValidFolder(
            materialPath))
        {
            Debug.LogError(
                "Invalid material folder."
            );

            return;
        }

        List<Material> materials =
            FindMaterials(materialPath);

        scannedTextureSets =
            FindTextureSets();

        foreach (TextureSet set
            in scannedTextureSets)
        {
            set.wasUsed = false;
        }

        foreach (Material material
            in materials)
        {
            matches.Add(
                FindBestMatch(
                    material,
                    scannedTextureSets
                )
            );
        }

        matches.Sort(
            (a, b) =>
                b.confidence.CompareTo(
                    a.confidence
                )
        );

        Repaint();
    }

    private List<Material> FindMaterials(
        string folderPath)
    {
        List<Material> materials =
            new List<Material>();

        string[] guids =
            AssetDatabase.FindAssets(
                "t:Material",
                new[] { folderPath }
            );

        foreach (string guid in guids)
        {
            string path =
                AssetDatabase.GUIDToAssetPath(
                    guid
                );

            Material material =
                AssetDatabase.LoadAssetAtPath
                <Material>(path);

            if (material != null)
            {
                materials.Add(material);
            }
        }

        return materials;
    }

    private List<TextureSet> FindTextureSets()
    {
        Dictionary<string, TextureSet> sets =
            new Dictionary<string, TextureSet>();

        foreach (TextureFolderEntry folderEntry
            in textureFolders)
        {
            if (folderEntry.folder == null)
            {
                continue;
            }

            string folderPath =
                AssetDatabase.GetAssetPath(
                    folderEntry.folder
                );

            if (!AssetDatabase.IsValidFolder(
                folderPath))
            {
                continue;
            }

            string[] guids =
                AssetDatabase.FindAssets(
                    "t:Texture2D",
                    new[] { folderPath }
                );

            foreach (string guid in guids)
            {
                string path =
                    AssetDatabase.GUIDToAssetPath(
                        guid
                    );

                Texture2D texture =
                    AssetDatabase.LoadAssetAtPath
                    <Texture2D>(path);

                if (texture == null)
                {
                    continue;
                }

                TextureMapType type =
                    DetermineMapType(
                        texture.name
                    );

                if (type ==
                    TextureMapType.Unknown)
                {
                    continue;
                }

                string baseName =
                    RemoveTextureSuffix(
                        texture.name
                    );

                string normalized =
                    NormalizeName(
                        baseName
                    );

                if (!sets.ContainsKey(
                    normalized))
                {
                    sets.Add(
                        normalized,
                        new TextureSet
                        {
                            originalName =
                                baseName,

                            normalizedName =
                                normalized
                        }
                    );
                }

                TextureSet set =
                    sets[normalized];

                switch (type)
                {
                    case TextureMapType.BaseColor:

                        set.baseColor =
                            texture;

                        break;

                    case TextureMapType.Normal:

                        set.normal =
                            texture;

                        break;

                    case TextureMapType.Metallic:

                        set.metallic =
                            texture;

                        break;

                    case TextureMapType.Roughness:

                        set.roughness =
                            texture;

                        break;

                    case TextureMapType.Height:

                        set.height =
                            texture;

                        break;

                    case TextureMapType
                        .MetallicSmoothness:

                        set.metallicSmoothness =
                            texture;

                        break;
                }
            }
        }

        return sets.Values.ToList();
    }

    // =========================================================
    // TEXTURE IDENTIFICATION
    // =========================================================

    private TextureMapType DetermineMapType(
        string textureName)
    {
        string name =
            textureName.ToLowerInvariant();

        if (name.Contains(
            "metallicsmoothness"))
        {
            return TextureMapType
                .MetallicSmoothness;
        }

        if (name.Contains(
            "albedotransparency"))
        {
            return TextureMapType
                .BaseColor;
        }

        if (name.EndsWith(
                "_basecolor") ||
            name.EndsWith(
                "_base_color") ||
            name.EndsWith(
                "_albedo"))
        {
            return TextureMapType
                .BaseColor;
        }

        if (name.EndsWith(
            "_normal"))
        {
            return TextureMapType.Normal;
        }

        if (name.EndsWith(
            "_metallic"))
        {
            return TextureMapType.Metallic;
        }

        if (name.EndsWith(
            "_roughness"))
        {
            return TextureMapType.Roughness;
        }

        if (name.EndsWith(
            "_height"))
        {
            return TextureMapType.Height;
        }

        return TextureMapType.Unknown;
    }

    private string RemoveTextureSuffix(
        string textureName)
    {
        string[] suffixes =
        {
            "_AlbedoTransparency",
            "_MetallicSmoothness",
            "_BaseColor",
            "_Base_Color",
            "_Albedo",
            "_Roughness",
            "_Metallic",
            "_Normal",
            "_Height"
        };

        foreach (string suffix
            in suffixes)
        {
            if (textureName.EndsWith(
                suffix,
                StringComparison
                    .OrdinalIgnoreCase))
            {
                return textureName.Substring(
                    0,
                    textureName.Length -
                    suffix.Length
                );
            }
        }

        return textureName;
    }

    // =========================================================
    // MATCHING
    // =========================================================

    private MaterialMatch FindBestMatch(
        Material material,
        List<TextureSet> textureSets)
    {
        TextureSet bestSet = null;
        float bestScore = 0f;

        string materialName =
            NormalizeName(
                material.name
            );

        foreach (TextureSet set
            in textureSets)
        {
            float score =
                CalculateMatchScore(
                    materialName,
                    set.normalizedName
                );

            if (score > bestScore)
            {
                bestScore = score;
                bestSet = set;
            }
        }

        return new MaterialMatch
        {
            material = material,
            textureSet = bestSet,
            confidence = bestScore,

            approved =
                bestScore >=
                AutoApproveThreshold
        };
    }

    private float CalculateMatchScore(
        string materialName,
        string textureName)
    {
        if (materialName ==
            textureName)
        {
            return 1f;
        }

        if (textureName.Contains(
                materialName) ||
            materialName.Contains(
                textureName))
        {
            int shorter =
                Mathf.Min(
                    materialName.Length,
                    textureName.Length
                );

            int longer =
                Mathf.Max(
                    materialName.Length,
                    textureName.Length
                );

            float ratio =
                (float)shorter /
                longer;

            return Mathf.Lerp(
                0.90f,
                0.98f,
                ratio
            );
        }

        return Similarity(
            materialName,
            textureName
        );
    }

    private string NormalizeName(
        string input)
    {
        if (string.IsNullOrEmpty(
            input))
        {
            return "";
        }

        return input
            .ToLowerInvariant()
            .Replace(" ", "")
            .Replace("_", "")
            .Replace("-", "")
            .Replace(".", "");
    }

    private float Similarity(
        string a,
        string b)
    {
        if (string.IsNullOrEmpty(a) ||
            string.IsNullOrEmpty(b))
        {
            return 0f;
        }

        int distance =
            LevenshteinDistance(
                a,
                b
            );

        int maxLength =
            Mathf.Max(
                a.Length,
                b.Length
            );

        return 1f -
            ((float)distance /
             maxLength);
    }

    private int LevenshteinDistance(
        string a,
        string b)
    {
        int[,] matrix =
            new int[
                a.Length + 1,
                b.Length + 1
            ];

        for (int i = 0;
            i <= a.Length;
            i++)
        {
            matrix[i, 0] = i;
        }

        for (int j = 0;
            j <= b.Length;
            j++)
        {
            matrix[0, j] = j;
        }

        for (int i = 1;
            i <= a.Length;
            i++)
        {
            for (int j = 1;
                j <= b.Length;
                j++)
            {
                int cost =
                    a[i - 1] ==
                    b[j - 1]
                    ? 0
                    : 1;

                matrix[i, j] =
                    Mathf.Min(
                        Mathf.Min(
                            matrix[i - 1, j] + 1,
                            matrix[i, j - 1] + 1
                        ),
                        matrix[
                            i - 1,
                            j - 1
                        ] + cost
                    );
            }
        }

        return matrix[
            a.Length,
            b.Length
        ];
    }

    // =========================================================
    // RESULTS UI
    // =========================================================

    private void DrawResults()
    {
        int approved =
            matches.Count(
                x => x.approved
            );

        int review =
            matches.Count(
                x =>
                    !x.approved &&
                    x.confidence >=
                    ReviewThreshold
            );

        int unmatched =
            matches.Count(
                x =>
                    x.confidence <
                    ReviewThreshold
            );

        HashSet<TextureSet>
            currentlyMatched =
                new HashSet<TextureSet>(
                    matches
                        .Where(
                            x =>
                                x.approved &&
                                x.textureSet != null
                        )
                        .Select(
                            x => x.textureSet
                        )
                );

        List<TextureSet>
            currentlyUnused =
                scannedTextureSets
                    .Where(
                        set =>
                            !currentlyMatched
                                .Contains(set)
                    )
                    .ToList();

        EditorGUILayout.LabelField(
            "MATCH RESULTS",
            EditorStyles.boldLabel
        );

        EditorGUILayout.LabelField(
            $"Materials Found: {matches.Count}"
        );

        EditorGUILayout.LabelField(
            $"Approved Materials: {approved}"
        );

        EditorGUILayout.LabelField(
            $"Texture Sets Found: " +
            $"{scannedTextureSets.Count}"
        );

        EditorGUILayout.LabelField(
            $"Texture Sets Matched: " +
            $"{currentlyMatched.Count}"
        );

        EditorGUILayout.LabelField(
            $"Texture Sets Unused: " +
            $"{currentlyUnused.Count}"
        );

        EditorGUILayout.LabelField(
            $"Needs Review: {review}"
        );

        EditorGUILayout.LabelField(
            $"Unmatched Materials: {unmatched}"
        );

        // Show unused texture sets before configuring.
        if (currentlyUnused.Count > 0)
        {
            GUILayout.Space(8);

            EditorGUILayout.HelpBox(
                "Unused Texture Sets:\n" +
                string.Join(
                    "\n",
                    currentlyUnused.Select(
                        set =>
                            "• " +
                            set.originalName
                    )
                ),
                MessageType.Warning
            );
        }

        GUILayout.Space(8);

        scrollPosition =
            EditorGUILayout.BeginScrollView(
                scrollPosition,
                GUILayout.Height(300)
            );

        foreach (MaterialMatch match
            in matches)
        {
            DrawMatch(match);
        }

        EditorGUILayout.EndScrollView();

        GUILayout.Space(10);

        GUI.enabled =
            generatedTextureFolder != null;

        if (GUILayout.Button(
            "CONFIGURE APPROVED MATERIALS",
            GUILayout.Height(36)))
        {
            ConfigureApprovedMaterials();
        }

        GUI.enabled = true;

        if (generatedTextureFolder == null)
        {
            EditorGUILayout.HelpBox(
                "Select a Generated Texture Folder before configuring.",
                MessageType.Warning
            );
        }
    }

    private void DrawMatch(
        MaterialMatch match)
    {
        EditorGUILayout.BeginVertical(
            "box"
        );

        EditorGUILayout.BeginHorizontal();

        match.approved =
            EditorGUILayout.Toggle(
                match.approved,
                GUILayout.Width(20)
            );

        match.expanded =
            EditorGUILayout.Foldout(
                match.expanded,
                match.material.name,
                true
            );

        GUILayout.FlexibleSpace();

        EditorGUILayout.LabelField(
            Mathf.RoundToInt(
                match.confidence *
                100f
            ) + "%",
            EditorStyles.boldLabel,
            GUILayout.Width(45)
        );

        EditorGUILayout.EndHorizontal();

        if (match.textureSet != null)
        {
            EditorGUILayout.LabelField(
                "→ " +
                match.textureSet
                    .originalName
            );
        }
        else
        {
            EditorGUILayout.LabelField(
                "→ No Match"
            );
        }

        if (match.expanded &&
            match.textureSet != null)
        {
            TextureSet set =
                match.textureSet;

            EditorGUI.indentLevel++;

            DrawMapStatus(
                "Base Color",
                set.baseColor
            );

            DrawMapStatus(
                "Normal",
                set.normal
            );

            DrawMapStatus(
                "Metallic",
                set.metallic
            );

            DrawMapStatus(
                "Metallic / Smoothness",
                set.metallicSmoothness
            );

            DrawMapStatus(
                "Roughness",
                set.roughness
            );

            DrawMapStatus(
                "Height",
                set.height
            );

            EditorGUI.indentLevel--;
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawMapStatus(
        string label,
        Texture2D texture)
    {
        EditorGUILayout.LabelField(
            texture != null
                ? $"✓ {label}: " +
                  $"{texture.name}"
                : $"○ {label}"
        );
    }

    // =========================================================
    // CONFIGURATION
    // =========================================================

    private void ConfigureApprovedMaterials()
    {
        string generatedPath =
            AssetDatabase.GetAssetPath(
                generatedTextureFolder
            );

        if (!AssetDatabase.IsValidFolder(
            generatedPath))
        {
            EditorUtility.DisplayDialog(
                "Invalid Folder",
                "Select a valid Generated Texture Folder.",
                "OK"
            );

            return;
        }

        Shader urpLit =
            Shader.Find(
                "Universal Render Pipeline/Lit"
            );

        if (urpLit == null)
        {
            EditorUtility.DisplayDialog(
                "URP/Lit Not Found",
                "The Universal Render Pipeline/Lit shader could not be found.",
                "OK"
            );

            return;
        }

        foreach (TextureSet set
            in scannedTextureSets)
        {
            set.wasUsed = false;
        }

        int configuredMaterials = 0;
        int convertedToURP = 0;
        int generatedPackedMaps = 0;
        int existingPackedMaps = 0;
        int individualMapsApplied = 0;
        int errors = 0;

        HashSet<TextureSet> usedSets =
            new HashSet<TextureSet>();

        try
        {
            foreach (MaterialMatch match
                in matches)
            {
                if (!match.approved ||
                    match.textureSet == null)
                {
                    continue;
                }

                try
                {
                    Undo.RecordObject(
                        match.material,
                        "Auto Configure Material"
                    );

                    if (match.material.shader !=
                        urpLit)
                    {
                        match.material.shader =
                            urpLit;

                        convertedToURP++;
                    }

                    // Set our desired default values.
                    if (match.material.HasProperty(
                        "_Smoothness"))
                    {
                        match.material.SetFloat(
                            "_Smoothness",
                            0.5f
                        );
                    }

                    int mapsApplied = 0;

                    bool generatedPacked =
                        ConfigureURPMaterial(
                            match.material,
                            match.textureSet,
                            generatedPath,
                            ref mapsApplied
                        );

                    individualMapsApplied +=
                        mapsApplied;

                    if (generatedPacked)
                    {
                        generatedPackedMaps++;
                    }

                    if (match.textureSet
                        .metallicSmoothness != null)
                    {
                        existingPackedMaps++;
                    }

                    match.textureSet.wasUsed =
                        true;

                    usedSets.Add(
                        match.textureSet
                    );

                    EditorUtility.SetDirty(
                        match.material
                    );

                    configuredMaterials++;
                }
                catch (Exception exception)
                {
                    errors++;

                    Debug.LogError(
                        "Material configuration failed for " +
                        match.material.name +
                        ": " +
                        exception.Message
                    );
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        List<TextureSet> unusedSets =
            scannedTextureSets
                .Where(
                    set =>
                        !usedSets.Contains(set)
                )
                .ToList();

        int unusedTextureSets =
            unusedSets.Count;

        int approvedWithoutSet =
            matches.Count(
                x =>
                    x.approved &&
                    x.textureSet == null
            );

        string unusedSetNames = "";

        if (unusedSets.Count > 0)
        {
            unusedSetNames =
                "\n\nUNUSED TEXTURE SETS:\n" +
                string.Join(
                    "\n",
                    unusedSets.Select(
                        set =>
                            "• " +
                            set.originalName
                    )
                );
        }

        string summary =
            "AUTO MATERIAL CONFIGURATOR COMPLETE\n\n" +

            $"Materials Configured: " +
            $"{configuredMaterials}\n" +

            $"Converted to URP/Lit: " +
            $"{convertedToURP}\n\n" +

            $"Texture Sets Found: " +
            $"{scannedTextureSets.Count}\n" +

            $"Texture Sets Applied: " +
            $"{usedSets.Count}\n" +

            $"Texture Sets Unused: " +
            $"{unusedTextureSets}\n\n" +

            $"Individual Maps Applied: " +
            $"{individualMapsApplied}\n" +

            $"Generated Metallic/Smoothness: " +
            $"{generatedPackedMaps}\n" +

            $"Existing Metallic/Smoothness: " +
            $"{existingPackedMaps}\n\n" +

            $"Approved Without Texture Set: " +
            $"{approvedWithoutSet}\n" +

            $"Errors: {errors}" +

            unusedSetNames;

        Debug.Log(summary);

        EditorUtility.DisplayDialog(
            "Material Configuration Complete",
            summary,
            "OK"
        );
    }

    private bool ConfigureURPMaterial(
        Material material,
        TextureSet set,
        string generatedPath,
        ref int mapsApplied)
    {
        bool generatedPacked = false;

        // -----------------------------------------------------
        // BASE MAP
        // -----------------------------------------------------

        if (set.baseColor != null)
        {
            ConfigureTextureImporter(
                set.baseColor,
                true,
                false,
                false
            );

            if (material.HasProperty(
                "_BaseMap"))
            {
                material.SetTexture(
                    "_BaseMap",
                    set.baseColor
                );

                mapsApplied++;
            }

            if (material.HasProperty(
                "_BaseColor"))
            {
                material.SetColor(
                    "_BaseColor",
                    Color.white
                );
            }
        }

        // -----------------------------------------------------
        // NORMAL
        // -----------------------------------------------------

        if (set.normal != null)
        {
            ConfigureTextureImporter(
                set.normal,
                false,
                true,
                false
            );

            if (material.HasProperty(
                "_BumpMap"))
            {
                material.SetTexture(
                    "_BumpMap",
                    set.normal
                );

                mapsApplied++;
            }

            if (material.HasProperty(
                "_BumpScale"))
            {
                material.SetFloat(
                    "_BumpScale",
                    1f
                );
            }

            material.EnableKeyword(
                "_NORMALMAP"
            );
        }

        // -----------------------------------------------------
        // EXISTING METALLIC + SMOOTHNESS
        // -----------------------------------------------------

        if (set.metallicSmoothness != null)
        {
            ConfigureTextureImporter(
                set.metallicSmoothness,
                false,
                false,
                true
            );

            AssignMetallicMap(
                material,
                set.metallicSmoothness
            );

            mapsApplied++;
        }

        // -----------------------------------------------------
        // SEPARATE METALLIC + ROUGHNESS
        // -----------------------------------------------------

        else if (
            set.metallic != null &&
            set.roughness != null)
        {
            Texture2D packed =
                CreateMetallicSmoothnessMap(
                    set,
                    generatedPath
                );

            if (packed != null)
            {
                AssignMetallicMap(
                    material,
                    packed
                );

                mapsApplied++;
                generatedPacked = true;
            }
        }

        // -----------------------------------------------------
        // ONLY METALLIC EXISTS
        // -----------------------------------------------------

        else if (set.metallic != null)
        {
            ConfigureTextureImporter(
                set.metallic,
                false,
                false,
                false
            );

            if (material.HasProperty(
                "_MetallicGlossMap"))
            {
                material.SetTexture(
                    "_MetallicGlossMap",
                    set.metallic
                );

                mapsApplied++;
            }

            if (material.HasProperty(
                "_Metallic"))
            {
                material.SetFloat(
                    "_Metallic",
                    1f
                );
            }

            if (material.HasProperty(
                "_Smoothness"))
            {
                material.SetFloat(
                    "_Smoothness",
                    0.5f
                );
            }

            material.EnableKeyword(
                "_METALLICSPECGLOSSMAP"
            );
        }

        // -----------------------------------------------------
        // HEIGHT
        // -----------------------------------------------------

        if (set.height != null)
        {
            ConfigureTextureImporter(
                set.height,
                false,
                false,
                false
            );

            if (material.HasProperty(
                "_ParallaxMap"))
            {
                material.SetTexture(
                    "_ParallaxMap",
                    set.height
                );

                mapsApplied++;
            }
        }

        return generatedPacked;
    }

    // =========================================================
    // METALLIC + ROUGHNESS PACKING
    // =========================================================

    private Texture2D CreateMetallicSmoothnessMap(
        TextureSet set,
        string generatedFolder)
    {
        Texture2D metallic =
            set.metallic;

        Texture2D roughness =
            set.roughness;

        if (metallic == null ||
            roughness == null)
        {
            return null;
        }

        MakeTextureReadable(
            metallic
        );

        MakeTextureReadable(
            roughness
        );

        int width =
            metallic.width;

        int height =
            metallic.height;

        Texture2D readableRoughness =
            roughness;

        Texture2D resizedRoughness =
            null;

        if (roughness.width != width ||
            roughness.height != height)
        {
            resizedRoughness =
                ResizeTexture(
                    roughness,
                    width,
                    height
                );

            readableRoughness =
                resizedRoughness;
        }

        Color[] metallicPixels =
            metallic.GetPixels();

        Color[] roughnessPixels =
            readableRoughness
                .GetPixels();

        Color[] packedPixels =
            new Color[
                metallicPixels.Length
            ];

        for (int i = 0;
            i < packedPixels.Length;
            i++)
        {
            float metallicValue =
                metallicPixels[i].r;

            float roughnessValue =
                roughnessPixels[i].r;

            // Unity expects smoothness.
            // Smoothness is the inverse of roughness.
            float smoothness =
                1f -
                roughnessValue;

            packedPixels[i] =
                new Color(
                    metallicValue,
                    metallicValue,
                    metallicValue,
                    smoothness
                );
        }

        Texture2D packedTexture =
            new Texture2D(
                width,
                height,
                TextureFormat.RGBA32,
                false,
                true
            );

        packedTexture.SetPixels(
            packedPixels
        );

        packedTexture.Apply();

        string safeName =
            SanitizeFileName(
                set.originalName
            );

        string assetPath =
            generatedFolder +
            "/" +
            safeName +
            "_MetallicSmoothness.png";

        string absolutePath =
            AssetPathToAbsolutePath(
                assetPath
            );

        File.WriteAllBytes(
            absolutePath,
            packedTexture.EncodeToPNG()
        );

        DestroyImmediate(
            packedTexture
        );

        if (resizedRoughness != null)
        {
            DestroyImmediate(
                resizedRoughness
            );
        }

        AssetDatabase.ImportAsset(
            assetPath,
            ImportAssetOptions
                .ForceUpdate
        );

        Texture2D imported =
            AssetDatabase.LoadAssetAtPath
            <Texture2D>(assetPath);

        if (imported != null)
        {
            ConfigureTextureImporter(
                imported,
                false,
                false,
                true
            );
        }

        return imported;
    }

    private void AssignMetallicMap(
        Material material,
        Texture2D texture)
    {
        if (material.HasProperty(
            "_MetallicGlossMap"))
        {
            material.SetTexture(
                "_MetallicGlossMap",
                texture
            );
        }

        if (material.HasProperty(
            "_Metallic"))
        {
            material.SetFloat(
                "_Metallic",
                1f
            );
        }

        // Keep the material smoothness multiplier
        // at the desired default value.
        // The packed map still contains actual
        // smoothness information in its alpha channel.
        if (material.HasProperty(
            "_Smoothness"))
        {
            material.SetFloat(
                "_Smoothness",
                0.5f
            );
        }

        material.EnableKeyword(
            "_METALLICSPECGLOSSMAP"
        );
    }

    // =========================================================
    // TEXTURE IMPORT SETTINGS
    // =========================================================

    private void ConfigureTextureImporter(
        Texture2D texture,
        bool sRGB,
        bool normalMap,
        bool preserveAlpha)
    {
        string path =
            AssetDatabase.GetAssetPath(
                texture
            );

        TextureImporter importer =
            AssetImporter.GetAtPath(path)
            as TextureImporter;

        if (importer == null)
        {
            return;
        }

        bool changed = false;

        TextureImporterType desiredType =
            normalMap
                ? TextureImporterType.NormalMap
                : TextureImporterType.Default;

        if (importer.textureType !=
            desiredType)
        {
            importer.textureType =
                desiredType;

            changed = true;
        }

        if (!normalMap &&
            importer.sRGBTexture !=
            sRGB)
        {
            importer.sRGBTexture =
                sRGB;

            changed = true;
        }

        if (preserveAlpha &&
            importer.alphaSource !=
            TextureImporterAlphaSource
                .FromInput)
        {
            importer.alphaSource =
                TextureImporterAlphaSource
                    .FromInput;

            changed = true;
        }

        if (changed)
        {
            importer.SaveAndReimport();
        }
    }

    private void MakeTextureReadable(
        Texture2D texture)
    {
        string path =
            AssetDatabase.GetAssetPath(
                texture
            );

        TextureImporter importer =
            AssetImporter.GetAtPath(path)
            as TextureImporter;

        if (importer == null)
        {
            return;
        }

        bool changed = false;

        if (!importer.isReadable)
        {
            importer.isReadable =
                true;

            changed = true;
        }

        if (importer.textureType !=
            TextureImporterType.Default)
        {
            importer.textureType =
                TextureImporterType.Default;

            changed = true;
        }

        if (importer.sRGBTexture)
        {
            importer.sRGBTexture =
                false;

            changed = true;
        }

        if (changed)
        {
            importer.SaveAndReimport();
        }
    }

    // =========================================================
    // RESIZE
    // =========================================================

    private Texture2D ResizeTexture(
        Texture2D source,
        int width,
        int height)
    {
        RenderTexture rt =
            RenderTexture.GetTemporary(
                width,
                height,
                0,
                RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Linear
            );

        RenderTexture previous =
            RenderTexture.active;

        Graphics.Blit(
            source,
            rt
        );

        RenderTexture.active =
            rt;

        Texture2D result =
            new Texture2D(
                width,
                height,
                TextureFormat.RGBA32,
                false,
                true
            );

        result.ReadPixels(
            new Rect(
                0,
                0,
                width,
                height
            ),
            0,
            0
        );

        result.Apply();

        RenderTexture.active =
            previous;

        RenderTexture.ReleaseTemporary(
            rt
        );

        return result;
    }

    // =========================================================
    // PATH HELPERS
    // =========================================================

    private string AssetPathToAbsolutePath(
        string assetPath)
    {
        string projectRoot =
            Directory.GetParent(
                Application.dataPath
            ).FullName;

        return Path.Combine(
            projectRoot,
            assetPath
        );
    }

    private string SanitizeFileName(
        string name)
    {
        foreach (char invalid
            in Path.GetInvalidFileNameChars())
        {
            name =
                name.Replace(
                    invalid,
                    '_'
                );
        }

        return name;
    }
}