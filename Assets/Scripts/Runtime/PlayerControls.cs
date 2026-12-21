/*
 * ====================================================================================================
 * PlayerControls.cs  (shared helper, not a component: nothing to add to a GameObject)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Gives every puzzle and menu ONE place to get the player's controls from, so they all read the same Input Actions
 *  as the player controller (Assets/InputSystem_Actions.inputactions) instead of checking keyboard keys directly.
 *  Because the Input Actions already have both keyboard AND gamepad bindings, anything that reads them works on both:
 *
 *      Action            Keyboard              Gamepad                       Used for
 *      Player/Move       W A S D / arrow keys   left stick                    up/down/left/right in menus and puzzles
 *      Player/Interact   F                      north button (Y / Triangle)   confirm (also talk / pick up / open)
 *      UI/Cancel         Esc                    east button (B / Circle)      step away / back out of a puzzle
 *      UI/ScrollWheel    mouse wheel            (none)                        optional extra in the combination lock
 *      Player/PreviousPage  left arrow key      LB                            inventory: previous page
 *      Player/NextPage      right arrow key     RB                            inventory: next page
 *
 *  If a binding is changed in the Input Actions window, every script that uses these changes with it.
 *
 * FEATURES
 *  - Find(name): looks up an action by "Map/Action" name, turns it on if needed, and reports a missing one.
 *  - DirectionSteps: turns Move (a direction that is held, like a stick) into single steps like key presses, with
 *    optional hold-to-repeat. Puzzles use it for "up one / down one" and "switch left / right".
 *  - UsingGamepad + the *Label properties: on-screen hints show the buttons of the device the player last used
 *    (e.g. "F" on keyboard, "Y" on an Xbox pad).
 *
 * HOW TO ADD ONTO IT
 *  - New control for puzzles/menus: add the action in the Input Actions window (with a keyboard AND a gamepad binding),
 *    add a const name below, then in the script: myAction = PlayerControls.Find(PlayerControls.MyActionName); and check
 *    myAction.WasPressedThisFrame() in Update().
 * ====================================================================================================
 */

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/**
 * The player's controls for puzzles and menus, read from the project's Input Actions (keyboard and gamepad).
 */
public static class PlayerControls
{
    // ---------------------------------------------------------------------------------------------
    // ACTION NAMES: written as "Map/Action", exactly as they appear in Assets/InputSystem_Actions.inputactions.
    // ---------------------------------------------------------------------------------------------
    public const string MoveName = "Player/Move";         // W A S D / arrows, gamepad left stick (a direction, -1..1 each way)
    public const string InteractName = "Player/Interact"; // F, gamepad north button
    public const string BackName = "UI/Cancel";           // Esc, gamepad east button (every device's "Cancel" button)
    public const string ScrollName = "UI/ScrollWheel";    // mouse wheel
    public const string PreviousPageName = "Player/PreviousPage"; // left arrow key, gamepad LB (inventory: previous page)
    public const string NextPageName = "Player/NextPage";         // right arrow key, gamepad RB (inventory: next page)
    public const string PauseName = "Player/Pause";               // Esc, gamepad Start (pause menu)  [Claude Code]

    // How the action is found. InputSystem.actions is the project-wide Input Actions asset (the same one the player
    // controller uses). EnableAll() above turns all of it on when the game starts (a build doesn't do that by itself);
    // Enable() here is only a safety net.
    public static InputAction Find(string name)
    {
        InputAction action = InputSystem.actions != null ? InputSystem.actions.FindAction(name) : null;
        if (action == null) Debug.LogError($"PlayerControls: no '{name}' action in the project's Input Actions (Assets/InputSystem_Actions.inputactions).");
        else if (!action.enabled) action.Enable();
        return action;
    }

    // ---------------------------------------------------------------------------------------------
    // WHICH DEVICE IS THE PLAYER USING? Only used to pick the right button names for on-screen hints.
    // Every time any Input Action is performed, Unity calls OnActionChange; we look at which device did it.
    // ---------------------------------------------------------------------------------------------
    public static bool UsingGamepad { get; private set; }

    // Runs once when Play starts (even with domain reload turned off), so the listener is added exactly once.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void StartListening()
    {
        UsingGamepad = false;
        InputSystem.onActionChange -= OnActionChange;
        InputSystem.onActionChange += OnActionChange;
    }

