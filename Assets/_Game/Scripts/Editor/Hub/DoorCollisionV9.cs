using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// V9 hub doorway collision fix (collision only, every renderer is untouched).
///
/// Rule learned in V9: a doorway must clear capsule height + 2 * skin + stepOffset (1.8 + 0.16 + 0.35 = 2.31 m),
/// not just the capsule. While grounded, CharacterController.Move first lifts the capsule by stepOffset; under a
/// 2.05 m lintel that lift hits the lintel's edge and the slanted contact normal pushed the player back, a 0.3-0.5 s
/// head-on snag in 20 cottages. So every lintel's collision sits at floor + 2.40 m, and every opening leaves at
/// least 0.2 m beside the 0.6 m capsule.
///  - Cottages with SM_WallDoor: MeshCollider mesh V8 -> V9 copy whose doorway top is raised to 2.40 m; the
///    DoorHeader box starts at floor + 2.40 m.
///  - Stilt homes (Wall_FrontL / Wall_FrontR / Door_Lintel cube colliders): those three colliders are disabled and a
///    child V9_DoorCollision holds three boxes with a 1.33 m wide, 2.40 m high opening.
/// Menu: Tools/Reliquary/Hub/Apply V9 Door Collision. Idempotent.
/// </summary>
public static class DoorCollisionV9
{
    const string V8Mesh = "Assets/_Game/Art/Hub/Collisions/V8/SM_WallDoor_DoorwayV8.asset";
    const string V9Dir = "Assets/_Game/Art/Hub/Collisions/V9";
    const string V9Mesh = V9Dir + "/SM_WallDoor_DoorwayV9.asset";
    public const float ClearHeight = 2.40f;   // world metres above the doorway floor
    public const float MinWidth = 1.33f;      // world metres: 0.6 capsule + 2 * 0.2 margin + skin

    [MenuItem("Tools/Reliquary/Hub/Apply V9 Door Collision")]
    static void Menu() { Debug.Log(Apply()); }

