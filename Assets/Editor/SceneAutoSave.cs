using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Editor-only auto-save. Every few minutes, and each time you press Play, it saves every open scene that has
// unsaved changes, plus any other changed assets (prefabs, items, ScriptableObjects). Settings are per computer,
// under Tools > Scene Auto Save. Untitled scenes that were never saved are skipped, and nothing is saved during
// Play mode, so Play-mode changes are never written.
[InitializeOnLoad]
public static class SceneAutoSave
{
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

    static SceneAutoSave()
    {
        ScheduleNext();
        EditorApplication.update += OnUpdate;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    private static void ScheduleNext() => nextSaveTime = EditorApplication.timeSinceStartup + Minutes * 60.0;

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
