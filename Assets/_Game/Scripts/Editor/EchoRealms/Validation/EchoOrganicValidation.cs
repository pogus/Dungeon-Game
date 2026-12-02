using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Shirel.EchoRealms.Validation
{
    internal static partial class EchoValidation
    {
        internal static EchoCheck OrganicGrounding(EchoRoomProbe room) => Measure("natural_object_grounding", probe =>
        {
            var props = OrganicProps(room, probe);
            foreach (var (prop, root) in props)
            {
                var contacts = prop.contacts;
                probe.Expect(contacts.Length > 0, room.Local(root.position), prop.path + " has no support anchors.");
                var supports = room.Ground.Where(c => c.transform != root && !c.transform.IsChildOf(root)).ToArray();
                foreach (var contact in contacts)
                {
                    var p = room.Local(root.TransformPoint(contact));
                    bool ok = room.Support(p, .74f, .74f, out var hit, supports);
                    float gap = ok ? p.y - room.Local(hit.point).y : float.PositiveInfinity;
                    probe.Expect(ok && gap <= prop.maxGap && gap >= -prop.maxBurial, p,
                        FormattableString.Invariant($"{prop.path} contact gap {gap:F3} m (negative is buried)."));
                }
            }
        });

        internal static EchoCheck OrganicOverlap(EchoRoomProbe room) => Measure("organic_overlap_zfight", probe =>
        {
            var props = OrganicProps(room, probe).Select(p => (p.spec, p.root,
                meshes: RenderMeshes(p.root), solids: p.root.GetComponentsInChildren<Collider>().Where(
                    c => c.enabled && !c.isTrigger).ToArray())).ToArray();
            for (int i = 0; i < props.Length; i++)
            for (int j = i + 1; j < props.Length; j++)
            {
                var a = props[i];
                var b = props[j];
                if (a.spec.contactWith.Contains(b.spec.path) && b.spec.contactWith.Contains(a.spec.path)) continue;
                foreach (var ra in a.meshes)
                foreach (var rb in b.meshes)
                {
                    var near = ra.bounds;
                    near.Expand(.006f);
                    if (!near.Intersects(rb.bounds)) continue;
                    float area = DressingAudit.EchoCoplanarArea(ra, rb, out var point);
                    probe.Expect(area < .0006f, room.Local(point), FormattableString.Invariant(
                        $"{a.spec.path} and {b.spec.path} have {area * 10000:F1} cm² of coplanar faces."));
                }
                foreach (var ca in a.solids)
                foreach (var cb in b.solids)
                {
                    if (!ca.bounds.Intersects(cb.bounds)) continue;
                    if (ca is MeshCollider { convex: false } meshA && cb is MeshCollider { convex: false } meshB)
                    {
                        bool intersects = InteriorContact(meshA, meshB, out var witness) ||
                            InteriorContact(meshB, meshA, out witness);
                        probe.Expect(!intersects, room.Local(witness),
                            a.spec.path + " and " + b.spec.path + " share volume in the non-convex collision meshes.");
                        continue;
                    }
                    bool overlap = Physics.ComputePenetration(ca, ca.transform.position, ca.transform.rotation,
                        cb, cb.transform.position, cb.transform.rotation, out _, out var depth);
                    probe.Expect(!overlap || depth <= .025f, room.Local((ca.bounds.center + cb.bounds.center) * .5f),
                        FormattableString.Invariant($"{a.spec.path} and {b.spec.path} interpenetrate by {depth:F3} m."));
                }
            }
            probe.Note = $"{props.Length} declared organic groups checked for collider penetration and coplanar visual triangles.";
        });

        static bool InteriorContact(MeshCollider source, MeshCollider target, out Vector3 witness)
        {
            witness = source.bounds.center;
            if (!source.sharedMesh || !target.sharedMesh) return false;
            const float tolerance = .025f;
            var interior = target.bounds;
            interior.Expand(-2 * tolerance);
            if (!interior.Intersects(source.bounds)) return false;

            var sourcePoints = source.sharedMesh.vertices.Select(source.transform.TransformPoint).ToArray();
            var targetPoints = target.sharedMesh.vertices.Select(target.transform.TransformPoint).ToArray();
            var sourceFaces = source.sharedMesh.triangles;
            var targetFaces = target.sharedMesh.triangles;
            var direction = new Vector3(.426f, .719f, .549f).normalized;
            var crossings = new HashSet<int>();

            bool Inside(Vector3 point)
            {
                if (!interior.Contains(point)) return false;
                crossings.Clear();
                for (int i = 0; i < targetFaces.Length; i += 3)
                {
                    var a = targetPoints[targetFaces[i]];
                    var edge = targetPoints[targetFaces[i + 1]] - a;
                    var other = targetPoints[targetFaces[i + 2]] - a;
                    var cross = Vector3.Cross(direction, other);
                    float det = Vector3.Dot(edge, cross);
                    if (Mathf.Abs(det) < 1e-8f) continue;
                    var delta = point - a;
                    float u = Vector3.Dot(delta, cross) / det;
                    if (u < 0 || u > 1) continue;
                    cross = Vector3.Cross(delta, edge);
                    float v = Vector3.Dot(direction, cross) / det;
                    if (v < 0 || u + v > 1) continue;
                    float distance = Vector3.Dot(other, cross) / det;
                    if (Mathf.Abs(distance) < tolerance) return false;
                    if (distance > 0) crossings.Add(Mathf.RoundToInt(distance * 10000));
                }
                return crossings.Count % 2 == 1;
            }

            foreach (var point in sourcePoints)
                if (Inside(point)) { witness = point; return true; }
            for (int i = 0; i < sourceFaces.Length; i += 3)
            {
                var middle = (sourcePoints[sourceFaces[i]] + sourcePoints[sourceFaces[i + 1]] +
                    sourcePoints[sourceFaces[i + 2]]) / 3;
                if (Inside(middle)) { witness = middle; return true; }
            }
            return false;
        }

        internal static EchoCheck Vegetation(EchoRoomProbe room) => Measure("vegetation_clear_width_headroom", probe =>
        {
            var props = OrganicProps(room, probe).Where(p => p.spec.vegetation).ToArray();
            if (room.Plan.routes.Length == 0) throw new InvalidDataException("No declared route widths.");
            foreach (var route in room.Plan.routes)
            foreach (var sample in Stations(route, .15f))
            {
                var p = sample.point;
                if (!room.Support(p, room.Player.Step, room.Player.Step, out var floor, room.Solids)) continue;
                p.y = room.Local(floor.point).y;
                var forwardWorld = room.Room.transform.TransformDirection(sample.forward);
                var rotation = Quaternion.LookRotation(forwardWorld);
                float headroom = room.Player.Height + room.Player.Step + room.Player.Skin * 2;
                float width = Mathf.Max(route.width, (room.Player.Radius + room.Player.Skin) * 2);
                var half = new Vector3(width * .5f, headroom * .5f - .04f, .11f);
                var center = room.World(p + Vector3.up * (headroom * .5f + .04f));
                var pathBox = new Bounds(center, Vector3.zero);
                foreach (var corner in Corners(new Bounds(Vector3.zero, half * 2))) pathBox.Encapsulate(center + rotation * corner);
                var inverse = Quaternion.Inverse(rotation);
                foreach (var (spec, root) in props)
                foreach (var renderer in RenderMeshes(root))
                {
                    if (!pathBox.Intersects(renderer.bounds)) continue;
                    var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    var vertices = mesh.vertices.Select(v => inverse * (renderer.transform.TransformPoint(v) - center)).ToArray();
                    var triangles = mesh.triangles;
                    bool hits = false;
                    for (int i = 0; i < triangles.Length && !hits; i += 3)
                        hits = TriangleInBox(vertices[triangles[i]], vertices[triangles[i + 1]], vertices[triangles[i + 2]], half);
                    probe.Expect(!hits, p, spec.path + " intersects the width/headroom prism of " + route.name);
                }
            }
            probe.Note = $"{props.Length} vegetation groups tested against route prisms at 0.15 m intervals.";
        });

        static bool TriangleInBox(Vector3 a, Vector3 b, Vector3 c, Vector3 half)
        {
            // Separating-axis test in the route box's local frame.
            bool Separates(Vector3 axis)
            {
                float p = Vector3.Dot(a, axis), q = Vector3.Dot(b, axis), r = Vector3.Dot(c, axis);
                float radius = Vector3.Dot(half, new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z)));
                return Mathf.Min(p, Mathf.Min(q, r)) > radius || Mathf.Max(p, Mathf.Max(q, r)) < -radius;
            }

            var edges = new[] { b - a, c - b, a - c };
            var boxAxes = new[] { Vector3.right, Vector3.up, Vector3.forward };
            return !Separates(Vector3.Cross(edges[0], edges[1])) &&
                !boxAxes.Any(axis => Separates(axis) || edges.Any(edge => Separates(Vector3.Cross(axis, edge))));
        }

        static (EchoValidationPlan.Organic spec, Transform root)[] OrganicProps(EchoRoomProbe room, EchoProbe probe)
        {
            if (room.Plan == null) throw new InvalidDataException("No Echo validation plan.");
            var list = new List<(EchoValidationPlan.Organic, Transform)>();
            var seen = new HashSet<Transform>();
            foreach (var spec in room.Plan.props)
            {
                var root = room.Find(spec.path);
                probe.Expect(root && seen.Add(root), Vector3.zero, "Missing or duplicate organic prop " + spec.path);
                if (root) list.Add((spec, root));
            }
            probe.Expect(true, Vector3.zero, "");
            if (list.Count == 0) probe.Note = "No declared organic props.";
            return list.ToArray();
        }

        static Renderer[] RenderMeshes(Transform root)
        {
            var hidden = new HashSet<Renderer>();
            foreach (var group in root.GetComponentsInChildren<LODGroup>())
                foreach (var lod in group.GetLODs().Skip(1))
                    foreach (var renderer in lod.renderers) hidden.Add(renderer);
            return root.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled && !hidden.Contains(r) &&
                r.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh).Cast<Renderer>().ToArray();
        }
    }
}
