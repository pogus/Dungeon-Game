// Package H (2026-11-03): placement and coherence pass after the user's review screenshots.
// Every change is logged to Docs/Hub/Overnight/H_changes.csv. Nothing is deleted: removed items go to the
// inactive scene root _Archive_H with their original path in the CSV.
// NOTE: rerunning Tools/Reliquary/Life/Build Package E rebuilds LIFE_Astra yards outdoors again; rerun Package H after it.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PlacementH
{
    const string Csv = "Docs/Hub/Overnight/H_changes.csv";
    static readonly StringBuilder log = new StringBuilder();

    // ---------- helpers ----------
    static string PathOf(Transform t) { var s = t.name; while (t.parent) { t = t.parent; s = t.name + "/" + s; } return s; }
    static void Row(string action, Transform t, string detail)
    {
        string line = System.DateTime.Now.ToString("HH:mm:ss") + "," + action + ",\"" + PathOf(t) + "\",\"" + detail.Replace("\"", "'") + "\"";
        bool fresh = !File.Exists(Csv);
        File.AppendAllText(Csv, (fresh ? "time,action,object,detail\n" : "") + line + "\n");
        log.AppendLine(action + " " + t.name + " " + detail);
    }
    public static Bounds BoundsOf(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>(); var b = new Bounds(t.position, Vector3.zero); bool f = false;
        foreach (var r in rs) { if (r is ParticleSystemRenderer) continue; if (!f) { b = r.bounds; f = true; } else b.Encapsulate(r.bounds); }
        return b;
    }
    static Transform ArchiveRoot()
    {
        var go = SceneManager_Find("_Archive_H");
        if (go == null) { go = new GameObject("_Archive_H"); go.SetActive(false); }
        return go.transform;
    }
    static GameObject SceneManager_Find(string rootName)
    {
        foreach (var r in EditorSceneManager.GetActiveScene().GetRootGameObjects()) if (r.name == rootName) return r;
        return null;
    }
    public static void Archive(Transform t, string why)
    {
        if (t == null) return;
        Row("archive", t, why + " | pos " + t.position.ToString("F2"));
        Undo.SetTransformParent(t, ArchiveRoot(), "H archive");
    }
    static void Move(Transform t, Vector3 pos, Quaternion rot, string why)
    {
        string from = t.position.ToString("F2") + " yaw " + t.eulerAngles.y.ToString("F0");
        Undo.RecordObject(t, "H move");
        t.SetPositionAndRotation(pos, rot);
        Row("move", t, why + " | " + from + " -> " + pos.ToString("F2") + " yaw " + rot.eulerAngles.y.ToString("F0"));
    }
    public static Transform House(int id)
    {
        var b = GameObject.Find("VALLEY_Reclaimed/Buildings").transform;
        foreach (var t in b.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("House_" + id + "_") && !t.parent.name.StartsWith("House_")) return t;
        return null;
    }
    static float FloorTop(Transform house)
    {
        var f = house.GetComponentsInChildren<Transform>(true).First(x => x.name == "SM_Floor_Assembly");
        return BoundsOf(f).max.y;
    }
    /// Put an item with its bounds bottom on y, at house-local (x,z) (prefab units), facing house-local yaw.
    static void PlaceLocal(Transform item, Transform house, float lx, float lz, float yaw, float bottomY, string why)
    {
        var target = house.TransformPoint(new Vector3(lx, 0, lz));
        var rot = Quaternion.Euler(0, house.eulerAngles.y + yaw, 0);
        // rotate first so the bounds offset is measured in the final orientation
        var oldPos = item.position; var oldRot = item.rotation;
        item.SetPositionAndRotation(oldPos, rot);
        var b = BoundsOf(item);
        var pivotToCentre = new Vector3(b.center.x - item.position.x, 0, b.center.z - item.position.z);
        float pivotAboveBottom = item.position.y - b.min.y;
        item.SetPositionAndRotation(oldPos, oldRot);
        Move(item, new Vector3(target.x - pivotToCentre.x, bottomY + pivotAboveBottom, target.z - pivotToCentre.z), rot, why);
    }
    static void PlaceOn(Transform item, Transform support, Vector2 offset, string why)
    {
        var sb = BoundsOf(support); var ib = BoundsOf(item);
        float lift = item.position.y - ib.min.y;
        var c = sb.center + support.rotation * new Vector3(offset.x, 0, offset.y);
        Move(item, new Vector3(c.x, sb.max.y + lift, c.z), item.rotation, why);
    }

    // ---------- 1. old pavilions ----------
    public static string Pavilions()
    {
        log.Clear();
        foreach (var n in new[] { "Pavilion_Equipment", "Pavilion_Social", "Pavilion_Archive" })
        {
            var t = GameObject.Find("VALLEY_Reclaimed/Reused/" + n);
            if (t != null) Archive(t.transform, "old flat-roof pavilion (user: old layout unwanted; only Quest_Pavilion stays)");
        }
        return log.ToString();
    }

    // ---------- 2. house prefabs: ground cover inside the room, floating barrel ----------
    public static string Prefabs()
    {
        log.Clear();
        var dir = "Assets/_Game/Art/Hub/Village/Prefabs";
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { dir }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var root = PrefabUtility.LoadPrefabContents(path);
            bool changed = false;
            var floor = root.transform.Find("SM_Floor_Assembly");
            if (floor == null) { PrefabUtility.UnloadPrefabContents(root); continue; }
            var fb = BoundsOf(floor); // prefab space == world here (root at origin)
            foreach (Transform c in root.transform)
            {
                if (c.name.StartsWith("SM_Env_Ground_Cover") && c.gameObject.activeSelf)
                {
                    var b = BoundsOf(c);
                    bool inside = b.center.x > fb.min.x && b.center.x < fb.max.x && b.center.z > fb.min.z && b.center.z < fb.max.z && b.min.y >= fb.max.y - 0.3f;
                    if (inside) { c.gameObject.SetActive(false); changed = true; log.AppendLine(Path.GetFileNameWithoutExtension(path) + ": ground cover on the indoor floor -> inactive"); }
                }
            }
            // foundation block top coplanar with the wooden floor -> z-fighting green patches indoors (user shot 04)
            var found = root.transform.Find("ST_Env_Block_01_Assembly");
            if (found != null && found.localPosition.y < 0.3f)
            {
                var kb0 = BoundsOf(found);
                if (Mathf.Abs(kb0.max.y - fb.max.y) < 0.04f)
                {
                    float drop = kb0.max.y - (fb.max.y - 0.06f);
                    found.position += Vector3.down * drop; changed = true;
                    log.AppendLine(Path.GetFileNameWithoutExtension(path) + ": foundation block lowered " + drop.ToString("F3") + " (was " + (fb.max.y - kb0.max.y).ToString("F3") + " below the floor top: z-fighting)");
                }
            }
            // barrel hanging past the foundation edge in front of the door: move it inside, front-right corner
            var barrel = root.transform.Find("SM_Barrel_Assembly"); var bcol = root.transform.Find("SM_Barrel_Assembly_Collision");
            var block = root.transform.Find("ST_Env_Block_01_Assembly");
            if (barrel != null && block != null && root.transform.Find("SM_WallDoor_Assembly") != null)
            {
                var bb = BoundsOf(barrel); var kb = BoundsOf(block);
                if (bb.center.z < kb.min.z + 0.2f)
                {
                    var np = new Vector3(fb.max.x - 0.75f, fb.max.y + (barrel.position.y - bb.min.y) + 0.005f, fb.min.z + 0.75f);
                    var d = np - barrel.position;
                    barrel.position += d; if (bcol) bcol.position += d;
                    changed = true; log.AppendLine(Path.GetFileNameWithoutExtension(path) + ": barrel moved from outside the foundation to inside front-right corner " + barrel.localPosition.ToString("F2"));
                }
            }
            if (changed) PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }
        File.AppendAllText(Csv, System.DateTime.Now.ToString("HH:mm:ss") + ",prefab,\"" + dir + "\",\"" + log.ToString().Replace("\n", " ; ").Replace("\"", "'") + "\"\n");
        return log.ToString();
    }

    // ---------- 3. indoor furniture from the yards into the houses ----------
    static readonly string[] IndoorItems = { "Supper_table", "Water_bottle", "Stoppered_bottle", "Chair", "Household_storage", "Herb_preparation_table", "Infusion_bottle", "Herbalist_storage_shelves" };
    public static string Interiors()
    {
        log.Clear();
        var life = GameObject.Find("LIFE_Astra").transform;
        var groups = life.Cast<Transform>().ToList();
        foreach (var g in groups)
        {
            if (g.name.EndsWith("_Accessible_Interior")) continue;
            var m = System.Text.RegularExpressions.Regex.Match(g.name, @"^House_(\d+)_Village_(\w+?)_");
            if (g.name == "Market_street_supper")
            {
                foreach (var n in IndoorItems) foreach (var it in g.Cast<Transform>().Where(x => x.name == n).ToList()) Archive(it, "indoor furniture standing in the street");
                continue;
            }
            if (!m.Success) continue;
            int id = int.Parse(m.Groups[1].Value); string kind = m.Groups[2].Value;
            var house = House(id); if (house == null) continue;
            var items = g.Cast<Transform>().ToList();
            var table = items.FirstOrDefault(x => x.name == "Supper_table" || x.name == "Herb_preparation_table");
            bool doorStepCrate = items.Any(x => x.name == "Doorstep_lantern");
            if (kind == "ElvenTreeHouse")
            {   // the tree houses already have a furnished canopy room; a second dining set on the ground reads as junk
                foreach (var n in IndoorItems) foreach (var it in items.Where(x => x.name == n)) Archive(it, "tree house: indoor set on the ground, interior already furnished");
                continue;
            }
            if (kind.StartsWith("RiverStiltHome") || doorStepCrate || table == null) continue; // outdoor-only sets
            float floor = FloorTop(house);
            // table + chair back-left, storage back-right, all clear of the door lane (|x| < 1)
            var bottles = items.Where(x => x.name.EndsWith("_bottle")).ToList();
            var chair = items.FirstOrDefault(x => x.name == "Chair");
            var storage = items.FirstOrDefault(x => x.name == "Household_storage" || x.name == "Herbalist_storage_shelves");
            // herbalist room is smaller (inner x +-2.76, z +-2.26) and has a built-in bench on the right
            bool herb = kind.StartsWith("HerbalistHut");
            float tx = herb ? -1.75f : -2.0f, tz = herb ? 1.2f : 1.55f;
            PlaceLocal(table, house, tx, tz, 0f, floor, "indoor table moved inside the house");
            if (chair) PlaceLocal(chair, house, tx, tz - (herb ? 1.2f : 1.1f), 180f, floor, "chair moved inside, pulled up to the table (seat facing it)");
            for (int i = 0; i < bottles.Count; i++) PlaceOn(bottles[i], table, new Vector2(i == 0 ? -0.2f : 0.18f, i == 0 ? 0.1f : -0.12f), "bottle back on the table");
            if (storage) PlaceLocal(storage, house, herb ? 0.6f : 2.45f, herb ? 1.65f : 2.25f, herb ? 0f : 180f, floor, "storage moved inside against the back wall");
        }
        return log.ToString();
    }

    // ---------- 4. market ring orientation ----------
    public static string Market()
    {
        log.Clear();
        var m = GameObject.Find("MARKET_Astra").transform; var centre = new Vector3(103f, 0, 349f);
        foreach (Transform stall in m.Find("Wooden_Stalls"))
        {
            var roofed = stall.Find("Roofed_timber_stall"); if (roofed == null) continue;
            float radial = Mathf.Atan2(roofed.position.x - centre.x, roofed.position.z - centre.z) * Mathf.Rad2Deg;
            float delta = Mathf.DeltaAngle(roofed.eulerAngles.y, radial + 180f);
            if (Mathf.Abs(delta) > 5f)
            {   // the stall's open front was facing away from the relic: turn the stall (and its hanging lantern) about its own centre
                var pivot = BoundsOf(roofed).center;
                foreach (var t in new[] { roofed, stall.Find("Lantern") })
                {
                    if (t == null) continue;
                    var p = Quaternion.Euler(0, delta, 0) * (t.position - pivot) + pivot;
                    Move(t, new Vector3(p.x, t.position.y, p.z), Quaternion.Euler(0, t.eulerAngles.y + delta, 0), "stall front turned to face the relic");
                }
            }
            var counter = stall.Find("Display_counter");
            if (counter != null)
            {   // counter square to the stall, long side facing the centre; goods ride along
                float d2 = Mathf.DeltaAngle(counter.eulerAngles.y, radial + 180f);
                if (Mathf.Abs(d2) > 2f)
                {
                    var pivot = counter.position;
                    var goods = stall.Cast<Transform>().Where(x => x.name.StartsWith("Goods_")).ToList();
                    Move(counter, counter.position, Quaternion.Euler(0, counter.eulerAngles.y + d2, 0), "counter squared to its stall");
                    foreach (var gd in goods) { var p = Quaternion.Euler(0, d2, 0) * (gd.position - pivot) + pivot; Move(gd, p, Quaternion.Euler(0, gd.eulerAngles.y + d2, 0), "goods follow the counter"); }
                }
            }
        }
        foreach (Transform b in m.Find("Seating"))
        {   // bench mesh's long axis is local Z: tangent to the ring means yaw = radial + 90
            float radial = Mathf.Atan2(b.position.x - centre.x, b.position.z - centre.z) * Mathf.Rad2Deg;
            float want = radial + 90f;
            if (Mathf.Abs(Mathf.DeltaAngle(b.eulerAngles.y, want)) > 2f) Move(b, b.position, Quaternion.Euler(0, want, 0), "bench tangent to the ring");
        }
        return log.ToString();
    }

    // ---------- 5. purposeless props on the fishing deck ----------
    public static string Jetty()
    {
        log.Clear();
        var d = GameObject.Find("LIFE_Astra/Fishing_spot_dock_extension"); if (d == null) return "no deck";
        foreach (var n in new[] { "Catch_basket", "Fishing_tackle_crate", "Fishing_stool", "Coiled_mooring_rope", "Fishing_net_drying" })
            foreach (var t in d.transform.Cast<Transform>().Where(x => x.name == n).ToList()) Archive(t, "prop lying on the deck with no purpose (deck/jetty remodel is F2)");
        return log.ToString();
    }

    // ---------- 5b. loose shore scatter beside the stilt houses -> one net-mending spot ----------
    static void GroundPlace(Transform item, Vector3 xz, float yaw, string why)
    {
        var old = item.position; var oldR = item.rotation;
        var rot = Quaternion.Euler(0, yaw, 0);
        item.SetPositionAndRotation(new Vector3(xz.x, old.y, xz.z), rot);
        var b = BoundsOf(item);
        var off = new Vector3(b.center.x - item.position.x, 0, b.center.z - item.position.z);
        item.position = new Vector3(xz.x - off.x, old.y, xz.z - off.z);
        b = BoundsOf(item);
        string what; float y = SupportY(b, item, out what);
        float lift = item.position.y - b.min.y;
        var target = item.position; target.y = float.IsNegativeInfinity(y) ? old.y : y + lift - 0.02f;
        item.SetPositionAndRotation(old, oldR);
        Move(item, target, rot, why);
    }
    public static string Shore()
    {
        log.Clear();
        foreach (var gname in new[] { "House_13_Village_RiverStiltHome_Bamboo_stilt", "House_17_Village_RiverStiltHome_Thatch_stilt" })
        {
            var g = GameObject.Find("LIFE_Astra/" + gname); if (g == null) continue;
            var it = g.transform.Cast<Transform>().ToDictionary(x => x.name, x => x);
            var house = House(int.Parse(gname.Split('_')[1]));
            var bench = it["Net_mending_bench"];
            var c = Vector3.zero; foreach (var x in it.Values) c += x.position; c /= it.Count;
            var dir = c - house.position; dir.y = 0; dir.Normalize();
            float face = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            var tangent = Quaternion.Euler(0, face + 90f, 0) * Vector3.forward;
            // bench parallel to the house side, the work laid out along it
            GroundPlace(bench, c, face + 90f, "fishing spot: mending bench parallel to the house side");
            Physics.SyncTransforms();
            if (it.ContainsKey("Fishing_net_drying")) PlaceOn(it["Fishing_net_drying"], bench, new Vector2(0, 0.2f), "net laid over the mending bench");
            if (it.ContainsKey("Fishing_creel")) GroundPlace(it["Fishing_creel"], c + tangent * 1.6f, face, "creel at the bench end");
            if (it.ContainsKey("Catch_crate")) GroundPlace(it["Catch_crate"], c - tangent * 1.6f, face + 90f, "catch crate at the other bench end");
            if (it.ContainsKey("Coiled_mooring_rope")) GroundPlace(it["Coiled_mooring_rope"], c - tangent * 1.6f + dir * 0.9f, face, "rope coiled beside the crate");
            if (it.ContainsKey("Lantern_stand") && it.ContainsKey("Steady_lantern"))
            {
                var st = it["Lantern_stand"]; var ln = it["Steady_lantern"]; var rel = ln.position - st.position;
                GroundPlace(st, c + tangent * 1.6f - dir * 1.0f, face, "lantern beside the work spot");
                Move(ln, st.position + rel, ln.rotation, "lantern rides its stand");
            }
        }
        return log.ToString();
    }

    // ---------- 5c. lantern-on-a-crate -> lantern hung under the house's door canopy ----------
    public static string Lanterns()
    {
        log.Clear();
        foreach (Transform g in GameObject.Find("LIFE_Astra").transform)
        {
            var m = System.Text.RegularExpressions.Regex.Match(g.name, @"^House_(\d+)_Village_");
            if (!m.Success || g.name.EndsWith("_Accessible_Interior")) continue;
            var house = House(int.Parse(m.Groups[1].Value)); if (house == null) continue;
            var canopy = house.Find("SM_Canopy_Assembly"); if (canopy == null) continue;
            var lantern = g.Cast<Transform>().FirstOrDefault(x => x.name == "Steady_lantern" || x.name == "Doorstep_lantern"); if (lantern == null) continue;
            var cb = BoundsOf(canopy); var lb = BoundsOf(lantern);
            var lc = canopy.localPosition; // canopy centre in house space
            var target = house.TransformPoint(new Vector3(1.3f, 0, lc.z - 0.35f));
            float topAbovePivot = lb.max.y - lantern.position.y;
            var off = new Vector3(lb.center.x - lantern.position.x, 0, lb.center.z - lantern.position.z);
            Move(lantern, new Vector3(target.x - off.x, cb.min.y - 0.02f - topAbovePivot, target.z - off.z), lantern.rotation, "lantern hung under the door canopy instead of standing on a crate");
            var stand = g.Cast<Transform>().FirstOrDefault(x => x.name == "Lantern_stand");
            if (stand != null) Archive(stand, "crate that held the lantern (lantern now hangs at the door)");
        }
        return log.ToString();
    }

    // ---------- 6. grounding: every resting item onto its support ----------
    static readonly string[] Riders = { "lantern", "flowers", "bottle", "candles", "goods", "decor", "tincture", "offerings" };
    static bool IsRider(Transform t) { var n = t.name.ToLower(); return Riders.Any(r => n.Contains(r)) && !n.Contains("stand") && !n.Contains("base"); }
    public static float SupportY(Bounds b, Transform self, out string what)
    {
        what = "";
        float best = float.NegativeInfinity;
        var pts = new[] { b.center, new Vector3(b.min.x + b.extents.x * 0.4f, 0, b.min.z + b.extents.z * 0.4f), new Vector3(b.max.x - b.extents.x * 0.4f, 0, b.max.z - b.extents.z * 0.4f), new Vector3(b.min.x + b.extents.x * 0.4f, 0, b.max.z - b.extents.z * 0.4f), new Vector3(b.max.x - b.extents.x * 0.4f, 0, b.min.z + b.extents.z * 0.4f) };
        foreach (var p in pts)
        {
            var o = new Vector3(p.x, b.min.y + 0.6f, p.z);
            foreach (var h in Physics.RaycastAll(o, Vector3.down, 8f))
            {
                if (h.collider.transform.IsChildOf(self)) continue;
                if (h.collider.isTrigger) continue;
                if (h.point.y > best) { best = h.point.y; what = h.collider.name; }
            }
        }
        return best;
    }
    public static string Audit(bool fix)
    {
        log.Clear();
        Physics.SyncTransforms();
        var sb = new StringBuilder(); int n = 0, fixedN = 0;
        foreach (var rootName in new[] { "LIFE_Astra", "PROPS_Astra" })
        {
            var root = GameObject.Find(rootName); if (root == null) continue;
            foreach (Transform g in root.transform)
            {
                if (g.name.StartsWith("_Archive")) continue;
                var kids = g.Cast<Transform>().ToList();
                foreach (var it in kids)
                {
                    if (IsRider(it)) continue;
                    if (it.GetComponentInChildren<Renderer>() == null) continue;
                    var b = BoundsOf(it); if (b.size.y > 6f || b.size.x > 6f || b.size.z > 6f) continue; // structures, decks
                    string what; float y = SupportY(b, it, out what); if (float.IsNegativeInfinity(y)) continue;
                    float gap = b.min.y - y; n++;
                    if (Mathf.Abs(gap) > 0.05f)
                    {
                        sb.AppendLine(rootName + "/" + g.name + "/" + it.name + " gap=" + gap.ToString("F2") + " on " + what);
                        if (fix && gap > 0.05f && gap < 2.5f)
                        {
                            // riders sitting on this item move with it
                            var riders = kids.Where(r => r != it && IsRider(r)).Where(r => { var rb = BoundsOf(r); return Mathf.Abs(rb.min.y - b.max.y) < 0.12f && b.Contains(new Vector3(rb.center.x, b.center.y, rb.center.z)); }).ToList();
                            Move(it, it.position + Vector3.down * gap, it.rotation, "grounded (gap " + gap.ToString("F2") + " m above " + what + ")");
                            foreach (var r in riders) Move(r, r.position + Vector3.down * gap, r.rotation, "rides on " + it.name);
                            fixedN++;
                        }
                    }
                }
            }
        }
        return "checked " + n + ", off-surface " + sb.ToString().Split('\n').Length + ", fixed " + fixedN + "\n" + sb + log;
    }

    // ---------- shots ----------
    public static string Shot(string name, Vector3 pos, Vector3 look, float fov = 60f)
    {
        ShaderUtil.allowAsyncCompilation = false;
        HubShots.OutputDir = "Docs/Hub/Overnight/shots/H";
        return HubShots.Shoot(name, pos, look, fov, 1100, 650);
    }
    public static string ShotHouse(string name, int id, Vector3 localCam, Vector3 localLook, float fov = 60f)
    {
        var h = House(id);
        return Shot(name, h.TransformPoint(localCam), h.TransformPoint(localLook), fov);
    }

    public static void Save()
    {
        var s = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(s);
        EditorSceneManager.SaveScene(s);
    }

    [MenuItem("Tools/Reliquary/Placement/Audit (log only)")]
    static void MenuAudit() { Debug.Log(Audit(false)); }
}
