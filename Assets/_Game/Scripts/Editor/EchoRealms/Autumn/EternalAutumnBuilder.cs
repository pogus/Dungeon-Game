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

namespace Shirel.EchoRealms.Autumn
{
    /// B8a Eternal Autumn (Echo room 3). An ordinary temple door opens onto an endless autumn valley at golden hour.
    /// Writes the bake sources (height field, pond spline), the URP Lit materials (gradient-atlas "baked low sun"),
    /// the AutumnLook profile (camera sky + warm ambient) and a Studio job `eternal_autumn` + build request.
    /// The Studio builds, binds and validates the candidate; PostBuild (EternalAutumnPostBuild) then isolates the room
    /// lighting (Light Layer 4), adds trunk colliders, falling leaves, the sky reflection probe and the brazier puzzle.
    /// Autumn coords: X east, Z north, y=0 at both sockets; bake = autumn + (42.5, 0, 35). Room 85 x 70 m, sky cap 24.75 m.
    public static partial class EternalAutumnBuilder
    {
        public const string Job = "eternal_autumn";
        public const string Drafts = "Assets/_Game/Rooms/StudioDrafts/EternalAutumn";
        public const string Sources = Drafts + "/Greybox";
        public const string Art = "Assets/_Game/Art/Environment/EchoRealms/EternalAutumn";
        public const string Meshes = Art + "/Meshes";
        public const string Mats = Art + "/Materials";
        public const string Tex = Art + "/Textures";
        public const string Profile = Sources + "/AutumnLook.asset";
        public const string Evidence = "Docs/Hub/EchoRealms/evidence/B8a";
        const string SkyShader = "Shirel/Echo/Autumn Sky";   // B8a2: copy of Grove Sky with a large soft low sun + cloud banks (Grove unchanged)
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly Vector3 Bake = new(42.5f, 0, 35f);

        public const float HalfW = 42.5f, HalfD = 35f, SuperN = 4f, CapY = 24.75f, PanelBottom = 5f;
        public const float PondLevel = -.55f, PondDepth = .28f;
        public static readonly Vector2 PondCentre = new(13f, -3f);
        const float PondRx = 8f, PondRz = 5.5f;
        public const uint RoomLayer = 1u << 4;
        /// Direction TOWARDS the low sun (room space): west-south-west, ~17 deg up. Same vector as autumn_art.py.
        public static readonly Vector3 SunDir = new Vector3(-.85f, .30f, -.25f).normalized;

