/*
 * ====================================================================================================
 * DoorFitToWall.cs  (Editor window: Tools > Doors > Fit Door To Wall)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant), then edited, updated and iterated
 *    on with Claude Code over several rounds of testing and feedback.
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Makes a SwingDoor's panel as thick as the wall it sits in, so a closed door fills the wall opening instead of
 *  leaving a gap you can see into (e.g. Room 145 in the SecondFloor wall).
 *
 * FEATURES
 *  - Measure: finds the wall's thickness at the door. First it looks for the opening's side faces (the jambs) next to the
 *    door, merging faces that are split across pieces; if that fails it casts rays through the wall beside the door.
 *    Shows the thickness, how much it varies and how far off-centre the door is.
 *  - Apply: saves a thickened copy of the panel mesh ("... Thick") in Assets/Models/Generated. The flat slab is stretched,
 *    while the handle and trim keep their shape and move out with the faces. The back handle is rebuilt.
 *  - Can also move the hinge so the door sits in the middle of the wall.
 *  - Undoable, apart from the saved mesh file.
 *
 * HOW TO ADD ONTO IT
 *  - The wall is read from its mesh triangles (WallTriangles), so it works without colliders. To support another wall shape,
 *    adjust Measure() or WallTriangles.DepthAlong().
 *  - The panel analysis (which faces are front/back, where the handle is) is shared with DoubleSidedDoorTools.Analyze();
 *    change it there so both tools stay in agreement.
 * ====================================================================================================
 */

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/**
 * Tools → Doors → Fit Door To Wall
 *
 * Makes a SwingDoor's panel as thick as the wall it sits in (e.g. Room 145 in "SecondFloor ... group47"), so the closed
 * door fills the opening instead of leaving a gap you can see into.
 *   1. Select the door's hinge (the object with SwingDoor) and drag the wall object (e.g. group47) into "Wall".
 *   2. Press Measure: it finds the opening's side faces (jambs) next to the door to get the wall's thickness and middle,
 *      or, if there are none, casts rays through the wall just beside the door.
 *   3. Adjust the thickness if you like, then press Apply.
 * The panel's flat slab is stretched to the new thickness; the handle and trim keep their shape and move out with the
 * faces. The back handle is rebuilt. The thickened mesh is saved in Assets/Models/Generated. Undoable (Ctrl/Cmd+Z),
 * apart from the saved mesh file.
 */
public class DoorFitToWall : EditorWindow
{
    private SwingDoor door;
    private GameObject wall;
    private bool measured;
    private float wallThickness;
    private float centerOffset;   // how far the door's middle is from the wall's middle, along the door's normal
    private float doorThickness;  // current
    private float targetThickness;
    private float minThickness, maxThickness;
    private bool centerInWall = true;
    private string message = "";

    // MENU: opens the window (with the selected door filled in).
    [MenuItem("Tools/Doors/Fit Door To Wall")]
    private static void Open()
    {
        var w = GetWindow<DoorFitToWall>("Fit Door To Wall");
        w.TakeSelection();
    }

    // Picks up a selected door automatically while no door is set.
    private void OnSelectionChange() { if (door == null) { TakeSelection(); Repaint(); } }

    // Uses the selected SwingDoor (or the door above the selected object) as the door to fit.
    private void TakeSelection()
    {
        if (Selection.activeGameObject != null)
        {
            SwingDoor d = Selection.activeGameObject.GetComponentInParent<SwingDoor>();
            if (d != null) { door = d; measured = false; }
        }
    }

