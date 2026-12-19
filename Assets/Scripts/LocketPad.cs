/*
 * ====================================================================================================
 * LocketPad.cs  (marks a Chronolocket pad)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using GitHub Copilot in Visual Studio (Copilot's Claude agent), then edited, updated and iterated
 *    on with Copilot over several rounds of testing and feedback.
 *  - These explanatory comments were added afterwards with Claude Code; the code itself was not changed.
 *    The @author tag below names Tanib Momen, but this file was first added in Peter's commit a37b033 together with
 *    the Chronolocket pad changes.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Gives a Chronolocket pad an ID number. Each pad in the Present scene has a partner with the same Pad ID in the Past
 *  scene. When the player uses the Chronolocket while standing on a pad, they arrive on the pad with the same ID in the
 *  other scene (see Chronolocket.cs).
 *
 * FEATURES
 *  - Pad ID: set it in the Inspector; use the same number for the matching pad in the other scene.
 *  - GetPadID(): read by Chronolocket to remember and find the pad.
 *
 * HOW TO ADD ONTO IT
 *  - Put LocketPad on the pad object (or a parent of its LocketActive trigger collider), which must be tagged "LocketActive".
 *  - Each ID should be used by exactly one pad per scene. To add a new pair of pads, give both the next unused number.
 * ====================================================================================================
 */

using UnityEngine;

/**
 * Script for identifying and pairing chronolocket pads across scenes.
 * Each pad has a unique ID so it can be paired with its counterpart in the other scene.
 * @author Tanib Momen
 */
// The pad's ID. Public so it can be set in the Inspector; GetPadID() is how other scripts read it.
public class LocketPad : MonoBehaviour
{
    [SerializeField] public int padID = 1;
    
    // Returns this pad's ID (used by Chronolocket when the player steps on the pad and after switching scenes).
    public int GetPadID()
    {
        return padID;
    }
}
