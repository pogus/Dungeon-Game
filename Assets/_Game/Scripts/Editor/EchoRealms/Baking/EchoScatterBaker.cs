using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Shirel.EchoRealms.Geometry;

namespace Shirel.EchoRealms.Baking
{
    internal static class EchoScatterBaker
    {
        internal sealed class Placement
        {
            internal EchoScatterRule Rule;
            internal EchoScatterVariant Variant;
            internal Transform Instance;
            internal int TileX, TileZ;
        }

        internal static List<Placement> Build(EchoBaker.Result result)
        {
            var field = result.Field;
            var rules = field.Plan.scatter;
            if (rules.Any(r => string.IsNullOrWhiteSpace(r.id) || r.id.IndexOfAny(new[] {',', '\r', '\n'}) >= 0) ||
                rules.Select(r => r.id).Distinct(StringComparer.Ordinal).Count() != rules.Length)
                throw new ArgumentException("Scatter rules need unique, nonempty IDs without CSV delimiters.");

            var plants = new List<Placement>();
            if (rules.Length == 0) return plants;
            float cellSize = .5f;
            foreach (var rule in rules)
            {
                if (rule.variants == null || rule.variants.Length == 0 || rule.scale.x <= 0 ||
                    rule.scale.y < rule.scale.x || rule.elevation.y < rule.elevation.x ||
                    rule.instancesPerSquareMetre < 0 || rule.clearance < 0 || rule.maxFootError < 0)
                    throw new ArgumentException($"Invalid scatter rule {rule.id}.");
                foreach (var variant in rule.variants)
                {
                    if (!variant.prefab || !PrefabUtility.IsPartOfPrefabAsset(variant.prefab) ||
                        variant.radius <= 0 || !HasRenderSetup(variant.prefab))
                        throw new ArgumentException($"Scatter {rule.id} needs persistent prefabs with material instancing or configured LOD groups.");
                    cellSize = Mathf.Max(cellSize, 2 * variant.radius * rule.scale.y + 2 * rule.clearance);
                }
            }

            var occupied = new Dictionary<Vector2Int, List<(Vector2 point, float radius)>>();
            foreach (var tile in result.Tiles)
            {
                var cell = EchoBaker.Child(result.Root.transform, $"Scatter_{tile.X:D3}_{tile.Z:D3}");
                float step = field.Step;
                var origin = new Vector2(tile.X * step, tile.Z * step);
                var extent = new Vector2(tile.Width * step, tile.Length * step);
                foreach (var rule in rules)
                {
                    int budget = Mathf.FloorToInt(extent.x * extent.y * rule.instancesPerSquareMetre);
                    var random = new System.Random(Seed(field.Plan.seed, tile.X, tile.Z, rule.id));
                    var group = EchoBaker.Child(cell, rule.id);
                    int accepted = 0;
                    for (int attempt = 0; attempt < budget * 12 && accepted < budget; attempt++)
                    {
                        float Next() => (float)random.NextDouble();
                        var p = origin + Vector2.Scale(extent, new Vector2(Next(), Next()));
                        var variant = rule.variants[random.Next(rule.variants.Length)];
                        float scale = Mathf.Lerp(rule.scale.x, rule.scale.y, Next());
                        float radius = variant.radius * scale;
                        float mask = field.Mask(p);
                        if (mask < rule.minimumMask || Next() > mask || !field.CanScatter(p, radius) ||
                            p.x < radius || p.x > field.Plan.size.x - radius ||
                            p.y < radius || p.y > field.Plan.size.y - radius ||
                            !Ground(result, p, out var hit))
                            continue;

                        float slope = Vector3.Angle(hit.normal, Vector3.up);
                        if (slope > rule.maxSlope || hit.point.y < rule.elevation.x || hit.point.y > rule.elevation.y)
                            continue;
                        var rotation = Quaternion.FromToRotation(Vector3.up, hit.normal) *
                                       Quaternion.Euler(0, 360f * Next(), 0);
                        var position = hit.point - rotation * (variant.baseAnchor * scale);
                        if (!Contacts(result, variant, position, rotation, scale, out float gap, out float penetration) ||
                            Mathf.Max(gap, penetration) > rule.maxFootError ||
                            !Reserve(occupied, cellSize, p, radius + rule.clearance))
                            continue;

                        var instance = (GameObject)PrefabUtility.InstantiatePrefab(variant.prefab, group);
                        Transform t = instance.transform;
                        t.SetLocalPositionAndRotation(position, rotation);
                        t.localScale = Vector3.one * scale;
                        plants.Add(new Placement
                        {
                            Rule = rule, Variant = variant, Instance = t,
                            TileX = tile.X, TileZ = tile.Z
                        });
                        accepted++;
                    }
                }
            }
            return plants;
        }

