using UnityEngine;

public class Uichronoupdater : MonoBehaviour
{
    [SerializeField] private GameObject toPress;
    [SerializeField] private Uichronolocket uiChronolocket;
    private void OnTriggerStay(Collider other)
    {
        if (IsPlayer(other))
        {
            uiChronolocket.chronoActive(true);
            toPress.SetActive(true);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (IsPlayer(other))
        {
            uiChronolocket.chronoActive(false);
            toPress.SetActive(false);
        }
    }
    private bool IsPlayer(Collider other)
    {

        CharacterController controller = other.GetComponentInParent<CharacterController>();
        return controller != null && controller.CompareTag("Player");
    }
}
