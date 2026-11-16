using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.EventSystems.StandaloneInputModule;

public class doorOpening : MonoBehaviour
{
    public float openAngle = 90f; // The angle to open the door
    public float openSpeed = 2f; // The speed at which the door opens
    private bool isOpen = false; // Whether the door is currently open
    private Quaternion closedRotation;
    private Quaternion openRotation;


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        closedRotation = transform.rotation;
        openRotation = Quaternion.Euler(transform.eulerAngles + new Vector3(0, 90, 0));
    }

    // Update is called once per frame
    void Update()
    {
       Quaternion target = isOpen ? openRotation : closedRotation;
        transform.rotation = Quaternion.Slerp(transform.rotation, target, Time.deltaTime * openSpeed);

    }
    public void Open() => isOpen = true;
    public void Close() => isOpen = false;
    public void Toggle() => isOpen = !isOpen;
}