    // WINDOW LAYOUT: door and wall fields, Measure, the thickness to use, Centre In Wall, and Apply.
    private void OnGUI()
    {
        EditorGUILayout.HelpBox("Select the door's hinge, drag the wall it sits in (e.g. group47) into Wall, then Measure and Apply.", MessageType.None);
        EditorGUI.BeginChangeCheck();
        door = (SwingDoor)EditorGUILayout.ObjectField("Door (hinge)", door, typeof(SwingDoor), true);
        wall = (GameObject)EditorGUILayout.ObjectField("Wall", wall, typeof(GameObject), true);
        if (EditorGUI.EndChangeCheck()) measured = false;

        using (new EditorGUI.DisabledScope(door == null || wall == null || Application.isPlaying))
            if (GUILayout.Button("Measure", GUILayout.Height(24))) Measure();

        if (measured)
        {
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Wall thickness", $"{wallThickness * 100f:0.0} cm");
            if (maxThickness - minThickness > 0.01f)
                EditorGUILayout.HelpBox($"The wall's depth varies around this doorway ({minThickness * 100f:0.0}–{maxThickness * 100f:0.0} cm), e.g. moulding built into the wall. " +
                                        "The middle value is used; set the thickness below to whatever looks right.", MessageType.Warning);
            EditorGUILayout.LabelField("Door thickness now", $"{doorThickness * 100f:0.0} cm");
            EditorGUILayout.LabelField("Door off the wall's middle by", $"{centerOffset * 100f:0.0} cm");
            targetThickness = EditorGUILayout.Slider("New door thickness (m)", targetThickness, 0.01f, Mathf.Max(0.6f, wallThickness * 1.5f));
            centerInWall = EditorGUILayout.Toggle(new GUIContent("Center door in wall", "Moves the hinge (and door) so the door sits in the middle of the wall's thickness."), centerInWall);
            using (new EditorGUI.DisabledScope(Application.isPlaying))
                if (GUILayout.Button("Apply", GUILayout.Height(26))) Apply();
        }
        if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, MessageType.Info);
    }

    // ------------------------------------------------------------------ Measure

    // Finds the door's panel mesh (the part that swings) and analyses it (thickness axis, faces, handle).
    private bool GetPanel(out Transform leaf, out MeshFilter panel, out DoubleSidedDoorTools.PanelInfo info)
    {
        leaf = door != null ? DoubleSidedDoorTools.LeafOf(door) : null;
        panel = null; info = null;
        if (leaf == null) { message = "This door has no swinging part."; return false; }
        foreach (MeshFilter f in leaf.GetComponentsInChildren<MeshFilter>(true))
        {
            if (f.sharedMesh == null || f.name == DoubleSidedDoorTools.HandleName) continue;
            DoubleSidedDoorTools.EnsureReadable(f.sharedMesh);
            var i = DoubleSidedDoorTools.Analyze(f.sharedMesh);
            if (i.valid && !i.oneSided) { panel = f; info = i; return true; }
        }
        message = "Couldn't find a door panel (a mesh modelled on both faces) on this door. Set the door up with Make Swing Door From Selected Model(s) first.";
        return false;
    }

    // MEASURE: works out the wall's thickness and middle at the door (jamb faces first, rays through the wall as a fallback).
    private void Measure()
    {
        measured = false;
        if (!GetPanel(out Transform leaf, out MeshFilter panel, out var info)) return;
        Transform hinge = door.transform;
        if (!DoubleSidedDoorTools.TryLocalBounds(hinge, leaf, out Bounds b)) { message = "The door has no mesh."; return; }

        // Door normal = the panel's thickness direction in world space.
        Vector3 n = panel.transform.TransformDirection(Axis(info.k)).normalized;
        Vector3 worldUp = Vector3.up;
        Vector3 across = Vector3.Cross(worldUp, n).normalized;
        Vector3 doorCenter = PanelCenterWorld(panel, info);
        float halfWidth = HalfExtentAlong(hinge, b, across);
        float halfHeight = HalfExtentAlong(hinge, b, worldUp);
        Vector3 boundsCenter = hinge.TransformPoint(b.center);
        doorThickness = Mathf.Abs(info.front - info.back) * panel.transform.TransformVector(Axis(info.k)).magnitude;

        var tris = new WallTriangles(wall, boundsCenter, Mathf.Max(halfWidth, halfHeight) + 2f);
        if (tris.Count == 0)
        {
            message = $"\"{wall.name}\" has no mesh near the door. Drag in the wall the doorway is cut into (e.g. polySurface113).";
            return;
        }
        var thick = new List<float>();
        var mids = new List<float>();

        // 1) The sides and top of the opening (the jambs) run through the whole wall, so their depth IS the wall's
        //    thickness. Look sideways and up from the middle of the door to find them. This works even when the wall's
        //    two faces are separate meshes (e.g. polySurface113 + polySurface111).
        foreach (float h in new[] { -0.6f, -0.3f, 0f, 0.3f, 0.6f })
        {
            Vector3 start = doorCenter + worldUp * halfHeight * h;
            foreach (Vector3 dir in new[] { across, -across })
                if (tris.Raycast(start, dir, halfWidth + 1.5f, out float d, out int tri) && tris.DepthAlong(tri, start + dir * d, n, doorCenter, out float a, out float c))
                { thick.Add(c - a); mids.Add((a + c) * 0.5f); }
        }
        foreach (float x in new[] { -0.4f, 0f, 0.4f })
        {
            Vector3 start = doorCenter + across * halfWidth * x;
            if (tris.Raycast(start, worldUp, halfHeight + 1.5f, out float d, out int tri) && tris.DepthAlong(tri, start + worldUp * d, n, doorCenter, out float a, out float c))
            { thick.Add(c - a); mids.Add((a + c) * 0.5f); }
        }
        thick.RemoveAll(t => t < 0.02f || t > 1.5f);
        if (thick.Count < 2) { thick.Clear(); mids.Clear(); }

        // 2) Otherwise look straight through the wall beside the door for its two faces.
        foreach (float margin in thick.Count > 0 ? new float[0] : new[] { 0.06f, 0.12f, 0.2f, 0.3f, 0.45f, 0.65f })
        {
            Vector3[] samples =
            {
                boundsCenter - across * (halfWidth + margin),
                boundsCenter + across * (halfWidth + margin),
                boundsCenter + worldUp * (halfHeight + margin),
                boundsCenter - across * (halfWidth + margin) + worldUp * halfHeight * 0.6f,
                boundsCenter + across * (halfWidth + margin) + worldUp * halfHeight * 0.6f,
            };
            foreach (Vector3 s in samples)
            {
                // Move the sample onto the door's plane, then look for the wall's two faces along the normal.
                Vector3 p = s + n * Vector3.Dot(doorCenter - s, n);
                const float reach = 0.8f;
                if (!tris.Raycast(p - n * reach, n, reach * 2f, out float dFront, out _)) continue;
                if (!tris.Raycast(p + n * reach, -n, reach * 2f, out float dBack, out _)) continue;
                float a = -reach + dFront;      // wall's near face, along n relative to p
                float c = reach - dBack;        // wall's far face
                float t = c - a;
                if (t < 0.02f || t > 1.5f) continue;
                thick.Add(t);
                mids.Add((a + c) * 0.5f);       // wall middle relative to the door's plane (p is on it)
            }
            if (thick.Count >= 2) break;
        }
        if (thick.Count == 0)
        {
            message = $"Found {tris.Count} wall triangles near the door, but not the sides of the opening or both faces of the wall. " +
                      "Check that Wall is the mesh the doorway is cut into (e.g. polySurface113), and that the door sits inside that opening.";
            return;
        }
        wallThickness = Median(thick);
        centerOffset = -Median(mids);
        minThickness = thick.Min();
        maxThickness = thick.Max();
        targetThickness = Mathf.Max(0.01f, wallThickness - 0.004f); // a hair thinner so it never flickers against the wall
        measured = true;
        message = $"Measured at {thick.Count} spot(s) beside the door.";
    }

    // ------------------------------------------------------------------ Apply

    // APPLY: builds and saves the thickened mesh, swaps it onto the panel, rebuilds the back handle,
    // and optionally centres the hinge in the wall.
    private void Apply()
    {
        if (!GetPanel(out Transform leaf, out MeshFilter panel, out var info)) return;
        Mesh src = panel.sharedMesh;
        int k = info.k;
        float unitsPerMeter = 1f / Mathf.Max(1e-8f, panel.transform.TransformVector(Axis(k)).magnitude);
        float half = (info.front - info.back) * 0.5f;
        float newHalf = targetThickness * 0.5f * unitsPerMeter;
        float mid = (info.front + info.back) * 0.5f;
        float grow = newHalf - half;
        float edge = Mathf.Max(half * 0.02f, 1e-5f);

        Vector3[] v = src.vertices;
        Vector3[] nrm = src.normals;
        for (int i = 0; i < v.Length; i++)
        {
            float z = v[i][k];
            if (z < info.back - edge) z -= grow;                    // sticks out of the back: keep its shape, move with the face
            else if (z > info.front + edge) z += grow;              // sticks out of the front
            else
            {
                z = mid + (z - mid) * (newHalf / Mathf.Max(half, 1e-8f)); // the slab itself: stretch
                if (nrm.Length == v.Length) { Vector3 q = nrm[i]; q[k] *= half / Mathf.Max(newHalf, 1e-8f); nrm[i] = q.normalized; }
            }
            Vector3 p = v[i]; p[k] = z; v[i] = p;
        }

        Mesh mesh = Object.Instantiate(src);
        mesh.name = StripSuffix(src.name) + " Thick";
        mesh.vertices = v;
        if (nrm.Length == v.Length) mesh.normals = nrm;
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();

        if (!AssetDatabase.IsValidFolder(DoubleSidedDoorTools.GeneratedFolder))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Models")) AssetDatabase.CreateFolder("Assets", "Models");
            AssetDatabase.CreateFolder("Assets/Models", "Generated");
        }
        string path = AssetDatabase.GenerateUniqueAssetPath($"{DoubleSidedDoorTools.GeneratedFolder}/{DoubleSidedDoorTools.Safe(mesh.name)}.asset");
        AssetDatabase.CreateAsset(mesh, path);
        AssetDatabase.SaveAssets();

        Undo.SetCurrentGroupName("Fit Door To Wall");
        int group = Undo.GetCurrentGroup();

        Undo.RecordObject(panel, "Thicken door");
        panel.sharedMesh = mesh;
        foreach (MeshCollider mc in panel.GetComponents<MeshCollider>())
            if (mc.sharedMesh == src) { Undo.RecordObject(mc, "Thicken door"); mc.sharedMesh = mesh; }
        foreach (BoxCollider bc in panel.GetComponents<BoxCollider>())
        {
            Undo.RecordObject(bc, "Thicken door");
            bc.center = mesh.bounds.center;
            bc.size = mesh.bounds.size;
        }

        // Rebuild the back handle on the new face.
        foreach (Transform c in panel.transform.Cast<Transform>().ToList())
            if (c.name == DoubleSidedDoorTools.HandleName) Undo.DestroyObjectImmediate(c.gameObject);
        var newInfo = DoubleSidedDoorTools.Analyze(mesh);
        bool handle = newInfo.valid && !newInfo.oneSided && newInfo.handleSide != 0 && DoubleSidedDoorTools.AddBackHandle(panel, newInfo);

        // Slide the hinge (and door) along the normal so the door sits in the middle of the wall.
        if (centerInWall && Mathf.Abs(centerOffset) > 0.0005f)
        {
            Vector3 n = panel.transform.TransformDirection(Axis(k)).normalized;
            Undo.RecordObject(door.transform, "Center door in wall");
            door.transform.position -= n * centerOffset;
        }

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(door.gameObject.scene);
        measured = false;
        message = $"Door is now {targetThickness * 100f:0.0} cm thick{(centerInWall ? " and centered in the wall" : "")}." +
                  (handle ? " Back handle rebuilt." : "") + " Press Measure again to check.";
    }

    // ------------------------------------------------------------------ Helpers

    // Small helpers: axis vector by index, the panel's centre in world space, half its size along a direction,
    // the median of a list, and removing the " Thick" suffix from a mesh name.
    private static Vector3 Axis(int k) => k == 0 ? Vector3.right : k == 1 ? Vector3.up : Vector3.forward;

    private static Vector3 PanelCenterWorld(MeshFilter panel, DoubleSidedDoorTools.PanelInfo info)
    {
        Vector3 c = panel.sharedMesh.bounds.center;
        c[info.k] = (info.front + info.back) * 0.5f;
        return panel.transform.TransformPoint(c);
    }

    private static float HalfExtentAlong(Transform space, Bounds b, Vector3 worldDir)
    {
        float max = 0f;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            max = Mathf.Max(max, Mathf.Abs(Vector3.Dot(space.TransformPoint(corner) - space.TransformPoint(b.center), worldDir)));
        }
        return max;
    }

    private static float Median(List<float> xs)
    {
        var s = xs.OrderBy(x => x).ToList();
        return s.Count % 2 == 1 ? s[s.Count / 2] : (s[s.Count / 2 - 1] + s[s.Count / 2]) * 0.5f;
    }

    private static string StripSuffix(string name) => name.EndsWith(" Thick") ? name.Substring(0, name.Length - 6) : name;

    // The wall's triangles near the door, in world space, for ray tests (works without colliders).
    private class WallTriangles
    {
        private readonly List<Vector3> tris = new List<Vector3>();

        // Collects the wall's triangles within radius of the door, in world space, so rays can be tested against them.
        public WallTriangles(GameObject wall, Vector3 center, float radius)
        {
            var box = new Bounds(center, Vector3.one * radius * 2f);
            foreach (MeshFilter f in wall.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh m = f.sharedMesh;
                if (m == null) continue;
                Renderer r = f.GetComponent<Renderer>();
                if (r != null && !r.bounds.Intersects(box)) continue;
                DoubleSidedDoorTools.EnsureReadable(m);
                m = f.sharedMesh;
                if (m == null || !m.isReadable) continue;
                Vector3[] v = m.vertices;
                Matrix4x4 w = f.transform.localToWorldMatrix;
                for (int s = 0; s < m.subMeshCount; s++)
                {
                    int[] t = m.GetTriangles(s);
                    for (int i = 0; i + 2 < t.Length; i += 3)
                    {
                        Vector3 a = w.MultiplyPoint3x4(v[t[i]]), b = w.MultiplyPoint3x4(v[t[i + 1]]), c = w.MultiplyPoint3x4(v[t[i + 2]]);
                        var tb = new Bounds(a, Vector3.zero); tb.Encapsulate(b); tb.Encapsulate(c);
                        if (!tb.Intersects(box)) continue;
                        tris.Add(a); tris.Add(b); tris.Add(c);
                    }
                }
            }
        }

        public int Count => tris.Count / 3;

        // How deep the side of the opening that was hit runs along `n` (relative to `origin`). The side may be modelled as
        // several strips (e.g. pCube4's are split in two), so every flat piece in the same plane at the hit height that
        // joins up with the hit piece is included. Returns false for a face of the wall itself (normal along n).
        public bool DepthAlong(int tri, Vector3 hit, Vector3 n, Vector3 origin, out float min, out float max)
        {
            const float tol = 0.003f;
            Vector3 normal = Normal(tri);
            min = max = 0f;
            if (Mathf.Abs(Vector3.Dot(normal, n)) > 0.3f) return false;
            float plane = Vector3.Dot(normal, tris[tri * 3]);
            Vector3 u = Vector3.Cross(normal, n).normalized; // along the side, e.g. up for a vertical side
            float hu = Vector3.Dot(hit, u);

            var spans = new List<(float lo, float hi)>();
            for (int i = 0; i < Count; i++)
            {
                Vector3 ni = Normal(i);
                if (Mathf.Abs(Vector3.Dot(ni, normal)) < 0.99f || Mathf.Abs(Vector3.Dot(normal, tris[i * 3]) - plane) > tol) continue;
                Vector3 a = tris[i * 3], b = tris[i * 3 + 1], c = tris[i * 3 + 2];
                float ua = Vector3.Dot(a, u), ub = Vector3.Dot(b, u), uc = Vector3.Dot(c, u);
                if (hu < Mathf.Min(ua, Mathf.Min(ub, uc)) - tol || hu > Mathf.Max(ua, Mathf.Max(ub, uc)) + tol) continue;
                float da = Vector3.Dot(a - origin, n), db = Vector3.Dot(b - origin, n), dc = Vector3.Dot(c - origin, n);
                spans.Add((Mathf.Min(da, Mathf.Min(db, dc)), Mathf.Max(da, Mathf.Max(db, dc))));
            }
            float hd = Vector3.Dot(hit - origin, n);
            min = max = hd;
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (var s in spans)
                    if (s.lo <= max + tol && s.hi >= min - tol && (s.lo < min - 1e-5f || s.hi > max + 1e-5f))
                    { min = Mathf.Min(min, s.lo); max = Mathf.Max(max, s.hi); grew = true; }
            }
            return max - min > tol;
        }

        // The facing direction of triangle i.
        private Vector3 Normal(int i) => Vector3.Cross(tris[i * 3 + 1] - tris[i * 3], tris[i * 3 + 2] - tris[i * 3]).normalized;

        // Nearest hit along the ray, either face direction.
        public bool Raycast(Vector3 origin, Vector3 dir, float maxDist, out float dist, out int hitTri)
        {
            dist = float.PositiveInfinity;
            hitTri = -1;
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 e1 = tris[i + 1] - tris[i], e2 = tris[i + 2] - tris[i];
                Vector3 p = Vector3.Cross(dir, e2);
                float det = Vector3.Dot(e1, p);
                if (Mathf.Abs(det) < 1e-9f) continue;
                float inv = 1f / det;
                Vector3 s = origin - tris[i];
                float u = Vector3.Dot(s, p) * inv;
                if (u < 0f || u > 1f) continue;
                Vector3 q = Vector3.Cross(s, e1);
                float vv = Vector3.Dot(dir, q) * inv;
                if (vv < 0f || u + vv > 1f) continue;
                float t = Vector3.Dot(e2, q) * inv;
                if (t > 0f && t < maxDist && t < dist) { dist = t; hitTri = i / 3; }
            }
            return dist < float.PositiveInfinity;
        }
    }
}
