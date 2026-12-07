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

namespace Shirel.EchoRealms.PaintedSky
{
    /// B8d Beyond the Painted Sky (Echo room 6). A temple door opens onto a high place above the clouds at golden dusk:
    /// floating islands of pale stone and grass over a cloud sea, joined by wide parapet bridges; three obelisk-frame
    /// projection anchors with aperture rings; three faint constellation marks in the north sky. No creatures or figures:
    /// the theme is architecture and light only.
    /// Pipeline copy of the Guardian: Prepare writes the bake sources (island tops at y 0, a cloud floor at y -9 that is
    /// collision only), URP Lit materials (dusk gradient atlas), the PaintedSkyLook profile and the Studio job `painted_sky`
    /// + build request; PostBuild (PaintedSkyPostBuild) adds the sky bowl (closed bottom), the top-only terrain skin, the
    /// puzzle, beams, outline, hidden bridge, the fall catch and the light isolation.
    /// Room coords: X east, Z north, y = 0 at both sockets (z = +-45); bake = room + (45, 0, 45). Plan: PAINTED_SKY_PLAN.md.
    /// Layout source of truth: Art/.../PaintedSky/Meshes/layout.json (shared with painted_sky_art.py).
    public static partial class PaintedSkyBuilder
    {
        public const string Job = "painted_sky";
        public const string Drafts = "Assets/_Game/Rooms/StudioDrafts/PaintedSky";
        public const string Sources = Drafts + "/Greybox";
        public const string Art = "Assets/_Game/Art/Environment/EchoRealms/PaintedSky";
        public const string Meshes = Art + "/Meshes";
        public const string Mats = Art + "/Materials";
        public const string Tex = Art + "/Textures";
        public const string StagMeshes = "Assets/_Game/Art/Environment/EchoRealms/SanctuaryStag/Meshes";
        public const string Profile = Sources + "/PaintedSkyLook.asset";
        public const string Evidence = "Docs/Hub/EchoRealms/evidence/B10";
        const string SkyShader = "Shirel/Echo/PaintedSky";
        public const string LineShader = "Shirel/Echo/PaintedSkyLine";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly Vector3 Bake = new(45f, 0, 45f);

        public const float Half = 45f, SuperN = 6f, CapY = 35.75f, PanelBottom = 5f, RoomH = 36f, EnvFloor = -10.6f;
        public const float CloudY = -9f, BowlBottom = -10.4f, RingY = 5.0f;
        public const uint RoomLayer = 1u << 4;
        /// Direction TOWARDS the key light (room space): the low golden sun in the south-west. Blender (-0.55,-0.72,0.42).
        public static readonly Vector3 SunDir = new Vector3(-.55f, .42f, -.72f).normalized;
        /// The painted sun in the sky (lower than the key light so the disc sits in the gold band).
        public static readonly Vector3 SkySun = new Vector3(-.6f, .075f, -.8f).normalized;

