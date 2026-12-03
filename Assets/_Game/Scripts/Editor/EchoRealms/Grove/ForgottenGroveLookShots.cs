using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Shirel.EchoRealms.Validation;
using UnityEditor;
using UnityEngine;

namespace Shirel.EchoRealms.Grove
{
    /// B5b-1 iteration helper: render the Grove look views of a candidate prefab directly (no Studio request round trip),
    /// optionally hiding children whose name contains one of the `hide` tokens (comma separated), to isolate which
    /// piece makes a visual problem. Views are filtered by `only` (comma separated name fragments; empty = all).
    public static partial class ForgottenGroveGreybox
    {
        public static string Shots(string version, string prefix, string hide = "", string only = "", string output = null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Rooms/StudioDrafts/ForgottenGrove/{version}/Studio_Room.prefab");
            if (!prefab) return "no prefab for " + version;
            var views = LookViews();
            if (!string.IsNullOrEmpty(only))
            {
                var keys = only.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
                views = views.Where(v => keys.Any(k => v.name.Contains(k))).ToArray();
            }
            var tokens = (hide ?? "").Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
            output ??= Path.Combine("Library/RoomStudio", Job, "dbg");
            Directory.CreateDirectory(output);
            var files = RoomStudioTools.Capture(prefab, views, output, prefix, false, null, (utility, instance) =>
            {
                if (tokens.Length == 0) return;
                foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
                {
                    for (var t = r.transform; t != null && t != instance.transform; t = t.parent)
                        if (tokens.Any(k => t.name.Contains(k))) { r.enabled = false; break; }
                }
            });
            return string.Join("\n", files ?? new string[0]);
        }

        /// Measured orbit clearance (ER-21 method, B5b-1): runs the B3 route camera check on a built candidate and appends
        /// every eye that intersects scatter to LookSources/orbit_clearance.txt (0.5 m grid, x,z), which ScatterMask turns
        /// into 1.4 m scatter-free holes on the next PrepareLook. Crest-woods hits are left out (fixed in the horizon mesh).
        public static string RecordOrbitClearance(string version)
        {
            var def = AssetDatabase.LoadAssetAtPath<RoomDefinition>($"Assets/_Game/Rooms/StudioDrafts/ForgottenGrove/{version}/Definitions/Studio_Room_Def.asset");
            var result = EchoValidation.WithRoom(def, room => EchoValidation.CameraPath(room));
            // B5b-1c: new scatter points go to the post-build list (deactivation), not the scatter mask, so the scatter RNG
            // sequence and every other instance stay where they are.
            var file = ClearancePostFile;
            var known = File.Exists(file) ? File.ReadAllLines(file).ToList() : new List<string>();
            int added = 0;
            if (result.failures != null)
                foreach (var f in result.failures)
                {
                    if (f.detail.Contains("Crest woods"))
                    {
                        var crestFile = LookSources + "/crest_clearance.txt";
                        var line = (Mathf.Round(f.point.x)).ToString(CultureInfo.InvariantCulture) + "," + (Mathf.Round(f.point.z)).ToString(CultureInfo.InvariantCulture);
                        var lines = File.Exists(crestFile) ? File.ReadAllLines(crestFile).ToList() : new List<string>();
                        if (!lines.Contains(line)) { lines.Add(line); File.WriteAllLines(crestFile, lines); added++; }
                        continue;
                    }
                    if (!f.detail.Contains("Clump_") && !f.detail.Contains("Stone_")) continue;
                    string key = (Mathf.Round(f.point.x * 2) / 2).ToString(CultureInfo.InvariantCulture) + "," +
                                 (Mathf.Round(f.point.z * 2) / 2).ToString(CultureInfo.InvariantCulture);
                    if (known.Contains(key)) continue;
                    known.Add(key); added++;
                }
            File.WriteAllLines(file, known);
            return $"camera {result.status} {result.detail}; {added} new clearance points ({known.Count} total)";
        }
    }
}
