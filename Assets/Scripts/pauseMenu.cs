/*
 * ====================================================================================================
 * pauseMenu.cs  (on the Pause Menu canvas in each game scene)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - The file and the Pause action lookup were started by Steven Flores Camacho for the team. The pause menu itself was
 *    written by Peter using Claude Code (Anthropic's AI coding assistant); everything below Steven's lookup is new.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  The pause menu. Pressing Pause (Esc / gamepad Start) stops the game behind a dark see-through cover and shows:
 *   - LEFT: the buttons Resume, Save, Controls, Restart, Exit Game (Up/Down + Interact, or the mouse).
 *   - RIGHT: in a dialogue-style box, the current objective, its hint, and its tasks: tasks still to do (each with its
 *     own hint) and tasks already done (struck through). The text comes from the ObjectiveDatabase asset (Hint fields),
 *     so it's the same in every scene.
 *
 * WHAT EACH BUTTON DOES
 *  - Resume: back to the game (same as pressing Pause or Back again). The mouse cursor is locked again here, not by
 *    clicking the screen.
 *  - Save: SaveSystem.Save(). If the save on the computer is from a DIFFERENT playthrough, asks before overwriting it.
 *  - Controls: a screen listing every control, one page for Keyboard & Mouse, one for Controller. Left/Right (or LB/RB)
 *    changes page; Back (Esc / B) or the Back button returns to the pause menu.
 *  - Restart: asks first, then SaveSystem.RestartObjective(): progress goes back to how it was when the current objective
 *    started and the player is placed at its Objective Anchor. The save file isn't touched.
 *  - Exit Game: SaveSystem.ExitToMainMenu(). Unsaved progress is left behind; a save can be continued from the main menu.
 *
 * WHEN PAUSE IS IGNORED
 *  While the inventory is open (Esc closes it instead), a dialogue / puzzle box is open (Esc backs out of it), or the
 *  combination lock is being used. This script runs before the others each frame (DefaultExecutionOrder(-200)), so it
 *  sees those menus as still open on the frame Esc closes them, and doesn't pause on that same press.
 *
 * WHAT PAUSING DOES
 *  Time.timeScale = 0 (stops movement, physics and animations), and switches off the player's movement, camera look,
 *  Chronolocket, interacting and inventory, so no button reaches the game while the menu is open. Resume switches them
 *  back on one frame later (in LateUpdate), so the press that resumed (e.g. F on Resume) can't also interact with the
 *  world, and turning mouse_Movement back on locks the cursor again.
 *
 * HOW THE CONTROLS WORK (where input is read)
 *  - Pause (Esc / Start) and Back (Esc / B) are read here in Update(), from the project's Input Actions via PlayerControls.
 *    Esc is BOTH Pause and Back, so a single press is only ever used once.
 *  - The button columns (main and the Yes/No box) are moved through by their MenuNavigator (Up/Down, Interact).
 *  - Controls screen pages: Move left/right (A/D, arrows, stick) and Previous/Next Page (arrows, LB/RB).
 *
 * HOW TO ADD ONTO IT
 *  - The whole menu is built by Tools > Pause Menu > Add Pause Menu To Open Scene; after that, move and restyle things in
 *    the scene/prefab like any UI.
 *  - New button: add a Button under the button column, add it to the Main Buttons navigator's list, and point its
 *    On Click at a public method here.
 *  - Hint text: write it in Assets/Resources/ObjectiveDatabase (each objective's Hint, and each task's Hint).
 *  - Controls screen text: edit ControlRows below.
 * ====================================================================================================
 */

using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(-200)]
public class pauseMenu : MonoBehaviour
{
    [Header("Screens")]
    [Tooltip("Everything the pause menu shows (the dark cover and all screens). Hidden while playing.")]
    public GameObject pauseRoot;
    [Tooltip("The buttons on the left and the objective box on the right.")]
    public GameObject mainScreen;
    public GameObject controlsScreen;
    [Tooltip("The 'Are you sure?' box (Yes / No).")]
    public GameObject confirmScreen;

    [Header("Main screen")]
    public MenuNavigator mainButtons;
    public Button resumeButton;
    public Button saveButton;
    public Button controlsButton;
    public Button restartButton;
    public Button exitButton;
    [Tooltip("Short messages under the buttons, e.g. 'Game saved.'")]
    public TMP_Text statusText;
    [Min(0f)] public float statusSeconds = 3f;

