/*
 * ====================================================================================================
 * ClockPuzzle.cs  (component on a clock, next to its StoryInteractable)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant), then edited, updated and iterated
 *    on with Claude Code over several rounds of testing and feedback.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Lets the player set the time on a clock in a live dialogue box. When the time matches the solution, a compartment
 *  opens. The StoryInteractable's events still play first (inspecting and fixing the clock); once Required Flags are set
 *  (e.g. clock-fixed), interacting opens the time box instead, until it's solved.
 *
 * FEATURES
 *  - Live time box: Up/Down change the hour or minutes (hold to repeat), Left/Right switch between hour and minutes,
 *    Interact sets the time, Back steps away.
 *  - [Claude Code] Changed: all controls come from the player's Input Actions (PlayerControls), so the puzzle works the
 *    same on keyboard (W/S, A/D, F, Esc) and on a gamepad (left stick, Y/north, B/east). See HOW THE CONTROLS WORK below.
 *  - Minutes carry into the hour like a real clock. Minute Step can make it faster (e.g. 5).
 *  - Wrong time shows the wrong lines and lets the player try again; the right time sets Solved Flag and Flags To Set,
 *    can give an item, runs On Solved and shows the solved lines.
 *  - Optional visuals: turns the winding knob, and moves hour/minute hands if the model has them.
 *  - Optional virtual camera while setting the time. Hidden When Flags hides it (e.g. the other timeline's clock was solved).
 *
 * HOW TO ADD ONTO IT
 *  - Change the start time, solution and text in the Inspector.
 *  - To add more controls, add an action to the Input Actions (keyboard + gamepad binding), read it in Update() through
 *    PlayerControls, and update BuildText() so the player can see the change. Don't check keyboard keys directly.
 *  - SafeLockPuzzle follows the same pattern (IInteractionMenu + DialogueUI.ShowLive); copy this structure for new
 *    live-input puzzles.
 *
 * HOW THE CONTROLS WORK (where the player's input is read)
 *  1. Awake() looks up the Move and Back actions from the project's Input Actions through PlayerControls.Find().
 *  2. OpenMenu() opens a "live" dialogue box (DialogueUI.ShowLive) and passes OnTimeBoxClosed as the method to call
 *     when that box closes.
 *  3. Update() runs every frame while the box is open:
 *       - Back pressed (Esc / B)          -> dialogue.Cancel() -> the box closes -> OnTimeBoxClosed(false) -> leave.
 *       - Move left/right (A/D / stick)   -> switch between editing the hour and the minutes.
 *       - Move up/down (W/S / stick)      -> Change(+1 or -1); holding repeats.
 *  4. CONFIRMING IS NOT READ HERE. Interact (F / Y) is read once, for the whole game, by PlayerInteractor.Update(). While
 *     the dialogue box is open it calls DialogueUI.Advance(); for a live box, Advance() closes it with "confirmed", and
 *     DialogueUI calls this script's OnTimeBoxClosed(true), which checks the time.
 * ====================================================================================================
 */

using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/**
 * Lets the player set the time on a clock. When it matches the solution, a compartment opens.
 * Put it on the same GameObject as the clock's StoryInteractable. The StoryInteractable's events still play first
 * (inspecting and fixing the clock); once Required Flags are set (e.g. clock-fixed), interacting opens the time box
 * instead, until the puzzle is solved. Controls (keyboard / gamepad): W/S or stick change, A/D or stick switch
 * hour/minute, F or Y sets the time, Esc or B leaves.
 */
[RequireComponent(typeof(StoryInteractable))]
public class ClockPuzzle : MonoBehaviour, IInteractionMenu
{
    [Header("When It Can Be Used")]
    [Tooltip("Setting the time becomes available once all of these flags are set.")]
    public string[] requiredFlags = { "clock-fixed" };
    [Tooltip("Not offered once any of these flags is set, e.g. the other timeline's clock was already solved.")]
    public string[] hiddenWhenFlags;
    public string prompt = "Set the Time";

