using UnityEngine;
using UnityEngine.SceneManagement;
/**
 * Controls the main menu of the game, including navigation to settings, about, and starting the game.
 * @author Steven Flores Camacho
 */

public class controllerMenu : MonoBehaviour
{
    [Header("Panels")]
    public GameObject panelSettings;
    public GameObject panelAbout;
    [Header("Loading")]
    public loadingStart loadingScreen;
    [Header("Audio")]
    public AudioSource clickSound;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if (panelSettings != null)
            panelSettings.SetActive(false);
        if (panelAbout != null)
            panelAbout.SetActive(false);
    }

    // loads up test scene when the play button is clicked
    public void PlayGame()
    {
        PlayClickSound();
        Debug.Log("PlayGame called");
        if (loadingScreen != null)
        {
            Debug.Log($"Loading screen found. Starting transition to scene index: {SceneManager.GetActiveScene().buildIndex + 1}");
            StartCoroutine(loadingScreen.LoadingSequence(SceneManager.GetActiveScene().buildIndex + 1));
        }
        else
        {
            Debug.LogError("Loading Screen is NOT assigned in the Inspector!");
        }
    }
    // opens the settings panel when the settings button is clicked
    public void OpenSettings()
    {
        PlayClickSound();
        if (panelSettings != null)
            panelSettings.SetActive(true);
    }
    // closes the settings panel when the close button is clicked
    public void CloseSettings()
    {
        PlayClickSound();
        if (panelSettings != null)
            panelSettings.SetActive(false);
    }
    // opens the about panel when the about button is clicked
    public void OpenAbout()
    {
        PlayClickSound();
        if (panelAbout != null)
            panelAbout.SetActive(true);
    }
    // closes the about panel when the close button is clicked
    public void CloseAbout()
    {
        PlayClickSound();
        if (panelAbout != null)
            panelAbout.SetActive(false);
    }
    // quits the game when the quit button is clicked
    public void QuitGame()
    {
        PlayClickSound();

        // Works only in build, not in editor
        Application.Quit();
    }
    // plays the click sound when a button is clicked
    private void PlayClickSound()
    {
        if (clickSound != null)
            clickSound.Play();
    }
}

