using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Shirel.EchoRealms.Geometry;
using Object = UnityEngine.Object;

namespace Shirel.EchoRealms.Baking
{
    [InitializeOnLoad]
    public static class EchoBakeFixture
    {
        internal const string Folder = "Assets/_Game/Art/Environment/EchoRealms/BakeFixture";
        internal const string ScenePath = Folder + "/BakeFixture.unity";
        internal const string Evidence = "Docs/Hub/EchoRealms/evidence/B2";
        internal const string BakedFolder = Folder + "/Baked";
        internal const string Player = "Assets/_Game/Player/PLAYER_master.prefab";
        const string Armed = "Shirel.Echo.B2.Armed";
        const string Restore = "Shirel.Echo.B2.PreviousStartScene";

        static EchoBakeFixture()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (!SessionState.GetBool(Armed, false)) return;
                if (state == PlayModeStateChange.EnteredPlayMode) EchoBakePlay.Begin();
                if (state == PlayModeStateChange.EnteredEditMode) RestoreStartScene();
            };
        }

        public static void RestoreStartScene()
        {
            if (!SessionState.GetBool(Armed, false)) return;
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(Restore, ""));
            SessionState.EraseBool(Armed);
            SessionState.EraseString(Restore);
        }

        [MenuItem("Tools/Reliquary/Echo B2/Arm fixture for Play")]
        public static void Arm()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Arm in Edit mode.");
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            if (!scene) throw new InvalidOperationException("Build the fixture first.");
            if (!SessionState.GetBool(Armed, false))
                SessionState.SetString(Restore, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool(Armed, true);
            EditorSceneManager.playModeStartScene = scene;
        }

        internal static EchoBakePlan Plan() => AssetDatabase.LoadAssetAtPath<EchoBakePlan>(Folder + "/FixturePlan.asset");

        [MenuItem("Tools/Reliquary/Echo B2/Build and verify two bakes")]
        public static void BuildFixture() => VerifyFixture(true);

        [MenuItem("Tools/Reliquary/Echo B2/Rebake and verify saved fixture inputs")]
        public static void RebakeFixture() => VerifyFixture(false);

        [MenuItem("Tools/Reliquary/Echo B2/Compare recipe and saved-input bakes")]
        public static void CompareRecipeAndSavedInputs()
        {
            BuildFixture();
            string recipe = EchoBaker.SavedHash(BakedFolder);
            RebakeFixture();
            string rebake = EchoBaker.SavedHash(BakedFolder);
            bool matches = recipe == rebake;
            File.WriteAllText($"{Evidence}/cross_rebake.csv",
                $"recipe_hash,saved_input_hash,exported_manifest_matches\n{recipe},{rebake},{matches}\n");
            if (!matches)
                throw new InvalidOperationException("[EchoB2] Recipe and saved-input manifest hashes differ.");
        }

        static void VerifyFixture(bool recreateInputs)
        {
            Directory.CreateDirectory(Evidence);
            EchoBaker.InDraft(() =>
            {
                var plan = recreateInputs ? CreatePlan() : Plan();
                if (!plan) throw new InvalidOperationException("Build the fixture inputs first.");
                if (recreateInputs) SaveImportedMaterials();
                string firstHash;
                double firstMs;
                var first = EchoBaker.Build(plan);
                try { firstHash = EchoBaker.Hash(first); firstMs = first.Milliseconds; }
                finally { EchoBaker.Release(first); }
                RecordGradeControl(plan);

                var second = EchoBaker.Build(plan);
                try
                {
                    string hash = EchoBaker.Hash(second);
                    double secondMs = second.Milliseconds;
                    var sample = second.Scatter.First();
                    var t = sample.Instance;
                    Vector3 previous = t.localPosition;
                    t.localPosition += Vector3.up * .2f;
                    string changed = EchoBaker.Hash(second);
                    EchoScatterBaker.Contacts(second, sample.Variant, t.localPosition, t.localRotation, t.localScale.x,
                        out float raisedGap, out _);
                    t.localPosition = previous;

                    EchoScatterBaker.Record(second, Evidence);
                    var timer = Stopwatch.StartNew();
                    var prefab = EchoBaker.Persist(second, BakedFolder, hash);
                    double persistMs = timer.Elapsed.TotalMilliseconds;
                    EchoBaker.RecordGeometry(second.Root, $"{Evidence}/geometry_memory.csv");
                    EchoBaker.Release(second);
                    second = null;

                    File.WriteAllText($"{Evidence}/bakes.csv", FormattableString.Invariant(
                        $"run,hash,generate_ms,persist_ms\n1,{firstHash},{firstMs:F3},\n2,{hash},{secondMs:F3},{persistMs:F3}\n"));
                    File.WriteAllText($"{Evidence}/hash_and_ground_controls.csv", FormattableString.Invariant(
                        $"bakes_match,moved_instance_hash_changes,raised_base_gap_m,raised_base_detected\n{firstHash == hash},{changed != hash},{raisedGap:F6},{raisedGap > .15f}\n"));
                    BuildScene(prefab);
                    UnityEngine.Debug.Log($"[EchoB2] Two bakes match={firstHash == hash}, {hash}.");
                }
                finally
                {
                    if (second != null) EchoBaker.Release(second);
                }
            });
        }

        static void SaveImportedMaterials()
        {
            // URP may add or update a material version sub-asset during import.
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] {Folder}))
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                EditorUtility.SetDirty(material);
                AssetDatabase.SaveAssetIfDirty(new GUID(guid));
            }
        }

        static void RecordGradeControl(EchoBakePlan plan)
        {
            EchoPath path = plan.paths[0];
            float previous = path.maxSlope;
            bool rejected = false;
            const float tightenedLimit = 10f;
            float knotsGrade = new EchoLine(path.knots).MaxSlope;
            try
            {
                path.maxSlope = tightenedLimit;
                EchoBaker.Release(EchoBaker.Build(plan));
            }
            catch (InvalidOperationException ex) when (ex.Message.StartsWith("Path 0 has ", StringComparison.Ordinal))
            {
                rejected = true;
            }
            finally { path.maxSlope = previous; }

            File.WriteAllText($"{Evidence}/grade_negative_control.csv", FormattableString.Invariant(
                $"knot_grade_deg,tightened_limit_deg,actual_mesh_rejected\n{knotsGrade:F4},{tightenedLimit:F4},{rejected}\n"));
        }

        static EchoBakePlan CreatePlan()
        {
            var plan = ScriptableObject.CreateInstance<EchoBakePlan>();
            plan.name = "FixturePlan";
            plan.seed = 1201;
            plan.heightSource = Texture("HeightSource", (u, v) =>
            {
                float x = u * 80, z = v * 80;
                float Hill(float a, float b, float rx, float rz, float height) =>
                    height * Mathf.Exp(-Mathf.Pow((x - a) / rx, 2) - Mathf.Pow((z - b) / rz, 2));
                float edge = Mathf.Min(x, z, 80 - x, 80 - z);
                float y = .57f + Mathf.SmoothStep(0, 1, (edge - 2) / 5) *
                    (Hill(17, 61, 13, 12, 4.65f) + Hill(64, 59, 13, 10, 4.4f) +
                     Hill(17, 16, 11, 12, 3.1f) + Hill(66, 20, 10, 11, 3.8f) +
                     Hill(27, 24, 11, 8, 1.15f) + Hill(52, 18, 8, 12, 1.25f) +
                     (.32f * Mathf.PerlinNoise(x * .22f, z * .22f)));
                return Color.white * (y / 6f);
            });
            plan.elevation = new Vector2(0, 6);
            plan.scatterMask = Texture("ScatterMask", (u, v) =>
            {
                float a = Mathf.PerlinNoise(3 + 9 * u, 14 + 9 * v);
                float patch = Mathf.Clamp01((a - .28f) * 2.5f);
                return new Color(patch, patch, patch, 1);
            });

            plan.groundMaterial = Lit("Ground", Color.white, Texture("GroundAlbedo", (u, v) =>
            {
                float low = Mathf.PerlinNoise(2 + u*13, 23 + v*13);
                float high = Mathf.PerlinNoise(26 + u*55, 17 + v*55);
                return Color.Lerp(new Color(.37f,.41f,.25f), new Color(.65f,.63f,.41f), .68f*low + .32f*high);
            }, 256));
            plan.pathMaterial = Lit("Path", Color.white, Texture("PathAlbedo", (u, v) =>
                Color.Lerp(new Color(.53f,.36f,.225f), new Color(.76f,.59f,.39f),
                    Mathf.PerlinNoise(7 + u*83, 2 + v*83)), 256));
            plan.bankMaterial = Lit("Bank", Color.white, Texture("BankAlbedo", (u, v) =>
                Color.Lerp(new Color(.33f,.32f,.22f), new Color(.57f,.51f,.35f),
                    Mathf.PerlinNoise(9 + u*54, 2 + v*54)), 256));

            plan.paths = new[] {new EchoPath
            {
                knots = new[] {new Vector3(4,.57f,40), new Vector3(12,.57f,40), new Vector3(23,1.30f,37),
                    new Vector3(31,.66f,39), new Vector3(36,.57f,40), new Vector3(48,.57f,40),
                    new Vector3(68,.57f,40), new Vector3(76,.57f,40)},
                halfWidth = 3.05f, gradeBlend = 5, maxSlope = 25, noScatterMargin = .9f,
                collars = new[]
                {
                    new EchoSocketCollar {floor = new Vector3(4,.57f,40), yaw = 90, halfSize = new Vector2(2,2.5f), blend = 2},
                    new EchoSocketCollar {floor = new Vector3(76,.57f,40), yaw = 270, halfSize = new Vector2(2,2.5f), blend = 2}
                }
            }};

            plan.waters = new[] {new EchoWater
            {
                spline = Stream(), material = WaterMaterial(), depth = .23f, bankBlend = 2.55f,
                endBlend = 3, noScatterMargin = .70f
            }};

            var stone = Lit("Slate", new Color(.43f,.43f,.41f));
            var ochre = Lit("Sandstone", new Color(.58f,.52f,.40f));
            var grass = Lit("Herb", new Color(.46f,.55f,.29f));
            grass.SetFloat("_Cull", 0);
            EditorUtility.SetDirty(grass);
            AssetDatabase.SaveAssetIfDirty(grass);

            plan.scatter = new[]
            {
                new EchoScatterRule
                {
                    id = "stone", instancesPerSquareMetre = .0125f, maxFootError = .021f,
                    scale = new Vector2(.64f,1.15f), elevation = new Vector2(.5f,4.7f), maxSlope = 17,
                    minimumMask = .27f, clearance = .33f,
                    variants = new[] {Rock("SlateChip", stone, .53f, .42f, 19), Rock("SandstoneChip", ochre, .56f, .29f, 31)}
                },
                new EchoScatterRule
                {
                    id = "herb", instancesPerSquareMetre = .08f, maxFootError = .018f,
                    scale = new Vector2(.72f,1.36f), elevation = new Vector2(.30f,4.0f), maxSlope = 24,
                    minimumMask = .38f, clearance = .21f,
                    variants = new[] {Herb("LongHerb", grass, .75f, 61), Herb("ShortHerb", grass, .49f, 43)}
                }
            };

            plan.fitted = new[]
            {
                new EchoFittedPiece {prefab = Cave(stone, ochre), position = new Vector3(55,0,40)},
                new EchoFittedPiece {prefab = Perimeter(ochre)}
            };
            plan.keepOuts = new[] {Rect.MinMaxRect(53, 35, 70, 45), Rect.MinMaxRect(0, 0, 1.5f, 80),
                Rect.MinMaxRect(78.5f, 0, 80, 80), Rect.MinMaxRect(0, 0, 80, 1.5f), Rect.MinMaxRect(0, 78.5f, 80, 80)};
            return EchoBaker.Save(plan, Folder + "/FixturePlan.asset");
        }

        static Texture2D Texture(string name, Func<float, float, Color> sample, int size = 161)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++) pixels[z*size + x] = sample(x / (size - 1f), z / (size - 1f));
            tex.SetPixels(pixels);
            tex.Apply();
            return EchoBaker.Save(tex, $"{Folder}/{name}.asset");
        }

        static Material Lit(string name, Color color, Texture2D texture = null)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) {name = name, enableInstancing = true};
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", .20f);
            if (texture) material.SetTexture("_BaseMap", texture);
            BaseShaderGUI.SetMaterialKeywords(material, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords);
            return EchoBaker.Save(material, $"{Folder}/{name}.mat");
        }

        static Material WaterMaterial()
        {
            var source = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Tools/Water/SplineWater.mat");
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Folder + "/FixtureRiver.shader");
            var material = new Material(source) {name = "FixtureWater", shader = shader};
            material.SetColor("_BaseColor", new Color(.13f,.43f,.49f,.95f));
            material.SetColor("_FoamColor", new Color(.51f,.68f,.65f,.92f));
            material.SetFloat("_NormalStrength", .21f);
            material.SetFloat("_FlowSpeed", .34f);
            material.SetFloat("_FoamAmount", .22f);
            material.SetFloat("_Opacity", .97f);
            material.SetFloat("_ReverseFlow", 0);
            return EchoBaker.Save(material, $"{Folder}/FixtureWater.mat");
        }

        static WaterSplineData Stream()
        {
            var root = new GameObject("Stream declaration");
            var spline = root.AddComponent<WaterSplineData>();
            var knots = new[] {new Vector3(32, .03f, 5), new Vector3(34,.02f,14), new Vector3(38,.01f,24),
                new Vector3(40,0,34), new Vector3(40,-.01f,46), new Vector3(43,-.02f,56),
                new Vector3(47,-.03f,66), new Vector3(49,-.04f,75)};
            foreach (var p in knots)
                spline.AddPoint(new WaterSplinePoint(p - Vector3.up*.23f, Vector3.up, 2.2f, 2.35f, .23f));
            return SavePrefab(root, "Stream").GetComponent<WaterSplineData>();
        }

        static GameObject SavePrefab(GameObject root, string name)
        {
            try
            {
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Folder}/{name}.prefab");
                if (!prefab) throw new IOException($"Could not save {name}.");
                return prefab;
            }
            finally { Object.DestroyImmediate(root); }
        }

        static void BuildScene(GameObject prefab)
        {
            Scene scene = SceneManager.GetActiveScene();
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.name = "BakeFixture";
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.47f,.49f,.51f);
            RenderSettings.fog = false;
            RenderSettings.skybox = null;

            var sun = new GameObject("Warm afternoon key").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, .94f, .82f);
            sun.intensity = 1.12f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(49, 140, 0);
            var fill = new GameObject("Cool fixture fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(.66f,.78f,.91f);
            fill.intensity = .32f;
            fill.transform.rotation = Quaternion.Euler(23, -35, 0);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Unable to save fixture scene.");
        }

        static EchoScatterVariant Rock(string name, Material material, float radius, float height, int seed) =>
            EchoFixtureShapes.Rock(name, material, radius, height, seed, SavePrefab);

        static EchoScatterVariant Herb(string name, Material material, float height, int seed) =>
            EchoFixtureShapes.Herb(name, material, height, seed, SavePrefab);

        static GameObject Cave(Material stone, Material bands) => EchoFixtureShapes.Cave(stone, bands, SavePrefab);
        static GameObject Perimeter(Material stone) => EchoFixtureShapes.Perimeter(stone, SavePrefab);
    }
}
