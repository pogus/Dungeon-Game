using System.Linq;
using System.Text;
using Shirel.EchoRealms.Validation;
using UnityEditor;
using UnityEngine;

namespace Shirel.EchoRealms.PaintedSky
{
    /// B8d debug: re-runs selected Echo validators on a candidate and groups every failing sample (detail -> count, xyz range).
    public static class PaintedSkyDiag
    {
        /// Ray-down heights (room local) over a grid: "name:y@normalAngle" of the first hit per cell.
        public static string Heights(string version, float x0, float z0, float x1, float z1, float step)
        {
            var def = AssetDatabase.LoadAssetAtPath<RoomDefinition>(PaintedSkyBuilder.Folder(version) + "/Definitions/Studio_Room_Def.asset");
            return EchoValidation.WithRoom(def, room =>
            {
                var s = new StringBuilder();
                var t = room.Room.transform;
                for (float z = z0; z <= z1 + 1e-3f; z += step)
                {
                    s.Append($"z{z:0.0}:");
                    for (float x = x0; x <= x1 + 1e-3f; x += step)
                    {
                        var o = t.TransformPoint(new Vector3(x, 3, z));
                        if (Physics.Raycast(o, Vector3.down, out var h, 20, ~0, QueryTriggerInteraction.Ignore))
                            s.Append($" {x:0.0}={t.InverseTransformPoint(h.point).y:0.00}/{Vector3.Angle(h.normal, Vector3.up):0}{h.collider.name[0]}");
                        else s.Append($" {x:0.0}=none");
                    }
                    s.AppendLine();
                }
                return s.ToString();
            });
        }

        public static string Fails(string version, string checks = "bounds,continuity,grade,features,camera")
        {
            var def = AssetDatabase.LoadAssetAtPath<RoomDefinition>(PaintedSkyBuilder.Folder(version) + "/Definitions/Studio_Room_Def.asset");
            var want = checks.Split(',');
            return EchoValidation.WithRoom(def, room =>
            {
                var s = new StringBuilder();
                foreach (var w in want)
                {
                    var c = w switch
                    {
                        "bounds" => EchoValidation.BoundsCheck(room),
                        "continuity" => EchoValidation.Continuity(room),
                        "grade" => EchoValidation.Grade(room),
                        "features" => EchoValidation.Features(room),
                        "camera" => EchoValidation.CameraPath(room),
                        _ => null
                    };
                    if (c == null) continue;
                    s.AppendLine($"{c.check} {c.status} {c.detail}");
                    if (c.failures == null) continue;
                    foreach (var g in c.failures.GroupBy(f => f.detail).OrderByDescending(g => g.Count()).Take(14))
                    {
                        var p = g.Select(f => f.point).ToArray();
                        var mn = p.Aggregate(Vector3.Min); var mx = p.Aggregate(Vector3.Max);
                        s.AppendLine($"  {g.Count()} x {g.Key}  min {mn.ToString("F1")} max {mx.ToString("F1")}");
                    }
                }
                return s.ToString();
            });
        }
    }
}
