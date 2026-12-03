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
    private Inventory inventoryRef; //This gets populated at runtime !!!
    
    [SerializeField] private int sceneIndex1 = 4;
    [SerializeField] private int sceneIndex2 = 5;
    private Transform playerTransform;
    private int activatedPadID = -1;
    private Vector3 targetPosition = Vector3.zero;
    private bool isRepositioning = false;

    // public Animator animatorTransition; var for the animation transition
    // public float timeTransition = 2f; for the animation transition time 
    void OnEnable()
    {
        Debug.Log("===== Chronolocket OnEnable() called =====");
    }
    
    void OnDisable()
    {
        Debug.Log("===== Chronolocket OnDisable() called =====");
    }
    
    void Start()
    {
        inputChronolocket = InputSystem.actions.FindAction("Chronolocket");
        canUseLocket = false;
        inventoryRef = FindAnyObjectByType<Inventory>();
        playerTransform = gameObject.transform;
        
        Debug.Log("===== START() CALLED =====");
        Debug.Log("PlayerPrefs check - HasKey: " + PlayerPrefs.HasKey("ActivatedPadID"));
        
        // Check if we came from a scene transition
        if (PlayerPrefs.HasKey("ActivatedPadID"))
        {
            activatedPadID = PlayerPrefs.GetInt("ActivatedPadID");
            Debug.Log($"[SCENE LOAD] Retrieved Pad ID from PlayerPrefs: {activatedPadID}");
            PlayerPrefs.DeleteKey("ActivatedPadID");
            
            // Reposition in the next frames to ensure all other scripts have finished
            StartCoroutine(RepositionWithDelay());
        }
        else
        {
            Debug.Log("[SCENE LOAD] No saved Pad ID found in PlayerPrefs");
        }
    }
    
    IEnumerator RepositionWithDelay()
    {
        // Wait just 2 frames to reposition
        yield return null;
        yield return null;
        Debug.Log($"[REPOSITION COROUTINE] After 2 frames, repositioning...");
        
        // Find and set the target position
        if (FindAndSetTargetPosition())
        {
            // Keep repositioning the player every frame for 0.5 seconds
            isRepositioning = true;
            yield return new WaitForSeconds(0.5f);
            isRepositioning = false;
            Debug.Log("[REPOSITION] Stopped continuous repositioning");
        }
    }
    
    private bool FindAndSetTargetPosition()
    {
        if (activatedPadID == -1)
        {
            Debug.LogWarning("No activated pad ID found!");
            return false;
        }
        
        LocketPad[] allPads = FindObjectsByType<LocketPad>();
        foreach (LocketPad pad in allPads)
        {
            if (pad.GetPadID() == activatedPadID)
            {
                // Offset the Y position upward so player stands on the pad properly
                float yOffset = 1.0f;
                targetPosition = pad.transform.position + Vector3.up * yOffset;
                playerTransform.position = targetPosition;
                Debug.Log($"[REPOSITION] Pad Y: {pad.transform.position.y}, Target Y: {targetPosition.y}, Offset: {yOffset}");
                return true;
            }
        }
        Debug.LogWarning($"[REPOSITION] ChronolocketPad with ID {activatedPadID} not found in scene!");
        return false;
    }
    
    void LateUpdate()
    {
        // If we're repositioning, keep setting the position every frame until it sticks
        if (isRepositioning)
        {
            playerTransform.position = targetPosition;
        }
    }

    void Update()
    {
        if (inputChronolocket.WasPressedThisFrame() && canUseLocket && !inventoryRef.menuOpened)
        {
            Debug.Log($"[TELEPORT REQUEST] Current Pad ID: {activatedPadID}");
            if (activatedPadID == -1)
            {
                Debug.LogWarning("[TELEPORT REQUEST] Cannot teleport - not standing on a pad!");
                return;
            }
            
            // Store the pad ID before switching scenes
            PlayerPrefs.SetInt("ActivatedPadID", activatedPadID);
            PlayerPrefs.Save();
            Debug.Log($"[TELEPORT REQUEST] Saved Pad ID {activatedPadID} to PlayerPrefs");
            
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
        int nextSceneIndex;
        
        if (SceneManager.GetActiveScene().buildIndex == sceneIndex1)
        {
            nextSceneIndex = sceneIndex2;
            asyncLoad = SceneManager.LoadSceneAsync(sceneIndex2);
            Debug.Log($"loading scene {sceneIndex2}...");
        }
        else
        {
            nextSceneIndex = sceneIndex1;
            asyncLoad = SceneManager.LoadSceneAsync(sceneIndex1);
            Debug.Log($"loading scene {sceneIndex1}...");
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
    * Repositions the player to the chronolocketPad with matching ID in the newly loaded scene.
    */
    private void RepositionPlayerToPad()
    {
        Debug.Log($"[REPOSITION] Called with activatedPadID: {activatedPadID}");
        
        if (activatedPadID == -1)
        {
            Debug.LogWarning("No activated pad ID found!");
            return;
        }
        
        Debug.Log($"[REPOSITION] Searching for LocketPad with ID: {activatedPadID}");
        LocketPad[] allPads = FindObjectsByType<LocketPad>();
        Debug.Log($"[REPOSITION] Found {allPads.Length} LocketPad components in scene");
        
        foreach (LocketPad pad in allPads)
        {
            Debug.Log($"[REPOSITION] Checking pad ID: {pad.GetPadID()}");
            if (pad.GetPadID() == activatedPadID)
            {
                Vector3 newPosition = pad.transform.position;
                Debug.Log($"[REPOSITION] Match found! Moving player to {newPosition}");
                playerTransform.position = newPosition;
                Debug.Log($"[REPOSITION] Player position after move: {playerTransform.position}");
                return;
            }
        }
        Debug.LogWarning($"[REPOSITION] ChronolocketPad with ID {activatedPadID} not found in scene!");
    }
    /**
    * Checks if the player is in an area where they are allowed to use the Chronolocket.
    * Also captures which pad they're standing on.
    * @param Collider with "LocketActive" tag.
    */
    private void OnTriggerStay(Collider other)
    {
        if (other.gameObject.CompareTag("LocketActive"))
        {
            canUseLocket = true;
            
            // Try to get the LocketPad script from the collider or its parent
            LocketPad pad = other.GetComponent<LocketPad>();
            if (pad == null)
            {
                pad = other.GetComponentInParent<LocketPad>();
            }
            
            if (pad != null)
            {
                activatedPadID = pad.GetPadID();
                Debug.Log($"[ON PAD] Player on ChronolocketPad ID: {activatedPadID}");
            }
            else
            {
                Debug.LogWarning("[ON PAD] LocketActive collider found but no LocketPad script!");
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.gameObject.CompareTag("LocketActive"))
        {
            Debug.Log($"[LEFT PAD] Exiting pad, was on ID: {activatedPadID}");
            canUseLocket = false;
            activatedPadID = -1;
        }
    }
}

    