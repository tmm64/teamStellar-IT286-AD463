/*
 * ====================================================================================================
 * ObjectiveAnchor.cs  (on an empty GameObject placed where an objective should start)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Marks where the pause menu's Restart button puts the player for one objective, and which way they face.
 *  Nothing happens during play: when the scene is SAVED in the editor, the anchor's scene, position and facing are
 *  copied into that objective's Restart Point in the ObjectiveDatabase asset (by Assets/Editor/ObjectiveAnchorSync.cs).
 *  Because the database is shared, Restart works from any scene: e.g. restarting an objective that starts in the
 *  Present while the player is in the Past loads the Present scene and puts the player on the anchor.
 *
 * HOW TO SET ONE UP
 *  1. GameObject > Create Empty, name it e.g. "Anchor - second-objective", and add this component.
 *  2. Type the objective's Objective ID (exactly as in the ObjectiveDatabase, e.g. second-objective).
 *  3. Move it to where the player should stand (the bottom of the green capsule on the floor) and turn it so the blue
 *     arrow points where the player should look.
 *  4. Save the scene. The Console says "Objective Anchor: second-objective restart point set". Done.
 *  One anchor per objective, in whichever scene that objective starts in. An objective without an anchor restarts
 *  where the player was standing when the objective started.
 *
 * HOW TO ADD ONTO IT
 *  - The copying into the database is in Assets/Editor/ObjectiveAnchorSync.cs (also Tools > Story > Sync Objective Anchors).
 * ====================================================================================================
 */

using UnityEngine;

public class ObjectiveAnchor : MonoBehaviour
{
    [Tooltip("The Objective ID from the ObjectiveDatabase (e.g. tutorial, second-objective) this anchor is the restart point for.")]
    public string objectiveId;

    // ====================================================================================================
    // EDITOR-ONLY SECTION (#if UNITY_EDITOR ... #endif)
    // What #if UNITY_EDITOR means: everything between it and #endif only exists while working in the Unity Editor. When
    // the game is built, Unity leaves this code out, because Scene-view drawing and UnityEditor tools don't exist in a
    // built game. None of it affects gameplay.
    //
    // WHAT IT DOES: draws the anchor in the Scene view so it can be placed accurately, in red if the Objective ID doesn't
    //   match any objective in the ObjectiveDatabase (saving the scene also warns about it in the Console).
    // WHAT IT LOOKS LIKE: a green, player-sized capsule standing on the anchor's position (always visible, brighter when
    //   selected), a blue arrow from its head showing which way the player will face, and the Objective ID written above.
    //   A red capsule means the Objective ID is empty or not found in the database.
    // ====================================================================================================
#if UNITY_EDITOR
    private const float PlayerHeight = 2f, PlayerRadius = 0.4f;

    private void OnDrawGizmos() => Draw(false);
    private void OnDrawGizmosSelected() => Draw(true);

    private void Draw(bool selected)
    {
        bool valid = IsKnownObjective();
        Color color = valid ? new Color(0.2f, 1f, 0.4f) : new Color(1f, 0.3f, 0.3f);
        color.a = selected ? 1f : 0.5f;
        Gizmos.color = color;

        Vector3 feet = transform.position;
        Vector3 up = Vector3.up;
        Vector3 bottom = feet + up * PlayerRadius, top = feet + up * (PlayerHeight - PlayerRadius);
        Gizmos.DrawWireSphere(bottom, PlayerRadius);
        Gizmos.DrawWireSphere(top, PlayerRadius);
        foreach (Vector3 side in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            Gizmos.DrawLine(bottom + side * PlayerRadius, top + side * PlayerRadius);

        // Facing arrow (only the left/right turn is used, so it's flattened).
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (forward == Vector3.zero) forward = Vector3.forward;
        Vector3 eye = feet + up * (PlayerHeight * 0.85f);
        Gizmos.color = new Color(0.3f, 0.6f, 1f, color.a);
        Gizmos.DrawLine(eye, eye + forward);
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Gizmos.DrawLine(eye + forward, eye + forward * 0.75f + right * 0.15f);
        Gizmos.DrawLine(eye + forward, eye + forward * 0.75f - right * 0.15f);

        UnityEditor.Handles.color = color;
        UnityEditor.Handles.Label(feet + up * (PlayerHeight + 0.3f), "Restart: " + (string.IsNullOrWhiteSpace(objectiveId) ? "(no Objective ID)" : objectiveId));
    }

    private bool IsKnownObjective()
    {
        ObjectiveDatabase database = ObjectiveDatabase.LoadDefault();
        return database != null && database.FindById(objectiveId?.Trim()) != null;
    }
#endif
}
