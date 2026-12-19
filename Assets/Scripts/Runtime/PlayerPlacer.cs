/*
 * ====================================================================================================
 * PlayerPlacer.cs  (made automatically by SaveSystem: never add it by hand)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  After Continue or Restart loads a scene, puts the player on the saved spot (position, facing, camera tilt) and holds
 *  them there for a moment, then removes itself.
 * ====================================================================================================
 */

using UnityEngine;

/**
 * Puts the player on a spot after a scene loads, and keeps them there for a moment, because other scripts (the
 * CharacterController, gravity) can move the player in the first frames. Made automatically by SaveSystem; never added
 * by hand. (The Chronolocket does the same thing when arriving on a pad.)
 */
public class PlayerPlacer : MonoBehaviour
{
    private const float HoldSeconds = 0.3f;
    private SaveSystem.Spot spot;
    private float holdUntil;

    public static void Place(SaveSystem.Spot spot)
    {
        PlayerPlacer placer = new GameObject("Player Placer").AddComponent<PlayerPlacer>();
        placer.spot = spot;
        placer.holdUntil = Time.unscaledTime + HoldSeconds;
        placer.Apply(); // straight away, before any Start() runs
    }

    // LateUpdate runs after every other script's Update, so the player ends each frame on the spot.
    private void LateUpdate()
    {
        Apply();
        if (Time.unscaledTime >= holdUntil) Destroy(gameObject);
    }

    private void Apply()
    {
        player_Movement body = FindAnyObjectByType<player_Movement>();
        mouse_Movement look = FindAnyObjectByType<mouse_Movement>();
        Transform player = body != null ? body.transform : look != null ? look.transform : null;
        if (player == null) return;

        // A CharacterController overrides position changes while it's on, so switch it off for the move.
        CharacterController controller = player.GetComponent<CharacterController>();
        bool wasOn = controller != null && controller.enabled;
        if (controller != null) controller.enabled = false;
        player.position = spot.position;
        if (controller != null) controller.enabled = wasOn;

        Transform turner = look != null ? look.transform : player;
        turner.rotation = Quaternion.Euler(0f, spot.yaw, 0f);
        if (look != null) look.SetPitch(spot.pitch);
    }
}
