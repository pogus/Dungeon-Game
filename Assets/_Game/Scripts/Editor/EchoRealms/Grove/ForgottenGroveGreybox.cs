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

namespace Shirel.EchoRealms.Grove
{
    /// B5a Forgotten Grove greybox. Writes the B2 bake sources (height field, paths, stepped stream, fitted rock fins)
    /// and a B4 Studio job + build request; the Studio itself builds, validates and captures the candidate.
    /// Grove coords: X east, Z north, y=0 at both sockets. Bake coords = grove + (40,0,40).
    public static partial class ForgottenGroveGreybox
    {
        public const string Job = "forgotten_grove";
        public const string Sources = "Assets/_Game/Rooms/StudioDrafts/ForgottenGrove/Greybox";
        const string Fixture = "Assets/_Game/Art/Environment/EchoRealms/BakeFixture";
        const string Sky = "Assets/_Game/Rooms/StudioDrafts/EchoIsolation/WarmProjection.mat";
        const string Profile = "Assets/_Game/Rooms/StudioDrafts/EchoIsolation/WarmLook.asset";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly Vector3 Bake = new(40, 0, 40);

        // ---------------------------------------------------------------- terrain source (grove coords)
        static float SS(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        static float Gauss(float x, float z, float cx, float cz, float rx, float rz) =>
            Mathf.Exp(-((x - cx) * (x - cx) / (rx * rx) + (z - cz) * (z - cz) / (rz * rz)));

        public static float Source(float x, float z)
        {
            float h = .35f + .5f * (Mathf.PerlinNoise(x * .07f + 11.3f, z * .07f + 3.7f) - .5f);
            h -= 1.0f * Gauss(x, z, 1, -6, 11, 9);
            h += SS(14, 22, x - 2 * Mathf.Sin(.2f * z)) * (7 + 4 * SS(22, 34, x)) * SS(-16, -8, z);
            h += 1.6f * Gauss(x, z, 12, 3, 6, 6) + 2.2f * Gauss(x, z, 10, 21, 5, 5) + 3.5f * Gauss(x, z, 33, -36, 4, 4);
            h += SS(-21, -30, x + 3 * Mathf.Cos((z - 10) * .12f)) * (7.5f + 3 * SS(-30, -38, x));
            // Spillway bench: the perched upper stream (1.95..2.55) needs banks above its surface or the pool spills sideways.
            var a = new Vector2(14.0f, 13.6f); var ab = new Vector2(18.5f, 21.5f) - a;
            float t = Mathf.Clamp01(Vector2.Dot(new Vector2(x, z) - a, ab) / ab.sqrMagnitude);
            float d = Vector2.Distance(new Vector2(x, z), a + ab * t);
            h = Mathf.Max(h, (2.3f + .6f * t) * SS(4.0f, 2.4f, d));
            float e = Mathf.Min(40 - Mathf.Abs(x), 40 - Mathf.Abs(z));
            float ridge = SS(9, 3, e) * 9 + SS(3, 0, e) * 3;
            return Mathf.Max(h, ridge);
        }

        // ---------------------------------------------------------------- routes (grove coords, y = grade level)
        static readonly Vector3[] MainSouth =
        {
            new(0,0,-40), new(0,0,-35.5f), new(-2.6f,.12f,-31.5f), new(-6,.3f,-26), new(-8,.4f,-19), new(-6.5f,.25f,-13.5f),
            new(-2.77f,-.30f,-8.9f), new(-1,-.62f,-7), new(.77f,-.30f,-5.1f), new(6,.5f,-1.5f), new(13,1.6f,4), new(13.3f,2.6f,9)
        };
        static readonly Vector3[] MainNorth =
        {
            new(12.5f,2.6f,18.6f), new(11.6f,2.2f,22), new(9,1.5f,26), new(5.5f,.8f,30.5f), new(1.6f,.2f,33.2f), new(0,0,35.5f), new(0,0,40)
        };
        static readonly Vector3[] OverlookLoop =
        {
            // South leg climbs in one straight line; it only turns on the flat (a turn on a grade creases the band).
            new(13.6f,1.84f,5.2f), new(21.0f,5.3f,11.8f), new(21.9f,5.5f,12.6f), new(22.5f,5.5f,13.6f), new(22.5f,5.5f,16.2f), new(23.3f,5.5f,19.3f), new(23.6f,5.25f,22.2f), new(23.0f,4.85f,24.9f),
            new(21.4f,4.2f,27.0f), new(20.45f,3.88f,27.85f), new(19.4f,3.55f,28.4f), new(18.3f,3.25f,28.8f), new(17.2f,2.95f,29.0f), new(13.5f,2.1f,28.8f), new(9.8f,1.5f,26.6f)
        };
        static readonly Vector3[] Gallery = { new(20.9f,5.5f,14.8f), new(21.1f,5.5f,17.0f) };
        static readonly Vector3[] ShrineTrack =
        {
            new(11.4f,2.15f,22.4f), new(8,1.8f,20.2f), new(3,1.3f,18.2f), new(-3,1.0f,16.6f), new(-10,1.0f,14.2f),
            new(-17,1.3f,12.4f), new(-23,1.5f,11.4f), new(-28,1.5f,11), new(-31.5f,1.5f,11)
        };
        static readonly Vector3[] RecessSpur = { new(-24,1.5f,11.6f), new(-24,1.5f,15.2f) };

        // Stream: (x, level, z, half width). One water body; knot y = surface level.
        static readonly Vector4[] Stream =
        {
            new(18.4f,2.55f,22.5f,.9f), new(17.3f,2.3f,19,.9f), new(16.2f,2.05f,15.6f,1.05f), new(14.4f,1.95f,14.4f,1.3f),
            new(12.2f,.35f,13.5f,1.4f), new(8.5f,.2f,12.4f,1.4f), new(3.5f,.05f,10,1.4f), new(-1.5f,-.1f,6.5f,1.5f),
            new(-4.8f,-.2f,2,1.7f), new(-5,-.3f,-2.5f,2.0f), new(-1,-.42f,-7,2.2f), new(3,-.55f,-12,1.8f),
            new(9,-.68f,-18,1.6f), new(16,-.8f,-23.5f,1.6f), new(23,-.9f,-28,1.6f), new(24.6f,-.92f,-29.0f,1.5f) // ends under the culvert cover
        };
        const float StreamDepth = .2f; // shallow: an orbiting camera kept .3 m off the bed stays above the surface

        static Vector3[] ToBake(Vector3[] pts) => pts.Select(p => p + Bake).ToArray();

        // ---------------------------------------------------------------- entry point
        [MenuItem("Tools/Reliquary/Echo B5a/Write Grove sources and v01 request")]
        static void Menu() => Debug.Log(Prepare("v01"));

        public static string Prepare(string version) => Prepare(version, true);

        public static string Prepare(string version, bool request)
        {
            Folders(Sources);
            var log = new StringBuilder();
            var plan = ScriptableObject.CreateInstance<EchoBakePlan>();
            plan.name = "GrovePlan";
            plan.seed = 1205;
            plan.size = new Vector2(80, 80);
            plan.sampleSpacing = .5f;
            plan.quadsPerTile = 80;
            plan.elevation = new Vector2(-3, 15);
            plan.heightSource = HeightTexture(plan.elevation);
            plan.groundMaterial = Load<Material>(Fixture + "/Ground.mat");
            plan.pathMaterial = Load<Material>(Fixture + "/Path.mat");
            plan.bankMaterial = Load<Material>(Fixture + "/Bank.mat");
            plan.paths = new[]
            {
                // Bake order matters: a later path overrides earlier ones. Main north bakes after the shrine track so the
                // track cannot pull the span landing down; the loop bakes after main south so its climb has no crease.
                PathOf(MainSouth, 1.4f, 2f, new EchoSocketCollar { floor = Bake + new Vector3(0,0,-40), yaw = 0, halfSize = new Vector2(2.6f,5.5f), blend = 2 }),
                PathOf(OverlookLoop, 1.3f, 3.5f),
                PathOf(ShrineTrack, 1.2f, 4f),
                PathOf(MainNorth, 1.4f, 2f, new EchoSocketCollar { floor = Bake + new Vector3(0,0,40), yaw = 180, halfSize = new Vector2(2.6f,5.5f), blend = 2 }),
                PathOf(RecessSpur, 1.25f, 1.6f),
                PathOf(Gallery, 1.1f, .9f),
            };
            plan.waters = new[] { new EchoWater { spline = StreamPrefab(), material = Load<Material>(Fixture + "/FixtureWater.mat"),
                depth = StreamDepth, bankBlend = 1.5f, endBlend = 2, noScatterMargin = 1 } };
            plan.scatter = Array.Empty<EchoScatterRule>();
            plan.fitted = Array.Empty<EchoFittedPiece>();

            var field = new EchoBakeField(plan);
            float H(float x, float z) => Height(field, x, z);

            var grounding = new List<string> { "name,base_y,min_ground,max_ground,top_y,sunk_m" };
            var fins = FinsPrefab(H, grounding);
            plan.fitted = new[] { new EchoFittedPiece { prefab = fins, position = Vector3.zero, euler = Vector3.zero } };
            string planPath = Sources + "/GrovePlan.asset";
            var existing = AssetDatabase.LoadAssetAtPath<EchoBakePlan>(planPath);
            if (existing) { EditorUtility.CopySerialized(plan, existing); EditorUtility.SetDirty(existing); Object.DestroyImmediate(plan); plan = existing; }
            else AssetDatabase.CreateAsset(plan, planPath);
            AssetDatabase.SaveAssets();

            var pieces = new List<RoomStudioTools.Piece>();
            Structures(pieces, H, grounding);
            SkyBox(pieces);

            float minH = float.MaxValue, maxH = float.MinValue;
            for (int i = 0; i < (field.X + 1) * (field.Z + 1); i++) { float y = field.Vertex(i).y; minH = Mathf.Min(minH, y); maxH = Mathf.Max(maxH, y); }
            log.AppendLine($"Terrain height range {minH.ToString("0.00", Inv)} .. {maxH.ToString("0.00", Inv)} m");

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
            int n = int.Parse(version.Substring(1), Inv);
            job.lastVersion = Mathf.Max(job.lastVersion, n);
            File.WriteAllText(jobPath, JsonUtility.ToJson(job, true));
            File.WriteAllText(Path.Combine(jobDir, version + "-plan.json"), JsonUtility.ToJson(studio, true));
            File.WriteAllLines("Docs/Hub/EchoRealms/evidence/B5a/grounding.csv", grounding);
            File.WriteAllText("Docs/Hub/EchoRealms/evidence/B5a/grove_plan.json", JsonUtility.ToJson(studio, true));
            if (!request) return log.ToString() + "Sources only, no request.";
            var studioRequest = new RoomStudioTools.Request { op = "build", version = version, brief = Brief, themeLevel = 1, plan = studio, name = "ForgottenGrove" };
            File.WriteAllText(Path.Combine(jobDir, version + "-build.request.json"), JsonUtility.ToJson(studioRequest, true));
            log.AppendLine($"Wrote {planPath}, fins prefab, {pieces.Count} Studio pieces, job + {version} build request.");
            return log.ToString();
        }

        /// Lists every grid triangle inside a path band that is steeper than the path limit (grove coords), worst first.
        public static string GradeReport()
        {
            var plan = Load<EchoBakePlan>(Sources + "/GrovePlan.asset");
            var field = new EchoBakeField(plan);
            var sb = new StringBuilder();
            for (int p = 0; p < plan.paths.Length; p++)
            {
                var bad = new List<(float slope, Vector3 at)>();
                float max = 0;
                for (int z = 0; z < field.Z; z++)
                for (int x = 0; x < field.X; x++)
                {
                    foreach (var t in new[] { (field.Vertex(x, z), field.Vertex(x, z + 1), field.Vertex(x + 1, z)),
                                              (field.Vertex(x + 1, z), field.Vertex(x, z + 1), field.Vertex(x + 1, z + 1)) })
                    {
                        var (a, b, c) = t;
                        var centre = (a + b + c) / 3;
                        if (field.Paths[p].Nearest(EchoBakeField.Flat(centre)).distance > plan.paths[p].halfWidth) continue;
                        float slope = Vector3.Angle(Vector3.Cross(b - a, c - a), Vector3.up);
                        if (slope > 90) slope = 180 - slope;
                        max = Mathf.Max(max, slope);
                        if (slope > plan.paths[p].maxSlope) bad.Add((slope, centre - Bake));
                    }
                }
                sb.AppendLine($"path {p}: max {F(max)} over {bad.Count}");
                foreach (var b in bad.OrderByDescending(b => b.slope).Take(8)) sb.AppendLine($"   {F(b.slope)} at ({F(b.at.x)},{F(b.at.y)},{F(b.at.z)})");
            }
            return sb.ToString();
        }

        /// Runs the named B3 checks on a built candidate and lists failing samples grouped on a 1 m grid (diagnostic only).
        public static string Failures(string version, string checks)
        {
            var def = Load<RoomDefinition>($"Assets/_Game/Rooms/StudioDrafts/ForgottenGrove/{version}/Definitions/Studio_Room_Def.asset");
            var sb = new StringBuilder();
            var map = new Dictionary<string, Func<EchoRoomProbe, EchoCheck>>
            {
                ["continuity"] = EchoValidation.Continuity, ["grade"] = EchoValidation.Grade, ["water"] = EchoValidation.WaterCheck,
                ["features"] = EchoValidation.Features, ["camera"] = EchoValidation.CameraPath,
            };
            foreach (var name in checks.Split(','))
            {
                var result = EchoValidation.WithRoom(def, room => map[name](room));
                sb.AppendLine($"{name}: {result.status} {result.detail}");
                if (result.failures == null) continue;
                foreach (var g in result.failures.GroupBy(f => (Mathf.Round(f.point.x), Mathf.Round(f.point.z), f.detail)).Take(40))
                    sb.AppendLine($"   x{g.Key.Item1} z{g.Key.Item2} y{F(g.First().point.y)} n{g.Count()} {g.Key.detail}");
            }
            return sb.ToString();
        }

        /// B5a seed evidence: the V9 floor audit over `seeds` seeds on two in-memory configs that are never saved:
        /// (a) a copy of Level01 with the grove appended to its stock pool, (b) a copy forcing the grove between the stock
        /// start/end rooms. Also counts grove placements per seed. Live configs are not touched.
        public static string SeedAudit(string version, int seeds, string outputDir)
        {
            if (EditorApplication.isPlaying) return "stop Play first";
            var def = Load<RoomDefinition>($"Assets/_Game/Rooms/StudioDrafts/ForgottenGrove/{version}/Definitions/Studio_Room_Def.asset");
            var level1 = Load<FloorConfig>("Assets/_Game/Levels/Level01_FloorConfig.asset");
            bool dirtyBefore = EditorUtility.IsDirty(level1);
            var mixed = UnityEngine.Object.Instantiate(level1);
            mixed.name = "B5a_Level01_plus_grove (memory only)";
            var so = new SerializedObject(mixed);
            var pool = so.FindProperty("roomPool");
            pool.arraySize++;
            pool.GetArrayElementAtIndex(pool.arraySize - 1).objectReferenceValue = def;
            so.ApplyModifiedPropertiesWithoutUndo();
            var forced = RoomStudioCapabilities.MakePool(def);
            forced.name = "B5a_forced_grove (memory only)";
            var sb = new StringBuilder();
            try
            {
                Directory.CreateDirectory(outputDir);
                sb.AppendLine("mixed: " + WorldGenAuditV9.RunConfigs(new[] { mixed }, "b5a_level01_plus_grove", seeds, outputDir));
                sb.AppendLine("forced: " + WorldGenAuditV9.RunConfigs(new[] { forced }, "b5a_forced_grove", seeds, outputDir));
                var rows = new StringBuilder("config,seed,rooms,grovePlacements\n");
                int withGrove = 0, forcedWithGrove = 0;
                bool log = Debug.unityLogger.logEnabled;
                try
                {
                    Debug.unityLogger.logEnabled = false;
                    for (int k = 0; k < seeds; k++)
                    {
                        int seed = 1000 + k * 104729; // same seeds as RunConfigs level index 0
                        foreach (var (tag, cfg) in new[] { ("mixed", mixed), ("forced", forced) })
                        {
                            var g = GraphGenerator.Generate(cfg, new Vector3(0, -5000, 0), Vector3.forward, null, seed);
                            int n = g.Nodes.Count(node => node.Room == def);
                            if (n > 0) { if (tag == "mixed") withGrove++; else forcedWithGrove++; }
                            rows.Append(tag).Append(',').Append(seed).Append(',').Append(g.Nodes.Count).Append(',').Append(n).Append('\n');
                        }
                    }
                }
                finally { Debug.unityLogger.logEnabled = log; }
                File.WriteAllText(Path.Combine(outputDir, "grove_placements.csv"), rows.ToString());
                sb.AppendLine($"grove placed: mixed {withGrove}/{seeds}, forced {forcedWithGrove}/{seeds}; Level01 dirty before {dirtyBefore} after {EditorUtility.IsDirty(level1)}");
            }
            finally { UnityEngine.Object.DestroyImmediate(mixed); UnityEngine.Object.DestroyImmediate(forced); }
            return sb.ToString();
        }

        /// B5a door + cost evidence. Generates real floors (memory-only configs as in SeedAudit) in a temporary additive
        /// scene, finds a placed grove with a connected and with a sealed socket, renders each doorway from 7 m inside at
        /// eye height, and records draw/SetPass/tris for the fixed SW entry view against a stock room view. Also counts
        /// the prefab's renderers, tris and colliders. Writes doors_and_cost.csv plus PNGs to outputDir.
        public static string DoorViewsAndCost(string version, string outputDir, string stockRoomName)
        {
            if (EditorApplication.isPlaying) return "stop Play first";
            Directory.CreateDirectory(outputDir);
            var def = Load<RoomDefinition>($"Assets/_Game/Rooms/StudioDrafts/ForgottenGrove/{version}/Definitions/Studio_Room_Def.asset");
            var sb = new StringBuilder();

            // Prefab counts.
            var prefabRoot = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(def.RoomPrefab));
            try
            {
                long tris = 0; int renderers = 0;
                foreach (var f in prefabRoot.GetComponentsInChildren<MeshFilter>(true))
                    if (f.sharedMesh && f.TryGetComponent<MeshRenderer>(out var mr) && mr.enabled) { renderers++; for (int sm = 0; sm < f.sharedMesh.subMeshCount; sm++) tris += (long)f.sharedMesh.GetIndexCount(sm) / 3; }
                int solid = 0, triggers = 0, meshColliders = 0, majorMesh = 0; long collisionTris = 0;
                foreach (var c in prefabRoot.GetComponentsInChildren<Collider>(true))
                {
                    if (!c.enabled) continue;
                    if (c.isTrigger) { triggers++; continue; }
                    solid++;
                    if (c is MeshCollider m && m.sharedMesh)
                    {
                        meshColliders++;
                        int t = 0; for (int sm = 0; sm < m.sharedMesh.subMeshCount; sm++) t += (int)m.sharedMesh.GetIndexCount(sm) / 3; collisionTris += t;
                        if (t >= 200) majorMesh++;
                    }
                    else collisionTris += 12;
                }
                sb.AppendLine($"prefab,renderers,{renderers},tris,{tris},solid_colliders,{solid},trigger_colliders,{triggers},mesh_colliders,{meshColliders},major_mesh_colliders(>=200 tris),{majorMesh},collision_tris(boxes as 12),{collisionTris}");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefabRoot); }

