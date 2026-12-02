using System;
using System.IO;
using System.Linq;
using Shirel.EchoRealms;
using Shirel.EchoRealms.Baking;
using Shirel.EchoRealms.Geometry;
using Shirel.EchoRealms.Validation;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

internal static class RoomStudioCapabilities
{
    internal static readonly string[] Labels =
    {
        "Use room default", "Traditional architectural", "Outdoor illusion (Echo)", "Natural cavern",
        "Environmental/biome", "Hybrid architectural+natural", "Custom experimental"
    };

    internal enum ValidationMode { Automatic, Architectural, Echo }

    internal static RoomStudioKind DrawKind(RoomStudioKind value) =>
        (RoomStudioKind)EditorGUILayout.Popup("Room kind", (int)value, Labels);

    internal static RoomStudioKind KindOf(GameObject prefab)
    {
        var saved = RoomStudioAuthoring.Read(prefab);
        if (saved) return saved.kind;
        return EchoValidation.IsEcho(prefab) ? RoomStudioKind.OutdoorIllusion : RoomStudioKind.Traditional;
    }

    internal static bool UsesEcho(RoomStudioKind kind) => kind is RoomStudioKind.OutdoorIllusion
        or RoomStudioKind.NaturalCavern or RoomStudioKind.EnvironmentalBiome or RoomStudioKind.Hybrid;

