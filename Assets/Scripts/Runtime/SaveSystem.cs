/*
 * ====================================================================================================
 * SaveSystem.cs  (shared helper, not something to add to a GameObject)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Everything to do with keeping or going back to the player's progress:
 *   1. SAVE (one save slot): writes the game's progress and where the player is standing to a file on the computer, so
 *      it's still there after the game is closed. Saving again overwrites it. The main menu's Continue button loads it.
 *   2. NEW GAME: wipes this playthrough's progress (main menu Start button).
 *   3. RESTART (pause menu): every time a new objective starts, a copy of the progress at that moment is kept in memory
 *      (a "checkpoint"). Restart puts that copy back and places the player at the objective's Objective Anchor, so the
 *      objective can be played again from its start. Restart never touches the save file.
 *   4. Putting the player in the right place after a scene loads (for Continue and Restart).
 *
 *  WHAT "PROGRESS" MEANS (everything the game remembers between scenes; all of it is saved and restored):
 *   - FlagTracker: the story flags and completed events (objectives, tasks, doors, NPC lines... all depend on these).
 *   - Database: the player's items and any item descriptions that changed.
 *   - SwingDoor: which doors were left open or closed.
 *   - Gramophone: plays left and speed.
 *  Things that only exist while a scene is loaded (e.g. half-turned lock cylinders) aren't remembered between scenes
 *  either, so they start fresh after Continue or Restart, the same as after using the Chronolocket.
 *
 * WHERE THE SAVE FILE IS
 *  Application.persistentDataPath + "/save.json". On a Mac: ~/Library/Application Support/<company>/<product>/save.json.
 *  On Windows: %USERPROFILE%/AppData/LocalLow/<company>/<product>/save.json. It's plain text (JSON) so it can be read
 *  when testing. Tools > Save System > Delete Save File removes it; Tools > Save System > Show Save File opens the folder.
 *
 * ONE SAVE, AND "ANOTHER PLAYTHROUGH'S SAVE"
 *  Every playthrough gets an ID when it starts (New Game) or is continued (Continue keeps the save's ID). The save file
 *  stores the ID. Saving checks it: same playthrough -> overwrite quietly; a different playthrough -> the pause menu (or
 *  save point) asks "overwrite?" first (SaveBelongsToAnotherPlaythrough).
 *
 * HOW TO ADD ONTO IT
 *  - Something new that should be remembered: add a field to GameState, fill it in Capture() and put it back in Apply().
 *  - Changing what's in the file: bump SaveFile.version, so old files can be recognised.
 * ====================================================================================================
 */

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/**
 * Save file, New Game, Continue and Restart-objective support. All static: call SaveSystem.Save(), SaveSystem.NewGame()...
 */
public static class SaveSystem
{
    public const string MainMenuScene = "mainMenu";
    private const string FileName = "save.json";
    public static string SavePath => Path.Combine(Application.persistentDataPath, FileName);

    // ---------------------------------------------------------------------------------------------
    // WHAT GOES IN THE FILE. JsonUtility (Unity's built-in JSON writer) can't write Dictionaries, so they are stored as
    // lists of small entries.
    // ---------------------------------------------------------------------------------------------
    [Serializable] public class TextEntry { public string key; public string text; }
    [Serializable] public class DoorEntry { public string key; public bool open; }
    [Serializable] public class GramophoneEntry { public string key; public int plays; public int speedIndex; }

    // All the progress (see WHAT "PROGRESS" MEANS above).
    [Serializable]
    public class GameState
    {
        public List<string> flags = new List<string>();
        public List<string> completed = new List<string>();
        public List<string> items = new List<string>();
        public List<TextEntry> descriptions = new List<TextEntry>();
        public List<DoorEntry> doors = new List<DoorEntry>();
        public List<GramophoneEntry> gramophones = new List<GramophoneEntry>();
    }

    // A place to put the player: which scene, where, and which way they're looking.
    [Serializable]
    public class Spot
    {
        public string scene;
        public Vector3 position;
        public float yaw;   // turning left/right (degrees)
        public float pitch; // looking up/down (degrees)
    }

