using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// Builds the art-only v04 revision from the saved v03 room.
public static partial class HallOfFacesArtCandidateV04
{
    const string Job = "bc218f2025874358868c648f4d51414c";
    const string Version = "v04";
    const string Drafts = "Assets/_Game/Rooms/StudioDrafts/" + Job;
    const string Source = Drafts + "/v03";
    const string Folder = Drafts + "/" + Version;
    const string Architecture = Folder + "/Architecture/";
    const string Prefab = "/Studio_Room.prefab";
    const string Definition = "/Definitions/Studio_Room_Def.asset";
    const string JobFolder = "Library/RoomStudio/" + Job;
    const string Evidence = "Docs/Hub/RoomStories/captures/hall_v04";
    const string Report = "Docs/Hub/RoomStories/sol_pass";
    const string KeeperPath = "Hall keepers/Keeper statue E -4";
    const string StillsPending = "Hall.V04.Stills";
    static readonly Vector3 EntranceEye = V(0, 1.70f, -13.60f);
    static readonly Vector3 EntranceAim = V(2, 2.40f, 0);

    public static string Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play before building the Hall.");
        EnsureFolder(Folder);
        EnsureFolder(Folder + "/Architecture");
        EnsureFolder(Folder + "/Definitions");
        if (!LoadDefinition() && !AssetDatabase.CopyAsset(Source + Definition, Folder + Definition))
            throw new IOException("Could not copy the v03 definition.");

        var root = PrefabUtility.LoadPrefabContents(Source + Prefab);
        try
        {
            var design = root.transform.Find("Studio Design");
            PolishKeeper(design);
            PolishMemorial(design);
            if (!PrefabUtility.SaveAsPrefabAsset(root, Folder + Prefab))
                throw new IOException("Could not save the v04 prefab.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        var definition = LoadDefinition();
        var serialized = new SerializedObject(definition);
        serialized.FindProperty("roomPrefab").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<GameObject>(Folder + Prefab);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssetIfDirty(definition);
        return Folder + Prefab;
    }

    static void PolishKeeper(Transform design)
    {
        var keeper = design.Find(KeeperPath);
        var sun = design.Find("Sunbeam on the gold band").GetComponent<Light>();
        sun.color = new Color(1f, .91f, .77f);
        sun.intensity = 22f;
        var bounce = design.GetComponentsInChildren<Light>(true)
            .Single(light => light.name == "Warm limestone reflection on keeper");
        bounce.color = new Color(1f, .88f, .73f);
        bounce.transform.position = V(4.93f, 3.22f, -7.02f);
        bounce.intensity = 2.9f;

        var volume = design.Find("Sunbeam shaft planes").GetComponent<MeshRenderer>();
        var daylight = new Material(volume.sharedMaterial);
        daylight.SetColor("_BaseColor", new Color(1f, .85f, .64f, .37f));
        volume.sharedMaterial = SaveAsset(daylight, "Soft daylight volume.mat");

        var band = keeper.Find("Gold wrist band");
        band.localScale = Vector3.Scale(band.localScale, V(1.16f, 1.50f, 1.16f));
        var bandRenderer = band.GetComponent<MeshRenderer>();
        var gold = new Material(bandRenderer.sharedMaterial);
        gold.SetColor("_BaseColor", new Color(.84f, .49f, .115f));
        gold.SetFloat("_Metallic", .68f);
        gold.SetFloat("_Smoothness", .39f);
        gold.EnableKeyword("_EMISSION");
        gold.SetColor("_EmissionColor", new Color(.39f, .12f, .017f));
        bandRenderer.sharedMaterial = SaveAsset(gold, "Warm gold cuff.mat");
        keeper.Find("Band glyph").GetComponent<MeshRenderer>().sharedMaterial = bandRenderer.sharedMaterial;
    }

    static void PolishMemorial(Transform design)
    {
        var masonry = design.Find("Memorial masonry");
        var portal = masonry.Find("Memorial landing and barred portal");
        var light = new GameObject("Steady warm light on the barred arch").AddComponent<Light>();
        light.transform.SetParent(portal, false);
        var eye = V(2.27f, 5.87f, 7.48f);
        light.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(V(2.75f, 6.42f, 9.25f) - eye));
        light.type = LightType.Spot;
        light.lightmapBakeType = LightmapBakeType.Realtime;
        light.shadows = LightShadows.None;
        light.color = new Color(1f, .80f, .58f);
        light.intensity = 3.8f;
        light.range = 4.45f;
        light.spotAngle = 72f;
        light.innerSpotAngle = 34f;

        var recess = masonry.Find("Memorial recess");
        var plaque = recess.Find("Empty face recess");
        Object.DestroyImmediate(plaque.Find("Recess shadow stone").gameObject);
        plaque.name = "Memorial plaque";
        var frontal = recess.Find("Memorial frontal bounce").GetComponent<Light>();
        frontal.color = new Color(1f, .93f, .82f);
        frontal.intensity = 2.5f;

        var face = design.Find("Kept face");
        face.GetComponent<MeshFilter>().sharedMesh = SaveAsset(CarveFace(), "Chipped limestone face.asset");
        var keeperStone = design.Find(KeeperPath).GetComponent<MeshRenderer>().sharedMaterial;
        var stone = new Material(keeperStone);
        stone.SetColor("_BaseColor", new Color(.53f, .53f, .51f));
        stone.SetTexture("_BaseMap", SaveAsset(WeatheredLimestone(), "Face limestone grain.asset"));
        stone.SetTexture("_BumpMap", null);
        stone.DisableKeyword("_NORMALMAP");
        stone.SetFloat("_Smoothness", .13f);
        face.GetComponent<MeshRenderer>().sharedMaterial = SaveAsset(stone, "Weathered face limestone.mat");
        var faceLight = face.Find("Kept face light").GetComponent<Light>();
        faceLight.transform.SetParent(recess, true);
        faceLight.color = new Color(.92f, .96f, 1f);
        faceLight.intensity = .80f;
        var fade = new SerializedObject(face.GetComponent<IndicatorFade>());
        fade.FindProperty("lights").arraySize = 0;
        fade.ApplyModifiedPropertiesWithoutUndo();
    }

