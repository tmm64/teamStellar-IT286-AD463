/*
 * ====================================================================================================
 * SafeLockPuzzle.cs  (component on the safe, next to its StoryInteractable)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - The original version was written by Peter (an earlier dial-based version). It was rewritten by Peter using Claude Code (Anthropic's
 *    AI coding assistant), then edited, updated and iterated on with Claude Code.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  A combination safe the player opens by entering the code in the dialogue box, like the Clock Puzzle. The code is
 *  entered one number at a time (00-30), and each number is checked as soon as it's confirmed: right gives a click and
 *  moves to the next number, wrong goes back to the first number. After the last number the door swings open and the
 *  object inside (Safe Contents) appears.
 *
 * FEATURES
 *  - Live code box: W/S (or Up/Down) change the number (hold to repeat), F confirms, Esc steps away.
 *  - Shows the numbers entered so far, the current one highlighted, and "Number X of 3".
 *  - Can Be Opened Here: untick in the Past so the safe only shows its locked lines there.
 *  - When solved: sets Solved Flag and Flags To Set, can give an item, runs On Solved, swings the door by Open Rotation
 *    and reveals the Reveal Objects. If the flag is already set when the scene loads, it starts open.
 *  - Optional virtual camera while entering the code; Preview Door Open or Closed (right-click the component) to test the swing.
 *  - Set up with Tools > Story > Set Up Safe Puzzle.
 *
 * HOW TO ADD ONTO IT
 *  - Change the combination, range and text in the Inspector (Code, Max Number, the lines).
 *  - To add a lock with more numbers, just add entries to Code; the box and checks adapt to its length.
 *  - To change how input works, edit Update() and Change(); to change what's shown, edit BuildText().
 *  - To do something extra when it opens, use On Solved in the Inspector or add it in Solve().
 * ====================================================================================================
 */

using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/**
 * A combination safe the player opens by entering the code in the dialogue box, like the Clock Puzzle.
 * Put it on the same GameObject as the safe's StoryInteractable (Tools → Story → Set Up Safe Puzzle does all of this).
 *
 * The code is entered one number at a time (00–30). Each number is checked as soon as it's confirmed:
 * right → "click" and on to the next number; wrong → back to the first number. After the last number the door
 * swings open and the Reveal Objects (e.g. "Safe Contents", the item inside) appear.
 *
 * Controls: W/S (or Up/Down) change the number (hold to repeat), F confirms, Esc steps away.
 * The StoryInteractable's own once-only events still play first (e.g. an "Inspect Safe" line), and its events are
 * used whenever the code box isn't available (e.g. the locked line in the Past, where Can Be Opened Here is off).
 */
[RequireComponent(typeof(StoryInteractable))]
public class SafeLockPuzzle : MonoBehaviour, IInteractionMenu
{
    [Header("When It Can Be Used")]
    [Tooltip("Untick in the Past scene: the code box is never offered there, so the StoryInteractable's own lines play instead (e.g. 'It's locked tight.').")]
    public bool canBeOpenedHere = true;
    [Tooltip("Optional: the code box is offered once all of these flags are set.")]
    public string[] requiredFlags;
    [Tooltip("Optional: the code box is not offered once any of these flags is set.")]
    public string[] hiddenWhenFlags;
    public string prompt = "Enter the Code";

    [Header("Code")]
    [Tooltip("The combination, entered in this order. Each number is 0–30 (shown as 00–30).")]
    public int[] code = { 10, 20, 30 };
    [Tooltip("Highest number on the lock.")]
    [Range(1, 99)] public int maxNumber = 30;
    [Tooltip("The number shown when the player starts each part of the code.")]
    public int startNumber = 0;

    [Header("Text")]
    [Tooltip("Optional: speaker ID for the safe's text.")]
    public string speakerId;
    public string instructions = "Enter the combination, one number at a time.";
    [TextArea(2, 6)] public string[] correctPartLines = { "Click. Something inside the lock shifts into place." };
    [TextArea(2, 6)] public string[] wrongPartLines = { "Clunk. That wasn't right, and the lock resets. You'll have to start again from the first number." };
    [TextArea(2, 6)] public string[] solvedLines = { "The last number clicks into place. The safe door swings open!" };