        static float SS(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        public static float Q(float x, float z) => Mathf.Pow(Mathf.Pow(Mathf.Abs(x / Half), SuperN) + Mathf.Pow(Mathf.Abs(z / Half), SuperN), 1 / SuperN);

        // ---------------------------------------------------------------- layout (layout.json)
        [Serializable] public class Island { public string id; public float x, z, rx, rz, wob, phase; }
        [Serializable] public class BridgeL { public string id; public float ax, az, bx, bz, w; public string kind; }
        [Serializable] public class AnchorL { public string id; public float x, z, face; public string sigil; public string[] stops; public int target; }
        [Serializable] public class MarkL { public string id; public float x, y, z, size; }
        [Serializable] public class P3 { public float x, y, z; }
        [Serializable] public class OutlineL { public float z, halfWidth, y0, y1; }
        [Serializable] public class CacheL { public float x, z, face; }
        [Serializable] public class FarL { public string id; public float x, y, z, r; public int seed; }
        [Serializable] public class LayoutData
        {
            public float halfSize, cloudY; public Island[] islands; public BridgeL[] bridges; public AnchorL[] anchors; public MarkL[] marks;
            public P3 centreNode; public OutlineL outline; public CacheL cache; public FarL[] far;
        }
        static LayoutData layout;
        public static LayoutData L => layout ??= JsonUtility.FromJson<LayoutData>(File.ReadAllText(Meshes + "/layout.json"));
        public static Island Isl(string id) => L.islands.First(i => i.id == id);
        public static Vector3 CentreNode => new(L.centreNode.x, L.centreNode.y, L.centreNode.z);
        public static Vector3 MarkPos(string id) { var m = L.marks.First(k => k.id == id); return new Vector3(m.x, m.y, m.z); }
        public static Vector3 RingCentre(AnchorL a) => new(a.x, RingY, a.z);
        /// (yaw deg, pitch deg) from the ring centre to each stop's mark (same as painted_sky_art.stop_yaws).
        public static (float yaw, float pitch)[] StopAngles(AnchorL a) => a.stops.Select(s =>
        {
            var d = MarkPos(s) - RingCentre(a);
            return (Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
        }).ToArray();
        public static Vector3 Facing(AnchorL a) { float f = a.face * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(f), 0, Mathf.Cos(f)); }

        /// Island outline (same function as painted_sky_art.outline_r): normalised distance, 1 = on the edge.
        public static float IslandD(Island i, float x, float z)
        {
            float ux = (x - i.x) / i.rx, uz = (z - i.z) / i.rz;
            float th = Mathf.Atan2(uz, ux);
            float r = 1 + i.wob * (.5f * Mathf.Sin(3 * th + i.phase) + .3f * Mathf.Sin(5 * th + 2 * i.phase) + .2f * Mathf.Sin(2 * th + 3 * i.phase));
            return Mathf.Sqrt(ux * ux + uz * uz) / r;
        }
        public static float NearestIsland(float x, float z, out Island best)
        {
            float d = float.MaxValue; best = null;
            foreach (var i in L.islands) { float k = IslandD(i, x, z); if (k < d) { d = k; best = i; } }
            return d;
        }
        /// Walk from `from` along `dir` until the outline; returns the edge point.
        public static Vector2 EdgeAlong(string island, Vector2 from, Vector2 dir)
        {
            var i = Isl(island); var p = from; dir = dir.normalized;
            for (int k = 0; k < 4000 && IslandD(i, p.x, p.y) < 1; k++) p += dir * .01f;
            return p;
        }
        public static bool DoorLanding(float x, float z) => Mathf.Abs(x) < 6.6f && Mathf.Abs(z) > 41.3f;

        /// Raw ground before the door collars (room coords): flat island tops at ~0, a soft rounded edge, then straight down
        /// to the cloud floor at -9 (hidden from view by PostBuild's top-only terrain skin), a rim rising at the shell.
        public static float Source(float x, float z)
        {
            float d = NearestIsland(x, z, out var isl);
            float top = -.02f + .05f * (Mathf.PerlinNoise(x * .15f + 3, z * .15f + 1) - .5f);
            float cloud = CloudY + .3f * (Mathf.PerlinNoise(x * .05f + 11, z * .05f + 5) - .5f);
            float y;
            if (d < .94f) y = top;
            else if (d < 1f) y = Mathf.Lerp(top, -.35f, SS(.94f, 1f, d));
            else y = Mathf.Lerp(-.35f, cloud, SS(1f, 1f + .6f / Mathf.Min(isl.rx, isl.rz), d));
            float landing = (1 - SS(6.3f, 6.9f, Mathf.Abs(x))) * SS(40.9f, 41.5f, Mathf.Abs(z));
            y = Mathf.Lerp(y, Mathf.Max(y, top), landing);
            // bridge landings (v03): the round island edges fell off under the deck corners (20-54 deg seams at the ends),
            // so a flat pad runs from 2.6 m inside each bridge end to 0.4 m past it, as wide as the deck + 0.5 m.
            foreach (var br in L.bridges)
            {
                var A = new Vector2(br.ax, br.az); var B = new Vector2(br.bx, br.bz); var dd = (B - A).normalized; var sd = new Vector2(-dd.y, dd.x);
                foreach (var (e, dir) in new[] { (A, dd), (B, -dd) })
                {
                    var r = new Vector2(x, z) - e;
                    float t = Vector2.Dot(r, dir), lat = Mathf.Abs(Vector2.Dot(r, sd));
                    // past the end (t > 0) the pad continues 1.5 m UNDER the deck only (lat < w/2 - .15), so the 0.5 m height
                    // grid never interpolates the void into the deck corners; the deck hides that shelf.
                    float half = t > 1f ? br.w * .5f - .15f : t > 0 ? br.w * .5f + .7f : br.w * .5f + 1.2f;   // + a short abutment shelf beside the deck end   // wide on the island side: the bake's slope spread reaches ~1 m in
                    float pad = (1 - SS(1.3f, 1.6f, t)) * SS(-2.8f, -2.4f, t) * (1 - SS(half, half + .3f, lat));
                    if (pad > 0) y = Mathf.Lerp(y, Mathf.Max(y, top), pad);
                }
            }
            float q = Q(x, z);
            float door = Mathf.Lerp(1, SS(7f, 9f, Mathf.Abs(x)), SS(39f, 43.5f, Mathf.Abs(z)));
            y += door * (q > .95f ? (q - .95f) * 120f : 0);
            return Mathf.Min(y, 8f);
        }

        // ---------------------------------------------------------------- routes (room x, z), computed from the layout
        public static Vector2[] MainS, MainH, MainM, MainN, SpurAH, SpurAA, SpurBH, SpurBB, SpurCM, SpurCC, Reveal;
        public static (string name, string island, Vector2[] pts)[] Bands;
        static Vector2 In(string isl, Vector2 from, Vector2 dir) { var e = EdgeAlong(isl, from, dir); return e - dir.normalized * 1.0f; }
        public static void Routes()
        {
            MainS = new[] { new Vector2(0, -44), new Vector2(0, -37.5f), In("S", new Vector2(0, -37.5f), Vector2.up) };
            MainH = new[] { In("H", new Vector2(0, -1.5f), Vector2.down), new Vector2(0, -9.6f), new Vector2(6.3f, -6f), new Vector2(6.3f, 2.2f), new Vector2(2.0f, 6.4f), new Vector2(0, 8.0f), In("H", new Vector2(0, 4), Vector2.up) };
            MainM = new[] { In("M", new Vector2(0, 19.5f), Vector2.down), new Vector2(0, 19.5f), In("M", new Vector2(0, 19.5f), Vector2.up) };
            MainN = new[] { In("N", new Vector2(0, 37.5f), Vector2.down), new Vector2(0, 37.5f), new Vector2(0, 44) };
            SpurAH = new[] { new Vector2(0, -9.6f), new Vector2(-6.5f, -7f), new Vector2(-10.5f, -4f), In("H", new Vector2(-10.5f, -4f), Vector2.left) };
            SpurAA = new[] { In("A", new Vector2(-29f, -4f), Vector2.right), new Vector2(-28.9f, -5.3f) };
            SpurBH = new[] { new Vector2(6.3f, 1f), In("H", new Vector2(6.3f, 1f), Vector2.right) };
            SpurBB = new[] { In("B", new Vector2(29f, 1f), Vector2.left), new Vector2(26.6f, 1.0f), new Vector2(29.1f, 1.6f) };
            SpurCM = new[] { new Vector2(0, 20f), In("M", new Vector2(0, 20f), Vector2.left) };
            SpurCC = new[] { In("C", new Vector2(-23f, 20f), Vector2.right), new Vector2(-21.6f, 20.0f), new Vector2(-23.0f, 21.6f) };
            Reveal = new[] { In("K", new Vector2(24f, 21f), Vector2.left), new Vector2(24.5f, 20.3f), new Vector2(28.6f, 21.1f), new Vector2(30.55f, 23.3f) };   // ends 1 m east of the seal face (the alcove faces +x)
            Bands = new[]
            {
                ("main S", "S", MainS), ("main H", "H", MainH), ("main M", "M", MainM), ("main N", "N", MainN),
                ("spur A heart", "H", SpurAH), ("spur A anchor", "A", SpurAA), ("spur B heart", "H", SpurBH), ("spur B anchor", "B", SpurBB),
                ("spur C mid", "M", SpurCM), ("spur C anchor", "C", SpurCC), ("reveal", "K", Reveal),
            };
        }
        public static IEnumerable<Vector2[]> AllBands() { if (Bands == null) Routes(); return Bands.Select(b => b.pts); }

        static Vector3 K(Vector2 p) => new(p.x, Source(p.x, p.y), p.y);
        static Vector3[] ToBake(IEnumerable<Vector3> pts) => pts.Select(p => p + Bake).ToArray();

        const string Brief = "B8d Beyond the Painted Sky: a temple door opens onto a high place above the clouds at golden dusk (90 x 90 m): " +
            "floating islands of pale stone and grass on a cloud sea, wide parapet bridges, a banded gold/rose/violet sky with a pale ringed " +
            "planet and a few soft stars. Three obelisk-frame projection anchors turn aperture rings to three faint constellation marks in the " +
            "north sky; when all three are aimed right their beams draw the glowing temple outline in the sky and a hidden bridge rises to a " +
            "cache island. No creatures or figures: architecture and light only.";

        [MenuItem("Tools/Reliquary/Echo B8d/Write Painted Sky sources and v01 request")]
        static void Menu() => Debug.Log(Prepare("v01"));

        public static string Folder(string version) => $"{Drafts}/{version}";

        // ---------------------------------------------------------------- entry point
        public static string Prepare(string version)
        {
            layout = null; Routes();
            Folders(Sources); Folders(Mats); Folders(Tex); Directory.CreateDirectory(Evidence);
            var log = new StringBuilder();
            log.Append(PrepareModels());
            var m = Materials();
            ProfileAsset(m);

            var plan = ScriptableObject.CreateInstance<EchoBakePlan>();
            plan.name = "PaintedSkyPlan";
            plan.seed = 1608;
            plan.size = new Vector2(2 * Half, 2 * Half);
            plan.sampleSpacing = .5f;
            plan.quadsPerTile = 80;
            plan.elevation = new Vector2(-10, 8f);
            plan.heightSource = HeightTexture(plan.elevation);
            plan.groundMaterial = m["Ground"]; plan.pathMaterial = m["Ground"]; plan.bankMaterial = m["Ground"];
            plan.paths = new[]
            {
                PathOf(new[] { K(new Vector2(0, -44.6f)), K(new Vector2(0, -41.6f)) }, 1.3f, 1.5f,
                    new EchoSocketCollar { floor = Bake + new Vector3(0, 0, -Half), yaw = 0, halfSize = new Vector2(2.6f, 3.5f), blend = 1.5f }),
                PathOf(new[] { K(new Vector2(0, 41.6f)), K(new Vector2(0, 44.6f)) }, 1.3f, 1.5f,
                    new EchoSocketCollar { floor = Bake + new Vector3(0, 0, Half), yaw = 180, halfSize = new Vector2(2.6f, 3.5f), blend = 1.5f }),
            };
            plan.waters = Array.Empty<EchoWater>();
            plan.scatter = Array.Empty<EchoScatterRule>();
            plan.fitted = Array.Empty<EchoFittedPiece>();
            string planPath = Sources + "/PaintedSkyPlan.asset";
            var existing = AssetDatabase.LoadAssetAtPath<EchoBakePlan>(planPath);
            if (existing) { EditorUtility.CopySerialized(plan, existing); EditorUtility.SetDirty(existing); Object.DestroyImmediate(plan); plan = existing; }
            else AssetDatabase.CreateAsset(plan, planPath);
            AssetDatabase.SaveAssets();

            var field = new EchoBakeField(plan);
            float H(float x, float z) => Height(field, x, z);
            float minH = float.MaxValue, maxH = float.MinValue;
            for (int i = 0; i < (field.X + 1) * (field.Z + 1); i++) { float y = field.Vertex(i).y; minH = Mathf.Min(minH, y); maxH = Mathf.Max(maxH, y); }
            log.AppendLine($"Terrain height range {F(minH)} .. {F(maxH)} m");
            foreach (var b in L.bridges)
            {
                var a = new Vector2(b.ax, b.az); var c = new Vector2(b.bx, b.bz);
                NearestIsland(a.x, a.y, out var ia); NearestIsland(c.x, c.y, out var ic);
                var ea = EdgeAlong(ia.id, a, c - a); var ec = EdgeAlong(ic.id, c, a - c);
                log.AppendLine($"bridge {b.id}: {ia.id} end {F(Vector2.Distance(a, ea))} m inside the edge, {ic.id} end {F(Vector2.Distance(c, ec))} m; ground {F(H(a.x, a.y))}/{F(H(c.x, c.y))}");
            }
            foreach (var (name, isl, pts) in Bands) log.AppendLine($"band {name}: {string.Join(" ", pts.Select(p => $"({F(p.x)},{F(p.y)} y{F(H(p.x, p.y))})"))}");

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
            File.WriteAllText(Evidence + "/painted_sky_plan.json", JsonUtility.ToJson(studio, true));
            var built = Path.Combine(jobDir, version + "-built.json");
            if (File.Exists(built)) File.Delete(built);
            var request = new RoomStudioTools.Request { op = "build", version = version, brief = Brief, themeLevel = 1, plan = studio, name = "PaintedSky" };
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
                log.AppendLine($"{Path.GetFileNameWithoutExtension(path)} tris={tris} bounds min={V(b.min)} max={V(b.max)}");
            }
            return log.ToString();
        }