    // [Claude Code] Added: switches on every action in the project's Input Actions when the game starts and again after
    // each scene loads. In the editor, Play mode does this by itself, but a build doesn't, so the actions that scripts
    // look up directly with InputSystem.actions.FindAction (Inventory, Chronolocket, Jump, Crouch, Crawl, Sprint,
    // ToggleTasks) never responded in a build. Only actions switched on one by one through Find() below worked.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void EnableAllOnStart()
    {
        EnableAll();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnableAll();

    // Switches on the whole project-wide Input Actions asset (both the Player and UI maps), if it isn't already.
    public static void EnableAll()
    {
        InputActionAsset actions = InputSystem.actions;
        if (actions != null && !actions.enabled) actions.Enable();
    }

    private static void OnActionChange(object actionOrMap, InputActionChange change)
    {
        if (change != InputActionChange.ActionPerformed || !(actionOrMap is InputAction action)) return;
        InputDevice device = action.activeControl?.device;
        if (device is Gamepad) UsingGamepad = true;
        else if (device is Keyboard || device is Mouse) UsingGamepad = false;
    }

    // ---------------------------------------------------------------------------------------------
    // BUTTON NAMES FOR HINTS: e.g. "F — Confirm" on keyboard, "Y — Confirm" on a gamepad.
    // Interact's name comes straight from its binding, so it stays right if it's rebound.
    // ---------------------------------------------------------------------------------------------
    public static string InteractLabel => BindingLabel(InteractName, "F");
    public static string BackLabel => UsingGamepad ? ButtonName("<Gamepad>/buttonEast", "B") : "Esc";
    public static string UpDownLabel => UsingGamepad ? "Stick Up/Down" : "W/S";
    public static string LeftRightLabel => UsingGamepad ? "Stick Left/Right" : "A/D";

    // The action's binding for the current device, as text (e.g. "F" or "Y"), or the fallback if there isn't one.
    private static string BindingLabel(string actionName, string fallback) => BindingFor(actionName, UsingGamepad, fallback);

    // [Claude Code] Added: the action's binding for keyboard & mouse (gamepad = false) or controller (gamepad = true),
    // whichever device is in use right now. Used by the pause menu's Controls screen, which shows both.
    public static string BindingFor(string actionName, bool gamepad, string fallback)
    {
        InputAction action = InputSystem.actions != null ? InputSystem.actions.FindAction(actionName) : null;
        if (action == null) return fallback;
        string text = action.GetBindingDisplayString(InputBinding.MaskByGroup(gamepad ? "Gamepad" : "Keyboard&Mouse"));
        return string.IsNullOrWhiteSpace(text) ? fallback : text;
    }

    private static string ButtonName(string path, string fallback)
    {
        string text = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
        return string.IsNullOrWhiteSpace(text) ? fallback : text;
    }

    /**
     * DirectionSteps: turns one axis of the Move action into single steps, like key presses.
     *
     * Why it's needed: Move doesn't say "W was pressed"; it gives a direction value every frame (-1 to 1), and on a
     * stick that value is held for as long as the stick is pushed. A menu needs ONE step per push, not one per frame.
     *
     * How it works, each frame Step(value) is called with the axis (e.g. Move.y):
     *   1. value above +0.5 counts as +1 (up/right), below -0.5 as -1 (down/left), anything in between as 0 (the dead zone,
     *      so a stick resting slightly off-centre does nothing).
     *   2. If the direction just changed from 0 to +1 or -1, that's a new "press": return it (one step).
     *   3. If the same direction is still held, return 0, unless hold-to-repeat is on: after First Repeat seconds it
     *      returns a step every Repeat Every seconds (like holding a key down in a text box).
     *   4. Back to 0 (let go) resets it, ready for the next press.
     * Reset() is called when a puzzle/menu opens: a direction that is already held (e.g. the player was still walking
     * forward) is ignored until it's let go, so the menu doesn't jump on the first frame.
     */
    public class DirectionSteps
    {
        private const float DeadZone = 0.5f;
        private readonly float firstRepeat; // seconds held before repeating starts (0 = never repeat)
        private readonly float repeatEvery; // seconds between repeated steps
        private int held;                   // the direction held last frame (-1, 0 or +1)
        private float nextRepeat;           // when the next repeated step is due
        private bool waitForRelease;        // set by Reset(): ignore input until the direction is let go

        public DirectionSteps(float firstRepeat = 0f, float repeatEvery = 0f)
        {
            this.firstRepeat = firstRepeat;
            this.repeatEvery = repeatEvery;
        }

        public void Reset() => waitForRelease = true;

        // Returns +1, -1 or 0: the step to take this frame.
        public int Step(float value)
        {
            int direction = value > DeadZone ? 1 : value < -DeadZone ? -1 : 0;

            if (waitForRelease)
            {
                held = direction;
                if (direction == 0) waitForRelease = false; // let go: from now on, pushes count
                return 0;
            }

            if (direction == 0) { held = 0; return 0; }

            float now = Time.unscaledTime; // unscaled, so it also works while the game is paused (Time.timeScale = 0)
            if (direction != held)
            {
                held = direction;
                nextRepeat = now + firstRepeat;
                return direction; // a new push = one step
            }

            if (firstRepeat > 0f && now >= nextRepeat)
            {
                nextRepeat = now + repeatEvery;
                return direction; // still held long enough = repeat step
            }
            return 0;
        }
    }
}
