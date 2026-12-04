using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Shirel.EchoRealms.Baking;
using Shirel.EchoRealms.Geometry;
using Shirel.EchoRealms.Validation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Shirel.EchoRealms.Grotto
{
    /// B7a Crystal Grotto foundation (Echo room 2). Writes the bake sources (height field, pool spline, fitted cave hull),
    /// the URP Lit materials and the GrottoLook profile, and a Studio job `crystal_grotto` + build request. The Studio
    /// builds, binds and validates the candidate; PostBuild then puts every room renderer on Light Layer 4 and clamps the
    /// crystal lights inside the footprint. Grotto coords: X east, Z north, y=0 at both sockets; bake = grotto + (27.5,0,32.5).
    /// Hull constants must match Art/.../CrystalGrotto/Meshes/grotto_art.py (Blender ribs are fitted to the same hull).
    public static partial class CrystalGrottoBuilder
    {
        public const string Job = "crystal_grotto";
        public const string Sources = "Assets/_Game/Rooms/StudioDrafts/CrystalGrotto/Greybox";
        public const string Art = "Assets/_Game/Art/Environment/EchoRealms/CrystalGrotto";
        public const string Meshes = Art + "/Meshes";
        public const string Mats = Art + "/Materials";
        public const string Tex = Art + "/Textures";
        public const string Profile = Sources + "/GrottoLook.asset";
        public const string Evidence = "Docs/Hub/EchoRealms/evidence/B7a";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly Vector3 Bake = new(27.5f, 0, 32.5f);

        // Hull (shared with grotto_art.py)
        public const float A = 26.4f, B = 31.4f, N = 3.2f, WallTop = 9f, VaultRise = 10.6f, HullBottom = -2.9f;
        public const float PoolLevel = -.9f, PoolDepth = .26f;
        public static readonly float[] RibZ = { -16f, 5f, 26f };
        public const uint RoomLayer = 1u << 4;

        static float SS(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        public static float Q(float x, float z) => Mathf.Pow(Mathf.Pow(Mathf.Abs(x / A), N) + Mathf.Pow(Mathf.Abs(z / B), N), 1 / N);

        /// Raw cave floor before paths, pool and collars (grotto coords).
        public static float Source(float x, float z)
        {
            float q = Q(x, z);
            float y = .1f + .28f * (Mathf.PerlinNoise(x * .13f + 40, z * .13f + 11) - .5f);
            float d = Mathf.Sqrt(Sq((x + 5.5f) / 8f) + Sq((z - 2f) / 12.5f));
            y = Mathf.Lerp(y, -.75f, 1 - SS(.55f, 1f, d));                                    // pool dish
            y += 1.3f * SS(8, 12, x) * SS(-25, -21, z) * (1 - SS(10, 14, z));                    // east crystal shelf
            float doorKeep = 1 - (1 - SS(4, 8, Mathf.Abs(x))) * SS(21, 25, Mathf.Abs(z));
            y += 2.2f * SS(.86f, .985f, q) * doorKeep * BayKeep(x, z);                           // scree apron
            if (q > .99f) y += (q - .99f) * 180f;                                                // no legal foot outside the hull
            return Mathf.Min(y, 21.8f);
        }
        static float Sq(float v) => v * v;
        /// 0 inside the seam bay (west wall, z 11..27), 1 elsewhere: no apron, no wall noise.
        static float BayKeep(float x, float z) => 1 - (1 - SS(-19, -15, x)) * SS(10, 12, z) * (1 - SS(26, 28, z));
        static float DoorKeep(float x, float z) => Mathf.Lerp(1, SS(7.5f, 12, Mathf.Abs(x)), SS(18, 24, Mathf.Abs(z)));

        // ---------------------------------------------------------------- routes (grotto x, z)
        static readonly Vector2[] Main =
        {
            new(0,-30.5f), new(0,-28), new(1.5f,-23), new(4,-17), new(6,-10), new(3.5f,-3), new(3.5f,5),
            new(4.5f,11), new(2.5f,17), new(1,23), new(0,28), new(0,30.5f)
        };
        static readonly Vector2[] Reveal = { new(4.5f,11), new(0,13.8f), new(-8,15.7f), new(-14,18.6f), new(-17.5f,22.8f), new(-21.3f,22.6f), new(-22.4f,19.3f) };
        static readonly Vector2[] SpurA = { new(6,-10), new(9,-11.3f), new(11.5f,-12.5f) };
        static readonly Vector2[] SpurC = { new(2.5f,17), new(4.6f,19.3f), new(6.5f,21.2f) };
        public static readonly Vector2 ReserveA = new(11.5f, -12.5f), ReserveB = new(-9f, 15.9f), ReserveC = new(6.5f, 21.2f);
        // First dry ground on the east shore (~-0.75, above level -0.9): the water check walks a straight y-line from the
        // pool centre and needs ground within +-0.39 m of it, so an exit up on the path (+0.07) fails over the flat bed.
        static readonly Vector2[] PoolExits = { new(-0.5f, -0.15f), new(-0.5f, 4.15f) };
        static readonly Vector4[] Pool = { new(-5.5f,0,-7,2.5f), new(-5.5f,0,-3,4.2f), new(-5.6f,0,2,5f), new(-5.4f,0,7,4.4f), new(-5.5f,0,11,2.6f) };

        static Vector3 K(Vector2 p) => new(p.x, Source(p.x, p.y), p.y);
        static Vector3[] ToBake(IEnumerable<Vector3> pts) => pts.Select(p => p + Bake).ToArray();

        const string Brief = "B7a Crystal Grotto foundation: an ordinary temple door opens onto a natural cave vault (55 x 65 m) with a " +
            "turquoise pool, damp layered strata walls, three rock ribs and glowing crystal clusters that are the only light. A squared " +
            "masonry seam hides in a bay behind a crystal curtain on the west wall. Three resonance spots are reserved for B7b. " +
            "No creatures, statues or mechanisms.";

        [MenuItem("Tools/Reliquary/Echo B7a/Write Grotto sources and v01 request")]
        static void Menu() => Debug.Log(Prepare("v01"));

        // ---------------------------------------------------------------- entry point
        public static string Prepare(string version)
        {
            Folders(Sources); Folders(Mats); Folders(Tex); Directory.CreateDirectory(Evidence);
            var log = new StringBuilder();
            log.Append(PrepareModels());
            var m = Materials();
            ProfileAsset();

            var plan = ScriptableObject.CreateInstance<EchoBakePlan>();
            plan.name = "GrottoPlan";
            plan.seed = 1207;
            plan.size = new Vector2(55, 65);
            plan.sampleSpacing = .5f;
            plan.quadsPerTile = 80;
            plan.elevation = new Vector2(-3, 21.8f);
            plan.heightSource = HeightTexture(plan.elevation);
            plan.groundMaterial = m["Floor"]; plan.pathMaterial = m["Path"]; plan.bankMaterial = m["Bank"];
            plan.paths = new[]
            {
                PathOf(Main.Select(K).ToArray(), 1.3f, 2.5f,
                    new EchoSocketCollar { floor = Bake + new Vector3(0, 0, -32.5f), yaw = 0, halfSize = new Vector2(2.6f, 5.5f), blend = 2 },
                    new EchoSocketCollar { floor = Bake + new Vector3(0, 0, 32.5f), yaw = 180, halfSize = new Vector2(2.6f, 5.5f), blend = 2 }),
                PathOf(Reveal.Select(K).ToArray(), 1.1f, 2f),
                PathOf(SpurA.Select(K).ToArray(), 1.2f, 2f),
                PathOf(SpurC.Select(K).ToArray(), 1.2f, 2f),
            };
            plan.waters = new[] { new EchoWater { spline = PoolPrefab(), material = m["Water"], depth = PoolDepth, bankBlend = 2.5f, endBlend = 2.5f, noScatterMargin = 1 } };
            plan.scatter = Array.Empty<EchoScatterRule>();
            plan.fitted = new[] { new EchoFittedPiece { prefab = HullPrefab(m["Strata"]), position = Bake, euler = Vector3.zero } };
            string planPath = Sources + "/GrottoPlan.asset";
            var existing = AssetDatabase.LoadAssetAtPath<EchoBakePlan>(planPath);
            if (existing) { EditorUtility.CopySerialized(plan, existing); EditorUtility.SetDirty(existing); Object.DestroyImmediate(plan); plan = existing; }
            else AssetDatabase.CreateAsset(plan, planPath);
            AssetDatabase.SaveAssets();

            var field = new EchoBakeField(plan);
            float H(float x, float z) => Height(field, x, z);
            float minH = float.MaxValue, maxH = float.MinValue;
            for (int i = 0; i < (field.X + 1) * (field.Z + 1); i++) { float y = field.Vertex(i).y; minH = Mathf.Min(minH, y); maxH = Mathf.Max(maxH, y); }
            log.AppendLine($"Terrain height range {F(minH)} .. {F(maxH)} m");

            var pieces = new List<RoomStudioTools.Piece>();
            Pieces(pieces, H, m, log);
            var studio = StudioPlan(planPath, pieces, H);
            string jobDir = Path.Combine("Library/RoomStudio", Job);
            Directory.CreateDirectory(jobDir);
            var jobPath = Path.Combine(jobDir, "job.json");
            var job = File.Exists(jobPath) ? JsonUtility.FromJson<RoomStudioWindow.Job>(File.ReadAllText(jobPath)) : new RoomStudioWindow.Job();
            job.brief = Brief;
            job.roomKind = RoomStudioKind.NaturalCavern;
            job.echoProfile = Profile;
            job.themeLevel = 1;
            job.stage = version + " requested";
            job.revisionBudget = 2;
            job.lastVersion = Mathf.Max(job.lastVersion, int.Parse(version.Substring(1), Inv));
            File.WriteAllText(jobPath, JsonUtility.ToJson(job, true));
            File.WriteAllText(Path.Combine(jobDir, version + "-plan.json"), JsonUtility.ToJson(studio, true));
            File.WriteAllText(Evidence + "/grotto_plan.json", JsonUtility.ToJson(studio, true));
            var request = new RoomStudioTools.Request { op = "build", version = version, brief = Brief, themeLevel = 1, plan = studio, name = "CrystalGrotto" };
            File.WriteAllText(Path.Combine(jobDir, version + "-build.request.json"), JsonUtility.ToJson(request, true));
            log.AppendLine($"Wrote {planPath}, hull prefab, {pieces.Count} Studio pieces, job + {version} build request.");
            return log.ToString();
        }

        // ---------------------------------------------------------------- models and materials
        /// Blender FBX: axis conversion baked (identity root), no imported materials, readable for colliders.
        public static string PrepareModels()
        {
            var log = new StringBuilder();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Meshes }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not ModelImporter mi) continue;
                bool dirty = false;
                if (!mi.bakeAxisConversion) { mi.bakeAxisConversion = true; dirty = true; }
                if (!mi.isReadable) { mi.isReadable = true; dirty = true; }
                if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
                if (mi.importAnimation) { mi.importAnimation = false; dirty = true; }
                if (mi.globalScale != 1 || !mi.useFileScale) { mi.globalScale = 1; mi.useFileScale = true; dirty = true; }
                if (dirty) { mi.SaveAndReimport(); log.AppendLine("reimported " + path); }
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var b = new Bounds(); bool first = true;
                foreach (var r in go.GetComponentsInChildren<MeshFilter>())
                    foreach (var v in r.sharedMesh.vertices)
                    {
                        var w = go.transform.InverseTransformPoint(r.transform.TransformPoint(v));
                        if (first) { b = new Bounds(w, Vector3.zero); first = false; } else b.Encapsulate(w);
                    }
                log.AppendLine($"{Path.GetFileNameWithoutExtension(path)} rootRot={go.transform.localEulerAngles} scale={go.transform.localScale} bounds min={V(b.min)} max={V(b.max)}");
            }
            return log.ToString();
        }

        static Dictionary<string, Material> Materials()
        {
            var strataTex = Texture("StrataAlbedo", 256, 512, StrataPixel);
            var floorTex = Texture("FloorNoise", 256, 256, FloorPixel);
            var d = new Dictionary<string, Material>
            {
                ["Strata"] = Lit("GrottoStrata", new Color(.95f, .95f, .95f), .36f, strataTex, Vector2.one),
                ["Floor"] = Lit("GrottoFloor", new Color(.42f, .4f, .38f), .3f, floorTex, new Vector2(55 / 6f, 65 / 6f)),
                ["Path"] = Lit("GrottoPath", new Color(.56f, .53f, .48f), .22f, floorTex, new Vector2(55 / 4f, 65 / 4f)),
                ["Bank"] = Lit("GrottoBank", new Color(.5f, .72f, .68f), .55f, floorTex, new Vector2(55 / 5f, 65 / 5f)),
                ["Ashlar"] = Lit("GrottoAshlar", new Color(.74f, .67f, .55f), .14f, floorTex, new Vector2(.5f, .5f)),
                ["Crystal"] = Lit("GrottoCrystal", new Color(.32f, .86f, .86f), .86f, null, Vector2.one, new Color(.22f, 1.05f, 1f) * 1.7f),
                ["CrystalViolet"] = Lit("GrottoCrystalViolet", new Color(.62f, .52f, .92f), .86f, null, Vector2.one, new Color(.62f, .42f, 1.2f) * 1.5f),
            };
            d["Water"] = WaterMaterial();
            AssetDatabase.SaveAssets();
            return d;
        }

        static Material Lit(string name, Color color, float smooth, Texture2D tex, Vector2 tiling, Color? emission = null)
        {
            string path = $"{Mats}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("Universal Render Pipeline/Lit");
            m.enableInstancing = true;
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0);
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", tiling);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else { m.DisableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material WaterMaterial()
        {
            var m = Lit("GrottoWater", new Color(.12f, .78f, .74f, .62f), .95f, null, Vector2.one, new Color(.02f, .16f, .15f));
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);
            return m;
        }

        // Tileable value noise (period in cells).
        static float Hash(int x, int y, int s) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 2147483647); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
        static float TileNoise(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period; int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float tx = x - x0, ty = y - y0; tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty);
            int W(int a) => ((a % period) + period) % period;
            float a00 = Hash(W(x0), W(y0), seed), a10 = Hash(W(x0 + 1), W(y0), seed), a01 = Hash(W(x0), W(y0 + 1), seed), a11 = Hash(W(x0 + 1), W(y0 + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(a00, a10, tx), Mathf.Lerp(a01, a11, tx), ty);
        }
        static float Fbm(float u, float v, int seed) => .5f * TileNoise(u, v, 8, seed) + .3f * TileNoise(u, v, 16, seed + 1) + .2f * TileNoise(u, v, 32, seed + 2);

        static readonly Color[] StrataPalette =
        {
            new(.24f,.23f,.24f), new(.34f,.29f,.24f), new(.42f,.37f,.3f), new(.3f,.3f,.31f), new(.2f,.21f,.23f), new(.38f,.33f,.27f)
        };
        // v covers 8 m of height: layers of 0.35..1.1 m with thin pale partings; damp vertical streaks darken.
        static Color StrataPixel(float u, float v)
        {
            var rng = new System.Random(77);
            float y = 0; int layer = 0; float top = 0;
            var tops = new List<float>();
            while (y < 1) { y += (.35f + .75f * (float)rng.NextDouble()) / 8f; tops.Add(Mathf.Min(1, y)); }
            for (layer = 0; layer < tops.Count && v > tops[layer]; layer++) { }
            top = tops[Mathf.Min(layer, tops.Count - 1)];
            var c = StrataPalette[layer % StrataPalette.Length];
            float wobble = (TileNoise(u, v, 16, 5) - .5f) * .012f;
            if (Mathf.Abs(v - top + wobble) < .006f) c = new Color(.55f, .52f, .46f);
            float grain = Fbm(u * 2, v, 9);
            float streak = Mathf.Pow(TileNoise(u, 0, 32, 13), 3) * (.6f + .4f * TileNoise(u, v, 4, 17));
            c *= .78f + .4f * grain;
            c *= 1 - .45f * streak;
            c.a = 1;
            return c;
        }
        static Color FloorPixel(float u, float v)
        {
            float n = Fbm(u, v, 21), pebble = TileNoise(u, v, 64, 31);
            float g = .75f + .35f * n + (pebble > .82f ? .12f : 0);
            return new Color(g, g * .98f, g * .95f, 1);
        }

        static Texture2D Texture(string name, int w, int h, Func<float, float, Color> pixel)
        {
            string path = $"{Tex}/{name}.png";
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = pixel((x + .5f) / w, (y + .5f) / h);
            t.SetPixels(px); t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is TextureImporter ti && (ti.wrapMode != TextureWrapMode.Repeat || ti.maxTextureSize != 512))
            { ti.wrapMode = TextureWrapMode.Repeat; ti.maxTextureSize = 512; ti.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void ProfileAsset()
        {
            var p = AssetDatabase.LoadAssetAtPath<EchoRealmProfile>(Profile);
            if (!p) { p = ScriptableObject.CreateInstance<EchoRealmProfile>(); AssetDatabase.CreateAsset(p, Profile); }
            var so = new SerializedObject(p);
            so.FindProperty("cameraSky").objectReferenceValue = null;   // enclosed cave: no sky material, nothing to pop
            so.FindProperty("overrideAmbient").boolValue = true;
            so.FindProperty("ambientSky").colorValue = new Color(.07f, .11f, .12f);
            so.FindProperty("ambientEquator").colorValue = new Color(.05f, .075f, .08f);
            so.FindProperty("ambientGround").colorValue = new Color(.03f, .04f, .04f);
            so.FindProperty("overrideFog").boolValue = false;
            so.FindProperty("fadeSeconds").floatValue = .8f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
        }

        // ---------------------------------------------------------------- bake sources
        static Texture2D HeightTexture(Vector2 elevation)
        {
            const int w = 111, h = 131;
            var pixels = new Color[w * h];
            for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                float gx = (x + .5f) / w * 55 - 27.5f, gz = (z + .5f) / h * 65 - 32.5f;
                float v = Mathf.InverseLerp(elevation.x, elevation.y, Source(gx, gz));
                pixels[z * w + x] = new Color(v, v, v, 1);
            }
            string path = Sources + "/GrottoHeight.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!tex)
            {
                tex = new Texture2D(w, h, TextureFormat.RGBAFloat, false, true) { name = "GrottoHeight", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                AssetDatabase.CreateAsset(tex, path);
            }
            else if (tex.width != w || tex.height != h || tex.format != TextureFormat.RGBAFloat)
                throw new InvalidOperationException("Delete the old " + path + " first (size or format changed).");
            tex.SetPixels(pixels);
            tex.Apply();
            EditorUtility.SetDirty(tex);
            return tex;
        }

        static EchoPath PathOf(Vector3[] knots, float halfWidth, float blend, params EchoSocketCollar[] collars) => new()
        {
            knots = ToBake(knots), halfWidth = halfWidth, gradeBlend = blend, noScatterMargin = 1, maxSlope = 25,
            collars = collars ?? Array.Empty<EchoSocketCollar>()
        };

        static WaterSplineData PoolPrefab()
        {
            var root = new GameObject("Grotto pool declaration");
            var spline = root.AddComponent<WaterSplineData>();
            foreach (var k in Pool)
            {
                var p = new Vector3(k.x, PoolLevel, k.z) + Bake;
                spline.AddPoint(new WaterSplinePoint(p - Vector3.up * PoolDepth, Vector3.up, k.w, k.w, PoolDepth));
            }
            return SavePrefab(root, Sources + "/GrottoPool.prefab").GetComponent<WaterSplineData>();
        }

        static float Height(EchoBakeField f, float gx, float gz)
        {
            float bx = Mathf.Clamp((gx + 27.5f) / f.Step, 0, f.X - .001f), bz = Mathf.Clamp((gz + 32.5f) / f.Step, 0, f.Z - .001f);
            int ix = (int)bx, iz = (int)bz;
            float tx = bx - ix, tz = bz - iz;
            float a = f.Vertex(ix, iz).y, b = f.Vertex(ix + 1, iz).y, c = f.Vertex(ix, iz + 1).y, d = f.Vertex(ix + 1, iz + 1).y;
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), tz);
        }

        // ---------------------------------------------------------------- cave hull
        /// Inward wall displacement in metres (0..1.2): broad noise plus horizontal strata recesses; off at doors and in the bay.
        static float Inward(float x, float y, float z, float qv)
        {
            float n = .5f * (Mathf.PerlinNoise(x * .11f + 3, y * .13f + 7) + Mathf.PerlinNoise(z * .11f + 17, y * .13f + 5));
            n = Mathf.Clamp01((n - .3f) / .55f) * .75f;
            int layer = Mathf.FloorToInt((y + 2.9f) / .9f);
            float recess = .38f * Hash(layer, 3, 41) * (.55f + .45f * Mathf.PerlinNoise(x * .05f + layer, z * .05f));
            float d = Mathf.Clamp(n + recess, 0, 1.2f) * DoorKeep(x, z) * BayKeep(x, z);
            return d * qv * qv;
        }
        public static float VaultY(float x, float z) { float q = Q(x, z); return q >= 1 ? WallTop : WallTop + VaultRise * Mathf.Sqrt(1 - q * q); }

        static GameObject HullPrefab(Material strata)
        {
            const int M = 360, sectors = 8;
            var ys = new List<float>(); var qs = new List<float>();
            for (float y = HullBottom; y < WallTop - .01f; y += .35f) { ys.Add(y); qs.Add(1); }
            const int vaultRings = 26;
            for (int k = 0; k <= vaultRings; k++) { float phi = Mathf.PI / 2 * k / vaultRings; ys.Add(WallTop + VaultRise * Mathf.Sin(phi)); qs.Add(k == vaultRings ? 0 : Mathf.Cos(phi)); }
            int R = ys.Count;
            var pos = new Vector3[R, M + 1]; var uv = new Vector2[R, M + 1]; var nrm = new Vector3[R, M + 1];
            var plan = new Vector2[M + 1]; var arc = new float[M + 1];
            for (int j = 0; j <= M; j++)
            {
                float t = 2 * Mathf.PI * (j % M) / M, c = Mathf.Cos(t), s = Mathf.Sin(t);
                plan[j] = new Vector2(A * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2 / N), B * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 2 / N));
                arc[j] = j == 0 ? 0 : arc[j - 1] + Vector2.Distance(plan[j], plan[j - 1]);
            }
            for (int i = 0; i < R; i++)
            for (int j = 0; j <= M; j++)
            {
                var p = plan[j] * qs[i];
                float len = p.magnitude;
                float d = len > .01f ? Inward(p.x, ys[i], p.y, qs[i]) : 0;
                if (len > .01f) p *= 1 - Mathf.Min(d, len * .5f) / len;
                pos[i, j] = new Vector3(p.x, ys[i], p.y);
                uv[i, j] = new Vector2(arc[j] / 8f, ys[i] / 8f);
            }
            for (int j = 0; j < R; j++) pos[j, M] = pos[j, 0];
            // Faces: wound to face the cave (towards a point inside), hole at each door, area-weighted normals on the full grid.
            var keep = new bool[R - 1, M]; var flip = new bool[R - 1, M];
            var inside = new Vector3(0, 4, 0);
            for (int i = 0; i < R - 1; i++)
            for (int j = 0; j < M; j++)
            {
                var ctr = (pos[i, j] + pos[i + 1, j] + pos[i, j + 1] + pos[i + 1, j + 1]) * .25f;
                bool hole = Mathf.Abs(ctr.x) < 3.2f && ctr.y < 5.5f && Mathf.Abs(ctr.z) > 28f;
                var n = Vector3.Cross(pos[i + 1, j] - pos[i, j], pos[i, j + 1] - pos[i, j]) + Vector3.Cross(pos[i, j + 1] - pos[i + 1, j + 1], pos[i + 1, j] - pos[i + 1, j + 1]);
                keep[i, j] = !hole;
                flip[i, j] = Vector3.Dot(n, inside - ctr) < 0;
                if (flip[i, j]) n = -n;
                nrm[i, j] += n; nrm[i + 1, j] += n; nrm[i, j + 1] += n; nrm[i + 1, j + 1] += n;
            }
            for (int i = 0; i < R; i++) { var sum = nrm[i, 0] + nrm[i, M]; nrm[i, 0] = nrm[i, M] = sum; }

            var root = new GameObject("Grotto hull");
            int per = M / sectors;
            for (int s = 0; s < sectors; s++)
            {
                int j0 = s * per, j1 = j0 + per, cols = per + 1;
                var v = new List<Vector3>(); var u = new List<Vector2>(); var nn = new List<Vector3>(); var tri = new List<int>();
                for (int i = 0; i < R; i++) for (int j = j0; j <= j1; j++) { v.Add(pos[i, j]); u.Add(uv[i, j]); nn.Add(nrm[i, j].sqrMagnitude > 0 ? nrm[i, j].normalized : Vector3.up); }
                for (int i = 0; i < R - 1; i++)
                for (int j = j0; j < j1; j++)
                {
                    if (!keep[i, j]) continue;
                    int a = i * cols + (j - j0), b = a + 1, c = a + cols, d = c + 1;
                    // Cross(p10 - p00, p01 - p00): a -> c -> b; flipped when it faces away from the cave.
                    if (!flip[i, j]) { tri.AddRange(new[] { a, c, b, b, c, d }); }
                    else { tri.AddRange(new[] { a, b, c, b, d, c }); }
                }
                var mesh = SaveMesh($"GrottoHull_S{s}", v, u, nn, tri);
                var go = new GameObject($"Hull sector {s}");
                go.transform.SetParent(root.transform, false);
                go.isStatic = true;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = strata;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.renderingLayerMask = RoomLayer;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                // Sun blocker: the cave renders on Light Layer 4 only, so this shadow-only twin (Default layer) keeps the
                // Lobby sun off players inside the cave.
                var sh = new GameObject($"Hull shadow {s}");
                sh.transform.SetParent(go.transform, false);
                sh.isStatic = true;
                sh.AddComponent<MeshFilter>().sharedMesh = mesh;
                var sr = sh.AddComponent<MeshRenderer>();
                sr.sharedMaterial = strata;
                sr.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                sr.renderingLayerMask = 1;
            }
            AssetDatabase.SaveAssets();
            return SavePrefab(root, Sources + "/GrottoHull.prefab");
        }

        static Mesh SaveMesh(string name, List<Vector3> v, List<Vector2> uv, List<Vector3> n, List<int> tri)
        {
            string path = $"{Sources}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh = !mesh;
            if (fresh) mesh = new Mesh { name = name };
            mesh.Clear();
            mesh.indexFormat = v.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetNormals(n); mesh.SetTriangles(tri, 0);
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            if (fresh) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // ---------------------------------------------------------------- Studio pieces
        static string Model(string n) => $"{Meshes}/{n}.fbx";
        static string MatPath(string n) => $"{Mats}/{n}.mat";

        static RoomStudioTools.Piece Block(string name, Vector3 position, float yaw, Vector3 size, string material) => new()
            { kind = "block", name = name, position = position, rotation = new Vector3(0, yaw, 0), size = size, material = material, collision = true };
        static RoomStudioTools.Piece Prefab(string name, string model, Vector3 position, Vector3 rot, Vector3 scale, string material) => new()
            { kind = "prefab", name = name, asset = Model(model), position = position, rotation = rot, size = scale, material = material, collision = true };
        static RoomStudioTools.Piece Point(string name, Vector3 position, Color color, float intensity, float range) => new()
            { kind = "point", name = name, position = position, color = color, intensity = intensity, range = range };

        static void Pieces(List<RoomStudioTools.Piece> pieces, Func<float, float, float> H, Dictionary<string, Material> m, StringBuilder log)
        {
            string strata = MatPath("GrottoStrata"), crystal = MatPath("GrottoCrystal"), violet = MatPath("GrottoCrystalViolet"), ashlar = MatPath("GrottoAshlar");
            var cyan = new Color(.36f, .95f, 1f); var teal = new Color(.3f, .92f, .78f); var lilac = new Color(.66f, .52f, 1f);
            var rng = new System.Random(1207);
            float Yaw() => (float)rng.NextDouble() * 360f;
            float Ground(float x, float z, float r)
            {
                float lo = H(x, z);
                for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4; lo = Mathf.Min(lo, H(x + Mathf.Cos(a) * r, z + Mathf.Sin(a) * r)); }
                return lo;
            }

            // Doorways: a short rock passage per socket leaves exactly the generated 2.845 x 3.92 opening; the hull hole
            // (|x| < 3.2, y < 5.5) is hidden inside it.
            foreach (var (tag, sz) in new[] { ("S", -1f), ("N", 1f) })
            {
                float zc = sz * 31.75f;
                pieces.Add(Block($"Door rock west {tag}", new Vector3(-2.61125f, 2.7f, zc), 0, new Vector3(2.3775f, 7.4f, 1.5f), strata));
                pieces.Add(Block($"Door rock east {tag}", new Vector3(2.61125f, 2.7f, zc), 0, new Vector3(2.3775f, 7.4f, 1.5f), strata));
                pieces.Add(Block($"Door rock head {tag}", new Vector3(0, 5.16f, zc), 0, new Vector3(2.845f, 2.48f, 1.5f), strata));
                foreach (var sx in new[] { -1f, 1f })
                {
                    float x = sx * 4.6f, z = sz * 29.4f;
                    pieces.Add(Prefab($"Strata door boulder {tag}{(sx < 0 ? "W" : "E")}", "Strata_Boulder", new Vector3(x, Ground(x, z, 1.2f), z),
                        new Vector3(0, sx * 20 + (sz > 0 ? 180 : 0), 0), new Vector3(.62f, .9f, .62f), strata));
                }
            }

            // Vault ribs (Blender, fitted to this hull at RibZ).
            string[] ribs = { "Vault_Rib_S", "Vault_Rib_M", "Vault_Rib_N" };
            for (int i = 0; i < 3; i++) pieces.Add(Prefab($"Vault rib {"SMN"[i]}", ribs[i], new Vector3(0, 0, RibZ[i]), Vector3.zero, Vector3.one, strata));

            // Strata rocks along the walls and the seam bay.
            var rocks = new (string model, float x, float z, float s)[]
            {
                ("Strata_Cheek", -22.0f, 13.4f, 1f), ("Strata_Boulder", -21.5f, -18f, 1f), ("Strata_Boulder", 22.5f, 18f, 1.1f),
                ("Strata_Boulder", -8f, -27.5f, .9f), ("Strata_Boulder", 10f, 27.5f, .9f), ("Strata_Cheek", 22.8f, -22f, .9f),
                ("Strata_Shelf", 12.6f, -4f, .9f), ("Strata_Shelf", -14.6f, 7f, .8f), ("Strata_Boulder", -18f, 27.5f, .8f),
                ("Strata_Cheek", 23.5f, 4f, .85f), ("Strata_Shelf", -12f, -22f, .9f),
            };
            int ri = 0;
            foreach (var r in rocks)
            {
                float yaw = r.model == "Strata_Cheek" && r.x < -20 ? 0 : Yaw();
                pieces.Add(Prefab($"Strata rock {++ri:D2}", r.model, new Vector3(r.x, Ground(r.x, r.z, 1.5f * r.s), r.z), new Vector3(0, yaw, 0), Vector3.one * r.s, strata));
            }

            // Crystal clusters (the light sources).
            var floor = new (string model, float x, float z, float s, bool v)[]
            {
                ("Crystal_Spire", 15f, -15f, 1.15f, false), ("Crystal_Spire", 17f, 3f, 1f, false), ("Crystal_Spire", -15f, -20f, .95f, true),
                ("Crystal_Fan", -12f, -8.5f, 1.1f, false), ("Crystal_Fan", 9.5f, 14f, 1f, false), ("Crystal_Fan", -14f, 26f, 1f, false),
                ("Crystal_Fan", 18f, -25f, 1.1f, false), ("Crystal_Fan", -20.5f, -5f, 1.2f, false), ("Crystal_Fan", 7f, -26.5f, .9f, false),
                ("Crystal_Fan", 20f, 12f, .9f, true),
                ("Crystal_Small", -11f, -2f, 1f, false), ("Crystal_Small", -11.5f, 6f, 1.2f, false), ("Crystal_Small", -9f, -7.5f, .9f, false),
                ("Crystal_Small", -1.5f, 9.3f, .8f, false), ("Crystal_Small", -6f, 11.6f, 1f, false), ("Crystal_Small", 9f, -4.5f, 1f, false),
                ("Crystal_Small", -3.5f, -20f, 1.1f, false), ("Crystal_Small", -8f, 22.5f, 1f, true), ("Crystal_Small", 14.5f, -27f, 1f, false),
                ("Crystal_Small", -18f, -13f, 1.2f, false), ("Crystal_Small", 13f, 9f, 1f, false), ("Crystal_Small", -23.2f, 16.5f, .7f, false),
            };
            int ci = 0;
            foreach (var c in floor)
                pieces.Add(Prefab($"Crystal {c.model.Substring(8).ToLowerInvariant()} {++ci:D2}", c.model, new Vector3(c.x, Ground(c.x, c.z, .8f * c.s), c.z),
                    new Vector3(0, Yaw(), 0), Vector3.one * c.s, c.v ? violet : crystal));
            // Seam screen: thick and tall enough that no main-route or door line threads its crystal gaps (seam_hidden sweep).
            pieces.Add(Prefab("Crystal curtain", "Crystal_Curtain", new Vector3(-19.4f, Ground(-19.4f, 17.3f, 1.5f), 17.3f), new Vector3(0, 90, 0), new Vector3(1.12f, 1.25f, 1.5f), crystal));
            var hanging = new (float x, float z, float s)[] { (0, -6, 1.2f), (-8, 10, 1.1f), (10, -20, 1f), (8, 8, 1f), (-14, -4, 1f), (-3, 20, .9f) };
            int hi = 0;
            foreach (var h in hanging)
                pieces.Add(Prefab($"Crystal hanging {++hi:D2}", "Crystal_Hanging", new Vector3(h.x, VaultY(h.x, h.z) - .25f, h.z), new Vector3(0, Yaw(), 0), Vector3.one * h.s, crystal));

            // The temple seam: dressed ashlar courses flush in the west wall of the bay, behind the curtain.
            // Three courses (top 1.95 m, stepped): a fourth course to 2.7 m was seen through crystal gaps at ~2.7 m from the 3.2 m camera eye.
            float[] courses = { -.3f, .45f, 1.2f, 1.95f };
            for (int c = 0; c < courses.Length - 1; c++)
            {
                float z0 = 15.2f, z1 = 17.8f - (c == 2 ? .9f : 0);
                float[] cuts = c % 2 == 0 ? new[] { z0, 16.5f, z1 } : new[] { z0, 15.85f, 17.15f, z1 };
                for (int b = 0; b < cuts.Length - 1; b++)
                {
                    if (cuts[b + 1] - cuts[b] < .3f) continue;
                    float relief = ((c + b) % 3 == 0) ? .05f : 0;
                    float front = -24.5f + relief, back = -25.95f;
                    pieces.Add(Block($"Seam ashlar c{c + 1} b{b + 1}", new Vector3((front + back) / 2, (courses[c] + courses[c + 1]) / 2, (cuts[b] + cuts[b + 1]) / 2), 0,
                        new Vector3(front - back, courses[c + 1] - courses[c] - .035f, cuts[b + 1] - cuts[b] - .035f), ashlar));
                }
            }

            // Crystal lights (no shadows and range clamped in PostBuild).
            Vector3 L(float x, float z, float up) => new(x, H(x, z) + up, z);
            // Heights keep each light's full sphere inside the footprint incl. y >= -3 under the strict PostBuild clamp.
            pieces.Add(Point("Crystal glow spire E1", L(14f, -14.5f, 5.5f), cyan, 9f, 9));
            pieces.Add(Point("Crystal glow spire E2", L(16.2f, 3f, 5.5f), teal, 9f, 9));
            pieces.Add(Point("Crystal glow spire SW", L(-14.4f, -19.5f, 5f), lilac, 8f, 8.5f));
            pieces.Add(Point("Crystal glow fan W", L(-11.5f, -8f, 4f), cyan, 6f, 7.5f));
            pieces.Add(Point("Crystal glow fan NE", L(9f, 13.5f, 4f), teal, 6f, 7.5f));
            pieces.Add(Point("Crystal glow fan NW", L(-13.5f, 25.5f, 4f), cyan, 6f, 6.8f));
            pieces.Add(Point("Crystal glow fan SE", L(17.5f, -24.5f, 4f), cyan, 6f, 7f));
            pieces.Add(Point("Crystal glow fan WW", L(-20f, -5f, 4f), teal, 6f, 7f));
            pieces.Add(Point("Crystal glow fan S", L(6.6f, -26f, 3.8f), cyan, 5f, 6.3f));
            pieces.Add(Point("Crystal glow curtain", L(-18.6f, 17.3f, 3.6f), cyan, 6f, 6.5f));
            pieces.Add(Point("Crystal glow bay", L(-22.3f, 18.5f, 3f), cyan, 3.5f, 5f));
            pieces.Add(Point("Crystal glow hanging C", new Vector3(0, VaultY(0, -6) - 7f, -6), cyan, 8f, 9));
            pieces.Add(Point("Crystal glow hanging N", new Vector3(-8, VaultY(-8, 10) - 7f, 10), teal, 7f, 9));
            pieces.Add(Point("Pool glow", new Vector3(-5.5f, 2.4f, 2f), new Color(.2f, .92f, .84f), 5f, 5.3f));
            log.AppendLine(Clearance(pieces, H));
        }

        /// Every floor piece must keep its footprint clear of every route band (centre distance vs band half width + radius).
        static string Clearance(List<RoomStudioTools.Piece> pieces, Func<float, float, float> H)
        {
            var bands = new[] { Main, Reveal, SpurA, SpurC };
            var sb = new StringBuilder("clearance:");
            foreach (var p in pieces.Where(p => p.kind == "prefab" && !p.name.StartsWith("Vault") && !p.name.StartsWith("Crystal hanging")))
            {
                float r = (p.asset.Contains("Spire") ? 1.1f : p.asset.Contains("Fan") ? 1.1f : p.asset.Contains("Small") ? .6f :
                    p.asset.Contains("Curtain") ? 1.4f : p.asset.Contains("Shelf") ? 3.2f : p.asset.Contains("Cheek") ? 2.7f : 2.2f) * Mathf.Max(p.size.x, p.size.z);
                if (p.asset.Contains("Curtain")) r = 1.4f; // along its length it spans z +-3.9: checked by the band test below
                float best = float.MaxValue; string where = "";
                foreach (var band in bands)
                    for (int i = 1; i < band.Length; i++)
                    {
                        float d = SegDist(new Vector2(p.position.x, p.position.z), band[i - 1], band[i]) - r - 1.1f;
                        if (d < best) { best = d; where = band == Main ? "main" : band == Reveal ? "reveal" : "spur"; }
                    }
                if (best < .3f) sb.Append($" [{p.name} {F(best)} m from {where}]");
            }
            return sb.ToString();
        }
        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        // ---------------------------------------------------------------- Studio plan
        static RoomStudioTools.Plan StudioPlan(string bakePlan, List<RoomStudioTools.Piece> pieces, Func<float, float, float> H)
        {
            Vector3 At(float x, float z) => new(x, H(x, z), z);
            Vector3[] Dense(Vector2[] pts)
            {
                var list = new List<Vector3> { At(pts[0].x, pts[0].y) };
                for (int i = 1; i < pts.Length; i++)
                {
                    var a = pts[i - 1]; var b = pts[i];
                    int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b)));
                    for (int k = 1; k <= n; k++) { var q = Vector2.Lerp(a, b, k / (float)n); list.Add(At(q.x, q.y)); }
                }
                return list.ToArray();
            }
            var main = Main.ToArray();
            main[0] = new Vector2(0, -30.5f); main[^1] = new Vector2(0, 30.5f);
            var mainPts = Dense(main);
            mainPts[0] = new Vector3(0, 0, -30.5f); mainPts[^1] = new Vector3(0, 0, 30.5f);
            var eyes = Main.Skip(1).Take(Main.Length - 2).Concat(Reveal).Concat(SpurA.Skip(1)).Concat(SpurC.Skip(1)).Concat(PoolExits)
                .Select(p => At(p.x, p.y)).ToArray();
            var checks = new EchoValidationPlan
            {
                hiddenSurfaces = new[] { "Ceiling", "Walls" },
                routes = new[]
                {
                    Band("Main S-N: south door, east pool shore, north door", 2.0f, mainPts),
                    Band("Reveal spur: pool north end, reserve B, curtain gap, seam bay", 1.6f, Dense(Reveal)),
                    Band("Reserve A spur (east shelf)", 1.6f, Dense(SpurA)),
                    Band("Reserve C spur", 1.6f, Dense(SpurC)),
                },
                features = Array.Empty<EchoValidationPlan.Band>(),
                waters = new[]
                {
                    new EchoValidationPlan.Water
                    {
                        surface = "BakedTerrain/Fitted water/Water_00 crossing", level = PoolLevel, maxDepth = .34f, followSurface = true,
                        exits = PoolExits.Select(p => At(p.x, p.y)).ToArray()
                    }
                },
                elevatedEyes = eyes,
            };
            return new RoomStudioTools.Plan
            {
                title = "Crystal Grotto",
                concept = "An ordinary temple door opens onto a natural cave vault: a fitted strata hull hides the shell, crystals are the only light, the temple shows only as a masonry seam behind a crystal curtain.",
                focalFeature = "A turquoise pool under three rock ribs, lit by crystal clusters on the east shelf and hanging from the vault.",
                gameplay = "Walk S to N along the east pool shore; wade out of the pool on the east shore; follow the reveal spur round the crystal curtain into the seam bay. Resonance spots A/B/C reserved for B7b.",
                routes = new[] { "main S-N along the east pool shore", "reveal spur to the seam bay", "reserve A spur (east shelf)", "reserve C spur" },
                elevations = new[] { PoolLevel, 0, 1.4f },
                width = 55, depth = 65, height = 22,
                doors = new[] { "south", "north" },
                hideShell = new[] { "Floor" },
                pieces = pieces.ToArray(),
                views = new[]
                {
                    View("entry S fixed", new(0, 1.65f, -30), new(-3, .6f, 0), 66),
                    View("entry N fixed", new(0, 1.65f, 30), new(-4, .6f, 2), 66),
                    View("pool", new(4, 2.2f, -7), new(-6, -.7f, 4), 66),
                    View("crystal light", new(7, 1.8f, -8), new(15, 2.6f, -15), 66),
                    View("reveal seam", new(-22.2f, 1.7f, 20.8f), new(-24.6f, 1.2f, 16.4f), 66),
                },
                roomKind = RoomStudioKind.NaturalCavern,
                validationMode = RoomStudioCapabilities.ValidationMode.Echo,
                echoProfile = Profile,
                ownsRoomLights = true,
                bakePlan = bakePlan,
                bakeOffset = -Bake,
                waterOrigins = new[] { new RoomStudioTools.WaterOrigin { mesh = "Water_00", point = new Vector3(-5.5f, PoolLevel, 2) } },
                placement = new RoomStudioTools.Envelope { min = new Vector3(-27.5f, -3, -32.5f), max = new Vector3(27.5f, 22.3f, 32.5f) },
                cameraVolume = new RoomStudioTools.Envelope { min = new Vector3(-27.4f, -2.9f, -32.4f), max = new Vector3(27.4f, 22.2f, 32.4f) },
                echoChecks = checks,
            };
        }

        static EchoValidationPlan.Band Band(string name, float width, Vector3[] pts) => new() { name = name, width = width, maxGrade = 25, points = pts };
        static RoomStudioTools.View View(string name, Vector3 eye, Vector3 target, float fov) => new() { name = name, eye = eye, target = target, fov = fov };

        // ---------------------------------------------------------------- helpers
        static GameObject SavePrefab(GameObject root, string path)
        {
            try
            {
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                if (!prefab) throw new IOException("Could not save " + path);
                return prefab;
            }
            finally { Object.DestroyImmediate(root); }
        }

        static void Folders(string path)
        {
            var parts = path.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        static string F(float v) => v.ToString("0.###", Inv);
        static string V(Vector3 v) => $"({F(v.x)},{F(v.y)},{F(v.z)})";
    }
}
