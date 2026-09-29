using Unity.VectorGraphics;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

public class Chronolocket : MonoBehaviour
{
    /*
     This is mainly for myself, but the idea is that flag checks must persist between scenes and must do so at the press of
    a button.
     */

    void Start()
    {
        
    }

    void Update()
    {
        if (Keyboard.current.tabKey.wasPressedThisFrame)
        {
            if (SceneManager.GetActiveScene().name == "testSceneTANIB-1")
            {
                SceneManager.LoadScene("testSceneTanib-2");
            }
            else 
            {
                SceneManager.LoadScene("testSceneTANIB-1");
            }
        }
    }
}
