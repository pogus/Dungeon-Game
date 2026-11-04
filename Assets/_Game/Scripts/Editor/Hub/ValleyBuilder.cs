#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Phase A blockout of "The Reclaimed Kingdom" (approved plan, 2026-11-02): rearranges the whole Ground valley.
/// Everything the tool moves, scales or archives gets a ValleyOrigin marker so Remove() puts it back exactly.
/// Data (regions, paths, bridges, buildings, pois) lives in ValleyData.cs. Menu: Tools/Reliquary/Valley.
/// </summary>
public static partial class ValleyBuilder
{
    public const string RootName = "VALLEY_Reclaimed";
    public const string ArchiveName = "ARCHIVE_Valley_Originals";
    const string Dir = "Assets/_Game/Art/Hub/Valley/";
    static readonly System.Globalization.CultureInfo CI = System.Globalization.CultureInfo.InvariantCulture;

    static MeshCollider ground;
    static Transform root, archive, reused;
    static System.Random rng;
    static StringBuilder L;
    static Bounds boxA, boxB;               // pyramid footprints after placement (xz used)
    static readonly List<Vector4> pathSamples = new List<Vector4>();   // x, z, halfWidth, kind
    static readonly List<Vector3> bldCentres = new List<Vector3>();    // x, z, footprint
    static readonly List<Vector2[]> bridgeSegs = new List<Vector2[]>();
    static readonly List<string> regType = new List<string>();
    static readonly List<List<Vector2>> regPoly = new List<List<Vector2>>();
    static readonly List<string> regId = new List<string>();

