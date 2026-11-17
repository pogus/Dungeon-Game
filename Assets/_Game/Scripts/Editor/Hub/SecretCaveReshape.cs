using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Replaces only the original cave faces in a COPY of Ground_CaveLipV8.
/// The imported FBX, V8 terrain copy, exterior triangles and entrance boundary stay unchanged.
/// No second cave tube: render and collision both use the edited island mesh.
/// </summary>
public static class SecretCaveReshape
{
    const string Dir = "Assets/_Game/Art/Hub/SecretCave/Reshaped";
    const string Source = "Assets/_Game/Art/Hub/Temple/V8/Ground_CaveLipV8.asset";
    const string Report = "Docs/Hub/Overnight/reports/CaveReshape";
    const int Divisions = 8;
    static readonly int[] ExtraFaces = { 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 6649, 6650, 6736, 6737 };

    // Selected by dense two-sided visibility rays from inside the ORIGINAL hollow, not an AABB cut.
    static bool Interior(int triangle) => (triangle >= 8828 && triangle <= 9073) || Array.IndexOf(ExtraFaces, triangle) >= 0;
    static string Key(Vector3 p) => Mathf.RoundToInt(p.x * 10000) + "/" + Mathf.RoundToInt(p.y * 10000) + "/" + Mathf.RoundToInt(p.z * 10000);
    static string Edge(Vector3 a, Vector3 b)
    {
        string x = Key(a), y = Key(b);
        return string.CompareOrdinal(x, y) < 0 ? x + ":" + y : y + ":" + x;
    }

    sealed class EdgeInfo
    {
        public Vector3 a, b;
        public int selected, other;
    }

    static Mesh Original()
    {
        var source = AssetDatabase.LoadAssetAtPath<Mesh>(Source);
        if (!source || source.vertexCount != 16474 || source.triangles.Length != 27900)
            throw new InvalidOperationException("Cave selection is pinned to the measured V8 terrain. Source changed; remeasure before editing.");
        return source;
    }

