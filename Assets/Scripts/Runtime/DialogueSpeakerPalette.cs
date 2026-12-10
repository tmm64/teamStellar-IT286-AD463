/*
 * ====================================================================================================
 * DialogueSpeakerPalette.cs  (ScriptableObject asset: Assets/Resources/DialogueSpeakerPalette)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Originally written by Peter (the first version: speaker IDs and colours) for the team. Edited, updated and iterated on by Peter using Claude Code
 *    (Anthropic's AI coding assistant). Sections added or changed with Claude Code are marked "[Claude Code]".
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  The shared list of speakers for dialogue. Each line's Speaker ID (e.g. "McGruff", "Thought McGruff") is looked up
 *  here to decide the text colour, the style of the line, and the name shown in the dialogue box's name box.
 *
 * FEATURES
 *  - Speaker colours by ID (the first version).
 *  - Styles: words added to a Speaker ID ("Thought", "Whisper", "Yell"...) change how the line looks: bold, italic, size,
 *    opacity, spacing, capitals, extra text before/after, colour. Several can be combined.  [Claude Code]
 *  - Name box: Display Name, No Name Box (e.g. Objective, Chronolocket), and Known When Flag / Unknown Name to show "???"
 *    until the player knows who's speaking. "Unknown" in a Speaker ID hides the name for one line.  [Claude Code]
 *
 * HOW TO ADD ONTO IT
 *  - Add speakers and styles in the asset's Inspector; no code needed. Right-click > Reset Styles To Defaults restores the built-in styles.
 *  - To add a new style effect, add a field to DialogueStyle and apply it in DialogueStyle.Apply() with a TextMeshPro rich-text tag.
 *  - To add a new name rule, change DisplayNameFor(); DialogueUI calls it for every line.
 * ====================================================================================================
 */

using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[Serializable]
public class DialogueSpeaker
{
    [Tooltip("The ID typed into a dialogue line's Speaker ID. Must be unique.")]
    public string id;
    public Color textColor = Color.white;

    // [Claude Code] Added: name box settings for each speaker.
    [Header("Name Box")]
    [Tooltip("Name shown in the dialogue box's speaker name. Leave empty to show the ID.")]
    public string displayName;
    [Tooltip("Optional: until this flag is set, the name box shows the Unknown Name instead, e.g. a voice on a record the player hasn't met yet (Evelyn: met-with-evelyn). Leave empty if the player always knows who this is.")]
    public string knownWhenFlag;
    [Tooltip("Shown while the flag above isn't set, or on a line whose Speaker ID includes \"Unknown\". Leave empty for \"???\".")]
    public string unknownName;
    [Tooltip("Tick for speaker IDs that aren't people (e.g. Objective, Chronolocket): they keep their color but show no name.")]
    public bool noNameBox;
}

/**
 * A way of saying a line (thinking, whispering, yelling...). Type one of its keywords into a Speaker ID before or after
 * the speaker's name, e.g. "Thought McGruff" or "McGruff Thought": the line keeps McGruff's color and gets this style.
 * Several can be combined ("Whisper Thought McGruff"), and a keyword alone ("Thought") styles a line with no speaker.
 */
// [Claude Code] Added class: a way of saying a line, turned on by keywords in the Speaker ID.
[Serializable]
public class DialogueStyle
{
    [Tooltip("Word(s) that turn this style on, separated by commas, e.g. \"Thought, Think\". Not case-sensitive.")]
    public string keywords;
    public bool bold;
    public bool italic;
    public bool underline;
    public bool strikethrough;
    [Tooltip("Shows the whole line in CAPITALS.")]
    public bool uppercase;
    [Tooltip("Shows the line in SMALL CAPITALS.")]
    public bool smallCaps;
    [Tooltip("Text size compared to normal. 100 = unchanged.")]
    [Range(50f, 200f)] public float sizePercent = 100f;
    [Tooltip("1 = solid, lower = more see-through (e.g. whispers, echoes).")]
    [Range(0.1f, 1f)] public float opacity = 1f;
    [Tooltip("Extra space between letters, in em. 0 = normal, 0.1 = noticeably spread out.")]
    [Range(-0.1f, 0.5f)] public float letterSpacing;
    [Tooltip("Optional text added before the line, e.g. \"*\" or \"~ \".")]
    public string before;
    [Tooltip("Optional text added after the line.")]
    public string after;
    [Tooltip("Use the color below instead of the speaker's color.")]
    public bool overrideColor;
    public Color color = Color.white;

