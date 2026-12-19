/*
 * ====================================================================================================
 * StoryFlagChecker.cs  (Editor window: Tools > Story > Flag Checker)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant), then edited, updated and iterated
 *    on with Claude Code over several rounds of testing and feedback.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Checks the whole story setup for flag mistakes without having to play the game. It reads every flag and event ID in
 *  the chosen scenes and in the ObjectiveDatabase, and reports problems that would otherwise only show up as "nothing
 *  happens" during play.
 *
 * FEATURES
 *  - Problems tab: flags that something needs but nothing ever sets (with a "did you mean" suggestion), flags with a stray space,
 *    events with no Event ID, two objects sharing a once-only Event ID, events that can never play because an earlier event always
 *    wins, and FlagGates pointing at events that don't exist.
 *  - All Flags tab: every flag with who sets it and who needs it; click an entry to select that object in the scene.
 *  - Live tab (Play mode): shows the flags set so far and lets you set a flag to skip ahead while testing.
 *  - Scenes that aren't open are opened in the background for the check and closed again; disabled components are skipped.
 *
 * HOW TO ADD ONTO IT
 *  - New script with flag fields: add its field names to the Fields table at the top with what they mean (Sets, Needs,
 *    HiddenWhen, EventId, NeedsEvent). Any component with those field names is picked up automatically.
 *  - New kind of check: add it in Analyse(), using refs (everything collected) and AddProblem(type, title, detail, where).
 *  - Things that set flags from UnityEvents (e.g. a button calling FlagTracker.SetFlag) are read in Collect(); extend it there
 *    for other method names.
 * ====================================================================================================
 */

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/*
 * Tools > Story > Flag Checker
 *
 * Reads every flag and event ID in the chosen scenes (and the ObjectiveDatabase) and reports mistakes that are
 * otherwise only found by playing:
 *   - a flag something waits for, but nothing ever sets (usually a typo; it suggests the closest real flag)
 *   - a flag with a space at the start or end (it never matches)
 *   - a StoryInteractable event with no Event ID (it never plays)
 *   - two different objects in one scene sharing an Event ID (finishing one also finishes the other)
 *   - a FlagGate's "Hide When Event Complete" naming an event that does not exist
 * The "All Flags" tab lists who sets and who needs each flag; click an entry to select that object.
 * The "Live" tab (Play mode) shows the flags set so far and can set a flag to skip ahead while testing.
 *
 * Scenes that are not open are opened in the background for the check and closed again afterwards.
 */
public class StoryFlagChecker : EditorWindow
{
    // What a value in a field means: it SETS a flag, NEEDS a flag, HIDES when a flag is set, is an EVENT ID, or NEEDS an event.
    private enum Use { Sets, Needs, HiddenWhen, EventId, NeedsEvent }

    // Field name -> what a value in that field means. Field names are shared across the story scripts.
    private static readonly Dictionary<string, Use> Fields = new Dictionary<string, Use>
    {
        { "flagsToSet", Use.Sets },            // StoryInteractable, DialogueChoices, FlagGate, ScriptedTriggerZone, ClockPuzzle, Gramophone records
        { "solvedFlag", Use.Sets },            // ClockPuzzle
        { "_SolvedFlagName", Use.Sets },       // ComboLockPuzzle, SafeLockPuzzle
        { "unwoundFlag", Use.Sets },           // Gramophone
        { "completionFlag", Use.Sets },        // ObjectiveDatabase (set automatically when the objective completes)
        { "requiredFlags", Use.Needs },
        { "menuRequiredFlags", Use.Needs },    // Gramophone, DialogueChoices
        { "unlockedFlags", Use.Needs },        // SwingDoor
        { "repairedFlag", Use.Needs },         // Gramophone (stays broken until this flag is set)
        { "unlockFlag", Use.Needs },           // ObjectiveDatabase task
        { "completeFlag", Use.Needs },         // ObjectiveDatabase task
        { "finishFlag", Use.Needs },           // ObjectiveDatabase
        { "hiddenWhenFlags", Use.HiddenWhen },
        { "menuHiddenWhenFlags", Use.HiddenWhen }, // DialogueChoices
        { "hiddenWhenAllFlags", Use.HiddenWhen },  // DialogueChoices options and responses
        { "menuHiddenWhenAllFlags", Use.HiddenWhen }, // DialogueChoices (whole menu)
        { "flagsToClear", Use.Needs },         // DialogueChoices (counted as "needs" so a misspelt flag shows up as never set)
        { "eventId", Use.EventId },
        { "hideWhenEventComplete", Use.NeedsEvent }, // FlagGate
    };