    internal static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!asset) throw new IOException($"Expected {typeof(T).Name} at '{path}'.");
        return asset;
    }

    internal static EchoRealmProfile ResolveProfile(EchoRealmProfile profile, RoomStudioLayerSet.Layer[] layers)
    {
        foreach (var layer in layers.Where(layer => layer.capability == RoomStudioLayerSet.Capability.SkyBackdrop))
        {
            if (layer.replace || layer.cameraProfile) profile = layer.cameraProfile;
        }
        return profile;
    }

    internal static EchoRealmProfile Bind(GameObject room, EchoRealmProfile profile, bool echo, Bounds volume,
        bool? ownsLights, string folder, string stem = "Studio")
    {
        var binding = room.GetComponent<EchoRealmRoom>();
        if (!echo && !profile)
        {
            if (binding) Object.DestroyImmediate(binding);
            return null;
        }
        if (!profile)
        {
            string path = folder + "/" + stem + "CameraProfile.asset";
            profile = AssetDatabase.LoadAssetAtPath<EchoRealmProfile>(path);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<EchoRealmProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
        }
        if (!binding) binding = room.AddComponent<EchoRealmRoom>();
        var settings = new SerializedObject(binding);
        settings.FindProperty("profile").objectReferenceValue = profile;
        settings.FindProperty("cameraVolume").boundsValue = volume;
        if (ownsLights.HasValue) settings.FindProperty("ownsRoomLights").boolValue = ownsLights.Value;
        settings.ApplyModifiedPropertiesWithoutUndo();
        return profile;
    }

    internal static void Save(RoomStudioKind kind, RoomStudioLayerSet[] sets,
        EchoRealmProfile profile, bool echo, string prefab)
    {
        string path = RoomStudioAuthoring.PathFor(prefab);
        var settings = AssetDatabase.LoadAssetAtPath<RoomStudioAuthoring>(path);
        if (!settings && kind == RoomStudioKind.Traditional && !echo && !profile && sets.Length == 0) return;
        if (!settings)
        {
            settings = ScriptableObject.CreateInstance<RoomStudioAuthoring>();
            AssetDatabase.CreateAsset(settings, path);
        }
        settings.kind = kind;
        settings.layerSets = sets;
        settings.profile = profile;
        settings.echoValidation = echo;
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssetIfDirty(settings);
    }

    internal static void SetEnvelope(SerializedObject definition, Bounds bounds)
    {
        if (!float.IsFinite(bounds.size.x + bounds.size.y + bounds.size.z + bounds.center.sqrMagnitude) ||
            bounds.size.x <= 0 || bounds.size.y <= 0 || bounds.size.z <= 0)
            throw new ArgumentException("The Echo placement envelope needs finite, ordered min and max corners.");
        definition.FindProperty("usePlacementFootprint").boolValue = true;
        definition.FindProperty("placementFootprint").boundsValue = bounds;
    }

    internal static Bounds DefaultEnvelope(float width, float depth, float height) =>
        new(new Vector3(0, (height - .3f) * .5f, 0), new Vector3(width, height + .9f, depth));

    internal static EchoBakePlan ComposeBake(EchoBakePlan source, RoomStudioLayerSet.Layer[] layers, string folder)
    {
        var inputs = layers.Where(layer => layer.bakeInput || layer.replace &&
            (int)layer.capability <= (int)RoomStudioLayerSet.Capability.RockCliff).ToArray();
        if (inputs.Length == 0) return source;
        var plan = source ? Object.Instantiate(source) : ScriptableObject.CreateInstance<EchoBakePlan>();
        foreach (var layer in inputs)
        {
            var input = layer.bakeInput;
            switch (layer.capability)
            {
                case RoomStudioLayerSet.Capability.Ground:
                    if (!input) throw new ArgumentException("A ground override needs a bake input.");
                    plan.seed = input.seed;
                    plan.size = input.size;
                    plan.sampleSpacing = input.sampleSpacing;
                    plan.quadsPerTile = input.quadsPerTile;
                    plan.heightSource = input.heightSource;
                    plan.elevation = input.elevation;
                    plan.groundMaterial = input.groundMaterial;
                    plan.bankMaterial = input.bankMaterial;
                    break;
                case RoomStudioLayerSet.Capability.Paths:
                    plan.paths = Merge(plan.paths, input ? input.paths : null, layer.replace);
                    if (input) plan.pathMaterial = input.pathMaterial;
                    break;
                case RoomStudioLayerSet.Capability.Water:
                    plan.waters = Merge(plan.waters, input ? input.waters : null, layer.replace);
                    break;
                case RoomStudioLayerSet.Capability.Scatter:
                    plan.scatter = Merge(plan.scatter, input ? input.scatter : null, layer.replace);
                    if (input)
                    {
                        plan.scatterMask = input.scatterMask;
                        plan.keepOuts = Merge(plan.keepOuts, input.keepOuts, layer.replace);
                    }
                    break;
                case RoomStudioLayerSet.Capability.RockCliff:
                    plan.fitted = Merge(plan.fitted, input ? input.fitted : null, layer.replace);
                    break;
                default: throw new ArgumentException("This layer takes an authored prefab, rather than a terrain bake input.");
            }
        }
        if (!plan.groundMaterial) throw new ArgumentException("A composed bake needs a Ground material.");
        AssetDatabase.CreateAsset(plan, folder + "/StudioBakePlan.asset");
        return plan;
    }

    private static T[] Merge<T>(T[] previous, T[] next, bool replace)
    {
        next ??= Array.Empty<T>();
        return replace ? next : (previous ?? Array.Empty<T>()).Concat(next).ToArray();
    }

    internal static GameObject Bake(EchoBakePlan plan, string folder)
    {
        if (!plan) return null;
        return EchoBaker.BakeToPrefab(plan, folder + "/Bake");
    }

    internal static void InstallBake(GameObject root, GameObject prefab, Vector3 offset, string[] hide,
        RoomStudioTools.WaterOrigin[] origins, RoomStudioTools.Envelope[] clearance)
    {
        if (!prefab) return;
        if (root.transform.Find("BakedTerrain") is Transform prior) Object.DestroyImmediate(prior.gameObject);
        var baked = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
        baked.transform.localPosition = offset;
        if (origins?.Length > 0 || clearance?.Length > 0)
            PrefabUtility.UnpackPrefabInstance(baked, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
        foreach (string path in hide ?? Array.Empty<string>())
        {
            var part = baked.transform.Find(path);
            if (!part || !path.StartsWith("Fitted geometry/", StringComparison.Ordinal))
                throw new ArgumentException("Use an existing fitted piece path within BakedTerrain: " + path);
            part.gameObject.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(part.gameObject);
        }
        if (clearance?.Length > 0)
        {
            var boxes = clearance.Select(region => region.Bounds).ToArray();
            var cells = baked.transform.Cast<Transform>().Where(child =>
                child.name.StartsWith("Scatter_", StringComparison.Ordinal));
            foreach (var cell in cells)
            foreach (Transform rule in cell)
            foreach (Transform prop in rule)
            {
                if (!boxes.Any(box => box.Contains(root.transform.InverseTransformPoint(prop.position)))) continue;
                prop.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(prop.gameObject);
            }
        }
        if (origins?.Length > 0)
        {
            var water = baked.transform.Find("Fitted water");
            foreach (var origin in origins)
            {
                var mesh = water.Find(origin.mesh);
                if (!mesh || !mesh.TryGetComponent<MeshFilter>(out _))
                    throw new ArgumentException("Unknown baked water mesh: " + origin.mesh);
                var anchor = Child(water, mesh.name + " crossing");
                anchor.position = root.transform.TransformPoint(origin.point);
                mesh.SetParent(anchor, true);
            }
        }
    }

    internal static void InstallLayers(GameObject room, RoomStudioLayerSet.Layer[] layers)
    {
        if (room.transform.Find("Studio Layers") is Transform previous) Object.DestroyImmediate(previous.gameObject);
        var prefabs = layers.Where(layer => layer.prefab).GroupBy(layer => layer.capability).ToArray();
        if (prefabs.Length == 0) return;
        var group = Child(room.transform, "Studio Layers");
        foreach (var capability in prefabs)
        {
            var parent = Child(group, capability.Key.ToString());
            foreach (var layer in capability)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(layer.prefab, parent);
                instance.transform.SetLocalPositionAndRotation(layer.position, Quaternion.Euler(layer.rotation));
            }
        }
    }

    private static Transform Child(Transform parent, string name)
    {
        var child = new GameObject(name);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(child, parent.gameObject.scene);
        child.transform.SetParent(parent, false);
        return child.transform;
    }

    internal static void ApplyPreviewSky(Camera camera, GameObject room, Vector3 eye)
    {
        if (!room.TryGetComponent<EchoRealmRoom>(out var binding) || !binding.Profile) return;
        var sky = camera.GetComponent<Skybox>();
        if (!sky) sky = camera.gameObject.AddComponent<Skybox>();
        var volume = new SerializedObject(binding).FindProperty("cameraVolume").boundsValue;
        sky.material = binding.Profile.CameraSky;
        sky.enabled = sky.material && volume.Contains(room.transform.InverseTransformPoint(eye));
        camera.clearFlags = sky.enabled ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
    }

    internal static FloorConfig MakePool(RoomDefinition room)
    {
        var source = Load<FloorConfig>("Assets/_Game/Levels/Level01_FloorConfig.asset");
        var config = Object.Instantiate(source);
        var settings = new SerializedObject(config);
        var pool = settings.FindProperty("roomPool");
        pool.arraySize = 1;
        pool.GetArrayElementAtIndex(0).objectReferenceValue = room;
        settings.FindProperty("mainPathLength").intValue = 1;
        settings.FindProperty("branchChance").floatValue = 0;
        settings.FindProperty("overlapMargin").floatValue = 0;
        settings.ApplyModifiedPropertiesWithoutUndo();
        return config;
    }

    internal static string PoolPath(GameObject room) =>
        Path.GetDirectoryName(AssetDatabase.GetAssetPath(room)) + "/Studio_Test_Pool.asset";

    internal static EchoCheck SealedSkyline(EchoRoomProbe room, string output)
    {
        // Model the generator's sealed-aperture state for this view-only probe.
        // V9 checks the actual generated connectors and seals separately.
        var seals = Child(room.Room.transform, "Studio skyline aperture seals");
        try
        {
            foreach (var socket in room.Sockets)
            {
                var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(panel, room.Room.scene);
                panel.transform.SetParent(seals, true);
                panel.transform.SetPositionAndRotation(socket.WorldPosition - socket.WorldDirection * .10f +
                    Vector3.up * 2f, Quaternion.LookRotation(socket.WorldDirection));
                panel.transform.localScale = new Vector3(3.01f, 4.01f, .20f);
                Object.DestroyImmediate(panel.GetComponent<BoxCollider>());
            }
            return EchoValidation.Skyline(room, output);
        }
        finally { Object.DestroyImmediate(seals.gameObject); }
    }
}
