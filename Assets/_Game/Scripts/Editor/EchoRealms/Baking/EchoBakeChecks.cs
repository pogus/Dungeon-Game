using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using Shirel.EchoRealms.Geometry;

namespace Shirel.EchoRealms.Baking
{
    internal static class EchoBakeChecks
    {
        const string Evidence = EchoBakeFixture.Evidence;

        internal static void Audit(GameObject root, EchoBakePlan plan, CharacterController controller)
        {
            var field = new EchoBakeField(plan);
            var terrain = root.transform.Find("Ground tiles");
            var tiles = terrain.GetComponentsInChildren<MeshCollider>();
            var disabled = new[] {root.transform.Find("Fitted geometry").gameObject}.Concat(
                root.transform.Cast<Transform>().Where(t => t.name.StartsWith("Scatter_", StringComparison.Ordinal))
                    .Select(t => t.gameObject)).ToArray();
            foreach (var group in disabled) group.SetActive(false);
            Physics.SyncTransforms();
            try
            {
                Seams(field, tiles, controller);
                Path(field, tiles, controller.slopeLimit);
                Water(root, field, tiles, controller.slopeLimit);
            }
            finally
            {
                foreach (var group in disabled) group.SetActive(true);
                Physics.SyncTransforms();
            }
            Cave(root, controller);
        }

        static bool Ground(IEnumerable<MeshCollider> tiles, Vector2 p, out RaycastHit hit)
        {
            var ray = new Ray(new Vector3(p.x, 100, p.y), Vector3.down);
            foreach (var tile in tiles)
                if (tile.enabled && tile.Raycast(ray, out hit, 200)) return true;
            hit = default;
            return false;
        }

