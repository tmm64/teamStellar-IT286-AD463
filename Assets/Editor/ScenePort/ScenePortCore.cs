/*
 * ====================================================================================================
 * ScenePortCore.cs  (used by SceneChangePorter)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant), then edited, updated and iterated
 *    on with Claude Code over several rounds of testing and feedback.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  The engine behind the Scene Change Porter. Unity scene files are text (YAML): a list of blocks, one per object or
 *  component. This file reads them into YScene/YBlock objects, finds what changed between two versions of a scene,
 *  builds a version of the base scene containing only the chosen changes, and merges that into a target scene with
 *  Unity's UnityYAMLMerge, then repairs references that point at objects missing from the target.
 *
 * FEATURES
 *  - YScene / YBlock: parse and write scene files; look up parents, children, names and paths of objects.
 *  - Diff(): groups raw block changes into per-object changes (added, removed, changed, minor, scene settings) with readable details.
 *  - BuildFiltered(): the base scene plus only the chosen changes, so nothing else is carried over.
 *  - Port(): three-way merge (base, chosen changes, target) with UnityYAMLMerge, then NormalizeHierarchy() and FixDangling()
 *    fix parent/child lists and references (prefab objects are resolved by path inside the prefab).
 *  - No UnityEngine/UnityEditor dependencies, so it can be tested outside Unity.
 *
 * HOW TO ADD ONTO IT
 *  - Unity's class IDs used here are the constants in YScene (1 = GameObject, 4 = Transform, 114 = script, 1001 = prefab instance).
 *    Add new ones there if other object types need special handling.
 *  - To classify a new kind of change, add it to ChangeKind and set it in Diff(); SceneChangePorter shows it automatically
 *    once it has a heading.
 *  - Keep this file free of Unity APIs so it stays testable as plain C#.
 * ====================================================================================================
 */