    public static string Apply()
    {
        var sb = new StringBuilder();
        var v9 = GetOrMakeV9Mesh(sb);
        int swapped = 0, headers = 0, stilts = 0;
        foreach (var mc in Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include))
        {
            if (mc.sharedMesh == null || AssetDatabase.GetAssetPath(mc.sharedMesh) != V8Mesh) continue;
            Undo.RecordObject(mc, "V9 door collision");
            mc.sharedMesh = v9;
            EditorUtility.SetDirty(mc);
            swapped++;
        }
        foreach (var bc in Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Include))
        {
            // Inactive colliders report empty bounds at the origin: skip them (the inactive Audition copies).
            if (bc.name != "DoorHeader" || !bc.gameObject.activeInHierarchy) continue;
            Transform side = bc.transform.parent != null ? bc.transform.parent.Find("DoorSide") : null;
            var sideBox = side != null ? side.GetComponent<BoxCollider>() : null;
            if (sideBox == null) continue;
            float floor = sideBox.bounds.min.y;
            float bottom = bc.bounds.min.y, top = bc.bounds.max.y;
            float want = floor + ClearHeight;
            if (bottom >= want - 0.001f) continue;
            float newTop = Mathf.Max(top, want + 0.15f);
            float sy = bc.transform.lossyScale.y;
            Undo.RecordObject(bc, "V9 door collision");
            var c = bc.center; var s = bc.size;
            c.y = ((want + newTop) * 0.5f - bc.transform.position.y) / sy;
            s.y = (newTop - want) / sy;
            bc.center = c; bc.size = s;
            EditorUtility.SetDirty(bc);
            headers++;
        }
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (!t.name.StartsWith("House_") || !t.gameObject.activeInHierarchy) continue;
            var lintel = Mc(t, "Door_Lintel"); var fl = Mc(t, "Wall_FrontL"); var fr = Mc(t, "Wall_FrontR");
            var floorBox = t.Find("FloorCollision") != null ? t.Find("FloorCollision").GetComponent<BoxCollider>() : null;
            if (lintel == null || fl == null || fr == null || floorBox == null) continue;
            if (t.Find("V9_DoorCollision") != null) continue;
            Bounds bl = LocalBounds(t, fl), br = LocalBounds(t, fr), bt = LocalBounds(t, lintel);
            float floorTop = LocalBounds(t, floorBox).max.y;
            float sx = Mathf.Abs(t.lossyScale.x), sy = Mathf.Abs(t.lossyScale.y);
            float half = Mathf.Max(bl.max.x < 0 ? -bl.max.x : bl.max.x, MinWidth * 0.5f / sx);
            float lintelBottom = floorTop + ClearHeight / sy;
            var root = new GameObject("V9_DoorCollision");
            Undo.RegisterCreatedObjectUndo(root, "V9 door collision");
            root.transform.SetParent(t, false);
            root.layer = fl.gameObject.layer;
            AddBox(root, "FrontL", new Vector3(bl.min.x, bl.min.y, bl.min.z), new Vector3(-half, bl.max.y, bl.max.z));
            AddBox(root, "FrontR", new Vector3(half, br.min.y, br.min.z), new Vector3(br.max.x, br.max.y, br.max.z));
            AddBox(root, "Lintel", new Vector3(-half, lintelBottom, bt.min.z), new Vector3(half, Mathf.Max(bt.max.y, lintelBottom + 0.2f), bt.max.z));
            foreach (var m in new Collider[] { lintel, fl, fr }) { Undo.RecordObject(m, "V9 door collision"); m.enabled = false; EditorUtility.SetDirty(m); }
            stilts++;
            sb.Append(t.name).Append(": opening ").Append((2 * half * sx).ToString("F2")).Append(" m x ")
              .Append(((lintelBottom - floorTop) * sy).ToString("F2")).Append(" m; ");
        }
        int canopies = ProxyLowCanopies(sb);
        if (swapped + headers + stilts + canopies > 0) EditorSceneManager.MarkAllScenesDirty();
        return $"[DoorCollisionV9] mesh V8->V9 {swapped}, DoorHeader raised {headers}, stilt doorways {stilts}, porch canopies proxied {canopies}. {sb}";
    }

    /// <summary>
    /// The porch canopy over the cottage doors (SM_Canopy, V7 exact MeshCollider) hangs down to 1.64 m above the
    /// doorway floor just outside the door plane. With the lintel raised, the capsule top caught the canopy's edge
    /// and pinned the player walking out (15 cottages at -0.15 m lateral). The exact collider is switched off and
    /// replaced by a BoxCollider over the canopy's mesh bounds, clipped so its bottom sits at ClearHeight.
    /// The renderer is untouched.
    /// </summary>
    static int ProxyLowCanopies(StringBuilder sb)
    {
        int n = 0;
        foreach (var d in DoorAuditV9.Collect())
        {
            foreach (var mc in d.house.GetComponentsInChildren<MeshCollider>())
            {
                if (!mc.enabled || mc.sharedMesh == null || !mc.name.StartsWith("SM_Canopy")) continue;
                bool low = false;
                foreach (var p in mc.sharedMesh.vertices)
                {
                    Vector3 r = mc.transform.TransformPoint(p) - d.c;
                    float l = Vector3.Dot(r, d.lateral), o = -Vector3.Dot(r, d.inward);
                    if (Mathf.Abs(l) < 0.9f && o > -0.3f && o < 1.6f && r.y > 0.5f && r.y < ClearHeight) { low = true; break; }
                }
                if (!low) continue;
                Undo.RecordObject(mc, "V9 door collision");
                mc.enabled = false;
                EditorUtility.SetDirty(mc);
                var b = mc.sharedMesh.bounds;
                float clipY = mc.transform.InverseTransformPoint(d.c + Vector3.up * ClearHeight).y;
                float minY = Mathf.Max(b.min.y, clipY);
                if (b.max.y - minY > 0.02f)
                {
                    var box = mc.GetComponent<BoxCollider>();
                    if (box == null) box = Undo.AddComponent<BoxCollider>(mc.gameObject);
                    else Undo.RecordObject(box, "V9 door collision");
                    box.center = new Vector3(b.center.x, (minY + b.max.y) / 2f, b.center.z);
                    box.size = new Vector3(b.size.x, b.max.y - minY, b.size.z);
                    EditorUtility.SetDirty(box);
                }
                n++;
            }
        }
        if (n > 0) sb.Append(n).Append(" porch canopies: exact collider off, box proxy above ").Append(ClearHeight.ToString("F2")).Append(" m. ");
        return n;
    }

    static MeshCollider Mc(Transform house, string child)
    {
        var c = house.Find(child) ?? house.Find("Walls_Finish/" + child); // stilt homes keep them under Walls_Finish
        return c != null ? c.GetComponent<MeshCollider>() : null;
    }

    // Collider bounds in the house's local space (all these colliders are axis-aligned with the house).
    static Bounds LocalBounds(Transform house, Collider col)
    {
        Bounds lb;
        if (col is BoxCollider box) lb = new Bounds(box.center, box.size);
        else lb = ((MeshCollider)col).sharedMesh.bounds;
        var b = new Bounds(house.InverseTransformPoint(col.transform.TransformPoint(lb.center)), Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            Vector3 p = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            b.Encapsulate(house.InverseTransformPoint(col.transform.TransformPoint(p)));
        }
        return b;
    }

    static void AddBox(GameObject root, string name, Vector3 min, Vector3 max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.layer = root.layer;
        var bc = go.AddComponent<BoxCollider>();
        bc.center = (min + max) * 0.5f;
        bc.size = max - min;
    }

    static Mesh GetOrMakeV9Mesh(StringBuilder sb)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(V9Mesh);
        if (existing != null) return existing;
        var src = AssetDatabase.LoadAssetAtPath<Mesh>(V8Mesh);
        var m = Object.Instantiate(src);
        m.name = "SM_WallDoor_DoorwayV9";
        // V8 doorway (mesh local): x -3.88..-2.12, top at y 3.28 (* 0.624 house scale = 2.05 m). Raise it to 3.85
        // (= 2.40 m); the row at 3.32 above the opening moves with it so no triangle flips.
        var v = m.vertices;
        int moved = 0;
        for (int i = 0; i < v.Length; i++)
        {
            if (v[i].x < -3.89f || v[i].x > -2.11f || v[i].y < 3.2f || v[i].y > 3.84f) continue;
            v[i].y = 3.85f; moved++;
        }
        m.vertices = v;
        m.RecalculateBounds();
        if (!AssetDatabase.IsValidFolder(V9Dir)) AssetDatabase.CreateFolder("Assets/_Game/Art/Hub/Collisions", "V9");
        AssetDatabase.CreateAsset(m, V9Mesh);
        AssetDatabase.SaveAssets();
        sb.Append("V9 mesh made (" + moved + " vertices raised). ");
        return m;
    }
}
