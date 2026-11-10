#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// A1 (2026-11-10): fit every Door_SinglePlank to the wall opening it sits in, measured in the door's own space (x width,
/// y up, z depth). The opening is the open (not wall) region seen straight on, found by rasterising the house's front-facing
/// wall triangles; the door (frame + leaf, closed) is rasterised the same way and whatever opening cell neither covers is a gap.
/// Fit = scale the static Frame so its outer box overlaps the opening by Overlap on the sides and top, then scale the HINGE
/// node (leaf + DoorCollider follow) so the leaf fills the frame's inner hole. HouseDoor only writes the hinge's localRotation,
/// so swing and networking are untouched. Needs the write lock (Docs/Hub/UNITY_WRITE_OWNER.txt).
/// </summary>
public static class DoorFitA1
{
    const float Step = 0.01f, Overlap = 0.02f, LeafTuck = 0.02f, LeafTop = 0.02f;

    public class Gap { public Rect opening, frame, leaf, hole; public float areaCm2; public float left, right, top, bottom; public string note = ""; }

    static Transform Kid(Transform t, string n) { foreach (Transform c in t) if (c.name == n) return c; return null; }

    // inst-local triangles (xy used) of one mesh renderer
    static void Tris(Transform inst, Transform t, List<Vector3> into, bool frontOnly)
    {
        var mf = t.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) return;
        var m = mf.sharedMesh; var vs = m.vertices; var M = inst.worldToLocalMatrix * t.localToWorldMatrix;
        for (int s = 0; s < m.subMeshCount; s++)
        {
            var idx = m.GetIndices(s);
            for (int i = 0; i + 2 < idx.Length; i += 3)
            {
                Vector3 a = M.MultiplyPoint3x4(vs[idx[i]]), b = M.MultiplyPoint3x4(vs[idx[i + 1]]), c = M.MultiplyPoint3x4(vs[idx[i + 2]]);
                if (frontOnly)
                {
                    var n = Vector3.Cross(b - a, c - a); float l = n.magnitude; if (l < 1e-9f || Mathf.Abs(n.z) / l < 0.5f) continue;
                }
                into.Add(a); into.Add(b); into.Add(c);
            }
        }
    }

    static void Fill(bool[,] g, List<Vector3> tris, float x0, float y0, int nx, int ny)
    {
        for (int k = 0; k + 2 < tris.Count; k += 3)
        {
            Vector2 a = tris[k], b = tris[k + 1], c = tris[k + 2];
            int ix0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x, c.x) - x0) / Step)), ix1 = Mathf.Min(nx - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x, c.x) - x0) / Step));
            int iy0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, b.y, c.y) - y0) / Step)), iy1 = Mathf.Min(ny - 1, Mathf.CeilToInt((Mathf.Max(a.y, b.y, c.y) - y0) / Step));
            float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y); if (Mathf.Abs(d) < 1e-12f) continue;
            for (int ix = ix0; ix <= ix1; ix++)
                for (int iy = iy0; iy <= iy1; iy++)
                {
                    float px = x0 + (ix + .5f) * Step, py = y0 + (iy + .5f) * Step;
                    float l1 = ((b.y - c.y) * (px - c.x) + (c.x - b.x) * (py - c.y)) / d, l2 = ((c.y - a.y) * (px - c.x) + (a.x - c.x) * (py - c.y)) / d, l3 = 1f - l1 - l2;
                    if (l1 >= 0 && l2 >= 0 && l3 >= 0) g[ix, iy] = true;
                }
        }
    }

    static Bounds Local(Transform inst, Transform t)
    {
        var mf = t.GetComponent<MeshFilter>(); Bounds b = new Bounds(); bool f = true;
        foreach (var v in mf.sharedMesh.vertices) { var p = inst.InverseTransformPoint(t.TransformPoint(v)); if (f) { b = new Bounds(p, Vector3.zero); f = false; } else b.Encapsulate(p); }
        return b;
    }

    static Rect R(float x0, float x1, float y0, float y1) { return Rect.MinMaxRect(x0, y0, x1, y1); }

    // flood the 4-connected region of cells where blocked==false from (sx,sy); returns the region mask
    static bool[,] Flood(bool[,] blocked, int nx, int ny, int sx, int sy)
    {
        var seen = new bool[nx, ny]; if (blocked[sx, sy]) return seen;
        var st = new Stack<int>(); st.Push(sx * ny + sy); seen[sx, sy] = true;
        while (st.Count > 0)
        {
            int v = st.Pop(), x = v / ny, y = v % ny;
            if (x > 0 && !seen[x - 1, y] && !blocked[x - 1, y]) { seen[x - 1, y] = true; st.Push((x - 1) * ny + y); }
            if (x < nx - 1 && !seen[x + 1, y] && !blocked[x + 1, y]) { seen[x + 1, y] = true; st.Push((x + 1) * ny + y); }
            if (y > 0 && !seen[x, y - 1] && !blocked[x, y - 1]) { seen[x, y - 1] = true; st.Push(x * ny + y - 1); }
            if (y < ny - 1 && !seen[x, y + 1] && !blocked[x, y + 1]) { seen[x, y + 1] = true; st.Push(x * ny + y + 1); }
        }
        return seen;
    }

    static Rect BBox(bool[,] m, int nx, int ny, float x0, float y0)
    {
        int ax = nx, bx = -1, ay = ny, by = -1;
        for (int x = 0; x < nx; x++) for (int y = 0; y < ny; y++) if (m[x, y]) { ax = Mathf.Min(ax, x); bx = Mathf.Max(bx, x); ay = Mathf.Min(ay, y); by = Mathf.Max(by, y); }
        if (bx < 0) return new Rect();
        return R(x0 + ax * Step, x0 + (bx + 1) * Step, y0 + ay * Step, y0 + (by + 1) * Step);
    }

    /// <summary>Measure one Door_SinglePlank instance with the leaf closed. All numbers are metres in door space.</summary>
    public static Gap Measure(Transform inst)
    {
        var g = new Gap(); var house = inst.parent;
        var hg = Kid(inst, "Hinge_F"); var q = hg.localRotation; hg.localRotation = Quaternion.identity;
        var frameT = Kid(inst, "Frame"); var leafT = Kid(hg, "Leaf");
        Bounds fb = Local(inst, frameT), lb = Local(inst, leafT);
        float x0 = fb.center.x - 1.4f, y0 = fb.min.y - 0.4f; int nx = Mathf.RoundToInt(2.8f / Step), ny = Mathf.RoundToInt((fb.size.y + 1.0f) / Step);
        // wall: front-facing triangles of the house within 0.8 m of the door plane, not part of the door
        var wallTris = new List<Vector3>();
        foreach (var rr in house.GetComponentsInChildren<MeshRenderer>())
        {
            if (rr.transform.IsChildOf(inst) || !rr.gameObject.activeInHierarchy) continue;
            if (!rr.bounds.Intersects(new Bounds(inst.position, Vector3.one * 4.5f))) continue;
            var tmp = new List<Vector3>(); Tris(inst, rr.transform, tmp, true);
            for (int k = 0; k + 2 < tmp.Count; k += 3)
            {
                float zmin = Mathf.Min(tmp[k].z, tmp[k + 1].z, tmp[k + 2].z), zmax = Mathf.Max(tmp[k].z, tmp[k + 1].z, tmp[k + 2].z);
                if (zmax < fb.min.z - 0.4f || zmin > fb.max.z + 0.4f) continue;
                wallTris.Add(tmp[k]); wallTris.Add(tmp[k + 1]); wallTris.Add(tmp[k + 2]);
            }
        }
        var wall = new bool[nx, ny]; Fill(wall, wallTris, x0, y0, nx, ny);
        var fTris = new List<Vector3>(); Tris(inst, frameT, fTris, false);
        var lTris = new List<Vector3>(); Tris(inst, leafT, lTris, false);
        var frame = new bool[nx, ny]; Fill(frame, fTris, x0, y0, nx, ny);
        var leaf = new bool[nx, ny]; Fill(leaf, lTris, x0, y0, nx, ny);
        hg.localRotation = q;

        int cx = Mathf.Clamp((int)((fb.center.x - x0) / Step), 0, nx - 1), cy = Mathf.Clamp((int)((fb.center.y - y0) / Step), 0, ny - 1);
        // opening = open region (no wall) containing the door centre, treating the wall as the only barrier
        var open = Flood(wall, nx, ny, cx, cy);
        g.opening = BBox(open, nx, ny, x0, y0);
        g.frame = R(fb.min.x, fb.max.x, fb.min.y, fb.max.y); g.leaf = R(lb.min.x, lb.max.x, lb.min.y, lb.max.y);
        // hole of the frame: region of not-frame cells connected to the centre inside the frame box
        var fblock = new bool[nx, ny];
        for (int x = 0; x < nx; x++) for (int y = 0; y < ny; y++)
            { float px = x0 + (x + .5f) * Step, py = y0 + (y + .5f) * Step; fblock[x, y] = frame[x, y] || px < fb.min.x || px > fb.max.x || py < fb.min.y || py > fb.max.y; }
        g.hole = BBox(Flood(fblock, nx, ny, cx, cy), nx, ny, x0, y0);
        // gaps: opening cells covered by neither frame nor leaf
        var gap = new bool[nx, ny]; int cells = 0;
        for (int x = 0; x < nx; x++) for (int y = 0; y < ny; y++) if (open[x, y] && !frame[x, y] && !leaf[x, y]) { gap[x, y] = true; cells++; }
        g.areaCm2 = cells * Step * Step * 10000f;
        // per-side thickness of the gap strip along the opening edges (max over rows/columns, cm)
        float lmax = 0, rmax = 0, tmax = 0, bmax = 0; var O = g.opening;
        int ox0 = Mathf.RoundToInt((O.xMin - x0) / Step), ox1 = Mathf.RoundToInt((O.xMax - x0) / Step) - 1, oy0 = Mathf.RoundToInt((O.yMin - y0) / Step), oy1 = Mathf.RoundToInt((O.yMax - y0) / Step) - 1;
        for (int y = oy0; y <= oy1; y++)
        {
            int n = 0; for (int x = ox0; x <= ox1 && open[x, y] && gap[x, y]; x++) n++; lmax = Mathf.Max(lmax, n * Step);
            n = 0; for (int x = ox1; x >= ox0 && open[x, y] && gap[x, y]; x--) n++; rmax = Mathf.Max(rmax, n * Step);
        }
        for (int x = ox0; x <= ox1; x++)
        {
            int n = 0; for (int y = oy1; y >= oy0 && open[x, y] && gap[x, y]; y--) n++; tmax = Mathf.Max(tmax, n * Step);
            n = 0; for (int y = oy0; y <= oy1 && open[x, y] && gap[x, y]; y++) n++; bmax = Mathf.Max(bmax, n * Step);
        }
        g.left = lmax * 100f; g.right = rmax * 100f; g.top = tmax * 100f; g.bottom = bmax * 100f;
        return g;
    }

    static string F(Rect r) { return "x[" + r.xMin.ToString("F3") + "," + r.xMax.ToString("F3") + "] y[" + r.yMin.ToString("F3") + "," + r.yMax.ToString("F3") + "] w" + r.width.ToString("F3") + " h" + r.height.ToString("F3"); }

    public static string Describe(Gap g)
    {
        return "opening " + F(g.opening) + "\n    frame   " + F(g.frame) + "\n    hole    " + F(g.hole) + "\n    leaf    " + F(g.leaf) +
               "\n    gap area " + g.areaCm2.ToString("F0") + " cm2, strips (cm) L " + g.left.ToString("F1") + " R " + g.right.ToString("F1") + " top " + g.top.ToString("F1") + " bottom " + g.bottom.ToString("F1");
    }

    public static List<Transform> Doors()
    {
        return Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(t => t.name == "Door_SinglePlank").OrderBy(t => t.parent.name).ToList();
    }

    public static string MeasureAll()
    {
        var sb = new StringBuilder();
        foreach (var d in Doors()) sb.AppendLine(d.parent.name + "\n    " + Describe(Measure(d)));
        return sb.ToString();
    }

    /// <summary>Fit frame to the opening, then leaf to the frame hole. Returns a log; measure again afterwards.</summary>
    public static string FitAll()
    {
        var log = new StringBuilder();
        foreach (var inst in Doors())
        {
            var g = Measure(inst); var O = g.opening;
            var frameT = Kid(inst, "Frame"); var hg = Kid(inst, "Hinge_F");
            Undo.RecordObject(frameT, "A1 door frame fit"); Undo.RecordObject(hg, "A1 door leaf fit");
            // ---- frame: outer box -> opening + Overlap on the sides and top, bottom on the opening floor
            float tx0 = Mathf.Min(g.frame.xMin, O.xMin - Overlap), tx1 = Mathf.Max(g.frame.xMax, O.xMax + Overlap), ty0 = Mathf.Min(g.frame.yMin, O.yMin), ty1 = Mathf.Max(g.frame.yMax, O.yMax + Overlap);
            float sx = (tx1 - tx0) / g.frame.width, sy = (ty1 - ty0) / g.frame.height;
            var s = frameT.localScale; var pos = frameT.localPosition;
            // mesh axes: x = thickness, y = height, z = width (see DoorVariants.Apply); guard the assumption
            float yaw = Mathf.Abs(Mathf.DeltaAngle(frameT.localEulerAngles.y, -90f));
            if (yaw > 1f) { log.AppendLine("SKIP " + inst.parent.name + " frame yaw " + frameT.localEulerAngles.y); continue; }
            frameT.localScale = new Vector3(s.x, s.y * sy, s.z * sx);
            float ax = g.frame.xMin, ay = g.frame.yMin;
            frameT.localPosition = new Vector3(tx0 + (pos.x - ax) * sx, ty0 + (pos.y - ay) * sy, pos.z);
            // ---- leaf: re-measure the hole of the fitted frame, then scale the hinge node
            var g2 = Measure(inst); var H = g2.hole;
            float t0 = O.xMin - LeafTuck, t1 = O.xMax + LeafTuck, b0 = H.yMin, b1 = Mathf.Max(H.yMax, O.yMax) + LeafTop;
            var q = hg.localRotation; hg.localRotation = Quaternion.identity;
            Bounds lb = Local(inst, Kid(hg, "Leaf")); hg.localRotation = q;
            var hs = hg.localScale; var hp = hg.localPosition;
            float u0 = (lb.min.x - hp.x) / hs.x, u1 = (lb.max.x - hp.x) / hs.x, v0 = (lb.min.y - hp.y) / hs.y, v1 = (lb.max.y - hp.y) / hs.y;
            float nsx = (t1 - t0) / (u1 - u0), nsy = (b1 - b0) / (v1 - v0);
            var np = new Vector3(t0 - u0 * nsx, b0 - v0 * nsy, hp.z);
            log.AppendLine(inst.parent.name + ": frame scale x" + sx.ToString("F3") + " y" + sy.ToString("F3") + "; hinge scale (" + hs.x.ToString("F3") + "," + hs.y.ToString("F3") + ")->(" + nsx.ToString("F3") + "," + nsy.ToString("F3") +
                           ") hinge moved dx " + ((np.x - hp.x) * 100f).ToString("F1") + " cm dy " + ((np.y - hp.y) * 100f).ToString("F1") + " cm");
            hg.localScale = new Vector3(nsx, nsy, hs.z); hg.localPosition = np;
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        return log.ToString();
    }

    // ------------------------------------------------------------------ capsule walk test
    public static string CapsuleTest()
    {
        var sb = new StringBuilder(); int pass = 0, total = 0;
        foreach (var hd in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include).Where(m => m != null && m.GetType().Name == "HouseDoor"))
        {
            var house = hd.transform; Transform inst = Kid(house, "Door_SinglePlank") ?? Kid(house, "Door_DoubleCarved"); if (inst == null) continue;
            total++;
            var frame = Kid(inst, "Frame").GetComponent<Renderer>().bounds;
            var snap = hd.GetType().GetMethod("SnapTo");
            Vector3 fwd = inst.forward; float floorY = frame.min.y;
            // which way is outside: away from the house's rendered centre
            var hb = new Bounds(house.position, Vector3.zero); foreach (var r in house.GetComponentsInChildren<Renderer>()) if (!r.transform.IsChildOf(inst)) hb.Encapsulate(r.bounds);
            Vector3 centre = new Vector3(frame.center.x, floorY, frame.center.z); Vector3 outside = Vector3.Dot(centre - hb.center, fwd) > 0 ? fwd : -fwd;
            bool Blocked()
            {
                float rad = 0.3f, h = 1.8f; Vector3 start = centre + outside * 1.2f; start.y = floorY + 0.3f + rad; Vector3 p1 = start, p2 = start + Vector3.up * (h - 2 * rad);
                return Physics.CapsuleCast(p1, p2, rad, -outside, out var hit, 2.4f, ~0, QueryTriggerInteraction.Ignore);
            }
            snap.Invoke(hd, new object[] { false }); Physics.SyncTransforms(); bool closedBlocked = Blocked();
            snap.Invoke(hd, new object[] { true }); Physics.SyncTransforms(); bool openClear = !Blocked();
            snap.Invoke(hd, new object[] { false }); Physics.SyncTransforms();
            bool ok = closedBlocked && openClear; if (ok) pass++;
            sb.AppendLine((ok ? "PASS " : "FAIL ") + house.name + " closedBlocked=" + closedBlocked + " openClear=" + openClear);
        }
        return "capsule test " + pass + "/" + total + "\n" + sb;
    }

    // ------------------------------------------------------------------ temporary hidden camera
    public static string Render(Transform inst, string path, int w = 640, int h = 800)
    {
        var house = inst.parent; var frame = Kid(inst, "Frame").GetComponent<Renderer>().bounds;
        var hb = new Bounds(house.position, Vector3.zero); foreach (var r in house.GetComponentsInChildren<Renderer>()) if (!r.transform.IsChildOf(inst)) hb.Encapsulate(r.bounds);
        Vector3 fwd = inst.forward; Vector3 outside = Vector3.Dot(frame.center - hb.center, fwd) > 0 ? fwd : -fwd;
        var go = new GameObject("A1RenderCam") { hideFlags = HideFlags.HideAndDontSave };
        var rt = new RenderTexture(w, h, 24) { antiAliasing = 1 }; var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        var main = Camera.main; bool asyncPrev = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
        try
        {
            var cam = go.AddComponent<Camera>(); if (main != null) cam.CopyFrom(main);
            var src = main != null ? main.GetComponent("UniversalAdditionalCameraData") : null;
            if (src != null) { var dst = go.AddComponent(src.GetType()); EditorUtility.CopySerialized(src, dst); }
            cam.targetTexture = rt; cam.nearClipPlane = 0.05f; cam.farClipPlane = 80f; cam.fieldOfView = 38f; cam.useOcclusionCulling = false;
            cam.transform.position = frame.center + outside * 3.2f + Vector3.up * 0.05f; cam.transform.LookAt(frame.center, Vector3.up);
            cam.Render(); cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = prev;
            Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
        }
        finally { rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(go); ShaderUtil.allowAsyncCompilation = asyncPrev; }
        return path;
    }
}
#endif
