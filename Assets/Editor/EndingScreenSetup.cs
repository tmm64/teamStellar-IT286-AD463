/*
 * ====================================================================================================
 * EndingScreenSetup.cs  (Editor tool: Tools > Ending Screen > Build Ending Screen In Player HUD)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Restyles the SuccessPanel in Assets/Prefabs/player_HUD Variant.prefab into the ending screen, in the same style as
 *  the pause menu and dialogue: a dark cover over the whole screen, and the dialogue box art (gold art-deco frame)
 *  scaled up to fill most of the screen, with a gold title, a subtitle, the ending text (sized to fill the box), a
 *  Main Menu button and a hint line. Adds the EndingScreen component to the HUD and connects it, so the screen shows
 *  by itself at the end of the game (good or bad ending text). Both scenes use this prefab, so both get it.
 *  Kept as they were: SuccessPanel itself (the Past scene's LevelCompletionController still points at it), its
 *  SuccessText (now the title), Image (now the dark cover) and Liability Text. Running it again rebuilds only the parts
 *  it made (the Ending Box and what's in it).
 * ====================================================================================================
 */

using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class EndingScreenSetup
{
    private const string HudPath = "Assets/Prefabs/player_HUD Variant.prefab";
    private const string BoxSpritePath = "Assets/Ui&Ux/Frame 5.png";
    private const string ButtonSpritePath = "Assets/Ui&Ux/Menu/ButtonBlank.png";
    private const string TitleFontPath = "Assets/TextMesh Pro/Fonts/InriaSerif-Bold SDF.asset";
    private const string BodyFontPath = "Assets/TextMesh Pro/Fonts/InriaSerif-Regular SDF.asset";
    private static readonly Color Gold = new Color(0.863f, 0.694f, 0.439f, 1f);      // the menu buttons' gold
    private static readonly Color PaleGold = new Color(0.95f, 0.87f, 0.70f, 1f);
    // The disclaimer shown small at the bottom of the ending screen (in SuccessPanel's Liability Text).
    private const string Disclaimer =
        "Disclaimer: Parts of this game's code were generated using AI (Claude Code by Anthropic and ChatGPT), " +
        "and were reviewed and tested by Peter.";
    private const float BoxScale = 1.38f; // the box art is 1161 wide; scaled evenly so the fan on top isn't stretched

    // For running without opening the editor: Unity -batchmode -executeMethod EndingScreenSetup.RunBatch
    public static void RunBatch() => Build();

    [MenuItem("Tools/Ending Screen/Build Ending Screen In Player HUD")]
    private static void Build()
    {
        Sprite box = AssetDatabase.LoadAllAssetsAtPath(BoxSpritePath).OfType<Sprite>().FirstOrDefault();
        Sprite button = AssetDatabase.LoadAllAssetsAtPath(ButtonSpritePath).OfType<Sprite>().FirstOrDefault();
        TMP_FontAsset titleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TitleFontPath);
        TMP_FontAsset bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BodyFontPath);

        GameObject root = PrefabUtility.LoadPrefabContents(HudPath);
        try
        {
            Transform panelT = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "SuccessPanel");
            if (panelT == null) { Debug.LogError("Ending Screen: no SuccessPanel in " + HudPath); return; }
            GameObject panel = panelT.gameObject;
            RectTransform panelRect = (RectTransform)panelT;

            // The panel: the whole screen, normal size, fading as one.
            Stretch(panelRect);
            panelRect.localScale = Vector3.one;
            panelT.SetAsLastSibling(); // drawn over the rest of the HUD
            CanvasGroup fade = panel.GetComponent<CanvasGroup>();
            if (fade == null) fade = panel.AddComponent<CanvasGroup>();
            panel.SetActive(false);

            // Its Image child: the dark cover over the game.
            Transform coverT = panelT.Find("Image");
            if (coverT != null && coverT.GetComponent<Image>() is Image cover)
            {
                Stretch((RectTransform)coverT);
                cover.sprite = null;
                cover.color = new Color(0.02f, 0.015f, 0.03f, 0.88f);
                coverT.SetAsFirstSibling();
            }

            // Rebuild only what this tool made before (SuccessText is moved back out first so it is kept).
            Transform title = panelT.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "SuccessText");
            Transform oldBox = panelT.Find("Ending Box");
            if (oldBox != null)
            {
                if (title != null && title.IsChildOf(oldBox)) title.SetParent(panelT, false);
                Object.DestroyImmediate(oldBox.gameObject);
            }

            // THE BOX: the dialogue box art, scaled up evenly to fill most of the screen.
            RectTransform boxRect = UI("Ending Box", panelT, typeof(Image));
            boxRect.anchorMin = boxRect.anchorMax = boxRect.pivot = new Vector2(0.5f, 0.5f);
            boxRect.anchoredPosition = new Vector2(0f, -10f);
            boxRect.sizeDelta = new Vector2(1161f, 690f);
            boxRect.localScale = Vector3.one * BoxScale;
            Image boxImage = boxRect.GetComponent<Image>();
            boxImage.sprite = box;
            boxImage.type = box != null && box.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            if (box == null) boxImage.color = new Color(0.07f, 0.07f, 0.07f, 0.97f);

            // Title: the old SuccessText, restyled (gold, large).
            TMP_Text titleText;
            if (title != null)
            {
                title.SetParent(boxRect, false);
                titleText = title.GetComponent<TMP_Text>();
            }
            else titleText = UI("SuccessText", boxRect, typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            Band((RectTransform)titleText.transform, 112f, 82f, 70f);
            Style(titleText, titleFont, Gold, 40f, 66f, TextAlignmentOptions.Center, FontStyles.Bold);
            titleText.text = "Case Closed!";

            TMP_Text subtitle = UI("Ending Subtitle", boxRect, typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            Band((RectTransform)subtitle.transform, 192f, 42f, 90f);
            Style(subtitle, titleFont, PaleGold, 22f, 34f, TextAlignmentOptions.Center, FontStyles.Italic);
            subtitle.text = "The Good Ending";

            RectTransform divider = UI("Ending Divider", boxRect, typeof(Image));
            divider.anchorMin = divider.anchorMax = new Vector2(0.5f, 1f);
            divider.pivot = new Vector2(0.5f, 0.5f);
            divider.anchoredPosition = new Vector2(0f, -244f);
            divider.sizeDelta = new Vector2(640f, 2.5f);
            divider.GetComponent<Image>().color = new Color(Gold.r, Gold.g, Gold.b, 0.8f);
            divider.GetComponent<Image>().raycastTarget = false;

            // Body: fills the middle of the box; auto-sized so the text is as large as fits.
            TMP_Text body = UI("Ending Text", boxRect, typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            RectTransform bodyRect = (RectTransform)body.transform;
            bodyRect.anchorMin = Vector2.zero; bodyRect.anchorMax = Vector2.one; bodyRect.pivot = new Vector2(0.5f, 0.5f);
            bodyRect.offsetMin = new Vector2(85f, 150f);
            bodyRect.offsetMax = new Vector2(-85f, -262f);
            Style(body, bodyFont, Color.white, 20f, 40f, TextAlignmentOptions.Center, FontStyles.Normal);
            body.lineSpacing = 8f;
            body.paragraphSpacing = 6f;
            body.text = "Congratulations, Detective McGruff! You've beaten the game!";

            // Main Menu button and the hint under it.
            RectTransform buttonRect = UI("Main Menu Button", boxRect, typeof(Image), typeof(Button));
            buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0.5f, 0f);
            buttonRect.pivot = new Vector2(0.5f, 0.5f);
            buttonRect.anchoredPosition = new Vector2(0f, 98f);
            buttonRect.sizeDelta = new Vector2(475f, 129f);
            buttonRect.localScale = Vector3.one * 0.62f;
            Image buttonImage = buttonRect.GetComponent<Image>();
            buttonImage.sprite = button;
            if (button == null) buttonImage.color = new Color(0.45f, 0.12f, 0.12f);
            Button mainMenu = buttonRect.GetComponent<Button>();
            ColorBlock colors = mainMenu.colors;
            colors.highlightedColor = new Color(1f, 0.95f, 0.85f);
            colors.selectedColor = new Color(1f, 0.95f, 0.85f);
            colors.pressedColor = new Color(0.8f, 0.75f, 0.7f);
            mainMenu.colors = colors;
            TMP_Text buttonText = UI("Text", buttonRect, typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            Stretch((RectTransform)buttonText.transform);
            Style(buttonText, titleFont, Gold, 44f, 44f, TextAlignmentOptions.Center, FontStyles.Bold);
            buttonText.text = "MAIN MENU";

            TMP_Text footer = UI("Ending Footer", boxRect, typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            footer.rectTransform.anchorMin = new Vector2(0f, 0f);
            footer.rectTransform.anchorMax = new Vector2(1f, 0f);
            footer.rectTransform.pivot = new Vector2(0.5f, 0f);
            footer.rectTransform.anchoredPosition = new Vector2(0f, 38f);
            footer.rectTransform.sizeDelta = new Vector2(-200f, 26f);
            Style(footer, bodyFont, new Color(0.85f, 0.8f, 0.68f), 18f, 18f, TextAlignmentOptions.Center, FontStyles.Normal);
            footer.text = "F — Return to the Main Menu";

            // Liability Text: the AI disclaimer, small, along the very bottom of the screen (under the box).
            Transform liabilityT = panelT.Find("Liability Text");
            if (liabilityT != null && liabilityT.GetComponent<TMP_Text>() is TMP_Text liability)
            {
                RectTransform lr = (RectTransform)liabilityT;
                lr.anchorMin = new Vector2(0f, 0f); lr.anchorMax = new Vector2(1f, 0f); lr.pivot = new Vector2(0.5f, 0f);
                lr.localScale = Vector3.one;
                lr.anchoredPosition = new Vector2(0f, 10f);
                lr.sizeDelta = new Vector2(-240f, 36f);
                Style(liability, bodyFont, new Color(0.78f, 0.76f, 0.72f, 0.9f), 14f, 19f, TextAlignmentOptions.Center, FontStyles.Italic);
                liability.text = Disclaimer;
                liabilityT.gameObject.SetActive(true); // it was switched off
                liabilityT.SetAsLastSibling();
            }
            else Debug.LogWarning("Ending Screen: no \"Liability Text\" under SuccessPanel, so the disclaimer wasn't added.");

            // The component that shows it, on the HUD itself (always active), connected to all of the above.
            EndingScreen screen = root.GetComponent<EndingScreen>();
            if (screen == null) screen = root.AddComponent<EndingScreen>();
            screen.panel = panel;
            screen.fade = fade;
            screen.titleText = titleText;
            screen.subtitleText = subtitle;
            screen.bodyText = body;
            screen.footerText = footer;
            screen.mainMenuButton = mainMenu;

            PrefabUtility.SaveAsPrefabAsset(root, HudPath);
            Debug.Log("Ending Screen: built in " + HudPath + " (SuccessPanel). It shows by itself once \"" + screen.finishFlag +
                      "\" is set; the words are on the EndingScreen component on the HUD prefab's top object.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static RectTransform UI(string name, Transform parent, params System.Type[] components)
    {
        GameObject go = new GameObject(name, new[] { typeof(RectTransform) }.Concat(components).ToArray());
        go.layer = LayerMask.NameToLayer("UI");
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
    }

    // A full-width strip of the box, `top` down from its top edge, `height` tall, `side` in from each side.
    private static void Band(RectTransform rect, float top, float height, float side)
    {
        rect.anchorMin = new Vector2(0f, 1f); rect.anchorMax = new Vector2(1f, 1f); rect.pivot = new Vector2(0.5f, 1f);
        rect.localScale = Vector3.one;
        rect.anchoredPosition = new Vector2(0f, -top);
        rect.sizeDelta = new Vector2(-2f * side, height);
    }

    private static void Style(TMP_Text text, TMP_FontAsset font, Color color, float min, float max, TextAlignmentOptions align, FontStyles style)
    {
        if (font != null) { text.font = font; text.fontSharedMaterial = font.material; }
        text.margin = Vector4.zero; // the reused texts had large leftover margins that pushed the words out of place
        text.color = color;
        text.fontStyle = style;
        text.alignment = align;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Overflow;
        text.enableAutoSizing = min < max;
        text.fontSizeMin = min;
        text.fontSizeMax = max;
        text.fontSize = max;
        text.raycastTarget = false;
    }
}
