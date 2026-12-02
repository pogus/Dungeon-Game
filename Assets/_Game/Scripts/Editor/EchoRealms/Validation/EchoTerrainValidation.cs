using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Shirel.EchoRealms.Validation
{
    internal static partial class EchoValidation
    {
        internal static Bounds PlacementWorldBounds(RoomDefinition room, Vector3 position, Quaternion rotation)
        {
            var local = GraphGenerator.LocalFootprint(room);
            var bounds = new Bounds(position + rotation * local.center, Vector3.zero);
            foreach (var point in Corners(local)) bounds.Encapsulate(position + rotation * point);
            return bounds;
        }

        internal static EchoCheck BoundsCheck(EchoRoomProbe room) => Measure("footprint_vertical_bounds", probe =>
        {
            if (!room.HasEnvelope) throw new InvalidDataException("A profiled Echo room requires a finite placement envelope.");
            var envelope = room.Envelope;
            envelope.Expand(.004f);
            probe.Expect(room.Solids.Length > 0, Vector3.zero, "No solid colliders.");
            foreach (var collider in room.Solids)
            {
                IEnumerable<Vector3> corners;
                switch (collider)
                {
                    case BoxCollider box:
                        corners = Corners(new Bounds(box.center, box.size)).Select(collider.transform.TransformPoint);
                        break;
                    case MeshCollider mesh when mesh.sharedMesh:
                        corners = mesh.sharedMesh.vertices.Select(collider.transform.TransformPoint);
                        break;
                    default:
                        corners = Corners(collider.bounds);
                        break;
                }
                foreach (var point in corners.Select(room.Local))
                    probe.Expect(envelope.Contains(point), point, collider.name + " exceeds the placement envelope.");
            }
        });

        static IEnumerable<Vector3> Corners(Bounds bounds)
        {
            for (int i = 0; i < 8; i++)
                yield return new Vector3((i & 1) == 0 ? bounds.min.x : bounds.max.x,
                    (i & 2) == 0 ? bounds.min.y : bounds.max.y, (i & 4) == 0 ? bounds.min.z : bounds.max.z);
        }

        static Vector3 Outward(ConnectionSocket socket) => socket.Side switch
        {
            ConnectionSocket.WallSide.North => Vector3.forward,
            ConnectionSocket.WallSide.South => Vector3.back,
            ConnectionSocket.WallSide.East => Vector3.right,
            _ => Vector3.left
        };

        internal static EchoCheck SocketsCheck(EchoRoomProbe room) => Measure("socket_alignment_collar_flatness", probe =>
        {
            if (!room.HasEnvelope) throw new InvalidDataException("Missing placement envelope.");
            probe.Expect(room.Sockets.Length > 0, Vector3.zero, "No generator sockets.");
            foreach (var socket in room.Sockets)
            {
                var point = room.Local(socket.WorldPosition);
                var outward = Outward(socket);
                var tangent = Vector3.Cross(Vector3.up, outward);
                float face = Vector3.Dot(outward, room.Envelope.center) +
                    Vector3.Dot(new Vector3(Mathf.Abs(outward.x), 0, Mathf.Abs(outward.z)), room.Envelope.extents);
                probe.Expect(Mathf.Abs(face - Vector3.Dot(outward, point)) <= .01f &&
                    Vector3.Dot(room.Room.transform.InverseTransformDirection(socket.WorldDirection), outward) > .999f,
                    point, socket.name + " must face out from the declared boundary plane.");
                probe.Expect(point.y >= room.Envelope.min.y && point.y + 4f <= room.Envelope.max.y &&
                    Mathf.Abs(Vector3.Dot(point - room.Envelope.center, tangent)) + 1.5f <=
                        Mathf.Abs(Vector3.Dot(room.Envelope.extents, tangent)),
                    point, socket.name + " opening exceeds the room face.");
                for (int lateral = -4; lateral <= 4; lateral++)
                for (int depth = 0; depth <= 8; depth++)
                {
                    var q = point + tangent * (lateral * .30f) - outward * (.05f + depth * .23f);
                    bool supported = room.Support(q, .3f, .3f, out var hit);
                    probe.Expect(supported && Mathf.Abs(room.Local(hit.point).y - q.y) <= .02f &&
                        Vector3.Angle(hit.normal, Vector3.up) <= 1f, q, socket.name + " collar is unsupported, tilted or vertically displaced.");
                    var capsulePoint = point + tangent * (lateral * .275f) - outward * (.05f + depth * .23f);
                    probe.Expect(room.Clear(capsulePoint, out var block), capsulePoint, socket.name + " collar capsule hits " + block?.name);
                }
            }
        });

        internal static EchoCheck Continuity(EchoRoomProbe room) => Measure("terrain_collision_continuity", probe =>
        {
            if (room.Plan == null || !room.Find(room.Plan.ground))
                throw new InvalidDataException("The Echo plan must bind ground collision.");
            var bands = room.Plan.routes.Concat(room.Plan.seams).ToArray();
            if (bands.Length == 0) throw new InvalidDataException("No route bands or seam declarations.");
            foreach (var band in bands)
            foreach (var station in Stations(band, .12f))
            {
                // Three samples across the protected corridor, plus support within the actual player radius.
                for (int side = -1; side <= 1; side++)
                {
                    var point = station.point + station.across * (side * band.width * .46f);
                    bool support = room.Support(point, room.Player.Step, room.Player.Step, out var hit);
                    probe.Expect(support, point, band.name + " has a missing collision support sample.");
                    if (!support) continue;
                    float y = room.Local(hit.point).y;
                    foreach (float offset in new[] { -.12f, .12f })
                    {
                        var neighbor = new Vector3(point.x, y, point.z) + station.forward * offset;
                        bool adjacent = room.Support(neighbor, .03f + room.Player.Step, room.Player.Step + .03f, out var next);
                        probe.Expect(adjacent && Mathf.Abs(room.Local(next.point).y - y) <= room.Player.Step + .015f,
                            neighbor, band.name + " has a hole or impassable collision seam.");
                        if (!adjacent) continue;
                        var from = point;
                        from.y = neighbor.y = Mathf.Max(y, room.Local(next.point).y);
                        probe.Expect(ClearStep(room, from, neighbor, out var obstruction), neighbor,
                            band.name + " capsule crossing hits " + obstruction?.name);
                    }
                }
            }
            CheckMeshSeams(room, probe);
        });

        static void CheckMeshSeams(EchoRoomProbe room, EchoProbe probe)
        {
            var tiles = room.Ground.OfType<MeshCollider>().Where(m => m.sharedMesh && m.TryGetComponent<MeshFilter>(out _)).ToArray();
            foreach (var tile in tiles)
                probe.Expect(tile.GetComponent<MeshFilter>().sharedMesh == tile.sharedMesh,
                    room.Local(tile.bounds.center), tile.name + " render and collision mesh differ.");
            var boundary = room.Plan.seams;
            if (tiles.Length < 2 || boundary.Length == 0) return;
            foreach (var seam in boundary)
            {
                var vertices = new Dictionary<Vector2Int, (float y, Vector3 normal, MeshCollider tile)>();
                var pairs = new HashSet<Vector2Int>();
                foreach (var tile in tiles)
                {
                    var mesh = tile.sharedMesh;
                    var normals = mesh.normals;
                    var points = mesh.vertices;
                    for (int i = 0; i < points.Length; i++)
                    {
                        var p = room.Local(tile.transform.TransformPoint(points[i]));
                        if (!seam.points.Zip(seam.points.Skip(1), (a, b) => DistanceXZ(p, a, b)).Any(d => d < .008f)) continue;
                        var key = new Vector2Int(Mathf.RoundToInt(p.x * 1000), Mathf.RoundToInt(p.z * 1000));
                        var normal = normals.Length == points.Length ? tile.transform.TransformDirection(normals[i]).normalized : Vector3.zero;
                        if (!vertices.TryGetValue(key, out var other))
                        {
                            vertices.Add(key, (p.y, normal, tile));
                            continue;
                        }
                        if (other.tile == tile) continue;
                        pairs.Add(key);
                        probe.Expect(Mathf.Abs(p.y - other.y) <= .002f && (normal - other.normal).sqrMagnitude <= .0001f &&
                            normal != Vector3.zero, p, seam.name + " tile height or normal differs at a shared vertex.");
                    }
                }
                foreach (var v in vertices)
                    probe.Expect(pairs.Contains(v.Key), new Vector3(v.Key.x * .001f, v.Value.y, v.Key.y * .001f),
                        seam.name + " has a border vertex without a partner tile.");
                probe.Expect(pairs.Count >= 2, seam.points[0], seam.name + " has no paired mesh border.");
            }
        }

        internal static float DistanceXZ(Vector3 p, Vector3 a, Vector3 b)
        {
            p.y = a.y = b.y = 0;
            var delta = b - a;
            float t = delta.sqrMagnitude > .000001f ? Mathf.Clamp01(Vector3.Dot(p - a, delta) / delta.sqrMagnitude) : 0;
            return Vector3.Distance(p, a + delta * t);
        }

        internal static EchoCheck Grade(EchoRoomProbe room) => Measure("controller_slope", probe =>
        {
            if (room.Plan?.routes.Length is not > 0) throw new InvalidDataException("No declared route bands.");
            float max = 0;
            foreach (var route in room.Plan.routes)
            foreach (var sample in Stations(route, .15f))
            for (int row = -2; row <= 2; row++)
            {
                var p = sample.point + sample.across * (route.width * .24f * row);
                bool hit = room.Support(p, room.Player.Step + .025f, room.Player.Step + .025f, out var floor, room.Solids);
                float grade = hit ? Vector3.Angle(floor.normal, Vector3.up) : 90;
                if (hit) max = Mathf.Max(max, grade);
                float limit = Mathf.Min(route.maxGrade, room.Player.Slope);
                probe.Expect(hit && grade <= limit + .02f, p, FormattableString.Invariant(
                    $"{route.name} slope {grade:F2}° exceeds {limit:F2}° or has no support."));
            }
            probe.Note = FormattableString.Invariant($"Max {max:F2}°, controller limit {room.Player.Slope:F1}°, radius {room.Player.Radius:F2} m, step {room.Player.Step:F2} m, skin {room.Player.Skin:F2} m.");
        });

        internal static EchoCheck Features(EchoRoomProbe room) => Measure("stairs_ramps_bridges_destination", probe =>
        {
            if (room.Plan == null) throw new InvalidDataException("No Echo validation plan.");
            if (room.Plan.features.Length == 0) { probe.Expect(true, Vector3.zero, ""); probe.Note = "No declared stairs, ramps or bridges."; }
            foreach (var feature in room.Plan.features)
            {
                var samples = Stations(feature, .10f).ToArray();
                var ends = new[] { samples[0].point - samples[0].forward * .75f,
                    samples[^1].point + samples[^1].forward * .75f };
                foreach (var end in ends)
                for (int lateral = -1; lateral <= 1; lateral++)
                {
                    var p = end + samples[0].across * (feature.width * .35f * lateral);
                    probe.Expect(room.Plan.routes.Any(r => r.points.Zip(r.points.Skip(1), (a,b) => DistanceXZ(p, a, b)).Any(d => d <= r.width * .5f)),
                        p, feature.name + " ends away from a declared route/landing.");
                    CheckFoot(room, probe, p, feature.name + " landing", out _, allowStep: true);
                }
                Vector3? previous = null;
                foreach (var sample in samples)
                {
                    var p = sample.point;
                    for (int lateral = -1; lateral <= 1; lateral++)
                        CheckFoot(room, probe, p + sample.across * (feature.width * .35f * lateral), feature.name, out _, allowStep: true);
                    if (!CheckFoot(room, probe, p, feature.name, out var foot, allowStep: true)) { previous = null; continue; }
                    if (previous is Vector3 from)
                    {
                        float rise = Mathf.Abs(foot.y - from.y);
                        probe.Expect(rise <= room.Player.Step + .01f, p, feature.name + " exceeds controller step offset.");
                        from.y = foot.y = Mathf.Max(foot.y, from.y);
                        probe.Expect(ClearStep(room, from, foot, out var block), p, feature.name + " crossing hits " + block?.name);
                    }
                    previous = foot;
                }
            }
        });

        static bool CanStep(EchoRoomProbe room, Collider obstacle, Vector3 foot)
        {
            if (!obstacle) return false;
            float rise = room.Local(obstacle.bounds.max).y - foot.y;
            return rise >= 0 && rise <= room.Player.Step;
        }

        static bool ClearStep(EchoRoomProbe room, Vector3 from, Vector3 to, out Collider obstacle)
        {
            if (!room.CapsuleHits(from, to, out obstacle)) return true;
            if (!CanStep(room, obstacle, from)) return false;
            var lift = Vector3.up * (room.Local(obstacle.bounds.max).y - from.y + .025f);
            return !room.CapsuleHits(from + lift, to + lift, out _);
        }

        static bool CheckFoot(EchoRoomProbe room, EchoProbe probe, Vector3 p, string name, out Vector3 foot, bool allowStep = false)
        {
            bool supported = room.Support(p, room.Player.Step + .04f, room.Player.Step + .04f, out var hit, room.Solids);
            foot = supported ? room.Local(hit.point) : p;
            bool clear = room.Clear(foot, out var block);
            if (!clear && allowStep && CanStep(room, block, foot))
            {
                var raised = foot;
                raised.y = room.Local(block.bounds.max).y + .025f;
                clear = room.Clear(raised, out _);
            }
            bool pass = supported && Vector3.Angle(hit.normal, Vector3.up) <= room.Player.Slope && clear;
            probe.Expect(pass, p, name + " is unsupported, too steep or blocked by " + block?.name);
            return pass;
        }

        internal static EchoCheck WaterCheck(EchoRoomProbe room) => Measure("water_bed_and_exits", probe =>
        {
            if (room.Plan == null) throw new InvalidDataException("No Echo validation plan.");
            if (room.Plan.waters.Length == 0) { probe.Expect(true, Vector3.zero, ""); probe.Note = "No declared water."; }
            foreach (var water in room.Plan.waters)
            {
                var surface = room.Find(water.surface);
                if (!surface) throw new InvalidDataException("Missing water surface " + water.surface);
                var filters = surface.GetComponentsInChildren<MeshFilter>();
                probe.Expect(filters.Length > 0, room.Local(surface.position), "No water surface mesh.");
                foreach (var filter in filters)
                {
                    var mesh = filter.sharedMesh;
                    var vertices = mesh.vertices.Select(v => room.Local(filter.transform.TransformPoint(v))).ToArray();
                    var triangles = mesh.triangles;
                    for (int t = 0; t < triangles.Length; t += 3)
                    {
                        Vector3 a = vertices[triangles[t]], b = vertices[triangles[t + 1]], c = vertices[triangles[t + 2]];
                        int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(Vector3.Distance(a,b),
                            Mathf.Max(Vector3.Distance(b,c),Vector3.Distance(c,a))) / .22f));
                        for (int i = 0; i <= steps; i++)
                        for (int j = 0; j <= steps - i; j++)
                        {
                            var p = a + (b - a) * (i / (float)steps) + (c - a) * (j / (float)steps);
                            if (!water.followSurface) p.y = water.level;
                            bool bed = room.Support(p, .025f, water.maxDepth + .01f, out var hit);
                            probe.Expect(bed && room.Local(hit.point).y <= p.y + .025f &&
                                Vector3.Angle(hit.normal, Vector3.up) <= room.Player.Slope, p, "Water has no walkable bed within the declared depth.");
                        }
                    }
                }
                probe.Expect(water.exits.Length >= 2, room.Local(surface.position), "Declare two walk-out approaches for the crossing.");
                int verified = 0;
                foreach (var exit in water.exits)
                {
                    var local = new EchoProbe();
                    CheckFoot(room, local, exit, "water exit", out var foot);
                    var center = room.Local(surface.position);
                    center.y = water.level;
                    var start = center;
                    bool route = local.Failures == 0 && foot.y >= water.level - .015f;
                    Vector3? previous = null;
                    foreach (var sample in Stations(new EchoValidationPlan.Band { name = "water exit", points = new[] { start, exit } }, .10f))
                    {
                        var p = sample.point;
                        if (!CheckFoot(room, local, p, "water exit approach", out var grounded)) continue;
                        if (previous.HasValue && Mathf.Abs(previous.Value.y - grounded.y) > room.Player.Step + .015f)
                            route = false;
                        previous = grounded;
                    }
                    if (route && local.Failures == 0) verified++;
                    probe.Expect(route && local.Failures == 0, exit, "Water exit lacks a continuous, capsule-clear path to dry ground.");
                }
                probe.Note = $"{verified}/{water.exits.Length} exits verified.";
            }
        });

        internal static EchoCheck Markers(EchoRoomProbe room) => Measure("habitat_spawn_ground", probe =>
        {
            if (room.Plan == null) throw new InvalidDataException("No Echo validation plan.");
            var data = room.Plan.habitatMarkers.Select(room.Find).Concat(
                room.Room.GetComponentsInChildren<CrystalSpawnPoint>(true).Select(m => m.transform)).Distinct().ToArray();
            foreach (var marker in data)
            {
                if (!marker) { probe.Expect(false, Vector3.zero, "Declared habitat marker path is missing."); continue; }
                var p = room.Local(marker.position);
                bool solid = room.Support(p, .06f, .06f, out var hit, room.Solids);
                bool onRoute = room.Plan.routes.Any(r => r.points.Zip(r.points.Skip(1), (a,b) => DistanceXZ(p, a, b))
                    .Any(d => d <= r.width * .5f));
                bool dry = !room.Plan.waters.Any(w => room.Find(w.surface) && p.y < w.level &&
                    room.Find(w.surface).GetComponentsInChildren<Renderer>().Any(r => r.bounds.SqrDistance(room.World(
                        new Vector3(p.x, w.level, p.z))) < .001f));
                probe.Expect(solid && onRoute && dry && room.Clear(p, out _) &&
                    Vector3.Angle(hit.normal, Vector3.up) <= room.Player.Slope, p, marker.name + " is not on dry, route-accessible walkable ground.");
            }
            probe.Expect(true, Vector3.zero, "");
            probe.Note = $"{data.Length} authored markers. CrystalSpawnPoint reused as data.";
        });

        internal static EchoCheck Containment(EchoRoomProbe room, Func<ConnectionSocket, bool> isOpen) =>
            Measure("boundary_capsule_jump_containment", probe =>
        {
            if (!room.HasEnvelope) throw new InvalidDataException("Missing placement envelope.");
            var bounds = room.Envelope;
            var apertures = room.Sockets.Where(isOpen).ToArray();
            var player = room.Player;
            bool Aperture(Vector3 point, Vector3 outward) => apertures.Any(socket =>
            {
                var origin = room.Local(socket.WorldPosition);
                var normal = Outward(socket);
                var tangent = Vector3.Cross(Vector3.up, normal);
                var d = point - origin;
                return outward == normal && Mathf.Abs(Vector3.Dot(d, tangent)) <= 1.5f - player.Radius &&
                    d.y >= -.06f && d.y + player.Height <= 4f;
            });

            var envelopeCeiling = bounds.max.y - player.Center.y + player.Height * .5f;
            int launches = 0;
            foreach (var outward in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                var tangent = Vector3.Cross(Vector3.up, outward);
                float half = Mathf.Abs(Vector3.Dot(bounds.extents, tangent));
                float outwardHalf = Mathf.Abs(Vector3.Dot(bounds.extents, outward));
                int stations = Mathf.CeilToInt(2 * half / (player.Radius * .95f));
                for (int i = 0; i <= stations; i++)
                {
                    float along = Mathf.Lerp(-half, half, i / (float)stations);
                    var edge = bounds.center + tangent * along + outward * outwardHalf;
                    foreach (float depth in new[] { .64f, 1.35f, 2.45f })
                    {
                        var candidate = edge - outward * depth;
                        foreach (var start in WalkableLevels(room, candidate, bounds))
                        {
                            launches++;
                            var outside = start + outward * (depth + player.Radius + .12f);
                            if (!Aperture(outside, outward))
                                probe.Expect(room.CapsuleHits(start, outside, out var hit) && !hit.CompareTag("Climbable"),
                                    start, "A walking capsule can reach the exterior or climb the shell.");
                            float velocity = Mathf.Sqrt(player.Apex * -2 * player.Gravity);
                            var previous = start;
                            bool blocked = false;
                            for (float time = .025f; time <= 1.2f; time += .025f)
                            {
                                float y = velocity * time + .5f * player.Gravity * time * time;
                                if (y < 0) break;
                                var air = start + outward * (player.RunSpeed * time) + Vector3.up * y;
                                if (room.CapsuleHits(previous, air, out var hit) || !room.Clear(air, out hit))
                                {
                                    blocked = !hit.CompareTag("Climbable");
                                    break;
                                }
                                previous = air;
                                if (air.y + player.Height <= envelopeCeiling &&
                                    Vector3.Dot(air - edge, outward) <= player.Radius) continue;
                                blocked = Aperture(air, outward);
                                break;
                            }
                            probe.Expect(blocked || (previous.y + player.Height <= envelopeCeiling &&
                                Vector3.Dot(previous - edge, outward) <= player.Radius), previous,
                                "A full jump can extend the capsule beyond the collision envelope.");
                        }
                    }
                }
            }
            int vertical = 0;
            for (float x = bounds.min.x + .5f; x < bounds.max.x; x += .75f)
            for (float z = bounds.min.z + .5f; z < bounds.max.z; z += .75f)
            {
                var p = new Vector3(x, bounds.max.y - .03f, z);
                float distance = bounds.size.y - .015f;
                bool floor = room.Support(p, 0, distance, out _, room.Solids);
                probe.Expect(floor, p, "Missing solid underfloor on interior fall probe.");
                foreach (var foot in WalkableLevels(room, p, bounds))
                {
                    vertical++;
                    var dest = foot + Vector3.up * player.Apex;
                    probe.Expect(dest.y + player.Height <= bounds.max.y + .01f ||
                        room.CapsuleHits(foot, dest, out _), foot, "Vertical jump exits the top of the envelope.");
                }
            }
            probe.Expect(launches > 0 && vertical > 0, Vector3.zero, "No legal ground or elevated launches were sampled.");
            probe.Note = $"{launches} perimeter launches with walk and analytic run-jump arcs, {vertical} vertical jump starts. Apertures={apertures.Length}.";
        });

        static IEnumerable<Vector3> WalkableLevels(EchoRoomProbe room, Vector3 point, Bounds bounds)
        {
            var world = room.World(new Vector3(point.x, bounds.max.y - .02f, point.z));
            foreach (var hit in Physics.RaycastAll(world, Vector3.down, bounds.size.y, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider.transform.IsChildOf(room.Room.transform) || Vector3.Angle(hit.normal, Vector3.up) > room.Player.Slope) continue;
                var local = room.Local(hit.point);
                if (local.y + room.Player.Height > bounds.max.y + .01f || !room.Clear(local, out _)) continue;
                yield return local;
            }
        }
    }
}