        static float SS(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        public static float Q(float x, float z) => Mathf.Pow(Mathf.Pow(Mathf.Abs(x / HalfW), SuperN) + Mathf.Pow(Mathf.Abs(z / HalfD), SuperN), 1 / SuperN);
        static float Sq(float v) => v * v;
        static float Ell(float x, float z, float cx, float cz, float rx, float rz) => Mathf.Sqrt(Sq((x - cx) / rx) + Sq((z - cz) / rz));
        static float Bump(float x, float z, float cx, float cz, float rx, float rz) => 1 - SS(.35f, 1f, Ell(x, z, cx, cz, rx, rz));
        public static float PondD(float x, float z) => Ell(x, z, PondCentre.x, PondCentre.y, PondRx, PondRz);

        /// Raw valley ground before paths, pond and collars (autumn coords).
        public static float Source(float x, float z)
        {
            float y = .9f * (Mathf.PerlinNoise(x * .045f + 3, z * .045f + 9) - .5f) + .35f * (Mathf.PerlinNoise(x * .13f + 40, z * .13f + 11) - .5f);
            y = Mathf.Lerp(y, -.8f, 1 - SS(.55f, 1f, PondD(x, z)));                               // pond dish
            y += 4.2f * Bump(x, z, -24.8f, 11.5f, 3.6f, 6.2f);                                      // east shoulder of the ruin cleft
            y += 4.0f * Bump(x, z, -30.5f, 8.2f, 7.5f, 3.8f);                                       // south ridge behind the ruin
            y += 3.2f * Bump(x, z, -9.5f, 21f, 3f, 2.8f) + 4.6f * Bump(x, z, -7f, 26.8f, 4.2f, 6.8f);                                       // v06: north screen knoll (temple sweep: the north route saw the ashlar face)
            y += 1.6f * Bump(x, z, 26f, -20f, 9f, 7f) + 1.2f * Bump(x, z, -22f, -22f, 8f, 6f);      // soft knolls
            float q = Q(x, z);
            float door = Mathf.Lerp(1, SS(2.2f, 9f, Mathf.Abs(x)), SS(24f, 31f, Mathf.Abs(z)));
            y += door * (4.2f * Mathf.Pow(SS(.80f, .955f, q), 1.2f) + (q > .955f ? (q - .955f) * 74f : 0));   // v09: 74 keeps the far corners (q 1.19) under the 22 m clamp: no legal plateau   // wooded rim, no legal foot at the shell
            return Mathf.Min(y, 24f);   // v08: no flat plateau at 8 m (validate found legal feet up there outside the bowl)   // v05: was 22 m (v01-03) / 11.5 (v04): the rim read as a beige box wall; the sky bowl now reaches down to 0.5 m behind it
        }

        // ---------------------------------------------------------------- routes (autumn x, z)
        public static readonly Vector2[] Main =
        {
            new(0,-33.5f), new(0,-30), new(-2,-24), new(-5,-17), new(-6,-9), new(-4,-2), new(0,4),
            new(3,10), new(4,17), new(2,24), new(0,30), new(0,33.5f)
        };
        public static readonly Vector2[] SpurA = { new(-6,-9), new(-9.5f,-10.4f), new(-12.4f,-11.4f) };
        public static readonly Vector2[] SpurB = { new(-5,-17), new(-.5f,-16f), new(3.2f,-14.6f) };
        public static readonly Vector2[] SpurC = { new(4,17), new(7.6f,17.8f), new(10.8f,18.4f) };
        public static readonly Vector2[] SpurStele = { new(0,4), new(-3,5.6f), new(-5.5f,6.9f) };
        public static readonly Vector2[] Reveal = { new(3,10), new(-4,14), new(-12,18), new(-20,21), new(-26,20.5f), new(-29.2f,17.6f) };
        public static readonly Vector2 BrazierA = new(-14.6f, -12.1f), BrazierB = new(5.4f, -13.8f), BrazierC = new(13.0f, 18.8f);
        public static readonly Vector2 SteleAt = new(-5.5f, 4.4f);
        /// The hidden temple: an ashlar face (front +Z) with the cache niche, inside the cleft west of the reveal spur.
        public const float RuinX0 = -34.6f, RuinX1 = -27.4f, RuinZ = 13f, RuinTop = 3.4f, NicheX = -31f;
        /// B8a2: facade top profile, local x from the niche centre (west = -x), height above the ruin ground. Must match
        /// autumn_art.py RUIN_PROFILE (the Blender facade's block tops are >= these heights).
        public static readonly (float a, float b, float h, string name)[] RuinProfile =
            { (-3.6f, -2.6f, 1.5f, "west low"), (-2.6f, -1.9f, 2.6f, "west step"), (-1.9f, -.75f, 3.5f, "left"), (-.75f, .75f, 3.7f, "over"), (.75f, 2.2f, 3.5f, "right"), (2.2f, 3.6f, 3.0f, "east") };
        // First dry ground on the pond's west shore (the water check walks a straight line at surface level from the
        // surface transform: put exits where the bank first rises above the water).
        public static readonly Vector2[] PondExits = { new(6.9f, -3f), new(6.9f, -4.1f) };   // v09: (7.3,-1) had no capsule-clear path to dry ground; the contract wants two walk-outs, both on the west shore
        static readonly Vector4[] Pond = { new(7.6f, 0, -3, 1.6f), new(10f, 0, -3, 3.4f), new(13f, 0, -3, 4f), new(16f, 0, -3, 3.4f), new(18.4f, 0, -3, 1.6f) };

        static Vector3 K(Vector2 p) => new(p.x, Source(p.x, p.y), p.y);
        static Vector3[] ToBake(IEnumerable<Vector3> pts) => pts.Select(p => p + Bake).ToArray();

        const string Brief = "B8a Eternal Autumn: an ordinary temple door opens onto an endless autumn valley at golden hour (85 x 70 m): " +
            "warm low sun, copper and crimson trees, leaf drifts, a still pond that reflects the orange sky, slow falling leaves and old " +
            "stone braziers. Three brazier shutters set by glyphs (read on a stele) open a cache in a temple ruin hidden in a west cleft. No creatures.";

        [MenuItem("Tools/Reliquary/Echo B8a/Write Autumn sources and v01 request")]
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
            plan.name = "AutumnPlan";
            plan.seed = 1308;
            plan.size = new Vector2(85, 70);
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
                PathOf(SpurA.Select(K).ToArray(), 1.1f, 2f),
                PathOf(SpurB.Select(K).ToArray(), 1.1f, 2f),
                PathOf(SpurC.Select(K).ToArray(), 1.1f, 2f),
                PathOf(SpurStele.Select(K).ToArray(), 1.1f, 2f),
                PathOf(Reveal.Select(K).ToArray(), 1.1f, 2f),
            };
            plan.waters = new[] { new EchoWater { spline = PondPrefab(), material = m["Water"], depth = PondDepth, bankBlend = 2.5f, endBlend = 2.5f, noScatterMargin = 1 } };
            plan.scatter = Array.Empty<EchoScatterRule>();
            plan.fitted = Array.Empty<EchoFittedPiece>();
            string planPath = Sources + "/AutumnPlan.asset";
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
            var trees = Pieces(pieces, H, log);
            // The ground paint needs the final tree list (long shadows), so it is written after the pieces.
            GroundTextures(H, trees, m["Ground"]);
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
            File.WriteAllText(Evidence + "/autumn_plan.json", JsonUtility.ToJson(studio, true));
            var built = Path.Combine(jobDir, version + "-built.json");
            if (File.Exists(built)) File.Delete(built);   // Studio build is idempotent per version: force a real rebuild
            var request = new RoomStudioTools.Request { op = "build", version = version, brief = Brief, themeLevel = 1, plan = studio, name = "EternalAutumn" };
            File.WriteAllText(Path.Combine(jobDir, version + "-build.request.json"), JsonUtility.ToJson(request, true));
            log.AppendLine($"Wrote {planPath}, {pieces.Count} Studio pieces ({trees.Count} trees), job + {version} build request.");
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

        // Atlas rows (must match autumn_art.py): shadow colour at u=0, sunlit colour at u=1, emission share of the lit end.
        public static readonly (string name, Color shade, Color lit, float glow)[] AtlasRows =
        {
            ("copper",  new Color(.30f, .12f, .10f), new Color(1.00f, .55f, .20f), .42f),
            ("crimson", new Color(.24f, .06f, .10f), new Color(.92f, .24f, .14f), .38f),
            ("gold",    new Color(.36f, .22f, .10f), new Color(1.00f, .80f, .30f), .45f),
            ("amber",   new Color(.32f, .15f, .08f), new Color(.98f, .64f, .26f), .42f),
            ("bark",    new Color(.13f, .08f, .08f), new Color(.52f, .34f, .24f), .18f),
            ("stone",   new Color(.24f, .19f, .21f), new Color(.86f, .70f, .55f), .25f),
            ("moss",    new Color(.17f, .17f, .10f), new Color(.66f, .62f, .28f), .2f),
            ("bronze",  new Color(.16f, .10f, .07f), new Color(.80f, .52f, .26f), .25f),
            ("flame",   new Color(1.0f, .55f, .16f), new Color(1.00f, .86f, .48f), 1f),
            ("litter",  new Color(.30f, .11f, .07f), new Color(.92f, .44f, .18f), .35f),
            ("darkstone", new Color(.14f, .11f, .12f), new Color(.5f, .4f, .34f), .1f),
            // B8a2 rows (autumn_art.py GRASS, REED, IVY, BROWNLEAF, CARVING)
            ("grass",   new Color(.22f, .17f, .08f), new Color(.86f, .72f, .34f), .35f),
            ("reed",    new Color(.24f, .18f, .10f), new Color(.80f, .62f, .36f), .3f),
            ("ivy",     new Color(.12f, .10f, .06f), new Color(.58f, .40f, .16f), .22f),
            ("brownleaf", new Color(.20f, .10f, .06f), new Color(.66f, .38f, .18f), .3f),
            ("carving", new Color(.08f, .06f, .07f), new Color(.30f, .22f, .19f), .05f),
        };
        const int AtlasW = 128, AtlasRowsN = 16;