            var level1 = Load<FloorConfig>("Assets/_Game/Levels/Level01_FloorConfig.asset");
            var mixed = UnityEngine.Object.Instantiate(level1);
            var so = new SerializedObject(mixed);
            var pool = so.FindProperty("roomPool");
            pool.arraySize++;
            pool.GetArrayElementAtIndex(pool.arraySize - 1).objectReferenceValue = def;
            so.ApplyModifiedPropertiesWithoutUndo();
            var forced = RoomStudioCapabilities.MakePool(def);
            // Same, without a fixed end room: the grove itself ends the path, so its unused socket gets the generator seal.
            var deadEnd = RoomStudioCapabilities.MakePool(def);
            var dso = new SerializedObject(deadEnd);
            dso.FindProperty("endRoom").objectReferenceValue = null;
            dso.ApplyModifiedPropertiesWithoutUndo();

            var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var temp = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(temp);
            var root = new GameObject("_B5aDoorViews");
            var entrance = new GameObject("Entrance").AddComponent<ReliquaryEntrance>();
            entrance.transform.SetParent(root.transform, false);
            entrance.transform.position = new Vector3(0, -5000, 0);
            var fm = new GameObject("FloorManager").AddComponent<FloorManager>();
            fm.transform.SetParent(root.transform, false);
            var fso = new SerializedObject(fm);
            fso.FindProperty("entrance").objectReferenceValue = entrance;
            fso.ApplyModifiedPropertiesWithoutUndo();
            var camGo = new GameObject("B5a Door Camera");
            camGo.transform.SetParent(root.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 66; cam.nearClipPlane = .1f; cam.farClipPlane = 400;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = RoomStudioTools.RoomViewBackground;
            camGo.AddComponent<Shirel.EchoRealms.EchoCameraLook>();
            var sun = new GameObject("B5a Sun").AddComponent<Light>();
            sun.transform.SetParent(root.transform, false);
            sun.type = LightType.Directional; sun.intensity = 1.1f; sun.transform.rotation = Quaternion.Euler(45, -30, 0);
            var ambientMode = RenderSettings.ambientMode; var ambient = RenderSettings.ambientLight;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = RoomStudioTools.RoomViewAmbient;
            bool log = Debug.unityLogger.logEnabled;
            bool gotOpen = false, gotSealed = false, gotCost = false;
            try
            {
                Debug.unityLogger.logEnabled = false;
                foreach (var cfg in new[] { forced, deadEnd, mixed })
                for (int k = 0; k < 64 && !(gotOpen && gotSealed && gotCost); k++)
                {
                    int seed = 1000 + k * 104729;
                    fm.GenerateFloor(cfg, seed);
                    var groves = temp.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)) // RoomPlacer: Room_{id}_{RoomName}
                        .Where(e => e.name.StartsWith("Room_") && e.name.EndsWith("_" + def.RoomName)).ToList();
                    foreach (var grove in groves)
                    {
                        foreach (var socket in grove.GetComponentsInChildren<ConnectionSocket>(true))
                        {
                            Vector3 fwd = Vector3.ProjectOnPlane(socket.WorldDirection, Vector3.up).normalized;
                            Vector3 door = socket.WorldPosition;
                            // Sealed = a generator SealedDoor slab sits right behind this socket.
                            bool sealedHere = temp.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                                .Any(t => t.name.StartsWith("SealedDoor_") && Vector3.Distance(t.position, door + Vector3.up * 2f) < 1.2f);
                            if (sealedHere ? gotSealed : gotOpen) continue;
                            var eye = door - fwd * 7f + Vector3.up * 1.65f;
                            var ground = temp.GetPhysicsScene().Raycast(eye + Vector3.up * 5, Vector3.down, out var hit, 20) ? hit.point.y : eye.y - 1.65f;
                            eye.y = ground + 1.65f;
                            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(door + Vector3.up * 1.6f - eye));
                            string label = sealedHere ? "door_sealed" : "door_connected_closed";
                            string tag = $"{(cfg == forced ? "forced" : cfg == deadEnd ? "grove_as_end" : "level01mix")}_seed{seed}_{socket.Side}";
                            Render(cam, Path.Combine(outputDir, $"{label}_{tag}.png"));
                            if (!sealedHere)
                            {
                                var leaf = temp.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<GeneratedRoomDoor>(true))
                                    .OrderBy(d => Vector3.Distance(d.transform.position, door)).FirstOrDefault();
                                if (leaf && Vector3.Distance(leaf.transform.position, door) < 2f)
                                {
                                    leaf.SetAuditOpen();
                                    Render(cam, Path.Combine(outputDir, $"door_open_{tag}.png"));
                                    sb.AppendLine($"door_open,generated door {leaf.name} SetAuditOpen,isOpen,{leaf.IsOpen}");
                                }
                                else sb.AppendLine("door_open,no generated door leaf within 2 m");
                            }
                            sb.AppendLine($"{label},config,{(cfg == forced ? "forced" : cfg == deadEnd ? "grove as end (no fixed end room)" : "level01+grove")},seed,{seed},socket,{socket.name},side,{socket.Side},connected,{socket.IsConnected}");
                            if (sealedHere) gotSealed = true; else gotOpen = true;
                        }
                        if (!gotCost)
                        {
                            // Fixed SW entry camera, room-local (-1,1.65,-32) looking at the spillway (13,2,14).
                            var t = grove.transform;
                            cam.transform.SetPositionAndRotation(t.TransformPoint(new Vector3(-1, 1.65f, -32)),
                                Quaternion.LookRotation(t.TransformPoint(new Vector3(13, 2, 14)) - t.TransformPoint(new Vector3(-1, 1.65f, -32))));
                            var grovCost = Cost(cam, Path.Combine(outputDir, "cost_grove_entry_SW.png"));
                            sb.AppendLine($"cost,grove fixed SW entry view,seed,{seed},{grovCost}");
                            var stock = temp.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                                .FirstOrDefault(x => x.name.StartsWith(stockRoomName) && x.parent && !x.parent.name.StartsWith(stockRoomName));
                            if (stock)
                            {
                                var b = new Bounds(stock.position, Vector3.zero);
                                foreach (var r in stock.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                                var e2 = new Vector3(b.min.x + 1.5f, stock.position.y + 1.65f, b.min.z + 1.5f);
                                cam.transform.SetPositionAndRotation(e2, Quaternion.LookRotation(new Vector3(b.center.x, e2.y - .4f, b.center.z) - e2));
                                sb.AppendLine($"cost,stock room {stock.name} corner view,seed,{seed},{Cost(cam, Path.Combine(outputDir, "cost_stock_corner.png"))}");
                            }
                            else sb.AppendLine($"cost,stock room {stockRoomName} not found on seed {seed}");
                            gotCost = true;
                        }
                    }
                    fm.ClearFloor();
                }
                sb.AppendLine($"found open {gotOpen} sealed {gotSealed} cost {gotCost}");
            }
            finally
            {
                Debug.unityLogger.logEnabled = log;
                RenderSettings.ambientMode = ambientMode; RenderSettings.ambientLight = ambient;
                fm.ClearFloor();
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(temp, true);
                if (active.IsValid()) UnityEngine.SceneManagement.SceneManager.SetActiveScene(active);
                UnityEngine.Object.DestroyImmediate(mixed); UnityEngine.Object.DestroyImmediate(forced); UnityEngine.Object.DestroyImmediate(deadEnd);
            }
            File.WriteAllText(Path.Combine(outputDir, "doors_and_cost.csv"), sb.ToString());
            return sb.ToString();

            static void Render(Camera c, string path)
            {
                var rt = RenderTexture.GetTemporary(960, 540, 24);
                var img = new Texture2D(960, 540, TextureFormat.RGB24, false);
                var prev = RenderTexture.active;
                try
                {
                    c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
                    img.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); img.Apply();
                    File.WriteAllBytes(path, img.EncodeToPNG());
                }
                finally { c.targetTexture = null; RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); UnityEngine.Object.DestroyImmediate(img); }
            }

            static string Cost(Camera c, string path)
            {
                using var draws = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count");
                using var setPass = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls Count");
                using var verts = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Triangles Count");
                Render(c, path);
                // Visible-renderer triangle estimate from frustum culling (independent of profiler support in Edit mode).
                var planes = GeometryUtility.CalculateFrustumPlanes(c);
                long tris = 0; int visible = 0;
                foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
                {
                    if (!r.enabled || r.gameObject.scene != c.gameObject.scene || !GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                    if (Vector3.Distance(r.bounds.ClosestPoint(c.transform.position), c.transform.position) > c.farClipPlane) continue;
                    if (r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh)
                    {
                        // GetIndexCount works on non-readable meshes (.triangles logged an error per library tree/stone).
                        visible++; var m = mf.sharedMesh;
                        for (int sm = 0; sm < m.subMeshCount; sm++) tris += (long)m.GetIndexCount(sm) / 3;
                    }
                }
                long d0 = draws.CurrentValue, s0 = setPass.CurrentValue, tv0 = verts.CurrentValue; // before the timing renders
                // B5b-1c: CPU cost of rendering this view (median of 15 cam.Render() into a 1920x1080 RT after 3 warm-ups,
                // wall clock incl. the GPU submit; Edit mode, so it compares rooms rather than predicting Play ms).
                var rt1080 = RenderTexture.GetTemporary(1920, 1080, 24);
                var ms = new List<double>();
                try
                {
                    c.targetTexture = rt1080;
                    for (int i = 0; i < 18; i++)
                    {
                        double t0 = EditorApplication.timeSinceStartup;
                        c.Render(); GL.Flush();
                        if (i >= 3) ms.Add((EditorApplication.timeSinceStartup - t0) * 1000);
                    }
                }
                finally { c.targetTexture = null; RenderTexture.ReleaseTemporary(rt1080); }
                ms.Sort();
                string renderMs = ms[ms.Count / 2].ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                return $"profiler_draws,{d0},profiler_setpass,{s0},profiler_tris,{tv0},frustum_renderers,{visible},frustum_tris,{tris},render_ms_1080p_median,{renderMs}";
            }
        }

        const string Brief = "B5a Forgotten Grove greybox: an Outdoor illusion valley entered through turned south and north collars. " +
            "Main route crosses a ford and the Split Spillway span, an overlook gallery loop climbs the east cliff, a shrine track " +
            "runs west past an empty stone recess to a blind survey inlet. Greybox only: no creatures, statues or mechanisms.";

        // ---------------------------------------------------------------- sources
        static Texture2D HeightTexture(Vector2 elevation)
        {
            const int size = 161;
            var tex = new Texture2D(size, size, TextureFormat.RGBAFloat, false, true)
                { name = "GroveHeight", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color[size * size];
            for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
            {
                // GetPixelBilinear(u) samples pixel centres at (i + .5) / size: write the value of that exact spot.
                float gx = (x + .5f) / size * 80 - 40, gz = (z + .5f) / size * 80 - 40;
                float v = Mathf.InverseLerp(elevation.x, elevation.y, Source(gx, gz));
                pixels[z * size + x] = new Color(v, v, v, 1);
            }
            string path = Sources + "/GroveHeight.asset";
            var old = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (old && old.format == TextureFormat.RGBAFloat && old.width == size) { Object.DestroyImmediate(tex); tex = old; }
            else if (!old) AssetDatabase.CreateAsset(tex, path);
            else throw new InvalidOperationException("Delete the old " + path + " first (format changed).");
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

        static WaterSplineData StreamPrefab()
        {
            var root = new GameObject("Grove stream declaration");
            var spline = root.AddComponent<WaterSplineData>();
            foreach (var k in Stream)
            {
                var p = new Vector3(k.x, k.y, k.z) + Bake;
                spline.AddPoint(new WaterSplinePoint(p - Vector3.up * StreamDepth, Vector3.up, k.w, k.w, StreamDepth));
            }
            return SavePrefab(root, Sources + "/GroveStream.prefab").GetComponent<WaterSplineData>();
        }

        static float Height(EchoBakeField f, float gx, float gz)
        {
            float bx = Mathf.Clamp((gx + 40) / f.Step, 0, f.X - .001f), bz = Mathf.Clamp((gz + 40) / f.Step, 0, f.Z - .001f);
            int ix = (int)bx, iz = (int)bz;
            float tx = bx - ix, tz = bz - iz;
            float a = f.Vertex(ix, iz).y, b = f.Vertex(ix + 1, iz).y, c = f.Vertex(ix, iz + 1).y, d = f.Vertex(ix + 1, iz + 1).y;
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), tz);
        }

        // Ground under a yawed footprint: min and max over a 5x5 sample grid.
        static (float min, float max) Footprint(Func<float, float, float> H, Vector3 c, float yaw, float sx, float sz)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            var r = Quaternion.Euler(0, yaw, 0);
            for (int i = 0; i <= 4; i++)
            for (int j = 0; j <= 4; j++)
            {
                var p = c + r * new Vector3((i / 4f - .5f) * sx, 0, (j / 4f - .5f) * sz);
                float h = H(p.x, p.z);
                lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h);
            }
            return (lo, hi);
        }

        // ---------------------------------------------------------------- rock fins (one render mesh, one BoxCollider each)
        struct Fin { public string name; public float x, z, yaw, w, h, l; }

        static GameObject FinsPrefab(Func<float, float, float> H, List<string> grounding)
        {
            var fins = new List<Fin>();
            void Add(string group, params float[][] rows)
            {
                int i = 0;
                foreach (var r in rows) fins.Add(new Fin { name = $"{group} {++i:D2}", x = r[0], z = r[1], yaw = r[2], w = r[3], h = r[4], l = r[5] });
            }
            Add("East cliff fin", new[]{27f,-8,20,2.2f,7,7}, new[]{30f,-1,-10,2.6f,8,8}, new[]{33f,6,15,2.4f,9,7}, new[]{29f,12.5f,-25,2.2f,8,6},
                new[]{31f,20,10,2.8f,9,8}, new[]{35f,-14,5,2.5f,8,8}, new[]{36f,14,-5,2.2f,10,7}, new[]{29.5f,27.5f,30,2.4f,8,7});
            Add("West bluff fin", new[]{-34f,-22,10,2.4f,8,8}, new[]{-35f,-10,-8,2.6f,9,8}, new[]{-33f,-2,20,2.2f,8,7},
                new[]{-35f,24,-15,2.4f,9,8}, new[]{-33.5f,31,25,2.2f,8,7});
            Add("Inlet face fin", new[]{-29.5f,7.3f,80,1.8f,6,5}, new[]{-29.5f,14.7f,100,1.8f,6,5});
            Add("South ridge fin", new[]{-24f,-34,75,2.4f,7,8}, new[]{-14f,-35.5f,95,2.2f,7,7}, new[]{14f,-35,85,2.4f,7,7},
                new[]{24f,-34.5f,100,2.2f,8,8}, new[]{33f,-29,45,2.4f,8,7});
            Add("North ridge fin", new[]{-24f,34,80,2.4f,7,8}, new[]{-13f,35.5f,100,2.2f,7,7}, new[]{14f,35.5f,85,2.4f,7,7},
                new[]{25f,34,95,2.2f,8,8}, new[]{33f,30,40,2.4f,8,7});
            Add("Meadow outcrop", new[]{-18f,-6,-20,3,4.5f,6}, new[]{8f,-25,10,2.5f,3.5f,4}, new[]{-15f,-27,30,2.6f,4,5});

            var rng = new System.Random(1205);
            var vertices = new List<Vector3>();
            var tris = new List<int>();
            var root = new GameObject("Grove rock fins");
            foreach (var f in fins)
            {
                var centre = new Vector3(f.x, 0, f.z);
                var (lo, hi) = Footprint(H, centre, f.yaw, f.w, f.l);
                float baseY = lo - .45f, top = hi + f.h, height = top - baseY;
                grounding.Add(string.Join(",", f.name, F(baseY), F(lo), F(hi), F(top), F(lo - baseY)));
                var r = Quaternion.Euler(0, f.yaw, 0);
                var origin = centre + Bake + Vector3.up * baseY;
                // Eight corners; the top four lean inward and drop a little so the slab reads as split rock, never past the box.
                var c = new Vector3[8];
                for (int k = 0; k < 8; k++)
                {
                    float sx = (k & 1) == 0 ? -.5f : .5f, sz = (k & 2) == 0 ? -.5f : .5f;
                    bool topCorner = k >= 4;
                    float shrink = topCorner ? 1 - (float)rng.NextDouble() * .22f : 1;
                    float y = topCorner ? height * (1 - (float)rng.NextDouble() * .12f) : 0;
                    c[k] = origin + r * new Vector3(sx * f.w * shrink, y, sz * f.l * shrink);
                }
                int[][] faces = { new[]{0,1,3,2}, new[]{4,6,7,5}, new[]{0,4,5,1}, new[]{2,3,7,6}, new[]{0,2,6,4}, new[]{1,5,7,3} };
                var mid = origin + Vector3.up * height * .5f;
                foreach (var face in faces)
                {
                    void Tri(int a, int b, int d)
                    {
                        Vector3 pa = c[a], pb = c[b], pd = c[d];
                        if (Vector3.Dot(Vector3.Cross(pb - pa, pd - pa), (pa + pb + pd) / 3 - mid) < 0) (pb, pd) = (pd, pb);
                        tris.Add(vertices.Count); vertices.Add(pa);
                        tris.Add(vertices.Count); vertices.Add(pb);
                        tris.Add(vertices.Count); vertices.Add(pd);
                    }
                    Tri(face[0], face[1], face[2]);
                    Tri(face[0], face[2], face[3]);
                }
                var col = new GameObject(f.name);
                col.transform.SetParent(root.transform, false);
                col.transform.SetLocalPositionAndRotation(origin + Vector3.up * height * .5f, r);
                // The collider is trimmed to the leaning top so no invisible ledge rides above the rock.
                // Full box: the camera sphere-cast must stop before any visible rock (the leaning top is inside the box).
                col.AddComponent<BoxCollider>().size = new Vector3(f.w, height, f.l);
            }
            var mesh = new Mesh { name = "GroveRockFins", indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            string meshPath = Sources + "/GroveRockFins.asset";
            var oldMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (oldMesh) { oldMesh.Clear(); EditorUtility.CopySerialized(mesh, oldMesh); Object.DestroyImmediate(mesh); mesh = oldMesh; EditorUtility.SetDirty(mesh); }
            else AssetDatabase.CreateAsset(mesh, meshPath);
            var render = new GameObject("Rock fin surfaces");
            render.transform.SetParent(root.transform, false);
            render.AddComponent<MeshFilter>().sharedMesh = mesh;
            render.AddComponent<MeshRenderer>().sharedMaterial = Load<Material>(Fixture + "/Slate.mat");
            AssetDatabase.SaveAssets();
            return SavePrefab(root, Sources + "/GroveRockFins.prefab");
        }

        // ---------------------------------------------------------------- structures as Studio pieces
        static string Stone => Fixture + "/Sandstone.mat";
        static string Dark => Sources + "/CulvertDark.mat";

        static void Structures(List<RoomStudioTools.Piece> pieces, Func<float, float, float> H, List<string> grounding)
        {
            DarkMaterial();
            // A block whose top is fixed and whose base is sunk .35 m below the lowest ground under its footprint.
            void Grounded(string name, Vector3 c, float yaw, float sx, float sz, float top, string mat = null, float minBase = float.MaxValue)
            {
                var (lo, hi) = Footprint(H, c, yaw, sx, sz);
                float baseY = Mathf.Min(lo - .35f, minBase);
                grounding.Add(string.Join(",", name, F(baseY), F(lo), F(hi), F(top), F(lo - baseY)));
                pieces.Add(Block(name, new Vector3(c.x, (top + baseY) / 2, c.z), yaw, new Vector3(sx, top - baseY, sz), mat ?? Stone));
            }

            // Turned collars: dry stone cheeks and an outer bend block that closes the straight view from each socket.
            foreach (int side in new[] { -1, 1 })
            {
                string s = side < 0 ? "South" : "North";
                float zc = side * (39.47f + 35.2f) / 2;
                Grounded($"{s} collar drystone east", new Vector3(2.25f, 0, zc), 0, .7f, 4.27f, 3.6f);
                Grounded($"{s} collar drystone west", new Vector3(-2.25f, 0, zc), 0, .7f, 4.27f, 3.6f);
                Grounded($"{s} collar bend block", new Vector3(2.4f * -side, 0, side * 32.4f), side < 0 ? -28.3f : 151.7f, .9f, 4.4f, 3.4f);
                // Portal stones fill the gap between the sky curtains and the socket, leaving exactly the door opening.
                // Stones stand clear in front of the shell face (39.5), end under the sky curtain (11.8) and meet the reveal liners
                // at x 1.43 (a 7 cm slot there showed the shell door frame to the ID sweep).
                float pz = side * 39.35f;
                pieces.Add(Block($"{s} portal stones left", new Vector3(-5.215f, 5.65f, pz), 0, new Vector3(7.57f, 12.3f, .25f), Stone));
                pieces.Add(Block($"{s} portal stones right", new Vector3(5.215f, 5.65f, pz), 0, new Vector3(7.57f, 12.3f, .25f), Stone));
                pieces.Add(Block($"{s} portal stones head", new Vector3(0, 7.9f, pz), 0, new Vector3(2.86f, 7.8f, .25f), Stone));
                // Reveal liners cover the shell door frame and wall ends inside the opening (ID sweep saw them from the valley).
                // They touch the frame face (x 1.43) and stop at the socket plane (40), so the clear door is 2.83 x 3.92 m (the socket collar capsule needs 2.8).
                float rz = side * 39.625f;
                pieces.Add(Block($"{s} portal reveal left", new Vector3(-1.4225f, 1.96f, rz), 0, new Vector3(.015f, 3.92f, .75f), Stone));
                pieces.Add(Block($"{s} portal reveal right", new Vector3(1.4225f, 1.96f, rz), 0, new Vector3(.015f, 3.92f, .75f), Stone));
                pieces.Add(Block($"{s} portal reveal head", new Vector3(0, 3.96f, rz), 0, new Vector3(2.86f, .08f, .75f), Stone));
            }

            // Split Spillway: cross-span deck with curbs and two end piers, a weir sill and two split piers on the weir.
            const float yaw = -4.76f;
            var deck = new Vector3(12.9f, 0, 13.8f);
            var across = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            var along = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            pieces.Add(Block("Spillway span deck", deck + Vector3.up * 2.46f, yaw, new Vector3(3.4f, .4f, 10.6f), Stone));
            pieces.Add(Block("Spillway span curb east", deck + across * 1.55f + Vector3.up * 2.935f, yaw, new Vector3(.3f, .55f, 10.6f), Stone));
            pieces.Add(Block("Spillway span curb west", deck - across * 1.55f + Vector3.up * 2.935f, yaw, new Vector3(.3f, .55f, 10.6f), Stone));
            Grounded("Spillway span pier south", deck + along * -2.51f, yaw, 3.4f, .8f, 2.31f);
            Grounded("Spillway span pier north", deck + along * 2.81f, yaw, 3.4f, .8f, 2.31f);
            Grounded("Spillway sill", new Vector3(14.4f, 0, 14.4f), 150.3f, .6f, 3.6f, 1.88f);
            Grounded("Spillway split pier A", new Vector3(14.67f, 0, 13.92f), -116f, .4f, 1.4f, 2.31f);
            Grounded("Spillway split pier B", new Vector3(14.13f, 0, 14.88f), -116f, .4f, 1.4f, 2.31f);

            // Overlook gallery parapet on the west rim (top 1 m above the 5.5 m gallery floor).
            Grounded("Gallery parapet", new Vector3(19.55f, 0, 15.8f), 0, .5f, 5.6f, 6.5f);

            // Empty shrine stone recess at the end of the spur. No mechanism, nothing inside.
            Grounded("Recess floor slab", new Vector3(-24, 0, 15.3f), 0, 2.4f, 2.6f, 1.56f);
            Grounded("Recess back slab", new Vector3(-24, 0, 16.9f), 0, 3.6f, .6f, 6.5f);
            Grounded("Recess side slab west", new Vector3(-25.5f, 0, 15.3f), 0, .6f, 2.6f, 4.1f);
            Grounded("Recess side slab east", new Vector3(-22.5f, 0, 15.3f), 0, .6f, 2.6f, 4.1f);
            pieces.Add(Block("Recess capstone", new Vector3(-24, 5.3f, 15.3f), 0, new Vector3(3.6f, 2.4f, 2.6f), Stone));

            // Culvert headwall where the stream leaves the room, with a dark mouth and a grate of bars.
            const float cy = 122.7f;
            var dir = Quaternion.Euler(0, cy, 0) * Vector3.forward;
            var side2 = Quaternion.Euler(0, cy, 0) * Vector3.right;
            var head = new Vector3(23, 0, -28) + dir * .6f;
            Grounded("Culvert headwall", head, cy, 4.6f, .8f, 1.6f);
            // Cover stone over the channel behind the headwall, where the bed rises back to the meadow.
            Grounded("Culvert cover stone", head + dir * 1.5f, cy, 4.6f, 2.2f, 1.2f);
            var face = head - dir * .41f;
            pieces.Add(Block("Culvert mouth", new Vector3(face.x, -.55f, face.z), cy, new Vector3(2.0f, 1.1f, .03f), Dark));
            for (int i = 0; i < 5; i++)
            {
                var bar = face - dir * .06f + side2 * ((i - 2) * .38f);
                pieces.Add(new RoomStudioTools.Piece { kind = "cylinder", name = $"Culvert grate bar {i + 1}", material = Dark,
                    position = new Vector3(bar.x, -.55f, bar.z), rotation = Vector3.zero, size = new Vector3(.07f, .58f, .07f) });
            }
        }

        // ---------------------------------------------------------------- roof-cap sky projection
        static void SkyBox(List<RoomStudioTools.Piece> pieces)
        {
            const float inset = 39.4f, top = 25.8f, bottom = 2f, t = .1f, reach = 39.45f;
            float midY = (top + bottom) / 2, h = top - bottom;
            pieces.Add(Block("Sky projection cap", new Vector3(0, 25.75f, 0), 0, new Vector3(2 * reach, t, 2 * reach), Sky));
            pieces.Add(Block("Sky projection east", new Vector3(inset, midY, 0), 0, new Vector3(t, h, 2 * reach), Sky));
            pieces.Add(Block("Sky projection west", new Vector3(-inset, midY, 0), 0, new Vector3(t, h, 2 * reach), Sky));
            foreach (int side in new[] { -1, 1 })
            {
                string s = side < 0 ? "south" : "north";
                float z = side * inset;
                float wide = reach - 9;
                pieces.Add(Block($"Sky projection {s} A", new Vector3(-(9 + wide / 2), midY, z), 0, new Vector3(wide, h, t), Sky));
                pieces.Add(Block($"Sky projection {s} B", new Vector3(9 + wide / 2, midY, z), 0, new Vector3(wide, h, t), Sky));
                pieces.Add(Block($"Sky projection {s} C", new Vector3(0, (top + 11.8f) / 2, z), 0, new Vector3(18.2f, top - 11.8f, t), Sky));
            }
        }

        static RoomStudioTools.Piece Block(string name, Vector3 position, float yaw, Vector3 size, string material) => new()
            { kind = "block", name = name, position = position, rotation = new Vector3(0, yaw, 0), size = size, material = material, collision = true };

        // ---------------------------------------------------------------- Studio plan
        static RoomStudioTools.Plan StudioPlan(string bakePlan, List<RoomStudioTools.Piece> pieces, Func<float, float, float> H)
        {
            Vector3 At(float x, float z) => new(x, H(x, z), z);
            // Bands follow the baked surface every <= 1 m: knot y is only the path target, the baked profile blends between paths.
            Vector3[] Dense(Vector3[] pts)
            {
                var list = new List<Vector3> { pts[0] };
                for (int i = 1; i < pts.Length; i++)
                {
                    var a = pts[i - 1]; var b = pts[i];
                    int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z))));
                    for (int k = 1; k < n; k++) { var q = Vector3.Lerp(a, b, k / (float)n); list.Add(At(q.x, q.z)); }
                    list.Add(b);
                }
                return list.ToArray();
            }
            var deckN = new Vector3(12.5f, 2.66f, 18.6f); var deckS = new Vector3(13.3f, 2.66f, 9.0f);
            var south = MainSouth.Skip(1).Select(p => At(p.x, p.z)).Prepend(new Vector3(0, 0, -37.5f)).ToArray();
            south[^1] = At(13.25f, 8.05f); // stop short of the span deck: its slab edge is a feature, not route ground
            var north = MainNorth.Take(MainNorth.Length - 1).Select(p => At(p.x, p.z)).Append(new Vector3(0, 0, 37.5f)).ToArray();
            // Every route knot is an explicit sweep foot (collar turns, ford banks, meadow fork, loop, gallery, inlet), plus the deck.
            var eyes = MainSouth.Skip(1).Take(MainSouth.Length - 2).Concat(MainNorth.Skip(1).Take(MainNorth.Length - 2)).Concat(OverlookLoop).Concat(Gallery)
                .Concat(ShrineTrack).Concat(RecessSpur.Take(1)).Select(p => At(p.x, p.z))
                .Concat(new[] { new Vector3(13.05f, 2.66f, 11.5f), new Vector3(12.9f, 2.66f, 13.8f), new Vector3(12.75f, 2.66f, 16.1f) }).ToList();
            var checks = new EchoValidationPlan
            {
                hiddenSurfaces = new[] { "Ceiling", "Walls" },
                routes = new[]
                {
                    Band("Main south: collar, meadow fork, ford, spillway approach", 2.0f, Dense(south)),
                    Band("Main north: span landing to north collar", 2.0f, Dense(north)),
                    Band("Overlook loop", 1.5f, Dense(OverlookLoop.Select(p => At(p.x, p.z)).ToArray())),
                    Band("Overlook gallery", 1.6f, Dense(Gallery.Select(p => At(p.x, p.z)).ToArray())),
                    Band("Shrine track to west survey inlet", 1.6f, Dense(ShrineTrack.Take(ShrineTrack.Length - 1).Select(p => At(p.x, p.z)).Append(At(-30.8f, 11)).ToArray())),
                    Band("Recess spur", 1.6f, Dense(new[] { At(-24, 11.6f), At(-24, 13.5f) })),
                },
                features = new[] { Band("Spillway span deck", 2.0f, new[] { deckS, deckN }) },
                waters = new[]
                {
                    new EchoValidationPlan.Water
                    {
                        surface = "BakedTerrain/Fitted water/Water_00 crossing", level = -.42f, maxDepth = .34f, followSurface = true,
                        exits = new[] { At(-2.77f, -8.9f), At(.77f, -5.1f) }
                    }
                },
                elevatedEyes = eyes.ToArray(),
            };
            return new RoomStudioTools.Plan
            {
                title = "Forgotten Grove",
                concept = "A sheltered valley seen as open sky: turned collars hide both sockets, layered ridges and cliff fins hide the shell, a roof-cap sky projection closes it.",
                focalFeature = "The Split Spillway: a stepped stream drops over a weir beside a stone cross-span.",
                gameplay = "Walk S to N across the ford and the span; detour up the east cliff to the overlook gallery; follow the shrine track west to an empty recess and a blind survey inlet.",
                routes = new[] { "main S-N via ford and span", "overlook loop and gallery (+5.5 m)", "shrine track, recess spur, west inlet" },
                elevations = new[] { -.7f, 0, 1.5f, 2.66f, 5.5f },
                width = 80, depth = 80, height = 26,
                doors = new[] { "south", "north" },
                hideShell = new[] { "Floor" },
                pieces = pieces.ToArray(),
                views = new[]
                {
                    View("entry SW fixed", new(-1, 1.65f, -32), new(13, 2, 14), 60),
                    View("south collar first view", new(0, 1.65f, -38), new(-3, 1.4f, -30), 66),
                    View("north collar first view", new(0, 1.65f, 38), new(3, 1.4f, 30), 66),
                    View("meadow fork", new(-8, 2.1f, -19), new(2, 1.2f, -4), 66),
                    View("spillway base", new(7, 1.4f, 9.5f), new(14, 2.2f, 14.5f), 66),
                    View("overlook A", new(21, 7.2f, 15.6f), new(0, 0, -10), 66),
                    View("overlook B", new(22.5f, 7.2f, 17), new(5, 1, 28), 66),
                    View("west inlet", new(-22, 3.2f, 11.2f), new(-31.5f, 2.2f, 11), 66),
                },
                roomKind = RoomStudioKind.OutdoorIllusion,
                validationMode = RoomStudioCapabilities.ValidationMode.Echo,
                echoProfile = Profile,
                bakePlan = bakePlan,
                bakeOffset = new Vector3(-40, 0, -40),
                waterOrigins = new[] { new RoomStudioTools.WaterOrigin { mesh = "Water_00", point = new Vector3(-1, -.42f, -7) } },
                placement = new RoomStudioTools.Envelope { min = new Vector3(-40, -3, -40), max = new Vector3(40, 26.3f, 40) },
                echoChecks = checks,
            };
        }

        static EchoValidationPlan.Band Band(string name, float width, Vector3[] pts) => new() { name = name, width = width, maxGrade = 25, points = pts };
        static RoomStudioTools.View View(string name, Vector3 eye, Vector3 target, float fov) => new() { name = name, eye = eye, target = target, fov = fov };

        // ---------------------------------------------------------------- helpers
        static void DarkMaterial()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(Dark)) return;
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "CulvertDark", enableInstancing = true };
            m.SetColor("_BaseColor", new Color(.06f, .06f, .055f));
            m.SetFloat("_Smoothness", .1f);
            AssetDatabase.CreateAsset(m, Dark);
        }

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

        static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException(path);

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
    }
}
