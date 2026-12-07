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

namespace Shirel.EchoRealms.Stag
{
    /// B8b Sanctuary of the Stag (Echo room 4). An ordinary temple door opens onto a quiet highland meadow on a cool clear
    /// morning: a still mirror lake, a ring of carved standing stones on its north shore, a hidden seal in a west cove.
    /// NO CREATURES: the name is only a name; no animal, antler or animal silhouette anywhere (carvings, reflection).
    /// Same pipeline as Eternal Autumn: Prepare writes the bake sources, the URP Lit materials (gradient atlas = baked
    /// morning sun), the StagLook profile and a Studio job `sanctuary_stag` + build request; PostBuild
    /// (SanctuaryStagPostBuild) adds the lake surface + reflection clue, the drum puzzle, the seal reveal, the sky bowl and
    /// the light isolation. Room coords: X east, Z north, y = 0 at both sockets; bake = room + (45, 0, 45).
    public static partial class SanctuaryStagBuilder
    {
        public const string Job = "sanctuary_stag";
        public const string Drafts = "Assets/_Game/Rooms/StudioDrafts/SanctuaryStag";
        public const string Sources = Drafts + "/Greybox";
        public const string Art = "Assets/_Game/Art/Environment/EchoRealms/SanctuaryStag";
        public const string Meshes = Art + "/Meshes";
        public const string Mats = Art + "/Materials";
        public const string Tex = Art + "/Textures";
        public const string Profile = Sources + "/StagLook.asset";
        public const string Evidence = "Docs/Hub/EchoRealms/evidence/B8b2";   // B8b2: plan json now lands here (B8b evidence stays frozen)
        const string SkyShader = "Shirel/Echo/Stag Sky";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly Vector3 Bake = new(45f, 0, 45f);

        public const float HalfW = 45f, HalfD = 45f, SuperN = 4f, CapY = 24.75f, PanelBottom = 5f;
        public const float LakeLevel = -.6f, LakeDepth = .3f;
        public static readonly Vector2 LakeCentre = new(0f, -5f);
        const float LakeRx = 22f, LakeRz = 12.5f;
        public const uint RoomLayer = 1u << 4;
        /// Direction TOWARDS the morning sun (room space): south-east, ~25 deg up. Blender (0.55, -0.72, 0.42) in stag_art.py.
        public static readonly Vector3 SunDir = new Vector3(.55f, .42f, -.72f).normalized;

        static float SS(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        public static float Q(float x, float z) => Mathf.Pow(Mathf.Pow(Mathf.Abs(x / HalfW), SuperN) + Mathf.Pow(Mathf.Abs(z / HalfD), SuperN), 1 / SuperN);
        static float Sq(float v) => v * v;
        static float Ell(float x, float z, float cx, float cz, float rx, float rz) => Mathf.Sqrt(Sq((x - cx) / rx) + Sq((z - cz) / rz));
        static float Bump(float x, float z, float cx, float cz, float rx, float rz) => 1 - SS(.35f, 1f, Ell(x, z, cx, cz, rx, rz));
        public static float LakeD(float x, float z) => Ell(x, z, LakeCentre.x, LakeCentre.y, LakeRx, LakeRz);

        // ---------------------------------------------------------------- landmarks (room x, z)
        public static readonly Vector2 RingCentre = new(0, 16f);
        public const float RingRadius = 7f;
        /// Ring stones by angle (deg, CCW from +x). Drum stones A, B, C on the lake (south) arc.
        public static readonly float[] DrumAngles = { -130f, -90f, -50f };
        public static readonly (float ang, string model)[] RingStones =
            { (0f, "Stag_Upright_B"), (30f, "Stag_Upright_D"), (70f, "Stag_Upright_A"), (110f, "Stag_Upright_E"), (150f, "Stag_Upright_C"), (190f, "Stag_Upright_B") };
        public static Vector2 OnRing(float deg) => RingCentre + new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad)) * RingRadius;
        /// The seal (the hidden temple) in the west cove, front facing +X (east).
        public const float SealX = -36.4f, SealZ = -5f;
        public static readonly Vector2 ReadingStone = new(3.6f, -18.2f);
        /// B8b2 reading spot: shore end of the stepping-slab jetty (it runs 5.4 m north into the lake).
        public static readonly Vector2 JettyStart = new(2.5f, -15.6f);
        /// v11: painted heather (kind 0) / wildflower (kind 1) patches under and between the cushions: wide colour shapes with no
        /// outline, so the meadow reads as clustered patches from range. Filled by Pieces, painted by GroundTextures.
        static readonly List<(Vector2 p, float r, int kind)> PaintBeds = new();

        /// Raw meadow ground before paths, lake and collars (room coords).
        public static float Source(float x, float z)
        {
            float y = .7f * (Mathf.PerlinNoise(x * .04f + 5, z * .04f + 2) - .5f) + .3f * (Mathf.PerlinNoise(x * .11f + 31, z * .11f + 17) - .5f);
            y += 1.4f * SS(12f, 30f, z) * (1 - SS(31f, 41f, z) * (1 - SS(4f, 12f, Mathf.Abs(x))));                                                            // the slope rises north behind the ring
            y = Mathf.Lerp(y, -.92f, 1 - SS(.55f, 1f, LakeD(x, z)));                                // lake dish
            y = Mathf.Lerp(y, .25f + .15f * (Mathf.PerlinNoise(x * .3f, z * .3f) - .5f), 1 - SS(.7f, 1f, Ell(x, z, RingCentre.x, RingCentre.y, 9.5f, 9.5f)));   // ring terrace
            y += 6.0f * Bump(x, z, -25f, -4f, 5f, 18f) * (.85f + .3f * Mathf.PerlinNoise(x * .25f + 7, z * .25f));       // west bluff
            y += 4.6f * Bump(x, z, -23.5f, 13f, 6f, 5f) + 4.2f * Bump(x, z, -19f, 18.5f, 5f, 4f) + 4.5f * Bump(x, z, -21.5f, -21f, 5f, 4.2f);   // + south screen (door S sightline)                      // north-west screen knolls
            y += 1.8f * Bump(x, z, 28f, -22f, 9f, 8f) + 1.4f * Bump(x, z, 24f, 24f, 8f, 7f) + 1.2f * Bump(x, z, -16f, 30f, 7f, 6f);   // soft knolls
            y = Mathf.Lerp(y, 0f, 1 - SS(.5f, 1f, Ell(x, z, -32.5f, -5f, 4.5f, 6.5f)));               // seal cove floor
            y += 3.2f * Bump(x, z, SealX - 3.2f, SealZ, 3.2f, 7f);                                    // bank behind the seal
            y = Mathf.Lerp(y, 0f, SS(31f, 37.5f, Mathf.Abs(z)) * (1 - SS(3.5f, 9f, Mathf.Abs(x))));   // door landings at socket height (the collars force y 0)
            float q = Q(x, z);
            float door =Mathf.Lerp(1, SS(2.2f, 9f, Mathf.Abs(x)), SS(34f, 41f, Mathf.Abs(z)));
            y += door * (4.5f * Mathf.Pow(SS(.80f, .955f, q), 1.2f) + (q > .955f ? (q - .955f) * 74f : 0));   // grassy rim, then steep: no legal foot at the shell
            return Mathf.Min(y, 24f);
        }

        // ---------------------------------------------------------------- routes (room x, z)
        public static readonly Vector2[] Main =
        {
            new(0,-43.5f), new(0,-36), new(5,-28), new(13,-21), new(19,-12), new(21,-2), new(17,5.5f), new(10,7.6f),
            new(6.1f,13.2f), new(1,16), new(0,23), new(0,30), new(0,36), new(0,43.5f)
        };
        /// Shore path in front of the drum stones (south of the ring, north bank of the lake).
        public static readonly Vector2[] SpurDrums = { new(10,7.6f), new(4.6f,7.2f), new(0,6.6f), new(-4.6f,7.2f), new(-8.5f,8f) };
        /// South shore spur to the reading stone: the reflection is read from here.
        public static readonly Vector2[] SpurRead = { new(5,-28), new(2.5f,-22.5f), new(0,-17.6f) };
        public static readonly Vector2[] Reveal = { new(0,-36), new(-9,-35), new(-19,-31.5f), new(-28,-27), new(-33,-18.5f), new(-33.8f,-10.5f), new(-33.4f,-5.2f) };
        public static Vector2[] LakeExits = { new(0, -14.6f), new(-3, -14.4f) };   // recomputed in Prepare from the field

        static Vector3 K(Vector2 p) => new(p.x, Source(p.x, p.y), p.y);
        static Vector3[] ToBake(IEnumerable<Vector3> pts) => pts.Select(p => p + Bake).ToArray();