    [Header("When Solved")]
    [Tooltip("Set when the whole code is entered. If it's already set when the scene loads, the safe starts open.")]
    public string solvedFlag = "safe-opened";
    [Tooltip("Optional: extra flags set when solved.")]
    public string[] flagsToSet;
    [Tooltip("Optional: item given straight away when solved (usually the item is picked up from the Reveal Objects instead).")]
    public Item itemToGive;
    [Tooltip("e.g. play a sound.")]
    public UnityEvent onSolved = new UnityEvent();

    [Header("Door")]
    [Tooltip("The part that swings open, e.g. polySurface44. It turns about its own pivot.")]
    public Transform door;
    [Tooltip("Added to the door's Rotation (as shown in the Inspector) when open. -90 on Y swings it open.")]
    public Vector3 openRotation = new Vector3(0f, -90f, 0f);
    public float openSeconds = 1.2f;
    public AudioSource openSound;

    [Header("Inside The Safe")]
    [Tooltip("Hidden until the safe opens, e.g. Safe Contents (the item inside the safe body, with its collider, StoryInteractable and particles).")]
    public GameObject[] revealObjects;

    [Header("Camera (optional)")]
    [Tooltip("Switched on while entering the code, like the Clock Puzzle's virtual camera.")]
    public GameObject virtualCamera;
    [Tooltip("Leave empty to use the main camera.")]
    public Camera mainCamera;
    [Tooltip("Turn off if Virtual Camera is a Cinemachine Camera, which needs the main camera left on.")]
    public bool disableMainCamera = true;

    private const string Hint = "W/S — Change Number, F — Confirm, Esc — Step Away";

    private int stage;       // which part of the code is being entered
    private int current;     // number currently shown
    private int[] entered;
    private bool active;
    private bool solved;
    private DialogueUI dialogue;
    private Camera switchedOffCamera;
    private Quaternion doorClosed;
    private float nextRepeat;

    // STATE: solved this session, or the solved flag is already set (e.g. returning to the scene).
    public bool Solved => solved || (!string.IsNullOrWhiteSpace(solvedFlag) && FlagTracker.Current.HasFlag(solvedFlag));

    // IInteractionMenu
    public bool MenuAvailable => isActiveAndEnabled && canBeOpenedHere && !Solved && code != null && code.Length > 0 &&
                                 FlagTracker.Current.HasAll(requiredFlags) && !HasAny(hiddenWhenFlags);
    public string MenuPrompt => prompt;

    // Helper: true if any of the flags is set.
    private static bool HasAny(string[] flags)
    {
        if (flags == null) return false;
        foreach (string flag in flags)
            if (!string.IsNullOrWhiteSpace(flag) && FlagTracker.Current.HasFlag(flag)) return true;
        return false;
    }

    // SETUP: remember the door's closed rotation and make sure the virtual camera starts off.
    private void Awake()
    {
        if (door != null) doorClosed = door.localRotation;
        if (virtualCamera != null) virtualCamera.SetActive(false);
    }

    // If the safe was already opened, start with the door open and the contents showing; otherwise hide the contents.
    private void Start()
    {
        // Already opened (e.g. coming back to this scene): start open, with the contents showing.
        bool alreadyOpen = Solved;
        if (alreadyOpen && door != null) door.localRotation = OpenRotation;
        SetRevealed(alreadyOpen);
    }

    // If the object is turned off mid-puzzle, give the camera back.
    private void OnDisable()
    {
        if (active) Exit();
    }

    private Quaternion OpenRotation => Quaternion.Euler(doorClosed.eulerAngles + openRotation);

    // IInteractionMenu: called by StoryInteractable when the player chooses "Enter the Code". Always starts from the first number.
    public void OpenMenu(DialogueUI dialogueUI)
    {
        dialogue = dialogueUI;
        active = true;
        ResetCode();
        EnterCamera();
        ShowCodeBox();
    }

    // Back to the first number, with nothing entered.
    private void ResetCode()
    {
        stage = 0;
        current = Mathf.Clamp(startNumber, 0, maxNumber);
        entered = new int[code.Length];
    }

    // Opens the live code box; OnCodeBoxClosed runs when the player confirms (F) or steps away (Esc).
    private void ShowCodeBox()
    {
        if (!dialogue.ShowLive(BuildText(), speakerId, Hint, OnCodeBoxClosed)) Exit();
    }

