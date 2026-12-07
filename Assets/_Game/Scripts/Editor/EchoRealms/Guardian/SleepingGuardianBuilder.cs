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

namespace Shirel.EchoRealms.Guardian
{
    /// B8c The Sleeping Guardian (Echo room 5). A temple door opens onto an overgrown runoff ruin in a damp green gorge after
    /// rain: a dry sluice basin, moss-covered channels, ivy on broken walls, a thin waterfall high on the far side, and in the
    /// middle a dormant stone regulator (the "guardian" is this MACHINE: no figure, face, statue or creature anywhere).
    /// Same pipeline as the Stag: Prepare writes the bake sources, URP Lit materials (gradient atlas = baked overhead light),
    /// the GuardianLook profile and the Studio job `sleeping_guardian` + build request; PostBuild (SleepingGuardianPostBuild)
    /// adds the puzzle, water, sky bowl, light shafts and the light isolation.
    /// Room coords: X east, Z north, y = 0 at both sockets (z = +-35); bake = room + (30, 0, 35). Plan: GUARDIAN_PLAN.md.
    public static partial class SleepingGuardianBuilder
    {
        public const string Job = "sleeping_guardian";
        public const string Drafts = "Assets/_Game/Rooms/StudioDrafts/SleepingGuardian";
        public const string Sources = Drafts + "/Greybox";
        public const string Art = "Assets/_Game/Art/Environment/EchoRealms/SleepingGuardian";
        public const string Meshes = Art + "/Meshes";
        public const string Mats = Art + "/Materials";
        public const string Tex = Art + "/Textures";
        public const string StagMeshes = "Assets/_Game/Art/Environment/EchoRealms/SanctuaryStag/Meshes";
        public const string Profile = Sources + "/GuardianLook.asset";
        public const string Evidence = "Docs/Hub/EchoRealms/evidence/B8c2";
        const string SkyShader = "Shirel/Echo/Stag Sky";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly Vector3 Bake = new(30f, 0, 35f);

        public const float HalfW = 30f, HalfD = 35f, SuperN = 6f, CapY = 29.75f, PanelBottom = 5f, RoomH = 30f;
        public const float PoolLevel = -.35f, PoolDepth = .3f;
        public static readonly Vector2 PoolCentre = new(-9f, 23f);
        const float PoolRx = 4.6f, PoolRz = 3.2f;
        public const uint RoomLayer = 1u << 4;
        /// Direction TOWARDS the overhead light (room space): high, from the south-east. Blender (0.30, -0.43, 0.85) in guardian_art.py.
        public static readonly Vector3 SunDir = new Vector3(.30f, .85f, -.43f).normalized;

