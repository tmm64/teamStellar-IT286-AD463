/*
 * ====================================================================================================
 * Chronolocket.cs  (on the player: switch between the Present and Past)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Originally written by Tanib Momen (with later changes by tmm64 and Steven Flores Camacho) for the team. Edited, updated and iterated on by Peter using
 *    GitHub Copilot in Visual Studio (Copilot's Claude agent). Sections added or changed with Copilot are marked "[Copilot]".
 *  - These explanatory comments were added afterwards with Claude Code; the code itself was not changed.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  The game's main mechanic. When the player stands in a Chronolocket area (a trigger tagged "LocketActive") and
 *  presses the Chronolocket button, the other timeline's scene is loaded. Story progress carries over through
 *  FlagTracker. The player arrives on the matching pad in the other scene (same LocketPad ID).
 *
 * FEATURES
 *  - Only works inside a LocketActive area, and not while the inventory is open.
 *  - Loads the other scene asynchronously; the two scene build indexes are set in the Inspector (Scene Index 1 and 2).  [Copilot]
 *  - Pads: remembers which LocketPad the player is standing on, saves its ID across the scene load (PlayerPrefs), and
 *    places the player on the pad with the same ID in the new scene.  [Copilot]
 *  - Holds the player on the pad for half a second after loading so other scripts can't move them away.  [Copilot]
 *
 * HOW TO ADD ONTO IT
 *  - To add a transition (fade/animation), use the commented-out LoadLevelAnimator() idea and start it before LoadAsyncScene().
 *  - If the scenes' order in Build Settings changes, update Scene Index 1 and 2 in the Inspector.
 *  - RepositionPlayerToPad() is an earlier version of the pad move and isn't called anymore; FindAndSetTargetPosition()
 *    replaced it. It can be removed once nobody needs it for reference.
 *  - The many Debug.Log lines were for testing the pad system and can be removed or shortened.
 * ====================================================================================================
 */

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
    
    // [Copilot] Added: the two scene build indexes to switch between, and the pad/reposition state.
    [SerializeField] private int sceneIndex1 = 4;
    [SerializeField] private int sceneIndex2 = 5;
    private Transform playerTransform;
    private int activatedPadID = -1;
    private Vector3 targetPosition = Vector3.zero;
    private bool isRepositioning = false;

    // public Animator animatorTransition; var for the animation transition
    // public float timeTransition = 2f; for the animation transition time 
    // [Copilot] Added: debug messages for testing when the Chronolocket turns on and off.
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
        // [Copilot] Added (below): after arriving from the other scene, read the saved pad ID and move the player onto that pad.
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
    
    // [Copilot] Added method: waits two frames (so the new scene's scripts have started), moves the player to the pad,
    // then keeps them there for 0.5 seconds.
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
    
    // [Copilot] Added method: finds the LocketPad with the saved ID and moves the player 1 unit above it.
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
    
    // [Copilot] Added: holds the player on the pad while repositioning (runs after other scripts move the player).
    void LateUpdate()
    {
        // If we're repositioning, keep setting the position every frame until it sticks
        if (isRepositioning)
        {
            playerTransform.position = targetPosition;
        }
    }

    // Chronolocket button: switch scenes when allowed.
    void Update()
    {
        if (inputChronolocket.WasPressedThisFrame() && canUseLocket && !inventoryRef.menuOpened)
        {
            // [Copilot] Added: only switch while standing on a pad, and save the pad ID so the next scene can find it.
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
        
        // [Copilot] Changed: uses the Inspector's scene indexes instead of fixed numbers.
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
    // [Copilot] Added method (no longer called; replaced by FindAndSetTargetPosition).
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
            
            // [Copilot] Added: remember which pad the player is standing on.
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
            // [Copilot] Added: forget the pad when the player leaves it.
            activatedPadID = -1;
        }
    }
}

    