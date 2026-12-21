/*
 * ====================================================================================================
 * SwingDoor.cs  (component on a door's hinge)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant), then edited, updated and iterated
 *    on with Claude Code over several rounds of testing and feedback.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  A hinged door the player opens and closes by interacting with any part of it. It sits on the hinge object together
 *  with the door's StoryInteractable. While the door is locked, the StoryInteractable's events play as usual (locked lines,
 *  unlocking with a key); once its Unlocked Flags are set, interacting opens or closes the door instead.
 *
 * FEATURES
 *  - Smooth swing around the hinge's up axis (Open Angle; negative swings the other way), with optional sounds and events.
 *  - The swinging part only has trigger colliders, so it can be aimed at but can never push or trap the player. A separate
 *    invisible Doorway Blocker that never moves stops the player while it's closed; if the door closes on the player, the
 *    blocker waits until they step out.
 *  - Locking through flags (Unlocked Flags), with Open When Unlocked to swing open by itself right after unlocking.
 *  - Remember State keeps the door open/closed if the scene is loaded again in the same playthrough.
 *  - Linked Doors: double doors that open and close together (Tools > Doors > Link As Double Door sets this up).
 *    With Share Events With Linked Doors on, each half also offers the other half's Additional Events.  [Claude Code]
 *  - Implements IInteractionMenu, which is how StoryInteractable hands interaction over to it once it's unlocked.
 *
 * HOW TO ADD ONTO IT
 *  - Setup tools: Tools > Doors > Make Swing Door From Selected Model(s) (new doors), Convert Old doorOpening Door,
 *    Add Mirrored Back Side, Flip Hinge Side, Fit Door To Wall, and Copy Door Setups To Another Scene.
 *  - To react when the door opens/closes (e.g. play a cutscene), use the On Opened / On Closed events in the Inspector
 *    rather than changing this script.
 *  - To change how it moves (e.g. sliding doors), change ApplyAngle() and the angle maths in Update(); the rest (locking,
 *    blocker, linking) can stay the same.
 *  - Any new way to open the door should go through SetOpen(open) so linked doors, sounds, events and saved state stay in sync.
 * ====================================================================================================
 */

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

/**
 * A hinged door the player can open and close by aiming at any part of it.
 *
 * Put it on the hinge (the object the door swings around, e.g. "Door Hinge") together with the door's StoryInteractable.
 * - The swinging part (Door Leaf) only ever has trigger colliders, so it can be aimed at but can never push or trap the player.
 * - A separate invisible Doorway Blocker that never moves stops the player while the door is closed, and is switched off
 *   while it is open. When the door closes on a player standing in the doorway, the blocker waits until they step out.
 * - Until Unlocked Flags are set, the StoryInteractable's events play as usual (locked lines, unlocking with a key).
 *   After that, interacting opens or closes the door.
 *
 * Tools → Doors → Convert Old doorOpening Door converts an existing doorOpening door.
 * Tools → Doors → Make Swing Door From Selected Model(s) makes one from a plain door model (e.g. ReceptionCoat_Door).
 * Tools → Doors → Add Mirrored Back Side gives a one-sided door model a back with the handle on the correct edge.
 */
[RequireComponent(typeof(StoryInteractable))]
[DisallowMultipleComponent]
public class SwingDoor : MonoBehaviour, IInteractionMenu
{
    [Header("Door")]
    [Tooltip("The part that swings, e.g. Movable Door. Leave empty to use the first child.")]
    public Transform doorLeaf;
    [Tooltip("How far it opens around this object's up axis. Use a negative number to swing it the other way.")]
    public float openAngle = 90f;
    [Tooltip("Degrees per second.")]
    [Min(1f)] public float swingSpeed = 150f;
    public bool startOpen;
    [Tooltip("Remembers whether the door was left open or closed if this scene is loaded again during the same playthrough.")]
    public bool rememberState = true;
    [Tooltip("Other doors that open and close together with this one, e.g. the other half of a double door. Set it on both halves (Tools → Doors → Link As Double Door does this).")]
    public SwingDoor[] linkedDoors;
    // [Claude Code] Added: linked doors can use each other's Additional Events (read by StoryInteractable).
    [Tooltip("This door also offers the Additional Events of its Linked Doors' StoryInteractables, so an event only needs " +
             "setting up on one half of a double door. Events whose Event ID this door already has are not added twice.")]
    public bool shareEventsWithLinkedDoors = true;

