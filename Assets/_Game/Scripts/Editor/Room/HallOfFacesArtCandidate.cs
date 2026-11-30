using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class HallOfFacesArtCandidate
{
    public const string Job = HallOfFacesCandidate.Job;
    public const string Version = "v02";
    public const string Folder = "Assets/_Game/Rooms/StudioDrafts/" + Job + "/" + Version;
    public const string Prefab = Folder + "/Studio_Room.prefab";
    const string Source = "Assets/_Game/Rooms/StudioDrafts/" + Job + "/v01";
    const string Definition = "/Definitions/Studio_Room_Def.asset";
    const string JobFolder = "Library/RoomStudio/" + Job;
    const string Evidence = "Docs/Hub/RoomStories/captures/hall_art";
    const string Report = "Docs/Hub/RoomStories/sol_pass";
    const string Pending = "HallArt.Capture";
    const string Sanctuary = "Assets/_Game/Art/Environment/Veilroot/Sanctuary/";

    static HallOfFacesArtCandidate()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            string capture = SessionState.GetString(Pending, "");
            if (capture.Length == 0) return;
            SessionState.EraseString(Pending);
            EditorApplication.delayCall += () => CaptureViews(capture);
        };
    }

    public static string Build(int iteration, bool finish)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play before rebuilding Hall art.");
        EnsureFolder(Folder);
        EnsureFolder(Folder + "/Definitions");
        EnsureFolder(Folder + "/Architecture");

        if (!AssetDatabase.LoadAssetAtPath<GameObject>(Prefab) &&
            !AssetDatabase.CopyAsset(Source + "/Studio_Room.prefab", Prefab))
            throw new IOException("Could not copy Hall v3 prefab.");
        if (!AssetDatabase.LoadAssetAtPath<RoomDefinition>(Folder + Definition) &&
            !AssetDatabase.CopyAsset(Source + Definition, Folder + Definition))
            throw new IOException("Could not copy Hall v3 definition.");

        // Build every revision from the fixed prefab, including its original action bindings.
        var root = PrefabUtility.LoadPrefabContents(Source + "/Studio_Room.prefab");
        try
        {
            var design = root.transform.Find("Studio Design");
            RemoveOldArchitecture(root.transform, design);
            BuildArchitecture(design, iteration);
            if (finish) Finish(design);
            PrefabUtility.SaveAsPrefabAsset(root, Prefab, out bool saved);
            if (!saved) throw new IOException("Could not save Hall art prefab.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        var definition = AssetDatabase.LoadAssetAtPath<RoomDefinition>(Folder + Definition);
        var settings = new SerializedObject(definition);
        settings.FindProperty("roomPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        settings.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssetIfDirty(definition);
        CopyRouteFile("route-v01.json", "route-v02.json", true);
        CopyRouteFile("v01-route-intent.json", "v02-route-intent.json", false);
        return Prefab;
    }

    static void CopyRouteFile(string from, string to, bool replaceVersion)
    {
        string path = Path.Combine(JobFolder, to);
        if (File.Exists(path)) return;
        string data = File.ReadAllText(Path.Combine(JobFolder, from));
        if (replaceVersion) data = data.Replace("\"version\": \"v01\"", "\"version\": \"v02\"");
        File.WriteAllText(path, data);
    }

    static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        int slash = folder.LastIndexOf('/');
        AssetDatabase.CreateFolder(folder.Substring(0, slash), folder.Substring(slash + 1));
    }

    static Material Stone(string name) =>
        AssetDatabase.LoadAssetAtPath<Material>(Sanctuary + name + ".mat");

    static void RemoveOldArchitecture(Transform root, Transform design)
    {
        Object.DestroyImmediate(root.Find("Ceiling").gameObject);
        foreach (Transform part in design.Cast<Transform>().ToArray())
        {
            string n = part.name;
            if (n.StartsWith("Theme Ceiling") || n.Contains(" bay divider ") ||
                n.Contains(" arcade beam") || n.StartsWith("Theme Wall W pier ") ||
                n.StartsWith("Theme Wall E pier ") || n == "Breach daylight" || n == "Breach vines" ||
                n.Contains(" pier torch "))
                Object.DestroyImmediate(part.gameObject);
        }
    }

    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    static Transform Group(Transform parent, string name)
    {
        var part = new GameObject(name).transform;
        part.SetParent(parent, false);
        return part;
    }

    static GameObject Box(Transform parent, string name, Vector3 position, Vector3 size, Material material, bool solid = true)
    {
        var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = size;
        part.GetComponent<Renderer>().sharedMaterial = material;
        if (!solid) Object.DestroyImmediate(part.GetComponent<BoxCollider>());
        return part;
    }

    static void BuildArchitecture(Transform design, int iteration)
    {
        var masonry = Group(design, "Memorial masonry");
        var dressed = Stone("Dressed stair and arch stone");
        var field = Stone("Shirel dressed stone");
        var shade = Stone("Shirel retaining masonry");
        float arcade = iteration == 1 ? 3.44f : 3.72f;
        const float spring = 3.82f;
        const float vaultSpring = 6.42f;

        var clerestory = new Masonry();
        var facing = new Masonry();
        var ribs = new Masonry();
        var vault = new Masonry();
        var hood = new Masonry();
        var eastApproach = new Masonry();
        var eastMemorial = new Masonry();
        var recesses = new Masonry();
        var piers = Group(masonry, "Arcade piers");
        var capital = new Masonry();
        capital.SplayedCap(.70f);
        var capitalMesh = SaveMesh("Splayed arcade impost", capital);
        for (int side = -1; side <= 1; side += 2)
        {
            bool east = side > 0;
            string row = east ? "East" : "West";
            int columns = east ? 4 : 5;
            for (int i = 0; i < columns; i++)
            {
                float z = -13 + 6 * i;
                float width = iteration == 1 ? .58f : .46f;
                // East pier by the stair sits behind its aisle-side approach.
                if (east && i == 3) width = .46f;
                Box(piers, row + " base " + i, V(side * arcade, .19f, z), V(width + .25f, .38f, .86f), field);
                Box(piers, row + " pier stem " + i, V(side * arcade, 1.975f, z), V(width, 3.19f, .59f), dressed);
                var impost = PlaceMesh(piers, row + " impost " + i, capitalMesh, dressed, true).transform;
                impost.localPosition = V(side * arcade, 3.70f, z);
                impost.localScale = V(width + .19f, .26f, .84f);
                if (iteration > 1)
                    Box(piers, row + " rib springer " + i, V(side * arcade, 5.11f, z),
                        V(.49f, 2.58f, .52f), field);
                if (i >= columns - 1) continue;
                float mid = z + 3;
                bool breach = east && i == 1;
                facing.Arch((u, y, d) => V(side * arcade + d, y, mid + u),
                    2.64f, 2.29f, spring, .365f, .66f, 19, continuous: iteration > 2);
                if (!breach)
                    clerestory.Spandrel((u, y, d) => V(side * arcade + d, y, mid + u),
                        3f, 2.61f, spring, vaultSpring + .055f, .45f, 20);
            }
        }

        // The barrel and transverse ribs share one spring line. Courses repeat between ribs.
        for (int bay = 0; bay < 6; bay++)
        {
            float start = bay == 0 ? -14.52f : -13 + (bay - 1) * 6;
            float end = bay == 5 ? 14.52f : -13 + bay * 6;
            int courses = iteration == 1 ? Mathf.CeilToInt((end - start) / 1.28f) : 1;
            for (int course = 0; course < courses; course++)
            {
                float step = (end - start) / courses;
                float z = start + (course + .5f) * step;
                vault.Arch((u, y, d) => V(u, y, z + d), arcade, 3.12f, vaultSpring,
                    .27f, step - .018f, 24, skip: bay == 2 ? (iteration > 2 ? 6 : 5) : 0, continuous: iteration > 1);
            }

            // Side galleries are lower barrel vaults. Missing east bay exposes a real aperture.
            for (int side = -1; side <= 1; side += 2)
            {
                if (side > 0 && bay == 2) continue;
                float span = (7.55f - arcade) * .5f;
                if (side < 0) AddGallery(hood, start, end, 4.78f);
                else
                {
                    if (start < 9.45f) AddGallery(eastApproach, start, Mathf.Min(end, 9.45f), start >= 4.95f ? 5.38f : 4.78f);
                    if (end > 9.95f) AddGallery(eastMemorial, Mathf.Max(start, 9.95f), end, 5.38f);
                }

                void AddGallery(Masonry mesh, float from, float to, float gallerySpring)
                {
                    float center = (from + to) * .5f;
                    mesh.Arch((u, y, d) => V(side * (arcade + span + u), y, center + d),
                        span, 1.55f, gallerySpring, .24f, to - from - .016f, 20, continuous: iteration > 1);
                }
            }
        }

        foreach (float z in new[] { -14.53f, -13, -7, -1, 5, 11, 14.53f })
            ribs.Arch((u, y, d) => V(u, y, z + d), arcade - .17f, 2.93f, vaultSpring - .06f, .38f, .58f, 24,
                continuous: iteration > 2);
        foreach (int side in new[] { -1, 1 })
        {
            float half = (7.6f - arcade) * .5f;
            foreach (float z in new[] { -13f, -7, -1, 5, 11 })
                ribs.Arch((u, y, d) => V(side * (arcade + half + u), y, z + d),
                    half, 1.44f, side > 0 && z >= 5 ? 5.34f : 4.74f, .28f, .43f, 13);
        }

        // Each statue has a shallow arched recess against the existing perimeter.
        foreach (var (side, z) in new[] { (1, -10f), (1, -4f), (-1, -10f), (-1, -4f), (-1, 2f), (-1, 8f) })
        {
            float x = side * (iteration == 1 ? 7.19f : 7.00f);
            float wallX = side * 7.48f;
            float nicheSpring = iteration == 1 ? 3.16f : 3.34f;
            float radius = iteration == 1 ? 1.12f : 1.28f;
            float depth = iteration == 1 ? .50f : .96f;
            facing.Arch((u, y, d) => V(x + d, y, z + u), radius, 1.17f, nicheSpring, .26f, depth, 13);
            foreach (int edge in new[] { -1, 1 })
                Box(piers, "Niche pilaster " + side + " " + z + " " + edge,
                    V(x, (1.2f + nicheSpring) * .5f, z + edge * (radius + .13f)),
                    V(iteration > 2 ? .70f : depth, nicheSpring - 1.2f, .26f), dressed);
            if (iteration == 1)
                Box(piers, "Recess back " + side + " " + z, V(side * 7.39f, 2.78f, z), V(.22f, 3.16f, 2.64f), shade);
            else
            {
                recesses.Infill((u, y) => V(wallX, y, z + u), V(-side, 0, 0),
                    radius + .1f, 1.22f, 1.2f, nicheSpring, 20);
                var keeper = design.Find("Hall keepers/Keeper statue " + (side > 0 ? "E " : "W ") + z);
                if (!keeper) continue;
                bool gold = side == 1 && z == -4;
                keeper.localScale *= gold ? 1.27f : 1.18f;
                if (!gold)
                {
                    keeper.localPosition += V(-side * .35f, 0, 0);
                    keeper.rotation = Quaternion.Euler(0, side > 0 ? -112 : 111, 0);
                }
            }
        }

        // Roof edge pieces follow the fractured side-vault crown. The sky plate is set above the cut.
        var fracture = new Masonry();
        for (int i = 0; i < 7; i++)
        {
            float z = -6.53f + i * .84f;
            float x = 7.30f - .075f * ((i * 7) % 4);
            float y = 6.12f + .12f * ((i * 3) % 5);
            fracture.Block(V(x, y, z), V(.47f, .39f, .86f),
                Quaternion.Euler(4 * (i % 3), (i % 2 == 0 ? 8 : -9), -8 + i));
        }
        // The outer edge is borne by a vertical return, terminating at the perimeter wall.
        Box(piers, "Break return", V(7.51f, 5.63f, -4f), V(.22f, 1.26f, 5.89f), field);
        var sky = new Masonry();
        float skyY = iteration == 1 ? 10.16f : iteration == 2 ? 8.34f : 7.66f;
        sky.Face(V(2.60f, skyY, -7.2f), V(7.98f, skyY, -7.2f),
            V(7.98f, skyY, -.68f), V(2.60f, skyY, -.68f), Vector3.down);
        var skyMaterial = AssetDatabase.LoadAssetAtPath<Material>(Source + "/Generated/Hall_BreachSky.mat");
        var skyRenderer = SavePiece(masonry, "Roof break daylight", sky, skyMaterial, false);
        skyRenderer.shadowCastingMode = ShadowCastingMode.Off;

        SavePiece(masonry, "Arcade and niche voussoirs", facing, dressed);
        SavePiece(masonry, "Arcade upper masonry", clerestory, field);
        SavePiece(masonry, "High barrel vault", vault, shade);
        SavePiece(masonry, "Transverse vault ribs", ribs, dressed);
        SavePiece(masonry, "Lower gallery vaults", hood, field);
        SavePiece(masonry, "East approach gallery vault", eastApproach, field);
        SavePiece(masonry, "East memorial gallery vault", eastMemorial, field);
        SavePiece(masonry, "Fractured roof edge", fracture, Stone("Fractured roof stone"));
        if (iteration > 1) SavePiece(masonry, "Niche recessed backs", recesses, shade, false);
    }

    static MeshRenderer SavePiece(Transform parent, string name, Masonry data, Material material, bool solid = true) =>
        PlaceMesh(parent, name, SaveMesh(name, data), material, solid);

    static Mesh SaveMesh(string name, Masonry data)
    {
        string asset = Folder + "/Architecture/" + name + ".asset";
        var persisted = AssetDatabase.LoadAssetAtPath<Mesh>(asset);
        if (persisted)
        {
            data.Fill(persisted);
            EditorUtility.SetDirty(persisted);
            AssetDatabase.SaveAssetIfDirty(persisted);
        }
        else
        {
            persisted = new Mesh { name = name };
            data.Fill(persisted);
            AssetDatabase.CreateAsset(persisted, asset);
        }
        return persisted;
    }

    static MeshRenderer PlaceMesh(Transform parent, string name, Mesh mesh, Material material, bool solid)
    {
        var part = Group(parent, name).gameObject;
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        if (solid) part.AddComponent<MeshCollider>().sharedMesh = mesh;
        var renderer = part.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        return renderer;
    }

    sealed class Masonry
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> triangles = new List<int>();

        public void Fill(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
        }

        public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0;
            Quad(a, b, c, d, flip);
        }

        public void Blade(Vector3 root, Vector3 edge1, Vector3 tip, Vector3 edge2, Vector3 ridge)
        {
            Triangle(root, edge1, ridge);
            Triangle(edge1, tip, ridge);
            Triangle(tip, edge2, ridge);
            Triangle(edge2, root, ridge);

            void Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                int index = vertices.Count;
                vertices.AddRange(new[] { a, b, c, a, c, b });
                uv.AddRange(new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.zero, Vector2.up, Vector2.right });
                triangles.AddRange(Enumerable.Range(index, 6));
            }
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool flip)
        {
            int index = vertices.Count;
            vertices.AddRange(new[] { a, b, c, d });
            uv.AddRange(new[] { Vector2.zero, new Vector2(Vector3.Distance(a, b), 0),
                new Vector2(Vector3.Distance(a, b), Vector3.Distance(a, d)), new Vector2(0, Vector3.Distance(a, d)) });
            triangles.AddRange(flip
                ? new[] { index, index + 2, index + 1, index, index + 3, index + 2 }
                : new[] { index, index + 1, index + 2, index, index + 2, index + 3 });
        }

        void Prism(Vector3[] p)
        {
            Vector3 center = p.Aggregate(Vector3.zero, (sum, v) => sum + v) / 8;
            Side(0, 1, 2, 3);
            Side(4, 5, 6, 7);
            Side(0, 1, 5, 4);
            Side(1, 2, 6, 5);
            Side(2, 3, 7, 6);
            Side(3, 0, 4, 7);

            void Side(int a, int b, int c, int d)
            {
                Vector3 outside = (p[a] + p[b] + p[c] + p[d]) * .25f - center;
                Face(p[a], p[b], p[c], p[d], outside);
            }
        }

        public void Block(Vector3 center, Vector3 size, Quaternion rotation)
        {
            Vector3 h = size * .5f;
            Prism(new[] { At(-1,-1,-1), At(1,-1,-1), At(1,1,-1), At(-1,1,-1),
                At(-1,-1,1), At(1,-1,1), At(1,1,1), At(-1,1,1) });
            Vector3 At(int x, int y, int z) => center + rotation * V(h.x * x, h.y * y, h.z * z);
        }

        public void SplayedCap(float lowerWidth)
        {
            float foot = .5f * lowerWidth;
            Prism(new[] { V(-foot,-.5f,-foot), V(foot,-.5f,-foot), V(.5f,.5f,-.5f), V(-.5f,.5f,-.5f),
                V(-foot,-.5f,foot), V(foot,-.5f,foot), V(.5f,.5f,.5f), V(-.5f,.5f,.5f) });
        }

        public void Arch(Func<float, float, float, Vector3> point, float radius, float rise, float spring,
            float stone, float depth, int count, int skip = 0, bool continuous = false)
        {
            float step = Mathf.PI / count;
            for (int i = skip; i < count; i++)
            {
                float joint = continuous ? 0 : .0021f;
                float a = i * step + joint, b = (i + 1) * step - joint;
                float d = depth / 2;
                if (continuous)
                {
                    Vector3 inward = point(0, spring, 0) - At((a + b) / 2, 0, 0);
                    Vector3 front = point(0, spring, -d) - point(0, spring, 0);
                    Face(At(a, 0, -d), At(b, 0, -d), At(b, 0, d), At(a, 0, d), inward);
                    Face(At(a, stone, -d), At(b, stone, -d), At(b, stone, d), At(a, stone, d), -inward);
                    Face(At(a, 0, -d), At(b, 0, -d), At(b, stone, -d), At(a, stone, -d), front);
                    Face(At(a, 0, d), At(b, 0, d), At(b, stone, d), At(a, stone, d), -front);
                    if (i == skip) Face(At(a, 0, -d), At(a, stone, -d), At(a, stone, d), At(a, 0, d),
                        At(a, 0, 0) - At(b, 0, 0));
                    if (i == count - 1) Face(At(b, 0, -d), At(b, stone, -d), At(b, stone, d), At(b, 0, d),
                        At(b, 0, 0) - At(a, 0, 0));
                    continue;
                }
                Prism(new[] { At(a, 0, -d), At(b, 0, -d), At(b, stone, -d), At(a, stone, -d),
                    At(a, 0, d), At(b, 0, d), At(b, stone, d), At(a, stone, d) });
            }
            Vector3 At(float t, float lip, float d) =>
                point(Mathf.Cos(t) * (radius + lip), spring + Mathf.Sin(t) * (rise + lip), d);
        }

        public void Infill(Func<float, float, Vector3> point, Vector3 normal, float radius, float rise,
            float baseY, float spring, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float a = Mathf.PI * i / count, b = Mathf.PI * (i + 1) / count;
                float u0 = Mathf.Cos(a) * radius, u1 = Mathf.Cos(b) * radius;
                Face(point(u0, baseY), point(u1, baseY), point(u1, spring + Mathf.Sin(b) * rise),
                    point(u0, spring + Mathf.Sin(a) * rise), normal);
            }
        }

        public void Spandrel(Func<float, float, float, Vector3> point, float radius, float rise, float spring,
            float fixedTop, float depth, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float a = Mathf.PI * i / count, b = Mathf.PI * (i + 1) / count;
                float d = depth / 2;
                float x0 = Mathf.Cos(a) * radius, x1 = Mathf.Cos(b) * radius;
                float y0 = spring + Mathf.Sin(a) * rise, y1 = spring + Mathf.Sin(b) * rise;
                Prism(new[] { point(x0,y0,-d), point(x1,y1,-d), point(x1,fixedTop,-d), point(x0,fixedTop,-d),
                    point(x0,y0,d), point(x1,y1,d), point(x1,fixedTop,d), point(x0,fixedTop,d) });
            }
        }
    }

    static Material SourceMaterial(string name) =>
        AssetDatabase.LoadAssetAtPath<Material>(Source + "/Generated/" + name + ".mat");

    static Material SaveMaterial(string name, Material basis, Action<Material> set)
    {
        string path = Folder + "/Architecture/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(basis) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        else material.CopyPropertiesFromMaterial(basis);
        set(material);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        return material;
    }

    static Material Limestone(string name, Color color, float moss, float scale)
    {
        var asset = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_StoneLimestone.mat");
        return SaveMaterial(name, asset, material =>
        {
            material.color = color;
            material.SetFloat("_MossAmount", moss);
            material.SetFloat("_MossNoiseScale", 1.15f);
            material.SetFloat("_DampAmount", 0);
            material.SetFloat("_Scale", scale);
            material.SetColor("_MossColor", new Color(.28f, .34f, .12f));
        });
    }

    static Material ThemedStone(string theme, string filename) => AssetDatabase.LoadAssetAtPath<Material>(
        "Assets/_Game/Art/Environment/ShirelRoomThemes/" + theme + "/" + filename + ".mat");

    static Light LightAt(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
    {
        var light = Group(parent, name).gameObject.AddComponent<Light>();
        light.transform.localPosition = position;
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        return light;
    }

    static void Finish(Transform design)
    {
        var masonry = design.Find("Memorial masonry");
        var pale = Limestone("Hall limestone", new Color(1.10f, 1.01f, .83f), .11f, .58f);
        var moss = Limestone("Hall mossed limestone", new Color(.98f, .89f, .71f), .32f, .62f);
        var warm = Limestone("Hall fracture stone", new Color(1.02f, .84f, .60f), .18f, .68f);
        var ash = SaveMaterial("Hall coursed sandstone", ThemedStone("Castle", "Wall"), m =>
        {
            m.SetColor("_BaseColor", new Color(1.19f, 1.05f, .87f));
            m.SetFloat("_MetersPerTile", 5.4f);
        });
        var pavement = SaveMaterial("Hall stone paving", ThemedStone("Castle", "Floor"), m =>
        {
            m.SetColor("_BaseColor", new Color(1.28f, 1.13f, .91f));
            m.SetFloat("_MetersPerTile", 3.5f);
        });
        var curve = SaveMaterial("Hall vault flagstone", ThemedStone("Castle", "Wall"), m =>
        {
            m.SetColor("_BaseColor", new Color(1.02f, .98f, .89f));
            m.SetFloat("_MetersPerTile", 4.2f);
        });
        var piers = masonry.Find("Arcade piers");
        foreach (var r in piers.GetComponentsInChildren<MeshRenderer>())
            r.sharedMaterial = r.name.Contains("base") || r.name.Contains("return") ? moss : pale;
        masonry.Find("Arcade and niche voussoirs").GetComponent<MeshRenderer>().sharedMaterial = pale;
        masonry.Find("Transverse vault ribs").GetComponent<MeshRenderer>().sharedMaterial = pale;
        masonry.Find("Arcade upper masonry").GetComponent<MeshRenderer>().sharedMaterial = ash;
        masonry.Find("High barrel vault").GetComponent<MeshRenderer>().sharedMaterial = curve;
        foreach (var gallery in new[] { "Lower gallery vaults", "East approach gallery vault", "East memorial gallery vault" })
            masonry.Find(gallery).GetComponent<MeshRenderer>().sharedMaterial = curve;
        masonry.Find("Fractured roof edge").GetComponent<MeshRenderer>().sharedMaterial = warm;

        var lining = Group(masonry, "Perimeter masonry");
        foreach (int side in new[] { -1, 1 })
        {
            Box(lining, "Long wall lining " + side, V(side * 7.505f, 5, 0),
                V(.04f, 10, 28.96f), ash, false);
            Box(lining, "North wall lining " + side, V(side * 4.49f, 5, 14.48f),
                V(5.93f, 10, .035f), ash, false);
        }
        Box(lining, "North doorway upper wall lining", V(0, 6.95f, 14.48f), V(3.002f, 5.86f, .035f), ash, false);
        var floorwork = Group(masonry, "Hall stonework");
        var aisle = design.Find("Theme Floor aisle paving");
        aisle.SetParent(floorwork, true);
        aisle.localScale = V(15.90f,.04f,29.90f);
        aisle.GetComponent<MeshRenderer>().sharedMaterial = pavement;
        foreach (var t in design.Cast<Transform>().ToArray())
        {
            if (t.name.StartsWith("Theme Floor plinth") || t.name.StartsWith("Theme Wall balustrade") ||
                t.name.StartsWith("Theme Floor alcove stair") || t.name.StartsWith("Theme Floor E2 step") ||
                t.name.StartsWith("Theme Wall stair rail") || t.name == "Theme Floor alcove landing" ||
                t.name == "Theme Floor urn alcove base")
            {
                // Their fitted finishes are specific to the Hall. The adjoining shell retains the level theme.
                t.SetParent(floorwork, true);
                t.GetComponent<MeshRenderer>().sharedMaterial = t.name.StartsWith("Theme Floor alcove stair") ||
                    t.name.StartsWith("Theme Floor E2 step") || t.name == "Theme Floor alcove landing" || t.name == "Theme Floor urn alcove base"
                    ? pavement : moss;
            }
            if (t.name.StartsWith("Theme Wall alcove ") || t.name == "Theme Wall stair side under alcove")
            {
                t.SetParent(lining, true);
                t.GetComponent<MeshRenderer>().sharedMaterial = ash;
            }
        }

        SetDaylight(design, masonry, warm);
        AddLanterns(design, masonry);
        AddPlants(design, masonry);
        FitTerraceOfferings(design);
        RebuildReliquary(design, masonry, pale, moss, warm);
    }

    static void SetDaylight(Transform design, Transform masonry, Material fracture)
    {
        var sky = masonry.Find("Roof break daylight").GetComponent<MeshRenderer>();
        sky.sharedMaterial = SaveMaterial("Hall roof sky", sky.sharedMaterial,
            m => m.SetColor("_BaseColor", new Color(.71f, .84f, .95f)));
        var newLip = new Masonry();
        for (int i = 0; i < 7; i++)
        {
            float z = -6.60f + i * .865f;
            float x = 2.57f + (i % 3) * .095f;
            newLip.Block(V(x, 8.62f + (i % 2) * .11f, z), V(.65f, .37f, .85f),
                Quaternion.Euler(i * 2 - 6, i % 2 == 0 ? 11 : -14, -20 + i * 4));
        }
        SavePiece(masonry, "Broken barrel lip", newLip, fracture);
        var from = V(4.24f, 7.84f, -4.77f);
        var target = V(6.32f, 2.55f, -3.99f);
        var sun = design.Find("Sunbeam on the gold band").GetComponent<Light>();
        sun.transform.SetPositionAndRotation(from, Quaternion.LookRotation(target - from));
        sun.color = new Color(1, .83f, .56f);
        sun.intensity = 52f;
        sun.range = 10f;
        sun.innerSpotAngle = 25f;
        sun.spotAngle = 44f;
        sun.shadows = LightShadows.Soft;
        var floor = design.Find("Sunbeam floor pool").GetComponent<Light>();
        floor.intensity = 3f;
        floor.transform.SetPositionAndRotation(V(5.58f,5.65f,-4.43f), Quaternion.LookRotation(V(.25f,-4.45f,.27f)));
        var fill = Group(design, "Static arcade lighting");
        foreach (var (z, intensity) in new[] { (-11f, 9.0f), (-5.2f, 9.4f), (1.5f, 8.5f), (7.5f, 7.3f), (12.4f, 5.4f) })
            LightAt(fill, "Cool indirect arcade fill", V(0, 4.45f, z), new Color(.81f,.88f,1), intensity, 10.5f);
        foreach (float z in new[] { -12f, -5.5f, 1f, 7.8f })
            LightAt(fill, "Aisle limestone bounce", V(-.35f, 2.8f, z), new Color(1,.91f,.76f), 5.3f, 7.6f);
        foreach (var l in design.GetComponentsInChildren<Light>().Where(l => l.name.StartsWith("Aisle high cool fill")))
            l.intensity *= .25f;
        foreach (var keeper in design.Find("Hall keepers").GetComponentsInChildren<Light>())
        {
            keeper.intensity = 3.3f;
            keeper.range = 4.75f;
            keeper.color = new Color(.80f,.86f,1);
            keeper.transform.localPosition += V(0, -.45f, -1.38f);
        }
        var shaft = design.Find("Sunbeam shaft planes").GetComponent<MeshRenderer>();
        var oldMesh = shaft.GetComponent<MeshFilter>().sharedMesh;
        var rays = new Mesh { name = "Hall tapered daylight shaft" };
        var vertices = oldMesh.vertices;
        Vector3 oldFrom = V(4.8f, 9.9f, -4.6f);
        var oldAxis = V(1.4f, -8.8f, .55f).normalized;
        Vector3 end = V(6.57f,1.18f,-3.64f);
        var newAxis = (end - from).normalized;
        var turn = Quaternion.FromToRotation(oldAxis, newAxis);
        for (int i = 0; i < vertices.Length; i++)
        {
            var offset = vertices[i] - oldFrom;
            float projected = Vector3.Dot(offset, oldAxis);
            vertices[i] = Vector3.LerpUnclamped(from, end, projected / 8.9f) +
                turn * (offset - oldAxis * projected) * 1.48f;
        }
        rays.vertices = vertices;
        rays.triangles = oldMesh.triangles;
        rays.colors = oldMesh.colors;
        rays.RecalculateBounds();
        var shaftUnlit = SaveMaterial("Hall sun volume", shaft.sharedMaterial, m =>
        {
            m.SetColor("_BaseColor", new Color(1f,.80f,.50f,.145f));
            m.SetVector("_CameraFadeParams", new Vector4(.9f, 1f / 2.4f, 0, 0));
        });
        const string shaftPath = Folder + "/Architecture/Hall tapered daylight shaft.asset";
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(shaftPath);
        if (saved)
        {
            saved.Clear();
            saved.vertices = rays.vertices;
            saved.triangles = rays.triangles;
            saved.colors = rays.colors;
            saved.RecalculateBounds();
            EditorUtility.SetDirty(saved);
            AssetDatabase.SaveAssetIfDirty(saved);
            Object.DestroyImmediate(rays);
        }
        else
        {
            AssetDatabase.CreateAsset(rays, shaftPath);
            saved = rays;
        }
        shaft.GetComponent<MeshFilter>().sharedMesh = saved;
        shaft.sharedMaterial = shaftUnlit;

        // A sustained light on the cuff gives local feedback while the grille moves farther down the arcade.
        var cuff = design.Find("Touch the gold band").GetComponent<TempleRoomAction>();
        var response = LightAt(fill, "Cuff response", V(5.38f,2.68f,-4.47f), new Color(1,.68f,.29f), 2.1f, 1.95f);
        var ease = new SerializedObject(response.gameObject.AddComponent<IndicatorFade>());
        ease.FindProperty("duration").floatValue = .40f;
        var lights = ease.FindProperty("lights");
        lights.arraySize = 1;
        lights.GetArrayElementAtIndex(0).objectReferenceValue = response;
        ease.ApplyModifiedPropertiesWithoutUndo();
        response.gameObject.SetActive(false);
        var action = new SerializedObject(cuff);
        var sequence = action.FindProperty("sequenceIndicators");
        sequence.arraySize = 1;
        sequence.GetArrayElementAtIndex(0).objectReferenceValue = response.gameObject;
        action.ApplyModifiedPropertiesWithoutUndo();
    }

    static void AddLanterns(Transform design, Transform masonry)
    {
        var hooks = Group(masonry, "Mounted arcade lanterns");
        var iron = Stone("Blackened bracket bronze");
        var amber = SaveMaterial("Hall lantern amber glass", Stone("Quiet lamp ember"), m =>
        {
            m.color = new Color(.97f,.61f,.25f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(1.28f,.60f,.18f));
        });
        var lantern = new Masonry();
        lantern.Block(V(.18f,.04f,0), V(.09f,.47f,.24f), Quaternion.identity);
        lantern.Block(V(.065f,.265f,0), V(.38f,.065f,.085f), Quaternion.identity);
        lantern.Block(V(-.12f,.20f,0), V(.30f,.075f,.27f), Quaternion.identity);
        lantern.Block(V(-.12f,-.18f,0), V(.26f,.065f,.25f), Quaternion.identity);
        foreach (float x in new[] { -.103f, .103f })
            foreach (float dz in new[] { -.103f, .103f })
                lantern.Block(V(-.12f+x,.01f,dz), V(.022f,.36f,.022f), Quaternion.identity);
        var metalwork = SaveMesh("Fitted lantern metalwork", lantern);
        foreach (var (side, z) in new[] { (-1, -13f), (-1, -7f), (-1, -1f), (-1, 5f), (-1, 11f),
                                         (1, -13f), (1, -7f), (1, -1f) })
        {
            var h = Group(hooks, "Lantern " + side + " " + z);
            h.localPosition = V(side * 3.29f, 2.96f, z);
            if (side < 0) h.localRotation = Quaternion.Euler(0,180,0);
            PlaceMesh(h, "Mounted bronze lantern", metalwork, iron, false);
            Box(h, "Amber glass", V(-.12f,.01f,0), V(.19f,.33f,.19f), amber, false);
        }
        foreach (var light in design.GetComponentsInChildren<Light>(true).Where(l => l.name.Contains(" pier light ")))
        {
            light.color = new Color(1,.68f,.35f);
            light.intensity = 2.2f;
            light.range = 4.15f;
            light.transform.localPosition = V(Mathf.Sign(light.transform.localPosition.x) * 2.94f, 2.97f, light.transform.localPosition.z);
        }
    }

    static void AddPlants(Transform design, Transform masonry)
    {
        var vines = Group(masonry, "Rooted foliage");
        var green = SaveMaterial("Hall shade foliage", Stone("Veilroot live leaves"), m =>
        {
            m.color = new Color(.46f,.55f,.21f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(.038f,.054f,.009f));
        });
        var sunlit = SaveMaterial("Hall aperture foliage", Stone("Veilroot sun leaves"), m =>
        {
            m.color = new Color(.67f,.68f,.23f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(.052f,.067f,.009f));
        });

        // Existing Synty ferns are repositioned by their mesh soles and kept clear of the walking line.
        foreach (var f in design.Cast<Transform>().Where(p => p.name.StartsWith("Fern ")).ToArray())
        {
            var renderers = f.GetComponentsInChildren<MeshRenderer>();
            f.localScale *= .74f;
            if (f.name == "Fern 0") f.localPosition = V(-2.58f, .04f, -12.15f);
            if (f.name == "Fern 1") f.localPosition = V(2.65f, .04f, 13.15f);
            if (f.name == "Fern 2") f.localPosition = V(-5.12f, 1.2f, 9.5f);
            if (f.name == "Fern 3") f.localPosition = V(5.10f, 1.2f, -8.38f);
            if (f.name == "Fern breach") f.localPosition = V(6.96f, 1.2f, f.localPosition.z);
            float sole = renderers.Min(r => r.bounds.min.y);
            f.localPosition += Vector3.up * (f.localPosition.y - sole);
            foreach (var r in renderers) r.sharedMaterial = green;
        }
        foreach (var (name, root, length, drift, leaves) in new[] {
            ("Break lip vine", V(2.62f,8.67f,-4.01f), 1.70f, V(.10f,0,.50f), sunlit),
            ("Break pier trailing vine", V(3.67f,6.16f,-7.19f), 1.95f, V(-.24f,0,.42f), sunlit),
            ("Far break pier trailing vine", V(3.68f,6.12f,-1.17f), 1.65f, V(-.28f,0,.37f), sunlit),
            ("West arcade trailing vine", V(-3.68f,6.13f,-7.17f), 2.29f, V(.27f,0,.48f), green),
            ("West next pier trailing vine", V(-3.67f,5.83f,-1.20f), 1.58f, V(.26f,0,.43f), green) })
        {
            var vine = new Masonry();
            const int links = 11;
            for (int i = 0; i < links; i++)
            {
                Vector3 at = Along(i), next = Along(i+1), delta = next - at;
                vine.Block((at + next) / 2, V(.044f,.044f,delta.magnitude + .027f),
                    Quaternion.LookRotation(delta));
                if (i < 2) continue;
                float reach = Mathf.Lerp(.30f,.17f,(float)i / links);
                float side = i % 2 == 0 ? 1 : -1;
                Vector3 tip = at + V(.09f,-reach*.88f,reach*side);
                Vector3 center = Vector3.Lerp(at,tip,.51f);
                Vector3 span = V(.16f,.10f,.07f*side) * (reach / .29f);
                vine.Blade(at, center + span, tip, center - span, center + V(0,.035f,0));
            }
            SavePiece(vines, name, vine, leaves, false);
            Vector3 Along(int i)
            {
                float t = (float)i / links;
                return root + drift*t + V(Mathf.Sin(t*8)*.073f,-length*t,Mathf.Sin(t*10)*.075f);
            }
        }
    }

    static void FitTerraceOfferings(Transform design)
    {
        // The chips predate the enlarged statues. Reseat the four patches in front of their feet.
        foreach (var patch in design.Find("Hall keepers").Cast<Transform>().Where(t => t.name == "Face chips"))
        {
            if (patch.childCount == 0) continue;
            var center = patch.Cast<Transform>().Select(t => t.position).Aggregate(Vector3.zero, (sum, p) => sum + p) / patch.childCount;
            if (center.y < 1 || center.x > 0 && center.z > -6) continue;
            patch.localPosition += V(-Mathf.Sign(center.x) * .51f, 0, 0);
        }
        var vase = design.Find("Offering vase E -10");
        vase.localPosition = V(6.94f,1.20f,-7.91f);
        vase.localScale *= .62f;
    }

    static void RebuildReliquary(Transform design, Transform masonry, Material pale, Material moss, Material warm)
    {
        var casket = design.Find("Urn alcove");
        var gold = SourceMaterial("Hall_Gold");
        var dark = SourceMaterial("Hall_DullBronze");
        var foot = casket.Find("Reliquary plinth");
        foot.localScale = V(1.48f,.18f,1.22f);
        foot.GetComponent<MeshRenderer>().sharedMaterial = moss;
        Box(casket, "Reliquary upper plinth", V(5.7f,3.852f,12.64f), V(1.22f,.144f,1.03f), pale);
        var body = casket.Find("Reliquary base");
        body.localPosition = V(5.7f,4.126f,12.64f);
        body.localScale = V(1.045f,.404f,.80f);
        body.GetComponent<MeshRenderer>().sharedMaterial = warm;
        const float top = 4.328f;
        var band = casket.Find("Reliquary gold band");
        band.localPosition = V(5.7f,4.22f,12.64f);
        band.localScale = V(1.057f,.105f,.813f);
        foreach (var (name, p) in new[] { ("grille", V(5.7f,4.11f,12.228f)), ("window", V(5.163f,4.11f,12.64f)) })
        {
            var glyph = casket.Find("Urn band mark " + name + " side");
            glyph.localPosition = p;
            glyph.localScale *= 1.06f;
        }
        // Low inlaid lozenges sit on the continuous bronze-gold band.
        foreach (int step in new[] { -2, -1, 0, 1, 2 })
        {
            var inlay = Box(casket, "Band lozenge " + step, V(5.7f + step*.165f,4.22f,12.228f),
                V(.057f,.057f,.011f), dark, false);
            inlay.transform.localRotation = Quaternion.Euler(0,0,45);
        }

        var motion = design.Find("Lift the urn lid motion");
        motion.localPosition = V(5.7f,top,13.025f);
        var lid = motion.Find("Urn lid");
        foreach (Transform p in lid.Cast<Transform>().ToArray()) Object.DestroyImmediate(p.gameObject);
        Box(lid, "Cover crown", V(0,.418f,-.387f), V(1.02f,.085f,.775f), pale, false);
        Box(lid, "Cover shoulder", V(0,.366f,-.387f), V(1.058f,.045f,.804f), warm, false);
        Box(lid, "Cover front", V(0,.171f,-.749f), V(1.02f,.342f,.065f), warm, false);
        Box(lid, "Cover back", V(0,.171f,-.026f), V(1.02f,.342f,.052f), warm, false);
        foreach (int side in new[] { -1, 1 })
            Box(lid, "Cover return " + side, V(side*.48f,.171f,-.38425f), V(.06f,.342f,.6643f), warm, false);
        Box(lid, "Cover gold lip", V(0,.035f,-.788f), V(1.047f,.042f,.014f), gold, false);
        Box(lid, "Cover carved underside", V(0,.093f,-.386f), V(.91f,.045f,.67f), warm, false);
        var turn = new SerializedObject(design.Find("Lift the urn lid").GetComponent<TempleRoomAction>());
        turn.FindProperty("turn").vector3Value = V(171,0,0);
        turn.ApplyModifiedPropertiesWithoutUndo();
        foreach (var hinge in casket.Cast<Transform>().Where(t => t.name == "Cover hinge"))
            hinge.localPosition += V(0, top - 4.18f, .18f);
        design.Find("Kept face").localPosition += V(0,top - 4.18f,0);
        var faceLight = design.Find("Kept face/Kept face light").GetComponent<Light>();
        faceLight.intensity = 1.55f;
        faceLight.range = 1.6f;
        faceLight.shadows = LightShadows.None;
        casket.Find("Kept face stand").localPosition += V(0,top - 4.18f,0);

        var shrine = Group(masonry, "Memorial recess");
        var niche = new Masonry();
        niche.Arch((u,y,d) => V(5.70f + u,y,14.002f + d), 1.28f, 1.08f, 5.14f, .29f, .67f, 13);
        SavePiece(shrine, "Reliquary niche arch", niche, pale);
        foreach (var side in new[] { -1, 1 })
        {
            Box(shrine, "Reliquary niche pilaster " + side, V(5.7f+side*1.425f,4.37f,14.002f),
                V(.29f,1.54f,.67f), pale);
        }
        Box(shrine, "Recess stone backing", V(5.7f,4.67f,14.40f), V(2.85f,2.14f,.18f),
            Stone("Shirel retaining masonry"), false);
        Box(shrine, "Offering table", V(4.60f,3.79f,13.36f), V(.68f,.38f,.59f), moss);
        var votives = casket.Cast<Transform>().Where(t => t.name == "Votive").ToArray();
        votives[0].localPosition = V(4.60f, 3.98f, 13.35f);
        votives[1].localPosition = V(6.78f, 3.60f, 13.64f);
        foreach (var v in votives)
            foreach (var light in v.GetComponentsInChildren<Light>()) { light.intensity = 1.25f; light.range = 3f; }
        LightAt(shrine, "Steady memorial niche lantern light", V(5.71f,5.53f,13.11f), new Color(1,.79f,.47f), 4f, 4.4f);
        LightAt(shrine, "Memorial frontal bounce", V(5.64f,4.94f,11.49f), new Color(1,.88f,.68f), 2.1f, 2.85f);
        var urnLamp = design.Find("Alcove lamp").GetComponent<Light>();
        urnLamp.transform.localPosition = V(6.18f,5.55f,12.05f);
        urnLamp.intensity = 1.55f;
    }


    public static void Capture(string prefix)
    {
        ArmLook(prefix != "B");
        SessionState.SetString(Pending, prefix);
        RoomStudioPlayTest.Start(AssetDatabase.LoadAssetAtPath<RoomDefinition>(Folder + Definition), Job, Version);
    }

    public static void Route(bool record)
    {
        ArmLook(false);
        if (record) HallOfFacesArtWalkthrough.Start(Job, Version, JobFolder);
        else StudioRouteCheck.BeginFromJob(Job, Version);
    }

    static void ArmLook(bool blockout)
    {
        HallOfFacesCandidate.ArmLook();
        var baseline = RoomStudioPlayTest.SceneSetup;
        RoomStudioPlayTest.SceneSetup = root =>
        {
            baseline(root);
            RenderSettings.ambientLight = new Color(.43f, .44f, .45f);
            if (!blockout)
                foreach (var backdrop in root.transform.Cast<Transform>().Where(t => t.name.StartsWith("Studio socket backdrop")))
                    foreach (var renderer in backdrop.GetComponentsInChildren<MeshRenderer>())
                        renderer.sharedMaterial = ThemedStone("Castle", "Wall");
            if (!blockout) return;
            foreach (var light in root.GetComponentsInChildren<Light>(true)) light.enabled = false;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.name.Contains("shaft planes")) renderer.enabled = false;
            }
            var key = new GameObject("Blockout neutral key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(.97f, .96f, .93f);
            key.intensity = .80f;
            key.transform.rotation = Quaternion.Euler(35, 210, 0);
            foreach (float z in new[] { -10f, -4f, 2f, 8f, 12f })
            {
                var bounce = new GameObject("Blockout neutral bounce").AddComponent<Light>();
                bounce.type = LightType.Point;
                bounce.intensity = 4.5f;
                bounce.range = 9.5f;
                bounce.transform.position = V(0, 5.2f, z);
            }
        };
    }

    struct View
    {
        public string name, resolve;
        public Vector3 eye, target;
        public float fov;
        public View(string name, Vector3 eye, Vector3 target, float fov, string resolve = null)
        {
            this.name = name; this.eye = eye; this.target = target; this.fov = fov; this.resolve = resolve;
        }
    }

    static void CaptureViews(string prefix)
    {
        var entrance = new View("entrance", V(0,1.7f,-13.6f), V(2,2.4f,0), 62);
        var views = prefix == "B" ? new[] { entrance,
            new View("overview", V(-2.7f,4.2f,-11.9f), V(1.2f,3.8f,1.6f), 69),
            new View("keeper_in_light", V(3.12f,1.7f,-6.1f), V(5.5f,4.05f,-4f), 71),
            new View("cuff", V(4.3f,2.63f,-5.6f), V(6.10f,2.33f,-4.24f), 38),
            new View("grille_before", V(6.6f,5.23f,8.1f), V(6.6f,5.17f,9.7f), 56),
            new View("grille_after", V(6.6f,5.23f,8.1f), V(6.6f,5.17f,9.7f), 56, "Touch the gold band"),
            new View("reliquary_before", V(6.21f,5.18f,10.95f), V(5.7f,4.5f,12.6f), 58),
            new View("reliquary_after", V(6.21f,5.18f,10.95f), V(5.7f,4.5f,12.6f), 58, "Lift the urn lid"),
            new View("memorial_niche", V(6.6f,5.24f,8.8f), V(5.78f,4.88f,12.8f), 58)
        } : new[] { entrance };
        var player = Object.FindAnyObjectByType<PlayerController>();
        foreach (var renderer in player.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
        var camera = new GameObject("Hall art evidence camera").AddComponent<Camera>();
        camera.CopyFrom(Camera.main);
        camera.enabled = false;
        var actions = Object.FindObjectsByType<TempleRoomAction>().ToDictionary(a => a.name);
        var log = new List<string>();
        int index = 0;
        bool background = Application.runInBackground;
        Application.runInBackground = true;
        double wait = EditorApplication.timeSinceStartup + 1.15;
        EditorApplication.update += Tick;

        void Tick()
        {
            try
            {
                if (!EditorApplication.isPlaying) { Done("FAIL Play stopped early"); return; }
                if (EditorApplication.timeSinceStartup < wait) return;
                if (index == views.Length) { Done("PASS Unity Play camera"); return; }
                var view = views[index];
                if (view.resolve != null && !actions[view.resolve].Resolved)
                {
                    actions[view.resolve].Interact();
                    if (!actions[view.resolve].Resolved) throw new InvalidOperationException(view.resolve);
                    log.Add(view.resolve + " resolved for still capture");
                    wait = EditorApplication.timeSinceStartup + 1.7;
                    return;
                }
                camera.transform.SetPositionAndRotation(view.eye, Quaternion.LookRotation(view.target - view.eye));
                camera.fieldOfView = view.fov;
                string suffix = prefix == "B" ? (index == 0 ? "_final" : "") : "_blockout";
                string path = Evidence + "/" + prefix + "_" + view.name + suffix + ".png";
                Render(camera, path);
                log.Add(path + " eye=" + view.eye.ToString("F3") + " aim=" + view.target.ToString("F3") + " vfov=" + view.fov);
                index++;
                wait = EditorApplication.timeSinceStartup + .18;
            }
            catch (Exception e) { Done("FAIL " + e); }
        }

        void Done(string result)
        {
            EditorApplication.update -= Tick;
            Application.runInBackground = background;
            log.Add(result);
            File.WriteAllLines(Report + "/" + prefix + "_capture.log", log);
            EditorApplication.ExitPlaymode();
        }
    }

    static void Render(Camera camera, string path)
    {
        var rt = RenderTexture.GetTemporary(1280, 720, 24);
        var previous = RenderTexture.active;
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Object.Destroy(image);
        }
    }
}

