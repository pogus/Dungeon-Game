using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using Shirel.EchoRealms.Geometry;
using Object = UnityEngine.Object;

namespace Shirel.EchoRealms.Baking
{
    public static class EchoBaker
    {
        const int ManifestSchema = 2;

        internal sealed class Tile
        {
            internal int X, Z, Width, Length;
            internal MeshFilter Filter;
            internal MeshCollider Collider;
        }

        internal sealed class Result
        {
            internal EchoBakeField Field;
            internal GameObject Root;
            internal int Columns, Rows;
            internal float Top, Bottom;
            internal readonly List<Tile> Tiles = new();
            internal readonly List<MeshFilter> Generated = new();
            internal List<EchoScatterBaker.Placement> Scatter;
            internal double Milliseconds;
        }

        [MenuItem("Tools/Reliquary/Echo B2/Bake selected plan")]
        static void BakeSelection()
        {
            var plan = Selection.activeObject as EchoBakePlan;
            if (!plan) throw new InvalidOperationException("Select an Echo Bake Plan asset.");
            string parent = Path.GetDirectoryName(AssetDatabase.GetAssetPath(plan))?.Replace('\\', '/');
            BakeToPrefab(plan, $"{parent}/{plan.name}_Baked");
        }

        public static GameObject BakeToPrefab(EchoBakePlan plan, string outputFolder)
        {
            GameObject prefab = null;
            InDraft(() =>
            {
                Result result = Build(plan);
                try { prefab = Persist(result, outputFolder, Hash(result)); }
                finally { Release(result); }
            });
            return prefab;
        }

