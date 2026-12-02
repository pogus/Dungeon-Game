using System;
using UnityEngine;
using Shirel.EchoRealms.Geometry;

namespace Shirel.EchoRealms.Baking
{
    internal sealed class EchoBakeField
    {
        internal readonly EchoBakePlan Plan;
        internal readonly EchoLine[] Paths, Streams;
        internal readonly int X, Z;
        internal readonly float Step;
        readonly float[] heights;

        internal EchoBakeField(EchoBakePlan plan)
        {
            Plan = plan;
            Step = plan.sampleSpacing;
            X = Mathf.RoundToInt(plan.size.x / Step);
            Z = Mathf.RoundToInt(plan.size.y / Step);
            if (Step < .1f || X < 2 || Z < 2 || plan.quadsPerTile < 2 ||
                Mathf.Abs(X * Step - plan.size.x) > .0001f || Mathf.Abs(Z * Step - plan.size.y) > .0001f)
                throw new ArgumentException("Bake dimensions must be positive multiples of sample spacing.");
            if (!plan.groundMaterial || (plan.heightSource && !plan.heightSource.isReadable) ||
                (plan.scatterMask && !plan.scatterMask.isReadable))
                throw new ArgumentException("Assign a ground material and use readable height and mask textures.");

            Paths = Array.ConvertAll(plan.paths, p => new EchoLine(p.knots));
            for (int p = 0; p < Paths.Length; p++)
            {
                if (plan.paths[p].halfWidth <= 0 || plan.paths[p].gradeBlend <= 0)
                    throw new ArgumentException($"Path {p} needs positive width and blend.");
                if (Paths[p].MaxSlope > plan.paths[p].maxSlope)
                    throw new ArgumentException($"Path {p} exceeds its spline grade limit.");
            }
            Streams = Array.ConvertAll(plan.waters, w =>
            {
                if (!w.spline || !w.material || w.depth <= 0 || w.bankBlend <= 0 || w.endBlend <= 0)
                    throw new ArgumentException("Water needs a spline, material, depth and positive blend distances.");
                return new EchoLine(w.spline);
            });
            heights = new float[(X + 1) * (Z + 1)];
            for (int z = 0; z <= Z; z++)
            for (int x = 0; x <= X; x++)
                heights[Index(x, z)] = Height(new Vector2(x * Step, z * Step));
        }

        internal int Index(int x, int z) => z * (X + 1) + x;
        internal Vector3 Vertex(int x, int z) => new(x * Step, heights[Index(x, z)], z * Step);
        internal Vector3 Vertex(int id) => Vertex(id % (X + 1), id / (X + 1));

        internal Vector3 Normal(int x, int z)
        {
            Vector3 a = Vertex(Math.Min(x + 1, X), z) - Vertex(Math.Max(x - 1, 0), z);
            Vector3 b = Vertex(x, Math.Min(z + 1, Z)) - Vertex(x, Math.Max(z - 1, 0));
            return Vector3.Cross(b, a).normalized;
        }

        internal float Mask(Vector2 p) => Plan.scatterMask
            ? Plan.scatterMask.GetPixelBilinear(p.x / Plan.size.x, p.y / Plan.size.y).r
            : 1f;

        internal int Surface(Vector2 p)
        {
            for (int i = 0; i < Streams.Length; i++)
            {
                var hit = Streams[i].Nearest(p);
                var w = Plan.waters[i];
                if (hit.distance <= hit.width + .7f * w.bankBlend && Streams[i].EndWeight(hit, w.endBlend) > .01f)
                    return 2;
            }
            for (int i = 0; i < Paths.Length; i++)
            {
                var path = Plan.paths[i];
                if (Paths[i].Nearest(p).distance <= path.halfWidth) return 1;
                foreach (var collar in path.collars)
                    if (CollarDistance(collar, p) < .02f) return 1;
            }
            return 0;
        }

        internal bool CanScatter(Vector2 p, float radius)
        {
            foreach (Rect r in Plan.keepOuts)
                if (p.x > r.xMin - radius && p.x < r.xMax + radius &&
                    p.y > r.yMin - radius && p.y < r.yMax + radius) return false;
            for (int i = 0; i < Paths.Length; i++)
            {
                var path = Plan.paths[i];
                float margin = radius + path.noScatterMargin;
                if (Paths[i].Nearest(p).distance <= path.halfWidth + margin) return false;
                foreach (var collar in path.collars)
                    if (CollarDistance(collar, p) <= margin) return false;
            }
            for (int i = 0; i < Streams.Length; i++)
            {
                var hit = Streams[i].Nearest(p);
                var w = Plan.waters[i];
                if (hit.distance <= hit.width + w.bankBlend + w.noScatterMargin + radius) return false;
            }
            return true;
        }