    [Header("Time")]
    [Tooltip("Time the clock shows when the player first sets it.")]
    [Range(1, 12)] public int startHour = 9;
    [Range(0, 59)] public int startMinute = 25;
    [Tooltip("Time that opens the compartment.")]
    [Range(1, 12)] public int solutionHour = 12;
    [Range(0, 59)] public int solutionMinute = 0;
    [Tooltip("Minutes added or removed per Up/Down step. Use 5 to make it quicker.")]
    [Range(1, 30)] public int minuteStep = 1;

    [Header("Text")]
    [Tooltip("Optional: speaker ID for the clock's text.")]
    public string speakerId;
    public string instructions = "Set the time on the clock.";
    [TextArea(2, 6)] public string[] wrongLines = { "You set the time, but nothing happens." };
    [TextArea(2, 6)] public string[] solvedLines = { "Click. A small compartment in the clock swings open." };

    [Header("When Solved")]
    [Tooltip("Set when the right time is entered. After that, the StoryInteractable's events take over again (e.g. a once-only 'Check Compartment' event that requires this flag).")]
    public string solvedFlag = "clock-compartment-open";
    [Tooltip("Optional: extra flags set when solved, e.g. clock-solved-in-past so the other timeline can react.")]
    public string[] flagsToSet;
    [Tooltip("Optional: item given when solved.")]
    public Item itemToGive;
    [Tooltip("e.g. turn on the open compartment, play an animation or a sound.")]
    public UnityEvent onSolved = new UnityEvent();

    [Header("Visuals (optional)")]
    [Tooltip("Turned a little each time the time changes, e.g. pCylinder1 (the winding crown).")]
    public Transform knob;
    public Vector3 knobAxis = Vector3.right;
    public float knobDegreesPerHour = 90f;
    public float knobDegreesPerMinuteStep = 30f;
    [Tooltip("Optional: set these if the model gets hands later. They point at the current time.")]
    public Transform hourHand;
    public Transform minuteHand;
    public Vector3 handAxis = Vector3.forward;
    [Tooltip("Degrees per second the knob turns toward its new angle.")]
    public float turnSpeed = 720f;

    [Header("Camera (optional)")]
    [Tooltip("Switched on while setting the time, like the combo lock's virtual camera.")]
    public GameObject virtualCamera;
    [Tooltip("Leave empty to use the main camera.")]
    public Camera mainCamera;
    [Tooltip("Turn off if Virtual Camera is a Cinemachine Camera, which needs the main camera left on.")]
    public bool disableMainCamera = true;

    // [Claude Code] Changed: the hint is built from PlayerControls, so it names the buttons of the device being used.
    private static string Hint =>
        $"{PlayerControls.UpDownLabel} — Change, {PlayerControls.LeftRightLabel} — Hour/Minute, " +
        $"{PlayerControls.InteractLabel} — Set Time, {PlayerControls.BackLabel} — Step Away";

    // [Claude Code] Added: the player's controls, from the project's Input Actions (see HOW THE CONTROLS WORK at the top).
    private InputAction moveAction;  // Player/Move: W A S D / arrows, gamepad left stick
    private InputAction backAction;  // UI/Cancel: Esc, gamepad B / east
    // Turn Move's up/down into single steps; holding repeats after 0.4 s, then every 0.08 s.
    private readonly PlayerControls.DirectionSteps upDown = new PlayerControls.DirectionSteps(0.4f, 0.08f);
    // Turn Move's left/right into single steps (no repeat: one switch per push).
    private readonly PlayerControls.DirectionSteps leftRight = new PlayerControls.DirectionSteps();

    private int hour;
    private int minute;
    private bool editingMinutes;
    private bool active;
    private bool solved;
    private DialogueUI dialogue;
    private Camera switchedOffCamera;

    private Quaternion knobBase, hourHandBase, minuteHandBase;
    private float knobAngle, knobTargetAngle;

    public bool Solved => solved || (!string.IsNullOrWhiteSpace(solvedFlag) && FlagTracker.Current.HasFlag(solvedFlag));