        // Atlas rows (16, same layout as Stag/Guardian so Stag kit meshes recolour; must match painted_sky_art.py row ids):
        // golden-dusk palette: violet shade, warm gold-cream lit end.
        public static readonly (string name, Color shade, Color lit, float glow)[] AtlasRows =
        {
            ("stone",    new Color(.42f, .38f, .52f), new Color(.93f, .84f, .70f), .50f),
            ("carving",  new Color(.20f, .16f, .28f), new Color(.45f, .38f, .48f), .08f),
            ("lichen",   new Color(.50f, .44f, .50f), new Color(.98f, .86f, .62f), .42f),
            ("moss",     new Color(.24f, .28f, .30f), new Color(.62f, .66f, .36f), .36f),
            ("grass",    new Color(.26f, .30f, .30f), new Color(.74f, .72f, .36f), .36f),
            ("wetstone", new Color(.22f, .19f, .32f), new Color(.52f, .44f, .56f), .30f),
            ("pine",     new Color(.12f, .12f, .20f), new Color(.30f, .34f, .30f), .24f),
            ("timber",   new Color(.20f, .15f, .20f), new Color(.52f, .38f, .30f), .22f),
            ("pale",     new Color(.56f, .52f, .64f), new Color(1.0f, .94f, .82f), .55f),
            ("ygreen",   new Color(.40f, .36f, .30f), new Color(.92f, .80f, .42f), .50f),
            ("cushion",  new Color(.38f, .26f, .40f), new Color(.90f, .58f, .66f), .40f),
            ("bronze",   new Color(.40f, .26f, .18f), new Color(.98f, .74f, .40f), .55f),
            ("foam",     new Color(.66f, .56f, .72f), new Color(1.0f, .88f, .78f), .70f),
            ("crust",    new Color(.40f, .34f, .56f), new Color(.78f, .64f, .78f), .75f),
            ("crystal",  new Color(.70f, .62f, .60f), new Color(1.0f, .96f, .84f), .90f),
            ("tide",     new Color(.10f, .08f, .16f), new Color(.24f, .20f, .30f), .05f),
        };
        const int AtlasW = 128, AtlasRowsN = 16;
        public static readonly Color Haze = new(.80f, .64f, .66f);

