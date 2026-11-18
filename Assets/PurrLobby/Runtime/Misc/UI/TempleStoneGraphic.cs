using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PurrLobby
{
    // Two canvas meshes keep the sandstone and the soft light over the joints independently batched.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TempleStoneGraphic : MaskableGraphic
    {
        private const int Rows = 5;
        private const int Columns = 5;
        // One joint per course, from the floor to the lintel. The middle course carries the seal.
        private static readonly float[] GateJoints = { 0.415f, 0.585f, 0.5f, 0.425f, 0.58f };

        private sealed class Block
        {
            public Vector2[] Outline;
            public float Side;
            public float Tone;
            public float Seed;
        }

        private sealed class RunePath
        {
            public Vector2[] Points;
            public float[] Distances;
            public float Origin;
            public float Strength;
        }

        private readonly List<Block> blocks = new();
        private readonly List<RunePath> jointPaths = new();
        private RunePath gatePath;
        private Texture2D surface;
        private float close;
        private float release;
        private float charge;
        private float light;
        private float jointLight = 1f;
        private float flowTime;
        public override Texture mainTexture => surface != null ? surface : base.mainTexture;

        public void Initialize(Texture2D texture)
        {
            surface = texture;
            raycastTarget = false;
            if (surface == null)
            {
                gatePath = BuildGatePath();
                BuildJointPaths();
            }
            else for (int row = 0; row < Rows; row++)
            {
                for (int column = -1; column <= Columns; column++)
                {
                    float left = Joint(row, column);
                    float right = Joint(row, column + 1);
                    if (right <= 0f || left >= 1f) continue;
                    blocks.Add(CreateBlock(row, column, left, right));
                }
            }
            SetMaterialDirty();
            SetVerticesDirty();
        }

        public void SetPose(float closing, float opening)
        {
            if (close == closing && release == opening) return;
            close = closing;
            release = opening;
            SetVerticesDirty();
        }

        public void SetCharge(float progress, float intensity, float time, float jointIntensity = 1f)
        {
            charge = progress;
            light = intensity;
            flowTime = time;
            jointLight = jointIntensity;
            SetVerticesDirty();
        }

        private static float Joint(int row, int column)
        {
            float split = GateJoints[row];
            if (column == 2) return split;
            float offset = (row % 2 == 0 ? -0.06f : 0.028f) + (row - 2) * 0.008f;
            float x = column / (float)Columns + offset + Mathf.Sin(column * 8.2f + row * 5.3f) * 0.034f;
            if (column == 1) return Mathf.Min(x, split - 0.07f);
            if (column == 3) return Mathf.Max(x, split + 0.07f);
            return x;
        }

        private static float Bed(int row, float x) =>
            row / (float)Rows + Mathf.Sin(x * 15.5f + row * 2.4f) * 0.008f + Mathf.Sin(x * 37f + row) * 0.004f;

        private static Block CreateBlock(int row, int column, float left, float right)
        {
            float seed = Mathf.Repeat(Mathf.Sin(row * 44.71f + column * 15.3f) * 53.67f, 1f);
            const float joint = 0.0028f;
            left += joint;
            right -= joint;
            float nick = Mathf.Min(Mathf.Lerp(0.006f, 0.017f, seed), (right - left) * 0.19f);
            float bottomLeft = Bed(row, left) + joint;
            float bottomRight = Bed(row, right) + joint;
            float topLeft = Bed(row + 1, left) - joint;
            float topRight = Bed(row + 1, right) - joint;
            var outline = new[]
            {
                new Vector2(left + nick, bottomLeft),
                new Vector2(right - nick * 1.4f, bottomRight),
                new Vector2(right, bottomRight + nick * 1.5f),
                new Vector2(right, topRight - nick),
                new Vector2(right - nick, topRight),
                new Vector2(left + nick * 1.3f, topLeft),
                new Vector2(left, topLeft - nick * 1.3f),
                new Vector2(left, bottomLeft + nick)
            };

            return new Block
            {
                Outline = outline,
                Side = column < 2 ? -1f : 1f,
                Tone = Mathf.Lerp(0.63f, 0.97f, seed),
                Seed = seed
            };
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            if (surface == null)
            {
                if (charge > 0f && light > 0f && jointLight > 0f && release == 0f)
                {
                    foreach (var joint in jointPaths) DrawPath(mesh, rect, joint);
                    DrawPath(mesh, rect, gatePath);
                }
                DrawSeal(mesh, rect, -1f);
                DrawSeal(mesh, rect, 1f);
                return;
            }

            DrawMortar(mesh, rect, -1f);
            DrawMortar(mesh, rect, 1f);
            foreach (var block in blocks)
                DrawFace(mesh, rect, block, GateOffset(block.Side));
        }

        private Vector2 GateOffset(float side)
        {
            float approach = 1f - Mathf.SmoothStep(0f, 1f, close);
            float travel = Mathf.SmoothStep(0f, 1f, release);
            return Vector2.right * (side * 0.62f * (approach + travel));
        }

        private static void DrawFace(VertexHelper mesh, Rect rect, Block block, Vector2 offset)
        {
            var polygon = block.Outline;
            Vector2 center = Vector2.zero;
            foreach (Vector2 p in polygon) center += p;
            center /= polygon.Length;
            int first = mesh.currentVertCount;
            var face = new Color(block.Tone, block.Tone * 0.86f, block.Tone * 0.72f);
            AddStoneVertex(center, face);
            for (int i = 0; i < polygon.Length; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % polygon.Length];
                Vector2 innerA = Vector2.Lerp(a, center, 0.072f);
                Vector2 innerB = Vector2.Lerp(b, center, 0.072f);
                float topLight = (a.x - b.x) / Mathf.Max(0.001f, (a - b).magnitude);
                Color bevel = face * Mathf.Lerp(0.32f, 1.22f, topLight * 0.5f + 0.5f);
                bevel.a = 1f;
                int edge = mesh.currentVertCount;
                AddStoneVertex(a, bevel);
                AddStoneVertex(b, bevel);
                AddStoneVertex(innerB, face);
                AddStoneVertex(innerA, face);
                mesh.AddTriangle(edge, edge + 2, edge + 1);
                mesh.AddTriangle(edge, edge + 3, edge + 2);
                mesh.AddTriangle(first, edge + 2, edge + 3);
            }

            void AddStoneVertex(Vector2 point, Color color)
            {
                Vector2 uv = (point - center) * 1.65f + new Vector2(0.28f + block.Seed * 0.44f, 0.3f + block.Seed * 0.38f);
                mesh.AddVert(Pixel(rect, point + offset), color, uv);
            }
        }

        private void DrawMortar(VertexHelper mesh, Rect rect, float side)
        {
            Vector2 offset = GateOffset(side);
            var dark = new Color(0.065f, 0.057f, 0.047f);
            for (int row = 0; row < Rows; row++)
            {
                float split = GateJoints[row] + side * 0.0014f;
                float left = side < 0f ? -0.1f : split;
                float right = side < 0f ? split : 1.1f;
                float bottom = row / (float)Rows - 0.008f;
                float top = (row + 1) / (float)Rows + 0.008f;
                int i = mesh.currentVertCount;
                mesh.AddVert(Pixel(rect, new Vector2(left, bottom) + offset), dark, Vector2.zero);
                mesh.AddVert(Pixel(rect, new Vector2(left, top) + offset), dark, Vector2.up);
                mesh.AddVert(Pixel(rect, new Vector2(right, top) + offset), dark, Vector2.one);
                mesh.AddVert(Pixel(rect, new Vector2(right, bottom) + offset), dark, Vector2.right);
                mesh.AddTriangle(i, i + 1, i + 2);
                mesh.AddTriangle(i, i + 2, i + 3);
            }
        }

        private static RunePath BuildGatePath()
        {
            // The same joint positions drive the stone edges and the light route.
            var points = new List<Vector2> { new(GateJoints[0], -0.02f) };
            for (int row = 1; row < Rows; row++)
            {
                float from = GateJoints[row - 1];
                float to = GateJoints[row];
                const int samples = 9;
                for (int i = 0; i <= samples; i++)
                {
                    float x = Mathf.Lerp(from, to, i / (float)samples);
                    points.Add(new Vector2(x, Bed(row, x)));
                }
            }
            points.Add(new Vector2(GateJoints[^1], 1.02f));
            return MakePath(points, 0f, 1f);
        }

        private void BuildJointPaths()
        {
            // Light spreads along each bed from the gate seam, then climbs the vertical
            // joints as the light reaches them. The top course finishes last.
            for (int course = 0; course <= Rows; course++)
            {
                float start = 0.025f + course * 0.145f;
                float from = GateJoints[Mathf.Max(0, course - 1)];
                AddBedRun(0f, start + course % 2 * 0.018f);
                AddBedRun(1f, start + (1 - course % 2) * 0.045f);

                void AddBedRun(float to, float startAt)
                {
                    var points = new List<Vector2>();
                    int samples = Mathf.CeilToInt(Mathf.Abs(from - to) * 44f);
                    for (int i = 0; i <= samples; i++)
                    {
                        float x = Mathf.Lerp(from, to, (float)i / samples);
                        points.Add(new Vector2(x, VisibleBed(course, x)));
                    }
                    AddJoint(points, startAt, startAt + 0.18f, 0.77f);
                }
            }

            for (int row = 0; row < Rows; row++)
            {
                float rowStart = 0.075f + row * 0.145f;
                for (int column = 0; column <= Columns; column++)
                {
                    if (column == 2) continue;
                    float x = Joint(row, column);
                    if (x <= 0f || x >= 1f) continue;
                    AddRise(x, column);
                }
                AddRise(0.002f, -1);
                AddRise(0.998f, Columns + 1);

                void AddRise(float x, int column)
                {
                    float start = rowStart + Mathf.Abs(x - GateJoints[row]) * 0.22f;
                    float intensity = 0.60f + 0.17f * Mathf.Abs(Mathf.Sin(row * 12.1f + column * 8.3f));
                    AddJoint(new List<Vector2> { new(x, VisibleBed(row, x)), new(x, VisibleBed(row + 1, x)) },
                        start, Mathf.Min(0.96f, start + 0.19f), intensity);
                }
            }
        }

        private static float VisibleBed(int course, float x) => Mathf.Clamp(Bed(course, x), 0.002f, 0.998f);

        private void AddJoint(List<Vector2> points, float start, float end, float strength)
        {
            float gateLength = gatePath.Distances[^1];
            var path = MakePath(points, start * gateLength, strength);
            float originalSpan = path.Distances[^1] - path.Origin;
            // Keep one soft front beyond the end of a joint so the tip lights fully before opening.
            float scaledSpan = (end - start) * gateLength - 0.055f;
            for (int i = 1; i < path.Distances.Length; i++)
                path.Distances[i] = path.Origin + (path.Distances[i] - path.Origin) * scaledSpan / originalSpan;
            jointPaths.Add(path);
        }

        private static RunePath MakePath(List<Vector2> points, float origin, float strength)
        {
            var distances = new float[points.Count];
            distances[0] = origin;
            for (int i = 1; i < points.Count; i++)
            {
                Vector2 edge = points[i] - points[i - 1];
                distances[i] = distances[i - 1] + new Vector2(edge.x * 1.65f, edge.y).magnitude;
            }
            return new RunePath { Points = points.ToArray(), Distances = distances, Origin = origin, Strength = strength };
        }

        private void DrawPath(VertexHelper mesh, Rect rect, RunePath path)
        {
            float reach = charge * gatePath.Distances[^1];
            if (reach <= path.Origin) return;
            for (int i = 1; i < path.Points.Length; i++)
            {
                float startDistance = path.Distances[i - 1];
                float endDistance = path.Distances[i];
                if (startDistance >= reach) break;
                if (endDistance - startDistance < 0.0001f) continue;
                float paintedEnd = Mathf.Min(endDistance, reach);
                float fraction = (paintedEnd - startDistance) / (endDistance - startDistance);
                Vector2 start = Pixel(rect, path.Points[i - 1]);
                Vector2 end = Pixel(rect, Vector2.Lerp(path.Points[i - 1], path.Points[i], fraction));
                Glow(mesh, start, end, FlowLight(startDistance), FlowLight(paintedEnd), path.Strength);
            }

            float FlowLight(float distance)
            {
                float front = Mathf.Clamp01((reach - distance) / 0.052f);
                float phase = (distance - flowTime * 0.24f) * 5.5f;
                float current = 0.72f + 0.28f * Mathf.Pow(0.5f + 0.5f * Mathf.Cos(phase), 2f);
                return front * current * light * jointLight;
            }
        }

        private void DrawSeal(VertexHelper mesh, Rect rect, float side)
        {
            Vector2 position = Pixel(rect, new Vector2(0.5f, 0.5f) + GateOffset(side));
            float radius = Mathf.Min(rect.height, rect.width) * 0.108f;
            float surround = Mathf.Clamp01((charge - 0.45f) / 0.19f);
            float ignition = Mathf.SmoothStep(0f, 1f, (charge - 0.58f) / 0.18f) * light;
            Vector2 seam = Vector2.right * (side * 1.7f);
            Vector2 top = position + Vector2.up * radius + seam;
            Vector2 bottom = position + Vector2.down * radius + seam;
            Vector2 tip = position + Vector2.right * (radius * 0.86f * side);
            Vector2 center = position + seam;

            HalfDiamond(1.06f, new Color(0.034f, 0.025f, 0.02f));
            HalfDiamond(0.95f, new Color(0.42f, 0.32f, 0.21f), new Color(0.18f, 0.13f, 0.10f));
            HalfDiamond(0.79f, new Color(0.10f, 0.10f, 0.085f), new Color(0.055f, 0.056f, 0.055f));
            HalfDiamond(0.55f, Color.Lerp(new Color(0.15f, 0.23f, 0.22f), new Color(0.30f, 0.84f, 0.95f), ignition),
                Color.Lerp(new Color(0.07f, 0.12f, 0.13f), new Color(0.075f, 0.42f, 0.59f), ignition));
            if (light <= 0f) return;

            Trace(bottom, tip, Mathf.Clamp01(surround * 2f));
            Trace(tip, top, Mathf.Clamp01(surround * 2f - 1f));
            if (ignition > 0f)
            {
                // Short angled marks around the socket are cut into the two gate leaves.
                Vector2 mark = position + Vector2.right * (side * radius * 1.25f);
                Glow(mesh, mark + Vector2.down * radius * 0.22f, mark + Vector2.right * side * radius * 0.18f, ignition, ignition, 0.5f);
                Glow(mesh, mark + Vector2.right * side * radius * 0.18f, mark + Vector2.up * radius * 0.22f, ignition, ignition, 0.5f);
                Glow(mesh, center + Vector2.down * radius * 0.28f, center + Vector2.up * radius * 0.28f,
                    ignition * 0.7f, ignition * 0.7f, 0.8f);
            }

            void Trace(Vector2 from, Vector2 to, float amount)
            {
                if (amount <= 0f) return;
                Glow(mesh, from, Vector2.Lerp(from, to, amount), light * 0.7f, light * 0.82f, 0.85f);
            }

            void HalfDiamond(float scale, Color upper, Color lower = default)
            {
                if (lower == default) lower = upper;
                Vector2 a = Vector2.Lerp(center, top, scale);
                Vector2 b = Vector2.Lerp(center, tip, scale);
                Vector2 c = Vector2.Lerp(center, bottom, scale);
                Triangle(a, b, center, upper);
                Triangle(center, b, c, lower);
            }

            void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color)
            {
                int i = mesh.currentVertCount;
                mesh.AddVert(a, color, Vector2.zero);
                mesh.AddVert(b, color, Vector2.zero);
                mesh.AddVert(c, color, Vector2.zero);
                if (side > 0f) mesh.AddTriangle(i, i + 1, i + 2);
                else mesh.AddTriangle(i, i + 2, i + 1);
            }
        }

        private static void Glow(VertexHelper mesh, Vector2 start, Vector2 end, float from, float to, float strength)
        {
            Vector2 normal = Vector2.Perpendicular((end - start).normalized);
            Stroke(mesh, start, end, normal, 23f, new Color(0.04f, 0.44f, 0.87f, 0.39f * strength), from, to);
            Stroke(mesh, start, end, normal, 8f, new Color(0.14f, 0.70f, 1f, 0.78f * strength), from, to);
            Stroke(mesh, start, end, normal, 2.05f, new Color(0.63f, 0.94f, 1f, 0.90f * strength), from, to);
        }

        private static void Stroke(VertexHelper mesh, Vector2 start, Vector2 end, Vector2 normal,
            float width, Color color, float from, float to)
        {
            int i = mesh.currentVertCount;
            Vector2 across = normal * width;
            Color clear = new(color.r, color.g, color.b, 0f);
            Color head = new(color.r, color.g, color.b, color.a * from);
            Color tail = new(color.r, color.g, color.b, color.a * to);
            mesh.AddVert(start - across, clear, Vector2.zero);
            mesh.AddVert(start, head, Vector2.zero);
            mesh.AddVert(start + across, clear, Vector2.zero);
            mesh.AddVert(end - across, clear, Vector2.zero);
            mesh.AddVert(end, tail, Vector2.zero);
            mesh.AddVert(end + across, clear, Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 3);
            mesh.AddTriangle(i + 1, i + 4, i + 3);
            mesh.AddTriangle(i + 1, i + 2, i + 4);
            mesh.AddTriangle(i + 2, i + 5, i + 4);
        }

        private static Vector2 Pixel(Rect rect, Vector2 point) =>
            new(rect.xMin + rect.width * point.x, rect.yMin + rect.height * point.y);
    }
}
