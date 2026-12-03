using UnityEngine;
using UnityEngine.InputSystem;

public class pauseMenu : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    private InputAction pauseKey;

    void Start()
    {
        pauseKey = InputSystem.actions.FindAction("Pause");
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
