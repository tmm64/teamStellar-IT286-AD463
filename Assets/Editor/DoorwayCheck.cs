/*
 * ====================================================================================================
 * DoorwayCheck.cs  (Editor tool: Tools > Doors > Find What's Blocking The Selected Door)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Select a door (its hinge, e.g. "Door Hinge (1)", or anything under it) and run the menu item. It looks at the
 *  doorway (the space the closed door fills, plus a little either side, the player's height) and lists every SOLID
 *  collider in it, with its full path in the Hierarchy, in the Console. The door's own colliders are skipped, and so are
 *  triggers (the player walks through those). Click a line to select that object. Works in Edit mode and Play mode
 *  (in Play mode, open the door first: then anything listed is what's stopping the player).
 *  Nothing is changed.
 * ====================================================================================================
 */

using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class DoorwayCheck
{
    [MenuItem("Tools/Doors/Find What's Blocking The Selected Door")]
    private static void Check()
    {
        GameObject selected = Selection.activeGameObject;
        SwingDoor door = null;
        if (selected != null)
        {
            door = selected.GetComponentInParent<SwingDoor>(true);
            if (door == null) door = selected.GetComponentInChildren<SwingDoor>(true);
        }
        if (door == null) { EditorUtility.DisplayDialog("Doorway Check", "Select a door (its hinge, e.g. \"Door Hinge (1)\") first.", "OK"); return; }

        Transform leaf = door.doorLeaf != null ? door.doorLeaf : door.transform;
        Renderer[] renderers = leaf.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) { Debug.LogWarning("Doorway Check: the door has no visible parts to measure.", door); return; }

        // The doorway: where the door is when CLOSED (in Play mode the leaf may be open, so measure in the hinge's space
        // using the leaf's closed pose: the leaf's local bounds relative to the hinge).
        Bounds local = new Bounds();
        bool any = false;
        foreach (Renderer r in renderers)
        {
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = door.transform.InverseTransformPoint(r.transform.TransformPoint(c));
                if (Application.isPlaying) p = Quaternion.Inverse(LeafTurn(door, leaf)) * p; // undo the swing
                if (!any) { local = new Bounds(p, Vector3.zero); any = true; } else local.Encapsulate(p);
            }
        }

        // Thin axis = the door's thickness; widen it so the box covers the doorway the player walks through.
        Vector3 size = local.size;
        int thin = size.x < size.z ? (size.x < size.y ? 0 : 1) : (size.z < size.y ? 2 : 1);
        Vector3 lossy = door.transform.lossyScale;
        size[thin] = Mathf.Max(size[thin], 0.8f / Mathf.Max(1e-4f, Mathf.Abs(lossy[thin])));
        Vector3 center = door.transform.TransformPoint(local.center);
        Vector3 half = Vector3.Scale(size, new Vector3(Mathf.Abs(lossy.x), Mathf.Abs(lossy.y), Mathf.Abs(lossy.z))) * 0.5f;
        // Keep clear of the floor, the top of the frame and the sides of the frame: shrink the box 15 cm on every edge
        // of the opening (not along the thickness), so only things standing IN the doorway are reported.
        for (int a = 0; a < 3; a++) if (a != thin) half[a] = Mathf.Max(0.05f, half[a] - 0.15f);

        Physics.SyncTransforms();
        Collider[] hits = Physics.OverlapBox(center, half, door.transform.rotation, ~0, QueryTriggerInteraction.Ignore);
        var solid = hits.Where(c => c != null && !c.transform.IsChildOf(door.transform) && c != door.doorwayBlocker).ToList();

        var report = new StringBuilder($"Doorway Check for {Path(door.transform)} (doorway {half.x * 2:0.##} x {half.y * 2:0.##} x {half.z * 2:0.##} m at {center}, 15 cm in from the frame and floor):\n");
        if (Application.isPlaying)
        {
            bool blockerOn = door.doorwayBlocker != null && door.doorwayBlocker.enabled;
            report.AppendLine($"  Door is {(door.IsOpen ? "OPEN" : "CLOSED")}; its own blocker is {(blockerOn ? "ON" : "off")}.");
            if (!door.IsOpen) report.AppendLine("  ⚠ The door isn't open, so its blocker is meant to be on. Open the door (Interact) and run this again.");
            else if (blockerOn) report.AppendLine("  ⚠ The door is open but its blocker is still on: it's waiting for the player to step out of the doorway, or the door's blocker is stuck.");
        }
        if (solid.Count == 0) report.AppendLine("  Nothing else solid in the doorway.");

        // How wide and tall the gap really is (widening the box until it touches the frame/wall), compared with the
        // player's capsule (CharacterController radius + skin width, and height).
        int wide = Enumerable.Range(0, 3).Where(a => a != thin).OrderByDescending(a => a == 1 ? 0 : 1).First(); // horizontal axis
        int tall = 3 - thin - wide;
        float Clear(int axis)
        {
            float lo = 0.05f, hi = 3f;
            for (int i = 0; i < 20; i++)
            {
                float mid = (lo + hi) * 0.5f;
                Vector3 h = half;
                h[axis] = mid * 0.5f;
                bool hit = Physics.OverlapBox(center, h, door.transform.rotation, ~0, QueryTriggerInteraction.Ignore)
                    .Any(c => c != null && !c.transform.IsChildOf(door.transform) && c != door.doorwayBlocker);
                if (hit) hi = mid; else lo = mid;
            }
            return lo;
        }
        float clearWidth = Clear(wide);
        CharacterController player = Object.FindAnyObjectByType<CharacterController>();
        if (player != null)
        {
            float need = 2f * (player.radius + player.skinWidth) * Mathf.Max(Mathf.Abs(player.transform.lossyScale.x), Mathf.Abs(player.transform.lossyScale.z));
            report.AppendLine($"  Clear width of the doorway: about {clearWidth:0.00} m. The player ({player.name}) needs {need:0.00} m " +
                              $"(radius {player.radius} + skin {player.skinWidth}, both sides). " +
                              (clearWidth + 0.01f < need ? "⚠ TOO NARROW for the player: that's what stops them." : "Wide enough."));
        }
        else report.AppendLine($"  Clear width of the doorway: about {clearWidth:0.00} m.");

        // Walk-through test: sweep the player's own capsule through the doorway, from 1.5 m on one side to 1.5 m on the
        // other (both ways), standing on the floor under the doorway. Reports the first solid thing it bumps into.
        if (player != null)
        {
            float scaleXZ = Mathf.Max(Mathf.Abs(player.transform.lossyScale.x), Mathf.Abs(player.transform.lossyScale.z));
            float radius = (player.radius + player.skinWidth) * 0.98f * scaleXZ;
            float height = player.height * Mathf.Abs(player.transform.lossyScale.y);
            Vector3 across = door.transform.rotation * (thin == 0 ? Vector3.right : thin == 1 ? Vector3.up : Vector3.forward);
            across.y = 0f; across.Normalize();
            // Floor height: the bottom of the doorway (the box was raised 15 cm off it) plus the step the player can climb.
            float floorY = center.y - (half[tall] + 0.15f);
            float footY = floorY + Mathf.Max(player.stepOffset, 0.05f) + radius;
            float headY = floorY + height - radius;
            Transform playerRoot = player.transform.root;
            bool NotDoorOrPlayer(RaycastHit h) => h.collider != null && !h.collider.transform.IsChildOf(door.transform) &&
                                                  h.collider != door.doorwayBlocker && !h.collider.transform.IsChildOf(playerRoot);
            void Sweep(string label, Vector3 from, Vector3 dirFlat, float distance)
            {
                Vector3 p1 = new Vector3(from.x, footY, from.z), p2 = new Vector3(from.x, Mathf.Max(footY, headY), from.z);
                RaycastHit[] hits2 = Physics.CapsuleCastAll(p1, p2, radius, dirFlat, distance, ~0, QueryTriggerInteraction.Ignore)
                    .Where(NotDoorOrPlayer).OrderBy(h => h.distance).ToArray();
                // Something the capsule already overlaps at its start isn't reported by a cast, so check that too.
                Collider[] atStart = Physics.OverlapCapsule(p1, p2, radius, ~0, QueryTriggerInteraction.Ignore)
                    .Where(c => c != null && !c.transform.IsChildOf(door.transform) && c != door.doorwayBlocker && !c.transform.IsChildOf(playerRoot)).ToArray();
                if (atStart.Length > 0)
                    report.AppendLine($"  {label}: the player-sized capsule is ALREADY INSIDE {Path(atStart[0].transform)} at the start.");
                if (hits2.Length == 0) report.AppendLine($"  {label}: nothing in the way for {distance:0.0} m.");
                else
                {
                    RaycastHit first = hits2[0];
                    report.AppendLine($"  {label}: BUMPS INTO {Path(first.collider.transform)} ({first.collider.GetType().Name}" +
                                      $"{(first.collider is MeshCollider m3 ? ", convex " + m3.convex : "")}) after {first.distance:0.00} m, at {first.point}.");
                    Debug.Log($"  -> click to select what the player bumps into ({label}): " + Path(first.collider.transform), first.collider);
                }
            }
            Sweep("Through the doorway, +side to -side (1.5 m each side)", center + across * 1.5f, -across, 3f);
            Sweep("Through the doorway, -side to +side (1.5 m each side)", center - across * 1.5f, across, 3f);
            // From where the player is standing right now, straight through the middle of the doorway and 1.5 m beyond.
            Vector3 playerPos = player.transform.position;
            Vector3 toDoor = center - playerPos; toDoor.y = 0f;
            if (toDoor.magnitude > 0.05f)
                Sweep($"From where the player stands ({toDoor.magnitude:0.0} m away) through the door", playerPos, toDoor.normalized, toDoor.magnitude + 1.5f);
        }
        foreach (Collider c in solid)
            report.AppendLine($"  BLOCKING: {Path(c.transform)}  ({c.GetType().Name}" +
                              (c is MeshCollider mc ? $", mesh {(mc.sharedMesh != null ? mc.sharedMesh.name : "none")}, convex {mc.convex}" : "") +
                              $", layer {LayerMask.LayerToName(c.gameObject.layer)}" +
                              (c is MeshCollider m2 && !m2.convex ? "" : $", closest point {c.ClosestPoint(center)}") + ")");
        Debug.Log(report.ToString(), door);
        foreach (Collider c in solid) Debug.Log("  -> click to select: " + Path(c.transform), c);
    }

    // How far the leaf is currently swung (Play mode), so the doorway is measured where the closed door is.
    // SwingDoor turns the leaf around the hinge's up axis by Open Angle when open.
    private static Quaternion LeafTurn(SwingDoor door, Transform leaf) =>
        leaf != door.transform && door.IsOpen ? Quaternion.AngleAxis(door.openAngle, Vector3.up) : Quaternion.identity;

    private static string Path(Transform t)
    {
        string p = t.name;
        for (Transform x = t.parent; x != null; x = x.parent) p = x.name + "/" + p;
        return p;
    }
}
