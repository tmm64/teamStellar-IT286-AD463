/*
 * ====================================================================================================
 * mouse_Movement.cs  (on the player: first-person camera look)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Originally written by Steven Flores Camacho for the team. Edited by Peter using Claude Code (Anthropic's AI coding
 *    assistant) so the camera can be turned with the mouse OR a controller's right stick. Sections added or changed with
 *    Claude Code are marked "[Claude Code]".
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Turns the first-person camera: left/right turns the whole player, up/down tilts only the camera (limited so the player
 *  can't look past straight up or straight down). Locks the mouse cursor to the centre of the screen while playing.
 *
 * FEATURES
 *  - Mouse OR right stick, whichever is being used, through the player's Look action.  [Claude Code]
 *  - Separate settings for each: Mouse Sensitivity, and Stick Speed (degrees per second at full tilt) with Invert Stick Y.  [Claude Code]
 *  - Mouse look no longer depends on the frame rate.  [Claude Code]
 *  - With a pause menu in the scene (pauseMenu), the pause menu handles the cursor: it frees it while paused, and this
 *    script locks it again when it's switched back on (Resume). Clicking the screen no longer re-locks it.  [Claude Code]
 *  - Scenes WITHOUT a pause menu keep the old behaviour: Esc frees the cursor; clicking locks it again.
 *  - Esc that closes the inventory does NOT free the cursor, so the player can carry on playing.  [Claude Code]
 *  - Pitch / SetPitch(): read and set the camera's up/down tilt, so a saved game can put the view back.  [Claude Code]
 *  - Paused automatically while a dialogue box, the inventory or the combination lock is open (those scripts switch it off).
 *
 * HOW THE CONTROLS WORK (where the player's input is read)  [Claude Code]
 *  1. Start() finds the Look action in the project's Input Actions (Assets/InputSystem_Actions.inputactions). Look is
 *     bound to BOTH the mouse's movement (<Pointer>/delta) and the gamepad's right stick (<Gamepad>/rightStick).
 *  2. Update() reads it every frame: lookAction.ReadValue<Vector2>(). Whichever device is moving right now provides the
 *     value, so there is nothing to switch: move the mouse and the mouse turns the camera, push the stick and it does.
 *  3. lookAction.activeControl.device says WHICH device that value came from, because the two report differently:
 *       - Mouse: how far it moved THIS FRAME (in pixels). That is already an amount to turn, so it's only scaled by
 *         Mouse Sensitivity.
 *       - Stick: how far it is PUSHED (-1..1), for as long as it's held. That is a speed, so it's multiplied by Stick
 *         Speed (degrees per second) and Time.deltaTime (seconds this frame) to get how far to turn this frame.
 *  4. HandleLook() applies the turn to the player (left/right) and the camera (up/down).
 *  The cursor keys (Esc to free the cursor, left click to lock it) are read from the keyboard and mouse directly on
 *  purpose: they only manage the mouse pointer, which a controller player never sees. They're only used in scenes with
 *  no pause menu; with one, Esc is the Pause button and the pause menu frees / locks the cursor.  [Claude Code]
 *
 * HOW TO ADD ONTO IT
 *  - Tune Mouse Sensitivity and Stick Speed in the Inspector while playing, then copy the values into the Player prefab.
 *  - Smoothing or acceleration for the stick would go in the stick branch of Update(), before HandleLook().
 * ====================================================================================================
 */

using UnityEngine;
using UnityEngine.InputSystem;

/**
 * This script handles camera look for a first-person camera in Unity, with the mouse or a controller's right stick.
 * It allows the player to look around, with sensitivity and limits on vertical rotation.
 * The cursor is locked to the center of the screen when the game starts or when the left mouse button is clicked.
 * Pressing the Escape key unlocks the cursor and makes it visible.
 * author: Steven Flores Camacho
 */
public class mouse_Movement : MonoBehaviour
{
    [SerializeField] private float mouseLook = 0.0f;
    [Tooltip("How fast the mouse turns the camera.")]
    [SerializeField] private float mouseSens = 8.0f;
    [SerializeField] private float mouseLimit = 88.0f;

    // [Claude Code] Added: controller settings.
    [Header("Controller (right stick)")]
    [Tooltip("How fast the camera turns, in degrees per second, with the right stick pushed all the way.")]
    [SerializeField] private float stickSpeed = 180.0f;
    [Tooltip("Tick to make pushing the stick up look down (some players prefer this).")]
    [SerializeField] private bool invertStickY = false;

    public Inventory inventoryRef; //This gets populated at runtime !!!
    private Camera mainCamera;