        static Dictionary<string, Material> Materials()
        {
            var atlas = Texture("PaintedSkyAtlas", AtlasW, AtlasRowsN * 4, (u, v) => AtlasPixel(u, v, false, false), 128, true);
            var atlasGlow = Texture("PaintedSkyAtlasGlow", AtlasW, AtlasRowsN * 4, (u, v) => AtlasPixel(u, v, true, false), 128, true);
            var farTex = Texture("PaintedSkyAtlasFar", AtlasW, AtlasRowsN * 4, (u, v) => AtlasPixel(u, v, false, true), 128, true);
            var farGlow = Texture("PaintedSkyAtlasFarGlow", AtlasW, AtlasRowsN * 4, (u, v) => AtlasPixel(u, v, true, true), 128, true);
            var stoneTex = Texture("PaintedSkyStoneNoise", 256, 256, StonePixel);
            var d = new Dictionary<string, Material>
            {
                ["Atlas"] = AtlasMat("PaintedSkyAtlas", atlas, atlasGlow),
                ["AtlasFar"] = AtlasMat("PaintedSkyAtlasFar", farTex, farGlow),
                ["GateStone"] = Lit("PaintedSkyGateStone", new Color(.80f, .70f, .64f), .1f, stoneTex, new Vector2(.35f, .35f), new Color(.22f, .17f, .15f)),
                ["Ground"] = Lit("PaintedSkyGround", Color.white, .1f, null, Vector2.one, Color.white),
            };
            var sh = Shader.Find(SkyShader);
            d["Sky"] = SkyMaterial("PaintedSkyProjection", sh, false);
            d["CameraSky"] = SkyMaterial("PaintedSkyCameraSky", sh, true);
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

        /// u = baked light, v = row. Violet in the deep end, a warm gold sheen at the lit end; far = hazed to the dusk haze.
        static Color AtlasPixel(float u, float v, bool glow, bool far)
        {
            int row = Mathf.Clamp(Mathf.FloorToInt(v * AtlasRowsN), 0, AtlasRowsN - 1);
            var r = AtlasRows[row];
            float t = .2f + .8f * Mathf.Pow(u, .95f);
            var c = Color.Lerp(r.shade, r.lit, t);
            c = Color.Lerp(c, new Color(.30f, .24f, .42f), (1 - SS(0f, .35f, u)) * .25f);
            c = Color.Lerp(c, new Color(1f, .86f, .62f), SS(.85f, 1f, u) * .18f);
            if (far) c = Color.Lerp(c, Haze, .45f);
            if (!glow) { c.a = 1; return c; }
            bool rock = row == 0 || row == 2 || row == 8 || row == 13;
            float e = r.glow * 1.2f * ((rock ? .7f : .3f) + (rock ? .3f : .7f) * SS(.2f, 1f, u)) * (far ? 1.2f : 1f);
            var g = c * e; g.a = 1;
            return g;
        }

        static Color StonePixel(float u, float v)
        {
            float n = Fbm(u, v, 23);
            float g = .8f + .3f * n;
            return new Color(g, g * .97f, g * .95f, 1);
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
            m.SetVector("_SunDir", SkySun);
            m.SetColor("_Band0", new Color(.96f, .78f, .48f)); m.SetColor("_Band1", new Color(.90f, .55f, .56f));
            m.SetColor("_Band2", new Color(.60f, .42f, .62f)); m.SetColor("_Band3", new Color(.29f, .23f, .48f)); m.SetColor("_Band4", new Color(.14f, .11f, .27f));
            m.SetVector("_BandY", new Vector4(.05f, .17f, .36f, .66f));
            m.SetColor("_SunColor", new Color(1f, .84f, .54f));
            m.SetVector("_SunGlow", new Vector4(1.15f, .55f, .35f, .45f));
            m.SetVector("_PlanetDir", new Vector3(.72f, .13f, .68f).normalized);
            m.SetColor("_PlanetColor", new Color(.95f, .88f, .86f));
            m.SetVector("_PlanetSize", new Vector4(.034f, 2.3f, 1.55f, .32f));
            m.SetVector("_StarGlow", new Vector4(.011f, .035f, 1f, 0));
            m.SetColor("_CloudLit", new Color(.96f, .85f, .75f)); m.SetColor("_CloudMid", new Color(.66f, .54f, .69f)); m.SetColor("_CloudShade", new Color(.43f, .35f, .56f));
            m.SetFloat("_CloudScale", 1f);
            m.SetVector("_Streaks", new Vector4(.5f, .55f, 0, 0));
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
            // Golden dusk: rose-lavender from the sky, warm equator, violet bounce from the cloud sea below.
            so.FindProperty("ambientSky").colorValue = new Color(.80f, .66f, .70f);
            so.FindProperty("ambientEquator").colorValue = new Color(.72f, .56f, .56f);
            so.FindProperty("ambientGround").colorValue = new Color(.38f, .32f, .46f);
            so.FindProperty("overrideFog").boolValue = true;
            so.FindProperty("fogMode").intValue = (int)FogMode.ExponentialSquared;
            so.FindProperty("fogColor").colorValue = Haze;
            so.FindProperty("fogDensity").floatValue = .009f;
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
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else { m.DisableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); }
            EditorUtility.SetDirty(m);
            return m;
        }

