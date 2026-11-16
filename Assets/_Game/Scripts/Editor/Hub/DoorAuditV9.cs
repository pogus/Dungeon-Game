using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// V9 door audit (2026-11-16): every hub doorway (21 HouseDoor houses, the open stilt-home doorways, open sheds and
/// treehouse stair tops) measured with the REAL player capsule (PLAYER_master CharacterController r 0.3, h 1.8,
/// skin 0.08, step 0.35) and walked with the real PlayerController in Play.
///
/// Edit or Play:  DoorAuditV9.Measure()  -> clear width/height per doorway, capsule-sweep pass band, first blocker.
/// Play only:     DoorAuditV9.BeginWalks(tag) -> head-on walks in / out / backwards (S) at lateral offsets and
///                a run, open doors opened through RequestToggle (= E). Then DoorAuditV9.WalkStatus() until done.
///                DoorAuditV9.BeginClosedChecks() -> every HouseDoor closed, walk head-on, must be stopped.
/// Reports go to Docs/Hub/Overnight/reports/V9_doors/.
/// </summary>
public static class DoorAuditV9
{
    public const string ReportDir = "Docs/Hub/Overnight/reports/V9_doors";
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static string F(float f) => f.ToString("F2", Inv);

    // Real player capsule (PLAYER_master.prefab).
    public const float R = 0.30f, H = 1.80f, Skin = 0.08f, Step = 0.35f;

    public class Doorway
    {
        public string name, kind;
        public Transform house;
        public HouseDoor door;
        public Vector3 c;        // centre of the doorway, y = floor top
        public Vector3 inward;   // horizontal, pointing into the building
        public Vector3 lateral => Vector3.Cross(Vector3.up, inward).normalized;
    }

    static Transform HouseRoot(Transform t)
    {
        while (t != null && !t.name.StartsWith("House_")) t = t.parent;
        return t;
    }

    static Vector3 HouseCentre(Transform h)
    {
        foreach (var col in h.GetComponentsInChildren<Collider>(false))
            if (col.name == "FloorCollision") return col.bounds.center;
        return h.position;
    }

    static Vector3 BestHouseAxis(Transform h, Vector3 toCentre)
    {
        toCentre.y = 0;
        Vector3 best = Vector3.zero; float bd = -1;
        foreach (var a in new[] { h.right, -h.right, h.forward, -h.forward })
        {
            Vector3 f = a; f.y = 0; f.Normalize();
            float d = Vector3.Dot(f, toCentre.normalized);
            if (d > bd) { bd = d; best = f; }
        }
        return best;
    }

    static bool FloorBelow(Vector3 p, float maxDown, out float y, out Collider col)
    {
        y = p.y; col = null;
        if (!Physics.Raycast(p, Vector3.down, out var hit, maxDown, ~0, QueryTriggerInteraction.Ignore)) return false;
        y = hit.point.y; col = hit.collider; return true;
    }