        static float SS(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        public static float Q(float x, float z) => Mathf.Pow(Mathf.Pow(Mathf.Abs(x / HalfW), SuperN) + Mathf.Pow(Mathf.Abs(z / HalfD), SuperN), 1 / SuperN);
        static float Sq(float v) => v * v;
        static float Ell(float x, float z, float cx, float cz, float rx, float rz) => Mathf.Sqrt(Sq((x - cx) / rx) + Sq((z - cz) / rz));
        static float Bump(float x, float z, float cx, float cz, float rx, float rz) => 1 - SS(.35f, 1f, Ell(x, z, cx, cz, rx, rz));
        public static float PoolD(float x, float z) => Ell(x, z, PoolCentre.x, PoolCentre.y, PoolRx, PoolRz);

        // ---------------------------------------------------------------- landmarks (room x, z)
        public const float BasinFloor = -1.5f, GateZ = 8.5f;
        public static readonly float[] ChannelZ = { -4f, 0f, 4f };
        public const float LeverX = -13.6f, LeverDz = 1.7f;
        /// Target notch per lever (A, B, C): high, middle, low (the stain lines on the basin's west wall).
        public static readonly int[] LeverTarget = { 2, 1, 0 };
        /// The hidden temple: the old-waterfall niche in the west cliff pocket, front facing -Z (south).
        public const float NicheX = -24f, NicheZ = -15.6f;
        public static readonly Vector2[] Trough = { new(0, 9.1f), new(0, 13.2f), new(-3, 17f), new(-4.6f, 20.6f) };
        public static readonly Vector3 FallTop = new(-9f, 21.3f, 27.0f);

        static float SegToPoly(Vector2 p, Vector2[] poly)
        {
            float best = float.MaxValue;
            for (int i = 1; i < poly.Length; i++) best = Mathf.Min(best, SegDist(p, poly[i - 1], poly[i]));
            return best;
        }

        /// Raw gorge ground before paths, water and collars (room coords).
        public static float Source(float x, float z)
        {
            float ax = Mathf.Abs(x);
            float y = .25f * (Mathf.PerlinNoise(x * .08f + 3, z * .08f + 1) - .5f) + .12f * (Mathf.PerlinNoise(x * .3f + 7, z * .3f) - .5f);
            // sunken basin + the apron rising south to the terrace
            float basinY = z > -7f ? BasinFloor : Mathf.Lerp(BasinFloor, 0f, SS(-7f, -14f, z));
            float wB = (1 - SS(8.3f, 9.2f, ax)) * (1 - SS(7.9f, 8.7f, z));
            y = Mathf.Lerp(y, basinY, wB);
            // trenches under the open troughs (header trough, the three channels west of the culverts)
            y = Mathf.Lerp(y, -.5f, 1 - SS(.9f, 1.3f, SegToPoly(new Vector2(x, z), Trough)));
            foreach (float cz in ChannelZ) y = Mathf.Lerp(y, -.8f, (1 - SS(.95f, 1.3f, SegDist(new Vector2(x, z), new Vector2(-13.8f, cz), new Vector2(-22.6f, cz)))));
            // header pool at the waterfall foot
            y = Mathf.Lerp(y, -.65f, 1 - SS(.55f, 1f, PoolD(x, z)));
            // gorge walls: east from |x| 18.5, west from 22 (the channels reach -22), the cove pocket carved out
            float cove = 1 - SS(.6f, 1f, Ell(x, z, NicheX, NicheZ - 4f, 3.8f, 4.6f));
            y += 21f * Mathf.Pow(SS(18.5f, 27f, x), 1.2f);
            y += 21f * Mathf.Pow(SS(22f, 28.5f, -x), 1.2f) * (1 - cove) * (1 - .85f * SS(-18f, -22f, z));   // v07: low in the SW (cliffs E_C/N_A are the wall there; the smooth slope read as a blob)
            y += 7f * Bump(x, z, NicheX - .5f, NicheZ + 4.2f, 4.5f, 4f) * (1 - cove);           // rock behind the niche
            y += 1.6f * Bump(x, z, -18f, -18f, 3.5f, 10f);   // west buttress foot: the rock ridge Gd_RidgeE (v08) stands on it and screens the niche
            y = Mathf.Lerp(y, 0f, cove);
            // the niche apron + recess: flat at 0 (v02 trap: the rock bump and gorge foot buried half the opening)
            float apron = (1 - SS(3.4f, 4.6f, Mathf.Abs(x - NicheX))) * (1 - SS(NicheZ + 2.6f, NicheZ + 3.4f, z)) * SS(NicheZ - 9f, NicheZ - 6f, z);
            y = Mathf.Lerp(y, Mathf.Min(y, 0f), apron);
            // the reveal spur: a narrow cut through the gorge foot into the cove (walkable, walls stay either side)
            float rv = (1 - SS(1.3f, 2.6f, SegToPoly(new Vector2(x, z), Reveal))) * SS(-6f, -12f, x);
            y = Mathf.Lerp(y, Mathf.Min(y, .1f), rv);
            // north cliff with the door corridor, south cliffs either side of the door
            y += 20f * Mathf.Pow(SS(26.5f, 32f, z), 1.1f) * SS(3.5f, 9f, ax);
            y += 12f * Mathf.Pow(SS(-30.5f, -34.5f, z), 1.1f) * SS(3.5f, 9f, ax);
            // door landings at socket height (the collars force y 0)
            y = Mathf.Lerp(y, 0f, SS(29f, 33.5f, Mathf.Abs(z)) * (1 - SS(3f, 6f, ax)));
            float q = Q(x, z);
            float door = Mathf.Lerp(1, SS(2.2f, 7f, ax), SS(30f, 33.5f, Mathf.Abs(z)));
            y += door * (q > .95f ? (q - .95f) * 120f : 0);                                        // keeps rising at the shell: no legal foot
            return Mathf.Min(y, 29f);
        }

        // ---------------------------------------------------------------- routes (room x, z)
        public static readonly Vector2[] Main =
        {
            new(0,-33.5f), new(0,-27), new(4,-19), new(11.2f,-16f), new(12,-12.5f), new(12,-3), new(12,7), new(10,15), new(5,22), new(1,28), new(0,33.5f)
        };
        /// Down the apron to the reading spot on the basin floor (facing the clue wall).
        public static readonly Vector2[] SpurBasin = { new(4,-19), new(1,-12), new(0,-6), new(-3,0) };
        /// West terrace over the covered culverts, past the three levers.
        public static readonly Vector2[] SpurLevers = { new(0,-27), new(-6,-21), new(-12,-14.5f), new(-11f,-8.5f), new(-11.5f,8) };
        public static readonly Vector2[] Reveal = { new(0,-27), new(-8,-26.6f), new(-15,-27.0f), new(-20.5f,-26.8f), new(-23.4f,-22.5f), new(-24f,-19f) };
        public static Vector2[] PoolExits = { new(-11, 19.5f), new(-8, 19.5f) };   // recomputed in Prepare from the field

        static Vector3 K(Vector2 p) => new(p.x, Source(p.x, p.y), p.y);
        static Vector3[] ToBake(IEnumerable<Vector3> pts) => pts.Select(p => p + Bake).ToArray();

        const string Brief = "B8c The Sleeping Guardian: a temple door opens onto an overgrown runoff ruin in a damp green gorge after rain " +
            "(60 x 70 m): moss-covered stone channels, a dry sluice basin, ivy on broken walls, a thin waterfall high on the far side, and in the " +
            "middle a dormant stone sluice regulator with counterweights. Three counterweight levers set by the dry stain lines on the basin wall " +
            "wake it: water runs again and a cache behind the old waterfall opens. No creatures: the guardian is the machine.";

        [MenuItem("Tools/Reliquary/Echo B8c/Write Guardian sources and v01 request")]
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
            plan.name = "GuardianPlan";
            plan.seed = 1508;
            plan.size = new Vector2(2 * HalfW, 2 * HalfD);
            plan.sampleSpacing = .5f;
            plan.quadsPerTile = 80;
            plan.elevation = new Vector2(-3, 30f);
            plan.heightSource = HeightTexture(plan.elevation);
            plan.groundMaterial = m["Ground"]; plan.pathMaterial = m["Ground"]; plan.bankMaterial = m["Ground"];
            plan.paths = new[]
            {
                PathOf(SpurLevers.Select(K).ToArray(), 1.1f, 2f),
                PathOf(Reveal.Select(K).ToArray(), 1.1f, 2f),
                PathOf(SpurBasin.Select(K).ToArray(), 1.1f, 2f),
                PathOf(Main.Select(K).ToArray(), 1.3f, 2.5f,
                    new EchoSocketCollar { floor = Bake + new Vector3(0, 0, -HalfD), yaw = 0, halfSize = new Vector2(2.6f, 5.5f), blend = 2 },
                    new EchoSocketCollar { floor = Bake + new Vector3(0, 0, HalfD), yaw = 180, halfSize = new Vector2(2.6f, 5.5f), blend = 2 }),
            };
            plan.waters = new[] { new EchoWater { spline = PoolPrefab(), material = m["Water"], depth = PoolDepth, bankBlend = 1.5f, endBlend = 1.5f, noScatterMargin = 1 } };
            plan.scatter = Array.Empty<EchoScatterRule>();
            plan.fitted = Array.Empty<EchoFittedPiece>();
            string planPath = Sources + "/GuardianPlan.asset";
            var existing = AssetDatabase.LoadAssetAtPath<EchoBakePlan>(planPath);
            if (existing) { EditorUtility.CopySerialized(plan, existing); EditorUtility.SetDirty(existing); Object.DestroyImmediate(plan); plan = existing; }
            else AssetDatabase.CreateAsset(plan, planPath);
            AssetDatabase.SaveAssets();

            var field = new EchoBakeField(plan);
            float H(float x, float z) => Height(field, x, z);
            float minH = float.MaxValue, maxH = float.MinValue;
            for (int i = 0; i < (field.X + 1) * (field.Z + 1); i++) { float y = field.Vertex(i).y; minH = Mathf.Min(minH, y); maxH = Mathf.Max(maxH, y); }
            log.AppendLine($"Terrain height range {F(minH)} .. {F(maxH)} m");
            PoolExits = new[] { -10.5f, -8f }.Select(x =>
            {
                float z = PoolCentre.y;
                while (z > 10 && H(x, z) < PoolLevel + .03f) z -= .1f;
                return new Vector2(x, z - .35f);
            }).ToArray();
            log.AppendLine($"Pool exits {string.Join(" ", PoolExits.Select(p => $"({F(p.x)},{F(p.y)})"))}; basin floor {F(H(0, 0))}; apron {F(H(0, -10))}; lever ground {F(H(LeverX, 1.7f))}; niche ground {F(H(NicheX, NicheZ - 1))}");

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
            File.WriteAllText(Evidence + "/guardian_plan.json", JsonUtility.ToJson(studio, true));
            var built = Path.Combine(jobDir, version + "-built.json");
            if (File.Exists(built)) File.Delete(built);
            var request = new RoomStudioTools.Request { op = "build", version = version, brief = Brief, themeLevel = 1, plan = studio, name = "SleepingGuardian" };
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

        // Atlas rows (must match guardian_art.py; same 16-row layout as the Stag atlas so reused Stag meshes recolour):
        // shadow colour at u=0, lit colour at u=1, emission share of the lit end.
        public static readonly (string name, Color shade, Color lit, float glow)[] AtlasRows =
        {
            ("stone",    new Color(.22f, .29f, .28f), new Color(.86f, .82f, .64f), .50f),
            ("carving",  new Color(.10f, .13f, .12f), new Color(.30f, .32f, .29f), .08f),
            ("lichen",   new Color(.38f, .42f, .34f), new Color(.80f, .79f, .58f), .42f),
            ("moss",     new Color(.16f, .25f, .15f), new Color(.50f, .67f, .33f), .36f),
            ("grass",    new Color(.15f, .24f, .16f), new Color(.45f, .62f, .33f), .36f),
            ("wetstone", new Color(.14f, .17f, .16f), new Color(.40f, .43f, .40f), .30f),
            ("pine",     new Color(.07f, .14f, .12f), new Color(.22f, .35f, .25f), .24f),
            ("timber",   new Color(.15f, .12f, .10f), new Color(.44f, .35f, .26f), .22f),
            ("pale",     new Color(.50f, .54f, .46f), new Color(.90f, .91f, .80f), .55f),
            ("ygreen",   new Color(.36f, .42f, .20f), new Color(.74f, .78f, .38f), .5f),
            ("cushion",  new Color(.15f, .25f, .13f), new Color(.44f, .62f, .30f), .4f),
            ("bronze",   new Color(.34f, .20f, .10f), new Color(.82f, .54f, .28f), .55f),
            ("foam",     new Color(.46f, .60f, .60f), new Color(.88f, .95f, .93f), .7f),
            ("crust",    new Color(.70f, .68f, .58f), new Color(.95f, .93f, .84f), .75f),
            ("crystal",  new Color(.50f, .66f, .80f), new Color(.90f, .97f, 1.0f), .9f),
            ("tide",     new Color(.07f, .09f, .08f), new Color(.17f, .20f, .18f), .05f),
        };
        const int AtlasW = 128, AtlasRowsN = 16;
        static readonly Color Haze = new(.62f, .70f, .66f);

        static Dictionary<string, Material> Materials()
        {
            var atlas = Texture("GuardianAtlas", AtlasW, AtlasRowsN * 4, (u, v) => AtlasPixel(u, v, false, false), 128, true);
            var atlasGlow = Texture("GuardianAtlasGlow", AtlasW, AtlasRowsN * 4, (u, v) => AtlasPixel(u, v, true, false), 128, true);
            var farTex = Texture("GuardianAtlasFar", AtlasW, AtlasRowsN * 4, (u, v) => AtlasPixel(u, v, false, true), 128, true);
            var farGlow = Texture("GuardianAtlasFarGlow", AtlasW, AtlasRowsN * 4, (u, v) => AtlasPixel(u, v, true, true), 128, true);
            var stoneTex = Texture("GuardianStoneNoise", 256, 256, StonePixel);
            var flowTex = Texture("GuardianFlow", 64, 256, FlowPixel);
            var d = new Dictionary<string, Material>
            {
                ["Atlas"] = AtlasMat("GuardianAtlas", atlas, atlasGlow),
                ["AtlasFar"] = AtlasMat("GuardianAtlasFar", farTex, farGlow),
                ["GateStone"] = Lit("GuardianGateStone", new Color(.36f, .40f, .37f), .1f, stoneTex, new Vector2(.35f, .35f), new Color(.04f, .05f, .05f)),
                ["Ground"] = Lit("GuardianGround", Color.white, .12f, null, Vector2.one, Color.white),
                ["Water"] = WaterMaterial(),
                ["Flow"] = FlowMaterial(flowTex),
            };
            var sh = Shader.Find(SkyShader);
            d["Sky"] = SkyMaterial("GuardianProjection", sh, false);
            d["CameraSky"] = SkyMaterial("GuardianCameraSky", sh, true);
            AssetDatabase.SaveAssets();
            foreach (var mm in d.Values.Distinct()) Normalize(mm);
            AssetDatabase.SaveAssets();
            return d;
        }

        internal static void Normalize(Material m)
        {
            if (m && m.shader && m.shader.name == "Universal Render Pipeline/Lit")
            {
                if (m.GetColor("_EmissionColor").maxColorComponent > .001f) m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;   // trap: None strips _EMISSION
                BaseShaderGUI.SetMaterialKeywords(m, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords, null);
                EditorUtility.SetDirty(m);
            }
        }

        /// u = light exposure, v = row. Cool green shade in the deep end, a pale damp sheen at the lit end. The far variant
        /// is hazed toward the green-grey gorge haze (upper and far cliffs).
        static Color AtlasPixel(float u, float v, bool glow, bool far)
        {
            int row = Mathf.Clamp(Mathf.FloorToInt(v * AtlasRowsN), 0, AtlasRowsN - 1);
            var r = AtlasRows[row];
            float t = .2f + .8f * Mathf.Pow(u, .95f);
            var c = Color.Lerp(r.shade, r.lit, t);
            c = Color.Lerp(c, new Color(.20f, .28f, .27f), (1 - SS(0f, .35f, u)) * .25f);   // blue-green deep shade
            c = Color.Lerp(c, new Color(.95f, .94f, .84f), SS(.85f, 1f, u) * .15f);
            if (far) c = Color.Lerp(c, Haze, .42f);
            if (!glow) { c.a = 1; return c; }
            bool rock = row == 0 || row == 2 || row == 8 || row == 13;
            float e = r.glow * 1.2f * ((rock ? .7f : .3f) + (rock ? .3f : .7f) * SS(.2f, 1f, u)) * (far ? 1.15f : 1f);
            var g = c * e; g.a = 1;
            return g;
        }

        static Color StonePixel(float u, float v)
        {
            float n = Fbm(u, v, 23);
            float g = .8f + .3f * n;
            return new Color(g * .95f, g, g * .98f, 1);
        }

        /// Streaked water for the waterfall, the spill and the flowing channels (v = along the flow; tiles in v).
        static Color FlowPixel(float u, float v)
        {
            float s = .5f * TileNoise(u * 1, v * 1, 4, 81) + .3f * TileNoise(u * 2, v * 6, 12, 82) + .2f * TileNoise(u * 4, v * 16, 32, 83);
            float streak = SS(.45f, .8f, s);
            var c = Color.Lerp(new Color(.46f, .62f, .60f), new Color(.92f, .97f, .95f), streak * .85f);
            c.a = 1;
            return c;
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
            // B8c2: a brighter sky gap straight above the gorge (warm-white zenith) over cooler misty sides
            m.SetColor("_Zenith", new Color(.95f, .95f, .89f));
            m.SetColor("_Mid", new Color(.80f, .86f, .85f));
            m.SetColor("_Horizon", new Color(.70f, .78f, .75f));
            m.SetColor("_SunColor", new Color(1f, .96f, .86f));
            m.SetColor("_CloudColor", new Color(.96f, .97f, .95f));
            m.SetColor("_CloudShade", new Color(.62f, .68f, .70f));
            m.SetFloat("_CloudCover", .7f); m.SetFloat("_CloudScale", .55f);
            m.SetVector("_SunSize", new Vector4(.990f, .9965f, 0, 0));
            m.SetVector("_SunGlow", new Vector4(.6f, .45f, .25f, .05f));
            // B8c2: two misty ridge silhouettes high enough to show over the gorge rims, fading into the fog colour
            m.SetColor("_HillNear", new Color(.44f, .53f, .50f)); m.SetColor("_HillFar", new Color(.60f, .68f, .66f));
            m.SetVector("_HillHeight", new Vector4(.36f, .12f, .50f, .15f));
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
            // Damp gorge after rain: cool grey-green from the sky slot, green bounce from the moss.
            so.FindProperty("ambientSky").colorValue = new Color(.66f, .74f, .72f);
            so.FindProperty("ambientEquator").colorValue = new Color(.48f, .55f, .50f);
            so.FindProperty("ambientGround").colorValue = new Color(.24f, .28f, .22f);
            so.FindProperty("overrideFog").boolValue = true;
            so.FindProperty("fogMode").intValue = (int)FogMode.ExponentialSquared;
            so.FindProperty("fogColor").colorValue = Haze;
            so.FindProperty("fogDensity").floatValue = .013f;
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

        /// Studio pool water (the water validator contract): dark green, nearly opaque, a little sheen.
        static Material WaterMaterial()
        {
            var m = Lit("GuardianPoolWater", new Color(.20f, .30f, .29f, .94f), .9f, null, Vector2.one, new Color(.05f, .08f, .08f));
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

        /// Moving water (waterfall, spill, channels): opaque Lit with the streak texture as albedo + emission (reads bright in
        /// the shaded gorge without bloom); GuardianFlow scrolls _BaseMap_ST through a property block.
        static Material FlowMaterial(Texture2D tex)
        {
            var m = Lit("GuardianFlow", Color.white, .6f, tex, new Vector2(1, 1), new Color(.55f, .62f, .60f));
            m.SetTexture("_EmissionMap", tex);
            m.SetFloat("_Cull", 0);
            m.doubleSidedGI = true;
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
            var wrap = name.StartsWith("GuardianAtlas") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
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
            foreach (var band in new[] { Main, SpurBasin, SpurLevers, Reveal })
                for (int i = 1; i < band.Length; i++) best = Mathf.Min(best, SegDist(p, band[i - 1], band[i]));
            return best;
        }

        /// Painted gorge floor over the bake rectangle (UV0 = bake xz / plan size): wet green-grey moss mats, darker wet
        /// gravel at wall feet, pale worn paving on the terraces, the dark damp basin floor, moss patches, soft shade.
        static void GroundTextures(Func<float, float, float> H, List<(Vector2 p, float h, float r)> casters, Material ground)
        {
            const int w = 840, h = 980;
            var sd = new Vector2(-SunDir.x, -SunDir.z).normalized;
            var shadow = new float[w * h];
            foreach (var t in casters)
            {
                float len = Mathf.Min(10f, t.h * .7f);
                var a = t.p; var b = t.p + sd * len;
                float rad = t.r;
                int x0 = Mathf.Max(0, (int)((Mathf.Min(a.x, b.x) - rad - 1 + HalfW) / (2 * HalfW) * w)), x1 = Mathf.Min(w - 1, (int)((Mathf.Max(a.x, b.x) + rad + 1 + HalfW) / (2 * HalfW) * w));
                int z0 = Mathf.Max(0, (int)((Mathf.Min(a.y, b.y) - rad - 1 + HalfD) / (2 * HalfD) * h)), z1 = Mathf.Min(h - 1, (int)((Mathf.Max(a.y, b.y) + rad + 1 + HalfD) / (2 * HalfD) * h));
                for (int zi = z0; zi <= z1; zi++)
                    for (int xi = x0; xi <= x1; xi++)
                    {
                        var q = new Vector2((xi + .5f) / w * 2 * HalfW - HalfW, (zi + .5f) / h * 2 * HalfD - HalfD);
                        var ab = b - a; float tt = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(.001f, ab.sqrMagnitude));
                        float rr = rad * Mathf.Lerp(1f, .6f, tt);
                        float s = (1 - SS(rr * .6f, rr * 1.15f, SegDist(q, a, b))) * .45f;
                        int i = zi * w + xi;
                        shadow[i] = 1 - (1 - shadow[i]) * (1 - s);
                    }
            }
            var albedo = new Color[w * h]; var glow = new Color[w * h];
            for (int zi = 0; zi < h; zi++)
                for (int xi = 0; xi < w; xi++)
                {
                    float u = (xi + .5f) / w, v = (zi + .5f) / h;
                    float x = u * 2 * HalfW - HalfW, z = v * 2 * HalfD - HalfD;
                    float n = Fbm(u * 3, v * 3.5f, 22), fine = TileNoise(u * 40, v * 47, 64, 32);
                    // B8c2 blended floor: moss turf, dark wet soil, grey gravel with grain, bright moss mats, leaf litter speckle
                    float grain = TileNoise(u * 90, v * 105, 128, 61), grain2 = TileNoise(u * 150 + .3f, v * 175, 256, 62);
                    var c = Color.Lerp(new Color(.27f, .37f, .24f), new Color(.40f, .52f, .31f), n);                 // damp moss turf
                    float soil = SS(.52f, .66f, Fbm(u * 4 + 9, v * 4.5f, 47));
                    c = Color.Lerp(c, new Color(.22f, .21f, .17f) * (.85f + .3f * grain), soil * .75f);              // wet dark soil
                    float gravel = SS(.56f, .7f, Fbm(u * 5 + 3, v * 5, 42));
                    var grav = Color.Lerp(new Color(.36f, .37f, .34f), new Color(.58f, .58f, .53f), SS(.45f, .75f, grain2));
                    c = Color.Lerp(c, grav, gravel * .8f);                                                            // grey gravel, speckled
                    float moss = SS(.6f, .72f, Fbm(u * 7 + 11, v * 7 + 5, 52));
                    c = Color.Lerp(c, new Color(.42f, .60f, .27f) * (.9f + .2f * fine), moss * .7f);                  // bright moss mats
                    c = Color.Lerp(c, new Color(.50f, .47f, .30f), SS(.82f, .9f, grain) * .35f * (1 - gravel));       // leaf litter / straw speckle
                    c *= .88f + .2f * fine;
                    float rd = RouteDist(x, z) + (n - .5f) * .7f;
                    float path = 1 - SS(.8f, 1.6f, rd);
                    // worn path: irregular stones half sunk in mud and gravel (no regular joint grid)
                    float cellN = Fbm(u * 26, v * 30, 93), cellE = Mathf.Abs(Mathf.Repeat(cellN * 7f, 1f) - .5f);
                    var pave = Color.Lerp(new Color(.50f, .51f, .45f), new Color(.66f, .66f, .58f), SS(.3f, .7f, Fbm(u * 40, v * 46, 94))) * (.85f + .2f * fine);
                    pave = Color.Lerp(pave, new Color(.26f, .27f, .22f), SS(.36f, .48f, cellE) * .7f);
                    pave = Color.Lerp(pave, grav * .9f, SS(.5f, .7f, Fbm(u * 9 + 5, v * 9, 95)) * .6f);
                    c = Color.Lerp(c, pave, path * .75f);
                    // puddles on and beside the paths: dark wet rim, a pale sky sheen offset towards the far side
                    float pud = SS(.70f, .74f, Fbm(u * 11 + 1, v * 12 + 4, 99)) * (1 - SS(1.2f, 2.4f, rd));
                    float sheen = SS(.73f, .76f, Fbm(u * 11 + 1 - .004f, v * 12 + 4 - .006f, 99));
                    c = Color.Lerp(c, Color.Lerp(new Color(.15f, .18f, .18f), new Color(.62f, .70f, .70f), sheen * .8f), pud);
                    // basin floor: dark damp flags with puddle darkening
                    float ax = Mathf.Abs(x);
                    float inBasin = (1 - SS(7.8f, 8.3f, ax)) * (1 - SS(7.3f, 7.8f, z)) * SS(-7.8f, -7f, z);
                    var bf = new Color(.30f, .34f, .31f) * (.85f + .25f * fine);
                    bf = Color.Lerp(bf, new Color(.16f, .20f, .19f), SS(.55f, .7f, Fbm(u * 6 + 7, v * 6, 91)) * .8f);
                    c = Color.Lerp(c, bf, inBasin);
                    // wet dark gravel at the feet of the gorge walls and round the pool
                    float hx = H(x + .5f, z) - H(x - .5f, z), hz = H(x, z + .5f) - H(x, z - .5f);
                    var nrm = new Vector3(-hx, 1, -hz).normalized;
                    float steep = 1 - nrm.y;
                    float strata = .85f + .25f * Mathf.Sin(H(x, z) * 2.2f + 3 * Fbm(u * 6, v * 6, 71));
                    var rockC = Color.Lerp(new Color(.50f, .52f, .46f), new Color(.38f, .47f, .32f), SS(.55f, .7f, Fbm(u * 6 + 2, v * 6, 72))) * strata;
                    c = Color.Lerp(c, rockC * (.85f + .3f * fine), SS(.3f, .55f, steep));                             // B8c2: lighter banded rock on steep faces (was a dark flat value)
                    pud *= 1 - SS(.1f, .2f, steep);
                    float foot = SS(.2f, 2.5f, H(x, z)) * (1 - SS(.3f, .5f, steep));
                    float wetPool = 1 - SS(1f, 1.4f, PoolD(x, z));
                    c = Color.Lerp(c, new Color(.18f, .22f, .20f) * (.9f + .2f * fine), Mathf.Max(wetPool * .8f, 0));
                    float sunlit = Mathf.Clamp01(Vector3.Dot(nrm, SunDir) * 1.2f + .05f) * (1 - shadow[zi * w + xi]);
                    // the gorge floor gets less light near the walls (overhang/occlusion), more in the middle
                    float open = 1 - SS(10f, 20f, ax) * .5f;
                    sunlit *= open;
                    var shaded = Color.Lerp(c * .6f, new Color(.20f, .27f, .26f), .25f);
                    var col = Color.Lerp(shaded, c, Mathf.Lerp(.42f, 1f, sunlit + .25f * steep));
                    col.a = 1;
                    albedo[zi * w + xi] = col;
                    var e = c * ((.12f + .34f * sunlit + .12f * steep) * (1 - wetPool * .5f) + .35f * pud * sheen); e.a = 1;   // puddle sheen glows a little (no reflections in this shader setup)
                    glow[zi * w + xi] = e;
                    _ = foot;
                }
            var at = SaveTex("GuardianGroundPaint", w, h, albedo);
            var gt = SaveTex("GuardianGroundGlow", w, h, glow);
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
            const int w = 121, h = 141;
            var pixels = new Color[w * h];
            for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                float gx = (x + .5f) / w * 2 * HalfW - HalfW, gz = (z + .5f) / h * 2 * HalfD - HalfD;
                float v = Mathf.InverseLerp(elevation.x, elevation.y, Source(gx, gz));
                pixels[z * w + x] = new Color(v, v, v, 1);
            }
            string path = Sources + "/GuardianHeight.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!tex)
            {
                tex = new Texture2D(w, h, TextureFormat.RGBAFloat, false, true) { name = "GuardianHeight", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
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
            var root = new GameObject("Guardian pool declaration");
            var spline = root.AddComponent<WaterSplineData>();
            for (int i = 0; i < 9; i++)
            {
                float x = PoolCentre.x - 4.0f + i * 8f / 8f;
                float wdt = Mathf.Max(1.2f, 2.8f * Mathf.Sqrt(Mathf.Max(.1f, 1 - Sq((x - PoolCentre.x) / 4.4f))));
                var p = new Vector3(x, PoolLevel, PoolCentre.y + .2f * Mathf.Sin(x * .7f)) + Bake;
                spline.AddPoint(new WaterSplinePoint(p - Vector3.up * PoolDepth, Vector3.up, wdt * (1 + .08f * Mathf.Sin(x * 1.3f)), wdt * (1 + .08f * Mathf.Cos(x)), PoolDepth));
            }
            return SavePrefab(root, Sources + "/GuardianPool.prefab").GetComponent<WaterSplineData>();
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
        internal static string Model(string n) => n.StartsWith("Stag_") ? $"{StagMeshes}/{n}.fbx" : $"{Meshes}/{n}.fbx";
        internal static string MatPath(string n) => $"{Mats}/{n}.mat";
        static RoomStudioTools.Piece Block(string name, Vector3 position, float yaw, Vector3 size, string material, bool collide = true) => new()
            { kind = "block", name = name, position = position, rotation = new Vector3(0, yaw, 0), size = size, material = material, collision = collide };
        static RoomStudioTools.Piece Prefab(string name, string model, Vector3 position, float scale, string material, bool collide) => new()
            { kind = "prefab", name = name, asset = Model(model), position = position, rotation = Vector3.zero, size = Vector3.one * scale, material = material, collision = collide };

        /// Returns the shade casters (xz, height, radius) for the ground paint.
        static List<(Vector2 p, float h, float r)> Pieces(List<RoomStudioTools.Piece> pieces, Func<float, float, float> H, StringBuilder log)
        {
            string atlas = MatPath("GuardianAtlas"), far = MatPath("GuardianAtlasFar"), gate = MatPath("GuardianGateStone");
            float Ground(float x, float z, float r)
            {
                float lo = H(x, z);
                for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4; lo = Mathf.Min(lo, H(x + Mathf.Cos(a) * r, z + Mathf.Sin(a) * r)); }
                return lo;
            }
            var casters = new List<(Vector2 p, float h, float r)>();
            var keepOut = new List<(Vector2 p, float r)>
            {
                (new Vector2(0, 0), 10.5f), (new Vector2(NicheX, NicheZ - 2), 5f), (new Vector2(0, -31f), 4f), (new Vector2(0, 31f), 4f),
                (new Vector2(-17f, 0), 6f), (PoolCentre, 5.5f),
            };

            // Doorways: the gate wall around each generated 2.845 x 3.92 opening + the Stag masonry relief (recoloured).
            foreach (var (tag, sz) in new[] { ("S", -1f), ("N", 1f) })
            {
                float zc = sz * (HalfD - .75f);
                pieces.Add(Block($"Gate stone west {tag}", new Vector3(-3.7112f, 2.7f, zc), 0, new Vector3(4.578f, 6.6f, 1.5f), gate));
                pieces.Add(Block($"Gate stone east {tag}", new Vector3(3.7112f, 2.7f, zc), 0, new Vector3(4.578f, 6.6f, 1.5f), gate));
                pieces.Add(Block($"Gate stone head {tag}", new Vector3(0, 4.96f, zc), 0, new Vector3(2.845f, 2.08f, 1.5f), gate));
                pieces.Add(Prefab($"Gate masonry {tag}", tag == "S" ? "Stag_GateWall_S" : "Stag_GateWall_N", new Vector3(0, 0, sz * (HalfD - 1.5f)), 1f, atlas, true));
            }

            // Sky projection (replaced by the smooth bowl in PostBuild).
            {
                const float t = .1f;
                float midY = (CapY + PanelBottom) / 2, hgt = CapY - PanelBottom, ix = HalfW - .15f, iz = HalfD - .15f;
                string sky = MatPath("GuardianProjection");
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

            // The machine: basin walls, regulator frame (the slab, weights and ropes are added in PostBuild), header trough.
            pieces.Add(Prefab("Basin masonry", "Gd_Basin", new Vector3(0, 0, 0), 1f, atlas, true));
            pieces.Add(Prefab("Basin paving", "Gd_BasinFloor", new Vector3(0, 0, 0), 1f, atlas, false));   // v09: no collider (terrain is the floor)
            pieces.Add(Prefab("Regulator frame", "Gd_GateFrame", new Vector3(0, 0, GateZ), 1f, atlas, true));
            pieces.Add(Prefab("Header trough", "Gd_HeaderTrough", new Vector3(0, 0, 0), 1f, atlas, true));
            casters.Add((new Vector2(-4.45f, GateZ), 9f, 1.6f)); casters.Add((new Vector2(4.45f, GateZ), 9f, 1.6f));
            // Channels: culvert covers under the lever terrace, open troughs to the west; levers on the north banks.
            for (int i = 0; i < 3; i++)
            {
                float cz = ChannelZ[i];
                pieces.Add(Prefab($"Culvert {"ABC"[i]}", "Gd_Culvert", new Vector3(-9.2f, H(-11.5f, cz) , cz), 1f, atlas, true));
                pieces.Add(Prefab($"Channel {"ABC"[i]}", "Gd_Channel", new Vector3(-14f, Mathf.Max(0, H(-14.5f, cz + 1.4f)) - .02f, cz), 1f, atlas, true));
                pieces.Add(Prefab($"Lever {"ABC"[i]}", "Gd_LeverBase", new Vector3(LeverX, Ground(LeverX, cz + LeverDz, .7f) - .02f, cz + LeverDz), 1f, atlas, true));
                casters.Add((new Vector2(LeverX, cz + LeverDz), 2f, .8f));
            }
            // The waterfall cliff top lip, the foam at its foot, the pool shore stones (Stag kit, recoloured).
            pieces.Add(Prefab("Waterfall lip", "Gd_FallLip", FallTop + new Vector3(0, 0, .5f), 1f, atlas, false));
            pieces.Add(Prefab("Waterfall foam", "Gd_FallFoam", new Vector3(FallTop.x, PoolLevel + .02f, FallTop.z - 1.0f), 1f, atlas, false));
            {
                var srng = new System.Random(3208);
                for (int k = 0; k < 9; k++)
                {
                    float ang = Mathf.PI * (.05f + .9f * k / 8f) + Mathf.PI;   // south half of the pool rim
                    var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    float r = 1.5f;
                    while (r < 8f && H(PoolCentre.x + dir.x * r * PoolRx / PoolRz, PoolCentre.y + dir.y * r) < PoolLevel + .02f) r += .1f;
                    var p = PoolCentre + new Vector2(dir.x * r * PoolRx / PoolRz, dir.y * r);
                    bool exitLane = PoolExits.Any(e => Mathf.Abs(p.x - e.x) < 1.4f);
                    if (exitLane || srng.NextDouble() < .2) continue;
                    var piece = Prefab($"Pool shore {k:D2}", (k % 3) switch { 0 => "Stag_Shore_A", 1 => "Stag_Shore_B", _ => "Stag_Shore_C" }, new Vector3(p.x, PoolLevel + .1f, p.y), .9f, atlas, false);
                    var toPool = PoolCentre - p; piece.rotation = new Vector3(0, Mathf.Atan2(toPool.x, toPool.y) * Mathf.Rad2Deg, 0);
                    pieces.Add(piece);
                }
            }

            // The hidden temple: the old-waterfall niche set in the west pocket (front -Z), cache crystal + shutter in PostBuild.
            {
                float gy = Ground(NicheX, NicheZ - .8f, 1.5f);
                pieces.Add(Prefab("Temple seal surround", "Gd_Niche", new Vector3(NicheX, gy, NicheZ), 1f, atlas, true));
                log.AppendLine($"niche: ground {F(gy)} at ({F(NicheX)},{F(NicheZ)})");
            }

            // Gorge cliffs: west wall faces east (Gd_CliffE_*), east wall faces west (Gd_CliffW_*), north wall faces south
            // (Gd_CliffS_*), the south end faces north (Gd_CliffN_A). Placed on the rising ground, upper rows far-atlas.
            var cliffs = new (string model, float x, float z, bool farMat)[]
            {
                ("Gd_CliffW_A", 20.2f, -20f, false), ("Gd_CliffW_B", 19.8f, -5f, false), ("Gd_CliffW_A", 20.2f, 9f, false), ("Gd_CliffW_B", 20f, 22f, true),
                ("Gd_CliffE_A", -23.6f, 4.5f, false), ("Gd_CliffE_B", -22.5f, 17f, true), ("Gd_CliffE_B", -24.3f, -7.5f, false),
                ("Gd_CliffS_A", -12f, 27.9f, false), ("Gd_CliffS_B", 12f, 28.4f, true),
                ("Gd_CliffN_A", -11.2f, -32.6f, false), ("Gd_CliffN_A", 11.6f, -32.6f, false),   // v05: closer to the door (hides the bare terrain slope)
                ("Gd_CliffE_C", -27.0f, -25f, false), ("Gd_CliffN_A", -23f, -33f, false),   // v06: SW corner (smooth gorge slope showed behind the reveal path)
                ("Gd_CliffRidge", -23f, -8.9f, false),   // v03/v06: free-standing ridge (rock both sides) screens the niche from the lever terrace, main path and door N
                ("Gd_RidgeE", -18.1f, -18f, false),   // B8c2: 1 m north (the gorge-kit ridge back reached the reveal spur capsule)   // v08: the buttress as a rock ridge (the smooth 6.5 m terrain mound read as a blob)
            };
            int ci = 0;
            foreach (var c in cliffs)
            {
                float gy = Mathf.Min(H(c.x, c.z), Ground(c.x, c.z, 2.5f)) - 1.2f;
                float cs = c.model == "Gd_CliffE_B" && c.z < -5f ? .8f : 1f;   // v10: lower top near the west shell (roof sweep orbit eyes left the sky bowl)
                var cm = AssetDatabase.LoadAssetAtPath<GameObject>(Model(c.model));
                float ctop = cm ? cm.GetComponentInChildren<MeshFilter>().sharedMesh.bounds.max.y : 0;
                float capTop = Mathf.Abs(c.z) > 30f && Mathf.Abs(c.x) > 20f ? 12f : Mathf.Abs(c.z) > 30f || c.model == "Gd_CliffE_C" ? 15f : Mathf.Abs(c.x) > 21.5f ? 18f : 20.5f;   // near the shell the orbit eye must stay below the bowl's cap curve
                if (ctop > 0 && gy + ctop * cs > capTop) cs = Mathf.Max(.65f, (capTop - gy) / ctop);
                if (cm) gy = Mathf.Max(gy, -2.95f - cm.GetComponentInChildren<MeshFilter>().sharedMesh.bounds.min.y * cs);   // placement envelope floor is y -3 (floor audit: footprint_vertical_bounds)
                pieces.Add(Prefab($"Cliff {++ci:D2}", c.model, new Vector3(c.x, gy, c.z), cs, c.farMat ? far : atlas, true));
            }
            // West buttress face (screens the niche) and the rock behind the niche: boulders from the Stag kit.
            var rocks = new (string model, float x, float z, float s)[]
            {
                ("Stag_Rock_C", -16.6f, -13.2f, .9f), ("Stag_Rock_A", -15.6f, -21.5f, 1.0f), ("Stag_Rock_A", -15.9f, -17.6f, 1.1f),   // v08: boulders at the ridge foot
                ("Stag_Rock_A", 16.5f, -24f, 1.1f), ("Stag_Rock_B", 15.8f, 18f, 1f),
                ("Stag_Rock_B", 9.5f, -26.5f, .9f), ("Stag_Rock_C", 17f, 1f, .8f),
            };
            int ri = 0;
            foreach (var r in rocks)
            {
                pieces.Add(Prefab($"Rock {++ri:D2}", r.model, new Vector3(r.x, Ground(r.x, r.z, 1.4f * r.s) - .1f, r.z), r.s, atlas, true));
                keepOut.Add((new Vector2(r.x, r.z), (r.model == "Stag_Rock_C" ? 3.2f : 1.8f) * r.s + 1));
                casters.Add((new Vector2(r.x, r.z), (r.model == "Stag_Rock_C" ? 2.6f : 1f) * r.s, (r.model == "Stag_Rock_C" ? 2.6f : 1.2f) * r.s));
            }
            // Broken ivy walls: framing the south door view, on the terraces.
            var walls = new (string model, float x, float z)[]
            {
                ("Gd_RuinWall_X", -6.5f, -32f), ("Gd_RuinWall_X", 7f, -24.5f), ("Gd_RuinWall_Y", 16.6f, -10f), ("Gd_RuinWall_Y", -15.8f, 14f),
                ("Gd_RuinWall_X", 14.5f, 23.5f), ("Gd_RuinWall_Y", -5.5f, 14.5f),
            };
            int wi = 0;
            foreach (var wl in walls)
            {
                float rd = RouteDist(wl.x, wl.z);
                if (rd < 3.2f) { log.AppendLine($"wall {wl.model} at {wl.x},{wl.z} too close to a route ({F(rd)})"); continue; }
                pieces.Add(Prefab($"Ruin masonry {++wi:D2}", wl.model, new Vector3(wl.x, Ground(wl.x, wl.z, 2f) - .05f, wl.z), 1f, atlas, true));
                keepOut.Add((new Vector2(wl.x, wl.z), 3.5f));
                casters.Add((new Vector2(wl.x, wl.z), 3f, 1.6f));
            }
            // A few dark conifers high on the gorge rims (far atlas, collider-free) for scale.
            var pines = new (float x, float z, float s)[] { (25.5f, -12f, 1.2f), (26f, 14f, 1.1f), (-27f, 9f, 1.2f), (-26.5f, -2f, 1.0f), (-9.5f, 32f, 1.1f), (8f, 31.8f, 1.15f) };
            int pi = 0;
            foreach (var p in pines)   // B8c2 v14: pine 05 moved west, the north-gate camera (pushed up by the gorge-kit collider) met it
                pieces.Add(Prefab($"Pine rim {++pi:D2}", pi % 2 == 0 ? "Stag_Pine_A" : "Stag_Pine_B", new Vector3(p.x, Ground(p.x, p.z, .6f) - .1f, p.z), p.s, far, false));

            // Moss cushions (the Stag heather/wild cushions recolour to moss rows) in beds near viewpoints, collider-free.
            {
                var crng = new System.Random(2508);
                float C() => (float)crng.NextDouble();
                var orbitEyes = new List<Vector2>();
                foreach (var band in new[] { Main, SpurBasin, SpurLevers, Reveal })
                    for (int i = 1; i < band.Length; i++)
                    {
                        int n = Mathf.CeilToInt(Vector2.Distance(band[i - 1], band[i]) / .5f);
                        for (int k = 0; k <= n; k++)
                        {
                            var f = Vector2.Lerp(band[i - 1], band[i], k / (float)n);
                            float py = H(f.x, f.y) + 2.35f + 1.53f;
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
                    if (Mathf.Abs(p.x) > 19f || Mathf.Abs(p.y) > 30f || PoolD(p.x, p.y) < 1.15f) return false;
                    if (RouteDist(p.x, p.y) < routeGap) return false;
                    foreach (var e in orbitEyes) if ((e - p).sqrMagnitude < 2.2f * 2.2f) return false;
                    if (keepOut.Any(k => Vector2.Distance(p, k.p) < k.r * .85f)) return false;
                    float h0 = H(p.x, p.y), spread = 0;
                    for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4; spread = Mathf.Max(spread, Mathf.Abs(H(p.x + Mathf.Cos(a), p.y + Mathf.Sin(a)) - h0)); }
                    return spread < .45f;
                }
                var beds = new List<Vector2> { new(-4f, -30f), new(4.5f, -29.5f), new(-5f, -20f), new(8f, -18f), new(15f, -16f), new(-14f, -4f), new(15.5f, 4f), new(14f, 13f), new(-8f, 18f), new(3f, 18f), new(-15f, 6f), new(-3f, -24f) };
                int cushions = 0;
                foreach (var c in beds)
                {
                    int n = 4 + crng.Next(4);
                    for (int i = 0; i < n; i++)
                    {
                        var p = c + new Vector2(C() * 4.5f - 2.25f, C() * 4.5f - 2.25f);
                        if (!Ok(p, 2.4f)) continue;
                        float h0 = H(p.x, p.y);
                        float hx = H(p.x + .6f, p.y) - H(p.x - .6f, p.y), hz = H(p.x, p.y + .6f) - H(p.x, p.y - .6f);
                        var tilt = Quaternion.FromToRotation(Vector3.up, new Vector3(-hx / 1.2f, 1, -hz / 1.2f).normalized).eulerAngles;
                        string cm = C() < .6f ? (C() < .5f ? "Stag_Heather_A" : "Stag_Heather_B") : (C() < .5f ? "Stag_Wild_A" : "Stag_Wild_B");
                        var piece = Prefab($"Cushion {++cushions:D3}", cm, new Vector3(p.x, h0 - .01f, p.y), 1f + .5f * C(), atlas, false);
                        piece.rotation = new Vector3(tilt.x, 0, tilt.z);
                        pieces.Add(piece);
                    }
                }
                // B8c2 ground dressing in groups (collider-free): fern clumps at wall/rock feet, wet stone scatters, puddle decals
                // on flat spots at the path edges. Own RNG so the cushion layout above is unchanged.
                var drng = new System.Random(2512);
                float D() => (float)drng.NextDouble();
                float Flat(Vector2 p, float r)
                {
                    float h0 = H(p.x, p.y), spread = 0;
                    for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4; spread = Mathf.Max(spread, Mathf.Abs(H(p.x + Mathf.Cos(a) * r, p.y + Mathf.Sin(a) * r) - h0)); }
                    return spread;
                }
                int ferns = 0, stones = 0, puddles = 0;
                var fernBeds = new List<Vector2> { new(-17f, 10f), new(16.5f, -6f), new(15.5f, 19f), new(-14.5f, -19.5f), new(17.5f, 9f), new(-6.5f, -28.5f), new(6.5f, -27.5f), new(-12f, 21f), new(9.5f, 20.5f), new(-16.5f, 2f), new(17f, -18f), new(-9.5f, -12f), new(-18f, -4f), new(18f, 0f), new(-17f, 16f), new(17.5f, -12f), new(-4f, -31.5f), new(4.5f, -31.5f), new(13f, 24.5f), new(-14f, 24.5f), new(-6.5f, 28.5f), new(6.5f, 28.5f), new(-5.5f, 6f), new(18f, 14f) };   // v13: more beds (v12 had 8 ferns)
                foreach (var c in fernBeds)
                    for (int i = 0, n = 3 + drng.Next(3); i < n; i++)
                    {
                        var p = c + new Vector2(D() * 3.6f - 1.8f, D() * 3.6f - 1.8f);
                        if (!Ok(p, 2.0f)) continue;
                        var piece = Prefab($"Fern {++ferns:D3}", D() < .55f ? "Gd_Fern_A" : "Gd_Fern_B", new Vector3(p.x, H(p.x, p.y) - .04f, p.y), 1.3f + .6f * D(), atlas, false);
                        piece.rotation = new Vector3(0, D() * 360, 0); pieces.Add(piece);
                    }
                var stoneSpots = new List<Vector2> { new(2.2f, -22f), new(-3.5f, -16f), new(14.2f, -1f), new(13.8f, 11f), new(7f, 18.5f), new(-2.5f, 25.5f), new(-10f, -17f), new(-13.2f, 11.5f), new(9f, -9.5f), new(-19f, -26f), new(3.5f, 29.5f), new(-4.5f, 19.5f) };
                foreach (var c in stoneSpots)
                {
                    var p = c + new Vector2(D() - .5f, D() - .5f);
                    if (RouteDist(p.x, p.y) < 1.9f || keepOut.Any(k => Vector2.Distance(p, k.p) < k.r * .8f) || orbitEyes.Any(e => (e - p).sqrMagnitude < 1.6f * 1.6f) || Flat(p, 1.2f) > .5f) continue;
                    var piece = Prefab($"Stones {++stones:D2}", D() < .5f ? "Gd_Pebbles_A" : "Gd_Pebbles_B", new Vector3(p.x, H(p.x, p.y) - .03f, p.y), .9f + .5f * D(), atlas, false);
                    piece.rotation = new Vector3(0, D() * 360, 0); pieces.Add(piece);
                }
                var puddleSpots = new List<Vector2> { new(1.4f, -24.5f), new(6.6f, -17.8f), new(13.4f, -7f), new(10.8f, 3.5f), new(11.2f, 12.5f), new(6.5f, 21f), new(-4.2f, -24f), new(-9.8f, -16.2f), new(2f, 30f), new(-1.5f, -30.5f) };
                foreach (var c in puddleSpots)
                {
                    if (Flat(c, 1.3f) > .12f || keepOut.Any(k => Vector2.Distance(c, k.p) < k.r * .7f) || Mathf.Abs(c.x) > 19f) continue;
                    var piece = Prefab($"Puddle {++puddles:D2}", D() < .5f ? "Gd_Puddle_A" : "Gd_Puddle_B", new Vector3(c.x, H(c.x, c.y) - .02f, c.y), .9f + .3f * D(), atlas, false);
                    piece.rotation = new Vector3(0, D() * 360, 0); pieces.Add(piece);
                }
                log.AppendLine($"B8c2 dressing: ferns {ferns}, stone groups {stones}, puddles {puddles}");
                log.AppendLine($"Cushions: {cushions}. {Clearance(pieces)}");
            }
            return casters;
        }

        /// Diagnostic: baked-field triangles over 25 deg within `reach` m of each route band (what the Studio build checks).
        public static string RouteGradeReport(float reach = 1.4f)
        {
            var plan = AssetDatabase.LoadAssetAtPath<EchoBakePlan>(Sources + "/GuardianPlan.asset");
            var f = new EchoBakeField(plan);
            var sb = new StringBuilder();
            foreach (var (name, band) in new[] { ("main", Main), ("basin", SpurBasin), ("levers", SpurLevers), ("reveal", Reveal) })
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
                            var cr = Vector3.Cross(q - p, r - p);
                            float deg = Vector3.Angle(cr.normalized * (cr.y < 0 ? -1 : 1), Vector3.up);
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
            foreach (var p in pieces.Where(p => p.kind == "prefab" && (p.asset.Contains("Rock") || p.asset.Contains("RuinWall") || p.asset.Contains("Cliff"))))
            {
                float r = (p.asset.Contains("Rock_C") ? 3.2f : p.asset.Contains("Rock_A") ? 1.6f : p.asset.Contains("Rock") ? .9f : p.asset.Contains("RuinWall") ? 3f : 5f) * p.size.x;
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
            mainPts[0] = new Vector3(0, 0, -HalfD + 1.5f); mainPts[^1] = new Vector3(0, 0, HalfD - 1.5f);
            var eyes = Main.Skip(1).Take(Main.Length - 2).Concat(Reveal.Skip(1)).Concat(SpurBasin.Skip(1)).Concat(SpurLevers.Skip(1))
                .Concat(PoolExits).Select(p => At(p.x, p.y)).ToArray();
            var checks = new EchoValidationPlan
            {
                hiddenSurfaces = new[] { "Ceiling", "Walls" },
                routes = new[]
                {
                    Band("Main S-N: south gate, east terrace past the basin and the regulator, north gate", 2.0f, mainPts),
                    Band("Basin spur: down the apron to the reading spot on the basin floor", 1.6f, Dense(SpurBasin)),
                    Band("Lever terrace: over the covered culverts past the three levers", 1.6f, Dense(SpurLevers)),
                    Band("Reveal spur: round the west buttress into the old-waterfall pocket", 1.6f, Dense(Reveal)),
                },
                features = Array.Empty<EchoValidationPlan.Band>(),
                waters = new[]
                {
                    new EchoValidationPlan.Water
                    {
                        surface = "BakedTerrain/Fitted water/Water_00 crossing", level = PoolLevel, maxDepth = .36f, followSurface = true,
                        exits = PoolExits.Select(p => At(p.x, p.y)).ToArray()
                    }
                },
                elevatedEyes = eyes,
            };
            return new RoomStudioTools.Plan
            {
                title = "The Sleeping Guardian",
                concept = "A temple door opens onto an overgrown runoff ruin in a damp green gorge after rain: layered cliffs, moss and ivy hide the shell; the temple shows only as a carved niche behind the old waterfall in a hidden west pocket.",
                focalFeature = "A dormant stone sluice regulator (two towers, a gate slab, a beam with hanging counterweights) above a dry sunken basin, with a thin waterfall high on the far cliff.",
                gameplay = "Read the dry stain lines on the basin's west wall; set the three counterweight levers to match; the server wakes the regulator: water runs and the old-waterfall niche opens.",
                routes = new[] { "main S-N along the east terrace", "basin spur to the reading spot", "lever terrace", "reveal spur round the west buttress" },
                elevations = new[] { BasinFloor, 0, PoolLevel },
                width = 2 * HalfW, depth = 2 * HalfD, height = RoomH,
                doors = new[] { "south", "north" },
                hideShell = new[] { "Floor" },
                pieces = pieces.ToArray(),
                views = SleepingGuardianViews.StudioViews(),
                roomKind = RoomStudioKind.OutdoorIllusion,
                validationMode = RoomStudioCapabilities.ValidationMode.Echo,
                echoProfile = Profile,
                ownsRoomLights = true,
                bakePlan = bakePlan,
                bakeOffset = -Bake,
                waterOrigins = new[] { new RoomStudioTools.WaterOrigin { mesh = "Water_00", point = new Vector3(PoolCentre.x, PoolLevel, PoolCentre.y) } },
                placement = new RoomStudioTools.Envelope { min = new Vector3(-HalfW, -3, -HalfD), max = new Vector3(HalfW, RoomH + .3f, HalfD) },
                cameraVolume = new RoomStudioTools.Envelope { min = new Vector3(-HalfW + .65f, -2.9f, -HalfD + .65f), max = new Vector3(HalfW - .65f, RoomH - .4f, HalfD - .65f) },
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
    public static class SleepingGuardianViews
    {
        public static readonly (string name, Vector3 eye, Vector3 target)[] Views =
        {
            ("door_S", new Vector3(0, 1.75f, -33.6f), new Vector3(0f, 3.0f, 8f)),
            ("door_N", new Vector3(0, 1.75f, 33.6f), new Vector3(0f, 1.0f, -6f)),
            ("hero", new Vector3(3f, 2.2f, -15f), new Vector3(0f, 4.0f, 8.5f)),
            ("basin_clue", new Vector3(-1.5f, .25f, 0f), new Vector3(-8f, -.55f, 0f)),
            ("levers", new Vector3(-9.6f, 2.3f, -9.5f), new Vector3(-13.6f, 1.2f, 2f)),
            ("lever_A", new Vector3(-10.4f, 2.1f, -4.2f), new Vector3(-13.6f, 1.5f, -2.3f)),
            ("lever_B", new Vector3(-10.4f, 2.1f, -.2f), new Vector3(-13.6f, 1.5f, 1.7f)),
            ("lever_C", new Vector3(-10.4f, 2.1f, 3.8f), new Vector3(-13.6f, 1.5f, 5.7f)),
            ("channels", new Vector3(-11.5f, 3.2f, -9f), new Vector3(-19f, 0f, 2f)),
            ("gate_close", new Vector3(5f, 1.9f, -2f), new Vector3(0f, 3.5f, 8.5f)),
            ("waterfall", new Vector3(-2f, 2.2f, 12f), new Vector3(-9f, 9f, 27f)),
            ("gorge_E", new Vector3(-8f, 2.2f, -22f), new Vector3(20f, 9f, -2f)),
            ("gorge_W", new Vector3(10f, 2.2f, -22f), new Vector3(-20f, 9f, -2f)),
            ("seal", new Vector3(-22.6f, 1.8f, -22.5f), new Vector3(-24f, 1.6f, -15.6f)),
            ("valley_N", new Vector3(1f, 2.4f, 27f), new Vector3(0f, 0f, -12f)),
        };

        internal static RoomStudioTools.View[] StudioViews() =>
            Views.Select(v => new RoomStudioTools.View { name = v.name, eye = v.eye, target = v.target, fov = 66 }).ToArray();
    }
}
