/*
 * ====================================================================================================
 * ComboLockPuzzle.cs  (number-cylinder padlock, e.g. on the suitcases)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Originally written by Peter (with later changes by teammates) for the team. Edited, updated and iterated on by Peter using Claude Code
 *    (Anthropic's AI coding assistant). Sections added or changed with Claude Code are marked "[Claude Code]".
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  A padlock with turning number cylinders. The player switches between cylinders with Left/Right, turns them with
 *  Up/Down, and submits with Interact; when the digits match the code, the lock is solved, a flag is set and the Puzzle
 *  Solved event runs.
 *
 * FEATURES
 *  - Virtual camera close-up while solving; player controls are paused and restored afterwards.
 *  - Starting Digits: the digit each cylinder shows when the game starts.  [Claude Code]
 *  - Locked Cylinders: ticked cylinders can't be turned and are outlined in the Locked Highlight Color.  [Claude Code]
 *  - Ignores input on the frame the puzzle opens, so the press that opened it isn't read as a submit.  [Claude Code]
 *  - Warns in the editor if a locked cylinder makes the code impossible.  [Claude Code]
 *  - All controls come from the player's Input Actions (PlayerControls), so it works on keyboard and gamepad.  [Claude Code]
 *
 * HOW TO ADD ONTO IT
 *  - The per-cylinder lists (Starting Digits, Locked Cylinders) follow the order of Cylinders and resize automatically.
 *  - To add another per-cylinder setting, add an array next to _LockedCylinders, resize it in OnValidate(), and read it
 *    through a safe getter like IsCylinderLocked().
 *  - New controls: add the action to the Input Actions (keyboard + gamepad binding) and read it through PlayerControls,
 *    never by checking keyboard keys directly.
 *
 * HOW THE CONTROLS WORK (where the player's input is read)  [Claude Code]
 *  Unlike the clock and the safe, this puzzle reads ALL of its controls itself, because StartPuzzle() switches off
 *  PlayerInteractor (and movement) while the lock is open. The actions are found once in Start() through PlayerControls:
 *     Keyboard              Gamepad              Action            What it does here
 *     W/S or Up/Down        left stick up/down   Player/Move (y)   turn the selected cylinder one digit (one per push)
 *     A/D or Left/Right     left stick left/right Player/Move (x)  select the previous / next cylinder
 *     Mouse wheel           -                    UI/ScrollWheel    select the previous / next cylinder (extra)
 *     F                     Y / north            Player/Interact   submit the code, or continue a message
 *     Esc                   B / east             UI/Cancel         leave the puzzle
 *  Update() checks them in that order of priority: continue a message -> submit -> leave -> turn/select
 *  (HandleCylinderRotation()). The frame the puzzle opened on is skipped, so the press that opened it isn't a submit.
 * ====================================================================================================
 */

using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using System.Collections;

public class ComboLockPuzzle : MonoBehaviour
{
    [Header("Puzzle Info")]
    [SerializeField] private string _PuzzleCode = "0000";
    [SerializeField] private UnityEvent _PuzzleSolved;
    
    [Header("Flags")]
    [SerializeField] private string _SolvedFlagName = ""; // Leave empty to not use flags, or set to flag name (e.g. "Lock23_Solved")
    
    [Header("Messages")]
    [SerializeField] private string _CorrectCodeMessage = "Code Correct!";
    [SerializeField] private string _WrongCodeMessage = "Wrong Code!";
    [SerializeField] private bool _ShowCurrentCodeOnWrong = true;
    
    [Header("Puzzle Settings")]
    [SerializeField] private GameObject _LockInteractive;
    [SerializeField] private GameObject _LockPuzzle;
    [SerializeField] private Camera _VirtualCamera;
    [SerializeField] private Camera _MainCamera;
    [SerializeField] private DialogueUI _DialogueUI;
    
    // [Claude Code] Added: starting digits and locked cylinders.
    [Header("Cylinder Settings")]
    [SerializeField] private List<Transform> _Cylinders = new List<Transform>();
    [SerializeField] private float _SnapAngle = 36f; // 360 / 10 digits
    [Tooltip("Digit each cylinder shows when the game starts, in the same order as Cylinders. Missing entries start at 0.")]
    [Range(0, 9)]
    [SerializeField] private int[] _StartingDigits = new int[4];
    [Tooltip("Ticked cylinders ignore W/S and are outlined in the Locked Highlight Color, in the same order as Cylinders.")]
    [SerializeField] private bool[] _LockedCylinders = new bool[4];
    [SerializeField] private Color _LockedHighlightColor = Color.red;
    
