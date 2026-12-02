using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Shirel.EchoRealms.Validation
{
    public static partial class EchoValidatorFixtures
    {
        [MenuItem("Tools/Reliquary/Echo B3/Run Edit controls")]
        public static void RunEditMenu()
        {
            RequireEditMode();
            try { RunEdit(); }
            catch (Exception ex) { File.WriteAllText(Evidence + "/edit_failure.md", ex.ToString()); }
        }

        static void RunEdit()
        {
            Directory.CreateDirectory(Evidence);
            var definition = AssetDatabase.LoadAssetAtPath<RoomDefinition>(Draft + "/Reference.asset");
            if (!definition) throw new InvalidOperationException("Run Build fixtures first.");
            var rows = new List<string> { "control,expected," + EchoValidation.CsvHeader };

            void Save(string control, bool pass, EchoCheck result)
            {
                rows.Add(control + "," + (pass ? "PASS" : "FAIL") + "," + EchoValidation.Csv(result));
                File.WriteAllLines(Evidence + "/edit_checks.csv", rows);
            }

            EchoCheck AtRoom(Func<EchoRoomProbe, EchoCheck> check, Action<EchoRoomProbe> edit = null) =>
                EchoValidation.WithRoom(definition, room =>
                {
                    if (edit == null) return check(room);
                    edit(room);
                    return check(EchoValidation.Context(room.Room, room.Definition, room.Plan));
                });
            void Control(string defect, Func<EchoRoomProbe, EchoCheck> check, Action<EchoRoomProbe> edit)
            {
                Save("reference", true, AtRoom(check));
                Save(defect, false, AtRoom(check, edit));
            }

            Control("socket_off_plane", EchoValidation.SocketsCheck,
                room => room.Find("North socket").localPosition -= Vector3.forward * .12f);
            Save("collar_tilt", false, AtRoom(EchoValidation.SocketsCheck, room =>
                room.Find("Ground/North tile").localRotation = Quaternion.Euler(3, 0, 0)));
            Control("collider_outside_vertical_bound", EchoValidation.BoundsCheck,
                room => room.Find("Shell/Roof witness").localPosition += Vector3.up * .32f);
            Save("collider_outside_footprint", false, AtRoom(EchoValidation.BoundsCheck,
                room => room.Find("Shell/East wall").localPosition += Vector3.right * .20f));
            Control("collision_tile_removed", EchoValidation.Continuity,
                room => room.Find("Ground/North tile").GetComponent<Collider>().enabled = false);
            Control("grade_over_controller_limit", EchoValidation.Grade, room =>
            {
                var ramp = Block(room.Find("Ground"), "Over-grade collision", new Vector3(0, -.20f, -1.5f),
                    new Vector3(.82f, .20f, 1f), null);
                ramp.transform.localRotation = Quaternion.Euler(0, 0, 67f);
            });
            Control("floating_rock", EchoValidation.OrganicGrounding,
                room => room.Find("Rock A").localPosition += Vector3.up * .20f);
            Save("buried_rock", false, AtRoom(EchoValidation.OrganicGrounding,
                room => room.Find("Rock A").localPosition -= Vector3.up * .20f));
            Control("duplicate_rock_faces", EchoValidation.OrganicOverlap,
                room => room.Find("Rock B").localPosition = room.Find("Rock A").localPosition);
            Save("overlapping_organic_solids", false, AtRoom(EchoValidation.OrganicOverlap, room =>
            {
                var rock = room.Find("Rock B");
                rock.localPosition = room.Find("Rock A").localPosition + new Vector3(.2f, .04f, .11f);
                rock.localRotation = Quaternion.Euler(13, 35, 18);
            }));
            void UseStaticMeshes(EchoRoomProbe room)
            {
                foreach (string name in new[] { "Rock A", "Rock B" })
                {
                    var root = room.Find(name).gameObject;
                    Object.DestroyImmediate(root.GetComponent<BoxCollider>());
                    root.AddComponent<MeshCollider>().sharedMesh = root.GetComponent<MeshFilter>().sharedMesh;
                }
            }
            Save("separate_non_convex_rocks", true, AtRoom(EchoValidation.OrganicOverlap, UseStaticMeshes));
            Save("overlapping_non_convex_rocks", false, AtRoom(EchoValidation.OrganicOverlap, room =>
            {
                UseStaticMeshes(room);
                var rock = room.Find("Rock B");
                rock.localPosition = room.Find("Rock A").localPosition + new Vector3(.2f, .04f, .11f);
                rock.localRotation = Quaternion.Euler(13, 35, 18);
            }));
            Control("foliage_over_route", EchoValidation.Vegetation,
                room => room.Find("Foliage").localPosition = new Vector3(.25f, 1.58f, -2f));
            Control("unconnected_feature_landing", EchoValidation.Features,
                room => room.Plan.features[0].points[1] = new Vector3(2.5f, .09f, 2.42f));
            Save("raised_ramp_landing", false, AtRoom(EchoValidation.Features,
                room => room.Find("Ramp landing").localPosition += Vector3.up * .52f));
            Control("ford_has_no_bed", EchoValidation.WaterCheck,
                room => room.Find("Ground/North tile").GetComponent<Collider>().enabled = false);
            Save("ford_exit_blocked", false, AtRoom(EchoValidation.WaterCheck, room =>
                Block(room.Room.transform, "Solid ford wall", new Vector3(5, 1, 0), new Vector3(.18f, 2, 1.8f), null)));
            // ER-24: followSurface checks each water sample at its own height (stepped streams). The level mode cannot see a
            // lifted surface, the follow mode must.
            Save("follow_surface_reference", true, AtRoom(EchoValidation.WaterCheck, room =>
                { foreach (var w in room.Plan.waters) w.followSurface = true; }));
            Save("follow_surface_lifted_off_bed", false, AtRoom(EchoValidation.WaterCheck, room =>
            {
                foreach (var w in room.Plan.waters) { w.followSurface = true; room.Find(w.surface).position += Vector3.up * .6f; }
            }));
            Save("level_mode_blind_to_lifted_surface", true, AtRoom(EchoValidation.WaterCheck, room =>
            {
                foreach (var w in room.Plan.waters) { w.followSurface = false; room.Find(w.surface).position += Vector3.up * .6f; }
            }));
            Control("unsupported_marker", EchoValidation.Markers,
                room => room.Find("Habitat marker").localPosition += Vector3.up * .35f);
            Control("slabless_perimeter_open", room => EchoValidation.Containment(room, _ => true),
                room => room.Find("Shell/East wall").GetComponent<Collider>().enabled = false);
            Save("jumpable_perimeter", false, AtRoom(room => EchoValidation.Containment(room, _ => true), room =>
            {
                var wall = room.Find("Shell/East wall");
                wall.localScale = new Vector3(.28f, .95f, 12);
                wall.localPosition = new Vector3(5.86f, .475f, 0);
            }));
            Save("reference", true, AtRoom(room => EchoValidation.Skyline(room, Evidence + "/mask_reference")));
            Save("roof_peek", false, AtRoom(room => EchoValidation.Skyline(room, Evidence + "/mask_roof_peek"),
                room => room.Find("Shell/Safe inner roof").gameObject.SetActive(false)));
            Save("roof_seam", false, AtRoom(room => EchoValidation.Skyline(room, Evidence + "/mask_roof_seam"),
                room => room.Find("Shell/Safe inner roof").localPosition += Vector3.right * .46f));
            Control("camera_eye_inside_crossbar", EchoValidation.CameraPath, room =>
                Block(room.Room.transform, "Camera crossbar", new Vector3(0, 1.53f, -1.6f), new Vector3(1f, .28f, .9f), null));
            Save("camera_hits_render_only_geometry", false, AtRoom(EchoValidation.CameraPath, room =>
                Block(room.Room.transform, "Render-only crossbar", new Vector3(0, 1.53f, -1.6f), new Vector3(1f, .28f, .9f), null, false)));
            var bakeValidation = EchoValidationPlan.Read(AssetDatabase.GetAssetPath(definition.RoomPrefab));
            Save("reference", true, EchoValidation.BakeHash(bakeValidation));
            var changedBake = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Geometry.EchoBakePlan>(bakeValidation.bakePlan));
            try
            {
                changedBake.seed++;
                Save("changed_bake_seed", false, EchoValidation.BakeHash(bakeValidation, changedBake));
            }
            finally { Object.DestroyImmediate(changedBake); }

            string publicOutput = Evidence + "/dispatch";
            Directory.CreateDirectory(publicOutput);
            string prefab = AssetDatabase.GetAssetPath(definition.RoomPrefab);
            DressingAudit.RunPrefab(prefab, publicOutput + "/dressing.json", "");
            var intent = new UnresolvedRouteCheck.Intent { role = "required",
                targets = new[] { new UnresolvedRouteCheck.Target { name = "Protected alcove", role = "required",
                    point = new Vector3(-4.25f, 0, 4.65f), radius = .52f } } };
            string intentPath = Draft + "/AlcoveIntent.json";
            File.WriteAllText(intentPath, JsonUtility.ToJson(intent, true));
            foreach (string name in new[] { "Reference", "Bypass" })
            {
                string path = publicOutput + "/route_" + name.ToLowerInvariant() + ".json";
                UnresolvedRouteCheck.Run(Draft + "/" + name + ".asset", intentPath, path);
                string auditPath = Path.ChangeExtension(path, ".echo.csv");
                string routeRow = File.Exists(auditPath) ? File.ReadLines(auditPath)
                    .Single(line => line.StartsWith("unresolved_route_bypass,")) : "unresolved_route_bypass,UNKNOWN,0,0,0,0,0,Missing route table";
                rows.Add(name.ToLowerInvariant() + "," + (name == "Reference" ? "PASS" : "FAIL") + "," + routeRow);
                File.WriteAllLines(Evidence + "/edit_checks.csv", rows);
            }
            RunWorld(definition, publicOutput);
            File.WriteAllText(Evidence + "/edit_complete.md", "Edit fixture controls and dispatch reports written.\n");
        }

        static void RunWorld(RoomDefinition echo, string output)
        {
            var template = AssetDatabase.LoadAssetAtPath<FloorConfig>("Assets/_Game/Levels/Level01_FloorConfig.asset");
            var config = Object.Instantiate(template);
            try
            {
                Set(config, o =>
                {
                    var pool = o.FindProperty("roomPool");
                    pool.arraySize = 1;
                    pool.GetArrayElementAtIndex(0).objectReferenceValue = echo;
                    o.FindProperty("surfaceTheme").objectReferenceValue = null;
                    o.FindProperty("mainPathLength").intValue = 1;
                    o.FindProperty("branchChance").floatValue = 0;
                });
                File.WriteAllText(output + "/v9.md", WorldGenAuditV9.RunConfigs(new[] { config }, "fixture", 3, output) + "\n");
            }
            finally { Object.DestroyImmediate(config); }
        }
    }
}