        internal static Material LineMat(string name, Color color)
        {
            string path = $"{Mats}/{name}.mat";
            var sh = Shader.Find(LineShader);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetColor("_Color", color);
            m.SetFloat("_Intensity", 1); m.SetFloat("_Reveal", 2);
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
            var wrap = name.StartsWith("PaintedSkyAtlas") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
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
            foreach (var band in AllBands())
                for (int i = 1; i < band.Length; i++) best = Mathf.Min(best, SegDist(p, band[i - 1], band[i]));
            return best;
        }

        /// Painted island tops over the bake rectangle (UV0 = bake xz / plan size): sun-warmed turf with olive and gold
        /// variation, pink heather patches, pale worn flagstones along the routes and round the door landings, a darker
        /// grass rim at the island edges, long violet shadows from the anchors and the cache mound (low SW sun).
        static void GroundTextures(Func<float, float, float> H, List<(Vector2 p, float h, float r)> casters, Material ground)
        {
            const int w = 900, h = 900;
            var sd = new Vector2(-SunDir.x, -SunDir.z).normalized;
            float ratio = new Vector2(SunDir.x, SunDir.z).magnitude / SunDir.y;
            var shadow = new float[w * h];
            foreach (var t in casters)
            {
                float len = Mathf.Min(14f, t.h * ratio);
                var a = t.p; var b = t.p + sd * len;
                float rad = t.r;
                int x0 = Mathf.Max(0, (int)((Mathf.Min(a.x, b.x) - rad - 1 + Half) / (2 * Half) * w)), x1 = Mathf.Min(w - 1, (int)((Mathf.Max(a.x, b.x) + rad + 1 + Half) / (2 * Half) * w));
                int z0 = Mathf.Max(0, (int)((Mathf.Min(a.y, b.y) - rad - 1 + Half) / (2 * Half) * h)), z1 = Mathf.Min(h - 1, (int)((Mathf.Max(a.y, b.y) + rad + 1 + Half) / (2 * Half) * h));
                for (int zi = z0; zi <= z1; zi++)
                    for (int xi = x0; xi <= x1; xi++)
                    {
                        var q = new Vector2((xi + .5f) / w * 2 * Half - Half, (zi + .5f) / h * 2 * Half - Half);
                        var ab = b - a; float tt = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(.001f, ab.sqrMagnitude));
                        float rr = rad * Mathf.Lerp(1f, .55f, tt);
                        float s = (1 - SS(rr * .6f, rr * 1.15f, SegDist(q, a, b))) * .5f * (1 - .4f * tt);
                        int i = zi * w + xi;
                        shadow[i] = 1 - (1 - shadow[i]) * (1 - s);
                    }
            }
            var albedo = new Color[w * h]; var glow = new Color[w * h];
            for (int zi = 0; zi < h; zi++)
                for (int xi = 0; xi < w; xi++)
                {
                    float u = (xi + .5f) / w, v = (zi + .5f) / h;
                    float x = u * 2 * Half - Half, z = v * 2 * Half - Half;
                    float n = Fbm(u * 4, v * 4, 22), fine = TileNoise(u * 60, v * 60, 64, 32);
                    float grain = TileNoise(u * 140, v * 140, 128, 61);
                    var c = Color.Lerp(new Color(.50f, .52f, .30f), new Color(.70f, .68f, .36f), n);          // sun-warmed turf
                    c = Color.Lerp(c, new Color(.82f, .70f, .38f), SS(.6f, .75f, Fbm(u * 6 + 3, v * 6, 41)) * .55f);   // dry gold grass
                    float heather = SS(.64f, .74f, Fbm(u * 9 + 7, v * 9 + 2, 52));
                    c = Color.Lerp(c, new Color(.78f, .50f, .60f) * (.9f + .2f * grain), heather * .7f);          // pink heather patches
                    c *= .9f + .18f * fine;
                    float rd = RouteDist(x, z) + (n - .5f) * .6f;
                    float path = Mathf.Max(1 - SS(.85f, 1.6f, rd), DoorLanding(x, z) ? 1 : 0);
                    float cellN = Fbm(u * 34, v * 34, 93), cellE = Mathf.Abs(Mathf.Repeat(cellN * 7f, 1f) - .5f);
                    var pave = Color.Lerp(new Color(.80f, .72f, .62f), new Color(.95f, .88f, .76f), SS(.3f, .7f, Fbm(u * 50, v * 50, 94))) * (.88f + .16f * fine);
                    pave = Color.Lerp(pave, new Color(.50f, .44f, .46f), SS(.38f, .48f, cellE) * .6f);                 // joints
                    pave = Color.Lerp(pave, c, SS(.55f, .75f, Fbm(u * 12 + 5, v * 12, 95)) * .45f);                     // grass between flags
                    c = Color.Lerp(c, pave, path * .85f);
                    // island rim: darker, lusher grass within ~1.2 m of the edge (reads as a turf lip)
                    float d = NearestIsland(x, z, out var isl);
                    float rim = SS(1f - 1.4f / Mathf.Min(isl.rx, isl.rz), 1f, d) * (DoorLanding(x, z) ? 0 : 1);
                    c = Color.Lerp(c, new Color(.36f, .42f, .30f) * (.9f + .2f * fine), rim * .55f);
                    float sh = shadow[zi * w + xi];
                    var shaded = Color.Lerp(c * .62f, new Color(.42f, .34f, .52f), .3f);                               // violet shadow
                    var col = Color.Lerp(c, shaded, sh);
                    col.a = 1;
                    albedo[zi * w + xi] = col;
                    var e = c * (.30f * (1 - sh) + .10f); e.a = 1;
                    glow[zi * w + xi] = e;
                }
            var at = SaveTex("PaintedSkyGroundPaint", w, h, albedo);
            var gt = SaveTex("PaintedSkyGroundGlow", w, h, glow);
            ground.SetTexture("_BaseMap", at);
            ground.SetTexture("_EmissionMap", gt);
            ground.SetColor("_EmissionColor", Color.white);
            // v04: close-range brush detail (the 10 cm/px paint went to blotches within ~6 m of the camera): a tileable
            // grey (0.5 = neutral, URP Lit detail x2) texture of short painted grass strokes, 1 tile per 1.5 m.
            var detail = GrassStrokes();
            ground.EnableKeyword("_DETAIL_MULX2");
            ground.SetTexture("_DetailAlbedoMap", detail);
            ground.SetTextureScale("_DetailAlbedoMap", new Vector2(60, 60));
            ground.SetFloat("_DetailAlbedoMapScale", 1f);
            Normalize(ground);
            AssetDatabase.SaveAssets();
        }