        internal static bool HasRenderSetup(GameObject prefab)
        {
            var renderers = prefab.GetComponentsInChildren<Renderer>(true);
            var lods = new HashSet<Renderer>(prefab.GetComponentsInChildren<LODGroup>(true)
                .SelectMany(g => g.GetLODs()).SelectMany(l => l.renderers));
            return renderers.Length > 0 && renderers.All(r => lods.Contains(r) ||
                (r is MeshRenderer && r.sharedMaterials.Length > 0 &&
                 r.sharedMaterials.All(m => m && m.enableInstancing)));
        }

        internal static bool Contacts(EchoBaker.Result result, EchoScatterVariant variant, Vector3 position,
            Quaternion rotation, float scale, out float gap, out float penetration)
        {
            gap = penetration = 0;
            if (!ContactError(result, position + rotation * (variant.baseAnchor * scale), ref gap, ref penetration))
                return false;
            foreach (var foot in variant.feet ?? Array.Empty<Vector3>())
                if (!ContactError(result, position + rotation * (foot * scale), ref gap, ref penetration))
                    return false;
            return true;
        }

        static bool ContactError(EchoBaker.Result result, Vector3 foot, ref float gap, ref float penetration)
        {
            if (!Ground(result, EchoBakeField.Flat(foot), out var h)) return false;
            float delta = foot.y - h.point.y;
            gap = Mathf.Max(gap, delta);
            penetration = Mathf.Max(penetration, -delta);
            return true;
        }

        internal static bool Ground(EchoBaker.Result result, Vector2 p, out RaycastHit hit)
        {
            float rayStart = result.Top;
            var ray = new Ray(new Vector3(p.x, rayStart, p.y), Vector3.down);
            var field = result.Field;
            int span = field.Plan.quadsPerTile;
            int x = Mathf.Clamp(Mathf.FloorToInt(p.x / (span * field.Step)), 0, result.Columns - 1);
            int z = Mathf.Clamp(Mathf.FloorToInt(p.y / (span * field.Step)), 0, result.Rows - 1);
            return result.Tiles[z * result.Columns + x].Collider.Raycast(ray, out hit, rayStart - result.Bottom);
        }

        static bool Reserve(Dictionary<Vector2Int, List<(Vector2 point, float radius)>> occupied,
            float cellSize, Vector2 p, float radius)
        {
            var cell = new Vector2Int(Mathf.FloorToInt(p.x / cellSize), Mathf.FloorToInt(p.y / cellSize));
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (!occupied.TryGetValue(cell + new Vector2Int(dx, dz), out var neighbors)) continue;
                foreach (var other in neighbors)
                    if ((p - other.point).sqrMagnitude < Mathf.Pow(radius + other.radius, 2)) return false;
            }
            if (!occupied.TryGetValue(cell, out var bucket))
                occupied.Add(cell, bucket = new List<(Vector2, float)>());
            bucket.Add((p, radius));
            return true;
        }