// Scene Change Porter core: reads Unity scene files as text, finds what changed between a base scene and an edited
// copy of it, and applies chosen changes to other scenes with Unity's own merge tool (UnityYAMLMerge).
// No UnityEngine/UnityEditor dependencies, so it can be tested outside Unity.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ScenePort
{
    // One block of a scene file: one object, component or prefab instance. Id is its local fileID.
    public class YBlock
    {
        public string Id;
        public int ClassId;
        public bool Stripped;
        public string Header;
        public string Body; // everything after the header line, ending with "\n"
        public string TypeName => Body.Length > 0 ? Body.Substring(0, Math.Max(0, Body.IndexOf(':'))) : "";

        public YBlock Clone() => new YBlock { Id = Id, ClassId = ClassId, Stripped = Stripped, Header = Header, Body = Body };
        public bool SameAs(YBlock other) => other != null && Header == other.Header && Body == other.Body;
    }

    // A whole scene file as a list of blocks, with lookups between objects, their transforms, parents and children.
    public class YScene
    {
        public const int ClassGameObject = 1, ClassTransform = 4, ClassRectTransform = 224, ClassMonoBehaviour = 114,
                         ClassPrefabInstance = 1001, ClassSceneRoots = 1660057539;

        private static readonly Regex HeaderRx = new Regex(@"^--- !u!(\d+) &(-?\d+)( stripped)?[^\n]*$", RegexOptions.Multiline);
        private static readonly Regex LocalRefRx = new Regex(@"\{fileID: (-?\d+)\}");

        public string Preamble = "";
        public List<YBlock> Blocks = new List<YBlock>();
        public Dictionary<string, YBlock> ById = new Dictionary<string, YBlock>();

        private Dictionary<string, string> goTransform;
        private Dictionary<string, string> parentNode;

        // Splits the scene text into blocks at each "--- !u!<class> &<id>" header line.
        public static YScene Parse(string text)
        {
            text = text.Replace("\r\n", "\n");
            YScene scene = new YScene();
            MatchCollection headers = HeaderRx.Matches(text);
            scene.Preamble = headers.Count > 0 ? text.Substring(0, headers[0].Index) : text;
            for (int i = 0; i < headers.Count; i++)
            {
                Match h = headers[i];
                int bodyStart = h.Index + h.Length + 1;
                int bodyEnd = i + 1 < headers.Count ? headers[i + 1].Index : text.Length;
                string body = bodyStart <= bodyEnd ? text.Substring(bodyStart, bodyEnd - bodyStart) : "";
                if (!body.EndsWith("\n")) body += "\n";
                scene.Add(new YBlock
                {
                    ClassId = int.Parse(h.Groups[1].Value),
                    Id = h.Groups[2].Value,
                    Stripped = h.Groups[3].Success,
                    Header = h.Value,
                    Body = body,
                });
            }
            return scene;
        }

        // Editing helpers: add or remove a block (and clear the cached parent/child lookups).
        public void Add(YBlock block)
        {
            if (ById.ContainsKey(block.Id)) Blocks.RemoveAll(b => b.Id == block.Id);
            Blocks.Add(block);
            ById[block.Id] = block;
            Invalidate();
        }

        public void Remove(string id)
        {
            if (ById.Remove(id)) Blocks.RemoveAll(b => b.Id == id);
            Invalidate();
        }

        public void Invalidate() { goTransform = null; parentNode = null; }

        // Writes the scene back to text in the same format Unity uses.
        public string Serialize()
        {
            StringBuilder sb = new StringBuilder(Preamble);
            foreach (YBlock b in Blocks) sb.Append(b.Header).Append('\n').Append(b.Body);
            return sb.ToString();
        }

        // A deep copy, so a scene can be changed without affecting the original.
        public YScene Clone()
        {
            YScene copy = new YScene { Preamble = Preamble };
            foreach (YBlock b in Blocks) copy.Add(b.Clone());
            return copy;
        }

        // ---------- fields ----------

        // Reads a reference field ("field: {fileID: N}") from a block, and lists every local reference in a block.
        public static string Ref(YBlock block, string field)
        {
            if (block == null) return null;
            Match m = Regex.Match(block.Body, @"^\s+" + field + @": \{fileID: (-?\d+)", RegexOptions.Multiline);
            return m.Success ? m.Groups[1].Value : null;
        }

        public static IEnumerable<string> LocalRefs(YBlock block)
        {
            foreach (Match m in LocalRefRx.Matches(block.Body)) yield return m.Groups[1].Value;
        }

        public static bool IsTransform(YBlock b) => b != null && (b.ClassId == ClassTransform || b.ClassId == ClassRectTransform);

        // ---------- hierarchy ----------

        // Hierarchy helpers: what counts as an object in the hierarchy (GameObject or prefab instance), and its parent/children.
        public bool IsNode(string id) => ById.TryGetValue(id, out YBlock b) && !b.Stripped && (b.ClassId == ClassGameObject || b.ClassId == ClassPrefabInstance);

        public IEnumerable<string> Nodes => Blocks.Where(b => !b.Stripped && (b.ClassId == ClassGameObject || b.ClassId == ClassPrefabInstance)).Select(b => b.Id);

        // The GameObject or PrefabInstance a block belongs to; "scene" for scene settings; null if unknown.
        public string NodeOf(string id)
        {
            if (!ById.TryGetValue(id, out YBlock b)) return null;
            if (b.Stripped) return Ref(b, "m_PrefabInstance");
            if (b.ClassId == ClassGameObject || b.ClassId == ClassPrefabInstance) return id;
            string go = Ref(b, "m_GameObject");
            if (go != null && go != "0")
            {
                if (!ById.TryGetValue(go, out YBlock g)) return null;
                return g.Stripped ? Ref(g, "m_PrefabInstance") : go;
            }
            return "scene";
        }

        // The parent transform id ("0" at the top level) of a transform, a prefab's root (stripped) transform, or a
        // prefab instance. Child lists use transforms; the scene's root list uses prefab instances for prefabs.
        public string FatherOf(string transformId)
        {
            if (!ById.TryGetValue(transformId, out YBlock t)) return null;
            if (t.ClassId == ClassPrefabInstance) return Ref(t, "m_TransformParent");
            if (!IsTransform(t)) return null;
            if (!t.Stripped) return Ref(t, "m_Father");
            ById.TryGetValue(Ref(t, "m_PrefabInstance") ?? "", out YBlock instance);
            return Ref(instance, "m_TransformParent");
        }

        public string ParentNodeOf(string node)
        {
            if (parentNode == null) BuildGraph();
            return parentNode.TryGetValue(node, out string p) ? p : null;
        }

        public IEnumerable<string> ChildNodesOf(string node)
        {
            if (parentNode == null) BuildGraph();
            foreach (KeyValuePair<string, string> pair in parentNode)
                if (pair.Value == node) yield return pair.Key;
        }

        // Builds the cached object -> transform and child -> parent lookups from the transform blocks.
        private void BuildGraph()
        {
            goTransform = new Dictionary<string, string>();
            foreach (YBlock b in Blocks)
                if (IsTransform(b) && !b.Stripped)
                {
                    string go = Ref(b, "m_GameObject");
                    if (go != null) goTransform[go] = b.Id;
                }
            parentNode = new Dictionary<string, string>();
            foreach (string node in Nodes.ToList())
            {
                YBlock b = ById[node];
                string father = null;
                if (b.ClassId == ClassPrefabInstance) father = Ref(b, "m_TransformParent");
                else if (goTransform.TryGetValue(node, out string t)) father = Ref(ById[t], "m_Father");
                parentNode[node] = father == null || father == "0" ? null : NodeOf(father);
            }
        }

        // Readable names and hierarchy paths for objects (prefab instances use their name override or the prefab's name).
        public string NameOf(string node, Func<string, string> prefabNameFromGuid)
        {
            if (node == "scene") return "Scene Settings";
            if (!ById.TryGetValue(node, out YBlock b)) return "(missing " + node + ")";
            if (b.ClassId == ClassGameObject) return Unquote(Regex.Match(b.Body, @"^  m_Name: (.*)$", RegexOptions.Multiline).Groups[1].Value);
            Match name = Regex.Match(b.Body, @"propertyPath: m_Name\n\s+value: (.*)$", RegexOptions.Multiline);
            if (name.Success) return Unquote(name.Groups[1].Value);
            Match guid = Regex.Match(b.Body, @"m_SourcePrefab: \{fileID: \d+, guid: (\w+)");
            string prefabName = guid.Success ? prefabNameFromGuid?.Invoke(guid.Groups[1].Value) : null;
            return string.IsNullOrEmpty(prefabName) ? "(prefab)" : prefabName;
        }

        public List<string> NamePath(string node, Func<string, string> prefabNameFromGuid)
        {
            List<string> names = new List<string>();
            int guard = 0;
            while (node != null && guard++ < 200)
            {
                names.Add(NameOf(node, prefabNameFromGuid));
                node = ParentNodeOf(node);
            }
            names.Reverse();
            return names;
        }

        public string PathOf(string node, Func<string, string> prefabNameFromGuid) =>
            node == "scene" ? "Scene Settings" : string.Join(" / ", NamePath(node, prefabNameFromGuid));

        // A readable label for a component block (its type, or the script name).
        public string ComponentLabel(string id)
        {
            if (!ById.TryGetValue(id, out YBlock b)) return id;
            if (b.ClassId == ClassMonoBehaviour)
            {
                Match c = Regex.Match(b.Body, @"m_EditorClassIdentifier: (?:[^:\n]*::)?([^\n]*)");
                if (c.Success && c.Groups[1].Value.Trim().Length > 0) return c.Groups[1].Value.Trim().Split('.').Last();
            }
            return b.TypeName;
        }

        // Removes YAML quotes from a value.
        public static string Unquote(string s)
        {
            s = s.Trim();
            if (s.Length >= 2 && s[0] == '\'' && s[s.Length - 1] == '\'') return s.Substring(1, s.Length - 2).Replace("''", "'");
            if (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"') return s.Substring(1, s.Length - 2);
            return s;
        }
    }

    // CHANGE MODEL: the kinds of change, one group per changed object, and the result of porting into a target.
    public enum ChangeKind { Added, Removed, Changed, Minor, SceneSettings }

    public class ChangeGroup
    {
        public string Key;
        public ChangeKind Kind;
        public string Node;
        public string Path;
        public List<string> BlockIds = new List<string>();
        public List<string> Details = new List<string>();
        public List<string> Warnings = new List<string>();
    }

    public class PortResult
    {
        public string Output;
        public int Applied;
        public List<string> Conflicts = new List<string>();
        public List<string> Fixed = new List<string>();
        public List<string> Cleared = new List<string>();
        public List<string> Notes = new List<string>();
        public string Error;
    }

    // Finds a prefab asset's local fileID for an object inside it: (prefab guid, path below the prefab root,
    // class id, type name, script guid or null) -> local fileID, or null if not found.
    public delegate long? PrefabObjectResolver(string prefabGuid, IList<string> relativePath, int classId, string typeName, string scriptGuid);

    public static class ScenePortCore
    {
        private static readonly string[] BuildIndexWords = { "sceneIndex", "buildIndex", "levelIndex", "SceneIndex", "BuildIndex", "LevelIndex" };

        // ---------- scanning ----------

        // SCANNING: compares base and edited scenes block by block and groups the differences by the object they belong to.
        public static List<ChangeGroup> Diff(YScene baseScene, YScene mine, Func<string, string> prefabName)
        {
            HashSet<string> baseNodes = new HashSet<string>(baseScene.Nodes);
            HashSet<string> mineNodes = new HashSet<string>(mine.Nodes);
            HashSet<string> added = new HashSet<string>(mineNodes.Where(n => !baseNodes.Contains(n)));
            HashSet<string> removed = new HashSet<string>(baseNodes.Where(n => !mineNodes.Contains(n)));

            string TopOf(YScene scene, HashSet<string> set, string node)
            {
                int guard = 0;
                string parent;
                while ((parent = scene.ParentNodeOf(node)) != null && set.Contains(parent) && guard++ < 200) node = parent;
                return node;
            }

            Dictionary<string, ChangeGroup> groups = new Dictionary<string, ChangeGroup>();
            ChangeGroup GroupFor(string key, ChangeKind kind, string node, YScene scene)
            {
                if (!groups.TryGetValue(key, out ChangeGroup g))
                    groups[key] = g = new ChangeGroup { Key = key, Kind = kind, Node = node, Path = scene.PathOf(node, prefabName) };
                return g;
            }

            List<string> ids = mine.Blocks.Select(b => b.Id).Concat(baseScene.Blocks.Select(b => b.Id).Where(id => !mine.ById.ContainsKey(id))).ToList();
            foreach (string id in ids)
            {
                mine.ById.TryGetValue(id, out YBlock m);
                baseScene.ById.TryGetValue(id, out YBlock b);
                YBlock any = m ?? b;
                if (any.ClassId == YScene.ClassSceneRoots) continue; // rebuilt automatically
                if (m != null && m.SameAs(b)) continue;

                string node = m != null ? mine.NodeOf(id) : baseScene.NodeOf(id);
                if (node == null) node = m != null && b != null ? baseScene.NodeOf(id) ?? "scene" : "scene";

                ChangeGroup group;
                if (m != null && added.Contains(node)) { string top = TopOf(mine, added, node); group = GroupFor("add:" + top, ChangeKind.Added, top, mine); }
                else if (m == null && removed.Contains(node)) { string top = TopOf(baseScene, removed, node); group = GroupFor("remove:" + top, ChangeKind.Removed, top, baseScene); }
                else if (node == "scene") group = GroupFor("scene", ChangeKind.SceneSettings, "scene", mine);
                else group = GroupFor("change:" + node, ChangeKind.Changed, node, mine.ById.ContainsKey(node) ? mine : baseScene);
                group.BlockIds.Add(id);
            }

            foreach (ChangeGroup g in groups.Values) Describe(g, baseScene, mine, prefabName);

            return groups.Values
                .OrderBy(g => g.Kind)
                .ThenBy(g => g.Path, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        // Writes the human-readable details for one change (which fields changed, what was added/removed).
        private static void Describe(ChangeGroup g, YScene baseScene, YScene mine, Func<string, string> prefabName)
        {
            if (g.Kind == ChangeKind.Added || g.Kind == ChangeKind.Removed)
            {
                YScene scene = g.Kind == ChangeKind.Added ? mine : baseScene;
                List<string> parts = new List<string>();
                CollectSubtree(scene, g.Node, 0, parts, prefabName);
                g.Details.AddRange(parts.Take(40));
                if (parts.Count > 40) g.Details.Add($"... and {parts.Count - 40} more");
                return;
            }

            bool onlyNewFields = true;
            foreach (string id in g.BlockIds)
            {
                mine.ById.TryGetValue(id, out YBlock m);
                baseScene.ById.TryGetValue(id, out YBlock b);
                string label = (m != null ? mine : baseScene).ComponentLabel(id);
                if (b == null) { g.Details.Add($"+ added {label}"); onlyNewFields = false; continue; }
                if (m == null) { g.Details.Add($"- removed {label}"); onlyNewFields = false; continue; }

                List<string> diff = LineDiff(b.Body, m.Body);
                if (diff.Count == 0) continue;
                g.Details.Add($"{label}:");
                foreach (string line in diff.Take(30)) g.Details.Add("   " + line);
                if (diff.Count > 30) g.Details.Add($"   ... and {diff.Count - 30} more lines");

                HashSet<string> baseKeys = new HashSet<string>(Regex.Matches(b.Body, @"^  (\w+):", RegexOptions.Multiline).Cast<Match>().Select(x => x.Groups[1].Value));
                foreach (string line in diff)
                {
                    // Minor = only new fields with empty/default values, which Unity adds by itself when a script gains a field.
                    // Diff lines are "+ " followed by the YAML line, so a top-level field starts with "+" and 3 spaces.
                    Match key = Regex.Match(line, @"^\+ ( {2,})(\w+):(.*)$");
                    string value = key.Success ? key.Groups[3].Value.Trim() : null;
                    bool emptyValue = value == "" || value == "0" || value == "[]" || value == "{fileID: 0}";
                    bool topLevel = key.Success && key.Groups[1].Value.Length == 2;
                    if (!key.Success || (topLevel && baseKeys.Contains(key.Groups[2].Value)) || !emptyValue) { onlyNewFields = false; break; }
                }
            }
            if (g.Kind == ChangeKind.Changed && onlyNewFields) g.Kind = ChangeKind.Minor;

            if (g.Details.Any(d => BuildIndexWords.Any(w => d.Contains(w))))
                g.Warnings.Add("Changes a scene number from Build Settings. TempTesting has its own slot there, so this may be a testing-only change.");
        }

        // Lists an added object's children so the preview shows everything that comes with it.
        private static void CollectSubtree(YScene scene, string node, int depth, List<string> output, Func<string, string> prefabName)
        {
            if (depth > 20) return;
            YBlock b = scene.ById[node];
            string kind = b.ClassId == YScene.ClassPrefabInstance ? " [prefab]" : "";
            output.Add(new string(' ', depth * 2) + scene.NameOf(node, prefabName) + kind);
            foreach (string child in scene.ChildNodesOf(node)) CollectSubtree(scene, child, depth + 1, output, prefabName);
        }

        // Minimal line diff (LCS). "+ " lines are new, "- " lines were removed.
        public static List<string> LineDiff(string before, string after)
        {
            string[] a = before.TrimEnd('\n').Split('\n');
            string[] b = after.TrimEnd('\n').Split('\n');
            if ((long)a.Length * b.Length > 4_000_000) return new List<string> { "(too large to compare line by line)" };
            int[,] lcs = new int[a.Length + 1, b.Length + 1];
            for (int i = a.Length - 1; i >= 0; i--)
                for (int j = b.Length - 1; j >= 0; j--)
                    lcs[i, j] = a[i] == b[j] ? lcs[i + 1, j + 1] + 1 : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);
            List<string> result = new List<string>();
            int x = 0, y = 0;
            while (x < a.Length && y < b.Length)
            {
                if (a[x] == b[y]) { x++; y++; }
                else if (lcs[x + 1, y] >= lcs[x, y + 1]) result.Add("- " + a[x++]);
                else result.Add("+ " + b[y++]);
            }
            while (x < a.Length) result.Add("- " + a[x++]);
            while (y < b.Length) result.Add("+ " + b[y++]);
            return result;
        }

        // ---------- applying ----------

        // The base scene plus only the selected changes from mine.
        public static YScene BuildFiltered(YScene baseScene, YScene mine, IEnumerable<ChangeGroup> selected)
        {
            YScene result = baseScene.Clone();
            foreach (ChangeGroup g in selected)
                foreach (string id in g.BlockIds)
                {
                    if (mine.ById.TryGetValue(id, out YBlock m)) result.Add(m.Clone());
                    else result.Remove(id);
                }

            // Pull in prefab "stripped" placeholders that selected changes refer to, when their prefab instance is present.
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (YBlock b in result.Blocks.ToList())
                    foreach (string r in YScene.LocalRefs(b))
                    {
                        if (r == "0" || result.ById.ContainsKey(r) || !mine.ById.TryGetValue(r, out YBlock m) || !m.Stripped) continue;
                        string instance = YScene.Ref(m, "m_PrefabInstance");
                        if (instance == null || !result.ById.ContainsKey(instance)) continue;
                        result.Add(m.Clone());
                        changed = true;
                    }
            }

            // Keep mine's block order so the merge tool sees as little movement as possible.
            Dictionary<string, int> order = new Dictionary<string, int>();
            for (int i = 0; i < mine.Blocks.Count; i++) order[mine.Blocks[i].Id] = i;
            for (int i = 0; i < baseScene.Blocks.Count; i++) if (!order.ContainsKey(baseScene.Blocks[i].Id)) order[baseScene.Blocks[i].Id] = mine.Blocks.Count + i;
            result.Blocks = result.Blocks.OrderBy(b => order.TryGetValue(b.Id, out int o) ? o : int.MaxValue).ToList();

            // Start from mine's root order.
            YBlock mineRoots = mine.Blocks.FirstOrDefault(x => x.ClassId == YScene.ClassSceneRoots);
            YBlock resultRoots = result.Blocks.FirstOrDefault(x => x.ClassId == YScene.ClassSceneRoots);
            if (mineRoots != null && resultRoots != null) resultRoots.Body = mineRoots.Body;

            NormalizeHierarchy(result, mine, baseScene);
            return result;
        }

        // Makes every m_Children list and the scene root list match what each object says its parent is.
        // Candidate order comes from the scene itself, then the reference scenes.
        public static List<string> NormalizeHierarchy(YScene scene, params YScene[] references)
        {
            List<string> notes = new List<string>();
            List<YScene> sources = new List<YScene> { scene };
            sources.AddRange(references.Where(r => r != null));

            foreach (YBlock t in scene.Blocks.Where(b => YScene.IsTransform(b) && !b.Stripped).ToList())
            {
                List<string> candidates = new List<string>();
                foreach (YScene s in sources)
                    if (s.ById.TryGetValue(t.Id, out YBlock version)) candidates.AddRange(ChildList(version));
                foreach (YBlock other in scene.Blocks)
                    if (YScene.IsTransform(other) && !other.Stripped && YScene.Ref(other, "m_Father") == t.Id) candidates.Add(other.Id);

                // Children are plain transforms, or the root (stripped) transform of a child prefab.
                List<string> children = candidates.Distinct()
                    .Where(c => scene.ById.TryGetValue(c, out YBlock cb) && YScene.IsTransform(cb) && scene.FatherOf(c) == t.Id).ToList();
                if (!children.SequenceEqual(ChildList(t))) t.Body = SetChildList(t.Body, children);

                string father = YScene.Ref(t, "m_Father");
                if (father != null && father != "0" && !scene.ById.ContainsKey(father))
                    notes.Add($"An object's parent no longer exists in this scene (transform {t.Id}); check for an object that ended up at the top level.");
            }

            YBlock roots = scene.Blocks.FirstOrDefault(b => b.ClassId == YScene.ClassSceneRoots);
            if (roots != null)
            {
                List<string> candidates = new List<string>();
                foreach (YScene s in sources)
                {
                    YBlock version = s.Blocks.FirstOrDefault(b => b.ClassId == YScene.ClassSceneRoots);
                    if (version != null) candidates.AddRange(RootList(version));
                }
                foreach (YBlock b in scene.Blocks)
                {
                    if (YScene.IsTransform(b) && !b.Stripped && YScene.Ref(b, "m_Father") == "0") candidates.Add(b.Id);
                    if (b.ClassId == YScene.ClassPrefabInstance && YScene.Ref(b, "m_TransformParent") == "0") candidates.Add(b.Id);
                }

                // Roots are plain transforms or prefab instances (never a prefab's stripped transform).
                List<string> list = candidates.Distinct()
                    .Where(c => scene.ById.TryGetValue(c, out YBlock cb) && !cb.Stripped &&
                                (YScene.IsTransform(cb) || cb.ClassId == YScene.ClassPrefabInstance) && scene.FatherOf(c) == "0")
                    .ToList();
                if (!list.SequenceEqual(RootList(roots))) roots.Body = SetRootList(roots.Body, list);
            }
            scene.Invalidate();
            return notes;
        }

        private static readonly Regex ChildrenRx = new Regex(@"^  m_Children:( \[\])?\n((?:  - \{fileID: -?\d+\}\n)*)", RegexOptions.Multiline);
        private static readonly Regex RootsRx = new Regex(@"^  m_Roots:( \[\])?\n((?:  - \{fileID: -?\d+\}\n)*)", RegexOptions.Multiline);

        // Helpers to read and rewrite the m_Children / m_Roots lists inside a block.
        private static List<string> ChildList(YBlock t) => ListIn(ChildrenRx, t.Body);
        private static List<string> RootList(YBlock r) => ListIn(RootsRx, r.Body);

        private static List<string> ListIn(Regex rx, string body)
        {
            Match m = rx.Match(body);
            if (!m.Success) return new List<string>();
            return Regex.Matches(m.Groups[2].Value, @"fileID: (-?\d+)").Cast<Match>().Select(x => x.Groups[1].Value).ToList();
        }

        private static string SetChildList(string body, List<string> ids) => SetList(ChildrenRx, "m_Children", body, ids);
        private static string SetRootList(string body, List<string> ids) => SetList(RootsRx, "m_Roots", body, ids);

        private static string SetList(Regex rx, string field, string body, List<string> ids)
        {
            string replacement = ids.Count == 0
                ? $"  {field}: []\n"
                : $"  {field}:\n" + string.Concat(ids.Select(id => $"  - {{fileID: {id}}}\n"));
            return rx.Replace(body, replacement.Replace("$", "$$"), 1);
        }

        public static List<(string from, string missing)> FindDangling(YScene scene)
        {
            List<(string, string)> result = new List<(string, string)>();
            foreach (YBlock b in scene.Blocks)
                foreach (string r in YScene.LocalRefs(b))
                    if (r != "0" && !scene.ById.ContainsKey(r)) result.Add((b.Id, r));
            return result;
        }

        // Repairs references to objects the target does not have. If the object lives inside a prefab instance in the
        // target (e.g. the player prefab), a prefab placeholder is added; if a plain object with the same name path and
        // component exists, the reference is pointed at it; otherwise it is cleared.
        public static void FixDangling(YScene merged, YScene mine, PrefabObjectResolver resolver, Func<string, string> prefabName, PortResult result)
        {
            foreach (string missing in FindDangling(merged).Select(d => d.missing).Distinct().ToList())
            {
                string replacement = null;
                string what = missing;
                if (mine.ById.TryGetValue(missing, out YBlock source))
                {
                    string node = mine.NodeOf(missing);
                    what = node != null && node != "scene" ? $"{mine.PathOf(node, prefabName)} ({mine.ComponentLabel(missing)})" : mine.ComponentLabel(missing);
                    if (node != null && node != "scene" && !source.Stripped)
                        replacement = MapIntoTarget(merged, mine, source, node, resolver, prefabName);
                }

                if (replacement == missing)
                    result.Fixed.Add($"{what} -> linked to the same object inside this scene's prefab");
                else if (replacement != null && merged.ById.ContainsKey(replacement))
                {
                    ReplaceRef(merged, missing, replacement);
                    result.Fixed.Add($"{what} -> matched to the same object in this scene");
                }
                else
                {
                    ReplaceRef(merged, missing, "0");
                    result.Cleared.Add($"{what} is not in this scene; references to it were left empty");
                }
            }
        }

        // Finds the target scene's matching object for a reference that the merge left dangling (by name path / prefab object).
        private static string MapIntoTarget(YScene merged, YScene mine, YBlock source, string node, PrefabObjectResolver resolver, Func<string, string> prefabName)
        {
            List<string> path = mine.NamePath(node, prefabName);
            // Walk the target's hierarchy by name.
            string current = null;
            int depth = 0;
            for (; depth < path.Count; depth++)
            {
                string next = (current == null
                        ? merged.Nodes.Where(n => merged.ParentNodeOf(n) == null)
                        : merged.ChildNodesOf(current))
                    .FirstOrDefault(n => merged.NameOf(n, prefabName) == path[depth]);
                if (next == null) return null;
                current = next;
                if (merged.ById[current].ClassId == YScene.ClassPrefabInstance) { depth++; break; }
            }
            if (current == null) return null;
            YBlock target = merged.ById[current];

            if (target.ClassId == YScene.ClassPrefabInstance)
            {
                if (resolver == null) return null;
                Match guid = Regex.Match(target.Body, @"m_SourcePrefab: \{fileID: \d+, guid: (\w+)");
                if (!guid.Success) return null;
                string scriptGuid = Regex.Match(source.Body, @"m_Script: \{fileID: \d+, guid: (\w+)").Groups[1].Value;
                long? local = resolver(guid.Groups[1].Value, path.Skip(depth).ToList(), source.ClassId, source.TypeName,
                                       scriptGuid.Length > 0 ? scriptGuid : null);
                if (local == null) return null;

                // Reuse the scene's existing placeholder for that prefab object, if there is one.
                string sourceRef = $"m_CorrespondingSourceObject: {{fileID: {local}, guid: {guid.Groups[1].Value}, type: 3}}";
                YBlock existing = merged.Blocks.FirstOrDefault(b => b.Stripped && b.Body.Contains(sourceRef) && YScene.Ref(b, "m_PrefabInstance") == current);
                if (existing != null) return existing.Id;

                string body = $"{source.TypeName}:\n" +
                              $"  m_CorrespondingSourceObject: {{fileID: {local}, guid: {guid.Groups[1].Value}, type: 3}}\n" +
                              $"  m_PrefabInstance: {{fileID: {current}}}\n" +
                              "  m_PrefabAsset: {fileID: 0}\n";
                if (source.ClassId == YScene.ClassMonoBehaviour)
                {
                    string script = Regex.Match(source.Body, @"^  m_Script: .*$", RegexOptions.Multiline).Value;
                    string identifier = Regex.Match(source.Body, @"^  m_EditorClassIdentifier: .*$", RegexOptions.Multiline).Value;
                    body += "  m_GameObject: {fileID: 0}\n  m_Enabled: 1\n  m_EditorHideFlags: 0\n" + script + "\n  m_Name: \n" + identifier + "\n";
                }
                merged.Add(new YBlock { Id = source.Id, ClassId = source.ClassId, Stripped = true, Header = $"--- !u!{source.ClassId} &{source.Id} stripped", Body = body });
                return source.Id;
            }

            if (depth < path.Count) return null;
            // Plain object: same component type (and script) on the matching GameObject.
            if (source.ClassId == YScene.ClassGameObject) return current;
            string sourceScript = Regex.Match(source.Body, @"m_Script: \{fileID: \d+, guid: (\w+)").Groups[1].Value;
            foreach (YBlock b in merged.Blocks)
            {
                if (b.ClassId != source.ClassId || b.Stripped || YScene.Ref(b, "m_GameObject") != current) continue;
                if (sourceScript.Length > 0 && Regex.Match(b.Body, @"m_Script: \{fileID: \d+, guid: (\w+)").Groups[1].Value != sourceScript) continue;
                return b.Id;
            }
            return null;
        }

        // Rewrites every reference to one fileID so it points at another.
        private static void ReplaceRef(YScene scene, string from, string to)
        {
            string pattern = $"{{fileID: {from}}}";
            string replacement = $"{{fileID: {to}}}";
            foreach (YBlock b in scene.Blocks)
                if (b.Body.Contains(pattern)) b.Body = b.Body.Replace(pattern, replacement);
            scene.Invalidate();
        }

        // Runs UnityYAMLMerge: base -> target (theirs, kept on conflicts) and base -> filtered mine.
        public static PortResult Port(string baseText, YScene mine, string targetText, IList<ChangeGroup> selected,
                                      string mergeTool, string workDir, PrefabObjectResolver resolver, Func<string, string> prefabName)
        {
            PortResult result = new PortResult { Applied = selected.Count };
            YScene baseScene = YScene.Parse(baseText);
            YScene target = YScene.Parse(targetText);
            YScene filtered = BuildFiltered(baseScene, mine, selected);

            Directory.CreateDirectory(workDir);
            string basePath = Path.Combine(workDir, "base.unity");
            string theirsPath = Path.Combine(workDir, "target.unity");
            string minePath = Path.Combine(workDir, "changes.unity");
            string outPath = Path.Combine(workDir, "merged.unity");
            string conflictsPath = Path.Combine(workDir, "conflicts.txt");
            File.WriteAllText(basePath, baseText.Replace("\r\n", "\n"));
            File.WriteAllText(theirsPath, targetText.Replace("\r\n", "\n"));
            File.WriteAllText(minePath, filtered.Serialize());
            if (File.Exists(outPath)) File.Delete(outPath);
            if (File.Exists(conflictsPath)) File.Delete(conflictsPath);

            ProcessStartInfo start = new ProcessStartInfo
            {
                FileName = mergeTool,
                Arguments = $"merge -h -l --fallback none -o \"{conflictsPath}\" \"{basePath}\" \"{theirsPath}\" \"{minePath}\" \"{outPath}\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            string toolOutput;
            using (Process process = Process.Start(start))
            {
                toolOutput = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
                process.WaitForExit();
            }
            if (!File.Exists(outPath))
            {
                result.Error = "The merge tool did not produce a scene. " + toolOutput;
                return result;
            }

            YScene merged = YScene.Parse(File.ReadAllText(outPath));
            if (File.Exists(conflictsPath)) result.Conflicts.AddRange(DescribeConflicts(File.ReadAllText(conflictsPath), mine, target, prefabName));

            result.Notes.AddRange(NormalizeHierarchy(merged, filtered, target));
            FixDangling(merged, mine, resolver, prefabName, result);
            result.Notes.AddRange(NormalizeHierarchy(merged, filtered, target));
            result.Output = merged.Serialize();
            return result;
        }

        public static List<string> DescribeConflicts(string conflictsText, YScene mine, YScene target, Func<string, string> prefabName)
        {
            int start = conflictsText.IndexOf("Conflicts:", StringComparison.Ordinal);
            int end = conflictsText.IndexOf("Conflict handling:", StringComparison.Ordinal);
            if (start < 0) return new List<string>();
            string section = end > start ? conflictsText.Substring(start, end - start) : conflictsText.Substring(start);

            List<string> result = new List<string>();
            HashSet<string> seen = new HashSet<string>();
            foreach (Match m in Regex.Matches(section, @"^Left\s+(\d+)(.*)$", RegexOptions.Multiline))
            {
                string id = m.Groups[1].Value;
                if (!seen.Add(id)) continue;
                YScene scene = target.ById.ContainsKey(id) ? target : mine;
                string node = scene.NodeOf(id);
                string where = node != null && node != "scene" ? scene.PathOf(node, prefabName) : "Scene Settings";
                string theirs = m.Groups[2].Value.Trim();
                string reason = theirs.StartsWith("delete") ? "it was deleted in this scene, so it stays deleted"
                              : theirs.Length > 0 ? "this scene also changed it (" + Shorten(theirs) + "), so this scene's version was kept"
                              : "both changed it, so this scene's version was kept";
                result.Add($"{where} ({scene.ComponentLabel(id)}): {reason}");
            }
            return result;
        }

        // Trims long text for the report.
        private static string Shorten(string s) => s.Length > 80 ? s.Substring(0, 77) + "..." : s;
    }
}