    // ------------------------------------------------------------------ helpers
    static void Log(string s) { L.AppendLine(s); }
    static float GY(float x, float z)
    {
        return ground.Raycast(new Ray(new Vector3(x, 400, z), Vector3.down), out var h, 700f) ? h.point.y : float.NaN;
    }
    static List<Vector2> Pts(string s)
    {
        var l = new List<Vector2>();
        foreach (var p in s.Split(';')) { var a = p.Split(','); l.Add(new Vector2(float.Parse(a[0], CI), float.Parse(a[1], CI))); }
        return l;
    }
    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
    static Material M(string name, Color c, bool cullOff = false)
    {
        EnsureFolder(Dir + "Materials");
        string p = Dir + "Materials/VB_" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.05f); m.enableInstancing = true;
        if (cullOff) m.SetFloat("_Cull", 0);
        EditorUtility.SetDirty(m);
        return m;
    }
    static Mesh PrismMesh()
    {
        EnsureFolder(Dir + "Meshes");
        string p = Dir + "Meshes/VB_Prism.asset";
        var m = AssetDatabase.LoadAssetAtPath<Mesh>(p);
        if (m != null) return m;
        m = new Mesh { name = "VB_Prism" };
        var v = new List<Vector3>(); var t = new List<int>();
        System.Action<Vector3, Vector3, Vector3> tri = (a, b, c) => { int i = v.Count; v.Add(a); v.Add(b); v.Add(c); t.Add(i); t.Add(i + 1); t.Add(i + 2); };
        System.Action<Vector3, Vector3, Vector3, Vector3> quad = (a, b, c, d) => { tri(a, b, c); tri(a, c, d); };
        var a0 = new Vector3(-.5f, 0, -.5f); var b0 = new Vector3(.5f, 0, -.5f); var r0 = new Vector3(0, 1, -.5f);
        var a1 = new Vector3(-.5f, 0, .5f); var b1 = new Vector3(.5f, 0, .5f); var r1 = new Vector3(0, 1, .5f);
        tri(a0, r0, b0); tri(b1, r1, a1);
        quad(a0, a1, r1, r0); quad(b0, r0, r1, b1);
        m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, p);
        return m;
    }
    static GameObject Box(string n, Transform parent, Vector3 lp, Vector3 size, Material mat, bool col, float yaw = 0, float pitch = 0)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n;
        g.transform.SetParent(parent, false); g.transform.localPosition = lp; g.transform.localRotation = Quaternion.Euler(pitch, yaw, 0); g.transform.localScale = size;
        g.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (!col) Object.DestroyImmediate(g.GetComponent<Collider>());
        return g;
    }
    static GameObject Roof(string n, Transform parent, Vector3 lp, Vector3 size, Material mat, float yaw = 0)
    {
        var g = new GameObject(n);
        g.transform.SetParent(parent, false); g.transform.localPosition = lp; g.transform.localRotation = Quaternion.Euler(0, yaw, 0); g.transform.localScale = size;
        g.AddComponent<MeshFilter>().sharedMesh = PrismMesh(); g.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return g;
    }
    static GameObject Blob(string n, Transform parent, Vector3 wp, Vector3 size, Material mat)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); g.name = n;
        g.transform.SetParent(parent, false); g.transform.position = wp; g.transform.localScale = size;
        g.GetComponent<MeshRenderer>().sharedMaterial = mat; Object.DestroyImmediate(g.GetComponent<Collider>());
        return g;
    }
    static Transform Group(string n, Transform parent)
    {
        var g = new GameObject(n); g.transform.SetParent(parent, false); return g.transform;
    }
    static bool PIP(float x, float z, List<Vector2> poly)
    {
        bool c = false;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            if ((poly[i].y > z) != (poly[j].y > z) && x < (poly[j].x - poly[i].x) * (z - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) c = !c;
        return c;
    }
    static float SegD(Vector2 p, Vector2 a, Vector2 b)
    {
        var v = b - a; float l = v.sqrMagnitude; float t = l < 1e-6f ? 0 : Mathf.Clamp01(Vector2.Dot(p - a, v) / l);
        return (p - (a + v * t)).magnitude;
    }
    // river centreline x, z, width (measured from the spline)
    static readonly Vector3[] Riv = { new Vector3(-54, 393, 10), new Vector3(-19, 361, 10), new Vector3(15, 341, 10), new Vector3(41, 319, 10), new Vector3(63, 291, 33), new Vector3(111, 271, 23), new Vector3(153, 291, 16), new Vector3(190, 288, 19), new Vector3(216, 261, 14), new Vector3(256, 233, 10) };
    static void River(float x, float z, out float dist, out float width)
    {
        dist = 1e9f; width = 10;
        for (int i = 0; i < Riv.Length - 1; i++)
        {
            float d = SegD(new Vector2(x, z), new Vector2(Riv[i].x, Riv[i].y), new Vector2(Riv[i + 1].x, Riv[i + 1].y));
            if (d < dist) { dist = d; width = (Riv[i].z + Riv[i + 1].z) / 2f; }
        }
    }
    static Vector2 CR(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }
    static List<Vector2> Spline(List<Vector2> p)
    {
        var o = new List<Vector2>();
        for (int i = 0; i < p.Count - 1; i++)
        {
            var p0 = p[Mathf.Max(0, i - 1)]; var p1 = p[i]; var p2 = p[i + 1]; var p3 = p[Mathf.Min(p.Count - 1, i + 2)];
            int n = Mathf.Max(2, Mathf.CeilToInt((p2 - p1).magnitude / 2f));
            for (int k = 0; k < n; k++) o.Add(CR(p0, p1, p2, p3, (float)k / n));
        }
        o.Add(p[p.Count - 1]);
        return o;
    }
    static float PathHalfWidth(string kind) { return kind == "main" ? 2.6f : kind == "road" ? 3.6f : kind == "lane" ? 1.7f : 0.85f; }
    static float PtRectDist(float px, float pz, float cx, float cz, float w, float d, float yaw)
    {
        float th = yaw * Mathf.Deg2Rad, c = Mathf.Cos(th), sn = Mathf.Sin(th);
        float lx = (px - cx) * c - (pz - cz) * sn, lz = (px - cx) * sn + (pz - cz) * c;
        float dx = Mathf.Max(Mathf.Abs(lx) - w / 2f, 0), dz = Mathf.Max(Mathf.Abs(lz) - d / 2f, 0); return Mathf.Sqrt(dx * dx + dz * dz);
    }
    static readonly List<float[]> bldRects = new List<float[]>();   // x, z, w, d, yaw

    // ------------------------------------------------------------------ origin tracking
    static ValleyOrigin Track(Transform t)
    {
        var o = t.GetComponent<ValleyOrigin>();
        if (o != null) return o;
        o = t.gameObject.AddComponent<ValleyOrigin>();
        o.parentRef = t.parent; o.siblingIndex = t.GetSiblingIndex();
        o.localPosition = t.localPosition; o.localRotation = t.localRotation; o.localScale = t.localScale; o.wasActive = t.gameObject.activeSelf;
        return o;
    }
    static void ToArchive(Transform t)
    {
        if (t == null) return;
        Track(t); t.SetParent(archive, true);
    }
    public static string Remove()
    {
        var sb = new StringBuilder();
        var origins = Object.FindObjectsByType<ValleyOrigin>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var o in origins)
        {
            var t = o.transform;
            if (t.root.name == "MARKET_Astra" || PropsAstra.Protected(t)) continue;
            t.SetParent(o.parentRef, false);
            t.localPosition = o.localPosition; t.localRotation = o.localRotation; t.localScale = o.localScale;
            if (o.parentRef != null) t.SetSiblingIndex(Mathf.Min(o.siblingIndex, o.parentRef.childCount - 1));
            t.gameObject.SetActive(o.wasActive);
        }
        foreach (var o in origins) if (o.transform.root.name != "MARKET_Astra" && !PropsAstra.Protected(o.transform)) Object.DestroyImmediate(o);
        foreach (var n in new[] { RootName, ArchiveName }) { var g = GameObject.Find(n); if (g == null) foreach (var x in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (x.name == n && x.parent == null) { g = x.gameObject; break; } if (g != null) Object.DestroyImmediate(g); }
        sb.AppendLine("restored " + origins.Length + " objects, removed valley root and archive");
        return sb.ToString();
    }

    // ------------------------------------------------------------------ footprint placement
    static void Footprint(GameObject go, out Vector3 centre, out Vector3 size, out float baseY)
    {
        var rs = go.GetComponentsInChildren<Renderer>(); baseY = float.MaxValue;
        foreach (var r in rs) baseY = Mathf.Min(baseY, r.bounds.min.y);
        Bounds b = new Bounds(); bool has = false;
        foreach (var r in rs) if (r.bounds.min.y < baseY + 4f) { if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds); }
        centre = b.center; size = b.size;
    }
    static Bounds PlaceTemple(string name, float tx, float tz, float scaleMul, float sink, float yawAdd, bool useMax = false)
    {
        var go = GameObject.Find(name);
        Track(go.transform);
        Footprint(go, out var c, out var sz, out var baseY);
        if (!Mathf.Approximately(scaleMul, 1f))
        {
            var pivot = new Vector3(c.x, baseY, c.z);
            go.transform.localScale *= scaleMul;
            go.transform.position = pivot + (go.transform.position - pivot) * scaleMul;
            Footprint(go, out c, out sz, out baseY);
        }
        if (!Mathf.Approximately(yawAdd, 0f)) { go.transform.RotateAround(new Vector3(c.x, baseY, c.z), Vector3.up, yawAdd); Footprint(go, out c, out sz, out baseY); }
        float gmin = 1e9f, gmax = -1e9f;
        for (float x = tx - sz.x / 2; x <= tx + sz.x / 2; x += 4) for (float z = tz - sz.z / 2; z <= tz + sz.z / 2; z += 4) { float y = GY(x, z); if (!float.IsNaN(y)) { gmin = Mathf.Min(gmin, y); gmax = Mathf.Max(gmax, y); } }
        go.transform.position += new Vector3(tx - c.x, (useMax ? gmax - 0.05f : gmin - sink) - baseY, tz - c.z);
        Physics.SyncTransforms();
        Footprint(go, out c, out sz, out baseY);
        Log(name + ": footprint centre " + c.ToString("F0") + " size " + sz.ToString("F0") + " base y " + baseY.ToString("F1") + " ground under it " + gmin.ToString("F1") + ".." + gmax.ToString("F1") + " scale " + go.transform.localScale.ToString("F2"));
        return new Bounds(c, sz);
    }

    // ------------------------------------------------------------------ STEP 1: archive + monuments
    public static string Step1(float bScale, float bx, float bz)
    {
        L = new StringBuilder();
        Remove();
        ground = GameObject.Find("ground").GetComponent<MeshCollider>();
        archive = new GameObject(ArchiveName).transform; archive.gameObject.SetActive(false);
        root = new GameObject(RootName).transform; reused = Group("Reused", root);
        var hub = GameObject.Find("HUB_KeepersCourt");
        if (hub != null)
        {
            var lay = hub.transform.Find("Layout");
            // extract reused pieces first
            var plaza = lay.Find("Plaza");
            foreach (var n in new[] { "FountainRim", "FountainWater", "ST_Prop_Statue_02" }) { var t = plaza.Find(n); if (t != null) { Track(t); t.SetParent(reused, true); } }
            var wings = lay.Find("Wings");
            foreach (var kind in new[] { "Archive", "Equipment", "Quest", "Social" })
            {
                if (kind == "Quest" && PropsAstra.HasPavilion) continue;
                var zone = wings.Find("Zone_" + kind); var plinth = wings.Find("Plinth_" + kind); var step = wings.Find("Step_" + kind);
                var cont = new GameObject("Pavilion_" + kind).transform; cont.SetParent(reused, false); cont.position = zone.position;
                foreach (var t in new[] { zone, plinth, step }) { Track(t); t.SetParent(cont, true); }
            }
            ToArchive(plaza); ToArchive(lay.Find("Path")); ToArchive(lay.Find("Walls")); ToArchive(wings);
            ToArchive(hub.transform.Find("Jungle")); ToArchive(hub.transform.Find("Details")); ToArchive(hub.transform.Find("Atmosphere"));
            var water = hub.transform.Find("Water");
            var wl = new List<Transform>(); foreach (Transform c in water) if (c.name != "RiverSurface") wl.Add(c);
            foreach (var c in wl) ToArchive(c);
        }
        // temple test objects
        foreach (var tn in new[] { "temple_scene", "temple_scene (1)" })
            foreach (Transform c in GameObject.Find(tn).transform)
                if (c.name.StartsWith("palm") || c.name.StartsWith("bush")) { Track(c); c.gameObject.SetActive(false); }
        ToArchive(GameObject.Find("circle_pillar").transform);
        Physics.SyncTransforms();
        boxA = PlaceTemple("temple_scene", 36, 401, 0.65f, 1.0f, 0);
        boxB = PlaceTemple("temple_scene (1)", bx, bz, bScale, 1.0f, 0);
        PlaceTemple("temple1", 24, 271, 0.5f, 0.8f, 0);
        if (!GameObject.Find("MARKET_Astra")) PlaceTemple("circle_brick", 103, 349, 0.55f, 0.2f, 0, true);
        // two stray pillars become entrance markers
        foreach (var pn in new[] { "pillar", "pillar1" })
        {
            var p = GameObject.Find(pn); if (p == null || p.transform.position.x < 50) continue;
            Track(p.transform);
        }
        var pa = GameObject.Find("pillar"); var pb = GameObject.Find("pillar1");
        if (pa != null && pb != null) { SnapBottom(pa, 94, 330); SnapBottom(pb, 112, 330); }
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        return L.ToString();
    }
    static void SnapBottom(GameObject g, float x, float z)
    {
        var rs = g.GetComponentsInChildren<Renderer>(); float minY = float.MaxValue; foreach (var r in rs) minY = Mathf.Min(minY, r.bounds.min.y);
        var c = rs[0].bounds.center;
        g.transform.position += new Vector3(x - c.x, GY(x, z) - minY, z - c.z);
    }

    // ------------------------------------------------------------------ STEP 2: portal, pavilions, spawns, blockout
    public static string BuildAll()
    {
        var sb = new StringBuilder();
        sb.AppendLine(Step1(ValleyData.BScale, ValleyData.BX, ValleyData.BZ));
        sb.AppendLine(Step2(ValleyData.PortalX, ValleyData.PortalZ, ValleyData.PortalYaw));
        sb.AppendLine(Validate());
        sb.AppendLine(ValidatePlacement());
        sb.AppendLine(ValidateWater());
        return sb.ToString();
    }
    public static Vector3 PortalFor(float bScale, float bx, float bz)
    {
        float k = bScale / 0.76f; return new Vector3(bx - 13.2f * k - 3.6f, 0, bz - 28.9f * k - 6.0f);
    }
    public static string Step2(float portalX, float portalZ, float portalYaw)
    {
        L = new StringBuilder();
        ground = GameObject.Find("ground").GetComponent<MeshCollider>();
        root = GameObject.Find(RootName).transform; reused = root.Find("Reused");
        rng = new System.Random(20261102);
        foreach (var t in new List<Transform>(root.GetComponentsInChildren<Transform>())) { }
        for (int i = root.childCount - 1; i >= 0; i--) if (root.GetChild(i).name != "Reused") Object.DestroyImmediate(root.GetChild(i).gameObject);
        pathSamples.Clear(); bldRects.Clear(); bridgeSegs.Clear(); regType.Clear(); regPoly.Clear(); regId.Clear();
        boxA = BoundsOf("temple_scene"); boxB = BoundsOf("temple_scene (1)");
        foreach (var r in ValleyData.Regions) { var p = r.Split('|'); regId.Add(p[0]); regType.Add(p[1]); regPoly.Add(Pts(p[3])); }
        PlacePortal(portalX, portalZ, portalYaw);
        PlaceReused();
        MoveSpawns();
        RingRamps();
        BuildPaths();
        BuildBridges();
        BuildBuildings();
        BuildLandmarks();
        Log(ApplyRingStone());
        if (!BuildVegetationB3()) BuildCanopy(); else BuildB3Extras();
        Log(ValleyKeep.Apply());
        Physics.SyncTransforms();
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        return L.ToString();
    }
    static Bounds BoundsOf(string n)
    {
        var go = GameObject.Find(n); Footprint(go, out var c, out var s, out var b); return new Bounds(c, s);
    }
    static void PlacePortal(float x, float z, float yaw)
    {
        var grp = GameObject.Find("HUB_KeepersCourt").transform.Find("Layout/Portal");
        Track(grp);
        var portal = grp.Find("ExpeditionPortal");
        var oldPos = portal.position; var stair0 = grp.Find("Step0").position;
        float dz = oldPos.z - stair0.z;   // stair bottom is this far in front of the portal
        float gy = GY(x, z - dz);
        Vector3 delta = new Vector3(x - oldPos.x, gy - stair0.y + 0.0f, z - oldPos.z);
        grp.position += delta;
        if (!Mathf.Approximately(yaw, 0)) grp.RotateAround(new Vector3(x, gy, z), Vector3.up, yaw);
        { var s0 = grp.Find("Step0").position; float gy2 = GY(s0.x, s0.z); if (!float.IsNaN(gy2)) grp.position += new Vector3(0, gy2 - s0.y, 0); }
        Physics.SyncTransforms();
        Log("portal group moved to portal at " + portal.position.ToString("F1") + " stair bottom " + grp.Find("Step0").position.ToString("F1"));
    }
    static void PlaceReused()
    {
        // fountain to the ring centre, standing on the ring top
        var ringGo = GameObject.Find("circle_brick"); float ringTop = ringGo.GetComponentInChildren<Renderer>().bounds.max.y;
        var rim = reused.Find("FountainRim"); var water = reused.Find("FountainWater"); var stat = reused.Find("ST_Prop_Statue_02");
        if (rim != null)
        {
            var old = rim.position; var d = new Vector3(103 - old.x, ringTop - old.y, 349 - old.z);
            foreach (var t in new[] { rim, water, stat }) if (t != null) t.position += d;
        }
        // pavilions: name, target, yaw
        var spec = new[] { new object[] { "Archive", 36f, 371f, 90f }, new object[] { "Equipment", 130f, 336f, 0f }, new object[] { "Quest", 127f, 356f, 180f }, new object[] { "Social", 82f, 370f, 90f } };
        foreach (var s in spec)
        {
            var c = reused.Find("Pavilion_" + (string)s[0]); if (c == null) continue;
            float x = (float)s[1], z = (float)s[2];
            float gmin = 1e9f; for (float dx = -5; dx <= 5; dx += 2.5f) for (float dz = -5; dz <= 5; dz += 2.5f) { float y = GY(x + dx, z + dz); if (!float.IsNaN(y)) gmin = Mathf.Min(gmin, y); }
            c.position = new Vector3(x, gmin, z); c.rotation = Quaternion.Euler(0, (float)s[3], 0);
        }
        // contents were laid out at ground level of the old court (y ~ 59.9): lift by 0 and fix by raycast below
        Physics.SyncTransforms();
        foreach (var pn in new[] { "Archive", "Equipment", "Quest", "Social" }) { var c = reused.Find("Pavilion_" + pn); if(c) Log("pavilion " + pn + " at " + c.position.ToString("F1")); }
    }
    static void RingRamps()
    {
        if (GameObject.Find("MARKET_Astra")) return;
        var ring = GameObject.Find("circle_brick"); float top = ring.GetComponentInChildren<Renderer>().bounds.max.y;
        var cen = new Vector2(103, 349); float R = 16.5f; var g = Group("RingRamps", root); var mat = M("Plaza", new Color(.6f, .56f, .45f), true);
        int n = 0;
        foreach (float angDeg in new[] { 0f, 90f, 180f, 270f })
        {
            float ang = angDeg * Mathf.Deg2Rad; var dir = new Vector2(Mathf.Sin(ang), Mathf.Cos(ang));
            var p0 = cen + dir * (R - 0.6f); var p1 = cen + dir * (R + 7f); float y1 = GY(p1.x, p1.y);
            if (float.IsNaN(y1)) continue;
            var a = new Vector3(p0.x, top, p0.y); var b = new Vector3(p1.x, y1, p1.y);
            var go = Box("Ramp", g, Vector3.zero, new Vector3(6f, 0.4f, (b - a).magnitude), mat, true);
            go.transform.SetPositionAndRotation((a + b) / 2f - Vector3.up * 0.2f, Quaternion.LookRotation(b - a, Vector3.up));
            go.transform.localScale = new Vector3(6f, 0.4f, (b - a).magnitude); n++;
        }
        Log("ring ramps (4 entries): " + n);
    }
    static void MoveSpawns()
    {
        var sp = GameObject.Find("spawnpoints"); if (sp == null) return;
        var pos = new[] { new Vector2(144, 194), new Vector2(150, 194), new Vector2(156, 194), new Vector2(147, 200), new Vector2(153, 200) };
        for (int i = 0; i < 5; i++)
        {
            var t = sp.transform.Find("spawn" + (i + 1)); if (t == null) continue;
            Track(t); t.position = new Vector3(pos[i].x, GY(pos[i].x, pos[i].y) + 0.1f, pos[i].y); t.rotation = Quaternion.identity;
        }
        Log("spawn points moved to the southern mouth");
    }

    // ------------------------------------------------------------------ paths
    static void BuildPaths()
    {
        var g = Group("Paths", root);
        var mats = new Dictionary<string, Material>
        {
            {"main", M("PathMain", new Color(.64f,.55f,.38f), true)}, {"road", M("PathRoad", new Color(.58f,.56f,.47f), true)},
            {"lane", M("PathDirt", new Color(.6f,.48f,.32f), true)}, {"trail", M("PathTrail", new Color(.38f,.33f,.22f), true)}, {"plaza", M("Plaza", new Color(.6f,.56f,.45f), true)}
        };
        var lifts = new Dictionary<string, float> { { "road", .09f }, { "main", .07f }, { "lane", .05f }, { "trail", .03f }, { "plaza", .1f } };
        foreach (var b in ValleyData.Bridges) { var p = Pts(b.Split('|')[2]); bridgeSegs.Add(new[] { p[0], p[1] }); }
        int n = 0;
        foreach (var s in ValleyData.Paths)
        {
            var p = s.Split('|'); var pts = Spline(Pts(p[2])); string kind = p[1]; float hw = PathHalfWidth(kind);
            MakeRibbon(g, p[0] + "_" + kind, pts, hw, mats[kind], lifts[kind], kind);
            n++;
        }
        int nj = 0;
        foreach (var j in ValleyData.Junctions)
        {
            var q = j.Split(','); float x = float.Parse(q[0], CI), z = float.Parse(q[1], CI), r = float.Parse(q[2], CI);
            string kind = r >= 4.0f ? "road" : r >= 3.0f ? "main" : r >= 2.0f ? "lane" : "trail";
            MakeDisc(g, "Junction" + nj++, x, z, r, mats[kind], lifts[kind] + 0.004f);
        }
        for (int k = -4; k <= 4; k++) { var row = new List<Vector2>(); for (float fx = 128; fx <= 152.01f; fx += 2f) row.Add(new Vector2(fx, 342 + k * 2f)); MakeRibbon(g, "Forecourt" + k, row, 1.05f, mats["plaza"], lifts["plaza"], "plaza"); }
        pathSamples.Add(new Vector4(140, 342, 12, 9));
        Log("paths built: " + n + ", junction discs " + nj + ", samples " + pathSamples.Count);
    }
    static void MakeDisc(Transform parent, string name, float x, float z, float r, Material mat, float lift)
    {
        var v = new List<Vector3>(); var tri = new List<int>();
        float cy = GY(x, z); if (float.IsNaN(cy)) return;
        v.Add(new Vector3(x, cy + lift, z));
        int seg = 20;
        for (int i = 0; i < seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg; float px = x + Mathf.Cos(a) * r, pz = z + Mathf.Sin(a) * r; float py = GY(px, pz); if (float.IsNaN(py)) py = cy;
            v.Add(new Vector3(px, py + lift, pz));
        }
        for (int i = 0; i < seg; i++) { tri.Add(0); tri.Add(1 + (i + 1) % seg); tri.Add(1 + i); }
        var m = new Mesh { name = name }; m.SetVertices(v); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }
    static void MakeRibbon(Transform parent, string name, List<Vector2> pts, float hw, Material mat, float lift, string kind)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); float run = 0;
        bool prevOk = false;
        for (int i = 0; i < pts.Count; i++)
        {
            Vector2 d = i < pts.Count - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]; d.Normalize();
            var nrm = new Vector2(-d.y, d.x);
            if (i > 0) run += (pts[i] - pts[i - 1]).magnitude;
            var l = pts[i] + nrm * hw; var r = pts[i] - nrm * hw;
            float yl = GY(l.x, l.y), yr = GY(r.x, r.y);
            bool onBridge = false; foreach (var s in bridgeSegs) { var bv = s[1] - s[0]; float bt = Vector2.Dot(pts[i] - s[0], bv) / bv.sqrMagnitude; if (bt > 0.015f && bt < 0.985f && SegD(pts[i], s[0], s[1]) < 4.2f && kind != "plaza") onBridge = true; }
            bool ok = !float.IsNaN(yl) && !float.IsNaN(yr) && !onBridge;
            if (kind != "plaza") pathSamples.Add(new Vector4(pts[i].x, pts[i].y, hw, 1));
            v.Add(new Vector3(l.x, ok ? yl + lift : 0, l.y)); v.Add(new Vector3(r.x, ok ? yr + lift : 0, r.y));
            uv.Add(new Vector2(0, run / 4f)); uv.Add(new Vector2(1, run / 4f));
            if (i > 0 && ok && prevOk) { int a = (i - 1) * 2; tri.Add(a); tri.Add(a + 2); tri.Add(a + 1); tri.Add(a + 1); tri.Add(a + 2); tri.Add(a + 3); }
            prevOk = ok;
        }
        var m = new Mesh { name = name }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }

    // ------------------------------------------------------------------ bridges
    static void BuildBridges()
    {
        var g = Group("Bridges", root);
        var wood = M("BridgeWood", new Color(.45f, .3f, .18f)); var woodDk = M("BridgeWoodDark", new Color(.32f, .22f, .13f));
        var rope = M("Rope", new Color(.72f, .6f, .38f)); var stone = M("BridgeStone", new Color(.6f, .6f, .54f));
        foreach (var s in ValleyData.Bridges)
        {
            var p = s.Split('|'); var pts = Pts(p[2]); bool isRope = p[1] == "rope";
            var A = new Vector3(pts[0].x, GY(pts[0].x, pts[0].y) + 0.12f, pts[0].y); var B = new Vector3(pts[1].x, GY(pts[1].x, pts[1].y) + 0.12f, pts[1].y);
            float len = (B - A).magnitude; var mid = (A + B) / 2f; var rot = Quaternion.LookRotation(B - A, Vector3.up);
            float w = isRope ? 1.8f : 5f;
            var br = Group(p[0] + "_" + p[1], g);
            var deck = Box("Deck", br, Vector3.zero, new Vector3(w, isRope ? 0.14f : 0.35f, len), isRope ? rope : wood, true); deck.transform.SetPositionAndRotation(mid - Vector3.up * (isRope ? 0.07f : 0.175f), rot);
            deck.transform.localScale = new Vector3(w, isRope ? 0.14f : 0.35f, len);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                var rail = Box("Rail", br, Vector3.zero, new Vector3(isRope ? 0.05f : 0.14f, isRope ? 0.05f : 1.0f, len), isRope ? rope : woodDk, !isRope);
                rail.transform.SetPositionAndRotation(mid + rot * new Vector3(sd * (w / 2f - 0.1f), isRope ? 0.95f : 0.55f, 0), rot);
                rail.transform.localScale = new Vector3(isRope ? 0.05f : 0.14f, isRope ? 0.05f : 1.0f, len);
            }
            int posts = Mathf.Max(2, Mathf.RoundToInt(len / (isRope ? 18f : 8f)) + 1);
            for (int i = 0; i < posts; i++)
            {
                float t = (float)i / (posts - 1); var pp = Vector3.Lerp(A, B, t);
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    var side = rot * new Vector3(sd * (w / 2f - 0.1f), 0, 0);
                    float top = pp.y + (isRope ? 1.5f : 1.1f);
                    var post = Box("Post", br, Vector3.zero, new Vector3(0.28f, top - (pp.y - 0.3f), 0.28f), woodDk, false);
                    post.transform.position = new Vector3(pp.x + side.x, (top + pp.y - 0.3f) / 2f, pp.z + side.z);
                }
                if (!isRope && i > 0 && i < posts - 1)
                {
                    float low = 51.5f; var pier = Box("Pier", br, Vector3.zero, new Vector3(1.0f, pp.y - 0.4f - low, 1.0f), stone, false);
                    pier.transform.position = new Vector3(pp.x, (pp.y - 0.4f + low) / 2f, pp.z);
                }
            }
            if (!isRope) foreach (var e in new[] { A, B }) { var ab = Box("Abutment", br, Vector3.zero, new Vector3(w + 1.2f, 2.0f, 2.4f), stone, true); ab.transform.SetPositionAndRotation(e - Vector3.up * 1.0f, rot); ab.transform.localScale = new Vector3(w + 1.2f, 2.0f, 2.4f); }
            Log(p[0] + " " + p[1] + " length " + len.ToString("F0") + " deck y " + A.y.ToString("F1") + " to " + B.y.ToString("F1"));
        }
    }

    // ------------------------------------------------------------------ buildings
    static Vector2 NearestPathDir(float x, float z)
    {
        float best = 1e9f; Vector2 d = new Vector2(0, -1);
        foreach (var s in pathSamples) { float dd = (new Vector2(s.x, s.y) - new Vector2(x, z)).sqrMagnitude; if (dd < best) { best = dd; d = new Vector2(s.x - x, s.y - z); } }
        return d.normalized;
    }
    static void BuildBuildings()
    {
        var g = Group("Buildings", root); var gr = Group("Ruins", root); LoadHouseManifest();
        var plaster = M("Plaster", new Color(.88f, .82f, .68f)); var timber = M("Timber", new Color(.52f, .38f, .24f)); var bamboo = M("Bamboo", new Color(.64f, .62f, .32f));
        var thatch = M("Thatch", new Color(.72f, .6f, .3f), true); var tile = M("Tile", new Color(.52f, .3f, .22f), true); var stoneM = M("RuinStone", new Color(.48f, .55f, .45f));
        var dark = M("Door", new Color(.15f, .1f, .07f)); var cloth = new[] { M("ClothRed", new Color(.7f, .2f, .18f), true), M("ClothTeal", new Color(.15f, .55f, .55f), true), M("ClothOchre", new Color(.8f, .6f, .2f), true) };
        var green = M("TreehouseCrown", new Color(.12f, .4f, .17f)); var temple = M("TempleStone", new Color(.62f, .62f, .55f));
        var ringGo = GameObject.Find("circle_brick"); float ringTop = ringGo != null ? ringGo.GetComponentInChildren<Renderer>().bounds.max.y : 0;
        int cnt = 0;
        foreach (var s in ValleyData.Buildings)
        {
            var p = s.Split(','); string kind = p[0]; float x = float.Parse(p[1], CI), z = float.Parse(p[2], CI), yaw = float.Parse(p[3], CI), w = float.Parse(p[4], CI), dp = float.Parse(p[5], CI);
            if (PropsAstra.Skip(kind, x, z)) { bldRects.Add(new[] { x, z, w, dp, yaw }); cnt++; continue; }
            float gmin = 1e9f, gmax = -1e9f; float th = yaw * Mathf.Deg2Rad, cs = Mathf.Cos(th), sn = Mathf.Sin(th);
            foreach (var o in new[] { new Vector2(0, 0), new Vector2(-w / 2, -dp / 2), new Vector2(w / 2, -dp / 2), new Vector2(w / 2, dp / 2), new Vector2(-w / 2, dp / 2) })
            { float y = GY(x + o.x * cs + o.y * sn, z - o.x * sn + o.y * cs); if (!float.IsNaN(y)) { gmin = Mathf.Min(gmin, y); gmax = Mathf.Max(gmax, y); } }
            if (gmin > 1e8f) continue;
            if (kind == "statue") { bool nearPath = false; foreach (var ps in pathSamples) if ((new Vector2(ps.x, ps.y) - new Vector2(x, z)).magnitude < ps.z + 2.2f) { nearPath = true; break; } if (nearPath) continue; }
            bool inRing = kind == "stall" && (new Vector2(x, z) - new Vector2(103, 349)).magnitude < 16f;
            if (inRing && GameObject.Find("MARKET_Astra")) continue;
            var par = (kind == "ruin" || kind == "shrine" || kind == "statue") ? gr : g;
            var b = new GameObject(kind + "_" + cnt++).transform; b.SetParent(par, false); b.position = new Vector3(x, inRing ? ringTop + 0.03f : gmax + 0.12f, z); b.rotation = Quaternion.Euler(0, yaw, 0);
            if (!inRing && (kind == "cottage" || kind == "hut" || kind == "storehouse" || kind == "workshop" || kind == "treehouse") && RealBuilding(b, kind, x, z, yaw, w, dp, gmin, gmax, cnt)) continue;
            if (!inRing && gmax - gmin > 0.3f && kind != "statue") Box("Foundation", b, new Vector3(0, -(gmax - gmin) / 2f - 0.1f, 0), new Vector3(w * 0.96f, gmax - gmin + 0.5f, dp * 0.96f), stoneM, true);
            float j = (float)rng.NextDouble(); bool wood = rng.NextDouble() < 0.5; var wall = wood ? timber : plaster; var roof = rng.NextDouble() < 0.5 ? thatch : tile;
            switch (kind)
            {
                case "cottage":
                    Box("Body", b, new Vector3(0, 1.4f, 0), new Vector3(w, 2.8f, dp), wall, true); Roof("Roof", b, new Vector3(0, 2.8f, 0), new Vector3(w + 1.0f, 2.0f, dp + 1.0f), roof);
                    Box("Door", b, new Vector3(0, 0.95f, -dp / 2 - 0.02f), new Vector3(1.1f, 1.9f, 0.1f), dark, false); if (j > 0.5f) Box("Chimney", b, new Vector3(w / 2 - 0.6f, 3.6f, 1.2f), new Vector3(0.7f, 2.4f, 0.7f), stoneM, false); break;
                case "hut":
                    Box("Body", b, new Vector3(0, 1.1f, 0), new Vector3(w, 2.2f, dp), bamboo, true); Roof("Roof", b, new Vector3(0, 2.2f, 0), new Vector3(w + 1.0f, 1.5f, dp + 0.8f), thatch); Box("Door", b, new Vector3(0, 0.8f, -dp / 2 - 0.02f), new Vector3(0.9f, 1.6f, 0.1f), dark, false); break;
                case "storehouse":
                    foreach (var ix in new[] { -1, 1 }) foreach (var iz in new[] { -1, 1 }) Box("Stilt", b, new Vector3(ix * (w / 2 - 0.4f), 0.5f, iz * (dp / 2 - 0.4f)), new Vector3(0.35f, 1.4f, 0.35f), timber, false);
                    Box("Body", b, new Vector3(0, 2.2f, 0), new Vector3(w, 2.6f, dp), timber, true); Roof("Roof", b, new Vector3(0, 3.5f, 0), new Vector3(w + 1f, 1.7f, dp + 1f), tile); break;
                case "workshop":
                    Box("Body", b, new Vector3(0, 1.5f, 0), new Vector3(w, 3f, dp), wall, true); Roof("Roof", b, new Vector3(0, 3f, 0), new Vector3(w + 1f, 2.2f, dp + 0.9f), roof); Box("Chimney", b, new Vector3(w / 2 - 1.2f, 4.2f, 1.5f), new Vector3(0.9f, 4.4f, 0.9f), stoneM, false);
                    Box("Awning", b, new Vector3(0, 2.4f, -dp / 2 - 1.2f), new Vector3(w * 0.75f, 0.15f, 2.2f), cloth[rng.Next(3)], false, 0, 14); Box("Bench", b, new Vector3(0, 0.5f, -dp / 2 - 0.7f), new Vector3(w * 0.55f, 1f, 0.7f), timber, true); break;
                case "stall":
                    Box("Counter", b, new Vector3(0, 0.55f, 0), new Vector3(w - 0.9f, 1.1f, dp * 0.45f), timber, true); foreach (var sx in new[] { -1f, 1f }) Box("Post", b, new Vector3(sx * (w / 2 - 0.25f), 1.3f, dp * 0.3f), new Vector3(0.18f, 2.6f, 0.18f), timber, false);
                    Box("Awning", b, new Vector3(0, 2.55f, 0.1f), new Vector3(w, 0.1f, dp), cloth[rng.Next(3)], false, 0, -12); break;
                case "treehouse":
                    if (HeroAvailable()) SpawnHero(b, b.position.x, b.position.z, b.position.y, 0.95f, (float)rng.NextDouble() * 360f);
                    else { Box("Trunk", b, new Vector3(0, 6.5f, 0), new Vector3(2.0f, 13f, 2.0f), timber, true); Blob("Crown", b, b.position + new Vector3(0, 15.5f, 0), new Vector3(15f, 9f, 15f), green); }
                    Box("Platform", b, new Vector3(0, 7.2f, 0), new Vector3(w * 0.85f, 0.35f, dp * 0.85f), timber, true); Box("Hut", b, new Vector3(0, 8.6f, 0), new Vector3(w * 0.5f, 2.4f, dp * 0.5f), bamboo, true); Roof("Roof", b, new Vector3(0, 9.8f, 0), new Vector3(w * 0.6f, 1.6f, dp * 0.6f), thatch);
                    Box("Ladder", b, new Vector3(0, 3.6f, -dp * 0.45f), new Vector3(0.5f, 7.4f, 0.15f), timber, false); break;
                case "ruin":
                    { int k = 3 + rng.Next(3); for (int i = 0; i < k; i++) { float a = (float)rng.NextDouble() * 6.28f, r = (float)rng.NextDouble() * (w * 0.32f); float h = 0.7f + (float)rng.NextDouble() * 2.2f;
                        Box("Wall", b, new Vector3(Mathf.Cos(a) * r, h / 2 - 0.1f, Mathf.Sin(a) * r), new Vector3(1.8f + (float)rng.NextDouble() * 2.0f, h, 0.7f), stoneM, true, (float)rng.NextDouble() * 180f); }
                      Box("FallenColumn", b, new Vector3(w * 0.15f, 0.45f, -w * 0.2f), new Vector3(0.9f, 0.9f, 3.0f), temple, true, (float)rng.NextDouble() * 180f); break; }
                case "shrine":
                    Box("Plinth", b, new Vector3(0, 0.2f, 0), new Vector3(w * 0.85f, 0.4f, dp * 0.85f), temple, true); Box("ColL", b, new Vector3(-1f, 1.6f, 0), new Vector3(0.5f, 2.4f, 0.5f), temple, true); Box("ColR", b, new Vector3(1f, 1.6f, 0), new Vector3(0.5f, 2.4f, 0.5f), temple, true);
                    Box("Lintel", b, new Vector3(0, 3f, 0), new Vector3(2.8f, 0.4f, 0.8f), temple, true); Box("Altar", b, new Vector3(0, 0.8f, 0.4f), new Vector3(0.9f, 0.8f, 0.6f), temple, true); break;
                default:
                    { Box("Pedestal", b, new Vector3(0, 0.6f, 0), new Vector3(1.1f, 1.2f, 1.1f), temple, true); var fig = GameObject.CreatePrimitive(PrimitiveType.Capsule); fig.name = "Figure"; fig.transform.SetParent(b, false); fig.transform.localPosition = new Vector3(0, 2.3f, 0); fig.transform.localScale = new Vector3(0.9f, 1.1f, 0.9f); fig.GetComponent<MeshRenderer>().sharedMaterial = temple; Object.DestroyImmediate(fig.GetComponent<Collider>()); break; }
            }
            bldRects.Add(new[] { x, z, w, dp, yaw });
        }
        Log("buildings and ruins placed: " + cnt);
    }

    // ------------------------------------------------------------------ landmarks
    static void BuildLandmarks()
    {
        var g = Group("Landmarks", root);
        var stone = M("TempleStone", new Color(.62f, .62f, .55f)); var timber = M("Timber", new Color(.52f, .38f, .24f)); var green = M("SacredCrown", new Color(.2f, .52f, .22f));
        var trunk = M("TrunkDark", new Color(.35f, .25f, .17f));
        // sacred tree
        var st = Group("SacredTree", g); float gy = GY(114, 409);
        if (HeroAvailable()) SpawnHero(st, 114, 409, gy, 1.7f, 20f);
        else { Box("Trunk", st, new Vector3(114, gy + 8f, 409), new Vector3(3.2f, 16f, 3.2f), trunk, true); st.GetChild(0).position = new Vector3(114, gy + 8f, 409);
        Blob("Crown", st, new Vector3(114, gy + 20f, 409), new Vector3(26f, 15f, 26f), green); }
        // pillar gateway on the road
        if (!PropsAstra.HasGatewayArchive) {
        var gate = Group("Gateway", g); var dir = new Vector2(.05f, 1f).normalized; var perp = new Vector2(dir.y, -dir.x);
        float gx = 141, gz = 354; float rotY = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
        foreach (int sd in new[] { -1, 1 })
        {
            float px = gx + perp.x * 4.4f * sd, pz = gz + perp.y * 4.4f * sd; float y = GY(px, pz);
            var c = Box("Pillar", gate, Vector3.zero, new Vector3(1.4f, 8f, 1.4f), stone, true); c.transform.position = new Vector3(px, y + 4f, pz); c.transform.rotation = Quaternion.Euler(0, rotY, 0);
        }
        var lin = Box("Lintel", gate, Vector3.zero, new Vector3(10.6f, 1.0f, 1.6f), stone, false); lin.transform.position = new Vector3(gx, GY(gx, gz) + 8.4f, gz); lin.transform.rotation = Quaternion.Euler(0, rotY, 0);
        }
        // guardians
        foreach (var gp in new Vector2[0])
        {
            float y = GY(gp.x, gp.y);
            var guard = Group("Guardian", g);
            Box("Base", guard, Vector3.zero, new Vector3(2.4f, 1.0f, 2.4f), stone, true).transform.position = new Vector3(gp.x, y + 0.5f, gp.y);
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule); body.name = "Body"; body.transform.SetParent(guard, false); body.transform.position = new Vector3(gp.x, y + 2.6f, gp.y); body.transform.localScale = new Vector3(1.9f, 1.7f, 1.9f);
            body.GetComponent<MeshRenderer>().sharedMaterial = stone; Object.DestroyImmediate(body.GetComponent<Collider>());
            Blob("Head", guard, new Vector3(gp.x, y + 4.6f, gp.y), new Vector3(1.4f, 1.4f, 1.4f), stone);
        }
        // east garden terrace + viewpoint
        float ty = GY(181, 361);
        Box("EastTerrace", g, new Vector3(181, ty + 0.2f, 361), new Vector3(14f, 0.8f, 12f), stone, true);
        float vy = GY(190, 354);
        Box("Overlook", g, new Vector3(190, vy + 0.8f, 354), new Vector3(5f, 1.6f, 5f), stone, true);
        // docks
        foreach (var d in new[] { new Vector3(169, 0, 304.2f) })
        {
            River(d.x, d.z, out var dist, out var w);
            float y = GY(d.x, d.z);
            Box("Dock", g, new Vector3(d.x, y + 0.15f, d.z), new Vector3(2.4f, 0.25f, 8f), timber, true);
            for (int i = -1; i <= 1; i += 2) Box("DockPost", g, new Vector3(d.x + i * 1.1f, y - 0.8f, d.z - 3.4f), new Vector3(0.25f, 2.2f, 0.25f), timber, false);
        }
        // dock stairs: the trail drops ~5 m in 12 m (23 deg) to the dock; replace the raw slope with a timber-edged stone stair
        {
            float zTop = 323f, zBot = 309.4f, xs = 169f; float yTop = GY(xs, zTop) + 0.04f, yBot = GY(xs, zBot) + 0.04f;
            int n = Mathf.Max(4, Mathf.RoundToInt((yTop - yBot) / 0.19f)); float run = (zTop - zBot) / n;
            for (int i = 0; i < n; i++)
            {
                float zc = zTop - run * (i + 0.5f); float top = yTop - (yTop - yBot) * (i + 1f) / n; float gyl = Mathf.Min(GY(xs, zc - run * 0.5f), GY(xs, zc + run * 0.5f));
                float h = Mathf.Max(0.25f, top - gyl + 0.35f);
                Box("Tread_Dock_" + i, g, new Vector3(xs, top - h / 2f + 0.0f, zc), new Vector3(2.8f, h, run + 0.04f), i % 2 == 0 ? stone : timber, true);
            }
            foreach (var sx in new[] { -1.55f, 1.55f }) for (int i = 0; i < n; i += 5) Box("DockStairPost_" + i, g, new Vector3(xs + sx, yTop - (yTop - yBot) * (i + 0.5f) / n + 0.55f, zTop - run * (i + 0.5f)), new Vector3(0.18f, 1.1f, 0.18f), timber, false);
        }
        Log("landmarks: sacred tree, gateway, east terrace, overlook, dock + dock stairs");
    }

    // ------------------------------------------------------------------ canopy blobs
    static int RegionAt(float x, float z)
    {
        for (int i = regPoly.Count - 1; i >= 0; i--) if (PIP(x, z, regPoly[i])) return i;
        return -1;
    }
    static void BuildCanopy()
    {
        var g = Group("CanopyBlockout", root);
        var mats = new[] { M("CanopyDark", new Color(.09f, .32f, .14f)), M("CanopyMid", new Color(.16f, .44f, .19f)), M("CanopyLight", new Color(.28f, .54f, .2f)) };
        var rockM = M("CanopyCliff", new Color(.22f, .42f, .24f));
        var groups = new Dictionary<string, Transform>(); int n = 0, nOuter = 0;
        var dens = new Dictionary<string, float> { { "jungle-dense", 34 }, { "jungle-open", 95 }, { "settlement", 230 }, { "garden", 90 }, { "temple", 260 }, { "ruin", 120 }, { "rock-slope", 85 }, { "clearing", 900 }, { "water", 240 }, { "outer", 150 } };
        float x0 = -60, z0 = 165;
        for (float z = z0; z <= 480; z += 5) for (float x = x0; x <= 265; x += 5)
        {
            float jx = x + (float)(rng.NextDouble() - .5) * 4f, jz = z + (float)(rng.NextDouble() - .5) * 4f;
            int r = RegionAt(jx, jz); float gy = GY(jx, jz); if (float.IsNaN(gy)) continue;
            string t = r >= 0 ? regType[r] : "outer";
            if (r < 0) { if (gy > 120f || gy < 52f) continue; }
            if (rng.NextDouble() > Mathf.Min(1f, 25f / dens[t])) continue;
            // trees on cliffs only where the ground is not vertical
            float sl = 0; foreach (var o in new[] { new Vector2(3, 0), new Vector2(0, 3) }) { float y2 = GY(jx + o.x, jz + o.y); if (!float.IsNaN(y2)) sl = Mathf.Max(sl, Mathf.Atan2(Mathf.Abs(y2 - gy), 3f) * Mathf.Rad2Deg); }
            if (sl > 48f) continue;
            if (Excluded(jx, jz, t)) continue;
            string gid = r >= 0 ? regId[r] : "outer";
            if (!groups.TryGetValue(gid, out var grp)) { grp = Group("Canopy_" + gid + "_" + t, g); groups[gid] = grp; }
            float rad = t == "jungle-dense" ? 4.5f + (float)rng.NextDouble() * 3.5f : (t == "rock-slope" || t == "outer") ? 4.5f + (float)rng.NextDouble() * 4.5f : 3f + (float)rng.NextDouble() * 3f;
            var m = (t == "rock-slope" || t == "outer") ? rockM : mats[t == "jungle-dense" ? (rng.NextDouble() < .6 ? 0 : 1) : rng.Next(3)];
            Blob("Tree", grp, new Vector3(jx, gy + 2.5f + rad * 0.55f, jz), new Vector3(rad * 2, rad * 1.5f, rad * 2), m); n++; if (r < 0) nOuter++;
        }
        Log("canopy blobs: " + n + " (outer mountain belt " + nOuter + ")");
    }

    // ------------------------------------------------------------------ Phase B: real vegetation (replaces the canopy blobs)
    const string KitDir = "Assets/_Game/Art/Hub/Kit/";
    class Sp { public string key; public GameObject pf; public float smin, smax; public bool trunk; public float tilt; public Material[] mats; }
    static GameObject Pf(string p) { return AssetDatabase.LoadAssetAtPath<GameObject>(KitDir + p); }
    static Sp MakeSp(string key, string path, float smin, float smax, bool trunk, float tilt = 3f)
    {
        var pf = Pf(path); if (pf == null) return null;
        return new Sp { key = key, pf = pf, smin = smin, smax = smax, trunk = trunk, tilt = tilt };
    }
    static void Spawn(Sp sp, Transform parent, float x, float z, float gy, float sizeMul = 1f)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(sp.pf, parent);
        float sc = Mathf.Lerp(sp.smin, sp.smax, (float)rng.NextDouble()) * sizeMul;
        go.transform.position = new Vector3(x, gy - 0.15f, z);
        go.transform.rotation = Quaternion.Euler((float)(rng.NextDouble() - .5) * sp.tilt * 2f, (float)rng.NextDouble() * 360f, (float)(rng.NextDouble() - .5) * sp.tilt * 2f);
        go.transform.localScale = Vector3.one * sc;
        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        if (sp.mats != null) { var mm = sp.mats[rng.Next(sp.mats.Length)]; foreach (var rd in go.GetComponentsInChildren<Renderer>()) { var arr = new Material[rd.sharedMaterials.Length]; for (int q = 0; q < arr.Length; q++) arr[q] = mm; rd.sharedMaterials = arr; } }
        if (sp.trunk) { var cc = go.AddComponent<CapsuleCollider>(); cc.radius = 0.4f; cc.height = 4f; cc.center = new Vector3(0, 2f, 0); }
        // performance: no static batching (it duplicates every mesh in memory); SRP Batcher/instancing instead. Distance culling via a one-level LODGroup.
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic);
        bool small = sp.key.StartsWith("fern") || sp.key.StartsWith("bush");
        var rends = go.GetComponentsInChildren<Renderer>(); if (small) foreach (var rd in rends) rd.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var lg = go.AddComponent<LODGroup>(); lg.SetLODs(new[] { new LOD(small ? 0.07f : (sp.trunk ? 0.025f : 0.04f), rends) }); lg.RecalculateBounds();
    }
    static void SpawnHero(Transform parent, float x, float z, float gy, float scale, float yaw)
    {
        var pf = Pf("SyntyTemples/Prefabs/Environment/ST_Env_Tree_Huge_01.prefab"); if (pf == null) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
        go.name = "HeroTree"; go.transform.position = new Vector3(x, gy - 0.2f, z); go.transform.rotation = Quaternion.Euler(0, yaw, 0); go.transform.localScale = Vector3.one * scale;
        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        var cc = go.AddComponent<CapsuleCollider>(); cc.radius = 1.3f; cc.height = 8f; cc.center = new Vector3(0, 4f, 0);
    }
    static bool HeroAvailable() { return Pf("SyntyTemples/Prefabs/Environment/ST_Env_Tree_Huge_01.prefab") != null; }
    static Sp PickOf(Sp[] a)
    {
        var l = new List<Sp>(); foreach (var x in a) if (x != null) l.Add(x);
        return l.Count == 0 ? null : l[rng.Next(l.Count)];
    }
    static bool BuildVegetationV1()
    {
        var palm = new[] { MakeSp("palm2", "PolyArtVillage/Prefabs/PA_TreeSet1_Pile2.prefab", 0.9f, 1.5f, true, 4), MakeSp("palm4", "PolyArtVillage/Prefabs/PA_TreeSet1_Pile4.prefab", 0.9f, 1.5f, true, 4) };
        var banana = MakeSp("banana", "PolyArtVillage/Prefabs/PA_TreeSet2_Pile1.prefab", 0.6f, 1.0f, false);
        var broad = MakeSp("broad", "PolyArtVillage/Prefabs/PA_TreeSet1_Pile3.prefab", 1.0f, 1.6f, true);
        var fruit = MakeSp("fruit", "PolyArtVillage/Prefabs/PA_TreeSet1_Pile5.prefab", 1.0f, 1.5f, true);
        var bamb = new[] { MakeSp("bamb8", "PolyArtVillage/Prefabs/PA_TreeSet1_Pile8.prefab", 0.9f, 1.4f, false), MakeSp("bamb9", "PolyArtVillage/Prefabs/PA_TreeSet1_Pile9.prefab", 0.9f, 1.4f, false), MakeSp("bamb10", "PolyArtVillage/Prefabs/PA_TreeSet1_Pile10.prefab", 0.9f, 1.4f, false) };
        var bao = new[] { MakeSp("green1", "SyntyTemples/Prefabs/Environment/ST_Env_Tree_Green_01.prefab", 1.0f, 1.7f, true, 2), MakeSp("green2", "SyntyTemples/Prefabs/Environment/ST_Env_Tree_Green_02.prefab", 1.0f, 1.7f, true, 2) };
        var huge = MakeSp("huge", "SyntyTemples/Prefabs/Environment/ST_Env_Tree_Huge_01.prefab", 0.9f, 1.4f, true, 1);
        var fern = new[] { MakeSp("fern1", "SyntyMini/PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Fern_01.prefab", 1.2f, 2.2f, false, 6), MakeSp("fern2", "SyntyMini/PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Fern_02.prefab", 1.2f, 2.2f, false, 6), MakeSp("fern3", "SyntyMini/PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Fern_03.prefab", 1.2f, 2.2f, false, 6) };
        var bush = new[] { MakeSp("bush1", "SyntyMini/PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Bush_01.prefab", 0.9f, 1.5f, false, 3), MakeSp("bush2", "SyntyMini/PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Bush_02.prefab", 0.9f, 1.5f, false, 3), MakeSp("bush3", "SyntyMini/PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Bush_03.prefab", 0.9f, 1.5f, false, 3), MakeSp("bushL", "SyntyMini/PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Bush_Large_01.prefab", 0.8f, 1.3f, false, 2) };
        var fernM = new[] { M("FernA", new Color(.17f, .44f, .14f), true), M("FernB", new Color(.24f, .52f, .17f), true), M("FernC", new Color(.12f, .36f, .16f), true) };
        var bushM = new[] { M("BushA", new Color(.11f, .34f, .14f), true), M("BushB", new Color(.16f, .40f, .15f), true) };
        foreach (var f in fern) if (f != null) f.mats = fernM;
        foreach (var b in bush) if (b != null) b.mats = bushM;
        if (palm[0] == null || banana == null) { Log("vegetation prefabs missing - kept the blob canopy"); return false; }
        var g = Group("Vegetation", root); var trunks = new List<Vector3>();   // x, z, trunk radius: trunks may not intersect each other
        var groups = new Dictionary<string, Transform>(); var counts = new Dictionary<string, int>(); int n = 0, nU = 0, nOuter = 0;
        // tree mix by region type: palm / banana / broad / fruit / bamboo / baobab / huge
        var mix = new Dictionary<string, float[]> {
            { "jungle-dense", new[] { 38f, 10f, 8f, 0f, 9f, 8f, 4f } }, { "outer", new[] { 44f, 12f, 4f, 0f, 6f, 6f, 2f } }, { "rock-slope", new[] { 46f, 12f, 3f, 0f, 6f, 5f, 2f } },
            { "jungle-open", new[] { 34f, 14f, 5f, 8f, 8f, 9f, 2f } }, { "settlement", new[] { 36f, 18f, 0f, 22f, 4f, 4f, 0f } }, { "garden", new[] { 30f, 14f, 6f, 20f, 6f, 8f, 3f } },
            { "clearing", new[] { 30f, 16f, 0f, 12f, 0f, 4f, 0f } }, { "temple", new[] { 30f, 8f, 4f, 0f, 4f, 8f, 8f } }, { "ruin", new[] { 30f, 8f, 4f, 4f, 5f, 8f, 6f } },
            { "water", new[] { 30f, 14f, 0f, 0f, 22f, 4f, 0f } } };
        var prob = new Dictionary<string, float> { { "jungle-dense", .85f }, { "jungle-open", .42f }, { "settlement", .17f }, { "garden", .35f }, { "temple", .15f }, { "ruin", .25f }, { "rock-slope", .68f }, { "clearing", .04f }, { "water", .30f }, { "outer", .72f } };
        float x0 = -75, z0 = 160; float step = 4.6f;
        for (float z = z0; z <= 485; z += step) for (float x = x0; x <= 280; x += step)
        {
            float jx = x + (float)(rng.NextDouble() - .5) * 4.5f, jz = z + (float)(rng.NextDouble() - .5) * 4.5f;
            int r = RegionAt(jx, jz); float gy = GY(jx, jz); if (float.IsNaN(gy)) continue;
            string t = r >= 0 ? regType[r] : "outer";
            if (r < 0) { if (gy > 165f || gy < 52f) continue; }
            float pr = prob[t]; if (gy > 90f) pr *= Mathf.Clamp(1f - (gy - 90f) / 110f, 0.25f, 1f);
            if (rng.NextDouble() > pr) continue;
            float sl = 0; foreach (var o in new[] { new Vector2(3, 0), new Vector2(0, 3) }) { float y2 = GY(jx + o.x, jz + o.y); if (!float.IsNaN(y2)) sl = Mathf.Max(sl, Mathf.Atan2(Mathf.Abs(y2 - gy), 3f) * Mathf.Rad2Deg); }
            if (sl > ((t == "outer" || t == "rock-slope") ? 68f : 56f)) continue;
            if (Excluded(jx, jz, t)) continue;
            var w = mix[t]; float tot = 0; foreach (var q in w) tot += q; float pick = (float)rng.NextDouble() * tot; int k = 0; while (k < 6 && pick > w[k]) { pick -= w[k]; k++; }
            Sp sp = k == 0 ? PickOf(palm) : k == 1 ? banana : k == 2 ? broad : k == 3 ? fruit : k == 4 ? PickOf(bamb) : k == 5 ? (broad != null ? broad : PickOf(palm)) : huge;
            if (sp == null) sp = PickOf(palm);
            float trr = sp.key == "huge" ? 2.2f : sp.key == "broad" ? 1.3f : sp.key.StartsWith("bamb") ? 1.1f : 0.9f; bool clash = false;
            foreach (var tq in trunks) { float dxq = tq.x - jx, dzq = tq.y - jz; float mn = tq.z + trr + 0.6f; if (dxq * dxq + dzq * dzq < mn * mn) { clash = true; break; } }
            if (clash) continue; trunks.Add(new Vector3(jx, jz, trr));
            string gid = r >= 0 ? regId[r] : "outer";
            if (!groups.TryGetValue(gid, out var grp)) { grp = Group("Veg_" + gid + "_" + t, g); groups[gid] = grp; counts[gid] = 0; }
            Spawn(sp, grp, jx, jz, gy); counts[gid]++; n++; if (r < 0) nOuter++;
        }
        // understory pass: ferns and bushes, thicker in the wild regions
        var understory = new Dictionary<string, float> { { "jungle-dense", 0.85f }, { "outer", 0.60f }, { "rock-slope", 0.50f }, { "jungle-open", 0.55f }, { "water", 0.70f }, { "ruin", 0.55f }, { "garden", 0.55f }, { "temple", 0.30f }, { "settlement", 0.22f }, { "clearing", 0.08f } };
        var ug = Group("Understory", g);
        for (float z = z0; z <= 485; z += 3.6f) for (float x = x0; x <= 280; x += 3.6f)
        {
            float jx = x + (float)(rng.NextDouble() - .5) * 3f, jz = z + (float)(rng.NextDouble() - .5) * 3f;
            int r = RegionAt(jx, jz); float gy = GY(jx, jz); if (float.IsNaN(gy)) continue;
            string t = r >= 0 ? regType[r] : "outer";
            if (r < 0) { if (gy > 110f || gy < 52f) continue; }
            if (rng.NextDouble() > understory[t] * 0.30) continue;
            if (Excluded(jx, jz, t, 0.8f)) continue;
            var sp = rng.NextDouble() < 0.7 ? PickOf(fern) : PickOf(bush); if (sp == null) continue;
            Spawn(sp, ug, jx, jz, gy); nU++;
        }
        foreach (var kv in counts) Log("veg " + kv.Key + ": " + kv.Value);
        Log("vegetation: " + n + " trees (" + nOuter + " in the outer mountain belt), " + nU + " understory pieces");
        return true;
    }
    static bool Excluded(float x, float z, string type, float waterClear = 2.4f)
    {
        var p = new Vector2(x, z);
        { float wdx = WaterDist(x, z); if (wdx < waterClear) return true; if (wdx < 7f) { float sy = WaterSurfNear(x, z), gyx = GY(x, z); if (!float.IsNaN(sy) && !float.IsNaN(gyx) && gyx < sy + 0.1f) return true; } }
        if ((p - new Vector2(169, 308)).magnitude < 7.5f) return true;      // dock approach
        foreach (var s in pathSamples) { float hw = s.z; if ((new Vector2(s.x, s.y) - p).sqrMagnitude < (hw + 2.8f) * (hw + 2.8f)) return true; }
        foreach (var b in bldRects)
        {
            if (PtRectDist(x, z, b[0], b[1], b[2], b[3], b[4]) < 3.2f) return true;
            float th = b[4] * Mathf.Deg2Rad; float fx = -Mathf.Sin(th), fz = -Mathf.Cos(th);
            if (PtRectDist(x, z, b[0] + fx * (b[3] / 2 + 2f), b[1] + fz * (b[3] / 2 + 2f), Mathf.Min(b[2], 3f) + 1.5f, 4.5f, b[4]) < 0.3f) return true;
        }
        foreach (var s in bridgeSegs) if (SegD(p, s[0], s[1]) < 5.5f) return true;
        River(x, z, out var d, out var w); if (d < w / 2f + 2.5f) return true;
        if (Mathf.Abs(x - boxA.center.x) < boxA.extents.x + 3 && Mathf.Abs(z - boxA.center.z) < boxA.extents.z + 3) return true;
        if (Mathf.Abs(x - boxB.center.x) < boxB.extents.x + 3 && Mathf.Abs(z - boxB.center.z) < boxB.extents.z + 3) return true;
        if ((p - new Vector2(103, 349)).magnitude < 23.5f) return true;
        if (x > 124 && x < 156 && z > 329 && z < 355) return true;
        if ((p - new Vector2(150, 197)).magnitude < 11) return true;
        if ((p - new Vector2(ValleyData.PortalX, ValleyData.PortalZ)).magnitude < 14) return true;
        foreach (var pv in new[] { new Vector2(36, 371), new Vector2(130, 336), new Vector2(127, 356), new Vector2(82, 370) }) if ((p - pv).magnitude < 8.5f) return true;
        return false;
    }

    // ------------------------------------------------------------------ validation
    public static string Validate()
    {
        var sb = new StringBuilder();
        ground = GameObject.Find("ground").GetComponent<MeshCollider>();
        Physics.SyncTransforms();
        var groundCol = ground;
        int totalFail = 0;
        foreach (var s in ValleyData.Paths)
        {
            var p = s.Split('|'); var pts = Spline(Pts(p[2])); int fail = 0, n = 0; float prevY = float.NaN; float maxStep = 0; var firsts = new List<string>();
            foreach (var q0 in pts)
            {
                var q = q0;
                foreach (var bs in ValleyData.Bridges) { var bp = Pts(bs.Split('|')[2]); if (SegD(q0, bp[0], bp[1]) < 6f) { var v = bp[1] - bp[0]; float tt = Mathf.Clamp01(Vector2.Dot(q0 - bp[0], v) / v.sqrMagnitude); q = bp[0] + v * tt; } }
                var hits = Physics.RaycastAll(new Ray(new Vector3(q.x, 300, q.y), Vector3.down), 400f);
                float top = float.NaN;
                foreach (var h in hits) { if (h.collider == groundCol || h.collider.name == "Deck" || h.collider.name == "circle_brick" || h.collider.name == "Ramp" || (IsPackageFFloor(h.collider) && h.normal.y > 0.65f)) if (float.IsNaN(top) || h.point.y > top) top = h.point.y; }
                n++;
                if (float.IsNaN(top)) { fail++; if (firsts.Count < 4) firsts.Add("nohit " + q.x.ToString("F0") + "/" + q.y.ToString("F0")); continue; }
                if (!float.IsNaN(prevY)) { float st = Mathf.Abs(top - prevY); if (st > maxStep) maxStep = st; if (st > 1.6f) { fail++; if (firsts.Count < 4) firsts.Add("step " + st.ToString("F1") + " at " + q.x.ToString("F0") + "/" + q.y.ToString("F0")); } }
                prevY = top;
                var a = new Vector3(q.x, top + 0.9f, q.y); var b = new Vector3(q.x, top + 1.7f, q.y);
                var ov = Physics.OverlapCapsule(a, b, 0.35f);
                foreach (var c in ov) { if (c.isTrigger || c == groundCol || c.name == "Deck" || c.name == "circle_brick" || c.name == "Ramp" || c.name == "FountainRim" || c.name == "ST_Prop_Statue_02" || c.name.StartsWith("Tread") || c.name.StartsWith("Step")) continue; fail++; if (firsts.Count < 4) firsts.Add("blocked by " + c.transform.root.name + "/" + c.name + " at " + q.x.ToString("F0") + "/" + q.y.ToString("F0")); break; }
            }
            totalFail += fail;
            sb.AppendLine(p[0] + " " + p[1] + ": " + n + " samples, " + fail + " problems, max step " + maxStep.ToString("F1") + (firsts.Count > 0 ? " [" + string.Join("; ", firsts) + "]" : ""));
        }
        // spawn checks
        var sp = GameObject.Find("spawnpoints");
        foreach (Transform t in sp.transform)
        {
            var ov = Physics.OverlapCapsule(t.position + Vector3.up * 0.4f, t.position + Vector3.up * 1.8f, 0.35f); int bad = 0; foreach (var c in ov) if (!c.isTrigger && c != groundCol) bad++;
            bool roof = Physics.Raycast(t.position + Vector3.up * 1.9f, Vector3.up, 30f);
            sb.AppendLine(t.name + " " + t.position.ToString("F1") + (bad > 0 ? " INSIDE COLLIDER" : " ok") + (roof ? " ROOF" : ""));
        }
        // portal sightline from the bridge head and the forecourt
        var portal = GameObject.Find("ExpeditionPortal");
        if (portal != null)
            foreach (var from0 in new[] { new Vector3(151, 0, 318), new Vector3(140, 0, 342), new Vector3(111, 0, 335) })
            {
                var from = new Vector3(from0.x, GY(from0.x, from0.z) + 1.7f, from0.z); var target = portal.transform.position + Vector3.up * 3f;
                bool blocked = Physics.Linecast(from, target, out var hit) && hit.collider.transform.root != portal.transform.root && Vector3.Distance(hit.point, target) > 3f;
                sb.AppendLine("portal visible from " + from.x.ToString("F0") + "/" + from.z.ToString("F0") + ": " + (blocked ? "BLOCKED by " + hit.collider.transform.root.name + "/" + hit.collider.name : "yes"));
            }
        sb.AppendLine("TOTAL path problems: " + totalFail);
        return sb.ToString();
    }

    // These are actual walkable replacement meshes, not obstacles above the old terrain.
    // They remain in the capsule obstacle test, so side walls/steep transitions still fail.
    static bool IsPackageFFloor(Collider c) => c.transform.root.name == "REPAIR_F" &&
        (c.name == "Forecourt_Designed_F2" || c.name == "Market_Connection_F" || c.name == "Village_Connection_F");

    public static string ValidatePlacement()
    {
        var sb = new StringBuilder(); int bad = 0, checkedN = 0;
        Physics.SyncTransforms();
        foreach (var gname in new[] { "Buildings", "Ruins" })
        {
            var grp = root != null ? root.Find(gname) : GameObject.Find(RootName).transform.Find(gname);
            foreach (Transform b in grp)
            {
                checkedN++;
                foreach (var bc in b.GetComponentsInChildren<BoxCollider>())
                {
                    if (bc.name == "Foundation") continue;
                    var c = bc.transform.TransformPoint(bc.center); var half = Vector3.Scale(bc.size, bc.transform.lossyScale) * 0.5f * 0.96f;
                    var hits = Physics.OverlapBox(c, half, bc.transform.rotation);
                    foreach (var h in hits)
                    {
                        if (h == bc || h.isTrigger || h.name == "ground" || h.transform.IsChildOf(b)) continue;
                        if (h.name == "Foundation" && h.transform.parent == b) continue;
                        if (h.transform.root.name == RootName && (h.transform.parent == null || h.transform.parent.parent == null || h.transform.parent.parent.name != gname) && h.name != "Wall" && h.name != "Body" && h.name != "Plinth" && h.name != "Platform" && h.name != "Trunk" && h.name != "Counter") continue;
                        bad++; if (bad <= 12) sb.AppendLine("OVERLAP " + b.name + "/" + bc.name + " with " + h.transform.root.name + "/" + h.transform.parent?.name + "/" + h.name + " at " + c.ToString("F0"));
                        break;
                    }
                }
            }
        }
        sb.AppendLine("placement check: " + checkedN + " structures, " + bad + " overlaps");
        return sb.ToString();
    }
    public static void SaveScene() { EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene()); }

    [MenuItem("Tools/Reliquary/Valley/Remove Valley Blockout (restore originals)")]
    static void MenuRemove() { Debug.Log(Remove()); }
    [MenuItem("Tools/Reliquary/Valley/Validate Valley")]
    static void MenuValidate() { Debug.Log(Validate()); }
}
#endif
