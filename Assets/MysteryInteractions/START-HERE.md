# Mystery interactions for teamStellar

This add-on was written for your repository's Unity **6000.6.2f1** project. It adds first-person interactions, multi-page textboxes, clue requirements, object reveals, and item collection through your existing inventory.

**GitHub was left unchanged.** This folder contains new files only. It does not replace your team's scripts, input settings, scenes, or prefabs. Copying it into your local project changes that local project; committing and pushing remain your decision.

## Try the example first

1. Extract the ZIP. Open your team's local project with Unity 6000.6.2f1.
2. Copy the supplied `Assets/MysteryInteractions` folder into the project's `Assets` folder. Keep the `Runtime` and `Editor` subfolders intact. Unity will generate `.meta` files.
3. Wait for compilation. If Unity reports errors, fix the **first red Console error** before continuing. See `REPOSITORY-NOTES.md` for existing project details.
4. If TextMeshPro essential resources are not imported, choose **Window > TextMeshPro > Import TMP Essential Resources**.
5. Choose **Tools > Stellar > Create Mystery Demo**. Save your current scene if prompted. The tool creates and opens a separate example scene in `Assets/MysteryInteractions/GeneratedDemo`; it also creates a BrassKey item asset there.
6. Press **Play**, click the Game view, and look slightly down at the objects in front of you. Use **WASD** to move, the mouse to look, **F** to interact/advance text, and **E** to open/close the existing inventory. **Esc** releases the mouse; click the Game view to capture it again.

Try the chest on the right before finding the key. It should say it is locked. Read the note on the left, finish both pages with F, and a small key appears in the middle. Inspect the key and finish its textbox to collect it. Press E to see it in the inventory. Close the inventory, inspect the chest, and finish its text to reveal a photograph.

The demo uses simple cubes as placeholders and its own small movement script. Its purpose is to show the event sequence and Inspector settings. Your real scenes can keep the team's player controls.

The generator will not overwrite an existing `GeneratedDemo` folder. To use the existing demo, open its scene. To regenerate it, move the old folder first. The tool does not add the example scene to your build scene list.

## How the event system works

The player looks at an object and presses F. A ray from the center of the camera checks the nearest solid collider within reach. A `MysteryInteractable` on that collider's object or a parent opens the textbox.

Each F press advances one page. **Finishing the last page** awards the item, records the event, and sets any named flags. A flag is simply a remembered fact such as `note-read`. Objects with a `MysteryObjectGate` become visible when their required flags are set.

Example: `Read note → set note-read → reveal key → collect key → unlock chest`.

If a requirement is missing, the interaction displays its locked message and gives no reward. If the dialogue is disabled before it finishes, the event is cancelled. One-time events cannot award twice. Repeatable interactions are supported by clearing **Once Only**.

## Add the system to your own scene

The fastest start is to inspect the generated example and copy its **Mystery UI** into a test version of your own scene. Then connect your existing player as described below.

### 1. Set up textboxes

Create a screen-space Canvas named `Mystery UI`. Create a **child Panel**, and add **UI > Text - TextMeshPro** inside the panel for the textbox body. Add a second TMP text object directly under the Canvas for the interaction prompt. Position the prompt above the dialogue panel so both are readable. A small centered crosshair also helps aiming.

Add `MysteryDialogue` to the **Canvas**, not the child panel. Assign:

| Inspector field | What to drag into it |
|---|---|
| Panel | The child textbox panel |
| Body Text | The TMP text inside that panel |
| Pause While Reading | The player's movement, mouse-look, and Chronolocket components |

Use the component headers in the Inspector to drag specific components into the pause list. Do not add `MysteryDialogue` or `MysteryInteractor`. The inventory component is paused automatically while a textbox is open.

Keep the Canvas and dialogue component active. The script controls the child panel's visibility. It restores only the listed behaviours that were enabled before reading. It does not pause the entire game or change `Time.timeScale`.

### 2. Connect the player

Add `MysteryInteractor` to the existing Player object. Assign **Player Camera**, **Dialogue**, and **Prompt Text**. Start with **Reach = 3**.

Keep **Raycast Layers = Everything** initially. If the player's own collider blocks the view, place the player on a dedicated layer and exclude only that layer. Include walls and furniture: excluding walls would allow interactions through them. Interactable objects need an enabled **3D collider** with **Is Trigger off**. This add-on is for the repository's 3D first-person setup.

Use **F** for interactions. Your existing input asset maps **E** to both Interact and Inventory, so this add-on owns a separate F action without editing that asset. Gamepad north also advances/interacts; the demo's movement remains keyboard and mouse only. If you change the binding, change **Control Label** to match. Do not set it to E unless your team first resolves the inventory binding conflict.

### 3. Add inventory display

Keep the team's **InventoryCanvas** prefab in the starting scene, as a root object. It already survives scene changes. Add a new TMP text inside its `inventoryMenu` child, attach `MysteryInventoryView` to that text object, and assign **Item List** to the text component. Give it enough space for names and descriptions; this starter uses a simple text list, not a scrolling slot grid.