    // One flag/event value found somewhere: the value, what it means, and where it was found (scene, object, component, field).
    private class Ref
    {
        public string value;
        public Use use;
        public string scenePath;   // null for assets
        public string[] objectPath; // hierarchy names, root first
        public Object asset;
        public string component;
        public string field;

        public string SceneName => string.IsNullOrEmpty(scenePath) ? "" : System.IO.Path.GetFileNameWithoutExtension(scenePath);
        public string Where => asset != null
            ? $"{asset.name} (asset) > {field}"
            : $"{SceneName}: {string.Join("/", objectPath)} > {component}.{field}";
        public string Owner => asset != null ? asset.name + "|" + field : scenePath + "|" + string.Join("/", objectPath) + "|" + component;
    }

    // One reported mistake: a title, an explanation, and the places involved (clickable in the window).
    private class Problem
    {
        public string title;
        public string detail;
        public MessageType type;
        public List<Ref> refs = new List<Ref>();
    }

    [Serializable] private class SceneChoice { public string path; public bool include = true; }

    private List<SceneChoice> scenes = new List<SceneChoice>();
    private readonly List<Ref> refs = new List<Ref>();
    private readonly List<Problem> problems = new List<Problem>();
    private string report = "";
    private bool hasRun;
    private int tab;
    private Vector2 scroll;
    private string search = "";
    private string liveSearch = "";
    private string flagToSet = "";
    private readonly HashSet<string> openFlags = new HashSet<string>();
    private readonly HashSet<Problem> openProblems = new HashSet<Problem>();

    // MENU: opens the window.
    [MenuItem("Tools/Story/Flag Checker")]
    private static void Open() => GetWindow<StoryFlagChecker>("Flag Checker");

    // Window lifecycle: load the scene list when opened, and refresh the Live tab while playing.
    private void OnEnable() => LoadSceneList();
    private void OnInspectorUpdate() { if (tab == 2 && Application.isPlaying) Repaint(); }

