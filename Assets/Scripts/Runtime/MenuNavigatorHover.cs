/*
 * ====================================================================================================
 * MenuNavigatorHover.cs  (added to menu buttons automatically by MenuNavigator: never add it by hand)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Tells the MenuNavigator when the mouse points at a button, so the keyboard/controller highlight follows the mouse.
 *  Unity calls OnPointerEnter itself (through the scene's EventSystem) when the pointer moves onto the button.
 * ====================================================================================================
 */

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class MenuNavigatorHover : MonoBehaviour, IPointerEnterHandler
{
    public void OnPointerEnter(PointerEventData eventData)
    {
        Button button = GetComponent<Button>();
        // Each navigator checks whether the button is one of its own (and whether it's the menu on top).
        foreach (MenuNavigator navigator in FindObjectsByType<MenuNavigator>(FindObjectsSortMode.None))
            navigator.OnPointerEntered(button);
    }
}
