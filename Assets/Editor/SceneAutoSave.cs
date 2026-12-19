/*
 * ====================================================================================================
 * SceneAutoSave.cs  (Editor tool: Tools > Scene Auto Save)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant), then edited, updated and iterated
 *    on with Claude Code over several rounds of testing and feedback.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Automatically saves your work in the Unity editor so a crash or freeze can't lose much. Every few minutes, and each
 *  time you press Play, it saves every open scene that has unsaved changes plus any changed assets (prefabs, items,
 *  ScriptableObjects). It never runs in the built game.
 *
 * FEATURES
 *  - Timer save: every 2, 5 or 10 minutes (choose under Tools > Scene Auto Save). Default is 5.
 *  - Play save: saves right before entering Play mode, so a crash while playing can't lose edit-mode work.
 *  - Never saves while the game is playing, so changes made during Play mode are never written to the scene.
 *  - Skips untitled scenes that were never saved, and waits if Unity is compiling or importing.
 *  - Tools > Scene Auto Save > Enabled turns it on/off; Save Now saves immediately. Settings are stored per computer (EditorPrefs).
 *
 * HOW TO ADD ONTO IT
 *  - To add another interval, copy one of the Set/Check menu pairs at the bottom (e.g. Set5/Check5) and change the number and priority.
 *  - To save at another moment (e.g. after building lighting), subscribe a method to the matching EditorApplication event in the
 *    static constructor and call Save("reason") from it.
 *  - Keep the isPlaying check in Save(): removing it would let Play-mode changes be saved into the scene.
 * ====================================================================================================
 */

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Editor-only auto-save. Every few minutes, and each time you press Play, it saves every open scene that has
// unsaved changes, plus any other changed assets (prefabs, items, ScriptableObjects). Settings are per computer,
// under Tools > Scene Auto Save. Untitled scenes that were never saved are skipped, and nothing is saved during
// Play mode, so Play-mode changes are never written.
// [InitializeOnLoad] makes Unity run the static constructor below every time the editor loads or scripts recompile.
[InitializeOnLoad]
public static class SceneAutoSave
{
    // SETTINGS: stored in EditorPrefs (per computer, not in the project), so each teammate can choose their own.
    private const string EnabledKey = "SceneAutoSave.Enabled";
    private const string MinutesKey = "SceneAutoSave.Minutes";
    private const string Menu = "Tools/Scene Auto Save/";

    private static double nextSaveTime;

    private static bool Enabled
    {
        get => EditorPrefs.GetBool(EnabledKey, true);
        set => EditorPrefs.SetBool(EnabledKey, value);
    }

    private static int Minutes
    {
        get => Mathf.Max(1, EditorPrefs.GetInt(MinutesKey, 5));
        set => EditorPrefs.SetInt(MinutesKey, value);
    }

    // STARTUP: schedule the first save and hook into the editor's update loop and Play-mode changes.
    static SceneAutoSave()
    {
        ScheduleNext();
        EditorApplication.update += OnUpdate;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    private static void ScheduleNext() => nextSaveTime = EditorApplication.timeSinceStartup + Minutes * 60.0;

    // TIMER: runs every editor frame; saves once the scheduled time has passed, then schedules the next one.
    private static void OnUpdate()
    {
        if (EditorApplication.timeSinceStartup < nextSaveTime) return;
        ScheduleNext();
        if (Enabled) Save("timer");
    }

    // Save just before entering Play mode, so a crash during play cannot lose edit-mode work.
    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode && Enabled) Save("entering Play mode");
    }

    // SAVING: saves every loaded scene that has unsaved changes and a file path, then saves changed assets.
    // reason is only used in the Console message so you can see why a save happened.
    private static void Save(string reason)
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        // Allowed while leaving edit mode (that is the point of the Play-mode save), never while actually playing.
        if (EditorApplication.isPlaying) return;

        int saved = 0;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded || !scene.isDirty || string.IsNullOrEmpty(scene.path)) continue;
            if (EditorSceneManager.SaveScene(scene)) saved++;
            else Debug.LogWarning($"[Auto Save] Could not save '{scene.path}'.");
        }
        AssetDatabase.SaveAssets();

        if (saved > 0)
            Debug.Log($"[Auto Save] Saved {saved} scene(s) ({reason}) at {System.DateTime.Now:HH:mm:ss}.");
    }

    // MENU: Tools > Scene Auto Save > Enabled (the validate method below shows the tick mark).
    [MenuItem(Menu + "Enabled", priority = 0)]
    private static void ToggleEnabled()
    {
        Enabled = !Enabled;
        ScheduleNext();
        Debug.Log($"[Auto Save] {(Enabled ? $"On, every {Minutes} minutes and when entering Play mode" : "Off")}.");
    }

    [MenuItem(Menu + "Enabled", true)]
    private static bool ToggleEnabledValidate()
    {
        UnityEditor.Menu.SetChecked(Menu + "Enabled", Enabled);
        return true;
    }

    [MenuItem(Menu + "Save Now", priority = 1)]
    private static void SaveNow() => Save("Save Now");

    // MENU: interval choices. Each Set method changes the interval; each Check method shows the tick on the current one.
    [MenuItem(Menu + "Every 2 Minutes", priority = 20)] private static void Set2() => SetMinutes(2);
    [MenuItem(Menu + "Every 5 Minutes", priority = 21)] private static void Set5() => SetMinutes(5);
    [MenuItem(Menu + "Every 10 Minutes", priority = 22)] private static void Set10() => SetMinutes(10);

    [MenuItem(Menu + "Every 2 Minutes", true)] private static bool Check2() => CheckMinutes(2);
    [MenuItem(Menu + "Every 5 Minutes", true)] private static bool Check5() => CheckMinutes(5);
    [MenuItem(Menu + "Every 10 Minutes", true)] private static bool Check10() => CheckMinutes(10);

    private static void SetMinutes(int minutes)
    {
        Minutes = minutes;
        ScheduleNext();
        Debug.Log($"[Auto Save] Interval set to {minutes} minutes.");
    }

    private static bool CheckMinutes(int minutes)
    {
        UnityEditor.Menu.SetChecked($"{Menu}Every {minutes} Minutes", Minutes == minutes);
        return true;
    }
}
