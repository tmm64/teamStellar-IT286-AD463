/*
 * ====================================================================================================
 * controllerMenu.cs  (on the main menu's controllerMenu object)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Originally written by Steven Flores Camacho for the team. Edited by Peter using Claude Code (Anthropic's AI coding
 *    assistant) for New Game / Continue. Sections added or changed with Claude Code are marked "[Claude Code]".
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  The main menu buttons: Start (new game), Continue (load the save), Settings, About, Quit, with a click sound.
 *
 * FEATURES
 *  - Start begins a NEW playthrough (SaveSystem.NewGame), so progress from a game that was exited doesn't carry over.  [Claude Code]
 *  - Continue only shows when there's a save on the computer, and loads it through the loading screen.  [Claude Code]
 *  - Coming back from the pause menu's Exit Game: time runs again and the mouse cursor is free.  [Claude Code]
 *  - Keyboard / controller use (Up/Down + Interact, with a glow) comes from the MenuNavigator on the Canvas, not from
 *    this script. Set up with Tools > Main Menu > Set Up Keyboard And Controller Menu.  [Claude Code]
 * ====================================================================================================
 */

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
    // [Claude Code] Added: the Continue button (above Start). Only shown when there's a saved game.
    [Header("Continue")]
    public GameObject continueButton;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        // [Claude Code] Added: coming back from the pause menu (Exit Game): time runs again and the cursor is free.
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (continueButton != null) continueButton.SetActive(SaveSystem.ReadSave() != null);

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
        SaveSystem.NewGame(); // [Claude Code] a fresh playthrough (the save file itself is kept for Continue)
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
    // [Claude Code] Added: loads the saved game when the Continue button is clicked.
    public void ContinueGame()
    {
        PlayClickSound();
        string scene = SaveSystem.PrepareContinue(); // puts the saved progress back; returns the scene it was saved in
        if (scene == null)
        {
            Debug.LogWarning("Continue: no save to load.");
            if (continueButton != null) continueButton.SetActive(false);
            return;
        }
        if (loadingScreen != null) StartCoroutine(loadingScreen.LoadingSequence(scene));
        else SceneManager.LoadScene(scene);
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