    // Interact confirms the number (confirmed = true); Esc steps away (false).
    private void OnCodeBoxClosed(bool confirmed)
    {
        if (!confirmed) { Exit(); return; }

        if (current != code[stage])
        {
            ResetCode();
            Say(wrongPartLines, ShowCodeBox);
            return;
        }

        entered[stage] = current;
        stage++;
        if (stage >= code.Length) { Solve(); return; }

        current = Mathf.Clamp(startNumber, 0, maxNumber);
        Say(correctPartLines, ShowCodeBox);
    }

    // SOLVED: set flags, give the item, run events, show the solved lines and swing the door open.
    private void Solve()
    {
        solved = true;
        if (!string.IsNullOrWhiteSpace(solvedFlag)) FlagTracker.Current.SetFlag(solvedFlag);
        if (flagsToSet != null)
            foreach (string flag in flagsToSet)
                if (!string.IsNullOrWhiteSpace(flag)) FlagTracker.Current.SetFlag(flag);
        if (itemToGive != null) Database.TryAddItem(itemToGive);
        onSolved.Invoke();
        Say(solvedLines, Exit);
        OpenDoor();
    }

    /// <summary>Swings the door open and shows what's inside. Can also be called from an event.</summary>
    public void OpenDoor()
    {
        if (openSound != null) openSound.Play();
        StopAllCoroutines();
        StartCoroutine(SwingOpen());
    }

    // Smoothly rotates the door from closed to open over Open Seconds (reveals the contents first).
    private IEnumerator SwingOpen()
    {
        SetRevealed(true);
        if (door == null) yield break;
        Quaternion from = door.localRotation, to = OpenRotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, openSeconds))
        {
            door.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        door.localRotation = to;
    }

    // Shows or hides the Reveal Objects (e.g. Safe Contents).
    private void SetRevealed(bool show)
    {
        if (revealObjects == null) return;
        foreach (GameObject g in revealObjects)
            if (g != null) g.SetActive(show);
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

    // INPUT: while the code box is open, Esc steps away and W/S change the number (holding repeats after a short delay).
    private void Update()
    {
        if (!active || dialogue == null || !dialogue.IsLive) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            dialogue.Cancel(); // closes the box, which calls OnCodeBoxClosed(false)
            return;
        }

        // W/S change the number; holding repeats.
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
            nextRepeat = now + 0.1f;
        }
    }

    // Moves the number up or down, wrapping between 00 and Max Number, and refreshes the box.
    private void Change(int direction)
    {
        int count = maxNumber + 1;
        current = ((current + direction) % count + count) % count; // wraps 30 → 00 and 00 → 30
        dialogue.UpdateLive(BuildText());
    }

    // The text in the code box: instructions, the numbers (entered / current highlighted / not yet), and progress.
    private string BuildText()
    {
        string highlight = ColorUtility.ToHtmlStringRGBA(dialogue != null ? dialogue.choiceHighlightColor : Color.yellow);
        string[] parts = new string[code.Length];
        for (int i = 0; i < code.Length; i++)
        {
            if (i < stage) parts[i] = entered[i].ToString("00");
            else if (i == stage) parts[i] = $"<color=#{highlight}><u>{current:00}</u></color>";
            else parts[i] = "--";
        }

        return $"{instructions}\n<size=160%>{string.Join(" - ", parts)}</size>\n" +
               $"<size=70%>Number {stage + 1} of {code.Length}</size>";
    }

    // Optional camera switch while entering the code (same as ClockPuzzle).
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

    // Editor only: keeps every code number within 0..Max Number.
    private void OnValidate()
    {
        if (code == null) return;
        for (int i = 0; i < code.Length; i++) code[i] = Mathf.Clamp(code[i], 0, maxNumber);
    }

#if UNITY_EDITOR
    // Right-click the component → Preview Door Open / Closed, to check the swing direction without playing.
    private bool previewOpen;
    private Quaternion previewClosed;

    // Editor only: right-click the component > Preview Door Open or Closed, to check the swing without playing.
    [ContextMenu("Preview Door Open or Closed")]
    private void PreviewDoor()
    {
        if (door == null) { Debug.LogWarning("Assign the Door first.", this); return; }
        UnityEditor.Undo.RecordObject(door, "Preview Safe Door");
        if (!previewOpen)
        {
            previewClosed = door.localRotation;
            door.localRotation = Quaternion.Euler(previewClosed.eulerAngles + openRotation);
        }
        else door.localRotation = previewClosed;
        previewOpen = !previewOpen;
    }
#endif
}