    [Header("Input")]
    [SerializeField] private float _RotationSensitivity = 0.5f;
    
    private string _CurrentCode = "";
    private int _ActiveCylinderIndex = 0;
    private bool _IsPuzzleActive = false;
    private bool _IsSubmitInProgress = false; // Prevent multiple submissions while dialogue is open
    [Header("Player Control")]
    [SerializeField] private Transform _PlayerTransform;
    
    private player_Movement _PlayerMovement;
    private mouse_Movement _MouseMovement;
    private player_Interact _PlayerInteract;
    private PlayerInteractor _PlayerInteractor;
    private Inventory _Inventory;
    private bool _Solved = false;
    // [Claude Code] Changed: the player's controls, all from the project's Input Actions (see HOW THE CONTROLS WORK at the top).
    private InputAction _interactInput; // Player/Interact: F, gamepad Y / north
    private InputAction _moveInput;     // Player/Move: W A S D / arrows, gamepad left stick
    private InputAction _backInput;     // UI/Cancel: Esc, gamepad B / east
    private InputAction _scrollInput;   // UI/ScrollWheel: mouse wheel
    // Turn Move into single steps: one cylinder turn / one cylinder switch per push (no hold-to-repeat).
    private readonly PlayerControls.DirectionSteps _UpDownSteps = new PlayerControls.DirectionSteps();
    private readonly PlayerControls.DirectionSteps _LeftRightSteps = new PlayerControls.DirectionSteps();
    
    private Vector3 _LastMousePos;
    private bool _WasRotatingLastFrame = false;
    
    // Track rotation amount per cylinder (in degrees) to avoid euler angle ambiguity
    private float[] _CylinderRotations; // tracks cumulative rotation for each cylinder
    // [Claude Code] Added: cached outlines and their original colours (locked cylinders switch to the locked colour).
    private Outline[] _CylinderOutlines;
    private Color[] _CylinderOutlineColors; // each outline's own (unlocked) color from the Inspector

    void Start()
    {
        _CurrentCode = new string('0', _PuzzleCode.Length);
        
        // Initialize cylinder rotation tracker
        _CylinderRotations = new float[_Cylinders.Count];
        for (int i = 0; i < _CylinderRotations.Length; i++)
            _CylinderRotations[i] = 0f;

        // [Claude Code] Added: apply the starting digits and cache the outlines.
        // Turn each cylinder to its starting digit. Digit = -rotation / 36, so digit d is a rotation of -36 * d.
        for (int i = 0; i < _Cylinders.Count; i++)
        {
            int startDigit = GetStartingDigit(i);
            if (startDigit != 0)
                RotateCylinder(i, -36f * startDigit);
        }

        // Cache outlines and their original colors so locked cylinders can switch to red and back
        _CylinderOutlines = new Outline[_Cylinders.Count];
        _CylinderOutlineColors = new Color[_Cylinders.Count];
        for (int i = 0; i < _Cylinders.Count; i++)
        {
            if (_Cylinders[i] == null) continue;
            _CylinderOutlines[i] = _Cylinders[i].GetComponent<Outline>();
            if (_CylinderOutlines[i] != null)
                _CylinderOutlineColors[i] = _CylinderOutlines[i].OutlineColor;
        }
        
        // Find player if not assigned
        if (_PlayerTransform == null)
            _PlayerTransform = transform.root;
        
        // Cache player components
        _PlayerMovement = _PlayerTransform.GetComponent<player_Movement>();
        _MouseMovement = _PlayerTransform.GetComponentInChildren<mouse_Movement>();
        _PlayerInteract = _PlayerTransform.GetComponent<player_Interact>();
        _Inventory = FindAnyObjectByType<Inventory>();
        
        // Find DialogueUI if not assigned
        if (_DialogueUI == null)
            _DialogueUI = _PlayerTransform.GetComponentInChildren<DialogueUI>();
        
        // INPUT SETUP: find the player's actions once (keyboard and gamepad bindings come with them).
        _interactInput = PlayerControls.Find(PlayerControls.InteractName);
        _moveInput = PlayerControls.Find(PlayerControls.MoveName);
        _backInput = PlayerControls.Find(PlayerControls.BackName);
        _scrollInput = PlayerControls.Find(PlayerControls.ScrollName);
        
        if (_MainCamera == null)
            _MainCamera = Camera.main;
        
        // Ensure virtual camera is disabled at start
        if (_VirtualCamera != null)
            _VirtualCamera.gameObject.SetActive(false);
    }