    // True if the word is one of this style's keywords (not case-sensitive).
    public bool Matches(string word)
    {
        if (string.IsNullOrWhiteSpace(keywords) || string.IsNullOrWhiteSpace(word)) return false;
        foreach (string keyword in keywords.Split(','))
            if (string.Equals(keyword.Trim(), word, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    // Wraps the line's text in the TextMeshPro rich-text tags for this style.
    public string Apply(string text)
    {
        StringBuilder open = new StringBuilder();
        StringBuilder close = new StringBuilder();
        void Tag(string start, string end) { open.Append(start); close.Insert(0, end); }

        if (!Mathf.Approximately(sizePercent, 100f)) Tag($"<size={sizePercent:0.#}%>", "</size>");
        if (!Mathf.Approximately(letterSpacing, 0f)) Tag($"<cspace={letterSpacing:0.###}em>", "</cspace>");
        if (bold) Tag("<b>", "</b>");
        if (italic) Tag("<i>", "</i>");
        if (underline) Tag("<u>", "</u>");
        if (strikethrough) Tag("<s>", "</s>");
        if (uppercase) Tag("<uppercase>", "</uppercase>");
        else if (smallCaps) Tag("<smallcaps>", "</smallcaps>");

        return open + (before ?? "") + text + (after ?? "") + close;
    }
}

// Shared asset that maps speaker IDs to dialogue text colors, plus the styles that can be added to a Speaker ID.
// Create it with Assets > Create > Dialogue > Speaker Palette, then assign it to each DialogueUI. A DialogueUI with no
// palette assigned loads the one named "DialogueSpeakerPalette" from a Resources folder. Lines with a blank speaker ID
// use the DialogueUI's default color.
[CreateAssetMenu(fileName = "DialogueSpeakerPalette", menuName = "Dialogue/Speaker Palette")]
public class DialogueSpeakerPalette : ScriptableObject
{
    public const string ResourcesName = "DialogueSpeakerPalette";

    public DialogueSpeaker[] speakers;

    // [Claude Code] Added: the style list (starts with the built-in styles).
    [Tooltip("Words that can be added to a Speaker ID to change how the line looks, e.g. \"Thought McGruff\". If this list is empty, the built-in styles are used. Right-click the component header → Reset Styles To Defaults to restore them.")]
    public DialogueStyle[] styles = DefaultStyles();

    public static DialogueSpeakerPalette LoadDefault() => Resources.Load<DialogueSpeakerPalette>(ResourcesName);

    public bool TryGetColor(string id, out Color color)
    {
        DialogueSpeaker speaker = FindSpeaker(id);
        color = speaker != null ? speaker.textColor : default;
        return speaker != null;
    }

    // [Claude Code] Added: finds a speaker by ID, ignoring case and spaces.
    public DialogueSpeaker FindSpeaker(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || speakers == null) return null;
        string key = id.Trim();
        foreach (DialogueSpeaker speaker in speakers)
            if (speaker != null && speaker.id != null && speaker.id.Trim() == key) return speaker;
        foreach (DialogueSpeaker speaker in speakers) // forgiving: "mcgruff" still finds McGruff
            if (speaker != null && speaker.id != null && string.Equals(speaker.id.Trim(), key, StringComparison.OrdinalIgnoreCase)) return speaker;
        return null;
    }

    // [Claude Code] Added: name hiding, Speaker ID parsing and display names.
    // Words in a Speaker ID that hide the name for that line ("Unknown Rosalia" → Rosalia's color, name "???").
    private static readonly string[] HideNameWords = { "Unknown", "Anonymous", "???" };
    private static bool IsHideNameWord(string word) =>
        Array.Exists(HideNameWords, w => string.Equals(w, word, StringComparison.OrdinalIgnoreCase));

    /**
     * Splits a Speaker ID like "Thought McGruff" into the speaker ("McGruff") and its styles ("Thought").
     * An ID that exactly matches a speaker is never split, so a speaker may have a style word in its name.
     */
    public string ParseSpeakerId(string rawId, List<DialogueStyle> foundStyles) => ParseSpeakerId(rawId, foundStyles, out _);

    public string ParseSpeakerId(string rawId, List<DialogueStyle> foundStyles, out bool hideName)
    {
        foundStyles?.Clear();
        hideName = false;
        if (string.IsNullOrWhiteSpace(rawId)) return null;
        string id = rawId.Trim();
        if (FindSpeaker(id) != null) return id;

        List<string> nameWords = new List<string>();
        foreach (string word in id.Split(new[] { ' ', '+' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (IsHideNameWord(word)) { hideName = true; continue; }
            DialogueStyle style = FindStyle(word);
            if (style != null) foundStyles?.Add(style);
            else nameWords.Add(word);
        }
        return nameWords.Count > 0 ? string.Join(" ", nameWords) : null;
    }

    /**
     * The name to show in the dialogue box for a Speaker ID, or null for no name (blank ID, style words only, or a
     * speaker ticked No Name Box). Shows the speaker's Unknown Name ("???") until their Known When Flag is set, or when
     * the ID includes "Unknown". An ID that isn't in the palette shows as typed (e.g. "Bellhop").
     */
    public string DisplayNameFor(string rawId)
    {
        string id = ParseSpeakerId(rawId, null, out bool hide);
        if (id == null) return hide ? "???" : null;
        DialogueSpeaker speaker = FindSpeaker(id);
        if (speaker != null && speaker.noNameBox) return null;

        bool unknown = hide || (speaker != null && !string.IsNullOrWhiteSpace(speaker.knownWhenFlag)
                                && Application.isPlaying && !FlagTracker.Current.HasFlag(speaker.knownWhenFlag.Trim()));
        if (unknown) return speaker != null && !string.IsNullOrWhiteSpace(speaker.unknownName) ? speaker.unknownName : "???";
        if (speaker != null && !string.IsNullOrWhiteSpace(speaker.displayName)) return speaker.displayName;
        return speaker != null ? speaker.id.Trim() : id;
    }

    // [Claude Code] Added: style lookup, the editor reset option, and the built-in styles.
    public DialogueStyle FindStyle(string word)
    {
        DialogueStyle[] list = styles != null && styles.Length > 0 ? styles : Builtin;
        foreach (DialogueStyle style in list)
            if (style != null && style.Matches(word)) return style;
        return null;
    }

    private static DialogueStyle[] builtin;
    private static DialogueStyle[] Builtin => builtin ??= DefaultStyles();

    [ContextMenu("Reset Styles To Defaults")]
    private void ResetStyles()
    {
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "Reset Dialogue Styles");
#endif
        styles = DefaultStyles();
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    public static DialogueStyle[] DefaultStyles() => new[]
    {
        // How someone is speaking
        new DialogueStyle { keywords = "Thought, Think, Thinking", italic = true },
        new DialogueStyle { keywords = "Whisper, Whispering", italic = true, sizePercent = 85f, opacity = 0.7f },
        new DialogueStyle { keywords = "Yell, Yelling, Shout, Loud", bold = true, sizePercent = 125f, uppercase = true },
        new DialogueStyle { keywords = "Angry, Stern", bold = true },
        new DialogueStyle { keywords = "Mumble, Mutter, Quiet", sizePercent = 90f, opacity = 0.8f },
        new DialogueStyle { keywords = "Nervous, Scared", sizePercent = 95f, letterSpacing = 0.04f, opacity = 0.9f },
        new DialogueStyle { keywords = "Sing, Singing", italic = true, before = "~ ", after = " ~" },
        new DialogueStyle { keywords = "Sarcastic, Sarcasm", italic = true },

        // Happy and playful
        new DialogueStyle { keywords = "Happy, Cheerful, Glad", sizePercent = 105f, letterSpacing = 0.02f },
        new DialogueStyle { keywords = "Excited, Thrilled", bold = true, sizePercent = 112f },
        new DialogueStyle { keywords = "Jovial, Hearty, Booming", bold = true, sizePercent = 115f, letterSpacing = 0.03f },
        new DialogueStyle { keywords = "Joking, Joke, Playful, Teasing", italic = true, after = " ~" },
        new DialogueStyle { keywords = "Laugh, Laughing, Giggle", italic = true, sizePercent = 105f, letterSpacing = 0.05f },

        // Sad and somber
        new DialogueStyle { keywords = "Sad, Sorrowful, Down", italic = true, sizePercent = 95f, opacity = 0.85f },
        new DialogueStyle { keywords = "Somber, Solemn, Grave", sizePercent = 95f, letterSpacing = 0.06f, opacity = 0.9f },
        new DialogueStyle { keywords = "Crying, Sobbing, Tearful", italic = true, sizePercent = 92f, opacity = 0.8f, letterSpacing = 0.03f },
        new DialogueStyle { keywords = "Grieving, Mourning", italic = true, sizePercent = 90f, opacity = 0.75f, letterSpacing = 0.08f },
        new DialogueStyle { keywords = "Defeated, Hopeless, Tired", sizePercent = 88f, opacity = 0.7f, after = "..." },
        new DialogueStyle { keywords = "Wistful, Nostalgic, Longing", italic = true, opacity = 0.85f, letterSpacing = 0.05f, after = "..." },

        // Happy, but not nice
        new DialogueStyle { keywords = "Smug, Gloating", italic = true, letterSpacing = 0.06f },
        new DialogueStyle { keywords = "Mocking, Taunting, Taunt", bold = true, italic = true, after = " ~" },
        new DialogueStyle { keywords = "Sweet, Saccharine, Fake", italic = true, sizePercent = 92f, letterSpacing = 0.03f },
        new DialogueStyle { keywords = "Sinister, Menacing, Creepy", bold = true, italic = true, sizePercent = 95f, letterSpacing = 0.12f },
        new DialogueStyle { keywords = "Maniacal, Cackle, Cackling", bold = true, italic = true, sizePercent = 120f, uppercase = true },

        // Story and time travel
        new DialogueStyle { keywords = "Memory, Flashback", italic = true, opacity = 0.8f, letterSpacing = 0.05f },
        new DialogueStyle { keywords = "Echo, Ghost, Distant", italic = true, opacity = 0.55f, letterSpacing = 0.12f },
        new DialogueStyle { keywords = "Recording, Radio, Phone", smallCaps = true, letterSpacing = 0.05f },
        new DialogueStyle { keywords = "Written, Note, Letter", italic = true, before = "\"", after = "\"" },
        new DialogueStyle { keywords = "Action, Sound, SFX, Emote", italic = true, opacity = 0.85f, before = "*", after = "*" },

        // Gameplay
        new DialogueStyle { keywords = "Clue, Important", bold = true, underline = true },
        new DialogueStyle { keywords = "Hint, Tip", italic = true, sizePercent = 85f, opacity = 0.85f },
        new DialogueStyle { keywords = "System, Tutorial", smallCaps = true, sizePercent = 90f },
        new DialogueStyle { keywords = "Crossed, Mistake", strikethrough = true, opacity = 0.7f },
    };
}
