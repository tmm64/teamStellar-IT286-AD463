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
    
    [Header("Cylinder Settings")]
    [SerializeField] private List<Transform> _Cylinders = new List<Transform>();
    [SerializeField] private float _RotationSpeed = 2f;
    [SerializeField] private float _SnapAngle = 36f; // 360 / 10 digits
    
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
    private InputAction _interactInput;
    private InputAction _moveInput;
    
    private Vector3 _LastMousePos;
    private bool _WasRotatingLastFrame = false;
    private bool _WKeyWasPressedLastFrame = false;
    private bool _SKeyWasPressedLastFrame = false;
    
    // Track rotation amount per cylinder (in degrees) to avoid euler angle ambiguity
    private float[] _CylinderRotations; // tracks cumulative rotation for each cylinder

    void Start()
    {
        _CurrentCode = new string('0', _PuzzleCode.Length);
        
        // Initialize cylinder rotation tracker
        _CylinderRotations = new float[_Cylinders.Count];
        for (int i = 0; i < _CylinderRotations.Length; i++)
            _CylinderRotations[i] = 0f;
        
        // Find player if not assigned
        if (_PlayerTransform == null)
            _PlayerTransform = transform.root;
        
        // Cache player components
        _PlayerMovement = _PlayerTransform.GetComponent<player_Movement>();
        _MouseMovement = _PlayerTransform.GetComponentInChildren<mouse_Movement>();
        _PlayerInteract = _PlayerTransform.GetComponent<player_Interact>();
        _PlayerInteractor = _PlayerTransform.GetComponentInChildren<PlayerInteractor>(true);
        _Inventory = FindObjectOfType<Inventory>();
        
        // Find DialogueUI if not assigned
        if (_DialogueUI == null)
            _DialogueUI = _PlayerTransform.GetComponentInChildren<DialogueUI>();
        
        // Cache input actions
        _interactInput = InputSystem.actions.FindAction("Interact");
        _moveInput = InputSystem.actions.FindAction("Move");
        
        if (_MainCamera == null)
            _MainCamera = Camera.main;
        
        // Ensure virtual camera is disabled at start
        if (_VirtualCamera != null)
            _VirtualCamera.gameObject.SetActive(false);
    }

    void Update()
    {
        if (!_IsPuzzleActive)
            return;

        // PlayerInteractor is disabled during the puzzle, so F must also close dialogue here
        if (_DialogueUI != null && _DialogueUI.IsOpen)
        {
            if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
                _DialogueUI.Advance();
            return;
        }

        // Check for submit code input (F key) - but only if not already processing a submit
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame && !_IsSubmitInProgress)
        {
            SubmitCode();
            return;
        }

        // Check for exit input
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            ExitPuzzle();
            return;
        }

        HandleCylinderRotation();
    }

    private void HandleCylinderRotation()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        
        if (keyboard == null)
            return;

        // Handle rotation with WASD keys - ONE STEP PER KEY PRESS
        // W/Up = rotate up (to next digit), S/Down = rotate down (to previous digit)
        bool wPressed = keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed;
        bool sPressed = keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed;
        
        // Detect key press (transition from not pressed to pressed)
        if (wPressed && !_WKeyWasPressedLastFrame)
        {
            RotateCylinder(_ActiveCylinderIndex, 36f); // One digit forward
            Debug.Log($"[ComboLock] Cylinder {_ActiveCylinderIndex} rotated forward (W pressed)");
        }
        
        if (sPressed && !_SKeyWasPressedLastFrame)
        {
            RotateCylinder(_ActiveCylinderIndex, -36f); // One digit backward
            Debug.Log($"[ComboLock] Cylinder {_ActiveCylinderIndex} rotated backward (S pressed)");
        }
        
        // Update last frame state for next frame's press detection
        _WKeyWasPressedLastFrame = wPressed;
        _SKeyWasPressedLastFrame = sPressed;

        // Switch cylinders with left/right arrow keys or mouse wheel
        if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)
            SelectNextCylinder();
        if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)
            SelectPreviousCylinder();

        if (mouse != null)
        {
            if (mouse.scroll.ReadValue().y > 0)
                SelectNextCylinder();
            else if (mouse.scroll.ReadValue().y < 0)
                SelectPreviousCylinder();
        }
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
        for (int i = 0; i < _Cylinders.Count; i++)
        {
            // Try to find Outline component (from Quick Outline asset)
            // If not installed, this will gracefully skip
            var outline = _Cylinders[i].GetComponent("Outline");
            if (outline != null)
            {
                var outlineComponent = outline as MonoBehaviour;
                if (outlineComponent != null)
                    outlineComponent.enabled = (i == _ActiveCylinderIndex);
            }
        }
    }

    public void StartPuzzle()
    {
        if (_IsPuzzleActive || IsSolved())
            return;

        _IsPuzzleActive = true;
        _IsSubmitInProgress = false; // Reset flag for new attempt
        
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
