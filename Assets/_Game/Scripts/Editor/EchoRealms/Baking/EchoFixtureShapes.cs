using System;
using System.Collections.Generic;
using UnityEngine;
using Shirel.EchoRealms.Geometry;

namespace Shirel.EchoRealms.Baking
{
    internal static class EchoFixtureShapes
    {
        internal static EchoScatterVariant Rock(string name, Material material, float radius, float height, int seed,
            Func<GameObject, string, GameObject> savePrefab)
        {
            const int sides = 7;
            var random = new System.Random(seed);
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var feet = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = 2 * Mathf.PI * i / sides;
                float r = Mathf.Lerp(.56f, .85f, (float)random.NextDouble()) * radius;
                feet[i] = new Vector3(Mathf.Cos(angle) * r, 0, Mathf.Sin(angle) * r);
                vertices.Add(feet[i]);
            }
            for (int i = 0; i < sides; i++)
                vertices.Add(feet[i] * 1.08f + Vector3.up * height * Mathf.Lerp(.26f, .53f, (float)random.NextDouble()));
            for (int i = 0; i < sides; i++)
                vertices.Add(feet[i] * .53f + new Vector3(.055f, height * Mathf.Lerp(.78f, .98f, (float)random.NextDouble()), -.02f));

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                for (int ring = 0; ring < 2; ring++)
                {
                    int r = ring * sides;
                    triangles.AddRange(new[] {r+i, r+i+sides, r+next, r+next, r+i+sides, r+next+sides});
                }
            }
            for (int i = 1; i < sides - 1; i++)
            {
                triangles.AddRange(new[] {0, i, i+1, 2*sides, 2*sides+i+1, 2*sides+i});
            }
            var root = new GameObject(name);
            Add(root, SaveMesh(name, vertices, triangles), new[] {material}, true);
            return new EchoScatterVariant {prefab = savePrefab(root, name), feet = feet, radius = radius};
        }

        internal static EchoScatterVariant Herb(string name, Material material, float height, int seed,
            Func<GameObject, string, GameObject> savePrefab)
        {
            var random = new System.Random(seed);
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int blade = 0; blade < 7; blade++)
            {
                float a = blade * 2.399963f;
                var along = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var side = Vector3.Cross(Vector3.up, along);
                float y = height * Mathf.Lerp(.36f, 1, (float)random.NextDouble());
                float width = Mathf.Lerp(.025f, .055f, (float)random.NextDouble());
                int i = vertices.Count;
                vertices.Add(Vector3.zero);
                vertices.Add(y*.65f*Vector3.up + y*.18f*along - side*width);
                vertices.Add(y*.65f*Vector3.up + y*.18f*along + side*width);
                vertices.Add(y*Vector3.up + y*.36f*along);
                triangles.AddRange(new[] {i, i+1, i+2, i+1, i+3, i+2});
            }

            var root = new GameObject(name);
            Add(root, SaveMesh(name, vertices, triangles), new[] {material}, false);
            return new EchoScatterVariant {prefab = savePrefab(root, name), radius = .34f};
        }

        internal static GameObject Cave(Material stone, Material bands, Func<GameObject, string, GameObject> savePrefab)
        {
            const string name = "FittedCave";
            const int around = 12;
            float[] x = {0, 1.1f, 3.2f, 5.1f, 7.9f, 10.1f, 12.1f, 14f};
            float[] roof = {3.8f, 4.12f, 3.82f, 3.32f, 3.55f, 4.10f, 4.0f, 3.62f};
            float[] widths = {2.86f, 2.92f, 2.83f, 2.72f, 2.80f, 2.86f, 2.90f, 2.81f};
            var vertices = new List<Vector3>();
            var dark = new List<int>();
            var light = new List<int>();

            Vector3 Point(int slice, int segment, bool outside)
            {
                float arc = Mathf.PI * segment / around;
                float wave = 1 + .038f * Mathf.Sin(segment * 3.22f + slice * 1.99f);
                float sideways = Mathf.Cos(arc) * (widths[slice] + (outside ? .30f : 0)) * wave;
                float y = (outside ? .26f : .45f) + Mathf.Sin(arc) * (roof[slice] + (outside ? .69f : 0)) * wave;
                return new Vector3(x[slice], y, sideways);
            }

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, List<int> tris)
            {
                int i = vertices.Count;
                vertices.AddRange(new[] {a,b,c,d});
                if (Vector3.Dot(Vector3.Cross(b-a,c-a), facing) > 0)
                    tris.AddRange(new[] {i,i+1,i+2,i,i+2,i+3});
                else
                    tris.AddRange(new[] {i,i+2,i+1,i,i+3,i+2});
            }

            for (int j = 0; j < around; j++)
            {
                float arc = Mathf.PI * (j+.5f) / around;
                var outward = new Vector3(0, Mathf.Sin(arc), Mathf.Cos(arc));
                for (int i = 0; i < x.Length - 1; i++)
                {
                    Quad(Point(i,j,false), Point(i+1,j,false), Point(i+1,j+1,false), Point(i,j+1,false), -outward, dark);
                    Quad(Point(i,j,true), Point(i+1,j,true), Point(i+1,j+1,true), Point(i,j+1,true),
                        outward, j == 2 || j == 9 ? light : dark);
                }
                Quad(Point(0,j,false), Point(0,j+1,false), Point(0,j+1,true), Point(0,j,true), Vector3.left, light);
                int end = x.Length - 1;
                Quad(Point(end,j,false), Point(end,j+1,false), Point(end,j+1,true), Point(end,j,true), Vector3.right, light);
            }
            for (int i = 0; i < x.Length - 1; i++)
            foreach (int side in new[] {0, around})
                Quad(Point(i,side,false), Point(i+1,side,false), Point(i+1,side,true), Point(i,side,true), Vector3.down, dark);

            var root = new GameObject(name);
            Add(root, SaveMesh(name, vertices, dark, light), new[] {stone, bands}, true);
            return savePrefab(root, name);
        }

        internal static GameObject Perimeter(Material stone, Func<GameObject, string, GameObject> savePrefab)
        {
            var root = new GameObject("Perimeter");
            void Wall(string label, Vector3 center, Vector3 size)
            {
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = label;
                wall.transform.SetParent(root.transform, false);
                wall.transform.localPosition = center;
                wall.transform.localScale = size;
                wall.GetComponent<MeshRenderer>().sharedMaterial = stone;
            }

            Wall("West retaining edge", new Vector3(.35f,.85f,40), new Vector3(.70f,2.4f,80));
            Wall("East retaining edge", new Vector3(79.65f,.85f,40), new Vector3(.70f,2.4f,80));
            Wall("South retaining edge", new Vector3(40,.85f,.35f), new Vector3(78.60f,2.4f,.70f));
            Wall("North retaining edge", new Vector3(40,.85f,79.65f), new Vector3(78.60f,2.4f,.70f));
            return savePrefab(root, "Perimeter");
        }

        static Mesh SaveMesh(string name, List<Vector3> vertices, params List<int>[] submeshes)
        {
            var mesh = new Mesh {name = name};
            mesh.SetVertices(vertices);
            mesh.subMeshCount = submeshes.Length;
            for (int i = 0; i < submeshes.Length; i++) mesh.SetTriangles(submeshes[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return EchoBaker.Save(mesh, $"{EchoBakeFixture.Folder}/{name}.asset");
        }

        static void Add(GameObject root, Mesh mesh, Material[] materials, bool solid)
        {
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            root.AddComponent<MeshRenderer>().sharedMaterials = materials;
            if (solid) root.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
    }
}
