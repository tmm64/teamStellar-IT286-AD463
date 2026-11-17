using System;
using UnityEngine;

[Serializable]
public class DialogueSpeaker
{
    [Tooltip("The ID typed into a dialogue line's Speaker ID. Must be unique.")]
    public string id;
    public Color textColor = Color.white;
}

// Maps speaker IDs to dialogue text colors. Lines with a blank speaker ID use the DialogueUI's default color.
public class DialogueSpeakerPalette : MonoBehaviour
{
    public DialogueSpeaker[] speakers;

    public bool TryGetColor(string id, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(id) || speakers == null) return false;

        string key = id.Trim();
        foreach (DialogueSpeaker speaker in speakers)
        {
            if (speaker != null && speaker.id != null && speaker.id.Trim() == key)
            {
                color = speaker.textColor;
                return true;
            }
        }
        return false;
    }
}
