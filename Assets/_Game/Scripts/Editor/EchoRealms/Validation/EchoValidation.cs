using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Shirel.EchoRealms.Validation
{
    [Serializable]
    internal sealed class EchoValidationPlan
    {
        public int schema = 1;
        public string ground, bakePlan, bakeManifest;
        public string[] hiddenSurfaces = Array.Empty<string>();
        public string[] maskIgnore = Array.Empty<string>();
        public Band[] routes = Array.Empty<Band>();
        public Band[] seams = Array.Empty<Band>();
        public Band[] features = Array.Empty<Band>();
        public Water[] waters = Array.Empty<Water>();
        public Organic[] props = Array.Empty<Organic>();
        public string[] habitatMarkers = Array.Empty<string>();
        public Vector3[] elevatedEyes = Array.Empty<Vector3>();

        [Serializable] public sealed class Band
        {
            public string name;
            public float width = 1.4f, maxGrade = 25f;
            public Vector3[] points = Array.Empty<Vector3>();
        }

        [Serializable] public sealed class Water
        {
            public string surface;
            public float level, maxDepth = .45f;
            // B5a: a stepped stream has no single level. When set, each surface sample is checked against its own height;
            // level still anchors the declared exits (ER-24).
            public bool followSurface;
            public Vector3[] exits = Array.Empty<Vector3>();
        }

        [Serializable] public sealed class Organic
        {
            public string path;
            public Vector3[] contacts = Array.Empty<Vector3>();
            public bool vegetation;
            public float maxGap = .04f, maxBurial = .04f;
            public string[] contactWith = Array.Empty<string>();
        }

        internal static EchoValidationPlan Read(string prefab)
        {
            var path = Path.ChangeExtension(prefab, ".echo-validation.json");
            if (!File.Exists(path)) return null;
            var plan = JsonUtility.FromJson<EchoValidationPlan>(File.ReadAllText(path));
            if (plan == null || plan.schema != 1) throw new InvalidDataException("Unsupported Echo validation plan " + path);
            return plan;
        }
    }

    [Serializable]
    internal sealed class EchoCheck
    {
        public string check, status, detail;
        public double milliseconds;
        public int samples;
        public Vector3 point;
        [NonSerialized] internal List<(Vector3 point, string detail)> failures;
    }

    internal sealed class EchoProbe
    {
        internal int Samples;
        internal int Failures { get; private set; }
        internal Vector3 FirstPoint { get; private set; }
        internal string FirstFailure { get; private set; }
        internal string Note;

        // ER-25: every failing sample (capped) so a FAIL can be located, not just its first point. Verdicts are unchanged.
        internal readonly List<(Vector3 point, string detail)> All = new();

        internal void Expect(bool condition, Vector3 point, string detail)
        {
            Samples++;
            if (!condition && All.Count < 2000) All.Add((point, detail));
            if (condition || Failures++ != 0) return;
            FirstPoint = point;
            FirstFailure = detail;
        }
    }

    internal sealed class EchoPlayerShape
    {
        internal const string Asset = "Assets/_Game/Player/PLAYER_master.prefab";
        internal readonly float Radius, Height, Step, Skin, Slope, Apex, RunSpeed, Gravity;
        internal readonly Vector3 Center;

        internal EchoPlayerShape()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Asset);
            var controller = prefab.GetComponent<CharacterController>();
            var player = new SerializedObject(prefab.GetComponent<PlayerController>());
            Radius = controller.radius;
            Height = controller.height;
            Center = controller.center;
            Step = controller.stepOffset;
            Slope = controller.slopeLimit;
            Skin = controller.skinWidth;
            Apex = player.FindProperty("jumpHeight").floatValue;
            RunSpeed = player.FindProperty("runSpeed").floatValue;
            Gravity = player.FindProperty("gravity").floatValue;
        }

        internal void Capsule(Vector3 foot, out Vector3 lower, out Vector3 upper)
        {
            var center = foot + Center + Vector3.up * .025f;
            var half = Vector3.up * (Height * .5f - Radius);
            lower = center - half;
            upper = center + half;
        }
    }

    internal sealed class EchoRoomProbe
    {
        internal readonly GameObject Room;
        internal readonly RoomDefinition Definition;
        internal readonly EchoValidationPlan Plan;
        internal readonly EchoPlayerShape Player = new();
        internal readonly ConnectionSocket[] Sockets;
        internal readonly Collider[] Solids, Ground;
        internal readonly Bounds Envelope;
        internal readonly bool HasEnvelope;
        readonly HashSet<Collider> solids;

        internal EchoRoomProbe(GameObject room, RoomDefinition definition, EchoValidationPlan plan,
            IEnumerable<Collider> boundarySeals = null)
        {
            Room = room;
            Definition = definition;
            Plan = plan;
            Sockets = room.GetComponentsInChildren<ConnectionSocket>();
            Solids = room.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).ToArray();
            solids = new HashSet<Collider>(Solids);
            if (boundarySeals != null) solids.UnionWith(boundarySeals);
            if (definition) HasEnvelope = definition.TryGetPlacementFootprint(out Envelope);
            var ground = Find(plan?.ground);
            // Without a role assignment, the perimeter still considers the fitted room's walkable surfaces.
            Ground = ground ? Solids.Where(c => c.transform == ground || c.transform.IsChildOf(ground)).ToArray() : Solids;
        }

        internal Transform Find(string path) => string.IsNullOrEmpty(path) ? null : Room.transform.Find(path);
        internal Vector3 World(Vector3 point) => Room.transform.TransformPoint(point);
        internal Vector3 Local(Vector3 point) => Room.transform.InverseTransformPoint(point);

        internal bool Support(Vector3 point, float above, float below, out RaycastHit hit, Collider[] set = null)
        {
            var ray = new Ray(World(point + Vector3.up * above), Vector3.down);
            hit = default;
            float best = above + below;
            foreach (var collider in set ?? Ground)
            {
                if (!collider.Raycast(ray, out var candidate, best) || candidate.distance >= best) continue;
                best = candidate.distance;
                hit = candidate;
            }
            return hit.collider;
        }

        internal bool Clear(Vector3 point, out Collider obstacle)
        {
            Player.Capsule(World(point), out var lower, out var upper);
            obstacle = Physics.OverlapCapsule(lower, upper, Player.Radius, ~0, QueryTriggerInteraction.Ignore)
                .FirstOrDefault(solids.Contains);
            return !obstacle;
        }

        internal bool CapsuleHits(Vector3 start, Vector3 next, out Collider obstacle)
        {
            Player.Capsule(World(start), out var lower, out var upper);
            var delta = World(next) - World(start);
            obstacle = delta.sqrMagnitude > .000001f ? Physics.CapsuleCastAll(lower, upper, Player.Radius,
                delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => solids.Contains(h.collider)).OrderBy(h => h.distance).Select(h => h.collider).FirstOrDefault() : null;
            return obstacle;
        }
    }

    internal static partial class EchoValidation
    {
        internal static bool IsEcho(GameObject room) => room && room.TryGetComponent<EchoRealmRoom>(out var echo) && echo.Profile;
        internal static bool IsEcho(RoomDefinition def) => def && IsEcho(def.RoomPrefab);

        internal static EchoCheck[] Dressing(EchoRoomProbe room) =>
            new[] { OrganicGrounding(room), OrganicOverlap(room), Vegetation(room), Features(room) };

        internal static EchoCheck[] Terrain(EchoRoomProbe room) =>
            new[] { Continuity(room), Grade(room), WaterCheck(room), Markers(room) };

        internal static string Revision(string prefab)
        {
            string plan = Path.ChangeExtension(prefab, ".echo-validation.json");
            string folder = "Assets/_Game/Scripts/Editor/EchoRealms/Validation";
            var source = Directory.GetFiles(folder, "Echo*Validation.cs").OrderBy(p => p, StringComparer.Ordinal);
            return Hash128.Compute(string.Join("\n", source.Select(File.ReadAllText)) + "\n" +
                (File.Exists(plan) ? File.ReadAllText(plan) : "")).ToString();
        }

        internal static void WriteChecks(string path, IEnumerable<EchoCheck> checks)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
            File.WriteAllLines(path, new[] { CsvHeader }.Concat(checks.Select(Csv)));
        }

        internal static EchoCheck Measure(string name, Action<EchoProbe> run)
        {
            var timer = Stopwatch.StartNew();
            var probe = new EchoProbe();
            try { run(probe); }
            catch (Exception ex) { probe.Expect(false, Vector3.zero, ex.GetType().Name + ": " + ex.Message); }
            return new EchoCheck
            {
                check = name, status = probe.Failures == 0 && probe.Samples > 0 ? "PASS" : "FAIL",
                detail = probe.Failures > 0 ? $"{probe.Failures}/{probe.Samples} violations. {probe.FirstFailure}" :
                    probe.Note ?? (probe.Samples > 0 ? "No violations" : "No samples"),
                samples = probe.Samples, point = probe.FirstPoint, milliseconds = timer.Elapsed.TotalMilliseconds,
                failures = probe.All
            };
        }

        internal static EchoRoomProbe Context(GameObject room, RoomDefinition def, EchoValidationPlan plan,
            IEnumerable<Collider> boundarySeals = null)
        {
            Physics.SyncTransforms();
            return new EchoRoomProbe(room, def, plan, boundarySeals);
        }

        internal static T WithRoom<T>(RoomDefinition def, Func<EchoRoomProbe, T> action)
        {
            var original = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                var room = (GameObject)PrefabUtility.InstantiatePrefab(def.RoomPrefab, scene);
                room.transform.position = new Vector3(0, -6000, 0);
                foreach (var socket in room.GetComponentsInChildren<ConnectionSocket>())
                    if (socket.transform.Find("Door") is Transform door && door) door.gameObject.SetActive(false);
                var plan = EchoValidationPlan.Read(AssetDatabase.GetAssetPath(def.RoomPrefab));
                return action(Context(room, def, plan));
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original);
            }
        }

        internal static IEnumerable<(Vector3 point, Vector3 across, Vector3 forward)> Stations(EchoValidationPlan.Band band, float interval)
        {
            if (band?.points == null || band.points.Length < 2)
                throw new InvalidDataException("A route band needs at least two points.");
            if (!float.IsFinite(band.width) || band.width <= 0 || !float.IsFinite(band.maxGrade) || band.maxGrade <= 0)
                throw new InvalidDataException("Invalid route band limits: " + band.name);
            for (int i = 1; i < band.points.Length; i++)
            {
                var a = band.points[i - 1];
                var b = band.points[i];
                var forward = Vector3.ProjectOnPlane(b - a, Vector3.up).normalized;
                if (forward == Vector3.zero) throw new InvalidDataException("Vertical or duplicate route knots: " + band.name);
                var across = Vector3.Cross(Vector3.up, forward);
                int steps = Mathf.CeilToInt(Vector3.Distance(a, b) / interval);
                for (int j = 0; j <= steps; j++) yield return (Vector3.Lerp(a, b, j / (float)steps), across, forward);
            }
        }

        internal static EchoCheck BakeHash(EchoValidationPlan plan, Geometry.EchoBakePlan testInput = null) =>
            Measure("deterministic_bake_hash", probe =>
        {
            if (plan == null || string.IsNullOrEmpty(plan.bakePlan) || string.IsNullOrEmpty(plan.bakeManifest))
                throw new InvalidDataException("No B2 plan/manifest pair declared.");
            var input = testInput ? testInput : AssetDatabase.LoadAssetAtPath<Geometry.EchoBakePlan>(plan.bakePlan);
            if (!input) throw new FileNotFoundException("Missing B2 plan " + plan.bakePlan);
            string Repeat()
            {
                string hash = null;
                Baking.EchoBaker.InDraft(() =>
                {
                    var baked = Baking.EchoBaker.Build(input);
                    try { hash = Baking.EchoBaker.Hash(baked); }
                    finally { Baking.EchoBaker.Release(baked); }
                });
                return hash;
            }
            var expected = Baking.EchoBaker.SavedHash(Path.GetDirectoryName(plan.bakeManifest));
            var first = Repeat();
            var second = Repeat();
            probe.Note = $"saved={expected} first={first} second={second}";
            probe.Expect(first == second, Vector3.zero, probe.Note);
            probe.Expect(first == expected, Vector3.zero, probe.Note);
        });

        internal static string CsvCell(string value) => "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";

        internal static string Csv(EchoCheck row) => FormattableString.Invariant(
            $"{row.check},{row.status},{row.milliseconds:F3},{row.samples},{row.point.x:F3},{row.point.y:F3},{row.point.z:F3},{CsvCell(row.detail)}");

        internal const string CsvHeader = "check,status,milliseconds,samples,local_x,local_y,local_z,detail";
    }
}