    [Header("Objective box (right side)")]
    [Tooltip("The dialogue-style box. Its height grows with the text, between the two heights below.")]
    public RectTransform infoBox;
    public TMP_Text infoText;
    [Tooltip("Room above and below the text inside the box (the art-deco frame and fan).")]
    public float infoPaddingTop = 120f;
    public float infoPaddingBottom = 50f;
    public float infoMinHeight = 300f;
    public float infoMaxHeight = 1150f;
    public ObjectiveDatabase objectiveDatabase;
    public Color hintColor = new Color(0.85f, 0.8f, 0.68f, 1f);
    public Color doneColor = new Color(0.55f, 0.55f, 0.55f, 1f);
    public Color headingColor = new Color(0.91f, 0.76f, 0.48f, 1f);

    [Header("Controls screen")]
    public TMP_Text controlsTitle;
    public TMP_Text controlsText;
    public TMP_Text controlsFooter;
    public Button controlsBackButton;
    public Button controlsPreviousPageButton;
    public Button controlsNextPageButton;

    [Header("Yes / No box")]
    public MenuNavigator confirmButtons;
    public TMP_Text confirmText;
    public Button confirmYesButton;
    public Button confirmNoButton;

    [Header("Options")]
    [Tooltip("Show the Save button. Turn off if saving should only happen at Save Points in the world.")]
    public bool showSaveButton = true;
    [Tooltip("Ask 'Are you sure?' before Restart.")]
    public bool confirmRestart = true;

    // ---------------------------------------------------------------------------------------------
    public static bool IsPaused { get; private set; }
    // True when this scene has a pause menu (mouse_Movement then leaves the cursor to it).
    public static bool InScene => instance != null;
    private static pauseMenu instance;

    // Steven's original lookup: the Pause action (Esc / gamepad Start).
    private InputAction pauseKey;
    private InputAction backKey, moveKey, previousPageKey, nextPageKey;
    private readonly PlayerControls.DirectionSteps pageSteps = new PlayerControls.DirectionSteps();
    private readonly System.Collections.Generic.List<Behaviour> pausedBehaviours = new System.Collections.Generic.List<Behaviour>();
    private bool resumeQueued;
    private float previousTimeScale = 1f;
    private float statusClearAt;
    private int controlsPage; // 0 = keyboard & mouse, 1 = controller
    private Action confirmAction;
    private Inventory inventory;
    private DialogueUI dialogue;
    private float infoFontSize; // the objective box's normal text size (before any shrinking to fit)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { IsPaused = false; instance = null; }

    private void Awake()
    {
        // Only one pause menu per scene: an extra (e.g. an old empty pauseMenu component) switches itself off.
        if (instance != null && instance != this) { enabled = false; return; }
        if (pauseRoot == null) { enabled = false; return; } // not set up (run Tools > Pause Menu > Add Pause Menu To Open Scene)
        instance = this;
        IsPaused = false;
        if (infoText != null) infoFontSize = infoText.fontSize;
        pauseRoot.SetActive(false);
        if (confirmScreen != null) confirmScreen.SetActive(false);
        if (controlsScreen != null) controlsScreen.SetActive(false);
    }

    void Start()
    {
        // INPUT SETUP (all from the project's Input Actions, so keyboard and controller both work).
        pauseKey = PlayerControls.Find(PlayerControls.PauseName); // Steven: InputSystem.actions.FindAction("Pause")
        backKey = PlayerControls.Find(PlayerControls.BackName);
        moveKey = PlayerControls.Find(PlayerControls.MoveName);
        previousPageKey = PlayerControls.Find(PlayerControls.PreviousPageName);
        nextPageKey = PlayerControls.Find(PlayerControls.NextPageName);
        if (objectiveDatabase == null) objectiveDatabase = ObjectiveDatabase.LoadDefault();

        // BUTTONS: clicking (or Interact through the MenuNavigator) runs these.
        Hook(resumeButton, Resume);
        Hook(saveButton, SaveGame);
        Hook(controlsButton, OpenControls);
        Hook(restartButton, RestartObjective);
        Hook(exitButton, ExitGame);
        Hook(controlsBackButton, CloseControls);
        Hook(controlsPreviousPageButton, () => ShowControlsPage(0));
        Hook(controlsNextPageButton, () => ShowControlsPage(1));
        Hook(confirmYesButton, ConfirmYes);
        Hook(confirmNoButton, CloseConfirm);
        if (saveButton != null) saveButton.gameObject.SetActive(showSaveButton);
    }