    // IInteractionMenu
    public bool MenuAvailable => isActiveAndEnabled && !Solved && FlagTracker.Current.HasAll(requiredFlags) && !HasAny(hiddenWhenFlags);

    // Helper: true if any of the flags is set.
    private static bool HasAny(string[] flags)
    {
        if (flags == null) return false;
        foreach (string flag in flags)
            if (FlagTracker.Current.HasFlag(flag)) return true;
        return false;
    }
    public string MenuPrompt => prompt;

    // SETUP: start time, remember the knob/hands' starting rotations, and make sure the virtual camera starts off.
    private void Awake()
    {
        hour = startHour;
        minute = startMinute;
        if (knob != null) knobBase = knob.localRotation;
        if (hourHand != null) hourHandBase = hourHand.localRotation;
        if (minuteHand != null) minuteHandBase = minuteHand.localRotation;
        if (virtualCamera != null) virtualCamera.SetActive(false);
        UpdateHands();

        // INPUT SETUP: find the actions once, here, instead of every frame.
        moveAction = PlayerControls.Find(PlayerControls.MoveName);
        backAction = PlayerControls.Find(PlayerControls.BackName);
    }

    // If the object is turned off mid-puzzle, give the camera back.
    private void OnDisable()
    {
        if (active) Exit();
    }

    // IInteractionMenu: called by StoryInteractable when the player chooses "Set the Time".
    public void OpenMenu(DialogueUI dialogueUI)
    {
        dialogue = dialogueUI;
        active = true;
        editingMinutes = false;
        EnterCamera();
        ShowTimeBox();
    }

    // Opens the live time box. The last argument, OnTimeBoxClosed, is the method DialogueUI calls when the box closes:
    // with true when the player confirms (Interact: F / Y) or false when they step away (Back: Esc / B).
    private void ShowTimeBox()
    {
        // A direction already held when the box opens (e.g. still walking) is ignored until it's let go.
        upDown.Reset();
        leftRight.Reset();
        if (!dialogue.ShowLive(BuildText(), speakerId, Hint, OnTimeBoxClosed)) Exit();
    }

    // WHERE THE CONFIRM PRESS ARRIVES: PlayerInteractor reads Interact (F / Y) -> DialogueUI.Advance() closes the live box
    // -> DialogueUI calls this with confirmed = true. Back (Esc / B) in Update() -> dialogue.Cancel() -> confirmed = false.
    private void OnTimeBoxClosed(bool confirmed)
    {
        if (!confirmed) { Exit(); return; }
        if (hour == solutionHour && minute == solutionMinute) Solve();
        else Say(wrongLines, ShowTimeBox);
    }

    // SOLVED: set flags, give the item, run events, then show the solved lines.
    private void Solve()
    {
        solved = true;
        if (!string.IsNullOrWhiteSpace(solvedFlag)) FlagTracker.Current.SetFlag(solvedFlag);
        if (flagsToSet != null)
            foreach (string flag in flagsToSet) FlagTracker.Current.SetFlag(flag);
        if (itemToGive != null) Database.TryAddItem(itemToGive);
        onSolved.Invoke();
        Say(solvedLines, Exit);
    }

    // Shows lines, then runs next when they are read to the end (or exits if the dialogue was interrupted).
    private void Say(string[] lines, System.Action next)
    {
        string[] ids = string.IsNullOrWhiteSpace(speakerId) ? null : new[] { speakerId };
        bool shown = dialogue.Show(lines, ids, readToEnd =>
        {
            if (readToEnd) next();
            else Exit();
        });
        if (!shown) next();
    }

    // Leaves the puzzle and gives the camera back.
    private void Exit()
    {
        active = false;
        ExitCamera();
    }

