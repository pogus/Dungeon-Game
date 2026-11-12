#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Part = TempleAwakeningP6.Part;
using Kind = TempleAwakeningP6.Kind;
using GlowProp = TempleAwakeningP6.GlowProp;

/// <summary>
/// P6 THE AWAKENING builder. Creates the scene root P6_TempleAwakening (at the TEMPLE_Expedition pose, so its local space
/// = temple local) with every moving piece of the awakening, wires <see cref="TempleAwakeningP6"/>, archives the N4 root and
/// tells the P4 portal that P6 hides the original portal. Rebuild = run again (children are regenerated, meshes overwritten
/// in Assets/_Game/Art/Hub/Awakening). Remove = see that folder's README.
/// All positions are measured with rays against the temple's Unified_Body collider, so they follow the real geometry.
/// </summary>
public static class TempleAwakeningP6Build
{
    public const string ArtDir = "Assets/_Game/Art/Hub/Awakening";
    public const string RootName = "P6_TempleAwakening";
    const string PortalMats = "Assets/_Game/Art/Hub/Portal/Materials/";
    static readonly CultureInfo IC = CultureInfo.InvariantCulture;

    static Transform temple, root, p4;
    static MeshCollider body;
    static RuneLibrary lib;
    static StringBuilder log;
    static int totalAnimV;

    // ------------------------------------------------------------------ menu
    [MenuItem("Tools/Reliquary/Temple/P6 Build Awakening")] static void MenuBuild() { Debug.Log(Build()); }
    [MenuItem("Tools/Reliquary/Temple/P6 Preview/Dormant (t=0)")] static void MDormant() { var c = Controller; if (c) c.PreviewReset(); }
    [MenuItem("Tools/Reliquary/Temple/P6 Preview/Play awakening")] static void MPlay() { var c = Controller; if (c) c.PreviewAwaken(); }
    [MenuItem("Tools/Reliquary/Temple/P6 Preview/Reverse (2x)")] static void MRev() { var c = Controller; if (c) c.PreviewReverse(); }
    [MenuItem("Tools/Reliquary/Temple/P6 Preview/Awakened (t=1)")] static void MAwake() { var c = Controller; if (c) c.PreviewAwake(); }

    public static TempleAwakeningP6 Controller { get { var g = GameObject.Find(RootName); return g ? g.GetComponent<TempleAwakeningP6>() : null; } }

    static string F(float x) { return x.ToString("0.##", IC); }
    static string V(Vector3 v) { return "(" + F(v.x) + "," + F(v.y) + "," + F(v.z) + ")"; }