    // The progress at the moment an objective started, used by Restart.
    [Serializable]
    public class Checkpoint
    {
        public string objectiveId;
        public GameState state;
        public Spot spot; // where the player was when it started (used if the objective has no Objective Anchor)
    }

    [Serializable]
    public class SaveFile
    {
        public int version = 1;
        public string playthroughId;
        public string savedAt;       // e.g. "2026-12-14 21:40", for showing on the main menu if wanted
        public string objectiveName; // the Current Lead when saved, for the same reason
        public Spot spot;
        public GameState state;
        public Checkpoint checkpoint; // so Restart still works after Continue
    }

    // ---------------------------------------------------------------------------------------------
    // STATE KEPT WHILE THE GAME RUNS
    // ---------------------------------------------------------------------------------------------
    private static string playthroughId;
    private static Checkpoint checkpoint;
    private static GameState pendingItems; // items to give back once the next scene (and its Database) has loaded
    private static Spot pendingSpot;       // where to put the player once the next scene has loaded
    private static bool restoring;         // true while progress is being put back, so it isn't mistaken for a new objective
    private static ObjectiveDatabase objectives;

    // The current playthrough's ID (made up the first time it's needed, e.g. when testing straight from a game scene).
    public static string PlaythroughId
    {
        get
        {
            if (string.IsNullOrEmpty(playthroughId)) playthroughId = Guid.NewGuid().ToString("N");
            return playthroughId;
        }
    }

    // Runs once when the game starts: clears the state (needed when Domain Reload is off) and starts listening.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        playthroughId = null;
        checkpoint = null;
        pendingItems = null;
        pendingSpot = null;
        restoring = false;
        objectives = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // After the first scene has loaded: watch story progress, so a checkpoint is taken whenever a new objective starts.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartWatching()
    {
        objectives = ObjectiveDatabase.LoadDefault();
        FlagTracker.Current.Changed += UpdateCheckpoint;
        UpdateCheckpoint();
    }

    // =============================================================================================
    // SAVE FILE
    // =============================================================================================
    public static bool HasSave => File.Exists(SavePath);

    // Reads the save file, or null if there isn't one (or it can't be read).
    public static SaveFile ReadSave()
    {
        try
        {
            if (!HasSave) return null;
            SaveFile file = JsonUtility.FromJson<SaveFile>(File.ReadAllText(SavePath));
            return file != null && file.state != null && file.spot != null ? file : null;
        }
        catch (Exception e)
        {
            Debug.LogWarning("SaveSystem: couldn't read the save file: " + e.Message);
            return null;
        }
    }

    // True when there's a save from a DIFFERENT playthrough (the menu should ask before overwriting it).
    public static bool SaveBelongsToAnotherPlaythrough
    {
        get
        {
            SaveFile file = ReadSave();
            return file != null && file.playthroughId != PlaythroughId;
        }
    }

