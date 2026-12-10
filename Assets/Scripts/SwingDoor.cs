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
 * Tools → Doors → Set Up Swing Door converts an existing doorOpening door.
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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { savedStates.Clear(); }

    private const float ToggleCooldown = 0.3f; // two interactor scripts can both fire on the same press
    private Quaternion leafBaseRotation;
    private Vector3 leafBasePosition;
    private float angle;
    private bool blockerWaiting;
    private bool wasUnlocked;
    private float lastToggle = float.NegativeInfinity;
    private FlagTracker tracker;

    private string StateKey => SceneManager.GetActiveScene().name + "/" + PathOf(transform);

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

    private void OnFlagsChanged()
    {
        bool unlocked = IsUnlocked;
        if (unlocked && !wasUnlocked && openWhenUnlocked) Open();
        wasUnlocked = unlocked;
    }

    public void OpenMenu(DialogueUI dialogue)
    {
        Toggle();
    }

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

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

#if UNITY_EDITOR
    // Shows the doorway blocker (red) and where the door ends up when open (green) while the hinge is selected.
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
