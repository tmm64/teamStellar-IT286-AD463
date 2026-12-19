/*
 * ====================================================================================================
 * MenuSetup.cs  (Editor tools: Tools > Pause Menu, Tools > Main Menu, Tools > Save System)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Builds the menus in the open scene so nobody has to put dozens of UI objects together by hand. It's an editor
 *  script (in the Editor folder), so it never ends up in the built game.
 *
 *  Tools > Pause Menu > Add Pause Menu To Open Scene
 *    Run it with testingColliders open, save, then with testingCollidersPastUpdated open, save.
 *    The first time, it BUILDS the pause menu (dark cover, the five buttons, the objective box, the Controls screen and
 *    the Yes/No box) and saves it as the prefab Assets/Prefabs/Pause Menu.prefab. After that it just places that prefab,
 *    so both scenes share one pause menu: change the prefab and both change.
 *    Art used: the blank button (Assets/Ui&Ux/Menu/ButtonBlank.png), the glow (ButtonGlow.png), the dialogue box
 *    (Frame 5.png, the same art-deco box as dialogue), the inventory's BACK button (Group 14.png) and the dialogue font.
 *  Tools > Pause Menu > Rebuild Pause Menu Prefab
 *    Builds the prefab again from scratch (any changes made to it by hand are lost; scenes using it update).
 *
 *  Tools > Main Menu > Set Up Keyboard And Controller Menu   (with mainMenu open)
 *    Adds the Continue button above Start (blank button + "CONTINUE" text, hidden when there's no save), and a
 *    MenuNavigator on the Canvas (Up/Down + Interact, with the glow) for Continue, Start, Settings and About, plus one on
 *    the About and Settings panels for their Close buttons (Back also closes them). Safe to run again.
 *
 *  Tools > Save System > Show Save File / Delete Save File
 *    Opens the folder with save.json, or deletes it (e.g. to test the main menu without a Continue button).
 *
 * HOW TO ADD ONTO IT
 *  - Layout numbers (sizes, positions, font sizes) are all in BuildPauseMenu(); change them there and use Rebuild.
 * ====================================================================================================
 */

