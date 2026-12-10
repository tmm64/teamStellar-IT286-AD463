/*
 * ====================================================================================================
 * player_Movement.cs  (on the player)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Originally written by Steven Flores Camacho for the team. Edited, updated and iterated on by Peter using Claude Code
 *    (Anthropic's AI coding assistant). Sections added or changed with Claude Code are marked "[Claude Code]".
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Handles player movement: walking, sprinting, crouching, crawling and jumping, using Unity's CharacterController and
 *  the Input System, plus camera height for each stance and view bobbing.
 *
 * FEATURES
 *  - Walk, sprint, crouch, crawl and jump, with a check that there's room to stand back up.
 *  - Camera height follows the stance smoothly; view bobbing while moving.
 *  - IsCrouching / IsCrawling: read by StoryInteractable so an interaction can require a stance.  [Claude Code]
 *
 * HOW TO ADD ONTO IT
 *  - Expose any new state other scripts need as a read-only property next to IsCrouching/IsCrawling, rather than making
 *    the stance field public.
 * ====================================================================================================
 */

using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.InputSystem;
[RequireComponent(typeof(CharacterController))]
/**
 * This script handles player movement, including walking, sprinting, crouching, crawling, and jumping.
 * It uses Unity's CharacterController for movement and InputSystem for input handling.
 * author: Steven Flores Camacho
 */

public class player_Movement : MonoBehaviour
{
    private enum Stance { Standing, Crouching, Crawling };
    // Read by StoryInteractable so an interaction can depend on how the player is positioned.
    // [Claude Code] Added: read-only stance checks for StoryInteractable's Required Stance.
    public bool IsCrouching => stance == Stance.Crouching;
    public bool IsCrawling => stance == Stance.Crawling;
    [SerializeField] private float speedWalk = 5.5f;
    [SerializeField] private float speedSprint = 9.25f;
    [SerializeField] private float speedCrouch = 2.8f;
    [SerializeField] private float speedCrawl = 1.5f;
    [SerializeField] private float speedCurrent = 0.0f;

    [SerializeField] private float jumpForce = 4.0f;
    [SerializeField] private float Gravity = -15f;

    [SerializeField] private float crouchHeight = 1.0f;
    [SerializeField] private float crawlHeight = 0.50f;
    [SerializeField] private float standingHeight = 2.0f;

    [SerializeField] private Transform cameraHeight;
    [SerializeField] private Transform visualModel;

    [SerializeField] private LayerMask standClear = ~0;

    [Header("View Bobbing")]
    [SerializeField] private bool bobEnabled = true;
    [SerializeField] private float bobFrequency = 1.0f;  // higher = faster steps
    [SerializeField] private float bobAmountY = 0.04f;   // vertical bounce
    [SerializeField] private float bobAmountX = 0.02f;   // side-to-side sway
    [SerializeField] private float bobSmoothing = 10f;   // how fast the bob fades in/out

    private float bobTimer;
    private Vector3 bobOffset;
    private Vector3 cameraBasePos; // camera position without the bob
    private float cameraTopOffset, standingTop;

    private CharacterController controller;
    private InputAction inputMove, inputJump, inputSprint, inputCrouch, inputCrawl;
    private bool jumping = false;
    private Vector3 moveDirection, centerNormal, centerCrouch, centerCrawl;

    private Stance stance = Stance.Standing;

    void Awake()
    {
        controller = GetComponent<CharacterController>();

        inputMove = InputSystem.actions.FindAction("Move");
        inputSprint = InputSystem.actions.FindAction("Sprint");
        inputCrouch = InputSystem.actions.FindAction("Crouch");
        inputCrawl = InputSystem.actions.FindAction("Crawl");
        inputJump = InputSystem.actions.FindAction("Jump");
    }
    // Subscribe when the component is enabled
    void OnEnable()
    { 
        if (inputJump != null) inputJump.started += jumpingCurrent;
        if (inputCrouch != null) inputCrouch.started += crouchingCurrent;
        if (inputCrawl != null) inputCrawl.started += crawlingCurrent;
    }

    // Unsubscribe when disabled or destroyed
    void OnDisable()
    {
        if (inputJump != null) inputJump.started -= jumpingCurrent;
        if (inputCrouch != null) inputCrouch.started -= crouchingCurrent;
        if (inputCrawl != null) inputCrawl.started -= crawlingCurrent;
    }


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {

        controller = GetComponent<CharacterController>();
        standingHeight = controller.height;
        centerNormal = controller.center;
        centerCrouch = new Vector3(controller.center.x, controller.center.y - (controller.height - crouchHeight) / 2, controller.center.z);
        centerCrawl = new Vector3(controller.center.x, controller.center.y - (controller.height - crawlHeight) / 2, controller.center.z);

        standingTop = centerNormal.y + standingHeight / 2f;
        cameraTopOffset = cameraHeight.localPosition.y - standingTop;
        cameraBasePos = cameraHeight.localPosition;

        speedCurrent = speedWalk;
    }

    // Update is called once per frame
    void Update()
    {

        if (inputMove == null || inputSprint == null)
            return;
        Vector2 moveVector = inputMove.ReadValue<Vector2>();

        if (!controller.isGrounded)
        {
            jumping = false;
        }
        if (stance == Stance.Standing && inputSprint.IsPressed() && moveVector.y > 0.1f)
        {
            speedCurrent = speedSprint;
        }else if (stance == Stance.Standing && !inputSprint.IsPressed())
        {
            speedCurrent = speedWalk;
        }

        HandleMovement(moveVector);
        UpdateCameraHeight();
    }