    private static void Hook(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button != null) button.onClick.AddListener(action);
    }

    private void OnDestroy()
    {
        if (instance != this) return;
        instance = null;
        if (IsPaused) Time.timeScale = 1f; // the scene is closing while paused (e.g. Exit Game)
        IsPaused = false;
    }

    // =============================================================================================
    // INPUT
    // =============================================================================================
    private void Update()
    {
        bool pausePressed = pauseKey != null && pauseKey.WasPressedThisFrame();
        bool backPressed = backKey != null && backKey.WasPressedThisFrame();

        if (!IsPaused)
        {
            if (pausePressed && CanPause()) Pause();
            return;
        }

        if (statusText != null && statusClearAt > 0f && Time.unscaledTime >= statusClearAt) { statusText.text = ""; statusClearAt = 0f; }

        // One press of Esc is both Pause and Back: treat it as ONE "go back a step".
        bool goBack = pausePressed || backPressed;

        if (confirmScreen != null && confirmScreen.activeSelf)
        {
            if (goBack) CloseConfirm(); // Yes / No themselves are handled by the box's MenuNavigator
            return;
        }

        if (controlsScreen != null && controlsScreen.activeSelf)
        {
            if (goBack) { CloseControls(); return; }
            // PAGES: left / right (A/D, arrows, stick) or Previous / Next Page (arrows, LB / RB).
            int step = pageSteps.Step(moveKey != null ? moveKey.ReadValue<Vector2>().x : 0f);
            if (previousPageKey != null && previousPageKey.WasPressedThisFrame()) step = -1;
            if (nextPageKey != null && nextPageKey.WasPressedThisFrame()) step = 1;
            if (step != 0) ShowControlsPage(step < 0 ? 0 : 1);
            return;
        }

        if (goBack) Resume();
    }

    // Runs after every script's Update: switching the game back on here means the press that resumed is already used up.
    private void LateUpdate()
    {
        if (!resumeQueued) return;
        resumeQueued = false;
        foreach (Behaviour behaviour in pausedBehaviours) if (behaviour != null) behaviour.enabled = true;
        pausedBehaviours.Clear();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // Pause is ignored while another menu owns Esc (see WHEN PAUSE IS IGNORED at the top).
    private bool CanPause()
    {
        if (Time.timeScale == 0f) return false; // something else has paused the game
        if (inventory == null) inventory = FindAnyObjectByType<Inventory>();
        if (inventory != null && (inventory.menuOpened || inventory.ClosedThisFrame)) return false;
        if (dialogue == null) dialogue = FindAnyObjectByType<DialogueUI>();
        if (dialogue != null && (dialogue.IsOpen || dialogue.RecentlyClosed)) return false;
        foreach (ComboLockPuzzle combo in FindObjectsByType<ComboLockPuzzle>(FindObjectsSortMode.None))
            if (combo.IsPuzzleActive()) return false;
        return true;
    }

    // =============================================================================================
    // PAUSE / RESUME
    // =============================================================================================
    public void Pause()
    {
        if (IsPaused) return;
        IsPaused = true;
        resumeQueued = false;
        previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;

        pausedBehaviours.Clear();
        PauseAll<player_Movement>();
        PauseAll<mouse_Movement>(); // its OnDisable frees the cursor
        PauseAll<Chronolocket>();
        PauseAll<PlayerInteractor>();
        PauseAll<Inventory>();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        pauseRoot.SetActive(true);
        if (confirmScreen != null) confirmScreen.SetActive(false);
        if (controlsScreen != null) controlsScreen.SetActive(false);
        if (statusText != null) statusText.text = "";
        if (restartButton != null) restartButton.interactable = SaveSystem.CanRestart;
        RefreshObjectiveBox();
        ShowMain();
    }

    private void PauseAll<T>() where T : Behaviour
    {
        foreach (T behaviour in FindObjectsByType<T>(FindObjectsSortMode.None))
        {
            if (!behaviour.enabled) continue;
            behaviour.enabled = false;
            pausedBehaviours.Add(behaviour);
        }
    }

    public void Resume()
    {
        if (!IsPaused) return;
        IsPaused = false;
        pauseRoot.SetActive(false);
        Time.timeScale = previousTimeScale;
        resumeQueued = true; // the game's scripts are switched back on in LateUpdate
    }

    private void ShowMain()
    {
        if (controlsScreen != null) controlsScreen.SetActive(false);
        if (mainScreen != null) mainScreen.SetActive(true); // its MenuNavigator starts on Resume
    }

    // =============================================================================================
    // SAVE / RESTART / EXIT
    // =============================================================================================
    public void SaveGame()
    {
        if (SaveSystem.SaveBelongsToAnotherPlaythrough)
            AskFirst("There's already a saved game from another playthrough.\nOverwrite it with this one?", WriteSave);
        else WriteSave();
    }

    private void WriteSave()
    {
        bool saved = SaveSystem.Save(out string error);
        ShowStatus(saved ? "Game saved." : "Couldn't save: " + error);
    }

    public void RestartObjective()
    {
        if (!SaveSystem.CanRestart) { ShowStatus("Nothing to restart yet."); return; }
        string name = SaveSystem.RestartObjectiveName;
        string what = string.IsNullOrWhiteSpace(name) ? "the current objective" : "\"" + name + "\"";
        if (confirmRestart)
            AskFirst($"Restart {what} from its beginning?\nProgress since it started will be lost. Your save is kept.", DoRestart);
        else DoRestart();
    }

    private void DoRestart()
    {
        IsPaused = false;
        SaveSystem.RestartObjective(); // loads the scene, so this menu is closed with it
    }

    public void ExitGame()
    {
        IsPaused = false;
        SaveSystem.ExitToMainMenu();
    }

    private void ShowStatus(string message)
    {
        if (statusText == null) return;
        statusText.text = message;
        statusClearAt = Time.unscaledTime + statusSeconds;
    }

    // =============================================================================================
    // YES / NO BOX
    // =============================================================================================
    private void AskFirst(string question, Action onYes)
    {
        if (confirmScreen == null) { onYes(); return; } // no box built: just do it
        confirmAction = onYes;
        if (confirmText != null) confirmText.text = question;
        confirmScreen.SetActive(true); // its MenuNavigator takes over the keys, starting on No
    }

    public void ConfirmYes()
    {
        Action action = confirmAction;
        CloseConfirm();
        action?.Invoke();
    }

    public void CloseConfirm()
    {
        confirmAction = null;
        if (confirmScreen != null) confirmScreen.SetActive(false); // the main buttons take the keys back
    }

    // =============================================================================================
    // CONTROLS SCREEN
    // =============================================================================================
    public void OpenControls()
    {
        if (controlsScreen == null) return;
        if (mainScreen != null) mainScreen.SetActive(false);
        controlsScreen.SetActive(true);
        pageSteps.Reset();
        ShowControlsPage(PlayerControls.UsingGamepad ? 1 : 0); // start on the page for the device being used
    }

    public void CloseControls() => ShowMain();

    // Each row: what it does, the action in the Input Actions, and text to use instead of the binding (null = use it).
    private static readonly (string label, string action, string keyboard, string gamepad)[] ControlRows =
    {
        ("Move", "Player/Move", "W A S D", "Left Stick"),
        ("Look Around", "Player/Look", "Mouse", "Right Stick"),
        ("Interact / Confirm", "Player/Interact", null, null),
        ("Back / Cancel", "UI/Cancel", "Esc", "B"), // bound to every device's generic "Cancel" button, so it's named here
        ("Jump", "Player/Jump", null, null),
        ("Sprint", "Player/Sprint", null, null),
        ("Crouch", "Player/Crouch", null, null),
        ("Crawl", "Player/Crawl", null, null),
        ("Inventory", "Player/Inventory", null, null),
        ("Inventory Pages", "Player/PreviousPage", "← / →", "LB / RB"),
        ("Chronolocket", "Player/Chronolocket", null, null),
        ("Show All Tasks", "Player/ToggleTasks", null, null),
        ("Pause", "Player/Pause", null, null),
        ("Menus: Choose", "Player/Move", "W / S", "Left Stick Up / Down"),
    };

    private void ShowControlsPage(int page)
    {
        controlsPage = Mathf.Clamp(page, 0, 1);
        bool gamepad = controlsPage == 1;
        if (controlsTitle != null) controlsTitle.text = gamepad ? "Controller" : "Keyboard & Mouse";

        StringBuilder text = new StringBuilder();
        foreach (var row in ControlRows)
        {
            string fixedText = gamepad ? row.gamepad : row.keyboard;
            string binding = fixedText ?? PlayerControls.BindingFor(row.action, gamepad, "-");
            // <pos=55%> starts the second column at the same place on every line.
            text.Append(row.label).Append("<pos=55%><color=#").Append(ColorUtility.ToHtmlStringRGB(headingColor)).Append('>')
                .Append(binding).Append("</color>\n");
        }
        if (controlsText != null) controlsText.text = text.ToString().TrimEnd('\n');

        if (controlsFooter != null)
            controlsFooter.text = $"Page {controlsPage + 1} / 2      {PlayerControls.LeftRightLabel} — Change Page      {PlayerControls.BackLabel} — Back";
        if (controlsPreviousPageButton != null) controlsPreviousPageButton.interactable = controlsPage > 0;
        if (controlsNextPageButton != null) controlsNextPageButton.interactable = controlsPage < 1;
    }

    // =============================================================================================
    // OBJECTIVE BOX (right side): current objective, its hint, tasks to do (with hints) and tasks done
    // =============================================================================================
    private void RefreshObjectiveBox()
    {
        if (infoText == null) return;
        FlagTracker tracker = FlagTracker.Current;
        Objective objective = objectiveDatabase != null ? objectiveDatabase.FindActive(tracker) : null;
        string heading = ColorUtility.ToHtmlStringRGB(headingColor);
        string hint = ColorUtility.ToHtmlStringRGB(hintColor);
        string done = ColorUtility.ToHtmlStringRGB(doneColor);

        StringBuilder text = new StringBuilder();
        if (objective == null)
        {
            text.Append($"<color=#{heading}><b>Current Lead</b></color>\nNothing to do right now.");
        }
        else
        {
            text.Append($"<color=#{heading}><size=115%><b>Current Lead: {objective.leadText}</b></size></color>");
            if (!string.IsNullOrWhiteSpace(objective.hint))
                text.Append($"\n<color=#{hint}><i>{objective.hint.Trim()}</i></color>");

            StringBuilder toDo = new StringBuilder(), finished = new StringBuilder();
            foreach (ObjectiveTask task in objective.tasks ?? Array.Empty<ObjectiveTask>())
            {
                if (task == null) continue;
                bool unlocked = string.IsNullOrWhiteSpace(task.unlockFlag) || tracker.HasFlag(task.unlockFlag);
                if (!unlocked) continue; // tasks the player hasn't found yet stay hidden (no spoilers)
                bool complete = !string.IsNullOrWhiteSpace(task.completeFlag) && tracker.HasFlag(task.completeFlag);
                if (complete)
                {
                    finished.Append($"\n<color=#{done}><s>{task.text.Trim()}</s></color>");
                }
                else
                {
                    toDo.Append($"\n• {task.text.Trim()}");
                    if (!string.IsNullOrWhiteSpace(task.hint))
                        toDo.Append($"\n<indent=1.2em><size=85%><color=#{hint}>{task.hint.Trim()}</color></size></indent>");
                }
            }
            if (toDo.Length > 0) text.Append($"\n\n<color=#{heading}><b>To Do</b></color>").Append(toDo);
            if (finished.Length > 0) text.Append($"\n\n<color=#{heading}><b>Done</b></color>").Append(finished);
        }
        infoText.text = text.ToString();
        FitObjectiveBox();
    }

    // Grows (or shrinks) the box to fit the text, like the dialogue box does. Past the maximum, the text shrinks to fit.
    private void FitObjectiveBox()
    {
        if (infoBox == null || infoText == null) return;
        Canvas.ForceUpdateCanvases();
        float width = infoText.rectTransform.rect.width;
        infoText.enableAutoSizing = false;
        infoText.fontSize = infoFontSize; // measure at the normal size
        float textHeight = infoText.GetPreferredValues(infoText.text, width, 0f).y;
        float height = Mathf.Clamp(textHeight + infoPaddingTop + infoPaddingBottom, infoMinHeight, infoMaxHeight);
        infoBox.sizeDelta = new Vector2(infoBox.sizeDelta.x, height);
        if (textHeight + infoPaddingTop + infoPaddingBottom > infoMaxHeight)
        {
            infoText.fontSizeMax = infoFontSize;
            infoText.fontSizeMin = Mathf.Max(12f, infoFontSize * 0.5f);
            infoText.enableAutoSizing = true;
        }
    }
}