using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public static class MenuSetup
{
    private const string PrefabPath = "Assets/Prefabs/Pause Menu.prefab";
    private const string BlankButtonPath = "Assets/Ui&Ux/Menu/ButtonBlank.png";
    private const string GlowPath = "Assets/Ui&Ux/Menu/ButtonGlow.png";
    private const string DialogueBoxPath = "Assets/Ui&Ux/Frame 5.png";
    private const string BackButtonPath = "Assets/Ui&Ux/Group 14.png";
    private const string ButtonFontPath = "Assets/TextMesh Pro/Fonts/InriaSerif-Bold SDF.asset";
    private const string TextFontPath = "Assets/TextMesh Pro/Fonts/InriaSerif-Regular SDF.asset";
    private static readonly Color Gold = new Color(0.863f, 0.694f, 0.439f, 1f); // the colour of "START" on the menu buttons

    // =============================================================================================
    // PAUSE MENU
    // =============================================================================================
    [MenuItem("Tools/Pause Menu/Add Pause Menu To Open Scene")]
    private static void AddPauseMenu()
    {
        if (Object.FindAnyObjectByType<pauseMenu>(FindObjectsInactive.Include) is pauseMenu existing && existing.pauseRoot != null)
        {
            Debug.Log("Pause Menu: this scene already has one (" + existing.name + "). Delete it first to add it again.", existing);
            Selection.activeObject = existing.gameObject;
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        GameObject menu;
        if (prefab == null)
        {
            menu = BuildPauseMenu();
            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            PrefabUtility.SaveAsPrefabAssetAndConnect(menu, PrefabPath, InteractionMode.UserAction);
            Debug.Log("Pause Menu: built and saved as " + PrefabPath);
        }
        else
        {
            menu = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(menu, "Add Pause Menu");
        }

        RemoveOldEmptyPauseMenus(menu);
        EnsureEventSystem();
        EditorSceneManager.MarkSceneDirty(menu.scene);
        Selection.activeObject = menu;
        Debug.Log("Pause Menu: added to " + menu.scene.name + ". Save the scene (Ctrl/Cmd + S).", menu);
    }

    [MenuItem("Tools/Pause Menu/Rebuild Pause Menu Prefab")]
    private static void RebuildPrefab()
    {
        if (!EditorUtility.DisplayDialog("Rebuild Pause Menu Prefab",
                "Build " + PrefabPath + " again from scratch? Changes made to the prefab by hand will be lost. Scenes that use it will update.",
                "Rebuild", "Cancel")) return;
        GameObject menu = BuildPauseMenu();
        Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
        PrefabUtility.SaveAsPrefabAsset(menu, PrefabPath);
        Object.DestroyImmediate(menu);
        Debug.Log("Pause Menu: prefab rebuilt (" + PrefabPath + ").");
    }

    // The empty pauseMenu component Steven added earlier would be a second pause menu: remove it (Undo can bring it back).
    private static void RemoveOldEmptyPauseMenus(GameObject keep)
    {
        foreach (pauseMenu old in Object.FindObjectsByType<pauseMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (old.gameObject == keep || old.transform.IsChildOf(keep.transform) || old.pauseRoot != null) continue;
            Debug.Log("Pause Menu: removed the old empty pauseMenu component from '" + old.name + "'.", old.gameObject);
            Undo.DestroyObjectImmediate(old);
        }
    }

    private static GameObject BuildPauseMenu()
    {
        Sprite blank = LoadSprite(BlankButtonPath);
        Sprite glow = LoadSprite(GlowPath);
        Sprite box = LoadSprite(DialogueBoxPath);
        Sprite back = LoadSprite(BackButtonPath);
        TMP_FontAsset buttonFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ButtonFontPath);
        TMP_FontAsset textFont = DialogueFont() ?? AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TextFontPath);

        // ROOT: its own canvas, drawn over the HUD and the inventory.
        GameObject root = new GameObject("Pause Menu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(root, "Add Pause Menu");
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        pauseMenu menu = root.AddComponent<pauseMenu>();

        // DARK COVER: everything sits on it; it also stops clicks reaching anything behind.
        RectTransform cover = UI("Pause Root", root.transform, typeof(Image));
        Stretch(cover);
        cover.GetComponent<Image>().color = new Color(0.06f, 0.06f, 0.07f, 0.72f);
        menu.pauseRoot = cover.gameObject;

        // ---------------------------------------------------------------- MAIN SCREEN
        RectTransform main = UI("Main Screen", cover);
        Stretch(main);
        menu.mainScreen = main.gameObject;

        TextMeshProUGUI title = Text("Paused Title", main, buttonFont, 84, Gold, TextAlignmentOptions.Center, "PAUSED");
        Place(title.rectTransform, new Vector2(0.25f, 1f), new Vector2(0f, -150f), new Vector2(700f, 120f));

        RectTransform column = UI("Buttons", main, typeof(VerticalLayoutGroup));
        Place(column, new Vector2(0.25f, 0.5f), new Vector2(0f, -40f), new Vector2(560f, 760f));
        VerticalLayoutGroup layout = column.GetComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 22f;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        menu.resumeButton = MenuButton("Resume", column, blank, buttonFont);
        menu.saveButton = MenuButton("Save", column, blank, buttonFont);
        menu.controlsButton = MenuButton("Controls", column, blank, buttonFont);
        menu.restartButton = MenuButton("Restart", column, blank, buttonFont);
        menu.exitButton = MenuButton("Exit Game", column, blank, buttonFont);

        MenuNavigator mainNav = column.gameObject.AddComponent<MenuNavigator>();
        mainNav.buttons = new System.Collections.Generic.List<Button> { menu.resumeButton, menu.saveButton, menu.controlsButton, menu.restartButton, menu.exitButton };
        mainNav.glowSprite = glow;
        menu.mainButtons = mainNav;

        menu.statusText = Text("Status Text", main, textFont, 34, Color.white, TextAlignmentOptions.Center, "");
        Place(menu.statusText.rectTransform, new Vector2(0.25f, 0f), new Vector2(0f, 70f), new Vector2(800f, 60f));

        // OBJECTIVE BOX (right half): the dialogue box, kept at its real width and scaled down so the fan keeps its shape.
        RectTransform info = UI("Objective Box", main, typeof(Image));
        Place(info, new Vector2(0.75f, 0.5f), Vector2.zero, new Vector2(1161f, 600f));
        info.localScale = Vector3.one * 0.75f;
        BoxImage(info, box);
        menu.infoBox = info;
        menu.infoText = Text("Objective Text", info, textFont, 40, Color.white, TextAlignmentOptions.TopLeft, "");
        Stretch(menu.infoText.rectTransform, 90f, 60f, 90f, 125f);
        menu.infoText.textWrappingMode = TextWrappingModes.Normal;
        menu.infoPaddingTop = 125f;
        menu.infoPaddingBottom = 60f;
        menu.infoMinHeight = 360f;
        menu.infoMaxHeight = 1300f;

        // ---------------------------------------------------------------- CONTROLS SCREEN
        RectTransform controls = UI("Controls Screen", cover);
        Stretch(controls);
        menu.controlsScreen = controls.gameObject;

        RectTransform controlsBox = UI("Controls Box", controls, typeof(Image));
        Place(controlsBox, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1161f, 880f));
        controlsBox.localScale = Vector3.one * 1.05f;
        BoxImage(controlsBox, box);
        menu.controlsTitle = Text("Controls Title", controlsBox, buttonFont, 50, Gold, TextAlignmentOptions.Center, "Keyboard & Mouse");
        Place(menu.controlsTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(900f, 70f));
        menu.controlsText = Text("Controls Text", controlsBox, textFont, 32, Color.white, TextAlignmentOptions.TopLeft, "");
        Stretch(menu.controlsText.rectTransform, 150f, 110f, 150f, 190f);
        menu.controlsText.enableAutoSizing = true;
        menu.controlsText.fontSizeMin = 18f;
        menu.controlsText.fontSizeMax = 32f;
        menu.controlsFooter = Text("Controls Footer", controlsBox, textFont, 26, new Color(0.85f, 0.8f, 0.68f), TextAlignmentOptions.Center, "");
        Place(menu.controlsFooter.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1000f, 50f));
        menu.controlsPreviousPageButton = ArrowButton("Previous Page", controlsBox, "<", buttonFont, new Vector2(0f, 0.5f), new Vector2(60f, -20f));
        menu.controlsNextPageButton = ArrowButton("Next Page", controlsBox, ">", buttonFont, new Vector2(1f, 0.5f), new Vector2(-60f, -20f));

        // BACK button (bottom right), the inventory's BACK art.
        RectTransform backRect = UI("Back Button", controls, typeof(Image), typeof(Button));
        Image backImage = backRect.GetComponent<Image>();
        backImage.sprite = back;
        backImage.preserveAspect = true;
        Vector2 backSize = back != null ? back.rect.size : new Vector2(273f, 139f);
        backRect.anchorMin = backRect.anchorMax = backRect.pivot = new Vector2(1f, 0f);
        backRect.anchoredPosition = new Vector2(-50f, 40f);
        backRect.sizeDelta = backSize;
        if (back == null) Text("Label", backRect, buttonFont, 40, Gold, TextAlignmentOptions.Center, "BACK");
        menu.controlsBackButton = backRect.GetComponent<Button>();
        controls.gameObject.SetActive(false);

        // ---------------------------------------------------------------- YES / NO BOX
        RectTransform confirm = UI("Confirm Screen", cover, typeof(Image));
        Stretch(confirm);
        confirm.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.5f); // dims the menu and blocks clicks on it
        menu.confirmScreen = confirm.gameObject;

        RectTransform confirmBox = UI("Confirm Box", confirm, typeof(Image));
        Place(confirmBox, new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(1161f, 380f));
        confirmBox.localScale = Vector3.one * 0.9f;
        BoxImage(confirmBox, box);
        menu.confirmText = Text("Confirm Text", confirmBox, textFont, 40, Color.white, TextAlignmentOptions.Center, "Are you sure?");
        Stretch(menu.confirmText.rectTransform, 90f, 50f, 90f, 120f);

        RectTransform confirmColumn = UI("Confirm Buttons", confirm, typeof(VerticalLayoutGroup));
        Place(confirmColumn, new Vector2(0.5f, 0.5f), new Vector2(0f, -190f), new Vector2(560f, 300f));
        VerticalLayoutGroup confirmLayout = confirmColumn.GetComponent<VerticalLayoutGroup>();
        confirmLayout.childAlignment = TextAnchor.MiddleCenter;
        confirmLayout.spacing = 22f;
        confirmLayout.childControlWidth = confirmLayout.childControlHeight = false;
        confirmLayout.childForceExpandWidth = confirmLayout.childForceExpandHeight = false;
        menu.confirmYesButton = MenuButton("Yes", confirmColumn, blank, buttonFont);
        menu.confirmNoButton = MenuButton("No", confirmColumn, blank, buttonFont);
        MenuNavigator confirmNav = confirmColumn.gameObject.AddComponent<MenuNavigator>();
        confirmNav.buttons = new System.Collections.Generic.List<Button> { menu.confirmYesButton, menu.confirmNoButton };
        confirmNav.startButton = 1; // start on No, so a quick double-press can't overwrite or restart by accident
        confirmNav.glowSprite = glow;
        menu.confirmButtons = confirmNav;
        confirm.gameObject.SetActive(false);

        menu.objectiveDatabase = ObjectiveDatabase.LoadDefault();
        cover.gameObject.SetActive(false); // hidden until Pause is pressed
        return root;
    }

    // =============================================================================================
    // MAIN MENU
    // =============================================================================================
    [MenuItem("Tools/Main Menu/Set Up Keyboard And Controller Menu")]
    private static void SetUpMainMenu()
    {
        controllerMenu menu = Object.FindAnyObjectByType<controllerMenu>(FindObjectsInactive.Include);
        GameObject start = FindInScene("buttonStart");
        if (menu == null || start == null)
        {
            EditorUtility.DisplayDialog("Main Menu", "Open the mainMenu scene first (no controllerMenu or buttonStart found).", "OK");
            return;
        }
        Sprite blank = LoadSprite(BlankButtonPath);
        Sprite glow = LoadSprite(GlowPath);
        TMP_FontAsset buttonFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ButtonFontPath);
        GameObject settings = FindInScene("buttonSettings");
        GameObject about = FindInScene("buttonAbout");

        // CONTINUE BUTTON: a copy of Start with the blank art and its own text, one step above Start.
        GameObject cont = FindInScene("buttonContinue");
        if (cont == null)
        {
            cont = Object.Instantiate(start, start.transform.parent);
            cont.name = "buttonContinue";
            Undo.RegisterCreatedObjectUndo(cont, "Add Continue Button");
            RectTransform startRect = (RectTransform)start.transform;
            float step = settings != null ? startRect.anchoredPosition.y - ((RectTransform)settings.transform).anchoredPosition.y : 150f;
            ((RectTransform)cont.transform).anchoredPosition = startRect.anchoredPosition + new Vector2(0f, step);
            cont.transform.SetSiblingIndex(start.transform.GetSiblingIndex());
        }
        Undo.RecordObject(cont.GetComponent<Image>(), "Set Up Continue Button");
        cont.GetComponent<Image>().sprite = blank;
        Button contButton = cont.GetComponent<Button>();
        Undo.RecordObject(contButton, "Set Up Continue Button");
        while (contButton.onClick.GetPersistentEventCount() > 0) UnityEventTools.RemovePersistentListener(contButton.onClick, 0);
        UnityEventTools.AddPersistentListener(contButton.onClick, menu.ContinueGame);
        TextMeshProUGUI label = cont.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label == null) label = Text("Text (TMP)", cont.transform, buttonFont, 60, Gold, TextAlignmentOptions.Center, "");
        Undo.RecordObject(label, "Set Up Continue Button");
        label.text = "CONTINUE";
        if (buttonFont != null) label.font = buttonFont;
        label.fontSize = 60;
        label.color = Gold;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        Stretch(label.rectTransform, 30f, 8f, 30f, 8f);
        Undo.RecordObject(menu, "Set Up Continue Button");
        menu.continueButton = cont;

        // NAVIGATION on the main buttons (on the Canvas).
        Canvas canvas = start.GetComponentInParent<Canvas>();
        // (Not "??": in the editor a missing component can come back as a fake null that "??" doesn't see as null.)
        MenuNavigator nav = canvas.GetComponent<MenuNavigator>();
        if (nav == null) nav = Undo.AddComponent<MenuNavigator>(canvas.gameObject);
        Undo.RecordObject(nav, "Set Up Main Menu Navigation");
        nav.buttons = new[] { cont, start, settings, about }.Where(g => g != null).Select(g => g.GetComponent<Button>()).ToList();
        nav.glowSprite = glow;
        nav.startOnFirstButton = true; // Continue if there's a save (it's hidden otherwise), else Start

        // NAVIGATION on the About and Settings panels: their Close button, and Back closes the panel.
        SetUpPanel(menu.panelAbout, glow, menu.CloseAbout);
        SetUpPanel(menu.panelSettings, glow, menu.CloseSettings);

        EnsureEventSystem();
        EditorSceneManager.MarkSceneDirty(start.scene);
        Debug.Log("Main Menu: Continue button and keyboard/controller navigation set up. Save the scene (Ctrl/Cmd + S).", cont);
    }

    private static void SetUpPanel(GameObject panel, Sprite glow, UnityEngine.Events.UnityAction close)
    {
        if (panel == null) return;
        Button[] buttons = panel.GetComponentsInChildren<Button>(true);
        if (buttons.Length == 0) return;
        MenuNavigator nav = panel.GetComponent<MenuNavigator>();
        if (nav == null) nav = Undo.AddComponent<MenuNavigator>(panel);
        Undo.RecordObject(nav, "Set Up Panel Navigation");
        nav.buttons = buttons.ToList();
        nav.glowSprite = glow;
        while (nav.onBack.GetPersistentEventCount() > 0) UnityEventTools.RemovePersistentListener(nav.onBack, 0);
        UnityEventTools.AddPersistentListener(nav.onBack, close);
    }

    // =============================================================================================
    // SAVE FILE TOOLS
    // =============================================================================================
    [MenuItem("Tools/Save System/Show Save File")]
    private static void ShowSaveFile()
    {
        Directory.CreateDirectory(Application.persistentDataPath);
        EditorUtility.RevealInFinder(SaveSystem.HasSave ? SaveSystem.SavePath : Application.persistentDataPath);
    }

    [MenuItem("Tools/Save System/Delete Save File")]
    private static void DeleteSaveFile()
    {
        if (!SaveSystem.HasSave) { Debug.Log("Save System: there's no save file (" + SaveSystem.SavePath + ")."); return; }
        if (!EditorUtility.DisplayDialog("Delete Save File", "Delete " + SaveSystem.SavePath + "?", "Delete", "Cancel")) return;
        SaveSystem.DeleteSave();
        Debug.Log("Save System: save file deleted.");
    }

    // =============================================================================================
    // HELPERS
    // =============================================================================================

    // Loads a sprite, first making sure the image is imported as a Sprite (new images come in as plain textures).
    private static Sprite LoadSprite(string path)
    {
        if (AssetImporter.GetAtPath(path) is TextureImporter importer && importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
        if (sprite == null) Debug.LogWarning("Menu Setup: no sprite found at " + path);
        return sprite;
    }

    // The font the dialogue uses (from the DialogueUI in the open scene), so the pause menu text matches it.
    private static TMP_FontAsset DialogueFont()
    {
        DialogueUI dialogue = Object.FindAnyObjectByType<DialogueUI>(FindObjectsInactive.Include);
        return dialogue != null && dialogue.bodyText != null ? dialogue.bodyText.font : null;
    }

    private static GameObject FindInScene(string name) =>
        Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(t => t.name == name && t.gameObject.scene.IsValid()).Select(t => t.gameObject).FirstOrDefault();

    private static void EnsureEventSystem()
    {
        if (Object.FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include) != null) return;
        GameObject events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        Undo.RegisterCreatedObjectUndo(events, "Add EventSystem");
        Debug.Log("Menu Setup: added an EventSystem (needed for clicking UI).");
    }

    private static RectTransform UI(string name, Transform parent, params System.Type[] components)
    {
        GameObject go = new GameObject(name, new[] { typeof(RectTransform) }.Concat(components).ToArray());
        go.layer = LayerMask.NameToLayer("UI");
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static TextMeshProUGUI Text(string name, Transform parent, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align, string text)
    {
        TextMeshProUGUI label = UI(name, parent, typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        if (font != null) label.font = font;
        label.fontSize = size;
        label.color = color;
        label.alignment = align;
        label.text = text;
        label.raycastTarget = false;
        return label;
    }

    // The dialogue box art, 9-sliced so it can grow taller without stretching the frame or the fan.
    private static void BoxImage(RectTransform rect, Sprite sprite)
    {
        Image image = rect.GetComponent<Image>();
        image.sprite = sprite;
        image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        if (sprite == null) image.color = new Color(0.07f, 0.07f, 0.07f, 0.95f);
    }

    // A menu button: the blank button art with gold text. Slightly brighter when highlighted, greyed out when unavailable.
    private static Button MenuButton(string text, Transform parent, Sprite sprite, TMP_FontAsset font)
    {
        RectTransform rect = UI(text + " Button", parent, typeof(Image), typeof(Button));
        rect.sizeDelta = new Vector2(475f, 129f);
        Image image = rect.GetComponent<Image>();
        image.sprite = sprite;
        if (sprite == null) image.color = new Color(0.45f, 0.12f, 0.12f);
        Button button = rect.GetComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.95f, 0.85f);
        colors.selectedColor = new Color(1f, 0.95f, 0.85f);
        colors.pressedColor = new Color(0.8f, 0.75f, 0.7f);
        colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.7f);
        button.colors = colors;
        TextMeshProUGUI label = Text("Label", rect, font, 54, Gold, TextAlignmentOptions.Center, text.ToUpperInvariant());
        Stretch(label.rectTransform, 30f, 8f, 30f, 8f);
        return button;
    }

    private static Button ArrowButton(string name, Transform parent, string arrow, TMP_FontAsset font, Vector2 anchor, Vector2 position)
    {
        RectTransform rect = UI(name, parent, typeof(Image), typeof(Button));
        Place(rect, anchor, position, new Vector2(80f, 120f));
        rect.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f); // invisible, but still clickable
        TextMeshProUGUI label = Text("Arrow", rect, font, 90, Gold, TextAlignmentOptions.Center, arrow);
        Stretch(label.rectTransform);
        Button button = rect.GetComponent<Button>();
        button.targetGraphic = label; // the arrow itself dims when there's no page that way
        return button;
    }
}