    // INPUT: runs every frame, but only does anything while this clock's live time box is showing.
    // [Claude Code] Changed: reads the Input Actions (keyboard or gamepad) instead of the W/S/A/D/Esc keys directly.
    private void Update()
    {
        AnimateKnob();
        // Not our box (puzzle closed, or a message like "That's not right" is showing instead): ignore all input.
        if (!active || dialogue == null || !dialogue.IsLive) return;

        // BACK (Esc / B): step away. Cancel() closes the box without confirming, which calls OnTimeBoxClosed(false).
        if (backAction != null && backAction.WasPressedThisFrame())
        {
            dialogue.Cancel();
            return;
        }

        // Move gives the direction being pushed right now: x = left(-1)/right(+1), y = down(-1)/up(+1).
        Vector2 move = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;

        // LEFT/RIGHT (A/D / stick): switch between editing the hour and the minutes, once per push.
        if (leftRight.Step(move.x) != 0)
        {
            editingMinutes = !editingMinutes;
            dialogue.UpdateLive(BuildText());
        }

        // UP/DOWN (W/S / stick): +1 or -1 step; DirectionSteps handles the hold-to-repeat timing.
        int step = upDown.Step(move.y);
        if (step != 0) Change(step);

        // CONFIRM (F / Y) is handled by PlayerInteractor -> DialogueUI.Advance() -> OnTimeBoxClosed(true).
    }

    // Changes the hour or minutes by one step, turns the knob and refreshes the box.
    private void Change(int direction)
    {
        if (editingMinutes)
        {
            // Minutes carry into the hour, like turning a real clock's hands.
            int total = ((hour % 12) * 60 + minute + direction * minuteStep) % 720;
            if (total < 0) total += 720;
            hour = total / 60 == 0 ? 12 : total / 60;
            minute = total % 60;
            knobTargetAngle += direction * knobDegreesPerMinuteStep;
        }
        else
        {
            hour = ((hour - 1 + direction) % 12 + 12) % 12 + 1;
            knobTargetAngle += direction * knobDegreesPerHour;
        }
        UpdateHands();
        dialogue.UpdateLive(BuildText());
    }

    // The text in the time box, with the part being changed highlighted.
    private string BuildText()
    {
        string highlight = ColorUtility.ToHtmlStringRGBA(dialogue != null ? dialogue.choiceHighlightColor : Color.yellow);
        string hourText = hour.ToString();
        string minuteText = minute.ToString("00");
        if (editingMinutes) minuteText = $"<color=#{highlight}><u>{minuteText}</u></color>";
        else hourText = $"<color=#{highlight}><u>{hourText}</u></color>";

        return $"{instructions}\n<size=160%>{hourText} : {minuteText}</size>\n" +
               $"<size=70%>Changing the {(editingMinutes ? "minutes" : "hour")}</size>";
    }

    // VISUALS: turns the knob smoothly toward its new angle, and points the hands at the current time.
    private void AnimateKnob()
    {
        if (knob == null || Mathf.Approximately(knobAngle, knobTargetAngle)) return;
        knobAngle = Mathf.MoveTowards(knobAngle, knobTargetAngle, turnSpeed * Time.unscaledDeltaTime);
        knob.localRotation = knobBase * Quaternion.AngleAxis(knobAngle, knobAxis);
    }

    private void UpdateHands()
    {
        if (minuteHand != null) minuteHand.localRotation = minuteHandBase * Quaternion.AngleAxis(minute * 6f, handAxis);
        if (hourHand != null) hourHand.localRotation = hourHandBase * Quaternion.AngleAxis((hour % 12) * 30f + minute * 0.5f, handAxis);
    }

    // Optional camera switch while setting the time.
    private void EnterCamera()
    {
        if (virtualCamera == null) return;
        Camera main = mainCamera != null ? mainCamera : Camera.main;
        virtualCamera.SetActive(true);
        if (disableMainCamera && main != null)
        {
            main.gameObject.SetActive(false);
            switchedOffCamera = main;
        }
    }

    private void ExitCamera()
    {
        if (virtualCamera != null) virtualCamera.SetActive(false);
        if (switchedOffCamera != null) switchedOffCamera.gameObject.SetActive(true);
        switchedOffCamera = null;
    }
}
