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
    [Tooltip("When ticked, the player arriving here turns to face the Landing Point's forward direction (its blue Z arrow), using only its Y rotation. If no Landing Point is set, this object's rotation is used.")]
    public bool faceLandingDirection;

    [Header("When Locked")]
    [Tooltip("Prompt shown while the required flags are not set yet. Only used if Locked Lines has text.")]
    public string lockedPrompt = "Locked";
    [Tooltip("Optional: dialogue shown when the player interacts before the required flags are set (for example, before finding the key). Leave empty to show nothing.")]
    [TextArea(2, 6)] public string[] lockedLines;
    [Tooltip("Optional: speaker ID for each locked line, in the same order. A single ID applies to every line.")]
    public string[] lockedSpeakerIds;

    private teleportPlayer partner;

    public string Prompt => prompt;

    public Vector3 LandingPosition => landingPoint != null ? landingPoint.position : transform.position;

    // Yaw only, so a tilted landing point never tips the player over.
    public Quaternion LandingRotation =>
        Quaternion.Euler(0f, (landingPoint != null ? landingPoint : transform).eulerAngles.y, 0f);

    private bool IsLinked => isActiveAndEnabled && partner != null && partner.isActiveAndEnabled;
    private bool FlagsMet => FlagTracker.Current.HasAll(requiredFlags) && FlagTracker.Current.HasAll(partner.requiredFlags);

    public bool CanUse => IsLinked && FlagsMet;

    // Linked but still waiting on its required flags, and has a message to explain why.
    public bool ShowsLockedMessage => IsLinked && !FlagsMet && HasText(lockedLines);

    public string LockedPrompt => lockedPrompt;

    private static bool HasText(string[] lines)
    {
        if (lines == null) return false;
        foreach (string line in lines)
            if (!string.IsNullOrWhiteSpace(line)) return true;
        return false;
    }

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
        if (partner.faceLandingDirection)
            player.transform.rotation = partner.LandingRotation;
        player.enabled = true;
        return true;
    }
}