    // [Claude Code] Added: the player's Look action (mouse movement + gamepad right stick).
    private InputAction lookAction;

    // [Claude Code] Added. The old code multiplied mouse movement by Time.deltaTime, which made the mouse slower at high
    // frame rates and faster at low ones. Mouse movement is already "per frame", so it shouldn't be. This fixed value is
    // what Time.deltaTime was at 60 FPS, so Mouse Sensitivity keeps roughly the same feel as before.
    private const float MouseScale = 1f / 60f;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        mainCamera = GetComponentInChildren<Camera>();
        inventoryRef = FindAnyObjectByType<Inventory>();
        // [Claude Code] INPUT SETUP: find the Look action once (bound to the mouse and the right stick).
        lookAction = PlayerControls.Find("Player/Look");
        LockCursor();
    }

    // Switched back on (e.g. by the pause menu's Resume, or after a dialogue): lock the cursor for looking around again.
    private void OnEnable()
    {
        LockCursor();
    }

    // [Claude Code] Added: the camera's up/down tilt in degrees (negative = looking up), for saving and loading.
    public float Pitch => mouseLook;
    public void SetPitch(float degrees)
    {
        mouseLook = Mathf.Clamp(degrees, -mouseLimit, mouseLimit);
        if (mainCamera == null) mainCamera = GetComponentInChildren<Camera>();
        if (mainCamera != null) mainCamera.transform.localRotation = Quaternion.Euler(mouseLook, 0.0f, 0.0f);
    }

    private void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // Update is called once per frame
    void Update()
    {
        // CURSOR (mouse only, on purpose: a controller player never uses the pointer).
        // [Claude Code] Changed: only in scenes WITHOUT a pause menu. With one, Esc pauses the game; the pause menu frees
        // the cursor and Resume locks it again (by switching this script back on), so clicking doesn't re-lock it.
        if (!pauseMenu.InScene) HandleCursorKeys();

        // [Claude Code] Changed: LOOK, from the Look action (mouse OR right stick) instead of reading the mouse directly.
        if (lookAction == null || Time.timeScale == 0f) return; // no looking while the game is paused (e.g. inventory)
        Look();
    }

    // The old cursor keys, used only when there's no pause menu: Esc frees the cursor, left click locks it.
    private void HandleCursorKeys()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        // [Claude Code] Changed: Esc belongs to the inventory while it's open (it closes it). Ignore that press here, both
        // while the inventory is open and on the frame it closed, whichever of the two scripts runs first this frame.
        // Otherwise closing the inventory with Esc would free the cursor straight away, and the mouse couldn't look around.
        bool escUsedByInventory = inventoryRef != null && (inventoryRef.menuOpened || inventoryRef.ClosedThisFrame);
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !escUsedByInventory)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            if (inventoryRef != null && inventoryRef.menuOpened)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return;
            }
            LockCursor();
        }
    }

    // [Claude Code] Changed: LOOK, from the Look action (mouse OR right stick) instead of reading the mouse directly.
    private void Look()
    {
        Vector2 look = lookAction.ReadValue<Vector2>();
        if (look == Vector2.zero) return;

        // Which device is the value coming from right now?
        InputDevice device = lookAction.activeControl != null ? lookAction.activeControl.device : null;

        if (device is Gamepad)
        {
            // STICK: look is how far the stick is pushed (-1..1). Speed x time = degrees to turn this frame.
            // (The stick works even if the cursor was freed with Esc, since a controller player can't click to lock it.)
            if (invertStickY) look.y = -look.y;
            HandleLook(look * (stickSpeed * Time.deltaTime));
        }
        else
        {
            // MOUSE: look is how far the mouse moved this frame. Only turn while the cursor is locked (after Esc the
            // player is using the pointer, e.g. to click something).
            if (Cursor.lockState != CursorLockMode.Locked) return;
            HandleLook(look * (mouseSens * MouseScale));
        }
    }

    // Lock the cursor to the center of the screen and make it invisible
    private void LockCursor()
    {

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // [Claude Code] Changed (was HandleMouseMovement): turns the view by the given amount in degrees.
    // x turns the whole player left/right; y tilts only the camera up/down, limited to Mouse Limit degrees.
    private void HandleLook(Vector2 degrees)
    {
        mouseLook += -degrees.y;
        mouseLook = Mathf.Clamp(mouseLook, -mouseLimit, mouseLimit);
        mainCamera.transform.localRotation = Quaternion.Euler(mouseLook, 0.0f, 0.0f);
        transform.rotation *= Quaternion.Euler(0.0f, degrees.x, 0.0f);
    }
}
