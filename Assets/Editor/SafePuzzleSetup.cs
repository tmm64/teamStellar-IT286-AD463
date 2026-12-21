/*
 * ====================================================================================================
 * SafePuzzleSetup.cs  (Editor tool: Tools > Story > Set Up Safe Puzzle)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant), then edited, updated and iterated
 *    on with Claude Code over several rounds of testing and feedback.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Sets up the safe (NewSafe 1) for the SafeLockPuzzle in one step. Select the safe and run it; choose Present (can
 *  be opened) or Past (stays locked).
 *
 * FEATURES
 *  - Adds StoryInteractable + SafeLockPuzzle to the safe and assigns the door (the part named "safe door").
 *  - Adds a BoxCollider to the door so the player can aim at the safe (it swings out of the way when opened).
 *  - Present: creates 'Safe Contents' in the empty space inside the safe body (pCube7), set up like the Reception Notes
 *    (BoxCollider, StoryInteractable that hides once picked up, particleShine). It's hidden until the safe opens.
 *  - Past: unticks Can Be Opened Here so the safe only says it's locked.
 *  - Repairs an earlier setup that wrongly treated pCube7 (the body) as the item.
 *  - Repairs an earlier setup that used the wrong door part (polySurface44): the door swing and the aim BoxCollider
 *    are moved to "safe door", and the BoxCollider this tool had added to polySurface44 is removed.  [Claude Code]
 *  - Keeps anything that already exists, so it's safe to run again. Everything is one undo step.
 *
 * HOW TO ADD ONTO IT
 *  - If the model is renamed, change DoorName / BodyName at the top (names are matched ignoring upper/lower case).
 *  - To set up more on the contents (e.g. a default item), add it in SetUpContents() where the StoryInteractable is created.
 *  - To change the default dialogue, edit the lines in SetUp() (safe) and SetUpContents() (contents), or just edit them in the Inspector afterwards.
 * ====================================================================================================
 */

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/**
 * Tools → Story → Set Up Safe Puzzle: select the safe (e.g. "NewSafe 1", or anything inside it) and run.
 *  - Adds SafeLockPuzzle + StoryInteractable to the safe, with the door ("safe door") assigned.
 *  - Adds a BoxCollider to the door so the player can aim at the safe (it swings away when opened).
 *  - Present: creates "Safe Contents" in the empty space inside the safe body (pCube7, which stays visible), set up
 *    like the Reception Notes (BoxCollider, StoryInteractable that hides after pickup, particleShine). It's hidden
 *    until the safe opens. Drop the item's model inside "Safe Contents".
 *  - Past: the code box is switched off (Can Be Opened Here unticked) and the safe just says it's locked.
 * Existing components are kept and only filled in where empty, so running it twice is safe. Everything is undoable.
 */
// Static editor class: only exists in the editor, never in the built game.
public static class SafePuzzleSetup
{
    // Names of the model parts this tool looks for inside the safe, and the particle prefab it adds.
    private const string DoorName = "safe door";          // the part that swings open (renamed by Peter in the model)
    private const string WrongDoorName = "polySurface44"; // the part an earlier version of this tool used by mistake
    private const string BodyName = "pCube7";
    private const string ContentsName = "Safe Contents";
    private const string ContentsEventId = "safe-contents";
    private const string ParticlePath = "Assets/Prefabs/particleShine.prefab";