    static Mesh CarveFace()
    {
        const int spokes = 112;
        const int rings = 44;
        var points = new List<Vector3> { V(0, 0, Relief(0, 0, 0)) };
        var uv = new List<Vector2> { new Vector2(.5f, .5f) };
        var triangles = new List<int>();
        for (int ring = 1; ring <= rings; ring++)
        for (int spoke = 0; spoke < spokes; spoke++)
        {
            float angle = 2f * Mathf.PI * spoke / spokes;
            float radius = (float)ring / rings;
            float x = radius * Mathf.Cos(angle);
            float y = radius * Mathf.Sin(angle);
            float width = .252f * Mathf.Lerp(.71f, 1.04f, Mathf.InverseLerp(-.98f, .52f, y));
            // Cut through both the front and back rim on the temple side.
            float chip = Mathf.Max(0f, 1f - Mathf.Abs(Mathf.DeltaAngle(-31, angle * Mathf.Rad2Deg)) / 18f);
            float cut = .068f * Mathf.Pow(chip, .72f) * Mathf.InverseLerp(.57f, 1f, radius);
            float edge = .0027f * Mathf.Pow(radius, 6f) * Mathf.Sin(angle * 19f);
            float localX = x * width - cut + edge;
            float localY = y * .313f + cut * .34f;
            points.Add(V(localX, localY, Relief(x, y, radius) - cut * .32f));
            uv.Add(new Vector2(localX / .54f + .5f, localY / .65f + .5f));
            int current = 1 + (ring - 1) * spokes + spoke;
            int next = 1 + (ring - 1) * spokes + (spoke + 1) % spokes;
            if (ring == 1)
                triangles.AddRange(new[] { 0, current, next });
            else
                triangles.AddRange(new[] { current - spokes, current, next, current - spokes, next, next - spokes });
        }

        int rim = 1 + (rings - 1) * spokes;
        int rear = points.Count;
        for (int i = 0; i < spokes; i++)
        {
            var front = points[rim + i];
            points.Add(V(front.x * .96f, front.y * .97f, -.028f));
            uv.Add(uv[rim + i]);
        }
        int backCenter = points.Count;
        points.Add(V(0, 0, -.029f));
        uv.Add(new Vector2(.5f, .5f));
        for (int i = 0; i < spokes; i++)
        {
            int j = (i + 1) % spokes;
            triangles.AddRange(new[] { rim + i, rear + i, rear + j, rim + i, rear + j, rim + j, backCenter, rear + j, rear + i });
        }
        var mesh = new Mesh();
        mesh.SetVertices(points);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static float Relief(float x, float y, float radius)
    {
        float side = Mathf.Abs(x);
        float body = .046f * Mathf.Sqrt(Mathf.Max(0f, 1f - radius * radius)) + .024f;
        float brow = .064f * Rise(side, y, .29f, .33f - side * .13f, .29f, .091f);
        float eyes = -.030f * Rise(side, y, .35f, .112f, .205f, .103f);
        float lids = .018f * Rise(side, y, .34f, .094f + side * .043f, .197f, .040f)
            - .011f * Rise(side, y, .34f, .071f + side * .043f, .171f, .015f);
        float cheek = .051f * Rise(side, y, .475f, -.105f + side * .15f, .197f, .158f)
            - .027f * Rise(side, y, .55f, -.31f, .192f, .118f);
        float bridge = .087f * Rise(x, y, 0, .085f, .110f, .25f);
        float nose = .110f * Rise(x, y, -.012f, -.153f, .128f, .111f)
            + .046f * Rise(side, y, .124f, -.216f, .072f, .070f)
            - .027f * Rise(side, y, .102f, -.253f, .043f, .028f);
        float mouth = .037f * Rise(side, y, .087f, -.388f, .175f, .062f)
            + .032f * Rise(x, y, 0, -.494f, .213f, .065f)
            - .024f * Rise(x, y, 0, -.444f - side * .067f, .245f, .022f);
        float chin = .038f * Rise(x, y, 0, -.703f, .247f, .121f);
        float pit = Mathf.PerlinNoise(x * 43f + 48.7f, y * 48f + 37.9f);
        float texture = (pit - .50f) * .007f;
        return body + (brow + eyes + lids + cheek + bridge + nose + mouth + chin) *
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, .73f, radius)) + texture;
    }

    static float Rise(float x, float y, float centerX, float centerY, float width, float height)
    {
        float u = (x - centerX) / width;
        float v = (y - centerY) / height;
        return Mathf.Exp(-u * u - v * v);
    }

    static Texture2D WeatheredLimestone()
    {
        const int size = 384;
        var texture = new Texture2D(size, size, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float broad = Mathf.PerlinNoise(x * .016f + 71.3f, y * .015f + 21.8f);
            float grain = Mathf.PerlinNoise(x * .103f + 23.7f, y * .121f + 15.6f);
            float pores = Mathf.PerlinNoise(x * .48f + 13.5f, y * .51f + 36.6f);
            float value = 209 + (broad - .5f) * 65f + (grain - .5f) * 49f
                - Mathf.InverseLerp(.58f, .93f, pores) * 55f;
            byte grey = (byte)Mathf.Clamp(Mathf.RoundToInt(value), 0, 255);
            pixels[y * size + x] = new Color32(grey, grey, (byte)(grey - 3), 255);
        }
        texture.SetPixels32(pixels);
        texture.Apply(true);
        return texture;
    }

    static T SaveAsset<T>(T data, string name) where T : Object
    {
        string path = Architecture + name;
        data.name = Path.GetFileNameWithoutExtension(name);
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing)
        {
            EditorUtility.CopySerialized(data, existing);
            AssetDatabase.SaveAssetIfDirty(existing);
            Object.DestroyImmediate(data);
            return existing;
        }
        AssetDatabase.CreateAsset(data, path);
        return data;
    }

    static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        int slash = folder.LastIndexOf('/');
        EnsureFolder(folder.Substring(0, slash));
        AssetDatabase.CreateFolder(folder.Substring(0, slash), folder.Substring(slash + 1));
    }

    static RoomDefinition LoadDefinition() => AssetDatabase.LoadAssetAtPath<RoomDefinition>(Folder + Definition);
    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    static void ArmLook()
    {
        HallOfFacesCandidate.ArmLook();
        var sharedLook = RoomStudioPlayTest.SceneSetup;
        RoomStudioPlayTest.SceneSetup = room =>
        {
            sharedLook(room);
            RenderSettings.ambientLight = new Color(.43f, .44f, .45f);
            var stone = AssetDatabase.LoadAssetAtPath<Material>(Drafts + "/v02/Architecture/Hall coursed sandstone.mat");
            foreach (var backdrop in room.transform.Cast<Transform>().Where(t => t.name.StartsWith("Studio socket backdrop")))
            foreach (var renderer in backdrop.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterial = stone;
        };
    }

    public static void CaptureStills()
    {
        ArmLook();
        SessionState.SetBool(StillsPending, true);
        RoomStudioPlayTest.Start(LoadDefinition(), Job, Version);
    }

    [InitializeOnLoadMethod]
    static void RegisterStills()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(StillsPending, false)) return;
            SessionState.EraseBool(StillsPending);
            EditorApplication.delayCall += SavePlayStills;
        };
    }

    static void SavePlayStills()
    {
        var camera = new GameObject("Hall v04 stills").AddComponent<Camera>();
        camera.CopyFrom(Camera.main);
        camera.enabled = false;
        var player = Object.FindAnyObjectByType<PlayerController>();
        foreach (var renderer in player.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
        var design = GameObject.Find("Studio Design").transform;
        var actions = design.GetComponentsInChildren<TempleRoomAction>().ToDictionary(action => action.name);
        var notes = new List<string>();
        Directory.CreateDirectory(Evidence);
        var views = new[]
        {
            (name: "entrance", eye: EntranceEye, aim: EntranceAim, fov: 62f, action: ""),
            (name: "face_closeup", eye: V(2.29f, 5.23f, 11.03f), aim: V(3.23f, 4.60f, 12.51f), fov: 51f, action: "Lift the urn lid"),
            (name: "plaque", eye: V(2.29f, 5.23f, 11.03f), aim: V(3.23f, 5.43f, 14.22f), fov: 38f, action: "")
        };
        int index = 0;
        double wait = EditorApplication.timeSinceStartup + .35;
        EditorApplication.update += Next;

        void Next()
        {
            if (EditorApplication.timeSinceStartup < wait) return;
            try
            {
                if (!EditorApplication.isPlaying) throw new InvalidOperationException("Play stopped before the stills completed.");
                if (index == views.Length) { Finish("PASS captured all stills in Play."); return; }
                var view = views[index];
                if (view.action != "" && !actions[view.action].Resolved)
                {
                    actions["Touch the gold band"].Interact();
                    actions[view.action].Interact();
                    if (!actions[view.action].Resolved) throw new InvalidOperationException("Reveal action failed.");
                    wait = EditorApplication.timeSinceStartup + 1.3;
                    return;
                }
                camera.transform.SetPositionAndRotation(view.eye, Quaternion.LookRotation(view.aim - view.eye));
                camera.fieldOfView = view.fov;
                Render(camera, Evidence + "/" + view.name + ".png");
                if (index == 0) SaveEntranceMask(camera, design);
                notes.Add(FormattableString.Invariant($"{view.name}, eye {view.eye:F2}, aim {view.aim:F2}, vertical FOV {view.fov}"));
                index++;
            }
            catch (Exception error) { Finish("FAIL " + error.Message); }
        }

        void Finish(string outcome)
        {
            notes.Add(outcome);
            File.WriteAllLines(Report + "/hall_v04_capture.log", notes);
            EditorApplication.update -= Next;
            EditorApplication.ExitPlaymode();
        }
    }

    static void SaveEntranceMask(Camera camera, Transform design)
    {
        var featured = design.Find(KeeperPath);
        var otherKeepers = featured.parent.Cast<Transform>().Where(t => t != featured && t.name.StartsWith("Keeper statue")).ToArray();
        var cuff = new[] { featured.Find("Gold wrist band"), featured.Find("Band glyph"), featured.Find("Band inlay plate") };
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        var swatches = new[] { Color.black, Color.red, Color.green, Color.blue }
            .Select(color => new Material(shader) { color = color }).ToArray();
        var renderers = Object.FindObjectsByType<Renderer>();
        var old = renderers.Select(renderer => (renderer, renderer.sharedMaterials, renderer.enabled)).ToArray();
        try
        {
            foreach (var (renderer, materials, _) in old)
            {
                if (materials.Any(material => material && material.renderQueue >= 3000))
                { renderer.enabled = false; continue; }
                Transform item = renderer.transform;
                int group = cuff.Any(item.IsChildOf) ? 3 : item.IsChildOf(featured) ? 1 :
                    otherKeepers.Any(item.IsChildOf) ? 2 : 0;
                renderer.sharedMaterials = materials.Select(_ => swatches[group]).ToArray();
            }
            Render(camera, Report + "/hall_v04_entrance_mask.png");
        }
        finally
        {
            foreach (var (renderer, materials, enabled) in old)
            {
                renderer.sharedMaterials = materials;
                renderer.enabled = enabled;
            }
            foreach (var material in swatches) Object.Destroy(material);
        }
    }

    static void Render(Camera camera, string path)
    {
        var target = RenderTexture.GetTemporary(1280, 720, 24);
        var previous = RenderTexture.active;
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(image);
        }
    }
}