        internal static void InDraft(Action action)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Bake in Edit mode.");
            Scene prior = SceneManager.GetActiveScene();
            Scene draft = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(draft);
                action();
            }
            finally
            {
                EditorSceneManager.CloseScene(draft, true);
                if (prior.IsValid() && prior.isLoaded) SceneManager.SetActiveScene(prior);
            }
        }

        internal static Result Build(EchoBakePlan plan)
        {
            var timer = Stopwatch.StartNew();
            var field = new EchoBakeField(plan);
            int span = plan.quadsPerTile;
            var result = new Result
            {
                Field = field,
                Root = new GameObject("BakedTerrain"),
                Columns = (field.X + span - 1) / span,
                Rows = (field.Z + span - 1) / span,
                Top = float.NegativeInfinity,
                Bottom = float.PositiveInfinity
            };

            try
            {
                var terrain = Child(result.Root.transform, "Ground tiles");
                var materials = new[] {plan.groundMaterial, plan.pathMaterial ? plan.pathMaterial : plan.groundMaterial,
                    plan.bankMaterial ? plan.bankMaterial : plan.groundMaterial};
                for (int z = 0; z < field.Z; z += span)
                for (int x = 0; x < field.X; x += span)
                {
                    int width = Math.Min(span, field.X - x), length = Math.Min(span, field.Z - z);
                    Mesh mesh = EchoBakeMeshes.Tile(field, x, z, width, length);
                    var filter = AddMesh(terrain, mesh, materials);
                    result.Generated.Add(filter);
                    var collider = filter.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh = mesh;
                    result.Tiles.Add(new Tile {X = x, Z = z, Width = width, Length = length, Filter = filter, Collider = collider});
                    result.Top = Mathf.Max(result.Top, mesh.bounds.max.y + 2f);
                    result.Bottom = Mathf.Min(result.Bottom, mesh.bounds.min.y - 2f);
                }

                var terrainMeshes = result.Tiles.Select(t => t.Collider.sharedMesh).ToArray();
                for (int i = 0; i < field.Paths.Length; i++)
                {
                    float limit = plan.paths[i].maxSlope;
                    var grade = EchoBakeChecks.MeasurePathGrade(field, i, terrainMeshes, limit);
                    if (grade.samples == 0 || grade.overDesign != 0)
                        throw new InvalidOperationException(
                            $"Path {i} has {grade.samples} route triangles and {grade.overDesign} over its {limit:F2}° grade limit (maximum {grade.maximum:F2}°).");
                }

                var waters = Child(result.Root.transform, "Fitted water");
                for (int i = 0; i < plan.waters.Length; i++)
                {
                    var filter = AddMesh(waters, EchoBakeMeshes.Water(field, i), new[] {plan.waters[i].material});
                    filter.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    result.Generated.Add(filter);
                }

                var fitted = Child(result.Root.transform, "Fitted geometry");
                foreach (var piece in plan.fitted)
                {
                    if (!piece.prefab || !PrefabUtility.IsPartOfPrefabAsset(piece.prefab))
                        throw new ArgumentException("Fitted pieces must reference persistent prefabs.");
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(piece.prefab, fitted);
                    instance.transform.SetLocalPositionAndRotation(piece.position, Quaternion.Euler(piece.euler));
                }

                Physics.SyncTransforms();
                result.Scatter = EchoScatterBaker.Build(result);
                result.Milliseconds = timer.Elapsed.TotalMilliseconds;
                return result;
            }
            catch
            {
                Release(result);
                throw;
            }
        }

        internal static void Release(Result result)
        {
            var transient = result.Generated.Select(x => x.sharedMesh)
                .Where(m => m && !EditorUtility.IsPersistent(m)).Distinct().ToArray();
            Object.DestroyImmediate(result.Root);
            foreach (Mesh mesh in transient) Object.DestroyImmediate(mesh);
        }

        internal static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        internal static MeshFilter AddMesh(Transform parent, Mesh mesh, Material[] materials)
        {
            var go = Child(parent, mesh.name).gameObject;
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
            return filter;
        }

        internal static T Save<T>(T value, string path) where T : Object
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!existing)
            {
                AssetDatabase.CreateAsset(value, path);
                return value;
            }
            EditorUtility.CopySerialized(value, existing);
            Object.DestroyImmediate(value);
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssetIfDirty(existing);
            return existing;
        }

        internal static GameObject Persist(Result result, string folder, string hash)
        {
            if (!folder.StartsWith("Assets/", StringComparison.Ordinal) ||
                folder.Split('/').Any(s => string.IsNullOrEmpty(s) || s == "." || s == ".."))
                throw new ArgumentException("Bake output must be a folder inside Assets.");
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            foreach (MeshFilter filter in result.Generated)
            {
                Mesh mesh = filter.sharedMesh;
                filter.sharedMesh = Save(mesh, $"{folder}/{mesh.name}.asset");
                if (filter.TryGetComponent(out MeshCollider collider))
                {
                    collider.sharedMesh = null;
                    collider.sharedMesh = filter.sharedMesh;
                }
            }

            var prefab = PrefabUtility.SaveAsPrefabAsset(result.Root, $"{folder}/BakedTerrain.prefab");
            if (!prefab) throw new IOException("Unable to persist the baked terrain prefab.");
            var manifest = new Manifest
            {
                schema = ManifestSchema, sha256 = hash, seed = result.Field.Plan.seed, size = result.Field.Plan.size,
                tiles = result.Tiles.Select(t => t.Filter.sharedMesh.name).ToArray(),
                waters = result.Field.Streams.Length, scatterInstances = result.Scatter.Count
            };
            string manifestPath = $"{folder}/manifest.json";
            File.WriteAllText(manifestPath, JsonUtility.ToJson(manifest, true) + "\n");
            AssetDatabase.ImportAsset(manifestPath, ImportAssetOptions.ForceSynchronousImport);
            return prefab;
        }

        [Serializable]
        sealed class Manifest
        {
            public int schema, seed, waters, scatterInstances;
            public string sha256;
            public Vector2 size;
            public string[] tiles;
        }

        internal static string SavedHash(string folder) =>
            JsonUtility.FromJson<Manifest>(File.ReadAllText($"{folder}/manifest.json")).sha256;

        internal static string Hash(Result result)
        {
            using var memory = new MemoryStream();
            using var manifest = new BinaryWriter(memory, Encoding.UTF8, true);
            using var sha = SHA256.Create();
            var dependencies = new Dictionary<string, string[]>(StringComparer.Ordinal);
            var fileHashes = new Dictionary<string, string>(StringComparer.Ordinal);
            void V(Vector3 p) { manifest.Write(p.x); manifest.Write(p.y); manifest.Write(p.z); }
            void Q(Quaternion q) { manifest.Write(q.x); manifest.Write(q.y); manifest.Write(q.z); manifest.Write(q.w); }
            void Asset(Object asset)
            {
                var path = AssetDatabase.GetAssetPath(asset);
                manifest.Write(AssetDatabase.AssetPathToGUID(path));
                long local = 0;
                if (!AssetDatabase.IsMainAsset(asset))
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string _, out local);
                manifest.Write(local);
                if (!dependencies.TryGetValue(path, out string[] files))
                {
                    files = AssetDatabase.GetDependencies(path, true).Append(path)
                        .Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal).ToArray();
                    dependencies.Add(path, files);
                }
                manifest.Write(files.Length);
                foreach (string file in files)
                {
                    manifest.Write(file);
                    if (!fileHashes.TryGetValue(file, out string fingerprint))
                    {
                        string source = ResolveAssetFile(file);
                        fingerprint = HashFile(sha, source) + HashFile(sha, source + ".meta");
                        fileHashes.Add(file, fingerprint);
                    }
                    manifest.Write(fingerprint);
                }
            }

            manifest.Write(ManifestSchema);
            manifest.Write(Application.unityVersion);
            manifest.Write(result.Field.Plan.seed);
            manifest.Write(result.Generated.Count);
            foreach (var filter in result.Generated)
            {
                Mesh mesh = filter.sharedMesh;
                manifest.Write(mesh.name);
                manifest.Write(mesh.vertexCount);
                foreach (var vertex in mesh.vertices) V(vertex);
                foreach (var normal in mesh.normals) V(normal);
                foreach (var uv in mesh.uv) { manifest.Write(uv.x); manifest.Write(uv.y); }
                foreach (var tangent in mesh.tangents) { V(tangent); manifest.Write(tangent.w); }
                foreach (var color in mesh.colors) { manifest.Write(color.r); manifest.Write(color.g); manifest.Write(color.b); manifest.Write(color.a); }
                manifest.Write(mesh.subMeshCount);
                for (int i = 0; i < mesh.subMeshCount; i++)
                {
                    int[] indices = mesh.GetIndices(i);
                    manifest.Write(indices.Length);
                    foreach (int index in indices) manifest.Write(index);
                }
                foreach (var material in filter.GetComponent<MeshRenderer>().sharedMaterials) Asset(material);
                manifest.Write(filter.GetComponent<MeshCollider>() != null);
            }

            var plan = result.Field.Plan;
            manifest.Write(plan.paths.Length);
            foreach (var path in plan.paths)
            {
                manifest.Write(path.knots.Length);
                foreach (var point in path.knots) V(point);
                manifest.Write(path.halfWidth);
                manifest.Write(path.gradeBlend);
                manifest.Write(path.maxSlope);
                manifest.Write(path.noScatterMargin);
                manifest.Write(path.collars.Length);
                foreach (var c in path.collars)
                {
                    V(c.floor);
                    manifest.Write(c.yaw);
                    manifest.Write(c.halfSize.x);
                    manifest.Write(c.halfSize.y);
                    manifest.Write(c.blend);
                }
            }
            manifest.Write(plan.fitted.Length);
            foreach (var piece in plan.fitted)
            {
                Asset(piece.prefab);
                V(piece.position);
                V(piece.euler);
            }
            manifest.Write(result.Scatter.Count);
            foreach (var item in result.Scatter)
            {
                manifest.Write(item.Rule.id);
                manifest.Write(item.TileX);
                manifest.Write(item.TileZ);
                Asset(item.Variant.prefab);
                V(item.Instance.localPosition);
                Q(item.Instance.localRotation);
                V(item.Instance.localScale);
            }
            manifest.Flush();
            memory.Position = 0;
            return Hex(sha.ComputeHash(memory));
        }

        static string Hex(byte[] bytes) => BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();

        // Use the source and importer settings on disk. Unity's importer dependency
        // hash can change when a fresh asset graph settles after an editor invocation.
        static string HashFile(HashAlgorithm sha, string path)
        {
            if (!File.Exists(path)) return "-";
            using var file = File.OpenRead(path);
            return BitConverter.ToString(sha.ComputeHash(file));
        }

        static string ResolveAssetFile(string path)
        {
            if (!path.StartsWith("Packages/", StringComparison.Ordinal)) return path;
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(path);
            if (package == null) return path;
            string prefix = $"Packages/{package.name}/";
            return Path.Combine(package.resolvedPath, path.Substring(prefix.Length));
        }

        internal static void RecordGeometry(GameObject root, string path)
        {
            var filters = root.GetComponentsInChildren<MeshFilter>();
            var colliders = root.GetComponentsInChildren<Collider>();
            var meshes = filters.Select(f => f.sharedMesh).Concat(colliders.OfType<MeshCollider>()
                .Select(c => c.sharedMesh)).Where(m => m).Distinct().ToArray();
            var renderers = root.GetComponentsInChildren<Renderer>();
            var components = root.GetComponentsInChildren<Component>().Where(c => c).ToArray();
            var materials = renderers.SelectMany(r => r.sharedMaterials).Where(m => m).Distinct().ToArray();
            var textures = materials.SelectMany(m => m.GetTexturePropertyNames().Select(p => m.GetTexture(p)))
                .Where(t => t).Distinct().ToArray();
            long Triangles(Mesh m) => m ? Enumerable.Range(0, m.subMeshCount).Sum(i => (long)m.GetIndexCount(i)) / 3 : 0;
            File.WriteAllText(path, "metric,value\n" +
                $"ground_triangles,{filters.Where(f => f.transform.parent.name == "Ground tiles").Sum(f => Triangles(f.sharedMesh))}\n" +
                $"all_mesh_filter_triangles,{filters.Sum(f => Triangles(f.sharedMesh))}\n" +
                $"collision_mesh_triangles,{colliders.OfType<MeshCollider>().Sum(c => Triangles(c.sharedMesh))}\n" +
                $"mesh_colliders,{colliders.OfType<MeshCollider>().Count()}\ncolliders,{colliders.Length}\nrenderers,{renderers.Length}\n" +
                $"unique_meshes,{meshes.Length}\nmesh_runtime_bytes,{meshes.Sum(Profiler.GetRuntimeMemorySizeLong)}\n" +
                $"unique_materials,{materials.Length}\nmaterial_runtime_bytes,{materials.Sum(Profiler.GetRuntimeMemorySizeLong)}\n" +
                $"unique_textures,{textures.Length}\ntexture_runtime_bytes,{textures.Sum(Profiler.GetRuntimeMemorySizeLong)}\n" +
                $"game_objects_runtime_bytes,{components.OfType<Transform>().Sum(t => Profiler.GetRuntimeMemorySizeLong(t.gameObject))}\n" +
                $"component_runtime_bytes,{components.Sum(Profiler.GetRuntimeMemorySizeLong)}\n");
        }
    }
}
