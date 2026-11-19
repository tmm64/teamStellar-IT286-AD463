using UnityEngine;
using UnityEngine.InputSystem;

public class TurtleAnimationController : MonoBehaviour
{
    public Animator animator;
    public Camera playerCamera;

    [Min(0.1f)]
    public float reach = 3f;

    public LayerMask raycastLayers = ~0;

    [Header("Idle Behavior")]
    [Range(0f, 1f)]
    public float smokeChance = 0.2f;

    public float minSmokeCheckTime = 5f;
    public float maxSmokeCheckTime = 10f;

    private InputAction interact;
    private bool talkedTo = false;
    private float nextSmokeCheck;

    private void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        interact = InputSystem.actions.FindAction("Interact");
    }

    private void Update()
    {
        if (!talkedTo)
        {
            CheckInteraction();
            return;
        }

        CheckSmoke();
    }

    private void CheckInteraction()
    {
        if (playerCamera == null || interact == null)
            return;

        Ray ray = playerCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0)
        );

        if (Physics.Raycast(
            ray,
            out RaycastHit hit,
            reach,
            raycastLayers,
            QueryTriggerInteraction.Ignore))
        {
            // Is whatever we hit part of THIS turtle?
            if (hit.collider.transform.IsChildOf(transform) &&
                interact.WasPressedThisFrame())
            {
                Debug.Log("Turtle talked to!");

                talkedTo = true;

                animator.SetTrigger("PlayAnimation");

                SetNextSmokeCheck();
            }
        }
    }

    private void CheckSmoke()
    {
        if (Time.time < nextSmokeCheck)
            return;

        if (Random.value <= smokeChance)
        {
            Debug.Log("Turtle smoking!");
            animator.SetTrigger("Smoke");
        }

        SetNextSmokeCheck();
    }

    private void SetNextSmokeCheck()
    {
        nextSmokeCheck =
            Time.time + Random.Range(minSmokeCheckTime, maxSmokeCheckTime);
    }
}