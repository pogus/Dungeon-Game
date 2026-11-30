using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static partial class HallOfFacesArtCandidateV03
{
    public const string Job = "bc218f2025874358868c648f4d51414c";
    public const string Version = "v03";
    const string Draft = "Assets/_Game/Rooms/StudioDrafts/" + Job;
    const string Source = Draft + "/v02";
    const string Folder = Draft + "/" + Version;
    const string Definition = "/Definitions/Studio_Room_Def.asset";
    const string Prefab = "/Studio_Room.prefab";
    const string Pending = "HallV03.Capture";
    const string Evidence = "Docs/Hub/RoomStories/captures/hall_v03";
    const string Report = "Docs/Hub/RoomStories/sol_pass";
    const string JobFolder = "Library/RoomStudio/" + Job;
    const string KeeperPath = "Hall keepers/Keeper statue E -4";
    const float GateX = 2.75f;
    const float CasketX = 3.23f;
    const float LandingY = 3.6f;
    const float StairX = 2.40f;
    const float StartZ = .24f;
    const float EndZ = 7.94f;
    const int TreadCount = 14;
    static readonly Vector3 EntranceEye = V(0, 1.70f, -13.60f);
    static readonly Vector3 EntranceAim = V(2, 2.40f, 0);

    static HallOfFacesArtCandidateV03()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            string prefix = SessionState.GetString(Pending, "");
            if (prefix.Length == 0) return;
            SessionState.EraseString(Pending);
            EditorApplication.delayCall += () => CaptureInPlay(prefix);
        };
    }

    public static string Build(bool finish = true)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play before changing the Hall candidate.");
        EnsureFolder(Folder);
        EnsureFolder(Folder + "/Definitions");
        EnsureFolder(Folder + "/Architecture");
        if (!AssetDatabase.LoadAssetAtPath<RoomDefinition>(Folder + Definition) &&
            !AssetDatabase.CopyAsset(Source + Definition, Folder + Definition))
            throw new IOException("Could not copy the v02 definition.");

        var root = PrefabUtility.LoadPrefabContents(Source + Prefab);
        try
        {
            var design = root.transform.Find("Studio Design");
            BuildLayout(design);
            if (finish) FinishLayout(design);
            if (!PrefabUtility.SaveAsPrefabAsset(root, Folder + Prefab))
                throw new IOException("Could not save v03.");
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

    static void BuildLayout(Transform design)
    {
        var masonry = design.Find("Memorial masonry");
        var stonework = masonry.Find("Hall stonework");
        var perimeter = masonry.Find("Perimeter masonry");
        var limestone = V02Stone("Hall limestone");
        var sandstone = V02Stone("Hall coursed sandstone");
        var paving = V02Stone("Hall stone paving");
        foreach (var part in stonework.Cast<Transform>().Where(part =>
            part.name.Contains("alcove stair") || part.name.Contains("stair rail") ||
            part.name.Contains("E2 step") || part.name.Contains("alcove landing") ||
            part.name.Contains("urn alcove base")).ToArray())
            Object.DestroyImmediate(part.gameObject);
        foreach (var part in perimeter.Cast<Transform>().Where(part =>
            part.name.Contains("alcove") || part.name.Contains("stair side")).ToArray())
            Object.DestroyImmediate(part.gameObject);
        foreach (var part in design.Cast<Transform>().Where(part => part.name.StartsWith("Alcove window bar")).ToArray())
            Object.DestroyImmediate(part.gameObject);

        var stair = Group(masonry, "Memorial approach");
        float run = (EndZ - StartZ) / TreadCount;
        for (int i = 0; i < TreadCount; i++)
        {
            float surface = (i + 1) * LandingY / TreadCount;
            float z = StartZ + (i + .5f) * run;
            Box(stair, "Stone tread " + (i + 1), V(StairX, surface * .5f, z), V(1.64f, surface, run), paving);
            Box(stair, "Stair parapet " + (i + 1), V(1.46f, (surface + .46f) * .5f, z),
                V(.24f, surface + .46f, run), limestone);
            if (i > 1)
                Box(stair, "East stair stringer " + (i + 1), V(3.34f, (surface + .35f) * .5f, z),
                    V(.24f, surface + .35f, run), limestone);
        }

        SlopedGuard(stair, "West stair side guard", 1.46f, limestone);
        SlopedGuard(stair, "East stair side guard", 3.34f, limestone);
        var landing = Group(masonry, "Memorial landing and barred portal");
        Box(landing, "Memorial landing", V(2.745f, 1.8f, 8.72f), V(2.33f, 3.60f, 1.56f), paving);
        Box(landing, "Landing west guard", V(1.46f, 2.10f, 8.72f), V(.24f, 4.20f, 1.56f), limestone);
        Box(landing, "Landing east guard", V(4.03f, 2.10f, 8.70f), V(.24f, 4.20f, 1.54f), limestone);
        Box(landing, "Memorial threshold", V(GateX, 1.80f, 9.70f), V(2.26f, 3.60f, .40f), paving);

        var enclosure = Group(masonry, "Memorial enclosure");
        Box(enclosure, "Chamber floor", V(4.60f, 1.80f, 12.19f), V(6.02f, 3.60f, 4.58f), paving);
        Box(enclosure, "Chamber west partition", V(1.52f, 3.75f, 12.20f), V(.22f, 7.50f, 4.62f), sandstone);
        Box(enclosure, "Portal west return", V(1.52f, 3.75f, 9.70f), V(.22f, 7.50f, .40f), sandstone);
        Box(enclosure, "Portal east return", V(5.71f, 3.75f, 9.70f), V(3.72f, 7.50f, .40f), sandstone);
        Box(enclosure, "Grille housing lintel", V(GateX, 7.22f, 9.84f), V(2.30f, .60f, .18f), sandstone);
        Box(enclosure, "Stone chamber cap", V(4.52f, 7.39f, 12.225f), V(6.00f, .22f, 4.65f), sandstone);
        var portal = Group(landing, "Memorial arch");
        portal.localPosition = V(GateX, LandingY, 9.43f);
        Arch(portal, "Grille arch", 1.12f, 2.47f, .83f, .24f, .35f, limestone, true);

        ReplaceMesh(masonry.Find("East approach gallery vault"), "Raised east gallery approach", mesh =>
        {
            var vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++)
                if (vertices[i].z > 4.90f && vertices[i].z < 9.60f) vertices[i].y += .84f;
            mesh.vertices = vertices;
        });
        masonry.Find("East memorial gallery vault").localPosition += V(0,.66f,0);
        ReplaceMesh(masonry.Find("Transverse vault ribs"), "Transverse ribs with raised memorial spring", mesh =>
        {
            var vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++)
                if (vertices[i].x > 3.52f && vertices[i].z > 10.70f && vertices[i].z < 11.30f &&
                    vertices[i].y < 6.33f) vertices[i].y += .63f;
            mesh.vertices = vertices;
        });

        var grille = design.Find("Touch the gold band motion");
        grille.localPosition += V(GateX - 6.525f, 0, 0);
        grille.localScale = V(.822f, 1, 1);
        foreach (var part in grille.Cast<Transform>())
        {
            if (part.name.StartsWith("Urn grille bar"))
            {
                part.localPosition += V(0,-.35f,0);
                part.localScale = V(part.localScale.x, 2.70f, part.localScale.z);
            }
            if (part.name == "Urn grille rail high") part.localPosition += V(0,-.39f,0);
        }
        const float shrineShift = CasketX - 5.70f;
        foreach (var part in new[] { design.Find("Urn alcove"), design.Find("Lift the urn lid motion"),
                     design.Find("Kept face") })
            part.localPosition += V(shrineShift, 0, 0);
        design.Find("Lift the urn lid").localPosition = V(3.85f,4.92f,12.115f);
        var recess = masonry.Find("Memorial recess");
        recess.Find("Recess stone backing").localPosition += V(0,0,-.095f);
        recess.localScale = V(.72f, 1, 1);
        recess.localPosition = V(CasketX - 5.70f * .72f, 0, 0);
        var keeper = design.Find(KeeperPath);
        keeper.localPosition = V(6.04f, 1.45f, -5.62f);
        keeper.localScale = Vector3.one * 1.72f;
        keeper.localRotation = Quaternion.Euler(0, 225, 0);
        var cuff = keeper.Find("Gold wrist band");
        design.Find("Touch the gold band").position = cuff.position;
        Box(masonry, "Gold keeper plinth", V(6.04f, 1.325f, -5.62f), V(2.06f, .25f, 2.04f), limestone);
        foreach (var part in masonry.Find("Arcade piers").Cast<Transform>()
                     .Where(part => part.name.StartsWith("Niche pilaster 1 -4 ")).ToArray())
            Object.DestroyImmediate(part.gameObject);
        ReplaceMesh(masonry.Find("Arcade and niche voussoirs"), "Arcades with rebuilt keeper bay", mesh =>
        {
            var vertices = mesh.vertices;
            var indices = mesh.triangles;
            var kept = new List<int>();
            for (int i = 0; i < indices.Length; i += 3)
                if (!IsOldFocalArch(vertices[indices[i]]) || !IsOldFocalArch(vertices[indices[i + 1]]) ||
                    !IsOldFocalArch(vertices[indices[i + 2]]))
                    kept.AddRange(new[] { indices[i], indices[i + 1], indices[i + 2] });
            mesh.SetTriangles(kept, 0);
        });
        masonry.Find("Arcade and niche voussoirs").name = "Arcade arches and niche voussoirs";
        var keeperNiche = Group(masonry, "Enlarged gold keeper niche");
        keeperNiche.localPosition = V(6.62f, 1.20f, -4.72f);
        keeperNiche.localRotation = Quaternion.Euler(0, 33, 0);
        Arch(keeperNiche, "Keeper canopy arch", 1.53f, 3.47f, 1.32f, .29f, .48f, limestone, true);
        design.Find("Fallen breach stones").localPosition = V(4.86f, 1.2f, -4.15f);
        var ferns = design.Cast<Transform>().Where(t => t.name == "Fern breach").ToArray();
        ferns[0].localPosition = V(7.02f, 1.2f, -7.12f);
        ferns[1].localPosition = V(7.02f, 1.2f, -2.06f);
    }

    static void SlopedGuard(Transform stair, string name, float x, Material material)
    {
        float run = EndZ - StartZ;
        float rise = LandingY - LandingY / TreadCount;
        float slope = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
        var guard = Box(stair, name, V(x, (rise * .5f) + .47f, (StartZ + EndZ) * .5f),
            V(.24f, .86f, Mathf.Sqrt(run * run + rise * rise) - .32f), material);
        guard.localRotation = Quaternion.Euler(-slope, 0, 0);
        for (int i = 3; i < TreadCount; i++)
        {
            float height = (i - 1) * LandingY / TreadCount;
            float depth = run / TreadCount;
            Box(stair, name + " foundation " + i, V(x,height*.5f,StartZ+(i+.5f)*depth), V(.24f,height,depth), material);
        }
    }
    static bool IsOldFocalArch(Vector3 point) =>
        point.x > 6.48f && point.z > -5.58f && point.z < -2.42f && point.y < 4.82f;

    static void Arch(Transform root, string name, float radius, float spring, float rise,
        float thickness, float depth, Material material, bool solid)
    {
        for (int side = -1; side <= 1; side += 2)
            Box(root, name + " jamb " + side, V(side * (radius + thickness * .5f), spring * .5f, 0),
                V(thickness, spring, depth), material, solid);
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var indices = new List<int>();
        const int count = 15;
        for (int i = 0; i < count; i++)
        {
            float a = Mathf.PI * (i + .04f) / count;
            float b = Mathf.PI * (i + .96f) / count;
            Vector3 Corner(float angle, float r, float z) =>
                V((radius + r) * Mathf.Cos(angle), spring + (rise + r) * Mathf.Sin(angle), z);
            var p = new[] { Corner(a, 0, -depth / 2), Corner(b, 0, -depth / 2),
                Corner(b, thickness, -depth / 2), Corner(a, thickness, -depth / 2),
                Corner(a, 0, depth / 2), Corner(b, 0, depth / 2),
                Corner(b, thickness, depth / 2), Corner(a, thickness, depth / 2) };
            Face(0, 3, 2, 1);
            Face(4, 5, 6, 7);
            Face(0, 1, 5, 4);
            Face(1, 2, 6, 5);
            Face(2, 3, 7, 6);
            Face(3, 0, 4, 7);
            void Face(int x, int y, int z, int w)
            {
                int start = vertices.Count;
                vertices.AddRange(new[] { p[x], p[y], p[z], p[w] });
                float u = Vector3.Distance(p[x], p[y]), v = Vector3.Distance(p[y], p[z]);
                uv.AddRange(new[] { Vector2.zero, new Vector2(u, 0), new Vector2(u, v), new Vector2(0, v) });
                indices.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }
        }
        var mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        AddMesh(root, name + " voussoirs", SaveMesh(name, mesh), material, solid);
    }

    static void ReplaceMesh(Transform target, string name, Action<Mesh> modify)
    {
        var filter = target.GetComponent<MeshFilter>();
        var mesh = Object.Instantiate(filter.sharedMesh);
        modify(mesh);
        mesh.RecalculateBounds();
        filter.sharedMesh = SaveMesh(name, mesh);
        if (target.TryGetComponent(out MeshCollider collider)) collider.sharedMesh = filter.sharedMesh;
    }

    static Mesh SaveMesh(string name, Mesh mesh)
    {
        string path = Folder + "/Architecture/" + name + ".asset";
        mesh.name = name;
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing)
        {
            EditorUtility.CopySerialized(mesh, existing);
            existing.Clear();
            existing.vertices = mesh.vertices;
            existing.uv = mesh.uv;
            existing.colors = mesh.colors;
            existing.triangles = mesh.triangles;
            existing.normals = mesh.normals;
            existing.tangents = mesh.tangents;
            existing.RecalculateBounds();
            Object.DestroyImmediate(mesh);
            AssetDatabase.SaveAssetIfDirty(existing);
            return existing;
        }
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static Transform AddMesh(Transform parent, string name, Mesh mesh, Material material, bool solid)
    {
        var part = Group(parent, name);
        part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        if (solid) part.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
        return part;
    }

    static RoomDefinition LoadDefinition() => AssetDatabase.LoadAssetAtPath<RoomDefinition>(Folder + Definition);
    static Material V02Stone(string name) => AssetDatabase.LoadAssetAtPath<Material>(Source + "/Architecture/" + name + ".mat");
    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    static Transform Group(Transform parent, string name)
    {
        var part = new GameObject(name).transform;
        part.SetParent(parent, false);
        return part;
    }

    static Transform Box(Transform parent, string name, Vector3 center, Vector3 size, Material material, bool solid = true)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = center;
        box.transform.localScale = size;
        box.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (!solid) Object.DestroyImmediate(box.GetComponent<BoxCollider>());
        return box.transform;
    }

    static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        int slash = folder.LastIndexOf('/');
        AssetDatabase.CreateFolder(folder.Substring(0, slash), folder.Substring(slash + 1));
    }

    static void ArmLook(bool neutral)
    {
        HallOfFacesCandidate.ArmLook();
        var look = RoomStudioPlayTest.SceneSetup;
        RoomStudioPlayTest.SceneSetup = room =>
        {
            look(room);
            RenderSettings.ambientLight = new Color(.43f, .44f, .45f);
            if (!neutral)
            {
                foreach (var backdrop in room.transform.Cast<Transform>().Where(t => t.name.StartsWith("Studio socket backdrop")))
                foreach (var renderer in backdrop.GetComponentsInChildren<Renderer>())
                    renderer.sharedMaterial = V02Stone("Hall coursed sandstone");
                return;
            }
            foreach (var light in room.GetComponentsInChildren<Light>(true)) light.enabled = false;
            foreach (var renderer in room.GetComponentsInChildren<Renderer>())
                if (renderer.name.Contains("shaft planes")) renderer.enabled = false;
            var key = new GameObject("Neutral layout key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = .85f;
            key.transform.rotation = Quaternion.Euler(35, 210, 0);
            foreach (float z in new[] { -10f, -4f, 2f, 8f, 12f })
            {
                var fill = new GameObject("Neutral layout fill").AddComponent<Light>();
                fill.type = LightType.Point;
                fill.intensity = 5.5f;
                fill.range = 11;
                fill.transform.position = V(1.5f, 5.7f, z);
            }
        };
    }

    public static void Capture(string prefix)
    {
        ArmLook(prefix != "B");
        SessionState.SetString(Pending, prefix);
        RoomStudioPlayTest.Start(LoadDefinition(), Job, Version);
    }

    static void CaptureInPlay(string prefix)
    {
        var log = new List<string>();
        var player = Object.FindAnyObjectByType<PlayerController>();
        var camera = new GameObject("Hall v03 evidence camera").AddComponent<Camera>();
        camera.CopyFrom(Camera.main);
        camera.enabled = false;
        foreach (var renderer in player.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
        var design = GameObject.Find("Studio Design").transform;
        var actions = design.GetComponentsInChildren<TempleRoomAction>().ToDictionary(a => a.name);
        Directory.CreateDirectory(Evidence);
        var views = new List<(string name, Vector3 eye, Vector3 aim, float fov, string action)>
        {
            ("entrance", EntranceEye, EntranceAim, 62f, ""),
            ("stair", V(StairX, 1.7f, -.85f), V(GateX, 4.80f, 8.80f), 62f, "")
        };
        if (prefix == "B")
        {
            views.Add(("keeper_in_light", V(3.11f, 1.97f, -6.63f), V(5.76f,4.20f,-5.57f), 72, ""));
            views.Add(("stair_and_niche", V(2.43f, 4.95f, 7.31f), V(GateX, 4.93f,12.90f), 59, ""));
            views.Add(("casket_closed", V(2.16f,5.13f,10.82f), V(CasketX,4.56f,12.63f), 51, "Touch the gold band"));
            views.Add(("casket_open", V(2.16f,5.13f,10.82f), V(CasketX,4.56f,12.63f), 51, "Lift the urn lid"));
            views.Add(("face_interaction_distance", V(2.29f,5.23f,11.03f), V(CasketX,4.60f,12.51f), 51, ""));
            WriteClearance(player.GetComponent<CharacterController>());
        }

        int index = 0;
        double waitUntil = EditorApplication.timeSinceStartup + 2.0;
        bool background = Application.runInBackground;
        Application.runInBackground = true;
        EditorApplication.update += Next;
        void Next()
        {
            if (EditorApplication.timeSinceStartup < waitUntil) return;
            try
            {
                if (!EditorApplication.isPlaying) { End("FAIL Play stopped before all views."); return; }
                if (index == views.Count) { End("Captured in Play from Studio camera settings."); return; }
                var view = views[index];
                if (!string.IsNullOrEmpty(view.action) && !actions[view.action].Resolved)
                {
                    actions[view.action].Interact();
                    if (!actions[view.action].Resolved) throw new InvalidOperationException(view.action);
                    waitUntil = EditorApplication.timeSinceStartup + 1.2;
                    return;
                }
                camera.transform.SetPositionAndRotation(view.eye, Quaternion.LookRotation(view.aim - view.eye));
                camera.fieldOfView = view.fov;
                string path = Evidence + "/" + prefix + "_" + view.name;
                Render(camera, path + (prefix == "B" && index == 0 ? "_final" : "") + ".png");
                if (index == 0)
                {
                    WriteMasks(camera, design, path);
                    if (prefix == "B")
                    {
                        var volume = design.Find("Sunbeam shaft planes").GetComponent<Renderer>();
                        volume.enabled = false;
                        Render(camera, JobFolder + "/v03-entrance-without-volume.png");
                        volume.enabled = true;
                    }
                }
                log.Add(FormattableString.Invariant($"{path}, eye {view.eye:F2}, aim {view.aim:F2}, vfov {view.fov}"));
                index++;
            }
            catch (Exception error) { End(error.ToString()); }
        }
        void End(string message)
        {
            log.Add(message);
            EditorApplication.update -= Next;
            Application.runInBackground = background;
            File.WriteAllLines(Report + "/hall_v03_" + prefix + "_capture.log", log);
            EditorApplication.ExitPlaymode();
        }
    }

    static void WriteClearance(CharacterController player)
    {
        var rows = new List<string> { "station,x,z,walk_surface_y,headroom_m,overhead_collider" };
        float run = (EndZ-StartZ) / TreadCount;
        for (int i = 0; i < TreadCount; i++)
        foreach (float x in new[] { 1.91f, 2.40f, 2.89f })
        foreach (float t in new[] { .05f, .50f, .95f })
            Sample("tread " + (i+1), x, StartZ+(i+t)*run, (i+1)*LandingY/TreadCount);
        foreach (float x in new[] { 1.95f, 2.40f, 2.75f, 3.55f })
        foreach (float z in new[] { 8.01f, 8.42f, 8.88f, 9.20f, 9.40f })
            Sample("landing", x, z, LandingY);
        File.WriteAllLines(Report + "/hall_v03_headroom.csv", rows);
        File.WriteAllText(Report + "/hall_v03_capsule.log", FormattableString.Invariant(
            $"PLAYER_master CharacterController height={player.height:F3} m; radius={player.radius:F3} m; stepOffset={player.stepOffset:F3} m; constructed riser={LandingY/TreadCount:F3} m."));

        void Sample(string station, float x, float z, float y)
        {
            bool hit = Physics.Raycast(V(x,y+.018f,z), Vector3.up, 12f, ~0, QueryTriggerInteraction.Ignore);
            float ceiling = 12.018f;
            string name = "none within 12 m";
            if (hit && Physics.Raycast(V(x,y+.018f,z),Vector3.up,out var overhead,12f,~0,QueryTriggerInteraction.Ignore))
            {
                ceiling = overhead.distance + .018f;
                name = overhead.collider.name;
            }
            rows.Add(FormattableString.Invariant($"{station},{x:F3},{z:F3},{y:F3},{ceiling:F3},{name}"));
        }
    }

    static void WriteMasks(Camera camera, Transform design, string path)
    {
        var room = design.parent;
        var keepers = design.Find("Hall keepers");
        var masonry = design.Find("Memorial masonry");
        var stair = masonry.Find("Memorial approach");
        var landing = masonry.Find("Memorial landing and barred portal");
        var targets = new List<Transform> { design.Find(KeeperPath), stair, landing };
        targets.AddRange(keepers.Cast<Transform>().Where(t => t.name.StartsWith("Keeper statue") && t != targets[0]));
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        var black = new Material(shader);
        black.SetColor("_BaseColor", Color.black);
        var colors = new[] { Color.red, Color.green, Color.blue, Color.cyan, Color.magenta, Color.yellow, Color.white };
        var swatches = targets.Select((target, i) =>
        {
            var material = new Material(shader);
            material.SetColor("_BaseColor", colors[i]);
            return material;
        }).ToArray();
        var previous = new List<(Renderer renderer, Material[] materials, bool enabled)>();
        try
        {
            foreach (var renderer in room.GetComponentsInChildren<Renderer>())
            {
                var materials = renderer.sharedMaterials;
                previous.Add((renderer, materials, renderer.enabled));
                int id = targets.FindIndex(target => renderer.transform.IsChildOf(target));
                if (materials.Any(m => m && m.renderQueue >= 3000))
                {
                    renderer.enabled = false;
                    continue;
                }
                renderer.sharedMaterials = materials.Select(_ => id < 0 ? black : swatches[id]).ToArray();
            }
            Render(camera, path + "_mask.png");
        }
        finally
        {
            foreach (var item in previous)
            {
                item.renderer.sharedMaterials = item.materials;
                item.renderer.enabled = item.enabled;
            }
            foreach (var material in swatches) Object.Destroy(material);
            Object.Destroy(black);
        }
    }

    static void Render(Camera camera, string path)
    {
        var texture = RenderTexture.GetTemporary(1280, 720, 24);
        var previous = RenderTexture.active;
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = texture;
            camera.Render();
            RenderTexture.active = texture;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(texture);
            Object.Destroy(image);
        }
    }
}