    [Header("Locking")]
    [Tooltip("The door can be opened and closed once all of these flags are set, e.g. room145-unlocked. Until then the StoryInteractable's events (locked lines, unlocking with a key) play as usual. Leave empty for a door that is never locked.")]
    public string[] unlockedFlags;
    [Tooltip("Swings open by itself the moment the flags above become set, e.g. right after the key unlocks it.")]
    public bool openWhenUnlocked = true;
    public string openPrompt = "Open Door";
    public string closePrompt = "Close Door";

    [Header("Collision")]
    [Tooltip("Invisible box that stops the player while the door is closed. It never moves. Leave empty to create one from the door's size.")]
    public BoxCollider doorwayBlocker;
    [Tooltip("Minimum thickness of the automatic blocker, in meters.")]
    [Min(0.05f)] public float blockerThickness = 0.3f;
    [Tooltip("Adds a trigger box covering the whole door panel, so aiming anywhere on it works.")]
    public bool addAimCollider = true;

    [Header("Sound and Events (optional)")]
    public AudioSource audioSource;
    public AudioClip openSound;
    public AudioClip closeSound;
    public UnityEvent onOpened = new UnityEvent();
    public UnityEvent onClosed = new UnityEvent();

    public bool IsOpen { get; private set; }
    public bool IsUnlocked => AllSet(unlockedFlags);

    // IInteractionMenu: once unlocked, interacting opens or closes the door instead of showing dialogue.
    public bool MenuAvailable => isActiveAndEnabled && IsUnlocked;
    public string MenuPrompt => IsOpen ? closePrompt : openPrompt;

    // Session-only, like FlagTracker: survives scene loads, resets each time the game starts.
    private static readonly Dictionary<string, bool> savedStates = new Dictionary<string, bool>();

    // Clears the remembered door states when the game starts (so a new playthrough starts fresh, even with fast Play mode).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { savedStates.Clear(); }

    // [Claude Code] Added: used by SaveSystem. A copy of every remembered door (key = "Scene/Path/To/Door", value = open),
    // and a way to put saved ones back (New Game passes null to forget them all).
    public static Dictionary<string, bool> ExportStates() => new Dictionary<string, bool>(savedStates);
    public static void ImportStates(Dictionary<string, bool> states)
    {
        savedStates.Clear();
        if (states != null) foreach (KeyValuePair<string, bool> pair in states) savedStates[pair.Key] = pair.Value;
    }

    private const float ToggleCooldown = 0.3f; // two interactor scripts can both fire on the same press
    private Quaternion leafBaseRotation;
    private Vector3 leafBasePosition;
    private float angle;
    private bool blockerWaiting;
    private bool wasUnlocked;
    private float lastToggle = float.NegativeInfinity;
    private FlagTracker tracker;

    private string StateKey => SceneManager.GetActiveScene().name + "/" + PathOf(transform);

    // SETUP: finds the swinging part, adds its trigger colliders and the doorway blocker, then starts open or closed
    // (from Start Open, or the remembered state).
    private void Awake()
    {
        if (doorLeaf == null && transform.childCount > 0) doorLeaf = transform.GetChild(0);
        if (doorLeaf == null)
        {
            Debug.LogError("SwingDoor needs the swinging part as a child (or assigned to Door Leaf).", this);
            enabled = false;
            return;
        }

        leafBaseRotation = doorLeaf.localRotation;
        leafBasePosition = doorLeaf.localPosition;

        SetUpLeafColliders();
        if (doorwayBlocker == null) CreateBlocker();

        bool open = startOpen;
        if (rememberState && savedStates.TryGetValue(StateKey, out bool saved)) open = saved;
        IsOpen = open;
        angle = open ? openAngle : 0f;
        ApplyAngle();
        doorwayBlocker.enabled = !open;
    }

    // FLAG LISTENING: watch FlagTracker so the door can react the moment it becomes unlocked.
    private void OnEnable()
    {
        tracker = FlagTracker.Current;
        tracker.Changed += OnFlagsChanged;
        wasUnlocked = IsUnlocked;
    }

    private void OnDisable()
    {
        if (tracker != null) tracker.Changed -= OnFlagsChanged;
    }

    // Opens the door automatically the moment it becomes unlocked (if Open When Unlocked is ticked).
    private void OnFlagsChanged()
    {
        bool unlocked = IsUnlocked;
        if (unlocked && !wasUnlocked && openWhenUnlocked) Open();
        wasUnlocked = unlocked;
    }