    // [Claude Code] Added: ignore input on the frame the puzzle opened.
    // Frame the puzzle was opened on. The F press that opened it is still "pressed this frame", so input is ignored
    // until the next frame, or it would be read as a submit and show the wrong-code message right away.
    private int _StartedFrame = -1;

    // INPUT: runs every frame, but only does anything while the puzzle is open.
    // [Claude Code] Changed: reads the Input Actions (keyboard or gamepad) instead of the F/Esc/W/S/A/D keys directly.
    void Update()
    {
        if (!_IsPuzzleActive)
            return;

        if (Time.frameCount == _StartedFrame)
            return;

        // WasPressedThisFrame() is true only on the one frame the button goes down.
        bool interactPressed = _interactInput != null && _interactInput.WasPressedThisFrame();

        // INTERACT while a message is showing (e.g. "That's not the code"): continue it. PlayerInteractor normally does
        // this, but it is switched off during the puzzle, so this script has to.
        if (_DialogueUI != null && _DialogueUI.IsOpen)
        {
            if (interactPressed)
                _DialogueUI.Advance();
            return;
        }

        // INTERACT (F / Y): submit the code, unless a submit is already being processed.
        if (interactPressed && !_IsSubmitInProgress)
        {
            SubmitCode();
            return;
        }

        // BACK (Esc / B): leave the puzzle.
        if (_backInput != null && _backInput.WasPressedThisFrame())
        {
            ExitPuzzle();
            return;
        }

        HandleCylinderRotation();
    }

    // UP/DOWN turns the selected cylinder, LEFT/RIGHT (or the mouse wheel) selects another cylinder.
    // [Claude Code] Changed: reads the Move action (keyboard or gamepad) instead of the W/S/A/D/arrow keys.
    private void HandleCylinderRotation()
    {
        // Move gives the direction being pushed right now: x = left(-1)/right(+1), y = down(-1)/up(+1).
        Vector2 move = _moveInput != null ? _moveInput.ReadValue<Vector2>() : Vector2.zero;

        // UP/DOWN (W/S / stick): DirectionSteps returns +1 or -1 only on the frame a push starts, so holding the stick or
        // key turns the cylinder once, not every frame. Locked cylinders ignore it.
        int turn = _UpDownSteps.Step(move.y);
        if (turn != 0 && !IsCylinderLocked(_ActiveCylinderIndex))
        {
            RotateCylinder(_ActiveCylinderIndex, turn * 36f); // 36 degrees = one digit (360 / 10 digits)
            Debug.Log($"[ComboLock] Cylinder {_ActiveCylinderIndex} rotated {(turn > 0 ? "forward" : "backward")}");
        }

        // LEFT/RIGHT (A/D / stick): select the previous or next cylinder, once per push.
        int select = _LeftRightSteps.Step(move.x);
        if (select > 0) SelectNextCylinder();
        else if (select < 0) SelectPreviousCylinder();

        // MOUSE WHEEL (UI/ScrollWheel action): an extra way to select cylinders on keyboard and mouse.
        float scroll = _scrollInput != null ? _scrollInput.ReadValue<Vector2>().y : 0f;
        if (scroll > 0f) SelectNextCylinder();
        else if (scroll < 0f) SelectPreviousCylinder();
    }

    private void RotateCylinder(int cylinderIndex, float rotationAmount)
    {
        if (cylinderIndex < 0 || cylinderIndex >= _Cylinders.Count)
            return;

        Transform cylinder = _Cylinders[cylinderIndex];
        // Rotate around X axis by the specified amount (36 degrees per digit)
        cylinder.Rotate(Vector3.right, rotationAmount, Space.Self);
        
        // Track cumulative rotation for this cylinder
        _CylinderRotations[cylinderIndex] += rotationAmount;
        
        // Immediately update code since we're rotating by exact increments (36 degrees = 1 digit)
        UpdateCylinderValue(cylinderIndex);
    }

