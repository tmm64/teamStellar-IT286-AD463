/*
 * ====================================================================================================
 * MenuNavigator.cs  (on a menu: the main menu, the pause menu's button column, a yes/no box...)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Lets a column of buttons be used WITHOUT a mouse (keyboard or controller), while the mouse keeps working as before:
 *   - The highlight starts on the first button in the list (e.g. Start / Continue).
 *   - Up / Down moves the highlight one button. Up on the top button and Down on the bottom button do nothing.
 *   - Interact (F / gamepad Y) presses the highlighted button, exactly like clicking it.
 *   - Back (Esc / gamepad B) runs On Back, if anything is set there (e.g. close a panel).
 *   - The highlighted button glows (a soft gold glow behind it) and is shown as "selected" by the button itself.
 *   - Pointing at a button with the mouse moves the highlight there too, so the mouse and keys never disagree.
 *
 * MORE THAN ONE MENU ON SCREEN (e.g. the About panel opening over the main menu)
 *  Only the menu that was switched on most recently takes key/controller input. When it's switched off (the panel
 *  closes), the one underneath takes over again, with its highlight where it was. So a panel just needs its own
 *  MenuNavigator with its own buttons.
 *
 * HOW THE CONTROLS WORK (where the input is read)
 *  1. OnEnable(): the actions are found through PlayerControls (the project's Input Actions), so keyboard and controller
 *     both work and any rebinding carries over: Move (W/S, arrows, left stick), Interact (F, Y), Back (Esc, B).
 *  2. Update(), only on the top menu: Move.y goes through a DirectionSteps helper (one step per push; holding repeats
 *     after a short wait), Interact.WasPressedThisFrame() presses the button, Back.WasPressedThisFrame() runs On Back.
 *  3. The menu reacts to input on the frame AFTER it opens, so the press that opened it doesn't also press a button.
 *  4. Uses unscaled time, so it works while the game is paused (Time.timeScale = 0).
 *
 * HOW TO ADD ONTO IT
 *  - Add a button: add it to Buttons in the Inspector, in top-to-bottom order. Hidden or non-interactable buttons are
 *    skipped (e.g. Continue when there's no save).
 *  - The glow: Glow Sprite and Glow Color. Leave Glow Sprite empty for no glow.
 * ====================================================================================================
 */

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/**
 * Keyboard / controller navigation for a column of buttons (Up/Down to move, Interact to press), with a glow highlight.
 */
public class MenuNavigator : MonoBehaviour
{
    [Tooltip("The menu's buttons, top to bottom. The highlight starts on the first one that's showing.")]
    public List<Button> buttons = new List<Button>();
    [Tooltip("Optional: runs when Back (Esc / gamepad B) is pressed while this menu is on top, e.g. close the panel.")]
    public UnityEvent onBack = new UnityEvent();
    [Tooltip("When the menu opens, start on the Start Button below (on) or on the one highlighted last time (off).")]
    public bool startOnFirstButton = true;
    [Tooltip("Which button the highlight starts on, counting from 0 (0 = the first one). E.g. 1 on a Yes/No box starts on No.")]
    [Min(0)] public int startButton = 0;

    [Header("Highlight")]
    [Tooltip("Soft glow drawn behind the highlighted button. Leave empty for no glow.")]
    public Sprite glowSprite;
    public Color glowColor = new Color(1f, 0.84f, 0.5f, 0.9f);
    [Tooltip("How far the glow reaches past the button's edges (in UI units), left/right and top/bottom.")]
    public Vector2 glowPadding = new Vector2(40f, 40f);
    [Tooltip("The glow gently pulses brighter and dimmer. 0 = steady.")]
    [Range(0f, 1f)] public float glowPulse = 0.25f;
    [Tooltip("The highlighted button is drawn this much bigger.")]
    [Range(1f, 1.2f)] public float highlightScale = 1.05f;

    // The menus that are switched on, in the order they were switched on. The last one gets the input.
    private static readonly List<MenuNavigator> open = new List<MenuNavigator>();
    public bool IsTopMenu => open.Count > 0 && open[open.Count - 1] == this;

    private InputAction move, interact, back;
    private readonly PlayerControls.DirectionSteps upDown = new PlayerControls.DirectionSteps(0.4f, 0.15f);
    private int index;
    private int openedOnFrame;
    private readonly Dictionary<Button, Image> glows = new Dictionary<Button, Image>();
    private readonly Dictionary<Button, Vector3> baseScales = new Dictionary<Button, Vector3>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { open.Clear(); }

    private void OnEnable()
    {
        // INPUT SETUP: the player's actions (keyboard + controller bindings come with them).
        move = PlayerControls.Find(PlayerControls.MoveName);
        interact = PlayerControls.Find(PlayerControls.InteractName);
        back = PlayerControls.Find(PlayerControls.BackName);

        open.Remove(this);
        open.Add(this);
        openedOnFrame = Time.frameCount;
        upDown.Reset(); // a direction already held when the menu opens is ignored until it's let go

        foreach (Button button in buttons)
            if (button != null && button.GetComponent<MenuNavigatorHover>() == null)
                button.gameObject.AddComponent<MenuNavigatorHover>();
        foreach (Button button in buttons) if (button != null) PrepareButton(button);

        if (startOnFirstButton || !IsUsable(index)) index = IsUsable(startButton) ? startButton : FirstUsable();
        Highlight(index);
    }