    // ------------------------------------------------------------------ build
    public static string Build()
    {
        if (!GameObject.Find("HUB_KeepersCourt/Layout/Portal/ExpeditionPortal")) return "Legacy full P6 rebuild requires the removed old portal; use the in-place A4 builder for the V3 temple.";
        log = new StringBuilder(); totalAnimV = 0;
        lib = AssetDatabase.LoadAssetAtPath<RuneLibrary>("Assets/_Game/Art/Hub/Runes/RuneLibrary.asset");
        temple = GameObject.Find("TEMPLE_Expedition").transform;
        body = temple.Find("Unified_Body").GetComponent<MeshCollider>();
        p4 = temple.Find("P4_Portal");
        var fx = p4.GetComponent<PortalFX>();
        EnsureFolder(ArtDir + "/Meshes"); EnsureFolder(ArtDir + "/Materials");

        // root (scene root at the temple pose)
        var rootGo = GameObject.Find(RootName);
        if (rootGo == null) rootGo = new GameObject(RootName);
        var ctrl = rootGo.GetComponent<TempleAwakeningP6>();
        if (ctrl) { ctrl.enabled = false; Object.DestroyImmediate(ctrl); }   // OnDisable restores the originals first
        root = rootGo.transform;
        for (int i = root.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.GetChild(i).gameObject);
        root.SetPositionAndRotation(temple.position, temple.rotation); root.localScale = Vector3.one;
        log.AppendLine("P4 rotation rel. temple " + V((Quaternion.Inverse(temple.rotation) * p4.rotation).eulerAngles) + ", portal origin " + V(PL(0, 0, 0)));

        var parts = new List<Part>();
        var dust = new List<Vector4>();
        BuildFacadeAndInterior(parts, dust);
        BuildConduit(parts);
        BuildRuneWaves(parts);
        BuildTowers(parts, dust);
        BuildRingPillars(parts, dust);
        BuildHeads(parts);
        BuildSpikes(parts, dust);
        BuildSkyShafts(parts);
        var ps = BuildParticles();
        dust.Add(new Vector4(2f, 62.6f, -23f, 0.3f));
        { var d1 = PL(-3.2f, 0.3f, -0.6f); var d2 = PL(3.2f, 0.3f, -0.6f); dust.Add(new Vector4(d1.x, d1.y, d1.z, 24.3f)); dust.Add(new Vector4(d2.x, d2.y, d2.z, 24.4f)); } // P6b: covers the original-stone swap

        // originals: P4's hide list split into magic parts (hidden whenever P6 runs) and stone (hidden once the P4 frame is up)
        var always = new List<Renderer>(); var stone = new List<Renderer>();
        foreach (var r in fx.hideWhenActive)
        {
            if (!r) continue;
            string n = r.name;
            if (n.Contains("Disc") || n.Contains("Ring") || n.Contains("Gem") || n.Contains("RuneBand") || n.Contains("DoorWall")) always.Add(r); else stone.Add(r);
        }
        var floorConduit = GameObject.Find("N1_OrbAltar/Portal_Floor_Conduit");
        if (floorConduit) always.Add(floorConduit.GetComponent<Renderer>());
        var original = GameObject.Find("HUB_KeepersCourt/Layout/Portal/ExpeditionPortal").transform;
        var doorWall = original.Find("DoorWall").GetComponent<Collider>();

        ctrl = rootGo.AddComponent<TempleAwakeningP6>();
        ctrl.parts = parts.ToArray();
        ctrl.altar = Object.FindObjectsByType<OrbAltar>(FindObjectsInactive.Exclude).Length > 0 ? Object.FindObjectsByType<OrbAltar>(FindObjectsInactive.Exclude)[0] : null;
        var rs = temple.Find("P3_TempleDetail/RuneSquares");
        ctrl.runeSquares = rs ? rs.GetComponent<RuneSquareSet>() : null;
        ctrl.portal = fx; ctrl.portalStart = 25f; ctrl.portalLength = 10f;
        ctrl.originalsAlwaysHidden = always.ToArray(); ctrl.originalStone = stone.ToArray(); ctrl.originalStoneHideAt = OriginalStoneHideAt;
        ctrl.originalLightsOff = fx.lightsHideWhenActive;
        ctrl.doorWall = doorWall; ctrl.doorWallOnAt = 25f;
        ctrl.particles = ps; ctrl.dustSources = dust.ToArray();
        ctrl.ringCentre = RingCentre; ctrl.ringRadius = RingRadius;
        fx.hideOriginalWhenActive = false; EditorUtility.SetDirty(fx);
        log.AppendLine("originals: " + always.Count + " always hidden, " + stone.Count + " stone hidden from " + F(OriginalStoneHideAt) + " s, light " + fx.lightsHideWhenActive.Length + ", DoorWall collider on from 25 s; altar " + (ctrl.altar ? ctrl.altar.name : "none") + ", squares " + (ctrl.runeSquares ? "yes" : "none"));

        // archive N4 (kept, disabled)
        var n4 = GameObject.Find("N4_TempleAwakening");
        if (n4) { n4.SetActive(false); n4.name = "_Archive_N4_TempleAwakening"; log.AppendLine("N4 root archived (disabled, renamed _Archive_N4_TempleAwakening)"); }

        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }
        ctrl.SetState(0f, 0f);
        EditorUtility.SetDirty(ctrl);
        EditorSceneManager.MarkSceneDirty(rootGo.scene);
        AssetDatabase.SaveAssets();
        log.AppendLine("animated parts total " + totalAnimV + " v; parts " + parts.Count);
        return log.ToString();
    }

    // ------------------------------------------------------------------ helpers: space
    /// <summary>Portal-local point to root (= temple) local.</summary>
    static Vector3 PL(float x, float y, float z) { return root.InverseTransformPoint(p4.TransformPoint(new Vector3(x, y, z))); }
    static Quaternion PQ { get { return Quaternion.Inverse(root.rotation) * p4.rotation; } }

    static bool Hit(Vector3 originL, Vector3 dirL, out Vector3 pL, out Vector3 nL)
    {
        RaycastHit h;
        if (body.Raycast(new Ray(root.TransformPoint(originL), root.TransformDirection(dirL)), out h, 400f))
        { pL = root.InverseTransformPoint(h.point); nL = root.InverseTransformDirection(h.normal); return true; }
        pL = nL = Vector3.zero; return false;
    }
    static float Top(float x, float z) { Vector3 p, n; return Hit(new Vector3(x, 160f, z), Vector3.down, out p, out n) ? p.y : -999f; }

    /// <summary>Find a z near z0 (searching outward in 0.5 m steps up to range) where the top is within tol of expected.</summary>
    static bool FindTop(float x, float z0, float expected, float tol, float range, out float z, out float y)
    {
        for (float d = 0f; d <= range; d += 0.5f)
            foreach (float sgn in new[] { 1f, -1f })
            {
                z = z0 + d * sgn; y = Top(x, z);
                if (Mathf.Abs(y - expected) <= tol) return true;
            }
        z = z0; y = Top(x, z0); return false;
    }

    // ------------------------------------------------------------------ helpers: assets
    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static Material Mat(string name, string shader)
    {
        string p = ArtDir + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        var sh = Shader.Find(shader);
        if (m == null) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, p); } else m.shader = sh;
        EditorUtility.SetDirty(m);
        return m;
    }
    static Material CopyMat(string src, string name)
    {
        string p = ArtDir + "/Materials/" + name + ".mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(p) == null) AssetDatabase.CopyAsset(src, p);
        return AssetDatabase.LoadAssetAtPath<Material>(p);
    }
    static Material RuneMat(string name, bool solid, Color glow, Color dormant, int queue)
    {
        var m = Mat(name, "Reliquary/Portal/Rune");
        m.SetFloat("_Solid", solid ? 1f : 0f); if (!solid) m.SetTexture("_BaseMap", lib.atlas);
        m.SetColor("_Color", glow); m.SetColor("_DormantColor", dormant); m.SetFloat("_AlphaByReveal", 0f);
        m.SetFloat("_RevealSoft", 0.12f); m.SetFloat("_SideShade", solid ? 0.55f : 0.35f); m.SetFloat("_Alpha", 1f);
        m.SetFloat("_Reveal", -0.15f); m.SetFloat("_Glow", 1f);
        m.renderQueue = queue;
        return m;
    }
    static Material Stone(string which) { return AssetDatabase.LoadAssetAtPath<Material>(PortalMats + "P4_Stone_" + which + ".mat"); }

    static UnityEngine.Mesh Save(UnityEngine.Mesh m, string name)
    {
        string p = ArtDir + "/Meshes/" + name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(p);
        m.name = name;
        if (existing == null) { AssetDatabase.CreateAsset(m, p); return m; }
        // P6b: copy through the Mesh API (CopySerialized left the GPU copy stale, renders kept the old shape)
        existing.Clear();
        existing.SetVertices(m.vertices); existing.SetNormals(m.normals);
        var u0 = new List<Vector2>(); m.GetUVs(0, u0); existing.SetUVs(0, u0);
        var u1 = new List<Vector2>(); m.GetUVs(1, u1); existing.SetUVs(1, u1);
        existing.subMeshCount = m.subMeshCount;
        for (int i = 0; i < m.subMeshCount; i++) existing.SetTriangles(m.GetTriangles(i), i);
        existing.RecalculateBounds();
        existing.name = name; EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(m);
        return existing;
    }

    static GameObject Go(string name, Transform parent, UnityEngine.Mesh mesh, Material[] mats, bool shadows = true)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        if (mesh)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats;
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return go;
    }
    static Transform Group(string name) { var g = new GameObject(name); g.transform.SetParent(root, false); return g.transform; }
    static string VT(UnityEngine.Mesh m) { return m.vertexCount + " v / " + (m.triangles.Length / 3) + " t"; }

    static int[] Perm(int n, int seed)
    {
        var a = new int[n]; for (int i = 0; i < n; i++) a[i] = i;
        var rng = new System.Random(seed);
        for (int i = n - 1; i > 0; i--) { int j = rng.Next(i + 1); int t = a[i]; a[i] = a[j]; a[j] = t; }
        return a;
    }

    // ------------------------------------------------------------------ A: facade with the small door + interior room
    static void BuildFacadeAndInterior(List<Part> parts, List<Vector4> dust)
    {
        var lime = Stone("Limestone"); var carved = Stone("Carved"); var panel = Stone("Panel");
        var g = Group("Facade_and_Interior");
        Quaternion q = PQ;
        const float y0 = 0.24f, y1 = 13.5f, hx = 4.6f, zf = 0.5f, zb = 1.3f, doorHalf = 1.0f, gap = 0.02f;
        const int courses = 12, doorCourses = 3;
        float ch = (y1 - y0) / courses;
        int facadeV = 0;
        for (int k = 0; k < courses; k++)
            for (int s = -1; s <= 1; s += 2)
            {
                float xa = k < doorCourses ? doorHalf : 0f, xb = hx;
                float hxs = (xb - xa) * 0.5f - gap, hys = ch * 0.5f - gap, hz = (zb - zf) * 0.5f;
                var mb = new MB(2);
                mb.Box(0, -hxs, -hys, -hz, hxs, hys, hz);
                float inner = s > 0 ? -hxs : hxs; // the edge next to the door / centre line
                if (k < doorCourses)
                {
                    float a0 = s > 0 ? inner : inner - 0.36f, a1 = s > 0 ? inner + 0.36f : inner;
                    mb.Box(1, a0, -hys - gap, -hz - 0.16f, a1, hys + gap, -hz + 0.02f);
                }
                else if (k == doorCourses)
                {
                    float a0 = s > 0 ? inner : inner - 1.38f, a1 = s > 0 ? inner + 1.38f : inner;
                    mb.Box(1, a0, -hys, -hz - 0.2f, a1, -hys + 0.55f, -hz + 0.02f);
                }
                else if (k == courses - 1)
                    mb.Box(1, -hxs - gap, hys - 0.3f, -hz - 0.14f, hxs + gap, hys + gap, -hz + 0.02f); // top string course
                var mesh = Save(mb.ToMesh(), "P6_Slab_" + k + (s < 0 ? "L" : "R"));
                facadeV += mesh.vertexCount;
                var go = Go("Slab_" + k + (s < 0 ? "_L" : "_R"), g, mesh, new[] { lime, carved });
                Vector3 c = PL(s * (xa + xb) * 0.5f, y0 + ch * (k + 0.5f), (zf + zb) * 0.5f);
                go.transform.localPosition = c; go.transform.localRotation = q;
                var bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(hxs * 2f, hys * 2f, hz * 2f);
                float slide = hx - xa + 0.05f;
                float a = 21.4f + k * 0.28f + (s > 0 ? 0.12f : 0f), b = 2.3f;
                parts.Add(new Part
                {
                    name = go.name, kind = Kind.Slab, tr = go.transform, renderers = new Renderer[] { go.GetComponent<Renderer>() }, colliders = new Collider[] { bc },
                    p0 = c, p1 = c + q * new Vector3(s * slide, 0f, 0f), p2 = q * new Vector3(0f, 0f, 0.95f), r0 = q, r1 = q, a = a, b = b, c = a + b + 0.2f
                });
            }
        dust.Add(new Vector4(PL(0, 1, -1).x, PL(0, 1, -1).y, PL(0, 1, -1).z, 21.4f));

        // door panel: rises out of the threshold to close the small door (19.4-21), sinks again when the wall parts
        {
            var mb = new MB(2);
            float dh = ch * doorCourses - gap;
            mb.Box(0, -doorHalf + gap, 0f, -0.3f, doorHalf - gap, dh, 0.3f);
            mb.Box(1, -0.62f, 0.5f, -0.38f, 0.62f, dh - 0.5f, -0.3f);
            var mesh = Save(mb.ToMesh(), "P6_DoorPanel"); facadeV += mesh.vertexCount;
            var go = Go("DoorPanel", g, mesh, new[] { lime, carved });
            Vector3 rest = PL(0f, y0, 0.9f), hid = rest - q * new Vector3(0f, dh + 0.1f, 0f);
            go.transform.localPosition = hid; go.transform.localRotation = q;
            parts.Add(new Part
            {
                name = "DoorPanel", kind = Kind.Rise, tr = go.transform, renderers = new Renderer[] { go.GetComponent<Renderer>() },
                p0 = hid, p1 = rest, p2 = hid - rest, r0 = q, r1 = q, a = 19.4f, b = 1.6f, c = 21.5f, d = 1.2f
            });
        }
        log.AppendLine("Facade: 24 slabs + door panel, " + facadeV + " v (door 2.0 x " + F(ch * doorCourses) + " m)");
        totalAnimV += facadeV;

        // interior room (portal-local mesh on a child at the portal pose)
        var room = Go("Interior", g, null, null);
        room.transform.localPosition = PL(0, 0, 0); room.transform.localRotation = q;
        var rb = new MB(4);
        const float ix = 3.7f, wt = 0.4f, iz0 = 1.3f, iz1 = 4.7f, ceil = 4.4f;
        rb.Box(1, -ix - wt, 0f, iz0, ix + wt, y0, iz1 + wt);                               // floor
        rb.Box(0, -ix - wt, y0, iz0, -ix, ceil, iz1 + wt);                                 // left wall
        rb.Box(0, ix, y0, iz0, ix + wt, ceil, iz1 + wt);                                   // right wall
        rb.Box(0, -ix, y0, iz1, ix, ceil, iz1 + wt);                                       // back wall
        rb.Box(0, -ix - wt, ceil, iz0, ix + wt, ceil + 0.4f, iz1 + wt);                    // ceiling
        rb.Box(1, -ix, ceil - 0.3f, iz0, ix, ceil, iz0 + 0.35f);                           // beam behind the facade
        foreach (float px in new[] { -2.5f, 2.5f }) rb.Box(1, px - 0.25f, y0, iz1 - 0.18f, px + 0.25f, ceil - 0.3f, iz1); // pilasters
        rb.Box(1, -2.75f, 3.45f, iz1 - 0.22f, 2.75f, 3.75f, iz1);                          // lintel band
        rb.Box(1, -1.6f, y0, 2.4f, 1.6f, y0 + 0.03f, 4.2f);                                // floor inlay
        foreach (int sx in new[] { -1, 1 }) rb.Box(2 == 2 ? 1 : 1, sx > 0 ? ix - 0.08f : -ix, 1.5f, 2.3f, sx > 0 ? ix : -ix + 0.08f, 3.0f, 3.9f); // side panels
        rb.Box(1, -0.45f, y0, 3.65f, 0.45f, y0 + 0.85f, 4.35f);                            // pedestal
        rb.Prism(1, new Vector3(0f, y0 + 0.85f, 4.0f), 0.55f, 0.28f, 8);                   // bowl
        rb.Disc(3, new Vector3(0f, y0 + 1.12f, 4.0f), 0.42f, 8);                           // warm ember (static, no flicker)
        var ids = RuneSequence.Band(9, lib.Count, RuneSequence.SeedFrom("P6/Interior"));
        for (int i = 0; i < 5; i++)
            rb.Glyph(2, lib, ids[i], Matrix4x4.Translate(new Vector3(-1.6f + i * 0.8f, 2.55f, iz1 - 0.01f)), 0.6f, 0f);
        for (int i = 0; i < 2; i++)
        {
            rb.Glyph(2, lib, ids[5 + i], Matrix4x4.TRS(new Vector3(-ix + 0.1f, 2.25f, 2.75f + i * 0.7f), Quaternion.Euler(0, -90, 0), Vector3.one), 0.6f, 0f);
            rb.Glyph(2, lib, ids[7 + i], Matrix4x4.TRS(new Vector3(ix - 0.1f, 2.25f, 3.45f - i * 0.7f), Quaternion.Euler(0, 90, 0), Vector3.one), 0.6f, 0f);
        }
        var roomMesh = Save(rb.ToMesh(), "P6_Interior");
        var intRunes = RuneMat("P6_InteriorRunes", false, new Color(0.3f, 1.15f, 1.05f), new Color(0.09f, 0.1f, 0.1f), 3002);
        intRunes.SetFloat("_Reveal", 1.2f); intRunes.SetFloat("_Glow", 0.4f);
        var warm = RuneMat("P6_Warm", true, new Color(1.7f, 0.9f, 0.42f), new Color(1.7f, 0.9f, 0.42f), 3002);
        warm.SetFloat("_Reveal", 1.2f); warm.SetFloat("_Glow", 1f);
        room.AddComponent<MeshFilter>().sharedMesh = roomMesh;
        var roomR = room.AddComponent<MeshRenderer>(); roomR.sharedMaterials = new[] { lime, carved, intRunes, warm };
        var cols = new List<Collider>();
        System.Action<Vector3, Vector3> Bc = (mn, mx) => { var b = room.AddComponent<BoxCollider>(); b.center = (mn + mx) * 0.5f; b.size = mx - mn; cols.Add(b); };
        Bc(new Vector3(-ix - wt, 0f, iz0), new Vector3(ix + wt, y0, iz1 + wt));
        Bc(new Vector3(-ix - wt, y0, iz0), new Vector3(-ix, ceil, iz1 + wt));
        Bc(new Vector3(ix, y0, iz0), new Vector3(ix + wt, ceil, iz1 + wt));
        Bc(new Vector3(-ix, y0, iz1), new Vector3(ix, ceil, iz1 + wt));
        Bc(new Vector3(-ix - wt, ceil, iz0), new Vector3(ix + wt, ceil + 0.4f, iz1 + wt));
        Bc(new Vector3(-0.45f, y0, 3.65f), new Vector3(0.45f, y0 + 1.13f, 4.35f));
        var lampGo = new GameObject("InteriorLamp"); lampGo.transform.SetParent(room.transform, false);
        lampGo.transform.localPosition = new Vector3(0f, 2.9f, 3.0f);
        var lamp = lampGo.AddComponent<Light>(); lamp.type = LightType.Point; lamp.range = 7.5f; lamp.intensity = 2.2f; lamp.shadows = LightShadows.None;
        var warmCol = new Color(1f, 0.74f, 0.48f); lamp.color = warmCol;
        parts.Add(new Part
        {
            name = "Interior", kind = Kind.Visible, renderers = new Renderer[] { roomR }, colliders = cols.ToArray(), a = 21f,
            light = lamp, lightMax = 2.2f, lightFrom = warmCol, lightTo = warmCol
        });
        log.AppendLine("Interior room: " + VT(roomMesh) + ", 6 box colliders, warm point light (no shadows), 9 carved glyphs; hidden from 21 s");
    }

    // ------------------------------------------------------------------ B: conduit wave altar -> door (N4 meshes, copied)
    static void BuildConduit(List<Part> parts)
    {
        var g = Group("Conduit_wave");
        var mat = CopyMat("Assets/_Game/Art/Hub/N4/Rune.mat", "P6_Conduit");
        int n = 0, v = 0;
        for (int i = 0; i < 12; i++)
        {
            string src = "Assets/_Game/Art/Hub/N4/Conduit_" + i + ".asset", dst = ArtDir + "/Meshes/P6_Conduit_" + i + ".asset";
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(dst) == null) { if (AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(src) == null) continue; AssetDatabase.CopyAsset(src, dst); }
            var mesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(dst);
            var go = Go("Conduit_" + i, g, mesh, new[] { mat }, false);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); // N4 meshes are in world space
            v += mesh.vertexCount; n++;
            parts.Add(new Part { name = go.name, kind = Kind.Glow, glow = go.GetComponent<Renderer>(), prop = GlowProp.RuneGlow, glowMax = 1f, a = 2.0f + i * 0.45f, b = 1.4f });
        }
        log.AppendLine("Conduit: " + n + " segments " + v + " v (N4 meshes copied), glow 2.0-8.4 s altar -> door; the altar's Portal_Floor_Conduit is hidden while P6 runs");
    }

    // ------------------------------------------------------------------ C: rune wave bands on the tier faces
    static void BuildRuneWaves(List<Part> parts)
    {
        var avoid = new List<Bounds>();
        var detail = temple.Find("P3_TempleDetail");
        if (detail)
            foreach (var r in detail.GetComponentsInChildren<Renderer>())
            {
                if (r.name.Contains("Vine") || r.transform.parent && r.transform.parent.name.Contains("Vine")) continue;
                var b = r.bounds; if (b.size.magnitude > 30f) continue;
                b.Expand(0.35f); avoid.Add(b);
            }
        float gh = 1.0f, cellW = gh * (4f + lib.strokeWidthUnits * 2f) / 6f, pitch = cellW + 0.5f;
        var door = PL(0f, 1f, -2f);
        // level: top height, front half width, centre skip half width, side z range
        var levels = new[]
        {
            new Vector4(74f, 30.5f, 11.5f, 0f), new Vector4(82f, 23.5f, 11f, 0f), new Vector4(89f, 20.5f, 0f, 0f),
            new Vector4(94f, 14.5f, 0f, 0f), new Vector4(103f, 9.5f, 0f, 0f)
        };
        var glyphs = new List<KeyValuePair<Matrix4x4, float>>(); var glyphIds = new List<int>();
        var levelOf = new List<int>();
        var report = new StringBuilder();
        for (int L = 0; L < levels.Length; L++)
        {
            float top = levels[L].x, xHalf = levels[L].y, skip = levels[L].z;
            // faces: 0 front (+z rays), 1 left (+x rays from -x), 2 right
            for (int face = 0; face < 3; face++)
            {
                List<Matrix4x4> best = null;
                foreach (float off in new[] { 1.2f, 1.8f, 2.4f, 3.0f })
                {
                    float y = top - off;
                    var cand = new List<Matrix4x4>(); var hits = new List<Vector3>(); var norms = new List<Vector3>();
                    if (face == 0)
                        for (float x = -xHalf + cellW; x <= xHalf - cellW; x += pitch)
                        {
                            if (Mathf.Abs(x) < skip) continue;
                            Vector3 p, n; if (!Hit(new Vector3(x, y, -60f), Vector3.forward, out p, out n)) continue;
                            if (n.z > -0.8f) continue; hits.Add(p); norms.Add(n);
                        }
                    else
                    {
                        float sx = face == 1 ? -1f : 1f;
                        for (float z = -4f; z <= 90f; z += pitch)
                        {
                            Vector3 p, n; if (!Hit(new Vector3(sx * 60f, y, z), new Vector3(-sx, 0f, 0f), out p, out n)) continue;
                            if (n.x * sx < 0.8f) continue; hits.Add(p); norms.Add(n);
                        }
                    }
                    if (hits.Count == 0) continue;
                    // keep the hits on this level's face plane (median depth), drop alcoves and lower/upper tiers
                    var depths = new List<float>(); foreach (var h in hits) depths.Add(face == 0 ? h.z : h.x);
                    depths.Sort(); float med = depths[depths.Count / 2];
                    for (int i = 0; i < hits.Count; i++)
                    {
                        float dd = face == 0 ? hits[i].z : hits[i].x; if (Mathf.Abs(dd - med) > 1.2f) continue;
                        Vector3 pos = hits[i] + norms[i] * 0.04f;
                        Vector3 w = root.TransformPoint(pos); bool blocked = false;
                        foreach (var b in avoid) if (b.Contains(w)) { blocked = true; break; }
                        if (blocked) continue;
                        cand.Add(Matrix4x4.TRS(pos, Quaternion.LookRotation(-norms[i], Vector3.up), Vector3.one));
                    }
                    if (best == null || cand.Count > best.Count + 2) best = cand;
                }
                if (best == null || best.Count == 0) continue;
                var ids = RuneSequence.Band(best.Count, lib.Count, RuneSequence.SeedFrom("P6/Wave/" + L + "/" + face));
                for (int i = 0; i < best.Count; i++)
                {
                    Vector3 pos = best[i].GetColumn(3);
                    glyphs.Add(new KeyValuePair<Matrix4x4, float>(best[i], Vector3.Distance(pos, door))); glyphIds.Add(ids[i]); levelOf.Add(L);
                }
                report.Append(" L" + L + "/" + (face == 0 ? "front" : face == 1 ? "left" : "right") + " " + best.Count);
            }
        }
        float maxD = 1f; foreach (var kv in glyphs) maxD = Mathf.Max(maxD, kv.Value);
        var mb = new MB(1);
        for (int i = 0; i < glyphs.Count; i++)
        {
            float order = Mathf.Clamp01(0.72f * glyphs[i].Value / maxD + 0.28f * levelOf[i] / 4f);
            mb.Glyph(0, lib, glyphIds[i], glyphs[i].Key, gh, order);
        }
        var mesh = Save(mb.ToMesh(), "P6_RuneWaves");
        var mat = RuneMat("P6_WaveRunes", false, new Color(0.3f, 1.55f, 1.45f), new Color(0.2f, 0.19f, 0.17f), 3002);
        var go = Go("RuneWaves", root, mesh, new[] { mat }, false);
        parts.Add(new Part { name = "RuneWaves", kind = Kind.Glow, glow = go.GetComponent<Renderer>(), prop = GlowProp.Reveal, glowMax = 1f, a = 7.5f, b = 7.5f });
        log.AppendLine("RuneWaves: " + glyphs.Count + " glyphs, " + VT(mesh) + " (1 draw), reveal 7.5-15 s from the door outward and up;" + report);
    }

    // ------------------------------------------------------------------ D: corner towers (telescoping blocks)
    static void BuildTowers(List<Part> parts, List<Vector4> dust)
    {
        var g = Group("Towers");
        var carved = AwakenStone();
        var glowMat = RuneMat("P6_Eyes", true, new Color(0.45f, 1.75f, 1.65f), new Color(0.04f, 0.07f, 0.07f), 3002);
        glowMat.SetFloat("_Reveal", 1.2f);
        var spots = new[] { new Vector2(-27.5f, 3.5f), new Vector2(27.5f, 3.5f), new Vector2(-27.5f, 55f), new Vector2(27.5f, 55f) };
        float[] w = { 4.6f, 4.0f, 3.5f, 3.0f, 2.5f }, h = { 3.0f, 4.0f, 4.0f, 4.0f, 4.0f };
        int tv = 0;
        for (int ti = 0; ti < spots.Length; ti++)
        {
            float z, top;
            if (!FindTop(spots[ti].x, spots[ti].y, 74f, 0.6f, 4f, out z, out top)) log.AppendLine("  WARN tower " + ti + " top " + F(top) + " at z " + F(z));
            float x = spots[ti].x;
            float yAcc = top;
            dust.Add(new Vector4(x, top, z, 14f + ti * 0.6f));
            for (int k = 0; k <= w.Length; k++)
            {
                bool cap = k == w.Length;
                var mb = new MB(2);
                float bw = cap ? 2.1f : w[k] * 0.5f, bh = cap ? 4.8f : h[k];
                if (cap) mb.Pyramid(0, Vector3.zero, 1.05f, 1.05f, bh);
                else
                {
                    mb.Box(0, -bw, 0f, -bw, bw, bh, bw, false);
                    if (k == 1 || k == 3)
                        for (int f = 0; f < 4; f++)
                        {
                            var m = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 90f * f, 0f), Vector3.one);
                            mb.QuadFacing(1, m.MultiplyPoint3x4(new Vector3(0f, bh * 0.5f, -bw - 0.025f)), m.MultiplyVector(Vector3.back), 0.36f, bh * 0.32f, 0f);
                        }
                }
                var mesh = Save(mb.ToMesh(), "P6_Tower_" + (cap ? "Cap" : "Block" + k) + "_" + ti);
                tv += mesh.vertexCount;
                var go = Go("Tower" + ti + (cap ? "_Cap" : "_Block" + k), g, mesh, new[] { carved, glowMat });
                Vector3 rest = new Vector3(x, yAcc, z), hid = new Vector3(x, top - bh - 0.05f, z);
                go.transform.localPosition = hid;
                var bc = cap ? null : go.AddComponent<BoxCollider>();
                if (bc) { bc.center = new Vector3(0f, bh * 0.5f, 0f); bc.size = new Vector3(bw * 2f, bh, bw * 2f); }
                float a = 14f + ti * 0.6f + k * 1.15f, b = 1.9f;
                var r = go.GetComponent<Renderer>();
                parts.Add(new Part
                {
                    name = go.name, kind = Kind.Rise, tr = go.transform, renderers = new[] { r }, colliders = bc ? new Collider[] { bc } : new Collider[0],
                    p0 = hid, p1 = rest, a = a, b = b, glow = (k == 1 || k == 3) ? r : null, prop = GlowProp.Glow, glowMax = 1f, ga = a + b, gb = 2.0f
                });
                yAcc += bh;
            }
            log.AppendLine("  tower " + ti + " at " + V(new Vector3(x, top, z)) + " height " + F(yAcc - top) + " m");
        }
        totalAnimV += tv;
        log.AppendLine("Towers: 4 x (5 blocks + cap), " + tv + " v total, rise 14-22 s telescoping out of tier 1");
    }

    // ------------------------------------------------------------------ E: I-pillars -> floating ring
    public static readonly Vector3 RingCentre = new Vector3(0f, 109f, 31.5f);
    public const float RingRadius = 24f;
    static void BuildRingPillars(List<Part> parts, List<Vector4> dust)
    {
        var g = Group("Ring_Pillars");
        var lime = AwakenStone();
        var runeMat = RuneMat("P6_PillarRunes", false, new Color(0.3f, 1.55f, 1.45f), new Color(0.1f, 0.12f, 0.12f), 3002);
        const int N = 24;
        float x0 = -17.5f, x1 = 17.5f, z0 = 17.5f, z1 = 46f;
        var spots = new List<Vector3>();
        for (int cand = N; cand < 44 && spots.Count < N; cand++)
        {
            spots.Clear();
            float per = 2f * ((x1 - x0) + (z1 - z0));
            for (int i = 0; i < cand; i++)
            {
                float d = (i + 0.5f) * per / cand; float x, z;
                if (d < x1 - x0) { x = x0 + d; z = z0; }
                else if ((d -= x1 - x0) < z1 - z0) { x = x1; z = z0 + d; }
                else if ((d -= z1 - z0) < x1 - x0) { x = x1 - d; z = z1; }
                else { d -= x1 - x0; x = x0; z = z1 - d; }
                if (Mathf.Abs(x) < 6.5f && z > 40f) continue;
                float y = Top(x, z); if (y < 88f || y > 90.5f) continue;
                spots.Add(new Vector3(x, y, z));
            }
        }
        while (spots.Count > N) spots.RemoveAt(spots.Count - 1);
        // rise order: from the front centre outward; ring slots in the same angular order (all swirl the same way)
        var th0 = new float[spots.Count];
        for (int i = 0; i < spots.Count; i++) { var rel = spots[i] - RingCentre; th0[i] = Mathf.Atan2(rel.x, rel.z) * Mathf.Rad2Deg; }
        var byAngle = new List<int>(); for (int i = 0; i < spots.Count; i++) byAngle.Add(i);
        byAngle.Sort((a, b) => th0[a].CompareTo(th0[b]));
        float sx = 0f, sy = 0f;
        for (int k = 0; k < byAngle.Count; k++) { float d = (th0[byAngle[k]] - k * 360f / spots.Count) * Mathf.Deg2Rad; sx += Mathf.Sin(d); sy += Mathf.Cos(d); }
        float baseAng = Mathf.Atan2(sx, sy) * Mathf.Rad2Deg;
        var slot = new float[spots.Count];
        for (int k = 0; k < byAngle.Count; k++) slot[byAngle[k]] = baseAng + k * 360f / spots.Count;
        var byFront = new List<int>(); for (int i = 0; i < spots.Count; i++) byFront.Add(i);
        byFront.Sort((a, b) => (new Vector2(spots[a].x, spots[a].z - z0).sqrMagnitude).CompareTo(new Vector2(spots[b].x, spots[b].z - z0).sqrMagnitude));
        var rank = new int[spots.Count]; for (int k = 0; k < byFront.Count; k++) rank[byFront[k]] = k;
        var ids = RuneSequence.Band(spots.Count * 2, lib.Count, RuneSequence.SeedFrom("P6/RingPillars"));
        int pv = 0;
        for (int i = 0; i < spots.Count; i++)
        {
            var mb = new MB(2);
            mb.Box(0, -0.75f, 0f, -0.75f, 0.75f, 0.8f, 0.75f, false);
            mb.Box(0, -0.4f, 0.8f, -0.4f, 0.4f, 8.2f, 0.4f, false);
            mb.Box(0, -0.75f, 8.2f, -0.75f, 0.75f, 9.0f, 0.75f);
            for (int j = 0; j < 2; j++)
                mb.Glyph(1, lib, ids[i * 2 + j], Matrix4x4.TRS(new Vector3(0f, 3.4f + j * 2.3f, 0.415f), Quaternion.Euler(0f, 180f, 0f), Vector3.one), 0.7f, j * 0.5f);
            var mesh = Save(mb.ToMesh(), "P6_RingPillar_" + i.ToString("00"));
            pv += mesh.vertexCount;
            var go = Go("RingPillar_" + i.ToString("00"), g, mesh, new[] { lime, runeMat });
            Vector3 stand = new Vector3(spots[i].x, spots[i].y - 0.02f, spots[i].z), hid = stand - new Vector3(0f, 9.1f, 0f);
            var r0 = Quaternion.Euler(0f, th0[i], 0f);
            go.transform.localPosition = hid; go.transform.localRotation = r0;
            float a = 16f + rank[i] * 0.11f, c = 20.5f + rank[i] * 0.24f;
            var r = go.GetComponent<Renderer>();
            parts.Add(new Part
            {
                name = go.name, kind = Kind.RingPillar, tr = go.transform, renderers = new[] { r },
                p0 = hid, p1 = stand, p2 = new Vector3(slot[i], -4.5f + (i % 2 == 0 ? 0.7f : -0.7f), 0f), r0 = r0, r1 = r0,
                a = a, b = 2.1f, c = c, d = 3.6f, glow = r, prop = GlowProp.Reveal, glowMax = 1f, ga = c + 0.8f, gb = 2.6f
            });
        }
        dust.Add(new Vector4(-12f, 89.2f, 17.5f, 16f)); dust.Add(new Vector4(12f, 89.2f, 17.5f, 16.3f));
        dust.Add(new Vector4(-17.5f, 89.2f, 32f, 16.8f)); dust.Add(new Vector4(17.5f, 89.2f, 32f, 17.1f));
        totalAnimV += pv;
        log.AppendLine("Ring pillars: " + spots.Count + " x " + (spots.Count > 0 ? pv / spots.Count : 0) + " v = " + pv + " v, rise 16-21 s from tier 3, spiral into the ring 20.5-29.7 s (centre " + V(RingCentre) + ", r " + F(RingRadius) + ")");
    }

    // ------------------------------------------------------------------ P6b: lighter weathered stone + carved faces
    public const string AwakenStonePath = ArtDir + "/Materials/P6_Stone_Awaken.mat";
    static readonly string[] HeadNames = { "GuardianMask", "RuneTablet", "CrownedHead" };

    /// <summary>Copy of P4_Stone_Carved on Reliquary/Hub/StoneAwaken: lighter tint, a little albedo lift so the parts
    /// do not go black against the sky, little moss, cyan view rim that ramps with the global _P6Awake.</summary>
    static Material AwakenStone()
    {
        var m = CopyMat(PortalMats + "P4_Stone_Carved.mat", "P6_Stone_Awaken");
        var sh = Shader.Find("Reliquary/Hub/StoneAwaken");
        if (sh) m.shader = sh;
        m.SetColor("_BaseColor", new Color(0.84f, 0.78f, 0.64f, 1f));
        m.SetFloat("_Contrast", 0.8f);
        m.SetFloat("_MossAmount", 0.03f);
        m.SetFloat("_DampAmount", 0f);
        m.SetFloat("_Lift", 0.32f);
        m.SetColor("_RimColor", new Color(0.25f, 1.1f, 1.05f, 1f));
        m.SetFloat("_RimPower", 3.2f);
        m.SetFloat("_RimStrength", 0.7f);
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Three carved faces (brow ridge, nose block, lips with a slit between, cheeks/ears, crest) from boxes,
    /// each <= 300 v; the eyes are a separate glow mesh under the brow. Mesh asset names are kept (overwritten in place).</summary>
    static void BuildHeadMeshes(out UnityEngine.Mesh[] meshes, out UnityEngine.Mesh[] eyeMeshes)
    {
        meshes = new UnityEngine.Mesh[3]; eyeMeshes = new UnityEngine.Mesh[3];
        for (int vi = 0; vi < 3; vi++)
        {
            var mb = new MB(1); var eb = new MB(1);
            if (vi == 0)
            {
                // GuardianMask: broad face, ear flaps, crest
                mb.Box(0, -1.2f, -1.6f, -0.3f, 1.2f, 1.4f, 0.6f);          // head block, face at z -0.3
                mb.Box(0, -1.3f, 0.38f, -0.68f, 1.3f, 0.72f, -0.3f);       // brow ridge
                mb.Box(0, -0.24f, -0.5f, -0.78f, 0.24f, 0.38f, -0.3f);     // nose bridge
                mb.Box(0, -0.42f, -0.72f, -0.72f, 0.42f, -0.5f, -0.3f);    // nose base
                mb.Box(0, -1.12f, -0.8f, -0.5f, -0.55f, -0.18f, -0.3f);    // cheek L
                mb.Box(0, 0.55f, -0.8f, -0.5f, 1.12f, -0.18f, -0.3f);      // cheek R
                mb.Box(0, -0.68f, -1.02f, -0.66f, 0.68f, -0.86f, -0.3f);   // upper lip
                mb.Box(0, -0.62f, -1.45f, -0.62f, 0.62f, -1.14f, -0.3f);   // lower lip / chin (slit -1.14..-1.02)
                mb.Box(0, -1.65f, -0.65f, -0.1f, -1.2f, 0.85f, 0.35f);     // ear L
                mb.Box(0, 1.2f, -0.65f, -0.1f, 1.65f, 0.85f, 0.35f);       // ear R
                mb.Box(0, -0.5f, 1.4f, -0.2f, 0.5f, 2.15f, 0.45f);         // crest
                eb.Diamond(0, new Vector3(-0.62f, 0.12f, -0.34f), 0.66f, 0.36f); eb.Diamond(0, new Vector3(0.62f, 0.12f, -0.34f), 0.66f, 0.36f);
            }
            else if (vi == 1)
            {
                // RuneTablet (name kept): tall elongated head like the Atlantis carvings, headband, carved cheek bands
                mb.Box(0, -1.0f, -2.0f, -0.35f, 1.0f, 1.6f, 0.35f);        // head block, face at z -0.35
                mb.Box(0, -0.75f, 1.6f, -0.3f, 0.75f, 2.15f, 0.3f);        // crown taper
                mb.Box(0, -0.7f, -2.45f, -0.3f, 0.7f, -2.0f, 0.3f);        // chin taper
                mb.Box(0, -1.08f, 1.22f, -0.5f, 1.08f, 1.46f, 0.42f);      // headband
                mb.Box(0, -1.05f, 0.72f, -0.62f, 1.05f, 0.98f, -0.35f);    // brow ridge
                mb.Box(0, -0.2f, -0.62f, -0.72f, 0.2f, 0.72f, -0.35f);     // long nose
                mb.Box(0, -0.38f, -0.82f, -0.66f, 0.38f, -0.62f, -0.35f);  // nose base
                mb.Box(0, -0.55f, -1.22f, -0.64f, 0.55f, -1.06f, -0.35f);  // upper lip
                mb.Box(0, -0.5f, -1.55f, -0.6f, 0.5f, -1.32f, -0.35f);    // lower lip (slit -1.32..-1.22)
                mb.Box(0, -0.96f, -1.3f, -0.47f, -0.76f, 0.45f, -0.35f);   // carved cheek band L
                mb.Box(0, 0.76f, -1.3f, -0.47f, 0.96f, 0.45f, -0.35f);     // carved cheek band R
                eb.Diamond(0, new Vector3(-0.45f, 0.44f, -0.37f), 0.52f, 0.26f); eb.Diamond(0, new Vector3(0.45f, 0.44f, -0.37f), 0.52f, 0.26f);
            }
            else
            {
                // CrownedHead: deep block head, crown band with three spikes, ears, jaw
                mb.Box(0, -1.0f, -1.4f, -0.8f, 1.0f, 0.9f, 0.8f);          // head block, face at z -0.8
                mb.Box(0, -0.8f, -1.75f, -0.7f, 0.8f, -1.4f, 0.6f);        // jaw
                mb.Box(0, -1.1f, 0.18f, -1.08f, 1.1f, 0.5f, -0.8f);        // brow ridge
                mb.Box(0, -0.22f, -0.55f, -1.14f, 0.22f, 0.18f, -0.8f);    // nose bridge
                mb.Box(0, -0.36f, -0.72f, -1.08f, 0.36f, -0.52f, -0.8f);   // nose base
                mb.Box(0, -0.55f, -1.0f, -1.06f, 0.55f, -0.86f, -0.8f);    // upper lip
                mb.Box(0, -0.5f, -1.32f, -1.02f, 0.5f, -1.1f, -0.8f);      // lower lip (slit -1.1..-1.0)
                mb.Box(0, -1.12f, 0.9f, -0.92f, 1.12f, 1.3f, 0.92f);       // crown band
                mb.Box(0, -1.25f, -0.6f, -0.2f, -1.0f, 0.35f, 0.3f);       // ear L
                mb.Box(0, 1.0f, -0.6f, -0.2f, 1.25f, 0.35f, 0.3f);         // ear R
                foreach (float px in new[] { -0.72f, 0f, 0.72f }) mb.Pyramid(0, new Vector3(px, 1.3f, -0.55f), 0.26f, 0.26f, px == 0f ? 1.05f : 0.8f);
                eb.Diamond(0, new Vector3(-0.5f, -0.1f, -0.82f), 0.55f, 0.28f); eb.Diamond(0, new Vector3(0.5f, -0.1f, -0.82f), 0.55f, 0.28f);
            }
            meshes[vi] = Save(mb.ToMesh(), "P6_Head_" + HeadNames[vi]);
            eyeMeshes[vi] = Save(eb.ToMesh(), "P6_Head_" + HeadNames[vi] + "_Eyes");
            if (log != null) log.AppendLine("  head " + HeadNames[vi] + ": " + VT(meshes[vi]) + " + eyes " + VT(eyeMeshes[vi]));
        }
    }

    /// <summary>P6b in place (no rebuild, so hand edits under P6_TempleAwakening survive): rewrite the head meshes, put the
    /// StoneAwaken material on towers, ring pillars and heads, hide the original portal stone before the P4 frame rises,
    /// add two dust puffs at the threshold to cover that swap.</summary>
    [MenuItem("Tools/Reliquary/Temple/P6b Apply look (in place)")]
    static void MenuApplyP6b() { Debug.Log(ApplyP6b()); }
    public const float OriginalStoneHideAt = 24.9f;
    public static string ApplyP6b()
    {
        log = new StringBuilder();
        lib = AssetDatabase.LoadAssetAtPath<RuneLibrary>("Assets/_Game/Art/Hub/Runes/RuneLibrary.asset");
        var c = Controller; if (!c) return "no controller";
        UnityEngine.Mesh[] meshes, eyeMeshes;
        BuildHeadMeshes(out meshes, out eyeMeshes);
        var mat = AwakenStone();
        int swapped = 0;
        foreach (var gname in new[] { "Towers", "Ring_Pillars", "Heads" })
        {
            var g = c.transform.Find(gname); if (!g) { log.AppendLine("  WARN no group " + gname); continue; }
            foreach (Transform ch in g)
            {
                var r = ch.GetComponent<MeshRenderer>(); if (!r) continue;
                var mats = r.sharedMaterials; if (mats.Length == 0) continue;
                mats[0] = mat; r.sharedMaterials = mats; EditorUtility.SetDirty(r); swapped++;
            }
        }
        c.originalStoneHideAt = OriginalStoneHideAt;
        var dl = new List<Vector4>(c.dustSources);
        root = c.transform; p4 = GameObject.Find("TEMPLE_Expedition").transform.Find("P4_Portal");
        var d1 = PL(-3.2f, 0.3f, -0.6f); var d2 = PL(3.2f, 0.3f, -0.6f);
        bool has = false; foreach (var d in dl) if (Mathf.Abs(d.w - 24.3f) < 0.01f) has = true;
        if (!has) { dl.Add(new Vector4(d1.x, d1.y, d1.z, 24.3f)); dl.Add(new Vector4(d2.x, d2.y, d2.z, 24.4f)); }
        c.dustSources = dl.ToArray();
        EditorUtility.SetDirty(c);
        EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
        AssetDatabase.SaveAssets();
        c.SetState(c.T, c.IdleSeconds);
        log.AppendLine("P6b: " + swapped + " renderers -> P6_Stone_Awaken, original stone hidden from " + F(OriginalStoneHideAt) + " s, dust " + c.dustSources.Length);
        return log.ToString();
    }

    // ------------------------------------------------------------------ F: floating carved heads (3 variants x 2)
    static void BuildHeads(List<Part> parts)
    {
        var g = Group("Heads");
        var panel = AwakenStone();
        var eyes = RuneMat("P6_Eyes", true, new Color(0.45f, 1.75f, 1.65f), new Color(0.04f, 0.07f, 0.07f), 3002);
        eyes.SetFloat("_Reveal", 1.2f); // driven by _Glow only (GlowProp.Glow)
        UnityEngine.Mesh[] meshes, eyeMeshes;
        BuildHeadMeshes(out meshes, out eyeMeshes);
        string[] names = HeadNames;
        // (variant, x, emerge z, expected ledge top, hover height above ledge, hover z)
        var defs = new[] { new Vector4(0, 21f, 1.5f, 74f), new Vector4(1, 13f, 6f, 82f), new Vector4(2, 8.5f, 13f, 89f) };
        float[] hoverUp = { 8.2f, 8.4f, 9.2f }, hoverZ = { -3.0f, 1.5f, 9.5f };
        const float headScale = 2.0f; // ~5 x 7 m: reads at phone size against a 60 m temple
        int hv = 0, idx = 0;
        var plaza = new Vector3(0f, 0f, -34f);
        for (int di = 0; di < defs.Length; di++)
            for (int s = -1; s <= 1; s += 2, idx++)
            {
                int vi = (int)defs[di].x; float x = s * defs[di].y;
                float z, top;
                if (!FindTop(x, defs[di].z, defs[di].w, 0.7f, 3f, out z, out top)) log.AppendLine("  WARN head " + idx + " ledge " + F(top) + " at z " + F(z));
                Vector3 hid = new Vector3(x, top - 4.6f, z), up = new Vector3(x, top + 3.8f, z), hover = new Vector3(x * 1.04f, top + hoverUp[di], hoverZ[di]);
                var face = hover - plaza; face.y = 0f;
                var r1 = Quaternion.LookRotation(face.normalized, Vector3.up);
                var r0 = r1 * Quaternion.Euler(-24f, 0f, 0f);
                var go = Go("Head_" + names[vi] + (s < 0 ? "_L" : "_R"), g, meshes[vi], new[] { panel });
                var eg = Go("Eyes", go.transform, eyeMeshes[vi], new[] { eyes }, false);
                go.transform.localPosition = hid; go.transform.localRotation = r0; go.transform.localScale = Vector3.one * headScale;
                float a = 18f + idx * 0.75f;
                parts.Add(new Part
                {
                    name = go.name, kind = Kind.Head, tr = go.transform, renderers = new[] { go.GetComponent<Renderer>() },
                    p0 = hid, p1 = up, p2 = hover, r0 = r0, r1 = r1, a = a, b = 5.2f, c = idx * 1.3f,
                    glow = eg.GetComponent<Renderer>(), prop = GlowProp.Glow, glowMax = 1f, ga = a + 3.2f, gb = 2.4f
                });
                hv += meshes[vi].vertexCount + eyeMeshes[vi].vertexCount;
                log.AppendLine("  head " + idx + " " + names[vi] + " ledge " + V(new Vector3(x, top, z)) + " -> hover " + V(hover));
            }
        totalAnimV += hv;
        log.AppendLine("Heads: 6 (3 variants), " + hv + " v incl. eyes, emerge 18-22 s, hover by 23-27 s, bob 0.3 m @ 0.15 Hz");
    }

    // ------------------------------------------------------------------ G: spike obelisks at the entrance
    static void BuildSpikes(List<Part> parts, List<Vector4> dust)
    {
        var g = Group("Spikes");
        var carved = Stone("Carved");
        var runeMat = AssetDatabase.LoadAssetAtPath<Material>(ArtDir + "/Materials/P6_PillarRunes.mat");
        var ids = RuneSequence.Band(2, lib.Count, RuneSequence.SeedFrom("P6/Spikes"));
        int sv = 0;
        for (int s = -1; s <= 1; s += 2)
        {
            float x = s * 7.4f, z = -1.5f, y = Top(x, z);
            for (float zz = -1.5f; zz >= -6f && Mathf.Abs(y - 65.2f) > 0.5f; zz -= 0.5f) { z = zz; y = Top(x, z); }
            var mb = new MB(2);
            mb.Box(0, -0.9f, 0f, -0.9f, 0.9f, 1.6f, 0.9f, false);
            mb.Pyramid(0, new Vector3(0f, 1.6f, 0f), 0.68f, 0.68f, 11.6f);
            mb.Glyph(1, lib, ids[(s + 1) / 2], Matrix4x4.Translate(new Vector3(0f, 0.8f, -0.92f)), 1.0f, 0f);
            var mesh = Save(mb.ToMesh(), "P6_Spike_" + (s < 0 ? "L" : "R"));
            sv += mesh.vertexCount;
            var go = Go("Spike_" + (s < 0 ? "L" : "R"), g, mesh, new[] { carved, runeMat });
            Vector3 rest = new Vector3(x, y - 0.02f, z), hid = rest - new Vector3(0f, 13.4f, 0f);
            var face = new Vector3(x, 0f, z) - new Vector3(0f, 0f, -34f); face.y = 0f;
            var rot = Quaternion.LookRotation(face.normalized, Vector3.up);
            go.transform.localPosition = hid; go.transform.localRotation = rot;
            var bc = go.AddComponent<BoxCollider>(); bc.center = new Vector3(0f, 2.5f, 0f); bc.size = new Vector3(1.8f, 5f, 1.8f);
            float a = 22f + (s > 0 ? 0.5f : 0f);
            var r = go.GetComponent<Renderer>();
            parts.Add(new Part
            {
                name = go.name, kind = Kind.Rise, tr = go.transform, renderers = new[] { r }, colliders = new Collider[] { bc },
                p0 = hid, p1 = rest, r0 = rot, r1 = rot, a = a, b = 4.0f, glow = r, prop = GlowProp.Reveal, glowMax = 1f, ga = a + 3.5f, gb = 1.5f
            });
            dust.Add(new Vector4(x, y, z, a));
            log.AppendLine("  spike at " + V(rest));
        }
        totalAnimV += sv;
        log.AppendLine("Spikes: 2 x " + (sv / 2) + " v, rise 22-26.5 s, 13.2 m tall, base colliders (outside the |x|<6.5 walk lane)");
    }

    // ------------------------------------------------------------------ H: sky light shafts
    static void BuildSkyShafts(List<Part> parts)
    {
        var mat = Mat("P6_SkyShafts", "Reliquary/Portal/Soft");
        mat.SetFloat("_Mode", 0f); mat.SetColor("_Color", new Color(0.46f, 0.43f, 0.32f)); mat.renderQueue = 3010;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var seed = new List<Vector4>(); var t = new List<int>();
        var defs = new[] { new Vector4(0f, 104.5f, 31f, 8f), new Vector4(-15f, 89.5f, 22f, 5.5f), new Vector4(15f, 89.5f, 40f, 5.5f) };
        for (int s = 0; s < defs.Length; s++)
        {
            var b = new Vector3(defs[s].x, defs[s].y, defs[s].z); float w = defs[s].w;
            var dir = new Vector3(-0.42f, 1f, -0.3f).normalized; var top = b + dir * 75f;
            var side1 = Vector3.Cross(dir, Vector3.forward).normalized; var side2 = Vector3.Cross(dir, side1).normalized;
            foreach (var side in new[] { side1, side2 })
            {
                int i = v.Count;
                v.Add(b - side * w * 0.5f); v.Add(top - side * w * 1.1f); v.Add(top + side * w * 1.1f); v.Add(b + side * w * 0.5f);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(1, 0));
                for (int k = 0; k < 4; k++) seed.Add(new Vector4(0.21f + s * 0.29f, 0, 0, 0));
                t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }
        }
        var mesh = new UnityEngine.Mesh();
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetUVs(1, seed); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
        mesh = Save(mesh, "P6_SkyShafts");
        var go = Go("SkyShafts", root, mesh, new[] { mat }, false);
        parts.Add(new Part { name = "SkyShafts", kind = Kind.Glow, glow = go.GetComponent<Renderer>(), prop = GlowProp.Alpha, glowMax = 0.5f, a = 28f, b = 6f });
        log.AppendLine("SkyShafts: 3 x 2 soft cards " + VT(mesh) + ", fade in 28-34 s");
    }

    // ------------------------------------------------------------------ I: particles
    static ParticleSystem BuildParticles()
    {
        var mat = CopyMat("Assets/_Game/Art/Hub/N4/SoftMote.mat", "P6_SoftMote");
        var go = new GameObject("Particles_128_max"); go.transform.SetParent(root, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.playOnAwake = false; main.loop = false; main.maxParticles = 128; main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 0f; main.startLifetime = 100000f; main.simulationSpeed = 0f;
        var em = ps.emission; em.enabled = false;
        var sh = ps.shape; sh.enabled = false;
        var pr = go.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = mat; pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; pr.receiveShadows = false; pr.maxParticleSize = 0.2f;
        log.AppendLine("Particles: 1 system, 128 max (64 dust puffs + 64 motes), positions a pure function of time (SetParticles)");
        return ps;
    }

    // ------------------------------------------------------------------ tests
    /// <summary>Hash of every animated transform + flags. Used to prove the reverse lands exactly on dormant.</summary>
    public static string StateHash(out int count)
    {
        var c = Controller; ulong h = 1469598103934665603UL; int cnt = 0;
        System.Action<float> addF = f => { f += 0f; /* -0 -> +0 (same value, different bits) */ h ^= (ulong)System.BitConverter.ToInt32(System.BitConverter.GetBytes(f), 0) & 0xffffffffUL; h *= 1099511628211UL; };
        System.Action<Transform> addT = tr => { if (!tr) return; var p = tr.position; var q = tr.rotation; addF(p.x); addF(p.y); addF(p.z); addF(q.x); addF(q.y); addF(q.z); addF(q.w); cnt++; };
        foreach (var p in c.parts)
        {
            addT(p.tr);
            if(p.tr) { var scale=p.tr.localScale; addF(scale.x); addF(scale.y); addF(scale.z); }
            foreach (var r in p.renderers) if (r) addF(r.forceRenderingOff ? 1 : 0);
            foreach (var col in p.colliders) if (col) addF(col.enabled ? 1 : 0);
            if (p.light) { addF(p.light.enabled ? 1 : 0); addF(p.light.intensity); }
        }
        if (c.runeSquares) foreach (var tr in c.runeSquares.GetComponentsInChildren<Transform>()) addT(tr);
        if (c.portal) foreach (var tr in c.portal.GetComponentsInChildren<Transform>(true)) addT(tr);
        if (c.doorWall) addF(c.doorWall.enabled ? 1 : 0);
        if (c.platformCircle && c.platformCircle.pivot) addT(c.platformCircle.pivot);   // A3 spinning centre circle
        if (c.transitionV7)
        {
            foreach (var tr in c.transitionV7.solids) { addT(tr); if (tr) addF(tr.localScale.y); }
            foreach (var r in c.transitionV7.stone) if (r) addF(r.forceRenderingOff ? 1 : 0);
            foreach (var col in c.transitionV7.collision) if (col) addF(col.enabled ? 1 : 0);
        }
        if(c.finale && c.finale.restoration)
        {
            var effect=c.finale.restoration;
            foreach(var tr in effect.GetComponentsInChildren<Transform>(true))
            { addT(tr); var scale=tr.localScale;addF(scale.x);addF(scale.y);addF(scale.z); }
            foreach(var r in effect.GetComponentsInChildren<Renderer>(true))addF(r.forceRenderingOff?1:0);
            if(effect.focusGlow){addT(effect.focusGlow.transform);addF(effect.focusGlow.forceRenderingOff?1:0);}
            if(effect.dust)addF(effect.dust.particleCount);
        }
        count = cnt;
        return h.ToString("X16");
    }

    public static string ReverseTest(float dt = 0.05f)
    {
        var c = Controller; var sb = new StringBuilder();
        c.JumpTo(false); int n0; string h0 = StateHash(out n0);
        c.SetAwakened(true); int steps = 0;
        for (; steps < 100000 && (c.T < 1f || c.IdleSeconds < 5f); steps++) c.Step(dt);
        int n1; string hAwake = StateHash(out n1);
        c.SetAwakened(false); int back = 0;
        for (; back < 100000 && c.T > 0f; back++) c.Step(dt);
        c.Step(dt);
        int n2; string h1 = StateHash(out n2);
        sb.AppendLine("transforms hashed " + n0 + "; dormant " + h0 + " | awake " + hAwake + " (" + steps + " steps of " + F(dt) + " s) | after reverse " + h1 + " (" + back + " steps at 2x)");
        sb.AppendLine(h0 == h1 ? "REVERSE EXACT: hashes equal" : "REVERSE MISMATCH");
        return sb.ToString();
    }

    /// <summary>CharacterController walk along portal-local waypoints; returns the end point (portal-local).</summary>
    public static Vector3 Walk(Vector3[] waypointsPL, out float maxStall)
    {
        var go = new GameObject("P6Walker") { hideFlags = HideFlags.HideAndDontSave };
        var cc = go.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.9f, 0); cc.stepOffset = 0.45f; cc.slopeLimit = 55f; cc.skinWidth = 0.05f;
        maxStall = 0f;
        try
        {
            Vector3 start = p4.TransformPoint(waypointsPL[0]);
            RaycastHit h; if (Physics.Raycast(start + Vector3.up * 3f, Vector3.down, out h, 20f, ~0, QueryTriggerInteraction.Ignore)) start.y = h.point.y + 0.05f;
            cc.enabled = false; go.transform.position = start; cc.enabled = true;
            float vy = 0f;
            for (int w = 1; w < waypointsPL.Length; w++)
            {
                Vector3 target = p4.TransformPoint(waypointsPL[w]);
                for (int i = 0; i < 1500; i++)
                {
                    Vector3 d = target - go.transform.position; d.y = 0f;
                    if (d.magnitude < 0.2f) break;
                    vy = cc.isGrounded ? -1f : vy - 9.81f * 0.02f;
                    cc.Move(d.normalized * 4f * 0.02f + Vector3.up * vy * 0.02f);
                }
            }
            return p4.InverseTransformPoint(go.transform.position);
        }
        finally { Object.DestroyImmediate(go); }
    }

    public static string WalkTests()
    {
        if (p4 == null) { temple = GameObject.Find("TEMPLE_Expedition").transform; p4 = temple.Find("P4_Portal"); }
        var c = Controller; var sb = new StringBuilder(); float st;
        float prevT = c.T, prevIdle = c.IdleSeconds;
        try
        {
            c.SetState(0f, 0f); Physics.SyncTransforms();
            var a = Walk(new[] { new Vector3(0f, 0.3f, -13f), new Vector3(0f, 0.3f, -3f), new Vector3(0f, 0.3f, 0.9f), new Vector3(0f, 0.3f, 12f) }, out st);
            sb.AppendLine("dormant forecourt -> door -> room: end " + V(a) + (a.z > 11.7f ? "  PASS (inside the room)" : "  FAIL"));
            var a2 = Walk(new[] { new Vector3(0f, 0.3f, 6f), new Vector3(-10f, 0.3f, 6f), new Vector3(10f, 0.3f, 6f) }, out st);
            sb.AppendLine("dormant room left->right: end " + V(a2) + (a2.x > 9.7f ? "  PASS" : "  FAIL"));
            c.SetState(1f, 0f); Physics.SyncTransforms();
            var b = Walk(new[] { new Vector3(0f, 0.3f, -13f), new Vector3(0f, 0.3f, -3f), new Vector3(0f, 0.3f, 12f) }, out st);
            sb.AppendLine("active forecourt -> portal: end " + V(b) + (b.z < .2f && b.z > -.5f ? "  PASS (stopped at the portal, DoorWall)" : "  FAIL"));
            var b2 = Walk(new[] { new Vector3(-6f, 0.3f, -11f), new Vector3(6f, 0.3f, -11f) }, out st);
            sb.AppendLine("active forecourt left->right outside portal at z -11: end " + V(b2) + (b2.x > 5.7f ? "  PASS" : "  FAIL"));
            var b3 = Walk(new[] { new Vector3(0f, 0.3f, -11f), new Vector3(0f, 0.3f, -26f) }, out st);
            sb.AppendLine("active down the front stair: end " + V(b3) + (b3.z < -25.5f ? "  PASS" : "  FAIL"));
            var b4 = Walk(new[] { new Vector3(0f, 0.3f, -26f), new Vector3(0f, 0.3f, -11f) }, out st);
            sb.AppendLine("active up the front stair: end " + V(b4) + (b4.z > -11.3f ? "  PASS" : "  FAIL"));
        }
        finally { c.SetState(prevT, prevIdle); Physics.SyncTransforms(); }
        return sb.ToString();
    }

    // ------------------------------------------------------------------ mesh builder
    class MB
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>(), uv1 = new List<Vector2>();
        readonly List<int>[] subs;
        public MB(int subCount) { subs = new List<int>[subCount]; for (int i = 0; i < subCount; i++) subs[i] = new List<int>(); }

        void Add(int s, Vector3 p, Vector3 nn, Vector2 u, float order) { v.Add(p); n.Add(nn); uv.Add(u); uv1.Add(new Vector2(order, 0f)); }

        /// <summary>Quad a,b,c,d listed clockwise as seen from the side it faces.</summary>
        void Quad(int s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float order)
        {
            var nn = Vector3.Cross(b - a, c - a).normalized; int i = v.Count;
            Add(s, a, nn, new Vector2(0, 0), order); Add(s, b, nn, new Vector2(0, 1), order); Add(s, c, nn, new Vector2(1, 1), order); Add(s, d, nn, new Vector2(1, 0), order);
            subs[s].Add(i); subs[s].Add(i + 1); subs[s].Add(i + 2); subs[s].Add(i); subs[s].Add(i + 2); subs[s].Add(i + 3);
        }
        void Tri(int s, Vector3 a, Vector3 b, Vector3 c, Vector3 facing)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), facing) < 0f) { var t = b; b = c; c = t; }
            var nn = Vector3.Cross(b - a, c - a).normalized; int i = v.Count;
            Add(s, a, nn, Vector2.zero, 0f); Add(s, b, nn, Vector2.zero, 0f); Add(s, c, nn, Vector2.zero, 0f);
            subs[s].Add(i); subs[s].Add(i + 1); subs[s].Add(i + 2);
        }

        public void Box(int s, float x0, float y0, float z0, float x1, float y1, float z1, bool bottom = true)
        {
            var mn = new Vector3(x0, y0, z0); var mx = new Vector3(x1, y1, z1);
            Quad(s, new Vector3(mn.x, mn.y, mn.z), new Vector3(mn.x, mx.y, mn.z), new Vector3(mx.x, mx.y, mn.z), new Vector3(mx.x, mn.y, mn.z), 0f);
            Quad(s, new Vector3(mx.x, mn.y, mx.z), new Vector3(mx.x, mx.y, mx.z), new Vector3(mn.x, mx.y, mx.z), new Vector3(mn.x, mn.y, mx.z), 0f);
            Quad(s, new Vector3(mn.x, mn.y, mx.z), new Vector3(mn.x, mx.y, mx.z), new Vector3(mn.x, mx.y, mn.z), new Vector3(mn.x, mn.y, mn.z), 0f);
            Quad(s, new Vector3(mx.x, mn.y, mn.z), new Vector3(mx.x, mx.y, mn.z), new Vector3(mx.x, mx.y, mx.z), new Vector3(mx.x, mn.y, mx.z), 0f);
            Quad(s, new Vector3(mn.x, mx.y, mn.z), new Vector3(mn.x, mx.y, mx.z), new Vector3(mx.x, mx.y, mx.z), new Vector3(mx.x, mx.y, mn.z), 0f);
            if (bottom) Quad(s, new Vector3(mn.x, mn.y, mx.z), new Vector3(mn.x, mn.y, mn.z), new Vector3(mx.x, mn.y, mn.z), new Vector3(mx.x, mn.y, mx.z), 0f);
        }

        /// <summary>Four-sided pyramid standing on b (no base face).</summary>
        public void Pyramid(int s, Vector3 b, float hw, float hd, float h)
        {
            var apex = b + Vector3.up * h;
            var c = new[] { b + new Vector3(-hw, 0, -hd), b + new Vector3(hw, 0, -hd), b + new Vector3(hw, 0, hd), b + new Vector3(-hw, 0, hd) };
            for (int i = 0; i < 4; i++)
            {
                var p = c[i]; var q = c[(i + 1) % 4]; var mid = (p + q) * 0.5f - b; mid.y = 0f;
                Tri(s, p, apex, q, mid);
            }
        }

        /// <summary>k-sided bowl-like prism on its base centre b (sides + top).</summary>
        public void Prism(int s, Vector3 b, float r, float h, int k)
        {
            var ring0 = new Vector3[k]; var ring1 = new Vector3[k];
            for (int i = 0; i < k; i++) { float a = Mathf.PI * 2f * i / k; var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); ring0[i] = b + o * r * 0.7f; ring1[i] = b + o * r + Vector3.up * h; }
            for (int i = 0; i < k; i++)
            {
                int j = (i + 1) % k; var outw = (ring0[i] + ring0[j]) * 0.5f - b; outw.y = 0f;
                Tri(s, ring0[i], ring1[i], ring1[j], outw); Tri(s, ring0[i], ring1[j], ring0[j], outw);
            }
            var ct = b + Vector3.up * h;
            for (int i = 0; i < k; i++) Tri(s, ct, ring1[i], ring1[(i + 1) % k], Vector3.up);
        }

        public void Disc(int s, Vector3 c, float r, int k)
        {
            for (int i = 0; i < k; i++)
            {
                float a0 = Mathf.PI * 2f * i / k, a1 = Mathf.PI * 2f * (i + 1) / k;
                Tri(s, c, c + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * r, c + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * r, Vector3.up);
            }
        }

        /// <summary>Flat quad centred on c facing direction f (w x h).</summary>
        public void QuadFacing(int s, Vector3 c, Vector3 f, float w, float h, float order)
        {
            var right = Vector3.Cross(Vector3.up, -f).normalized; // as seen by a viewer looking along -f
            var up = Vector3.up;
            Vector3 a = c - right * w * 0.5f - up * h * 0.5f, b = c - right * w * 0.5f + up * h * 0.5f, cc = c + right * w * 0.5f + up * h * 0.5f, d = c + right * w * 0.5f - up * h * 0.5f;
            if (Vector3.Dot(Vector3.Cross(b - a, cc - a), f) < 0f) Quad(s, d, cc, b, a, order); else Quad(s, a, b, cc, d, order);
        }

        /// <summary>Diamond facing -z, centred on c.</summary>
        public void Diamond(int s, Vector3 c, float w, float h)
        {
            Vector3 l = c + new Vector3(-w * 0.5f, 0, 0), t = c + new Vector3(0, h * 0.5f, 0), r = c + new Vector3(w * 0.5f, 0, 0), b = c + new Vector3(0, -h * 0.5f, 0);
            Tri(s, l, t, r, Vector3.back); Tri(s, l, r, b, Vector3.back);
        }

        /// <summary>Atlas glyph quad (RuneMeshBuilder crop), facing -z in m's space; uv1.x = reveal order.</summary>
        public void Glyph(int s, RuneLibrary lib, int id, Matrix4x4 m, float gh, float order)
        {
            float w = gh * (4f + lib.strokeWidthUnits * 2f) / 6f, h = gh * (6f + lib.strokeWidthUnits * 2f) / 6f;
            var r = lib.Get(id).uv;
            float unitsU = (4f + lib.strokeWidthUnits * 2f) * (33f / 256f), unitsV = (6f + lib.strokeWidthUnits * 2f) * (33f / 256f);
            float u0 = r.x + r.width * (0.5f - unitsU * 0.5f), u1 = r.x + r.width * (0.5f + unitsU * 0.5f);
            float v0 = r.y + r.height * (0.5f - unitsV * 0.5f), v1 = r.y + r.height * (0.5f + unitsV * 0.5f);
            var nn = m.MultiplyVector(Vector3.back).normalized; int i = v.Count;
            Add(s, m.MultiplyPoint3x4(new Vector3(-w * .5f, -h * .5f, 0)), nn, new Vector2(u0, v0), order);
            Add(s, m.MultiplyPoint3x4(new Vector3(-w * .5f, h * .5f, 0)), nn, new Vector2(u0, v1), order);
            Add(s, m.MultiplyPoint3x4(new Vector3(w * .5f, h * .5f, 0)), nn, new Vector2(u1, v1), order);
            Add(s, m.MultiplyPoint3x4(new Vector3(w * .5f, -h * .5f, 0)), nn, new Vector2(u1, v0), order);
            subs[s].Add(i); subs[s].Add(i + 1); subs[s].Add(i + 2); subs[s].Add(i); subs[s].Add(i + 2); subs[s].Add(i + 3);
        }

        public void Append(int s, List<Vector3> pv, List<Vector3> pn, List<int> pt)
        {
            int b = v.Count;
            for (int i = 0; i < pv.Count; i++) Add(s, pv[i], pn[i], Vector2.zero, 0f);
            foreach (var x in pt) subs[s].Add(b + x);
        }

        public UnityEngine.Mesh ToMesh()
        {
            var m = new UnityEngine.Mesh();
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetUVs(1, uv1);
            m.subMeshCount = subs.Length;
            for (int i = 0; i < subs.Length; i++) m.SetTriangles(subs[i], i);
            m.RecalculateBounds();
            return m;
        }
    }
}
#endif
