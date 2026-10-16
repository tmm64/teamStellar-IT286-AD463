using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.InputSystem;
[RequireComponent(typeof(CharacterController))]

public class player_Movement : MonoBehaviour
{
    private enum Stance { Standing, Crouching, Crawling };
    [SerializeField] private float speedWalk = 5.5f;
    [SerializeField] private float speedSprint = 9.25f;
    [SerializeField] private float speedCrouch = 2.8f;
    [SerializeField] private float speedCrawl = 1.5f;
    [SerializeField] private float speedCurrent = 0.0f;

    [SerializeField] private float jumpForce = 8.0f;
    [SerializeField] private float Gravity = -15f;

    [SerializeField] private float crouchHeight = 1.2f;
    [SerializeField] private float crawlHeight = 0.54f;
    [SerializeField] private float standingHeight = 2.2f;

    [SerializeField] private Transform cameraHeight;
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

        speedCurrent = speedWalk;
    }

    // Update is called once per frame
    void Update()
    {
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

    private void jumpingCurrent(InputAction.CallbackContext _)
    {
        jumping = true;
    }
    private void crouchingCurrent(InputAction.CallbackContext _)
    {
        if (stance == Stance.Standing)
        {
            stance = Stance.Crouching;
            controller.height = crouchHeight;
            controller.center = centerCrouch;
            speedCurrent = speedCrouch;
        }
        else if (stance == Stance.Crouching)
        {
            stance = Stance.Standing;
            controller.height = standingHeight;
            controller.center = centerNormal;
            speedCurrent = speedWalk;
        }
    }

    private void crawlingCurrent(InputAction.CallbackContext _)
    {
        if (stance == Stance.Standing)
        {
            stance = Stance.Crawling;
            controller.height = crawlHeight;
            controller.center = centerCrawl;
            speedCurrent = speedCrawl;
        }
        else if (stance == Stance.Crawling)
        {
            stance = Stance.Standing;
            controller.height = standingHeight;
            controller.center = centerNormal;
            speedCurrent = speedWalk;
        }
    }
    private void UpdateCameraHeight()
    {
        float top = controller.center.y + controller.height / 2f;
        float targetY = top + cameraTopOffset;

        Vector3 pos = cameraHeight.localPosition;
        pos.y = Mathf.Lerp(pos.y, targetY, 1.0f * Time.deltaTime);
        cameraHeight.localPosition = pos;
    }

}
