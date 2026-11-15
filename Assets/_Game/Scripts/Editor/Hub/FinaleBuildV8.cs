#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// V8-06 (2026-11-15): wider emerald, faster pillars with speed trails, formation motes. Surgical: does NOT rerun
/// IslandRestorationBuildV7. V7 assets are left untouched; new ones live in Art/Hub/Temple/V8.
/// Revert06: MasterDiamond mesh -> V7/MasterDiamond.asset, spinPeak 50, glow .2/24/30, extra = null, delete
/// V8_PillarTrails, V8_FormationMotes and the IslandRestorationV8 component.
/// </summary>
public static class FinaleBuildV8
{
    const string Folder = "Assets/_Game/Art/Hub/Temple/V8", Reports = "Docs/Hub/Overnight/reports/V8/finale/";
    static readonly CultureInfo CI = CultureInfo.InvariantCulture;
    public const float GemWidth = 1.8f, SpinPeak = 150f;

    static IslandRestorationV7 Effect => TempleAwakeningP6Build.Controller.finale.restoration;
    static GameObject Child(Transform parent, string name)
    { var old = parent.Find(name); if (old) return old.gameObject; var g = new GameObject(name); g.transform.SetParent(parent, false); return g; }
    static UnityEngine.Mesh Save(UnityEngine.Mesh mesh, string name)
    {
        string path = Folder + "/" + name + ".asset"; var old = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        if (!old) { mesh.name = name; AssetDatabase.CreateAsset(mesh, path); return mesh; }
        var v = new List<Vector3>(); var n = new List<Vector3>(); var u0 = new List<Vector2>(); var u1 = new List<Vector2>(); var col = new List<Color>();
        mesh.GetVertices(v); mesh.GetNormals(n); mesh.GetUVs(0, u0); mesh.GetUVs(1, u1); mesh.GetColors(col); var tri = mesh.triangles; var bounds = mesh.bounds;
        old.Clear(); old.SetVertices(v); if (n.Count > 0) old.SetNormals(n); if (u0.Count > 0) old.SetUVs(0, u0); if (u1.Count > 0) old.SetUVs(1, u1); if (col.Count > 0) old.SetColors(col);
        old.SetTriangles(tri, 0); old.bounds = bounds; EditorUtility.SetDirty(old); Object.DestroyImmediate(mesh); return old;
    }
    /// <summary>Cut gem: culet, pavilion break, girdle band, crown, flat table. Height as V7 (11.6), width x GemWidth.</summary>
    static UnityEngine.Mesh Gem()
    {
        var v = new List<Vector3>(); var tri = new List<int>(); float k = GemWidth;
        void Face(Vector3 a, Vector3 b, Vector3 c) { int n = v.Count; v.Add(a); v.Add(c); v.Add(b); tri.Add(n); tri.Add(n + 1); tri.Add(n + 2); }
        Vector3 P(int i, float radius, float y) { float a = i * Mathf.PI / 4; return new Vector3(Mathf.Cos(a) * radius * k, y, Mathf.Sin(a) * radius * k); }
        void Band(int i, float r0, float y0, float r1, float y1) { var a = P(i, r0, y0); var b = P(i + 1, r0, y0); var c = P(i, r1, y1); var d = P(i + 1, r1, y1); Face(a, c, d); Face(a, d, b); }
        for (int i = 0; i < 8; i++)
        {
            Face(Vector3.down * 6.2f, P(i, 2.9f, -3.6f), P(i + 1, 2.9f, -3.6f));
            Band(i, 2.9f, -3.6f, 5, -.45f); Band(i, 5, -.45f, 5, .45f); Band(i, 5, .45f, 3.5f, 3.7f); Band(i, 3.5f, 3.7f, 2.3f, 5.4f);
            Face(Vector3.up * 5.4f, P(i + 1, 2.3f, 5.4f), P(i, 2.3f, 5.4f));
        }
        var mesh = new UnityEngine.Mesh(); mesh.SetVertices(v); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
    }
    static UnityEngine.Mesh Trails(IslandRestorationV7 e, Color emerald)
    {
        const int Seg = 14; var v = new List<Vector3>(); var uv = new List<Vector2>(); var slot = new List<Vector2>(); var col = new List<Color>(); var tri = new List<int>();
        var heads = e.finale.controller.headStates.heads;
        for (int p = 0; p < 24; p++)
        {
            var colour = Color.Lerp(emerald, heads[p % 6].colour, .45f); colour.a = 1;
            for (int s = 0; s <= Seg; s++) for (int side = -1; side <= 1; side += 2)
            { v.Add(Vector3.zero); uv.Add(new Vector2(s / (float)Seg, side)); slot.Add(new Vector2(p, 0)); col.Add(colour); }
            for (int s = 0; s < Seg; s++) { int n = p * (Seg + 1) * 2 + s * 2; tri.AddRange(new[] { n, n + 1, n + 2, n + 1, n + 3, n + 2 }); }
        }
        var mesh = new UnityEngine.Mesh(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetUVs(1, slot); mesh.SetColors(col); mesh.SetTriangles(tri, 0);
        mesh.bounds = new Bounds(e.focus, Vector3.one * 180); return mesh;
    }
    public static string Build06()
    {
        if (EditorApplication.isPlaying) throw new System.Exception("Stop Play first");
        var c = TempleAwakeningP6Build.Controller; var fin = c.finale; var e = fin.restoration; if (!e) throw new System.Exception("No V7 restoration");
        if (e.pillarParts.Length != 24) throw new System.Exception("Expected 24 pillars");
        fin.SetState(0, 0);
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game/Art/Hub/Temple", "V8");
        var log = new StringBuilder();
        var oldGem = e.diamond.GetComponent<MeshFilter>().sharedMesh; var gem = Save(Gem(), "MasterDiamondV8");
        e.diamond.GetComponent<MeshFilter>().sharedMesh = gem;
        log.AppendLine("Emerald: " + AssetDatabase.GetAssetPath(oldGem) + " size " + oldGem.bounds.size.ToString("F2") + " -> " + AssetDatabase.GetAssetPath(gem) + " size " + gem.bounds.size.ToString("F2") + " (" + gem.vertexCount + " vertices, girdle band + two-step crown and pavilion, flat table). Material and colour unchanged.");
        log.AppendLine("Pillar extra spin peak " + e.spinPeak.ToString("F0", CI) + " -> " + SpinPeak.ToString("F0", CI) + " deg/s (same smooth 8-18 s ramp, 26-32 s release); at ring radius " + c.ringRadius.ToString("F0", CI) + " m that is " + (SpinPeak * Mathf.Deg2Rad * c.ringRadius).ToString("F0", CI) + " m/s.");
        e.spinPeak = SpinPeak; e.glowPeak = .34f; e.glowHoldEnd = 26.5f; e.glowFadeEnd = 31f;
        var extraGo = e.gameObject; var extra = extraGo.GetComponent<IslandRestorationV8>(); if (!extra) extra = extraGo.AddComponent<IslandRestorationV8>();
        var trailGo = Child(e.transform, "V8_PillarTrails"); var shader = Shader.Find("Reliquary/Hub/PillarTrailV8"); if (!shader) throw new System.Exception("PillarTrailV8 shader not imported");
        string matPath = Folder + "/PillarTrailV8.mat"; var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (!mat) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, matPath); } else mat.shader = shader;
        var filter = trailGo.GetComponent<MeshFilter>(); if (!filter) filter = trailGo.AddComponent<MeshFilter>(); filter.sharedMesh = Save(Trails(e, extra.emerald), "PillarTrailsV8");
        var renderer = trailGo.GetComponent<MeshRenderer>(); if (!renderer) renderer = trailGo.AddComponent<MeshRenderer>(); renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false; renderer.forceRenderingOff = true; extra.trailRenderer = renderer;
        var moteGo = Child(e.transform, "V8_FormationMotes"); var motes = moteGo.GetComponent<ParticleSystem>(); if (!motes) motes = moteGo.AddComponent<ParticleSystem>();
        motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); var main = motes.main; main.playOnAwake = false; main.loop = false;
        main.maxParticles = extra.gatherCount + extra.releaseCount; main.simulationSpace = ParticleSystemSimulationSpace.World; main.startSpeed = 0;
        var emission = motes.emission; emission.enabled = false;
        var pr = motes.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = c.particles.GetComponent<ParticleSystemRenderer>().sharedMaterial; pr.shadowCastingMode = ShadowCastingMode.Off;
        extra.motes = motes; e.extra = extra; extra.trailSeconds = .22f; extra.trailAlpha = .28f; extra.pillarHalfLength = 2.2f;
        log.AppendLine("Added V8_PillarTrails (1 draw, " + filter.sharedMesh.vertexCount + " vertices, additive, alpha = speed fraction squared x " + extra.trailAlpha.ToString("F2", CI) + ") and V8_FormationMotes (1 draw, cap " + main.maxParticles + ": " + extra.gatherCount + " inward spiral 19-26 s, " + extra.releaseCount + " radial release 25.6-33 s; every mote fades in >= 0.8 s and out >= 0.9 s). Material " + AssetDatabase.GetAssetPath(pr.sharedMaterial) + " reused.");
        log.AppendLine("Focus glow .20 held to 24 s -> .34 held to 26.5 s, faded by 31 s. Crystal swell +" + (extra.swell * 100).ToString("F0", CI) + "% between 25.5 and 30.5 s.");
        EditorUtility.SetDirty(e); EditorUtility.SetDirty(extra); EditorUtility.SetDirty(e.diamond.GetComponent<MeshFilter>());
        c.SetState(c.T, c.IdleSeconds); fin.SetState(0, 0); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
        Directory.CreateDirectory(Reports); File.WriteAllText(Reports + "build06.txt", log.ToString()); return log.ToString();
    }

    // ---------------------------------------------------------------- V8-07: six outward reflections
    static readonly string[] StaticTemple = { "_Archive_A4_Facade_and_Interior", "Towers", "Spikes", "A4_Front", "V4_SealedAccess", "V7_FlatTransition", "V8_EntryReturns", "V8_TerraceEdgeRepair" };
    static List<Bounds> Envelope(Transform root, params string[] children)
    {
        var list = new List<Bounds>();
        void Add(Transform t) { if (t) foreach (var r in t.GetComponentsInChildren<Renderer>()) if (r.enabled && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer) && r.bounds.size.sqrMagnitude > .01f) list.Add(r.bounds); }
        foreach (var name in children) Add(root.Find(name));
        return list;
    }
    static bool Crosses(List<Bounds> boxes, Vector3 a, Vector3 b)
    {
        var d = b - a; float len = d.magnitude; var ray = new Ray(a, d / len);
        foreach (var box in boxes) if (box.Contains(a) || (box.IntersectRay(ray, out float t) && t < len)) return true;
        return false;
    }
    /// <summary>V8-07. Replaces the six reflection targets only (V7 arrays, same renderers). Every candidate segment is tested
    /// from the crystal surface, at the bob extremes, against the static temple renderers (P6 static children + TEMPLE_Expedition)
    /// and against every collider in the world. Revert07: restore groundTargets from build07.txt ("old local").</summary>
    public static string Build07()
    {
        if (EditorApplication.isPlaying) throw new System.Exception("Stop Play first");
        var c = TempleAwakeningP6Build.Controller; var e = c.finale.restoration; var root = c.transform; var log = new StringBuilder();
        var ground = GameObject.Find("ground").GetComponent<Collider>(); float t0 = c.T, i0 = c.IdleSeconds; bool aw = c.Awakened;
        var chosen = new List<Vector3>(); var notes = new List<string>(); int dynamicCross = 0, dynamicSamples = 0;
        TempleV6Video.LitHeads = 6;
        try
        {
            TempleV6Video.FinaleSeconds = 36; TempleV6Video.SetScene(c, c.duration, 36, 0);
            var temple = Envelope(root, StaticTemple); var expedition = GameObject.Find("TEMPLE_Expedition");
            if (expedition) foreach (var r in expedition.GetComponentsInChildren<Renderer>()) if (r.enabled && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer)) temple.Add(r.bounds);
            var focus = root.TransformPoint(e.focus); const float Surface = 9.5f;
            bool Clear(Vector3 target, out string why)
            {
                why = null;
                for (int bob = -1; bob <= 1; bob++)
                {
                    var from = focus + Vector3.up * .35f * bob; var dir = (target - from).normalized; var start = from + dir * Surface;
                    if (Crosses(temple, start, target)) { why = "temple"; return false; }
                    if (Physics.Linecast(start, target - dir * .6f, out var hit, ~0, QueryTriggerInteraction.Ignore)) { why = hit.collider.name; return false; }
                }
                return true;
            }
            for (int i = 0; i < 6; i++)
            {
                var old = root.TransformPoint(e.groundTargets[i]); Clear(old, out string why);
                log.AppendLine("old " + i + " world " + old.ToString("F1") + " old local " + e.groundTargets[i].ToString("F3") + " -> " + (why == null ? "clear" : "blocked by " + why));
            }
            int tested = 0, rejectedTemple = 0, rejectedWorld = 0;
            for (int sector = 0; sector < 6; sector++)
            {
                float best = float.NegativeInfinity; var bestPoint = Vector3.zero; string bestNote = null;
                for (float az = sector * 60 - 24; az <= sector * 60 + 24; az += 3)
                    for (float dist = 60; dist <= 360; dist += 8)
                    {
                        float rad = az * Mathf.Deg2Rad; var origin = new Vector3(focus.x + Mathf.Sin(rad) * dist, 420, focus.z + Mathf.Cos(rad) * dist);
                        if (!ground.Raycast(new Ray(origin, Vector3.down), out var hit, 700)) continue;
                        if (SurfaceWaterVolume.Find(hit.point, out float water) && hit.point.y < water + .4f) continue;
                        if (hit.normal.y < .25f) continue;
                        var point = hit.point + hit.normal * .1f; var d = point - focus; float elev = Mathf.Asin(d.normalized.y) * Mathf.Rad2Deg;
                        if (elev < -32 || elev > 55 || d.magnitude < 70) continue;
                        tested++;
                        if (!Clear(point, out string why)) { if (why == "temple") rejectedTemple++; else rejectedWorld++; continue; }
                        // prefer beams that leave above the head ring (elevation 12..45 deg), long, onto high ground, near the sector centre
                        float score = (elev >= 12 && elev <= 45 ? 120 : 0) + Mathf.Min(d.magnitude, 260) * .35f + (hit.point.y - 60) * .3f - Mathf.Abs(az - sector * 60) * 1.2f;
                        if (score > best) { best = score; bestPoint = point; bestNote = "az " + az.ToString("F0", CI) + " dist " + d.magnitude.ToString("F0", CI) + " m elev " + elev.ToString("F0", CI) + " deg ground y " + hit.point.y.ToString("F0", CI); }
                    }
                if (bestNote == null) throw new System.Exception("No clear outward target in sector " + sector);
                chosen.Add(bestPoint); notes.Add(bestNote);
            }
            log.AppendLine("candidates tested " + tested + ", rejected by temple envelope " + rejectedTemple + " (" + temple.Count + " renderer boxes), by world colliders " + rejectedWorld);
            // keep each beam's colour with the V7 rune zone it lands in where possible (zone = 60 deg slices around world 120,320)
            var slot = new int[6]; var used = new bool[6]; for (int i = 0; i < 6; i++) slot[i] = -1;
            for (int i = 0; i < 6; i++) { int zone = Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(chosen[i].x - 120, chosen[i].z - 320) * Mathf.Rad2Deg + 30, 360) / 60); if (!used[zone]) { used[zone] = true; slot[i] = zone; } }
            for (int i = 0; i < 6; i++) if (slot[i] < 0) for (int z = 0; z < 6; z++) if (!used[z]) { used[z] = true; slot[i] = z; break; }
            for (int i = 0; i < 6; i++)
            {
                e.groundTargets[slot[i]] = root.InverseTransformPoint(chosen[i]);
                log.AppendLine("new beam " + slot[i] + " (sector " + i + ") world " + chosen[i].ToString("F1") + " " + notes[i]);
            }
            // whole reflection phase: the origin bobs with the crystal, heads and pillars keep moving
            for (float f = 32; f <= 50; f += .5f)
            {
                TempleV6Video.FinaleSeconds = f; TempleV6Video.SetScene(c, c.duration, f, 0);
                var moving = Envelope(root, "Heads", "Ring_Pillars"); var staticNow = Envelope(root, StaticTemple);
                var from = root.TransformPoint(e.focus + Vector3.up * .35f * Mathf.Sin(f * .55f));
                for (int i = 0; i < 6; i++)
                {
                    var target = root.TransformPoint(e.groundTargets[i]); var start = from + (target - from).normalized * Surface; dynamicSamples++;
                    if (Crosses(staticNow, start, target)) throw new System.Exception("Beam " + i + " crosses the temple at " + f + " s");
                    if (Crosses(moving, start, target)) dynamicCross++;
                }
            }
        }
        finally { TempleV6Video.LitHeads = 0; TempleV6Video.FinaleSeconds = 0; TempleV6Video.Restore(c, t0, i0, aw); }
        log.AppendLine("phase 32-50 s: 0 temple crossings in " + dynamicSamples + " beam samples; " + dynamicCross + " samples pass a moving head/pillar bounding box (boxes are loose; inspect the stills)");
        e.reflectionWidth = 1.5f; log.AppendLine("reflection width .45 -> 1.5 m (the long beams aliased into dashes at .45)");
        EditorUtility.SetDirty(e); EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
        Directory.CreateDirectory(Reports); File.WriteAllText(Reports + "build07.txt", log.ToString()); return log.ToString();
    }
}
#endif
