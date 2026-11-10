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
/// A4 temple front rebuild, applied IN PLACE under the existing P6_TempleAwakening root (the full P6 Build is never rerun).
/// Dormant: one closed carved wall in the pillar plane (front face portal-local z -0.9) across the whole 20 m slot, an upper
/// wall in the tier-3 face line (z 1.31) above the lintel, ONE door (1.6 x 2.7 m) flush in that wall, and a decorated walkable
/// room behind it. Awakening (same P6 clock, portal timing untouched): the door leaf closes (19.4-21 s), the upper plates slide
/// into tier 3 (20.5-25.1) and uncover a crown (sun disc + rune frieze + keystone), the flank plates slide into the side walls
/// (21.4-24.6), the inner plates pull back and slide behind the pillars (23-26.7); every plate ends inside solid temple stone.
/// The old P6 Facade_and_Interior group is archived (disabled) and its parts moved to TempleAwakeningP6.archivedPartsA4;
/// "A4 Restore" puts everything back. All coordinates below are PORTAL-LOCAL (x right, y up from the threshold, -z = out).
/// </summary>
public static class TempleFrontA4
{
    public const string ArtDir = "Assets/_Game/Art/Hub/Temple/A4";
    public const string Reports = "Docs/Hub/Overnight/reports/A4";
    const string PortalMats = "Assets/_Game/Art/Hub/Portal/Materials/";
    const string GroupName = "A4_Front", ArchiveName = "_Archive_A4_Facade_and_Interior";
    public const float PortalScale = 1.10f;
    static readonly CultureInfo IC = CultureInfo.InvariantCulture;

    static Transform temple, root, p4;
    static RuneLibrary lib;
    static StringBuilder log;
    static int totalV;

    [MenuItem("Tools/Reliquary/Temple/A4 Build front (in place)")] static void MBuild() { Debug.Log(Build()); }
    [MenuItem("Tools/Reliquary/Temple/A4 Tests")] static void MTests() { Debug.Log(Tests()); }
    [MenuItem("Tools/Reliquary/Temple/A4 Renders (reports)")] static void MRender() { Debug.Log(Renders()); }
    [MenuItem("Tools/Reliquary/Temple/A4 Restore P6 facade (undo A4)")] static void MRestore() { Debug.Log(Restore()); }

    static string F(float x) { return x.ToString("0.##", IC); }
    static string V(Vector3 v) { return "(" + F(v.x) + "," + F(v.y) + "," + F(v.z) + ")"; }
    static Vector3 PL(float x, float y, float z) { return root.InverseTransformPoint(p4.TransformPoint(new Vector3(x, y, z))); }
    static Quaternion PQ { get { return Quaternion.Inverse(root.rotation) * p4.rotation; } }

    // course boundaries (y) shared by the inner and flank plates so the joints line up
    static readonly float[] Courses = { 0.24f, 2.94f, 6.4f, 9.9f, 13.5f, 16.9f };
    const float DoorHalf = 0.8f, DoorTop = 2.94f, PillarX = 4.55f, SlotX = 10.12f, WallF = -0.9f, WallB = 0.1f, Gap = 0.02f;
    const float UpperF = 1.31f, UpperB = 2.5f, UpperTop = 23.9f, LedgeY = 16.6f;

