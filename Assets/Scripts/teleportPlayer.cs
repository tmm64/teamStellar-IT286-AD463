using UnityEngine;
// Replaces stairs. Two objects with the same Link ID pair up, and the player presses the interact button
// on either one to be moved to the other. Can be used any number of times.
public class teleportPlayer : MonoBehaviour
{
    [Tooltip("Pairs this with the other end that has the same ID. Use each ID on exactly two objects.")]
    public string linkId;
    public string prompt = "Take stairs";
    [Tooltip("Optional: flags that must all be set before the player can use these stairs. Set this on both ends.")]
    public string[] requiredFlags;
    [Tooltip("Optional: where the player lands when they arrive here. Leave empty to use this object's position.")]
    public Transform landingPoint;

    private teleportPlayer partner;

    public string Prompt => prompt;

    public Vector3 LandingPosition => landingPoint != null ? landingPoint.position : transform.position;

    public bool CanUse => isActiveAndEnabled && partner != null && partner.isActiveAndEnabled
        && FlagTracker.Current.HasAll(requiredFlags) && FlagTracker.Current.HasAll(partner.requiredFlags);

    private void Start()
    {
        partner = FindPartner();
        if (partner == null)
            Debug.LogWarning($"teleportPlayer '{linkId}' has no partner with the same Link ID.", this);
    }

    private teleportPlayer FindPartner()
    {
        if (string.IsNullOrWhiteSpace(linkId)) return null;
        foreach (teleportPlayer other in FindObjectsByType<teleportPlayer>(FindObjectsSortMode.None))
            if (other != this && other.linkId == linkId) return other;
        return null;
    }

    public bool Use(CharacterController player)
    {
        if (!CanUse || player == null) return false;

        // The CharacterController has to be off while its position is changed directly.
        Vector3 destination = partner.LandingPosition;
        player.enabled = false;
        player.transform.position = destination;
        player.enabled = true;
        return true;
    }
}