    // HandleMovement method to process movement input to move the character
    private void HandleMovement(Vector2 moveVector)
    {
        Vector3 fwd = transform.TransformDirection(Vector3.forward);
        Vector3 right = transform.TransformDirection(Vector3.right);
        float oldy = moveDirection.y;

        Vector2 newSpeed = new Vector2(moveVector.y * speedCurrent, moveVector.x * speedCurrent);
        moveDirection = (fwd * newSpeed.x) + (right * newSpeed.y);
        if (jumping && controller.isGrounded)
            moveDirection.y = jumpForce;
        else
            moveDirection.y = oldy;

        if (!controller.isGrounded)
            moveDirection.y += Gravity * Time.deltaTime;

        controller.Move(moveDirection * Time.deltaTime);
    }
    // jumpingCurrent method to handle the jump input and set the jumping flag
    private void jumpingCurrent(InputAction.CallbackContext _)
    {
        if (controller.isGrounded && stance == Stance.Standing)
            jumping = true;
    }
    // crouchingCurrent method to handle the transition between standing and crouching stances
    private void crouchingCurrent(InputAction.CallbackContext _)
    {
        if (stance == Stance.Standing)
        {
            stance = Stance.Crouching;
            controller.height = crouchHeight;
            controller.center = centerCrouch;
            speedCurrent = speedCrouch;
            ApplyStance(crouchHeight, centerCrouch, speedCrouch);
        }
        else if (stance == Stance.Crouching && CanStand())
        {
            stance = Stance.Standing;
            controller.height = standingHeight;
            controller.center = centerNormal;
            speedCurrent = speedWalk;
            ApplyStance(standingHeight, centerNormal, speedWalk);
        }
    }
    // crawlingCurrent method to handle the transition between standing and crawling stances
    private void crawlingCurrent(InputAction.CallbackContext _)
    {
        if (stance == Stance.Standing)
        {
            stance = Stance.Crawling;
            controller.height = crawlHeight;
            controller.center = centerCrawl;
            speedCurrent = speedCrawl;
            ApplyStance(crawlHeight, centerCrawl, speedCrawl);
        }
        else if (stance == Stance.Crawling && CanStand())
        {
            stance = Stance.Standing;
            controller.height = standingHeight;
            controller.center = centerNormal;
            speedCurrent = speedWalk;
            ApplyStance(standingHeight, centerNormal, speedWalk);
        }
    }
    // UpdateCameraHeight method to smoothly adjust the camera's height based on the character's stance
    private void UpdateCameraHeight()
    {
        /*
        float top = controller.center.y + controller.height / 2f;
        float targetY = top + cameraTopOffset;

        Vector3 pos = cameraHeight.localPosition;
        pos.y = Mathf.Lerp(pos.y, targetY, 7.0f * Time.deltaTime);
        cameraHeight.localPosition = pos;
        */
        float top = controller.center.y + controller.height / 2f;
        float targetY = top + cameraTopOffset;

        // 1. Smooth the stance height (same as before, but on the un-bobbed position)
        cameraBasePos.y = Mathf.Lerp(cameraBasePos.y, targetY, 7.0f * Time.deltaTime);

        // 2. Work out the bob from how fast the player is actually moving
        Vector3 targetBob = Vector3.zero;
        Vector3 flatVelocity = new Vector3(controller.velocity.x, 0f, controller.velocity.z);
        float speed = flatVelocity.magnitude;

        if (bobEnabled && controller.isGrounded && stance != Stance.Crouching && speed > 0.1f)
        {
            bobTimer += speed * bobFrequency * Time.deltaTime;
            targetBob.y = Mathf.Sin(bobTimer * 2f) * bobAmountY; // one bounce per step
            targetBob.x = Mathf.Cos(bobTimer) * bobAmountX;      // one sway per two steps
        }

        // Fades the bob in when you start moving and back to zero when you stop or jump
        bobOffset = Vector3.Lerp(bobOffset, targetBob, bobSmoothing * Time.deltaTime);

        // 3. Combine
        cameraHeight.localPosition = cameraBasePos + bobOffset;

    }
    // ApplyStance method to adjust the character's height, center, and speed based on the current stance
    private void ApplyStance(float height, Vector3 center, float speed)
    {
        controller.height = height;
        controller.center = center;
        speedCurrent = speed;

        if (visualModel != null)
        {
            
            float scaleY = height / standingHeight;
            visualModel.localScale = new Vector3(visualModel.localScale.x, scaleY, visualModel.localScale.z);
            visualModel.localPosition = new Vector3(visualModel.localPosition.x, center.y, visualModel.localPosition.z);
        }
    }
    // CanStand method to check if there's enough space above the character to stand up from crouching or crawling
    private bool CanStand()
    {
        Vector3 capsuleCenter = transform.TransformPoint(centerNormal);
        Vector3 capsuleTop = capsuleCenter + transform.up * (standingHeight / 2f - controller.radius);
        Vector3 capsuleBottom = capsuleCenter - transform.up * (standingHeight / 2f - controller.radius);

        int layerMask = standClear & ~(1 << gameObject.layer);

        bool isBlocked = Physics.CheckCapsule(capsuleBottom, capsuleTop, controller.radius,layerMask ,QueryTriggerInteraction.Ignore
        );

        return !isBlocked; // Return true if there's space to stand
    }
}
