using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using ScenePort;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

/**
 * Tools > Scene Change Porter.
 * Finds exactly what you changed in a scene copy (TempTesting) compared with the scene it was copied from
 * (testingColliders at an older commit), lists each change, and applies the ones you tick to other scenes
 * (testingColliders, testingCollidersPastUpdated) without touching anything else in them. It uses Unity's own scene
 * merge tool, so changes your teammates made to the target scenes are kept. Each target is backed up first.
 */
public class SceneChangePorter : EditorWindow
{
    private const string DefaultSource = "Assets/Scenes/TempTesting.unity";
    private const string DefaultBase = "Assets/Scenes/testingColliders.unity";
    private static readonly string[] DefaultTargets = { "Assets/Scenes/testingColliders.unity", "Assets/Scenes/testingCollidersPastUpdated.unity" };
    private const string CommitPref = "SceneChangePorter.BaseCommit";
    private const string CommitInfoPref = "SceneChangePorter.BaseCommitInfo";

    private static readonly Dictionary<ChangeKind, string> SectionNames = new Dictionary<ChangeKind, string>
    {
        { ChangeKind.Added, "New objects" },
        { ChangeKind.Removed, "Removed objects" },
        { ChangeKind.Changed, "Changed objects" },
        { ChangeKind.Minor, "Minor (only empty fields Unity adds by itself for new script fields)" },
        { ChangeKind.SceneSettings, "Scene settings (lighting, fog, etc.)" },
    };

    private class Target
    {
        public SceneAsset asset;
        public bool enabled = true;
        public YScene scene;
    }

    private class Row
    {
        public ChangeGroup group;
        public bool[] apply;
        public bool[] applicable;
        public bool expanded;
    }

    private SceneAsset sourceAsset;
    private SceneAsset baseAsset;
    private string baseCommit;
    private string baseInfo;
    private List<Target> targets;
    private List<Row> rows;
    private YScene mine;
    private string baseText;
    private string filter = "";
    private Vector2 scroll;
    private Vector2 resultScroll;
    private string results;
    private readonly Dictionary<ChangeKind, bool> sectionOpen = new Dictionary<ChangeKind, bool>
    {
        { ChangeKind.Added, true }, { ChangeKind.Removed, true }, { ChangeKind.Changed, true },
        { ChangeKind.Minor, false }, { ChangeKind.SceneSettings, false },
    };