    // ------------------------------------------------------------------ build
    public static string Build()
    {
        log = new StringBuilder(); totalV = 0;
        var c = TempleAwakeningP6Build.Controller; if (!c) return "no P6_TempleAwakening controller in the scene";
        lib = AssetDatabase.LoadAssetAtPath<RuneLibrary>("Assets/_Game/Art/Hub/Runes/RuneLibrary.asset");
        temple = GameObject.Find("TEMPLE_Expedition").transform; p4 = temple.Find("P4_Portal"); root = c.transform;
        EnsureFolder(ArtDir + "/Meshes"); EnsureFolder(ArtDir + "/Materials");
        c.SetState(0f, 0f);

        // 1. archive the P6 facade + interior (disabled, parts moved aside) ------------------------------------------
        var parts = new List<Part>(c.parts);
        var old = root.Find("Facade_and_Interior");
        if (old)
        {
            var moved = new List<Part>(c.archivedPartsA4);
            for (int i = parts.Count - 1; i >= 0; i--)
                if (parts[i] != null && IsUnder(parts[i], old)) { moved.Insert(0, parts[i]); parts.RemoveAt(i); }
            foreach (var r in old.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = false;
            old.gameObject.SetActive(false); old.name = ArchiveName;
            c.archivedPartsA4 = moved.ToArray();
            log.AppendLine("archived P6 Facade_and_Interior: " + moved.Count + " parts -> archivedPartsA4, group disabled and renamed " + ArchiveName);
        }
        // rebuild in place: drop a previous A4 group and its parts
        var prev = root.Find(GroupName);
        if (prev) { for (int i = parts.Count - 1; i >= 0; i--) if (parts[i] != null && IsUnder(parts[i], prev)) parts.RemoveAt(i); Object.DestroyImmediate(prev.gameObject); }

        // 2. materials ---------------------------------------------------------------------------------------------
        var lime = Stone("Limestone"); var carved = Stone("Carved");
        var vine = AssetDatabase.LoadAssetAtPath<Material>(ArtDir + "/Materials/A4_Vine.mat");
        if (!vine) { vine = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(vine, ArtDir + "/Materials/A4_Vine.mat"); }
        vine.SetTexture("_BaseMap", null); vine.SetColor("_BaseColor", new Color(0.16f, 0.25f, 0.08f)); vine.SetFloat("_Smoothness", 0f); EditorUtility.SetDirty(vine);
        var wallRunes = RuneMat("A4_WallRunes", false, new Color(0.3f, 1.15f, 1.05f), new Color(0.07f, 0.09f, 0.09f), 3002);
        wallRunes.SetFloat("_Reveal", 1.2f); wallRunes.SetFloat("_Glow", 0f);          // dormant carved runes: dark, never lit
        var roomRunes = RuneMat("A4_RoomRunes", false, new Color(0.3f, 1.15f, 1.05f), new Color(0.09f, 0.1f, 0.1f), 3002);
        roomRunes.SetFloat("_Reveal", 1.2f); roomRunes.SetFloat("_Glow", 0.45f);       // room: softly lit by the brazier
        var crownRunes = RuneMat("A4_CrownRunes", false, new Color(0.45f, 1.6f, 1.5f), new Color(0.06f, 0.08f, 0.08f), 3002); // driven by Reveal
        var warm = RuneMat("A4_Warm", true, new Color(1.7f, 0.9f, 0.42f), new Color(1.7f, 0.9f, 0.42f), 3002);
        warm.SetFloat("_Reveal", 1.2f); warm.SetFloat("_Glow", 1f);

        var g = new GameObject(GroupName).transform; g.SetParent(root, false);
        g.localPosition = PL(0, 0, 0); g.localRotation = PQ;
        Quaternion q = PQ;
        var dust = new List<Vector4>(c.dustSources);

        // 3. inner plates (between the pillars, with the door in course 0) ----------------------------------------
        var ids = RuneSequence.Band(40, lib.Count, RuneSequence.SeedFrom("A4/Front"));
        int gi = 0, innerV = 0, flankV = 0;
        for (int k = 0; k < Courses.Length - 1; k++)
            for (int s = -1; s <= 1; s += 2)
            {
                float ya = Courses[k], yb = Courses[k + 1];
                float xa = k == 0 ? DoorHalf : 0f, xb = PillarX;
                float hx = (xb - xa) * 0.5f - Gap, hy = (yb - ya) * 0.5f - Gap, hz = (WallB - WallF) * 0.5f;
                var mb = new MB(3);
                mb.Box(0, -hx, -hy, -hz, hx, hy, hz);
                float inner = s > 0 ? -hx : hx;    // edge next to the door / centre line (local)
                float zf = -hz;                     // front face (local)
                if (k == 0)
                {
                    BoxS(mb, 1, s, inner * s, -hy - Gap, zf - 0.18f, inner * s + 0.42f, hy + Gap, zf + 0.02f);           // door jamb
                    mb.Box(1, -hx - Gap, -hy - Gap, zf - 0.12f, hx + Gap, -hy + 0.45f, zf + 0.02f);                   // base plinth band
                }
                else if (k == 1)
                {
                    BoxS(mb, 1, s, inner * s, -hy, zf - 0.2f, inner * s + 1.7f, -hy + 0.62f, zf + 0.02f);              // door lintel band
                    mb.Box(1, -1.5f, -0.7f, zf - 0.12f, 1.5f, 1.1f, zf + 0.02f);                                     // relief panel
                    mb.Glyph(2, lib, ids[gi++], Matrix4x4.Translate(new Vector3(-0.7f, 0.2f, zf - 0.125f)), 1.0f, 0f);
                    mb.Glyph(2, lib, ids[gi++], Matrix4x4.Translate(new Vector3(0.7f, 0.2f, zf - 0.125f)), 1.0f, 0f);
                }
                else if (k == 2)
                {
                    mb.Box(1, -1.6f, -1.2f, zf - 0.12f, 1.6f, 1.2f, zf + 0.02f);                                     // relief panel
                    for (int i = 0; i < 3; i++) mb.Glyph(2, lib, ids[gi++], Matrix4x4.Translate(new Vector3(-0.95f + i * 0.95f, 0f, zf - 0.125f)), 1.0f, 0f);
                }
                else if (k == 3)
                    mb.Box(1, -hx - Gap, hy - 0.4f, zf - 0.15f, hx + Gap, hy + Gap, zf + 0.02f);                      // string course under the lintel
                var mesh = Save(mb.ToMesh(), "A4_Inner_" + k + (s < 0 ? "L" : "R")); innerV += mesh.vertexCount;
                var go = Go("A4_Inner_" + k + (s < 0 ? "_L" : "_R"), g, mesh, new[] { lime, carved, wallRunes });
                Vector3 cen = PL(s * (xa + xb) * 0.5f, (ya + yb) * 0.5f, (WallF + WallB) * 0.5f);
                go.transform.localPosition = PL2G(cen); go.transform.localRotation = Quaternion.identity;
                var bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(hx * 2f, hy * 2f, hz * 2f);
                float slide = SlotX + 0.05f - xa;   // ends fully inside the side wall
                float a = 23.0f + k * 0.12f + (s > 0 ? 0.06f : 0f), b = 3.5f;
                parts.Add(new Part
                {
                    name = go.name, kind = Kind.Slab, tr = go.transform, renderers = new Renderer[] { go.GetComponent<Renderer>() }, colliders = new Collider[] { bc },
                    p0 = cen, p1 = cen + q * new Vector3(s * slide, 0f, 0f), p2 = q * new Vector3(0f, 0f, 1.0f), r0 = q, r1 = q, a = a, b = b, c = a + b + 0.2f
                });
            }
        { var d = PL(0f, 1f, -2f); var source = new Vector4(d.x, d.y, d.z, 23.0f); if (!dust.Contains(source)) dust.Add(source); }

        // 4. flank plates (pillar -> side wall; the lower courses sit behind the shoulders) -------------------------
        for (int k = 0; k < Courses.Length - 1; k++)
            for (int s = -1; s <= 1; s += 2)
            {
                float ya = k == 0 ? 0.07f : Courses[k], yb = Courses[k + 1];
                float xa = PillarX, xb = SlotX;
                float hx = (xb - xa) * 0.5f - Gap, hy = (yb - ya) * 0.5f - Gap, hz = (WallB - WallF) * 0.5f, zf = -hz;
                float cx = (xa + xb) * 0.5f, cy = (ya + yb) * 0.5f;
                var mb = new MB(3);
                mb.Box(0, -hx, -hy, -hz, hx, hy, hz);
                if (k == 2)
                {   // visible pocket between the pillar and Shoulder3: one carved tablet
                    BoxS(mb, 1, s, 7.45f - cx, 7.35f - cy, zf - 0.12f, 9.0f - cx, 9.65f - cy, zf + 0.02f);
                    mb.Glyph(2, lib, ids[gi++], Matrix4x4.Translate(new Vector3(s * (8.22f - cx), 8.5f - cy, zf - 0.125f)), 1.1f, 0f);
                }
                else if (k == 3)
                {
                    BoxS(mb, 1, s, 7.6f - cx, 10.3f - cy, zf - 0.12f, 9.7f - cx, 13.1f - cy, zf + 0.02f);
                    mb.Glyph(2, lib, ids[gi++], Matrix4x4.Translate(new Vector3(s * (8.65f - cx), 12.3f - cy, zf - 0.125f)), 1.1f, 0f);
                    mb.Glyph(2, lib, ids[gi++], Matrix4x4.Translate(new Vector3(s * (8.65f - cx), 11.0f - cy, zf - 0.125f)), 1.1f, 0f);
                    mb.Box(1, -hx - Gap, hy - 0.4f, zf - 0.15f, hx + Gap, hy + Gap, zf + 0.02f);                      // string course (continues the inner one)
                }
                else if (k == 4)
                    mb.Box(1, -hx - Gap, hy - 0.4f, zf - 0.15f, hx + Gap, hy + Gap, zf + 0.02f);                      // top string course
                var mesh = Save(mb.ToMesh(), "A4_Flank_" + k + (s < 0 ? "L" : "R")); flankV += mesh.vertexCount;
                var go = Go("A4_Flank_" + k + (s < 0 ? "_L" : "_R"), g, mesh, new[] { lime, carved, wallRunes });
                Vector3 cen = PL(s * cx, cy, (WallF + WallB) * 0.5f);
                go.transform.localPosition = PL2G(cen); go.transform.localRotation = Quaternion.identity;
                var bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(hx * 2f, hy * 2f, hz * 2f);
                float slide = SlotX + 0.05f - xa;
                float a = 21.4f + k * 0.18f + (s > 0 ? 0.09f : 0f), b = 3.0f;
                parts.Add(new Part
                {
                    name = go.name, kind = Kind.Slab, tr = go.transform, renderers = new Renderer[] { go.GetComponent<Renderer>() }, colliders = new Collider[] { bc },
                    p0 = cen, p1 = cen + q * new Vector3(s * slide, 0f, 0f), p2 = Vector3.zero, r0 = q, r1 = q, a = a, b = b, c = a + b + 0.2f
                });
            }
        log.AppendLine("inner plates 10 (" + innerV + " v), flank plates 10 (" + flankV + " v); door " + F(DoorHalf * 2f) + " x " + F(DoorTop - 0.24f) + " m, wall front z " + F(WallF));
        totalV += innerV + flankV;

        // 5. upper plates (tier-3 face line above the lintel) + static pit cap ---------------------------------------
        int upperV = 0;
        for (int s = -1; s <= 1; s += 2)
        {
            var mb = new MB(2);
            BoxS(mb, 0, s, 0f, LedgeY, UpperF, SlotX, UpperTop, UpperB);                 // plate
            BoxS(mb, 0, s, 0f, LedgeY, WallB - 0.05f, SlotX, 16.9f, UpperF);            // ledge over the pillar wall (buried in tier 2 after the slide)
            BoxS(mb, 1, s, 0f, 16.9f, UpperF - 0.2f, SlotX + Gap, 17.45f, UpperF + 0.02f);   // cornice band
            BoxS(mb, 1, s, 0f, UpperTop - 0.5f, UpperF - 0.15f, SlotX + Gap, UpperTop + Gap, UpperF + 0.02f); // top band
            var mesh = Save(mb.ToMesh(), "A4_Upper_" + (s < 0 ? "L" : "R")); upperV += mesh.vertexCount;
            var go = Go("A4_Upper" + (s < 0 ? "_L" : "_R"), g, mesh, new[] { lime, carved });
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            Vector3 p0 = PL(0, 0, 0);
            float a = 20.5f + (s > 0 ? 0.15f : 0f), b = 4.6f;
            parts.Add(new Part
            {
                name = go.name, kind = Kind.Slab, tr = go.transform, renderers = new Renderer[] { go.GetComponent<Renderer>() },
                p0 = p0, p1 = p0 + q * new Vector3(s * (SlotX + 0.2f), 0f, 0f), p2 = Vector3.zero, r0 = q, r1 = q, a = a, b = b, c = a + b + 0.2f
            });
        }
        {
            var mb = new MB(1);
            mb.Box(0, -SlotX, LedgeY - 0.3f, 1.6f, SlotX, LedgeY, 5.3f);                 // static cap over the pit behind the wall (under the crown)
            var mesh = Save(mb.ToMesh(), "A4_PitCap"); upperV += mesh.vertexCount;
            var go = Go("A4_PitCap", g, mesh, new[] { lime });
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
        }
        log.AppendLine("upper plates 2 + pit cap (" + upperV + " v), slide 20.5-25.1 s into tier 3"); totalV += upperV;

        // 6. crown in the notch (revealed by the upper plates, runes light 26-30 s) -----------------------------------
        {
            var mb = new MB(3);
            mb.Box(0, -9.7f, 17.4f, 3.7f, 9.7f, 23.6f, 5.3f);                            // back wall of the notch
            mb.Box(0, -9.7f, LedgeY, 2.6f, 9.7f, 17.4f, 5.3f);                           // plinth band
            mb.DiscZ(1, new Vector3(0f, 20.4f, 3.1f), 3.3f, 16, 0.6f);                   // outer disc
            mb.DiscZ(1, new Vector3(0f, 20.4f, 2.65f), 2.5f, 16, 0.45f);                 // inner disc
            mb.DiscZ(2, new Vector3(0f, 20.4f, 2.6f), 1.0f, 12, 0.05f);                  // glowing core (rune mat, Reveal)
            mb.Box(0, -1.3f, 22.3f, 2.8f, 1.3f, 23.6f, 3.7f);                            // keystone
            mb.Box(1, -1.0f, 23.0f, 2.65f, 1.0f, 23.6f, 2.8f);
            foreach (int s in new[] { -1, 1 })
            {
                BoxS(mb, 1, s, 3.9f, 19.0f, 3.3f, 9.3f, 21.8f, 3.7f);                     // frieze panel
                for (int i = 0; i < 4; i++)
                    mb.Glyph(2, lib, ids[gi++], Matrix4x4.Translate(new Vector3(s * (4.55f + i * 1.35f), 20.4f, 3.29f)), 1.6f, 0.15f + i * 0.2f);
                BoxS(mb, 1, s, 3.9f, 17.4f, 3.3f, 4.5f, 23.6f, 3.9f);                     // pilaster strips either side of the disc
                BoxS(mb, 1, s, 9.0f, 17.4f, 3.3f, 9.7f, 23.6f, 3.9f);
            }
            var mesh = Save(mb.ToMesh(), "A4_Crown"); totalV += mesh.vertexCount;
            var go = Go("A4_Crown", g, mesh, new[] { lime, carved, crownRunes });
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            var r = go.GetComponent<Renderer>();
            Vector3 p0 = PL(0, 0, 0);
            parts.Add(new Part
            {
                name = go.name, kind = Kind.Rise, tr = go.transform, renderers = new Renderer[] { r }, p0 = p0, p1 = p0, r0 = q, r1 = q,
                a = 20.4f, b = 0.1f, glow = r, prop = GlowProp.Reveal, glowMax = 1f, ga = 26f, gb = 4f
            });
            log.AppendLine("crown " + VT(mesh) + " (sun disc r 3.3, 8 frieze runes, keystone); visible from 20.4 s, runes 26-30 s");
        }

        // 7. door leaf (rises out of the threshold to close the door, sinks when the inner plates part) -----------------
        {
            var mb = new MB(2);
            float dh = DoorTop - 0.24f - Gap;
            mb.Box(0, -DoorHalf + Gap, 0f, -0.3f, DoorHalf - Gap, dh, 0.3f);
            mb.Box(1, -0.5f, 0.4f, -0.38f, 0.5f, dh - 0.4f, -0.3f);
            mb.Box(1, -0.5f, 0.4f, 0.3f, 0.5f, dh - 0.4f, 0.38f);
            var mesh = Save(mb.ToMesh(), "A4_DoorLeaf"); totalV += mesh.vertexCount;
            var go = Go("A4_DoorLeaf", g, mesh, new[] { lime, carved });
            Vector3 rest = PL(0f, 0.24f, -0.42f), hid = rest - q * new Vector3(0f, dh + 0.12f, 0f);
            go.transform.localPosition = PL2G(hid); go.transform.localRotation = Quaternion.identity;
            parts.Add(new Part
            {
                name = go.name, kind = Kind.Rise, tr = go.transform, renderers = new Renderer[] { go.GetComponent<Renderer>() },
                p0 = hid, p1 = rest, p2 = hid - rest, r0 = q, r1 = q, a = 19.4f, b = 1.6f, c = 23.0f, d = 1.2f
            });
            log.AppendLine("door leaf " + VT(mesh) + ": rises 19.4-21 s, sinks 23-24.2 s");
        }

        // 8. interior room ----------------------------------------------------------------------------------------------
        {
            const float ix = 3.6f, wt = 0.4f, fy = 0.24f, z0 = 0.1f, z1 = 4.9f, ceil = 4.2f;
            var rb = new MB(5);
            rb.Box(1, -ix - wt, 0f, z0, ix + wt, fy, z1 + wt);                           // floor
            rb.Box(0, -ix - wt, fy, z0, -ix, ceil, z1 + wt);                             // left wall
            rb.Box(0, ix, fy, z0, ix + wt, ceil, z1 + wt);                               // right wall
            rb.Box(0, -ix, fy, z1, ix, ceil, z1 + wt);                                   // back wall
            rb.Box(0, -ix - wt, ceil, z0, ix + wt, ceil + 0.4f, z1 + wt);                // ceiling
            rb.Box(1, -ix, ceil - 0.35f, z0, ix, ceil, z0 + 0.4f);                       // beam over the door
            rb.Box(1, -ix, ceil - 0.35f, 2.3f, ix, ceil, 2.7f);                          // middle beam
            foreach (float px in new[] { -2.6f, 2.6f }) rb.Box(1, px - 0.3f, fy, z1 - 0.2f, px + 0.3f, ceil - 0.35f, z1); // back pilasters
            foreach (float pz in new[] { 1.3f, 3.6f })                                   // side pilasters
            { rb.Box(1, -ix, fy, pz - 0.25f, -ix + 0.2f, ceil - 0.35f, pz + 0.25f); rb.Box(1, ix - 0.2f, fy, pz - 0.25f, ix, ceil - 0.35f, pz + 0.25f); }
            rb.Box(1, -2.9f, 3.3f, z1 - 0.22f, 2.9f, 3.65f, z1);                         // back frieze band
            rb.Box(1, -1.8f, fy, 2.0f, 1.8f, fy + 0.04f, 4.4f);                          // floor inlay
            // dais + brazier
            rb.Box(1, -1.3f, fy, 3.6f, 1.3f, fy + 0.22f, z1);                            // dais step
            rb.Box(1, -0.5f, fy + 0.22f, 3.95f, 0.5f, fy + 1.0f, 4.75f);                 // pedestal
            rb.Prism(1, new Vector3(0f, fy + 1.0f, 4.35f), 0.6f, 0.3f, 8);               // bowl
            rb.Disc(3, new Vector3(0f, fy + 1.29f, 4.35f), 0.46f, 8);                    // warm ember (static, no flicker)
            // carved rune reliefs: framed wall panels (left, right) and a frieze over the dais
            var rid = RuneSequence.Band(16, lib.Count, RuneSequence.SeedFrom("A4/Room"));
            int ri = 0;
            foreach (int sx in new[] { -1, 1 })
            {
                float xw = sx > 0 ? ix : -ix, xo = sx > 0 ? -0.1f : 0.1f;
                BoxS(rb, 1, sx, ix - 0.1f, 1.3f, 1.75f, ix, 3.1f, 3.15f);                // raised panel on the side wall
                for (int i = 0; i < 3; i++)
                    rb.Glyph(2, lib, rid[ri++], Matrix4x4.TRS(new Vector3(xw + xo * 1.05f, 2.2f, 2.0f + i * 0.45f + 0.0f), Quaternion.Euler(0, sx > 0 ? 90f : -90f, 0), Vector3.one), 0.55f, 0f);
            }
            for (int i = 0; i < 6; i++) rb.Glyph(2, lib, rid[ri++], Matrix4x4.Translate(new Vector3(-1.75f + i * 0.7f, 2.95f, z1 - 0.01f)), 0.55f, 0f);
            rb.Glyph(2, lib, rid[ri++], Matrix4x4.Translate(new Vector3(0f, 2.2f, z1 - 0.01f)), 0.9f, 0f);
            // vines: chunky strands hanging from the ceiling corners and creeping along the beams
            foreach (int sx in new[] { -1, 1 })
            {
                BoxS(rb, 4, sx, ix - 0.3f, ceil - 1.6f, z0 + 0.2f, ix - 0.05f, ceil, z0 + 0.5f);
                BoxS(rb, 4, sx, ix - 0.28f, ceil - 1.0f, z0 + 0.5f, ix - 0.03f, ceil - 0.75f, z0 + 1.4f);
                BoxS(rb, 4, sx, ix - 0.3f, ceil - 2.2f, z1 - 0.6f, ix - 0.05f, ceil, z1 - 0.3f);
                BoxS(rb, 4, sx, 1.2f, ceil - 0.6f, 2.3f, 2.4f, ceil - 0.35f, 2.65f);
                BoxS(rb, 4, sx, ix - 0.5f, ceil - 0.3f, 1.0f, ix, ceil, 1.3f);
                BoxS(rb, 4, sx, 1.6f, ceil - 1.3f, 2.35f, 1.85f, ceil - 0.6f, 2.6f);
            }
            var roomMesh = Save(rb.ToMesh(), "A4_Interior"); totalV += roomMesh.vertexCount;
            var room = Go("A4_Interior", g, roomMesh, new[] { lime, carved, roomRunes, warm, vine });
            room.transform.localPosition = Vector3.zero; room.transform.localRotation = Quaternion.identity;
            var cols = new List<Collider>();
            System.Action<Vector3, Vector3> Bc = (mn, mx) => { var b = room.AddComponent<BoxCollider>(); b.center = (mn + mx) * 0.5f; b.size = mx - mn; cols.Add(b); };
            Bc(new Vector3(-ix - wt, 0f, z0), new Vector3(ix + wt, fy, z1 + wt));
            Bc(new Vector3(-ix - wt, fy, z0), new Vector3(-ix, ceil, z1 + wt));
            Bc(new Vector3(ix, fy, z0), new Vector3(ix + wt, ceil, z1 + wt));
            Bc(new Vector3(-ix, fy, z1), new Vector3(ix, ceil, z1 + wt));
            Bc(new Vector3(-ix - wt, ceil, z0), new Vector3(ix + wt, ceil + 0.4f, z1 + wt));
            Bc(new Vector3(-1.3f, fy, 3.6f), new Vector3(1.3f, fy + 0.22f, z1));
            Bc(new Vector3(-0.5f, fy + 0.22f, 3.95f), new Vector3(0.5f, fy + 1.3f, 4.75f));
            var lampGo = new GameObject("A4_InteriorLamp"); lampGo.transform.SetParent(room.transform, false);
            lampGo.transform.localPosition = new Vector3(0f, 2.4f, 3.3f);
            var lamp = lampGo.AddComponent<Light>(); lamp.type = LightType.Point; lamp.range = 8f; lamp.intensity = 2.4f; lamp.shadows = LightShadows.None;
            var warmCol = new Color(1f, 0.74f, 0.48f); lamp.color = warmCol;
            parts.Add(new Part
            {
                name = room.name, kind = Kind.Visible, renderers = new Renderer[] { room.GetComponent<Renderer>() }, colliders = cols.ToArray(), a = 21f,
                light = lamp, lightMax = 2.4f, lightFrom = warmCol, lightTo = warmCol
            });
            log.AppendLine("interior " + VT(roomMesh) + ": " + cols.Count + " box colliders, 16 carved runes, 12 vine pieces, brazier, warm light; hidden from 21 s");
        }

        // 9. portal a bit bigger -------------------------------------------------------------------------------------------
        var vis = p4.Find("Visuals");
        if (vis) { vis.localScale = Vector3.one * PortalScale; EditorUtility.SetDirty(vis); log.AppendLine("P4_Portal/Visuals scale " + F(PortalScale)); }

        foreach (var r in g.GetComponentsInChildren<Renderer>(true))
        { r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; }

        c.parts = parts.ToArray(); c.dustSources = dust.ToArray(); c.doorWallOnAt = 21f;
        c.SetState(0f, 0f);
        EditorUtility.SetDirty(c);
        EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
        AssetDatabase.SaveAssets();
        log.AppendLine("A4 total " + totalV + " v; controller parts " + c.parts.Length + " (archived " + c.archivedPartsA4.Length + ")");
        return log.ToString();
    }

    /// <summary>Undo A4: re-enable the P6 facade/interior, give its parts back, disable the A4 group, portal scale 1.</summary>
    public static string Restore()
    {
        var c = TempleAwakeningP6Build.Controller; if (!c) return "no controller";
        root = c.transform; temple = GameObject.Find("TEMPLE_Expedition").transform; p4 = temple.Find("P4_Portal");
        c.SetState(0f, 0f);
        var parts = new List<Part>(c.parts);
        var g = root.Find(GroupName);
        if (g) { for (int i = parts.Count - 1; i >= 0; i--) if (parts[i] != null && IsUnder(parts[i], g)) parts.RemoveAt(i); g.gameObject.SetActive(false); g.name = "_Archive_" + GroupName; }
        var old = root.Find(ArchiveName);
        if (old) { old.gameObject.SetActive(true); old.name = "Facade_and_Interior"; parts.InsertRange(0, c.archivedPartsA4); c.archivedPartsA4 = new Part[0]; }
        var vis = p4.Find("Visuals"); if (vis) vis.localScale = Vector3.one;
        c.parts = parts.ToArray(); c.doorWallOnAt = 25f; c.SetState(0f, 0f);
        EditorUtility.SetDirty(c); EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
        return "A4 restored: P6 facade back (" + parts.Count + " parts), A4 group disabled, portal scale 1";
    }

    static bool IsUnder(Part p, Transform g)
    {
        if (p.tr && p.tr.IsChildOf(g)) return true;
        foreach (var r in p.renderers) if (r && r.transform.IsChildOf(g)) return true;
        if (p.glow && p.glow.transform.IsChildOf(g)) return true;
        return false;
    }
    /// <summary>Root-local point -> local position under the A4 group (which sits at the portal pose).</summary>
    static Vector3 PL2G(Vector3 rootLocal) { var g = root.Find(GroupName); return g.InverseTransformPoint(root.TransformPoint(rootLocal)); }

    // ------------------------------------------------------------------ tests
    public static string Tests()
    {
        var sb = new StringBuilder();
        var c = TempleAwakeningP6Build.Controller; if (!c) return "no controller";
        temple = GameObject.Find("TEMPLE_Expedition").transform; p4 = temple.Find("P4_Portal"); root = c.transform;
        sb.Append(TempleAwakeningP6Build.ReverseTest());
        sb.Append(TempleAwakeningP6Build.WalkTests());
        float prevT = c.T, prevIdle = c.IdleSeconds;
        var g = root.Find(GroupName);
        try
        {
            c.SetState(0f, 0f); Physics.SyncTransforms();
            var a = Walk(new[] { new Vector3(0f, 0.3f, -13f), new Vector3(0f, 0.3f, -3f), new Vector3(0f, 0.3f, -0.4f), new Vector3(0f, 0.3f, 3.6f) });
            sb.AppendLine("A4 dormant: forecourt -> door -> room: end " + V(a) + (a.z > 3.3f ? "  PASS" : "  FAIL"));
            var a2 = Walk(new[] { new Vector3(0f, 0.3f, 3.6f), new Vector3(-3.0f, 0.3f, 4.2f), new Vector3(-3.0f, 0.3f, 0.8f), new Vector3(3.0f, 0.3f, 0.8f), new Vector3(3.0f, 0.3f, 3.2f), new Vector3(0f, 0.3f, 1.0f), new Vector3(0f, 0.3f, -0.4f), new Vector3(0f, 0.3f, -7f) });
            sb.AppendLine("A4 dormant: round the room and out: end " + V(a2) + (a2.z < -6.7f ? "  PASS" : "  FAIL"));
            var a3 = Walk(new[] { new Vector3(0f, 0.3f, 3.0f), new Vector3(0f, 0.3f, 9f) });
            sb.AppendLine("A4 dormant: back wall holds: end " + V(a3) + (a3.z < 4.6f ? "  PASS" : "  FAIL"));
            var a4 = Walk(new[] { new Vector3(-2.6f, 0.3f, -4f), new Vector3(-2.6f, 0.3f, 3f) });
            sb.AppendLine("A4 dormant: wall beside the door holds: end " + V(a4) + (a4.z < -1.0f ? "  PASS" : "  FAIL"));
            var a5 = Walk(new[] { new Vector3(8.7f, 0.3f, -6f), new Vector3(8.7f, 0.3f, 3f) });
            sb.AppendLine("A4 dormant: flank wall holds: end " + V(a5) + (a5.z < -1.0f ? "  PASS" : "  FAIL"));
            var crown = g.Find("A4_Crown").GetComponent<Renderer>(); var room = g.Find("A4_Interior");
            sb.AppendLine("A4 dormant: crown hidden " + crown.forceRenderingOff + ", room drawn " + !room.GetComponent<Renderer>().forceRenderingOff + (crown.forceRenderingOff && !room.GetComponent<Renderer>().forceRenderingOff ? "  PASS" : "  FAIL"));
            c.SetState(22f / c.duration, 0f); Physics.SyncTransforms();
            sb.AppendLine("A4 closing: hidden interior blocks entry " + (c.doorWall && c.doorWall.enabled ? "PASS" : "FAIL"));
            c.SetState(1f, 0f); Physics.SyncTransforms();
            var b = Walk(new[] { new Vector3(0f, 0.3f, -13f), new Vector3(0f, 0.3f, -3f), new Vector3(0f, 0.3f, 3.6f) });
            sb.AppendLine("A4 awake: forecourt -> portal face: end " + V(b) + (b.z < 0.2f && b.z > -1.5f ? "  PASS (reaches the portal face, cannot enter)" : "  FAIL"));
            var b2 = Walk(new[] { new Vector3(2.5f, 0.3f, -6f), new Vector3(2.5f, 0.3f, 3.6f) });
            sb.AppendLine("A4 awake: off-centre -> portal face: end " + V(b2) + (b2.z < 0.2f && b2.z > -1.5f ? "  PASS" : "  FAIL"));
            bool roomOff = room.GetComponent<Renderer>().forceRenderingOff; bool colsOff = true; foreach (var col in room.GetComponents<Collider>()) if (col.enabled) colsOff = false;
            int plateVisible = 0; foreach (Transform ch in g) if (ch.name.StartsWith("A4_Inner") || ch.name.StartsWith("A4_Flank") || ch.name.StartsWith("A4_Upper") || ch.name.StartsWith("A4_DoorLeaf")) if (!ch.GetComponent<Renderer>().forceRenderingOff) plateVisible++;
            sb.AppendLine("A4 awake: room hidden " + roomOff + ", room colliders off " + colsOff + ", plates still drawn " + plateVisible + ", crown drawn " + !crown.forceRenderingOff + (roomOff && colsOff && plateVisible == 0 && !crown.forceRenderingOff ? "  PASS" : "  FAIL"));
            var vis = p4.Find("Visuals"); sb.AppendLine("A4 portal scale " + F(vis.localScale.x));
        }
        finally { c.SetState(prevT, prevIdle); Physics.SyncTransforms(); }
        return sb.ToString();
    }

    static Vector3 Walk(Vector3[] wp)
    {
        var go = new GameObject("A4Walker") { hideFlags = HideFlags.HideAndDontSave };
        var cc = go.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.9f, 0); cc.stepOffset = 0.45f; cc.slopeLimit = 55f; cc.skinWidth = 0.05f;
        try
        {
            Vector3 start = p4.TransformPoint(wp[0]);
            RaycastHit h; if (Physics.Raycast(start + Vector3.up * 3f, Vector3.down, out h, 20f, ~0, QueryTriggerInteraction.Ignore)) start.y = h.point.y + 0.05f;
            cc.enabled = false; go.transform.position = start; cc.enabled = true;
            float vy = 0f;
            for (int w = 1; w < wp.Length; w++)
            {
                Vector3 target = p4.TransformPoint(wp[w]);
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

    // ------------------------------------------------------------------ renders
    public static string Renders()
    {
        var c = TempleAwakeningP6Build.Controller; if (!c) return "no controller";
        temple = GameObject.Find("TEMPLE_Expedition").transform; p4 = temple.Find("P4_Portal"); root = c.transform;
        Directory.CreateDirectory(Reports);
        var sb = new StringBuilder();
        System.Func<string, float, Vector3, Vector3, float, string> S = (n, t, cam, look, fov) => AwakeningRender.Shot("A4/" + n, t, PL(cam.x, cam.y, cam.z), PL(look.x, look.y, look.z), fov);
        var eye = new Vector3(0f, 1.7f, -17f); var eyeLook = new Vector3(0f, 8f, 0f);
        var q34 = new Vector3(-17f, 5f, -15f); var q34Look = new Vector3(0f, 9f, 0f);
        var high = new Vector3(-21f, 15f, -20f); var highLook = new Vector3(0f, 12f, 0f);
        sb.AppendLine(S("dormant_front", 0f, eye, eyeLook, 58f));
        sb.AppendLine(S("dormant_34", 0f, q34, q34Look, 55f));
        sb.AppendLine(S("dormant_34_high", 0f, high, highLook, 50f));
        sb.AppendLine(S("dormant_door_close", 0f, new Vector3(1.5f, 1.6f, -6f), new Vector3(0f, 1.8f, 0f), 50f));
        sb.AppendLine(S("inside_1_from_door", 0f, new Vector3(0f, 1.85f, -0.2f), new Vector3(0f, 1.6f, 4.6f), 72f));
        sb.AppendLine(S("inside_2_corner", 0f, new Vector3(-2.7f, 1.85f, 0.9f), new Vector3(2.8f, 1.5f, 4.5f), 78f));
        sb.AppendLine(S("inside_3_back_to_door", 0f, new Vector3(2.4f, 1.85f, 4.3f), new Vector3(-1.2f, 1.5f, -0.6f), 78f));
        foreach (float t in new[] { 19.8f, 21.0f, 22.4f, 23.6f, 24.8f, 26.2f })
        {
            string n = "mid_t" + Mathf.RoundToInt(t * 10f).ToString("000");
            sb.AppendLine(S(n + "_front", t, eye, eyeLook, 58f));
            sb.AppendLine(S(n + "_34", t, q34, q34Look, 55f));
        }
        sb.AppendLine(S("awake_front", 40f, eye, eyeLook, 58f));
        sb.AppendLine(S("awake_34", 40f, q34, q34Look, 55f));
        sb.AppendLine(S("awake_34_high", 40f, high, highLook, 50f));
        return sb.ToString();
    }

    // ------------------------------------------------------------------ assets
    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
    static Material Stone(string which) { return AssetDatabase.LoadAssetAtPath<Material>(PortalMats + "P4_Stone_" + which + ".mat"); }
    static Material RuneMat(string name, bool solid, Color glow, Color dormant, int queue)
    {
        string p = ArtDir + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        var sh = Shader.Find("Reliquary/Portal/Rune");
        if (m == null) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, p); } else m.shader = sh;
        m.SetFloat("_Solid", solid ? 1f : 0f); if (!solid) m.SetTexture("_BaseMap", lib.atlas);
        m.SetColor("_Color", glow); m.SetColor("_DormantColor", dormant); m.SetFloat("_AlphaByReveal", 0f);
        m.SetFloat("_RevealSoft", 0.12f); m.SetFloat("_SideShade", solid ? 0.55f : 0.35f); m.SetFloat("_Alpha", 1f);
        m.SetFloat("_Reveal", -0.15f); m.SetFloat("_Glow", 1f);
        m.renderQueue = queue; EditorUtility.SetDirty(m);
        return m;
    }
    static UnityEngine.Mesh Save(UnityEngine.Mesh m, string name)
    {
        string p = ArtDir + "/Meshes/" + name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(p);
        m.name = name;
        if (existing == null) { AssetDatabase.CreateAsset(m, p); return m; }
        existing.Clear();
        existing.SetVertices(m.vertices); existing.SetNormals(m.normals);
        var u0 = new List<Vector2>(); m.GetUVs(0, u0); existing.SetUVs(0, u0);
        var u1 = new List<Vector2>(); m.GetUVs(1, u1); existing.SetUVs(1, u1);
        existing.subMeshCount = m.subMeshCount;
        for (int i = 0; i < m.subMeshCount; i++) existing.SetTriangles(m.GetTriangles(i), i);
        existing.RecalculateBounds(); existing.name = name; EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(m);
        return existing;
    }
    static GameObject Go(string name, Transform parent, UnityEngine.Mesh mesh, Material[] mats)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        return go;
    }
    static string VT(UnityEngine.Mesh m) { return m.vertexCount + " v / " + (m.triangles.Length / 3) + " t"; }
    /// <summary>Box with the x range mirrored for the left side (s &lt; 0).</summary>
    static void BoxS(MB mb, int sub, int s, float x0, float y0, float z0, float x1, float y1, float z1)
    {
        if (s < 0) mb.Box(sub, -x1, y0, z0, -x0, y1, z1); else mb.Box(sub, x0, y0, z0, x1, y1, z1);
    }