        static Texture2D GrassStrokes()
        {
            const int n = 256;
            var px = new float[n * n];
            for (int i = 0; i < px.Length; i++) px[i] = .5f;
            var rng = new System.Random(4711);
            for (int k = 0; k < 1400; k++)
            {
                float x0 = (float)rng.NextDouble() * n, y0 = (float)rng.NextDouble() * n;
                float len = 5 + 10 * (float)rng.NextDouble(), ang = 1.25f + .6f * ((float)rng.NextDouble() - .5f);
                float val = rng.NextDouble() < .55 ? .62f + .1f * (float)rng.NextDouble() : .36f + .08f * (float)rng.NextDouble();
                for (float t = 0; t < len; t += .5f)
                {
                    float w = 1.4f * (1 - t / len) + .4f;                                       // blade tapers to a tip
                    for (float o = -w; o <= w; o += .5f)
                    {
                        int x = ((int)(x0 + Mathf.Cos(ang) * t + o) % n + n) % n, y = ((int)(y0 + Mathf.Sin(ang) * t) % n + n) % n;
                        px[y * n + x] = Mathf.Lerp(px[y * n + x], val, .7f);
                    }
                }
            }
            var col = new Color[n * n];
            for (int i = 0; i < col.Length; i++) col[i] = new Color(px[i], px[i], px[i], 1);
            var tex = SaveTex("PaintedSkyGrassDetail", n, n, col);
            if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex)) is TextureImporter ti && (ti.wrapMode != TextureWrapMode.Repeat || ti.sRGBTexture))
            { ti.wrapMode = TextureWrapMode.Repeat; ti.sRGBTexture = false; ti.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GetAssetPath(tex));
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
                float gx = (x + .5f) / w * 2 * Half - Half, gz = (z + .5f) / h * 2 * Half - Half;
                float v = Mathf.InverseLerp(elevation.x, elevation.y, Source(gx, gz));
                pixels[z * w + x] = new Color(v, v, v, 1);
            }
            string path = Sources + "/PaintedSkyHeight.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!tex)
            {
                tex = new Texture2D(w, h, TextureFormat.RGBAFloat, false, true) { name = "PaintedSkyHeight", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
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

        internal static float Height(EchoBakeField f, float gx, float gz)
        {
            float bx = Mathf.Clamp((gx + Half) / f.Step, 0, f.X - .001f), bz = Mathf.Clamp((gz + Half) / f.Step, 0, f.Z - .001f);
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

        public static readonly (string id, Vector2 p, float h)[] Columns =
        {
            ("Ps_Column_A", new Vector2(-5.2f, -40.6f), 2.6f), ("Ps_Column_B", new Vector2(5.6f, -35.2f), 1.5f),
            ("Ps_Column_A", new Vector2(-9.5f, 4.5f), 2.6f), ("Ps_Column_B", new Vector2(10.2f, -7.5f), 1.5f),
            ("Ps_Column_B", new Vector2(-4.8f, 40.5f), 1.5f), ("Ps_Column_A", new Vector2(5.6f, 35.6f), 2.6f),
            ("Ps_Column_A", new Vector2(34.6f, -2.8f), 2.6f), ("Ps_Column_B", new Vector2(-34.8f, -1.2f), 1.5f),
            ("Ps_Column_B", new Vector2(-29.2f, 26.2f), 1.5f),
        };

        /// Returns the shade casters (xz, height, radius) for the ground paint.
        static List<(Vector2 p, float h, float r)> Pieces(List<RoomStudioTools.Piece> pieces, Func<float, float, float> H, StringBuilder log)
        {
            string atlas = MatPath("PaintedSkyAtlas"), far = MatPath("PaintedSkyAtlasFar"), gate = MatPath("PaintedSkyGateStone");
            var casters = new List<(Vector2 p, float h, float r)>();

            // Doorways: the gate wall round each 2.845 x 3.92 opening, the Stag masonry relief (recoloured), and a stone
            // platform under the landing (the door terrace juts out over the clouds; its terrain wall is hidden).
            foreach (var (tag, sz) in new[] { ("S", -1f), ("N", 1f) })
            {
                float zc = sz * (Half - .75f);
                pieces.Add(Block($"Gate stone west {tag}", new Vector3(-3.7112f, 2.7f, zc), 0, new Vector3(4.578f, 6.6f, 1.5f), gate));
                pieces.Add(Block($"Gate stone east {tag}", new Vector3(3.7112f, 2.7f, zc), 0, new Vector3(4.578f, 6.6f, 1.5f), gate));
                pieces.Add(Block($"Gate stone head {tag}", new Vector3(0, 4.96f, zc), 0, new Vector3(2.845f, 2.08f, 1.5f), gate));
                pieces.Add(Prefab($"Gate masonry {tag}", tag == "S" ? "Stag_GateWall_S" : "Stag_GateWall_N", new Vector3(0, 0, sz * (Half - 1.5f)), 1f, atlas, true));
                pieces.Add(Block($"Door terrace {tag}", new Vector3(0, -1.6f, sz * (Half - 1.95f)), 0, new Vector3(13.4f, 3.1f, 3.9f), gate));
            }

            // Sky projection (replaced by the closed bowl in PostBuild).
            {
                const float t = .1f;
                float midY = (CapY + PanelBottom) / 2, hgt = CapY - PanelBottom, ix = Half - .15f;
                string sky = MatPath("PaintedSkyProjection");
                pieces.Add(Block("Sky projection cap", new Vector3(0, CapY, 0), 0, new Vector3(2 * Half - .1f, t, 2 * Half - .1f), sky, false));
                pieces.Add(Block("Sky projection east", new Vector3(ix, midY, 0), 0, new Vector3(t, hgt, 2 * Half - .1f), sky, false));
                pieces.Add(Block("Sky projection west", new Vector3(-ix, midY, 0), 0, new Vector3(t, hgt, 2 * Half - .1f), sky, false));
                foreach (int side in new[] { -1, 1 })
                {
                    string s = side < 0 ? "south" : "north";
                    float z = side * ix, wide = Half - .05f - 9;
                    pieces.Add(Block($"Sky projection {s} A", new Vector3(-(9 + wide / 2), midY, z), 0, new Vector3(wide, hgt, t), sky, false));
                    pieces.Add(Block($"Sky projection {s} B", new Vector3(9 + wide / 2, midY, z), 0, new Vector3(wide, hgt, t), sky, false));
                }
            }

            // Islands: the eroded undersides (room-coordinate meshes), bridges, anchors, the Heart dais, the cache mound.
            foreach (var i in L.islands) pieces.Add(Prefab($"Island skirt {i.id}", $"Ps_Skirt_{i.id}", Vector3.zero, 1f, atlas, true));
            foreach (var b in L.bridges)
                pieces.Add(Prefab(b.kind == "hidden" ? "Hidden bridge" : $"Bridge {b.id}", $"Ps_Bridge_{b.id}", Vector3.zero, 1f, atlas, true));
            foreach (var a in L.anchors)
            {
                pieces.Add(Prefab($"Anchor {a.id}", $"Ps_Anchor_{a.id}", Vector3.zero, 1f, atlas, true));
                var sdir = new Vector2(Facing(a).z, -Facing(a).x);
                casters.Add((new Vector2(a.x, a.z) + sdir * 1.85f, 9.4f, .55f)); casters.Add((new Vector2(a.x, a.z) - sdir * 1.85f, 9.4f, .55f));
                casters.Add((new Vector2(a.x, a.z), 1f, 2.2f));
            }
            pieces.Add(Prefab("Heart dais", "Ps_Heart", Vector3.zero, 1f, atlas, true));
            pieces.Add(Prefab("Cache mound", "Ps_CacheMound", new Vector3(L.cache.x, 0, L.cache.z), 1f, atlas, true));
            casters.Add((new Vector2(L.cache.x - .9f, L.cache.z), 5f, 3.2f));
            int ci = 0;
            foreach (var c in Columns)
            {
                pieces.Add(Prefab($"Column stub {++ci:D2}", c.id, new Vector3(c.p.x, H(c.p.x, c.p.y) - .05f, c.p.y), 1f, atlas, true));
                casters.Add((c.p, c.h, .55f));
                float rd = RouteDist(c.p.x, c.p.y);
                if (rd < 2.2f) log.AppendLine($"column {ci} only {F(rd)} m from a route");
            }

            // Far floating islands (visual only, far atlas) and cloud banks below the island rims (no colliders).
            foreach (var f in L.far)
            {
                var piece = Prefab($"Far island {f.id}", $"Ps_Far_{f.id}", new Vector3(f.x, f.y, f.z), 1f, far, false);
                pieces.Add(piece);
            }
            var clouds = new (string m, Vector3 p, float yaw, float s)[]
            {
                ("Ps_CloudSheet", new Vector3(-17f, -8.2f, -22f), 20, 1f), ("Ps_CloudSheet", new Vector3(18f, -8.4f, -18f), -15, 1f),
                ("Ps_CloudSheet", new Vector3(-15f, -8.3f, 30f), 10, 1f), ("Ps_CloudSheet", new Vector3(16f, -8.6f, 38f), -5, .9f),
                ("Ps_Cloud_C", new Vector3(-6.5f, -8.8f, -21f), 15, 1f), ("Ps_Cloud_A", new Vector3(6f, -8.5f, 13f), -20, 1f),
                ("Ps_Cloud_B", new Vector3(-18.5f, -8.0f, 6f), 30, 1f), ("Ps_Cloud_D", new Vector3(18f, -7.8f, 9f), 0, 1.1f),
                ("Ps_Cloud_C", new Vector3(-12f, -8.8f, 31f), -10, 1f), ("Ps_Cloud_A", new Vector3(13f, -8.2f, 29.5f), 10, 1f),
                ("Ps_Cloud_B", new Vector3(-36f, -8.4f, 10f), 0, 1.1f), ("Ps_Cloud_D", new Vector3(38f, -8.0f, 14f), 20, 1f),
                ("Ps_Cloud_A", new Vector3(-36f, -8.6f, -28f), -25, 1.1f), ("Ps_Cloud_C", new Vector3(34f, -8.9f, -30f), 5, 1f),
                ("Ps_Cloud_D", new Vector3(-24f, -7.6f, -12f), 0, .9f), ("Ps_Cloud_B", new Vector3(20f, -8.1f, -6f), 0, 1f),
                // B10: long low streaks
                ("Ps_CloudStreak", new Vector3(-2f, -7.0f, -38f), 6, 1f), ("Ps_CloudStreak", new Vector3(-31f, -6.9f, 20f), 82, .9f),
                ("Ps_CloudStreak", new Vector3(31f, -7.2f, -12f), 96, .9f), ("Ps_CloudStreak", new Vector3(6f, -7.4f, 41f), -4, 1f),
            };
            int cl = 0;
            foreach (var c in clouds)
            {
                var piece = Prefab($"Cloud {++cl:D2}", c.m, c.p, c.s, atlas, false);
                piece.rotation = new Vector3(0, c.yaw, 0);
                pieces.Add(piece);
            }

            // Heather tufts at the island rims (Stag heather/wild cushions recolour to the pink cushion rows), no colliders.
            {
                var rng = new System.Random(2608);
                float R() => (float)rng.NextDouble();
                int tufts = 0;
                foreach (var i in L.islands)
                {
                    int n = Mathf.RoundToInt((i.rx + i.rz) * 1.2f);
                    for (int k = 0; k < n; k++)
                    {
                        float th = R() * Mathf.PI * 2, rr = .72f + .2f * R();
                        var p = new Vector2(i.x + Mathf.Cos(th) * i.rx * rr, i.z + Mathf.Sin(th) * i.rz * rr);
                        if (IslandD(i, p.x, p.y) > .9f || RouteDist(p.x, p.y) < 2.0f) continue;
                        if (L.anchors.Any(a => Vector2.Distance(p, new Vector2(a.x, a.z)) < 3.4f)) continue;
                        if (Vector2.Distance(p, new Vector2(L.cache.x, L.cache.z)) < 4.6f || Vector2.Distance(p, new Vector2(0, -1.5f)) < 5.2f) continue;
                        if (Columns.Any(c => Vector2.Distance(p, c.p) < 1.4f) || DoorLanding(p.x, p.y)) continue;
                        if (L.bridges.Any(b => SegDist(p, new Vector2(b.ax, b.az), new Vector2(b.bx, b.bz)) < b.w * .5f + 1.2f)) continue;
                        string cm = R() < .6f ? (R() < .5f ? "Stag_Heather_A" : "Stag_Heather_B") : (R() < .5f ? "Stag_Wild_A" : "Stag_Wild_B");
                        var piece = Prefab($"Heather {++tufts:D3}", cm, new Vector3(p.x, H(p.x, p.y) - .02f, p.y), .9f + .5f * R(), atlas, false);
                        piece.rotation = new Vector3(0, R() * 360, 0);
                        pieces.Add(piece);
                    }
                }
                log.AppendLine($"heather tufts {tufts}, clouds {cl}, columns {ci}");
            }
            return casters;
        }

        internal static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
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
            var routes = new List<EchoValidationPlan.Band>();
            foreach (var (name, isl, pts) in Bands)
            {
                var d = Dense(pts);
                if (name == "main S") d[0] = new Vector3(0, 0, -Half + 1.5f);
                if (name == "main N") d[^1] = new Vector3(0, 0, Half - 1.5f);
                routes.Add(Band($"{name} (island {isl})", name.StartsWith("main") ? 2.0f : name == "reveal" ? .8f : 1.6f, d));
            }
            var features = L.bridges.Where(b => b.kind != "hidden").Select(b =>
            {
                float fw = Mathf.Min(2.2f, b.w - 1.4f);
                var a = new Vector2(b.ax, b.az); var c = new Vector2(b.bx, b.bz);
                int n = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(a, c)));
                var pts = Enumerable.Range(0, n + 1).Select(k => { var q = Vector2.Lerp(a, c, k / (float)n); return new Vector3(q.x, .04f, q.y); }).ToArray();
                return new EchoValidationPlan.Band { name = $"Bridge {b.id}", width = fw, maxGrade = 25, points = pts };
            }).ToArray();
            var eyes = Bands.SelectMany(b => b.pts.Skip(1).Take(Mathf.Max(0, b.pts.Length - 2))).Select(p => At(p.x, p.y)).ToArray();
            var checks = new EchoValidationPlan
            {
                hiddenSurfaces = new[] { "Ceiling", "Walls" },
                routes = routes.ToArray(),
                features = features,
                waters = Array.Empty<EchoValidationPlan.Water>(),
                elevatedEyes = eyes,
            };
            return new RoomStudioTools.Plan
            {
                title = "Beyond the Painted Sky",
                concept = "A temple door opens onto a high place above the clouds at golden dusk: floating islands of pale stone and grass joined by wide parapet bridges over a cloud sea; the shell hides behind a banded dusk sky with a pale ringed planet; the temple shows only as a carved alcove on the cache island, reached by a bridge that rises after the solve.",
                focalFeature = "The central Heart island with its gold-inlaid dais, three tall obelisk-frame projection anchors on the outer islands, and three faint constellation marks in the north sky.",
                gameplay = "Turn each anchor's aperture ring (3 stops, marked by shape notches) until it aims at the constellation carved on its plinth; when all three are aimed, the server resolves once: beams draw the temple outline in the sky and a hidden bridge rises to the cache island. Falls are caught and return the player to the last route.",
                routes = Bands.Select(b => b.name).ToArray(),
                elevations = new[] { 0f, CloudY },
                width = 2 * Half, depth = 2 * Half, height = RoomH,
                doors = new[] { "south", "north" },
                hideShell = new[] { "Floor" },
                pieces = pieces.ToArray(),
                views = PaintedSkyViews.StudioViews(),
                roomKind = RoomStudioKind.OutdoorIllusion,
                validationMode = RoomStudioCapabilities.ValidationMode.Echo,
                echoProfile = Profile,
                ownsRoomLights = true,
                bakePlan = bakePlan,
                bakeOffset = -Bake,
                waterOrigins = Array.Empty<RoomStudioTools.WaterOrigin>(),
                placement = new RoomStudioTools.Envelope { min = new Vector3(-Half, EnvFloor, -Half), max = new Vector3(Half, RoomH + .3f, Half) },
                cameraVolume = new RoomStudioTools.Envelope { min = new Vector3(-Half + .65f, EnvFloor + .1f, -Half + .65f), max = new Vector3(Half - .65f, RoomH - .4f, Half - .65f) },
                echoChecks = checks,
            };
        }

        static EchoValidationPlan.Band Band(string name, float width, Vector3[] pts) => new() { name = name, width = width, maxGrade = 25, points = pts };

        // ---------------------------------------------------------------- helpers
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
    public static class PaintedSkyViews
    {
        public static readonly (string name, Vector3 eye, Vector3 target)[] Views =
        {
            ("door_S", new Vector3(0, 1.75f, -42.4f), new Vector3(0f, 4.5f, 0f)),
            ("door_N", new Vector3(0, 1.75f, 42.4f), new Vector3(0f, 2.5f, 0f)),
            ("hero", new Vector3(4f, 2.4f, -16f), new Vector3(0f, 9f, 20f)),
            ("sky_clue", new Vector3(0, 1.8f, 12f), new Vector3(0f, 22f, 43f)),
            ("anchor_A", new Vector3(-26.2f, 2.6f, -3.6f), new Vector3(-32.2f, 4.4f, -6.6f)),
            ("anchor_B", new Vector3(26.4f, 2.6f, 4.2f), new Vector3(32.4f, 4.4f, 1.6f)),
            ("anchor_C", new Vector3(-21.2f, 2.6f, 25f), new Vector3(-26.4f, 4.4f, 22.6f)),
            ("outline", new Vector3(0, 2.2f, -8f), new Vector3(0f, 16f, 43f)),
            ("bridge_rise", new Vector3(1.5f, 3.2f, 16.5f), new Vector3(15f, -1.5f, 21f)),
            ("cache", new Vector3(31.4f, 1.9f, 21.4f), new Vector3(26.8f, 1.5f, 24.6f)),
            ("clouds_W", new Vector3(-4f, 2.2f, -20f), new Vector3(-40f, -4f, -8f)),
            ("clouds_E", new Vector3(4f, 2.2f, -20f), new Vector3(40f, -4f, -8f)),
        };

        internal static RoomStudioTools.View[] StudioViews() =>
            Views.Select(v => new RoomStudioTools.View { name = v.name, eye = v.eye, target = v.target, fov = 66 }).ToArray();
    }
}