    // IInteractionMenu: called by StoryInteractable when the player interacts with an unlocked door.
    public void OpenMenu(DialogueUI dialogue)
    {
        Toggle();
    }

    // PUBLIC CONTROLS: can be called from UnityEvents or other scripts.
    public void Open() => SetOpen(true);
    public void Close() => SetOpen(false);

    public void Toggle()
    {
        if (Time.unscaledTime < lastToggle + ToggleCooldown) return;
        SetOpen(!IsOpen);
    }

    public void SetOpen(bool open) => SetOpen(open, true);

    // playSound is false for the linked halves, so a double door plays its sound once.
    private void SetOpen(bool open, bool playSound)
    {
        if (doorLeaf == null || open == IsOpen) return;
        IsOpen = open;
        lastToggle = Time.unscaledTime;
        if (rememberState) savedStates[StateKey] = open;

        if (open)
        {
            blockerWaiting = false;
            doorwayBlocker.enabled = false;
            if (playSound) Play(openSound);
            onOpened.Invoke();
        }
        else
        {
            blockerWaiting = true; // switched on in Update as soon as nobody is standing in the doorway
            if (playSound) Play(closeSound);
            onClosed.Invoke();
        }

        // Linked doors follow (IsOpen is already set, so they can't bounce the call back).
        if (linkedDoors != null)
            foreach (SwingDoor other in linkedDoors)
                if (other != null && other != this && other.IsOpen != open && other.isActiveAndEnabled) other.SetOpen(open, false);
    }

    // MOVEMENT: turns the door toward its target angle each frame, and re-enables the blocker once the doorway is clear.
    private void Update()
    {
        float target = IsOpen ? openAngle : 0f;
        if (!Mathf.Approximately(angle, target))
        {
            angle = Mathf.MoveTowards(angle, target, swingSpeed * Time.deltaTime);
            ApplyAngle();
        }

        if (blockerWaiting && !IsOpen && !SomeoneInDoorway())
        {
            doorwayBlocker.enabled = true;
            blockerWaiting = false;
        }
    }

    // Turns the leaf around this object's pivot and up axis; the hinge itself (and the blocker under it) never moves.
    private void ApplyAngle()
    {
        Quaternion swing = Quaternion.AngleAxis(angle, Vector3.up);
        doorLeaf.localPosition = swing * leafBasePosition;
        doorLeaf.localRotation = swing * leafBaseRotation;
    }

    // True while the player (a CharacterController) overlaps the doorway, so the blocker doesn't trap them.
    private bool SomeoneInDoorway()
    {
        Transform t = doorwayBlocker.transform;
        Vector3 center = t.TransformPoint(doorwayBlocker.center);
        Vector3 half = Vector3.Scale(doorwayBlocker.size * 0.5f, Abs(t.lossyScale));
        foreach (Collider other in Physics.OverlapBox(center, half, t.rotation, ~0, QueryTriggerInteraction.Ignore))
        {
            if (other is CharacterController) return true;
            Rigidbody body = other.attachedRigidbody;
            if (body != null && !body.isKinematic) return true;
        }
        return false;
    }

    // Every collider on the swinging part becomes a trigger, so the door can be aimed at but never blocks or shoves anyone.
    private void SetUpLeafColliders()
    {
        foreach (Collider c in doorLeaf.GetComponentsInChildren<Collider>(true))
        {
            if (c is MeshCollider mesh && !mesh.convex) mesh.convex = true; // non-convex mesh colliders can't be triggers
            c.isTrigger = true;
        }

        if (!addAimCollider || !TryGetBounds(doorLeaf, doorLeaf, out Bounds local)) return;
        BoxCollider aim = doorLeaf.gameObject.AddComponent<BoxCollider>();
        aim.isTrigger = true;
        aim.center = local.center;
        aim.size = local.size;
    }

    // Builds the invisible doorway blocker from the door panel's size when none is assigned.
    private void CreateBlocker()
    {
        if (!TryGetBounds(transform, doorLeaf, out Bounds closed))
            closed = new Bounds(new Vector3(0.5f, 1f, 0f), new Vector3(1f, 2f, 0.1f));

        GameObject blocker = new GameObject("Doorway Blocker (auto)");
        blocker.layer = gameObject.layer;
        blocker.transform.SetParent(transform, false);
        doorwayBlocker = blocker.AddComponent<BoxCollider>();
        doorwayBlocker.center = closed.center;

        // Make the thinnest side at least blockerThickness (in world meters) so the player can't slip through.
        Vector3 size = closed.size;
        Vector3 scale = Abs(transform.lossyScale);
        int thin = size.x * scale.x <= size.z * scale.z ? 0 : 2;
        float minLocal = blockerThickness / Mathf.Max(0.0001f, scale[thin]);
        size[thin] = Mathf.Max(size[thin], minLocal);
        doorwayBlocker.size = size;
    }

