/*
 * ====================================================================================================
 * doorOpening.cs  (simple rotating door, older system)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Originally written by Steven Flores Camacho for the team. Edited, updated and iterated on by Peter using
 *    GitHub Copilot in Visual Studio (Copilot's Claude agent). Sections added or changed with Copilot are marked "[Copilot]".
 *  - These explanatory comments were added afterwards with Claude Code; the code itself was not changed.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Rotates the object it's on (a door hinge) between its closed rotation and Open Angle degrees around Y. Open(),
 *  Close() and Toggle() are called from other scripts or UnityEvents (e.g. a StoryInteractable's On Completed).
 *  This is the older door system: new doors use SwingDoor.cs, and Tools > Doors > Convert Old doorOpening Door converts
 *  doors that still use this script.
 *
 * FEATURES
 *  - Smoothly turns toward open or closed every frame (Open Speed).
 *  - Open Angle sets how far it opens, relative to the door's starting rotation; negative opens the other way.  [Copilot]
 *  - Open(), Close() and Toggle() for UnityEvents.
 *
 * HOW TO ADD ONTO IT
 *  - Prefer SwingDoor for new doors (locking, double doors, collision that can't trap the player).
 *  - If you keep using this script, call Open/Close/Toggle from events rather than changing isOpen directly.
 * ====================================================================================================
 */

using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.EventSystems.StandaloneInputModule;

public class doorOpening : MonoBehaviour
{
    // Settings, and the closed/open rotations worked out in Start().
    public float openAngle = 90f; // The angle to open the door
    public float openSpeed = 2f; // The speed at which the door opens
    private bool isOpen = false; // Whether the door is currently open
    private Quaternion closedRotation;
    private Quaternion openRotation;


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    // Remembers the closed rotation and works out the open rotation.
    void Start()
    {
        closedRotation = transform.rotation;
        // [Copilot] Changed: uses Open Angle and turns relative to the closed rotation (it was a fixed 90 degrees in world space).
        openRotation = closedRotation * Quaternion.Euler(0, openAngle, 0);
    }

    // Update is called once per frame
    // Each frame, turns a little further toward the open or closed rotation.
    void Update()
    {
       Quaternion target = isOpen ? openRotation : closedRotation;
        transform.rotation = Quaternion.Slerp(transform.rotation, target, Time.deltaTime * openSpeed);
    }
    // Controls for other scripts and UnityEvents.
    public void Open() => isOpen = true;
    public void Close() => isOpen = false;
    public void Toggle() => isOpen = !isOpen;
}