        static Dictionary<string, Material> Materials()
        {
            var atlas = Texture("AutumnAtlas", AtlasW, AtlasRowsN * 4, (u, v) => AtlasPixel(u, v, false, false), 128, true);
            var atlasGlow = Texture("AutumnAtlasGlow", AtlasW, AtlasRowsN * 4, (u, v) => AtlasPixel(u, v, true, false), 128, true);
            var farTex = Texture("AutumnAtlasFar", AtlasW, AtlasRowsN * 4, (u, v) => AtlasPixel(u, v, false, true), 128, true);
            var farGlow = Texture("AutumnAtlasFarGlow", AtlasW, AtlasRowsN * 4, (u, v) => AtlasPixel(u, v, true, true), 128, true);
            var stoneTex = Texture("AutumnAshlarNoise", 256, 256, AshlarPixel);
            var d = new Dictionary<string, Material>
            {
                ["Atlas"] = AtlasMat("AutumnAtlas", atlas, atlasGlow),
                ["AtlasFar"] = AtlasMat("AutumnAtlasFar", farTex, farGlow),
                // B8a2: the ashlar is only the cache slab/plinth now (the face is the Blender ruin): warm weathered stone to match it.
                ["Ashlar"] = Lit("AutumnAshlar", new Color(.64f, .5f, .4f), .12f, stoneTex, new Vector2(.5f, .5f), new Color(.1f, .06f, .04f)),
                // B8a2: the door-surround walls read as a pale beige building from the valley: darker earthy rock, recedes
                ["GateStone"] = Lit("AutumnGateStone", new Color(.22f, .15f, .13f), .08f, stoneTex, new Vector2(.35f, .35f), new Color(.02f, .012f, .01f)),
                ["Ground"] = Lit("AutumnGround", Color.white, .1f, null, Vector2.one, Color.white),
                ["Water"] = WaterMaterial(),
            };
            var sh = Shader.Find(SkyShader);
            d["Sky"] = SkyMaterial("AutumnProjection", sh, false);
            d["CameraSky"] = SkyMaterial("AutumnCameraSky", sh, true);
            AssetDatabase.SaveAssets();
            foreach (var m in d.Values.Distinct()) Normalize(m);
            AssetDatabase.SaveAssets();
            return d;
        }

        static void Normalize(Material m)
        {
            if (m && m.shader && m.shader.name == "Universal Render Pipeline/Lit")
            {
                BaseShaderGUI.SetMaterialKeywords(m, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords, null);
                EditorUtility.SetDirty(m);
            }
        }

        /// u = sun exposure, v = row. The far variant is hazed (lighter, pinker, flatter) for the rim woods.
        static Color AtlasPixel(float u, float v, bool glow, bool far)
        {
            int row = Mathf.Clamp(Mathf.FloorToInt(v * AtlasRowsN), 0, AtlasRowsN - 1);
            if (row >= AtlasRows.Length) return glow ? Color.black : new Color(.5f, .5f, .5f, 1);
            var r = AtlasRows[row];
            float t = .22f + .78f * Mathf.Pow(u, .9f);   // v02: lifted shade floor (v01 read murky)
            var c = Color.Lerp(r.shade, r.lit, t);
            // warm plum in the deepest shadow, golden rim light at the very lit end
            c = Color.Lerp(c, new Color(.22f, .1f, .16f), (1 - SS(0f, .35f, u)) * .2f);
            c = Color.Lerp(c, new Color(1f, .88f, .55f), SS(.85f, 1f, u) * .25f);
            if (far) c = Color.Lerp(c, new Color(.86f, .58f, .46f), .42f);
            if (!glow) { c.a = 1; return c; }
            float e = r.glow * 1.3f * (.3f + .7f * SS(.2f, 1f, u)) * (far ? 1.15f : 1f);
            var g = c * e; g.a = 1;
            if (row == 8) g = c;   // flame
            return g;
        }

