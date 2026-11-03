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
}
