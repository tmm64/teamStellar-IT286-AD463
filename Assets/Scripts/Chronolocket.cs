using Unity.VectorGraphics;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using System.Collections;

public class Chronolocket : MonoBehaviour
{
    /*
     This is mainly for myself, but the idea is that flag checks must persist between scenes and must do so at the press of
    a button.
     */
    private InputAction inputChronolocket;
    void Start()
    {
        inputChronolocket = InputSystem.actions.FindAction("Chronolocket");
    }

    void Update()
    {
        if (inputChronolocket.WasPressedThisFrame())
        {
            StartCoroutine(LoadAsyncScene());
        }
    }

    IEnumerator LoadAsyncScene()
    {
        AsyncOperation asyncLoad;
        if (SceneManager.GetActiveScene().buildIndex == 1)
        {
            asyncLoad = SceneManager.LoadSceneAsync(2);
            Debug.Log("loading scene 2...");
        }
        else
        {
            asyncLoad = SceneManager.LoadSceneAsync(1);
            Debug.Log("loading scene 1...");

        }

        while (!asyncLoad.isDone)
        {
            yield return null;
        }
    }
}

    