    static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/_Game/Art/Hub/SecretCave", "Reshaped");
        Directory.CreateDirectory(Report);
    }

    static Mesh Store(Mesh mesh, string name)
    {
        string path = Dir + "/" + name + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!old) { mesh.name = name; AssetDatabase.CreateAsset(mesh, path); return mesh; }
        // Copy through the Mesh API: CopySerialized alone can leave stale GPU buffers.
        old.Clear(); old.indexFormat = mesh.indexFormat;
        old.vertices = mesh.vertices; old.normals = mesh.normals; old.uv = mesh.uv;
        old.colors = mesh.colors; old.tangents = mesh.tangents;
        old.subMeshCount = mesh.subMeshCount;
        for (int i = 0; i < mesh.subMeshCount; i++) old.SetTriangles(mesh.GetTriangles(i), i);
        old.RecalculateBounds(); EditorUtility.SetDirty(old); Object.DestroyImmediate(mesh);
        return old;
    }

    [MenuItem("Tools/Reliquary/Secret Cave/Reshape original island cave (preserve volume)")]
    public static void BuildMenu() => Debug.Log(Build());

    public static string Build()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play first.");
        EnsureFolders();
        var ground = GameObject.Find("ground");
        if (!ground || ground.scene.isDirty) throw new InvalidOperationException("Save/review the existing scene before rebuilding the cave.");
        var source = Original();
        if (!AssetDatabase.LoadAssetAtPath<Mesh>(Dir + "/Ground_BeforeCaveReshape.asset"))
            AssetDatabase.CreateAsset(Object.Instantiate(source), Dir + "/Ground_BeforeCaveReshape.asset");
        var log = new StringBuilder();
        var result = Reshape(source, ground.transform, log);
        Undo.RegisterFullObjectHierarchyUndo(ground, "Reshape original cave");
        var shell = GameObject.Find("SecretCave");
        if (!shell) throw new InvalidOperationException("Expected existing rune door/room to preserve.");
        Undo.RegisterFullObjectHierarchyUndo(shell, "Refit cave details");
        // Only rejected generated geometry and its misplaced decorations are removed.
        foreach (string name in new[] { "Shell", "Details_StalactitesFins", "Vines", "Lights" })
        {
            var child = shell.transform.Find(name);
            if (child) Undo.DestroyObjectImmediate(child.gameObject);
        }
        ground.GetComponent<MeshFilter>().sharedMesh = result;
        var collider = ground.GetComponent<MeshCollider>(); collider.sharedMesh = null; collider.sharedMesh = result;
        var groundMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_Ground.mat");
        var rock = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/SecretCave/SecretCave_Rock.mat");
        ground.GetComponent<MeshRenderer>().sharedMaterials = new[] { groundMaterial, rock };
        RefitDoor(ground, shell.transform, rock, log);
        RefitDecorations(ground, shell.transform, log);
        Physics.SyncTransforms();
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(ground.scene);
        log.AppendLine(Audit());
        File.WriteAllText(Report + "/build.txt", log.ToString());
        return log.ToString();
    }

    static Mesh Reshape(Mesh source, Transform ground, StringBuilder log)
    {
        var sv = source.vertices; var sn = source.normals; var uv = source.uv;
        var st = source.triangles;
        var world = sv.Select(ground.TransformPoint).ToArray();
        var edges = new Dictionary<string, EdgeInfo>();
        for (int f = 0; f < st.Length / 3; f++)
            for (int k = 0; k < 3; k++)
            {
                Vector3 a = world[st[f * 3 + k]], b = world[st[f * 3 + (k + 1) % 3]];
                string key = Edge(a, b);
                if (!edges.TryGetValue(key, out var e)) edges[key] = e = new EdgeInfo { a = a, b = b };
                if (Interior(f)) e.selected++; else e.other++;
            }
        var boundary = edges.Values.Where(e => e.selected > 0 && (e.other > 0 || e.selected == 1)).ToArray();
        var points = new List<Vector3>(); var normals = new List<Vector3>();
        var tex = new List<Vector2>(); var tris = new List<int>();
        var map = new Dictionary<string, int>();
        int Point(Vector3 p, Vector2 u)
        {
            string key = Key(p);
            if (map.TryGetValue(key, out int found)) return found;
            int index = points.Count; map[key] = index; points.Add(p); normals.Add(Vector3.zero); tex.Add(u); return index;
        }
        int count = 0;
        for (int f = 0; f < st.Length / 3; f++)
        {
            if (!Interior(f)) continue;
            count++;
            int ia = st[3 * f], ib = st[3 * f + 1], ic = st[3 * f + 2];
            var grid = new Dictionary<Vector2Int, int>();
            for (int i = 0; i <= Divisions; i++)
                for (int j = 0; j <= Divisions - i; j++)
                {
                    float b = (float)i / Divisions, c = (float)j / Divisions, a = 1 - b - c;
                    grid[new Vector2Int(i, j)] = Point(world[ia] * a + world[ib] * b + world[ic] * c, uv[ia] * a + uv[ib] * b + uv[ic] * c);
                }
            for (int i = 0; i < Divisions; i++)
                for (int j = 0; j < Divisions - i; j++)
                {
                    tris.Add(grid[new Vector2Int(i, j)]); tris.Add(grid[new Vector2Int(i + 1, j)]); tris.Add(grid[new Vector2Int(i, j + 1)]);
                    if (i + j < Divisions - 1)
                    {
                        tris.Add(grid[new Vector2Int(i + 1, j)]); tris.Add(grid[new Vector2Int(i + 1, j + 1)]); tris.Add(grid[new Vector2Int(i, j + 1)]);
                    }
                }
        }
        var original = points.ToArray();
        var links = new HashSet<int>[points.Count];
        for (int i = 0; i < links.Length; i++) links[i] = new HashSet<int>();
        for (int i = 0; i < tris.Count; i += 3)
        {
            int a = tris[i], b = tris[i + 1], c = tris[i + 2];
            var n = Vector3.Cross(points[b] - points[a], points[c] - points[a]).normalized;
            normals[a] += n; normals[b] += n; normals[c] += n;
            links[a].Add(b); links[a].Add(c); links[b].Add(a); links[b].Add(c); links[c].Add(a); links[c].Add(b);
        }
        var pinned = new bool[points.Count];
        for (int i = 0; i < points.Count; i++)
        {
            normals[i] = normals[i].normalized;
            foreach (var e in boundary)
            {
                var ab = e.b - e.a;
                float u = Mathf.Clamp01(Vector3.Dot(points[i] - e.a, ab) / ab.sqrMagnitude);
                if ((points[i] - (e.a + ab * u)).sqrMagnitude < 0.000001f) { pinned[i] = true; break; }
            }
        }
        // Round joins in the existing surface; never fit a smaller tube to a designed radius.
        // Mouth and rear junctions are pinned. Floor stays within 0.28m, rock within 0.85m.
        for (int pass = 0; pass < 24; pass++)
        {
            var next = points.ToArray();
            for (int i = 0; i < points.Count; i++)
            {
                if (pinned[i]) continue;
                Vector3 average = Vector3.zero; float weight = 0;
                foreach (int j in links[i])
                {
                    float w = 1 / Mathf.Max(0.15f, (original[j] - original[i]).magnitude);
                    average += points[j] * w; weight += w;
                }
                Vector3 delta = Vector3.Lerp(points[i], average / weight, 0.42f) - original[i];
                float limit = normals[i].y > 0.65f ? 0.28f : 0.85f;
                next[i] = original[i] + Vector3.ClampMagnitude(delta, limit);
            }
            for (int i = 0; i < points.Count; i++) points[i] = next[i];
        }
        for (int i = 0; i < points.Count; i++)
        {
            if (pinned[i] || normals[i].y > 0.65f) continue;
            var p = original[i];
            float noise = (Mathf.PerlinNoise(p.x * 0.34f + p.y * 0.13f, p.z * 0.3f) - 0.5f) * 0.22f;
            points[i] += normals[i] * noise;
        }
        // The source has a few very thin triangles. Limit rounding locally rather than
        // allowing a smoothed triangle to fold over its original orientation.
        int limited = 0;
        for (int pass = 0; pass < 32; pass++)
        {
            var relax = new HashSet<int>();
            for (int i = 0; i < tris.Count; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                var before = Vector3.Cross(original[b] - original[a], original[c] - original[a]);
                var after = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
                if (Vector3.Dot(before, after) <= before.sqrMagnitude * 0.02f)
                { relax.Add(a); relax.Add(b); relax.Add(c); }
            }
            if (relax.Count == 0) break;
            if (pass == 31) throw new InvalidOperationException("Cave smoothing did not converge without folded triangles.");
            limited += relax.Count;
            foreach (int i in relax) points[i] = Vector3.Lerp(original[i], points[i], 0.5f);
        }
        var vertices = new List<Vector3>(sv); var outNormals = new List<Vector3>(sn);
        var outUv = new List<Vector2>(uv);
        var outside = new List<int>();
        for (int f = 0; f < st.Length / 3; f++) if (!Interior(f)) { outside.Add(st[f * 3]); outside.Add(st[f * 3 + 1]); outside.Add(st[f * 3 + 2]); }
        var smooth = new Vector3[points.Count];
        for (int i = 0; i < tris.Count; i += 3)
        {
            int a = tris[i], b = tris[i + 1], c = tris[i + 2];
            var n = Vector3.Cross(points[b] - points[a], points[c] - points[a]).normalized;
            smooth[a] += n; smooth[b] += n; smooth[c] += n;
        }
        for (int i = 0; i < points.Count; i++)
        {
            vertices.Add(ground.InverseTransformPoint(points[i]));
            outNormals.Add(ground.InverseTransformDirection(smooth[i].normalized)); outUv.Add(tex[i]);
        }
        var mesh = new Mesh { name = "Ground_SecretCaveReshaped", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(vertices); mesh.SetNormals(outNormals); mesh.SetUVs(0, outUv);
        // Preserve all original extra channels on untouched vertices (new cave uses triplanar rock).
        if (source.colors.Length == sv.Length) mesh.colors = source.colors.Concat(Enumerable.Repeat(Color.white, points.Count)).ToArray();
        if (source.tangents.Length == sv.Length) mesh.tangents = source.tangents.Concat(Enumerable.Repeat(new Vector4(1, 0, 0, 1), points.Count)).ToArray();
        for (int channel = 1; channel < 8; channel++)
        {
            var values = new List<Vector4>(); source.GetUVs(channel, values);
            if (values.Count == sv.Length) { values.AddRange(Enumerable.Repeat(Vector4.zero, points.Count)); mesh.SetUVs(channel, values); }
        }
        mesh.subMeshCount = 2; mesh.SetTriangles(outside, 0); mesh.SetTriangles(tris.Select(i => i + sv.Length).ToArray(), 1);
        mesh.RecalculateBounds();
        log.AppendLine($"Replaced {count} existing interior faces with {tris.Count / 3} subdivided faces; {outside.Count / 3} exterior/other faces unchanged; {boundary.Length} boundary edges pinned.");
        log.AppendLine($"Maximum vertex displacement {points.Select((p, i) => (p - original[i]).magnitude).Max():F3}m. Source asset and FBX untouched.");
        log.AppendLine($"Local rounding limited at {limited} vertex visits to prevent triangle folds.");
        return Store(mesh, "Ground_SecretCaveReshaped");
    }

    static float Floor(Transform ground, Vector3 p)
    {
        var col = ground.GetComponent<MeshCollider>();
        if (!col.Raycast(new Ray(new Vector3(p.x, p.y, p.z), Vector3.down), out var hit, 50))
            throw new InvalidOperationException("No cave floor at " + p);
        return hit.point.y;
    }

    static float RayOriginal(Vector3 o, Vector3 d, Vector3[] v, int[] triangles)
    {
        float best = float.PositiveInfinity;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 a = v[triangles[i]], e1 = v[triangles[i + 1]] - a, e2 = v[triangles[i + 2]] - a;
            Vector3 h = Vector3.Cross(d, e2); float det = Vector3.Dot(e1, h);
            if (Mathf.Abs(det) < 0.000001f) continue;
            Vector3 s = o - a; float u = Vector3.Dot(s, h) / det;
            if (u < 0 || u > 1) continue;
            Vector3 q = Vector3.Cross(s, e1); float w = Vector3.Dot(d, q) / det;
            if (w < 0 || u + w > 1) continue;
            float distance = Vector3.Dot(e2, q) / det;
            if (distance > 0.001f && distance < best) best = distance;
        }
        return best;
    }

    public static List<Vector3> RoutePoints(bool includeRoom)
    {
        var ground = GameObject.Find("ground").transform;
        var path = new List<Vector3>();
        for (float x = 192; x >= 125; x -= 1) path.Add(new Vector3(x, Floor(ground, new Vector3(x, 78, 499.5f)), 499.5f));
        for (float z = 500; z <= (includeRoom ? 518 : 503.5f); z += 0.5f)
            path.Add(new Vector3(125, Floor(ground, new Vector3(125, 58, z)), z));
        return path;
    }

    static void RefitDoor(GameObject ground, Transform root, Material rock, StringBuilder log)
    {
        var door = root.Find("RuneDoor");
        float y = Floor(ground.transform, new Vector3(125, 58, 505.8f));
        door.position = new Vector3(125, y - 0.04f, 506.3f);
        door.localScale = new Vector3(1.2f, 1.3f, 1);
        var doorSettings = new SerializedObject(door.GetComponent<SecretCaveDoor>());
        doorSettings.FindProperty("interactLocalPoint").vector3Value = new Vector3(0, 1.2f, -0.1f);
        doorSettings.ApplyModifiedPropertiesWithoutUndo();
        var slab = ground.transform.Find("cave_door");
        var imported = AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Art/Environment/Ground/ground.fbx").OfType<Mesh>().First(m => m.name == "cave_door");
        if (!AssetDatabase.LoadAssetAtPath<Mesh>(Dir + "/CaveDoor_BeforeReshape.asset"))
            AssetDatabase.CreateAsset(Object.Instantiate(imported), Dir + "/CaveDoor_BeforeReshape.asset");
        var v = imported.vertices; var t = imported.triangles;
        var outV = new List<Vector3>(); var outT = new List<int>();
        // Subtract an opening THROUGH the original full-width slab, retaining its outline.
        float left = 125 - 1.68f, right = 125 + 1.68f, top = door.position.y + 4.485f;
        for (int f = 0; f < t.Length; f += 3)
        {
            var inside = new List<Vector3> { slab.TransformPoint(v[t[f]]), slab.TransformPoint(v[t[f + 1]]), slab.TransformPoint(v[t[f + 2]]) };
            foreach (var plane in new[] { new Vector4(1, 0, 0, -left), new Vector4(-1, 0, 0, right), new Vector4(0, 1, 0, -40), new Vector4(0, -1, 0, top) })
            {
                var outside = Clip(inside, -plane);
                for (int i = 1; i + 1 < outside.Count; i++)
                {
                    int start = outV.Count;
                    outV.Add(slab.InverseTransformPoint(outside[0])); outV.Add(slab.InverseTransformPoint(outside[i])); outV.Add(slab.InverseTransformPoint(outside[i + 1]));
                    outT.Add(start); outT.Add(start + 1); outT.Add(start + 2);
                }
                inside = Clip(inside, plane);
                if (inside.Count == 0) break;
            }
        }
        var mesh = new Mesh { name = "CaveDoor_OriginalSlabWithOpening" };
        mesh.SetVertices(outV); mesh.SetTriangles(outT, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        mesh = Store(mesh, "CaveDoor_OriginalSlabWithOpening");
        slab.GetComponent<MeshFilter>().sharedMesh = mesh;
        slab.GetComponent<MeshRenderer>().enabled = true;
        slab.GetComponent<MeshRenderer>().sharedMaterial = rock;
        var col = slab.GetComponent<MeshCollider>(); if (!col) col = slab.gameObject.AddComponent<MeshCollider>();
        col.sharedMesh = mesh;
        // Slab has thickness; opening jambs continue to the original back face.
        var jambs = root.Find("OriginalDoorJambs");
        if (jambs) Object.DestroyImmediate(jambs.gameObject);
        var jambRoot = new GameObject("OriginalDoorJambs"); jambRoot.transform.SetParent(root, false);
        foreach (float x in new[] { left - 0.12f, right + 0.12f })
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = "StoneReveal";
            go.transform.SetParent(jambRoot.transform); go.transform.position = new Vector3(x, (40 + top) / 2, 508.8f);
            go.transform.localScale = new Vector3(0.24f, top - 40, 5.8f); go.GetComponent<Renderer>().sharedMaterial = rock;
        }
        var lintel = GameObject.CreatePrimitive(PrimitiveType.Cube); lintel.name = "StoneRevealTop";
        lintel.transform.SetParent(jambRoot.transform); lintel.transform.position = new Vector3(125, top + 0.12f, 508.8f);
        lintel.transform.localScale = new Vector3(3.6f, 0.24f, 5.8f); lintel.GetComponent<Renderer>().sharedMaterial = rock;
        var room = root.Find("SecretRoom");
        // Original art has baked offsets under the room transform; translate it as a unit.
        float roomFloor = Floor(ground.transform, new Vector3(125, 57, 519));
        room.position = new Vector3(125, roomFloor + 0.04f, 519);
        var circle = room.Find("RuneCircle").GetComponent<MeshFilter>();
        var ringSource = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Art/Hub/SecretCave/SecretCave_RoomRuneCircle.asset");
        var ringMesh = Object.Instantiate(ringSource); var ringVertices = ringMesh.vertices;
        for (int i = 0; i < ringVertices.Length; i++)
        {
            Vector3 p = circle.transform.TransformPoint(ringVertices[i]);
            p.y = Floor(ground.transform, new Vector3(p.x, 57, p.z)) + 0.04f;
            ringVertices[i] = circle.transform.InverseTransformPoint(p);
        }
        ringMesh.vertices = ringVertices; ringMesh.RecalculateNormals(); ringMesh.RecalculateBounds();
        circle.sharedMesh = Store(ringMesh, "RoomRunes_FittedToOriginalFloor");
        log.AppendLine($"Original cave_door restored as full-width rock slab, opening cut through copied mesh. Rune door at {door.position}; room floor {roomFloor:F2}.");
    }

    static List<Vector3> Clip(List<Vector3> polygon, Vector4 plane)
    {
        var output = new List<Vector3>();
        if (polygon.Count == 0) return output;
        float Distance(Vector3 p) => plane.x * p.x + plane.y * p.y + plane.z * p.z + plane.w;
        Vector3 prev = polygon[polygon.Count - 1]; float a = Distance(prev);
        foreach (var curr in polygon)
        {
            float b = Distance(curr);
            if ((a >= 0) != (b >= 0)) output.Add(Vector3.LerpUnclamped(prev, curr, a / (a - b)));
            if (b >= 0) output.Add(curr);
            prev = curr; a = b;
        }
        return output;
    }

    static void RefitDecorations(GameObject ground, Transform root, StringBuilder log)
    {
        var parent = new GameObject("Vines").transform; parent.SetParent(root, false);
        string kit = "Assets/_Game/Art/Hub/Kit/SyntyTemples/Prefabs/Props/";
        var vineMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/SecretCave/SecretCave_Vine.mat");
        var col = ground.GetComponent<MeshCollider>();
        int count = 0;
        // Mount vines to the edited ORIGINAL walls, alternating sides at multiple heights.
        for (float x = 170; x >= 121; x -= 5)
            foreach (float side in new[] { -1f, 1f })
            {
                float floor = Floor(ground.transform, new Vector3(x, 70, 499.5f));
                foreach (float height in new[] { 5.5f, 12f, 18f })
                {
                    var o = new Vector3(x, floor + height, 499.5f);
                    if (!col.Raycast(new Ray(o, Vector3.forward * side), out var hit, 18)) continue;
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(kit + "ST_Prop_Vine_Wall_01.prefab");
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                    go.transform.position = hit.point + hit.normal * 0.08f - Vector3.up * 2.0f;
                    go.transform.rotation = Quaternion.LookRotation(-hit.normal, Vector3.up);
                    go.transform.localScale = Vector3.one * (0.8f + (count % 3) * 0.15f);
                    foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                    foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(_ => vineMat).ToArray();
                    count++;
                }
            }
        var lights = new GameObject("Lights").transform; lights.SetParent(root, false);
        for (int i = 0; i < 6; i++)
        {
            float x = 169 - i * 8;
            float floor = Floor(ground.transform, new Vector3(x, 70, 499.5f));
            var go = new GameObject("SteadyCaveFill"); go.transform.SetParent(lights, false);
            go.transform.position = new Vector3(x, floor + 6, 500);
            var light = go.AddComponent<Light>(); light.type = LightType.Point;
            light.color = new Color(0.74f, 0.83f, 0.8f); light.intensity = 2.8f; light.range = 27;
            light.shadows = LightShadows.None;
        }
        log.AppendLine($"Refitted {count} wall vines and six steady fill lights to full-size original hollow.");
    }

    [MenuItem("Tools/Reliquary/Secret Cave/Audit reshaped original cave")]
    public static void AuditMenu() => Debug.Log(Audit());

    public static string Audit()
    {
        var ground = GameObject.Find("ground"); var source = Original();
        var mesh = ground.GetComponent<MeshFilter>().sharedMesh;
        var log = new StringBuilder(); int failed = 0;
        void Check(bool condition, string text) { log.AppendLine((condition ? "PASS " : "FAIL ") + text); if (!condition) failed++; }
        Check(!GameObject.Find("SecretCave/Shell"), "rejected narrow shell absent");
        Check(mesh != source && mesh.subMeshCount == 2, "versioned island mesh with rock interior submesh");
        Check(ground.GetComponent<MeshCollider>().sharedMesh == mesh, "island render and collision use identical edited mesh");
        var sv = source.vertices; var v = mesh.vertices; var st = source.triangles;
        bool exact = v.Length >= sv.Length;
        for (int i = 0; i < sv.Length && exact; i++) exact &= v[i] == sv[i];
        var expected = new List<int>();
        for (int i = 0; i < st.Length / 3; i++) if (!Interior(i)) expected.AddRange(new[] { st[i * 3], st[i * 3 + 1], st[i * 3 + 2] });
        Check(exact && mesh.subMeshCount == 2 && expected.SequenceEqual(mesh.GetTriangles(0)), "all 9034 exterior/other original triangles and original vertex positions unchanged");
        var col = ground.GetComponent<MeshCollider>();
        int missing = 0, small = 0, connectedBend = 0; float minWidth = 999, minHeight = 999, maxWidthLoss = 0, maxHeightLoss = 0;
        var world = sv.Select(ground.transform.TransformPoint).ToArray();
        var csv = new StringBuilder("x,floor,width,height,originalWidth,originalHeight\n");
        for (float x = 124; x <= 174; x += 1)
        {
            if (!col.Raycast(new Ray(new Vector3(x, 70, 499.5f), Vector3.down), out var floor, 45)) { missing++; continue; }
            // Compare identical origins with the original surface. At ankle height this cave
            // has steep sloping banks; an arbitrary 14m width threshold mislabels those banks.
            var o = floor.point + Vector3.up * 8;
            float originalForward = RayOriginal(o, Vector3.forward, world, st), originalBack = RayOriginal(o, Vector3.back, world, st);
            // At the bend the tunnel side opens into the rear chamber; it is not a wall hole.
            if (originalForward > 25 || originalBack > 25) { connectedBend++; continue; }
            if (!col.Raycast(new Ray(o, Vector3.up), out var ceiling, 45) ||
                !col.Raycast(new Ray(o, Vector3.forward), out var right, 25) ||
                !col.Raycast(new Ray(o, Vector3.back), out var left, 25)) { missing++; continue; }
            float width = right.distance + left.distance, height = ceiling.distance + 8;
            float originalWidth = originalForward + originalBack;
            float originalHeight = RayOriginal(o, Vector3.up, world, st) + RayOriginal(o, Vector3.down, world, st);
            minWidth = Mathf.Min(width, minWidth); minHeight = Mathf.Min(height, minHeight);
            maxWidthLoss = Mathf.Max(maxWidthLoss, originalWidth - width); maxHeightLoss = Mathf.Max(maxHeightLoss, originalHeight - height);
            if (width < originalWidth * 0.94f || height < originalHeight * 0.96f) small++;
            csv.AppendLine(FormattableString.Invariant($"{x},{floor.point.y:F3},{width:F3},{height:F3},{originalWidth:F3},{originalHeight:F3}"));
        }
        Check(missing == 0 && small == 0, $"51 sections vs original ({connectedBend} open to rear chamber in ORIGINAL): missing={missing}, undersized={small}, min bounded width={minWidth:F2}m, min height={minHeight:F2}m; max width loss={maxWidthLoss:F2}m, max height loss={maxHeightLoss:F2}m");
        Check(ground.transform.Find("cave_door").GetComponent<Renderer>().enabled, "original cave_door renderer restored with copied opening mesh");
        log.AppendLine("Failures=" + failed);
        Directory.CreateDirectory(Report); File.WriteAllText(Report + "/sections.csv", csv.ToString()); File.WriteAllText(Report + "/audit.txt", log.ToString());
        return log.ToString();
    }
}