    private void SnapToNearestNumber(int cylinderIndex)
    {
        if (cylinderIndex < 0 || cylinderIndex >= _Cylinders.Count)
            return;

        Transform cylinder = _Cylinders[cylinderIndex];
        
        // Get current rotation and snap to nearest 36 degree increment (360/10 digits)
        float currentX = cylinder.localRotation.eulerAngles.x;
        
        // Normalize to -180 to 180 range
        if (currentX > 180) currentX -= 360;
        
        // Snap to nearest 36-degree increment
        float snappedX = Mathf.Round(currentX / 36f) * 36f;
        
        // Apply snapped rotation
        Vector3 eulerAngles = cylinder.localRotation.eulerAngles;
        eulerAngles.x = snappedX;
        cylinder.localRotation = Quaternion.Euler(eulerAngles);
        
        Debug.Log($"[ComboLock] Cylinder {cylinderIndex} SNAPPED to rotation {snappedX}°");
        
        // NOW update the code value - only when snapped to exact position
        UpdateCylinderValue(cylinderIndex);
    }

    private void UpdateCylinderValue(int cylinderIndex)
    {
        if (cylinderIndex < 0 || cylinderIndex >= _Cylinders.Count)
            return;

        // Use tracked rotation amount instead of extracting from euler angles
        float totalRotation = _CylinderRotations[cylinderIndex];
        
        // Each 36° represents one digit, starting from 0
        // Normalize rotation to 0-359 range to get digit 0-9
        int digitValue = Mathf.RoundToInt(-totalRotation / 36f) % 10;
        if (digitValue < 0) digitValue += 10;
        
        // Update current code
        char[] codeArray = _CurrentCode.ToCharArray();
        codeArray[cylinderIndex] = ((char)('0' + digitValue));
        _CurrentCode = new string(codeArray);
        
        Debug.Log($"Cylinder {cylinderIndex}: Rotation={totalRotation:F1}° → Digit {digitValue}, Full Code: {_CurrentCode}");
    }

    private void SubmitCode()
    {
        // Check if code is correct when player presses F
        if (_CurrentCode == _PuzzleCode)
        {
            _IsSubmitInProgress = true; // Lock to prevent multiple submissions
            if (_DialogueUI != null)
            {
                // If dialogue is still open from previous attempt, wait for it to close
                if (_DialogueUI.IsOpen)
                {
                    StartCoroutine(ShowCorrectMessageWhenReady());
                }
                else
                {
                    ShowCorrectMessage();
                }
            }
            else
            {
                // No dialogue system, just solve immediately
                Debug.Log("Code correct! Lock unlocked!");
                StartCoroutine(SolvePuzzleWithDelay(2f));
            }
        }
        else
        {
            _IsSubmitInProgress = true; // Lock to prevent rapid submissions
            if (_DialogueUI != null)
            {
                List<string> wrongMessage = new List<string> { _WrongCodeMessage };
                if (_ShowCurrentCodeOnWrong)
                    wrongMessage.Add($"Current: {_CurrentCode}");
                _DialogueUI.Show(wrongMessage.ToArray(), null);
            }
            Debug.Log("Code wrong! Current: " + _CurrentCode + ", Expected: " + _PuzzleCode);
            // After a delay, reset submit flag to allow another attempt
            StartCoroutine(ResetSubmitFlagAfterDelay(1.5f));
        }
    }

    private void ShowCorrectMessage()
    {
        string[] correctMessage = { _CorrectCodeMessage };
        _DialogueUI.Show(correctMessage, null);
        Debug.Log("Code correct! Lock unlocked!");
        // Wait 2 seconds so player can see the success message, then flag stays locked (we're exiting anyway)
        StartCoroutine(SolvePuzzleWithDelay(2f));
    }

    private IEnumerator ShowCorrectMessageWhenReady()
    {
        // Wait for the dialogue from the previous attempt to close
        while (_DialogueUI.IsOpen)
            yield return null;
        
        ShowCorrectMessage();
    }