The new bridge adds actual `Item` components to the existing `Inventory.Instance.items` list. Each item record is stored underneath the persistent inventory root, independently of the world object. This lets the world pickup disappear without destroying its inventory record. Existing inventory entries without new item metadata are left alone and are not displayed by this view.

### 4. Create a clue

Add `MysteryInteractable` to an object with a collider. Enter an **Event Id**, for example `study-read-letter`, and a **Prompt**, such as `Read the letter`. Expand **Dialogue Lines**, set the array size, and enter one textbox page per element.

Use a unique Event Id for each logical event. A new component gets an automatic ID, but **duplicating a GameObject copies the ID**: change it on duplicates. Reuse the same ID across scenes only when they represent the same event.

Set **Flags To Set** to an array containing `letter-read`. Leave **Once Only** checked. Leave **Hide After Completion** unchecked if the letter should remain visible after reading; it will stop offering interaction.

Array fields labeled Size accept the number of entries. Empty requirement arrays mean the interaction is available immediately. All entries in a requirement array must be satisfied. Flag names and item IDs are case-sensitive; avoid blank entries.

### 5. Reveal another object

Create the object to reveal and initially deactivate it using its checkbox at the top of the Inspector. Create a separate, active empty GameObject named `Letter Reveal Controller`. Add `MysteryObjectGate` to that controller. Assign the hidden object to **Target**, and put `letter-read` in **Required Flags**.

**The gate controller must stay active and outside its target hierarchy.** An inactive object cannot run the code that reveals itself. The target's other parents must also be active. Unity's activation behavior is documented in [GameObject.SetActive](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/GameObject.SetActive.html).

For a revealed pickup, also set **Hide When Event Complete** on the gate to the pickup's Event Id. This prevents a later flag change or scene revisit from revealing an already collected item.

### 6. Make an item collectible

In the Project window, choose **Create > Stellar > Mystery Item**. Name the asset, enter a unique **Id** such as `study-brass-key`, and supply its display name and description. Use one shared asset for each logical item.

On the pickup's `MysteryInteractable`, assign that asset to **Item To Collect**, keep **Once Only** enabled, and enable **Hide After Completion**. The item is awarded after the final textbox page. A missing inventory or empty item ID prevents collection and produces a Console message rather than silently removing the pickup.

On a locked chest, put that same asset in **Required Items**. Enter its **Locked Lines** and successful **Dialogue Lines**. Required items are checked, **not consumed**. This starter represents unique clue items, not stacks or quantities.

For a more involved puzzle, its solving script can call:

```csharp
Stellar.Mystery.MysteryProgress.Current.SetFlag("observatory-puzzle-solved");
```

Use that string in another object's Required Flags. The **On Completed** UnityEvent can also call a public method on a door, animation controller, sound player, or your own puzzle script. Custom callbacks fire when the interaction finishes; they are not automatically replayed after scene reload. Use gates for visibility that must be reconstructed on revisits.

## Check it in Play Mode

1. Inspect the chest first: locked text appears and no progress is awarded.
2. Read only the first note page: the key remains hidden. Finish the note: the key appears.
3. Collect the key: it disappears only after finishing its text and appears once in the E inventory list.
4. Hold or rapidly press F: no duplicate item is awarded; advancing a final page does not activate another object on the same frame.
5. Put a solid cube wall between the player and a clue: it cannot be interacted with through that wall. Move beyond Reach: the prompt disappears.
6. While reading, movement/look and Chronolocket components in the pause list stop updating. Closing the textbox restores them. Pressing E while reading should not open the inventory.
7. In your real scene pair, collect an item, switch scenes, and return. The item should remain in inventory; completed pickups stay hidden. Set up the UI and gates in each scene, using matching IDs for the same logical event.
8. Stop and restart Play Mode with normal domain/scene reload enabled: progress resets. Restarting the application also resets it.

## Scope and verification

The ten new C# files were compiler-checked alongside all five original gameplay scripts against the installed Unity 6000.6.2f1 managed libraries and bundled Input System, TextMeshPro, and uGUI libraries. There were no errors; warnings were limited to unused fields in the original movement code.

The Unity Editor background launch was blocked during asset-database/shared-memory initialization in this environment. **Play Mode, generated-scene appearance, package import, and a player build have not been verified.** Run the checklist above before integrating the system into the main game. The compiler check is not a substitute for an Editor import and play test.

Progress and inventory survive scene changes within a running session using the existing inventory persistence and a new progress object. They are **not saved to disk**. The persistence mechanism follows [Unity's DontDestroyOnLoad behavior](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Object.DontDestroyOnLoad.html). Save/load, item consumption, branching conversations, localization, inventory scrolling, and multiplayer are outside this starter's scope. The input code uses [Input System actions](https://docs.unity3d.com/Packages/com.unity.inputsystem@1.20/manual/Actions.html).

Use the default Enter Play Mode reload settings during initial testing. The original inventory singleton and input subscriptions were not rewritten for custom reload settings.
