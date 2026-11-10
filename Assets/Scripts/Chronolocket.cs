using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using System.Collections;
    /**
    * Script for the Chronolocket, the main mechanic of this game where you can switch into the past and present.
    *@author Tanib Momen 
    */
public class Chronolocket : MonoBehaviour
{
    /*
     This is mainly for myself, but the idea is that flag checks must persist between scenes and must do so at the press of
    a button.
     */
    private InputAction inputChronolocket;
    private bool canUseLocket;
    public Inventory inventoryRef; //This gets populated at runtime !!!

    // public Animator animatorTransition; var for the animation transition
    // public float timeTransition = 2f; for the animation transition time 
    void Start()
    {
        inputChronolocket = InputSystem.actions.FindAction("Chronolocket");
        canUseLocket = false;
        inventoryRef = FindAnyObjectByType<Inventory>();
    }

    void Update()
    {
        if (inputChronolocket.WasPressedThisFrame() && canUseLocket && !inventoryRef.menuOpened)
        {
            StartCoroutine(LoadAsyncScene());
            Debug.Log("Scene switch start");
        }
    }
    /**
    * Coroutine for asynchronous scene loading. The finished game will probably have a lot of objects, so loading it all at once would cause performance issues.
    * This coroutine alleviates that by loading it by the frame.
    * TODO: Have it always load after 4 seconds no matter what.
    */
    IEnumerator LoadAsyncScene()
    {
        AsyncOperation asyncLoad;
        if (SceneManager.GetActiveScene().buildIndex == 5)
        {
            asyncLoad = SceneManager.LoadSceneAsync(4);
            Debug.Log("loading scene 4...");
        }
        else
        {
            asyncLoad = SceneManager.LoadSceneAsync(5);
            Debug.Log("loading scene 5...");

        }

        while (!asyncLoad.isDone)
        {
            yield return null;
        }
    }
    /*
    IEnumerator LoadLevelAnimator()
    {
        animatorTransition.SetTrigger("Start");
        yield return new WaitForSeconds(timeTransition);
     this is for an animation transition, when we get to there

    }
    */
    /**
    * Checks if the player is in an area where they are allowed to use the Chronolocket.
    * @param Collider with "LocketActive" tag.
    */
    private void OnTriggerStay(Collider other)
    {
        if (other.gameObject.CompareTag("LocketActive"))
        {
            canUseLocket = true;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.gameObject.CompareTag("LocketActive"))
        {
            canUseLocket = false;
        }
    }
}

    