    private static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);

    [MenuItem("Tools/Scene Change Porter")]
    private static void OpenWindow() => GetWindow<SceneChangePorter>("Scene Change Porter");

    private void OnEnable()
    {
        if (sourceAsset == null) sourceAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(DefaultSource);
        if (baseAsset == null) baseAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(DefaultBase);
        if (targets == null)
            targets = DefaultTargets.Select(p => new Target { asset = AssetDatabase.LoadAssetAtPath<SceneAsset>(p) }).Where(t => t.asset != null).ToList();
        if (string.IsNullOrEmpty(baseCommit)) baseCommit = EditorPrefs.GetString(CommitPref, "");
        if (string.IsNullOrEmpty(baseInfo)) baseInfo = EditorPrefs.GetString(CommitInfoPref, "");
    }

    // ---------------- GUI ----------------

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "1. Find Base: finds the version of the original scene that your copy was made from.\n" +
            "2. Scan: lists everything you changed in your copy since then.\n" +
            "3. Tick which changes go into which scene, then Apply. Anything not ticked, and anything your teammates changed, stays as it is. " +
            "Each scene is backed up to the SceneBackups folder first.",
            MessageType.Info);

        EditorGUI.BeginChangeCheck();
        sourceAsset = (SceneAsset)EditorGUILayout.ObjectField(new GUIContent("Your scene", "The scene with your changes."), sourceAsset, typeof(SceneAsset), false);
        baseAsset = (SceneAsset)EditorGUILayout.ObjectField(new GUIContent("Copied from", "The scene your scene was originally copied from."), baseAsset, typeof(SceneAsset), false);
        if (EditorGUI.EndChangeCheck()) rows = null;

        EditorGUILayout.BeginHorizontal();
        EditorGUI.BeginChangeCheck();
        baseCommit = EditorGUILayout.TextField(new GUIContent("At commit", "The git commit of 'Copied from' that your scene started as. Use Find Base to detect it."), baseCommit);
        if (EditorGUI.EndChangeCheck()) { baseInfo = ""; rows = null; SaveCommit(); }
        if (GUILayout.Button("Find Base", GUILayout.Width(90))) FindBase();
        EditorGUILayout.EndHorizontal();
        if (!string.IsNullOrEmpty(baseInfo)) EditorGUILayout.LabelField(" ", baseInfo, EditorStyles.wordWrappedMiniLabel);

        EditorGUILayout.LabelField("Apply to", EditorStyles.boldLabel);
        for (int i = 0; i < targets.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            targets[i].enabled = EditorGUILayout.Toggle(targets[i].enabled, GUILayout.Width(18));
            EditorGUI.BeginChangeCheck();
            targets[i].asset = (SceneAsset)EditorGUILayout.ObjectField(targets[i].asset, typeof(SceneAsset), false);
            if (EditorGUI.EndChangeCheck()) rows = null;
            if (GUILayout.Button("-", GUILayout.Width(22))) { targets.RemoveAt(i); rows = null; GUIUtility.ExitGUI(); }
            EditorGUILayout.EndHorizontal();
        }
        if (GUILayout.Button("Add another scene", GUILayout.Width(140))) { targets.Add(new Target()); rows = null; }

        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(sourceAsset == null || baseAsset == null || string.IsNullOrWhiteSpace(baseCommit)))
            if (GUILayout.Button("Scan For Changes", GUILayout.Height(26))) Scan();

        if (rows != null) DrawRows();

        if (!string.IsNullOrEmpty(results))
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Results", EditorStyles.boldLabel);
            resultScroll = EditorGUILayout.BeginScrollView(resultScroll, GUILayout.MaxHeight(220));
            EditorGUILayout.SelectableLabel(results, EditorStyles.wordWrappedLabel, GUILayout.ExpandHeight(true),
                GUILayout.MinHeight(EditorStyles.wordWrappedLabel.CalcHeight(new GUIContent(results), position.width - 30)));
            EditorGUILayout.EndScrollView();
        }
    }

    private void DrawRows()
    {
        List<Target> active = targets.Where(t => t.asset != null).ToList();
        EditorGUILayout.Space();
        filter = EditorGUILayout.TextField("Search", filter);

        // Column headers
        EditorGUILayout.BeginHorizontal();
        for (int t = 0; t < active.Count; t++)
            GUILayout.Label(new GUIContent(Short(active[t].asset.name), active[t].asset.name), EditorStyles.miniBoldLabel, GUILayout.Width(90));
        GUILayout.Label("Object", EditorStyles.miniBoldLabel);
        EditorGUILayout.EndHorizontal();

        scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
        foreach (ChangeKind kind in SectionNames.Keys)
        {
            List<Row> section = rows.Where(r => r.group.Kind == kind).ToList();
            if (section.Count == 0) continue;
            List<Row> visible = section.Where(r => string.IsNullOrEmpty(filter) || r.group.Path.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0).ToList();

            EditorGUILayout.Space(4);
            EditorGUILayout.BeginHorizontal();
            for (int t = 0; t < active.Count; t++)
            {
                bool all = visible.Where(r => r.applicable[t]).All(r => r.apply[t]);
                bool newAll = EditorGUILayout.Toggle(all, GUILayout.Width(90));
                if (newAll != all) foreach (Row r in visible) if (r.applicable[t]) r.apply[t] = newAll;
            }
            sectionOpen[kind] = EditorGUILayout.Foldout(sectionOpen[kind], $"{SectionNames[kind]} ({section.Count})", true, EditorStyles.foldoutHeader);
            EditorGUILayout.EndHorizontal();
            if (!sectionOpen[kind]) continue;

            foreach (Row row in visible)
            {
                EditorGUILayout.BeginHorizontal();
                for (int t = 0; t < active.Count; t++)
                {
                    if (row.applicable[t]) row.apply[t] = EditorGUILayout.Toggle(row.apply[t], GUILayout.Width(90));
                    else GUILayout.Label(new GUIContent("not in scene", "This object does not exist in this scene, so there is nothing to change or remove."), EditorStyles.miniLabel, GUILayout.Width(90));
                }
                row.expanded = EditorGUILayout.Foldout(row.expanded, row.group.Path, true);
                EditorGUILayout.EndHorizontal();

                foreach (string warning in row.group.Warnings) EditorGUILayout.HelpBox(warning, MessageType.Warning);
                if (row.expanded && row.group.Details.Count > 0)
                {
                    EditorGUI.indentLevel += 2;
                    string text = string.Join("\n", row.group.Details);
                    EditorGUILayout.SelectableLabel(text, EditorStyles.miniLabel,
                        GUILayout.Height(EditorStyles.miniLabel.lineHeight * (row.group.Details.Count + 1)));
                    EditorGUI.indentLevel -= 2;
                }
            }
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space();
        int ticked = 0;
        for (int t = 0; t < active.Count; t++) if (active[t].enabled) ticked += rows.Count(r => r.apply[t] && r.applicable[t]);
        using (new EditorGUI.DisabledScope(ticked == 0))
            if (GUILayout.Button($"Apply Ticked Changes ({ticked})", GUILayout.Height(30))) Apply();
    }

    private static string Short(string name) => name.Length <= 14 ? name : name.Substring(0, 13) + "…";

    // ---------------- Find base ----------------

    private void FindBase()
    {
        string sourcePath = AssetDatabase.GetAssetPath(sourceAsset);
        string basePath = AssetDatabase.GetAssetPath(baseAsset);
        if (string.IsNullOrEmpty(sourcePath) || string.IsNullOrEmpty(basePath)) return;

        try
        {
            // Compare against your scene as it was first committed, if git has it (closest to the moment it was copied).
            string firstCommit = Git($"log --diff-filter=A --format=%H -- \"{sourcePath}\"", out bool ok)
                .Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
            string referenceText = ok && !string.IsNullOrEmpty(firstCommit) ? Git($"show {firstCommit}:\"{sourcePath}\"", out ok) : null;
            if (string.IsNullOrEmpty(referenceText)) referenceText = File.ReadAllText(Path.Combine(ProjectRoot, sourcePath));
            YScene reference = YScene.Parse(referenceText);

            string[] commits = Git($"log --format=%H%x09%h%x09%ad%x09%s --date=short -n 40 -- \"{basePath}\"", out ok)
                .Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (!ok || commits.Length == 0) { results = "Could not read the git history of " + basePath + ". Is git installed?"; return; }

            int bestScore = -1;
            string bestShort = null, bestInfo = null;
            for (int i = 0; i < commits.Length; i++)
            {
                string[] parts = commits[i].Split('\t');
                if (EditorUtility.DisplayCancelableProgressBar("Find Base", $"Checking {parts[1]} ({parts[2]})", i / (float)commits.Length)) break;
                string text = Git($"show {parts[0]}:\"{basePath}\"", out bool shown);
                if (!shown) continue;
                YScene candidate = YScene.Parse(text);
                int score = candidate.Blocks.Count(b => b.SameAs(reference.ById.TryGetValue(b.Id, out YBlock r) ? r : null));
                if (score > bestScore)
                {
                    bestScore = score;
                    bestShort = parts[1];
                    bestInfo = $"{parts[2]}: \"{parts[3]}\". {score} of {candidate.Blocks.Count} objects match your scene's first version.";
                }
            }
            if (bestShort != null)
            {
                baseCommit = bestShort;
                baseInfo = bestInfo;
                SaveCommit();
                rows = null;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    private void SaveCommit()
    {
        EditorPrefs.SetString(CommitPref, baseCommit ?? "");
        EditorPrefs.SetString(CommitInfoPref, baseInfo ?? "");
    }

    // ---------------- Scan ----------------

    private void Scan()
    {
        results = null;
        string sourcePath = AssetDatabase.GetAssetPath(sourceAsset);
        string basePath = AssetDatabase.GetAssetPath(baseAsset);

        Scene open = SceneManager.GetSceneByPath(sourcePath);
        if (open.isLoaded && open.isDirty && !EditorSceneManager.SaveModifiedScenesIfUserWantsTo(new[] { open })) return;
        if (open.isLoaded && open.isDirty) { results = "Save your scene first; only saved changes can be scanned."; return; }

        baseText = Git($"show {baseCommit.Trim()}:\"{basePath}\"", out bool ok);
        if (!ok || string.IsNullOrEmpty(baseText)) { results = $"Could not read {basePath} at commit {baseCommit}. Try Find Base."; return; }

        mine = YScene.Parse(File.ReadAllText(Path.Combine(ProjectRoot, sourcePath)));
        List<ChangeGroup> groups = ScenePortCore.Diff(YScene.Parse(baseText), mine, PrefabName);

        List<Target> active = targets.Where(t => t.asset != null).ToList();
        foreach (Target t in active)
            t.scene = YScene.Parse(File.ReadAllText(Path.Combine(ProjectRoot, AssetDatabase.GetAssetPath(t.asset))));

        rows = groups.Select(g =>
        {
            Row row = new Row { group = g, apply = new bool[active.Count], applicable = new bool[active.Count] };
            for (int i = 0; i < active.Count; i++)
            {
                row.applicable[i] = g.Kind == ChangeKind.Added || g.Kind == ChangeKind.SceneSettings || active[i].scene.ById.ContainsKey(g.Node);
                row.apply[i] = row.applicable[i] && g.Kind != ChangeKind.SceneSettings && g.Warnings.Count == 0;
            }
            return row;
        }).ToList();

        results = $"Found {groups.Count} changes: " +
                  string.Join(", ", groups.GroupBy(g => g.Kind).Select(k => $"{k.Count()} {SectionNames[k.Key].Split(' ')[0].ToLower()}")) +
                  ". Click an object to see exactly what changed. Changes with a warning start unticked.";
    }

    // ---------------- Apply ----------------

    private void Apply()
    {
        List<Target> active = targets.Where(t => t.asset != null).ToList();
        List<int> chosen = Enumerable.Range(0, active.Count).Where(i => active[i].enabled && rows.Any(r => r.apply[i] && r.applicable[i])).ToList();

        foreach (int i in chosen)
        {
            Scene loaded = SceneManager.GetSceneByPath(AssetDatabase.GetAssetPath(active[i].asset));
            if (loaded.isLoaded)
            {
                results = $"Close {active[i].asset.name} first (open only your own scene), then Apply again.";
                return;
            }
        }

        string tool = FindMergeTool();
        if (tool == null) { results = "Could not find Unity's merge tool (UnityYAMLMerge) in this Unity install."; return; }

        string summary = string.Join("\n", chosen.Select(i => $"• {active[i].asset.name}: {rows.Count(r => r.apply[i] && r.applicable[i])} change(s)"));
        if (!EditorUtility.DisplayDialog("Scene Change Porter", "Apply the ticked changes?\n\n" + summary +
                "\n\nEach scene is backed up to the SceneBackups folder first.", "Apply", "Cancel"))
            return;

        StringBuilder report = new StringBuilder();
        foreach (int i in chosen)
        {
            Target target = active[i];
            string path = AssetDatabase.GetAssetPath(target.asset);
            string fullPath = Path.Combine(ProjectRoot, path);
            List<ChangeGroup> selected = rows.Where(r => r.apply[i] && r.applicable[i]).Select(r => r.group).ToList();

            EditorUtility.DisplayProgressBar("Scene Change Porter", $"Applying {selected.Count} change(s) to {target.asset.name}", (chosen.IndexOf(i) + 0.5f) / chosen.Count);
            PortResult result;
            try
            {
                result = ScenePortCore.Port(baseText, mine, File.ReadAllText(fullPath), selected, tool,
                    Path.Combine(ProjectRoot, "Temp", "ScenePort", target.asset.name), Resolve, PrefabName);
            }
            catch (Exception e)
            {
                result = new PortResult { Error = e.Message };
            }

            report.AppendLine($"=== {target.asset.name} ===");
            if (result.Error != null || result.Output == null)
            {
                report.AppendLine("Not changed: " + (result.Error ?? "no output")).AppendLine();
                continue;
            }

            string backup = Backup(fullPath);
            File.WriteAllText(fullPath, result.Output);
            report.AppendLine($"Applied {selected.Count} change(s). Backup: {backup}");
            AppendList(report, "Kept this scene's version (both sides changed it):", result.Conflicts);
            AppendList(report, "References repaired:", result.Fixed);
            AppendList(report, "References left empty (check these):", result.Cleared);
            AppendList(report, "Notes:", result.Notes.Distinct().ToList());
            report.AppendLine();
        }
        EditorUtility.ClearProgressBar();
        AssetDatabase.Refresh();

        results = report.ToString();
        Debug.Log("[Scene Change Porter]\n" + results);
        Scan();
        results = report.ToString();
    }

    private static void AppendList(StringBuilder sb, string title, List<string> items)
    {
        if (items.Count == 0) return;
        sb.AppendLine(title);
        foreach (string item in items) sb.AppendLine("  - " + item);
    }

    private static string Backup(string fullPath)
    {
        string folder = Path.Combine(ProjectRoot, "SceneBackups");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(fullPath)}-{DateTime.Now:yyyyMMdd-HHmmss}.unity");
        File.Copy(fullPath, file, true);
        return file;
    }

    private static string FindMergeTool()
    {
        string contents = EditorApplication.applicationContentsPath;
        string[] candidates =
        {
            Path.Combine(contents, "Helpers", "UnityYAMLMerge"),
            Path.Combine(contents, "Resources", "UnityYAMLMerge"),
            Path.Combine(contents, "Tools", "UnityYAMLMerge"),
            Path.Combine(contents, "Tools", "UnityYAMLMerge.exe"),
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    // ---------------- Unity lookups ----------------

    private static string PrefabName(string guid)
    {
        string path = AssetDatabase.GUIDToAssetPath(guid);
        return string.IsNullOrEmpty(path) ? null : Path.GetFileNameWithoutExtension(path);
    }

    // Finds the fileID of an object inside a prefab asset, so a scene can refer to it through its prefab instance.
    private static long? Resolve(string prefabGuid, IList<string> relativePath, int classId, string typeName, string scriptGuid)
    {
        GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(prefabGuid));
        if (root == null) return null;
        Transform current = root.transform;
        foreach (string name in relativePath)
        {
            Transform next = null;
            foreach (Transform child in current) if (child.name == name) { next = child; break; }
            if (next == null) return null;
            current = next;
        }

        UnityEngine.Object found = null;
        if (classId == YScene.ClassGameObject) found = current.gameObject;
        else
            foreach (Component component in current.GetComponents<Component>())
            {
                if (component == null) continue;
                if (classId == YScene.ClassMonoBehaviour)
                {
                    MonoScript script = component is MonoBehaviour mb ? MonoScript.FromMonoBehaviour(mb) : null;
                    if (script != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(script, out string sg, out long _) && sg == scriptGuid)
                    { found = component; break; }
                }
                else if (component.GetType().Name == typeName) { found = component; break; }
            }

        if (found != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(found, out string guid, out long local) && guid == prefabGuid)
            return local;
        return null;
    }

    private static string Git(string arguments, out bool ok)
    {
        ok = false;
        foreach (string exe in new[] { "git", "/usr/bin/git", "/opt/homebrew/bin/git", "/usr/local/bin/git" })
        {
            try
            {
                ProcessStartInfo start = new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = arguments,
                    WorkingDirectory = ProjectRoot,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                };
                using (Process process = Process.Start(start))
                {
                    string output = process.StandardOutput.ReadToEnd();
                    process.StandardError.ReadToEnd();
                    process.WaitForExit();
                    ok = process.ExitCode == 0;
                    return output;
                }
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // try the next location
            }
        }
        return "";
    }
}
