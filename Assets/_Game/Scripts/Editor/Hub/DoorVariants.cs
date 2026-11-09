#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// B2 door variants for the village houses.
///  - Double door: the carved Slavic-hut door (SM_Door_LOD0) cut into a fixed FRAME plus two LEAVES (left/right),
///    each leaf on its own hinge. One HouseDoor drives both (HouseDoor.hingeB swings the mirror way).
///  - Single door: a planked single leaf (Assets/_Game/Art/Props/Doors/door2) for the other house types.
/// Meshes and prefabs go to Assets/_Game/Art/Hub/Doors. The scene step archives the old SM_Door_Assembly under
/// _Archive_B2 (disabled, old positions in reports/B2B3_archive.csv) and instantiates the prefab per house.
/// Menu: Tools/Reliquary/Doors/*
/// </summary>
public static class DoorVariants
{
    const string Dir = "Assets/_Game/Art/Hub/Doors";
    const string SrcFbx = "Assets/_Game/Art/Hub/Kit/SlavicHut/FantasySlavicHut/Meshes/Building/SM_Door.fbx";
    const string Door2Fbx = "Assets/_Game/Art/Props/Doors/door2.fbx";
    const float Split = 0.002f;           // mesh-space x where the two medallion halves meet
    const string ReportDir = "Docs/Hub/Overnight/reports/";

    struct V { public Vector3 p, n; public Vector2 uv; public Vector4 t; }

    // ---------------------------------------------------------------- assets (no scene write)
    [MenuItem("Tools/Reliquary/Doors/Build Door Assets")]
    public static void BuildAssets()
    {
        Directory.CreateDirectory(Dir);
        var src = LoadMesh(SrcFbx, "SM_Door_LOD0");
        SplitCarved(src, out var frame, out var leafLow, out var leafHigh);
        Save(frame, Dir + "/DoorFrame_Carved.asset");
        Save(leafLow, Dir + "/DoorLeaf_Carved_Low.asset");
        Save(leafHigh, Dir + "/DoorLeaf_Carved_High.asset");
        AssetDatabase.SaveAssets();
        Debug.Log("[DoorVariants] meshes: frame " + frame.vertexCount + " v, low " + leafLow.vertexCount + " v, high " + leafHigh.vertexCount + " v");
    }