        const string Brief = "B8b Sanctuary of the Stag: an ordinary temple door opens onto a quiet highland meadow on a cool clear morning " +
            "(90 x 90 m): a still mirror lake, a ring of tall carved standing stones on its north shore whose reflections show different " +
            "carvings, meadow flowers, a rocky west bluff hiding a carved seal in a cove. Three drum stones set by the reflection open the seal. " +
            "No creatures: no animal, antler or animal shape anywhere.";

        [MenuItem("Tools/Reliquary/Echo B8b/Write Stag sources and v01 request")]
        static void Menu() => Debug.Log(Prepare("v01"));

        public static string Folder(string version) => $"{Drafts}/{version}";

        // ---------------------------------------------------------------- entry point
        public static string Prepare(string version)
        {
            Folders(Sources); Folders(Mats); Folders(Tex); Directory.CreateDirectory(Evidence);
            var log = new StringBuilder();
            log.Append(PrepareModels());
            var m = Materials();
            ProfileAsset(m);

            var plan = ScriptableObject.CreateInstance<EchoBakePlan>();
            plan.name = "StagPlan";
            plan.seed = 1408;
            plan.size = new Vector2(90, 90);
            plan.sampleSpacing = .5f;
            plan.quadsPerTile = 80;
            plan.elevation = new Vector2(-3, 22f);
            plan.heightSource = HeightTexture(plan.elevation);
            plan.groundMaterial = m["Ground"]; plan.pathMaterial = m["Ground"]; plan.bankMaterial = m["Ground"];
            plan.paths = new[]
            {
                PathOf(Main.Select(K).ToArray(), 1.3f, 2.5f,
                    new EchoSocketCollar { floor = Bake + new Vector3(0, 0, -HalfD), yaw = 0, halfSize = new Vector2(2.6f, 5.5f), blend = 2 },
                    new EchoSocketCollar { floor = Bake + new Vector3(0, 0, HalfD), yaw = 180, halfSize = new Vector2(2.6f, 5.5f), blend = 2 }),
                PathOf(SpurDrums.Select(K).ToArray(), 1.1f, 2f),
                PathOf(SpurRead.Select(K).ToArray(), 1.1f, 2f),
                PathOf(Reveal.Select(K).ToArray(), 1.1f, 2f),
            };
            plan.waters = new[] { new EchoWater { spline = LakePrefab(), material = m["Water"], depth = LakeDepth, bankBlend = 2.5f, endBlend = 2.5f, noScatterMargin = 1 } };
            plan.scatter = Array.Empty<EchoScatterRule>();
            plan.fitted = Array.Empty<EchoFittedPiece>();
            string planPath = Sources + "/StagPlan.asset";
            var existing = AssetDatabase.LoadAssetAtPath<EchoBakePlan>(planPath);
            if (existing) { EditorUtility.CopySerialized(plan, existing); EditorUtility.SetDirty(existing); Object.DestroyImmediate(plan); plan = existing; }
            else AssetDatabase.CreateAsset(plan, planPath);
            AssetDatabase.SaveAssets();

            var field = new EchoBakeField(plan);
            float H(float x, float z) => Height(field, x, z);
            float minH = float.MaxValue, maxH = float.MinValue;
            for (int i = 0; i < (field.X + 1) * (field.Z + 1); i++) { float y = field.Vertex(i).y; minH = Mathf.Min(minH, y); maxH = Mathf.Max(maxH, y); }
            log.AppendLine($"Terrain height range {F(minH)} .. {F(maxH)} m");
            // Lake exits: first dry ground walking south from the lake centre (the water check walks straight lines).
            LakeExits = new[] { 0f, -3f }.Select(x =>
            {
                float z = LakeCentre.y;
                while (z > -30 && H(x, z) < LakeLevel + .03f) z -= .1f;
                return new Vector2(x, z - .35f);
            }).ToArray();
            log.AppendLine($"Lake exits {string.Join(" ", LakeExits.Select(p => $"({F(p.x)},{F(p.y)})"))}; ring ground {F(H(0, 9))}/{F(H(0, 16))}; seal ground {F(H(SealX + 1, SealZ))}");

            var pieces = new List<RoomStudioTools.Piece>();
            var casters = Pieces(pieces, H, log);
            GroundTextures(H, casters, m["Ground"]);
            var studio = StudioPlan(planPath, pieces, H);
            string jobDir = Path.Combine("Library/RoomStudio", Job);
            Directory.CreateDirectory(jobDir);
            var jobPath = Path.Combine(jobDir, "job.json");
            var job = File.Exists(jobPath) ? JsonUtility.FromJson<RoomStudioWindow.Job>(File.ReadAllText(jobPath)) : new RoomStudioWindow.Job();
            job.brief = Brief;
            job.roomKind = RoomStudioKind.OutdoorIllusion;
            job.echoProfile = Profile;
            job.themeLevel = 1;
            job.stage = version + " requested";
            job.revisionBudget = 2;
            job.lastVersion = Mathf.Max(job.lastVersion, int.Parse(version.Substring(1), Inv));
            File.WriteAllText(jobPath, JsonUtility.ToJson(job, true));
            File.WriteAllText(Path.Combine(jobDir, version + "-plan.json"), JsonUtility.ToJson(studio, true));
            File.WriteAllText(Evidence + "/stag_plan.json", JsonUtility.ToJson(studio, true));
            var built = Path.Combine(jobDir, version + "-built.json");
            if (File.Exists(built)) File.Delete(built);
            var request = new RoomStudioTools.Request { op = "build", version = version, brief = Brief, themeLevel = 1, plan = studio, name = "SanctuaryStag" };
            File.WriteAllText(Path.Combine(jobDir, version + "-build.request.json"), JsonUtility.ToJson(request, true));
            log.AppendLine($"Wrote {planPath}, {pieces.Count} Studio pieces, job + {version} build request.");
            return log.ToString();
        }