    // Bounds of every mesh under root, in the local space of `space`.
    private static bool TryGetBounds(Transform space, Transform root, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh mesh = filter.sharedMesh;
            if (mesh == null) continue;
            Bounds b = mesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = space.InverseTransformPoint(filter.transform.TransformPoint(corner));
                if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                else bounds.Encapsulate(p);
            }
        }
        return any;
    }

    // Small helpers: play a sound, check flags, absolute vector, and the hierarchy path used as the saved-state key.
    private void Play(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }

    private static bool AllSet(string[] flags)
    {
        if (flags == null) return true;
        foreach (string flag in flags)
            if (!string.IsNullOrWhiteSpace(flag) && !FlagTracker.Current.HasFlag(flag)) return false;
        return true;
    }

    private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    // [Claude Code] Changed: doors with the same name in the same place (e.g. three "Door Hinge (polySurface122)" at the
    // top of the Hierarchy) used to share one remembered state, so opening one opened the others the next time the scene
    // loaded. A name shared with a sibling now gets "#2", "#3"... (in Hierarchy order); unique names stay as they were,
    // so saves made before this still work for them.
    private static string PathOf(Transform t) => (t.parent == null ? "" : PathOf(t.parent) + "/") + t.name + DuplicateSuffix(t);

    private static string DuplicateSuffix(Transform t)
    {
        int count = 0, index = 0;
        if (t.parent != null)
        {
            for (int i = 0; i < t.parent.childCount; i++)
            {
                Transform sibling = t.parent.GetChild(i);
                if (sibling.name != t.name) continue;
                count++;
                if (sibling == t) index = count;
            }
        }
        else
        {
            foreach (GameObject root in t.gameObject.scene.GetRootGameObjects())
            {
                if (root.name != t.name) continue;
                count++;
                if (root.transform == t) index = count;
            }
        }
        return count > 1 && index > 1 ? "#" + index : "";
    }

    // ====================================================================================================
    // EDITOR-ONLY SECTION (#if UNITY_EDITOR ... #endif)
    // What #if UNITY_EDITOR means: everything between it and #endif only exists while working in the Unity Editor.
    // When the game is built, Unity leaves this code out completely, as if it was never written. That's needed because
    // editor-only tools (UnityEditor.*, Scene-view drawing, Inspector checks) don't exist in a built game and would
    // otherwise stop the build from compiling. None of it affects gameplay.
    //
    // WHAT IT DOES: OnDrawGizmosSelected() is called by Unity only in the Scene view, only while this door's hinge is selected.
    //   It draws the doorway blocker (the invisible box that stops the player walking through a closed door) and, when
    //   not playing, where the door will end up once it's open, so the swing direction and Open Angle can be checked.
    // WHAT IT LOOKS LIKE: With the door's hinge selected in the Hierarchy, the Scene view shows wireframe outlines (not visible in the Game
    //   view): a RED box filling the doorway (the blocker, or the closed door if there's no blocker) and a GREEN box
    //   showing the door's open position, swung Open Angle degrees around the hinge. Deselect the hinge and they disappear.
    // ====================================================================================================
#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Transform leaf = doorLeaf != null ? doorLeaf : transform.childCount > 0 ? transform.GetChild(0) : null;
        if (leaf == null) return;

        Gizmos.matrix = transform.localToWorldMatrix;
        if (doorwayBlocker != null)
        {
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.8f);
            Gizmos.matrix = doorwayBlocker.transform.localToWorldMatrix;
            Gizmos.DrawWireCube(doorwayBlocker.center, doorwayBlocker.size);
            Gizmos.matrix = transform.localToWorldMatrix;
        }
        else if (!Application.isPlaying && TryGetBounds(transform, leaf, out Bounds closed))
        {
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.8f);
            Gizmos.DrawWireCube(closed.center, closed.size);
        }

        if (!Application.isPlaying && TryGetBounds(transform, leaf, out Bounds b))
        {
            Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.8f);
            Gizmos.matrix = transform.localToWorldMatrix * Matrix4x4.Rotate(Quaternion.AngleAxis(openAngle, Vector3.up));
            Gizmos.DrawWireCube(b.center, b.size);
        }
    }
#endif
}