    // MAIN STEP: find the safe root, its door and body; ask Present or Past; then add/fill the safe's components, the door
    // collider, and (Present only) the Safe Contents object. Shows a report of everything it did.
    [MenuItem("Tools/Story/Set Up Safe Puzzle")]
    private static void SetUp()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null) return;

        // The safe root: the object with SafeLockPuzzle already, else the outermost prefab/model root of the selection.
        SafeLockPuzzle existing = selected.GetComponentInParent<SafeLockPuzzle>();
        GameObject safe = existing != null ? existing.gameObject
            : (PrefabUtility.GetOutermostPrefabInstanceRoot(selected) ?? selected);

        Transform door = FindChild(safe.transform, DoorName);
        Transform body = FindChild(safe.transform, BodyName);
        if (door == null)
        {
            EditorUtility.DisplayDialog("Set Up Safe Puzzle",
                $"Couldn't find \"{DoorName}\" inside \"{safe.name}\". Select the safe model (e.g. NewSafe 1) and try again.", "OK");
            return;
        }

        // Ask Present or Past. The button order is swapped so the default button matches the scene's name.
        bool sceneLooksPast = safe.scene.name.ToLowerInvariant().Contains("past");
        int choice = EditorUtility.DisplayDialogComplex("Set Up Safe Puzzle",
            $"Setting up \"{safe.name}\" in scene \"{safe.scene.name}\".\n\n" +
            "Present: the player can enter the code and open it.\nPast: the safe stays locked.",
            sceneLooksPast ? "Past (locked)" : "Present (can open)", "Cancel",
            sceneLooksPast ? "Present (can open)" : "Past (locked)");
        if (choice == 1) return;
        bool past = (choice == 0) == sceneLooksPast;

        Undo.SetCurrentGroupName("Set Up Safe Puzzle");
        int group = Undo.GetCurrentGroup();
        List<string> report = new List<string>();

        // SAFE COMPONENTS: StoryInteractable must exist before SafeLockPuzzle because SafeLockPuzzle requires it.
        // Safe: StoryInteractable first (SafeLockPuzzle requires it).
        StoryInteractable story = safe.GetComponent<StoryInteractable>();
        bool newStory = story == null;
        // Default inspect lines, only written when the StoryInteractable is new (an existing one is never overwritten).
        if (newStory) story = Undo.AddComponent<StoryInteractable>(safe);
        SafeLockPuzzle puzzle = safe.GetComponent<SafeLockPuzzle>();
        if (puzzle == null) puzzle = Undo.AddComponent<SafeLockPuzzle>(safe);

        // WRONG DOOR REPAIR: an earlier setup pointed Door at another part (polySurface44). Take its aim collider off.
        Transform oldDoor = puzzle.door != null && puzzle.door != door ? puzzle.door
            : FindChild(safe.transform, WrongDoorName);
        if (oldDoor != null && oldDoor != door) RemoveAddedCollider(oldDoor, report);

        Undo.RecordObject(puzzle, "Set Up Safe Puzzle");
        puzzle.door = door;
        puzzle.canBeOpenedHere = !past;
        report.Add($"SafeLockPuzzle on \"{safe.name}\": door = {door.name}, " +
                   (past ? "Can Be Opened Here OFF (Past)." : "Can Be Opened Here ON (Present)."));

        if (newStory)
        {
            Undo.RecordObject(story, "Set Up Safe Puzzle");
            story.prompt = "Inspect Safe";
            story.lockedLines = new string[0];
            if (past)
            {
                story.eventId = "past-safe-locked";
                story.onceOnly = false;
                story.dialogueLines = new[] { "An old iron safe, locked tight. There's no way to get it open right now." };
            }
            else
            {
                story.eventId = "inspect-safe";
                story.onceOnly = true;
                story.dialogueLines = new[] { "An old iron safe. The dial is stuck fast to the door, but the lock inside still clicks when you work it." };
            }
            report.Add($"StoryInteractable on \"{safe.name}\": event \"{story.eventId}\" (edit its lines as you like).");
        }
        else report.Add($"Kept the existing StoryInteractable on \"{safe.name}\" (event \"{story.eventId}\").");

        // Aim target: a BoxCollider on the door. Unity sizes it to the door's own mesh; if the door is a group with the
        // mesh on its children instead, it's sized to fit around them.
        if (door.GetComponent<Collider>() == null)
        {
            BoxCollider box = Undo.AddComponent<BoxCollider>(door.gameObject);
            if (door.GetComponent<MeshFilter>() == null && TryLocalBounds(door, out Bounds local))
            {
                box.center = local.center;
                box.size = local.size;
            }
            report.Add($"Added a BoxCollider to \"{door.name}\" so the safe can be aimed at.");
        }

        // The body must stay visible: undo an earlier run of this tool that set the body up as the contents.
        if (body != null) UndoBodyAsContents(body.gameObject, puzzle, report);

        // Contents (Present only): a new object inside the body, set up like a Reception Note.
        if (!past)
        {
            GameObject contents = SetUpContents(safe.transform, body, report);
            Undo.RecordObject(puzzle, "Set Up Safe Puzzle");
            List<GameObject> reveal = (puzzle.revealObjects ?? new GameObject[0]).Where(g => g != null && g != contents).ToList();
            reveal.Add(contents);
            puzzle.revealObjects = reveal.ToArray();
        }

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(safe.scene);
        Selection.activeGameObject = safe;

        if (!past)
            report.Add("IMPORTANT: set the real combination in SafeLockPuzzle → Code (it starts as 10 - 20 - 30).");
        report.Add("Right-click SafeLockPuzzle → Preview Door Open or Closed to check the swing.");
        string message = string.Join("\n\n", report);
        Debug.Log($"Safe puzzle set up on \"{safe.name}\":\n{message}", safe);
        EditorUtility.DisplayDialog("Set Up Safe Puzzle", message, "OK");
    }

    // Greys out the menu item when nothing is selected.
    [MenuItem("Tools/Story/Set Up Safe Puzzle", true)]
    private static bool CanSetUp() => Selection.activeGameObject != null;

    // Creates (or reuses) "Safe Contents" at the centre of the safe body, with a collider, pickup and particles.
    // CONTENTS: creates (or reuses) 'Safe Contents' centred in the body, with a BoxCollider aim box, a pickup StoryInteractable
    // and particleShine, like the Reception Notes. SafeLockPuzzle hides it until the safe opens.
    private static GameObject SetUpContents(Transform safe, Transform body, List<string> report)
    {
        Transform existing = FindChild(safe, ContentsName);
        GameObject contents;
        if (existing != null)
        {
            contents = existing.gameObject;
            report.Add($"Kept the existing \"{ContentsName}\".");
        }
        else
        {
            contents = new GameObject(ContentsName);
            Undo.RegisterCreatedObjectUndo(contents, "Add Safe Contents");
            Undo.SetTransformParent(contents.transform, safe, "Add Safe Contents");
            Bounds world = default;
            bool hasBody = body != null && TryWorldBounds(body, out world);
            contents.transform.position = hasBody ? world.center : safe.position;
            contents.transform.rotation = safe.rotation;
            contents.transform.localScale = Vector3.one;

            // A box about half the size of the space inside the body (it's the aim spot; resize it to fit the item).
            BoxCollider box = Undo.AddComponent<BoxCollider>(contents);
            Vector3 lossy = contents.transform.lossyScale;
            float side = hasBody ? Mathf.Min(world.size.x, world.size.y, world.size.z) * 0.4f : 0.2f;
            box.size = new Vector3(side / Mathf.Max(1e-5f, Mathf.Abs(lossy.x)), side / Mathf.Max(1e-5f, Mathf.Abs(lossy.y)), side / Mathf.Max(1e-5f, Mathf.Abs(lossy.z)));
            report.Add($"Created \"{ContentsName}\" inside the safe" + (hasBody ? $" (centred in {body.name})" : "") +
                       ". Drag the item's model onto it as a child, then move it and resize its BoxCollider to fit.");
        }

        if (contents.GetComponent<Collider>() == null) Undo.AddComponent<BoxCollider>(contents);

        if (contents.GetComponent<StoryInteractable>() == null)
        {
            StoryInteractable item = Undo.AddComponent<StoryInteractable>(contents);
            Undo.RecordObject(item, "Set Up Safe Contents");
            item.eventId = ContentsEventId;
            item.prompt = "Pick Up";
            item.onceOnly = true;
            item.hideAfterCompletion = true;
            item.lockedLines = new string[0];
            item.dialogueLines = new[] { "There's something inside the safe." };
            report.Add($"\"{ContentsName}\" has a StoryInteractable (event \"{ContentsEventId}\", hides once picked up). Fill in its lines and Item To Collect.");
        }

        if (!contents.GetComponentsInChildren<ParticleSystem>(true).Any())
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ParticlePath);
            if (prefab == null) report.Add($"WARNING: {ParticlePath} not found, so no particles were added.");
            else
            {
                GameObject shine = (GameObject)PrefabUtility.InstantiatePrefab(prefab, contents.scene);
                Undo.RegisterCreatedObjectUndo(shine, "Add Safe Contents Particles");
                Undo.SetTransformParent(shine.transform, contents.transform, "Add Safe Contents Particles");
                shine.transform.localPosition = Vector3.zero;
                shine.transform.rotation = Quaternion.identity;
                report.Add($"Added particleShine inside \"{ContentsName}\" (it hides along with it).");
            }
        }
        return contents;
    }

    // An earlier version of this tool treated pCube7 as the item: take that back off so the body stays visible.
    // REPAIR: removes what an earlier version of this tool put on the body (pCube7), so the body is always visible.
    private static void UndoBodyAsContents(GameObject body, SafeLockPuzzle puzzle, List<string> report)
    {
        if (puzzle.revealObjects != null && puzzle.revealObjects.Contains(body))
        {
            Undo.RecordObject(puzzle, "Set Up Safe Puzzle");
            puzzle.revealObjects = puzzle.revealObjects.Where(g => g != null && g != body).ToArray();
            report.Add($"Removed \"{body.name}\" from Reveal Objects, so the safe body is always visible.");
        }

        StoryInteractable wrong = body.GetComponent<StoryInteractable>();
        if (wrong == null || wrong.eventId != ContentsEventId) return;

        foreach (ParticleSystem ps in body.GetComponentsInChildren<ParticleSystem>(true))
        {
            GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(ps.gameObject);
            if (root != null && root != body && root.transform.parent == body.transform && root.name.StartsWith("particleShine"))
                Undo.DestroyObjectImmediate(root);
        }
        Undo.DestroyObjectImmediate(wrong);
        BoxCollider box = body.GetComponent<BoxCollider>();
        if (box != null) Undo.DestroyObjectImmediate(box);
        report.Add($"Took the pickup, BoxCollider and particles back off \"{body.name}\" (from the earlier setup).");
    }

    // REPAIR: removes the BoxCollider this tool added to the wrong door part. Only a collider added in the scene is
    // removed (a collider that came with the model itself is left alone).
    private static void RemoveAddedCollider(Transform oldDoor, List<string> report)
    {
        BoxCollider box = oldDoor.GetComponent<BoxCollider>();
        if (box == null) return;
        bool addedInScene = !PrefabUtility.IsPartOfPrefabInstance(box) || PrefabUtility.IsAddedComponentOverride(box);
        if (!addedInScene) return;
        Undo.DestroyObjectImmediate(box);
        report.Add($"Removed the BoxCollider from \"{oldDoor.name}\" (the wrong door part from the earlier setup). " +
                   $"If it was left rotated by Preview Door, set its rotation back in the Inspector.");
    }

    // Helper: finds a child at any depth by name (ignoring upper/lower case and spaces at the ends), including inactive children.
    private static Transform FindChild(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (string.Equals(t.name.Trim(), name, System.StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }

    // Helper: the combined world-space box around an object's renderers (particles ignored).
    private static bool TryWorldBounds(Transform root, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return any;
    }

    // Renderer bounds expressed in root's local space (for a BoxCollider on root).
    // Helper: the same box measured in root's own space, for sizing a BoxCollider on root.
    private static bool TryLocalBounds(Transform root, out Bounds local)
    {
        local = default;
        bool any = false;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            Bounds b = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = root.InverseTransformPoint(corner);
                if (!any) { local = new Bounds(p, Vector3.zero); any = true; }
                else local.Encapsulate(p);
            }
        }
        return any;
    }
}