        // ---------------------------------------------------------------- models and materials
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
                if (mi.importNormals != ModelImporterNormals.Import) { mi.importNormals = ModelImporterNormals.Import; dirty = true; }
                if (dirty) { mi.SaveAndReimport(); log.AppendLine("reimported " + path); }
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var b = new Bounds(); bool first = true; int tris = 0;
                foreach (var r in go.GetComponentsInChildren<MeshFilter>())
                {
                    tris += (int)r.sharedMesh.GetIndexCount(0) / 3;
                    foreach (var v in r.sharedMesh.vertices)
                    {
                        var w = go.transform.InverseTransformPoint(r.transform.TransformPoint(v));
                        if (first) { b = new Bounds(w, Vector3.zero); first = false; } else b.Encapsulate(w);
                    }
                }
                log.AppendLine($"{Path.GetFileNameWithoutExtension(path)} rootRot={go.transform.localEulerAngles} tris={tris} bounds min={V(b.min)} max={V(b.max)}");
            }
            return log.ToString();
        }

        // Atlas rows (must match stag_art.py): shadow colour at u=0, sunlit colour at u=1, emission share of the lit end.
        public static readonly (string name, Color shade, Color lit, float glow)[] AtlasRows =
        {
            ("stone",    new Color(.60f, .59f, .68f), new Color(.94f, .82f, .62f), .46f),   // B8b2: lighter cool shade
            ("carving",  new Color(.18f, .18f, .24f), new Color(.46f, .42f, .40f), .1f),
            ("lichen",   new Color(.62f, .62f, .56f), new Color(.92f, .90f, .74f), .44f),
            ("moss",     new Color(.22f, .32f, .24f), new Color(.52f, .66f, .40f), .34f),
            ("grass",    new Color(.22f, .36f, .26f), new Color(.62f, .80f, .42f), .5f),
            ("grassdry", new Color(.36f, .40f, .26f), new Color(.86f, .86f, .52f), .5f),
            ("pine",     new Color(.10f, .22f, .20f), new Color(.30f, .50f, .34f), .28f),
            ("bark",     new Color(.16f, .13f, .14f), new Color(.46f, .36f, .30f), .22f),
            ("fwhite",   new Color(.62f, .64f, .72f), new Color(.98f, .97f, .92f), .6f),
            ("fbutter",  new Color(.55f, .48f, .24f), new Color(.96f, .86f, .42f), .6f),
            ("heather",  new Color(.36f, .30f, .50f), new Color(.72f, .62f, .88f), .55f),
            ("gold",     new Color(.62f, .44f, .12f), new Color(1.0f, .80f, .35f), .8f),
            ("paleblue", new Color(.30f, .48f, .68f), new Color(.62f, .84f, 1.0f), .8f),
            ("rose",     new Color(.54f, .22f, .32f), new Color(.96f, .52f, .62f), .8f),
            ("crystal",  new Color(.50f, .66f, .80f), new Color(.90f, .97f, 1.0f), .9f),
            ("earth",    new Color(.36f, .32f, .28f), new Color(.74f, .66f, .54f), .35f),
        };
        const int AtlasW = 128, AtlasRowsN = 16;
        static readonly Color Haze = new(.80f, .87f, .93f);

        static Dictionary<string, Material> Materials()
        {
            var atlas = Texture("StagAtlas", AtlasW, AtlasRowsN * 4, (u, v) => AtlasPixel(u, v, false, false), 128, true);
            var atlasGlow = Texture("StagAtlasGlow", AtlasW, AtlasRowsN * 4, (u, v) => AtlasPixel(u, v, true, false), 128, true);
            var farTex = Texture("StagAtlasFar", AtlasW, AtlasRowsN * 4, (u, v) => AtlasPixel(u, v, false, true), 128, true);
            var farGlow = Texture("StagAtlasFarGlow", AtlasW, AtlasRowsN * 4, (u, v) => AtlasPixel(u, v, true, true), 128, true);
            var stoneTex = Texture("StagStoneNoise", 256, 256, StonePixel);
            var d = new Dictionary<string, Material>
            {
                ["Atlas"] = AtlasMat("StagAtlas", atlas, atlasGlow),
                ["AtlasFar"] = AtlasMat("StagAtlasFar", farTex, farGlow),
                ["GateStone"] = Lit("StagGateStone", new Color(.42f, .44f, .40f), .08f, stoneTex, new Vector2(.35f, .35f), new Color(.04f, .05f, .05f)),
                ["Ground"] = Lit("StagGround", Color.white, .1f, null, Vector2.one, Color.white),
                ["Water"] = WaterMaterial(),
            };
            var sh = Shader.Find(SkyShader);
            d["Sky"] = SkyMaterial("StagProjection", sh, false);
            d["CameraSky"] = SkyMaterial("StagCameraSky", sh, true);
            AssetDatabase.SaveAssets();
            foreach (var m in d.Values.Distinct()) Normalize(m);
            AssetDatabase.SaveAssets();
            return d;
        }

        internal static void Normalize(Material m)
        {
            if (m && m.shader && m.shader.name == "Universal Render Pipeline/Lit")
            {
                BaseShaderGUI.SetMaterialKeywords(m, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords, null);
                EditorUtility.SetDirty(m);
            }
        }

        /// u = sun exposure, v = row. Cool lavender in the deepest shade, a pale warm sheen at the lit end. The far variant is
        /// hazed toward the morning haze (rim pines and boulders).
        static Color AtlasPixel(float u, float v, bool glow, bool far)
        {
            int row = Mathf.Clamp(Mathf.FloorToInt(v * AtlasRowsN), 0, AtlasRowsN - 1);
            var r = AtlasRows[row];
            float t = .22f + .78f * Mathf.Pow(u, .9f);
            var c = Color.Lerp(r.shade, r.lit, t);
            c = Color.Lerp(c, new Color(.30f, .30f, .44f), (1 - SS(0f, .35f, u)) * .22f);
            c = Color.Lerp(c, new Color(1f, .95f, .82f), SS(.85f, 1f, u) * .2f);
            if (far) c = Color.Lerp(c, Haze, .45f);
            if (!glow) { c.a = 1; return c; }
            bool rock = row == 0 || row == 2;   // B8b2: stone + lichen keep more glow in the shade so north faces and carvings read
            float e = r.glow * 1.25f * ((rock ? .8f : .3f) + (rock ? .2f : .7f) * SS(.2f, 1f, u)) * (far ? 1.15f : 1f);
            var g = c * e; g.a = 1;
            return g;
        }

        static Color StonePixel(float u, float v)
        {
            float n = Fbm(u, v, 23);
            float g = .8f + .3f * n;
            return new Color(g * .97f, g, g * 1.02f, 1);
        }

        static Material AtlasMat(string name, Texture2D albedo, Texture2D glow)
        {
            var m = Lit(name, Color.white, .08f, albedo, Vector2.one, Color.white);
            m.SetTexture("_EmissionMap", glow);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material SkyMaterial(string name, Shader sh, bool camera)
        {
            string path = $"{Mats}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetVector("_SunDir", SunDir);
            m.SetColor("_Zenith", new Color(.40f, .60f, .86f));
            m.SetColor("_Mid", new Color(.64f, .79f, .93f));
            m.SetColor("_Horizon", new Color(.86f, .91f, .94f));
            m.SetColor("_SunColor", new Color(1f, .95f, .84f));
            m.SetColor("_CloudColor", new Color(1f, 1f, .98f));
            m.SetColor("_CloudShade", new Color(.72f, .79f, .88f));
            m.SetFloat("_CloudCover", .58f); m.SetFloat("_CloudScale", .5f);
            m.SetVector("_SunSize", new Vector4(.9975f, .9988f, 0, 0));
            m.SetVector("_SunGlow", new Vector4(1.5f, .6f, .18f, .12f));
            m.SetColor("_HillNear", new Color(.50f, .64f, .58f)); m.SetColor("_HillFar", new Color(.66f, .76f, .84f));
            m.SetVector("_HillHeight", new Vector4(.055f, .05f, .105f, .07f));
            m.SetFloat("_Skybox", camera ? 1 : 0); m.SetFloat("_WriteDepth", camera ? 0 : 1); m.SetFloat("_Cull", camera ? 0 : 2);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void ProfileAsset(Dictionary<string, Material> m)
        {
            var p = AssetDatabase.LoadAssetAtPath<EchoRealmProfile>(Profile);
            if (!p) { p = ScriptableObject.CreateInstance<EchoRealmProfile>(); AssetDatabase.CreateAsset(p, Profile); }
            var so = new SerializedObject(p);
            so.FindProperty("cameraSky").objectReferenceValue = m["CameraSky"];
            so.FindProperty("overrideAmbient").boolValue = true;
            // Cool clear morning: pale blue from above, soft green-grey at the horizon, green-brown bounce from below.
            so.FindProperty("ambientSky").colorValue = new Color(.74f, .82f, .92f);
            so.FindProperty("ambientEquator").colorValue = new Color(.70f, .77f, .74f);
            so.FindProperty("ambientGround").colorValue = new Color(.34f, .38f, .30f);
            so.FindProperty("overrideFog").boolValue = true;
            so.FindProperty("fogMode").intValue = (int)FogMode.ExponentialSquared;
            so.FindProperty("fogColor").colorValue = Haze;
            so.FindProperty("fogDensity").floatValue = .008f;
            so.FindProperty("fadeSeconds").floatValue = .8f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
        }

        internal static Material Lit(string name, Color color, float smooth, Texture2D tex, Vector2 tiling, Color? emission = null)
        {
            string path = $"{Mats}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("Universal Render Pipeline/Lit");
            m.enableInstancing = true;
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0);
            m.SetFloat("_SpecularHighlights", 0); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.SetFloat("_EnvironmentReflections", 0); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", tiling);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;   // never None (URP strips _EMISSION)
            }
            else { m.DisableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material WaterMaterial()
        {
            // Studio water contract mesh: transparent cool silver; the opaque Lake surface sheet (PostBuild) covers it.
            var m = Lit("StagWater", new Color(.26f, .33f, .34f, .92f), .96f, null, Vector2.one, new Color(.04f, .05f, .06f));
            m.SetFloat("_EnvironmentReflections", 1); m.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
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

        // ---------------------------------------------------------------- noise + textures
        static float Hash(int x, int y, int s) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 2147483647); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
        static float TileNoise(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period; int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int x0 = ((ix % period) + period) % period, y0 = ((iy % period) + period) % period, x1 = (x0 + 1) % period, y1 = (y0 + 1) % period;
            return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, seed), Hash(x1, y0, seed), fx), Mathf.Lerp(Hash(x0, y1, seed), Hash(x1, y1, seed), fx), fy);
        }
        internal static float Fbm(float u, float v, int seed) => .5f * TileNoise(u, v, 8, seed) + .3f * TileNoise(u, v, 16, seed + 1) + .2f * TileNoise(u, v, 32, seed + 2);

        static Texture2D Texture(string name, int w, int h, Func<float, float, Color> pixel, int maxSize = 512, bool point = false)
        {
            string path = $"{Tex}/{name}.png";
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = pixel((x + .5f) / w, (y + .5f) / h);
            t.SetPixels(px); t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var wrap = name.StartsWith("StagAtlas") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                bool dirty = false;
                if (ti.wrapMode != wrap) { ti.wrapMode = wrap; dirty = true; }
                if (ti.maxTextureSize != maxSize) { ti.maxTextureSize = maxSize; dirty = true; }
                if (point && ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                if (point && ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public static float RouteDist(float x, float z)
        {
            var p = new Vector2(x, z); float best = float.MaxValue;
            foreach (var band in new[] { Main, SpurDrums, SpurRead, Reveal })
                for (int i = 1; i < band.Length; i++) best = Mathf.Min(best, SegDist(p, band[i - 1], band[i]));
            return best;
        }

        /// Painted meadow over the bake square (tile UV0 = bake xz / plan size): soft green, lighter on sun-facing slopes,
        /// pale earth paths, a wet dark-green band round the lake, flower speckle beds, the long north-west shadows of the
        /// stones and pines (albedo darkened, no glow).
        static void GroundTextures(Func<float, float, float> H, List<(Vector2 p, float h, float r)> casters, Material ground)
        {
            const int w = 1080, h = 1080;
            var sd = new Vector2(-SunDir.x, -SunDir.z).normalized;
            var shadow = new float[w * h];
            foreach (var t in casters)
            {
                float len = Mathf.Min(16f, t.h * 1.9f);
                var a = t.p; var b = t.p + sd * len;
                float rad = t.r;
                int x0 = Mathf.Max(0, (int)((Mathf.Min(a.x, b.x) - rad - 1 + HalfW) / 90 * w)), x1 = Mathf.Min(w - 1, (int)((Mathf.Max(a.x, b.x) + rad + 1 + HalfW) / 90 * w));
                int z0 = Mathf.Max(0, (int)((Mathf.Min(a.y, b.y) - rad - 1 + HalfD) / 90 * h)), z1 = Mathf.Min(h - 1, (int)((Mathf.Max(a.y, b.y) + rad + 1 + HalfD) / 90 * h));
                for (int zi = z0; zi <= z1; zi++)
                    for (int xi = x0; xi <= x1; xi++)
                    {
                        var q = new Vector2((xi + .5f) / w * 90 - HalfW, (zi + .5f) / h * 90 - HalfD);
                        var ab = b - a; float tt = Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
                        float rr = rad * Mathf.Lerp(1f, .55f, tt);
                        float s = (1 - SS(rr * .6f, rr * 1.1f, SegDist(q, a, b))) * .55f;
                        int i = zi * w + xi;
                        shadow[i] = 1 - (1 - shadow[i]) * (1 - s);
                    }
            }
            var albedo = new Color[w * h]; var glow = new Color[w * h];
            for (int zi = 0; zi < h; zi++)
                for (int xi = 0; xi < w; xi++)
                {
                    float u = (xi + .5f) / w, v = (zi + .5f) / h;
                    float x = u * 90 - HalfW, z = v * 90 - HalfD;
                    float n = Fbm(u * 3, v * 3, 22), fine = TileNoise(u * 40, v * 40, 64, 32);
                    var c = Color.Lerp(new Color(.50f, .66f, .36f), new Color(.62f, .76f, .42f), n);                  // soft spring meadow
                    c = Color.Lerp(c, new Color(.66f, .70f, .40f), SS(.58f, .74f, Fbm(u * 5 + 3, v * 5, 42)) * .5f);   // drier yellow-green patches
                    c *= .92f + .16f * fine;
                    // flower beds: speckle in patches
                    float bed = SS(.6f, .72f, Fbm(u * 7 + 11, v * 7 + 5, 52));
                    float speck = TileNoise(u * 140, v * 140, 256, 53);
                    if (bed > .05f && speck > .72f)
                    {
                        float pick = TileNoise(u * 33, v * 33, 64, 54);
                        var fc = pick > .62f ? new Color(.97f, .96f, .9f) : pick > .36f ? new Color(.95f, .85f, .42f) : new Color(.70f, .60f, .86f);
                        c = Color.Lerp(c, fc, bed * .9f);
                    }
                    // v11: heather / wildflower colour patches (paths below still overwrite them)
                    foreach (var pb in PaintBeds)
                    {
                        float dx = x - pb.p.x, dz = z - pb.p.y;
                        if (dx * dx + dz * dz > pb.r * pb.r * 1.6f) continue;
                        float dd = Mathf.Sqrt(dx * dx + dz * dz) / pb.r + (Fbm(u * 11 + pb.r, v * 11, 71) - .5f) * .5f;
                        float a = 1 - SS(.55f, 1f, dd);
                        if (a <= 0) continue;
                        if (pb.kind == 0) c = Color.Lerp(c, new Color(.58f, .50f, .74f) * (.85f + .3f * fine), a * .62f);
                        else
                        {
                            c = Color.Lerp(c, new Color(.56f, .72f, .40f), a * .5f);
                            float sp = TileNoise(u * 150, v * 150, 256, 72);
                            if (sp > .62f) c = Color.Lerp(c, sp > .8f ? new Color(.97f, .96f, .9f) : new Color(.95f, .85f, .42f), a * .9f);
                        }
                    }
                    float rd = RouteDist(x, z) + (n - .5f) * .8f;
                    float path = 1 - SS(.75f, 1.6f, rd);
                    c = Color.Lerp(c, new Color(.72f, .66f, .54f) * (.88f + .24f * fine), path * .85f);
                    // B8b2: the wet margin follows the real (irregular) waterline: by height above the lake, ragged by noise
                    float above = H(x, z) - LakeLevel;
                    float rag = .16f + .26f * Fbm(u * 9 + 4, v * 9 + 1, 61);
                    float wet = (1 - SS(.04f, rag, above)) * (1 - SS(1.1f, 1.4f, LakeD(x, z)));
                    c = Color.Lerp(c, new Color(.21f, .27f, .21f) * (.9f + .2f * fine), wet * .85f);
                    float ring = 1 - SS(8.5f, 10f, Vector2.Distance(new Vector2(x, z), RingCentre));
                    c = Color.Lerp(c, new Color(.64f, .74f, .46f), ring * .3f);                                            // close-cropped turf inside the ring
                    float q = Q(x, z);
                    c = Color.Lerp(c, new Color(.46f, .58f, .40f) * (.85f + .3f * fine), SS(.8f, .95f, q) * .5f);         // rim slopes
                    float slope;
                    {
                        float hx = H(x + .5f, z) - H(x - .5f, z), hz = H(x, z + .5f) - H(x, z - .5f);
                        var nrm = new Vector3(-hx, 1, -hz).normalized;
                        slope = Mathf.Clamp01(Vector3.Dot(nrm, SunDir) * 1.5f + .25f);
                        float steep = 1 - nrm.y;
                        c = Color.Lerp(c, new Color(.58f, .56f, .52f) * (.85f + .3f * fine), SS(.35f, .6f, steep) * (1 - wet));   // rock shows on the bluff faces
                    }
                    float s = shadow[zi * w + xi];
                    float sunlit = (1 - s) * slope;
                    var shaded = Color.Lerp(c * .66f, new Color(.30f, .36f, .44f), .22f);   // cool blue shade
                    var col = Color.Lerp(shaded, c, Mathf.Lerp(.3f, 1f, sunlit));
                    col.a = 1;
                    albedo[zi * w + xi] = col;
                    var e = c * ((.12f + .38f * sunlit) * (1 - wet * .6f)); e.a = 1;
                    glow[zi * w + xi] = e;
                }
            var at = SaveTex("StagGroundPaint", w, h, albedo);
            var gt = SaveTex("StagGroundGlow", w, h, glow);
            ground.SetTexture("_BaseMap", at);
            ground.SetTexture("_EmissionMap", gt);
            ground.SetColor("_EmissionColor", Color.white);
            Normalize(ground);
            AssetDatabase.SaveAssets();
        }

        static Texture2D SaveTex(string name, int w, int h, Color[] px)
        {
            string path = $"{Tex}/{name}.png";
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.SetPixels(px); t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is TextureImporter ti && (ti.wrapMode != TextureWrapMode.Clamp || ti.maxTextureSize != 2048))
            { ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 2048; ti.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------------------------------------------------------- bake sources
        static Texture2D HeightTexture(Vector2 elevation)
        {
            const int w = 181, h = 181;
            var pixels = new Color[w * h];
            for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                float gx = (x + .5f) / w * 90 - HalfW, gz = (z + .5f) / h * 90 - HalfD;
                float v = Mathf.InverseLerp(elevation.x, elevation.y, Source(gx, gz));
                pixels[z * w + x] = new Color(v, v, v, 1);
            }
            string path = Sources + "/StagHeight.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!tex)
            {
                tex = new Texture2D(w, h, TextureFormat.RGBAFloat, false, true) { name = "StagHeight", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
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

        static WaterSplineData LakePrefab()
        {
            var root = new GameObject("Stag lake declaration");
            var spline = root.AddComponent<WaterSplineData>();
            // B8b2: irregular shoreline: 15 points, a gently wandering centre line and different, wobbling widths on the two
            // banks (both kept within -10 %..+8 % of the v07 ellipse so the drum path and the reading spur stay dry).
            for (int i = 0; i < 15; i++)
            {
                float x = -17f + i * 34f / 14f;
                float wdt = Mathf.Max(2.2f, 9.4f * Mathf.Sqrt(Mathf.Max(.08f, 1 - Sq(x / 18.6f))));
                float a = wdt * (.98f + .09f * Mathf.Sin(x * .53f + .4f) + .05f * Mathf.Sin(x * 1.37f + 2f) - .06f * Mathf.Abs(Mathf.Sin(x * .9f)));
                float b = wdt * (.98f + .12f * Mathf.Sin(x * .47f + 2.2f) + .06f * Mathf.Sin(x * 1.21f) - .07f * Mathf.Abs(Mathf.Cos(x * .8f)));   // v10: stronger wobble
                float cz = LakeCentre.y + .35f * Mathf.Sin(x * .31f + 1.1f);
                var p = new Vector3(x, LakeLevel, cz) + Bake;
                spline.AddPoint(new WaterSplinePoint(p - Vector3.up * LakeDepth, Vector3.up, a, b, LakeDepth));
            }
            return SavePrefab(root, Sources + "/StagLake.prefab").GetComponent<WaterSplineData>();
        }

        internal static float Height(EchoBakeField f, float gx, float gz)
        {
            float bx = Mathf.Clamp((gx + HalfW) / f.Step, 0, f.X - .001f), bz = Mathf.Clamp((gz + HalfD) / f.Step, 0, f.Z - .001f);
            int ix = (int)bx, iz = (int)bz;
            float tx = bx - ix, tz = bz - iz;
            float a = f.Vertex(ix, iz).y, b = f.Vertex(ix + 1, iz).y, c = f.Vertex(ix, iz + 1).y, d = f.Vertex(ix + 1, iz + 1).y;
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), tz);
        }

        // ---------------------------------------------------------------- Studio pieces
        internal static string Model(string n) => $"{Meshes}/{n}.fbx";
        internal static string MatPath(string n) => $"{Mats}/{n}.mat";
        static RoomStudioTools.Piece Block(string name, Vector3 position, float yaw, Vector3 size, string material, bool collide = true) => new()
            { kind = "block", name = name, position = position, rotation = new Vector3(0, yaw, 0), size = size, material = material, collision = collide };
        static RoomStudioTools.Piece Prefab(string name, string model, Vector3 position, float scale, string material, bool collide) => new()
            { kind = "prefab", name = name, asset = Model(model), position = position, rotation = Vector3.zero, size = Vector3.one * scale, material = material, collision = collide };

        /// Returns the shadow casters (xz, height, radius) for the ground paint.
        static List<(Vector2 p, float h, float r)> Pieces(List<RoomStudioTools.Piece> pieces, Func<float, float, float> H, StringBuilder log)
        {
            string atlas = MatPath("StagAtlas"), far = MatPath("StagAtlasFar"), gate = MatPath("StagGateStone");
            var rng = new System.Random(1408);
            float R() => (float)rng.NextDouble();
            float Ground(float x, float z, float r)
            {
                float lo = H(x, z);
                for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4; lo = Mathf.Min(lo, H(x + Mathf.Cos(a) * r, z + Mathf.Sin(a) * r)); }
                return lo;
            }
            var casters = new List<(Vector2 p, float h, float r)>();
            PaintBeds.Clear();
            var keepOut = new List<(Vector2 p, float r)>
            {
                (RingCentre, 10f), (new Vector2(SealX + 2f, SealZ), 7f), (ReadingStone, 2.5f),
                (new Vector2(0, -38.5f), 5f), (new Vector2(0, 38.5f), 5f),
            };

            // Doorways: the gate wall around each generated 2.845 x 3.92 opening (as Autumn), 6 m high, plus a pair of carved
            // door monoliths that frame the first view.
            foreach (var (tag, sz) in new[] { ("S", -1f), ("N", 1f) })
            {
                float zc = sz * (HalfD - .75f);
                pieces.Add(Block($"Gate stone west {tag}", new Vector3(-3.7112f, 2.7f, zc), 0, new Vector3(4.578f, 6.6f, 1.5f), gate));
                pieces.Add(Block($"Gate stone east {tag}", new Vector3(3.7112f, 2.7f, zc), 0, new Vector3(4.578f, 6.6f, 1.5f), gate));
                pieces.Add(Block($"Gate stone head {tag}", new Vector3(0, 4.96f, zc), 0, new Vector3(2.845f, 2.08f, 1.5f), gate));
                float zm = sz * 38.6f;
                foreach (float x in new[] { -3.5f, 3.5f })
                {
                    // B8b2: the north pair is a second carved variant (square spiral + lozenges), the south pair keeps rings + chevrons
                    pieces.Add(Prefab($"Door monolith {tag}{(x < 0 ? "W" : "E")}", tag == "N" ? "Stag_DoorStone_B" : "Stag_DoorStone", new Vector3(x, Ground(x, zm, .9f) - .1f, zm), 1f, atlas, true));
                    casters.Add((new Vector2(x, zm), 4.4f, .8f));
                }
                // B8b2: masonry relief on the inside face of the gate wall (face plane z = +-43.5), coursed blocks, jambs, lintel
                pieces.Add(Prefab($"Gate masonry {tag}", tag == "S" ? "Stag_GateWall_S" : "Stag_GateWall_N", new Vector3(0, 0, sz * (HalfD - 1.5f)), 1f, atlas, true));
            }

            // Sky projection (replaced by the smooth bowl in PostBuild).
            {
                const float t = .1f;
                float midY = (CapY + PanelBottom) / 2, hgt = CapY - PanelBottom, ix = HalfW - .15f, iz = HalfD - .15f;
                string sky = MatPath("StagProjection");
                pieces.Add(Block("Sky projection cap", new Vector3(0, CapY, 0), 0, new Vector3(2 * HalfW - .1f, t, 2 * HalfD - .1f), sky, false));
                pieces.Add(Block("Sky projection east", new Vector3(ix, midY, 0), 0, new Vector3(t, hgt, 2 * HalfD - .1f), sky, false));
                pieces.Add(Block("Sky projection west", new Vector3(-ix, midY, 0), 0, new Vector3(t, hgt, 2 * HalfD - .1f), sky, false));
                foreach (int side in new[] { -1, 1 })
                {
                    string s = side < 0 ? "south" : "north";
                    float z = side * iz, wide = HalfW - .05f - 9;
                    pieces.Add(Block($"Sky projection {s} A", new Vector3(-(9 + wide / 2), midY, z), 0, new Vector3(wide, hgt, t), sky, false));
                    pieces.Add(Block($"Sky projection {s} B", new Vector3(9 + wide / 2, midY, z), 0, new Vector3(wide, hgt, t), sky, false));
                    pieces.Add(Block($"Sky projection {s} C", new Vector3(0, (CapY + 11.8f) / 2, z), 0, new Vector3(18.2f, CapY - 11.8f, t), sky, false));
                }
            }

            // The stone ring. Yaw 0 always (the sun is baked). Drum stones carry only the post here; the drum, its reflection
            // copy and the puzzle are built in PostBuild.
            for (int i = 0; i < 3; i++)
            {
                var p = OnRing(DrumAngles[i]);
                pieces.Add(Prefab($"Ring drum stone {"ABC"[i]}", "Stag_DrumPost", new Vector3(p.x, Ground(p.x, p.y, 1f) - .05f, p.y), 1f, atlas, true));
                casters.Add((p, 4.2f, 1.0f));
            }
            int si = 0;
            foreach (var (ang, model) in RingStones)
            {
                var p = OnRing(ang);
                pieces.Add(Prefab($"Ring upright {++si:D2}", model, new Vector3(p.x, Ground(p.x, p.y, 1f) - .1f, p.y), 1f, atlas, true));
                casters.Add((p, 6f, 1.0f));
            }
            pieces.Add(Prefab("Ring fallen stone", "Stag_FallenStone", new Vector3(-9.6f, Ground(-7.4f, 22.5f, 1.2f) - .25f, 22.5f), 1f, atlas, true));
            keepOut.Add((new Vector2(-7.4f, 22.5f), 3.5f));

            // The hidden temple: the seal surround set in the bank (front +X) and the rock bank around it.
            {
                float gy = Ground(SealX + .3f, SealZ, 1.6f);
                pieces.Add(Prefab("Temple seal surround", "Stag_SealSurround", new Vector3(SealX, gy, SealZ), 1f, atlas, true));
                pieces.Add(Prefab("Temple seal bank", "Stag_SealBank", new Vector3(SealX, gy, SealZ), 1f, atlas, true));
                log.AppendLine($"seal: ground {F(gy)} at ({F(SealX)},{F(SealZ)})");
            }

            // Rocks: the reading stone, shore rocks, bluff boulders (collide), rim boulders (far atlas).
            pieces.Add(Prefab("Reading stone", "Stag_Rock_A", new Vector3(ReadingStone.x, Ground(ReadingStone.x, ReadingStone.y, 1.2f) - .25f, ReadingStone.y), .8f, atlas, true));
            var rocks = new (string model, float x, float z, float s, bool farMat)[]
            {
                ("Stag_Rock_B", 14.5f, -12.5f, 1f, false), ("Stag_Rock_A", 14.5f, 1.5f, .8f, false), ("Stag_Rock_B", -13f, 3f, .9f, false),
                ("Stag_Rock_B", -9.5f, -14.2f, 1.1f, false), ("Stag_Rock_C", -22.5f, -10f, 1f, false), ("Stag_Rock_C", -24.5f, 3f, .9f, false),
                ("Stag_Rock_A", -21f, -17f, 1.1f, false), ("Stag_Rock_C", -22.5f, 12.5f, .8f, false), ("Stag_Rock_A", 26f, -20f, 1f, false),
                ("Stag_Rock_B", 9f, 27f, 1f, false), ("Stag_Rock_A", -14f, 28f, 1.1f, false), ("Stag_Rock_B", 31f, 8f, 1f, false),
                ("Stag_Rock_C", 36f, -30f, 1.1f, true), ("Stag_Rock_C", -35f, 30f, 1.1f, true), ("Stag_Rock_A", 37f, 22f, 1.2f, true), ("Stag_Rock_C", 20f, 37f, 1f, true),
            };
            int ri = 0;
            foreach (var r in rocks)
            {
                pieces.Add(Prefab($"Rock {++ri:D2}", r.model, new Vector3(r.x, Ground(r.x, r.z, 1.4f * r.s) - .1f, r.z), r.s, r.farMat ? far : atlas, true));
                keepOut.Add((new Vector2(r.x, r.z), (r.model == "Stag_Rock_C" ? 3.2f : 1.8f) * r.s + 1));
                casters.Add((new Vector2(r.x, r.z), (r.model == "Stag_Rock_C" ? 2.6f : 1f) * r.s, (r.model == "Stag_Rock_C" ? 2.6f : 1.2f) * r.s));
            }

            // B8b2: the reading spot: a stepping-slab jetty stub out from the south shore (low eye over the water).
            {
                float top = Mathf.Clamp(H(JettyStart.x, JettyStart.y) + .05f, LakeLevel + .26f, .15f);
                pieces.Add(Prefab("Reading jetty", "Stag_Jetty", new Vector3(JettyStart.x, top, JettyStart.y), 1f, atlas, true));
                keepOut.Add((JettyStart + new Vector2(0, 2.7f), 3.4f));
                log.AppendLine($"jetty: start ({F(JettyStart.x)},{F(JettyStart.y)}) ground {F(H(JettyStart.x, JettyStart.y))} top {F(top)}; ground at end {F(H(JettyStart.x, JettyStart.y + 5.3f))}");
            }
            // B8b2: boulder groups (2-3 each, collide), clustered on the open meadow away from routes.
            {
                var groups = new (float x, float z)[] { (-14f, -24f), (12.5f, -33f), (27f, 12f), (-12f, 19f), (16f, 28f), (-30f, -33f) };
                var grng = new System.Random(5108); int bg = 0;
                foreach (var (gx, gz) in groups)
                {
                    int n = 2 + grng.Next(2);
                    for (int k = 0; k < n; k++)
                    {
                        float bx = gx + (float)grng.NextDouble() * 3f - 1.5f, bzz = gz + (float)grng.NextDouble() * 3f - 1.5f;
                        float sc = k == 0 ? .75f + .25f * (float)grng.NextDouble() : .45f + .25f * (float)grng.NextDouble();
                        if (RouteDist(bx, bzz) < 2.6f + sc || LakeD(bx, bzz) < 1.05f) continue;
                        string model = k == 0 ? "Stag_Rock_A" : "Stag_Rock_B";
                        pieces.Add(Prefab($"Boulder {++bg:D2}", model, new Vector3(bx, Ground(bx, bzz, 1.2f * sc) - .08f, bzz), sc, atlas, true));
                        keepOut.Add((new Vector2(bx, bzz), (model == "Stag_Rock_A" ? 1.8f : 1.1f) * sc + .6f));
                        casters.Add((new Vector2(bx, bzz), (model == "Stag_Rock_A" ? 1f : .6f) * sc, 1.1f * sc));
                    }
                }
                log.AppendLine($"boulder groups: {bg} boulders");
            }

            // Lone pines: a few mid-field (scale), the rest on the rim slopes (far atlas). Yaw 0.
            var placed = new List<Vector2>();
            bool Clear(Vector2 p, float r, float routeGap)
            {
                if (RouteDist(p.x, p.y) < routeGap) return false;
                if (LakeD(p.x, p.y) < 1.0f) return false;
                foreach (var k in keepOut) if (Vector2.Distance(p, k.p) < k.r + r * .4f) return false;
                foreach (var q in placed) if (Vector2.Distance(p, q) < 4.5f) return false;
                return true;
            }
            int pines = 0, rejected = 0;
            void Pine(string kind, float x, float z, float s, bool rim)
            {
                pieces.Add(Prefab($"Pine {(rim ? "rim" : "field")} {++pines:D2}", kind, new Vector3(x, Ground(x, z, .5f) - .05f, z), s, rim ? far : atlas, false));
                casters.Add((new Vector2(x, z), (kind == "Stag_Pine_A" ? 8f : 6f) * s, (kind == "Stag_Pine_A" ? 1.9f : 1.4f) * s));
                placed.Add(new Vector2(x, z));
            }
            foreach (var (k, x, z, s) in new[] { ("Stag_Pine_A", 27f, -6f, 1f), ("Stag_Pine_B", 25.5f, -1f, .9f), ("Stag_Pine_B", -27.5f, -16f, 1f), ("Stag_Pine_A", -28.5f, 6f, 1.05f), ("Stag_Pine_B", 12f, 22f, .95f), ("Stag_Pine_A", -12f, -30f, 1f) })
            {
                if (Clear(new Vector2(x, z), 1.5f, 2.8f)) Pine(k, x, z, s, false); else { rejected++; log.AppendLine($"field pine rejected at {x},{z}"); }
            }
            for (int i = 0; i < 40; i++)
            {
                float a = i / 40f * 2 * Mathf.PI + .06f * R();
                float qv = i % 2 == 0 ? .84f : .9f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                float x = Mathf.Sign(ca) * Mathf.Pow(Mathf.Abs(ca), 2 / SuperN) * HalfW * qv, z = Mathf.Sign(sa) * Mathf.Pow(Mathf.Abs(sa), 2 / SuperN) * HalfD * qv;
                if (Mathf.Abs(x) < 10 && Mathf.Abs(z) > 30) continue;   // door approaches
                if (R() < .35f) continue;                                // lone pines, not a forest wall
                float s = 1f + .25f * R();
                float inset = Mathf.Min(HalfW - Mathf.Abs(x), HalfD - Mathf.Abs(z));
                if (inset < 2.6f * s + 1.2f) { rejected++; continue; }
                if (!Clear(new Vector2(x, z), 1.5f, 2.5f)) { rejected++; continue; }
                Pine(R() < .6f ? "Stag_Pine_A" : "Stag_Pine_B", x, z, s, true);
            }
            log.AppendLine($"Pines: {pines}; {rejected} spots rejected.");

            // Ground cover: flower and grass clumps in groups (feature beds first), tilted to the slope, collider-free.
            {
                var crng = new System.Random(2408);
                float C() => (float)crng.NextDouble();
                int flowers = 0, grass = 0;
                void Put(string model, string nm, Vector2 p, float sc)
                {
                    float h0 = H(p.x, p.y);
                    float hx = H(p.x + .6f, p.y) - H(p.x - .6f, p.y), hz = H(p.x, p.y + .6f) - H(p.x, p.y - .6f);
                    var nrm = new Vector3(-hx / 1.2f, 1, -hz / 1.2f).normalized;
                    var tilt = Quaternion.FromToRotation(Vector3.up, nrm).eulerAngles;
                    var piece = Prefab(nm, model, new Vector3(p.x, h0 - .01f, p.y), sc, atlas, false);
                    piece.rotation = new Vector3(tilt.x, 0, tilt.z);
                    pieces.Add(piece);
                }
                // route_camera_clipping: the validator's orbit camera (pitch -20, 12 m back, yaws 0/90/180/270, pivot at
                // foot + jump apex + 1.53) ends where its spherecast meets terrain. Collider-free clumps must not sit there.
                var orbitEyes = new List<Vector2>();
                foreach (var band in new[] { Main, SpurDrums, SpurRead, Reveal })
                    for (int i = 1; i < band.Length; i++)
                    {
                        int n = Mathf.CeilToInt(Vector2.Distance(band[i - 1], band[i]) / .5f);
                        for (int k = 0; k <= n; k++)
                        {
                            var f = Vector2.Lerp(band[i - 1], band[i], k / (float)n);
                            float py = H(f.x, f.y) + 2.35f + 1.53f;   // PLAYER_master jumpHeight 2.35 = validator apex
                            foreach (var d in new[] { new Vector2(0, -1), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(1, 0) })
                                for (float t = .25f; t <= 12f; t += .25f)
                                {
                                    var q2 = f + d * t * Mathf.Cos(20 * Mathf.Deg2Rad);
                                    if (py - t * Mathf.Sin(20 * Mathf.Deg2Rad) < H(q2.x, q2.y) + .45f) { orbitEyes.Add(q2); break; }
                                }
                        }
                    }
                bool Ok(Vector2 p, float routeGap)
                {
                    if (Q(p.x, p.y) > .8f || LakeD(p.x, p.y) < .78f) return false;
                    if (RouteDist(p.x, p.y) < routeGap) return false;
                    foreach (var e in orbitEyes) if ((e - p).sqrMagnitude < 2.2f * 2.2f) return false;
                    if (keepOut.Any(k => Vector2.Distance(p, k.p) < k.r * .85f)) return false;
                    float h0 = H(p.x, p.y), spread = 0;
                    for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4; spread = Mathf.Max(spread, Mathf.Abs(H(p.x + Mathf.Cos(a) * 1f, p.y + Mathf.Sin(a) * 1f) - h0)); }
                    return spread < .4f;
                }
                // hand beds framing the first view, the reading stone and the shore path
                var beds = new List<Vector2> { new(-4.5f, -33f), new(5f, -34f), new(-6f, -22f), new(7.5f, -19f), new(-3f, -17.5f), new(15f, 9f), new(-11f, 8.5f), new(9f, -31f),
                    new(-9f, -27f), new(18f, -27f), new(26f, -12f), new(-16f, -30f), new(11f, 19f), new(-8f, 27f), new(24f, 3f), new(-13f, -8.5f) };   // B8b2: more beds
                int cushions = 0;
                for (int g = 0, tries = 0; g < 46 && tries < 1500; tries++)   // v10: denser meadow
                {
                    var c = beds.Count > 0 ? beds[0] : new Vector2(C() * 76 - 38, C() * 76 - 38);
                    if (beds.Count > 0) beds.RemoveAt(0);
                    else if (!Ok(c, 2.2f)) continue;
                    g++;
                    int n = 4 + crng.Next(4);
                    var mix = crng.Next(3);
                    PaintBeds.Add((c, 2.6f + 1.4f * C(), mix == 1 ? 0 : 1));
                    for (int i = 0; i < n; i++)
                    {
                        var p = c + new Vector2(C() * 5 - 2.5f, C() * 5 - 2.5f);
                        if (!Ok(p, 2.6f)) continue;
                        float pick = C();
                        if (pick < 1.01f)   // B8b2 (v09: cushions only; the thin-blade grass/flower clumps read as black outline scribbles): wide cushions (heather / wildflower) read as colour patches, not outline dots
                        {
                            string cm = mix == 1 ? (C() < .6f ? "Stag_Heather_A" : "Stag_Heather_B") : (C() < .55f ? "Stag_Wild_A" : "Stag_Wild_B");
                            Put(cm, $"Cushion {++cushions:D3}", p, 1f + .5f * C());
                            continue;
                        }
                        bool fl = pick < .82f;
                        if (fl) Put(mix == 0 ? "Stag_Flowers_A" : mix == 1 ? "Stag_Flowers_B" : "Stag_Flowers_C", $"Flowers {++flowers:D3}", p, .9f + .35f * C());
                        else Put(C() < .5f ? "Stag_Grass_A" : "Stag_Grass_B", $"Grass {++grass:D3}", p, .9f + .4f * C());
                    }
                }
                // sparse single grass clumps over the whole meadow
                for (int tries = 0, n = 0; n < 0 && tries < 500; tries++)   // v03: no far scatter (tiny clumps read as black outline dots)
                {
                    var p = new Vector2(C() * 80 - 40, C() * 80 - 40);
                    if (!Ok(p, 1.6f)) continue;
                    n++;
                    Put(C() < .5f ? "Stag_Grass_A" : "Stag_Grass_B", $"Grass {++grass:D3}", p, .9f + .5f * C());
                }
                // v11: paint-only patches (no mesh, no collider) over the open meadow, in small groups
                for (int k = 0, tries = 0; k < 34 && tries < 900; tries++)
                {
                    var c = new Vector2(C() * 78 - 39, C() * 78 - 39);
                    if (Q(c.x, c.y) > .8f || LakeD(c.x, c.y) < .95f || RouteDist(c.x, c.y) < 2.4f) continue;
                    if (keepOut.Any(kk => Vector2.Distance(c, kk.p) < kk.r)) continue;
                    k++;
                    int kind = C() < .5f ? 0 : 1;
                    for (int j = 0; j < 2 + crng.Next(2); j++)
                    {
                        var q = c + new Vector2(C() * 5 - 2.5f, C() * 5 - 2.5f);
                        if (RouteDist(q.x, q.y) > 2f) PaintBeds.Add((q, 1.6f + 1.6f * C(), kind));
                    }
                }
                // B8b2: the irregular lake edge: shore stone / reed / pebble sets on the real waterline, reeds towards the water
                int shore = 0;
                {
                    var srng = new System.Random(3108);
                    for (int k = 0; k < 40; k++)
                    {
                        float ang = k / 40f * 2 * Mathf.PI + .05f * (float)srng.NextDouble();
                        var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                        float r = 2f;
                        while (r < 25f && H(LakeCentre.x + dir.x * r, LakeCentre.y + dir.y * r) < LakeLevel + .02f) r += .1f;
                        var p = LakeCentre + dir * (r - .2f);
                        if (srng.NextDouble() < .3) continue;                                            // gaps, so it never reads as a border
                        if (RouteDist(p.x, p.y) < 2.2f) continue;
                        if (Vector2.Distance(p, JettyStart + new Vector2(0, 2.5f)) < 3.6f) continue;
                        bool exitLane = false; foreach (var e in LakeExits) if (Mathf.Abs(p.x - e.x) < 1.6f && p.y < LakeCentre.y) exitLane = true;
                        if (exitLane) continue;
                        bool eye = false; foreach (var e in orbitEyes) if ((e - p).sqrMagnitude < 2.2f * 2.2f) { eye = true; break; }
                        if (eye) continue;
                        string sm = (k % 3) switch { 0 => "Stag_Shore_A", 1 => "Stag_Shore_B", _ => "Stag_Shore_C" };
                        var piece = Prefab($"Shore {++shore:D2}", sm, new Vector3(p.x, LakeLevel + .12f, p.y), .85f + .3f * (float)srng.NextDouble(), atlas, false);
                        var toLake = LakeCentre - p;
                        piece.rotation = new Vector3(0, Mathf.Atan2(toLake.x, toLake.y) * Mathf.Rad2Deg, 0);   // local +Z (reeds) towards the water
                        pieces.Add(piece);
                    }
                }
                log.AppendLine($"Ground cover: {flowers} flower clumps, {grass} grass clumps, {cushions} cushions, {shore} shore sets. {Clearance(pieces)}");
            }
            return casters;
        }

        /// Diagnostic: baked-field triangles over 25 deg within `reach` m of each route band (what the Studio build checks).
        public static string RouteGradeReport(float reach = 1.4f)
        {
            var plan = AssetDatabase.LoadAssetAtPath<EchoBakePlan>(Sources + "/StagPlan.asset");
            var f = new EchoBakeField(plan);
            var sb = new StringBuilder();
            foreach (var (name, band) in new[] { ("main", Main), ("drums", SpurDrums), ("read", SpurRead), ("reveal", Reveal) })
            {
                int over = 0; float worst = 0; Vector3 wp = default; var where = new List<string>();
                for (int iz = 0; iz < f.Z; iz++)
                    for (int ix = 0; ix < f.X; ix++)
                    {
                        Vector3 a = f.Vertex(ix, iz), b = f.Vertex(ix + 1, iz), c = f.Vertex(ix, iz + 1), d = f.Vertex(ix + 1, iz + 1);
                        var mid = (a + b + c + d) / 4 - Bake;
                        float rd = float.MaxValue;
                        for (int i = 1; i < band.Length; i++) rd = Mathf.Min(rd, SegDist(new Vector2(mid.x, mid.z), band[i - 1], band[i]));
                        if (rd > reach) continue;
                        foreach (var (p, q, r) in new[] { (a, b, d), (a, d, c) })
                        {
                            float deg = Vector3.Angle(Vector3.Cross(q - p, r - p).normalized * (Vector3.Cross(q - p, r - p).y < 0 ? -1 : 1), Vector3.up);
                            if (deg > 25) { over++; if (where.Count < 8) where.Add($"{deg:0.0}@({mid.x:0.0},{mid.z:0.0} y{mid.y:0.00})"); }
                            if (deg > worst) { worst = deg; wp = mid; }
                        }
                    }
                sb.AppendLine($"{name}: {over} over 25, worst {worst:0.0} at ({wp.x:0.0},{wp.z:0.0}) {string.Join(" ", where)}");
            }
            return sb.ToString();
        }

        static string Clearance(List<RoomStudioTools.Piece> pieces)
        {
            var sb = new StringBuilder("clearance:");
            foreach (var p in pieces.Where(p => p.kind == "prefab" && (p.asset.Contains("Rock") || p.asset.Contains("Pine") || p.asset.Contains("Upright") || p.asset.Contains("DoorStone"))))
            {
                float r = (p.asset.Contains("Rock_C") ? 3.2f : p.asset.Contains("Rock_A") ? 1.6f : p.asset.Contains("Rock") ? .9f : p.asset.Contains("Pine") ? .4f : 1.1f) * p.size.x;
                float d = RouteDist(p.position.x, p.position.z) - r - 1.1f;
                if (d < .3f) sb.Append($" [{p.name} {F(d)} m]");
            }
            return sb.ToString();
        }
        internal static float SegDist(Vector2 p, Vector2 a, Vector2 b)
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
            var mainPts = Dense(Main);
            mainPts[0] = new Vector3(0, 0, -43.5f); mainPts[^1] = new Vector3(0, 0, 43.5f);
            var eyes = Main.Skip(1).Take(Main.Length - 2).Concat(Reveal.Skip(1)).Concat(SpurDrums.Skip(1)).Concat(SpurRead.Skip(1))
                .Concat(LakeExits).Select(p => At(p.x, p.y)).ToArray();
            var checks = new EchoValidationPlan
            {
                hiddenSurfaces = new[] { "Ceiling", "Walls" },
                routes = new[]
                {
                    Band("Main S-N: south gate, east shore, through the stone ring, north gate", 2.0f, mainPts),
                    Band("Drum shore path (north bank, in front of the drum stones)", 1.6f, Dense(SpurDrums)),
                    Band("Reading spur (south shore, the reflection is read here)", 1.6f, Dense(SpurRead)),
                    Band("Reveal spur: round the bluff's south end into the seal cove", 1.6f, Dense(Reveal)),
                },
                features = Array.Empty<EchoValidationPlan.Band>(),
                waters = new[]
                {
                    new EchoValidationPlan.Water
                    {
                        surface = "BakedTerrain/Fitted water/Water_00 crossing", level = LakeLevel, maxDepth = .36f, followSurface = true,
                        exits = LakeExits.Select(p => At(p.x, p.y)).ToArray()
                    }
                },
                elevatedEyes = eyes,
            };
            return new RoomStudioTools.Plan
            {
                title = "Sanctuary of the Stag",
                concept = "An ordinary temple door opens onto a quiet highland meadow on a cool clear morning: grassy rim slopes with lone pines and a sky projection hide the shell; the temple shows only as a carved seal in a hidden west cove.",
                focalFeature = "A still mirror lake with a ring of tall carved standing stones on its north shore; their reflections show different carvings.",
                gameplay = "Read the drum faces in the lake's reflection from the south shore; turn the three drum stones to match; the server opens the seal in the hidden cove.",
                routes = new[] { "main S-N along the east shore and through the ring", "drum shore path", "reading spur", "reveal spur round the bluff into the seal cove" },
                elevations = new[] { LakeLevel, 0, .3f },
                width = 90, depth = 90, height = 25,
                doors = new[] { "south", "north" },
                hideShell = new[] { "Floor" },
                pieces = pieces.ToArray(),
                views = SanctuaryStagViews.StudioViews(),
                roomKind = RoomStudioKind.OutdoorIllusion,
                validationMode = RoomStudioCapabilities.ValidationMode.Echo,
                echoProfile = Profile,
                ownsRoomLights = true,
                bakePlan = bakePlan,
                bakeOffset = -Bake,
                waterOrigins = new[] { new RoomStudioTools.WaterOrigin { mesh = "Water_00", point = new Vector3(LakeCentre.x, LakeLevel, LakeCentre.y) } },
                placement = new RoomStudioTools.Envelope { min = new Vector3(-HalfW, -3, -HalfD), max = new Vector3(HalfW, 25.3f, HalfD) },
                cameraVolume = new RoomStudioTools.Envelope { min = new Vector3(-HalfW + .65f, -2.9f, -HalfD + .65f), max = new Vector3(HalfW - .65f, 24.6f, HalfD - .65f) },
                echoChecks = checks,
            };
        }

        static EchoValidationPlan.Band Band(string name, float width, Vector3[] pts) => new() { name = name, width = width, maxGrade = 25, points = pts };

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

        internal static void Folders(string path)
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

        internal static string F(float v) => v.ToString("0.###", Inv);
        static string V(Vector3 v) => $"({F(v.x)},{F(v.y)},{F(v.z)})";
    }

    /// Fixed views shared by the Studio plan, the Play shots and the contact sheet (room coords).
    public static class SanctuaryStagViews
    {
        public static readonly (string name, Vector3 eye, Vector3 target)[] Views =
        {
            ("door_S", new Vector3(0, 1.75f, -43.6f), new Vector3(0f, 2.4f, 0f)),
            ("door_N", new Vector3(0, 1.75f, 43.6f), new Vector3(0f, 1.6f, 0f)),
            ("hero", new Vector3(1.5f, 3.4f, -22f), new Vector3(0f, 1.2f, 9f)),
            ("lake_reflection", new Vector3(0f, 2.0f, -18.4f), new Vector3(0f, -.2f, -2f)),
            ("shore_read", new Vector3(2.5f, 1.15f, -10.9f), new Vector3(.4f, -.8f, 10f)),   // B8b2: from the jetty-stub reading spot, eye 1.5 m over its top
            ("lake_edge", new Vector3(15f, 2.3f, -18f), new Vector3(-3f, -.6f, -8f)),
            ("meadow_SW", new Vector3(-12f, 2.2f, -37f), new Vector3(9f, .3f, -23f)),
            ("stone_N_shade", new Vector3(2f, 2.3f, 29f), new Vector3(0f, 2.6f, 16f)),
            ("gate_S_inside", new Vector3(2.5f, 2.0f, -31f), new Vector3(0f, 3.2f, -45f)),
            ("gate_N_inside", new Vector3(-2.5f, 2.0f, 31f), new Vector3(0f, 3.2f, 45f)),
            ("drum_A", new Vector3(-4.5f, 2.1f, 4.2f), new Vector3(-4.5f, 2.2f, 10.6f)),
            ("drum_B", new Vector3(0f, 2.1f, 3.2f), new Vector3(0f, 2.2f, 9f)),
            ("drum_C", new Vector3(4.5f, 2.1f, 4.2f), new Vector3(4.5f, 2.2f, 10.6f)),
            ("ring", new Vector3(9.5f, 2.6f, 25f), new Vector3(0f, 2.4f, 13f)),
            ("seal", new Vector3(-31.2f, 1.8f, -5f), new Vector3(-36.4f, 1.5f, -5f)),
            ("valley_N", new Vector3(2f, 2.4f, 31f), new Vector3(0f, -.5f, -15f)),
            ("east_meadow", new Vector3(22f, 2.2f, -24f), new Vector3(-10f, 2f, 8f)),
        };

        internal static RoomStudioTools.View[] StudioViews() =>
            Views.Select(v => new RoomStudioTools.View { name = v.name, eye = v.eye, target = v.target, fov = 66 }).ToArray();
    }
}
