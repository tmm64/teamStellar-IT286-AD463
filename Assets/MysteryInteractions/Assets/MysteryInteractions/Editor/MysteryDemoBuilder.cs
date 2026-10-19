using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace Stellar.Mystery.Editor
{
    public static class MysteryDemoBuilder
    {
        private const string Folder = "Assets/MysteryInteractions/GeneratedDemo";

        [MenuItem("Tools/Stellar/Create Mystery Demo")]
        public static void CreateDemo()
        {
            if (AssetDatabase.IsValidFolder(Folder))
            {
                EditorUtility.DisplayDialog("Demo already exists", "Open GeneratedDemo/MysteryDemo.unity. To generate a fresh copy, move the existing GeneratedDemo folder first.", "OK");
                return;
            }
            if (TMP_Settings.defaultFontAsset == null)
            {
                EditorUtility.DisplayDialog("TextMeshPro setup", "First choose Window > TextMeshPro > Import TMP Essential Resources, then run this menu again.", "OK");
                return;
            }
            var inventoryPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/InventoryCanvas.prefab");
            if (inventoryPrefab == null)
            {
                EditorUtility.DisplayDialog("Inventory prefab missing", "This add-on expects the team's Assets/Prefabs/InventoryCanvas.prefab.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AssetDatabase.CreateFolder("Assets/MysteryInteractions", "GeneratedDemo");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var keyAsset = ScriptableObject.CreateInstance<MysteryItem>();
            keyAsset.id = "demo-brass-key";
            keyAsset.displayName = "Brass key";
            keyAsset.description = "A small key revealed by the note. It fits the chest.";
            AssetDatabase.CreateAsset(keyAsset, Folder + "/BrassKey.asset");

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.transform.position = new Vector3(0, -0.25f, 2);
            floor.transform.localScale = new Vector3(12, 0.5f, 12);
            var light = new GameObject("Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.4f;
            light.transform.rotation = Quaternion.Euler(50, -30, 0);
            RenderSettings.ambientLight = Color.gray;

            var player = new GameObject("Demo Player", typeof(CharacterController));
            player.transform.position = new Vector3(0, 0.05f, -1);
            var controller = player.GetComponent<CharacterController>();
            controller.height = 1.8f;
            controller.center = new Vector3(0, 0.9f, 0);
            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.SetParent(player.transform, false);
            camera.transform.localPosition = new Vector3(0, 1.6f, 0);
            var walker = player.AddComponent<MysteryDemoWalker>();
            walker.view = camera.transform;

            var canvasObject = new GameObject("Mystery UI", typeof(Canvas), typeof(CanvasScaler));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            Text(canvas.transform, "Controls", "WASD move • Mouse look • F inspect / continue • E inventory • Esc release mouse", new Vector2(.04f, .91f), new Vector2(.96f, .99f), 22);
            var prompt = Text(canvas.transform, "Prompt", "", new Vector2(.1f, .32f), new Vector2(.9f, .4f), 26);
            prompt.alignment = TextAlignmentOptions.Center;
            var crosshair = Text(canvas.transform, "Crosshair", "+", new Vector2(.49f, .48f), new Vector2(.51f, .52f), 22);
            crosshair.alignment = TextAlignmentOptions.Center;
            var panel = new GameObject("Dialogue Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(canvas.transform, false);
            Rect(panel.GetComponent<RectTransform>(), new Vector2(.08f, .05f), new Vector2(.92f, .29f));
            panel.GetComponent<Image>().color = new Color(.025f, .04f, .07f, .97f);
            var body = Text(panel.transform, "Dialogue Text", "", new Vector2(.04f, .12f), new Vector2(.96f, .9f), 26);
            var dialogue = canvasObject.AddComponent<MysteryDialogue>();
            dialogue.panel = panel;
            dialogue.bodyText = body;
            dialogue.pauseWhileReading = new Behaviour[] { walker };
            panel.SetActive(false);
            var interactor = player.AddComponent<MysteryInteractor>();
            interactor.playerCamera = camera;
            interactor.dialogue = dialogue;
            interactor.promptText = prompt;
            interactor.reach = 3.5f;

            var inventoryObject = (GameObject)PrefabUtility.InstantiatePrefab(inventoryPrefab);
            var inventory = inventoryObject.GetComponent<Inventory>();
            var list = Text(inventory.inventoryMenu.transform, "Collected Clues", "", new Vector2(.1f, .15f), new Vector2(.9f, .75f), 24);
            var inventoryView = list.gameObject.AddComponent<MysteryInventoryView>();
            inventoryView.itemList = list;

            var note = Object("Note", new Vector3(-1.5f, 1, 2), new Vector3(.8f, .15f, .5f));
            note.eventId = "demo-read-note";
            note.prompt = "Read the note";
            note.dialogueLines = new[] { "The note reads: 'The key waits where the past touches the present.'", "As you finish reading, something glints beside the note." };
            note.flagsToSet = new[] { "demo-note-read" };
            var key = Object("Key", new Vector3(0, 1, 2), new Vector3(.4f, .2f, .2f));
            key.eventId = "demo-collect-key";
            key.prompt = "Take the brass key";
            key.dialogueLines = new[] { "A brass key. This might open the chest." };
            key.itemToCollect = keyAsset;
            key.hideAfterCompletion = true;
            key.flagsToSet = new[] { "demo-key-collected" };
            key.gameObject.SetActive(false);
            var gate = new GameObject("Key Reveal Controller (keep active)").AddComponent<MysteryObjectGate>();
            gate.target = key.gameObject;
            gate.requiredFlags = new[] { "demo-note-read" };
            gate.hideWhenEventComplete = key.eventId;

            var chest = Object("Chest", new Vector3(1.5f, .65f, 2), new Vector3(1, 1.3f, .8f));
            chest.eventId = "demo-open-chest";
            chest.prompt = "Unlock the chest";
            chest.requiredItems = new[] { keyAsset };
            chest.lockedLines = new[] { "The chest is locked. There must be a key nearby." };
            chest.dialogueLines = new[] { "The brass key turns in the lock.", "Inside is a photograph of the observatory. Your next destination is clear." };
            chest.flagsToSet = new[] { "demo-chest-open" };
            chest.hideAfterCompletion = true;
            var reward = Object("Photograph", new Vector3(1.5f, .65f, 2), new Vector3(.65f, .08f, .4f));
            reward.eventId = "demo-inspect-photo";
            reward.prompt = "Inspect the photograph";
            reward.onceOnly = false;
            reward.dialogueLines = new[] { "The observatory, thirty years ago. Someone has circled the east window." };
            reward.gameObject.SetActive(false);
            var rewardGate = new GameObject("Photograph Reveal Controller").AddComponent<MysteryObjectGate>();
            rewardGate.target = reward.gameObject;
            rewardGate.requiredFlags = new[] { "demo-chest-open" };

            EditorSceneManager.SaveScene(scene, Folder + "/MysteryDemo.unity");
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = note.gameObject;
            Debug.Log("Mystery demo created. Press Play, inspect the note with F, collect the key, then unlock the chest.");
        }

        private static MysteryInteractable Object(string name, Vector3 position, Vector3 scale)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.position = position;
            obj.transform.localScale = scale;
            return obj.AddComponent<MysteryInteractable>();
        }

        private static TextMeshProUGUI Text(Transform parent, string name, string value, Vector2 min, Vector2 max, float size)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            Rect(obj.GetComponent<RectTransform>(), min, max);
            var text = obj.GetComponent<TextMeshProUGUI>();
            text.font = TMP_Settings.defaultFontAsset;
            text.text = value;
            text.fontSize = size;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        private static void Rect(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