    static UnityEngine.Mesh LoadMesh(string fbx, string name)
    {
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx))
            if (o is UnityEngine.Mesh m && m.name == name) return m;
        return null;
    }

    static void Save(UnityEngine.Mesh m, string path)
    {
        var old = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        if (old != null) { EditorUtility.CopySerialized(m, old); EditorUtility.SetDirty(old); }
        else AssetDatabase.CreateAsset(m, path);
    }

    class Builder
    {
        public List<V> v = new List<V>(); public List<int> tri = new List<int>();
        public void Tri(V a, V b, V c) { int i = v.Count; v.Add(a); v.Add(b); v.Add(c); tri.Add(i); tri.Add(i + 1); tri.Add(i + 2); }
        public UnityEngine.Mesh ToMesh(string name, bool tangents)
        {
            var m = new UnityEngine.Mesh { name = name };
            var p = new Vector3[v.Count]; var n = new Vector3[v.Count]; var uv = new Vector2[v.Count]; var t = new Vector4[v.Count];
            for (int i = 0; i < v.Count; i++) { p[i] = v[i].p; n[i] = v[i].n; uv[i] = v[i].uv; t[i] = v[i].t; }
            m.vertices = p; m.normals = n; m.uv = uv; if (tangents) m.tangents = t; m.triangles = tri.ToArray();
            m.RecalculateBounds();
            return m;
        }
    }

    static V Lerp(V a, V b, float k)
    {
        return new V { p = Vector3.Lerp(a.p, b.p, k), n = Vector3.Lerp(a.n, b.n, k).normalized, uv = Vector2.Lerp(a.uv, b.uv, k), t = Vector4.Lerp(a.t, b.t, k) };
    }

    static void ClipTri(V[] tri, Builder lowSide, Builder highSide, List<Vector3> cutPts)
    {
        var low = new List<V>(); var high = new List<V>();
        for (int i = 0; i < 3; i++)
        {
            V a = tri[i], b = tri[(i + 1) % 3];
            float da = a.p.x - Split, db = b.p.x - Split;
            if (da <= 0) low.Add(a); if (da >= 0) high.Add(a);
            if ((da < 0 && db > 0) || (da > 0 && db < 0))
            {
                float k = da / (da - db);
                V c = Lerp(a, b, k); c.p.x = Split;
                low.Add(c); high.Add(c); cutPts.Add(c.p);
            }
        }
        Fan(low, lowSide); Fan(high, highSide);
    }

    static void Fan(List<V> poly, Builder b)
    {
        for (int i = 1; i + 1 < poly.Count; i++)
        {
            if (Vector3.Cross(poly[i].p - poly[0].p, poly[i + 1].p - poly[0].p).sqrMagnitude < 1e-12f) continue;
            b.Tri(poly[0], poly[i], poly[i + 1]);
        }
    }

    static int[] par;
    static int Find(int a) { while (par[a] != a) { par[a] = par[par[a]]; a = par[a]; } return a; }

    static void SplitCarved(UnityEngine.Mesh m, out UnityEngine.Mesh frame, out UnityEngine.Mesh leafLow, out UnityEngine.Mesh leafHigh)
    {
        var verts = m.vertices; var nor = m.normals; var uvs = m.uv; var tang = m.tangents; var tr = m.triangles;
        bool hasT = tang != null && tang.Length == verts.Length;
        var key = new Dictionary<string, int>(); var wid = new int[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            string k = Mathf.Round(verts[i].x * 1000) + "," + Mathf.Round(verts[i].y * 1000) + "," + Mathf.Round(verts[i].z * 1000);
            if (!key.TryGetValue(k, out int id)) { id = key.Count; key[k] = id; }
            wid[i] = id;
        }
        par = new int[key.Count]; for (int i = 0; i < par.Length; i++) par[i] = i;
        for (int t = 0; t < tr.Length; t += 3) { int a = Find(wid[tr[t]]); par[Find(wid[tr[t + 1]])] = a; par[Find(wid[tr[t + 2]])] = Find(a); }
        var bounds = new Dictionary<int, Bounds>();
        for (int t = 0; t < tr.Length; t++)
        {
            int r = Find(wid[tr[t]]); var p = verts[tr[t]];
            if (!bounds.TryGetValue(r, out var b)) bounds[r] = new Bounds(p, Vector3.zero); else { b.Encapsulate(p); bounds[r] = b; }
        }
        var fb = new Builder(); var lo = new Builder(); var hi = new Builder();
        var cutLo = new List<Vector3>(); var cutHi = new List<Vector3>();
        Bounds board = default; Vector2 woodUv = Vector2.zero; int woodN = 0;
        foreach (var kv in bounds)
        {
            var bb = kv.Value;
            bool isFrame = bb.max.y < 0.3f || (bb.size.y > 3.2f && bb.size.x < 0.3f) || bb.min.y > 3.15f;
            bool isBoard = !isFrame && bb.size.x > 2.0f;
            if (isBoard) board = bb;
        }
        for (int t = 0; t < tr.Length; t += 3)
        {
            var tri = new V[3];
            for (int j = 0; j < 3; j++) { int i = tr[t + j]; tri[j] = new V { p = verts[i], n = nor[i], uv = uvs[i], t = hasT ? tang[i] : new Vector4(0, 0, 1, 1) }; }
            int r = Find(wid[tr[t]]); var bb = bounds[r];
            bool isFrame = bb.max.y < 0.3f || (bb.size.y > 3.2f && bb.size.x < 0.3f) || bb.min.y > 3.15f;
            bool isBoard = !isFrame && bb.size.x > 2.0f;
            if (isFrame) fb.Tri(tri[0], tri[1], tri[2]);
            else if (isBoard)
            {
                ClipTri(tri, lo, hi, cutLo);
                for (int j = 0; j < 3; j++) { woodUv += tri[j].uv; woodN++; }
            }
            else
            {
                float cx = (tri[0].p.x + tri[1].p.x + tri[2].p.x) / 3f;
                if (cx < Split) lo.Tri(tri[0], tri[1], tri[2]); else hi.Tri(tri[0], tri[1], tri[2]);
            }
        }
        if (woodN > 0) woodUv /= woodN;
        // caps for the cut faces of the board (rectangle over the cut section)
        if (cutLo.Count > 0)
        {
            float y0 = float.MaxValue, y1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (var p in cutLo) { y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y); z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z); }
            Cap(lo, Vector3.right, y0, y1, z0, z1, woodUv);
            Cap(hi, Vector3.left, y0, y1, z0, z1, woodUv);
        }
        frame = fb.ToMesh("DoorFrame_Carved", hasT);
        leafLow = lo.ToMesh("DoorLeaf_Carved_Low", hasT);
        leafHigh = hi.ToMesh("DoorLeaf_Carved_High", hasT);
    }

    static void Cap(Builder b, Vector3 normal, float y0, float y1, float z0, float z1, Vector2 uv)
    {
        V Mk(float y, float z) { return new V { p = new Vector3(Split, y, z), n = normal, uv = uv, t = new Vector4(0, 0, 1, 1) }; }
        V a = Mk(y0, z0), c = Mk(y1, z0), d = Mk(y1, z1), e = Mk(y0, z1);
        void T(V p, V q, V r) { if (Vector3.Dot(Vector3.Cross(q.p - p.p, r.p - p.p), normal) > 0) b.Tri(p, q, r); else b.Tri(p, r, q); }
        T(a, c, d); T(a, d, e);
    }

    // ---------------------------------------------------------------- prefabs
    static GameObject MakeNode(string name, Transform parent)
    {
        var g = new GameObject(name); g.transform.SetParent(parent, false); return g;
    }

    static void SetMesh(GameObject g, UnityEngine.Mesh m, Material mat)
    {
        var mf = g.GetComponent<MeshFilter>(); if (mf == null) mf = g.AddComponent<MeshFilter>(); mf.sharedMesh = m;
        var mr = g.GetComponent<MeshRenderer>(); if (mr == null) mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
    }

    [MenuItem("Tools/Reliquary/Doors/Build Door Prefabs")]
    public static void BuildPrefabs()
    {
        BuildAssets();
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Village/Materials/Astra_M_Door.mat");
        var frame = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(Dir + "/DoorFrame_Carved.asset");
        var lo = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(Dir + "/DoorLeaf_Carved_Low.asset");
        var hi = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(Dir + "/DoorLeaf_Carved_High.asset");
        var ps = EditorSceneManager.NewPreviewScene();
        try
        {
            // double
            var root = new GameObject("Door_DoubleCarved"); SceneManager.MoveGameObjectToScene(root, ps);
            SetMesh(MakeNode("Frame", root.transform), frame, mat);
            foreach (var hn in new[] { "Hinge_F", "Hinge_R" })
            {
                var h = MakeNode(hn, root.transform);
                var leaf = MakeNode("Leaf", h.transform);
                SetMesh(leaf, hn == "Hinge_F" ? hi : lo, mat);   // after the 180 deg turn mesh +x (High) is house -x
                MakeNode("DoorCollider", h.transform).AddComponent<BoxCollider>();
            }
            PrefabUtility.SaveAsPrefabAsset(root, Dir + "/Door_DoubleCarved.prefab");
            // single
            var d2 = AssetDatabase.LoadAssetAtPath<GameObject>(Door2Fbx);
            UnityEngine.Mesh d2Frame = null, d2Leaf = null; Material[] d2FrameMats = null, d2LeafMats = null;
            foreach (var mf in d2.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh.name == "doorcorner") { d2Frame = mf.sharedMesh; d2FrameMats = r.sharedMaterials; }
                else { d2Leaf = mf.sharedMesh; d2LeafMats = r.sharedMaterials; }
            }
            var s = new GameObject("Door_SinglePlank"); SceneManager.MoveGameObjectToScene(s, ps);
            var sf = MakeNode("Frame", s.transform); sf.AddComponent<MeshFilter>().sharedMesh = d2Frame; sf.AddComponent<MeshRenderer>().sharedMaterials = d2FrameMats;
            var sh = MakeNode("Hinge_F", s.transform);
            var sl = MakeNode("Leaf", sh.transform); sl.AddComponent<MeshFilter>().sharedMesh = d2Leaf; sl.AddComponent<MeshRenderer>().sharedMaterials = d2LeafMats;
            MakeNode("DoorCollider", sh.transform).AddComponent<BoxCollider>();
            PrefabUtility.SaveAsPrefabAsset(s, Dir + "/Door_SinglePlank.prefab");
        }
        finally { EditorSceneManager.ClosePreviewScene(ps); }
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Debug.Log("[DoorVariants] prefabs saved in " + Dir);
    }

    // ---------------------------------------------------------------- scene (needs the write lock)
    static Transform FindChild(Transform t, string name) { foreach (Transform c in t) if (c.name == name) return c; return null; }

    static string PathOf(Transform t) { string s = t.name; for (var p = t.parent; p != null; p = p.parent) s = p.name + "/" + s; return s; }

    public static bool IsSingle(string houseName)
    {
        return houseName.Contains("Thatch") || houseName.Contains("Herbalist") || houseName.Contains("AncientStone");
    }

    [MenuItem("Tools/Reliquary/Doors/Apply To Scene (needs write lock)")]
    public static void ApplyToScene() { Apply(null); }

    /// <summary>Applies to every house with a HouseDoor, or only to the one named. Returns a log.</summary>
    public static string Apply(string onlyHouse)
    {
        var log = new StringBuilder();
        var dbl = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "/Door_DoubleCarved.prefab");
        var sgl = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "/Door_SinglePlank.prefab");
        var loMesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(Dir + "/DoorLeaf_Carved_Low.asset");
        var hiMesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(Dir + "/DoorLeaf_Carved_High.asset");
        var srcMesh = LoadMesh(SrcFbx, "SM_Door_LOD0");
        var d2 = AssetDatabase.LoadAssetAtPath<GameObject>(Door2Fbx);
        UnityEngine.Mesh d2Frame = null, d2Leaf = null; Transform d2FrameT = null;
        foreach (var mf in d2.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh.name == "doorcorner") { d2Frame = mf.sharedMesh; d2FrameT = mf.transform; } else d2Leaf = mf.sharedMesh;

        GameObject archive = GameObject.Find("_Archive_B2");
        if (archive == null) { archive = new GameObject("_Archive_B2"); Undo.RegisterCreatedObjectUndo(archive, "B2 archive"); }
        var csv = new StringBuilder();
        string csvPath = ReportDir + "B2B3_archive.csv";
        if (File.Exists(csvPath)) csv.Append(File.ReadAllText(csvPath)); else csv.AppendLine("what,old_path,old_local_pos,old_local_rot,new");

        int done = 0;
        foreach (var hd in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
        {
            if (hd == null || hd.GetType().Name != "HouseDoor") continue;
            var house = hd.transform;
            if (onlyHouse != null && house.name != onlyHouse) continue;
            var oldAsm = FindChild(house, "SM_Door_Assembly");
            if (oldAsm == null) { log.AppendLine("SKIP " + house.name + " (no SM_Door_Assembly, maybe done)"); continue; }
            var oldLod = oldAsm.GetComponentInChildren<MeshFilter>(true);
            if (oldLod == null) { log.AppendLine("SKIP " + house.name + " (no door mesh)"); continue; }
            var so0 = new SerializedObject(hd);
            var oldHinge = so0.FindProperty("hinge").objectReferenceValue as Transform;
            if (oldHinge != null) oldHinge.localRotation = Quaternion.identity;   // measure closed
            var oldCol = oldAsm.GetComponentInChildren<BoxCollider>(true);
            int colLayer = oldCol != null ? oldCol.gameObject.layer : 0; bool colTrig = oldCol != null && oldCol.isTrigger;

            // old leaf placement in assembly space
            Matrix4x4 M = oldAsm.worldToLocalMatrix * oldLod.transform.localToWorldMatrix;
            Vector3 pos = M.GetColumn(3);
            Vector3 sc = new Vector3(M.GetColumn(0).magnitude, M.GetColumn(1).magnitude, M.GetColumn(2).magnitude);
            Quaternion rot = Quaternion.LookRotation(M.GetColumn(2) / sc.z, M.GetColumn(1) / sc.y);
            Matrix4x4 Told = Matrix4x4.TRS(pos, rot, sc);
            Vector3 asmWorldPos = oldAsm.position; Quaternion asmWorldRot = oldAsm.rotation;
            bool single = IsSingle(house.name);

            // archive old assembly (keep world pose)
            csv.AppendLine("door_assembly," + PathOf(oldAsm) + "," + oldAsm.localPosition.ToString("F3").Replace(",", ";") + "," + oldAsm.localEulerAngles.ToString("F1").Replace(",", ";") + "," + (single ? "Door_SinglePlank" : "Door_DoubleCarved"));
            var arch = new GameObject(house.name + "_SM_Door_Assembly_old"); arch.transform.SetParent(archive.transform, false);
            Undo.RegisterCreatedObjectUndo(arch, "B2 archive");
            Undo.SetTransformParent(oldAsm, arch.transform, "B2 archive door");
            oldAsm.gameObject.SetActive(false);

            // new door under the house at the same pose
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(single ? sgl : dbl, house);
            Undo.RegisterCreatedObjectUndo(inst, "B2 door");
            inst.name = single ? "Door_SinglePlank" : "Door_DoubleCarved";
            inst.transform.SetPositionAndRotation(asmWorldPos, asmWorldRot);
            inst.transform.localScale = Vector3.one;
            Transform hingeF = FindChild(inst.transform, "Hinge_F"), hingeR = FindChild(inst.transform, "Hinge_R");
            var frame = FindChild(inst.transform, "Frame");

            if (!single)
            {
                // leaf pivots at the outer edges of the board (mesh space), z in the middle of the board thickness
                float xa = -1.246f + 0.04f, xb = 1.204f - 0.04f, zc = -0.713f;
                Vector3 pa = Told.MultiplyPoint(new Vector3(xa, 0f, zc)); Vector3 pb = Told.MultiplyPoint(new Vector3(xb, 0f, zc));
                Vector3 hL = pa.x < pb.x ? pa : pb, hR = pa.x < pb.x ? pb : pa;   // house-left / house-right pivots (assembly x)
                pa.y = pb.y = hL.y = hR.y = pos.y;
                SetNode(frame, Told, pos);
                PlaceLeaf(hingeF, hL, Told, hiMesh, colLayer, colTrig);
                PlaceLeaf(hingeR, hR, Told, loMesh, colLayer, colTrig);
                // sanity: the left hinge must carry the piece that lies at house-left
                CheckSide(hingeF, house, "left", log); CheckSide(hingeR, house, "right", log);
            }
            else
            {
                // fit door2 frame (outer) to the old door outer box
                Vector3 oldC = Told.MultiplyPoint(srcMesh.bounds.center);
                Vector3 oldS = new Vector3(Mathf.Abs(sc.x) * srcMesh.bounds.size.x, Mathf.Abs(sc.y) * srcMesh.bounds.size.y, Mathf.Abs(sc.z) * srcMesh.bounds.size.z);
                Bounds fb = d2Frame.bounds;
                float wide = oldS.x / fb.size.z, high = oldS.y / fb.size.y, thick = Mathf.Min(0.7f, oldS.z / fb.size.x);
                Quaternion q = Quaternion.Euler(0f, -90f, 0f);
                Vector3 s3 = new Vector3(thick, high, wide);              // mesh axes: x = thickness, y = height, z = width
                Matrix4x4 Tn0 = Matrix4x4.TRS(Vector3.zero, q, s3);
                Vector3 npos = oldC - Tn0.MultiplyPoint(fb.center);
                Matrix4x4 Tn = Matrix4x4.TRS(npos, q, s3);
                SetNode(frame, Tn, npos);
                Vector3 hinge = Tn.MultiplyPoint(new Vector3(0f, fb.center.y, 0.025f));
                hingeF.localPosition = hinge; hingeF.localRotation = Quaternion.identity;
                var leaf = FindChild(hingeF, "Leaf");
                leaf.localPosition = npos - hinge; leaf.localRotation = q; leaf.localScale = s3;
                // collider from the leaf mesh
                var lb = d2Leaf.bounds; var c0 = leaf.localPosition;
                Vector3 cmin = new Vector3(1e9f, 1e9f, 1e9f), cmax = -cmin;
                foreach (var cx in new[] { lb.min.x, lb.max.x }) foreach (var cy in new[] { lb.min.y, lb.max.y }) foreach (var cz in new[] { lb.min.z, lb.max.z })
                { var w = leaf.localPosition + q * Vector3.Scale(s3, new Vector3(cx, cy, cz)); cmin = Vector3.Min(cmin, w); cmax = Vector3.Max(cmax, w); }
                var col = FindChild(hingeF, "DoorCollider"); var bc = col.GetComponent<BoxCollider>();
                bc.center = (cmin + cmax) * 0.5f; bc.size = new Vector3(cmax.x - cmin.x, cmax.y - cmin.y, Mathf.Max(0.12f, cmax.z - cmin.z)); bc.isTrigger = colTrig; col.gameObject.layer = colLayer;
                // door2's frame (fb.size.x thick) : no collider needed
                hingeR = null;
                FitSingleLeaf(hingeF);
            }

            // HouseDoor wiring (single HouseDoor per door; second leaf via hingeB)
            Undo.RecordObject(hd, "B2 door wiring");
            var so = new SerializedObject(hd);
            so.FindProperty("hinge").objectReferenceValue = hingeF;
            so.FindProperty("hingeB").objectReferenceValue = hingeR;
            so.ApplyModifiedProperties();
            hd.GetType().GetMethod("SnapTo").Invoke(hd, new object[] { false });
            EditorUtility.SetDirty(hd);
            log.AppendLine("OK " + house.name + " -> " + inst.name);
            done++;
        }
        File.WriteAllText(csvPath, csv.ToString());
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        log.Insert(0, "doors applied: " + done + "\n");
        return log.ToString();
    }

    // S1 (11-09): the Door_SinglePlank leaf left see-through slivers beside the frame posts and a thin gap at the top.
    // The leaf is widened/raised by scaling its HINGE node (leaf + DoorCollider scale with it; HouseDoor only writes the
    // hinge's localRotation, so swing and networking are untouched). Hinge x moves out by LeftBias of the extra width so
    // both sides gain; the bottom edge stays on the sill.
    public const float SingleWidthScale = 1.3f, SingleHeightScale = 1.02f, SingleLeftBias = 0.5f;

    /// <summary>Idempotent: does nothing when the hinge already carries a non-identity scale.</summary>
    public static bool FitSingleLeaf(Transform hinge)
    {
        if (hinge == null || !Mathf.Approximately(hinge.localScale.x, 1f) || !Mathf.Approximately(hinge.localScale.y, 1f)) return false;
        var leaf = FindChild(hinge, "Leaf"); var inst = hinge.parent;
        var mf = leaf.GetComponent<MeshFilter>();
        float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue;
        var q = hinge.localRotation; hinge.localRotation = Quaternion.identity;   // measure closed
        foreach (var v in mf.sharedMesh.vertices)
        {
            var p = inst.InverseTransformPoint(leaf.TransformPoint(v));
            x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); y0 = Mathf.Min(y0, p.y);
        }
        hinge.localRotation = q;
        float w = x1 - x0; var hp = hinge.localPosition;
        hinge.localScale = new Vector3(SingleWidthScale, SingleHeightScale, 1f);
        hinge.localPosition = new Vector3(hp.x - SingleLeftBias * (SingleWidthScale - 1f) * w, y0 - SingleHeightScale * (y0 - hp.y), hp.z);
        return true;
    }

    [MenuItem("Tools/Reliquary/Doors/Refit Single Doors (needs write lock)")]
    public static void RefitSingles()
    {
        int n = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            if (t.name == "Door_SinglePlank") { var h = FindChild(t, "Hinge_F"); Undo.RecordObject(h, "S1 door fit"); if (FitSingleLeaf(h)) n++; }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("[DoorVariants] refit single doors: " + n);
    }

    static void SetNode(Transform t, Matrix4x4 m, Vector3 pos)
    {
        t.localPosition = pos;
        Vector3 s = new Vector3(m.GetColumn(0).magnitude, m.GetColumn(1).magnitude, m.GetColumn(2).magnitude);
        t.localRotation = Quaternion.LookRotation(m.GetColumn(2) / s.z, m.GetColumn(1) / s.y);
        t.localScale = s;
    }

    static void PlaceLeaf(Transform hinge, Vector3 hingePos, Matrix4x4 Told, UnityEngine.Mesh mesh, int layer, bool trig)
    {
        hinge.localPosition = hingePos; hinge.localRotation = Quaternion.identity; hinge.localScale = Vector3.one;
        var leaf = FindChild(hinge, "Leaf");
        Vector3 s = new Vector3(Told.GetColumn(0).magnitude, Told.GetColumn(1).magnitude, Told.GetColumn(2).magnitude);
        Vector3 tp = Told.GetColumn(3);
        leaf.localPosition = tp - hingePos;
        leaf.localRotation = Quaternion.LookRotation(Told.GetColumn(2) / s.z, Told.GetColumn(1) / s.y);
        leaf.localScale = s;
        // collider: bounds of the leaf mesh in hinge space
        Vector3 cmin = new Vector3(1e9f, 1e9f, 1e9f), cmax = -cmin;
        var lb = mesh.bounds;
        foreach (var cx in new[] { lb.min.x, lb.max.x }) foreach (var cy in new[] { lb.min.y, lb.max.y }) foreach (var cz in new[] { lb.min.z, lb.max.z })
        { var w = leaf.localPosition + leaf.localRotation * Vector3.Scale(s, new Vector3(cx, cy, cz)); cmin = Vector3.Min(cmin, w); cmax = Vector3.Max(cmax, w); }
        var col = FindChild(hinge, "DoorCollider"); var bc = col.GetComponent<BoxCollider>();
        bc.center = (cmin + cmax) * 0.5f; bc.size = new Vector3(cmax.x - cmin.x, cmax.y - cmin.y, Mathf.Max(0.12f, cmax.z - cmin.z));
        bc.isTrigger = trig; col.gameObject.layer = layer;
    }

    static void CheckSide(Transform hinge, Transform house, string side, StringBuilder log)
    {
        var mf = FindChild(hinge, "Leaf").GetComponent<MeshFilter>();
        Vector3 c = house.InverseTransformPoint(mf.GetComponent<Renderer>().bounds.center);
        float hx = house.InverseTransformPoint(hinge.position).x;
        bool ok = side == "left" ? c.x > hx : c.x < hx;
        if (!ok) log.AppendLine("  !! leaf of the " + side + " hinge extends the wrong way (c.x " + c.x.ToString("F2") + " hinge " + hx.ToString("F2") + ")");
    }
}
#endif