        float Height(Vector2 p)
        {
            float source = Plan.heightSource
                ? Plan.heightSource.GetPixelBilinear(p.x / Plan.size.x, p.y / Plan.size.y).r
                : 0f;
            float y = Mathf.Lerp(Plan.elevation.x, Plan.elevation.y, source);
            for (int i = 0; i < Paths.Length; i++)
            {
                var path = Plan.paths[i];
                var hit = Paths[i].Nearest(p);
                y = Mathf.Lerp(y, hit.level, 1f - Ease((hit.distance - path.halfWidth) / path.gradeBlend));
            }
            for (int i = 0; i < Streams.Length; i++)
            {
                var w = Plan.waters[i];
                var hit = Streams[i].Nearest(p);
                float width = Mathf.Max(hit.width, .01f);
                float bank = Mathf.Lerp(hit.level - w.depth, hit.level + .10f,
                    Ease((hit.distance / width - .32f) / .68f));
                float transition = 1f - Ease((hit.distance - width) / w.bankBlend);
                y = Mathf.Lerp(y, bank, transition * Streams[i].EndWeight(hit, w.endBlend));
            }
            foreach (var path in Plan.paths)
            foreach (var collar in path.collars)
                y = Mathf.Lerp(y, collar.floor.y, 1f - Ease(CollarDistance(collar, p) / collar.blend));
            return y;
        }

        internal static float CollarDistance(EchoSocketCollar c, Vector2 p)
        {
            Vector3 q = Quaternion.Euler(0, -c.yaw, 0) * new Vector3(p.x - c.floor.x, 0, p.y - c.floor.z);
            return new Vector2(Mathf.Max(0, Mathf.Abs(q.x) - c.halfSize.x),
                Mathf.Max(0, Mathf.Abs(q.z) - c.halfSize.y)).magnitude;
        }

        internal static Vector2 Flat(Vector3 p) => new(p.x, p.z);
        static float Ease(float t) => Mathf.SmoothStep(0, 1, t);
    }

    internal sealed class EchoLine
    {
        readonly Vector3[] knots;
        readonly Vector2[] widths;
        readonly float[] stations;
        internal float Length => stations[stations.Length - 1];
        internal readonly float MaxSlope;

        internal EchoLine(Vector3[] knots, Vector2[] widths = null)
        {
            if (knots == null || knots.Length < 2) throw new ArgumentException("A spline needs two or more knots.");
            this.knots = knots;
            this.widths = widths;
            stations = new float[knots.Length];
            for (int i = 1; i < knots.Length; i++)
            {
                var d = knots[i] - knots[i - 1];
                float length = EchoBakeField.Flat(d).magnitude;
                if (length < .001f) throw new ArgumentException("Spline knots must differ in XZ.");
                stations[i] = stations[i - 1] + length;
                MaxSlope = Mathf.Max(MaxSlope, Mathf.Atan(Mathf.Abs(d.y) / length) * Mathf.Rad2Deg);
            }
        }

        internal EchoLine(WaterSplineData spline) : this(
            spline.Points.ConvertAll(p => p.position + Vector3.up * p.waterHeight).ToArray(),
            spline.Points.ConvertAll(p => new Vector2(p.widthLeft, p.widthRight)).ToArray())
        {
            foreach (var w in widths)
                if (w.x <= 0 || w.y <= 0) throw new ArgumentException("Water spline widths must be positive.");
        }

        internal struct Hit
        {
            internal float distance, station, level, width, lateral;
        }

        internal Hit Nearest(Vector2 p)
        {
            Hit best = new() { distance = float.PositiveInfinity };
            for (int i = 1; i < knots.Length; i++)
            {
                Vector2 a = EchoBakeField.Flat(knots[i - 1]);
                Vector2 d = EchoBakeField.Flat(knots[i]) - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude);
                Vector2 diff = p - (a + t * d);
                float distance = diff.magnitude;
                if (distance >= best.distance) continue;
                float length = stations[i] - stations[i - 1];
                float lateral = Vector2.Dot(diff, new Vector2(-d.y, d.x)) / length;
                Vector2 w = widths == null ? Vector2.one : Vector2.Lerp(widths[i - 1], widths[i], t);
                best = new Hit
                {
                    distance = distance, station = stations[i - 1] + t * length,
                    level = Mathf.Lerp(knots[i - 1].y, knots[i].y, t), lateral = lateral,
                    width = lateral < 0 ? w.x : w.y
                };
            }
            return best;
        }

        internal float EndWeight(Hit h, float blend) =>
            Mathf.SmoothStep(0, 1, Mathf.Min(h.station, Length - h.station) / blend);
    }
}
