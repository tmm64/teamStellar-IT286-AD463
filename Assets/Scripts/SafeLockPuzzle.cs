using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using System.Collections;

public class SafeLockPuzzle : MonoBehaviour
{
    [Header("Puzzle Info")]
    [SerializeField] private int _CodeDigit1 = 0;   // First digit (0-95, increments of 5)
    [SerializeField] private int _CodeDigit2 = 50;  // Second digit (0-95, increments of 5)
    [SerializeField] private int _CodeDigit3 = 25;  // Third digit (0-95, increments of 5)
    [SerializeField] private UnityEvent _PuzzleSolved;
    
    [Header("Flags")]
    [SerializeField] private string _SolvedFlagName = ""; // Leave empty to not use flags
    
    [Header("Messages")]
    [SerializeField] private string _CorrectCodeMessage = "Safe Unlocked!";
    [SerializeField] private string _WrongCodeMessage = "Wrong Code!";
    [SerializeField] private bool _ShowCurrentCodeOnWrong = true;
    
    [Header("Puzzle Settings")]
    [SerializeField] private GameObject _LockInteractive;
    [SerializeField] private GameObject _LockPuzzle;
    [SerializeField] private Camera _VirtualCamera;
    [SerializeField] private Camera _MainCamera;
    [SerializeField] private DialogueUI _DialogueUI;
    
    [Header("Dial Settings")]
    [SerializeField] private Transform _Cylinder;
    
    [Header("Input")]
    [SerializeField] private Transform _PlayerTransform;
    
    // Hard-coded rotation values for each digit (0-95 in increments of 5)
    // Each digit maps to a Y rotation value
    private readonly float[] DIGIT_ROTATIONS = {
        0f, -19f, -38f, -57f, -76f, -95f, -114f, -133f, -152f, -171f,    // 0-9 (0-45 degrees)
        -190f, -209f, -228f, -247f, -266f, -285f, -304f, -323f, -342f, -361f  // 10-19 (50-95 degrees)
    };
    
    private int[] _TargetCode;
    private int[] _CurrentCode;
    private int _CodeStage = 0; // 0 = first digit (right), 1 = second digit (left), 2 = third digit (right)
    private int _CurrentDialPosition = 0; // 0-19 representing 0-95 in increments of 5
    private bool _IsPuzzleActive = false;
    private bool _IsSubmitInProgress = false;
    
    private player_Movement _PlayerMovement;
    private mouse_Movement _MouseMovement;
    private player_Interact _PlayerInteract;
    private Inventory _Inventory;
    
    private bool _DKeyWasPressedLastFrame = false;
    private bool _AKeyWasPressedLastFrame = false;

    void Start()
    {
        // Initialize target code
        _TargetCode = new int[3];
        _TargetCode[0] = _CodeDigit1;
        _TargetCode[1] = _CodeDigit2;
        _TargetCode[2] = _CodeDigit3;
        
        // Initialize current code
        _CurrentCode = new int[3] { 0, 0, 0 };
        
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
        
        if (_MainCamera == null)
            _MainCamera = Camera.main;
        
        // Ensure virtual camera is disabled at start
        if (_VirtualCamera != null)
            _VirtualCamera.gameObject.SetActive(false);
    }

    // Frame the puzzle was opened on. The F press that opened it is still "pressed this frame", so input is ignored
    // until the next frame, or it would be read as a submit and show the wrong-code message right away.
    private int _StartedFrame = -1;

    void Update()
    {
        if (!_IsPuzzleActive)
            return;

        if (Time.frameCount == _StartedFrame)
            return;

        // Check for submit input (F key)
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame && !_IsSubmitInProgress)
        {
            SubmitDigit();
            return;
        }

