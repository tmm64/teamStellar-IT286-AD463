using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/**
 * Handles scene transitions with an animator and timeout.
 * @author Steven Flores Camacho
 */
public class loadingStart : MonoBehaviour
{
    public Animator animatorTransition; 
    public float timeTransition = 2f; 

    /**
     * Starts a scene transition with animation.
     * @param levelIndex The build index of the scene to load.
     */
    public IEnumerator LoadingSequence(int levelIndex)
    {
        Debug.Log($"LoadingSequence started. Level Index: {levelIndex}");
        if (animatorTransition != null)
        {
            Debug.Log("Playing Start animation");
            animatorTransition.SetTrigger("Start");
        }
        else
        {
            Debug.LogError("Animator Transition is NOT assigned!");
        }
        yield return new WaitForSeconds(timeTransition);
        Debug.Log($"Loading scene at index: {levelIndex}");
        SceneManager.LoadScene(levelIndex);
    }

    /**
     * [Claude Code] Added: the same transition, but loads a scene by its name (used by Continue, which loads whichever
     * scene the game was saved in).
     * @param sceneName The scene's name, e.g. "testingColliders". It must be in File > Build Profiles' scene list.
     */
    public IEnumerator LoadingSequence(string sceneName)
    {
        if (animatorTransition != null) animatorTransition.SetTrigger("Start");
        yield return new WaitForSecondsRealtime(timeTransition);
        SceneManager.LoadScene(sceneName);
    }
}
