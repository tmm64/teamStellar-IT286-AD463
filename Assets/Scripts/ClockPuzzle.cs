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
 *  - Live time box: W/S change the hour or minutes (hold to repeat), A/D switch between hour and minutes, F sets the time, Esc leaves.
 *  - Minutes carry into the hour like a real clock. Minute Step can make it faster (e.g. 5).
 *  - Wrong time shows the wrong lines and lets the player try again; the right time sets Solved Flag and Flags To Set,
 *    can give an item, runs On Solved and shows the solved lines.
 *  - Optional visuals: turns the winding knob, and moves hour/minute hands if the model has them.
 *  - Optional virtual camera while setting the time. Hidden When Flags hides it (e.g. the other timeline's clock was solved).
 *
 * HOW TO ADD ONTO IT
 *  - Change the start time, solution and text in the Inspector.
 *  - To add more controls, add key checks in Update() and update BuildText() so the player can see the change.
 *  - SafeLockPuzzle follows the same pattern (IInteractionMenu + DialogueUI.ShowLive); copy this structure for new
 *    live-input puzzles.
 * ====================================================================================================
 */

using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/**
 * Lets the player set the time on a clock. When it matches the solution, a compartment opens.
 * Put it on the same GameObject as the clock's StoryInteractable. The StoryInteractable's events still play first
 * (inspecting and fixing the clock); once Required Flags are set (e.g. clock-fixed), interacting opens the time box
 * instead, until the puzzle is solved. Controls: W/S change, A/D switch hour/minute, F sets the time, Esc leaves.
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
    [Tooltip("Minutes added or removed per W/S press. Use 5 to make it quicker.")]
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

    private const string Hint = "W/S — Change, A/D — Hour/Minute, F — Set Time, Esc — Step Away";

    private int hour;
    private int minute;
    private bool editingMinutes;
    private bool active;
    private bool solved;
    private DialogueUI dialogue;
    private Camera switchedOffCamera;

    private Quaternion knobBase, hourHandBase, minuteHandBase;
    private float knobAngle, knobTargetAngle;
    private float nextRepeat;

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

    // Opens the live time box; OnTimeBoxClosed runs when the player sets the time (F) or leaves (Esc).
    private void ShowTimeBox()
    {
        if (!dialogue.ShowLive(BuildText(), speakerId, Hint, OnTimeBoxClosed)) Exit();
    }

    // Interact sets the time (confirmed = true); Esc steps away (false).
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

    // INPUT: while the time box is open, Esc leaves, A/D switch hour/minutes, W/S change the time (holding repeats).
    private void Update()
    {
        AnimateKnob();
        if (!active || dialogue == null || !dialogue.IsLive) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            dialogue.Cancel(); // closes the box, which calls OnTimeBoxClosed(false)
            return;
        }

        if (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame ||
            keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame)
        {
            editingMinutes = !editingMinutes;
            dialogue.UpdateLive(BuildText());
        }

        // W/S change the time; holding repeats.
        bool upHeld = keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed;
        bool downHeld = keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed;
        bool upPressed = keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame;
        bool downPressed = keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame;
        int direction = upHeld == downHeld ? 0 : upHeld ? 1 : -1;
        float now = Time.unscaledTime;

        if (upPressed || downPressed)
        {
            Change(upPressed ? 1 : -1);
            nextRepeat = now + 0.4f;
        }
        else if (direction != 0 && now >= nextRepeat)
        {
            Change(direction);
            nextRepeat = now + 0.08f;
        }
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