    private void OnDisable()
    {
        open.Remove(this);
        foreach (Button button in buttons) ShowHighlight(button, false);
        // Give the highlight back to the menu underneath, if there is one. It ignores input for the rest of this frame, so
        // the press that closed this menu (e.g. Interact on "Yes") can't also press a button underneath.
        MenuNavigator below = open.Count > 0 ? open[open.Count - 1] : null;
        if (below != null)
        {
            below.openedOnFrame = Time.frameCount;
            below.Highlight(below.index);
        }
    }

    private void Update()
    {
        if (!IsTopMenu) return;
        if (Time.frameCount == openedOnFrame) return; // ignore the press that opened this menu

        // Keep the highlight on a button that's showing (e.g. if the highlighted one was just hidden).
        if (!IsUsable(index)) Highlight(FirstUsable());

        // UP / DOWN: Move.y is +1 for up, -1 for down. Up goes to the button above (a lower number in the list).
        int step = upDown.Step(move != null ? move.ReadValue<Vector2>().y : 0f);
        if (step != 0) MoveHighlight(-step);

        // INTERACT (F / Y): press the highlighted button, the same as clicking it.
        if (interact != null && interact.WasPressedThisFrame() && IsUsable(index))
        {
            buttons[index].onClick.Invoke();
            return;
        }

        // BACK (Esc / B): runs whatever is set in On Back (nothing, if it's empty).
        if (back != null && back.WasPressedThisFrame()) onBack.Invoke();

        if (glowPulse > 0f && IsUsable(index) && glows.TryGetValue(buttons[index], out Image glow) && glow != null)
        {
            float pulse = 1f - glowPulse * 0.5f * (1f + Mathf.Sin(Time.unscaledTime * 3f));
            glow.color = new Color(glowColor.r, glowColor.g, glowColor.b, glowColor.a * pulse);
        }
    }

    // Moves the highlight by one button (-1 up, +1 down), skipping hidden ones. Stops at the top and bottom (no wrap).
    private void MoveHighlight(int direction)
    {
        for (int i = index + direction; i >= 0 && i < buttons.Count; i += direction)
            if (IsUsable(i)) { Highlight(i); return; }
    }

    // Called by the hover helper when the mouse points at one of the buttons.
    public void OnPointerEntered(Button button)
    {
        int i = buttons.IndexOf(button);
        if (i >= 0 && IsUsable(i) && IsTopMenu) Highlight(i);
    }

    public void Highlight(int newIndex)
    {
        if (newIndex < 0 || newIndex >= buttons.Count) return;
        index = newIndex;
        for (int i = 0; i < buttons.Count; i++) ShowHighlight(buttons[i], i == index && isActiveAndEnabled);
        // The EventSystem's "selected" object shows the button's own Selected look (tint or sprite).
        if (EventSystem.current != null && IsUsable(index)) EventSystem.current.SetSelectedGameObject(buttons[index].gameObject);
    }

    public void HighlightFirst() => Highlight(FirstUsable());

    private bool IsUsable(int i) =>
        i >= 0 && i < buttons.Count && buttons[i] != null && buttons[i].gameObject.activeInHierarchy && buttons[i].interactable;

    private int FirstUsable()
    {
        for (int i = 0; i < buttons.Count; i++) if (IsUsable(i)) return i;
        return 0;
    }

    // Turns off Unity's own arrow-key navigation on the button (this script does it, so it would move twice), and makes
    // the glow image (a sibling drawn just BEHIND the button, so it shows around its edges).
    private void PrepareButton(Button button)
    {
        Navigation none = button.navigation;
        none.mode = Navigation.Mode.None;
        button.navigation = none;
        if (!baseScales.ContainsKey(button)) baseScales[button] = button.transform.localScale;

        if (glowSprite == null || glows.ContainsKey(button)) return;
        RectTransform buttonRect = (RectTransform)button.transform;
        GameObject glowObject = new GameObject(button.name + " Glow", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        glowObject.GetComponent<LayoutElement>().ignoreLayout = true; // don't let a layout group move it around
        RectTransform glowRect = (RectTransform)glowObject.transform;
        glowRect.SetParent(buttonRect.parent, false);
        glowRect.SetSiblingIndex(buttonRect.GetSiblingIndex()); // just before the button = drawn behind it
        Image glow = glowObject.GetComponent<Image>();
        glow.sprite = glowSprite;
        glow.color = glowColor;
        glow.raycastTarget = false; // never blocks mouse clicks
        glow.enabled = false;
        glows[button] = glow;
    }

    private void ShowHighlight(Button button, bool on)
    {
        if (button == null) return;
        Vector3 baseScale = baseScales.TryGetValue(button, out Vector3 saved) ? saved : Vector3.one;
        button.transform.localScale = on ? baseScale * highlightScale : baseScale;
        if (!glows.TryGetValue(button, out Image glow) || glow == null) return;
        glow.enabled = on;
        if (!on) return;
        // Line the glow up with the button (it may have moved, e.g. inside a layout group).
        RectTransform buttonRect = (RectTransform)button.transform;
        RectTransform glowRect = glow.rectTransform;
        glowRect.anchorMin = glowRect.anchorMax = new Vector2(0.5f, 0.5f);
        glowRect.pivot = new Vector2(0.5f, 0.5f);
        glowRect.position = buttonRect.TransformPoint(buttonRect.rect.center);
        // The glow is the button's size (at its highlighted scale) plus the padding on every side.
        Vector2 size = Vector2.Scale(buttonRect.rect.size, button.transform.localScale);
        glowRect.sizeDelta = size + glowPadding * 2f;
        glow.color = glowColor;
    }
}
