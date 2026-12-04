using System;
using System.Collections.Generic;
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
    /// B5b-1 Forgotten Grove look pass (v02). Same layout and routes as the B5a greybox (v01 stays as the before version),
    /// with: Grove Sky + baked-proxy Grove Lit surfaces, strata rock masses in place of the fins, two wooded ridge layers,
    /// Fantasy-landscape trees and B2 scatter clumps, a fitted Split Spillway with a falling water face, eased MainNorth
    /// grade and ramped span-deck lips. Bake sources live in LookSources so the B5a sources stay reproducible.
    public static partial class ForgottenGroveGreybox
    {
        public const string LookSources = "Assets/_Game/Rooms/StudioDrafts/ForgottenGrove/LookSources";
        public const string Art = "Assets/_Game/Art/Environment/EchoRealms/ForgottenGrove";
        const string FL = Art + "/FantasyLandscape";
        const string Mats = Art + "/Materials";
        const string Meshes = Art + "/Meshes";
        const string Prefabs = Art + "/Prefabs";
        public const string LookEvidence = "Docs/Hub/EchoRealms/evidence/B5b1";
        public const string GroveProfile = Art + "/GroveLook.asset";
        const string GroveSkyMat = Mats + "/GroveProjection.mat";
        const string GroveCameraSkyMat = Mats + "/GroveCameraSky.mat";

        // One light/haze set shared by sky, surfaces and water (world space; the sun sits high in the WSW at yaw 0).
        static readonly Vector3 SunDir = new Vector3(-.55f, .80f, -.23f).normalized;
        static readonly Color SunColor = new(1.08f, .98f, .84f);
        static readonly Color SkyAmbient = new(.54f, .62f, .70f);
        static readonly Color GroundAmbient = new(.33f, .31f, .25f);
        static readonly Color HazeColor = new(.74f, .82f, .87f);

        // ---------------------------------------------------------------- v02 routes (grove coords)
        // Span deck top is 2.66 from z 8.52 (south end) to 19.08 (north end). Knots just outside each end reach 2.65 so the
        // ground meets the deck with a ~1 cm lip (B5a: 0.14-0.2 m); under-deck knots drop out of sight.
        static readonly Vector3[] MainSouth2 =
        {
            new(0,0,-40), new(0,0,-35.5f), new(-2.6f,.12f,-31.5f), new(-6,.3f,-26), new(-8,.4f,-19), new(-6.5f,.25f,-13.5f),
            new(-2.77f,-.30f,-8.9f), new(-1,-.62f,-7), new(.77f,-.30f,-5.1f), new(6,.5f,-1.5f), new(12.6f,1.75f,3.6f), new(13.36f,2.65f,8.05f), new(13.3f,2.5f,9.2f)
        };
        // MainNorth: B5a ran 24.999 deg where the span landing met the hill flank. The first leg is lengthened and the
        // hill shoulder crossed further west so the drop is spread over more distance.
        static readonly Vector3[] MainNorth2 =
        {
            new(12.5f,2.5f,18.4f), new(12.42f,2.65f,19.55f), new(11.9f,2.45f,21.6f), new(10.4f,1.95f,24.2f), new(8.6f,1.45f,26.4f),
            new(5.5f,.8f,30.5f), new(1.6f,.2f,33.2f), new(0,0,35.5f), new(0,0,40)
        };
        // B5b-1: the greybox shrine track with its start raised from 2.15 to 2.35 m so it meets the raised north path without a
        // cross-slope step (v01 keeps its own copy for its bake hash).
        static readonly Vector3[] ShrineTrack2 =
        {
            new(11.4f,2.35f,22.4f), new(8,1.85f,20.2f), new(3,1.3f,18.2f), new(-3,1.0f,16.6f), new(-10,1.0f,14.2f),
            new(-17,1.3f,12.4f), new(-23,1.5f,11.4f), new(-28,1.5f,11), new(-31.5f,1.5f,11)
        };
        // Stream: the drop over the spillway sill spans the 2.4 m to the pool (a walkable 34 deg bed; the foam cylinder sells the fall).
        static readonly Vector4[] Stream2 =
        {
            new(18.4f,2.55f,22.5f,.9f), new(17.3f,2.3f,19,.9f), new(16.2f,2.05f,15.6f,1.05f), new(14.4f,1.95f,14.4f,1.3f),
            new(12.2f,.35f,13.5f,1.4f), new(8.5f,.2f,12.4f,1.4f), new(3.5f,.05f,10,1.4f), new(-1.5f,-.1f,6.5f,1.5f),
            // B5b-1: the steep 13.55 knot made the bed under the fall unwalkable (B3 water check). B5b-1d: that comment used to sit
            // mid-line and swallowed the three knots after it (the stream ran a straight chord from the pool to x -4.8).
            new(-4.8f,-.2f,2,1.7f), new(-5,-.3f,-2.5f,2.0f), new(-1,-.42f,-7,2.2f), new(3,-.55f,-12,1.8f),
            new(9,-.68f,-18,1.6f), new(16,-.8f,-23.5f,1.6f), new(23,-.9f,-28,1.6f), new(24.6f,-.92f,-29.0f,1.5f)
        };

        // Spots B5b-2 needs clear (survey stone at the west inlet end, shrine mechanism in the recess).
        static readonly Rect[] B5b2Spots = { new(-33.5f, 8.5f, 5, 5), new(-26.5f, 13.5f, 5, 4.5f) };

        [MenuItem("Tools/Reliquary/Echo B5b/Write Grove look sources and v02 request")]
        static void LookMenu() => Debug.Log(PrepareLook("v02"));

        public static string PrepareLook(string version)
        {
            Folders(LookSources); Folders(Mats); Folders(Meshes); Folders(Prefabs);
            // A Studio build leaves the library meshes marked non-readable in memory (CPU reads then fail even in Edit mode);
            // reimporting the source models and the derived meshes restores them, so PrepareLook works right after a build.
            AssetDatabase.ImportAsset(FL, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(Meshes, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            Directory.CreateDirectory(LookEvidence);
            var log = new StringBuilder();
            log.Append(PrepareBlenderMeshes());
            var mats = LookMaterials();
            var plan = ScriptableObject.CreateInstance<EchoBakePlan>();
            plan.name = "GrovePlan";
            plan.seed = 1205;
            plan.size = new Vector2(80, 80);
            plan.sampleSpacing = .5f;
            plan.quadsPerTile = 80;
            plan.elevation = new Vector2(-3, 15);
            plan.heightSource = HeightTextureAt(LookSources + "/GroveHeight.asset", plan.elevation);
            plan.groundMaterial = mats["GroundGrass"];
            // B5b-1e cost pass: GroundPath/GroundBank were property-identical copies of GroundGrass (the splat map does the
            // blending), but as separate materials they cost 8 SetPass on the SW entry view (106 -> 98, measured in Play).
            plan.pathMaterial = mats["GroundGrass"];
            plan.bankMaterial = mats["GroundGrass"];
            plan.paths = new[]
            {
                PathOf(MainSouth2, 1.4f, 2f, new EchoSocketCollar { floor = Bake + new Vector3(0,0,-40), yaw = 0, halfSize = new Vector2(2.6f,5.5f), blend = 2 }),
                PathOf(OverlookLoop, 1.3f, 3.5f),
                PathOf(ShrineTrack2, 1.6f, 4f), // B5b-1: matches the 1.6 m validation band; start raised to the north path grade
                PathOf(MainNorth2, 1.4f, 2.4f, new EchoSocketCollar { floor = Bake + new Vector3(0,0,40), yaw = 180, halfSize = new Vector2(2.6f,5.5f), blend = 2 }),
                PathOf(RecessSpur, 1.25f, 1.6f),
                PathOf(Gallery, 1.1f, .9f),
            };
            plan.waters = new[] { new EchoWater { spline = StreamPrefabAt(LookSources + "/GroveStream.prefab", Stream2), material = mats["Stream"],
                depth = StreamDepth, bankBlend = 1.5f, endBlend = 2, noScatterMargin = .6f } };
            plan.scatter = Array.Empty<EchoScatterRule>();
            plan.fitted = Array.Empty<EchoFittedPiece>();
            plan.keepOuts = B5b2Spots.Select(r => new Rect(r.x + 40, r.y + 40, r.width, r.height))
                .Append(new Rect(14.4f + 40 - 3, 14.4f + 40 - 6, 6, 12)) // spillway sill, piers and span foundations
                .Append(new Rect(23 + 40 - 3.5f, -28 + 40 - 3, 7, 6))     // culvert head
                .ToArray();

            var field = new EchoBakeField(plan);
            float H(float x, float z) => Height(field, x, z);
            var splat = SplatMask(field, plan);
            foreach (var n in new[] { "GroundGrass", "GroundPath", "GroundBank" }) { mats[n].SetTexture("_SplatMap", splat); EditorUtility.SetDirty(mats[n]); }

            var grounding = new List<string> { "name,base_y,min_ground,max_ground,top_y,sunk_m" };
            var masses = new List<(Vector3 c, float yaw, float w, float l)>();
            var horizon = HorizonPrefab(H, grounding, mats, masses);
            plan.fitted = new[] { new EchoFittedPiece { prefab = horizon, position = Vector3.zero, euler = Vector3.zero } };
            plan.scatterMask = ScatterMask(H);
            plan.scatter = ScatterRules(mats);
            string planPath = LookSources + "/GrovePlan.asset";
            var existing = AssetDatabase.LoadAssetAtPath<EchoBakePlan>(planPath);
            if (existing) { EditorUtility.CopySerialized(plan, existing); EditorUtility.SetDirty(existing); Object.DestroyImmediate(plan); plan = existing; }
            else AssetDatabase.CreateAsset(plan, planPath);
            AssetDatabase.SaveAssets();

            var pieces = new List<RoomStudioTools.Piece>();
            StructuresLook(pieces, H, grounding, mats);
            var trees = TreePieces(pieces, H, field, masses, log);
            SkyBoxLook(pieces);
            GroundAO(H, trees, masses, mats);

            var studio = StudioPlanLook(planPath, pieces, H);
            string jobDir = Path.Combine("Library/RoomStudio", Job);
            Directory.CreateDirectory(jobDir);
            var jobPath = Path.Combine(jobDir, "job.json");
            var job = File.Exists(jobPath) ? JsonUtility.FromJson<RoomStudioWindow.Job>(File.ReadAllText(jobPath)) : new RoomStudioWindow.Job();
            job.brief = LookBrief;
            job.roomKind = RoomStudioKind.OutdoorIllusion;
            job.echoProfile = GroveProfile;
            job.themeLevel = 1;
            job.stage = version + " requested";
            job.revisionBudget = 2;
            job.lastVersion = Mathf.Max(job.lastVersion, int.Parse(version.Substring(1)));
            File.WriteAllText(jobPath, JsonUtility.ToJson(job, true));
            File.WriteAllText(Path.Combine(jobDir, version + "-plan.json"), JsonUtility.ToJson(studio, true));
            File.WriteAllLines(LookEvidence + "/grounding.csv", grounding);
            File.WriteAllText(LookEvidence + "/grove_plan_v02.json", JsonUtility.ToJson(studio, true));
            var studioRequest = new RoomStudioTools.Request { op = "build", version = version, brief = LookBrief, themeLevel = 1, plan = studio, name = "ForgottenGrove" };
            File.WriteAllText(Path.Combine(jobDir, version + "-build.request.json"), JsonUtility.ToJson(studioRequest, true));
            log.AppendLine($"Wrote {planPath}, horizon prefab, {pieces.Count} Studio pieces ({trees.Count} trees), job + {version} build request.");
            return log.ToString();
        }

        const string LookBrief = "B5b-1 Forgotten Grove look pass: the B5a valley dressed as a warm spring grove under open sky. " +
            "Strata cliffs and two wooded ridge layers hide the shell, trees frame the Split Spillway, ferns, grass and flowers via B2 " +
            "scatter, a falling water face at the sill. No creatures, statues, mechanisms or audio (B5b-2).";

        // ---------------------------------------------------------------- materials, sky and profile
        static Dictionary<string, Material> LookMaterials()
        {
            var lit = Shader.Find("Shirel/Echo/Grove Lit") ?? throw new InvalidOperationException("Grove Lit shader missing");
            var water = Shader.Find("Shirel/Echo/Grove Water") ?? throw new InvalidOperationException("Grove Water shader missing");
            var sky = Shader.Find("Shirel/Echo/Grove Sky") ?? throw new InvalidOperationException("Grove Sky shader missing");
            var d = new Dictionary<string, Material>();
            Texture2D T(string n) => Load<Texture2D>(FL + "/Textures/" + n);
            Material Make(string name, Shader shader, Action<Material> set)
            {
                string path = Mats + "/" + name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m) { m = new Material(shader) { name = name }; AssetDatabase.CreateAsset(m, path); }
                m.shader = shader;
                m.enableInstancing = true;
                if (shader != sky)
                {
                    m.SetVector("_SunDir", SunDir); m.SetColor("_SunColor", SunColor); m.SetColor("_HazeColor", HazeColor);
                    m.SetFloat("_HazeStart", 22); m.SetFloat("_HazeRange", 80); m.SetFloat("_HazeMax", .30f);
                }
                if (shader == lit) { m.SetColor("_SkyAmbient", SkyAmbient); m.SetColor("_GroundAmbient", GroundAmbient); }
                set(m);
                EditorUtility.SetDirty(m);
                d[name] = m;
                return m;
            }
            void Surface(Material m, Texture2D tex, float brightness, Color tint, float macro)
            {
                m.SetTexture("_BaseMap", tex); m.SetFloat("_Brightness", brightness); m.SetColor("_BaseColor", tint); m.SetFloat("_MacroVar", macro);
            }
            // The baker splits ground into grass/path/bank submeshes on its 0.5 m grid; all three use the same splat-blended look
            // (GroveSplat mask, written in PrepareLook) so edges are smooth and steep banks turn to rock.
            void Ground(Material m)
            {
                Surface(m, T("ground_grass.png"), 1.0f, new Color(.93f, .97f, .80f), .26f); m.SetFloat("_UV0Scale", 22); m.SetFloat("_GroundAOStrength", .85f);
                m.SetFloat("_Splat", 1); m.SetTexture("_PathMap", T("ground_road.png")); m.SetTexture("_BankMap", T("ground_soil.png"));
                m.SetTexture("_SteepMap", T("ground_rock.png")); m.SetVector("_SplatScales", new Vector4(30, 34, 4.5f, 1.45f));
            }
            Make("GroundGrass", lit, Ground);
            Make("GroundPath", lit, Ground);
            Make("GroundBank", lit, Ground);
            Make("RockStrata", lit, m => { Surface(m, T("ground_rock.png"), 1.45f, new Color(1f, .90f, .76f), .12f); m.SetFloat("_Triplanar", 1); m.SetFloat("_TriScale", 3.2f); m.SetFloat("_VertexColor", 1); });
            Make("Masonry", lit, m => { Surface(m, T("ground_stones.png"), 1.25f, new Color(.98f, .93f, .84f), .12f); m.SetFloat("_Triplanar", 1); m.SetFloat("_TriScale", 2.4f); });
            Make("DryStone", lit, m => { Surface(m, T("ground_rock.png"), 1.85f, new Color(1f, .92f, .80f), .15f); m.SetFloat("_Triplanar", 1); m.SetFloat("_TriScale", 1.6f); });
            Make("CulvertDarkLook", lit, m => { Surface(m, Texture2D.whiteTexture, .25f, new Color(.16f, .16f, .15f), 0); m.SetColor("_SunColor", new Color(.2f, .2f, .2f)); });
            Make("IronBars", lit, m => { Surface(m, Texture2D.whiteTexture, 1, new Color(.20f, .19f, .18f), 0); });
            Make("RidgeFar", lit, m => { Surface(m, Texture2D.whiteTexture, 1, Color.white, .38f); m.SetFloat("_VertexColor", 1); m.SetFloat("_Haze", .02f); m.SetFloat("_Cull", 0); });
            Make("RidgeNear", lit, m => { Surface(m, Texture2D.whiteTexture, 1, Color.white, .42f); m.SetFloat("_VertexColor", 1); m.SetFloat("_Haze", 0f); m.SetFloat("_Cull", 0); });
            Make("StoneProp", lit, m => { Surface(m, T("Stone.png"), 1.35f, Color.white, .1f); });
            Make("Plants", lit, m => { Surface(m, T("Plant.tga"), 1.15f, Color.white, .15f); m.SetFloat("_Cutoff", .42f); m.SetFloat("_Cull", 0); m.SetFloat("_Translucency", .45f); m.SetFloat("_VertexColor", .35f); });
            Make("PlantsGlow", lit, m => { Surface(m, T("Plant.tga"), 2.3f, new Color(1f, .80f, .48f), .02f); m.SetFloat("_Cutoff", .42f); m.SetFloat("_Cull", 0); m.SetFloat("_Translucency", .95f); m.SetFloat("_VertexColor", .1f); });
            foreach (var (name, leaves, bark, tint) in TreeLooks())
            {
                Make("Leaves_" + name, lit, m => { Surface(m, T(leaves), 1.2f, tint, .22f); m.SetFloat("_Cutoff", .45f); m.SetFloat("_Cull", 0); m.SetFloat("_Translucency", .5f); m.SetFloat("_VertexColor", .55f); });
                Make("Bark_" + name, lit, m => { Surface(m, T(bark), 1.1f, Color.white, .08f); m.SetFloat("_VertexColor", .5f); });
            }
            // B5b-2: tree atlases (leaves 3x2, bark 3x2, tints baked in) and their two materials, copied from the look materials.
            EnsureTreeAtlas(d);
            Make("Stream", water, m => { m.SetFloat("_Fall", 0); m.SetFloat("_Flow", .32f); m.SetFloat("_Streak", .07f); m.SetFloat("_FoamAmount", .55f); });
            Make("FallFoam", water, m => { m.SetFloat("_Fall", 1); m.SetFloat("_Flow", .45f); m.SetFloat("_Streak", .06f); m.SetFloat("_FoamAmount", .5f); });
            void Sky(Material m, bool camera)
            {
                m.SetVector("_SunDir", SunDir);
                m.SetColor("_Zenith", new Color(.27f, .47f, .78f)); m.SetColor("_Mid", new Color(.52f, .70f, .88f));
                m.SetColor("_Horizon", HazeColor);
                m.SetColor("_HillNear", new Color(.14f, .23f, .20f)); m.SetColor("_HillFar", new Color(.36f, .46f, .52f));
                m.SetVector("_HillHeight", new Vector4(.10f, .10f, .14f, .12f));
                m.SetFloat("_Skybox", camera ? 1 : 0); m.SetFloat("_WriteDepth", camera ? 0 : 1); m.SetFloat("_Cull", camera ? 0 : 2);
            }
            Make("GroveProjection", sky, m => Sky(m, false));
            Make("GroveCameraSky", sky, m => Sky(m, true));
            var profile = AssetDatabase.LoadAssetAtPath<EchoRealmProfile>(GroveProfile);
            if (!profile) { profile = ScriptableObject.CreateInstance<EchoRealmProfile>(); AssetDatabase.CreateAsset(profile, GroveProfile); }
            var so = new SerializedObject(profile);
            so.FindProperty("cameraSky").objectReferenceValue = d["GroveCameraSky"];
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return d;
        }

        static (string name, string leaves, string bark, Color tint)[] TreeLooks() => new[]
        {
            ("Deciduous", "Tree_leaves1.tga", "Tree_bark1.png", new Color(.95f, 1f, .86f)),
            ("Deciduous2", "Tree_leaves2.tga", "Tree_bark2.png", new Color(.92f, 1f, .84f)),
            ("Oak", "oak_leaves.tga", "Oak_bark.png", new Color(.95f, 1f, .85f)),
            ("Willow", "Willow_leaves.tga", "Willow_bark.png", new Color(.78f, 1f, .74f)),
            ("Birch", "Birch_leaves.tga", "Birch_bark.png", new Color(.98f, 1f, .86f)),
        };

        // ---------------------------------------------------------------- imported meshes (Fantasy landscape, Pxltiger)
        /// Copies a model's raw mesh (its FBX node carries a 270 deg X turn; the raw mesh itself is Y-up) into a project
        /// mesh with the pivot at the trunk/stem base. Returns the saved mesh and its height.
        static Mesh BakeModel(string fbx, string meshName, out float height, out int leafSubmesh)
        {
            var go = Load<GameObject>(fbx);
            var filter = go.GetComponentsInChildren<MeshFilter>(true).OrderBy(f => f.name.Contains("_LOD") && !f.name.EndsWith("LOD0")).First();
            var src = filter.sharedMesh;
            var v = src.vertices;
            var b = src.bounds;
            leafSubmesh = -1;
            Vector3 pivot = new(b.center.x, b.min.y, b.center.z);
            if (src.subMeshCount > 1)
            {
                // Leaves are the submesh with the higher mean height; the trunk base is the mean of bark vertices near the bottom.
                float best = float.MinValue;
                for (int s = 0; s < src.subMeshCount; s++)
                {
                    var idx = src.GetIndices(s);
                    float mean = idx.Average(i => v[i].y);
                    if (mean > best) { best = mean; leafSubmesh = s; }
                }
                var bark = src.GetIndices(leafSubmesh == 0 ? 1 : 0).Distinct().Select(i => v[i]).Where(p => p.y < b.min.y + .4f).ToList();
                if (bark.Count > 0) pivot = new Vector3(bark.Average(p => p.x), b.min.y, bark.Average(p => p.z));
            }
            var mesh = Object.Instantiate(src);
            mesh.name = meshName;
            mesh.vertices = v.Select(p => p - pivot).ToArray();
            mesh.RecalculateBounds();
            height = mesh.bounds.max.y;
            return SaveMesh(mesh, Meshes + "/" + meshName + ".asset");
        }

        static Mesh SaveMesh(Mesh mesh, string path)
        {
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old)
            {
                // B5b-1c: copy through the Mesh API. CopySerialized updated the CPU data but kept the old GPU buffers, so a
                // regenerated mesh with more vertices rendered as holes/garbage until the editor restarted.
                old.Clear();
                old.indexFormat = mesh.indexFormat;
                old.SetVertices(mesh.vertices);
                if (mesh.normals.Length > 0) old.SetNormals(mesh.normals);
                if (mesh.tangents.Length > 0) old.SetTangents(mesh.tangents);
                if (mesh.HasVertexAttribute(VertexAttribute.Color)) { if (mesh.GetVertexAttributeFormat(VertexAttribute.Color) == VertexAttributeFormat.UNorm8) old.SetColors(mesh.colors32); else old.SetColors(mesh.colors); }
                for (int ch = 0; ch < 4; ch++)
                {
                    // Keep each UV channel's dimension (a Vector4 copy widened 2D UVs to 4D on every library mesh).
                    var attr = VertexAttribute.TexCoord0 + ch;
                    if (!mesh.HasVertexAttribute(attr)) continue;
                    int dim = mesh.GetVertexAttributeDimension(attr);
                    if (dim == 2) { var uv = new List<Vector2>(); mesh.GetUVs(ch, uv); old.SetUVs(ch, uv); }
                    else if (dim == 3) { var uv = new List<Vector3>(); mesh.GetUVs(ch, uv); old.SetUVs(ch, uv); }
                    else { var uv = new List<Vector4>(); mesh.GetUVs(ch, uv); old.SetUVs(ch, uv); }
                }
                old.subMeshCount = mesh.subMeshCount;
                for (int sm = 0; sm < mesh.subMeshCount; sm++) old.SetTriangles(mesh.GetTriangles(sm), sm, false);
                old.RecalculateBounds();
                Object.DestroyImmediate(mesh); EditorUtility.SetDirty(old); return old;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        internal sealed class TreeKind { public string name; public GameObject prefab; public float height, crownBottom, crownRadius; }

        static TreeKind[] TreeKinds()
        {
            var kinds = new List<TreeKind>();
            var map = new (string file, string look)[]
            {
                ("Deciduous_tree1", "Deciduous"), ("Deciduous_tree3", "Deciduous2"), ("Deciduous_tree4", "Deciduous2"),
                ("Oak_tree2", "Oak"), ("Oak_tree3", "Oak"), ("Willow_tree2", "Willow"), ("Birch_tree2", "Birch"), ("Birch_tree3", "Birch"),
            };
            foreach (var (file, look) in map)
            {
                string path = Prefabs + "/Tree_" + file + ".prefab";
                var mesh = BakeModel(FL + "/Trees/" + file + ".fbx", "Tree_" + file, out float height, out int leaf);
                AtlasTreeMesh(mesh, look, leaf);   // B5b-2: two shared atlas materials for every tree (SetPass margin)
                var v = mesh.vertices;
                var leafIdx = mesh.GetIndices(leaf).Distinct().ToArray();
                float crownBottom = leafIdx.Min(i => v[i].y);
                float crownRadius = leafIdx.Max(i => new Vector2(v[i].x, v[i].z).magnitude);
                var root = new GameObject("Tree " + file);
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = root.AddComponent<MeshRenderer>();
                var mats = new Material[mesh.subMeshCount];
                for (int s = 0; s < mats.Length; s++) mats[s] = Load<Material>(Mats + (s == leaf ? "/Leaves_" : "/Bark_") + "Atlas.mat");
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                // Trunk collider only (canopy is above head height on every placed tree; see TreePieces).
                var bark = mesh.GetIndices(leaf == 0 ? 1 : 0).Distinct().Select(i => v[i]).Where(p => p.y < 1.2f).ToList();
                float trunk = bark.Count > 0 ? Mathf.Clamp(bark.Max(p => new Vector2(p.x, p.z).magnitude) * .55f, .25f, .9f) : .4f;
                var cap = root.AddComponent<CapsuleCollider>();
                cap.radius = trunk; cap.height = Mathf.Max(crownBottom, 2 * trunk + .1f); cap.center = new Vector3(0, cap.height / 2, 0);
                kinds.Add(new TreeKind { name = file, prefab = SavePrefab(root, path), height = height, crownBottom = crownBottom, crownRadius = crownRadius });
            }
            return kinds.ToArray();
        }

        // ---------------------------------------------------------------- scatter (B2 rules, clump prefabs instance well)
        static GameObject Clump(string name, (string file, float weight)[] parts, int count, float radius, int seed, string material)
        {
            var rng = new System.Random(seed);
            var combine = new List<CombineInstance>();
            var sources = parts.Select(p => (mesh: BakeModel(FL + p.file, "Part_" + Path.GetFileNameWithoutExtension(p.file), out _, out _), p.weight)).ToArray();
            float total = sources.Sum(s => s.weight);
            for (int i = 0; i < count; i++)
            {
                double pick = rng.NextDouble() * total; var src = sources[0].mesh;
                foreach (var s in sources) { if ((pick -= s.weight) <= 0) { src = s.mesh; break; } }
                float a = (float)rng.NextDouble() * Mathf.PI * 2, r = i == 0 ? 0 : radius * Mathf.Sqrt((float)rng.NextDouble());
                float sc = .75f + .5f * (float)rng.NextDouble();
                combine.Add(new CombineInstance { mesh = src, transform = Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * r, -.04f, Mathf.Sin(a) * r),
                    Quaternion.Euler(0, (float)rng.NextDouble() * 360, 0), Vector3.one * sc) });
            }
            var mesh = new Mesh { name = "Clump_" + name };
            mesh.CombineMeshes(combine.ToArray(), true, true);
            mesh.RecalculateBounds();
            mesh = SaveMesh(mesh, Meshes + "/Clump_" + name + ".asset");
            var root = new GameObject("Clump " + name);
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = root.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Load<Material>(Mats + "/" + material + ".mat");
            mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            return SavePrefab(root, Prefabs + "/Clump_" + name + ".prefab");
        }

        static EchoScatterRule[] ScatterRules(Dictionary<string, Material> mats)
        {
            EchoScatterVariant V(GameObject prefab, float radius) => new() { prefab = prefab, baseAnchor = Vector3.zero, feet = Array.Empty<Vector3>(), radius = radius };
            var grassA = Clump("GrassA", new[] { ("/Plants/Grass2.fbx", 1f), ("/Plants/Grass3.fbx", 1f), ("/Plants/Grass4.fbx", .6f) }, 7, .7f, 11, "Plants");
            var grassB = Clump("GrassB", new[] { ("/Plants/Grass2.fbx", 1f), ("/Plants/Grass1.fbx", .6f), ("/Plants/Plant2.fbx", .4f) }, 6, .65f, 12, "Plants");
            var flowersA = Clump("FlowersA", new[] { ("/Plants/Flower1.fbx", 1f), ("/Plants/Flower2.fbx", 1f), ("/Plants/Flower5.fbx", .7f), ("/Plants/Grass3.fbx", 1.2f) }, 7, .7f, 21, "Plants");
            var flowersB = Clump("FlowersB", new[] { ("/Plants/Flower6.fbx", 1f), ("/Plants/Flower8.fbx", 1f), ("/Plants/Flower9.fbx", .8f), ("/Plants/Grass2.fbx", 1.2f) }, 7, .7f, 22, "Plants");
            var ferns = Clump("Ferns", new[] { ("/Plants/Fern2.fbx", 1f), ("/Plants/Fern3.fbx", 1f), ("/Plants/Plant1.fbx", .5f) }, 3, .55f, 31, "Plants"); // B5b-3: 4 -> 3 members (Play tris budget)
            var bush = Clump("Bush", new[] { ("/Plants/Bush1.fbx", 1f), ("/Plants/Fern3.fbx", .6f) }, 3, .45f, 41, "Plants");
            // B5b-1d: flower beds (dense mixed flowers), path/bank understory, and a few warm "lantern" flower clumps as the
            // glowing accent (static albedo lift on the Grove Lit shader: no emission animation, nothing can flicker).
            var bed = Clump("FlowerBed", new[] { ("/Plants/Flower1.fbx", 1f), ("/Plants/Flower2.fbx", 1f), ("/Plants/Flower5.fbx", .8f), ("/Plants/Flower6.fbx", 1f),
                ("/Plants/Flower8.fbx", .8f), ("/Plants/Flower9.fbx", .8f), ("/Plants/Grass3.fbx", .7f) }, 4, .55f, 23, "Plants"); // B5b-1e: 8 -> 6, B5b-3: 6 -> 4 members (Play tris budget; same first 4)
            var under = Clump("Understory", new[] { ("/Plants/Fern2.fbx", 1f), ("/Plants/Fern3.fbx", 1f), ("/Plants/Plant1.fbx", .6f), ("/Plants/Plant2.fbx", .5f),
                ("/Plants/Bush1.fbx", .35f), ("/Plants/Grass1.fbx", .6f) }, 3, .5f, 32, "Plants"); // B5b-1e: 5 -> 4, B5b-3: 4 -> 3 members
            var glow = Clump("GlowLilies", new[] { ("/Plants/Flower2.fbx", 1f), ("/Plants/Flower8.fbx", 1f) }, 5, .45f, 51, "PlantsGlow");
            var stones = new[] { "Stone1", "Stone2", "Stone3" }.Select(s =>
            {
                var mesh = BakeModel(FL + "/Rocks/" + s + ".fbx", "Prop_" + s, out _, out _);
                var root = new GameObject("Stone " + s);
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = root.AddComponent<MeshRenderer>(); mr.sharedMaterial = mats["StoneProp"]; mr.shadowCastingMode = ShadowCastingMode.Off;
                var go = SavePrefab(root, Prefabs + "/Stone_" + s + ".prefab");
                return V(go, Mathf.Max(mesh.bounds.extents.x, mesh.bounds.extents.z));
            }).ToArray();
            return new[]
            {
                // B5b-1d: the baker reserves discs across rules in order, so the path/bank beds go first (after grass
                // they found only 15 free spots); grass then fills around them.
                new EchoScatterRule { id = "glowlilies", instancesPerSquareMetre = .008f, scale = new Vector2(.9f, 1.1f), maxSlope = 18, minimumMask = .9f, clearance = .1f, maxFootError = .1f,
                    variants = new[] { V(glow, .7f) } },
                new EchoScatterRule { id = "flowerbeds", instancesPerSquareMetre = .07f, scale = new Vector2(.85f, 1.1f), maxSlope = 18, minimumMask = .9f, clearance = .05f, maxFootError = .1f,
                    variants = new[] { V(bed, .75f) } },
                new EchoScatterRule { id = "understory", instancesPerSquareMetre = .06f, scale = new Vector2(.8f, 1.1f), maxSlope = 36, minimumMask = .9f, clearance = .05f, maxFootError = .1f,
                    variants = new[] { V(under, .7f) } },
                new EchoScatterRule { id = "grass", instancesPerSquareMetre = .10f, // B5b-1: .16 gave 331 renderers (draw budget)
                    scale = new Vector2(.85f, 1.25f), maxSlope = 30, minimumMask = .15f, clearance = .05f, maxFootError = .06f,
                    variants = new[] { V(grassA, 1.0f), V(grassB, .95f) } },
                new EchoScatterRule { id = "flowers", instancesPerSquareMetre = .035f, scale = new Vector2(.8f, 1.1f), maxSlope = 14, minimumMask = .55f, clearance = .1f, maxFootError = .06f,
                    variants = new[] { V(flowersA, 1.0f), V(flowersB, 1.0f) } },
                new EchoScatterRule { id = "ferns", instancesPerSquareMetre = .03f, scale = new Vector2(.7f, 1.0f), maxSlope = 38, minimumMask = .25f, clearance = .1f, maxFootError = .08f,
                    variants = new[] { V(ferns, 1.3f) } },
                new EchoScatterRule { id = "bushes", instancesPerSquareMetre = .006f, scale = new Vector2(.7f, .95f), maxSlope = 34, minimumMask = .3f, clearance = .2f, maxFootError = .08f,
                    variants = new[] { V(bush, 1.2f) } },
                new EchoScatterRule { id = "stones", instancesPerSquareMetre = .008f, scale = new Vector2(.18f, .34f), maxSlope = 30, minimumMask = .1f, clearance = .1f, maxFootError = .06f,
                    variants = stones },
            };
        }

        /// Red = scatter probability over the bake square: full in the valley, fading out on the high edge slopes
        /// (ridges and cliffs carry their own dressing), with soft noise so clumps gather in drifts.
        static Texture2D ScatterMask(Func<float, float, float> H)
        {
            const int size = 161;
            string path = LookSources + "/GroveScatterMask.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!tex) { tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true) { name = "GroveScatterMask", wrapMode = TextureWrapMode.Clamp }; AssetDatabase.CreateAsset(tex, path); }
            var px = new Color[size * size];
            // Measured orbit clearance (ER-21 method): points where a legal route camera orbit met scatter, recorded by
            // ForgottenGroveGreybox.RecordOrbitClearance from the B3 camera check. Scatter is masked out 2.05 m around each.
            var holes = new List<Vector2>();
            var holeFile = LookSources + "/orbit_clearance.txt";
            if (System.IO.File.Exists(holeFile))
                foreach (var line in System.IO.File.ReadAllLines(holeFile))
                {
                    var f = line.Split(',');
                    if (f.Length == 2 && float.TryParse(f[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var hx)
                        && float.TryParse(f[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var hz))
                        holes.Add(new Vector2(hx, hz));
                }
            for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
            {
                float gx = (x + .5f) / size * 80 - 40, gz = (z + .5f) / size * 80 - 40;
                float e = Mathf.Min(40 - Mathf.Abs(gx), 40 - Mathf.Abs(gz));
                float v = SS(2.5f, 6.5f, e) * (.45f + .75f * Mathf.PerlinNoise(gx * .11f + 3, gz * .11f + 9));
                // B5b-1d (refs 01/02/05): denser understory in a band beside the paths (1.9-4.5 m from the centre line; the bake
                // still keeps the path clear width) and along the stream banks, plus flower beds in open meadow drifts. Only these
                // reach the .9 mask the understory/flower-bed rules need; the B5b-1 rules (minimum .1-.55) are unchanged.
                var g = new Vector2(gx, gz);
                float band = 0;
                foreach (var poly in new[] { MainSouth2, MainNorth2, ShrineTrack2, OverlookLoop })
                    band = Mathf.Max(band, SS(1.9f, 2.4f, PolyDistance(poly, g)) * SS(4.5f, 3.4f, PolyDistance(poly, g)));
                for (int k = 0; k + 1 < Stream2.Length; k++)
                {
                    var a = new Vector2(Stream2[k].x, Stream2[k].z); var b = new Vector2(Stream2[k + 1].x, Stream2[k + 1].z);
                    float d = SegmentDistance(a, b, g), w = Mathf.Lerp(Stream2[k].w, Stream2[k + 1].w, .5f);
                    band = Mathf.Max(band, SS(w + .5f, w + 1.0f, d) * SS(w + 3.2f, w + 2.2f, d));
                }
                float bed = SS(.62f, .72f, Mathf.PerlinNoise(gx * .19f + 41, gz * .19f + 17)) * SS(8, 10, e);
                v = Mathf.Max(v, SS(2.5f, 6.5f, e) * Mathf.Max(band, bed) * 1.0f);
                foreach (var r in B5b2Spots) if (r.Contains(new Vector2(gx, gz))) v = 0;
                foreach (var h in holes) if ((h - new Vector2(gx, gz)).sqrMagnitude < 4.2f) v = 0; // 2.05 m: a clump reaches ~0.9 m past its root
                px[z * size + x] = new Color(Mathf.Clamp01(v), 0, 0, 1);
            }
            tex.SetPixels(px); tex.Apply(); EditorUtility.SetDirty(tex);
            return tex;
        }

        static float SegmentDistance(Vector2 a, Vector2 b, Vector2 p)
        {
            var ab = b - a; float t = ab.sqrMagnitude < 1e-6f ? 0 : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }
        static float PolyDistance(Vector3[] line, Vector2 p)
        {
            float d = float.MaxValue;
            for (int i = 0; i + 1 < line.Length; i++) d = Mathf.Min(d, SegmentDistance(new Vector2(line[i].x, line[i].z), new Vector2(line[i + 1].x, line[i + 1].z), p));
            return d;
        }

        // ---------------------------------------------------------------- horizon: strata rock masses + two ridge layers
        sealed class MeshBuilder
        {
            public readonly List<Vector3> V = new(); public readonly List<Color> C = new(); public readonly List<int> T = new(); public readonly List<Vector3> N = new();
            public Mesh Build(string name, bool normals)
            {
                var m = new Mesh { name = name, indexFormat = V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(V); m.SetColors(C); m.SetTriangles(T, 0);
                if (normals && N.Count == V.Count) m.SetNormals(N); else m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        static float Hash1(int k) { unchecked { uint h = (uint)k * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return (h & 0xFFFFFF) / 16777215f; } }

        /// A strata rock mass inscribed in the oriented box (w x l, base sunk .45 m under the lowest ground, top as given).
        /// Every vertex stays inside the box so the box collider bounds the visible rock (camera clipping rule).
        static void StrataMass(MeshBuilder mb, Func<float, float, float> H, string name, Vector3 c, float yaw, float w, float l, float top,
            int seed, Transform parent, List<string> grounding, bool collider = true, float minBase = float.MaxValue, float crown = .30f, float shoulder = .46f)
        {
            var (lo, hi) = Footprint(H, c, yaw, w, l);
            // minBase lifts a spanning mass (the collar rock bridge) off the ground: its base is minBase, never the ground under it.
            float baseY = minBase < float.MaxValue ? minBase : lo - .45f, height = top - baseY;
            grounding.Add(string.Join(",", name, F(baseY), F(lo), F(hi), F(top), F(lo - baseY)));
            var r = Quaternion.Euler(0, yaw, 0);
            var origin = new Vector3(c.x, baseY, c.z) + Bake;
            // Strata boundaries (heights above base).
            var layers = new List<float> { 0 };
            for (int k = 0; layers[^1] < height + 2; k++) layers.Add(layers[^1] + .7f + .9f * Hash1(seed * 31 + k));
            // B5b-1e cost pass: 36 x .32 m tessellation put 86k tris in the rim masses, all in view from the SW entry (Play tris
            // 772k > 600k budget); 24 x .45 m keeps the rounded lobes (toon outline + strata bands carry the detail) at ~47%.
            const int segs = 24;
            int rings = Mathf.Max(4, Mathf.CeilToInt(height / .45f));
            int start = mb.V.Count;
            for (int j = 0; j <= rings; j++)
            {
                float y = Mathf.Min(height, j * height / rings);
                int k = layers.FindLastIndex(b => b <= y);
                float f = (y - layers[k]) / (layers[k + 1] - layers[k]);
                float layerOut = .05f * Hash1(seed * 7 + k);
                float groove = .07f * (1 - Mathf.Sin(Mathf.PI * f));
                // B5b-1c: rounded, eroded shoulder (no box edge at the top).
                float taper = shoulder * Mathf.Pow(SS(.45f, 1f, y / height), 1.4f);
                float worldY = baseY + y;
                for (int i = 0; i < segs; i++)
                {
                    float a = i * Mathf.PI * 2 / segs;
                    float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    // Rounded superellipse footprint (n = 4) with face noise per layer.
                    // Rounder superellipse (n ~ 2.6) with large lobes, so a mass reads as a boulder/buttress, not a box.
                    float sx = Mathf.Sign(ca) * Mathf.Pow(Mathf.Abs(ca), .77f), sz = Mathf.Sign(sa) * Mathf.Pow(Mathf.Abs(sa), .77f);
                    float noise = .13f * Mathf.PerlinNoise(a * 1.7f + seed * 1.37f, k * .61f + seed * .11f) + .05f * Mathf.PerlinNoise(a * 5.1f + seed, y * .9f)
                        + .10f * Mathf.PerlinNoise(a * .95f + seed * 2.9f, 3.7f);
                    float s = Mathf.Clamp(1 - (.04f + noise + groove + taper - layerOut), .45f, .995f);
                    // B5b-1e (west inlet): the inlet pillars stand on a 3 m cross-slope and their noisy, inset base met the grass
                    // crest as a rounded tip, so from the inlet they read as hanging. Their foot now flares out to the box edge in
                    // the last ~1.2 m above the local ground (still inside the collider box).
                    if (name.StartsWith("Inlet"))
                    {
                        var probe = r * new Vector3(sx * w * .5f * s, 0, sz * l * .5f * s);
                        s = Mathf.Lerp(s, .995f, SS(1.2f, -.2f, worldY - H(c.x + probe.x, c.z + probe.z)));
                    }
                    // Uneven top: each azimuth loses up to 30% of the upper third (slanted, broken crown).
                    float dip = height * crown * Mathf.PerlinNoise(a * .8f + seed * 4.3f, 9.1f) * SS(.66f, 1f, y / height);
                    var local = new Vector3(sx * w * .5f * s, y - dip, sz * l * .5f * s);
                    mb.V.Add(origin + r * local);
                    float tone = Hash1(seed * 13 + k);
                    var band = Color.Lerp(new Color(.98f, .90f, .76f), new Color(.80f, .76f, .70f), tone);
                    band *= 1 - .35f * groove / .07f * .5f;
                    float ground = H(c.x + (r * local).x, c.z + (r * local).z);
                    float moss = SS(1.4f, 0f, worldY - ground) + .6f * SS(height - .6f, height, y);
                    band = Color.Lerp(band, new Color(.55f, .66f, .42f), Mathf.Clamp01(moss) * .55f);
                    // B5b-1e (west inlet): the flare alone did not change the read (the foot meets a cross-slope, so its contact
                    // line is a U seen from the inlet); a dark soil/contact band in the lowest metre grounds it visually.
                    if (name.StartsWith("Inlet")) band = Color.Lerp(band, new Color(.30f, .27f, .20f), .75f * SS(1.0f, .1f, worldY - ground));
                    band.a = 1;
                    mb.C.Add(band);
                }
            }
            for (int j = 0; j < rings; j++)
            for (int i = 0; i < segs; i++)
            {
                int a = start + j * segs + i, b = start + j * segs + (i + 1) % segs, cc = a + segs, d = b + segs;
                // Outward faces: rings go counter-clockwise seen from above (angle increases from +x to +z).
                mb.T.AddRange(new[] { a, cc, b, b, cc, d });
            }
            // Cap: two inset rings and a centre, gently domed but never above `top`.
            int last = start + rings * segs;
            int prev = last;
            foreach (var (scale, drop) in new[] { (.72f, .18f), (.38f, .06f) })
            {
                int ring = mb.V.Count;
                for (int i = 0; i < segs; i++)
                {
                    var p = mb.V[last + i] - origin; var flat = new Vector3(p.x, 0, p.z) * scale;
                    float rimY = mb.V[last + i].y - origin.y;
                    mb.V.Add(origin + flat + Vector3.up * Mathf.Min(height - drop, rimY + .35f * (1 - scale) + .15f) - Vector3.up * .1f * Mathf.PerlinNoise(i * .7f + seed, scale * 3));
                    mb.C.Add(new Color(.62f, .70f, .48f));
                }
                for (int i = 0; i < segs; i++)
                {
                    int a = prev + i, b = prev + (i + 1) % segs, cc = ring + i, d = ring + (i + 1) % segs;
                    mb.T.AddRange(new[] { a, cc, b, b, cc, d });
                }
                prev = ring;
            }
            int centre = mb.V.Count;
            mb.V.Add(origin + Vector3.up * (height - .02f)); mb.C.Add(new Color(.62f, .70f, .48f));
            for (int i = 0; i < segs; i++) mb.T.AddRange(new[] { prev + i, centre, prev + (i + 1) % segs });
            // Cap rings above were placed at height - drop, below the last side ring: lift the last side ring's taper top instead.
            for (int i = 0; i < segs; i++) { var p = mb.V[last + i]; mb.V[last + i] = new Vector3(p.x, Mathf.Min(p.y, origin.y + height - .3f), p.z); }
            if (minBase < float.MaxValue)
            {
                // A lifted mass is seen from below (the doorway): close its underside with a flat soffit facing down.
                int under = mb.V.Count;
                mb.V.Add(origin); mb.C.Add(new Color(.70f, .66f, .60f));
                for (int i = 0; i < segs; i++) mb.T.AddRange(new[] { start + i, start + (i + 1) % segs, under });
            }

            if (!collider) return;
            var col = new GameObject(name);
            col.transform.SetParent(parent, false);
            col.transform.SetLocalPositionAndRotation(origin + Vector3.up * height * .5f, r);
            col.AddComponent<BoxCollider>().size = new Vector3(w, height, l);
        }

        static GameObject HorizonPrefab(Func<float, float, float> H, List<string> grounding, Dictionary<string, Material> mats,
            List<(Vector3 c, float yaw, float w, float l)> masses)
        {
            var root = new GameObject("Grove horizon");
            var rocks = new MeshBuilder();
            int seed = 1;
            // B5b-1 review: the escarpment comes first so the rim outcrops can stay below the cliff behind them (they read as a
            // row of "teeth" against the sky when they stood above it).
            Escarpment(H, root.transform, mats, out var escTop, out var crest);
            void Rows(string group, params float[][] rows)
            {
                int i = 0;
                foreach (var f in rows)
                {
                    var c = new Vector3(f[0], 0, f[1]);
                    var (_, hi) = Footprint(H, c, f[2], f[3], f[5]);
                    // B5a fins stood 7-10 m above their footing and read as a row of tombstones; as outcrops in front of the
                    // continuous escarpment they stand lower (meadow outcrops keep their height).
                    float rise = group.StartsWith("Meadow") ? f[4] : f[4] * (.45f + .2f * Hash1(seed * 5));
                    float top = hi + rise;
                    // Rim outcrops are buttresses and talus at the foot of the escarpment: always 1.5-5 m under its rim, with
                    // strongly varied heights, so their tops never meet the sky.
                    if (group.StartsWith("East") || group.StartsWith("West") || group.StartsWith("South") || group.StartsWith("North"))
                        top = Mathf.Min(Mathf.Min(top, escTop(c) - 1.5f - 3.5f * Hash1(seed * 17 + 3)), hi + 2.2f + 3.6f * Hash1(seed * 23 + 5));
                    top = Mathf.Max(top, hi + 1.2f);
                    // B5b-1f: rim and inlet masses are Blender hero rocks (eroded, undercut, talus/scree foot conformed to the
                    // ground) in the same boxes; the procedural strata stacks read as a battlement on the skyline (rim) and as
                    // hanging pillars on the inlet cross-slope (ER-49). Meadow outcrops stay procedural.
                    bool rim = group.StartsWith("East") || group.StartsWith("West") || group.StartsWith("South") || group.StartsWith("North");
                    bool inlet = group.StartsWith("Inlet");
                    if (rim || inlet)
                    {
                        var set = inlet ? InletPieces : RimPieces;
                        string piece = inlet ? set[i % set.Length] : set[(i + (int)(Hash1(seed * 41 + 7) * 97)) % set.Length];
                        BlenderMass(rocks, H, $"{group} {++i:D2}", piece, Hash1(seed * 43 + 1) > .5f, c, f[2], f[3], f[5], top,
                            inlet ? 1.6f : .7f, seed++, root.transform, grounding);
                    }
                    else StrataMass(rocks, H, $"{group} {++i:D2}", c, f[2], f[3], f[5], top, seed++, root.transform, grounding);
                    masses.Add((c, f[2], f[3], f[5]));
                }
            }
            // Same footprints and boxes as the B5a fins (validation behaviour unchanged), now strata rock.
            Rows("East cliff mass", new[]{27f,-8,20,2.2f,7,7}, new[]{30f,-1,-10,2.6f,8,8}, new[]{33f,6,15,2.4f,9,7}, new[]{29f,12.5f,-25,2.2f,8,6},
                new[]{31f,20,10,2.8f,9,8}, new[]{35f,-14,5,2.5f,8,8}, new[]{36f,14,-5,2.2f,10,7}, new[]{29.5f,27.5f,30,2.4f,8,7});
            Rows("West bluff mass", new[]{-34f,-22,10,2.4f,8,8}, new[]{-35f,-10,-8,2.6f,9,8}, new[]{-33f,-2,20,2.2f,8,7},
                new[]{-35f,24,-15,2.4f,9,8}, new[]{-33.5f,31,25,2.2f,8,7});
            // B5b-3: 1.8 -> 2.8 m wide at the flared foot (body ~2.2 m); the reveal sight lines (z 9.3..12.9) stay clear.
            Rows("Inlet face mass", new[]{-29.5f,7.3f,80,2.8f,6,5}, new[]{-29.5f,14.7f,100,2.8f,6,5});
            Rows("South ridge mass", new[]{-24f,-34,75,2.4f,7,8}, new[]{-14f,-35.5f,95,2.2f,7,7}, new[]{14f,-35,85,2.4f,7,7},
                new[]{24f,-34.5f,100,2.2f,8,8}, new[]{33f,-29,45,2.4f,8,7});
            Rows("North ridge mass", new[]{-24f,34,80,2.4f,7,8}, new[]{-13f,35.5f,100,2.2f,7,7}, new[]{14f,35.5f,85,2.4f,7,7},
                new[]{25f,34,95,2.2f,8,8}, new[]{33f,30,40,2.4f,8,7});
            Rows("Meadow outcrop", new[]{-18f,-6,-20,3,4.5f,6}, new[]{8f,-25,10,2.5f,3.5f,4}, new[]{-15f,-27,30,2.6f,4,5});
            // Collar cliffs: rock either side of each turned collar, in front of the flat portal stones, plus a rock bridge
            // over the doorway resting on both (its underside clears the 3.92 m door head).
            foreach (int side in new[] { -1, 1 })
            {
                string s = side < 0 ? "South" : "North";
                float zc = side * 38.05f;
                // B5b-2: the visible collar is ONE joined Blender rock (CollarSurround: cliff + bridge + cliff fused, one
                // crown). The old cliff/bridge BlenderMass calls below still run into a throwaway builder so their box
                // colliders (and the clamp limits for the joined mesh) stay exactly as validated in B5b-1f.
                var collarScratch = new MeshBuilder();
                var cliffTops = new float[2];
                foreach (int xs in new[] { -1, 1 })
                {
                    var c = new Vector3(xs * 6.2f, 0, zc);
                    cliffTops[(xs + 1) / 2] = 13.9f + .3f * Hash1(seed);
                    // B5b-1d review (f2-03): five narrow tapered tops with deep notches read as a picket fence; the collar masses now share
                    // one low, rounded crown (shallow dip, gentle shoulder) and step down outward, so they read as one eroded rock.
                    // B5b-1f: the collar cliffs + bridge were the flat-topped "battlement" on the N/S skyline (isolated by renderer
                    // name): now Blender rim rocks in the same boxes and colliders.
                    BlenderMass(collarScratch, H, $"{s} collar cliff {(xs < 0 ? "west" : "east")}", RimPieces[(xs + 1 + (side + 1) / 2) % RimPieces.Length],
                        xs > 0, c, 0, 6.6f, 2.5f, 13.9f + .3f * Hash1(seed), .7f, seed++, root.transform, grounding);
                    masses.Add((c, 0, 6.6f, 2.5f));
                }
                // B5b-1c: rounded jamb buttresses between the door reveal and the collar cliffs hide the flat .25 m portal
                // stones (kept behind as the shell seal); box x 1.45-3.05 stays outside the 2.85 m door gap.
                foreach (int xs in new[] { -1, 1 })
                {
                    var jb = new Vector3(xs * 2.25f, 0, side * 38.7f);
                    StrataMass(rocks, H, $"{s} collar jamb buttress {(xs < 0 ? "west" : "east")}", jb, 0, 1.6f, 1.2f, 8.6f + .8f * Hash1(seed), seed++, root.transform, grounding, true, float.MaxValue, .06f, .40f);
                    masses.Add((jb, 0, 1.6f, 1.2f));
                }
                var bend = new Vector3(2.4f * -side, 0, side * 32.4f);
                StrataMass(rocks, H, $"{s} collar bend boulder", bend, side < 0 ? -28.3f : 151.7f, .9f, 4.4f, 3.4f, seed++, root.transform, grounding);
                masses.Add((bend, side < 0 ? -28.3f : 151.7f, .9f, 4.4f));
                // Rock bridge above the door: box from y 4.05, sitting on the two cliff masses (overlaps them by .4 m each side).
                BlenderMass(collarScratch, H, $"{s} collar rock bridge", RimPieces[side < 0 ? 1 : 3], side > 0, new Vector3(0, 0, side * 38.45f), 0, 6.2f, 1.6f, 14.6f, .3f,
                    seed++, root.transform, grounding, true, 4.05f);
                SurroundMass(rocks, H, $"{s} collar surround", side, zc, cliffTops, 14.6f, seed++, grounding);
                // B5b-1d: a low saddle of the same rock right behind the collar (spans the whole cleft above the doorway height
                // like the bridge) so the gaps between cliff, bridge and cliff read as one eroded mass, not separate pickets.
                StrataMass(rocks, H, $"{s} collar saddle", new Vector3(0, 0, side * 39.0f), 0, 19f, .9f, 13.6f, seed++, root.transform, grounding, false, 4.05f, .06f, .14f);
            }
            var rockMesh = SaveMesh(rocks.Build("GroveRockMasses", false), Meshes + "/GroveRockMasses.asset");
            // B5b-1e cost pass: the rim meshes surround the whole valley, so as single meshes they were never frustum-culled
            // (rock masses 172k + crest woods 135k of the 772k Play tris on the SW entry view, SSAO's depth-normals prepass
            // doubles every opaque). Eight angular sectors around the room centre let the half behind the camera cull; the
            // geometry itself is unchanged. The full meshes are still saved for reference.
            SectorRenderers("Rock mass surfaces", rockMesh, mats["RockStrata"]);

            // B5b-1 review BLOCKER 1: the two flat treeline cards read as translucent bands floating over the valley. The rim
            // now carries an opaque, irregular crown line of 3D canopy clumps (one combined mesh, one draw) with shrubs on the
            // strata ledges; the distant ridge layers live in the Grove Sky projection (camera-centred, so they show no
            // parallax, as real distant hills would), fading into the horizon haze.
            SectorRenderers("Crest woods", SaveMesh(CrestWoods(crest).Build("GroveCrestWoods", true), Meshes + "/GroveCrestWoods.asset"), mats["RidgeNear"]);
            AssetDatabase.SaveAssets();
            return SavePrefab(root, LookSources + "/GroveHorizon.prefab");

            void SectorRenderers(string name, Mesh mesh, Material mat)
            {
                var parts = SplitSectors(mesh, 8, new Vector2(Bake.x, Bake.z));
                for (int i = 0; i < parts.Length; i++)
                    if (parts[i] != null)
                        Renderer($"{name} s{i}", SaveMesh(parts[i], $"{Meshes}/{mesh.name}_s{i}.asset"), mat);
            }

            void Renderer(string name, Mesh mesh, Material mat)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            }
        }

        /// B5b-1e: splits a mesh into `n` angular sectors around `centre` (mesh-space xz) by triangle centroid, copying every
        /// vertex stream the Grove meshes use (positions, normals, tangents, colours, uv0-3). Empty sectors come back null.
        static Mesh[] SplitSectors(Mesh src, int n, Vector2 centre)
        {
            var v = src.vertices; var nrm = src.normals; var tan = src.tangents; var col = src.colors;
            var uvs = new List<Vector4>[4];
            for (int ch = 0; ch < 4; ch++) { var l = new List<Vector4>(); src.GetUVs(ch, l); uvs[ch] = l.Count == v.Length ? l : null; }
            var tris = src.triangles;
            var result = new Mesh[n];
            for (int s = 0; s < n; s++)
            {
                var map = new Dictionary<int, int>();
                var idx = new List<int>();
                for (int t = 0; t < tris.Length; t += 3)
                {
                    var c = (v[tris[t]] + v[tris[t + 1]] + v[tris[t + 2]]) / 3f;
                    float ang = Mathf.Atan2(c.z - centre.y, c.x - centre.x) + Mathf.PI; // 0..2pi
                    if (Mathf.Min(n - 1, (int)(ang / (2 * Mathf.PI) * n)) != s) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int o = tris[t + k];
                        if (!map.TryGetValue(o, out int ni)) { ni = map.Count; map[o] = ni; }
                        idx.Add(ni);
                    }
                }
                if (idx.Count == 0) continue;
                var order = new int[map.Count];
                foreach (var kv in map) order[kv.Value] = kv.Key;
                var m = new Mesh { name = $"{src.name}_s{s}", indexFormat = order.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(order.Select(i => v[i]).ToList());
                if (nrm.Length == v.Length) m.SetNormals(order.Select(i => nrm[i]).ToList());
                if (tan.Length == v.Length) m.SetTangents(order.Select(i => tan[i]).ToList());
                if (col.Length == v.Length) m.SetColors(order.Select(i => col[i]).ToList());
                for (int ch = 0; ch < 4; ch++)
                {
                    if (uvs[ch] == null || !src.HasVertexAttribute(VertexAttribute.TexCoord0 + ch)) continue;
                    var u = uvs[ch]; int dim = src.GetVertexAttributeDimension(VertexAttribute.TexCoord0 + ch);
                    if (dim == 2) m.SetUVs(ch, order.Select(i => (Vector2)u[i]).ToList());
                    else if (dim == 3) m.SetUVs(ch, order.Select(i => (Vector3)u[i]).ToList());
                    else m.SetUVs(ch, order.Select(i => u[i]).ToList());
                }
                m.SetTriangles(idx, 0);
                m.RecalculateBounds();
                result[s] = m;
            }
            return result;
        }

        static Vector3 Super(float a, float half)
        {
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            const float p = 10;
            return new Vector3(Mathf.Sign(ca) * Mathf.Pow(Mathf.Abs(ca), 2 / p) * half, 0, Mathf.Sign(sa) * Mathf.Pow(Mathf.Abs(sa), 2 / p) * half);
        }

        /// Continuous strata escarpment around the valley rim (inset 37.4 m), open only at the two collar clefts where the
        /// collar cliffs stand. Strata are horizontal in world height (shared by every face) with recessed partings and
        /// uneven ledges; the top is ragged. A coarse MeshCollider of the same face keeps it solid.
        static void Escarpment(Func<float, float, float> H, Transform root, Dictionary<string, Material> mats, out Func<Vector3, float> topAt,
            out List<(Vector3 c, float r, float tone)> crest)
        {
            const float half = 37.4f, gap = 9.3f;
            var layers = new List<float> { -4 };
            for (int k = 0; layers[^1] < 30; k++) layers.Add(layers[^1] + .8f + 1.1f * Hash1(700 + k));
            // Rim height: rolling base + raised bluffs with steep shoulders + fine breakup (B5b-1 review: no straight horizon lines).
            float TopNoise(float s) => 2.6f + 5.2f * Mathf.PerlinNoise(s * .032f, 3.3f) + 1.6f * Mathf.PerlinNoise(s * .19f, 8.1f) + .5f * Mathf.PerlinNoise(s * .9f, 1.7f)
                // B5b-1f: the .52-.72 step made mesas (flat tops between steep shoulders = the skyline "battlement"). The wider
                // .52-.88 shoulder only ever LOWERS the rim (same start, later finish) and turns the mesas into rounded domes.
                + 4.2f * SS(.52f, .88f, Mathf.PerlinNoise(s * .045f + 5.3f, 1.1f));
            // Plan-view bays and buttresses (inward only, 0..1.6 m), shared by the visual face and its collision.
            float Bay(float s) => 1.6f * Mathf.Clamp01(Mathf.PerlinNoise(s * .05f + 40, 2.2f) * 1.3f - .15f);
            float Ground(Vector3 p) => H(Mathf.Clamp(p.x, -39.9f, 39.9f), Mathf.Clamp(p.z, -39.9f, 39.9f));
            const int n = 2400;
            var pts = new List<Vector3>(); var st = new List<float>(); float total = 0;
            for (int i = 0; i <= n; i++)
            {
                var p = Super(i * Mathf.PI * 2 / n, half);
                if (i > 0) total += Vector3.Distance(pts[^1], p);
                pts.Add(p); st.Add(total);
            }
            {
                // B5b-1c: the superellipse parameter crowds points into the corners and leaves 4-11 m chords along the
                // middle of each side (straight slab tops; the collision strip even bridged the collar clefts at stride 16).
                // Resample to a uniform .25 m arc spacing.
                var even = new List<Vector3>(); var evenS = new List<float>();
                int k = 0;
                for (float d = 0; d <= total; d += .25f)
                {
                    while (k < st.Count - 2 && st[k + 1] < d) k++;
                    float f = Mathf.InverseLerp(st[k], st[k + 1], d);
                    even.Add(Vector3.Lerp(pts[k], pts[k + 1], f)); evenS.Add(d);
                }
                even.Add(pts[^1]); evenS.Add(total);
                pts = even; st = evenS;
            }
            // B5b-1c: lower floor + extra knob/notch terms so the rim line rises and falls every few metres (no straight slab).
            float Knobs(float s) => 2.2f * Mathf.Pow(Mathf.PerlinNoise(s * .13f + 2.2f, 4.4f), 2) * 2.2f - 1.3f * SS(.62f, .8f, Mathf.PerlinNoise(s * .09f + 7.7f, 6.6f));
            var crestHoles = new List<Vector2>();
            if (System.IO.File.Exists(LookSources + "/crest_clearance.txt"))
                foreach (var line in System.IO.File.ReadAllLines(LookSources + "/crest_clearance.txt"))
                {
                    var f = line.Split(',');
                    if (f.Length == 2) crestHoles.Add(new Vector2(float.Parse(f[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(f[1], System.Globalization.CultureInfo.InvariantCulture)));
                }
            // B5b-1d review (f2-03): where measured camera clearance keeps the rim canopy away (crest holes) the bare rim read as a
            // tall straight slab. There the rim is lowered by up to 2.2 m and rolls back over a deeper, rounder lip.
            float Bare(Vector3 p)
            {
                float b = 0;
                foreach (var h in crestHoles) b = Mathf.Max(b, SS(7.5f, 4f, Vector2.Distance(h, new Vector2(p.x, p.z))));
                return b;
            }
            // B5b-1d: next to the collar clefts the rim steps down to the collar crown (~14 m) over 7 m, so the escarpment end no
            // longer stands as a sheer slab above the rounded collar.
            float Cleft(Vector3 p) => SS(gap + 7f, gap + .5f, Mathf.Abs(p.x)) * SS(half - 7f, half - 1.5f, Mathf.Abs(p.z));
            float TopY(Vector3 p, float s)
            {
                float t = Mathf.Min(22.5f, Mathf.Max(Ground(p) + TopNoise(s), 11.6f + .78f * TopNoise(s)) + Knobs(s))
                    - Bare(p) * (1.2f + 1.0f * Mathf.PerlinNoise(s * .17f + 3.1f, 5.5f));
                // B5b-1f review: the hard Min() clamp cut the cleft rim into flat-topped blocks (the "battlement" on the north and
                // south skylines). Smooth-min against a rolling, lumpy cap (never above the old 14.6 m maximum) rounds every top.
                float lumps = .65f * Mathf.PerlinNoise(s * .28f, 7.7f) + .35f * Mathf.PerlinNoise(s * .85f + 4.4f, 2.9f);
                float cap = 12.9f + 1.7f * lumps;
                float k = 1.4f, hmin = Mathf.Clamp01(.5f + .5f * (cap - t) / k);
                float smin = Mathf.Lerp(cap, t, hmin) - k * hmin * (1 - hmin);
                return Mathf.Lerp(t, Mathf.Min(smin, 14.6f), Cleft(p));
            }
            topAt = p =>
            {
                int best = 0; float bd = float.MaxValue;
                for (int i = 0; i < pts.Count; i += 2) { float d = (pts[i] - p).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
                return TopY(pts[best], st[best]);
            };
            float Offset(float y, float s)
            {
                int k = Mathf.Max(0, layers.FindLastIndex(b => b <= y));
                float f = Mathf.Clamp01((y - layers[k]) / (layers[k + 1] - layers[k]));
                float parting = .32f * Mathf.Pow(1 - Mathf.Sin(Mathf.PI * f), 3);
                float step = .55f * Hash1(900 + k) * (.6f + .8f * Mathf.PerlinNoise(s * .06f, k * .7f));
                return -step + parting + .9f * Mathf.PerlinNoise(s * .07f + 11, y * .08f);
            }
            Color Tone(float y, float s, float top)
            {
                int k = Mathf.Max(0, layers.FindLastIndex(b => b <= y));
                float f = Mathf.Clamp01((y - layers[k]) / (layers[k + 1] - layers[k]));
                var c = Color.Lerp(new Color(1.0f, .91f, .77f), new Color(.80f, .75f, .69f), Hash1(500 + k));
                c *= 1 - .32f * Mathf.Pow(1 - Mathf.Sin(Mathf.PI * f), 3);
                c *= .9f + .2f * Mathf.PerlinNoise(s * .15f, y * .3f);
                float moss = SS(1.2f, 0, top - y) + .5f * Mathf.PerlinNoise(s * .1f, y * .4f) * SS(.55f, .25f, f);
                c = Color.Lerp(c, new Color(.50f, .62f, .38f), Mathf.Clamp01(moss) * .6f); c.a = 1;
                return c;
            }
            void Build(MeshBuilder mb, int stride, int levels, bool visual)
            {
                int prev = -1;
                for (int i = 0; i < pts.Count; i += stride)
                {
                    var p = pts[i]; float s = st[i];
                    if (Mathf.Abs(p.x) < gap && Mathf.Abs(p.z) > half - 2) { prev = -1; continue; }
                    var inward = new Vector3(-p.x, 0, -p.z).normalized;
                    float bottom = Ground(p) - 2f, top = TopY(p, s), lipDepth = 3.4f;
                    int start = mb.V.Count;
                    for (int j = 0; j <= levels; j++)
                    {
                        float y = Mathf.Lerp(bottom, top, j / (float)levels);
                        float o = (visual ? Offset(y, s) : .2f) + Bay(s);
                        float lip = SS(top - lipDepth, top, y);
                        // The rim rolls back over an eroded, rounded lip. (B5b-1d tried a deeper lip on the bare rim: it pushed the
                        // face into the overlook-loop camera orbit, 4 violations; the bare rim is only lowered now.)
                        o += (1.3f + 1.4f * Mathf.PerlinNoise(s * .21f, 2.9f)) * lip * lip;
                        mb.V.Add(p + Bake + inward * o + Vector3.up * y);
                        mb.C.Add(visual ? Tone(y, s, top) : Color.white);
                    }
                    if (prev >= 0)
                        for (int j = 0; j < levels; j++)
                        {
                            int a = prev + j, b = start + j, a2 = prev + j + 1, b2 = start + j + 1;
                            mb.T.AddRange(new[] { a, b, a2, b, b2, a2 }); // inward-facing
                        }
                    prev = start;
                }
            }
            var vis = new MeshBuilder(); var col = new MeshBuilder();
            Build(vis, 2, 36, true);
            Build(col, 8, 4, false);

            // Canopy clumps along the rim (2-3 overlapping crowns per clump, varied size, sat on the rolled-back lip) and
            // shrubs on random strata ledges. Over each collar cleft the line continues on the collar cliffs / rock bridge.
            var rng = new System.Random(4711);
            var blobs = new List<(Vector3 c, float r, float tone)>();
            var trunks = new List<(Vector3 b, float rad, float h)>();
            float R() => (float)rng.NextDouble();
            // Measured camera clearance for the rim canopy (RecordOrbitClearance): no clump within 4.5 m of an orbit eye that
            // met Crest woods (clumps after a skipped one draw different random values).
            void AddClump(Vector3 p, Vector3 inward, Vector3 along, float top)
            {
                // B5b-1c: 3-5 crowns per station (was 2-3), wide size spread, the front crowns straddle and hang over the lip so
                // the rock edge never shows as a line, and a taller back row behind the rim gives the forest depth.
                int count = 3 + rng.Next(3);
                if (crestHoles.Any(h => (h - new Vector2(p.x, p.z)).sqrMagnitude < 20.25f)) return;
                for (int b = 0; b < count; b++)
                {
                    bool back = b >= count - 1 && R() < .7f;
                    float r = R() < .18f ? 2.3f + 1.0f * R() : .9f + 1.3f * R() * R() + .5f * R();
                    if (back) r *= 1.25f;
                    float io = back ? -(.6f + 1.2f * R()) : .2f + 1.9f * R();
                    float lift = back ? r * (.25f + .45f * R()) + .6f : r * (-.30f + .55f * R()) - .25f;
                    var c = p + inward * io + along * ((b - (count - 1) * .5f) * (.65f + .45f * R())) + Vector3.up * (top + lift);
                    // Stay inside the room footprint (|x|,|z| <= 39.8) and under the sky cap (25.75 m).
                    float lim = 39.6f - r * 1.15f;
                    c.x = Mathf.Clamp(c.x, -lim, lim); c.z = Mathf.Clamp(c.z, -lim, lim);
                    r = Mathf.Min(r, (25.3f - c.y) / 1.15f);
                    // B5b-1c: the hole test also applies per crown (a neighbour station's overhanging crown reached the orbit).
                    float tn = r > .5f ? R() : 0; // same RNG sequence as before
                    if (r > .5f && !crestHoles.Any(h => (h - new Vector2(c.x, c.z)).sqrMagnitude < 20.25f)) blobs.Add((c, r, tn));
                }
            }
            float next = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                if (st[i] < next) continue;
                next = st[i] + .8f + .7f * R();
                var p = pts[i]; float s = st[i];
                var inward = new Vector3(-p.x, 0, -p.z).normalized;
                var along = Vector3.Cross(Vector3.up, inward);
                if (Mathf.Abs(p.x) < gap && Mathf.Abs(p.z) > half - 2)
                {
                    // Collar cleft: the collar cliffs (x 2.9-9.5) and rock bridge (|x| < 3.1) stand at z +-38.05..38.45, top ~14.6.
                    // Nothing over the rock bridge itself: the route camera orbit rises through the cleft there (B3 camera check).
                    if (Mathf.Abs(p.x) < 4.2f) continue;
                    var q = new Vector3(p.x, 0, Mathf.Sign(p.z) * 38.6f);
                    AddClump(q, inward, along, 14.1f);
                    continue;
                }
                float top = TopY(p, s);
                var rim = p + inward * (Bay(s) + .9f);
                AddClump(rim, inward, along, top);
                // Visible trunks on the near rim: one in four stations, a dark bole rising from the lip into the crowns.
                if (R() < .25f && !crestHoles.Any(h => (h - new Vector2(rim.x, rim.z)).sqrMagnitude < 20.25f))
                    trunks.Add((rim + inward * (.4f + .6f * R()) + Vector3.up * (top - 1.4f), .16f + .1f * R(), 2.6f + 1.4f * R()));
                // Shrubs hugging the cliff foot (one in three stations): breaks the base line and ties the cliff to the meadow.
                if (R() < .33f)
                {
                    var fb = p + inward * (Bay(s) + .6f + .9f * R());
                    float fr = .7f + .7f * R();
                    if (!crestHoles.Any(h => (h - new Vector2(fb.x, fb.z)).sqrMagnitude < 20.25f) && Ground(fb) < top - 3f)
                        blobs.Add((fb + Vector3.up * (Ground(fb) + fr * .35f), fr, .15f + R() * .5f));
                }
                // Ledge shrubs: one in three stations, on a strata step between 2 m above the ground and 3 m under the rim.
                if (R() < .34f)
                {
                    float g = Ground(p) + 2f, hiY = top - 3f;
                    if (hiY > g)
                    {
                        float y = Mathf.Lerp(g, hiY, R());
                        var c = p + inward * (Offset(y, s) + Bay(s) + .25f) + Vector3.up * y;
                        blobs.Add((c, .45f + .45f * R(), R() * .6f));
                    }
                }
            }
            // B5b-1d: low scrub crowns sitting ON the bare rim, set back behind the lip (away from the route side), so the
            // lowered rim still ends in a soft canopy line against the sky. Own RNG: the canopy sequence above is unchanged.
            var scrubRng = new System.Random(9127);
            float S() => (float)scrubRng.NextDouble();
            for (float d = 0; d < st[^1]; d += 1.1f + .6f * S())
            {
                int i = Mathf.Clamp(st.BinarySearch(d) is var bi && bi < 0 ? ~bi : bi, 0, pts.Count - 1);
                var p = pts[i]; float s = st[i];
                if (Mathf.Abs(p.x) < gap && Mathf.Abs(p.z) > half - 2) continue;
                if (Bare(p) < .35f) continue;
                var inward = new Vector3(-p.x, 0, -p.z).normalized;
                // Set just behind the lip (outward, toward the footprint edge), so the crowns show over the rim line while staying
                // away from the camera clearance points measured on the room side.
                float r = 1.0f + .6f * S();
                var c = p - inward * (.3f + .6f * S()) + Vector3.up * (TopY(p, s) + r * (.1f + .2f * S()));
                float lim = 39.6f - r * 1.15f;
                c.x = Mathf.Clamp(c.x, -lim, lim); c.z = Mathf.Clamp(c.z, -lim, lim);
                // Keep the crown 2.4 m clear of every measured camera clearance point.
                if (crestHoles.Any(h => (h - new Vector2(c.x, c.z)).magnitude - r < 2.4f)) continue;
                blobs.Add((c, r, .2f + .5f * S()));
            }
            foreach (var (b, rad, h) in trunks) blobs.Add((b, -rad, h)); // trunk records: negative radius, tone = height
            crest = blobs;
            var visMesh = SaveMesh(vis.Build("GroveEscarpment", false), Meshes + "/GroveEscarpment.asset");
            var colMesh = SaveMesh(col.Build("GroveEscarpmentCollision", false), Meshes + "/GroveEscarpmentCollision.asset");
            var go = new GameObject("Rim escarpment");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = visMesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mats["RockStrata"];
            mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            var colGo = new GameObject("Rim escarpment collision");
            colGo.transform.SetParent(root, false);
            colGo.AddComponent<MeshCollider>().sharedMesh = colMesh;
        }

        /// r = path weight, g = bank weight over the bake square (uv0), with a soft ragged edge.
        static Texture2D SplatMask(EchoBakeField field, EchoBakePlan plan)
        {
            const int size = 400;
            string path = LookSources + "/GroveSplat.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!tex) { tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true) { name = "GroveSplat", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; AssetDatabase.CreateAsset(tex, path); }
            var px = new Color[size * size];
            // Measured orbit clearance (ER-21 method): points where a legal route camera orbit met scatter, recorded by
            // ForgottenGroveGreybox.RecordOrbitClearance from the B3 camera check. Scatter is masked out 2.05 m around each.
            var holes = new List<Vector2>();
            var holeFile = LookSources + "/orbit_clearance.txt";
            if (System.IO.File.Exists(holeFile))
                foreach (var line in System.IO.File.ReadAllLines(holeFile))
                {
                    var f = line.Split(',');
                    if (f.Length == 2 && float.TryParse(f[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var hx)
                        && float.TryParse(f[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var hz))
                        holes.Add(new Vector2(hx, hz));
                }
            for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2((x + .5f) / size * 80, (z + .5f) / size * 80);
                float rag = .22f * (Mathf.PerlinNoise(p.x * .9f, p.y * .9f) - .5f) + .12f * (Mathf.PerlinNoise(p.x * 3.1f, p.y * 3.1f) - .5f);
                float pathW = 0, bankW = 0;
                for (int i = 0; i < field.Paths.Length; i++)
                {
                    float d = field.Paths[i].Nearest(p).distance - plan.paths[i].halfWidth + rag;
                    pathW = Mathf.Max(pathW, SS(.3f, -.25f, d));
                    foreach (var c in plan.paths[i].collars) pathW = Mathf.Max(pathW, SS(.3f, -.25f, EchoBakeField.CollarDistance(c, p) + rag));
                }
                for (int i = 0; i < field.Streams.Length; i++)
                {
                    var hit = field.Streams[i].Nearest(p); var w = plan.waters[i];
                    if (field.Streams[i].EndWeight(hit, w.endBlend) < .01f) continue;
                    bankW = Mathf.Max(bankW, SS(.35f, -.35f, hit.distance - (hit.width + .7f * w.bankBlend) + rag));
                }
                px[z * size + x] = new Color(pathW, bankW * (1 - pathW), 0, 1);
            }
            tex.SetPixels(px); tex.Apply(); EditorUtility.SetDirty(tex);
            return tex;
        }

        /// Canopy clumps for the rim crown line and strata-ledge shrubs: a displaced icosphere per crown (80 tris), vertex
        /// coloured dark at the underside and fresher green on the sunlit top, flattened underneath. Opaque, one mesh.
        public static int CrestDropped;
        static MeshBuilder CrestWoods(List<(Vector3 c, float r, float tone)> blobs)
        {
            // Icosphere (1 subdivision).
            float t = (1 + Mathf.Sqrt(5)) / 2;
            var iv = new List<Vector3> { new(-1,t,0), new(1,t,0), new(-1,-t,0), new(1,-t,0), new(0,-1,t), new(0,1,t), new(0,-1,-t), new(0,1,-t), new(t,0,-1), new(t,0,1), new(-t,0,-1), new(-t,0,1) };
            var faces = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            var mid = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (mid.TryGetValue(key, out int m)) return m;
                iv.Add(((iv[a] + iv[b]) * .5f)); return mid[key] = iv.Count - 1;
            }
            var sub = new List<int>();
            for (int i = 0; i < faces.Count; i += 3)
            {
                int a = faces[i], b = faces[i + 1], c = faces[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                sub.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            for (int i = 0; i < iv.Count; i++) iv[i] = iv[i].normalized;
            var mb = new MeshBuilder();
            var sun = SunDir;
            int seed = 0;
            // B5b-3 (Play tris budget): drop crowns that sit mostly inside a larger crown (>= 3/4 of the radius buried);
            // they add triangles but no silhouette. Trunks (r < 0) always stay.
            var keep = blobs.Where((x, i) => x.r < 0 || !blobs.Where((y, j) => j != i && y.r >= x.r && (j < i || y.r > x.r))
                .Any(y => Vector3.Distance(x.c, y.c) + x.r * .75f <= y.r)).ToList();
            CrestDropped = blobs.Count - keep.Count;
            foreach (var (c, r, tone) in keep)
            {
                seed++;
                int start = mb.V.Count;
                if (r < 0)
                {
                    // Trunk: 7-sided tapered bole from c up `tone` metres, radius -r, dark bark.
                    float rad = -r, h = tone;
                    for (int j = 0; j <= 1; j++)
                    for (int k = 0; k < 7; k++)
                    {
                        float a = k * Mathf.PI * 2 / 7, rr = rad * (j == 0 ? 1.25f : .55f);
                        mb.V.Add(c + Bake + new Vector3(Mathf.Cos(a) * rr, j * h, Mathf.Sin(a) * rr));
                        var bc = j == 0 ? new Color(.16f, .12f, .09f) : new Color(.22f, .17f, .12f); bc.a = 1;
                        mb.C.Add(bc); mb.N.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)));
                    }
                    for (int k = 0; k < 7; k++)
                    {
                        int a0 = start + k, b0 = start + (k + 1) % 7, a1 = a0 + 7, b1 = b0 + 7;
                        mb.T.AddRange(new[] { a0, a1, b0, b0, a1, b1 });
                    }
                    continue;
                }
                // B5b-1c: wider darkness spread between crowns so neighbours separate by tone, not by gaps.
                float shade = Hash1(seed * 97 + 5);
                var dark = Color.Lerp(new Color(.05f, .12f, .05f), new Color(.10f, .18f, .07f), tone) * (.8f + .3f * shade);
                var lit = Color.Lerp(new Color(.17f, .32f, .10f), new Color(.30f, .43f, .13f), tone) * (.75f + .35f * shade);
                for (int i = 0; i < iv.Count; i++)
                {
                    var d = iv[i];
                    // B5b-1c: lumpier crowns (two noise octaves) so each reads as a mass of foliage, not a smooth puff.
                    float n = .72f + .40f * Mathf.PerlinNoise(d.x * 1.7f + seed * 3.1f, d.z * 1.7f + d.y * 1.3f + seed * .7f)
                        + .22f * (Mathf.PerlinNoise(d.x * 4.3f + seed * 1.9f, d.z * 4.3f - d.y * 3.7f + seed) - .5f);
                    var local = new Vector3(d.x * 1.05f, d.y < 0 ? d.y * .55f : d.y * .92f, d.z * 1.05f) * r * n;
                    var w = c + local;
                    w.x = Mathf.Clamp(w.x, -39.8f, 39.8f); w.z = Mathf.Clamp(w.z, -39.8f, 39.8f); w.y = Mathf.Min(w.y, 25.4f);
                    mb.V.Add(w + Bake);
                    float up = Mathf.Clamp01(d.y * .5f + .5f), lambert = Mathf.Clamp01(Vector3.Dot(d, sun) * .6f + .4f);
                    // Darker overall (the pale tops read as cartoon puffs against the sky); light only on the sunlit upper side.
                    var col = Color.Lerp(dark, lit, Mathf.Pow(up * .5f + lambert * .5f, 1.6f) * .85f); col.a = 1;
                    mb.C.Add(col);
                    mb.N.Add((d + Vector3.up * .35f).normalized);
                }
                foreach (int k in sub) mb.T.Add(start + k);
            }
            return mb;
        }

        // ---------------------------------------------------------------- structures and trees as Studio pieces
        static void StructuresLook(List<RoomStudioTools.Piece> pieces, Func<float, float, float> H, List<string> grounding, Dictionary<string, Material> mats)
        {
            string M(string n) => Mats + "/" + n + ".mat";
            string masonry = M("Masonry"), dry = M("DryStone"), rock = M("RockStrata"), dark = M("CulvertDarkLook"), bars = M("IronBars");
            void Grounded(string name, Vector3 c, float yaw, float sx, float sz, float top, string mat, float minBase = float.MaxValue)
            {
                var (lo, hi) = Footprint(H, c, yaw, sx, sz);
                float baseY = Mathf.Min(lo - .35f, minBase);
                grounding.Add(string.Join(",", name, F(baseY), F(lo), F(hi), F(top), F(lo - baseY)));
                pieces.Add(Block(name, new Vector3(c.x, (top + baseY) / 2, c.z), yaw, new Vector3(sx, top - baseY, sz), mat));
            }
            foreach (int side in new[] { -1, 1 })
            {
                string s = side < 0 ? "South" : "North";
                float zc = side * (39.47f + 35.2f) / 2;
                Grounded($"{s} collar drystone east", new Vector3(2.25f, 0, zc), 0, .7f, 4.27f, 3.6f, dry);
                Grounded($"{s} collar drystone west", new Vector3(-2.25f, 0, zc), 0, .7f, 4.27f, 3.6f, dry);
                // B5b-1c: the collar bend block is now a rounded strata mass in the horizon prefab (same box collider).
                float pz = side * 39.35f;
                pieces.Add(Block($"{s} portal stones left", new Vector3(-5.215f, 5.65f, pz), 0, new Vector3(7.57f, 12.3f, .25f), rock));
                pieces.Add(Block($"{s} portal stones right", new Vector3(5.215f, 5.65f, pz), 0, new Vector3(7.57f, 12.3f, .25f), rock));
                pieces.Add(Block($"{s} portal stones head", new Vector3(0, 7.9f, pz), 0, new Vector3(2.86f, 7.8f, .25f), rock));
                float rz = side * 39.625f;
                pieces.Add(Block($"{s} portal reveal left", new Vector3(-1.4225f, 1.96f, rz), 0, new Vector3(.015f, 3.92f, .75f), dry));
                pieces.Add(Block($"{s} portal reveal right", new Vector3(1.4225f, 1.96f, rz), 0, new Vector3(.015f, 3.92f, .75f), dry));
                pieces.Add(Block($"{s} portal reveal head", new Vector3(0, 3.96f, rz), 0, new Vector3(2.86f, .08f, .75f), dry));
            }

            // Split Spillway: same collision blocks as B5a in masonry, plus coping and a cutwater on each split pier.
            const float yaw = -4.76f;
            var deck = new Vector3(12.9f, 0, 13.8f);
            var across = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            var along = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            pieces.Add(Block("Spillway span deck", deck + Vector3.up * 2.46f, yaw, new Vector3(3.4f, .4f, 10.6f), masonry));
            pieces.Add(Block("Spillway span curb east", deck + across * 1.55f + Vector3.up * 2.935f, yaw, new Vector3(.3f, .55f, 10.6f), masonry));
            pieces.Add(Block("Spillway span curb west", deck - across * 1.55f + Vector3.up * 2.935f, yaw, new Vector3(.3f, .55f, 10.6f), masonry));
            foreach (int k in new[] { -1, 1 })
                pieces.Add(Block($"Spillway curb coping {(k < 0 ? "west" : "east")}", deck + across * 1.55f * k + Vector3.up * 3.235f, yaw, new Vector3(.38f, .06f, 10.66f), dry));
            Grounded("Spillway span pier south", deck + along * -2.51f, yaw, 3.4f, .8f, 2.31f, masonry);
            Grounded("Spillway span pier north", deck + along * 2.81f, yaw, 3.4f, .8f, 2.31f, masonry);
            Grounded("Spillway sill", new Vector3(14.4f, 0, 14.4f), 150.3f, .6f, 3.6f, 1.88f, masonry);
            Grounded("Spillway split pier A", new Vector3(14.67f, 0, 13.92f), -116f, .4f, 1.4f, 2.31f, masonry);
            Grounded("Spillway split pier B", new Vector3(14.13f, 0, 14.88f), -116f, .4f, 1.4f, 2.31f, masonry);
            // Foam where the falling face meets the pool (flat, a few mm above the .35 m surface; collision off).
            var foamDir = Quaternion.Euler(0, 150.3f, 0);
            pieces.Add(new RoomStudioTools.Piece { kind = "cylinder", name = "Spillway fall foam", material = M("FallFoam"),
                position = new Vector3(13.25f, .375f, 13.85f), rotation = new Vector3(0, 150.3f, 0), size = new Vector3(1.3f, .005f, 3.0f) });

            // B5b-1f: the gallery parapet is a Blender mesh (weathered coping, broken edges, chipped ends) in the old block's box.
            pieces.Add(BlenderParapet("Gallery parapet", H, grounding, new Vector3(19.55f, 0, 15.8f), 0, .5f, 5.6f, 6.5f, dry));
            Grounded("Recess floor slab", new Vector3(-24, 0, 15.3f), 0, 2.4f, 2.6f, 1.56f, dry);
            Grounded("Recess back slab", new Vector3(-24, 0, 16.9f), 0, 3.6f, .6f, 6.5f, rock);
            Grounded("Recess side slab west", new Vector3(-25.5f, 0, 15.3f), 0, .6f, 2.6f, 4.1f, rock);
            Grounded("Recess side slab east", new Vector3(-22.5f, 0, 15.3f), 0, .6f, 2.6f, 4.1f, rock);
            pieces.Add(Block("Recess capstone", new Vector3(-24, 5.3f, 15.3f), 0, new Vector3(3.6f, 2.4f, 2.6f), rock));

            // Culvert: head stones, cover stone, dark mouth, heavier grate and rubble banked against it (visibly blocked).
            const float cy = 122.7f;
            var dir = Quaternion.Euler(0, cy, 0) * Vector3.forward;
            var side2 = Quaternion.Euler(0, cy, 0) * Vector3.right;
            var head = new Vector3(23, 0, -28) + dir * .6f;
            Grounded("Culvert head stones", head, cy, 4.6f, .8f, 1.6f, masonry);
            Grounded("Culvert cover stone", head + dir * 1.5f, cy, 4.6f, 2.2f, 1.2f, rock);
            var face = head - dir * .41f;
            pieces.Add(Block("Culvert mouth", new Vector3(face.x, -.55f, face.z), cy, new Vector3(2.0f, 1.1f, .03f), dark));
            for (int i = 0; i < 5; i++)
            {
                var bar = face - dir * .07f + side2 * ((i - 2) * .38f);
                pieces.Add(new RoomStudioTools.Piece { kind = "cylinder", name = $"Culvert grate bar {i + 1}", material = bars,
                    position = new Vector3(bar.x, -.55f, bar.z), rotation = Vector3.zero, size = new Vector3(.1f, .58f, .1f) });
            }
            var cross = face - dir * .07f;
            pieces.Add(new RoomStudioTools.Piece { kind = "block", name = "Culvert grate rail", material = bars,
                position = new Vector3(cross.x, -.2f, cross.z), rotation = new Vector3(0, cy, 0), size = new Vector3(1.95f, .08f, .08f) });
            // Rubble: three stones resting on the bed in front of the grate.
            var rubble = new[] { (-.55f, .55f, 22f, .42f, "Stone1"), (.35f, .7f, 140f, .36f, "Stone3"), (.8f, .45f, 260f, .3f, "Stone1") };
            int n = 0;
            foreach (var (o, outF, ry, sc, kind) in rubble)
            {
                var p = face - dir * outF + side2 * o;
                pieces.Add(new RoomStudioTools.Piece { kind = "prefab", name = $"Culvert rubble {++n}", asset = Prefabs + "/Stone_" + kind + ".prefab",
                    position = new Vector3(p.x, H(p.x, p.z) - .08f, p.z), rotation = new Vector3(0, ry, 0), size = Vector3.one * sc });
            }
            // Spring rocks where the stream rises (source at 18.4, 22.5).
            var spring = new[] { (18.1f, 21.5f, 30f, .6f, "Stone2"), (17.2f, 23.4f, 200f, .7f, "Stone3"), (19.1f, 21.8f, 110f, .45f, "Stone2") }; // B5b-1c: stone 3 moved off the overlook orbit (was 16.4, 22.5); B5b-1: smaller, off the overlook orbit (B3 camera)
            n = 0;
            foreach (var (x, z, ry, sc, kind) in spring)
                pieces.Add(new RoomStudioTools.Piece { kind = "prefab", name = $"Spring stone {++n}", asset = Prefabs + "/Stone_" + kind + ".prefab",
                    position = new Vector3(x, H(x, z) - .15f, z), rotation = new Vector3(0, ry, 0), size = Vector3.one * sc });
        }

        static List<(Vector3 p, float r)> TreePieces(List<RoomStudioTools.Piece> pieces, Func<float, float, float> H, EchoBakeField field,
            List<(Vector3 c, float yaw, float w, float l)> masses, StringBuilder log)
        {
            var kinds = TreeKinds();
            var placed = new List<(Vector3 p, float r)>();
            var rng = new System.Random(1205);
            var routeLines = new[] { MainSouth2, MainNorth2, OverlookLoop, Gallery, ShrineTrack2, RecessSpur };
            int rejected = 0;
            void Tree(float x, float z, float scale, int kindIndex, bool ridge)
            {
                var k = kinds[kindIndex % kinds.Length];
                float crownR = k.crownRadius * scale, crownBottom = k.crownBottom * scale;
                float ground = H(x, z);
                var at = new Vector2(x, z);
                if (B5b2Spots.Any(r => r.Contains(at))) { rejected++; return; }
                // Trunk clear of path bands (+1.2 m), water and rock boxes; canopy clear of every route point it overhangs
                // unless its underside is >= 3.6 m above that point (jump headroom).
                foreach (var line in routeLines)
                    for (int i = 1; i < line.Length; i++)
                    {
                        var a = new Vector2(line[i - 1].x, line[i - 1].z); var b = new Vector2(line[i].x, line[i].z);
                        for (float t = 0; t <= 1; t += .1f)
                        {
                            var q = Vector2.Lerp(a, b, t); float d = Vector2.Distance(q, at);
                            if (d < 1.4f + 1.2f) { rejected++; return; }
                            if (d < crownR + 1.4f && ground + crownBottom < H(q.x, q.y) + 3.6f) { rejected++; return; }
                        }
                    }
                var bp = new Vector2(x + 40, z + 40);
                foreach (var s in field.Streams) if (s.Nearest(bp).distance < s.Nearest(bp).width + 1.0f) { rejected++; return; }
                foreach (var m in masses)
                {
                    var local = Quaternion.Euler(0, -m.yaw, 0) * (new Vector3(x, 0, z) - m.c);
                    if (Mathf.Abs(local.x) < m.w / 2 + .6f && Mathf.Abs(local.z) < m.l / 2 + .6f) { rejected++; return; }
                }
                if (Mathf.Abs(x) > 36.8f || Mathf.Abs(z) > 36.8f) { rejected++; return; }
                float sink = .15f + .25f * (Footprint(H, new Vector3(x, 0, z), 0, 1.2f * scale, 1.2f * scale).max - ground);
                pieces.Add(new RoomStudioTools.Piece { kind = "prefab", name = $"{(ridge ? "Ridge" : "Grove")} tree {placed.Count + 1:D2} {k.name}", asset = AssetDatabase.GetAssetPath(k.prefab),
                    position = new Vector3(x, ground - sink, z), rotation = new Vector3(0, (float)rng.NextDouble() * 360, 0), size = Vector3.one * scale });
                placed.Add((new Vector3(x, ground, z), crownR));
            }
            // Valley trees: clusters framing the span and the collar views, and edging the meadow and shrine track.
            var valley = new (float x, float z, float s, int k)[]
            {
                (5.5f, 15.2f, .62f, 3), (7.6f, 17.6f, .48f, 0), (3.2f, 13.6f, .44f, 6),     // west of the span (spillway base frame)
                (19.6f, 4.0f, .55f, 4), (17.6f, 1.6f, .45f, 1), (21.8f, 6.8f, .42f, 7),      // east bank south of the span
                (15.4f, 24.8f, .55f, 2), (17.0f, 26.4f, .42f, 5),                            // north of the span, by the spring
                (-7.4f, -31.2f, .55f, 0), (3.8f, -28.2f, .5f, 3), (5.6f, -31.6f, .42f, 6),   // south collar view frame
                (6.4f, 34.0f, .5f, 4), (-5.2f, 32.6f, .52f, 1), (-7.6f, 30.2f, .4f, 7),      // north collar view frame
                (-20.4f, -12.2f, .58f, 2), (-14.2f, -31.6f, .5f, 4), (4.4f, -19.6f, .52f, 0), (10.6f, -30.6f, .45f, 1),
                (-14.4f, 19.2f, .55f, 3), (-8.2f, 20.8f, .45f, 0), (-12.4f, 6.2f, .5f, 4), (-19.6f, 6.6f, .44f, 5),
                (-6.6f, 26.4f, .5f, 2), (-15.0f, 26.6f, .55f, 3), (1.6f, 24.6f, .45f, 7), (-24.6f, -18.0f, .5f, 1),
            };
            foreach (var t in valley) Tree(t.x, t.z, t.s, t.k, false);
            int valleyCount = placed.Count;
            // Ridge-crest trees in front of the near treeline card (outside the collar notches).
            for (int i = 0; i < 30; i++)
            {
                float a = i * Mathf.PI * 2 / 30 + .03f * (float)rng.NextDouble();
                float half = 34.6f + 1.2f * (float)rng.NextDouble();
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                float x = Mathf.Sign(ca) * Mathf.Pow(Mathf.Abs(ca), .2f) * half, z = Mathf.Sign(sa) * Mathf.Pow(Mathf.Abs(sa), .2f) * half;
                if (Mathf.Abs(x) < 11 && Mathf.Abs(z) > 30) continue;
                Tree(x, z, .34f + .14f * (float)rng.NextDouble(), rng.Next(kinds.Length), true);
            }
            log.AppendLine($"Trees: {valleyCount} valley, {placed.Count - valleyCount} ridge, {rejected} candidate spots rejected by clearance rules.");
            return placed;
        }

        static void SkyBoxLook(List<RoomStudioTools.Piece> pieces)
        {
            const float inset = 39.4f, top = 25.8f, bottom = 2f, t = .1f, reach = 39.45f;
            float midY = (top + bottom) / 2, h = top - bottom;
            pieces.Add(Block("Sky projection cap", new Vector3(0, 25.75f, 0), 0, new Vector3(2 * reach, t, 2 * reach), GroveSkyMat));
            pieces.Add(Block("Sky projection east", new Vector3(inset, midY, 0), 0, new Vector3(t, h, 2 * reach), GroveSkyMat));
            pieces.Add(Block("Sky projection west", new Vector3(-inset, midY, 0), 0, new Vector3(t, h, 2 * reach), GroveSkyMat));
            foreach (int side in new[] { -1, 1 })
            {
                string s = side < 0 ? "south" : "north";
                float z = side * inset;
                float wide = reach - 9;
                pieces.Add(Block($"Sky projection {s} A", new Vector3(-(9 + wide / 2), midY, z), 0, new Vector3(wide, h, t), GroveSkyMat));
                pieces.Add(Block($"Sky projection {s} B", new Vector3(9 + wide / 2, midY, z), 0, new Vector3(wide, h, t), GroveSkyMat));
                pieces.Add(Block($"Sky projection {s} C", new Vector3(0, (top + 11.8f) / 2, z), 0, new Vector3(18.2f, top - 11.8f, t), GroveSkyMat));
            }
        }

        /// Ground AO over the bake square (uv0): soft darkening under tree crowns, at rock-mass feet and under the span.
        static void GroundAO(Func<float, float, float> H, List<(Vector3 p, float r)> trees, List<(Vector3 c, float yaw, float w, float l)> masses,
            Dictionary<string, Material> mats)
        {
            const int size = 256;
            string path = LookSources + "/GroveGroundAO.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!tex) { tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = "GroveGroundAO", wrapMode = TextureWrapMode.Clamp }; AssetDatabase.CreateAsset(tex, path); }
            var px = new Color[size * size];
            // Measured orbit clearance (ER-21 method): points where a legal route camera orbit met scatter, recorded by
            // ForgottenGroveGreybox.RecordOrbitClearance from the B3 camera check. Scatter is masked out 2.05 m around each.
            var holes = new List<Vector2>();
            var holeFile = LookSources + "/orbit_clearance.txt";
            if (System.IO.File.Exists(holeFile))
                foreach (var line in System.IO.File.ReadAllLines(holeFile))
                {
                    var f = line.Split(',');
                    if (f.Length == 2 && float.TryParse(f[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var hx)
                        && float.TryParse(f[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var hz))
                        holes.Add(new Vector2(hx, hz));
                }
            for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
            {
                float gx = (x + .5f) / size * 80 - 40, gz = (z + .5f) / size * 80 - 40;
                float ao = 1;
                foreach (var t in trees)
                {
                    // Under a high WSW sun the crown shadow falls slightly ENE of the trunk.
                    float d = Vector2.Distance(new Vector2(gx, gz), new Vector2(t.p.x + .25f * t.r, t.p.z + .1f * t.r));
                    ao *= 1 - .5f * SS(t.r * 1.05f, t.r * .25f, d);
                }
                foreach (var m in masses)
                {
                    var local = Quaternion.Euler(0, -m.yaw, 0) * new Vector3(gx - m.c.x, 0, gz - m.c.z);
                    float dx = Mathf.Max(0, Mathf.Abs(local.x) - m.w / 2), dz = Mathf.Max(0, Mathf.Abs(local.z) - m.l / 2);
                    ao *= 1 - .35f * SS(2.2f, 0, Mathf.Sqrt(dx * dx + dz * dz));
                }
                // Under the span deck.
                var deckLocal = Quaternion.Euler(0, 4.76f, 0) * new Vector3(gx - 12.9f, 0, gz - 13.8f);
                if (Mathf.Abs(deckLocal.x) < 2.2f && Mathf.Abs(deckLocal.z) < 5.2f) ao *= .55f;
                px[z * size + x] = new Color(ao, ao, ao, 1);
            }
            tex.SetPixels(px); tex.Apply(true); EditorUtility.SetDirty(tex);
            foreach (var n in new[] { "GroundGrass", "GroundPath", "GroundBank" }) { mats[n].SetTexture("_GroundAO", tex); EditorUtility.SetDirty(mats[n]); }
            AssetDatabase.SaveAssets();
        }

        // ---------------------------------------------------------------- sources shared with B5a, parameterised by path
        static Texture2D HeightTextureAt(string path, Vector2 elevation)
        {
            const int size = 161;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!tex) { tex = new Texture2D(size, size, TextureFormat.RGBAFloat, false, true) { name = "GroveHeight", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; AssetDatabase.CreateAsset(tex, path); }
            var pixels = new Color[size * size];
            for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
            {
                float gx = (x + .5f) / size * 80 - 40, gz = (z + .5f) / size * 80 - 40;
                float v = Mathf.InverseLerp(elevation.x, elevation.y, Source(gx, gz));
                pixels[z * size + x] = new Color(v, v, v, 1);
            }
            tex.SetPixels(pixels); tex.Apply(); EditorUtility.SetDirty(tex);
            return tex;
        }

        static WaterSplineData StreamPrefabAt(string path, Vector4[] knots)
        {
            var root = new GameObject("Grove stream declaration");
            var spline = root.AddComponent<WaterSplineData>();
            foreach (var k in knots)
            {
                var p = new Vector3(k.x, k.y, k.z) + Bake;
                spline.AddPoint(new WaterSplinePoint(p - Vector3.up * StreamDepth, Vector3.up, k.w, k.w, StreamDepth));
            }
            return SavePrefab(root, path).GetComponent<WaterSplineData>();
        }

        /// Grade triangles in each path band above `threshold` degrees, worst first (grove coords).
        public static string GradeReportAt(string planPath, float threshold)
        {
            var plan = Load<EchoBakePlan>(planPath);
            var field = new EchoBakeField(plan);
            var sb = new StringBuilder();
            for (int p = 0; p < plan.paths.Length; p++)
            {
                var bad = new List<(float slope, Vector3 at)>();
                float max = 0;
                for (int z = 0; z < field.Z; z++)
                for (int x = 0; x < field.X; x++)
                    foreach (var (a, b, c) in new[] { (field.Vertex(x, z), field.Vertex(x, z + 1), field.Vertex(x + 1, z)),
                                                      (field.Vertex(x + 1, z), field.Vertex(x, z + 1), field.Vertex(x + 1, z + 1)) })
                    {
                        var centre = (a + b + c) / 3;
                        if (field.Paths[p].Nearest(EchoBakeField.Flat(centre)).distance > plan.paths[p].halfWidth) continue;
                        float slope = Vector3.Angle(Vector3.Cross(b - a, c - a), Vector3.up);
                        if (slope > 90) slope = 180 - slope;
                        max = Mathf.Max(max, slope);
                        if (slope > threshold) bad.Add((slope, centre - Bake));
                    }
                sb.AppendLine($"path {p}: max {F(max)} over {threshold}: {bad.Count}");
                foreach (var b in bad.OrderByDescending(b => b.slope).Take(6)) sb.AppendLine($"   {F(b.slope)} at ({F(b.at.x)},{F(b.at.y)},{F(b.at.z)})");
            }
            return sb.ToString();
        }

        // ---------------------------------------------------------------- Studio plan (v02)
        static RoomStudioTools.Plan StudioPlanLook(string bakePlan, List<RoomStudioTools.Piece> pieces, Func<float, float, float> H)
        {
            Vector3 At(float x, float z) => new(x, H(x, z), z);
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
            var south = MainSouth2.Skip(1).Take(MainSouth2.Length - 2).Select(p => At(p.x, p.z)).Prepend(new Vector3(0, 0, -37.5f)).ToArray();
            south[^1] = At(13.36f, 8.05f);
            var north = MainNorth2.Skip(1).Take(MainNorth2.Length - 2).Select(p => At(p.x, p.z)).Prepend(At(12.42f, 19.55f)).Append(new Vector3(0, 0, 37.5f)).ToArray();
            north = north.Where((p, i) => i == 0 || Vector3.Distance(p, north[i - 1]) > .05f).ToArray();
            var eyes = MainSouth2.Skip(1).Take(MainSouth2.Length - 3).Concat(MainNorth2.Skip(2).Take(MainNorth2.Length - 3)).Concat(OverlookLoop).Concat(Gallery)
                .Concat(ShrineTrack2).Concat(RecessSpur.Take(1)).Select(p => At(p.x, p.z))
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
                    Band("Shrine track to west survey inlet", 1.6f, Dense(ShrineTrack2.Take(ShrineTrack2.Length - 1).Select(p => At(p.x, p.z)).Append(At(-30.8f, 11)).ToArray())),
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
                concept = "A sheltered spring grove under open sky: turned collars in rock clefts hide both sockets, strata cliffs and two wooded ridge layers hide the shell, a sky projection with sun and clouds closes it.",
                focalFeature = "The Split Spillway: the stream falls over a masonry sill between split piers beside a stone cross-span, framed by trees.",
                gameplay = "Walk S to N across the ford and the span; detour up the east cliff to the overlook gallery; follow the shrine track west to an empty recess and a blind survey inlet.",
                routes = new[] { "main S-N via ford and span", "overlook loop and gallery (+5.5 m)", "shrine track, recess spur, west inlet" },
                elevations = new[] { -.7f, 0, 1.5f, 2.66f, 5.5f },
                width = 80, depth = 80, height = 26,
                doors = new[] { "south", "north" },
                hideShell = new[] { "Floor" },
                pieces = pieces.ToArray(),
                views = LookViews(),
                roomKind = RoomStudioKind.OutdoorIllusion,
                validationMode = RoomStudioCapabilities.ValidationMode.Echo,
                echoProfile = GroveProfile,
                bakePlan = bakePlan,
                bakeOffset = new Vector3(-40, 0, -40),
                waterOrigins = new[] { new RoomStudioTools.WaterOrigin { mesh = "Water_00", point = new Vector3(-1, -.42f, -7) } },
                placement = new RoomStudioTools.Envelope { min = new Vector3(-40, -3, -40), max = new Vector3(40, 26.3f, 40) },
                echoChecks = checks,
            };
        }

        /// The matched before/after cameras (room-local grove coords). Raised max-jump eyes: feet + 1.25 m jump apex + 1.65 m eye.
        internal static RoomStudioTools.View[] LookViews() => new[]
        {
            View("south collar first view", new(0, 1.65f, -38), new(-3, 1.4f, -30), 66),
            View("north collar first view", new(0, 1.65f, 38), new(3, 1.4f, 30), 66),
            View("meadow fork", new(-8, 2.1f, -19), new(2, 1.2f, -4), 66),
            View("spillway base", new(7, 1.4f, 9.5f), new(14, 2.2f, 14.5f), 66),
            View("overlook A", new(21, 7.2f, 15.6f), new(0, 0, -10), 66),
            View("overlook B", new(22.5f, 7.2f, 17), new(5, 1, 28), 66),
            View("west inlet", new(-22, 3.2f, 11.2f), new(-31.5f, 2.2f, 11), 66),
            View("raised max-jump overlook gallery", new(21, 8.4f, 15.9f), new(0, 1, -12), 66),
            View("raised max-jump meadow", new(-8, 3.3f, -19), new(6, 1.5f, 2), 66),
            View("entry SW fixed", new(-1, 1.65f, -32), new(13, 2, 14), 60),
            View("spillway from south collar walk", new(-2.6f, 1.75f, -31.5f), new(13, 3, 14), 60),
        };
    }
}
