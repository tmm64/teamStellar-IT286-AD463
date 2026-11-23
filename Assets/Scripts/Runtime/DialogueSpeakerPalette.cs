using System;
using UnityEngine;

[Serializable]
public class DialogueSpeaker
{
    [Tooltip("The ID typed into a dialogue line's Speaker ID. Must be unique.")]
    public string id;
    public Color textColor = Color.white;
}

// Shared asset that maps speaker IDs to dialogue text colors. Create it with Assets > Create > Dialogue > Speaker Palette,
// then assign it to each DialogueUI. A DialogueUI with no palette assigned loads the one named "DialogueSpeakerPalette"
// from a Resources folder. Lines with a blank speaker ID use the DialogueUI's default color.
[CreateAssetMenu(fileName = "DialogueSpeakerPalette", menuName = "Dialogue/Speaker Palette")]
public class DialogueSpeakerPalette : ScriptableObject
{
    public const string ResourcesName = "DialogueSpeakerPalette";

    public DialogueSpeaker[] speakers;

    public static DialogueSpeakerPalette LoadDefault() => Resources.Load<DialogueSpeakerPalette>(ResourcesName);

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
