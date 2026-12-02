using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Shirel.EchoRealms;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class EchoFixture
{
    internal const string Draft = EchoPlacementSweep.Draft;
    internal const string ScenePath = Draft + "/EchoIsolation.unity";
    static readonly int[] EnvelopeSizes = {80, 95};
    const string Restore = "Shirel.Echo.B1.PreviousPlayScene";
    const string Armed = "Shirel.Echo.B1.Armed";

    static EchoFixture()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (!SessionState.GetBool(Armed, false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
                EchoPlayEvidence.Begin();
            if (state == PlayModeStateChange.EnteredEditMode)
                RestoreStartScene();
        };
    }

    public static void RestoreStartScene()
    {
        if (!SessionState.GetBool(Armed, false)) return;
        var previous = SessionState.GetString(Restore, "");
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
        SessionState.EraseBool(Armed);
        SessionState.EraseString(Restore);
    }

    [MenuItem("Tools/Reliquary/Echo B1/Arm fixture for Play")]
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

    [MenuItem("Tools/Reliquary/Echo B1/Build isolation drafts")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Build in Edit mode.");
        if (!AssetDatabase.IsValidFolder(Draft))
            AssetDatabase.CreateFolder("Assets/_Game/Rooms/StudioDrafts", "EchoIsolation");
        var profile = Asset<EchoRealmProfile>("CoolLook");
        var alternate = Asset<EchoRealmProfile>("WarmLook");
        var skyline = Sky("CoolProjection", new Color(.28f,.46f,.58f), new Color(.55f,.60f,.59f), false);
        var warm = Sky("WarmProjection", new Color(.57f,.34f,.23f), new Color(.64f,.52f,.40f), false);
        Set(profile, edit => edit.FindProperty("cameraSky").objectReferenceValue =
            Sky("CoolCameraSky", skyline.GetColor("_Zenith"), skyline.GetColor("_Horizon"), true));
        Set(alternate, edit => edit.FindProperty("cameraSky").objectReferenceValue =
            Sky("WarmCameraSky", warm.GetColor("_Zenith"), warm.GetColor("_Horizon"), true));

        var stone = Material("CollarStone", "Universal Render Pipeline/Lit");
        stone.SetColor("_BaseColor", new Color(.52f,.51f,.46f));
        stone.SetFloat("_Smoothness", .14f);
        EditorUtility.SetDirty(stone);
        var stock = Material("StockWaterControl", "Universal Render Pipeline/Lit");
        stock.SetColor("_BaseColor", new Color(.36f,.42f,.44f));
        stock.SetFloat("_Smoothness", .83f);
        stock.SetFloat("_Metallic", .29f);
        EditorUtility.SetDirty(stock);
        var catchRoof = Material("RoofWitness", "Universal Render Pipeline/Unlit");
        catchRoof.SetColor("_BaseColor", new Color(1f, .05f, .74f));
        EditorUtility.SetDirty(catchRoof);
        var ground = Swatch("GreyboxGround", new Color(.42f,.44f,.38f), skyline, 0f);
        var hills = Swatch("GreyboxRidges", new Color(.34f,.37f,.33f), skyline, 0f);
        var backing = Swatch("PhysicalBacking", new Color(.52f,.51f,.46f), skyline, 0f);
        backing.SetFloat("_HazeDensity", 0);
        EditorUtility.SetDirty(backing);
        var water = Swatch("CoolWaterSwatch", new Color(.31f,.42f,.45f), skyline, .53f);
        Swatch("WarmWaterSwatch", new Color(.46f,.33f,.21f), warm, .53f);

        Scene prior = SceneManager.GetActiveScene();
        Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(temp);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.57f, .55f, .52f);
            RenderSettings.fog = false;
            RenderSettings.skybox = Sky("NeutralSceneSky", new Color(.35f,.34f,.33f), new Color(.49f,.47f,.44f), true);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            var fill = new GameObject("Neutral fixture key").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = .62f;
            fill.transform.rotation = Quaternion.Euler(49, 37, 0);

            foreach (int size in EnvelopeSizes)
                BuildEnvelope(size, profile, skyline, stone, ground, hills, water, backing);
            if (!EditorSceneManager.SaveScene(temp, ScenePath))
                throw new InvalidOperationException("Could not save Echo isolation fixture.");
            foreach (string guid in AssetDatabase.FindAssets("t:Material t:EchoRealmProfile t:Cubemap t:RoomDefinition", new[] {Draft}))
                AssetDatabase.SaveAssetIfDirty(new GUID(guid));
        }
        finally
        {
            EditorSceneManager.CloseScene(temp, true);
            if (prior.IsValid() && prior.isLoaded) SceneManager.SetActiveScene(prior);
        }
    }

    public static void CheckShell()
    {
        var csv = new StringBuilder("size,object,enabled,trigger,tag,inside_footprint,min_x,min_y,min_z,max_x,max_y,max_z\n");
        foreach (int size in EnvelopeSizes)
        {
            var definition = AssetDatabase.LoadAssetAtPath<RoomDefinition>($"{Draft}/Echo{size}.asset");
            if (!definition || !definition.TryGetPlacementFootprint(out Bounds limits))
                throw new InvalidOperationException($"Echo {size} has no authored footprint.");
            limits.Expand(.002f);
            var prefab = definition.RoomPrefab;
            foreach (var box in prefab.GetComponentsInChildren<BoxCollider>(true))
            {
                var toRoot = prefab.transform.worldToLocalMatrix * box.transform.localToWorldMatrix;
                var bound = new Bounds(toRoot.MultiplyPoint3x4(box.center + box.size*.5f), Vector3.zero);
                for (int i = 0; i < 8; i++)
                {
                    var sign = new Vector3((i&1)==0 ? -1 : 1, (i&2)==0 ? -1 : 1, (i&4)==0 ? -1 : 1);
                    bound.Encapsulate(toRoot.MultiplyPoint3x4(box.center + Vector3.Scale(box.size*.5f, sign)));
                }
                Vector3 a = bound.min, b = bound.max;
                bool contained = limits.Contains(a) && limits.Contains(b);
                csv.AppendLine(FormattableString.Invariant($"{size},{box.name},{box.enabled},{box.isTrigger},{box.tag},{contained},{a.x:F4},{a.y:F4},{a.z:F4},{b.x:F4},{b.y:F4},{b.z:F4}"));
            }
        }
        Directory.CreateDirectory(EchoPlacementSweep.Evidence);
        File.WriteAllText($"{EchoPlacementSweep.Evidence}/physical_shell.csv", csv.ToString());
    }

    static void BuildEnvelope(int size, EchoRealmProfile profile, Material sky, Material stone,
        Material ground, Material hills, Material water, Material backing)
    {
        float half = size * .5f;
        const float roof = 26;
        const float underfloor = 3;
        const float shell = .5f;
        var root = new GameObject("Echo" + size);
        try
        {
            var room = root.AddComponent<EchoRealmRoom>();
            Set(room, edit =>
            {
                edit.FindProperty("profile").objectReferenceValue = profile;
                edit.FindProperty("ownsRoomLights").boolValue = true;
                edit.FindProperty("cameraVolume").boundsValue = new Bounds(new Vector3(0, 12.9f, 0),
                    new Vector3(size - .1f, 26, size - 13));
            });
            Block(root.transform, "Floor", new Vector3(0,-underfloor*.5f,0), new Vector3(size,underfloor,size), ground);
            // Theme.Apply paints the reserved Floor object. Keep its detectable dimensions and put the Echo surface above it.
            Block(root.transform, "Echo surface", new Vector3(0,-.038f,0), new Vector3(size-.02f,.10f,size-.02f), ground, false);
            Block(root.transform, "Physical roof", new Vector3(0, roof-.25f, 0), new Vector3(size,.5f,size), backing);
            Block(root.transform, "Sky cap", new Vector3(0, roof-.53f, 0), new Vector3(size-.95f,.025f,size-.95f), sky, false);
            foreach (int side in new[] { -1, 1 })
            {
                float sideMid = side * (half - shell*.5f);
                Block(root.transform, "Solid side", new Vector3(sideMid, roof*.5f, 0), new Vector3(shell,roof,size), backing);
                Block(root.transform, "Sky side", new Vector3(side*(half-.53f), (8+roof)*.5f, 0), new Vector3(.025f,roof-8,size-1.03f), sky, false);
                float pierWidth = (size - 3 - 2*shell)*.5f;
                foreach (int hand in new[] { -1, 1 })
                    Block(root.transform, "End pier", new Vector3(hand*(1.5f+pierWidth*.5f),roof*.5f,sideMid),
                        new Vector3(pierWidth,roof,shell), backing);
                Block(root.transform, "Door header", new Vector3(0,(4+roof)*.5f,sideMid), new Vector3(3,roof-4,shell), backing);
                Block(root.transform, "Sky end", new Vector3(0,(8+roof)*.5f,side*(half-.53f)), new Vector3(size-1.03f,roof-8,.025f), sky, false);

                var socket = new GameObject(side == 1 ? "North Socket" : "South Socket");
                socket.transform.SetParent(root.transform, false);
                socket.transform.localPosition = new Vector3(0,0,side*half);
                socket.transform.localRotation = Quaternion.Euler(0, side == 1 ? 0 : 180, 0);
                socket.AddComponent<ConnectionSocket>().SetWallSide(side == 1 ? ConnectionSocket.WallSide.North : ConnectionSocket.WallSide.South);
                float z = side*(half-3.1f);
                foreach (int hand in new[] { -1, 1 })
                    Block(root.transform, "Collar cheek", new Vector3(hand*1.72f,2,z), new Vector3(.34f,4.0f,5.15f), stone);
                Block(root.transform, "Collar soffit", new Vector3(0,4.18f,z), new Vector3(3.78f,.36f,5.15f), stone);
                Block(root.transform, "Collar turn baffle", new Vector3(0,2.25f,side*(half-7.5f)), new Vector3(5.35f,4.5f,.55f), stone);
            }

            // Continuous, roughly 24-degree grade to a 5.5 m deck; all collision surfaces remain inside the envelope.
            Block(root.transform, "Overlook deck", new Vector3(-17,5.2f,2), new Vector3(8,.6f,11), hills);
            var ramp = Block(root.transform, "Overlook ramp", new Vector3(-6.55f,2.48f,2), new Vector3(14,.55f,5), hills);
            ramp.transform.localRotation = Quaternion.Euler(0,0,-23.1f);
            for (int i = 0; i < 7; i++)
            {
                float x = 25.5f + (i % 3) * 2.45f;
                float z = -27.5f + i*8.3f;
                float height = 3.6f + (i*3%5)*1.1f;
                var ridge = Block(root.transform, "Perimeter mass " + i, new Vector3(x,height*.32f,z), new Vector3(7,height,10), hills);
                ridge.transform.localRotation = Quaternion.Euler(0, i*9 - 18, (i%2 == 0 ? 1 : -1)*11);
            }
            Block(root.transform, "Echo water swatch", new Vector3(6,.12f,11), new Vector3(9,.24f,6), water, false);
            var light = new GameObject("Bounded character fill").AddComponent<Light>();
            light.transform.SetParent(root.transform, false);
            light.transform.localPosition = new Vector3(4,3,11);
            light.type = LightType.Point;
            light.range = 6;
            light.intensity = 2.2f;
            light.color = new Color(.78f,.87f,.95f);
            light.shadows = LightShadows.None;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Draft}/Echo{size}.prefab");
            if (!prefab) throw new InvalidOperationException("Envelope prefab could not be saved.");
            var def = Asset<RoomDefinition>("Echo" + size);
            Set(def, edit =>
            {
                edit.FindProperty("roomName").stringValue = "Echo " + size;
                edit.FindProperty("roomPrefab").objectReferenceValue = prefab;
                edit.FindProperty("roomWidth").floatValue = size;
                edit.FindProperty("roomHeight").floatValue = roof;
                edit.FindProperty("roomDepth").floatValue = size;
                edit.FindProperty("maxInstancesPerFloor").intValue = 1;
                edit.FindProperty("usePlacementFootprint").boolValue = true;
                edit.FindProperty("placementFootprint").boundsValue =
                    new Bounds(new Vector3(0,(roof-underfloor)*.5f,0), new Vector3(size,roof+underfloor,size));
            });
        }
        finally { Object.DestroyImmediate(root); }
    }

    internal static GameObject Block(Transform parent, string name, Vector3 position, Vector3 size, Material material, bool solid = true)
    {
        var item = GameObject.CreatePrimitive(PrimitiveType.Cube);
        item.name = name;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = position;
        item.transform.localScale = size;
        item.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (!solid)
        {
            Object.DestroyImmediate(item.GetComponent<Collider>());
            var renderer = item.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
        return item;
    }

    static Material Sky(string name, Color zenith, Color horizon, bool background)
    {
        var mat = Material(name, "Shirel/Echo/Projected Sky");
        mat.SetColor("_Zenith", zenith);
        mat.SetColor("_Horizon", horizon);
        mat.SetFloat("_Skybox", background ? 1 : 0);
        mat.SetFloat("_WriteDepth", background ? 0 : 1);
        mat.SetFloat("_Cull", background ? (float)CullMode.Off : (float)CullMode.Back);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material Swatch(string name, Color tint, Material sky, float reflection)
    {
        var result = Material(name, "Shirel/Echo/Surface Swatch");
        result.SetColor("_BaseColor", tint);
        result.SetColor("_Haze", sky.GetColor("_Horizon"));
        result.SetFloat("_Reflect", reflection);
        if (reflection > 0)
        {
            string path = $"{Draft}/{name}_Cube.asset";
            var map = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            if (!map)
            {
                map = new Cubemap(8, TextureFormat.RGBA32, false);
                AssetDatabase.CreateAsset(map, path);
            }
            for (int f = 0; f < 6; f++)
            {
                var pixels = new Color[64];
                Color tintFace = Color.Lerp(sky.GetColor("_Horizon"), sky.GetColor("_Zenith"), f == 2 ? .92f : .27f + .055f*f);
                Array.Fill(pixels, tintFace);
                map.SetPixels(pixels, (CubemapFace)f);
            }
            map.Apply();
            EditorUtility.SetDirty(map);
            result.SetTexture("_Environment", map);
        }
        EditorUtility.SetDirty(result);
        return result;
    }

    static Material Material(string name, string shader)
    {
        string path = $"{Draft}/{name}.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing) return existing;
        var source = Shader.Find(shader);
        if (!source || !source.isSupported) throw new InvalidOperationException("Unsupported fixture shader: " + shader);
        var result = new Material(source);
        AssetDatabase.CreateAsset(result, path);
        return result;
    }

    static T Asset<T>(string name) where T : ScriptableObject
    {
        string path = $"{Draft}/{name}.asset";
        var result = AssetDatabase.LoadAssetAtPath<T>(path);
        if (result) return result;
        result = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(result, path);
        return result;
    }

    internal static void Set(Object target, Action<SerializedObject> changes)
    {
        using var edit = new SerializedObject(target);
        changes(edit);
        edit.ApplyModifiedPropertiesWithoutUndo();
    }
}
