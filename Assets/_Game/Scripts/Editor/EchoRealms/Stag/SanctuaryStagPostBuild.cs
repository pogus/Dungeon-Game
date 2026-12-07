using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Shirel.EchoRealms.Autumn;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shirel.EchoRealms.Stag
{
    /// Post-build pass on a built Stag candidate (run after every Studio `build`, before `validate`). Idempotent.
    /// 1. Lake: an opaque silver surface sheet (sky probe reflection) over the dish + the invisible stencil mask.
    /// 2. Reflection clue: mirrored copies (scale y -1 about the lake plane) of every ring stone, with each drum copy turned
    ///    to its TARGET face, drawn by Shirel/Echo/Stag Reflection only where the lake surface is visible.
    /// 3. Puzzle: drums on the three drum stones (StagDrumControl), the seal disc + inlay + cache crystal + niche light,
    ///    the reward TempleRoomAction hook. 4. Sky bowl (smooth, watertight), sky probe, player fill, pine trunk colliders.
    /// 5. Light isolation: every room renderer on Light Layer 4, no shadows; room lights Default + L4, inside the footprint.
    public static partial class SanctuaryStagBuilder
    {
        const string PuzzleMeshes = Meshes + "/Puzzle";

        public static string PostBuild(string version)
        {
            string prefabPath = Folder(version) + "/Studio_Room.prefab";
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            var log = new StringBuilder($"post-build {version}: ");
            try
            {
                log.Append(BuildSkyBowl(root));
                log.Append(BuildAtmosphere(root));
                log.Append(BuildLakeSurface(root));
                log.Append(BuildPuzzle(root));
                log.Append(BuildReflection(root));
                int trunks = 0;
                foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Pine ")))
                {
                    var old = t.GetComponent<CapsuleCollider>();
                    var cc = old ? old : t.gameObject.AddComponent<CapsuleCollider>();
                    cc.direction = 1; cc.radius = .3f; cc.height = 4f; cc.center = new Vector3(0, 1.6f, 0);
                    foreach (var mc in t.GetComponentsInChildren<MeshCollider>(true)) Object.DestroyImmediate(mc);
                    trunks++;
                }
                log.Append($"; {trunks} pine trunk capsules; ");

                int room = 0;
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    r.renderingLayerMask = RoomLayer;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    room++;
                }
                log.Append($"{room} renderers on Light Layer 4; ");
                var lights = root.GetComponentsInChildren<Light>(true);
                var clamps = new StringBuilder();
                foreach (var l in lights)
                {
                    if (l.GetComponent<AutumnPlayerFill>()) continue;
                    l.shadows = LightShadows.None;
                    l.renderingLayerMask = (int)(1u | RoomLayer);
                    var p = root.transform.InverseTransformPoint(l.transform.position);
                    float limit = new[] { p.x + HalfW, HalfW - p.x, p.z + HalfD, HalfD - p.z, p.y + 3f, 25.3f - p.y }.Min() - .1f;
                    if (l.range > limit) { clamps.Append($" {l.name} {l.range:0.##}->{limit:0.##}"); l.range = limit; }
                }
                log.Append($"{lights.Length} lights (shadows off, mask Default+L4); clamped:{(clamps.Length == 0 ? " none" : clamps.ToString())}; ");

                var echo = root.GetComponentInChildren<EchoRealmRoom>(true);
                if (echo)
                {
                    var so = new SerializedObject(echo);
                    log.Append($"EchoRealmRoom ownsRoomLights={echo.OwnsRoomLights} cameraVolume={so.FindProperty("cameraVolume").boundsValue}");
                }
                else log.Append("EchoRealmRoom MISSING");
                AssetDatabase.SaveAssets();
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return log.ToString();
        }

        // ---------------------------------------------------------------- helpers
        static Mesh ModelMesh(string model)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(Model(model));
            return go ? go.GetComponentInChildren<MeshFilter>().sharedMesh : null;
        }
        static Transform Find(GameObject root, string name) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
        static GameObject Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(pos, rot);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        // ---------------------------------------------------------------- atmosphere: sky probe, player fill
        static string BuildAtmosphere(GameObject root)
        {
            foreach (var n in new[] { "Sky reflection", "Player fill" })
            { var old = root.transform.Find(n); if (old) Object.DestroyImmediate(old.gameObject); }
            var cube = SkyCubemap();
            var pr = new GameObject("Sky reflection"); pr.transform.SetParent(root.transform, false); pr.transform.localPosition = new Vector3(0, 8, 0);
            var probe = pr.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom; probe.customBakedTexture = cube;
            probe.size = new Vector3(2 * HalfW - .2f, 22f, 2 * HalfD - .2f); probe.center = Vector3.zero;
            probe.importance = 5; probe.boxProjection = false; probe.intensity = .9f; probe.blendDistance = 0;

            var fill = new GameObject("Player fill");
            fill.transform.SetParent(root.transform, false);
            fill.transform.localPosition = new Vector3(0, 2, -41);
            var l = fill.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(.95f, .95f, 1f); l.intensity = 1.1f; l.range = 4.5f;
            l.shadows = LightShadows.None; l.renderingLayerMask = 1; l.enabled = false;
            var f = fill.AddComponent<AutumnPlayerFill>();   // shared B8a component (room-agnostic); sized for this room below
            var so = new SerializedObject(f);
            so.FindProperty("roomRoot").objectReferenceValue = root.transform;
            so.FindProperty("halfSize").vector2Value = new Vector2(HalfW, HalfD);
            so.ApplyModifiedPropertiesWithoutUndo();
            return "; sky probe + player fill";
        }

        /// Cool morning cubemap for the lake: pale sky, soft clouds band, the green rim + far blue ridges, the warm stone
        /// ring is NOT in it (its reflection is the separate mirrored copy).
        static Cubemap SkyCubemap()
        {
            const int S = 128;
            string path = Sources + "/StagSkyProbe.asset";
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            if (!cube) { cube = new Cubemap(S, TextureFormat.RGBA32, true) { name = "StagSkyProbe" }; AssetDatabase.CreateAsset(cube, path); }
            Color zen = new(.42f, .62f, .86f), mid = new(.66f, .80f, .93f), hor = new(.86f, .91f, .94f), sunC = new(1f, .95f, .84f);
            Color rim = new(.42f, .56f, .40f), far = new(.62f, .72f, .80f), ground = new(.2f, .26f, .22f);
            foreach (CubemapFace face in System.Enum.GetValues(typeof(CubemapFace)))
            {
                if (face == CubemapFace.Unknown) continue;
                var px = new Color[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = (x + .5f) / S * 2 - 1, v = (y + .5f) / S * 2 - 1;
                        Vector3 d = face switch
                        {
                            CubemapFace.PositiveX => new Vector3(1, -v, -u), CubemapFace.NegativeX => new Vector3(-1, -v, u),
                            CubemapFace.PositiveY => new Vector3(u, 1, v), CubemapFace.NegativeY => new Vector3(u, -1, -v),
                            CubemapFace.PositiveZ => new Vector3(u, -v, 1), _ => new Vector3(-u, -v, -1),
                        };
                        d.Normalize();
                        var c = Color.Lerp(hor, mid, SS(-.02f, .28f, d.y));
                        c = Color.Lerp(c, zen, SS(.25f, .95f, d.y));
                        float mu = Mathf.Max(0, Vector3.Dot(d, SunDir));
                        c += sunC * (.12f * Mathf.Pow(mu, 6) + .3f * Mathf.Pow(mu, 90));
                        float az = Mathf.Atan2(d.z, d.x);
                        float cl = Mathf.PerlinNoise(az * 2.1f + 4, d.y * 6) * SS(.1f, .3f, d.y) * (1 - SS(.5f, .8f, d.y));
                        c = Color.Lerp(c, Color.white, SS(.45f, .7f, cl) * .6f);
                        float farR = .11f + .04f * Mathf.Sin(az * 3 + 1) + .02f * Mathf.Sin(az * 9 + 2);
                        if (d.y < farR) c = Color.Lerp(far, hor, .3f);
                        float rimR = .06f + .03f * Mathf.Sin(az * 5 + .7f) + .015f * Mathf.Sin(az * 13 + 2.1f);
                        if (d.y < rimR && d.y > -.02f) c = Color.Lerp(rim, far, .25f * SS(-.02f, rimR, d.y));
                        if (d.y < -.02f) c = Color.Lerp(c, ground, SS(-.02f, -.3f, d.y));
                        c.a = 1;
                        px[y * S + x] = c;
                    }
                cube.SetPixels(px, face);
            }
            cube.Apply(true);
            EditorUtility.SetDirty(cube);
            AssetDatabase.SaveAssets();
            return cube;
        }

        // ---------------------------------------------------------------- lake surface + stencil mask
        static string BuildLakeSurface(GameObject root)
        {
            foreach (var n in new[] { "Lake surface", "Lake mask" }) { var old = root.transform.Find(n); if (old) Object.DestroyImmediate(old.gameObject); }
            Physics.SyncTransforms();
            var ph = root.scene.GetPhysicsScene(); var hits = new RaycastHit[32];
            float Ground(float x, float z)
            {
                var o = root.transform.TransformPoint(new Vector3(x, 30, z));
                int n = ph.Raycast(o, Vector3.down, hits, 60); float best = float.NegativeInfinity;
                for (int i = 0; i < n; i++) if (hits[i].collider.name.StartsWith("Tile_") && hits[i].point.y > best) best = hits[i].point.y;
                return float.IsNegativeInfinity(best) ? 5 : root.transform.InverseTransformPoint(new Vector3(0, best, 0)).y;
            }
            const float RX = 20f, RZ = 13f; const int T = 128, N = 84;   // v12: wider sheet so low spots beyond the shore get the dark shallow colour (the bare Studio water mesh read pale)
            float x0 = LakeCentre.x - RX, z0 = LakeCentre.y - RZ;
            var px = new Color[T * T]; float deepest = 0;
            for (int j = 0; j < T; j++)
                for (int i = 0; i < T; i++)
                {
                    float x = x0 + (i + .5f) / T * 2 * RX, z = z0 + (j + .5f) / T * 2 * RZ;
                    float depth = Mathf.Max(0, LakeLevel - Ground(x, z)); deepest = Mathf.Max(deepest, depth);
                    float n = Fbm(i / (float)T * 2, j / (float)T * 2, 78);
                    // B8b2: dark olive shallows (no pale rim), then deeper and darker blue toward the centre of the lake
                    var shallow = new Color(.27f, .32f, .28f); var mid = new Color(.28f, .40f, .50f); var deep = new Color(.16f, .26f, .40f);
                    var c = Color.Lerp(shallow, mid, SS(0f, .12f, depth));
                    c = Color.Lerp(c, deep, SS(.12f, .3f, depth));
                    c = Color.Lerp(c, new Color(.10f, .18f, .30f), (1 - SS(.15f, .75f, LakeD(x, z))) * .7f);
                    c *= .96f + .08f * n; c.a = 1;
                    px[j * T + i] = c;
                }
            string texPath = $"{Tex}/StagLakeDepth.png";
            var t = new Texture2D(T, T, TextureFormat.RGBA32, false); t.SetPixels(px); t.Apply();
            File.WriteAllBytes(texPath, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(texPath) is TextureImporter ti && ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            string matPath = $"{Mats}/StagLakeSurface.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (!m) { m = new Material(lit) { name = "StagLakeSurface" }; AssetDatabase.CreateAsset(m, matPath); }
            m.shader = lit;
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", .95f); m.SetFloat("_Metallic", 0);
            m.SetFloat("_SpecularHighlights", 0); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.SetFloat("_EnvironmentReflections", 1); m.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.SetTexture("_EmissionMap", tex); m.SetColor("_EmissionColor", new Color(.24f, .24f, .24f)); m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetShaderPassEnabled("ShadowCaster", false);
            Normalize(m);
            EditorUtility.SetDirty(m);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            var gh = new float[N + 1, N + 1];
            for (int j = 0; j <= N; j++) for (int i = 0; i <= N; i++) gh[i, j] = Ground(x0 + i * 2 * RX / N, z0 + j * 2 * RZ / N);
            var index = new Dictionary<int, int>();
            int Vert(int i, int j)
            {
                int key = j * (N + 1) + i;
                if (index.TryGetValue(key, out int k)) return k;
                k = v.Count; index[key] = k;
                v.Add(new Vector3(x0 + i * 2 * RX / N, LakeLevel + .004f, z0 + j * 2 * RZ / N));
                uv.Add(new Vector2(i / (float)N, j / (float)N));
                return k;
            }
            // v10: only cells connected to the lake centre (a stray low cell on the south bank showed as a pale puddle)
            var wetCell = new bool[N, N]; var reach = new bool[N, N];
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                    wetCell[i, j] = Mathf.Min(Mathf.Min(gh[i, j], gh[i + 1, j]), Mathf.Min(gh[i, j + 1], gh[i + 1, j + 1])) <= LakeLevel + .02f;
            var queue = new Queue<Vector2Int>(); queue.Enqueue(new Vector2Int(N / 2, N / 2)); reach[N / 2, N / 2] = true;
            while (queue.Count > 0)
            {
                var q = queue.Dequeue();
                foreach (var d in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
                {
                    var n2 = q + d;
                    if (n2.x < 0 || n2.y < 0 || n2.x >= N || n2.y >= N || reach[n2.x, n2.y] || !wetCell[n2.x, n2.y]) continue;
                    reach[n2.x, n2.y] = true; queue.Enqueue(n2);
                }
            }
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    if (!wetCell[i, j]) continue;   // v12: every wet cell (a boggy pool south of the shore is fine, as long as it is dark)
                    int a = Vert(i, j), b = Vert(i + 1, j), c = Vert(i + 1, j + 1), d = Vert(i, j + 1);
                    tri.AddRange(new[] { a, d, c, a, c, b });
                }
            Folders(PuzzleMeshes);
            string meshPath = $"{PuzzleMeshes}/Lake_Surface.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            bool fresh = !mesh; if (fresh) mesh = new Mesh { name = "Lake_Surface" };
            mesh.Clear(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.SetNormals(Enumerable.Repeat(Vector3.up, v.Count).ToList()); mesh.RecalculateBounds(); mesh.RecalculateTangents();
            if (fresh) AssetDatabase.CreateAsset(mesh, meshPath); else EditorUtility.SetDirty(mesh);
            var go = new GameObject("Lake surface"); go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m;
            mr.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
            // stencil mask: same sheet 2 mm above, colour off
            string maskPath = $"{Mats}/StagWaterMask.mat";
            var mm = AssetDatabase.LoadAssetAtPath<Material>(maskPath);
            var maskShader = Shader.Find("Shirel/Echo/Stag Water Mask");
            if (!mm) { mm = new Material(maskShader) { name = "StagWaterMask" }; AssetDatabase.CreateAsset(mm, maskPath); }
            mm.shader = maskShader; EditorUtility.SetDirty(mm);
            var mask = new GameObject("Lake mask"); mask.transform.SetParent(root.transform, false); mask.transform.localPosition = new Vector3(0, .002f, 0);
            mask.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mmr = mask.AddComponent<MeshRenderer>(); mmr.sharedMaterial = mm;
            mmr.lightProbeUsage = LightProbeUsage.Off; mmr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            AssetDatabase.SaveAssets();
            return $"; lake surface {tri.Count / 3} tris, deepest {deepest:0.00} m, mask";
        }

        // ---------------------------------------------------------------- reflection copies (the clue)
        static string BuildReflection(GameObject root)
        {
            var old = root.transform.Find("Lake reflection"); if (old) Object.DestroyImmediate(old.gameObject);
            string matPath = $"{Mats}/StagReflection.mat";
            var sh = Shader.Find("Shirel/Echo/Stag Reflection");
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!m) { m = new Material(sh) { name = "StagReflection" }; AssetDatabase.CreateAsset(m, matPath); }
            m.shader = sh;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Tex}/StagAtlas.png"));
            m.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Tex}/StagAtlasGlow.png"));
            m.SetColor("_Tint", new Color(.58f, .68f, .78f)); m.SetFloat("_TintAmount", .16f); m.SetFloat("_Alpha", .92f);
            m.SetFloat("_WaterY", LakeLevel); m.SetFloat("_FadeDepth", 9f); m.SetFloat("_Bright", .58f);
            m.renderQueue = (int)RenderQueue.Transparent + 1;
            EditorUtility.SetDirty(m);

            var refl = new GameObject("Lake reflection").transform;
            refl.SetParent(root.transform, false);
            refl.localPosition = new Vector3(0, 2 * LakeLevel, 0);
            refl.localScale = new Vector3(1, -1, 1);
            int copies = 0;
            var toRoom = root.transform.worldToLocalMatrix;
            void Copy(MeshFilter mf, string name)
            {
                var mtx = toRoom * mf.transform.localToWorldMatrix;
                var go = new GameObject(name);
                go.transform.SetParent(refl, false);
                go.transform.SetLocalPositionAndRotation(mtx.GetColumn(3), mtx.rotation);
                go.transform.localScale = mtx.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
                r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                copies++;
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Ring upright") || t.name.StartsWith("Ring drum stone") || t.name == "Ring fallen stone").ToArray())
            {
                foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
                {
                    bool isDrum = mf.transform.name == "Drum";
                    if (!isDrum) { Copy(mf, "Reflection " + t.name); continue; }
                    // the drum copy shows the TARGET face, not the current one
                    var ctl = t.GetComponent<StagDrumControl>();
                    int target = DrumTarget[ctl ? ctl.Index : 0];
                    var keep = mf.transform.localRotation;
                    mf.transform.localRotation = Quaternion.Euler(0, StagDrumControl.YawFor(target), 0);
                    Copy(mf, $"Reflection {t.name} drum (target {StagDrums.FaceNames[target]})");
                    mf.transform.localRotation = keep;
                }
            }
            // B8b2: a bold reflection-only badge per drum (1.45 m symbol on a dark carved disc) so the clue reads by SHAPE
            // from the shore, not only by colour. Placed just south of the drum's lake face, then mirrored like the copies.
            int badges = 0;
            foreach (var ctl in root.GetComponentsInChildren<StagDrumControl>(true))
            {
                var drum = ctl.transform.Cast<Transform>().FirstOrDefault(c => c.name == "Drum");
                if (!drum) continue;
                int target = DrumTarget[ctl.Index];
                var mesh = ModelMesh("Stag_Glyph_" + new[] { "Sun", "Moon", "Star" }[target]);
                var at = root.transform.InverseTransformPoint(drum.position) + new Vector3(0, .69f, -1.02f);
                var go = new GameObject($"Reflection badge {"ABC"[ctl.Index]} ({StagDrums.FaceNames[target]})");
                go.transform.SetParent(refl, false);
                go.transform.SetLocalPositionAndRotation(at, Quaternion.identity);
                go.transform.localScale = Vector3.one;   // 1.8 m badge, 1.45 m symbol
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
                r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                badges++;
            }
            var anchor = refl.gameObject.AddComponent<StagReflection>();
            var so = new SerializedObject(anchor);
            so.FindProperty("roomRoot").objectReferenceValue = root.transform;
            so.FindProperty("waterLocalY").floatValue = LakeLevel;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return $"; reflection copies {copies}, badges {badges}";
        }

        /// Target face per drum stone (A, B, C): moon, star, moon. The real drums start on sun.
        public static readonly int[] DrumTarget = { 1, 2, 1 };

        // ---------------------------------------------------------------- puzzle: drums + seal
        static string BuildPuzzle(GameObject root)
        {
            var log = new StringBuilder("; ");
            Folders(PuzzleMeshes);
            var old = root.transform.Find("Drum puzzle"); if (old) Object.DestroyImmediate(old.gameObject);
            foreach (var d in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Drum").ToArray()) Object.DestroyImmediate(d.gameObject);
            foreach (var c in root.GetComponentsInChildren<StagDrumControl>(true).ToArray()) Object.DestroyImmediate(c);

            var atlas = AssetDatabase.LoadAssetAtPath<Material>(MatPath("StagAtlas"));
            var inlayM = Lit("StagSealInlay", new Color(.32f, .36f, .42f), .3f, null, Vector2.one, new Color(.5f, .74f, .84f));   // emission capped (~.84 max channel)
            var relicM = Lit("StagRelic", new Color(.80f, .90f, .98f), .6f, null, Vector2.one, new Color(.48f, .66f, .80f));
            foreach (var mm in new[] { inlayM, relicM }) Normalize(mm);
            AssetDatabase.SaveAssets();

            var puzzle = new GameObject("Drum puzzle").transform;
            puzzle.SetParent(root.transform, false);
            var host = puzzle.gameObject.AddComponent<StagDrums>();
            var drumMesh = ModelMesh("Stag_Drum");
            var controls = new StagDrumControl[3];
            for (int i = 0; i < 3; i++)
            {
                var stone = Find(root, $"Ring drum stone {"ABC"[i]}");
                if (!stone) { log.Append($"MISSING drum stone {"ABC"[i]}; "); continue; }
                var drum = Part("Drum", stone, drumMesh, atlas, new Vector3(0, 1.58f, 0), Quaternion.Euler(0, StagDrumControl.YawFor(0), 0));
                var col = drum.AddComponent<CapsuleCollider>(); col.direction = 1; col.radius = .95f; col.height = 1.38f; col.center = new Vector3(0, .69f, 0);
                var c = stone.gameObject.AddComponent<StagDrumControl>();
                var so = new SerializedObject(c);
                so.FindProperty("host").objectReferenceValue = host;
                so.FindProperty("index").intValue = i;
                so.FindProperty("drum").objectReferenceValue = drum.transform;
                so.FindProperty("drumRenderer").objectReferenceValue = drum.GetComponent<Renderer>();
                so.FindProperty("interactOffset").vector3Value = new Vector3(0, 0, -1.25f);
                so.ApplyModifiedPropertiesWithoutUndo();
                controls[i] = c;
                var p = root.transform.InverseTransformPoint(stone.position);
                log.Append($"drum {"ABC"[i]} at {p.x:0.##},{p.y:0.##},{p.z:0.##}; ");
            }

            // The seal (moves) + inlay + cache crystal + niche light, at the surround's origin. Named "Temple seal" so the
            // temple sweep counts the disc as part of the hidden temple.
            var surround = Find(root, "Temple seal surround");
            var sealRoot = new GameObject("Temple seal").transform;
            sealRoot.SetParent(puzzle, false);
            sealRoot.localPosition = surround ? root.transform.InverseTransformPoint(surround.position) : new Vector3(SealX, 0, SealZ);
            var disc = Part("Temple seal disc", sealRoot, ModelMesh("Stag_Seal"), atlas, new Vector3(-.2f, 1.45f, 0), Quaternion.identity);
            var box = disc.AddComponent<BoxCollider>(); box.size = new Vector3(.34f, 2.3f, 2.3f);
            var inlay = Part("Seal inlay", disc.transform, ModelMesh("Stag_SealInlay"), inlayM, Vector3.zero, Quaternion.identity);
            var relic = Part("Cache crystal", sealRoot, ModelMesh("Stag_Relic"), relicM, new Vector3(-1.0f, .75f, 0), Quaternion.identity);
            relic.transform.localScale = Vector3.one * 1.2f;
            var lgo = new GameObject("Niche light"); lgo.transform.SetParent(sealRoot, false); lgo.transform.localPosition = new Vector3(-.4f, 1.6f, 0);
            var nicheLight = lgo.AddComponent<Light>(); nicheLight.type = LightType.Point; nicheLight.color = new Color(.75f, .9f, 1f); nicheLight.intensity = 2.2f; nicheLight.range = 3.4f; nicheLight.shadows = LightShadows.None;
            log.Append($"seal at {sealRoot.localPosition.x:0.##},{sealRoot.localPosition.y:0.##},{sealRoot.localPosition.z:0.##}; ");

            var hookGo = new GameObject("Reward hook"); hookGo.transform.SetParent(sealRoot, false);
            var hook = hookGo.AddComponent<TempleRoomAction>();
            var hs = new SerializedObject(hook);
            hs.FindProperty("prompt").stringValue = "Seal";
            hs.FindProperty("prerequisite").objectReferenceValue = hook;
            hs.ApplyModifiedPropertiesWithoutUndo();
            var ev = (UnityEngine.Events.UnityEvent)typeof(TempleRoomAction).GetField("onAuthoritativeResolve", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(hook);
            UnityEventTools.AddVoidPersistentListener(ev, host.OnRewardHook);
            EditorUtility.SetDirty(hook);

            var hso = new SerializedObject(host);
            var dp = hso.FindProperty("drums"); dp.arraySize = 3;
            for (int k = 0; k < 3; k++) dp.GetArrayElementAtIndex(k).objectReferenceValue = controls[k];
            var tp = hso.FindProperty("target"); tp.arraySize = 3;
            for (int k = 0; k < 3; k++) tp.GetArrayElementAtIndex(k).intValue = DrumTarget[k];
            hso.FindProperty("reward").objectReferenceValue = hook;
            hso.FindProperty("sealDisc").objectReferenceValue = disc.transform;
            hso.FindProperty("sealRoll").vector3Value = new Vector3(0, 0, 2.7f);
            var rr = hso.FindProperty("revealRenderers"); rr.arraySize = 2;
            rr.GetArrayElementAtIndex(0).objectReferenceValue = inlay.GetComponent<Renderer>();
            rr.GetArrayElementAtIndex(1).objectReferenceValue = relic.GetComponent<Renderer>();
            hso.FindProperty("revealLight").objectReferenceValue = nicheLight;
            hso.ApplyModifiedPropertiesWithoutUndo();
            return log.ToString();
        }

        /// v02 Autumn method: one smooth watertight superellipse bowl replaces the flat Studio sky panels (no crease line),
        /// inset inside the shell walls' inner faces, door gap = the 3 x 4 m doorway only, cap closed with a centre fan.
        static string BuildSkyBowl(GameObject root)
        {
            var panels = root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Sky projection")).ToArray();
            var prior = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Sky bowl");
            if (panels.Length == 0 && !prior) return "; sky bowl: no panels";
            var src = panels.Length > 0 ? panels[0] : prior;
            var mat = src.GetComponentInChildren<Renderer>(true)?.sharedMaterial;
            var parent = src.parent;
            foreach (var p in panels) Object.DestroyImmediate(p.gameObject);
            foreach (var o in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Sky bowl").ToArray()) Object.DestroyImmediate(o.gameObject);
            const float A = HalfW - .55f, B = HalfD - .55f, N = 10f, Wall = 19f, R = 5f, Bottom = -1.5f;   // squarer + higher cap: the corner orbit cameras stay inside
            float capH = CapY - Wall;
            var angs = Enumerable.Range(0, 240).Select(i => i / 240f * Mathf.PI * 2).ToList();
            foreach (float dz in new[] { B, -B }) foreach (float dx in new[] { 1.5f, -1.5f }) { float a = Mathf.Atan2(dz, dx); angs.Add(a < 0 ? a + Mathf.PI * 2 : a); }
            angs.Sort();
            int Seg = angs.Count;
            var rings = new List<(float inset, float y)>();
            foreach (float y in new[] { Bottom, 0f, 1.4f, 2.7f, 4.0f, 5.5f, 7f, 8.5f, 10f, 11.75f, 13.5f, 15.5f, 17.3f, Wall }) rings.Add((0, y));
            for (int k = 1; k <= 12; k++) { float th = k / 12f * Mathf.PI / 2; rings.Add((R * (1 - Mathf.Cos(th)), Wall + capH * Mathf.Sin(th))); }
            for (int k = 1; k <= 5; k++) { float f = k / 6f; rings.Add((R + (B - R) * f, CapY)); }
            var v = new List<Vector3>();
            foreach (var (inset, y) in rings)
                for (int i = 0; i < Seg; i++)
                {
                    float ang = angs[i], c = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                    float ax = Mathf.Max(.01f, A - inset), az = Mathf.Max(.01f, B - inset);
                    float r = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(c) / ax, N) + Mathf.Pow(Mathf.Abs(sn) / az, N), 1f / N);
                    v.Add(new Vector3(c * r, y, sn * r));
                }
            var tris = new List<int>(); int gaps = 0;
            for (int r = 0; r < rings.Count - 1; r++)
                for (int i = 0; i < Seg; i++)
                {
                    int a0 = r * Seg + i, a1 = r * Seg + (i + 1) % Seg, b0 = a0 + Seg, b1 = a1 + Seg;
                    var mid = (v[a0] + v[a1] + v[b0] + v[b1]) / 4;
                    if (Mathf.Abs(mid.x) < 1.5f && Mathf.Abs(mid.z) > 30f && mid.y < 4.0f) { gaps++; continue; }
                    tris.AddRange(new[] { a0, b0, a1, a1, b0, b1 });
                }
            int centre = v.Count, last = (rings.Count - 1) * Seg;
            v.Add(new Vector3(0, CapY, 0));
            for (int i = 0; i < Seg; i++) tris.AddRange(new[] { last + i, centre, last + (i + 1) % Seg });
            var mesh = new Mesh { name = "StagSkyBowl", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals();
            if (mesh.normals[0].x > 0) { tris.Reverse(); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); }
            mesh.RecalculateBounds();
            var edgeUse = new Dictionary<long, int>();
            for (int i = 0; i < tris.Count; i += 3)
                for (int e = 0; e < 3; e++)
                {
                    int p0 = tris[i + e], p1 = tris[i + (e + 1) % 3];
                    long key = (long)Mathf.Min(p0, p1) << 32 | (uint)Mathf.Max(p0, p1);
                    edgeUse[key] = edgeUse.GetValueOrDefault(key) + 1;
                }
            int stray = edgeUse.Count(kv =>
            {
                if (kv.Value != 1) return false;
                var p0 = v[(int)(kv.Key >> 32)]; var p1 = v[(int)(kv.Key & 0xffffffff)];
                bool bottom = p0.y <= Bottom + .01f && p1.y <= Bottom + .01f;
                bool door = Mathf.Abs(p0.z) > 30 && Mathf.Abs(p1.z) > 30 && Mathf.Abs(p0.x) <= 1.51f && Mathf.Abs(p1.x) <= 1.51f && p0.y <= 4.01f && p1.y <= 4.01f;
                return !bottom && !door;
            });
            Folders(PuzzleMeshes);
            string path = $"{PuzzleMeshes}/StagSkyBowl.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved)
            {   // Mesh API copy (CopySerialized leaves the GPU mesh stale)
                saved.Clear(); saved.indexFormat = IndexFormat.UInt32; saved.SetVertices(v); saved.SetTriangles(tris, 0); saved.RecalculateNormals(); saved.RecalculateBounds();
                EditorUtility.SetDirty(saved); mesh = saved;
            }
            else AssetDatabase.CreateAsset(mesh, path);
            var go = new GameObject("Sky bowl");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            return $"sky bowl {v.Count} verts {tris.Count / 3} tris (replaced {panels.Length} panels, {gaps} door-gap quads, stray open edges {stray})";
        }
    }
}