    // ------------------------------------------------------------------ mesh builder (same conventions as the P6 one)
    class MB
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>(), uv1 = new List<Vector2>();
        readonly List<int>[] subs;
        public MB(int subCount) { subs = new List<int>[subCount]; for (int i = 0; i < subCount; i++) subs[i] = new List<int>(); }
        void Add(int s, Vector3 p, Vector3 nn, Vector2 u, float order) { v.Add(p); n.Add(nn); uv.Add(u); uv1.Add(new Vector2(order, 0f)); }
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
        public void Box(int s, float x0, float y0, float z0, float x1, float y1, float z1)
        {
            var mn = new Vector3(x0, y0, z0); var mx = new Vector3(x1, y1, z1);
            Quad(s, new Vector3(mn.x, mn.y, mn.z), new Vector3(mn.x, mx.y, mn.z), new Vector3(mx.x, mx.y, mn.z), new Vector3(mx.x, mn.y, mn.z), 0f);
            Quad(s, new Vector3(mx.x, mn.y, mx.z), new Vector3(mx.x, mx.y, mx.z), new Vector3(mn.x, mx.y, mx.z), new Vector3(mn.x, mn.y, mx.z), 0f);
            Quad(s, new Vector3(mn.x, mn.y, mx.z), new Vector3(mn.x, mx.y, mx.z), new Vector3(mn.x, mx.y, mn.z), new Vector3(mn.x, mn.y, mn.z), 0f);
            Quad(s, new Vector3(mx.x, mn.y, mn.z), new Vector3(mx.x, mx.y, mn.z), new Vector3(mx.x, mx.y, mx.z), new Vector3(mx.x, mn.y, mx.z), 0f);
            Quad(s, new Vector3(mn.x, mx.y, mn.z), new Vector3(mn.x, mx.y, mx.z), new Vector3(mx.x, mx.y, mx.z), new Vector3(mx.x, mx.y, mn.z), 0f);
            Quad(s, new Vector3(mn.x, mn.y, mx.z), new Vector3(mn.x, mn.y, mn.z), new Vector3(mx.x, mn.y, mn.z), new Vector3(mx.x, mn.y, mx.z), 0f);
        }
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
        /// <summary>k-gon disc whose front face is at c (facing -z) with a rim going back by depth.</summary>
        public void DiscZ(int s, Vector3 c, float r, int k, float depth)
        {
            for (int i = 0; i < k; i++)
            {
                float a0 = Mathf.PI * 2f * i / k, a1 = Mathf.PI * 2f * (i + 1) / k;
                Vector3 p0 = c + new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f) * r, p1 = c + new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f) * r;
                Tri(s, c, p0, p1, Vector3.back);
                var outw = (p0 + p1) * 0.5f - c; outw.z = 0f;
                Tri(s, p0, p0 + Vector3.forward * depth, p1 + Vector3.forward * depth, outw);
                Tri(s, p0, p1 + Vector3.forward * depth, p1, outw);
            }
        }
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