    // Fills the scene list from the Build Settings; whether each scene is included is remembered per computer.
    private void LoadSceneList()
    {
        scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled && !string.IsNullOrEmpty(s.path))
            .Select(s => new SceneChoice { path = s.path, include = EditorPrefs.GetBool(PrefKey(s.path), true) })
            .ToList();
    }

    private static string PrefKey(string path) => "StoryFlagChecker.include." + path;

    // ---------------------------------------------------------------- UI

    // WINDOW LAYOUT: scene ticks, the Check button, and the three tabs.
    private void OnGUI()
    {
        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("Scenes to check (from Build Settings)", EditorStyles.boldLabel);
        foreach (SceneChoice s in scenes)
        {
            bool now = EditorGUILayout.ToggleLeft(System.IO.Path.GetFileNameWithoutExtension(s.path), s.include);
            if (now != s.include) { s.include = now; EditorPrefs.SetBool(PrefKey(s.path), now); }
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(Application.isPlaying))
                if (GUILayout.Button(new GUIContent("Run Check", Application.isPlaying ? "Stop Play mode to run the check." : ""), GUILayout.Height(26)))
                    RunCheck();
            using (new EditorGUI.DisabledScope(!hasRun))
                if (GUILayout.Button("Copy Report", GUILayout.Height(26), GUILayout.Width(110)))
                {
                    EditorGUIUtility.systemCopyBuffer = report;
                    ShowNotification(new GUIContent("Report copied"));
                }
            if (GUILayout.Button("Refresh List", GUILayout.Height(26), GUILayout.Width(95))) LoadSceneList();
        }

        tab = GUILayout.Toolbar(tab, new[] { $"Problems{(hasRun ? $" ({problems.Count})" : "")}", "All Flags", "Live (Play mode)" });
        scroll = EditorGUILayout.BeginScrollView(scroll);
        if (tab == 0) DrawProblems();
        else if (tab == 1) DrawAllFlags();
        else DrawLive();
        EditorGUILayout.EndScrollView();
    }

    // Problems tab: each problem as a foldout with its explanation and clickable locations.
    private void DrawProblems()
    {
        if (!hasRun) { EditorGUILayout.HelpBox("Press Run Check.", MessageType.Info); return; }
        if (problems.Count == 0)
        {
            EditorGUILayout.HelpBox($"No problems found. {refs.Count} flag/event references checked.", MessageType.Info);
            return;
        }
        foreach (Problem p in problems)
        {
            EditorGUILayout.HelpBox(p.title + (string.IsNullOrEmpty(p.detail) ? "" : "\n" + p.detail), p.type);
            bool open = openProblems.Contains(p);
            bool now = EditorGUILayout.Foldout(open, $"Where ({p.refs.Count})", true);
            if (now != open) { if (now) openProblems.Add(p); else openProblems.Remove(p); }
            if (now) foreach (Ref r in p.refs) DrawRef(r, "");
            EditorGUILayout.Space(2);
        }
    }

    // All Flags tab: every flag (searchable), with what sets it and what needs it.
    private void DrawAllFlags()
    {
        if (!hasRun) { EditorGUILayout.HelpBox("Press Run Check.", MessageType.Info); return; }
        search = EditorGUILayout.TextField("Search", search);
        var byFlag = refs.Where(r => r.use != Use.EventId && r.use != Use.NeedsEvent)
            .GroupBy(r => r.value.Trim()).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase);
        foreach (var g in byFlag)
        {
            if (!string.IsNullOrEmpty(search) && g.Key.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
            int sets = g.Count(r => r.use == Use.Sets), needs = g.Count(r => r.use == Use.Needs), hides = g.Count(r => r.use == Use.HiddenWhen);
            string mark = sets == 0 && needs > 0 ? "  ✖ never set" : sets > 0 && needs == 0 && hides == 0 ? "  (not used by anything)" : "";
            bool open = openFlags.Contains(g.Key);
            bool now = EditorGUILayout.Foldout(open, $"{g.Key}    set by {sets} · needed by {needs} · hides {hides}{mark}", true);
            if (now != open) { if (now) openFlags.Add(g.Key); else openFlags.Remove(g.Key); }
            if (!now) continue;
            foreach (Ref r in g.OrderBy(r => r.use)) DrawRef(r, r.use == Use.Sets ? "sets" : r.use == Use.Needs ? "needs" : "hidden when");
        }
    }

    // One clickable location line; clicking selects the object (opening its scene if needed).
    private void DrawRef(Ref r, string label)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Space(16);
            if (!string.IsNullOrEmpty(label)) GUILayout.Label(label, GUILayout.Width(75));
            if (GUILayout.Button(r.Where, EditorStyles.linkLabel)) Select(r);
        }
    }

    // Live tab: the flags and completed events in FlagTracker right now, plus a box to set a flag while playing.
    private void DrawLive()
    {
        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Enter Play mode to see the flags set so far. You can also set a flag here to skip ahead while testing.", MessageType.Info);
            return;
        }
        FlagTracker tracker = FlagTracker.Current;
        using (new EditorGUILayout.HorizontalScope())
        {
            flagToSet = EditorGUILayout.TextField("Set flag", flagToSet);
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(flagToSet)))
                if (GUILayout.Button("Set", GUILayout.Width(60))) { tracker.SetFlag(flagToSet.Trim()); flagToSet = ""; }
        }
        liveSearch = EditorGUILayout.TextField("Search", liveSearch);

        List<string> flags = tracker.Flags.OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
        EditorGUILayout.LabelField($"Flags set ({flags.Count})", EditorStyles.boldLabel);
        foreach (string f in flags)
            if (string.IsNullOrEmpty(liveSearch) || f.IndexOf(liveSearch, StringComparison.OrdinalIgnoreCase) >= 0)
                EditorGUILayout.SelectableLabel(f, GUILayout.Height(16));

        List<string> done = tracker.CompletedEvents.OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField($"Finished events ({done.Count})", EditorStyles.boldLabel);
        foreach (string e in done)
            if (string.IsNullOrEmpty(liveSearch) || e.IndexOf(liveSearch, StringComparison.OrdinalIgnoreCase) >= 0)
                EditorGUILayout.SelectableLabel(e, GUILayout.Height(16));
    }

    // ---------------------------------------------------------------- Collect

    private readonly List<Problem> orderProblems = new List<Problem>();

    // CHECK: opens each chosen scene (in the background if needed), collects every component's flags, reads the
    // ObjectiveDatabase, closes scenes it opened, then runs Analyse().
    private void RunCheck()
    {
        refs.Clear();
        problems.Clear();
        orderProblems.Clear();
        openProblems.Clear();

        var opened = new List<Scene>();
        try
        {
            List<SceneChoice> chosen = scenes.Where(s => s.include).ToList();
            for (int i = 0; i < chosen.Count; i++)
            {
                EditorUtility.DisplayProgressBar("Flag Checker", "Reading " + chosen[i].path, (float)i / Mathf.Max(1, chosen.Count));
                Scene scene = SceneManager.GetSceneByPath(chosen[i].path);
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    scene = EditorSceneManager.OpenScene(chosen[i].path, OpenSceneMode.Additive);
                    opened.Add(scene);
                }
                foreach (GameObject root in scene.GetRootGameObjects())
                    foreach (MonoBehaviour mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        // Unticked components never run (e.g. the old door script left behind by Set Up Swing Door).
                        if (mb == null || !mb.enabled) continue;
                        var so = new SerializedObject(mb);
                        Collect(so, scene.path, PathOf(mb.transform), mb.GetType().Name, null);
                        if (mb is StoryInteractable) CheckEventOrder(so, scene.path, PathOf(mb.transform));
                    }
            }

            foreach (string guid in AssetDatabase.FindAssets("t:ObjectiveDatabase"))
            {
                var db = AssetDatabase.LoadAssetAtPath<ObjectiveDatabase>(AssetDatabase.GUIDToAssetPath(guid));
                if (db != null) Collect(new SerializedObject(db), null, null, nameof(ObjectiveDatabase), db);
            }
        }
        finally
        {
            foreach (Scene s in opened) EditorSceneManager.CloseScene(s, true);
            EditorUtility.ClearProgressBar();
        }

        Analyse();
        hasRun = true;
        tab = 0;
        Debug.Log("Flag Checker:\n" + report);
    }

    // Walks every field of one component and records each value whose field name is in the Fields table,
    // plus SetFlag calls in its UnityEvents.
    private void Collect(SerializedObject so, string scenePath, string[] objectPath, string component, Object asset)
    {
        SerializedProperty it = so.GetIterator();
        bool enter = true;
        while (it.Next(enter))
        {
            enter = true;
            if (it.propertyType != SerializedPropertyType.String) continue;
            enter = false; // do not walk into a string's characters

            string path = it.propertyPath;
            string value = it.stringValue;

            // UnityEvent calls to FlagTracker.SetFlag("...") set a flag too.
            if (path.EndsWith(".m_MethodName") && value == "SetFlag")
            {
                string basePath = path.Substring(0, path.Length - ".m_MethodName".Length);
                SerializedProperty arg = so.FindProperty(basePath + ".m_Arguments.m_StringArgument");
                if (arg != null && !string.IsNullOrWhiteSpace(arg.stringValue))
                    Add(arg.stringValue, Use.Sets, scenePath, objectPath, component, Pretty(basePath) + " SetFlag()", asset);
                continue;
            }

            if (!Fields.TryGetValue(FieldName(path), out Use use)) continue;
            if (use == Use.EventId && !CountsAsOnce(so, path)) continue; // repeatable events never record completion that matters
            if (use == Use.EventId && component == nameof(StoryInteractable) && string.IsNullOrWhiteSpace(value))
            {
                Add("", Use.EventId, scenePath, objectPath, component, Pretty(path), asset);
                continue;
            }
            if (string.IsNullOrWhiteSpace(value)) continue; // empty slots are ignored by the game
            Add(value, use, scenePath, objectPath, component, Pretty(path), asset);
        }
    }

    // An event's ID only matters when the event is once-only (FlagGate and ScriptedTriggerZone events always are).
    // A blank ID on a StoryInteractable is always kept, because that event never plays at all.
    private static bool CountsAsOnce(SerializedObject so, string eventIdPath)
    {
        SerializedProperty id = so.FindProperty(eventIdPath);
        if (id != null && string.IsNullOrWhiteSpace(id.stringValue)) return true;
        int dot = eventIdPath.LastIndexOf('.');
        string once = (dot < 0 ? "" : eventIdPath.Substring(0, dot + 1)) + "onceOnly";
        SerializedProperty p = so.FindProperty(once);
        return p == null || p.propertyType != SerializedPropertyType.Boolean || p.boolValue;
    }

    // StoryInteractable plays the FIRST available event whose requirements are met (stance-specific events first).
    // A later event can never play if an earlier one always gets picked instead: the earlier one needs no more
    // flags/items than the later one, is not hidden by them, has the same stance, and either repeats or shares the
    // later one's Event ID (so finishing it also finishes the later one).
    private void CheckEventOrder(SerializedObject so, string scenePath, string[] objectPath)
    {
        var events = new List<(int index, int order, string id, int stance, bool once, HashSet<string> req, HashSet<string> hide, HashSet<Object> items, HashSet<Object> hideItems, string prompt)>();
        void Read(string prefix, int index)
        {
            string P(string f) => prefix + f;
            string id = so.FindProperty(P("eventId"))?.stringValue?.Trim() ?? "";
            if (id == "") return;
            int stance = so.FindProperty(P("requiredStance"))?.enumValueIndex ?? 0;
            events.Add((index, (stance == 0 ? 1000 : 0) + index, id, stance,
                so.FindProperty(P("onceOnly"))?.boolValue ?? false,
                Strings(so.FindProperty(P("requiredFlags"))), Strings(so.FindProperty(P("hiddenWhenFlags"))),
                Objects(so.FindProperty(P("requiredItems"))), Objects(so.FindProperty(P("hiddenWhenItems"))),
                so.FindProperty(P("prompt"))?.stringValue ?? ""));
        }
        Read("", 0);
        SerializedProperty extra = so.FindProperty("additionalEvents");
        if (extra != null)
            for (int i = 0; i < extra.arraySize; i++) Read($"additionalEvents.Array.data[{i}].", i + 1);

        foreach (var a in events)
            foreach (var b in events)
            {
                if (a.order >= b.order || a.stance != b.stance) continue;
                if (a.once && a.id != b.id) continue; // a finishes and steps aside, then b can play
                if (!a.req.IsSubsetOf(b.req) || !a.items.IsSubsetOf(b.items)) continue;
                if (a.hide.Overlaps(b.req) || a.hideItems.Overlaps(b.items)) continue;
                string Name(int i) => i == 0 ? "main event" : $"Additional Events element {i - 1}";
                orderProblems.Add(new Problem
                {
                    type = MessageType.Error,
                    title = $"{string.Join("/", objectPath)}: \"{b.prompt}\" ({Name(b.index)}, ID {b.id}) can never play, because \"{a.prompt}\" ({Name(a.index)}, ID {a.id}) is always picked first.",
                    detail = $"If these are two versions of the same moment, add one of the later event's extra flags (e.g. \"{b.req.Except(a.req).FirstOrDefault() ?? "?"}\") to the earlier event's Hidden When Flags.",
                    refs = new List<Ref> { new Ref { value = b.id, use = Use.EventId, scenePath = scenePath, objectPath = objectPath, component = nameof(StoryInteractable), field = b.index == 0 ? "eventId" : $"additionalEvents[{b.index - 1}]" } },
                });
            }
    }

    // Helper: the non-empty strings in a string array field.
    private static HashSet<string> Strings(SerializedProperty array)
    {
        var set = new HashSet<string>();
        if (array == null || !array.isArray) return set;
        for (int i = 0; i < array.arraySize; i++)
        {
            string s = array.GetArrayElementAtIndex(i).stringValue;
            if (!string.IsNullOrWhiteSpace(s)) set.Add(s.Trim());
        }
        return set;
    }

    // Helper: the non-null objects in an object array field.
    private static HashSet<Object> Objects(SerializedProperty array)
    {
        var set = new HashSet<Object>();
        if (array == null || !array.isArray) return set;
        for (int i = 0; i < array.arraySize; i++)
        {
            Object o = array.GetArrayElementAtIndex(i).objectReferenceValue;
            if (o != null) set.Add(o);
        }
        return set;
    }

    // Records one found value (trimmed values are compared later, so stray spaces can be reported).
    private void Add(string value, Use use, string scenePath, string[] objectPath, string component, string field, Object asset)
    {
        refs.Add(new Ref { value = value, use = use, scenePath = scenePath, objectPath = objectPath, component = component, field = field, asset = asset });
    }

    // "additionalEvents.Array.data[2].requiredFlags.Array.data[0]" -> "requiredFlags"
    private static string FieldName(string path)
    {
        string p = path;
        while (true)
        {
            int i = p.LastIndexOf(".Array.data[", StringComparison.Ordinal);
            if (i < 0 || !p.EndsWith("]")) break;
            p = p.Substring(0, i);
        }
        int dot = p.LastIndexOf('.');
        return dot < 0 ? p : p.Substring(dot + 1);
    }

    // "additionalEvents.Array.data[2].requiredFlags.Array.data[0]" -> "additionalEvents[2].requiredFlags[0]"
    private static string Pretty(string path) => path.Replace(".Array.data[", "[");

    // Helper: the hierarchy names from the root down to this object.
    private static string[] PathOf(Transform t)
    {
        var names = new List<string>();
        for (; t != null; t = t.parent) names.Add(t.name);
        names.Reverse();
        return names.ToArray();
    }

    // ---------------------------------------------------------------- Analyse

    // ANALYSE: compares everything collected and builds the problem list (each check is commented inside).
    private void Analyse()
    {
        var setFlags = new HashSet<string>(refs.Where(r => r.use == Use.Sets).Select(r => r.value));
        var sb = new StringBuilder();

        // Spaces at either end: the flag never matches the same name without them.
        foreach (var g in refs.Where(r => r.use != Use.EventId && r.value != r.value.Trim()).GroupBy(r => r.value))
            AddProblem(MessageType.Error, $"Flag \"{g.Key}\" has a space at the start or end, so it will never match \"{g.Key.Trim()}\".",
                "Remove the space in each place below.", g);

        // Needed but never set.
        foreach (var g in refs.Where(r => r.use == Use.Needs && !setFlags.Contains(r.value)).GroupBy(r => r.value))
        {
            if (g.Key != g.Key.Trim() && setFlags.Contains(g.Key.Trim())) continue; // already reported as a space problem
            string hint = Suggest(g.Key, setFlags);
            AddProblem(MessageType.Error, $"Nothing ever sets \"{g.Key}\", so everything waiting for it stays locked." + hint,
                "Fix the spelling, or add this flag to the Flags To Set of whatever should unlock it.", g);
        }

        // Hidden-when flags never set: harmless, but the path never closes (often a typo).
        foreach (var g in refs.Where(r => r.use == Use.HiddenWhen && !setFlags.Contains(r.value)).GroupBy(r => r.value))
            AddProblem(MessageType.Warning, $"\"Hidden When\" flag \"{g.Key}\" is never set, so this never hides." + Suggest(g.Key, setFlags),
                null, g);

        // StoryInteractable events without an Event ID never play.
        foreach (Ref r in refs.Where(r => r.use == Use.EventId && r.value == ""))
            AddProblem(MessageType.Error, "A StoryInteractable event has no Event ID, so it never plays.",
                "Give it a unique Event ID (or delete the empty event).", new[] { r });

        // The same Event ID on different objects in one scene: finishing one finishes both.
        var ids = refs.Where(r => r.use == Use.EventId && r.value != "").ToList();
        foreach (var g in ids.GroupBy(r => r.scenePath + "\n" + r.value.Trim()))
        {
            var owners = g.Select(r => r.Owner + "|" + r.field).Distinct().Count();
            if (owners < 2) continue;
            AddProblem(MessageType.Warning, $"Once-only Event ID \"{g.First().value}\" is used more than once in {g.First().SceneName}.",
                "Event IDs are shared: once one of these finishes, the others count as finished too. That is right for two versions of the same moment (e.g. with and without a hint); otherwise give each a different ID.", g);
        }

        // FlagGate "Hide When Event Complete" pointing at an event that does not exist.
        var allIds = new HashSet<string>(ids.Select(r => r.value.Trim()));
        foreach (var g in refs.Where(r => r.use == Use.NeedsEvent && !allIds.Contains(r.value.Trim())).GroupBy(r => r.value))
            AddProblem(MessageType.Error, $"\"Hide When Event Complete\" names event \"{g.Key}\", but no event has that ID." + Suggest(g.Key, allIds), null, g);

        problems.AddRange(orderProblems);

        // Report text
        int errors = problems.Count(p => p.type == MessageType.Error), warnings = problems.Count(p => p.type == MessageType.Warning);
        sb.AppendLine($"Scenes: {string.Join(", ", scenes.Where(s => s.include).Select(s => System.IO.Path.GetFileNameWithoutExtension(s.path)))}");
        sb.AppendLine($"{refs.Count} references, {errors} error(s), {warnings} warning(s).");
        foreach (Problem p in problems)
        {
            sb.AppendLine();
            sb.AppendLine((p.type == MessageType.Error ? "ERROR: " : "WARNING: ") + p.title);
            if (!string.IsNullOrEmpty(p.detail)) sb.AppendLine("  " + p.detail);
            foreach (Ref r in p.refs) sb.AppendLine("   - " + r.Where);
        }
        var unused = refs.Where(r => r.use == Use.Sets).Select(r => r.value.Trim()).Distinct()
            .Where(f => !refs.Any(r => (r.use == Use.Needs || r.use == Use.HiddenWhen) && r.value.Trim() == f))
            .OrderBy(f => f).ToList();
        if (unused.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Set but not used by anything (harmless): " + string.Join(", ", unused));
        }
        report = sb.ToString();
    }

    // Adds one problem to the list.
    private void AddProblem(MessageType type, string title, string detail, IEnumerable<Ref> where)
    {
        problems.Add(new Problem { type = type, title = title, detail = detail, refs = where.ToList() });
    }

    // " Did you mean "x"?" for the closest known name, if one is close enough to be a likely typo.
    private static string Suggest(string missing, IEnumerable<string> known)
    {
        string m = missing.Trim();
        var best = known.Select(k => (k, d: k.Equals(m, StringComparison.OrdinalIgnoreCase) ? 0 : Distance(m.ToLowerInvariant(), k.ToLowerInvariant())))
            .Where(x => x.d <= Math.Max(2, m.Length / 5)).OrderBy(x => x.d).Take(2).Select(x => $"\"{x.k}\"").ToList();
        return best.Count == 0 ? "" : $" Did you mean {string.Join(" or ", best)}?";
    }

    // Edit distance between two strings, used by Suggest() to find the closest real flag to a typo.
    private static int Distance(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (int j = 0; j <= b.Length; j++) d[0, j] = j;
        for (int i = 1; i <= a.Length; i++)
            for (int j = 1; j <= b.Length; j++)
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
        return d[a.Length, b.Length];
    }

    // ---------------------------------------------------------------- Select

    // Selects and pings the object a location refers to, opening its scene first if it isn't open.
    private void Select(Ref r)
    {
        if (r.asset != null) { Selection.activeObject = r.asset; EditorGUIUtility.PingObject(r.asset); return; }

        Scene scene = SceneManager.GetSceneByPath(r.scenePath);
        if (!scene.IsValid() || !scene.isLoaded)
        {
            if (Application.isPlaying) { ShowNotification(new GUIContent("Open " + r.SceneName + " first")); return; }
            scene = EditorSceneManager.OpenScene(r.scenePath, OpenSceneMode.Additive);
        }
        GameObject found = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name != r.objectPath[0]) continue;
            Transform t = root.transform;
            for (int i = 1; i < r.objectPath.Length && t != null; i++)
            {
                Transform next = null;
                foreach (Transform child in t) if (child.name == r.objectPath[i]) { next = child; break; }
                t = next;
            }
            if (t != null) { found = t.gameObject; break; }
        }
        if (found == null) { ShowNotification(new GUIContent("Object not found (renamed?)")); return; }
        Selection.activeGameObject = found;
        EditorGUIUtility.PingObject(found);
    }
}
