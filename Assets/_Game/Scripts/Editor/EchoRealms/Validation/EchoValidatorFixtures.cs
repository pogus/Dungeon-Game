using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Shirel.EchoRealms.Validation
{
    [InitializeOnLoad]
    public static partial class EchoValidatorFixtures
    {
        internal const string Draft = "Assets/_Game/Rooms/StudioDrafts/EchoValidatorFixtures";
        internal const string Evidence = "Docs/Hub/EchoRealms/evidence/B3";
        const string Bake = "Assets/_Game/Art/Environment/EchoRealms/BakeFixture";
        const string PlayScene = Draft + "/Presentation.unity";
        const string Armed = "Shirel.Echo.B3.Presentation";
        const string Restore = "Shirel.Echo.B3.Restore";

        static EchoValidatorFixtures()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (!SessionState.GetBool(Armed, false)) return;
                if (state == PlayModeStateChange.EnteredPlayMode)
                    EditorApplication.delayCall += StartPresentation;
                if (state == PlayModeStateChange.EnteredEditMode) RestorePlay();
            };
        }

        [MenuItem("Tools/Reliquary/Echo B3/Build fixtures")]
        public static void Build()
        {
            RequireEditMode();
            if (!AssetDatabase.IsValidFolder(Draft))
                AssetDatabase.CreateFolder("Assets/_Game/Rooms/StudioDrafts", "EchoValidatorFixtures");
            Directory.CreateDirectory(Evidence);
            var prior = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            RoomDefinition reference;
            try
            {
                SceneManager.SetActiveScene(scene);
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(.32f, .32f, .32f);
                var room = CreateRoom();
                var plan = Plan();
                reference = SaveRoom(room, "Reference", plan);
                room.transform.Find("Alcove/Side partition").gameObject.SetActive(false);
                SaveRoom(room, "Bypass", plan);
                Object.DestroyImmediate(room);
                BuildPresentation(scene, reference);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (prior.IsValid() && prior.isLoaded) SceneManager.SetActiveScene(prior);
            }
            BuildStudio(reference);
        }

        static GameObject CreateRoom()
        {
            var stone = Material("Ground", new Color(.49f, .55f, .44f));
            var wall = Material("Limestone", new Color(.56f, .51f, .39f));
            var dark = Material("RoofWitness", new Color(.48f, .02f, .30f));
            var blue = Material("Ford", new Color(.12f, .39f, .52f));
            var leaf = Material("Foliage", new Color(.25f, .46f, .19f));
            var brass = Material("Gate", new Color(.57f, .33f, .13f));
            var root = new GameObject("Echo validator reference");
            var binding = root.AddComponent<EchoRealmRoom>();
            var volume = new Bounds(new Vector3(0, 3.25f, 0), new Vector3(12, 7.5f, 12));
            Set(binding, o =>
            {
                o.FindProperty("profile").objectReferenceValue = Profile("CoolLook");
                o.FindProperty("cameraVolume").boundsValue = volume;
                o.FindProperty("ownsRoomLights").boolValue = true;
            });
            var ground = Child(root.transform, "Ground");
            Tile(ground, "South tile", -6, stone);
            Tile(ground, "North tile", 0, stone);
            var shell = Child(root.transform, "Shell");
            Block(shell, "West wall", new Vector3(-5.86f, 3.27f, 0), new Vector3(.28f, 6.96f, 12), wall);
            Block(shell, "East wall", new Vector3(5.86f, 3.27f, 0), new Vector3(.28f, 6.96f, 12), wall);
            foreach (int side in new[] { -1, 1 })
            {
                string face = side < 0 ? "South" : "North";
                float z = side * 5.86f;
                foreach (int x in new[] { -1, 1 })
                    Block(shell, face + " jamb " + x, new Vector3(x * 3.61f, 3.27f, z), new Vector3(4.22f, 6.96f, .28f), wall);
                Block(shell, face + " lintel", new Vector3(0, 5.38f, z), new Vector3(3, 2.76f, .28f), wall);
                Block(shell, face + " exterior background", new Vector3(0, 3.3f, side * 7.1f),
                    new Vector3(28, 8, .15f), wall, false);
                Block(shell, face + " exterior sill", new Vector3(0, -.12f, side * 6.53f),
                    new Vector3(12, .24f, 1.06f), stone, false);
                var socket = Child(root.transform, face + " socket");
                socket.localPosition = Vector3.forward * (side * 6f);
                socket.localRotation = Quaternion.Euler(0, side > 0 ? 0f : 180f, 0);
                socket.gameObject.AddComponent<ConnectionSocket>().SetWallSide(side > 0
                    ? ConnectionSocket.WallSide.North : ConnectionSocket.WallSide.South);
            }
            Block(shell, "Safe inner roof", new Vector3(0, 6.78f, 0), new Vector3(12, .06f, 12), wall, false);
            Block(shell, "Roof witness", new Vector3(0, 6.94f, 0), new Vector3(12, .12f, 12), dark);
            // Backup boundary for the ID test. The negative control can expose the roof without changing collision.
            Block(shell, "Exterior cap", new Vector3(0, 7.3f, 0), new Vector3(24, .12f, 24), dark, false);

            var water = GameObject.CreatePrimitive(PrimitiveType.Quad);
            water.name = "Water";
            water.transform.SetParent(root.transform, false);
            water.transform.SetLocalPositionAndRotation(new Vector3(4, -.04f, 0), Quaternion.Euler(90, 0, 0));
            water.transform.localScale = new Vector3(.9f, 2, 1);
            water.GetComponent<MeshRenderer>().sharedMaterial = blue;
            Object.DestroyImmediate(water.GetComponent<Collider>());
            Block(root.transform, "Rock A", new Vector3(1.7f, .23f, -3f), new Vector3(.68f, .46f, .54f), stone);
            Block(root.transform, "Rock B", new Vector3(2.45f, .23f, -2f), new Vector3(.68f, .46f, .54f), wall);
            Block(root.transform, "Foliage", new Vector3(-1.6f, .72f, -2f), new Vector3(.42f, 1.44f, .45f), leaf, false);
            Child(root.transform, "Habitat marker").localPosition = new Vector3(0, 0, -2.35f);

            var ramp = Block(root.transform, "Run-up", new Vector3(-3.9f, .113f, -2.4f),
                new Vector3(1.6f, .16f, 1.35f), wall);
            ramp.transform.localRotation = Quaternion.Euler(-8.5f, 0, 0);
            Block(root.transform, "Ramp landing", new Vector3(-3.9f, .14f, -1.28f), new Vector3(1.6f, .28f, .9f), wall);
            Block(root.transform, "Landing step", new Vector3(-3.9f, .0575f, -.66f), new Vector3(1.6f, .115f, .34f), wall);
            // The through route crosses a low solid deck and both transitions back to the terrain.
            Block(root.transform, "Bridge deck", new Vector3(0, .046f, 1.6f), new Vector3(1.7f, .092f, 1.65f), wall);

            var alcove = Child(root.transform, "Alcove");
            Block(alcove, "Side partition", new Vector3(-2.61f, 3.37f, 4.42f), new Vector3(.18f, 6.74f, 2.88f), wall);
            Block(alcove, "Gate top", new Vector3(-4.21f, 5.59f, 3.22f), new Vector3(3.02f, 2.32f, .16f), wall);
            var gate = Block(alcove, "Gate", new Vector3(-4.21f, 2.22f, 3.05f), new Vector3(3.02f, 4.44f, .16f), brass);
            var action = Child(root.transform, "Raise the alcove gate");
            action.localPosition = new Vector3(-3.75f, 1.10f, 2.86f);
            Set(action.gameObject.AddComponent<TempleRoomAction>(), o =>
            {
                o.FindProperty("prompt").stringValue = "Raise the alcove gate";
                o.FindProperty("movingPart").objectReferenceValue = gate.transform;
                o.FindProperty("travel").vector3Value = Vector3.up * 2.25f;
            });
            return root;
        }

        static EchoValidationPlan Plan()
        {
            var main = Band("Through route", 1.45f, new Vector3(0, 0, -5.8f), new Vector3(0, 0, 5.8f));
            var ramp = Band("Ramp and landing stair", 1.25f, new Vector3(-3.9f, .15f, -2.98f),
                new Vector3(-3.9f, .28f, -1.32f), new Vector3(-3.9f, .11f, -.65f));
            return new EchoValidationPlan
            {
                ground = "Ground", bakePlan = Bake + "/FixturePlan.asset", bakeManifest = Bake + "/Baked/manifest.json",
                hiddenSurfaces = new[] { "Shell/Roof witness", "Shell/Exterior cap" },
                routes = new[] { main, Band("Ramp access", 1.45f, new Vector3(-3.9f, 0, -4f), new Vector3(-3.9f, 0, .4f)) },
                seams = new[] { Band("Paired tile border", .2f, new Vector3(-2, 0, 0), new Vector3(2, 0, 0)) },
                features = new[] { Band("Bridge deck", 1.3f, new Vector3(0, .09f, .78f), new Vector3(0, .09f, 2.42f)), ramp },
                waters = new[] { new EchoValidationPlan.Water { surface = "Water", level = -.04f,
                    exits = new[] { new Vector3(2.8f, 0, 0), new Vector3(5.20f, 0, 0) } } },
                habitatMarkers = new[] { "Habitat marker" },
                props = new[] { Prop("Rock A"), Prop("Rock B"), Prop("Foliage", true) }
            };
        }

        static EchoValidationPlan.Band Band(string name, float width, params Vector3[] points) =>
            new() { name = name, width = width, points = points };

        static EchoValidationPlan.Organic Prop(string name, bool foliage = false) => new()
        {
            path = name, vegetation = foliage,
            contacts = new[] { new Vector3(0, -.5f, 0), new Vector3(-.25f, -.5f, 0), new Vector3(.25f, -.5f, .2f) }
        };

        static float Height(float x) => -.18f * Mathf.Clamp01((1f - Mathf.Abs(x - 4f)) * 2);

        static void Tile(Transform parent, string name, float start, Material material)
        {
            const int stride = 25, rows = 13;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            for (int z = 0; z < rows; z++)
            for (int x = 0; x < stride; x++)
            {
                var px = -6f + x * .5f;
                vertices.Add(new Vector3(px, Height(px), start + z * .5f));
                normals.Add(new Vector3(Height(px - .5f) - Height(px + .5f), 1, 0).normalized);
                if (x == stride - 1 || z == rows - 1) continue;
                int i = z * stride + x;
                triangles.AddRange(new[] { i, i + stride, i + 1, i + 1, i + stride, i + stride + 1 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            string path = Draft + "/" + name.Replace(" ", "") + ".asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) is Mesh saved && saved)
            {
                saved.Clear();
                saved.SetVertices(vertices);
                saved.SetNormals(normals);
                saved.SetTriangles(triangles, 0);
                EditorUtility.SetDirty(saved);
                AssetDatabase.SaveAssetIfDirty(saved);
                Object.DestroyImmediate(mesh);
                mesh = saved;
            }
            else AssetDatabase.CreateAsset(mesh, path);
            var t = Child(parent, name);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            t.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        static RoomDefinition SaveRoom(GameObject root, string name, EchoValidationPlan plan)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Draft + "/" + name + ".prefab");
            if (!prefab) throw new IOException("Could not save " + name);
            string path = Draft + "/" + name + ".asset";
            var definition = AssetDatabase.LoadAssetAtPath<RoomDefinition>(path);
            if (!definition)
            {
                definition = ScriptableObject.CreateInstance<RoomDefinition>();
                AssetDatabase.CreateAsset(definition, path);
            }
            Set(definition, o =>
            {
                o.FindProperty("roomName").stringValue = "Echo B3 " + name;
                o.FindProperty("roomPrefab").objectReferenceValue = prefab;
                o.FindProperty("roomWidth").floatValue = 12f;
                o.FindProperty("roomDepth").floatValue = 12f;
                o.FindProperty("roomHeight").floatValue = 7f;
                o.FindProperty("usePlacementFootprint").boolValue = true;
                o.FindProperty("placementFootprint").boundsValue =
                    new Bounds(new Vector3(0, 3.25f, 0), new Vector3(12, 7.5f, 12));
            });
            AssetDatabase.SaveAssetIfDirty(definition);
            File.WriteAllText(Draft + "/" + name + ".echo-validation.json", JsonUtility.ToJson(plan, true));
            return definition;
        }

        static Transform Child(Transform parent, string name)
        {
            var item = new GameObject(name).transform;
            item.SetParent(parent, false);
            return item;
        }

        static GameObject Block(Transform parent, string name, Vector3 position, Vector3 size, Material material, bool solid = true) =>
            EchoFixture.Block(parent, name, position, size, material, solid);

        static Material Material(string name, Color color)
        {
            string path = Draft + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", .2f);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        static EchoRealmProfile Profile(string name) =>
            AssetDatabase.LoadAssetAtPath<EchoRealmProfile>(EchoFixture.Draft + "/" + name + ".asset");

        static void Set(Object target, Action<SerializedObject> apply)
        {
            var serialized = new SerializedObject(target);
            apply(serialized);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void RequireEditMode()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Run the B3 fixture tool in idle Edit mode.");
        }
    }
}