        // Check for exit input (ESC key)
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            ExitPuzzle();
            return;
        }

        HandleDialRotation();
    }

    private void HandleDialRotation()
    {
        Keyboard keyboard = Keyboard.current;
        
        if (keyboard == null)
            return;

        // Handle rotation with A/D or Arrow keys - ONE STEP PER KEY PRESS
        bool dPressed = keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed;
        bool aPressed = keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed;
        
        // Detect key press (transition from not pressed to pressed)
        if (dPressed && !_DKeyWasPressedLastFrame)
        {
            RotateDialRight();
            Debug.Log($"[SafeLock] Dial rotated right, Position: {_CurrentDialPosition} (Code: {_CurrentCode[_CodeStage]})");
        }
        
        if (aPressed && !_AKeyWasPressedLastFrame)
        {
            RotateDialLeft();
            Debug.Log($"[SafeLock] Dial rotated left, Position: {_CurrentDialPosition} (Code: {_CurrentCode[_CodeStage]})");
        }
        
        // Update last frame state for next frame's press detection
        _DKeyWasPressedLastFrame = dPressed;
        _AKeyWasPressedLastFrame = aPressed;
    }

    private void RotateDialRight()
    {
        // Move to next digit (wraps around)
        _CurrentDialPosition = (_CurrentDialPosition + 1) % 20;
        _CurrentCode[_CodeStage] = _CurrentDialPosition * 5; // Convert position to actual value (0-95)
        ApplyRotation();
    }

    private void RotateDialLeft()
    {
        // Move to previous digit (wraps around)
        _CurrentDialPosition = (_CurrentDialPosition - 1 + 20) % 20;
        _CurrentCode[_CodeStage] = _CurrentDialPosition * 5; // Convert position to actual value (0-95)
        ApplyRotation();
    }

    private void ApplyRotation()
    {
        if (_Cylinder == null)
            return;

        // Set the Y rotation to the hard-coded value for this position
        Vector3 eulerAngles = _Cylinder.localRotation.eulerAngles;
        eulerAngles.y = DIGIT_ROTATIONS[_CurrentDialPosition];
        _Cylinder.localRotation = Quaternion.Euler(eulerAngles);
        
        Debug.Log($"[SafeLock] Cylinder Y rotation set to {eulerAngles.y}° for position {_CurrentDialPosition}");
    }

    private void SubmitDigit()
    {
        Debug.Log($"[SafeLock] Digit {_CodeStage} submitted: {_CurrentCode[_CodeStage]}");
        
        if (_CodeStage < 2)
        {
            // More digits to input
            _CodeStage++;
            _CurrentDialPosition = 0;
            _CurrentCode[_CodeStage] = 0;
            ApplyRotation();
            
            string stageText = _CodeStage == 1 ? "Second" : "Third";
            Debug.Log($"[SafeLock] Moving to {stageText} digit");
        }
        else
        {
            // All digits submitted, check if correct
            _IsSubmitInProgress = true;
            CheckCode();
        }
    }

    private void CheckCode()
    {
        bool isCorrect = (_CurrentCode[0] == _TargetCode[0] && 
                         _CurrentCode[1] == _TargetCode[1] && 
                         _CurrentCode[2] == _TargetCode[2]);
        
        if (isCorrect)
        {
            if (_DialogueUI != null)
            {
                _DialogueUI.Show(new string[] { _CorrectCodeMessage }, null);
            }
            Debug.Log($"[SafeLock] Code correct! Target: {_TargetCode[0]}-{_TargetCode[1]}-{_TargetCode[2]}, Input: {_CurrentCode[0]}-{_CurrentCode[1]}-{_CurrentCode[2]}");
            StartCoroutine(SolvePuzzleWithDelay(2f));
        }
        else
        {
            if (_DialogueUI != null)
            {
                System.Collections.Generic.List<string> wrongMessage = new System.Collections.Generic.List<string> { _WrongCodeMessage };
                if (_ShowCurrentCodeOnWrong)
                    wrongMessage.Add($"Input: {_CurrentCode[0]}-{_CurrentCode[1]}-{_CurrentCode[2]}");
                _DialogueUI.Show(wrongMessage.ToArray(), null);
            }
            Debug.Log($"[SafeLock] Code wrong! Target: {_TargetCode[0]}-{_TargetCode[1]}-{_TargetCode[2]}, Input: {_CurrentCode[0]}-{_CurrentCode[1]}-{_CurrentCode[2]}");
            StartCoroutine(ResetAfterWrongCode());
        }
    }

    private IEnumerator ResetAfterWrongCode()
    {
        yield return new WaitForSeconds(1.5f);
        _IsSubmitInProgress = false;
        
        // Reset to first digit
        _CodeStage = 0;
        _CurrentDialPosition = 0;
        _CurrentCode = new int[3] { 0, 0, 0 };
        ApplyRotation();
        
        Debug.Log("[SafeLock] Puzzle reset for retry");
    }

    private IEnumerator SolvePuzzleWithDelay(float delaySeconds)
    {
        yield return new WaitForSeconds(delaySeconds);
        SolvePuzzle();
    }

    private void SolvePuzzle()
    {
        _IsPuzzleActive = false;
        
        // Switch cameras back to main
        if (_VirtualCamera != null)
            _VirtualCamera.gameObject.SetActive(false);
        if (_MainCamera != null)
            _MainCamera.gameObject.SetActive(true);
        
        // Restore player controls
        RestorePlayerControls();
        
        // Set flag in FlagTracker if configured
        if (!string.IsNullOrWhiteSpace(_SolvedFlagName))
        {
            FlagTracker.Current.SetFlag(_SolvedFlagName);
            Debug.Log($"[SafeLock] Flag '{_SolvedFlagName}' set in FlagTracker");
        }
        
        // Invoke the solved event
        if (_PuzzleSolved != null)
            _PuzzleSolved.Invoke();
    }

    public void StartPuzzle()
    {
        if (_IsPuzzleActive)
            return;

        _IsPuzzleActive = true;
        _IsSubmitInProgress = false;
        _StartedFrame = Time.frameCount;
        
        // Reset puzzle state
        _CodeStage = 0;
        _CurrentDialPosition = 0;
        _CurrentCode = new int[3] { 0, 0, 0 };
        
        // Deactivate interactive lock, activate puzzle
        if (_LockInteractive != null)
            _LockInteractive.SetActive(false);
        if (_LockPuzzle != null)
            _LockPuzzle.SetActive(true);
        
        // Set initial dial position
        ApplyRotation();
        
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

    private void DisablePlayerControls()
    {
        // Disable movement and interaction scripts
        if (_PlayerMovement != null)
            _PlayerMovement.enabled = false;
        if (_PlayerInteract != null)
            _PlayerInteract.enabled = false;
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
        if (_MouseMovement != null)
            _MouseMovement.enabled = true;
        if (_Inventory != null)
            _Inventory.enabled = true;
        
        // Lock cursor again for normal gameplay
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public int[] GetCurrentCode()
    {
        return _CurrentCode;
    }

    public int[] GetTargetCode()
    {
        return _TargetCode;
    }

    public bool IsPuzzleActive()
    {
        return _IsPuzzleActive;
    }

    public int GetCodeStage()
    {
        return _CodeStage;
    }
}
