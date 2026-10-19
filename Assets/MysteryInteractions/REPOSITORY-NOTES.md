# What to know about the repository

Read-only inspection of `tmm64/teamStellar-IT286-AD463`, branch `main`, commit `5eb44f881a4add0745fb87f14d721d95d2ae5276`, on October 14, 2026. No commits, pushes, pull requests, or GitHub changes were made. The inspected checkout remains unchanged.

| Existing project detail | What it means for this add-on |
|---|---|
| `ProjectSettings/ProjectVersion.txt` specifies 6000.6.2f1 | It matches the editor version you supplied. |
| `Packages/manifest.json` includes Input System 1.20.0 and uGUI 2.6.0 | Use the new Input System and the existing TMP/uGUI UI stack. No additional third-party package is required. |
| Active Input Handling is set to the new Input System | Tutorials using only `Input.GetKeyDown` are not a good match for this project's settings. |
| `InputSystem_Actions.inputactions` maps both Interact and Inventory to E | This add-on uses F and leaves the input asset unchanged. |
| `Inventory.cs` exposes `Inventory.Instance`, `items`, and `inventoryMenu` | The bridge uses these existing public members instead of introducing a competing inventory manager. |
| The inventory calls `DontDestroyOnLoad` | Collected records can survive scene changes when stored as children of its root. |
| `Item.cs` and `Inventory.updateInventory` contain placeholder methods | There is no finished item-collection API to call yet. The bridge is a small integration layer the team can later replace with its finished API. |
| `Chronolocket.cs` switches build indices 1 and 2 | Add its component to Pause While Reading. Do not insert the demo into the scene list in a way that shifts these existing indices. |
| `Player.prefab` includes movement, mouse look, and Chronolocket | Keep this player in your real scene and add only the interactor component. The generated demo uses a separate controller. |

## Existing issues to discuss with the team

These were observed in source; they were **not changed**.

- `Assets/Scripts/player_Movement.cs` declares `public class mouse_Control`. The MonoBehaviour name and filename do not match. If Unity cannot attach or resolve this component, align them. Renaming the file **inside Unity** to `mouse_Control.cs` preserves its `.meta` identity; verify the existing Player prefab afterward.
- Movement looks for an action named `Run`, while the action asset defines `Sprint`. The run-speed code is currently commented out. Before enabling it, use the actual action name.
- `Inventory.cs` imports `NUnit.Framework` even though it uses no NUnit types. This unnecessary runtime dependency can complicate a player build if NUnit is excluded. The team can remove that unused import as a separate cleanup.
- `Inventory.Start` assumes `Inventory` exists in the configured project-wide input actions and that `inventoryMenu` is assigned. Keep the supplied prefab and existing input configuration; check those references if you see a null-reference error.
- The movement script subscribes to `Jump.started` without unsubscribing. Disabling a component does not unsubscribe such callbacks; pause currently stops its Update movement, but jump input can still set its internal flag. If unexpected jumping occurs after reading or on scene changes, the team should pair subscription/unsubscription and ignore input while paused.

These observations do not establish that the entire project is broken. The provided source compiles with the installed libraries; prefab attachment, imports, package resolution, and runtime behavior still need Editor verification.

## File map

| New script | Responsibility |
|---|---|
| `MysteryInteractor` | Detects the looked-at object, displays a prompt, handles F/gamepad north. |
| `MysteryDialogue` | Shows pages and pauses/restores selected behaviours. |
| `MysteryInteractable` | Stores each object's requirements, text, rewards, and completion event. |
| `MysteryProgress` | Keeps flags and completed event IDs across scenes for this session. |
| `MysteryObjectGate` | Shows/hides a scene object from progress flags and completion state. |
| `MysteryItem` | An Inspector-editable ScriptableObject containing stable item metadata. |
| `MysteryInventoryEntry` | Stores metadata on persistent Item records; includes the inventory bridge. |
| `MysteryInventoryView` | Displays collected mystery items inside the existing inventory menu. |
| `MysteryDemoWalker` | Keyboard/mouse movement used only in the example. |
| `MysteryDemoBuilder` | Editor menu that creates the example scene and key asset locally. |

All new gameplay classes are in the `Stellar.Mystery` namespace. Existing `Inventory` and `Item` classes remain in their original namespace. Keep the new scripts in the default assembly for now; a separate assembly definition cannot directly depend on the project's default `Assembly-CSharp` inventory classes.

When the team later commits accepted files, include Unity-generated `.meta` files so scene references remain stable across machines. This delivery makes no repository changes on your behalf.