    private IEnumerator ResetSubmitFlagAfterDelay(float delaySeconds)
    {
        yield return new WaitForSeconds(delaySeconds);
        _IsSubmitInProgress = false;
    }

    private void SelectNextCylinder()
    {
        _ActiveCylinderIndex = (_ActiveCylinderIndex + 1) % _Cylinders.Count;
        HighlightActiveCylinder();
    }

    private void SelectPreviousCylinder()
    {
        _ActiveCylinderIndex = (_ActiveCylinderIndex - 1 + _Cylinders.Count) % _Cylinders.Count;
        HighlightActiveCylinder();
    }

    private void HighlightActiveCylinder()
    {
        if (_CylinderOutlines == null)
            return;

        for (int i = 0; i < _CylinderOutlines.Length; i++)
        {
            Outline outline = _CylinderOutlines[i];
            if (outline == null)
                continue;

            bool active = i == _ActiveCylinderIndex;
            if (active)
                outline.OutlineColor = IsCylinderLocked(i) ? _LockedHighlightColor : _CylinderOutlineColors[i];
            outline.enabled = active;
        }
    }

    // [Claude Code] Added methods: safe lookups for the per-cylinder settings, and the editor check below.
    private bool IsCylinderLocked(int cylinderIndex)
    {
        return _LockedCylinders != null && cylinderIndex >= 0 && cylinderIndex < _LockedCylinders.Length
            && _LockedCylinders[cylinderIndex];
    }

    private int GetStartingDigit(int cylinderIndex)
    {
        if (_StartingDigits == null || cylinderIndex < 0 || cylinderIndex >= _StartingDigits.Length)
            return 0;
        return Mathf.Clamp(_StartingDigits[cylinderIndex], 0, 9);
    }

    // ====================================================================================================
    // EDITOR-ONLY SECTION (#if UNITY_EDITOR ... #endif)
    // What #if UNITY_EDITOR means: everything between it and #endif only exists while working in the Unity Editor.
    // When the game is built, Unity leaves this code out completely, as if it was never written. That's needed because
    // editor-only tools (UnityEditor.*, Scene-view drawing, Inspector checks) don't exist in a built game and would
    // otherwise stop the build from compiling. None of it affects gameplay.
    //
    // WHAT IT DOES: OnValidate() is called by Unity every time a value on this component is changed in the Inspector (and when the
    //   scene loads in the editor). It keeps Starting Digits and Locked Cylinders the same length as the Cylinders list,
    //   and checks that no cylinder is locked on a digit the Puzzle Code doesn't use, which would make the lock unsolvable.
    // WHAT IT LOOKS LIKE: Mostly invisible: when you add or remove a cylinder, the Starting Digits and Locked Cylinders lists grow or
    //   shrink to match by themselves. If a locked cylinder makes the code impossible, a yellow warning appears in the
    //   Console, e.g. "[ComboLock] Cylinder 1 is locked on 3 but the code needs 7 there, so 'Lock' can never be solved."
    // ====================================================================================================
#if UNITY_EDITOR
    private void OnValidate()
    {
        int count = _Cylinders != null ? _Cylinders.Count : 0;
        if (_StartingDigits == null || _StartingDigits.Length != count)
            System.Array.Resize(ref _StartingDigits, count);
        if (_LockedCylinders == null || _LockedCylinders.Length != count)
            System.Array.Resize(ref _LockedCylinders, count);

        for (int i = 0; i < count; i++)
        {
            if (!_LockedCylinders[i] || _PuzzleCode == null || i >= _PuzzleCode.Length)
                continue;
            int startDigit = Mathf.Clamp(_StartingDigits[i], 0, 9);
            if (_PuzzleCode[i] != (char)('0' + startDigit))
                Debug.LogWarning($"[ComboLock] Cylinder {i} is locked on {startDigit} but the code needs {_PuzzleCode[i]} there, so '{name}' can never be solved.", this);
        }
    }
#endif

