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
        public const string Evidence = "Docs/Hub/EchoRealms/evidence/B7c";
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
            // B7a2 palette: indigo/violet shadows, turquoise/cyan crystal light, one amber counter-accent.
            // The URP asset has HDR off (shared, not changed), so emission clips at 1 and bloom barely fires:
            // glow is sold by saturated emission, the point lights on the rock and soft additive halo/haze cards.
            var strataTex = Texture("StrataAlbedo", 256, 512, StrataPixel);
            var floorTex = Texture("FloorNoise", 256, 256, FloorPixel);
            var groundTex = Texture("GroundPaint", 1024, 1210, GroundPixel, 1024);
            var glowTex = Texture("GroundGlow", 512, 605, GlowPixel, 512);
            WallTextures(out var wallTex, out var veinTex);
            var d = new Dictionary<string, Material>
            {
                // B7c: the hull wall gets its own perimeter-mapped texture (cracks, veins, streaks); rocks keep StrataAlbedo.
                ["Strata"] = WallMaterial(wallTex, veinTex),
                ["Rock"] = Lit("GrottoRock", new Color(1.05f, 1.05f, 1.1f), .28f, strataTex, new Vector2(1, 1 / 3f)),
                ["Ground"] = Ground("GrottoGround", groundTex, glowTex),
                ["Ashlar"] = Lit("GrottoAshlar", new Color(.74f, .67f, .55f), .14f, floorTex, new Vector2(.5f, .5f)),
                ["Crystal"] = Lit("GrottoCrystal", new Color(.3f, .86f, .84f), .86f, null, Vector2.one, new Color(.25f, 1f, .92f)),
                ["CrystalCool"] = Lit("GrottoCrystalCool", new Color(.26f, .55f, .78f), .86f, null, Vector2.one, new Color(.16f, .55f, .8f)),
                ["CrystalHero"] = Lit("GrottoCrystalHero", new Color(.62f, .97f, 1f), .9f, null, Vector2.one, new Color(.62f, 1f, 1f)),
                ["CrystalAmber"] = Lit("GrottoCrystalAmber", new Color(1f, .7f, .36f), .86f, null, Vector2.one, new Color(1f, .62f, .26f)),
                ["CrystalViolet"] = Lit("GrottoCrystalViolet", new Color(.62f, .52f, .92f), .86f, null, Vector2.one, new Color(.66f, .44f, 1f)),
                ["Shaft"] = Additive("GrottoShaft", Texture("ShaftFade", 64, 128, ShaftPixel), new Color(1f, .7f, .36f, .045f), 2.5f, 9f),
                ["Haze"] = Additive("GrottoHaze", Texture("HazeSoft", 128, 128, HazePixel), new Color(.25f, .7f, .72f, .16f), 2.5f, 9f),
                // B7b: a brighter halo behind the hero and a soft wash card on the west wall (point lights near a wall are
                // clamped to a tiny range by the footprint rule, so the wall behind the hero stayed dark).
                ["Halo"] = Additive("GrottoHalo", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Tex}/HazeSoft.png"), new Color(.32f, .86f, .96f, .42f), 2.5f, 9f),
                ["Wash"] = Additive("GrottoWash", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Tex}/HazeSoft.png"), new Color(.3f, .8f, .9f, .38f), 2.5f, 9f),
                ["HazeViolet"] = Additive("GrottoHazeViolet", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Tex}/HazeSoft.png"), new Color(.42f, .3f, .8f, .14f), 2.5f, 9f),
            };
            d["Floor"] = d["Path"] = d["Bank"] = d["Ground"];
            d["Water"] = WaterMaterial();
            AssetDatabase.SaveAssets();
            // v07: run URP's own Lit keyword/blend setup NOW (it reorders _EMISSION, sets _SrcBlend 1 on the water). Otherwise
            // the Studio build hashes the raw files, its Refresh reimports them, URP validation normalizes them in memory, a
            // later SaveAssets writes that version and deterministic_bake_hash fails (saved != rebuilt). A forced
            // ImportAsset here did NOT reproduce it; this call matches the normalized file byte for byte.
            foreach (var m in d.Values.Distinct())
                if (m.shader && m.shader.name == "Universal Render Pipeline/Lit")
                {
                    BaseShaderGUI.SetMaterialKeywords(m, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords, null);
                    EditorUtility.SetDirty(m);
                }
            AssetDatabase.SaveAssets();
            return d;
        }

        /// One room-wide painted ground for all three terrain submeshes (tile UV0 = bake xz / plan size), so the
        /// grid-stepped submesh borders vanish and the painted organic shore, rims, lichen and pool-bed glow decide the look.
        static Material Ground(string name, Texture2D albedo, Texture2D glow)
        {
            var m = Lit(name, Color.white, .85f, albedo, Vector2.one, Color.white);
            m.SetTexture("_EmissionMap", glow);
            m.SetFloat("_SmoothnessTextureChannel", 1);
            m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            EditorUtility.SetDirty(m);
            return m;
        }

        /// B7c hull wall: albedo alpha = smoothness (wet streaks glossy), emission map = crystal veins in the fractures.
        static Material WallMaterial(Texture2D albedo, Texture2D veins)
        {
            var m = Lit("GrottoStrata", Color.white, 1f, albedo, Vector2.one, Color.white);
            m.SetTexture("_EmissionMap", veins);
            m.SetFloat("_SmoothnessTextureChannel", 1);
            m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            EditorUtility.SetDirty(m);
            return m;
        }

        const int WallW = 4096, WallH = 512;
        static void WallTextures(out Texture2D albedo, out Texture2D veins)
        {
            var a = new Color32[WallW * WallH]; var e = new Color32[WallW * WallH];
            for (int y = 0; y < WallH; y++)
                for (int x = 0; x < WallW; x++)
                {
                    WallSample((x + .5f) / WallW, (y + .5f) / WallH, out var c, out var g);
                    a[y * WallW + x] = c; e[y * WallW + x] = g;
                }
            albedo = SavePng("StrataWall", a); veins = SavePng("StrataVeins", e);
        }
        static Texture2D SavePng(string name, Color32[] px)
        {
            string path = $"{Tex}/{name}.png";
            var t = new Texture2D(WallW, WallH, TextureFormat.RGBA32, false);
            t.SetPixels32(px); t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is TextureImporter ti && (ti.wrapMode != TextureWrapMode.Clamp || ti.maxTextureSize != WallW))
            { ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = WallW; ti.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// Additive Particles/Unlit with camera fading (skill trap: a plane on the follow camera's path washes the screen).
        static Material Additive(string name, Texture2D tex, Color color, float near, float far)
        {
            string path = $"{Mats}/{name}.mat";
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", color); m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 2);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent; m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_CameraFadingEnabled", 1); m.SetFloat("_CameraNearFadeDistance", near); m.SetFloat("_CameraFarFadeDistance", far);
            m.SetVector("_CameraFadeParams", new Vector4(near, 1f / (far - near), 0, 0)); m.EnableKeyword("_FADING_ON");
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);
            return m;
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
            // v06: an enclosed cave must not mirror the global skybox (wet ground, water and crystals read milky grey-white).
            m.SetFloat("_EnvironmentReflections", 0); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", tiling);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                // v08: NOT None. URP's keyword validation (BaseShaderGUI.SetMaterialKeywords, also run on every material
                // reimport) strips _EMISSION when the GI flags are None, so every crystal, the pool bed and the ground
                // glow silently lost their emission after the first save.
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else { m.DisableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material WaterMaterial()
        {
            var m = Lit("GrottoWater", new Color(.06f, .55f, .56f, .66f), .9f, null, Vector2.one, new Color(.03f, .3f, .3f));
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

        // ---- B7a2 strata: one warped layer coordinate shared by the hull geometry (ledges) and the texture (bands).
        // yl = height + a tilt across the room + broad undulation; layers 0.5..1.6 m thick from yl -3.2 to 22.
        public const float StrataV0 = -3.2f, StrataSpan = 24f;   // hull v = (yl - V0) / Span, non-repeating so hue can follow height
        static readonly List<float> LayerTops = BuildLayers();
        static List<float> BuildLayers()
        {
            var r = new System.Random(4242); var t = new List<float>(); float y = StrataV0;
            while (y < 22) { y += .5f + 1.1f * (float)r.NextDouble(); t.Add(y); }
            return t;
        }
        /// Position inside the layer (0 bottom .. 1 top) and the layer index (rock texture: no pinch-outs).
        static float LayerF(float yl, out int idx)
        {
            int i = 0; while (i < LayerTops.Count - 1 && yl > LayerTops[i]) i++;
            float bot = i == 0 ? StrataV0 : LayerTops[i - 1];
            idx = i; return Mathf.Clamp01((yl - bot) / (LayerTops[i] - bot));
        }

        // ---- B7c strata: layers that pinch out along the wall, fault blocks with vertical fractures, slumped chunks.
        // s = arc length along the hull plan (0 .. Perim), shared by the hull geometry (ledges, cracks, slumps) and the
        // perimeter-mapped wall texture (u = s / Perim), so painted cracks, veins and streaks sit on the modelled ones.
        /// Layer i's top along the wall: where w -> 0 the layer thins to nothing (its top meets the layer below).
        static float PinchW(int i, float s) => float.IsNaN(s) || i == 0 || i >= LayerTops.Count - 1 ? 1 :
            SS(.24f, .46f, Mathf.PerlinNoise(s * .045f + i * 1.37f, i * .71f + 4.2f));
        static float LayerF(float yl, float s, out int idx)
        {
            float bot = StrataV0, prevTop = StrataV0;
            for (int i = 0; i < LayerTops.Count; i++)
            {
                float top = Mathf.Lerp(i == 0 ? StrataV0 : LayerTops[i - 1], LayerTops[i], PinchW(i, s));
                top = Mathf.Max(top, prevTop);
                if (yl <= top || i == LayerTops.Count - 1)
                {
                    idx = i;
                    return top - bot < 1e-3f ? 1 : Mathf.Clamp01((yl - bot) / (top - bot));
                }
                prevTop = top;
                if (top - bot >= 1e-3f) bot = top;
            }
            idx = LayerTops.Count - 1; return 1;
        }

        static readonly float[] ArcTable = BuildArc(out Perim);
        public static readonly float Perim;
        static float[] BuildArc(out float perim)
        {
            const int M = 720; var a = new float[M + 1]; Vector2 prev = default;
            for (int j = 0; j <= M; j++)
            {
                float t = 2 * Mathf.PI * j / M, c = Mathf.Cos(t), s = Mathf.Sin(t);
                var p = new Vector2(A * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2 / N), B * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 2 / N));
                a[j] = j == 0 ? 0 : a[j - 1] + Vector2.Distance(p, prev); prev = p;
            }
            perim = a[M]; return a;
        }
        /// Arc length of the hull-plan point on the same superellipse ray as (x, z) (radial scaling does not change it).
        public static float ArcOf(float x, float z)
        {
            float q = Q(x, z); if (q < 1e-3f) return 0;
            float cx = Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x) / (q * A), N / 2), sz = Mathf.Sign(z) * Mathf.Pow(Mathf.Abs(z) / (q * B), N / 2);
            float t = Mathf.Atan2(sz, cx); if (t < 0) t += 2 * Mathf.PI;
            float f = t / (2 * Mathf.PI) * (ArcTable.Length - 1); int i = Mathf.Min(Mathf.FloorToInt(f), ArcTable.Length - 2);
            return Mathf.Lerp(ArcTable[i], ArcTable[i + 1], f - i);
        }

        public struct Fault { public float s0, s1, dy, dip, lean, slumpLo, slumpHi, slumpDy, proud; public bool vein, slump; public float veinLo, veinHi; }
        static readonly Fault[] Faults = BuildFaults();
        static Fault[] BuildFaults()
        {
            var r = new System.Random(7311); var list = new List<Fault>(); float s = 0;
            float R(float a, float b) => a + (b - a) * (float)r.NextDouble();
            while (s < Perim - .5f)
            {
                // blocks >= 4.5 m wide: two neighbouring fractures (lean <= 1.3 m + wander <= 0.4 m each) can never cross
                float w = R(4.5f, 10f);
                if (Perim - (s + w) < 4.5f) w = Perim - s;
                var f = new Fault { s0 = s, s1 = s + w, dy = R(-1.1f, 1.1f), dip = R(-.18f, .18f), lean = list.Count == 0 ? 0 : R(-.08f, .08f) };
                // ~1 block in 4 carries a slumped chunk: a 2.5-5 m tall slab that slid down 0.8-1.5 m and stands proud.
                if (r.NextDouble() < .27) { f.slump = true; f.slumpLo = R(.3f, 2.6f); f.slumpHi = f.slumpLo + R(2.5f, 5f); f.slumpDy = -R(.8f, 1.5f); f.proud = R(.16f, .3f); }
                // ~1 fracture in 3 carries a crystal vein over part of its height (in layer space).
                if (r.NextDouble() < .36) { f.vein = true; f.veinLo = R(-1.5f, 3f); f.veinHi = f.veinLo + R(2.5f, 6.5f); }
                list.Add(f); s += w;
            }
            return list.ToArray();
        }
        /// Fracture k (the west edge of block k) at height y: it leans and wanders, so it reads as a crack, not a seam.
        static float Boundary(int k, float y)
        {
            if (k <= 0) return 0;
            if (k >= Faults.Length) return Perim;
            var f = Faults[k];
            return f.s0 + f.lean * (y - 3) + .4f * (2 * Mathf.PerlinNoise(y * .32f + k * 7.1f, k * 1.3f) - 1);
        }
        static int FaultAt(float s, float y)
        {
            s = Mathf.Repeat(s, Perim);
            int k = 0;
            while (k + 1 < Faults.Length && s >= Boundary(k + 1, y)) k++;
            return k;
        }
        /// Fade of the fault offsets into the vault (they belong to the walls).
        static float WallFade(float y) => 1 - SS(9f, 13.5f, y);
        static bool InSlump(in Fault f, float y) => f.slump && y >= f.slumpLo && y < f.slumpHi;
        /// Distance (m along the wall) to the nearest fault fracture at height y.
        static float CrackDist(float s, float y, out int k)
        {
            k = FaultAt(s, y); s = Mathf.Repeat(s, Perim);
            return Mathf.Min(s - Boundary(k, y), Boundary(k + 1, y) - s);
        }

        public static float Yl(float x, float y, float z)
        {
            float s = ArcOf(x, z); var f = Faults[FaultAt(s, y)];
            float wf = WallFade(y);
            // dip and pinch: the layer stack is squeezed/stretched along the wall around 3 m, so bands fan and converge
            float kp = Mathf.Lerp(1 + .32f * (2 * Mathf.PerlinNoise(s * .035f + 9.1f, 2.7f) - 1), 1, 1 - wf);
            float fault = wf * (f.dy + f.dip * (s - (f.s0 + f.s1) * .5f) + (InSlump(f, y) ? f.slumpDy : 0));
            return 3 + (y - 3) * kp + fault + .055f * x + .035f * z + 1.2f * (Mathf.PerlinNoise(x * .07f + 31, z * .07f + 11) - .5f) + .45f * (Mathf.PerlinNoise(x * .23f + 5, z * .23f + 19) - .5f);
        }

        // B7c wall texture. u < WallU: the wall (s = u / WallU * Perim, v = layer space): StrataPixel's palette plus
        // hairline fractures (a few with a short vein), darker undercuts and wet streaks running down. u >= WallU: one
        // 16 px strip per fault fracture; the hull maps every quad that straddles a fracture across its strip (a dark notch,
        // and a thin glowing crystal seam over the vein's height range), so cracks and veins sit exactly on the model.
        // Alpha = smoothness (wet streaks glossy).
        const int StripPx = 16;
        static float WallU => 1 - StripPx * Faults.Length / (float)WallW;
        static float StripU(int k, float t) => (WallW - StripPx * Faults.Length + k * StripPx + 1 + t * (StripPx - 2)) / WallW;
        static readonly Color VeinCore = new(.42f, .98f, 1f), VeinGlow = new(.12f, .62f, .72f);
        static Color WallBase(float s, float yl, out float f, out int idx)
        {
            f = LayerF(yl, s, out idx);
            var c = Color.Lerp(SWet, SGrey, SS(-1.5f, 1.5f, yl));
            c = Color.Lerp(c, SViolet, SS(2f, 6.5f, yl));
            c = Color.Lerp(c, SIndigo, SS(8.5f, 14f, yl));
            c *= .78f + .42f * Hash(idx, 7, 3);
            c.r *= .9f + .2f * Hash(idx, 2, 5); c.b *= .92f + .16f * Hash(idx, 4, 9);
            float lip = SS(.86f, .97f, f) * (.15f + .85f * SS(.42f, .72f, Mathf.PerlinNoise(s * .14f + idx * 3.7f, idx * .9f)));
            c = Color.Lerp(c, c * 1.35f + new Color(.04f, .06f, .08f), lip);
            // darker, longer undercuts at each layer base
            c *= Mathf.Lerp(Mathf.Lerp(.3f, .62f, Mathf.PerlinNoise(s * .22f + idx, 3.1f)), 1f, SS(0f, .24f, f));
            float grain = .5f * Mathf.PerlinNoise(s * .9f, yl * 1.3f) + .3f * Mathf.PerlinNoise(s * 2.3f + 7, yl * 3.1f) + .2f * Mathf.PerlinNoise(s * 5.1f + 2, yl * 6f);
            c *= .8f + .38f * grain;
            float stain = SS(.56f, .74f, Mathf.PerlinNoise(s * .09f + 1, yl * .2f + 4)), damp = SS(.6f, .8f, Mathf.PerlinNoise(s * .16f + 5, yl * .14f + 9));
            c = Color.Lerp(c, new Color(c.g * .85f, c.g * 1.02f, c.b * 1.05f) * .9f, stain * .55f);
            c *= 1 - .3f * damp;
            return c;
        }
        static void WallSample(float u, float v, out Color c, out Color emit)
        {
            float yl = StrataV0 + v * StrataSpan;
            emit = Color.black;
            if (u >= WallU)
            {
                // fracture strip k: across t 0..1 = the 0.5 m crack quad; dark notch, vein seam in the middle
                int k = Mathf.Clamp((int)((u * WallW - (WallW - StripPx * Faults.Length)) / StripPx), 0, Faults.Length - 1);
                float t = ((u * WallW - (WallW - StripPx * Faults.Length)) - k * StripPx - 1) / (StripPx - 2);
                float cd = Mathf.Abs(t - .5f) * .5f;
                c = WallBase(Faults[k].s0, yl, out _, out _) * Mathf.Lerp(Mathf.Lerp(.16f, .42f, SS(.05f, .25f, cd)), 1f, SS(10f, 14f, yl));
                var fk = Faults[k];
                float on = fk.vein ? SS(fk.veinLo, fk.veinLo + .6f, yl) * (1 - SS(fk.veinHi - .6f, fk.veinHi, yl)) : 0;
                if (on > 0)
                {
                    float core = 1 - SS(.02f, .045f, cd), halo = 1 - SS(.04f, .11f, cd);   // a thin seam, not a tube
                    float pulse = .75f + .25f * Mathf.PerlinNoise(yl * .8f, k * 1.9f);   // static variation, not animated
                    c = Color.Lerp(c, VeinCore * .85f, core * on);
                    emit = Color.Lerp(emit, VeinGlow * .35f, halo * on * pulse);
                    emit = Color.Lerp(emit, VeinCore * .9f, core * on * pulse);
                }
                c.a = .55f; emit.a = 1;   // a damp crack
                return;
            }
            float s = u / WallU * Perim;
            float jag = (Mathf.PerlinNoise(yl * .9f, s * .01f + 3) - .5f) * .35f;      // hairlines wander a little
            c = WallBase(s, yl, out float f, out int idx);
            float gloss = .32f;
            float cdist = CrackDist(s, yl, out int kb);   // approximate (texture v is layer space, the model's y is close)
            var fb = Faults[kb];
            // hairline fractures inside the block (2 per block, part height), thinner and not modelled
            float hair = 0;
            for (int h = 0; h < 2; h++)
            {
                float hs = fb.s0 + (fb.s1 - fb.s0) * (.28f + .44f * Hash(kb, h, 77)), hLo = -2 + 9 * Hash(kb, h, 78), hHi = hLo + 1.8f + 3.5f * Hash(kb, h, 79);
                float hd = Mathf.Abs(s + jag - hs);
                float on = SS(hLo, hLo + .5f, yl) * (1 - SS(hHi - .5f, hHi, yl));
                hair = Mathf.Max(hair, (1 - SS(.035f, .08f, hd)) * on);
                // a short vein in one hairline of every third block
                if (h == 0 && kb % 3 == 1) { float ve = (1 - SS(.03f, .07f, hd)) * on * SS(.3f, .5f, Mathf.PerlinNoise(yl * 1.1f, kb)); emit = Color.Lerp(emit, VeinGlow * .8f, ve); c = Color.Lerp(c, VeinCore * .7f, ve * .8f); }
            }
            c *= 1 - .62f * hair;
            // wet streaks: run DOWN (towards lower yl) beside the fractures (from the vein foot where there is one), plus a
            // few free ones per block
            float wet = 0;
            for (int w = 0; w < 4; w++)
            {
                var vf = w == 1 ? Faults[(kb + 1) % Faults.Length] : fb;
                float ws = w == 0 ? Boundary(kb, yl) + .32f : w == 1 ? Boundary(kb + 1, yl) - .32f : fb.s0 + (fb.s1 - fb.s0) * Hash(kb, w, 91);
                float top = w < 2 ? (vf.vein ? vf.veinLo + .4f : 2 + 7 * Hash(kb, w, 92)) : -1 + 10 * Hash(kb, w, 93);
                float len = 1.8f + 3.8f * Hash(kb, w, 94), width = .16f + .28f * Hash(kb, w, 95);
                float wander = (Mathf.PerlinNoise(yl * .6f, kb * 3 + w) - .5f) * .3f;
                float across = Mathf.Abs(s - ws - wander) / width;
                float down = top - yl;
                if (down < 0 || down > len || across > 1) continue;
                float m = (1 - across * across) * SS(0, .25f, down) * (1 - SS(len * .55f, len, down));
                wet = Mathf.Max(wet, m * (w < 2 ? 1 : .7f));
            }
            c = Color.Lerp(c, new Color(c.r * .38f + .01f, c.g * .52f + .03f, c.b * .58f + .035f), wet * .9f);
            gloss = Mathf.Lerp(gloss, .95f, wet);
            c.a = gloss;
            emit.a = 1;
        }

        static readonly Color SWet = new(.2f, .36f, .4f), SGrey = new(.33f, .35f, .47f), SViolet = new(.42f, .32f, .58f), SIndigo = new(.19f, .16f, .34f);
        // v covers 24 m of warped height: teal where wet at the foot, blue-grey, violet, deep indigo in the vault.
        // Each layer has a pale lit lip on top (the ledge face) and a dark undercut at its base.
        static Color StrataPixel(float u, float v)
        {
            float yl = StrataV0 + v * StrataSpan + (TileNoise(u, v, 16, 5) - .5f) * .14f;
            float f = LayerF(yl, out int idx);
            var c = Color.Lerp(SWet, SGrey, SS(-1.5f, 1.5f, yl));
            c = Color.Lerp(c, SViolet, SS(2f, 6.5f, yl));
            c = Color.Lerp(c, SIndigo, SS(8.5f, 14f, yl));
            c *= .78f + .42f * Hash(idx, 7, 3);
            c.r *= .9f + .2f * Hash(idx, 2, 5); c.b *= .92f + .16f * Hash(idx, 4, 9);
            // B7b: the lit lip and the dark undercut fade in and out along each layer, so the bands break into runs
            // instead of continuous stripes (the ledge geometry is unchanged: this only varies their paint).
            float lip = SS(.84f, .97f, f) * (.3f + .7f * SS(.3f, .7f, TileNoise(u, idx * .173f, 6, 23)));
            c = Color.Lerp(c, c * 1.55f + new Color(.06f, .08f, .1f), lip);
            c *= Mathf.Lerp(Mathf.Lerp(.45f, .85f, TileNoise(u, idx * .31f, 5, 29)), 1f, SS(0f, .18f, f));
            float grain = Fbm(u * 2, v * 3, 9);
            float streak = Mathf.Pow(TileNoise(u, 0, 32, 13), 3) * (.6f + .4f * TileNoise(u, v, 4, 17)) * (1 - SS(9, 16, yl));
            c *= .8f + .38f * grain;
            c *= 1 - .45f * streak;
            // B7b: broad mineral stains and damp patches that cross several layers (ignore the bands).
            float stain = SS(.56f, .74f, Fbm(u, v * 2.2f, 33)), damp = SS(.6f, .8f, Fbm(u * 2 + .37f, v * 1.4f, 47));
            c = Color.Lerp(c, new Color(c.g * .85f, c.g * 1.02f, c.b * 1.05f) * .9f, stain * .55f);
            c *= 1 - .32f * damp;
            c.a = 1;
            return c;
        }

        // ---- B7a2 ground paint (room-wide, world x/z from the tile UV).
        static readonly Vector2 HeroPos = new(-15f, 7f);
        static readonly Vector2[] Submerged = { new(-6f, -2.5f), new(-5f, 5f), new(-7.8f, 1.5f), new(-4.8f, -5.5f) };
        // B7b: fewer, smaller, teal/cyan spots only at the crystal groups (v09's 18 large green-teal pools read as camouflage).
        static readonly Color GlowCyan = new(.08f, .36f, .42f), GlowTeal = new(.05f, .3f, .36f), GlowHero = new(.16f, .46f, .55f),
            GlowLilac = new(.2f, .14f, .38f), GlowCool = new(.07f, .2f, .38f), GlowAmber = new(.36f, .22f, .08f);
        static readonly (float x, float y, float r, float w, Color c)[] GlowSpots =
        {
            (-15f, 7f, 5.5f, .85f, GlowHero), (-21f, 5.2f, 2.8f, .45f, GlowHero),
            (15.2f, -17.2f, 3f, .5f, GlowCyan), (17.6f, 4f, 2.8f, .45f, GlowTeal), (-14.8f, -19f, 2.8f, .45f, GlowLilac),
            (-12.6f, -10.8f, 2.4f, .4f, GlowCyan), (10f, 14.5f, 2.4f, .4f, GlowTeal), (-13.5f, 25.5f, 2.4f, .35f, GlowCool),
            (17.8f, -24.5f, 2.4f, .4f, GlowCool), (21f, -9f, 2.2f, .4f, GlowAmber),
        };
        static float PoolSD(float x, float z)
        {
            float best = float.MaxValue; var p = new Vector2(x, z);
            for (int i = 0; i < Pool.Length - 1; i++)
            {
                Vector2 a = new(Pool[i].x, Pool[i].z), b = new(Pool[i + 1].x, Pool[i + 1].z), ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t) - Mathf.Lerp(Pool[i].w, Pool[i + 1].w, t));
            }
            return best;
        }
        static float RouteDist(float x, float z)
        {
            var p = new Vector2(x, z); float best = float.MaxValue;
            foreach (var band in new[] { Main, Reveal, SpurA, SpurC })
                for (int i = 1; i < band.Length; i++) best = Mathf.Min(best, SegDist(p, band[i - 1], band[i]));
            return best;
        }
        static void GroundSample(float u, float v, out Color albedo, out Color emit)
        {
            float x = u * 55 - 27.5f, z = v * 65 - 32.5f;
            float n = Fbm(u * 4, v * 4, 21), q = Q(x, z), rd = RouteDist(x, z);
            var c = new Color(.36f, .33f, .45f) * (.76f + .36f * n);
            if (TileNoise(u * 20, v * 20, 64, 31) > .8f) c *= 1.12f;
            // v06: broad slabs (indigo vs blue-grey) and meandering dark cracks, so the floor stops reading as one grey plane.
            float slab = Fbm(u * 2.2f + 7, v * 2.2f, 91);
            c = Color.Lerp(c, new Color(.22f, .2f, .36f) * (.8f + .4f * n), SS(.52f, .66f, slab) * .7f);
            c = Color.Lerp(c, new Color(.3f, .36f, .46f) * (.85f + .3f * n), SS(.42f, .3f, slab) * .5f);
            float crack = 1 - SS(.006f, .02f, Mathf.Abs(Fbm(u * 3.1f, v * 3.1f, 57) - .5f));
            c *= 1 - .3f * crack;
            c *= Mathf.Lerp(1, .78f, SS(.8f, .96f, q));
            float wear = 1 - SS(.6f, 1.7f, rd + (n - .5f) * .8f);
            c = Color.Lerp(c, new Color(.47f, .44f, .52f) * (.85f + .3f * n), wear * .55f);
            float sd = PoolSD(x, z) + (Fbm(u * 6, v * 6, 44) - .5f) * .9f;
            float wet = 1 - SS(.2f, 3.4f, sd);
            c = Color.Lerp(c, c * .5f + new Color(.03f, .08f, .11f), wet);
            float smooth = Mathf.Lerp(.16f, .8f, wet);
            float rim = 0;
            foreach (var r in new[] { .75f, 1.7f, 2.8f, 4.0f })
            {
                if (sd > r - .5f && sd < r) { c *= .9f; smooth = Mathf.Max(smooth, .6f); }          // little terrace basin behind each rim
                rim = Mathf.Max(rim, 1 - SS(.05f, .12f, Mathf.Abs(sd - r)));
            }
            rim *= SS(5.2f, 4.4f, sd);
            c = Color.Lerp(c, new Color(.62f, .72f, .72f) * (.9f + .2f * n), rim * .8f);
            float bed = SS(0f, -.7f, sd);
            c = Color.Lerp(c, new Color(.2f, .55f, .56f) * (.8f + .3f * n), bed);
            // B7b: lichen only in small teal flecks by the walls and around the hero (v09: large green blotches everywhere).
            float lich = SS(.68f, .78f, Fbm(u * 7 + 3, v * 7, 61)) * Mathf.Max(SS(.72f, .9f, q), 1 - SS(3f, 6.5f, Vector2.Distance(new Vector2(x, z), HeroPos)))
                         * SS(1.6f, 2.6f, rd) * SS(.5f, 1.5f, sd);
            c = Color.Lerp(c, new Color(.15f, .3f, .36f), lich * .55f);
            c.a = Mathf.Lerp(smooth, .3f, rim * .7f);
            albedo = c;
            var e = new Color(.04f, .36f, .34f) * (.7f + .5f * n) * bed;
            foreach (var s in Submerged) { float d2 = (new Vector2(x, z) - s).sqrMagnitude; e += new Color(.25f, .85f, .8f) * Mathf.Exp(-d2 / 1.6f) * bed; }
            e += new Color(.02f, .07f, .08f) * rim + new Color(.03f, .24f, .3f) * lich * (.7f + .3f * Fbm(u * 15, v * 15, 71));
            if (Hash(Mathf.FloorToInt(x * 9), Mathf.FloorToInt(z * 9), 77) > .993f && rd > 1.8f && sd > .5f) e += new Color(.3f, .9f, 1f) * .8f;
            // v08: painted crystal-light pools on the ground (the real point lights reach 6-9 m in a 55 x 65 m room, so most
            // of the floor stayed near-black). Soft Gaussian falloff, static: no flicker.
            foreach (var g in GlowSpots)
            {
                float d2 = (new Vector2(x, z) - new Vector2(g.x, g.y)).sqrMagnitude;
                e += g.c * (g.w * Mathf.Exp(-d2 / (g.r * g.r)) * (.85f + .3f * n));
            }
            e.a = 1;
            emit = e;
        }
        static Color GroundPixel(float u, float v) { GroundSample(u, v, out var a, out _); return a; }
        static Color GlowPixel(float u, float v) { GroundSample(u, v, out _, out var e); return e; }
        static Color ShaftPixel(float u, float v)
        {
            float a = (.55f + .45f * TileNoise(u, 0, 8, 3)) * SS(0f, .3f, v) * (1 - SS(.8f, 1f, v));
            return new Color(a, a, a, a);
        }
        static Color HazePixel(float u, float v)
        {
            float r = new Vector2((u - .5f) * 2, (v - .5f) * 2).magnitude;
            float a = Mathf.Pow(1 - SS(.15f, 1f, r), 1.6f) * (.7f + .3f * TileNoise(u, v, 4, 8));
            return new Color(a, a, a, a);
        }
        static Color FloorPixel(float u, float v)
        {
            float n = Fbm(u, v, 21), pebble = TileNoise(u, v, 64, 31);
            float g = .75f + .35f * n + (pebble > .82f ? .12f : 0);
            return new Color(g, g * .98f, g * .95f, 1);
        }

        static Texture2D Texture(string name, int w, int h, Func<float, float, Color> pixel, int maxSize = 512)
        {
            string path = $"{Tex}/{name}.png";
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = pixel((x + .5f) / w, (y + .5f) / h);
            t.SetPixels(px); t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var wrap = maxSize > 512 || name.StartsWith("Ground") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (AssetImporter.GetAtPath(path) is TextureImporter ti && (ti.wrapMode != wrap || ti.maxTextureSize != maxSize))
            { ti.wrapMode = wrap; ti.maxTextureSize = maxSize; ti.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void ProfileAsset()
        {
            var p = AssetDatabase.LoadAssetAtPath<EchoRealmProfile>(Profile);
            if (!p) { p = ScriptableObject.CreateInstance<EchoRealmProfile>(); AssetDatabase.CreateAsset(p, Profile); }
            var so = new SerializedObject(p);
            so.FindProperty("cameraSky").objectReferenceValue = null;   // enclosed cave: no sky material, nothing to pop
            so.FindProperty("overrideAmbient").boolValue = true;
            // B7a2: indigo shadows (#1b1636 / #2c2350 family), a hint of teal from above.
            so.FindProperty("ambientSky").colorValue = new Color(.17f, .17f, .32f);
            so.FindProperty("ambientEquator").colorValue = new Color(.13f, .11f, .24f);
            so.FindProperty("ambientGround").colorValue = new Color(.08f, .07f, .14f);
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
            n = Mathf.Clamp01((n - .3f) / .55f) * .65f;
            // B7a2 ledges: inside each warped layer the wall leans out towards the layer top, then steps back at the next
            // layer's base, so every band ends in an up-facing lip that catches the crystal light (sawtooth profile).
            float s = ArcOf(x, z);
            float f = LayerF(Yl(x, y, z), s, out int layer);
            float depth = (.22f + .42f * Hash(layer, 3, 41)) * (.6f + .4f * Mathf.PerlinNoise(x * .05f + layer, z * .05f));
            // B7b: each ledge runs out and returns along the wall (runs ~8-15 m), so the bands stop reading as rings.
            depth *= Mathf.Lerp(.12f, 1f, SS(.32f, .6f, Mathf.PerlinNoise(x * .085f + layer * 1.7f, z * .085f + 3 + layer * .9f)));
            float recess = depth * Mathf.Pow(1 - f, 1.4f);
            // B7c: fault blocks. Each block stands a little proud or back (its own face plane), a slumped chunk stands
            // further out (its base reads as a dark undercut, its top as a lit shelf), and every fracture is a notch.
            float cd = CrackDist(s, y, out int k); var fb = Faults[k];
            float wf = WallFade(y);
            float face = wf * ((Hash(k, 1, 51) - .5f) * .28f + (InSlump(fb, y) ? fb.proud : 0));
            float d = Mathf.Clamp(n + recess + face, 0, 1.25f);
            d *= 1 - .7f * wf * (1 - SS(.18f, .42f, cd));
            d *= DoorKeep(x, z) * BayKeep(x, z);
            return d * qv * qv;
        }
        public static float VaultY(float x, float z) { float q = Q(x, z); return q >= 1 ? WallTop : WallTop + VaultRise * Mathf.Sqrt(1 - q * q); }

        static GameObject HullPrefab(Material strata)
        {
            const int M = 360, sectors = 8;
            var ys = new List<float>(); var qs = new List<float>();
            for (float y = HullBottom; y < WallTop - .01f; y += .2f) { ys.Add(y); qs.Add(1); }
            const int vaultRings = 34;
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
                // B7c: perimeter-mapped (u = arc / Perim over the whole wall, no repeat) so painted cracks match the model.
                float su = j == M ? Perim : ArcOf(plan[j].x, plan[j].y);
                uv[i, j] = new Vector2(su / Perim * WallU, (Yl(p.x, ys[i], p.y) - StrataV0) / StrataSpan);
            }
            // B7c: quads that straddle a fault fracture or a slump edge would smear many layers of texture into one quad:
            // map crack quads onto the painted crack column (u at the fracture) and give slump-edge quads one v.
            // Fault index per grid vertex (fractures lean and wander with height); column M = the seam back to block 0.
            var vf = new int[R, M + 1];
            for (int i = 0; i < R; i++)
                for (int j = 0; j <= M; j++) vf[i, j] = j == M ? Faults.Length : FaultAt(ArcOf(plan[j].x, plan[j].y), ys[i]);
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
                // B7a2: flat-shaded quads (own 4 vertices, one face normal) so the ledge lips read as crisp lit faces (toon look).
                for (int i = 0; i < R - 1; i++)
                for (int j = j0; j < j1; j++)
                {
                    if (!keep[i, j]) continue;
                    int a = v.Count, b = a + 1, c = a + 2, d = a + 3;
                    var fn = Vector3.Cross(pos[i + 1, j] - pos[i, j], pos[i, j + 1] - pos[i, j]) + Vector3.Cross(pos[i, j + 1] - pos[i + 1, j + 1], pos[i + 1, j] - pos[i + 1, j + 1]);
                    if (flip[i, j]) fn = -fn;
                    fn = fn.sqrMagnitude > 0 ? fn.normalized : Vector3.up;
                    bool crackLo = vf[i, j] != vf[i, j + 1], crackHi = vf[i + 1, j] != vf[i + 1, j + 1];
                    bool crackQuad = crackLo || crackHi;
                    int strip = (crackLo ? vf[i, j + 1] : vf[i + 1, j + 1]) % Faults.Length;
                    bool smear = Mathf.Abs(uv[i + 1, j].y - uv[i, j].y) > .03f || Mathf.Abs(uv[i + 1, j + 1].y - uv[i, j + 1].y) > .03f;
                    foreach (var (ii, jj) in new[] { (i, j), (i, j + 1), (i + 1, j), (i + 1, j + 1) })
                    {
                        var q = uv[ii, jj];
                        if (crackQuad) q = new Vector2(StripU(strip, jj == j ? 0 : 1), uv[ii, j].y);
                        if (smear) q.y = uv[i, jj].y;
                        v.Add(pos[ii, jj]); u.Add(q); nn.Add(fn);
                    }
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
            { kind = "point", name = name, position = position, color = color, intensity = intensity * LightGain, range = range };
        const float LightGain = 1.4f;   // v06: the v05 room read under-lit (mean luma 23-34/255 at the B7a poses)

        static void Pieces(List<RoomStudioTools.Piece> pieces, Func<float, float, float> H, Dictionary<string, Material> m, StringBuilder log)
        {
            string strata = MatPath("GrottoStrata"), crystal = MatPath("GrottoCrystal"), violet = MatPath("GrottoCrystalViolet"), ashlar = MatPath("GrottoAshlar");
            string rock = MatPath("GrottoRock"), cool = MatPath("GrottoCrystalCool"), heroM = MatPath("GrottoCrystalHero"), amber = MatPath("GrottoCrystalAmber");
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
                // B7a2: a rough rock arch (inner clear ~5.3 m wide, ~5.3 m high) replaces the two door boulders, so the first
                // frame through either door has a dark foreground frame, the lit cave in the middle and the vault behind.
                float za = sz * 26.6f;   // v06: 3 m into the room so it frames the first view instead of hanging overhead
                // B7c: the south arch moves 0.6 m west and 0.5 m towards the door, so its west pillar clears the hero from the
                // 1.75 m doorway eye with a wide margin (v13: ~4 deg) and the arch still frames it.
                float xa = sz < 0 ? -.6f : 0; if (sz < 0) za -= .5f;
                pieces.Add(Prefab($"Rock arch {tag}", "Rock_Arch", new Vector3(xa, H(xa, za) - .05f, za), new Vector3(0, sz > 0 ? 180 : 0, 0), Vector3.one, rock));
            }

            // Vault ribs (Blender, fitted to this hull at RibZ).
            string[] ribs = { "Vault_Rib_S", "Vault_Rib_M", "Vault_Rib_N" };
            for (int i = 0; i < 3; i++) pieces.Add(Prefab($"Vault rib {"SMN"[i]}", ribs[i], new Vector3(0, 0, RibZ[i]), Vector3.zero, Vector3.one, rock));

            // Strata rocks along the walls and the seam bay.
            var rocks = new (string model, float x, float z, float s)[]
            {
                ("Strata_Cheek", -22.0f, 13.4f, 1f), ("Strata_Boulder", -21.5f, -18f, 1f), ("Strata_Boulder", 22.5f, 18f, 1.1f),
                ("Strata_Boulder", -8f, -27.5f, .9f), ("Strata_Boulder", 10f, 27.5f, .9f), ("Strata_Cheek", 22.8f, -22f, .9f),
                ("Strata_Shelf", 12.6f, -4f, .9f), ("Strata_Boulder", -18f, 27.5f, .8f),   // B7a2: the west shelf (-14.6, 7) gave way to the hero
                ("Strata_Cheek", 23.5f, 4f, .85f), ("Strata_Shelf", -12f, -22f, .9f),
            };
            int ri = 0;
            foreach (var r in rocks)
            {
                float yaw = r.model == "Strata_Cheek" && r.x < -20 ? 0 : Yaw();
                pieces.Add(Prefab($"Strata rock {++ri:D2}", r.model, new Vector3(r.x, Ground(r.x, r.z, 1.5f * r.s), r.z), new Vector3(0, yaw, 0), Vector3.one * r.s, rock));
            }

            // Crystal clusters (the light sources).
            // B7a2: grouped clusters in three sizes (L/M fans and spires, small), cool and dim by the doors, brighter towards
            // the hero; a few amber ones as the warm counter-accent. Material keys: c cool, n normal, h hero, v violet, a amber.
            var floor = new (string model, float x, float z, float s, char k)[]
            {
                // east shelf group
                ("Crystal_Spire", 15.6f, -17.8f, 1.15f, 'n')   /* B7c: was (15,-15), right behind resonator A from its approach */, ("Crystal_Cluster_M", 17.2f, -12.6f, 1f, 'n'), ("Crystal_Small", 13f, -17.6f, 1f, 'n'),
                // south-east, by the door: cool
                ("Crystal_Fan", 18f, -25f, 1.1f, 'c'), ("Crystal_Small", 14.5f, -27f, 1f, 'c'), ("Crystal_Fan", 7f, -26.5f, .9f, 'c'), ("Crystal_Cluster_M", 20.6f, -21.2f, 1f, 'c'),
                // south-west
                ("Crystal_Spire", -15f, -20f, .95f, 'v'), ("Crystal_Cluster_M", -17.6f, -17.2f, .9f, 'c'), ("Crystal_Small", -18f, -13f, 1.2f, 'c'), ("Crystal_Small", -3.5f, -20f, 1.1f, 'c'),
                // v06: two cool mid-ground clusters just inside the arch, so the first frame has glow near the door too
                ("Crystal_Cluster_M", -9f, -19.5f, 1f, 'c'), ("Crystal_Cluster_M", 7.5f, -19f, .9f, 'c'),
                // west shore of the pool
                ("Crystal_Fan", -12.6f, -11.4f, 1.1f, 'n')   /* B7c: was (-12,-8.5), in the door-to-hero cone */, ("Crystal_Small", -9f, -7.5f, .9f, 'n'), ("Crystal_Small", -11f, -2f, 1f, 'n'),
                // west wall
                ("Crystal_Fan", -20.5f, -5f, 1.2f, 'n'), ("Crystal_Cluster_L", -21.6f, -1.2f, .85f, 'n'),
                // hero group (the hero itself is placed below)
                ("Crystal_Cluster_L", -21f, 5.2f, .85f, 'h')   /* B7c: was (-19.6,3.6) x1, it hid the hero's foot from the door */, ("Crystal_Cluster_M", -11.8f, 11.6f, .9f, 'h'), ("Crystal_Small", -11.4f, 3.8f, 1.1f, 'h'),
                ("Crystal_Small", -17.8f, 11.8f, 1.1f, 'h'), ("Crystal_Cluster_M", -20.4f, 9.4f, .8f, 'h'),
                // east spire group
                ("Crystal_Spire", 17f, 3f, 1f, 'n'), ("Crystal_Cluster_L", 19.6f, 6.6f, .9f, 'n'), ("Crystal_Small", 9f, -4.5f, 1f, 'n'), ("Crystal_Small", 13f, 9f, 1f, 'n'),
                // north-east
                ("Crystal_Fan", 9.5f, 14f, 1f, 'n'), ("Crystal_Fan", 20f, 12f, .9f, 'v'), ("Crystal_Cluster_M", 12.6f, 17.4f, 1f, 'n'),
                // pool north end, north-west
                ("Crystal_Small", -1.5f, 9.3f, .8f, 'n'), ("Crystal_Small", -6f, 11.6f, 1f, 'n'),
                ("Crystal_Fan", -14f, 26f, 1f, 'c'), ("Crystal_Small", -8f, 22.5f, 1f, 'v'), ("Crystal_Cluster_M", -11f, 28.4f, .8f, 'c'),
                // seam bay (unchanged: part of the seam screen)
                ("Crystal_Small", -23.2f, 16.5f, .7f, 'n'),
                // amber accents
                ("Crystal_Cluster_M", 21.2f, -9f, .9f, 'a'), ("Crystal_Small", 16.6f, 23f, 1.1f, 'a'), ("Crystal_Small", -21.6f, -9.6f, 1f, 'a'),
            };
            string Mat(char k) => k == 'c' ? cool : k == 'h' ? heroM : k == 'v' ? violet : k == 'a' ? amber : crystal;
            int ci = 0;
            foreach (var c in floor)
                pieces.Add(Prefab($"Crystal {c.model.Substring(8).ToLowerInvariant()} {++ci:D2}", c.model, new Vector3(c.x, Ground(c.x, c.z, .8f * c.s), c.z),
                    new Vector3(0, Yaw(), 0), Vector3.one * c.s, Mat(c.k)));

            // B7a2 focal point: a 10 m crystal formation on a layered plinth west of the pool, lighting the west wall.
            float hg = Ground(HeroPos.x, HeroPos.y, 3.4f);
            // B7b v12b: 55 % larger (top ~15.1 m, rib M underside ~16 m) so it owns the first frame from the south door;
            // plinth 20 % larger to carry it.
            pieces.Add(Prefab("Hero plinth", "Hero_Plinth", new Vector3(HeroPos.x, hg, HeroPos.y), new Vector3(0, 20, 0), Vector3.one * 1.3f, rock));
            pieces.Add(Prefab("Crystal hero", "Crystal_Hero", new Vector3(HeroPos.x, hg + .25f, HeroPos.y), new Vector3(0, 35, 0), Vector3.one * 1.55f, heroM));

            // Floor-to-vault columns framing the view from the south door, and free stalagmites (solid, collision on).
            foreach (var (x, z, yaw) in new[] { (-17f, -9f, 30f), (11.5f, -20.5f, 200f), (16f, 9.5f, 110f) })   // v06: west column off the door-to-hero sightline
            {
                float g = Ground(x, z, 1.4f), top = VaultY(x, z) + .6f;
                pieces.Add(Prefab($"Rock column {pieces.Count(p => p.name.StartsWith("Rock column")) + 1}", "Rock_Column", new Vector3(x, g, z), new Vector3(0, yaw, 0), new Vector3(1, (top - g) / 10.45f, 1), rock));
            }
            foreach (var (model, x, z, s) in new[] { ("Stalagmite_A", -16.5f, -26f, 1.1f), ("Stalagmite_B", -11.4f, -14.4f, 1f), ("Stalagmite_A", -22.4f, 5.4f, .9f), ("Stalagmite_B", 19.4f, 16.2f, 1.1f), ("Stalagmite_B", 18.6f, -17.4f, .9f) })
                pieces.Add(Prefab($"Stalagmite {pieces.Count(p => p.name.StartsWith("Stalagmite")) + 1}", model, new Vector3(x, Ground(x, z, 1.1f * s), z), new Vector3(0, Yaw(), 0), Vector3.one * s, rock));

            // Stalactites hang from the vault, tips >= 8 m up (out of reach and out of the orbit camera's band): no collision.
            var drips = new (string m, float x, float z, float s)[]
            {
                ("Stalactite_A", -6f, -17f, 1f), ("Stalactite_B", 7f, -15f, 1f), ("Stalactite_C", -2f, -11f, 1f), ("Stalactite_A", 4f, -22f, .8f),
                ("Stalactite_B", -10f, -2f, 1.2f), ("Stalactite_C", 2f, 2f, 1f), ("Stalactite_A", -3f, 12f, 1.1f), ("Stalactite_B", 9f, 6f, 1f),
                ("Stalactite_C", -12f, 4f, 1.2f), ("Stalactite_B", -17f, 1f, 1f), ("Stalactite_A", -13.5f, 12.5f, 1f),
                ("Stalactite_B", -4f, 24f, 1f), ("Stalactite_A", 6f, 18f, 1f), ("Stalactite_C", 12f, -9f, 1f), ("Stalactite_A", -14f, -12f, 1f),
            };
            int si = 0;
            foreach (var d in drips)
            {
                var p = Prefab($"Stalactite {++si:D2}", d.m, new Vector3(d.x, VaultY(d.x, d.z) + .15f, d.z), new Vector3(0, Yaw(), 0), Vector3.one * d.s, rock);
                p.collision = false; pieces.Add(p);
            }

            // Pool: submerged crystals light it from below (under the surface, no collision), loose shards on the floor.
            foreach (var s in Submerged)
            {
                var p = Prefab("Crystal submerged", "Crystal_Submerged", new Vector3(s.x, PoolLevel - PoolDepth - .04f, s.y), new Vector3(0, Yaw(), 0), new Vector3(1, .5f, 1), heroM);
                p.name += $" {++si:D2}"; p.collision = false; pieces.Add(p);
            }
            foreach (var (x, z) in new[] { (-9.6f, -4.6f), (-13.2f, 1.8f), (-12.8f, 9.6f), (15.4f, -11f), (18.4f, .8f), (-17f, -15.6f), (11.2f, 15.6f), (-10.4f, 24.2f), (16f, -23f), (-16.5f, -4.5f) })
            {
                var p = Prefab($"Crystal shards {++si:D2}", "Crystal_Shards", new Vector3(x, H(x, z) - .02f, z), new Vector3(0, Yaw(), 0), Vector3.one, crystal);
                p.collision = false; pieces.Add(p);
            }

            // Atmosphere: one amber daylight shaft from a vault crack (well off every route) and soft haze/halo cards.
            // Additive Particles/Unlit with camera fading 2.5..9 m, so nothing washes the screen when the camera gets close.
            // B7b: the amber daylight shaft is removed (it read as a solid orange pillar from both doors).
            foreach (var (name, pos, yaw, size, mat) in new[]
            {
                // v06: narrower and tucked behind the hero (v05's 13 m card reached the reveal spur camera at (-10, 11.7)).
                ("Fx halo hero", new Vector3(HeroPos.x - 2.5f, 7.2f, HeroPos.y + .5f), -22f, new Vector2(9, 14), "GrottoHalo"),
                // Name must avoid RoomSurfaceTheme words (wall/screen/landing...): "Fx wash hero wall" got the opaque Wall material in v11.
                ("Fx wash hero backdrop", new Vector3(-25.4f, 5.5f, 6.5f), 90f, new Vector2(10, 9), "GrottoWash"),
                ("Fx haze pool", new Vector3(-7.5f, 3.4f, 1.5f), 90f, new Vector2(16, 5), "GrottoHaze"),
            })
            {
                var p = Prefab(name, "Fx_Card", pos, new Vector3(90, yaw, 0), new Vector3(size.x, 1, size.y), MatPath(mat));
                p.collision = false; pieces.Add(p);
            }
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
            pieces.Add(Point("Crystal glow spire E1", L(15f, -16.8f, 5.5f), cyan, 9f, 9));
            pieces.Add(Point("Crystal glow spire E2", L(16.2f, 3f, 5.5f), teal, 9f, 9));
            pieces.Add(Point("Crystal glow spire SW", L(-14.4f, -19.5f, 5f), lilac, 8f, 8.5f));
            pieces.Add(Point("Crystal glow fan W", L(-12.2f, -11f, 4f), cyan, 6f, 7.5f));
            pieces.Add(Point("Crystal glow fan NE", L(9f, 13.5f, 4f), teal, 6f, 7.5f));
            pieces.Add(Point("Crystal glow fan NW", L(-13.5f, 25.5f, 4f), cyan, 6f, 6.8f));
            pieces.Add(Point("Crystal glow fan SE", L(17.5f, -24.5f, 4f), cyan, 6f, 7f));
            pieces.Add(Point("Crystal glow fan WW", L(-20f, -5f, 4f), teal, 6f, 7f));
            pieces.Add(Point("Crystal glow fan S", L(6.6f, -26f, 3.8f), new Color(.4f, .7f, 1f), 4f, 6.3f));
            pieces.Add(Point("Crystal glow curtain", L(-18.6f, 17.3f, 3.6f), cyan, 6f, 6.5f));
            pieces.Add(Point("Crystal glow bay", L(-22.3f, 18.5f, 3f), cyan, 3.5f, 5f));
            pieces.Add(Point("Crystal glow hanging C", new Vector3(0, VaultY(0, -6) - 7f, -6), cyan, 8f, 9));
            pieces.Add(Point("Crystal glow hanging N", new Vector3(-8, VaultY(-8, 10) - 7f, 10), teal, 7f, 9));
            pieces.Add(Point("Pool glow", new Vector3(-5.5f, 2.4f, 2f), new Color(.2f, .92f, .84f), 7f, 5.3f));
            // B7a2: the hero lights the far (west) wall; one warm amber accent and the sunlit patch under the shaft.
            var heroC = new Color(.56f, .96f, 1f); var amberC = new Color(1f, .7f, .36f);
            // B7b: stronger hero and a two-light wash on the wall behind it (south + north of the formation).
            pieces.Add(Point("Crystal glow hero", new Vector3(HeroPos.x, H(HeroPos.x, HeroPos.y) + 9.5f, HeroPos.y), heroC, 18f, 12f));
            pieces.Add(Point("Crystal glow hero backdrop", L(-21.4f, 7.5f, 4.5f), heroC, 14f, 7.5f));
            pieces.Add(Point("Crystal glow hero backdrop N", L(-21f, 12f, 6f), heroC, 10f, 7f));
            pieces.Add(Point("Amber glow east", L(20.4f, -9f, 3f), amberC, 6f, 6f));
            log.AppendLine(Clearance(pieces, H));
        }

        /// Every floor piece must keep its footprint clear of every route band (centre distance vs band half width + radius).
        static string Clearance(List<RoomStudioTools.Piece> pieces, Func<float, float, float> H)
        {
            var bands = new[] { Main, Reveal, SpurA, SpurC };
            var sb = new StringBuilder("clearance:");
            // Excluded: ribs and hanging/stalactite pieces (overhead), the door arches (they span the route on purpose), Fx cards.
            foreach (var p in pieces.Where(p => p.kind == "prefab" && !p.name.StartsWith("Vault") && !p.name.StartsWith("Crystal hanging") && !p.name.StartsWith("Stalactite")
                                                && !p.name.StartsWith("Rock arch") && !p.name.StartsWith("Fx") && !p.asset.Contains("Submerged")))
            {
                float r = (p.asset.Contains("Spire") ? 1.1f : p.asset.Contains("Fan") ? 1.1f : p.asset.Contains("Small") ? .6f : p.asset.Contains("Shards") ? 1.8f :
                    p.asset.Contains("Crystal_Hero") || p.asset.Contains("Plinth") ? 3.6f : p.asset.Contains("Cluster_L") ? 2.2f : p.asset.Contains("Cluster_M") ? 1.5f :
                    p.asset.Contains("Column") ? 1.6f : p.asset.Contains("Stalagmite") ? 1.4f :
                    p.asset.Contains("Curtain") ? 1.4f : p.asset.Contains("Shelf") ? 3.2f : p.asset.Contains("Cheek") ? 2.7f : 2.2f) * Mathf.Max(p.size.x, p.size.z);
                if (p.asset.Contains("Column")) r = 1.6f;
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
                focalFeature = "A 10 m glowing crystal formation west of a turquoise pool, framed by rock columns, stalactites and a rough entrance arch.",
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