    public static List<Doorway> Collect()
    {
        var list = new List<Doorway>();
        var done = new HashSet<Transform>();
        foreach (var d in Object.FindObjectsByType<HouseDoor>(FindObjectsInactive.Exclude))
        {
            var h = HouseRoot(d.transform);
            if (h == null) continue;
            Vector3 p = d.InteractPoint;
            Vector3 f = d.transform.forward; f.y = 0; f.Normalize();
            Vector3 toC = HouseCentre(h) - p; toC.y = 0;
            if (Vector3.Dot(f, toC) < 0) f = -f;
            // floor: from a little above the interact point, below any header
            float top = p.y + 0.4f;
            foreach (var col in h.GetComponentsInChildren<Collider>(false))
                if (col.name == "DoorHeader") top = Mathf.Min(top, col.bounds.min.y - 0.05f);
            FloorBelow(new Vector3(p.x, top, p.z), 4f, out float fy, out _);
            list.Add(new Doorway { name = h.name, kind = "HouseDoor", house = h, door = d, c = new Vector3(p.x, fy, p.z), inward = f });
            done.Add(h);
        }
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (t.name != "Door_Lintel") continue;
            var h = HouseRoot(t); if (h == null || done.Contains(h)) continue;
            var col = t.GetComponent<Collider>(); if (col == null) continue;
            Vector3 p = col.bounds.center; p.y = col.bounds.min.y - 0.1f;
            Vector3 f = BestHouseAxis(h, HouseCentre(h) - p);
            FloorBelow(p, 4f, out float fy, out _);
            list.Add(new Doorway { name = h.name, kind = "OpenDoorway", house = h, c = new Vector3(p.x, fy, p.z), inward = f });
            done.Add(h);
        }
        // Open buildings reached by a stair (workshop shed, treehouses): the entrance is the top step.
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (!t.name.StartsWith("House_") || done.Contains(t) || t.name.Contains("_step_") || t.name.Contains("_old")) continue;
            Collider first = null, last = null; int fi = int.MaxValue, li = -1;
            foreach (var col in t.GetComponentsInChildren<Collider>(false))
            {
                if (!col.name.StartsWith("WalkableStep_")) continue;
                if (!int.TryParse(col.name.Substring(13), out int i)) continue;
                if (i < fi) { fi = i; first = col; }
                if (i > li) { li = i; last = col; }
            }
            if (first == null || last == null || first == last) continue;
            Vector3 f = last.bounds.center - first.bounds.center; f.y = 0; f.Normalize();
            Vector3 p = last.bounds.center + f * 0.6f; p.y = last.bounds.max.y + 0.5f;
            FloorBelow(p, 3f, out float fy, out _);
            list.Add(new Doorway { name = t.name, kind = "StairEntrance", house = t, c = new Vector3(p.x, fy, p.z), inward = f });
            done.Add(t);
        }
        list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        return list;
    }

    static string Path(Transform t)
    {
        if (t == null) return "-";
        string s = t.name; int k = 0;
        while (t.parent != null && k < 3) { t = t.parent; s = t.name + "/" + s; k++; }
        return s;
    }

    static string ColName(Collider c)
    {
        if (c == null) return "-";
        string m = c is MeshCollider mc ? "Mesh:" + (mc.sharedMesh ? mc.sharedMesh.name : "null") : c.GetType().Name.Replace("Collider", "");
        return Path(c.transform) + "[" + m + "]";
    }

    static bool IsPlayer(Collider c) => c.GetComponentInParent<CharacterController>() != null || c.GetComponentInParent<PlayerController>() != null;

    public class Measurement
    {
        public Doorway d;
        public float clearH, widthKnee, widthWaist, widthHead, bandMin = 99, bandMax = -99, effWidth;
        public string hBlock, wBlockL, wBlockR, sweepBlock;
    }

    static float Ray(Vector3 o, Vector3 dir, float max, out Collider hitCol)
    {
        hitCol = null;
        var hits = Physics.RaycastAll(o, dir, max, ~0, QueryTriggerInteraction.Ignore);
        float best = max;
        foreach (var h in hits) { if (IsPlayer(h.collider)) continue; if (h.distance < best) { best = h.distance; hitCol = h.collider; } }
        return best;
    }

    public static Measurement MeasureOne(Doorway d)
    {
        var m = new Measurement { d = d };
        Vector3 lat = d.lateral;
        m.clearH = Ray(d.c + Vector3.up * 0.05f, Vector3.up, 4f, out var hc) + 0.05f; m.hBlock = ColName(hc);
        float W(float h, out string l, out string r)
        {
            Vector3 o = d.c + Vector3.up * h;
            float a = Ray(o, lat, 3f, out var cl), b = Ray(o, -lat, 3f, out var cr);
            l = ColName(cl); r = ColName(cr); return a + b;
        }
        m.widthKnee = W(Step + 0.05f, out _, out _);
        m.widthWaist = W(1.0f, out m.wBlockL, out m.wBlockR);
        m.widthHead = W(1.75f, out _, out _);
        // Capsule sweep along the axis at lateral offsets; the CC's bottom can climb Step, the skin is extra clearance.
        float rr = R + Skin * 0.5f;
        for (float off = -0.6f; off <= 0.601f; off += 0.025f)
        {
            Vector3 o = d.c + lat * off - d.inward * 1.3f;
            Vector3 p1 = o + Vector3.up * (Step + rr + 0.02f), p2 = o + Vector3.up * (H - rr);
            bool blocked = false; Collider bc = null; float bd = 99;
            foreach (var h in Physics.CapsuleCastAll(p1, p2, rr, d.inward, 2.6f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (IsPlayer(h.collider)) continue;
                if (h.distance <= 0f && h.point == Vector3.zero) { blocked = true; bc = h.collider; bd = 0; break; } // start overlap
                if (h.distance < bd) { bd = h.distance; bc = h.collider; blocked = true; }
            }
            if (!blocked) { m.bandMin = Mathf.Min(m.bandMin, off); m.bandMax = Mathf.Max(m.bandMax, off); }
            else if (Mathf.Abs(off) < 0.013f) m.sweepBlock = ColName(bc) + " at " + F(bd) + " m";
        }
        m.effWidth = m.bandMax >= m.bandMin ? (m.bandMax - m.bandMin) + 2f * rr : 0f;
        return m;
    }

    public static string Measure(string tag)
    {
        var sb = new StringBuilder();
        sb.AppendLine("door,kind,clearH,widthKnee,width1m,width1.75m,sweepBandMin,sweepBandMax,effWidth,marginEachSide,centreSweepBlock,heightBlock,wallL,wallR");
        int n = 0, ok = 0;
        // Measure with every door leaf at its OPEN pose (edit mode: SampleAt, restored afterwards).
        var doors = Object.FindObjectsByType<HouseDoor>(FindObjectsInactive.Exclude);
        bool edit = !EditorApplication.isPlaying;
        if (edit) foreach (var hd in doors) hd.SampleAt(1f);
        Physics.SyncTransforms();
        try {
        foreach (var d in Collect())
        {
            var m = MeasureOne(d); n++;
            float margin = (m.effWidth - 2f * (R + Skin)) * 0.5f;
            bool good = m.sweepBlock == null && m.clearH >= H + Skin * 2 + 0.05f && margin >= 0.2f;
            if (good) ok++;
            sb.Append(d.name).Append(',').Append(d.kind).Append(',').Append(F(m.clearH)).Append(',').Append(F(m.widthKnee)).Append(',')
              .Append(F(m.widthWaist)).Append(',').Append(F(m.widthHead)).Append(',').Append(F(m.bandMin)).Append(',').Append(F(m.bandMax)).Append(',')
              .Append(F(m.effWidth)).Append(',').Append(F(margin)).Append(',').Append(m.sweepBlock ?? "clear").Append(',').Append(m.hBlock).Append(',')
              .Append(m.wBlockL).Append(',').Append(m.wBlockR).AppendLine();
        }
        }
        finally
        {
            if (edit) foreach (var hd in doors) hd.SampleAt(0f);
            Physics.SyncTransforms();
        }
        Directory.CreateDirectory(ReportDir);
        File.WriteAllText(ReportDir + "/measure_" + tag + ".csv", sb.ToString());
        return "doorways " + n + ", comfortable " + ok + " -> " + ReportDir + "/measure_" + tag + ".csv";
    }

    // ------------------------------------------------------------------ Play walks
    class WalkCase { public Doorway d; public string mode; public float offset; public bool run; public bool closedCheck; }
    static List<WalkCase> cases;
    static int ci;
    static int phase; static float phaseT, lastProgT, bestProg, stallTime; static Vector3 startPos, travel;
    static string firstStall; static StringBuilder log; static string walkTag; static int passes, fails;
    static float caseStart;

    public static string BeginWalks(string tag) => Begin(tag, false);
    public static string BeginClosedChecks(string tag) => Begin(tag, true);

    static string Begin(string tag, bool closed)
    {
        if (!EditorApplication.isPlaying) return "not playing";
        if (LevelSession.LocalPlayer() == null) return "no local player";
        cases = new List<WalkCase>();
        foreach (var d in Collect())
        {
            if (closed)
            {
                if (d.door != null) cases.Add(new WalkCase { d = d, mode = "in", closedCheck = true });
                continue;
            }
            foreach (float off in new[] { 0f, -0.15f, 0.15f })
            {
                cases.Add(new WalkCase { d = d, mode = "in", offset = off });
                cases.Add(new WalkCase { d = d, mode = "out", offset = off });
            }
            cases.Add(new WalkCase { d = d, mode = "backS", offset = 0 });
            cases.Add(new WalkCase { d = d, mode = "in", offset = 0, run = true });
            cases.Add(new WalkCase { d = d, mode = "out", offset = 0, run = true });
        }
        foreach (var hd in Object.FindObjectsByType<HouseDoor>(FindObjectsInactive.Exclude))
        {
            if (closed && hd.IsOpen) hd.RequestToggle();
            if (!closed && !hd.IsOpen) hd.RequestToggle();
        }
        walkTag = tag; ci = -1; phase = 0; passes = fails = 0; log = new StringBuilder();
        log.AppendLine("door,kind,mode,offset,run,closedCheck,result,progressPastPlane,seconds,stallSeconds,firstStallBlockers");
        phaseT = Time.time + 1.5f; // let the doors swing
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
        return "cases " + cases.Count;
    }

    public static string WalkStatus() => cases == null ? "none" : (ci >= cases.Count ? "DONE " : "running ") + ci + "/" + cases.Count + " pass " + passes + " fail " + fails;

    static void Next()
    {
        PlayerController.TestMoveOverride = null; PlayerController.TestRunOverride = false;
        ci++;
        if (ci >= cases.Count) { Finish(); return; }
        var k = cases[ci]; var d = k.d; var me = LevelSession.LocalPlayer();
        bool fromOutside = k.mode == "in";
        float startDist = fromOutside ? 2.2f : 1.4f;
        Vector3 s = d.c + d.lateral * k.offset + (fromOutside ? -d.inward : d.inward) * startDist;
        FloorBelow(new Vector3(s.x, d.c.y + 1.6f, s.z), 5f, out float fy, out _);
        s.y = fy + 0.05f;
        travel = fromOutside ? d.inward : -d.inward;
        Vector3 face = k.mode == "backS" ? -travel : travel;
        float yaw = Quaternion.LookRotation(face).eulerAngles.y;
        me.TestTeleport(s, yaw);
        LevelSession.SnapCamera(yaw);
        startPos = s; phase = 1; phaseT = Time.time + 0.4f;
    }

    static float Progress(Vector3 p)
    {
        var k = cases[ci];
        Vector3 rel = p - k.d.c; rel.y = 0;
        return Vector3.Dot(rel, travel); // metres past the doorway plane in the travel direction
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
        if (cases == null) { EditorApplication.update -= Tick; return; }
        if (ci < 0) { if (Time.time >= phaseT) Next(); return; }
        if (ci >= cases.Count) return;
        var k = cases[ci]; var me = LevelSession.LocalPlayer();
        if (me == null) return;
        if (phase == 1)
        {
            if (Time.time < phaseT) return;
            phase = 2; caseStart = Time.time; bestProg = Progress(me.transform.position); lastProgT = Time.time; stallTime = 0; firstStall = "";
        }
        PlayerController.TestMoveOverride = k.mode == "backS" ? new Vector2(0, -1) : new Vector2(0, 1);
        PlayerController.TestRunOverride = k.run;
        float prog = Progress(me.transform.position);
        float speed = k.run ? 4.9f : 1.5f;
        float target = k.closedCheck ? 0.6f : 1.2f;
        float timeout = (2.6f + target) / speed * 1.8f + 1.2f;
        if (prog > bestProg + 0.03f) { bestProg = prog; lastProgT = Time.time; }
        else if (Time.time - lastProgT > 0.35f)
        {
            stallTime += Time.deltaTime;
            if (firstStall.Length == 0)
            {
                var sb = new StringBuilder();
                var cc = me.GetComponent<CharacterController>();
                Vector3 b = me.transform.position;
                foreach (var col in Physics.OverlapCapsule(b + Vector3.up * (R + 0.02f) + travel * 0.06f, b + Vector3.up * (H - R) + travel * 0.06f, R + Skin + 0.04f, ~0, QueryTriggerInteraction.Ignore))
                    if (!IsPlayer(col)) sb.Append(ColName(col)).Append(" | ");
                firstStall = "at " + F(prog) + " m: " + (sb.Length > 0 ? sb.ToString() : "nothing overlapping (input/controller?)");
            }
        }
        bool done = prog >= target || Time.time - caseStart > timeout;
        if (!done) return;
        bool pass = k.closedCheck ? prog < 0.3f : prog >= target;
        if (pass) passes++; else fails++;
        log.Append(k.d.name).Append(',').Append(k.d.kind).Append(',').Append(k.mode).Append(',').Append(F(k.offset)).Append(',').Append(k.run).Append(',')
           .Append(k.closedCheck).Append(',').Append(pass ? "PASS" : "FAIL").Append(',').Append(F(prog)).Append(',').Append(F(Time.time - caseStart)).Append(',')
           .Append(F(stallTime)).Append(',').Append(firstStall.Replace(',', ';')).AppendLine();
        Next();
    }

    static void Finish()
    {
        EditorApplication.update -= Tick;
        PlayerController.TestMoveOverride = null; PlayerController.TestRunOverride = false;
        Directory.CreateDirectory(ReportDir);
        File.WriteAllText(ReportDir + "/walks_" + walkTag + ".csv", log.ToString());
        Debug.Log("[DoorAuditV9] walks " + walkTag + " done: pass " + passes + " fail " + fails);
    }
}
