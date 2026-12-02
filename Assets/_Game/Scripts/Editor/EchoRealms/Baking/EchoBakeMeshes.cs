using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Shirel.EchoRealms.Geometry;

namespace Shirel.EchoRealms.Baking
{
    internal static class EchoBakeMeshes
    {
        internal static Mesh Tile(EchoBakeField field, int x0, int z0, int width, int length)
        {
            int stride = width + 1;
            var vertices = new Vector3[stride * (length + 1)];
            var normals = new Vector3[vertices.Length];
            var uv = new Vector2[vertices.Length];
            var tris = new[] {new List<int>(), new List<int>(), new List<int>()};

            for (int z = 0; z <= length; z++)
            for (int x = 0; x <= width; x++)
            {
                int i = z * stride + x;
                var p = field.Vertex(x0 + x, z0 + z);
                vertices[i] = p;
                normals[i] = field.Normal(x0 + x, z0 + z);
                uv[i] = new Vector2(p.x / field.Plan.size.x, p.z / field.Plan.size.y);
            }

            void Triangle(int a, int b, int c)
            {
                int slot = field.Surface(EchoBakeField.Flat((vertices[a] + vertices[b] + vertices[c]) / 3f));
                tris[slot].Add(a);
                tris[slot].Add(b);
                tris[slot].Add(c);
            }

            for (int z = 0; z < length; z++)
            for (int x = 0; x < width; x++)
            {
                int i = z * stride + x;
                Triangle(i, i + stride, i + 1);
                Triangle(i + 1, i + stride, i + stride + 1);
            }

            var mesh = Allocate($"Tile_{x0:D3}_{z0:D3}", vertices.Length);
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.subMeshCount = tris.Length;
            for (int i = 0; i < tris.Length; i++) mesh.SetTriangles(tris[i], i, false);
            mesh.RecalculateBounds();
            return mesh;
        }

        // Clip the wet surface against the actual collision triangles, following
        // ValleyRiverB1's level + burial - ground fitted-shore field.
        internal static Mesh Water(EchoBakeField field, int index)
        {
            const float burial = .015f;
            EchoLine line = field.Streams[index];
            EchoWater source = field.Plan.waters[index];
            var signed = new float[(field.X + 1) * (field.Z + 1)];
            var wetPoints = new Vector3[signed.Length];
            var waterUv = new Vector2[signed.Length];

            for (int i = 0; i < signed.Length; i++)
            {
                var p = field.Vertex(i);
                var h = line.Nearest(EchoBakeField.Flat(p));
                signed[i] = Mathf.Min(h.level + burial - p.y, h.width + source.bankBlend - h.distance,
                    h.station - .01f, line.Length - h.station - .01f);
                if (Mathf.Abs(signed[i]) < .00001f) signed[i] = -.00001f;
                wetPoints[i] = new Vector3(p.x, h.level, p.z);
                waterUv[i] = new Vector2(h.lateral / (2 * h.width) + .5f, h.station);
            }

            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var colors = new List<Color>();
            var tris = new List<int>();
            var indices = new Dictionary<(int, int), int>();
            var poly = new int[4];

            int Point(int a, int b)
            {
                if (b < a) (a, b) = (b, a);
                if (indices.TryGetValue((a, b), out int idx)) return idx;
                idx = vertices.Count;
                indices.Add((a, b), idx);
                float t = a == b ? 0f : signed[a] / (signed[a] - signed[b]);
                vertices.Add(Vector3.LerpUnclamped(wetPoints[a], wetPoints[b], t));
                uv.Add(Vector2.LerpUnclamped(waterUv[a], waterUv[b], t));
                float depth = a == b ? wetPoints[a].y - field.Vertex(a).y : 0f;
                colors.Add(new Color(.35f * (1f - Mathf.Clamp01(depth / .11f)), 0,
                    Mathf.Lerp(.25f, .8f, Mathf.Clamp01(depth / .12f))));
                return idx;
            }

            void Clip(int a, int b, int c)
            {
                int count = 0;
                void Edge(int start, int end)
                {
                    bool inside = signed[start] > 0;
                    if (inside) poly[count++] = Point(start, start);
                    if (inside != (signed[end] > 0)) poly[count++] = Point(start, end);
                }

                Edge(a, b);
                Edge(b, c);
                Edge(c, a);
                for (int i = 1; i < count - 1; i++)
                {
                    tris.Add(poly[0]);
                    tris.Add(poly[i]);
                    tris.Add(poly[i + 1]);
                }
            }

            for (int z = 0; z < field.Z; z++)
            for (int x = 0; x < field.X; x++)
            {
                int a = field.Index(x, z);
                int b = field.Index(x, z + 1);
                Clip(a, b, a + 1);
                Clip(a + 1, b, b + 1);
            }
            if (tris.Count == 0) throw new InvalidOperationException($"Water {index} has no wet area.");
            var mesh = Allocate($"Water_{index:D2}", vertices.Count);
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }

        static Mesh Allocate(string name, int count) =>
            new() { name = name, indexFormat = count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16 };
    }
}
