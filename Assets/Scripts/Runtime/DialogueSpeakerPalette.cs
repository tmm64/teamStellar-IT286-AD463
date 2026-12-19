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
 *  - Speaker pairs: two speakers in one Speaker ID ("Jekyll Hyde") for a character with two sides. The line starts in the
 *    first speaker's colour and flips to the other's at each "|" typed in the line (no "|" = one flip near the middle).
 *    "Blend Jekyll Hyde" fades gradually between the colours instead. The name box shows both names. Style words between
 *    the names give each side its own styles ("Jovial Hyde Sarcastic Jekyll", "Jovial Hyde + Jekyll").  [Claude Code]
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

    // [Claude Code] Added: speaker pairs ("Jekyll Hyde"), see TryGetPair below.
    [Tooltip("Put between the two names in the name box when a line has a speaker pair, e.g. \"Jekyll / Hyde\".")]
    public string pairNameSeparator = " / ";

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

    // [Claude Code] Added: words in a Speaker ID that make a speaker pair ("Blend Jekyll Hyde") fade gradually from one
    // speaker's colour to the other's, instead of switching sharply.
    private static readonly string[] BlendWords = { "Blend", "Blending", "Gradient" };
    private static bool IsBlendWord(string word) =>
        Array.Exists(BlendWords, w => string.Equals(w, word, StringComparison.OrdinalIgnoreCase));

    /** True if the Speaker ID asks for a gradient between a speaker pair ("Blend Jekyll Hyde"). */
    public bool WantsBlend(string rawId)
    {
        if (string.IsNullOrWhiteSpace(rawId) || FindSpeaker(rawId) != null) return false;
        foreach (string word in rawId.Split(new[] { ' ', '+' }, StringSplitOptions.RemoveEmptyEntries))
            if (IsBlendWord(word)) return true;
        return false;
    }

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
            if (IsBlendWord(word)) continue; // read by WantsBlend()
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
        // [Claude Code] Added: a speaker pair shows both names ("Jekyll / Hyde"), or "???" with "Unknown".
        if (TryGetPair(rawId, out DialogueSpeaker first, out DialogueSpeaker second))
        {
            if (hide) return "???";
            string a = NameOf(first, id, false), b = NameOf(second, id, false);
            if (a == null || b == null) return a ?? b;
            return a + pairNameSeparator + b;
        }
        return NameOf(FindSpeaker(id), id, hide);
    }

    // [Claude Code] The name box text for one speaker (null for No Name Box). "id" is used when the speaker isn't in the palette.
    public string NameOf(DialogueSpeaker speaker, string id, bool hide)
    {
        if (speaker != null && speaker.noNameBox) return null;
        bool unknown = hide || (speaker != null && !string.IsNullOrWhiteSpace(speaker.knownWhenFlag)
                                && Application.isPlaying && !FlagTracker.Current.HasFlag(speaker.knownWhenFlag.Trim()));
        if (unknown) return speaker != null && !string.IsNullOrWhiteSpace(speaker.unknownName) ? speaker.unknownName : "???";
        if (speaker != null && !string.IsNullOrWhiteSpace(speaker.displayName)) return speaker.displayName;
        return speaker != null ? speaker.id.Trim() : id;
    }

    // ====================================================================================================
    // [Claude Code] Added: SPEAKER PAIRS (one character with two sides, e.g. Jekyll and Hyde).
    // Two speaker IDs in one Speaker ID ("Jekyll Hyde") make a pair. The line starts in the FIRST speaker's colour and
    // flips to the other's at every "|" typed in the line (the "|" isn't shown). With no "|", it flips once, near the
    // middle. Adding "Blend" ("Blend Jekyll Hyde") fades gradually between the colours instead of flipping sharply.
    // Style words written BETWEEN the names give each side its own styles ("Jovial Hyde Sarcastic Jekyll").
    // ====================================================================================================

    /**
     * True if the Speaker ID names two speakers from this palette (in that order), e.g. "Jekyll Hyde", "Hyde+Jekyll" or
     * "Angry Jekyll Hyde". Speaker IDs may have spaces ("Dr Jekyll Hyde" works if "Dr Jekyll" is a speaker).
     * An ID that exactly matches one speaker is never a pair.
     */
    public bool TryGetPair(string rawId, out DialogueSpeaker first, out DialogueSpeaker second) =>
        TryGetPair(rawId, out first, out second, null, null, out _);

    /**
     * Same, and also works out whether each side has its own styles. Styles are SPLIT when a style word or a "+" is
     * written between the two names: then words up to the first name belong to the first speaker, and words after it
     * to the second ("Jovial Hyde Sarcastic Jekyll": Hyde jovial, Jekyll sarcastic; "Jovial Hyde + Jekyll": only Hyde).
     * Otherwise ("Whisper Jekyll Hyde", "Jekyll Hyde Angry") the styles are shared by the whole line, and splitStyles is
     * false. firstStyles / secondStyles (may be null) are cleared, then filled only when the styles are split.
     */
    public bool TryGetPair(string rawId, out DialogueSpeaker first, out DialogueSpeaker second,
                           List<DialogueStyle> firstStyles, List<DialogueStyle> secondStyles, out bool splitStyles)
    {
        first = second = null;
        splitStyles = false;
        firstStyles?.Clear();
        secondStyles?.Clear();
        if (string.IsNullOrWhiteSpace(rawId) || FindSpeaker(rawId) != null) return false;

        // Every word, with "+" kept as its own word so it can mark where the first side ends.
        string[] tokens = rawId.Replace("+", " + ").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        List<int> nameAt = new List<int>(); // positions of the words that are part of a speaker's name
        for (int i = 0; i < tokens.Length; i++)
            if (tokens[i] != "+" && !IsHideNameWord(tokens[i]) && !IsBlendWord(tokens[i]) && FindStyle(tokens[i]) == null)
                nameAt.Add(i);

        for (int k = 1; k < nameAt.Count; k++)
        {
            DialogueSpeaker a = FindSpeaker(JoinTokens(tokens, nameAt, 0, k));
            DialogueSpeaker b = FindSpeaker(JoinTokens(tokens, nameAt, k, nameAt.Count));
            if (a == null || b == null) continue;
            first = a;
            second = b;

            int firstEnds = nameAt[k - 1], secondStarts = nameAt[k];
            for (int i = firstEnds + 1; i < secondStarts; i++)
                if (tokens[i] == "+" || FindStyle(tokens[i]) != null) splitStyles = true;
            if (splitStyles)
                for (int i = 0; i < tokens.Length; i++)
                {
                    if (tokens[i] == "+") continue;
                    DialogueStyle style = FindStyle(tokens[i]);
                    if (style != null) (i <= firstEnds ? firstStyles : secondStyles)?.Add(style);
                }
            return true;
        }
        return false;
    }

    private static string JoinTokens(string[] tokens, List<int> at, int from, int to)
    {
        StringBuilder name = new StringBuilder();
        for (int i = from; i < to; i++) name.Append(i > from ? " " : "").Append(tokens[at[i]]);
        return name.ToString();
    }

    /**
     * Colours a line for a speaker pair with TextMeshPro <color> tags. Parts of the line alternate first / second at
     * each "|" (removed). With no "|", the split is at the space nearest the middle. With blend on, each part fades
     * letter by letter from its speaker's colour to the other's, so the voice slides across instead of jumping.
     * Rich-text tags typed in the line (e.g. <b>) are kept and not counted as letters.
     */
    public static string ColorPair(string text, Color first, Color second, bool blend) => ColorPair(text, first, second, blend, null);

    // styleSide (optional) styles each part before it's coloured: it gets 0 for a first-speaker part, 1 for a second-speaker
    // part, and the part's text. Used when each side has its own styles ("Jovial Hyde Sarcastic Jekyll").
    public static string ColorPair(string text, Color first, Color second, bool blend, Func<int, string, string> styleSide)
    {
        if (string.IsNullOrEmpty(text)) return text;
        List<string> parts = new List<string>(text.Split(PairMarker));
        // No "|": a sharp switch happens near the middle; a blend fades across the whole line instead.
        if (parts.Count == 1 && !blend)
        {
            int cut = MiddleSpace(text);
            if (cut < 0) { parts.Clear(); parts.Add(text); }
            else { parts.Clear(); parts.Add(text.Substring(0, cut)); parts.Add(text.Substring(cut)); }
        }

        StringBuilder result = new StringBuilder();
        for (int p = 0; p < parts.Count; p++)
        {
            Color from = p % 2 == 0 ? first : second;
            Color to = p % 2 == 0 ? second : first;
            // Styled first, so a style's extra text (e.g. "~ ") takes the part's colour too.
            string part = styleSide != null ? styleSide(p % 2, parts[p]) : parts[p];
            if (!blend)
            {
                result.Append("<color=#").Append(ColorUtility.ToHtmlStringRGBA(from)).Append('>').Append(part).Append("</color>");
                continue;
            }
            // Gradient: one <color> per letter. Spaces and typed tags are copied without using up a step.
            int letters = CountLetters(part), seen = 0;
            for (int i = 0; i < part.Length; i++)
            {
                if (part[i] == '<' && part.IndexOf('>', i) > i)
                {
                    int end = part.IndexOf('>', i);
                    result.Append(part, i, end - i + 1);
                    i = end;
                    continue;
                }
                if (char.IsWhiteSpace(part[i])) { result.Append(part[i]); continue; }
                float t = letters <= 1 ? 0f : (float)seen / (letters - 1);
                seen++;
                result.Append("<color=#").Append(ColorUtility.ToHtmlStringRGBA(Color.Lerp(from, to, t))).Append('>')
                      .Append(part[i]).Append("</color>");
            }
        }
        return result.ToString();
    }

    public const char PairMarker = '|';

    // The visible letters in some text (not spaces, not rich-text tags).
    private static int CountLetters(string text)
    {
        int count = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '<' && text.IndexOf('>', i) > i) { i = text.IndexOf('>', i); continue; }
            if (!char.IsWhiteSpace(text[i])) count++;
        }
        return count;
    }

    // The index of the space nearest the middle of the visible text (outside tags), or -1 if there is none.
    private static int MiddleSpace(string text)
    {
        int half = CountLetters(text) / 2, seen = 0, best = -1, bestDistance = int.MaxValue;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '<' && text.IndexOf('>', i) > i) { i = text.IndexOf('>', i); continue; }
            if (char.IsWhiteSpace(text[i]))
            {
                int distance = Math.Abs(seen - half);
                if (distance < bestDistance) { bestDistance = distance; best = i; }
            }
            else seen++;
        }
        return best;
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

    // ====================================================================================================
    // EDITOR-ONLY SECTION (#if UNITY_EDITOR ... #endif)
    // What #if UNITY_EDITOR means: everything between it and #endif only exists while working in the Unity Editor.
    // When the game is built, Unity leaves this code out completely, as if it was never written. That's needed because
    // editor-only tools (UnityEditor.*, Scene-view drawing, Inspector checks) don't exist in a built game and would
    // otherwise stop the build from compiling. None of it affects gameplay.
    //
    // WHAT IT DOES: "Reset Styles To Defaults" (the [ContextMenu] below) replaces the Styles list with the built-in defaults in
    //   DefaultStyles(). The two small #if UNITY_EDITOR parts inside it are editor-only extras: the first records the
    //   change for Undo (so Ctrl/Cmd+Z brings the old styles back), the second marks the asset as changed so Unity
    //   saves it with Ctrl/Cmd+S. The line between them (styles = DefaultStyles()) is normal code.
    // WHAT IT LOOKS LIKE: Select the DialogueSpeakerPalette asset (Assets/Resources), click the three dots (⋮) at the top-right of its
    //   component in the Inspector and choose "Reset Styles To Defaults": the Styles list refills with every built-in
    //   style. Speakers are not touched. Then press Ctrl/Cmd+S to save the asset.
    // ====================================================================================================
    [ContextMenu("Reset Styles To Defaults")]
    private void ResetStyles()
    {
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "Reset Dialogue Styles"); // editor only: makes the reset undoable
#endif
        styles = DefaultStyles();
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this); // editor only: marks the asset as changed so Ctrl/Cmd+S saves it
#endif
    }

    public static DialogueStyle[] DefaultStyles() => new[]
    {
        // How someone is speaking
        new DialogueStyle { keywords = "Thought, Think, Thinking", italic = true },
        new DialogueStyle { keywords = "Whisper, Whispering", italic = true, sizePercent = 85f, opacity = 0.7f },
        new DialogueStyle { keywords = "Yell, Yelling, Shout, Loud", bold = true, sizePercent = 125f, uppercase = true },
        new DialogueStyle { keywords = "Angry, Stern", bold = true },
        new DialogueStyle { keywords = "Annoyed, Irritated, Impatient, Exasperated", italic = true, sizePercent = 98f, letterSpacing = -0.03f },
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

        // Serious  [Claude Code]
        new DialogueStyle { keywords = "Serious, Firm, Flat", bold = true, letterSpacing = 0.03f },
        new DialogueStyle { keywords = "Earnest, Sincere, Heartfelt", sizePercent = 102f, letterSpacing = 0.02f },
        new DialogueStyle { keywords = "Confident, Assured, Determined, Proud", bold = true, sizePercent = 105f },
        new DialogueStyle { keywords = "Commanding, Order, Authoritative", bold = true, smallCaps = true, sizePercent = 110f },
        new DialogueStyle { keywords = "Urgent, Hurried, Alarmed", bold = true, sizePercent = 108f, letterSpacing = -0.02f },

        // Threatening  [Claude Code]
        new DialogueStyle { keywords = "Threatening, Threat, Intimidating", bold = true, smallCaps = true, letterSpacing = 0.12f },
        new DialogueStyle { keywords = "Growl, Growling, Snarl, Seething", bold = true, sizePercent = 92f, letterSpacing = 0.08f },
        new DialogueStyle { keywords = "Cold, Icy, Chilling", sizePercent = 95f, opacity = 0.85f, letterSpacing = 0.15f },
        new DialogueStyle { keywords = "Hiss, Hissing, Venomous", italic = true, sizePercent = 88f, opacity = 0.8f, letterSpacing = 0.18f },

        // Surprised and caught off guard  [Claude Code]
        new DialogueStyle { keywords = "Surprised, Shocked, Gasp, Gasping", bold = true, sizePercent = 115f, letterSpacing = 0.02f },
        new DialogueStyle { keywords = "Startled, Flustered, Caught, Stammer, Stammering", sizePercent = 95f, letterSpacing = 0.07f, opacity = 0.9f, before = "— " },

        // Lying (the text hints something is off, without giving it away)  [Claude Code]
        new DialogueStyle { keywords = "Lying, Lie, Deceptive", italic = true, sizePercent = 97f, opacity = 0.9f },
        new DialogueStyle { keywords = "Evasive, Dodging, Hedging", sizePercent = 93f, opacity = 0.85f, after = "..." },
        new DialogueStyle { keywords = "Bluffing, Bluff, Overconfident", bold = true, sizePercent = 108f, letterSpacing = 0.02f },
        new DialogueStyle { keywords = "Smooth, Slick, Charming", italic = true, letterSpacing = 0.04f },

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
