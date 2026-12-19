/*
 * ====================================================================================================
 * EndingScreen.cs  (on the player HUD; shows its SuccessPanel when the game is beaten)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  When the Finish Flag is set (default "Uncovered-what-happened", set by Salvatore's last talk in either ending), it
 *  waits for that dialogue to close, then fades in the ending screen: a large dialogue-style box congratulating the
 *  player. The text depends on the ending:
 *   - GOOD ending: the Good Ending Flag ("changed-rosie-fate") is set, Rosie's fate was changed in the past.
 *   - BAD ending: it isn't, Rosie was found dead in the present.
 *  While it is showing, the game is stopped (like the pause menu) and the cursor is free. Interact (F / gamepad Y) or
 *  clicking Main Menu goes back to the main menu. It also shows if anything else switches the SuccessPanel on (e.g. the
 *  Past scene's LevelCompletionController on "game-complete").
 *
 * HOW TO CHANGE IT
 *  - The words: edit the Good / Bad Title, Subtitle and Body fields on this component (on the player HUD prefab).
 *  - The look: Tools > Ending Screen > Build Ending Screen In Player HUD lays the screen out again; after that, move and
 *    restyle the objects under SuccessPanel like any UI.
 * ====================================================================================================
 */

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class EndingScreen : MonoBehaviour
{
    [Header("When it shows")]
    [Tooltip("The ending screen shows once this flag is set (and the dialogue that set it has closed).")]
    public string finishFlag = "Uncovered-what-happened";
    [Tooltip("Set = the GOOD ending (Rosie's fate was changed). Not set = the BAD ending.")]
    public string goodEndingFlag = "changed-rosie-fate";
    [Tooltip("Seconds to wait after the last dialogue closes before the screen fades in.")]
    [Min(0f)] public float delayAfterDialogue = 1f;
    [Min(0.01f)] public float fadeSeconds = 1.5f;
    [Tooltip("Seconds before Interact can close the screen, so a held button doesn't skip it.")]
    [Min(0f)] public float inputDelay = 2f;

    [Header("Screen (filled in by Tools > Ending Screen > Build Ending Screen In Player HUD)")]
    public GameObject panel;
    public CanvasGroup fade;
    public TMP_Text titleText;
    public TMP_Text subtitleText;
    public TMP_Text bodyText;
    public TMP_Text footerText;
    public Button mainMenuButton;

    [Header("Good ending (Rosie saved)")]
    public string goodTitle = "Case Closed!";
    public string goodSubtitle = "The Good Ending: A Fate Rewritten";
    [TextArea(4, 12)]
    public string goodBody =
        "Congratulations, Detective McGruff! You've beaten the game!\n\n" +
        "By reaching into the past, you uncovered Harry and Evelyn's plot and changed Rosie's fate. " +
        "Salvatore and Rosie finally have their happy ending, all thanks to you.\n\n" +
        "Thank you for playing!";

    [Header("Bad ending (Rosie found in the present)")]
    public string badTitle = "Case Closed...";
    public string badSubtitle = "The Bad Ending: Too Late for Rosie";
    [TextArea(4, 12)]
    public string badBody =
        "Congratulations, Detective McGruff! You've beaten the game.\n\n" +
        "You uncovered the truth: Harry and Evelyn plotted against Rosie, and hid her in the Speakeasy. " +
        "Justice was served, but it came too late to save her.\n\n" +
        "Some fates can still be rewritten... Return to the past and see if you can change what happened to Rosie.\n\n" +
        "Thank you for playing!";

    public bool IsShowing { get; private set; }

    private DialogueUI dialogue;
    private InputAction interact;
    private float readyAt = -1f, shownAt, closesAt;
    private readonly List<Behaviour> paused = new List<Behaviour>();

    private void Awake()
    {
        interact = PlayerControls.Find(PlayerControls.InteractName);
        if (mainMenuButton != null) mainMenuButton.onClick.AddListener(GoToMainMenu);
        if (panel != null && !IsShowing) panel.SetActive(false);
    }

    private void Update()
    {
        if (IsShowing) { UpdateShowing(); return; }
        if (panel == null) return;

        bool finished = panel.activeSelf || (!string.IsNullOrEmpty(finishFlag) && FlagTracker.Current.HasFlag(finishFlag));
        if (!finished) return;
        if (pauseMenu.IsPaused) return;

        // Wait for the last line of dialogue to close, then a moment more.
        if (dialogue == null) dialogue = FindAnyObjectByType<DialogueUI>();
        if (dialogue != null && (dialogue.IsOpen || dialogue.RecentlyClosed)) { readyAt = -1f; return; }
        if (readyAt < 0f) readyAt = Time.unscaledTime + delayAfterDialogue;
        if (Time.unscaledTime >= readyAt) Show();
    }

    public void Show()
    {
        if (IsShowing || panel == null) return;
        IsShowing = true;
        bool good = !string.IsNullOrEmpty(goodEndingFlag) && FlagTracker.Current.HasFlag(goodEndingFlag);
        if (titleText != null) titleText.text = good ? goodTitle : badTitle;
        if (subtitleText != null) subtitleText.text = good ? goodSubtitle : badSubtitle;
        if (bodyText != null) bodyText.text = good ? goodBody : badBody;
        if (footerText != null) footerText.text = PlayerControls.InteractLabel + " — Return to the Main Menu";

        // Stop the game behind it, the same way the pause menu does.
        Time.timeScale = 0f;
        paused.Clear();
        PauseAll<player_Movement>();
        PauseAll<mouse_Movement>();
        PauseAll<Chronolocket>();
        PauseAll<PlayerInteractor>();
        PauseAll<Inventory>();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        panel.SetActive(true);
        if (fade != null) { fade.alpha = 0f; fade.interactable = true; fade.blocksRaycasts = true; }
        shownAt = Time.unscaledTime;
        closesAt = shownAt + inputDelay;
    }

    private void UpdateShowing()
    {
        if (fade != null) fade.alpha = Mathf.Clamp01((Time.unscaledTime - shownAt) / fadeSeconds);
        if (Time.unscaledTime >= closesAt && interact != null && interact.WasPressedThisFrame()) GoToMainMenu();
    }

    public void GoToMainMenu()
    {
        if (!IsShowing || Time.unscaledTime < closesAt) return;
        IsShowing = false;
        SaveSystem.ExitToMainMenu(); // also sets the time scale back to normal
    }

    private void PauseAll<T>() where T : Behaviour
    {
        foreach (T behaviour in FindObjectsByType<T>(FindObjectsSortMode.None))
        {
            if (!behaviour.enabled) continue;
            behaviour.enabled = false;
            paused.Add(behaviour);
        }
    }

    private void OnDestroy()
    {
        if (IsShowing) Time.timeScale = 1f;
    }
}
