using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Shirel.EchoRealms.Validation
{
    internal static partial class EchoValidation
    {
        const int MaskWidth = 256, MaskHeight = 144;

        internal static EchoCheck Skyline(EchoRoomProbe room, string output) => Measure("roof_backdrop_id_sweep", probe =>
        {
            if (room.Plan == null || !room.HasEnvelope) throw new InvalidDataException("A mask sweep needs an Echo plan and envelope.");
            var draw = RenderMeshes(room.Room.transform);
            var forbidden = MeshRoles(room, room.Plan.hiddenSurfaces);
            var ignore = MeshRoles(room, room.Plan.maskIgnore);
            probe.Expect(forbidden.Count > 0, Vector3.zero, "Declare physical shell/backdrop witness renderer paths.");
            var shader = Shader.Find("Hidden/Shirel/EchoValidationId");
            if (!shader) throw new InvalidDataException("Cannot load the ID shader.");
            var safe = new Material(shader);
            var leak = new Material(shader);
            safe.SetColor("_IdColor", Color.white);
            leak.SetColor("_IdColor", Color.magenta);
            var temp = RenderTexture.GetTemporary(MaskWidth, MaskHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var image = new Texture2D(MaskWidth, MaskHeight, TextureFormat.RGBA32, false, true);
            var prior = RenderTexture.active;
            var layers = new HashSet<int>(Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include)
                .Select(renderer => renderer.gameObject.layer));
            int layer = Enumerable.Range(8, 24).Reverse().First(i => !layers.Contains(i));
            var states = draw.Select(renderer => (renderer, layer: renderer.gameObject.layer,
                materials: renderer.sharedMaterials, hidden: renderer.forceRenderingOff)).ToArray();
            var cameraObject = new GameObject("Echo mask probe", typeof(Camera)) { hideFlags = HideFlags.HideAndDontSave };
            var camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.blue;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.useOcclusionCulling = false;
            camera.cullingMask = 1 << layer;
            camera.fieldOfView = 67f;
            camera.nearClipPlane = .08f;
            camera.farClipPlane = 230f;
            camera.targetTexture = temp;
            var rows = new List<string> { "index,x,y,z,yaw,pitch,mode,allowed_pixels,shell_pixels,void_pixels" };
            int index = 0, max = 0, ground = 0, jump = 0;
            try
            {
                foreach (var (renderer, _, materials, _) in states)
                {
                    renderer.gameObject.layer = layer;
                    renderer.sharedMaterials = Enumerable.Repeat(forbidden.Contains(renderer) ? leak : safe, materials.Length).ToArray();
                    if (ignore.Contains(renderer)) renderer.forceRenderingOff = true;
                }
                var witnesses = LegalFeet(room).ToArray();
                foreach (var foot in witnesses)
                {
                    bool sampledGround = false, sampledJump = false;
                    foreach (var (eye, yaw, pitch, mode) in Eyes(room, foot))
                    {
                        if (mode == "ground") sampledGround = true;
                        else if (mode == "orbit") sampledJump = true;
                        var world = room.World(eye);
                        var rotation = room.Room.transform.rotation * Quaternion.Euler(pitch, yaw, 0);
                        camera.transform.SetPositionAndRotation(world, rotation);
                        camera.Render();
                        RenderTexture.active = temp;
                        image.ReadPixels(new Rect(0,0,MaskWidth,MaskHeight), 0,0,false);
                        var pixels = image.GetPixels32();
                        int white = pixels.Count(p => p.r > 240 && p.g > 240 && p.b > 240);
                        int shell = pixels.Count(p => p.r > 240 && p.g < 15 && p.b > 240);
                        int uncovered = pixels.Count(p => p.r < 15 && p.g < 15 && p.b > 240);
                        int invalid = shell + uncovered;
                        rows.Add(FormattableString.Invariant($"{index},{eye.x:F3},{eye.y:F3},{eye.z:F3},{yaw:F1},{pitch:F1},{mode},{white},{shell},{uncovered}"));
                        probe.Expect(invalid == 0 && white == pixels.Length, eye,
                            $"{mode} yaw {yaw} pitch {pitch}: {shell} shell/witness pixels and {uncovered} uncovered pixels.");
                        if (index == 0 || invalid > max)
                        {
                            image.Apply();
                            File.WriteAllBytes(output + ".png", image.EncodeToPNG());
                        }
                        max = Mathf.Max(max, invalid);
                        index++;
                    }
                    if (sampledGround) ground++;
                    if (sampledJump) jump++;
                }
                probe.Expect(ground >= 8 && jump >= 1, Vector3.zero, "Need eight legal eye points and at least one jump/orbit pose.");
                probe.Note = $"{ground} legal feet, {jump} with jump orbits, {index} views. Max forbidden pixels={max}; see mask PNG/CSV.";
            }
            finally
            {
                foreach (var (renderer, previousLayer, materials, hidden) in states)
                {
                    renderer.gameObject.layer = previousLayer;
                    renderer.sharedMaterials = materials;
                    renderer.forceRenderingOff = hidden;
                }
                camera.targetTexture = null;
                Object.DestroyImmediate(cameraObject);
                RenderTexture.active = prior;
                RenderTexture.ReleaseTemporary(temp);
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(safe);
                Object.DestroyImmediate(leak);
                File.WriteAllLines(output + ".csv", rows);
            }
        });

        static HashSet<Renderer> MeshRoles(EchoRoomProbe room, string[] paths)
        {
            var set = new HashSet<Renderer>();
            foreach (var path in paths)
            {
                var root = room.Find(path);
                if (!root) throw new InvalidDataException("Missing mask role path " + path);
                foreach (var renderer in RenderMeshes(root)) set.Add(renderer);
            }
            return set;
        }

        static IEnumerable<Vector3> LegalFeet(EchoRoomProbe room)
        {
            float spacing = Mathf.Clamp(Mathf.Max(room.Envelope.size.x, room.Envelope.size.z) / 5f, 1f, 8f);
            var bounds = room.Envelope;
            for (float x = bounds.min.x + spacing * .5f; x < bounds.max.x; x += spacing)
            for (float z = bounds.min.z + spacing * .5f; z < bounds.max.z; z += spacing)
                foreach (var foot in WalkableLevels(room, new Vector3(x, 0, z), bounds))
                    yield return foot;
            foreach (var socket in room.Sockets)
            {
                var p = room.Local(socket.WorldPosition) - Outward(socket) * 2f;
                if (room.Clear(p, out _)) yield return p;
            }
            foreach (var eye in room.Plan.elevatedEyes)
            {
                if (!room.Support(eye, .12f, .12f, out _, room.Solids) || !room.Clear(eye, out _))
                    throw new InvalidDataException("Elevated eye start is unsupported or blocked: " + eye);
                yield return eye;
            }
        }

        static IEnumerable<(Vector3 eye, float yaw, float pitch, string mode)> Eyes(EchoRoomProbe room, Vector3 foot)
        {
            var target = foot + Vector3.up * 1.53f;
            for (int yaw = 0; yaw < 360; yaw += 90)
            {
                yield return (target, yaw, 0, "ground");
                yield return (target, yaw + 45, -35, "up");
                var raised = foot + Vector3.up * room.Player.Apex;
                if (room.CapsuleHits(foot, raised, out _) || !room.Clear(raised, out _)) continue;
                var pivot = raised + Vector3.up * 1.53f;
                foreach (float pitch in new[] { -20f, 20f, 70f })
                {
                    var q = Quaternion.Euler(pitch, yaw, 0);
                    var localDirection = q * Vector3.back;
                    var direction = room.Room.transform.TransformDirection(localDirection);
                    float distance = 12f;
                    for (int axis = 0; axis < 3; axis++)
                    {
                        if (Mathf.Abs(localDirection[axis]) < .0001f) continue;
                        var face = localDirection[axis] > 0 ? room.Envelope.max[axis] : room.Envelope.min[axis];
                        distance = Mathf.Min(distance, (face - pivot[axis]) / localDirection[axis] - .12f);
                    }
                    distance = Mathf.Max(0, distance);
                    var origin = room.World(pivot);
                    var hit = Physics.SphereCastAll(origin, .30f, direction, distance, ~0, QueryTriggerInteraction.Ignore)
                        .Where(h => h.collider.transform.IsChildOf(room.Room.transform) && h.distance > .001f)
                        .OrderBy(h => h.distance).FirstOrDefault();
                    if (hit.collider) distance = Mathf.Max(.0f, hit.distance - .20f);
                    var eye = pivot + q * Vector3.back * distance;
                    yield return (eye, yaw, pitch, "orbit");
                }
            }
        }

        internal static EchoCheck CameraPath(EchoRoomProbe room) => Measure("route_camera_clipping", probe =>
        {
            if (room.Plan?.routes.Length is not > 0) throw new InvalidDataException("No declared route camera path.");
            var cameraObject = new GameObject("Echo route view probe", typeof(Camera)) { hideFlags = HideFlags.HideAndDontSave };
            var camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false;
            camera.nearClipPlane = .08f;
            camera.fieldOfView = 67f;
            camera.aspect = 16f / 9;
            var visuals = CameraVisuals(room.Room.transform);
            try
            {
                foreach (var route in room.Plan.routes)
                foreach (var sample in Stations(route, .50f))
                {
                    if (!room.Support(sample.point, room.Player.Step, room.Player.Step, out var hit, room.Solids)) continue;
                    var foot = room.Local(hit.point);
                    foreach (var (eye, yaw, pitch, _) in Eyes(room, foot))
                    {
                        camera.transform.SetPositionAndRotation(room.World(eye),
                            room.Room.transform.rotation * Quaternion.Euler(pitch, yaw, 0));
                        var block = CameraObstruction(camera, room.Room.transform, visuals);
                        probe.Expect(!block, eye, route.name + " eye/near-plane intersects " + block?.name);
                    }
                }
            }
            finally { Object.DestroyImmediate(cameraObject); }
        });

        // B6b: the per-room camera look only switches on inside EchoRealmRoom.cameraVolume. The volume must be sized,
        // hold every declared route station from the feet to above the head, and stay inside the placement footprint
        // (so a neighbour room's camera never resolves to this room).
        internal static EchoCheck CameraVolume(EchoRoomProbe room) => Measure("echo_camera_volume", probe =>
        {
            if (!room.Room.TryGetComponent<EchoRealmRoom>(out var echo) || !echo.Profile)
                throw new InvalidDataException("No EchoRealmRoom with a profile.");
            if (room.Plan?.routes.Length is not > 0) throw new InvalidDataException("No declared route.");
            if (!room.HasEnvelope) throw new InvalidDataException("No placement footprint.");
            var volume = new SerializedObject(echo).FindProperty("cameraVolume").boundsValue;
            var size = volume.size;
            probe.Expect(size.x > 1f && size.y > 1f && size.z > 1f, volume.center, $"cameraVolume is not sized ({size})");
            var outer = room.Envelope;
            outer.Expand(.1f);
            probe.Expect(outer.Contains(volume.min) && outer.Contains(volume.max), volume.center,
                $"cameraVolume {volume.min}..{volume.max} leaves the footprint {room.Envelope.min}..{room.Envelope.max}");
            int stations = 0;
            foreach (var route in room.Plan.routes)
            foreach (var sample in Stations(route, .50f))
            {
                var foot = room.Support(sample.point, room.Player.Step, room.Player.Step, out var hit, room.Solids)
                    ? room.Local(hit.point) : sample.point;
                stations++;
                probe.Expect(volume.Contains(foot + Vector3.up * .1f), foot, route.name + " foot outside cameraVolume");
                probe.Expect(volume.Contains(foot + Vector3.up * 1.8f), foot, route.name + " head outside cameraVolume");
            }
            probe.Note = FormattableString.Invariant(
                $"volume center=({volume.center.x:0.##},{volume.center.y:0.##},{volume.center.z:0.##}) size=({size.x:0.##},{size.y:0.##},{size.z:0.##}) stations={stations} ownsRoomLights={echo.OwnsRoomLights}");
        });

        internal static Renderer[] CameraVisuals(Transform room) => RenderMeshes(room)
            .Where(renderer => !renderer.TryGetComponent<Collider>(out var solid) || !solid.enabled || solid.isTrigger)
            .ToArray();

        internal static Component CameraObstruction(Camera camera, Transform room, Renderer[] visuals)
        {
            float near = camera.nearClipPlane;
            float halfHeight = near * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
            var rotation = camera.transform.rotation;
            var center = camera.transform.position + camera.transform.forward * (near * .5f);
            var volume = new Vector3(halfHeight * camera.aspect, halfHeight, near * .5f);
            var collision = Physics.OverlapBox(center, volume, rotation, ~0, QueryTriggerInteraction.Ignore)
                .FirstOrDefault(c => c.transform == room || c.transform.IsChildOf(room));
            if (collision) return collision;
            var worldBounds = new Bounds(center, Vector3.zero);
            foreach (var corner in Corners(new Bounds(Vector3.zero, volume * 2f)))
                worldBounds.Encapsulate(center + rotation * corner);
            var local = Matrix4x4.TRS(center, rotation, Vector3.one).inverse;
            foreach (var renderer in visuals)
            {
                if (!renderer || !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                    !worldBounds.Intersects(renderer.bounds)) continue;
                var toEye = local * renderer.localToWorldMatrix;
                var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                var vertices = mesh.vertices.Select(toEye.MultiplyPoint3x4).ToArray();
                var triangles = mesh.triangles;
                for (int i = 0; i < triangles.Length; i += 3)
                    if (TriangleInBox(vertices[triangles[i]], vertices[triangles[i + 1]], vertices[triangles[i + 2]], volume))
                        return renderer;
            }
            return null;
        }

        internal static Color32[] ReadCamera(Camera camera, int width, int height, string path = null)
        {
            var active = RenderTexture.active;
            var previous = camera.targetTexture;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                var pixels = image.GetPixels32();
                if (path != null)
                {
                    image.Apply();
                    File.WriteAllBytes(path, image.EncodeToPNG());
                }
                return pixels;
            }
            finally
            {
                camera.targetTexture = previous;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(image);
            }
        }

        static int Difference(Color32[] a, Color32[] b, int threshold = 0)
        {
            int count = 0;
            for (int i = 0; i < a.Length; i++)
                if (Mathf.Max(Mathf.Abs(a[i].r - b[i].r),
                    Mathf.Max(Mathf.Abs(a[i].g - b[i].g), Mathf.Abs(a[i].b - b[i].b))) > threshold) count++;
            return count;
        }

        internal static EchoCheck LightingPair(Camera a, Camera b, Action changeA, Action restoreA, string output) =>
            Measure("two_room_lighting_isolation", probe =>
        {
            const int width = 480, height = 270;
            string Environment() => string.Join("|", UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,
                RenderSettings.ambientMode, RenderSettings.ambientLight, RenderSettings.fog, RenderSettings.skybox);
            var beforeEnvironment = Environment();
            var aAB = ReadCamera(a, width, height, output + "_a_baseline.png");
            var bAB = ReadCamera(b, width, height, output + "_b_baseline.png");
            var bBA = ReadCamera(b, width, height);
            var aBA = ReadCamera(a, width, height);
            try
            {
                changeA();
                var aWarmAB = ReadCamera(a, width, height, output + "_a_changed.png");
                var bWarmAB = ReadCamera(b, width, height, output + "_b_changed.png");
                var bWarmBA = ReadCamera(b, width, height);
                var aWarmBA = ReadCamera(a, width, height);
                int changed = Difference(aAB, aWarmAB);
                int spill = Difference(bAB, bWarmAB);
                int order = Difference(aAB, aBA) + Difference(bAB, bBA) +
                    Difference(aWarmAB, aWarmBA) + Difference(bWarmAB, bWarmBA);
                probe.Expect(changed > 24, Vector3.zero, $"A profile/light change affected only {changed} pixels; control invalid.");
                probe.Expect(spill == 0, Vector3.zero, $"B changed in {spill} pixels under A's profile and light change.");
                probe.Expect(order == 0, Vector3.zero, $"AB and BA differ in {order} pixels.");
                probe.Expect(beforeEnvironment == Environment(), Vector3.zero, "Global scene lighting changed.");
                probe.Note = $"A changed pixels={changed}, B spill={spill}, AB/BA differing pixels={order}.";
                File.WriteAllText(output + "_pixels.csv", $"a_changed,b_spill,order_difference,global_equal\n{changed},{spill},{order},{beforeEnvironment == Environment()}\n");
            }
            finally { restoreA(); }
        });

        internal sealed class InteractionWatch
        {
            const int Width = 480, Height = 270;
            const int ChangeThreshold = 10, MinimumPixels = 36;
            readonly Camera camera;
            readonly Renderer[] exclude;
            readonly Pose pose;
            readonly Color32[] before;
            readonly double began, gameBegan;
            readonly System.Diagnostics.Stopwatch work = new();
            readonly string output;
            readonly List<string> rows = new() { "elapsed_seconds,changed_pixels,mean_luma_jump_255,game_seconds" };
            Color32[] previous;
            float lastSample = -1;
            float observed = -1;
            float maxLuma;
            int lastFrame;
            internal bool Finished => lastSample >= 1.5f;

            internal InteractionWatch(Camera camera, Transform player, string output)
            {
                this.camera = camera;
                this.output = output;
                exclude = player ? player.GetComponentsInChildren<Renderer>() : Array.Empty<Renderer>();
                pose = new Pose(camera.transform.position, camera.transform.rotation);
                work.Start();
                before = previous = ReadFixed(output + "_before.png");
                work.Stop();
                began = Time.realtimeSinceStartupAsDouble;
                gameBegan = Time.timeAsDouble;
                lastFrame = Time.frameCount;
            }

            internal void Poll()
            {
                if (lastFrame == Time.frameCount) return;
                lastFrame = Time.frameCount;
                float age = (float)(Time.realtimeSinceStartupAsDouble - began);
                work.Start();
                try
                {
                    var pixels = ReadFixed(null);
                    int changed = Difference(before, pixels, ChangeThreshold);
                    float luma = Mathf.Abs(MeanLuma(pixels) - MeanLuma(previous));
                    previous = pixels;
                    maxLuma = Mathf.Max(luma, maxLuma);
                    rows.Add(FormattableString.Invariant($"{age:F4},{changed},{luma:F4},{Time.timeAsDouble - gameBegan:F4}"));
                    if (observed < 0 && changed >= MinimumPixels)
                    {
                        observed = age;
                        var image = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                        try
                        {
                            image.SetPixels32(pixels);
                            image.Apply();
                            File.WriteAllBytes(output + "_first_change.png", image.EncodeToPNG());
                        }
                        finally { Object.DestroyImmediate(image); }
                    }
                    lastSample = age;
                }
                finally { work.Stop(); }
            }

            internal EchoCheck Write()
            {
                File.WriteAllLines(output + "_frames.csv", rows);
                return new EchoCheck { check = "interaction_visible_response", status = observed >= 0 && observed <= .4f && maxLuma < 20f ? "PASS" : "FAIL",
                    milliseconds = work.Elapsed.TotalMilliseconds, samples = rows.Count - 1,
                    detail = FormattableString.Invariant($"First visible change {observed:F3} s (min {MinimumPixels} pixels at >{ChangeThreshold}/255 RGB change); max mean frame luma delta {maxLuma:F3}/255.") };
            }

            Color32[] ReadFixed(string path)
            {
                var current = new Pose(camera.transform.position, camera.transform.rotation);
                var states = exclude.Select(r => r && r.forceRenderingOff).ToArray();
                try
                {
                    for (int i = 0; i < exclude.Length; i++) if (exclude[i]) exclude[i].forceRenderingOff = true;
                    camera.transform.SetPositionAndRotation(pose.position, pose.rotation);
                    return ReadCamera(camera, Width, Height, path);
                }
                finally
                {
                    camera.transform.SetPositionAndRotation(current.position, current.rotation);
                    for (int i = 0; i < exclude.Length; i++) if (exclude[i]) exclude[i].forceRenderingOff = states[i];
                }
            }

            static float MeanLuma(Color32[] pixels)
            {
                double sum = 0;
                foreach (var p in pixels) sum += .2126 * p.r + .7152 * p.g + .0722 * p.b;
                return (float)(sum / pixels.Length);
            }
        }
    }
}
