using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Shirel.EchoRealms.Grotto
{
    /// B7c checks (edit mode, on a built candidate prefab).
    /// DoorView(ver, csv): from the real 1.75 m eye in the south doorway, cast a ray to every vertex of the hero crystal
    /// (render mesh, world space) and count how many are seen (first hit = the hero itself, or no collider hit before the
    /// vertex). Blockers are logged by name. Also reports the angular margin between the hero and the arch pillars.
    public static class CrystalGrottoB7c
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static readonly Vector3 DoorEye = new(0, 1.75f, -31.2f);

        public static string DoorView(string version, string outCsv)
        {
            var root = PrefabUtility.LoadPrefabContents(CrystalGrottoBuilder.Folder(version) + "/Studio_Room.prefab");
            try
            {
                var physics = root.scene.GetPhysicsScene();
                Physics.SyncTransforms();
                var hero = root.GetComponentsInChildren<MeshFilter>(true).Where(f => f.transform.GetComponentsInParent<Transform>(true).Any(t => t.name.StartsWith("Crystal hero"))).ToArray();
                if (hero.Length == 0) return "FAIL no hero";
                var heroCols = new HashSet<Collider>(hero.SelectMany(f => f.transform.GetComponentsInParent<Transform>(true).First(t => t.name.StartsWith("Crystal hero")).GetComponentsInChildren<Collider>(true)));
                var eye = root.transform.TransformPoint(DoorEye);
                var pts = new List<Vector3>();
                foreach (var f in hero)
                {
                    var v = f.sharedMesh.vertices;
                    for (int i = 0; i < v.Length; i += 1) pts.Add(f.transform.TransformPoint(v[i]));
                }
                // de-duplicate (flat-shaded meshes repeat positions)
                pts = pts.Select(p => new Vector3(Mathf.Round(p.x * 20) / 20, Mathf.Round(p.y * 20) / 20, Mathf.Round(p.z * 20) / 20)).Distinct().ToList();
                // The hero = everything above its plinth top (vertices below are buried in the plinth or the ground).
                var plinth = root.GetComponentsInChildren<Renderer>(true).Where(r => r.transform.GetComponentsInParent<Transform>(true).Any(t => t.name == "Hero plinth")).ToArray();
                float plinthTop = plinth.Length > 0 ? plinth.Max(r => r.bounds.max.y) : float.NegativeInfinity;
                int all = pts.Count;
                pts = pts.Where(p => p.y > plinthTop).ToList();
                var blockers = new Dictionary<string, int>();
                int seen = 0;
                var csv = new StringBuilder("x,y,z,seen,blocker\n");
                var hits = new RaycastHit[32];
                foreach (var p in pts)
                {
                    var d = p - eye; float dist = d.magnitude;
                    int n = physics.Raycast(eye, d / dist, hits, dist - .25f);
                    string blk = "";
                    float best = float.MaxValue;
                    for (int i = 0; i < n; i++)
                    {
                        if (heroCols.Contains(hits[i].collider)) continue;
                        if (hits[i].distance < best) { best = hits[i].distance; blk = hits[i].collider.name; }
                    }
                    // a hero vertex on the far side of its own body is hidden by the hero, which is fine: only count others.
                    bool ok = blk == "";
                    if (ok) seen++; else blockers[blk] = blockers.GetValueOrDefault(blk) + 1;
                    var lp = root.transform.InverseTransformPoint(p);
                    csv.AppendLine($"{lp.x.ToString("0.00", Inv)},{lp.y.ToString("0.00", Inv)},{lp.z.ToString("0.00", Inv)},{(ok ? 1 : 0)},{blk}");
                }
                if (!string.IsNullOrEmpty(outCsv)) { Directory.CreateDirectory(Path.GetDirectoryName(outCsv)); File.WriteAllText(outCsv, csv.ToString()); }
                // hero silhouette extent in screen-ish angles from the eye
                float minYaw = 999, maxYaw = -999;
                foreach (var p in pts) { var d = root.transform.InverseTransformPoint(p) - DoorEye; float a = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; minYaw = Mathf.Min(minYaw, a); maxYaw = Mathf.Max(maxYaw, a); }
                var sb = new StringBuilder($"door view {version}: eye {DoorEye}, hero vertices above the plinth top {plinthTop:0.00} = {pts.Count} of {all}, seen {seen} ({100f * seen / pts.Count:0.0}%), hero yaw {minYaw:0.0}..{maxYaw:0.0} deg; blockers:");
                foreach (var kv in blockers.OrderByDescending(k => k.Value)) sb.Append($" {kv.Key}={kv.Value}");
                return (seen == pts.Count ? "PASS " : "FAIL ") + sb.ToString();
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// Where the arch's inner edge is: yaw of the first collider hit along a fan of rays from the door eye (heights 1..12 m).
        public static string ArchFan(string version)
        {
            var root = PrefabUtility.LoadPrefabContents(CrystalGrottoBuilder.Folder(version) + "/Studio_Room.prefab");
            try
            {
                var physics = root.scene.GetPhysicsScene();
                Physics.SyncTransforms();
                var eye = root.transform.TransformPoint(DoorEye);
                var sb = new StringBuilder("arch fan (yaw deg -> first hit within 8 m):\n");
                foreach (float pitch in new[] { 0f, 5f, 10f, 15f, 20f })
                {
                    sb.Append($"pitch {pitch}: ");
                    for (float yaw = -40; yaw <= 0.1f; yaw += 2.5f)
                    {
                        var dir = Quaternion.Euler(-pitch, yaw, 0) * Vector3.forward;
                        if (physics.Raycast(eye, root.transform.TransformDirection(dir), out var h, 8f))
                            sb.Append($"{yaw.ToString("0.0", Inv)}:{h.collider.name}@{h.distance.ToString("0.0", Inv)} ");
                    }
                    sb.AppendLine();
                }
                return sb.ToString();
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