    // Writes the current progress and the player's position to the save file (overwriting the old save).
    // Returns false (and the reason) if it couldn't be written.
    public static bool Save(out string error)
    {
        error = null;
        Spot spot = CurrentSpot();
        if (spot == null) { error = "No player found to save."; return false; }

        Objective active = objectives != null ? objectives.FindActive(FlagTracker.Current) : null;
        SaveFile file = new SaveFile
        {
            playthroughId = PlaythroughId,
            savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
            objectiveName = active != null ? active.leadText : "",
            spot = spot,
            state = Capture(),
            checkpoint = checkpoint,
        };

        try
        {
            // Write to a temporary file first, then swap it in, so a crash mid-save can't leave a half-written save.
            string temp = SavePath + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(file, true));
            if (File.Exists(SavePath)) File.Delete(SavePath);
            File.Move(temp, SavePath);
            Debug.Log("SaveSystem: saved to " + SavePath);
            return true;
        }
        catch (Exception e)
        {
            error = e.Message;
            Debug.LogError("SaveSystem: couldn't write the save file: " + e.Message);
            return false;
        }
    }

    public static void DeleteSave()
    {
        try { if (HasSave) File.Delete(SavePath); }
        catch (Exception e) { Debug.LogWarning("SaveSystem: couldn't delete the save file: " + e.Message); }
    }

    // =============================================================================================
    // NEW GAME / CONTINUE / RESTART / EXIT
    // =============================================================================================

    // Main menu Start: forget this playthrough's progress and start a new one (the save file is left alone).
    public static void NewGame()
    {
        playthroughId = Guid.NewGuid().ToString("N");
        checkpoint = null;
        pendingSpot = null;
        pendingItems = null;
        Apply(new GameState(), giveItemsNow: false);
        // [Claude Code] Fixed: Apply() queues the fresh state's (empty) item list to be given when the scene loads, which
        // replaced the starting items (Salvatore's Request) with nothing. A new game keeps the starting items instead.
        pendingItems = null;
        Database.ResetToStart(); // only does something if the Database already exists (e.g. after Exit Game)
        PlayerPrefs.DeleteKey("ActivatedPadID"); // so the Chronolocket doesn't move the player onto a pad
    }

    // Main menu Continue, step 1: puts the saved progress back and remembers where to put the player.
    // Returns the scene to load (the caller loads it, e.g. through the loading screen), or null if there's no save.
    public static string PrepareContinue()
    {
        SaveFile file = ReadSave();
        if (file == null || string.IsNullOrEmpty(file.spot.scene)) return null;
        playthroughId = file.playthroughId;
        checkpoint = file.checkpoint != null && file.checkpoint.state != null ? file.checkpoint : null;
        Apply(file.state, giveItemsNow: false);
        pendingSpot = file.spot;
        PlayerPrefs.DeleteKey("ActivatedPadID");
        return file.spot.scene;
    }

    // Continue straight away, without a loading screen.
    public static bool Continue()
    {
        string scene = PrepareContinue();
        if (scene == null) return false;
        LoadScene(scene);
        return true;
    }

    // True when Restart has something to go back to.
    public static bool CanRestart => checkpoint != null && checkpoint.state != null;

    // The name of the objective Restart goes back to (for the confirmation message).
    public static string RestartObjectiveName
    {
        get
        {
            Objective objective = checkpoint != null && objectives != null ? objectives.FindById(checkpoint.objectiveId) : null;
            return objective != null ? objective.leadText : "";
        }
    }

    // Pause menu Restart: put the progress back to how it was when the current objective started, and place the player
    // at that objective's Objective Anchor (or where they were when it started, if it has no anchor). The save file is
    // NOT changed, so Continue still goes back to the last save.
    public static bool RestartObjective()
    {
        if (!CanRestart) return false;
        Objective objective = objectives != null ? objectives.FindById(checkpoint.objectiveId) : null;
        // 1st choice: the objective's Objective Anchor. 2nd: where the player was when the objective started.
        Spot spot = objective != null && objective.HasRestartPoint
            ? new Spot { scene = objective.restartScene, position = objective.restartPosition, yaw = objective.restartYaw, pitch = 0f }
            : checkpoint.spot;

        Apply(checkpoint.state, giveItemsNow: false);
        PlayerPrefs.DeleteKey("ActivatedPadID");
        if (spot != null && !string.IsNullOrEmpty(spot.scene))
        {
            pendingSpot = spot;
            LoadScene(spot.scene);
        }
        else
        {
            // Neither is known: reload this scene, and the player starts where the scene normally starts them.
            pendingSpot = null;
            LoadScene(SceneManager.GetActiveScene().name);
        }
        return true;
    }

    // Pause menu Exit Game: back to the main menu. Progress that wasn't saved is simply left behind.
    public static void ExitToMainMenu() => LoadScene(MainMenuScene);

    private static void LoadScene(string sceneName)
    {
        Time.timeScale = 1f; // the pause menu set it to 0; loading screens and animations need time running again
        SceneManager.LoadScene(sceneName);
    }

    // =============================================================================================
    // CAPTURE AND APPLY: copying progress out of / back into the game
    // =============================================================================================
    private static GameState Capture()
    {
        GameState state = new GameState();
        FlagTracker tracker = FlagTracker.Current;
        state.flags.AddRange(tracker.Flags);
        state.completed.AddRange(tracker.CompletedEvents);
        state.items = Database.Instance != null ? Database.ExportItemNames() : new List<string>();
        foreach (KeyValuePair<string, string> pair in Database.ExportDescriptions())
            state.descriptions.Add(new TextEntry { key = pair.Key, text = pair.Value });
        foreach (KeyValuePair<string, bool> pair in SwingDoor.ExportStates())
            state.doors.Add(new DoorEntry { key = pair.Key, open = pair.Value });
        foreach (KeyValuePair<string, Vector2Int> pair in Gramophone.ExportStates())
            state.gramophones.Add(new GramophoneEntry { key = pair.Key, plays = pair.Value.x, speedIndex = pair.Value.y });
        return state;
    }

    // Puts progress back. Doors and gramophones must be set BEFORE the next scene loads (they read their state as the
    // scene starts). Items need the Database, which may not exist yet, so they're given once the scene has loaded.
    private static void Apply(GameState state, bool giveItemsNow)
    {
        if (state == null) state = new GameState();
        restoring = true;
        try
        {
            Dictionary<string, bool> doors = new Dictionary<string, bool>();
            foreach (DoorEntry door in state.doors) if (door != null) doors[door.key] = door.open;
            SwingDoor.ImportStates(doors);

            Dictionary<string, Vector2Int> gramophones = new Dictionary<string, Vector2Int>();
            foreach (GramophoneEntry g in state.gramophones) if (g != null) gramophones[g.key] = new Vector2Int(g.plays, g.speedIndex);
            Gramophone.ImportStates(gramophones);

            FlagTracker.Current.LoadProgress(state.flags, state.completed);
        }
        finally { restoring = false; }

        pendingItems = state;
        if (giveItemsNow) GivePendingItems();
    }

    private static void GivePendingItems()
    {
        if (pendingItems == null || Database.Instance == null) return;
        Dictionary<string, string> descriptions = new Dictionary<string, string>();
        foreach (TextEntry entry in pendingItems.descriptions) if (entry != null) descriptions[entry.key] = entry.text;
        Database.ImportItems(pendingItems.items, descriptions);
        pendingItems = null;
    }

    // =============================================================================================
    // AFTER A SCENE LOADS
    // Unity calls this after the new scene's objects have woken up (Awake/OnEnable) but before their Start().
    // =============================================================================================
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        GivePendingItems();
        if (pendingSpot != null && pendingSpot.scene == scene.name)
        {
            PlayerPlacer.Place(pendingSpot);
            pendingSpot = null;
        }
        UpdateCheckpoint();
    }

    // =============================================================================================
    // CHECKPOINTS FOR RESTART
    // Called whenever story progress changes (and after each scene load). If a different objective is now active than
    // the one the checkpoint belongs to, that objective has just started: copy the progress as it is right now.
    // =============================================================================================
    private static void UpdateCheckpoint()
    {
        if (restoring || objectives == null) return;
        if (SceneManager.GetActiveScene().name == MainMenuScene) return;
        Objective active = objectives.FindActive(FlagTracker.Current);
        if (active == null) return;
        if (checkpoint != null && checkpoint.objectiveId == active.objectiveId) return;
        checkpoint = new Checkpoint { objectiveId = active.objectiveId, state = Capture(), spot = pendingSpot ?? CurrentSpot() };
    }

    // =============================================================================================
    // THE PLAYER
    // player_Movement is on the player's root (with the CharacterController); mouse_Movement turns the player and tilts
    // the camera.
    // =============================================================================================
    private static Spot CurrentSpot()
    {
        player_Movement body = UnityEngine.Object.FindAnyObjectByType<player_Movement>(FindObjectsInactive.Include);
        mouse_Movement look = UnityEngine.Object.FindAnyObjectByType<mouse_Movement>(FindObjectsInactive.Include);
        Transform player = body != null ? body.transform : look != null ? look.transform : null;
        if (player == null) return null;
        return new Spot
        {
            scene = SceneManager.GetActiveScene().name,
            position = player.position,
            yaw = (look != null ? look.transform : player).eulerAngles.y,
            pitch = look != null ? look.Pitch : 0f,
        };
    }
}