        static void Seams(EchoBakeField field, MeshCollider[] tiles, CharacterController controller)
        {
            int span = field.Plan.quadsPerTile;
            var seamRows = new StringBuilder("axis,grid_x,grid_z,length_m,paired_vertices,max_border_delta_m,max_normal_delta,capsule_down_casts,capsule_cross_casts,solid_support_gaps,cross_obstructions\n");
            var meshes = tiles.ToDictionary(t => t.name, t =>
                (vertices: t.sharedMesh.vertices, normals: t.sharedMesh.normals));
            float step = field.Step;
            float radius = controller.radius;
            float height = controller.height;
            int TileSamples(int x) => Math.Min(span, field.X - x);

            string Name(int x, int z) => $"Tile_{x:D3}_{z:D3}";

            bool Support(Vector2 p)
            {
                Vector3 v = new(p.x, 75f, p.y);
                return Physics.CapsuleCast(v + Vector3.up * radius, v + Vector3.up * (height - radius), radius,
                    Vector3.down, out _, 150, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            }

            void Seam(int x, int z, bool alongZ)
            {
                var beforeName = Name(alongZ ? x - span : x, alongZ ? z : z - span);
                var afterName = Name(x, z);
                var a = meshes[beforeName];
                var b = meshes[afterName];
                int n = alongZ ? Math.Min(span, field.Z - z) : TileSamples(x);
                float positions = 0, normals = 0;
                for (int j = 0; j <= n; j++)
                {
                    int oldVertex = alongZ ? j * (span + 1) + span : span * (n + 1) + j;
                    int newVertex = alongZ ? j * (TileSamples(x) + 1) : j;
                    positions = Mathf.Max(positions, Vector3.Distance(a.vertices[oldVertex], b.vertices[newVertex]));
                    normals = Mathf.Max(normals, Vector3.Distance(a.normals[oldVertex], b.normals[newVertex]));
                }

                Vector2 normal = alongZ ? Vector2.right : Vector2.up;
                Vector2 along = alongZ ? Vector2.up : Vector2.right;
                var origin = new Vector2(x, z) * step;
                int down = 0, cross = 0, gaps = 0, blocked = 0;
                for (float station = step * .5f; station < n * step; station += step)
                {
                    Vector2 mid = origin + station * along;
                    float maxGround = float.NegativeInfinity;
                    for (int k = -3; k <= 3; k++)
                    {
                        Vector2 p = mid + normal * (k * .22f);
                        bool support = Support(p);
                        down++;
                        if (!Ground(tiles, p, out var h) || !support) gaps++;
                        else maxGround = Mathf.Max(maxGround, h.point.y);
                    }
                    if (float.IsNegativeInfinity(maxGround)) { blocked++; continue; }

                    // Slide a capsule across the border above the measured support at this station.
                    // Vertical support is tested independently on both sides and at the seam.
                    Vector2 start = mid - normal * .66f;
                    Vector3 bottom = new(start.x, maxGround + .28f + radius, start.y);
                    Vector3 top = bottom + Vector3.up * (height - 2*radius);
                    cross++;
                    if (Physics.CapsuleCast(bottom, top, radius, new Vector3(normal.x, 0, normal.y),
                        out _, 1.32f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) blocked++;
                }
                seamRows.AppendLine(FormattableString.Invariant(
                    $"{(alongZ ? "X" : "Z")},{x},{z},{n*step:F3},{n+1},{positions:F8},{normals:F8},{down},{cross},{gaps},{blocked}"));
            }

            for (int z = 0; z < field.Z; z += span)
            for (int x = 0; x < field.X; x += span)
            {
                if (x != 0) Seam(x, z, true);
                if (z != 0) Seam(x, z, false);
            }
            File.WriteAllText($"{Evidence}/seams.csv", seamRows.ToString());

            // Exercise the same cast with one adjacent collider removed.
            var missing = tiles.Single(t => t.name == Name(span, 0));
            var probe = new Vector2(span * step + .66f, span * step * .5f);
            bool before = Support(probe);
            missing.enabled = false;
            Physics.SyncTransforms();
            bool gap = !Support(probe);
            missing.enabled = true;
            Physics.SyncTransforms();
            File.WriteAllText($"{Evidence}/seam_negative_control.csv",
                $"with_tile_grounded,missing_tile_gap_detected,restored_tile_grounded\n{before},{gap},{Support(probe)}\n");
        }

        static void Path(EchoBakeField field, MeshCollider[] tiles, float slopeLimit)
        {
            var grading = new StringBuilder("path,triangles_in_route_core,max_grade_deg,path_limit_deg,controller_limit_deg,over_design_limit,over_controller_limit\n");
            var collars = new StringBuilder("path,collar,x_m,z_m,samples,missing,max_height_error_m,max_slope_deg\n");
            for (int p = 0; p < field.Paths.Length; p++)
            {
                EchoPath path = field.Plan.paths[p];
                var grade = MeasurePathGrade(field, p, tiles.Select(t => t.sharedMesh), slopeLimit);
                grading.AppendLine(FormattableString.Invariant(
                    $"{p},{grade.samples},{grade.maximum:F5},{path.maxSlope:F3},{slopeLimit:F3},{grade.overDesign},{grade.overController}"));

                for (int c = 0; c < path.collars.Length; c++)
                {
                    var collar = path.collars[c];
                    var rotation = Quaternion.Euler(0, collar.yaw, 0);
                    float maxError = 0, maxSlope = 0;
                    int samples = 0, missing = 0;
                    for (int z = -4; z <= 4; z++)
                    for (int x = -4; x <= 4; x++)
                    {
                        samples++;
                        Vector3 q = collar.floor + rotation * new Vector3(x/4f * (collar.halfSize.x-.05f), 0,
                            z/4f * (collar.halfSize.y-.05f));
                        if (!Ground(tiles, EchoBakeField.Flat(q), out var h)) { missing++; continue; }
                        maxError = Mathf.Max(maxError, Mathf.Abs(h.point.y - collar.floor.y));
                        maxSlope = Mathf.Max(maxSlope, Vector3.Angle(h.normal, Vector3.up));
                    }
                    collars.AppendLine(FormattableString.Invariant($"{p},{c},{collar.floor.x:F3},{collar.floor.z:F3},{samples},{missing},{maxError:F6},{maxSlope:F5}"));
                }
            }

            File.WriteAllText($"{Evidence}/path_grade.csv", grading.ToString());
            File.WriteAllText($"{Evidence}/socket_collars.csv", collars.ToString());
        }

        internal static (int samples, float maximum, int overDesign, int overController) MeasurePathGrade(
            EchoBakeField field, int pathIndex, IEnumerable<Mesh> tiles, float controllerLimit)
        {
            EchoPath path = field.Plan.paths[pathIndex];
            EchoLine line = field.Paths[pathIndex];
            int samples = 0, overDesign = 0, overController = 0;
            float maximum = 0;
            foreach (var mesh in tiles)
            {
                var vertices = mesh.vertices;
                var indices = mesh.triangles;
                for (int i = 0; i < indices.Length; i += 3)
                {
                    Vector3 a = vertices[indices[i]], b = vertices[indices[i+1]], c = vertices[indices[i+2]];
                    Vector2 centre = EchoBakeField.Flat((a+b+c) / 3);
                    if (line.Nearest(centre).distance > path.halfWidth) continue;
                    float slope = Vector3.Angle(Vector3.Cross(b-a, c-a), Vector3.up);
                    maximum = Mathf.Max(maximum, slope);
                    samples++;
                    if (slope > path.maxSlope) overDesign++;
                    if (slope > controllerLimit) overController++;
                }
            }
            return (samples, maximum, overDesign, overController);
        }

        static void Water(GameObject root, EchoBakeField field, MeshCollider[] tiles, float slopeLimit)
        {
            var rows = new StringBuilder("water,triangles,connected_components,shore_vertices,missing_ground,max_shore_above_ground_m,max_shore_below_ground_m,wet_dry_samples,max_depth_m,max_wet_floor_slope_deg,max_bank_slope_deg,controller_limit_deg,over_slope_samples\n");
            var filters = root.transform.Find("Fitted water").GetComponentsInChildren<MeshFilter>();
            for (int i = 0; i < filters.Length; i++)
            {
                var mesh = filters[i].sharedMesh;
                var v = mesh.vertices;
                var tris = mesh.triangles;
                var edges = new Dictionary<(int, int), int>();
                var parent = Enumerable.Range(0, v.Length).ToArray();
                int Root(int a)
                {
                    while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; }
                    return a;
                }
                void Side(int a, int b)
                {
                    parent[Root(a)] = Root(b);
                    if (a > b) (a,b) = (b,a);
                    edges.TryGetValue((a,b), out int n);
                    edges[(a,b)] = n + 1;
                }

                for (int t = 0; t < tris.Length; t += 3)
                {
                    Side(tris[t], tris[t+1]); Side(tris[t+1], tris[t+2]); Side(tris[t+2], tris[t]);
                }
                var border = new HashSet<int>(edges.Where(p => p.Value == 1).SelectMany(p => new[] {p.Key.Item1, p.Key.Item2}));
                int missing = 0, over = 0, samples = 0;
                float above = 0, below = 0, depth = 0, wetGrade = 0, bankGrade = 0;

                for (int k = 0; k < v.Length; k++)
                {
                    if (!Ground(tiles, EchoBakeField.Flat(v[k]), out var h)) { missing++; continue; }
                    float d = v[k].y - h.point.y;
                    depth = Mathf.Max(depth, d);
                    if (border.Contains(k))
                    {
                        above = Mathf.Max(above, d);
                        below = Mathf.Max(below, -d);
                    }
                }

                for (float z = field.Step * .5f; z < field.Plan.size.y; z += field.Step * .5f)
                for (float x = field.Step * .5f; x < field.Plan.size.x; x += field.Step * .5f)
                {
                    Vector2 p = new(x,z);
                    var stream = field.Streams[i].Nearest(p);
                    var declaration = field.Plan.waters[i];
                    if (stream.distance > stream.width + declaration.bankBlend ||
                        field.Streams[i].EndWeight(stream, declaration.endBlend) <= .01f) continue;
                    samples++;
                    if (!Ground(tiles, p, out var h)) { missing++; continue; }
                    float slope = Vector3.Angle(h.normal, Vector3.up);
                    if (slope > slopeLimit) over++;
                    if (h.point.y < stream.level) wetGrade = Mathf.Max(wetGrade, slope);
                    else bankGrade = Mathf.Max(bankGrade, slope);
                }

                rows.AppendLine(FormattableString.Invariant(
                    $"{i},{tris.Length/3},{Enumerable.Range(0,v.Length).Select(Root).Distinct().Count()},{border.Count},{missing},{above:F5},{below:F5},{samples},{depth:F5},{wetGrade:F4},{bankGrade:F4},{slopeLimit:F4},{over}"));
            }
            File.WriteAllText($"{Evidence}/water_shore.csv", rows.ToString());
        }

        static void Cave(GameObject root, CharacterController controller)
        {
            Transform cave = root.transform.Find("Fitted geometry/FittedCave");
            var collider = cave.GetComponent<MeshCollider>();
            var rows = new StringBuilder("x_m,z_m,floor_hit,ceiling_hit,ceiling_clearance_m,headroom_pass,outer_roof_hit\n");
            for (float x = 55.25f; x < 69; x += .5f)
            {
                var p = new Vector3(x, 2, 40);
                bool floor = Physics.Raycast(p, Vector3.down, out var ground, 6);
                bool inner = collider.Raycast(new Ray(p, Vector3.up), out var roof, 10);
                bool outer = collider.Raycast(new Ray(new Vector3(x,10,40), Vector3.down), out _, 10);
                float clearance = inner && floor ? roof.point.y - ground.point.y : 0;
                rows.AppendLine(FormattableString.Invariant(
                    $"{x:F2},40,{floor},{inner},{clearance:F5},{clearance > controller.height + .3f},{outer}"));
            }
            File.WriteAllText($"{Evidence}/cave_headroom.csv", rows.ToString());
        }
    }
}