    public void StartPuzzle()
    {
        if (_IsPuzzleActive || IsSolved())
            return;

        _IsPuzzleActive = true;
        _IsSubmitInProgress = false; // Reset flag for new attempt
        // [Claude Code] Added: remember the opening frame and highlight the first cylinder right away.
        _StartedFrame = Time.frameCount;
        // A direction already held when the puzzle opens (e.g. still walking) is ignored until it's let go.
        _UpDownSteps.Reset();
        _LeftRightSteps.Reset();

        // Show the outline on the selected cylinder right away (red if it is locked)
        HighlightActiveCylinder();
        
        // Don't show dialogue on startup - wait for player to submit
        // Dialogue will only appear when they press F
        
        // Deactivate interactive lock, activate puzzle
        if (_LockInteractive != null)
            _LockInteractive.SetActive(false);
        if (_LockPuzzle != null)
            _LockPuzzle.SetActive(true);
        
        // Disable player controls
        DisablePlayerControls();
        
        // Switch to virtual camera with a slight delay to ensure smooth transition
        StartCoroutine(ActivateVirtualCamera());
    }

    private IEnumerator ActivateVirtualCamera()
    {
        // Give the player control script a frame to disable
        yield return new WaitForEndOfFrame();
        
        if (_VirtualCamera != null)
            _VirtualCamera.gameObject.SetActive(true);
        if (_MainCamera != null)
            _MainCamera.gameObject.SetActive(false);
    }

    public void ExitPuzzle()
    {
        if (!_IsPuzzleActive)
            return;

        _IsPuzzleActive = false;
        
        // Reactivate interactive lock, deactivate puzzle
        if (_LockInteractive != null)
            _LockInteractive.SetActive(true);
        if (_LockPuzzle != null)
            _LockPuzzle.SetActive(false);
        
        // Switch cameras back to main
        if (_VirtualCamera != null)
            _VirtualCamera.gameObject.SetActive(false);
        if (_MainCamera != null)
            _MainCamera.gameObject.SetActive(true);
        
        // Restore player controls
        RestorePlayerControls();
    }

    private IEnumerator SolvePuzzleWithDelay(float delaySeconds)
    {
        yield return new WaitForSeconds(delaySeconds);
        SolvePuzzle();
    }

    private bool IsSolved()
    {
        return _Solved || (!string.IsNullOrWhiteSpace(_SolvedFlagName) && FlagTracker.Current.HasFlag(_SolvedFlagName));
    }

    private void SolvePuzzle()
    {
        _IsPuzzleActive = false;
        _Solved = true;
        
        // Switch cameras back to main
        if (_VirtualCamera != null)
            _VirtualCamera.gameObject.SetActive(false);
        if (_MainCamera != null)
            _MainCamera.gameObject.SetActive(true);
        
        // Hide the puzzle face now that it is solved
        if (_LockPuzzle != null)
            _LockPuzzle.SetActive(false);
        
        // Restore player controls
        RestorePlayerControls();
        
        // Set flag in FlagTracker if configured
        if (!string.IsNullOrWhiteSpace(_SolvedFlagName))
        {
            FlagTracker.Current.SetFlag(_SolvedFlagName);
            Debug.Log($"[ComboLock] Flag '{_SolvedFlagName}' set in FlagTracker");
        }
        
        // Invoke the solved event
        if (_PuzzleSolved != null)
            _PuzzleSolved.Invoke();
    }

    private void DisablePlayerControls()
    {
        // Disable movement and interaction scripts
        if (_PlayerMovement != null)
            _PlayerMovement.enabled = false;
        if (_PlayerInteract != null)
            _PlayerInteract.enabled = false;
        if (_PlayerInteractor != null)
            _PlayerInteractor.enabled = false;
        if (_MouseMovement != null)
            _MouseMovement.enabled = false;
        if (_Inventory != null)
            _Inventory.enabled = false;
        
        // Lock cursor but keep it visible for puzzle
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void RestorePlayerControls()
    {
        // Re-enable movement and interaction scripts
        if (_PlayerMovement != null)
            _PlayerMovement.enabled = true;
        if (_PlayerInteract != null)
            _PlayerInteract.enabled = true;
        if (_PlayerInteractor != null)
            _PlayerInteractor.enabled = true;
        if (_MouseMovement != null)
            _MouseMovement.enabled = true;
        if (_Inventory != null)
            _Inventory.enabled = true;
        
        // Lock cursor again for normal gameplay
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public string GetCurrentCode()
    {
        return _CurrentCode;
    }

    public string GetTargetCode()
    {
        return _PuzzleCode;
    }

    public bool IsPuzzleActive()
    {
        return _IsPuzzleActive;
    }
}
