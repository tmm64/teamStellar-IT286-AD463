using UnityEngine;
using System.Collections;

public class teleportPlayer : MonoBehaviour
{
    [SerializeField] private float teleportDelay = 1f; // Delay before teleport (in seconds)

    private void OnTriggerEnter(Collider other)
    {
        // Check the tag of the object the player overlapped with
        CharacterController controller = other.GetComponentInParent<CharacterController>();
        if (controller != null && controller.CompareTag("Player"))
        {
            Vector3 newPosition = new Vector3(-65, 12, -11);
            StartCoroutine(TeleportWithDelay(controller, newPosition));
        }
    }

    private IEnumerator TeleportWithDelay(CharacterController controller, Vector3 newPosition)
    {
        // Try to find Animator on the controller, then search children
        Animator animator = controller.GetComponent<Animator>();
        if (animator == null)
        {
            animator = controller.GetComponentInChildren<Animator>();
        }
        if (animator == null)
        {
            animator = controller.GetComponentInParent<Animator>();
        }

        Debug.Log("Animator found: " + (animator != null ? "Yes" : "No"));

        // Play crossfadeStart animation

        // Wait for delay
        yield return new WaitForSeconds(teleportDelay);

        // Teleport
        controller.enabled = false;
        controller.transform.position = newPosition;
        controller.enabled = true;

        Debug.Log("Player teleported to: " + newPosition);

        
       
    }

}