        static int Seed(int seed, int x, int z, string id)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (char ch in id) hash = (hash ^ ch) * 16777619;
                hash = (hash ^ (uint)seed) * 16777619;
                hash = (hash ^ (uint)x) * 16777619;
                return (int)((hash ^ (uint)z) * 16777619);
            }
        }

        internal static void Record(EchoBaker.Result bake, string directory)
        {
            var detail = new StringBuilder("rule,tile_x_sample,tile_z_sample,variant,x_m,y_m,z_m,slope_deg,mask,max_gap_m,max_penetration_m,within_rule\n");
            var rules = new StringBuilder("rule,placed,area_m2,budget_count,budget_per_m2,actual_per_m2,max_cell_density_per_m2,max_gap_m,max_penetration_m,max_allowed_error_m,outside_rules,instanced_or_lod_ready,max_primary_error_m\n");
            float area = bake.Field.Plan.size.x * bake.Field.Plan.size.y;
            foreach (var rule in bake.Field.Plan.scatter)
            {
                var placed = bake.Scatter.Where(p => p.Rule == rule).ToArray();
                var cells = placed.GroupBy(p => (p.TileX, p.TileZ)).ToDictionary(g => g.Key, g => g.Count());
                float step = bake.Field.Step;
                float CellArea(EchoBaker.Tile tile) => tile.Width * tile.Length * step * step;
                int capacity = bake.Tiles.Sum(t => Mathf.FloorToInt(CellArea(t) * rule.instancesPerSquareMetre));
                float peak = bake.Tiles.Max(t => cells.TryGetValue((t.X, t.Z), out int n) ? n / CellArea(t) : 0f);
                float maxGap = 0, maxPen = 0, maxPrimaryError = 0;
                int invalid = 0;
                foreach (var p in placed)
                {
                    Transform t = p.Instance;
                    float scale = t.localScale.x;
                    var contact = t.localPosition + t.localRotation * (p.Variant.baseAnchor * scale);
                    Vector2 footprint = EchoBakeField.Flat(contact);
                    bool grounded = Contacts(bake, p.Variant, t.localPosition, t.localRotation, scale, out float gap, out float pen);
                    bool centreSupported = Ground(bake, footprint, out var surface);
                    float slope = centreSupported ? Vector3.Angle(surface.normal, Vector3.up) : 90f;
                    float mask = bake.Field.Mask(footprint);
                    maxGap = Mathf.Max(maxGap, gap);
                    maxPen = Mathf.Max(maxPen, pen);
                    if (centreSupported) maxPrimaryError = Mathf.Max(maxPrimaryError, Mathf.Abs(contact.y - surface.point.y));
                    bool pass = grounded && centreSupported && Mathf.Max(gap, pen) <= rule.maxFootError &&
                        bake.Field.CanScatter(footprint, p.Variant.radius * scale) &&
                        slope <= rule.maxSlope && surface.point.y >= rule.elevation.x && surface.point.y <= rule.elevation.y &&
                        mask >= rule.minimumMask;
                    if (!pass) invalid++;
                    detail.AppendLine(FormattableString.Invariant(
                        $"{rule.id},{p.TileX},{p.TileZ},{p.Variant.prefab.name},{contact.x:F5},{contact.y:F5},{contact.z:F5},{slope:F4},{mask:F5},{gap:F6},{pen:F6},{pass}"));
                }
                rules.AppendLine(FormattableString.Invariant(
                    $"{rule.id},{placed.Length},{area:F2},{capacity},{rule.instancesPerSquareMetre:F6},{placed.Length / area:F6},{peak:F6},{maxGap:F6},{maxPen:F6},{rule.maxFootError:F6},{invalid},{rule.variants.All(v => HasRenderSetup(v.prefab))},{maxPrimaryError:F6}"));
            }
            System.IO.File.WriteAllText($"{directory}/scatter_instances.csv", detail.ToString());
            System.IO.File.WriteAllText($"{directory}/scatter_rules.csv", rules.ToString());
        }
    }
}
