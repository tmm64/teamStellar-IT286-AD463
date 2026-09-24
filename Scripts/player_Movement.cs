using UnityEngine;
using UnityEngine.InputSystem;
[RequireComponent(typeof(CharacterController))]

public class mouse_Control : MonoBehaviour
{
    [SerializeField] private float speedWalk = 5.5f;
    [SerializeField] private float speedRun = 9.25f;
    [SerializeField] private float speedCrouch = 2.8f;
    [SerializeField] private float jumpForce = 8.0f;
    [SerializeField] private float Gravity = -15f;
    [SerializeField] private float speedCurrent = 0.0f;
    //[SerializeField] private float crouchHeight = 1.0f;
    //[SerializeField] private float standingHeight = 2.0f;
    //[SerializeField] private float currentHeight; // How tall the player is when standing
    
    private CharacterController controller;
    private InputAction inputMove, inputJump, inputRun, inputCrouch;
    private bool jumping = false;
    private Vector3 moveDirection, centerNormal, centerCrouch;


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {

        controller = GetComponent<CharacterController>();

        

        //input actions
        inputMove = InputSystem.actions.FindAction("Move");
        inputRun = InputSystem.actions.FindAction("Run");
        inputCrouch = InputSystem.actions.FindAction("Crouch");

        inputJump = InputSystem.actions.FindAction("Jump");
        inputJump.started += jumpingCurrent; 

        speedCurrent = speedWalk;
        //currentHeight = standingHeight;
        //centerNormal = controller.center;
        //centerCrouch = new Vector3(controller.center.x, controller.center.y - (standingHeight - crouchHeight) / 2, controller.center.z);
    }

    // Update is called once per frame
    void Update()
    {
        Vector2 moveVector = inputMove.ReadValue<Vector2>();

        if(!controller.isGrounded)
        {
            jumping = false;
        }

       //speedCurrent = inputRun.IsPressed() ? speedRun : speedWalk;
       //speedCurrent = inputCrouch.IsPressed() ? speedCrouch : speedWalk;
       //currentHeight = inputCrouch.IsPressed() ? crouchHeight : standingHeight;
       //controller.center = inputCrouch.IsPressed() ? centerCrouch : centerNormal;
        HandleMovement(moveVector);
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

        if(!controller.isGrounded)
            moveDirection.y += Gravity * Time.deltaTime;

        controller.Move(moveDirection * Time.deltaTime);
    }

    private void jumpingCurrent(InputAction.CallbackContext _)
    {
        jumping = true;
    }
}