        static Color AshlarPixel(float u, float v)
        {
            float n = Fbm(u, v, 21);
            float g = .78f + .3f * n;
            // dressed courses: thin dark joints every 1/4 (scaled by tiling to ~0.5 m courses)
            float jy = Mathf.Abs(Mathf.Repeat(v * 4, 1) - .5f), jx = Mathf.Abs(Mathf.Repeat(u * 2 + (Mathf.Floor(v * 4) % 2) * .5f, 1) - .5f);
            if (jy > .46f || jx > .48f) g *= .62f;
            return new Color(g, g * .95f, g * .9f, 1);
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
            m.SetColor("_Zenith", new Color(.33f, .36f, .58f));
            m.SetColor("_Mid", new Color(.93f, .63f, .47f));
            m.SetColor("_Horizon", new Color(1f, .74f, .46f));
            m.SetColor("_SunColor", new Color(1f, .72f, .36f));
            m.SetColor("_CloudColor", new Color(1f, .87f, .70f));    // B8a2: cream lit side, mauve shade (v11/12 clouds matched the sky)
            m.SetColor("_CloudShade", new Color(.56f, .36f, .43f));
            m.SetFloat("_CloudCover", .62f); m.SetFloat("_CloudScale", .42f);
            m.SetVector("_SunSize", new Vector4(.9966f, .9984f, 0, 0));          // B8a2: ~4 deg soft disc, low in the WSW
            m.SetVector("_SunGlow", new Vector4(1.6f, .7f, .22f, .18f));
            m.SetColor("_HillNear", new Color(.78f, .47f, .38f)); m.SetColor("_HillFar", new Color(.93f, .66f, .54f));   // v02: hazy, low (v01 read as a red wall)
            m.SetVector("_HillHeight", new Vector4(.05f, .05f, .10f, .06f));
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
            // Golden hour: warm peach from above, amber at the horizon, plum-brown bounce from below.
            so.FindProperty("ambientSky").colorValue = new Color(.98f, .76f, .62f);
            so.FindProperty("ambientEquator").colorValue = new Color(.94f, .64f, .44f);
            so.FindProperty("ambientGround").colorValue = new Color(.44f, .28f, .22f);
            so.FindProperty("overrideFog").boolValue = true;   // golden haze: distance melts into the horizon colour
            so.FindProperty("fogMode").intValue = (int)FogMode.ExponentialSquared;
            so.FindProperty("fogColor").colorValue = new Color(.97f, .72f, .52f);
            so.FindProperty("fogDensity").floatValue = .011f;
            so.FindProperty("fadeSeconds").floatValue = .8f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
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
            m.SetFloat("_SpecularHighlights", 0); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            // No mirror of the global (Lobby) skybox; only the water reflects, from the room's own sky probe.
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
            // Still pond: dark warm body, near-mirror surface reflecting the room's sky probe (EternalAutumnPostBuild).
            var m = Lit("AutumnWater", new Color(.22f, .10f, .06f, .82f), .96f, null, Vector2.one, new Color(.06f, .03f, .02f));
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
        static float Fbm(float u, float v, int seed) => .5f * TileNoise(u, v, 8, seed) + .3f * TileNoise(u, v, 16, seed + 1) + .2f * TileNoise(u, v, 32, seed + 2);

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
            var wrap = name.StartsWith("AutumnAtlas") || name.StartsWith("Ground") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                bool dirty = false;
                if (ti.wrapMode != wrap) { ti.wrapMode = wrap; dirty = true; }
                if (ti.maxTextureSize != maxSize) { ti.maxTextureSize = maxSize; dirty = true; }
                // atlas rows must not bleed into each other: no mips, bilinear along u only matters
                if (point && ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                if (point && ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static float RouteDist(float x, float z)
        {
            var p = new Vector2(x, z); float best = float.MaxValue;
            foreach (var band in new[] { Main, SpurA, SpurB, SpurC, SpurStele, Reveal })
                for (int i = 1; i < band.Length; i++) best = Mathf.Min(best, SegDist(p, band[i - 1], band[i]));
            return best;
        }

        /// Painted ground over the bake square (tile UV0 = bake xz / plan size): golden meadow, worn earth paths, leaf
        /// litter under the crowns, a dark wet bank, and the LONG low-sun shadows of every tree (albedo darkened, no glow).
        static void GroundTextures(Func<float, float, float> H, List<(Vector2 p, float h, float r)> trees, Material ground)
        {
            const int w = 1020, h = 840;
            var sd = new Vector2(-SunDir.x, -SunDir.z).normalized;   // shadows fall away from the sun (east-north-east)
            var shadow = new float[w * h];
            foreach (var t in trees)
            {
                float len = Mathf.Min(26f, t.h * 2.1f);
                var a = t.p + sd * (t.h * .55f); var b = t.p + sd * len;
                float rad = t.r * .85f;
                int x0 = Mathf.Max(0, (int)((Mathf.Min(t.p.x, b.x) - rad - 1 + HalfW) / 85 * w)), x1 = Mathf.Min(w - 1, (int)((Mathf.Max(t.p.x, b.x) + rad + 1 + HalfW) / 85 * w));
                int z0 = Mathf.Max(0, (int)((Mathf.Min(t.p.y, b.y) - rad - 1 + HalfD) / 70 * h)), z1 = Mathf.Min(h - 1, (int)((Mathf.Max(t.p.y, b.y) + rad + 1 + HalfD) / 70 * h));
                for (int zi = z0; zi <= z1; zi++)
                    for (int xi = x0; xi <= x1; xi++)
                    {
                        var q = new Vector2((xi + .5f) / w * 85 - HalfW, (zi + .5f) / h * 70 - HalfD);
                        float crown = 1 - SS(rad * .55f, rad * 1.15f, SegDist(q, a, b));
                        float trunk = 1 - SS(.18f, .45f, SegDist(q, t.p, a));
                        float s = Mathf.Max(crown * .85f, trunk * .8f);
                        int i = zi * w + xi;
                        shadow[i] = 1 - (1 - shadow[i]) * (1 - s);
                    }
            }
            var albedo = new Color[w * h]; var glow = new Color[w * h];
            for (int zi = 0; zi < h; zi++)
                for (int xi = 0; xi < w; xi++)
                {
                    float u = (xi + .5f) / w, v = (zi + .5f) / h;
                    float x = u * 85 - HalfW, z = v * 70 - HalfD;
                    float n = Fbm(u * 3, v * 3, 21), fine = TileNoise(u * 40, v * 40, 64, 31);
                    var c = Color.Lerp(new Color(.62f, .44f, .20f), new Color(.74f, .58f, .26f), n);         // dry golden grass
                    c = Color.Lerp(c, new Color(.50f, .30f, .15f), SS(.55f, .72f, Fbm(u * 6 + 3, v * 6, 41)) * .6f);   // russet patches
                    c *= .9f + .2f * fine;
                    float litter = 0;
                    foreach (var t in trees)
                    {
                        float d = Vector2.Distance(new Vector2(x, z), t.p);
                        if (d < t.r * 1.6f) litter = Mathf.Max(litter, 1 - SS(t.r * .6f, t.r * 1.6f, d));
                    }
                    float speck = TileNoise(u * 90, v * 90, 128, 51);
                    var leaf = speck > .66f ? new Color(.74f, .2f, .1f) : speck > .4f ? new Color(.86f, .45f, .14f) : new Color(.9f, .66f, .2f);
                    c = Color.Lerp(c, leaf, litter * (.55f + .3f * fine));
                    float rd = RouteDist(x, z) + (n - .5f) * .9f;
                    float path = 1 - SS(.7f, 1.6f, rd);
                    c = Color.Lerp(c, new Color(.58f, .44f, .34f) * (.85f + .3f * fine), path * .85f);
                    float pd = PondD(x, z) + (n - .5f) * .12f;
                    float wet = 1 - SS(.7f, 1.0f, pd);
                    c = Color.Lerp(c, new Color(.2f, .12f, .1f), wet * .8f);
                    float q = Q(x, z);
                    c = Color.Lerp(c, new Color(.56f, .3f, .2f) * (.8f + .4f * fine), SS(.8f, .95f, q) * .6f);   // rim woods floor: copper litter   // rim woods floor
                    float s = shadow[zi * w + xi];
                    float slope = 0;
                    {
                        float hx = H(x + .5f, z) - H(x - .5f, z), hz = H(x, z + .5f) - H(x, z - .5f);
                        var nrm = new Vector3(-hx, 1, -hz).normalized;
                        slope = Mathf.Clamp01(Vector3.Dot(nrm, SunDir) * 1.6f + .25f);   // sun-facing slopes catch more light
                    }
                    float sunlit = (1 - s) * slope;
                    var shaded = Color.Lerp(c * .62f, new Color(.34f, .2f, .26f), .2f);   // plum shade
                    var col = Color.Lerp(shaded, c, Mathf.Lerp(.25f, 1f, sunlit));
                    col.a = 1;
                    albedo[zi * w + xi] = col;
                    var e = c * ((.12f + .42f * sunlit) * (1 - wet)); e.a = 1;
                    glow[zi * w + xi] = e;
                }
            var at = SaveTex("GroundPaint", w, h, albedo);
            var gt = SaveTex("GroundGlow", w, h, glow);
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
            if (AssetImporter.GetAtPath(path) is TextureImporter ti && (ti.wrapMode != TextureWrapMode.Clamp || ti.maxTextureSize != 1024))
            { ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 1024; ti.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------------------------------------------------------- bake sources
        static Texture2D HeightTexture(Vector2 elevation)
        {
            const int w = 171, h = 141;
            var pixels = new Color[w * h];
            for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                float gx = (x + .5f) / w * 85 - HalfW, gz = (z + .5f) / h * 70 - HalfD;
                float v = Mathf.InverseLerp(elevation.x, elevation.y, Source(gx, gz));
                pixels[z * w + x] = new Color(v, v, v, 1);
            }
            string path = Sources + "/AutumnHeight.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!tex)
            {
                tex = new Texture2D(w, h, TextureFormat.RGBAFloat, false, true) { name = "AutumnHeight", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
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

        static WaterSplineData PondPrefab()
        {
            var root = new GameObject("Autumn pond declaration");
            var spline = root.AddComponent<WaterSplineData>();
            foreach (var k in Pond)
            {
                var p = new Vector3(k.x, PondLevel, k.z) + Bake;
                spline.AddPoint(new WaterSplinePoint(p - Vector3.up * PondDepth, Vector3.up, k.w, k.w, PondDepth));
            }
            return SavePrefab(root, Sources + "/AutumnPond.prefab").GetComponent<WaterSplineData>();
        }

        static float Height(EchoBakeField f, float gx, float gz)
        {
            float bx = Mathf.Clamp((gx + HalfW) / f.Step, 0, f.X - .001f), bz = Mathf.Clamp((gz + HalfD) / f.Step, 0, f.Z - .001f);
            int ix = (int)bx, iz = (int)bz;
            float tx = bx - ix, tz = bz - iz;
            float a = f.Vertex(ix, iz).y, b = f.Vertex(ix + 1, iz).y, c = f.Vertex(ix, iz + 1).y, d = f.Vertex(ix + 1, iz + 1).y;
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), tz);
        }

        // ---------------------------------------------------------------- Studio pieces
        static string Model(string n) => $"{Meshes}/{n}.fbx";
        static string MatPath(string n) => $"{Mats}/{n}.mat";
        static RoomStudioTools.Piece Block(string name, Vector3 position, float yaw, Vector3 size, string material, bool collide = true) => new()
            { kind = "block", name = name, position = position, rotation = new Vector3(0, yaw, 0), size = size, material = material, collision = collide };
        static RoomStudioTools.Piece Prefab(string name, string model, Vector3 position, float scale, string material, bool collide) => new()
            { kind = "prefab", name = name, asset = Model(model), position = position, rotation = Vector3.zero, size = Vector3.one * scale, material = material, collision = collide };

        static readonly (string model, float h, float r)[] TreeKinds =
        {
            ("Tree_Autumn_A", 10.9f, 3.6f), ("Tree_Autumn_B", 9f, 3.0f), ("Tree_Autumn_C", 9.8f, 2.6f), ("Tree_Autumn_D", 5.8f, 1.8f)
        };

        /// Returns the trees (xz, height, crown radius) for the ground shadow paint.
        static List<(Vector2 p, float h, float r)> Pieces(List<RoomStudioTools.Piece> pieces, Func<float, float, float> H, StringBuilder log)
        {
            string atlas = MatPath("AutumnAtlas"), far = MatPath("AutumnAtlasFar"), ashlar = MatPath("AutumnAshlar"), gate = MatPath("AutumnGateStone");
            var rng = new System.Random(1308);
            float R() => (float)rng.NextDouble();
            float Ground(float x, float z, float r)
            {
                float lo = H(x, z);
                for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4; lo = Mathf.Min(lo, H(x + Mathf.Cos(a) * r, z + Mathf.Sin(a) * r)); }
                return lo;
            }
            var trees = new List<(Vector2 p, float h, float r)>();
            var keepOut = new List<(Vector2 p, float r)>
            {
                (BrazierA, 4.5f), (BrazierB, 4.5f), (BrazierC, 4.5f), (SteleAt, 3.5f), (new Vector2(-31f, 15.5f), 6f),
                (new Vector2(0, -29.5f), 5f), (new Vector2(0, 29.5f), 5f),
            };

            // Doorways: the temple gate wall around each generated 2.845 x 3.92 opening, 7.6 m each side up to 12 m, so
            // the shell (and the sky panels' door gap |x| < 9, y < 12) is hidden. The rock gate arch frames the first view.
            foreach (var (tag, sz) in new[] { ("S", -1f), ("N", 1f) })
            {
                float zc = sz * (HalfD - .75f);
                // B8a2: since v10 the sky bowl's door gap is only the 3 x 4 m doorway, so the surround no longer has to hide a
                // 19 m panel gap: lowered to 6 m and narrowed to |x| <= 6 (it read as a beige building from the valley).
                pieces.Add(Block($"Gate stone west {tag}", new Vector3(-3.7112f, 2.7f, zc), 0, new Vector3(4.578f, 6.6f, 1.5f), gate));
                pieces.Add(Block($"Gate stone east {tag}", new Vector3(3.7112f, 2.7f, zc), 0, new Vector3(4.578f, 6.6f, 1.5f), gate));
                pieces.Add(Block($"Gate stone head {tag}", new Vector3(0, 4.96f, zc), 0, new Vector3(2.845f, 2.08f, 1.5f), gate));
                float za = sz * 29.2f;
                pieces.Add(Prefab($"Gate arch {tag}", "Gate_Arch", new Vector3(0, Ground(0, za, 3.5f) - .05f, za), 1f, atlas, true));
            }

            // Sky projection: four sides from 5 m (buried behind the rim) to the cap, a door gap |x| < 9 below 12 m.
            {
                const float t = .1f;
                float midY = (CapY + PanelBottom) / 2, hgt = CapY - PanelBottom, ix = HalfW - .15f, iz = HalfD - .15f;
                string sky = MatPath("AutumnProjection");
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

            // The hidden temple (B8a2): a broken ruin modelled in Blender (Ruin_Facade, no collider) over hidden "Temple ashlar"
            // box colliders that follow autumn_art.py RUIN_PROFILE exactly (the visual tops are >= the collider tops, so no
            // invisible wall above a broken top). The colliders stay the temple sweep's targets; PostBuild hides their renderers.
            {
                float gy = Ground((RuinX0 + RuinX1) / 2, RuinZ, 3.5f) - .3f;
                float top = gy + .3f + RuinTop;
                float nx0 = NicheX - .75f, nx1 = NicheX + .75f, ny0 = gy + .55f, ny1 = gy + 2.15f;
                void Ash(string n, float x0, float x1, float y0, float y1, float z0 = RuinZ - .5f, float z1 = RuinZ + .5f) =>
                    pieces.Add(Block(n, new Vector3((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), 0, new Vector3(x1 - x0, y1 - y0, z1 - z0), ashlar));
                foreach (var (a, b, h, n) in RuinProfile)
                {
                    float x0 = NicheX + a, x1 = NicheX + b;
                    if (b <= -.75f || a >= .75f) Ash("Temple ashlar " + n, x0, x1, gy, gy + h);
                }
                Ash("Temple ashlar sill", nx0, nx1, gy, ny0);
                Ash("Temple ashlar head course", nx0 - .25f, nx1 + .25f, ny1, ny1 + .55f, RuinZ - .5f, RuinZ + .62f);
                Ash("Temple ashlar over", nx0, nx1, ny1 + .55f, top);
                Ash("Temple ashlar niche back", nx0, nx1, ny0, ny1, RuinZ - .5f, RuinZ - .2f);
                pieces.Add(Prefab("Temple ruin facade", "Ruin_Facade", new Vector3(NicheX, gy, RuinZ), 1f, atlas, false));
                pieces.Add(Prefab("Temple ruin rubble", "Ruin_Rubble", new Vector3(NicheX, gy, RuinZ), 1f, atlas, true));
                pieces.Add(Prefab("Ruin column W", "Ruin_Column", new Vector3(RuinX0 + .4f, Ground(RuinX0 + .4f, RuinZ + 1.3f, .6f) - .05f, RuinZ + 1.3f), .9f, atlas, true));
                pieces.Add(Prefab("Ruin column E", "Ruin_Column", new Vector3(RuinX1 - .2f, Ground(RuinX1 - .2f, RuinZ + 1.3f, .6f) - .05f, RuinZ + 1.3f), .7f, atlas, true));
                pieces.Add(Prefab("Ruin fallen beam", "Ruin_Lintel", new Vector3(-34.4f, Ground(-34.4f, 17.6f, 1.5f) + .05f, 17.6f), 1f, atlas, true));
                log.AppendLine($"ruin: ground {F(gy)}, top {F(top)}, niche y {F(ny0)}..{F(ny1)}");
            }

            // Rocks
            var rocks = new (string model, float x, float z, float s)[]
            {
                ("Rock_Autumn_C", -20.5f, 17.2f, .8f),   // screens the ruin cleft from the north main route
                ("Rock_Autumn_A", -10f, -26f, 1f), ("Rock_Autumn_B", -8.5f, -24.2f, 1f), ("Rock_Autumn_C", 19f, 9f, .9f),
                ("Rock_Autumn_A", 8.5f, 26f, .9f), ("Rock_Autumn_B", 22f, -10f, 1.1f), ("Rock_Autumn_A", -18f, 2f, 1.1f),
                ("Rock_Autumn_B", 9f, 6.5f, .9f), ("Rock_Autumn_C", 28f, 22f, 1f), ("Rock_Autumn_A", -28f, -14f, 1f),
                ("Rock_Autumn_B", 2.4f, -6.5f, .8f), ("Rock_Autumn_A", 20.5f, -14.6f, .8f),
            };
            int ri = 0;
            foreach (var r in rocks)
            {
                pieces.Add(Prefab($"Rock {++ri:D2}", r.model, new Vector3(r.x, Ground(r.x, r.z, 1.4f * r.s) - .05f, r.z), r.s, atlas, true));
                keepOut.Add((new Vector2(r.x, r.z), 2.2f * r.s + 1));
            }

            // Trees: hand-placed frames first (door views, pond, braziers), then seeded fill. Yaw 0 always: the sun is baked.
            var hand = new (int k, float x, float z, float s)[]
            {
                (0, -7.5f, -28.5f, 1.0f), (2, 6.5f, -27f, 1.0f), (1, 11f, -22.5f, 1.05f), (0, -14f, -19f, 1.1f),   // south door frame
                (2, 22f, 2.5f, 1.1f), (1, 19f, -9.5f, .95f), (0, 9f, 3.5f, 1.0f),                                // pond edge
                (0, 7f, 24.5f, 1.1f), (2, -6.5f, 27f, 1.0f), (1, -11f, 21.5f, 1.0f),                             // north door frame
                (3, -9.5f, -14.5f, 1f), (3, 8f, -10.5f, 1f), (3, 15.5f, 14.5f, 1f), (3, -2.8f, 8.8f, .9f),
            };
            var placed = new List<Vector2>();
            bool Clear(Vector2 p, float r, float routeGap)
            {
                if (RouteDist(p.x, p.y) < routeGap) return false;
                if (PondD(p.x, p.y) < 1.05f + r / 7f) return false;
                foreach (var k in keepOut) if (Vector2.Distance(p, k.p) < k.r + r * .4f) return false;
                foreach (var q in placed) if (Vector2.Distance(p, q) < 3.2f) return false;
                return true;
            }
            void Tree(int k, float x, float z, float s, bool rim)
            {
                var kind = TreeKinds[k];
                float y = Ground(x, z, .6f) - .05f;
                pieces.Add(Prefab($"Tree {(rim ? "rim" : "valley")} {trees.Count + 1:D2}", kind.model, new Vector3(x, y, z), s, rim ? far : atlas, false));
                trees.Add((new Vector2(x, z), kind.h * s, kind.r * s));
                placed.Add(new Vector2(x, z));
            }
            int rejected = 0;
            foreach (var t in hand)
            {
                if (Clear(new Vector2(t.x, t.z), TreeKinds[t.k].r * t.s, 3.0f)) Tree(t.k, t.x, t.z, t.s, false);
                else { rejected++; log.AppendLine($"hand tree rejected at {t.x},{t.z}"); }
            }
            for (int tries = 0; tries < 900 && trees.Count < 34; tries++)
            {
                var p = new Vector2(R() * 76 - 38, R() * 62 - 31);
                float q = Q(p.x, p.y);
                if (q > .76f) continue;
                int k = rng.Next(TreeKinds.Length);
                float s = .85f + .3f * R();
                if (Clear(p, TreeKinds[k].r * s, 3.4f)) Tree(k, p.x, p.y, s, false); else rejected++;
            }
            int valley = trees.Count;
            // Rim woods: two rows on the rising slopes, hazed material, kept 5 m+ inside the shell (crowns off the sky panels).
            for (int i = 0; i < 64; i++)
            {
                float a = i / 64f * 2 * Mathf.PI + .05f * R();
                float qv = i % 2 == 0 ? .84f : .89f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                float x = Mathf.Sign(ca) * Mathf.Pow(Mathf.Abs(ca), 2 / SuperN) * HalfW * qv, z = Mathf.Sign(sa) * Mathf.Pow(Mathf.Abs(sa), 2 / SuperN) * HalfD * qv;
                if (Mathf.Abs(x) < 10 && Mathf.Abs(z) > 24) continue;                      // door ravines
                if (Vector2.Distance(new Vector2(x, z), new Vector2(-31, 13)) < 7) continue;   // the cleft
                int k = rng.Next(3);
                float s = 1.05f + .2f * R();
                float inset = Mathf.Min(HalfW - Mathf.Abs(x), HalfD - Mathf.Abs(z));
                if (inset < TreeKinds[k].r * s + 1.2f) { rejected++; continue; }
                Tree(k, x, z, s, true);
            }
            // B8a2: trees in front of the door-surround walls so they read as a wooded cliff, not a beige building. Added after
            // the seeded fill and the rim rows so no other placement changes. Clear of the gate arch (|x| <= 4.3).
            foreach (float sz in new[] { -1f, 1f })
                foreach (var (k, x, z, sc) in new[] { (2, 7.2f, 31.0f, 1.0f), (1, -7.4f, 30.4f, 1.0f), (0, 10.6f, 29.8f, 1.0f), (2, -10.4f, 31.0f, .95f) })   // crowns stay inside |z| < 34.1 (footprint)
                    Tree(k, x, sz * z, sc, false);
            log.AppendLine($"Trees: {valley} valley, {trees.Count - valley} rim + door; {rejected} spots rejected.");

            // Leaf drifts: on flat ground beside the paths and under crowns (no collision, sunk 0.12 m).
            int drifts = 0;
            for (int tries = 0; tries < 600 && drifts < 26; tries++)
            {
                var p = new Vector2(R() * 70 - 35, R() * 56 - 28);
                float rd = RouteDist(p.x, p.y);
                if (rd < 2.0f || rd > 7f || Q(p.x, p.y) > .74f || PondD(p.x, p.y) < 1.15f) continue;
                if (keepOut.Any(k => Vector2.Distance(p, k.p) < k.r)) continue;
                float h0 = H(p.x, p.y), spread = 0;
                for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4; spread = Mathf.Max(spread, Mathf.Abs(H(p.x + Mathf.Cos(a) * 2.4f, p.y + Mathf.Sin(a) * 2.4f) - h0)); }
                if (spread > .3f) continue;
                bool big = rng.Next(2) == 0;
                pieces.Add(Prefab($"Leaf drift {++drifts:D2}", big ? "Leaf_Drift_A" : "Leaf_Drift_B", new Vector3(p.x, Ground(p.x, p.y, big ? 2.2f : 1.4f) + .02f, p.y), .9f + .25f * R(), atlas, false));
            }
            log.AppendLine($"Leaf drifts: {drifts}. {Clearance(pieces)}");

            // B8a2: the pond bank (stones, reeds, floating leaves, a fallen branch), modelled in Blender from terrain samples
            // taken around the pond centre at the water level; no collider (the water contract's walk-outs stay clear).
            pieces.Add(Prefab("Pond bank", "Pond_Bank", new Vector3(PondCentre.x, PondLevel, PondCentre.y), 1f, atlas, false));

            // B8a2: ground cover in groups (leaf litter, grass tufts, pebbles), tilted to the local slope, collider-free.
            {
                var crng = new System.Random(2208);
                float C() => (float)crng.NextDouble();
                int litter = 0, tufts = 0, stones = 0;
                for (int g = 0, tries = 0; g < 22 && tries < 400; tries++)
                {
                    var c = new Vector2(C() * 68 - 34, C() * 54 - 27);
                    if (Q(c.x, c.y) > .76f || PondD(c.x, c.y) < 1.05f) continue;
                    if (keepOut.Any(k => Vector2.Distance(c, k.p) < k.r)) continue;
                    g++;
                    int n = 3 + crng.Next(4);
                    for (int i = 0; i < n; i++)
                    {
                        var p = c + new Vector2(C() * 7 - 3.5f, C() * 7 - 3.5f);
                        float rd = RouteDist(p.x, p.y);
                        double kind = C();
                        bool isLitter = kind < .5, isTuft = !isLitter && kind < .82;
                        if (Q(p.x, p.y) > .78f || PondD(p.x, p.y) < 1.08f) continue;
                        if (keepOut.Any(k => Vector2.Distance(p, k.p) < k.r * .8f)) continue;
                        if (!isLitter && rd < 1.5f) continue;            // tufts and pebbles beside the paths, not on them
                        float h0 = H(p.x, p.y), spread = 0;
                        for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4; spread = Mathf.Max(spread, Mathf.Abs(H(p.x + Mathf.Cos(a) * 1.2f, p.y + Mathf.Sin(a) * 1.2f) - h0)); }
                        if (spread > .45f) continue;
                        float hx = H(p.x + .6f, p.y) - H(p.x - .6f, p.y), hz = H(p.x, p.y + .6f) - H(p.x, p.y - .6f);
                        var nrm = new Vector3(-hx / 1.2f, 1, -hz / 1.2f).normalized;
                        var tilt = Quaternion.FromToRotation(Vector3.up, nrm).eulerAngles;
                        string model, nm;
                        if (isLitter) { model = C() < .55 ? "Litter_Patch_A" : "Litter_Patch_B"; nm = $"Litter patch {++litter:D2}"; }
                        else if (isTuft) { model = C() < .5 ? "Grass_Tufts_A" : "Grass_Tufts_B"; nm = $"Grass tufts {++tufts:D2}"; }
                        else { model = "Pebbles_A"; nm = $"Pebbles {++stones:D2}"; }
                        var piece = Prefab(nm, model, new Vector3(p.x, h0 - .01f, p.y), .85f + .35f * C(), atlas, false);
                        piece.rotation = new Vector3(tilt.x, 0, tilt.z);
                        pieces.Add(piece);
                    }
                }
                log.AppendLine($"Ground cover: {litter} litter patches, {tufts} grass tufts, {stones} pebble groups.");
            }
            return trees;
        }

        static string Clearance(List<RoomStudioTools.Piece> pieces)
        {
            var sb = new StringBuilder("clearance:");
            foreach (var p in pieces.Where(p => p.kind == "prefab" && (p.asset.Contains("Rock") || p.asset.Contains("Ruin") || p.name.StartsWith("Tree valley"))))
            {
                float r = (p.asset.Contains("Rock_Autumn_C") ? 3.2f : p.asset.Contains("Rock_Autumn_A") ? 2.0f : p.asset.Contains("Rock") ? 1.1f : p.asset.Contains("Lintel") ? 1.6f : .6f) * p.size.x;
                float d = RouteDist(p.position.x, p.position.z) - r - 1.1f;
                if (d < .3f) sb.Append($" [{p.name} {F(d)} m]");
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
            var mainPts = Dense(Main);
            mainPts[0] = new Vector3(0, 0, -33.5f); mainPts[^1] = new Vector3(0, 0, 33.5f);
            var eyes = Main.Skip(1).Take(Main.Length - 2).Concat(Reveal.Skip(1)).Concat(SpurA.Skip(1)).Concat(SpurB.Skip(1)).Concat(SpurC.Skip(1))
                .Concat(SpurStele.Skip(1)).Concat(PondExits).Select(p => At(p.x, p.y)).ToArray();
            var checks = new EchoValidationPlan
            {
                hiddenSurfaces = new[] { "Ceiling", "Walls" },
                routes = new[]
                {
                    Band("Main S-N: south gate, west of the pond, north gate", 2.0f, mainPts),
                    Band("Brazier A spur (west)", 1.6f, Dense(SpurA)),
                    Band("Brazier B spur (pond south)", 1.6f, Dense(SpurB)),
                    Band("Brazier C spur (north-east)", 1.6f, Dense(SpurC)),
                    Band("Stele spur", 1.6f, Dense(SpurStele)),
                    Band("Reveal spur: round the shoulder into the ruin cleft", 1.6f, Dense(Reveal)),
                },
                features = Array.Empty<EchoValidationPlan.Band>(),
                waters = new[]
                {
                    new EchoValidationPlan.Water
                    {
                        surface = "BakedTerrain/Fitted water/Water_00 crossing", level = PondLevel, maxDepth = .36f, followSurface = true,
                        exits = PondExits.Select(p => At(p.x, p.y)).ToArray()
                    }
                },
                elevatedEyes = eyes,
            };
            return new RoomStudioTools.Plan
            {
                title = "Eternal Autumn",
                concept = "An ordinary temple door opens onto an endless autumn valley at golden hour: wooded rim slopes and a sky projection with a low sun hide the shell; the temple shows only as an ashlar face in a west cleft.",
                focalFeature = "A still pond reflecting the orange sky, framed by copper and crimson trees whose long shadows cross the meadow.",
                gameplay = "Walk S to N past the pond; read the glyph stele; set three brazier shutters to its glyphs; the server opens a cache niche in the hidden temple ruin.",
                routes = new[] { "main S-N west of the pond", "brazier spurs A/B/C", "stele spur", "reveal spur into the ruin cleft" },
                elevations = new[] { PondLevel, 0, 1.5f },
                width = 85, depth = 70, height = 25,
                doors = new[] { "south", "north" },
                hideShell = new[] { "Floor" },
                pieces = pieces.ToArray(),
                views = EternalAutumnViews.StudioViews(),
                roomKind = RoomStudioKind.OutdoorIllusion,
                validationMode = RoomStudioCapabilities.ValidationMode.Echo,
                echoProfile = Profile,
                ownsRoomLights = true,
                bakePlan = bakePlan,
                bakeOffset = -Bake,
                waterOrigins = new[] { new RoomStudioTools.WaterOrigin { mesh = "Water_00", point = new Vector3(PondCentre.x, PondLevel, PondCentre.y) } },
                placement = new RoomStudioTools.Envelope { min = new Vector3(-HalfW, -3, -HalfD), max = new Vector3(HalfW, 25.3f, HalfD) },
                // v10: inset .65 keeps every clamped camera inside the sky bowl (+-41.95 / +-34.45); at .1 an orbit camera clamped to z -34.9 sat inside the shell wall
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

        static string F(float v) => v.ToString("0.###", Inv);
        static string V(Vector3 v) => $"({F(v.x)},{F(v.y)},{F(v.z)})";
    }

    /// Fixed views shared by the Studio plan, the Play shots and the contact sheet (autumn coords).
    public static class EternalAutumnViews
    {
        public static readonly (string name, Vector3 eye, Vector3 target)[] Views =
        {
            ("door_S", new Vector3(0, 1.75f, -33.6f), new Vector3(1.5f, 2.6f, 0f)),
            ("door_N", new Vector3(0, 1.75f, 33.6f), new Vector3(2f, 2.6f, 0f)),
            ("hero", new Vector3(-5f, 2.6f, -12f), new Vector3(16f, 1.2f, 2f)),
            ("pond", new Vector3(2.5f, 1.9f, -4.5f), new Vector3(16f, -.4f, -1.5f)),
            ("stele", new Vector3(-5.5f, 1.65f, 7.4f), new Vector3(-5.5f, 1.2f, 4.4f)),
            ("brazier_A", new Vector3(-10.6f, 2.4f, -10.2f), new Vector3(-14.6f, 1.6f, -12.1f)),
            ("brazier_B", new Vector3(1.4f, 2.4f, -15.2f), new Vector3(5.4f, 1.6f, -13.8f)),
            ("brazier_C", new Vector3(9.2f, 2.4f, 17.6f), new Vector3(13.0f, 1.6f, 18.8f)),
            ("ruin", new Vector3(-28.6f, 1.75f, 19.4f), new Vector3(-31f, 1.3f, 13.2f)),
            ("valley_N", new Vector3(3.5f, 2.2f, 12f), new Vector3(-6f, 3f, -20f)),
            ("sky_W", new Vector3(12f, 1.9f, 4f), new Vector3(-20f, 9f, -5f)),        // B8a2: the low sun + cloud banks over the west rim
        };

        internal static RoomStudioTools.View[] StudioViews() =>
            Views.Select(v => new RoomStudioTools.View { name = v.name, eye = v.eye, target = v.target, fov = 66 }).ToArray();
    }
}
